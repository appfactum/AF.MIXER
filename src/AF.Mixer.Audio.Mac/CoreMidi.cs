namespace AF.Mixer.Audio.Mac;

/// <summary>Zugang zu Core MIDI.</summary>
internal static unsafe partial class CoreMidi
{
    private const string Library = "/System/Library/Frameworks/CoreMIDI.framework/CoreMIDI";

    /// <summary>Bytes vor der Nachricht: Anzahl der Pakete (4), Zeit (8), Länge (2).</summary>
    public const int HeaderByteCount = 14;

    private static readonly Lazy<uint> s_client = new(createClient);

    /// <summary>Anmeldung des Programms; 0, wenn Core MIDI nicht läuft.</summary>
    public static uint Client => s_client.Value;

    /// <summary>Anzeigename eines Anschlusses.</summary>
    public static string NameOf(uint endpoint)
    {
        nint property = CoreFoundation.NewString("displayName");
        nint name = 0;
        int status = MIDIObjectGetStringProperty(endpoint, property, &name);
        CoreFoundation.Release(property);
        return status == 0 ? CoreFoundation.TakeText(name) : string.Empty;
    }

    /// <summary>Quellen (Tastaturen, Controller) mit Namen.</summary>
    public static IReadOnlyList<(uint Endpoint, string Name)> Sources()
        => Client == 0 ? [] : [.. Enumerable.Range(0, (int)MIDIGetNumberOfSources()).Select(index => MIDIGetSource((nuint)index)).Select(endpoint => (endpoint, NameOf(endpoint)))];

    /// <summary>Ziele (Controller mit Rückmeldung, Klangerzeuger) mit Namen.</summary>
    public static IReadOnlyList<(uint Endpoint, string Name)> Destinations()
        => Client == 0 ? [] : [.. Enumerable.Range(0, (int)MIDIGetNumberOfDestinations()).Select(index => MIDIGetDestination((nuint)index)).Select(endpoint => (endpoint, NameOf(endpoint)))];

    /// <summary>Schreibt eine Nachricht als Paketliste (ein Paket, sofort zu senden).</summary>
    /// <param name="message">Bytes der Nachricht.</param>
    /// <param name="target">Mindestens <see cref="HeaderByteCount"/> Bytes mehr als die Nachricht.</param>
    public static void WritePacket(ReadOnlySpan<byte> message, Span<byte> target)
    {
        target[..HeaderByteCount].Clear();
        target[0] = 1;
        _ = BitConverter.TryWriteBytes(target[12..], (ushort)message.Length);
        message.CopyTo(target[HeaderByteCount..]);
    }

    /// <summary>Zerlegt eine Paketliste in kurze Nachrichten (Status, zwei Datenbytes); systemexklusive werden übergangen.</summary>
    public static void ReadPackets(byte* list, Action<int, int, int> onMessage)
    {
        uint packetCount = *(uint*)list;
        byte* packet = list + 4;
        for (uint packetIndex = 0; packetIndex < packetCount; packetIndex++)
        {
            // Aufbau eines Pakets: 8 Bytes Zeit, 2 Bytes Länge, Daten.
            int length = Unsafe.ReadUnaligned<ushort>(packet + 8);
            byte* data = packet + 10;
            ReadMessages(new ReadOnlySpan<byte>(data, length), onMessage);
            packet = data + length;
            if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
            {
                packet = (byte*)(((nint)packet + 3) & ~3);
            }
        }
    }

    /// <summary>Zerlegt die Daten eines Pakets; es kann mehrere Nachrichten enthalten.</summary>
    internal static void ReadMessages(ReadOnlySpan<byte> data, Action<int, int, int> onMessage)
    {
        int position = 0;
        while (position < data.Length)
        {
            int status = data[position];
            if (status < 0x80)
            {
                // Fortsetzung einer systemexklusiven Nachricht.
                position++;
                continue;
            }

            if (status >= 0xF0)
            {
                position++;
                while (position < data.Length && data[position] < 0x80)
                {
                    position++;
                }

                continue;
            }

            int dataLength = (status & 0xF0) is 0xC0 or 0xD0 ? 1 : 2;
            if (position + dataLength >= data.Length)
            {
                return;
            }

            onMessage(status, data[position + 1], dataLength == 2 ? data[position + 2] : 0);
            position += dataLength + 1;
        }
    }

    /// <summary>Legt eine virtuelle Quelle an (für Tests); 0, wenn es nicht geht.</summary>
    internal static uint CreateVirtualSource(string name)
    {
        nint text = CoreFoundation.NewString(name);
        uint endpoint = 0;
        int status = MIDISourceCreate(Client, text, &endpoint);
        CoreFoundation.Release(text);
        return status == 0 ? endpoint : 0;
    }

    /// <summary>Legt ein virtuelles Ziel an (für Tests); 0, wenn es nicht geht.</summary>
    internal static uint CreateVirtualDestination(string name, delegate* unmanaged<byte*, nint, nint, void> reader)
    {
        nint text = CoreFoundation.NewString(name);
        uint endpoint = 0;
        int status = MIDIDestinationCreate(Client, text, reader, 0, &endpoint);
        CoreFoundation.Release(text);
        return status == 0 ? endpoint : 0;
    }

    private static uint createClient()
    {
        nint name = CoreFoundation.NewString("AF.MIXER");
        uint client = 0;
        int status = MIDIClientCreate(name, 0, 0, &client);
        CoreFoundation.Release(name);
        if (status != 0)
        {
            Model.DiagnosticsLog.Write("midi: " + CoreAudio.ErrorText(status));
        }

        return status == 0 ? client : 0;
    }

    [LibraryImport(Library)]
    private static partial int MIDIClientCreate(nint name, nint notification, nint context, uint* client);

    /// <summary>Legt einen Eingang an.</summary>
    [LibraryImport(Library)]
    public static partial int MIDIInputPortCreate(uint client, nint name, delegate* unmanaged<byte*, nint, nint, void> reader, nint context, uint* port);

    /// <summary>Legt einen Ausgang an.</summary>
    [LibraryImport(Library)]
    public static partial int MIDIOutputPortCreate(uint client, nint name, uint* port);

    /// <summary>Entfernt einen Anschluss.</summary>
    [LibraryImport(Library)]
    public static partial int MIDIPortDispose(uint port);

    /// <summary>Hört auf eine Quelle.</summary>
    [LibraryImport(Library)]
    public static partial int MIDIPortConnectSource(uint port, uint source, nint context);

    /// <summary>Sendet eine Paketliste an ein Ziel.</summary>
    [LibraryImport(Library)]
    public static partial int MIDISend(uint port, uint destination, byte* packets);

    [LibraryImport(Library)]
    private static partial int MIDISourceCreate(uint client, nint name, uint* endpoint);

    [LibraryImport(Library)]
    private static partial int MIDIDestinationCreate(uint client, nint name, delegate* unmanaged<byte*, nint, nint, void> reader, nint context, uint* endpoint);

    /// <summary>Verteilt Nachrichten einer virtuellen Quelle (für Tests).</summary>
    [LibraryImport(Library)]
    public static partial int MIDIReceived(uint source, byte* packets);

    /// <summary>Entfernt eine virtuelle Quelle oder ein virtuelles Ziel.</summary>
    [LibraryImport(Library)]
    public static partial int MIDIEndpointDispose(uint endpoint);

    [LibraryImport(Library)]
    private static partial nuint MIDIGetNumberOfSources();

    [LibraryImport(Library)]
    private static partial uint MIDIGetSource(nuint index);

    [LibraryImport(Library)]
    private static partial nuint MIDIGetNumberOfDestinations();

    [LibraryImport(Library)]
    private static partial uint MIDIGetDestination(nuint index);

    [LibraryImport(Library)]
    private static partial int MIDIObjectGetStringProperty(uint subject, nint property, nint* text);
}
