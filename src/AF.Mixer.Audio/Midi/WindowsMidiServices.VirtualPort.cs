using AF.Mixer.Midi;

namespace AF.Mixer.Audio.Midi;

/// <summary>
/// Virtueller Anschluss: AF.MIXER als MIDI-2.0-Gerät für andere Programme. Windows legt dafür zwei verbundene Endpunkte an –
/// einen für AF.MIXER und einen, den alle anderen sehen (auch als MIDI-1.0-Anschluss). Er besteht, solange AF.MIXER mit ihm
/// verbunden ist. Anfragen nach Name und Aufbau beantwortet Windows selbst mit den Angaben von hier.
/// </summary>
internal sealed unsafe partial class WindowsMidiServices
{
    /// <summary>Name des Anschlusses in den Listen von AF.MIXER; andere Programme sehen „AF.MIXER“.</summary>
    public const string VirtualPortName = "AF.MIXER (virtual)";

    private const string PublicName = "AF.MIXER";
    private const string Manufacturer = "Heiko Mueller, Softwareentwicklung";
    private const string VirtualNamespace = Namespace + "Transports.Virtual.";
    private const string EnumerationNamespace = Namespace + "Enumeration.";
    private const string OwnSideMarker = "midiu_appdev_";
    private const string ClientSideMarker = "midiu_apppub_";
    private const int VirtualDeviceEndpoints = 0x100;
    private const int BidirectionalBlock = 3;

    // Immer dieselben Kennungen: Windows merkt sich jede, neue bei jedem Start würden sich ansammeln.
    private static readonly string[] productIdentifiers = ["af-mixer", "af-mixer-2", "af-mixer-3", "af-mixer-4"];
    private static readonly Guid virtualManagerStatics = Identifier("c0de", "ee00f0404000");
    private static readonly Guid virtualConfigFactory = Identifier("c0de", "ff00f0403000");
    private static readonly Guid virtualConfig = Identifier("c0de", "dd00f0403000");
    private static readonly Guid virtualDevice = Identifier("c0de", "dd00f0402000");
    private static readonly Guid endpointInformation = Identifier("c0de", "dd0040012000");
    private static readonly Guid deviceIdentity = Identifier("c0de", "dd0040011000");
    private static readonly Guid functionBlock = Identifier("c0de", "dd004000f000");
    private static readonly Guid midiGroup = Identifier("c0de", "dd0010002000");
    private static readonly Guid processingPlugin = Identifier("c0de", "cc001000f040");
    private static readonly Guid messageSource = Identifier("c0de", "cc001000f050");

    private string _virtualEndpoint = string.Empty;
    private string _clientEndpointMarker = string.Empty;
    private IntPtr _virtualDevice;

    /// <summary>Legt den virtuellen Anschluss an oder nimmt ihn zurück; true, wenn der gewünschte Zustand erreicht ist.</summary>
    /// <param name="isOpen">True = anbieten.</param>
    /// <param name="softwareVersion">Softwarestand, den andere Programme sehen („2.0.0“).</param>
    public bool SetVirtualPort(bool isOpen, string softwareVersion) => Task.Run(() =>
    {
        lock (_gate)
        {
            if (isOpen == (_virtualEndpoint.Length > 0))
            {
                return true;
            }

            if (isOpen)
            {
                return openVirtualPort(softwareVersion);
            }

            // Mit der Verbindung verschwindet auch der Anschluss.
            disconnect(_virtualEndpoint);
            WinRtInterop.Release(_virtualDevice);
            _virtualDevice = IntPtr.Zero;
            Volatile.Write(ref _virtualEndpoint, string.Empty);
            return true;
        }
    }).GetAwaiter().GetResult();

    private bool isOwnClientEndpoint(IntPtr endpoint)
        => _clientEndpointMarker.Length > 0 && WinRtInterop.GetString(endpoint, 6).Contains(_clientEndpointMarker, StringComparison.OrdinalIgnoreCase);

    // Nur mit gehaltener Sperre aufrufen.
    private bool openVirtualPort(string softwareVersion)
    {
        IntPtr manager = WinRtInterop.GetStatics(VirtualNamespace + "MidiVirtualDeviceManager", virtualManagerStatics);
        if (manager == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            if (WinRtInterop.GetByte(manager, WinRtInterop.FirstSlot) == 0)
            {
                return false;
            }

            HashSet<string> usedIdentifiers = readUsedProductIdentifiers();
            foreach (string productIdentifier in productIdentifiers.Where(candidate => !usedIdentifiers.Contains(candidate)))
            {
                IntPtr config = createVirtualConfig(productIdentifier, softwareVersion);
                if (config == IntPtr.Zero)
                {
                    return false;
                }

                IntPtr created = IntPtr.Zero;
                _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)WinRtInterop.Method(manager, 8))(manager, config, &created);
                WinRtInterop.Release(config);
                IntPtr device = created == IntPtr.Zero ? IntPtr.Zero : WinRtInterop.As(created, virtualDevice);
                if (device == IntPtr.Zero)
                {
                    // Kennung in der Zwischenzeit von einer zweiten Instanz belegt: die nächste versuchen.
                    continue;
                }

                _clientEndpointMarker = ClientSideMarker + productIdentifier + "#";
                string endpointIdentifier = WinRtInterop.GetString(device, 6);
                if (endpointIdentifier.Length > 0 && openOwnSide(endpointIdentifier, device))
                {
                    _virtualDevice = device;
                    Volatile.Write(ref _virtualEndpoint, endpointIdentifier);
                    return true;
                }

                WinRtInterop.Release(device);
                return false;
            }

            return false;
        }
        finally
        {
            WinRtInterop.Release(manager);
        }
    }

    // Welche Kennungen andere laufende Instanzen von AF.MIXER schon benutzen.
    private HashSet<string> readUsedProductIdentifiers()
    {
        HashSet<string> used = new(StringComparer.OrdinalIgnoreCase);
        foreach (IntPtr endpoint in findEndpoints(VirtualDeviceEndpoints))
        {
            string identifier = WinRtInterop.GetString(endpoint, 6);
            WinRtInterop.Release(endpoint);
            used.UnionWith(productIdentifiers.Where(candidate => identifier.Contains(OwnSideMarker + candidate + "#", StringComparison.OrdinalIgnoreCase)));
        }

        return used;
    }

    // Verbindung zur eigenen Seite. Windows beantwortet darin Anfragen anderer Programme; dafür braucht es den Weg über das
    // Ereignis je Nachricht statt des direkten Rückrufs. Gesendet wird wie an jedes andere Gerät.
    private bool openOwnSide(string endpointIdentifier, IntPtr device)
    {
        IntPtr instance = WinRtInterop.GetObject(_session, 10, endpointIdentifier);
        IntPtr raw = WinRtInterop.Query(instance, rawConnection);
        IntPtr plugin = WinRtInterop.Query(device, processingPlugin);
        IntPtr source = WinRtInterop.Query(instance, messageSource);
        bool isReady = false;
        if (raw != IntPtr.Zero && plugin != IntPtr.Zero && source != IntPtr.Zero)
        {
            Connection connection = new(instance, raw);
            connection.Callback = new NativeCallback(connection, Guid.Empty, (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)&OnPacketReceived);
            int addResult = -1;
            long token = 0;
            isReady = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int*, int>)WinRtInterop.Method(instance, 10))(instance, plugin, &addResult) >= 0
                && addResult == 0
                && ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, long*, int>)WinRtInterop.Method(source, 6))(source, connection.Callback.Pointer, &token) >= 0
                && WinRtInterop.GetByte(instance, 8) != 0;
            connection.ReadIdentifier();
            _connections[endpointIdentifier] = connection;
        }

        WinRtInterop.Release(source);
        WinRtInterop.Release(plugin);
        if (!isReady)
        {
            if (_connections.ContainsKey(endpointIdentifier))
            {
                disconnect(endpointIdentifier);
            }
            else
            {
                WinRtInterop.Release(raw);
                WinRtInterop.Release(instance);
            }
        }

        return isReady;
    }

    // Name, Hersteller, Kennung und ein Funktionsblock mit einer Gruppe in beide Richtungen; Null bei Fehlern.
    private static IntPtr createVirtualConfig(string productIdentifier, string softwareVersion)
    {
        IntPtr information = WinRtInterop.Activate(EnumerationNamespace + "MidiDeclaredEndpointInfo", endpointInformation);
        IntPtr identity = WinRtInterop.Activate(EnumerationNamespace + "MidiDeclaredDeviceIdentity", deviceIdentity);
        IntPtr block = WinRtInterop.Activate(EnumerationNamespace + "MidiFunctionBlock", functionBlock);
        IntPtr group = WinRtInterop.Activate(Namespace + "MidiGroup", midiGroup);
        IntPtr factory = WinRtInterop.GetStatics(VirtualNamespace + "MidiVirtualDeviceCreationConfig", virtualConfigFactory);
        IntPtr config = IntPtr.Zero;
        try
        {
            if (information == IntPtr.Zero || identity == IntPtr.Zero || block == IntPtr.Zero || group == IntPtr.Zero || factory == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            bool isComplete = WinRtInterop.PutString(information, 8, PublicName)
                && WinRtInterop.PutString(information, 10, productIdentifier)
                && WinRtInterop.PutByte(information, 12, 1)
                && WinRtInterop.PutByte(information, 14, 1)
                && WinRtInterop.PutByte(information, 20, 1)
                && WinRtInterop.PutByte(information, 22, 1)
                && WinRtInterop.PutByte(information, 24, 1)
                && WinRtInterop.PutByte(information, 26, 1);

            // Dieselben Angaben wie über MIDI-CI: nicht kommerzielle Herstellerkennung, Familie 1, Modell 1.
            isComplete = isComplete
                && ((delegate* unmanaged[Stdcall]<IntPtr, byte, byte, byte, int>)WinRtInterop.Method(identity, 8))(identity, SystemExclusiveMessage.NonCommercialManufacturer, 0, 0) >= 0
                && ((delegate* unmanaged[Stdcall]<IntPtr, byte, byte, int>)WinRtInterop.Method(identity, 11))(identity, 1, 0) >= 0
                && ((delegate* unmanaged[Stdcall]<IntPtr, byte, byte, int>)WinRtInterop.Method(identity, 14))(identity, 1, 0) >= 0;
            Version version = Version.TryParse(softwareVersion, out Version? parsed) ? parsed : new Version(2, 0, 0);
            isComplete = isComplete && ((delegate* unmanaged[Stdcall]<IntPtr, byte, byte, byte, byte, int>)WinRtInterop.Method(identity, 16))(
                identity, (byte)(version.Major & 0x7F), (byte)(version.Minor & 0x7F), (byte)(Math.Max(0, version.Build) & 0x7F), 0) >= 0;

            isComplete = isComplete
                && WinRtInterop.PutByte(block, 8, 0)
                && WinRtInterop.PutString(block, 10, PublicName)
                && WinRtInterop.PutByte(block, 12, 1)
                && WinRtInterop.PutInt32(block, 14, BidirectionalBlock)
                && WinRtInterop.PutInt32(block, 16, BidirectionalBlock)
                && WinRtInterop.PutObject(block, 20, group)
                && WinRtInterop.PutByte(block, 22, 1)
                && WinRtInterop.PutByte(block, 25, CapabilityInquiry.CurrentVersion);
            if (!isComplete)
            {
                return IntPtr.Zero;
            }

            IntPtr name = WinRtInterop.CreateString(PublicName);
            IntPtr description = WinRtInterop.CreateString("Digital Audio Workstation");
            IntPtr maker = WinRtInterop.CreateString(Manufacturer);
            IntPtr created = IntPtr.Zero;
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)WinRtInterop.Method(factory, WinRtInterop.FirstSlot))(factory, name, description, maker, information, &created);
            WinRtInterop.DeleteString(name);
            WinRtInterop.DeleteString(description);
            WinRtInterop.DeleteString(maker);
            config = created == IntPtr.Zero ? IntPtr.Zero : WinRtInterop.As(created, virtualConfig);
            if (config == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            // Funktionsblöcke sind eine gewöhnliche WinRT-Liste (IVector): Anhängen liegt auf Platz 13.
            IntPtr blocks = WinRtInterop.GetObject(config, 21);
            isComplete = blocks != IntPtr.Zero && WinRtInterop.PutObject(config, 16, identity) && WinRtInterop.PutObject(blocks, 13, block);
            WinRtInterop.Release(blocks);
            if (!isComplete)
            {
                WinRtInterop.Release(config);
                config = IntPtr.Zero;
            }

            return config;
        }
        finally
        {
            WinRtInterop.Release(information);
            WinRtInterop.Release(identity);
            WinRtInterop.Release(block);
            WinRtInterop.Release(group);
            WinRtInterop.Release(factory);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnPacketReceived(IntPtr instance, IntPtr sender, IntPtr arguments)
    {
        try
        {
            if (NativeCallback.Target<Connection>(instance).Received is { } received)
            {
                uint* words = stackalloc uint[UniversalMidiPacket.MaximumWords];
                byte count = 0;
                if (((delegate* unmanaged[Stdcall]<IntPtr, uint*, uint*, uint*, uint*, byte*, int>)WinRtInterop.Method(arguments, 11))(arguments, words, words + 1, words + 2, words + 3, &count) >= 0
                    && count is > 0 and <= UniversalMidiPacket.MaximumWords)
                {
                    received(new ReadOnlySpan<uint>(words, count));
                }
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Ein Fehler darf nicht in den Windows-Dienst durchschlagen.
            Debug.WriteLine(exception);
        }

        return 0;
    }
}
