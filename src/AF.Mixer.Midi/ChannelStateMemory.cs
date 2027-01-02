namespace AF.Mixer.Midi;

/// <summary>Was ein Bericht über den Zustand enthalten soll (MIDI-CI Process Inquiry, „MIDI Message Report“).</summary>
/// <param name="DataControl">0 = nur die Möglichkeiten, 1 = nur Werte abseits der Ruhelage, 0x7F = alles.</param>
/// <param name="ChannelMessages">Gewünschte Kanalregler (<see cref="ReportedChannelMessages"/>).</param>
/// <param name="NoteMessages">Gewünschte Angaben zu einzelnen Noten (<see cref="ReportedNoteMessages"/>).</param>
/// <param name="Channel">Kanal 0 … 15; null = alle.</param>
public readonly record struct MessageReportRequest(int DataControl, ReportedChannelMessages ChannelMessages, ReportedNoteMessages NoteMessages, int? Channel);

/// <summary>Kanalregler eines Berichts.</summary>
[Flags]
public enum ReportedChannelMessages
{
    /// <summary>Keine.</summary>
    None = 0,

    /// <summary>Tonhöhenrad.</summary>
    PitchBend = 0x01,

    /// <summary>Controller.</summary>
    ControlChange = 0x02,

    /// <summary>Programm.</summary>
    ProgramChange = 0x10,

    /// <summary>Druck auf alle Tasten.</summary>
    ChannelPressure = 0x20,

    /// <summary>Alles, was AF.MIXER berichten kann.</summary>
    All = PitchBend | ControlChange | ProgramChange | ChannelPressure,
}

/// <summary>Angaben zu einzelnen Noten eines Berichts.</summary>
[Flags]
public enum ReportedNoteMessages
{
    /// <summary>Keine.</summary>
    None = 0,

    /// <summary>Gehaltene Noten.</summary>
    Notes = 0x01,

    /// <summary>Druck auf einzelne Tasten.</summary>
    PolyPressure = 0x02,

    /// <summary>Tonhöhenrad einzelner Noten.</summary>
    PerNotePitchBend = 0x04,

    /// <summary>Alles, was AF.MIXER berichten kann.</summary>
    All = Notes | PolyPressure | PerNotePitchBend,
}

/// <summary>
/// Merkt sich je Kanal, was zuletzt ankam: Regler, Programm, Druck, gehaltene Noten. Daraus entsteht der Bericht, den ein
/// Gerät über MIDI-CI anfordern kann. Speicher entsteht erst mit der ersten Nachricht eines Kanals. Nur aus einem Thread
/// (dem des Anschlusses) benutzen.
/// </summary>
public sealed class ChannelStateMemory
{
    private const int ChannelCount = 16;
    private const int NoteCount = 128;
    private const int FirstModeMessage = 120;
    private const int ResetAllControllers = 121;
    private const int AllNotesOff = 123;
    private const uint Center = 0x8000_0000;

    private readonly Channel?[] _channels = new Channel?[ChannelCount];

    /// <summary>Übernimmt eine Kanalnachricht in MIDI-2.0-Auflösung.</summary>
    public void Process(in UniversalMidiPacket packet)
    {
        if (packet.MessageType != UmpMessageType.Midi2ChannelVoice)
        {
            return;
        }

        Channel channel = _channels[packet.Channel] ??= new Channel();
        int number = packet.Data1 & 0x7F;
        uint value = packet.Word1;
        switch ((Midi2Status)packet.Status)
        {
            case Midi2Status.NoteOn:
                channel.NoteOns[number] = packet with { Word0 = packet.Word0 & 0xF0FF_FFFFu };
                channel.HeldNotes |= UInt128.One << number;
                break;
            case Midi2Status.NoteOff:
                channel.Release(number);
                break;
            case Midi2Status.PolyPressure:
                channel.PolyPressures[number] = value;
                break;
            case Midi2Status.PerNotePitchBend:
                channel.PitchBends[number] = value;
                break;
            case Midi2Status.ControlChange when number < FirstModeMessage:
                channel.Controllers[number] = value;
                channel.KnownControllers |= UInt128.One << number;
                break;
            case Midi2Status.ControlChange when number == ResetAllControllers:
                channel.ResetControllers();
                break;
            case Midi2Status.ControlChange when number is FirstModeMessage or >= AllNotesOff:
                channel.ReleaseAll();
                break;
            case Midi2Status.ProgramChange:
                channel.Program = packet with { Word0 = packet.Word0 & 0xF0FF_FFFFu };
                break;
            case Midi2Status.ChannelPressure:
                channel.Pressure = value;
                break;
            case Midi2Status.PitchBend:
                channel.PitchBend = value;
                break;
        }
    }

    /// <summary>
    /// Schreibt den Bericht als Pakete in MIDI-2.0-Auflösung: Kanal für Kanal, erst die Regler, dann die Noten; zu jeder
    /// Note gehört am Ende ihr Loslassen, damit beim Empfänger nichts hängen bleibt.
    /// </summary>
    public uint[] Report(in MessageReportRequest request)
    {
        List<uint> words = [];
        if (request.DataControl == 0)
        {
            return [];
        }

        bool isFull = request.DataControl != 1;
        for (int channelIndex = request.Channel ?? 0; channelIndex <= (request.Channel ?? ChannelCount - 1); channelIndex++)
        {
            if (_channels[channelIndex] is { } channel)
            {
                addControllers(words, channel, channelIndex, request.ChannelMessages, isFull);
                addNotes(words, channel, channelIndex, request.NoteMessages, isFull);
            }
        }

        return [.. words];
    }

    private static void addControllers(List<uint> words, Channel channel, int channelIndex, ReportedChannelMessages wanted, bool isFull)
    {
        if (wanted.HasFlag(ReportedChannelMessages.PitchBend) && (isFull || channel.PitchBend != Center))
        {
            add(words, UniversalMidiPacket.PitchBend(channelIndex, channel.PitchBend));
        }

        if (wanted.HasFlag(ReportedChannelMessages.ControlChange))
        {
            for (UInt128 known = channel.KnownControllers; known != UInt128.Zero; known &= known - 1)
            {
                int controller = (int)UInt128.TrailingZeroCount(known);
                if (isFull || channel.Controllers[controller] != defaultValue(controller))
                {
                    add(words, UniversalMidiPacket.ControlChange(channelIndex, controller, channel.Controllers[controller]));
                }
            }
        }

        if (wanted.HasFlag(ReportedChannelMessages.ProgramChange) && channel.Program is { } program)
        {
            add(words, program);
        }

        if (wanted.HasFlag(ReportedChannelMessages.ChannelPressure) && (isFull || channel.Pressure != 0))
        {
            add(words, UniversalMidiPacket.ChannelPressure(channelIndex, channel.Pressure));
        }
    }

    private static void addNotes(List<uint> words, Channel channel, int channelIndex, ReportedNoteMessages wanted, bool isFull)
    {
        bool withNotes = wanted.HasFlag(ReportedNoteMessages.Notes);
        for (UInt128 held = withNotes ? channel.HeldNotes : 0; held != UInt128.Zero; held &= held - 1)
        {
            add(words, channel.NoteOns[(int)UInt128.TrailingZeroCount(held)]);
        }

        if (wanted.HasFlag(ReportedNoteMessages.PolyPressure))
        {
            for (UInt128 held = channel.HeldNotes; held != UInt128.Zero; held &= held - 1)
            {
                int note = (int)UInt128.TrailingZeroCount(held);
                if (isFull || channel.PolyPressures[note] != 0)
                {
                    add(words, UniversalMidiPacket.PolyPressure(channelIndex, note, channel.PolyPressures[note]));
                }
            }
        }

        if (wanted.HasFlag(ReportedNoteMessages.PerNotePitchBend))
        {
            for (UInt128 held = channel.HeldNotes; held != UInt128.Zero; held &= held - 1)
            {
                int note = (int)UInt128.TrailingZeroCount(held);
                if (isFull || channel.PitchBends[note] != Center)
                {
                    add(words, UniversalMidiPacket.PerNotePitchBend(channelIndex, note, channel.PitchBends[note]));
                }
            }
        }

        for (UInt128 held = withNotes ? channel.HeldNotes : 0; held != UInt128.Zero; held &= held - 1)
        {
            add(words, UniversalMidiPacket.NoteOff(channelIndex, (int)UInt128.TrailingZeroCount(held)));
        }
    }

    // Ruhelage eines Controllers: Lautstärke 100, Balance und Panorama in der Mitte, Ausdruck voll, sonst 0.
    private static uint defaultValue(int controller) => controller switch
    {
        7 => MidiScaling.ScaleUp(100, 7, 32),
        8 or 10 => Center,
        11 => uint.MaxValue,
        _ => 0u,
    };

    private static void add(List<uint> words, in UniversalMidiPacket packet)
    {
        words.Add(packet.Word0);
        words.Add(packet.Word1);
    }

    /// <summary>Zustand eines Kanals.</summary>
    private sealed class Channel
    {
        public Channel() => Array.Fill(PitchBends, Center);

        public uint[] Controllers { get; } = new uint[NoteCount];

        public uint[] PolyPressures { get; } = new uint[NoteCount];

        public uint[] PitchBends { get; } = new uint[NoteCount];

        public UniversalMidiPacket[] NoteOns { get; } = new UniversalMidiPacket[NoteCount];

        public UInt128 KnownControllers { get; set; }

        public UInt128 HeldNotes { get; set; }

        public uint PitchBend { get; set; } = Center;

        public uint Pressure { get; set; }

        public UniversalMidiPacket? Program { get; set; }

        public void Release(int note)
        {
            HeldNotes &= ~(UInt128.One << note);
            PolyPressures[note] = 0;
            PitchBends[note] = Center;
        }

        public void ReleaseAll()
        {
            HeldNotes = UInt128.Zero;
            Array.Clear(PolyPressures);
            Array.Fill(PitchBends, Center);
        }

        // Nach MIDI-Regel bleiben Bank, Lautstärke, Balance, Panorama, Klang- und Effektregler, wie sie sind.
        public void ResetControllers()
        {
            foreach (int controller in (ReadOnlySpan<int>)[1, 2, 4, 64, 65, 66, 67, 68, 69])
            {
                Controllers[controller] = 0;
            }

            Controllers[11] = uint.MaxValue;
            PitchBend = Center;
            Pressure = 0;
            Array.Clear(PolyPressures);
            Array.Fill(PitchBends, Center);
        }
    }
}
