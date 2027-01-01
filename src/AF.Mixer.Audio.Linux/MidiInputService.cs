using AF.Mixer.ViewModels.Services;
using static AF.Mixer.Audio.Linux.AlsaInterop;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Hört auf alle MIDI-Eingänge über den Sequencer von ALSA. Andere Programme können dieselben Geräte gleichzeitig nutzen;
/// belegt ist hier nie eines.
/// </summary>
public sealed unsafe class MidiInputService : IMidiInputService
{
    private const int PollTimeoutMilliseconds = 200;
    private const short PollIn = 1;
    private const int MaximumDescriptors = 8;

    private AlsaSequencer? _sequencer;
    private Thread? _thread;
    private volatile bool _isStopping;
    private Dictionary<(int Client, int Port), string> _names = [];

    /// <inheritdoc />
    public event EventHandler<MidiInputMessage>? MessageReceived;

    /// <inheritdoc />
    public IReadOnlyList<string> OpenDeviceNames { get; private set; } = [];

    /// <inheritdoc />
    public IReadOnlyList<string> RefreshAndOpenAllDevices()
    {
        close();
        if (AlsaSequencer.TryOpen(isInput: true) is not { } sequencer)
        {
            return OpenDeviceNames;
        }

        _sequencer = sequencer;
        Dictionary<(int, int), string> names = [];
        foreach (SequencerPort port in sequencer.Ports(isSending: true))
        {
            if (snd_seq_connect_from(sequencer.Handle, sequencer.OwnPort, port.Client, port.Port) >= 0)
            {
                names[(port.Client, port.Port)] = port.Name;
            }
        }

        _names = names;
        OpenDeviceNames = [.. names.Values];
        _isStopping = false;
        _thread = new Thread(() => listen(sequencer)) { IsBackground = true, Name = "AF.MIXER MIDI", Priority = ThreadPriority.Highest };
        _thread.Start();
        return OpenDeviceNames;
    }

    /// <inheritdoc />
    public void Dispose() => close();

    private void close()
    {
        _isStopping = true;
        _thread?.Join();
        _thread = null;
        _sequencer?.Dispose();
        _sequencer = null;
        OpenDeviceNames = [];
    }

    private void listen(AlsaSequencer sequencer)
    {
        nint priority = Engine.Graph.RealtimeThreadPriority.Enter();
        PollDescriptor* descriptors = stackalloc PollDescriptor[MaximumDescriptors];
        int descriptorCount = snd_seq_poll_descriptors(sequencer.Handle, descriptors, MaximumDescriptors, PollIn);
        while (!_isStopping)
        {
            _ = poll(descriptors, (nuint)descriptorCount, PollTimeoutMilliseconds);
            while (!_isStopping && snd_seq_event_input(sequencer.Handle, out SequencerEvent* received) >= 0 && received is not null)
            {
                if (translate(*received) is { } message)
                {
                    MessageReceived?.Invoke(this, message);
                }
            }
        }

        Engine.Graph.RealtimeThreadPriority.Leave(priority);
    }

    // Ereignisarten des Sequencers zurück in die Bytes der MIDI-Nachricht; ausgewertet wird wie unter Windows.
    private MidiInputMessage? translate(in SequencerEvent received)
    {
        string deviceName = _names.GetValueOrDefault((received.SourceClient, received.SourcePort), string.Empty);
        int bend = received.Value + 8_192;
        return received.Type switch
        {
            6 => MidiMessageParser.Parse(0x90, received.Note, received.Velocity, received.Channel, deviceName),
            7 => MidiMessageParser.Parse(0x80, received.Note, received.Velocity, received.Channel, deviceName),
            8 => MidiMessageParser.Parse(0xA0, received.Note, received.Velocity, received.Channel, deviceName),
            10 => MidiMessageParser.Parse(0xB0, (int)received.Parameter & 0x7F, received.Value & 0x7F, received.Channel, deviceName),
            12 => MidiMessageParser.Parse(0xD0, received.Value & 0x7F, 0, received.Channel, deviceName),
            13 => MidiMessageParser.Parse(0xE0, bend & 0x7F, (bend >> 7) & 0x7F, received.Channel, deviceName),
            _ => null,
        };
    }
}
