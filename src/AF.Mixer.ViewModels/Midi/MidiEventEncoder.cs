using AF.Mixer.Dsp;
using AF.Mixer.Midi;

namespace AF.Mixer.ViewModels.Midi;

/// <summary>Macht aus den Ereignissen einer Spur MIDI-2.0-Pakete in voller Auflösung (für MIDI-Ausgänge und Clip-Dateien).</summary>
public static class MidiEventEncoder
{
    /// <summary>Höchstzahl der Pakete je Ereignis.</summary>
    public const int MaximumPackets = 2;

    /// <summary>Bereich des Tonhöhenrads einzelner Noten in Halbtönen (Vorgabe der MIDI-2.0-Spezifikation).</summary>
    public const double PerNoteBendSemitones = 48.0;

    /// <summary>Wandelt ein Ereignis; liefert die Zahl der Pakete (0 = ohne Entsprechung).</summary>
    public static int Encode(in MidiEvent midiEvent, int channel, int group, Span<UniversalMidiPacket> packets)
    {
        int note = midiEvent.NoteNumber & 0x7F;
        double value = midiEvent.Velocity;
        switch (midiEvent.EventType)
        {
            case MidiEventType.NoteOn when midiEvent.Velocity > 0f:
                packets[0] = UniversalMidiPacket.NoteOn(channel, note, MidiScaling.FromUnit16(value), group: group);
                return 1;
            case MidiEventType.NoteOn or MidiEventType.NoteOff:
                packets[0] = UniversalMidiPacket.NoteOff(channel, note, value > 0.0 ? MidiScaling.FromUnit16(value) : (ushort)0x8000, group);
                return 1;
            case MidiEventType.AllNotesOff:
                packets[0] = UniversalMidiPacket.ControlChange(channel, 123, 0, group);
                packets[1] = UniversalMidiPacket.ControlChange(channel, 64, 0, group);
                return 2;
            case MidiEventType.PitchBend:
                packets[0] = UniversalMidiPacket.PitchBend(channel, MidiScaling.FromBipolar32(value), group);
                return 1;
            case MidiEventType.ChannelPressure:
                packets[0] = UniversalMidiPacket.ChannelPressure(channel, MidiScaling.FromUnit32(value), group);
                return 1;
            case MidiEventType.PolyPressure:
                packets[0] = UniversalMidiPacket.PolyPressure(channel, note, MidiScaling.FromUnit32(value), group);
                return 1;
            case MidiEventType.NotePitch:
                packets[0] = UniversalMidiPacket.PerNotePitchBend(channel, note, MidiScaling.FromBipolar32(value / PerNoteBendSemitones), group);
                return 1;
            case MidiEventType.NoteTimbre:
                packets[0] = UniversalMidiPacket.RegisteredPerNoteController(channel, note, PerNoteControllers.Brightness, value < 0.0 ? 0x8000_0000u : MidiScaling.FromUnit32(value), group);
                return 1;
            case MidiEventType.NoteVolume:
                packets[0] = UniversalMidiPacket.RegisteredPerNoteController(channel, note, PerNoteControllers.Expression, MidiScaling.FromUnit32(value), group);
                return 1;
            case MidiEventType.NotePan:
                packets[0] = UniversalMidiPacket.RegisteredPerNoteController(channel, note, PerNoteControllers.Pan, MidiScaling.FromBipolar32(value), group);
                return 1;
            default:
                if (ControllerOf(midiEvent) is not int controller)
                {
                    return 0;
                }

                packets[0] = UniversalMidiPacket.ControlChange(channel, controller, MidiScaling.FromUnit32(value), group);
                return 1;
        }
    }

    /// <summary>Controller-Nummer eines Reglerereignisses; null bei anderen Ereignissen.</summary>
    public static int? ControllerOf(in MidiEvent midiEvent) => midiEvent.EventType switch
    {
        MidiEventType.ModulationWheel => 1,
        MidiEventType.Breath => 2,
        MidiEventType.Expression => 11,
        MidiEventType.SustainPedal => 64,
        MidiEventType.SostenutoPedal => 66,
        MidiEventType.SoftPedal => 67,
        MidiEventType.Slide => 74,
        MidiEventType.ControlChange => midiEvent.NoteNumber & 0x7F,
        _ => null,
    };
}
