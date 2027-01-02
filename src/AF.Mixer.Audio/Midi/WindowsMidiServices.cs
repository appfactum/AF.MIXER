using AF.Mixer.Midi;

namespace AF.Mixer.Audio.Midi;

/// <summary>Nimmt empfangene Wörter entgegen; sie gelten nur während des Aufrufs.</summary>
internal delegate void PacketsReceived(ReadOnlySpan<uint> words);

/// <summary>Ein Anschluss eines MIDI-Geräts an den Windows MIDI Services.</summary>
/// <param name="EndpointIdentifier">Kennung des Endpunkts.</param>
/// <param name="Name">Angezeigter Name.</param>
/// <param name="FirstGroup">Erste Gruppe 0 … 15.</param>
/// <param name="GroupCount">Zahl der Gruppen.</param>
/// <param name="IsInput">Das Gerät sendet hier an den Rechner.</param>
/// <param name="IsOutput">Das Gerät empfängt hier vom Rechner.</param>
/// <param name="IsMidi2">Das Gerät spricht MIDI 2.0.</param>
internal sealed record WindowsMidiPort(string EndpointIdentifier, string Name, int FirstGroup, int GroupCount, bool IsInput, bool IsOutput, bool IsMidi2);

/// <summary>
/// Windows MIDI Services (Windows.Devices.Midi2, ab Windows 11 25H2): MIDI 1.0 und 2.0 über eine gemeinsame Verbindung je
/// Endpunkt, mehrere Programme gleichzeitig. Die Kennungen und die Reihenfolge der Methoden stammen aus der
/// veröffentlichten Schnittstellenbeschreibung (github.com/microsoft/MIDI), deren Aufbau Microsoft festgeschrieben hat.
/// </summary>
internal sealed unsafe partial class WindowsMidiServices
{
    private const int FirstSupportedBuild = 26_200;
    private const string Namespace = "Windows.Devices.Midi2.";
    private const int LegacyMode = 1;
    private const int HybridMode = 2;
    private const int PacketFormat = 2;
    private const int StandardEndpoints = 3;
    private const int SortByName = 1;
    private const int DeviceReceives = 1;
    private const int DeviceSends = 2;

    private static readonly Guid apiStatics = Identifier("c0de", "ee0010000000");
    private static readonly Guid sessionStatics = Identifier("c0de", "ee0010009000");
    private static readonly Guid informationStatics = Identifier("c0de", "ee004000a000");
    private static readonly Guid watcherStatics = Identifier("c0de", "ee004000e000");
    private static readonly Guid rawConnection = new("8087b303-0519-31d1-31d1-000000000020");
    private static readonly Guid rawCallback = new("8087b303-0519-31d1-31d1-000000000010");
    private static readonly Lazy<WindowsMidiServices?> shared = new(static () => Task.Run(TryCreate).GetAwaiter().GetResult());

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Connection> _connections = [];
    private readonly IntPtr _session;
    private readonly IntPtr _information;
    private readonly IntPtr _watcher;

    private WindowsMidiServices(IntPtr session, IntPtr information, bool isHybrid)
    {
        _session = session;
        _information = information;
        IsHybrid = isHybrid;
        _watcher = StartWatcher();
    }

    /// <summary>Die Dienste dieses Rechners; null, wenn Windows sie nicht hat oder sie abgeschaltet sind.</summary>
    public static WindowsMidiServices? Shared => shared.Value;

    /// <summary>Geräte mit alten MIDI-1.0-Treibern sind nur über die Windows-Multimedia-Schnittstelle erreichbar.</summary>
    public bool IsHybrid { get; }

    /// <summary>Endpunkte kamen dazu, verschwanden oder haben ihre Angaben geändert (beliebiger Thread).</summary>
    public event EventHandler? EndpointsChanged;

    /// <summary>Alle Anschlüsse aller Geräte.</summary>
    public IReadOnlyList<WindowsMidiPort> FindPorts() => Task.Run(ReadPorts).GetAwaiter().GetResult();

    /// <summary>
    /// Öffnet einen Endpunkt zum Empfangen; <paramref name="received"/> bekommt die Wörter im Empfangs-Thread von Windows.
    /// </summary>
    public bool Listen(string endpointIdentifier, PacketsReceived received) => Task.Run(() =>
    {
        lock (_gate)
        {
            if (FindOrOpen(endpointIdentifier) is not { } connection)
            {
                return false;
            }

            connection.Received = received;
            return true;
        }
    }).GetAwaiter().GetResult();

    /// <summary>Beendet das Empfangen aller Endpunkte; die Verbindungen bleiben für Ausgänge bestehen.</summary>
    public void StopListening()
    {
        lock (_gate)
        {
            foreach (Connection connection in _connections.Values)
            {
                connection.Received = null;
            }
        }
    }

    /// <summary>Trennt Endpunkte, die es nicht mehr gibt.</summary>
    public void Forget(IReadOnlySet<string> presentEndpoints) => Task.Run(() =>
    {
        lock (_gate)
        {
            foreach (string gone in _connections.Keys.Where(identifier => !presentEndpoints.Contains(identifier)).ToArray())
            {
                disconnect(gone);
            }
        }
    }).GetAwaiter().GetResult();

    // Nur mit gehaltener Sperre aufrufen.
    private void disconnect(string endpointIdentifier)
    {
        if (!_connections.Remove(endpointIdentifier, out Connection? connection))
        {
            return;
        }

        connection.Received = null;
        ((delegate* unmanaged[Stdcall]<IntPtr, Guid, int>)WinRtInterop.Method(_session, 12))(_session, connection.Identifier);
        WinRtInterop.Release(connection.Raw);
        WinRtInterop.Release(connection.Instance);
    }

    /// <summary>Sendet vollständige Pakete sofort oder zum Zeitpunkt <paramref name="dueTimestamp"/>; false, wenn der Endpunkt nicht erreichbar ist.</summary>
    public bool Send(string endpointIdentifier, ReadOnlySpan<uint> words, long dueTimestamp)
    {
        Connection? connection;
        lock (_gate)
        {
            _connections.TryGetValue(endpointIdentifier, out connection);
        }

        connection ??= Task.Run(() =>
        {
            lock (_gate)
            {
                return FindOrOpen(endpointIdentifier);
            }
        }).GetAwaiter().GetResult();
        if (connection is null)
        {
            return false;
        }

        lock (connection)
        {
            while (!words.IsEmpty)
            {
                // Große Nachrichten in Stücken, die Windows annimmt, aber immer an Paketgrenzen.
                int count = 0;
                while (count < words.Length)
                {
                    int packetWords = UniversalMidiPacket.WordCountOf(words[count]);
                    if (count + packetWords > Math.Min(words.Length, connection.MaximumWords))
                    {
                        break;
                    }

                    count += packetWords;
                }

                if (count == 0 || !SendPart(connection, words[..count], dueTimestamp))
                {
                    return false;
                }

                words = words[count..];
            }
        }

        return true;
    }

    private static Guid Identifier(string third, string last) => new("8087b303-0519-" + third + "-31d1-" + last);

    private static bool SendPart(Connection connection, ReadOnlySpan<uint> words, long dueTimestamp)
    {
        const int Attempts = 20;
        fixed (uint* pointer = words)
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                // Zeitstempel in derselben Zeitbasis wie Stopwatch, 0 = sofort. Ist der Puffer voll (lange Dumps), kurz warten und wiederholen.
                if (((delegate* unmanaged[Stdcall]<IntPtr, ulong, uint, uint*, int>)WinRtInterop.Method(connection.Raw, 5))(connection.Raw, (ulong)dueTimestamp, (uint)words.Length, pointer) >= 0)
                {
                    return true;
                }

                Thread.Sleep(5);
            }
        }

        return false;
    }

    private static WindowsMidiServices? TryCreate()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, FirstSupportedBuild))
        {
            return null;
        }

        IntPtr api = IntPtr.Zero;
        IntPtr sessions = IntPtr.Zero;
        try
        {
            api = WinRtInterop.GetStatics(Namespace + "MidiApi", apiStatics);
            if (api == IntPtr.Zero || WinRtInterop.GetByte(api, WinRtInterop.FirstSlot) == 0)
            {
                return null;
            }

            int mode = WinRtInterop.GetInt32(api, WinRtInterop.FirstSlot + 1);
            sessions = WinRtInterop.GetStatics(Namespace + "MidiSession", sessionStatics);
            IntPtr information = WinRtInterop.GetStatics(Namespace + "Enumeration.MidiEndpointDeviceInformation", informationStatics);
            if (mode == LegacyMode || sessions == IntPtr.Zero || information == IntPtr.Zero)
            {
                WinRtInterop.Release(information);
                return null;
            }

            IntPtr session = WinRtInterop.GetObject(sessions, WinRtInterop.FirstSlot, "AF.MIXER");
            return session == IntPtr.Zero ? null : new WindowsMidiServices(session, information, mode == HybridMode);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or COMException)
        {
            return null;
        }
        finally
        {
            WinRtInterop.Release(api);
            WinRtInterop.Release(sessions);
        }
    }

    private List<WindowsMidiPort> ReadPorts()
    {
        List<WindowsMidiPort> ports = [];
        foreach (IntPtr endpoint in findEndpoints(StandardEndpoints))
        {
            // Die Seite des virtuellen Anschlusses, die andere Programme sehen, ist für AF.MIXER selbst kein Gerät.
            if (!isOwnClientEndpoint(endpoint))
            {
                AddPorts(ports, endpoint);
            }

            WinRtInterop.Release(endpoint);
        }

        if (Volatile.Read(ref _virtualEndpoint) is { Length: > 0 } virtualEndpoint)
        {
            ports.Add(new WindowsMidiPort(virtualEndpoint, VirtualPortName, 0, 1, IsInput: true, IsOutput: true, IsMidi2: true));
        }

        return ports;
    }

    // Die Endpunkte gibt der Aufrufer frei.
    private List<IntPtr> findEndpoints(int filter)
    {
        IntPtr vector = IntPtr.Zero;
        if (((delegate* unmanaged[Stdcall]<IntPtr, int, int, IntPtr*, int>)WinRtInterop.Method(_information, 9))(_information, SortByName, filter, &vector) < 0)
        {
            return [];
        }

        List<IntPtr> endpoints = WinRtInterop.ReadVector(vector);
        WinRtInterop.Release(vector);
        return endpoints;
    }

    private static void AddPorts(List<WindowsMidiPort> ports, IntPtr endpoint)
    {
        string identifier = WinRtInterop.GetString(endpoint, 6);
        string name = WinRtInterop.GetString(endpoint, 7);
        IntPtr declared = WinRtInterop.GetObject(endpoint, 11);
        IntPtr transport = WinRtInterop.GetObject(endpoint, 21);
        bool isMidi2 = WinRtInterop.GetInt32(transport, 21) == PacketFormat && WinRtInterop.GetByte(declared, 13) != 0;
        WinRtInterop.Release(declared);
        WinRtInterop.Release(transport);

        List<(string Name, int Direction, int FirstGroup, int GroupCount)> blocks = ReadBlocks(WinRtInterop.GetObject(endpoint, 17), isFunctionBlock: true);
        if (blocks.Count == 0)
        {
            blocks = ReadBlocks(WinRtInterop.GetObject(endpoint, 19), isFunctionBlock: false);
        }

        if (blocks.Count == 0)
        {
            blocks.Add((string.Empty, 0, 0, 1));
        }

        // Hat eine Richtung nur einen Anschluss, genügt der Name des Geräts.
        int inputCount = blocks.Count(block => block.Direction is 0 or 3 || (block.Direction & DeviceSends) != 0);
        int outputCount = blocks.Count(block => block.Direction is 0 or 3 || (block.Direction & DeviceReceives) != 0);
        foreach ((string blockName, int direction, int firstGroup, int groupCount) in blocks)
        {
            bool isInput = direction is 0 or 3 || (direction & DeviceSends) != 0;
            bool isOutput = direction is 0 or 3 || (direction & DeviceReceives) != 0;
            bool isOnly = (!isInput || inputCount == 1) && (!isOutput || outputCount == 1);
            string portName = isOnly ? name : name + " · " + (blockName.Length > 0 && blockName != name ? blockName : (firstGroup + 1).ToString(CultureInfo.InvariantCulture));
            ports.Add(new WindowsMidiPort(identifier, portName, firstGroup, groupCount, isInput, isOutput, isMidi2));
        }
    }

    private static List<(string Name, int Direction, int FirstGroup, int GroupCount)> ReadBlocks(IntPtr vector, bool isFunctionBlock)
    {
        List<(string, int, int, int)> blocks = [];
        foreach (IntPtr block in WinRtInterop.ReadVector(vector))
        {
            if (!isFunctionBlock || WinRtInterop.GetByte(block, 11) != 0)
            {
                IntPtr group = WinRtInterop.GetObject(block, isFunctionBlock ? 19 : 10);
                int firstGroup = WinRtInterop.GetByte(group, 6);
                WinRtInterop.Release(group);
                blocks.Add((
                    WinRtInterop.GetString(block, isFunctionBlock ? 9 : 7),
                    WinRtInterop.GetInt32(block, isFunctionBlock ? 13 : 8),
                    firstGroup,
                    Math.Max(1, (int)WinRtInterop.GetByte(block, isFunctionBlock ? 21 : 11))));
            }

            WinRtInterop.Release(block);
        }

        WinRtInterop.Release(vector);
        return blocks;
    }

    // Nur mit gehaltener Sperre aufrufen.
    private Connection? FindOrOpen(string endpointIdentifier)
    {
        if (_connections.TryGetValue(endpointIdentifier, out Connection? existing))
        {
            return existing;
        }

        IntPtr instance = WinRtInterop.GetObject(_session, 10, endpointIdentifier);
        IntPtr raw = WinRtInterop.Query(instance, rawConnection);
        if (raw == IntPtr.Zero)
        {
            WinRtInterop.Release(instance);
            return null;
        }

        Connection connection = new(instance, raw);
        connection.Callback = new NativeCallback(connection, rawCallback, (delegate* unmanaged[Stdcall]<IntPtr, Guid, Guid, ulong, uint, uint*, int>)&OnMessagesReceived);

        // Den Rückruf setzt man vor dem Öffnen: danach nimmt Windows ihn nicht mehr an.
        bool isReady = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)WinRtInterop.Method(raw, 6))(raw, connection.Callback.Pointer) >= 0
            && WinRtInterop.GetByte(instance, 8) != 0;
        if (!isReady)
        {
            WinRtInterop.Release(raw);
            WinRtInterop.Release(instance);
            return null;
        }

        connection.ReadIdentifier();
        _connections[endpointIdentifier] = connection;
        return connection;
    }

    private IntPtr StartWatcher()
    {
        IntPtr statics = WinRtInterop.GetStatics(Namespace + "Enumeration.MidiEndpointDeviceWatcher", watcherStatics);
        if (statics == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr watcher = IntPtr.Zero;
        _ = ((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, int>)WinRtInterop.Method(statics, 7))(statics, StandardEndpoints, &watcher);
        WinRtInterop.Release(statics);
        if (watcher == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        NativeCallback changed = new(this, Guid.Empty, (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)&OnEndpointChanged);
        foreach (int addSlot in (ReadOnlySpan<int>)[10, 12, 14])
        {
            // Dazugekommen, verschwunden, geändert.
            long token = 0;
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, long*, int>)WinRtInterop.Method(watcher, addSlot))(watcher, changed.Pointer, &token);
        }

        WinRtInterop.Call(watcher, 6);
        return watcher;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnMessagesReceived(IntPtr instance, Guid session, Guid connection, ulong timestamp, uint wordCount, uint* words)
    {
        try
        {
            if (NativeCallback.Target<Connection>(instance).Received is { } received)
            {
                received(new ReadOnlySpan<uint>(words, (int)wordCount));
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Ein Fehler darf nicht in den Windows-Dienst durchschlagen.
            Debug.WriteLine(exception);
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnEndpointChanged(IntPtr instance, IntPtr sender, IntPtr arguments)
    {
        WindowsMidiServices services = NativeCallback.Target<WindowsMidiServices>(instance);
        ThreadPool.UnsafeQueueUserWorkItem(static state => state.EndpointsChanged?.Invoke(state, EventArgs.Empty), services, preferLocal: false);
        return 0;
    }

    private sealed class Connection(IntPtr instance, IntPtr raw)
    {
        private PacketsReceived? _received;

        public IntPtr Instance { get; } = instance;

        public IntPtr Raw { get; } = raw;

        public Guid Identifier { get; private set; }

        public int MaximumWords { get; } = Math.Max(4, (int)((delegate* unmanaged[Stdcall]<IntPtr, uint>)WinRtInterop.Method(raw, 3))(raw));

        public NativeCallback? Callback { get; set; }

        // Die Kennung der Verbindung, die zum Trennen nötig ist.
        public void ReadIdentifier()
        {
            IntPtr source = WinRtInterop.Query(Instance, WindowsMidiServices.Identifier("c0de", "cc001000f030"));
            Identifier = WinRtInterop.GetGuid(source, 12);
            WinRtInterop.Release(source);
        }

        public PacketsReceived? Received
        {
            get => Volatile.Read(ref _received);
            set => Volatile.Write(ref _received, value);
        }
    }
}
