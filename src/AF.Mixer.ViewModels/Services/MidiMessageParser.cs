namespace AF.Mixer.ViewModels.Services;

/// <summary>Wertet MIDI-Nachrichten aus, gleich für alle Betriebssysteme.</summary>
public static class MidiMessageParser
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
    private const int SustainPedalController = 64;
    private const int SostenutoPedalController = 66;
    private const int SoftPedalController = 67;
    private const double MaximumMidiVelocity = 127.0;

    /// <summary>Übersetzt die Bytes einer MIDI-Nachricht (Status ohne Kanal, zwei Datenbytes).</summary>
    public static MidiInputMessage? Parse(int statusType, int data1, int data2, int channel, string deviceName)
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
