using AF.Mixer.ViewModels.Services;
using NAudio;
using NAudio.Midi;

namespace AF.Mixer.Audio;

/// <summary>
/// Öffnet alle MIDI-Eingänge über NAudio (Windows-Multimedia-MIDI) und meldet Noten.
/// Ausgewertet wird die rohe MIDI-Nachricht – unabhängig vom Kanal, damit jedes Keyboard sofort spielt; der Kanal
/// wird mitgeliefert, damit MPE-Controller jeder Note ihr eigenes Tonhöhenrad und ihren eigenen Druck geben können.
/// Ein Note-On mit Anschlagstärke 0 gilt nach MIDI-Standard als Loslassen.
/// </summary>
public sealed class MidiInputService : IMidiInputService
{
    private const int NoteOffStatus = 0x80;
    private const int NoteOnStatus = 0x90;
    private const int PolyPressureStatus = 0xA0;
    private const int ControlChangeStatus = 0xB0;
    private const int ChannelPressureStatus = 0xD0;
    private const int PitchBendStatus = 0xE0;
    private const int ModulationWheelController = 1;
    private const int BreathController = 2;
    private const int ExpressionController = 11;
    private const int SlideController = 74;
    private const int ChannelMask = 0x0F;
    private const int SustainPedalController = 64;
    private const int SostenutoPedalController = 66;
    private const int SoftPedalController = 67;
    private const int StatusTypeMask = 0xF0;
    private const int DataByteMask = 0x7F;
    private const double MaximumMidiVelocity = 127.0;

    private readonly List<MidiIn> _openInputs = [];
    private readonly List<string> _openDeviceNames = [];

    /// <inheritdoc />
    public event EventHandler<MidiInputMessage>? MessageReceived;

    /// <inheritdoc />
    public IReadOnlyList<string> OpenDeviceNames => [.. _openDeviceNames];

    /// <inheritdoc />
    public IReadOnlyList<string> RefreshAndOpenAllDevices()
    {
        CloseAllInputs();
        for (int deviceIndex = 0; deviceIndex < MidiIn.NumberOfDevices; deviceIndex++)
        {
            try
            {
                string deviceName = MidiIn.DeviceInfo(deviceIndex).ProductName;
                MidiIn midiInput = new(deviceIndex);
                midiInput.MessageReceived += OnMidiMessageReceived;
                midiInput.Start();
                _openInputs.Add(midiInput);
                _openDeviceNames.Add(deviceName);
            }
            catch (MmException)
            {
                // Gerät ist von einer anderen Anwendung belegt – überspringen, die übrigen funktionieren weiter.
            }
        }

        return [.. _openDeviceNames];
    }

    /// <inheritdoc />
    public void Dispose() => CloseAllInputs();

    private void CloseAllInputs()
    {
        foreach (MidiIn midiInput in _openInputs)
        {
            midiInput.MessageReceived -= OnMidiMessageReceived;
            try
            {
                midiInput.Stop();
            }
            catch (MmException)
            {
                // Beim Schließen ignorieren: Das Gerät wurde eventuell schon abgezogen.
            }

            midiInput.Dispose();
        }

        _openInputs.Clear();
        _openDeviceNames.Clear();
    }

    private void OnMidiMessageReceived(object? sender, MidiInMessageEventArgs messageEventArguments)
    {
        string deviceName = sender is MidiIn midiInput && _openInputs.IndexOf(midiInput) is int inputIndex and >= 0 && inputIndex < _openDeviceNames.Count
            ? _openDeviceNames[inputIndex]
            : string.Empty;
        int rawMessage = messageEventArguments.RawMessage;
        int statusType = rawMessage & StatusTypeMask;
        int noteNumber = (rawMessage >> 8) & DataByteMask;
        int velocityValue = (rawMessage >> 16) & DataByteMask;
        int channel = rawMessage & ChannelMask;
        MidiInputMessage? message = ParseMessage(statusType, noteNumber, velocityValue, channel, deviceName);
        if (message is MidiInputMessage parsed)
        {
            MessageReceived?.Invoke(this, parsed);
        }
    }

    /// <summary>Übersetzt die Bytes einer MIDI-Nachricht (Status ohne Kanal, zwei Datenbytes).</summary>
    internal static MidiInputMessage? ParseMessage(int statusType, int data1, int data2, int channel, string deviceName)
    {
        double value = data2 / MaximumMidiVelocity;
        return statusType switch
        {
            NoteOnStatus when data2 > 0 => new MidiInputMessage(MidiInputMessageKind.NoteOn, data1, value, deviceName, channel),
            NoteOffStatus or NoteOnStatus => new MidiInputMessage(MidiInputMessageKind.NoteOff, data1, 0.0, deviceName, channel),
            ControlChangeStatus when data1 == SustainPedalController => new MidiInputMessage(MidiInputMessageKind.SustainPedal, 0, value, deviceName, channel),
            ControlChangeStatus when data1 == SostenutoPedalController => new MidiInputMessage(MidiInputMessageKind.SostenutoPedal, 0, value, deviceName, channel),
            ControlChangeStatus when data1 == SoftPedalController => new MidiInputMessage(MidiInputMessageKind.SoftPedal, 0, value, deviceName, channel),
            ControlChangeStatus when data1 == ModulationWheelController => new MidiInputMessage(MidiInputMessageKind.ModulationWheel, 0, value, deviceName, channel),
            ControlChangeStatus when data1 == BreathController => new MidiInputMessage(MidiInputMessageKind.Breath, 0, value, deviceName, channel),
            ControlChangeStatus when data1 == ExpressionController => new MidiInputMessage(MidiInputMessageKind.Expression, 0, value, deviceName, channel),
            ControlChangeStatus when data1 == SlideController => new MidiInputMessage(MidiInputMessageKind.Slide, 0, value, deviceName, channel),
            ChannelPressureStatus => new MidiInputMessage(MidiInputMessageKind.ChannelPressure, 0, data1 / MaximumMidiVelocity, deviceName, channel),
            PolyPressureStatus => new MidiInputMessage(MidiInputMessageKind.PolyPressure, data1, value, deviceName, channel),
            ControlChangeStatus => new MidiInputMessage(MidiInputMessageKind.ControlChange, data1, value, deviceName, channel),
            PitchBendStatus => new MidiInputMessage(MidiInputMessageKind.PitchBend, 0, Math.Clamp((((data2 << 7) | data1) - 8192) / 8192.0, -1.0, 1.0), deviceName, channel),
            _ => null,
        };
    }
}
