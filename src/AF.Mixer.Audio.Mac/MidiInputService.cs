using System.Collections.Concurrent;
using AF.Mixer.ViewModels.Services;
using static AF.Mixer.Audio.Mac.CoreMidi;

namespace AF.Mixer.Audio.Mac;

/// <summary>Hört über Core MIDI auf alle MIDI-Eingänge. Andere Programme können dieselben Geräte gleichzeitig nutzen.</summary>
public sealed unsafe class MidiInputService : IMidiInputService
{
    private readonly ConcurrentDictionary<nint, string> _names = new();
    private GCHandle _self;
    private uint _port;

    /// <summary>
    /// Meldet das Programm an. Das gehört in den Hauptthread: Core MIDI erfährt von neuen Geräten über die
    /// Ereignisschleife des Threads, der sich zuerst meldet.
    /// </summary>
    public MidiInputService()
    {
        _self = GCHandle.Alloc(this);
        _ = Client;
    }

    /// <inheritdoc />
    public event EventHandler<MidiInputMessage>? MessageReceived;

    /// <inheritdoc />
    public IReadOnlyList<string> OpenDeviceNames { get; private set; } = [];

    /// <inheritdoc />
    public IReadOnlyList<string> RefreshAndOpenAllDevices()
    {
        close();
        if (Client == 0 || !_self.IsAllocated)
        {
            return OpenDeviceNames;
        }

        nint portName = CoreFoundation.NewString("AF.MIXER In");
        uint port = 0;
        int status = MIDIInputPortCreate(Client, portName, &onPackets, GCHandle.ToIntPtr(_self), &port);
        CoreFoundation.Release(portName);
        if (status != 0)
        {
            return OpenDeviceNames;
        }

        _port = port;
        List<string> names = [];
        foreach ((uint endpoint, string name) in Sources())
        {
            // Die Nummer der Quelle kommt mit jeder Nachricht zurück und führt zum Namen.
            _names[(nint)endpoint] = name;
            if (MIDIPortConnectSource(port, endpoint, (nint)endpoint) == 0)
            {
                names.Add(name);
            }
        }

        OpenDeviceNames = names;
        return OpenDeviceNames;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        close();
        if (_self.IsAllocated)
        {
            _self.Free();
        }
    }

    [UnmanagedCallersOnly]
    private static void onPackets(byte* packets, nint context, nint source)
    {
        if (GCHandle.FromIntPtr(context).Target is not MidiInputService service)
        {
            return;
        }

        string deviceName = service._names.GetValueOrDefault(source, string.Empty);
        ReadPackets(packets, (status, data1, data2) =>
        {
            if (MidiMessageParser.Parse(status & 0xF0, data1, data2, status & 0x0F, deviceName) is { } message)
            {
                service.MessageReceived?.Invoke(service, message);
            }
        });
    }

    private void close()
    {
        if (_port != 0)
        {
            _ = MIDIPortDispose(_port);
            _port = 0;
        }

        _names.Clear();
        OpenDeviceNames = [];
    }
}
