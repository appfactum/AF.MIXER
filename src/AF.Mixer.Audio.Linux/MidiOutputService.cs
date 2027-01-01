using AF.Mixer.ViewModels.Services;
using static AF.Mixer.Audio.Linux.AlsaInterop;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// MIDI-Ausgang über den Sequencer von ALSA für Rückmeldungen an Controller (Motorfader, Leuchttasten, Display).
/// Fehler beim Senden (Gerät abgezogen) bleiben ohne Folgen.
/// </summary>
public sealed unsafe class MidiOutputService : IMidiOutputService
{
    private const byte SendDirectly = 253;
    private const byte AllSubscribers = 254;
    private const byte VariableLength = 1 << 2;
    private const byte SystemExclusiveEvent = 130;

    private readonly Lock _gate = new();
    private AlsaSequencer? _sequencer;

    /// <inheritdoc />
    public IReadOnlyList<string> DeviceNames
    {
        get
        {
            using AlsaSequencer? sequencer = AlsaSequencer.TryOpen(isInput: false);
            return sequencer is null ? [] : [.. sequencer.Ports(isSending: false).Select(port => port.Name)];
        }
    }

    /// <inheritdoc />
    public string OpenDeviceName { get; private set; } = string.Empty;

    /// <inheritdoc />
    public bool Open(string deviceName)
    {
        Close();
        if (string.IsNullOrEmpty(deviceName) || AlsaSequencer.TryOpen(isInput: false) is not { } sequencer)
        {
            return false;
        }

        if (sequencer.Ports(isSending: false).FirstOrDefault(port => port.Name == deviceName) is not { } wanted
            || snd_seq_connect_to(sequencer.Handle, sequencer.OwnPort, wanted.Client, wanted.Port) < 0)
        {
            sequencer.Dispose();
            return false;
        }

        lock (_gate)
        {
            _sequencer = sequencer;
            OpenDeviceName = deviceName;
        }

        return true;
    }

    /// <inheritdoc />
    public void Close()
    {
        lock (_gate)
        {
            _sequencer?.Dispose();
            _sequencer = null;
            OpenDeviceName = string.Empty;
        }
    }

    /// <inheritdoc />
    public void SendShortMessage(int status, int data1, int data2)
    {
        lock (_gate)
        {
            if (_sequencer is { } sequencer)
            {
                Send(sequencer, status, data1, data2);
            }
        }
    }

    /// <summary>Schickt eine kurze Nachricht an alles, was mit dem Anschluss verbunden ist.</summary>
    internal static void Send(AlsaSequencer sequencer, int status, int data1, int data2)
    {
        SequencerEvent message = new() { Channel = (byte)(status & 0x0F) };
        switch (status & 0xF0)
        {
            case 0x80 or 0x90 or 0xA0:
                message.Type = (byte)((status & 0xF0) switch { 0x90 => 6, 0x80 => 7, _ => 8 });
                message.Note = (byte)(data1 & 0x7F);
                message.Velocity = (byte)(data2 & 0x7F);
                break;
            case 0xB0:
                message.Type = 10;
                message.Parameter = (uint)(data1 & 0x7F);
                message.Value = data2 & 0x7F;
                break;
            case 0xC0 or 0xD0:
                message.Type = (byte)((status & 0xF0) == 0xC0 ? 11 : 12);
                message.Value = data1 & 0x7F;
                break;
            case 0xE0:
                message.Type = 13;
                message.Value = (((data2 & 0x7F) << 7) | (data1 & 0x7F)) - 8_192;
                break;
            default:
                return;
        }

        send(sequencer, message);
    }

    /// <inheritdoc />
    public void SendSystemExclusive(byte[] message)
    {
        ArgumentNullException.ThrowIfNull(message);
        fixed (byte* bytes = message)
        {
            SequencerEvent systemExclusive = new() { Type = SystemExclusiveEvent, Flags = VariableLength, DataLength = (uint)message.Length };

            // Der Zeiger steht ohne Ausrichtung gleich hinter der Länge.
            Unsafe.WriteUnaligned((byte*)&systemExclusive + 20, (IntPtr)bytes);
            lock (_gate)
            {
                if (_sequencer is { } sequencer)
                {
                    send(sequencer, systemExclusive);
                }
            }
        }
    }

    /// <inheritdoc />
    public void Dispose() => Close();

    private static void send(AlsaSequencer sequencer, SequencerEvent message)
    {
        message.Queue = SendDirectly;
        message.SourcePort = (byte)sequencer.OwnPort;
        message.DestinationClient = AllSubscribers;
        message.DestinationPort = SendDirectly;
        _ = snd_seq_event_output_direct(sequencer.Handle, &message);
    }
}
