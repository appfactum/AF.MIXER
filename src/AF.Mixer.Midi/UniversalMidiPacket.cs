namespace AF.Mixer.Midi;

/// <summary>Nachrichtenart eines Universal MIDI Packets (obere vier Bit).</summary>
public enum UmpMessageType
{
    /// <summary>Hilfsnachrichten (Zeitstempel, Zeitbasis).</summary>
    Utility = 0x0,

    /// <summary>Systemnachrichten (Clock, Start, Stopp …).</summary>
    System = 0x1,

    /// <summary>Kanalnachricht in MIDI-1.0-Auflösung.</summary>
    Midi1ChannelVoice = 0x2,

    /// <summary>System Exclusive mit 7-Bit-Daten.</summary>
    SystemExclusive7 = 0x3,

    /// <summary>Kanalnachricht in MIDI-2.0-Auflösung.</summary>
    Midi2ChannelVoice = 0x4,

    /// <summary>System Exclusive mit 8-Bit-Daten und Mixed Data Sets.</summary>
    Data128 = 0x5,

    /// <summary>Flex Data (Tempo, Taktart, Tonart, Texte).</summary>
    FlexData = 0xD,

    /// <summary>Nachrichten über den Endpunkt selbst (Name, Protokoll, Funktionsblöcke).</summary>
    Stream = 0xF,
}

/// <summary>Status einer Kanalnachricht in MIDI-2.0-Auflösung.</summary>
public enum Midi2Status
{
    /// <summary>Festgelegter Regler einer einzelnen Note.</summary>
    RegisteredPerNoteController = 0x0,

    /// <summary>Freier Regler einer einzelnen Note.</summary>
    AssignablePerNoteController = 0x1,

    /// <summary>Festgelegter Regler (RPN).</summary>
    RegisteredController = 0x2,

    /// <summary>Freier Regler (NRPN).</summary>
    AssignableController = 0x3,

    /// <summary>Festgelegter Regler, relative Änderung.</summary>
    RelativeRegisteredController = 0x4,

    /// <summary>Freier Regler, relative Änderung.</summary>
    RelativeAssignableController = 0x5,

    /// <summary>Tonhöhenrad einer einzelnen Note.</summary>
    PerNotePitchBend = 0x6,

    /// <summary>Note aus.</summary>
    NoteOff = 0x8,

    /// <summary>Note an.</summary>
    NoteOn = 0x9,

    /// <summary>Druck auf eine Taste.</summary>
    PolyPressure = 0xA,

    /// <summary>Controller.</summary>
    ControlChange = 0xB,

    /// <summary>Programmwechsel (wahlweise mit Bank).</summary>
    ProgramChange = 0xC,

    /// <summary>Druck auf alle Tasten.</summary>
    ChannelPressure = 0xD,

    /// <summary>Tonhöhenrad.</summary>
    PitchBend = 0xE,

    /// <summary>Verwaltung der Regler einer Note (lösen, zurücksetzen).</summary>
    PerNoteManagement = 0xF,
}

/// <summary>Festgelegte Regler einer einzelnen Note, soweit AF.MIXER sie nutzt.</summary>
public static class PerNoteControllers
{
    /// <summary>Modulation.</summary>
    public const int Modulation = 1;

    /// <summary>Atem.</summary>
    public const int Breath = 2;

    /// <summary>Tonhöhe als 7.25-Festkommazahl.</summary>
    public const int Pitch = 3;

    /// <summary>Lautstärke.</summary>
    public const int Volume = 7;

    /// <summary>Panorama.</summary>
    public const int Pan = 10;

    /// <summary>Ausdruck.</summary>
    public const int Expression = 11;

    /// <summary>Helligkeit.</summary>
    public const int Brightness = 74;
}

/// <summary>
/// Ein Universal MIDI Packet: ein bis vier 32-Bit-Wörter. Wertetyp ohne Speicheranforderung; die Erzeuger decken alle
/// Kanalnachrichten von MIDI 1.0 und 2.0 ab.
/// </summary>
/// <param name="Word0">Erstes Wort.</param>
/// <param name="Word1">Zweites Wort (0, wenn nicht benutzt).</param>
/// <param name="Word2">Drittes Wort.</param>
/// <param name="Word3">Viertes Wort.</param>
public readonly record struct UniversalMidiPacket(uint Word0, uint Word1 = 0, uint Word2 = 0, uint Word3 = 0)
{
    /// <summary>Größte Zahl an Wörtern.</summary>
    public const int MaximumWords = 4;

    /// <summary>Festgelegter Regler: Bereich des Tonhöhenrads.</summary>
    public const int PitchBendRangeIndex = 0;

    /// <summary>Festgelegter Regler: Bereich des Tonhöhenrads einzelner Noten.</summary>
    public const int PerNotePitchBendRangeIndex = 7;

    /// <summary>Nachrichtenart.</summary>
    public UmpMessageType MessageType => (UmpMessageType)(Word0 >> 28);

    /// <summary>Gruppe 0 … 15.</summary>
    public int Group => (int)((Word0 >> 24) & 0xF);

    /// <summary>Status einer Kanalnachricht (obere vier Bit des Statusbytes).</summary>
    public int Status => (int)((Word0 >> 20) & 0xF);

    /// <summary>Ganzes Statusbyte (mit Kanal).</summary>
    public int StatusByte => (int)((Word0 >> 16) & 0xFF);

    /// <summary>Kanal 0 … 15.</summary>
    public int Channel => (int)((Word0 >> 16) & 0xF);

    /// <summary>Drittes Byte (Note, Reglernummer, Bank).</summary>
    public int Data1 => (int)((Word0 >> 8) & 0xFF);

    /// <summary>Viertes Byte (Wert, Index, Attribut).</summary>
    public int Data2 => (int)(Word0 & 0xFF);

    /// <summary>Zahl der Wörter dieses Pakets.</summary>
    public int WordCount => WordCountOf(Word0);

    /// <summary>Zahl der Wörter eines Pakets mit diesem ersten Wort.</summary>
    public static int WordCountOf(uint firstWord) => (firstWord >> 28) switch
    {
        0x0 or 0x1 or 0x2 or 0x6 or 0x7 => 1,
        0x3 or 0x4 or 0x8 or 0x9 or 0xA => 2,
        0xB or 0xC => 3,
        _ => 4,
    };

    /// <summary>Liest das nächste vollständige Paket und rückt <paramref name="words"/> weiter; false am Ende.</summary>
    public static bool TryRead(ref ReadOnlySpan<uint> words, out UniversalMidiPacket packet)
    {
        int count = words.IsEmpty ? 1 : WordCountOf(words[0]);
        if (words.Length < count)
        {
            packet = default;
            return false;
        }

        packet = new UniversalMidiPacket(words[0], count > 1 ? words[1] : 0, count > 2 ? words[2] : 0, count > 3 ? words[3] : 0);
        words = words[count..];
        return true;
    }

    /// <summary>Schreibt das Paket; liefert die Zahl der Wörter.</summary>
    public int CopyTo(Span<uint> destination)
    {
        int count = WordCount;
        destination[0] = Word0;
        if (count > 1)
        {
            destination[1] = Word1;
        }

        if (count > 2)
        {
            destination[2] = Word2;
        }

        if (count > 3)
        {
            destination[3] = Word3;
        }

        return count;
    }

    /// <summary>Dieselbe Nachricht in einer anderen Gruppe (Nachrichten ohne Gruppe bleiben unverändert).</summary>
    public UniversalMidiPacket WithGroup(int group)
        => MessageType is UmpMessageType.Utility or UmpMessageType.Stream ? this : this with { Word0 = (Word0 & 0xF0FF_FFFFu) | ((uint)(group & 0xF) << 24) };

    /// <summary>Kanal- oder Systemnachricht aus MIDI-1.0-Bytes.</summary>
    public static UniversalMidiPacket FromMidi1(int status, int data1, int data2, int group = 0)
        => new(((status >= 0xF0 ? 0x1u : 0x2u) << 28) | ((uint)(group & 0xF) << 24) | ((uint)(status & 0xFF) << 16) | ((uint)(data1 & 0x7F) << 8) | (uint)(data2 & 0x7F));

    /// <summary>Note an. Die Tonhöhe <paramref name="pitch"/> (Halbtöne) reist als Attribut mit, wenn sie angegeben ist.</summary>
    public static UniversalMidiPacket NoteOn(int channel, int note, ushort velocity, double? pitch = null, int group = 0)
        => WithPitch(Midi2Status.NoteOn, channel, note, velocity, pitch, group);

    /// <summary>Note aus mit Loslass-Anschlag.</summary>
    public static UniversalMidiPacket NoteOff(int channel, int note, ushort velocity = 0x8000, int group = 0)
        => WithPitch(Midi2Status.NoteOff, channel, note, velocity, null, group);

    /// <summary>Druck auf eine Taste.</summary>
    public static UniversalMidiPacket PolyPressure(int channel, int note, uint value, int group = 0) => Midi2(Midi2Status.PolyPressure, channel, note, 0, value, group);

    /// <summary>Controller 0 … 127.</summary>
    public static UniversalMidiPacket ControlChange(int channel, int controller, uint value, int group = 0) => Midi2(Midi2Status.ControlChange, channel, controller, 0, value, group);

    /// <summary>Druck auf alle Tasten.</summary>
    public static UniversalMidiPacket ChannelPressure(int channel, uint value, int group = 0) => Midi2(Midi2Status.ChannelPressure, channel, 0, 0, value, group);

    /// <summary>Tonhöhenrad (Mitte 0x80000000).</summary>
    public static UniversalMidiPacket PitchBend(int channel, uint value, int group = 0) => Midi2(Midi2Status.PitchBend, channel, 0, 0, value, group);

    /// <summary>Tonhöhenrad einer einzelnen Note (Mitte 0x80000000).</summary>
    public static UniversalMidiPacket PerNotePitchBend(int channel, int note, uint value, int group = 0) => Midi2(Midi2Status.PerNotePitchBend, channel, note, 0, value, group);

    /// <summary>Festgelegter Regler einer einzelnen Note (<see cref="PerNoteControllers"/>).</summary>
    public static UniversalMidiPacket RegisteredPerNoteController(int channel, int note, int index, uint value, int group = 0)
        => new(Header(Midi2Status.RegisteredPerNoteController, channel, group) | ((uint)(note & 0x7F) << 8) | (uint)(index & 0xFF), value);

    /// <summary>Festgelegter Regler (RPN) mit Bank und Index.</summary>
    public static UniversalMidiPacket RegisteredController(int channel, int bank, int index, uint value, int group = 0) => Midi2(Midi2Status.RegisteredController, channel, bank, index, value, group);

    /// <summary>Freier Regler (NRPN) mit Bank und Index.</summary>
    public static UniversalMidiPacket AssignableController(int channel, int bank, int index, uint value, int group = 0) => Midi2(Midi2Status.AssignableController, channel, bank, index, value, group);

    /// <summary>Verwaltung der Regler einer Note: von den Reglern lösen und/oder die Regler zurücksetzen.</summary>
    public static UniversalMidiPacket PerNoteManagement(int channel, int note, bool detach, bool reset, int group = 0)
        => Midi2(Midi2Status.PerNoteManagement, channel, note, (detach ? 2 : 0) | (reset ? 1 : 0), 0, group);

    /// <summary>Programmwechsel, mit Bank, wenn <paramref name="bank"/> (14 Bit) angegeben ist.</summary>
    public static UniversalMidiPacket ProgramChange(int channel, int program, int? bank = null, int group = 0)
        => new(
            Header(Midi2Status.ProgramChange, channel, group) | (bank is null ? 0u : 1u),
            ((uint)(program & 0x7F) << 24) | (bank is int value ? ((uint)((value >> 7) & 0x7F) << 8) | (uint)(value & 0x7F) : 0u));

    /// <summary>Tempo als Flex-Data-Nachricht (10-Nanosekunden-Schritte je Viertelnote).</summary>
    public static UniversalMidiPacket Tempo(double beatsPerMinute, int group = 0) => new(FlexHeader(0x00, 0x00, group), (uint)Math.Clamp(Math.Round(6_000_000_000.0 / beatsPerMinute), 1.0, uint.MaxValue));

    /// <summary>Taktart als Flex-Data-Nachricht.</summary>
    public static UniversalMidiPacket TimeSignature(int numerator, int denominator, int group = 0)
        => new(FlexHeader(0x00, 0x01, group), ((uint)(numerator & 0xFF) << 24) | ((uint)System.Numerics.BitOperations.Log2((uint)Math.Max(1, denominator)) << 16) | (8u << 8));

    /// <summary>Erstes Wort einer Flex-Data-Nachricht an die ganze Gruppe.</summary>
    /// <param name="statusBank">0 = Aufbau und Spielweise, 1 = Angaben als Text, 2 = Text im Stück.</param>
    /// <param name="status">Art innerhalb der Bank.</param>
    /// <param name="group">Gruppe.</param>
    /// <param name="form">0 = vollständig, 1 = Anfang, 2 = Fortsetzung, 3 = Ende.</param>
    public static uint FlexHeader(int statusBank, int status, int group, int form = 0)
        => 0xD010_0000u | ((uint)(group & 0xF) << 24) | ((uint)(form & 3) << 22) | ((uint)(statusBank & 0xFF) << 8) | (uint)(status & 0xFF);

    private static UniversalMidiPacket WithPitch(Midi2Status status, int channel, int note, ushort velocity, double? pitch, int group)
    {
        // Attribut 3: Tonhöhe als 7.9-Festkommazahl.
        uint attribute = pitch is double semitones ? (uint)Math.Clamp(Math.Round(semitones * 512.0), 0.0, ushort.MaxValue) : 0u;
        return new UniversalMidiPacket(Header(status, channel, group) | ((uint)(note & 0x7F) << 8) | (pitch is null ? 0u : 3u), ((uint)velocity << 16) | attribute);
    }

    private static UniversalMidiPacket Midi2(Midi2Status status, int channel, int data1, int data2, uint value, int group)
        => new(Header(status, channel, group) | ((uint)(data1 & 0x7F) << 8) | (uint)(data2 & 0x7F), value);

    private static uint Header(Midi2Status status, int channel, int group)
        => 0x4000_0000u | ((uint)(group & 0xF) << 24) | ((uint)status << 20) | ((uint)(channel & 0xF) << 16);
}
