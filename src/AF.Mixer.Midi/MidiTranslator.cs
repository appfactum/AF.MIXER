namespace AF.Mixer.Midi;

/// <summary>
/// Übersetzt Kanalnachrichten von MIDI 1.0 nach MIDI 2.0 und zurück. Merkt sich je Gruppe und Kanal die Bankwahl und den
/// gewählten RPN/NRPN, damit aus mehreren MIDI-1.0-Nachrichten eine MIDI-2.0-Nachricht wird. Nicht thread-sicher: je
/// Richtung und Gerät ein Übersetzer.
/// </summary>
public sealed class MidiTranslator
{
    /// <summary>Höchstzahl der MIDI-1.0-Nachrichten aus einer MIDI-2.0-Nachricht.</summary>
    public const int MaximumMidi1Messages = 4;

    private const int Unselected = 0x3FFF;
    private readonly ChannelState[] _channels = new ChannelState[256];

    /// <summary>Erzeugt einen Übersetzer ohne Vorgeschichte.</summary>
    public MidiTranslator() => Reset();

    /// <summary>Vergisst Bankwahl und Reglerauswahl.</summary>
    public void Reset() => Array.Fill(_channels, new ChannelState { Parameter = Unselected, Bank = -1 });

    /// <summary>
    /// Übersetzt eine MIDI-1.0-Kanalnachricht (als Paket). False, wenn daraus (noch) keine MIDI-2.0-Nachricht wird, etwa
    /// bei der Bankwahl. Andere Nachrichtenarten kommen unverändert zurück.
    /// </summary>
    public bool TryToMidi2(in UniversalMidiPacket packet, out UniversalMidiPacket translated)
    {
        if (packet.MessageType != UmpMessageType.Midi1ChannelVoice)
        {
            translated = packet;
            return true;
        }

        int channel = packet.Channel;
        int group = packet.Group;
        int data1 = packet.Data1 & 0x7F;
        int data2 = packet.Data2 & 0x7F;
        ref ChannelState state = ref _channels[(group << 4) | channel];
        switch (packet.Status)
        {
            case 0x8:
                translated = UniversalMidiPacket.NoteOff(channel, data1, (ushort)MidiScaling.ScaleUp((uint)data2, 7, 16), group);
                return true;
            case 0x9 when data2 == 0:
                translated = UniversalMidiPacket.NoteOff(channel, data1, group: group);
                return true;
            case 0x9:
                translated = UniversalMidiPacket.NoteOn(channel, data1, (ushort)MidiScaling.ScaleUp((uint)data2, 7, 16), group: group);
                return true;
            case 0xA:
                translated = UniversalMidiPacket.PolyPressure(channel, data1, Up7(data2), group);
                return true;
            case 0xB:
                return TryTranslateController(ref state, channel, group, data1, data2, out translated);
            case 0xC:
                translated = UniversalMidiPacket.ProgramChange(channel, data1, state.Bank >= 0 ? state.Bank : null, group);
                return true;
            case 0xD:
                translated = UniversalMidiPacket.ChannelPressure(channel, Up7(data1), group);
                return true;
            case 0xE:
                translated = UniversalMidiPacket.PitchBend(channel, MidiScaling.ScaleUp((uint)(data1 | (data2 << 7)), 14, 32), group);
                return true;
            default:
                translated = default;
                return false;
        }
    }

    /// <summary>
    /// Übersetzt eine MIDI-2.0-Kanalnachricht in MIDI-1.0-Nachrichten (Status | Daten 1 &lt;&lt; 8 | Daten 2 &lt;&lt; 16, das Format
    /// der Windows-Multimedia-Schnittstelle). Liefert die Anzahl; 0, wenn es in MIDI 1.0 keine Entsprechung gibt (Regler
    /// einzelner Noten).
    /// </summary>
    public static int ToMidi1(in UniversalMidiPacket packet, Span<int> messages)
    {
        if (packet.MessageType is UmpMessageType.Midi1ChannelVoice or UmpMessageType.System)
        {
            messages[0] = Short(packet.StatusByte, packet.Data1, packet.Data2);
            return 1;
        }

        if (packet.MessageType != UmpMessageType.Midi2ChannelVoice)
        {
            return 0;
        }

        int channel = packet.Channel;
        int data1 = packet.Data1 & 0x7F;
        int value7 = (int)(packet.Word1 >> 25);
        switch ((Midi2Status)packet.Status)
        {
            case Midi2Status.NoteOff:
                messages[0] = Short(0x80 | channel, data1, value7);
                return 1;
            case Midi2Status.NoteOn:
                // Anschlag 0 hieße in MIDI 1.0 „Note aus“.
                messages[0] = Short(0x90 | channel, data1, Math.Max(1, value7));
                return 1;
            case Midi2Status.PolyPressure:
                messages[0] = Short(0xA0 | channel, data1, value7);
                return 1;
            case Midi2Status.ControlChange:
                messages[0] = Short(0xB0 | channel, data1, value7);
                return 1;
            case Midi2Status.ChannelPressure:
                messages[0] = Short(0xD0 | channel, value7, 0);
                return 1;
            case Midi2Status.PitchBend:
                int bend = (int)(packet.Word1 >> 18);
                messages[0] = Short(0xE0 | channel, bend & 0x7F, bend >> 7);
                return 1;
            case Midi2Status.ProgramChange:
                int count = 0;
                if ((packet.Word0 & 1) != 0)
                {
                    messages[count++] = Short(0xB0 | channel, 0, (int)((packet.Word1 >> 8) & 0x7F));
                    messages[count++] = Short(0xB0 | channel, 32, (int)(packet.Word1 & 0x7F));
                }

                messages[count++] = Short(0xC0 | channel, (int)((packet.Word1 >> 24) & 0x7F), 0);
                return count;
            case Midi2Status.RegisteredController or Midi2Status.AssignableController:
                bool isRegistered = packet.Status == (int)Midi2Status.RegisteredController;
                int value14 = (int)(packet.Word1 >> 18);
                messages[0] = Short(0xB0 | channel, isRegistered ? 101 : 99, data1);
                messages[1] = Short(0xB0 | channel, isRegistered ? 100 : 98, packet.Data2 & 0x7F);
                messages[2] = Short(0xB0 | channel, 6, value14 >> 7);
                messages[3] = Short(0xB0 | channel, 38, value14 & 0x7F);
                return 4;
            default:
                return 0;
        }
    }

    private static bool TryTranslateController(ref ChannelState state, int channel, int group, int controller, int value, out UniversalMidiPacket translated)
    {
        translated = default;
        switch (controller)
        {
            case 0:
                state.Bank = (value << 7) | (Math.Max(0, state.Bank) & 0x7F);
                return false;
            case 32:
                state.Bank = (Math.Max(0, state.Bank) & 0x3F80) | value;
                return false;
            case 101 or 99:
                state.Parameter = (value << 7) | (state.Parameter & 0x7F);
                state.IsRegistered = controller == 101;
                state.DataMsb = 0;
                return false;
            case 100 or 98:
                state.Parameter = (state.Parameter & 0x3F80) | value;
                state.IsRegistered = controller == 100;
                state.DataMsb = 0;
                return false;
            case 6 or 38 when state.Parameter != Unselected:
                if (controller == 6)
                {
                    state.DataMsb = value;
                }

                // Das grobe Byte wirkt sofort, das feine verbessert den Wert, falls es folgt.
                uint data = MidiScaling.ScaleUp((uint)((state.DataMsb << 7) | (controller == 38 ? value : 0)), 14, 32);
                translated = state.IsRegistered
                    ? UniversalMidiPacket.RegisteredController(channel, state.Parameter >> 7, state.Parameter & 0x7F, data, group)
                    : UniversalMidiPacket.AssignableController(channel, state.Parameter >> 7, state.Parameter & 0x7F, data, group);
                return true;
            default:
                translated = UniversalMidiPacket.ControlChange(channel, controller, Up7(value), group);
                return true;
        }
    }

    private static uint Up7(int value) => MidiScaling.ScaleUp((uint)value, 7, 32);

    private static int Short(int status, int data1, int data2) => (status & 0xFF) | ((data1 & 0x7F) << 8) | ((data2 & 0x7F) << 16);

    private struct ChannelState
    {
        public int Parameter;
        public int Bank;
        public int DataMsb;
        public bool IsRegistered;
    }
}
