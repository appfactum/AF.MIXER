using System.Text;

namespace AF.Mixer.Model.Interchange;

/// <summary>Art eines Ereignisses in einer MIDI-Datei.</summary>
public enum MidiFileEventKind
{
    /// <summary>Note an (Data1 = Note, Data2 = Anschlag 1–127).</summary>
    NoteOn,

    /// <summary>Note aus (Data1 = Note, Data2 = Loslass-Anschlag).</summary>
    NoteOff,

    /// <summary>Polyfoner Aftertouch (Data1 = Note, Data2 = Druck).</summary>
    PolyPressure,

    /// <summary>Controller (Data1 = Nummer, Data2 = Wert).</summary>
    ControlChange,

    /// <summary>Programmwechsel (Data1 = Programm 0–127).</summary>
    ProgramChange,

    /// <summary>Kanal-Aftertouch (Data1 = Druck).</summary>
    ChannelPressure,

    /// <summary>Tonhöhenrad (Data1 = 0–16383, Mitte 8192).</summary>
    PitchBend,

    /// <summary>Tempo (Data1 = Mikrosekunden je Viertelnote).</summary>
    Tempo,

    /// <summary>Taktart (Data1 = Zähler, Data2 = Nenner, z. B. 6 und 8).</summary>
    TimeSignature,

    /// <summary>Tonart (Data1 = Vorzeichen −7 … +7, Data2 = 1 bei Moll).</summary>
    KeySignature,

    /// <summary>Name der Spur (Text).</summary>
    TrackName,

    /// <summary>Text, Marker und andere Text-Metaereignisse (Data1 = Metatyp).</summary>
    Text,

    /// <summary>Anderes Metaereignis (Data1 = Metatyp, Rohdaten in Payload).</summary>
    OtherMeta,

    /// <summary>System-Exclusive (Rohdaten in Payload).</summary>
    SystemExclusive,
}

/// <summary>Ein Ereignis einer MIDI-Datei an einer Stelle in Ticks.</summary>
/// <param name="Tick">Position in Ticks ab Spuranfang.</param>
/// <param name="Kind">Art.</param>
/// <param name="Channel">MIDI-Kanal 0–15 (Kanalereignisse).</param>
/// <param name="Data1">Erster Wert (siehe <see cref="MidiFileEventKind"/>).</param>
/// <param name="Data2">Zweiter Wert.</param>
/// <param name="Text">Text (Spurname, Text-Metaereignisse).</param>
/// <param name="Payload">Rohdaten (SysEx, unbekannte Metaereignisse).</param>
public sealed record MidiFileEvent(long Tick, MidiFileEventKind Kind, int Channel = 0, int Data1 = 0, int Data2 = 0, string Text = "", byte[]? Payload = null)
{
    /// <summary>Reihenfolge gleichzeitiger Ereignisse beim Schreiben: Meta zuerst, dann Note aus, Regler, Note an.</summary>
    internal int WriteOrder => Kind switch
    {
        MidiFileEventKind.TrackName or MidiFileEventKind.Tempo or MidiFileEventKind.TimeSignature or MidiFileEventKind.KeySignature or MidiFileEventKind.Text or MidiFileEventKind.OtherMeta => 0,
        MidiFileEventKind.NoteOff => 1,
        MidiFileEventKind.NoteOn => 3,
        _ => 2,
    };
}

/// <summary>Eine Spur einer MIDI-Datei.</summary>
public sealed class MidiFileTrack
{
    /// <summary>Ereignisse (beliebige Reihenfolge; beim Schreiben wird sortiert).</summary>
    public List<MidiFileEvent> Events { get; } = [];

    /// <summary>Name der Spur (erstes Spurnamen-Ereignis), leer ohne.</summary>
    public string Name => Events.FirstOrDefault(midiEvent => midiEvent.Kind == MidiFileEventKind.TrackName)?.Text ?? string.Empty;
}

/// <summary>
/// Standard-MIDI-Datei (SMF, Format 0 und 1) lesen und schreiben. Unterstützt Laufstatus, Note-an mit Anschlag 0
/// als Note-aus, Meta- und SysEx-Ereignisse; Zeitbasis in Ticks je Viertelnote (SMPTE-Zeitbasis wird abgelehnt).
/// </summary>
public sealed class StandardMidiFile
{
    /// <summary>Größte Datei, die gelesen wird (64 MB).</summary>
    public const int MaximumFileBytes = 64 * 1024 * 1024;

    /// <summary>Erzeugt eine leere Datei.</summary>
    public StandardMidiFile(int format = 1, int ticksPerQuarter = 960)
    {
        Format = format;
        TicksPerQuarter = ticksPerQuarter;
    }

    /// <summary>Format 0 (eine Spur) oder 1 (mehrere Spuren, erste = Tempo/Taktart).</summary>
    public int Format { get; }

    /// <summary>Ticks je Viertelnote.</summary>
    public int TicksPerQuarter { get; }

    /// <summary>Spuren.</summary>
    public List<MidiFileTrack> Tracks { get; } = [];

    /// <summary>Liest eine Datei.</summary>
    /// <exception cref="InvalidDataException">Wenn die Datei keine gültige Standard-MIDI-Datei ist.</exception>
    public static StandardMidiFile Load(string filePath)
    {
        FileInfo fileInfo = new(filePath);
        if (fileInfo.Length > MaximumFileBytes)
        {
            throw new InvalidDataException("The MIDI file is too large.");
        }

        return Parse(File.ReadAllBytes(filePath));
    }

    /// <summary>Liest eine Datei aus Bytes.</summary>
    /// <exception cref="InvalidDataException">Wenn die Daten keine gültige Standard-MIDI-Datei sind.</exception>
    public static StandardMidiFile Parse(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Reader reader = new(data);

        // Manche Dateien (RIFF-MIDI, .rmi) verpacken die SMF in einen RIFF-Block.
        if (data.Length >= 20 && reader.PeekTag() == "RIFF")
        {
            int dataOffset = FindTag(data, "MThd");
            if (dataOffset < 0)
            {
                throw new InvalidDataException("No MIDI data in the RIFF file.");
            }

            reader = new Reader(data, dataOffset);
        }

        if (reader.ReadTag() != "MThd")
        {
            throw new InvalidDataException("Not a standard MIDI file (MThd missing).");
        }

        int headerLength = reader.ReadInt32BigEndian();
        if (headerLength < 6)
        {
            throw new InvalidDataException("The MIDI header is too short.");
        }

        int format = reader.ReadUInt16BigEndian();
        int trackCount = reader.ReadUInt16BigEndian();
        int division = reader.ReadUInt16BigEndian();
        reader.Skip(headerLength - 6);
        if (format > 2)
        {
            throw new InvalidDataException($"MIDI file format {format} is not supported.");
        }

        if ((division & 0x8000) != 0)
        {
            throw new InvalidDataException("MIDI files with SMPTE time code are not supported.");
        }

        if (division == 0)
        {
            throw new InvalidDataException("The MIDI file has no time base.");
        }

        StandardMidiFile file = new(format, division);
        for (int trackIndex = 0; trackIndex < trackCount && !reader.IsAtEnd; trackIndex++)
        {
            string tag = reader.ReadTag();
            int chunkLength = reader.ReadInt32BigEndian();
            if (chunkLength < 0 || chunkLength > reader.Remaining)
            {
                // Abgeschnittene letzte Spur: so viel lesen wie da ist.
                chunkLength = reader.Remaining;
            }

            if (tag != "MTrk")
            {
                reader.Skip(chunkLength);
                trackIndex--;
                continue;
            }

            file.Tracks.Add(ParseTrack(new Reader(reader.Slice(chunkLength))));
        }

        if (file.Tracks.Count == 0)
        {
            throw new InvalidDataException("The MIDI file contains no tracks.");
        }

        return file;
    }

    /// <summary>Schreibt die Datei.</summary>
    public void Save(string filePath) => File.WriteAllBytes(filePath, ToBytes());

    /// <summary>Wandelt die Datei in Bytes.</summary>
    public byte[] ToBytes()
    {
        using MemoryStream stream = new();
        WriteTag(stream, "MThd");
        WriteInt32BigEndian(stream, 6);
        WriteUInt16BigEndian(stream, Format);
        WriteUInt16BigEndian(stream, Tracks.Count);
        WriteUInt16BigEndian(stream, TicksPerQuarter);
        foreach (MidiFileTrack track in Tracks)
        {
            byte[] trackData = EncodeTrack(track);
            WriteTag(stream, "MTrk");
            WriteInt32BigEndian(stream, trackData.Length);
            stream.Write(trackData);
        }

        return stream.ToArray();
    }

    private static MidiFileTrack ParseTrack(Reader reader)
    {
        MidiFileTrack track = new();
        try
        {
            ParseEvents(reader, track);
        }
        catch (InvalidDataException) when (track.Events.Count > 0)
        {
            // Abgeschnittene Spur (häufig bei alten Dateien): Was bis dahin lesbar war, bleibt erhalten.
        }

        return track;
    }

    private static void ParseEvents(Reader reader, MidiFileTrack track)
    {
        long tick = 0;
        int runningStatus = 0;
        while (!reader.IsAtEnd)
        {
            tick += reader.ReadVariableLength();
            if (reader.IsAtEnd)
            {
                break;
            }

            int statusByte = reader.PeekByte();
            if (statusByte >= 0x80)
            {
                reader.ReadByte();
            }
            else if (runningStatus != 0)
            {
                statusByte = runningStatus;
            }
            else
            {
                throw new InvalidDataException("Invalid MIDI event (data byte without status).");
            }

            if (statusByte == 0xFF)
            {
                int metaType = reader.ReadByte();
                byte[] metaData = reader.ReadBytes((int)Math.Min(reader.ReadVariableLength(), reader.Remaining));
                MidiFileEvent? metaEvent = ParseMeta(tick, metaType, metaData);
                if (metaEvent is null)
                {
                    break;
                }

                track.Events.Add(metaEvent);
                continue;
            }

            if (statusByte is 0xF0 or 0xF7)
            {
                byte[] sysexData = reader.ReadBytes((int)Math.Min(reader.ReadVariableLength(), reader.Remaining));
                track.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.SystemExclusive, Payload: sysexData));
                runningStatus = 0;
                continue;
            }

            if (statusByte >= 0xF0)
            {
                // Systemnachrichten ohne Länge kommen in Dateien nicht vor; überspringen.
                runningStatus = 0;
                continue;
            }

            runningStatus = statusByte;
            int channel = statusByte & 0x0F;
            int data1 = reader.ReadByte() & 0x7F;
            switch (statusByte & 0xF0)
            {
                case 0x80:
                    track.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.NoteOff, channel, data1, reader.ReadByte() & 0x7F));
                    break;
                case 0x90:
                    int velocity = reader.ReadByte() & 0x7F;
                    track.Events.Add(new MidiFileEvent(tick, velocity == 0 ? MidiFileEventKind.NoteOff : MidiFileEventKind.NoteOn, channel, data1, velocity));
                    break;
                case 0xA0:
                    track.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.PolyPressure, channel, data1, reader.ReadByte() & 0x7F));
                    break;
                case 0xB0:
                    track.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.ControlChange, channel, data1, reader.ReadByte() & 0x7F));
                    break;
                case 0xC0:
                    track.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.ProgramChange, channel, data1));
                    break;
                case 0xD0:
                    track.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.ChannelPressure, channel, data1));
                    break;
                default:
                    int data2 = reader.ReadByte() & 0x7F;
                    track.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.PitchBend, channel, data1 | (data2 << 7)));
                    break;
            }
        }
    }

    // null = Spurende.
    private static MidiFileEvent? ParseMeta(long tick, int metaType, byte[] data)
    {
        switch (metaType)
        {
            case 0x2F:
                return null;
            case 0x03:
                return new MidiFileEvent(tick, MidiFileEventKind.TrackName, Text: DecodeText(data));
            case >= 0x01 and <= 0x0F:
                return new MidiFileEvent(tick, MidiFileEventKind.Text, Data1: metaType, Text: DecodeText(data));
            case 0x51 when data.Length >= 3:
                int microsecondsPerQuarter = (data[0] << 16) | (data[1] << 8) | data[2];
                return microsecondsPerQuarter > 0 ? new MidiFileEvent(tick, MidiFileEventKind.Tempo, Data1: microsecondsPerQuarter) : new MidiFileEvent(tick, MidiFileEventKind.OtherMeta, Data1: metaType, Payload: data);
            case 0x58 when data.Length >= 2:
                return new MidiFileEvent(tick, MidiFileEventKind.TimeSignature, Data1: Math.Max(1, (int)data[0]), Data2: 1 << Math.Min((int)data[1], 6));
            case 0x59 when data.Length >= 2:
                return new MidiFileEvent(tick, MidiFileEventKind.KeySignature, Data1: (sbyte)data[0], Data2: data[1] == 1 ? 1 : 0);
            default:
                return new MidiFileEvent(tick, MidiFileEventKind.OtherMeta, Data1: metaType, Payload: data);
        }
    }

    private static byte[] EncodeTrack(MidiFileTrack track)
    {
        using MemoryStream stream = new();
        long previousTick = 0;
        foreach (MidiFileEvent midiEvent in track.Events
                     .Select((midiEvent, index) => (midiEvent, index))
                     .OrderBy(entry => entry.midiEvent.Tick)
                     .ThenBy(entry => entry.midiEvent.WriteOrder)
                     .ThenBy(entry => entry.index)
                     .Select(entry => entry.midiEvent))
        {
            long tick = Math.Max(previousTick, midiEvent.Tick);
            WriteVariableLength(stream, tick - previousTick);
            previousTick = tick;
            WriteEvent(stream, midiEvent);
        }

        WriteVariableLength(stream, 0);
        stream.Write([0xFF, 0x2F, 0x00]);
        return stream.ToArray();
    }

    private static void WriteEvent(MemoryStream stream, MidiFileEvent midiEvent)
    {
        int channel = midiEvent.Channel & 0x0F;
        switch (midiEvent.Kind)
        {
            case MidiFileEventKind.NoteOn:
                stream.Write([(byte)(0x90 | channel), (byte)(midiEvent.Data1 & 0x7F), (byte)Math.Clamp(midiEvent.Data2, 1, 127)]);
                break;
            case MidiFileEventKind.NoteOff:
                stream.Write([(byte)(0x80 | channel), (byte)(midiEvent.Data1 & 0x7F), (byte)(midiEvent.Data2 & 0x7F)]);
                break;
            case MidiFileEventKind.PolyPressure:
                stream.Write([(byte)(0xA0 | channel), (byte)(midiEvent.Data1 & 0x7F), (byte)(midiEvent.Data2 & 0x7F)]);
                break;
            case MidiFileEventKind.ControlChange:
                stream.Write([(byte)(0xB0 | channel), (byte)(midiEvent.Data1 & 0x7F), (byte)(midiEvent.Data2 & 0x7F)]);
                break;
            case MidiFileEventKind.ProgramChange:
                stream.Write([(byte)(0xC0 | channel), (byte)(midiEvent.Data1 & 0x7F)]);
                break;
            case MidiFileEventKind.ChannelPressure:
                stream.Write([(byte)(0xD0 | channel), (byte)(midiEvent.Data1 & 0x7F)]);
                break;
            case MidiFileEventKind.PitchBend:
                int bend = Math.Clamp(midiEvent.Data1, 0, 16383);
                stream.Write([(byte)(0xE0 | channel), (byte)(bend & 0x7F), (byte)(bend >> 7)]);
                break;
            case MidiFileEventKind.Tempo:
                int microseconds = Math.Clamp(midiEvent.Data1, 1, 0xFFFFFF);
                WriteMeta(stream, 0x51, [(byte)(microseconds >> 16), (byte)(microseconds >> 8), (byte)microseconds]);
                break;
            case MidiFileEventKind.TimeSignature:
                int denominatorPower = (int)Math.Round(Math.Log2(Math.Max(1, midiEvent.Data2)));
                WriteMeta(stream, 0x58, [(byte)Math.Clamp(midiEvent.Data1, 1, 255), (byte)denominatorPower, 24, 8]);
                break;
            case MidiFileEventKind.KeySignature:
                WriteMeta(stream, 0x59, [(byte)(sbyte)Math.Clamp(midiEvent.Data1, -7, 7), (byte)(midiEvent.Data2 == 1 ? 1 : 0)]);
                break;
            case MidiFileEventKind.TrackName:
                WriteMeta(stream, 0x03, Encoding.UTF8.GetBytes(midiEvent.Text));
                break;
            case MidiFileEventKind.Text:
                WriteMeta(stream, Math.Clamp(midiEvent.Data1, 1, 15), Encoding.UTF8.GetBytes(midiEvent.Text));
                break;
            case MidiFileEventKind.OtherMeta:
                WriteMeta(stream, midiEvent.Data1 & 0x7F, midiEvent.Payload ?? []);
                break;
            case MidiFileEventKind.SystemExclusive:
                byte[] payload = midiEvent.Payload ?? [];
                stream.WriteByte(0xF0);
                WriteVariableLength(stream, payload.Length);
                stream.Write(payload);
                break;
        }
    }

    private static void WriteMeta(MemoryStream stream, int metaType, byte[] data)
    {
        stream.WriteByte(0xFF);
        stream.WriteByte((byte)metaType);
        WriteVariableLength(stream, data.Length);
        stream.Write(data);
    }

    private static string DecodeText(byte[] data)
    {
        // Ältere Dateien nutzen Latin-1; gültiges UTF-8 wird als solches gelesen.
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(data).TrimEnd('\0');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(data).TrimEnd('\0');
        }
    }

    private static int FindTag(byte[] data, string tag)
    {
        byte[] tagBytes = Encoding.ASCII.GetBytes(tag);
        for (int index = 0; index + tagBytes.Length <= data.Length; index++)
        {
            if (data.AsSpan(index, tagBytes.Length).SequenceEqual(tagBytes))
            {
                return index;
            }
        }

        return -1;
    }

    private static void WriteVariableLength(Stream stream, long value)
    {
        long clamped = Math.Clamp(value, 0, 0x0FFFFFFF);
        Span<byte> buffer = stackalloc byte[4];
        int count = 0;
        buffer[count++] = (byte)(clamped & 0x7F);
        while ((clamped >>= 7) > 0)
        {
            buffer[count++] = (byte)((clamped & 0x7F) | 0x80);
        }

        for (int index = count - 1; index >= 0; index--)
        {
            stream.WriteByte(buffer[index]);
        }
    }

    private static void WriteTag(Stream stream, string tag) => stream.Write(Encoding.ASCII.GetBytes(tag));

    private static void WriteInt32BigEndian(Stream stream, int value)
        => stream.Write([(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value]);

    private static void WriteUInt16BigEndian(Stream stream, int value)
        => stream.Write([(byte)(value >> 8), (byte)value]);

    /// <summary>Lesezeiger über Bytes; Fehler bei zu kurzen Daten als <see cref="InvalidDataException"/>.</summary>
    private sealed class Reader(byte[] data, int start = 0, int? end = null)
    {
        private readonly int _end = end ?? data.Length;
        private int _position = start;

        public bool IsAtEnd => _position >= _end;

        public int Remaining => _end - _position;

        public string PeekTag() => Remaining >= 4 ? Encoding.ASCII.GetString(data, _position, 4) : string.Empty;

        public string ReadTag()
        {
            Require(4);
            string tag = Encoding.ASCII.GetString(data, _position, 4);
            _position += 4;
            return tag;
        }

        public int PeekByte()
        {
            Require(1);
            return data[_position];
        }

        public int ReadByte()
        {
            Require(1);
            return data[_position++];
        }

        public byte[] ReadBytes(int count)
        {
            Require(count);
            byte[] bytes = data.AsSpan(_position, count).ToArray();
            _position += count;
            return bytes;
        }

        public byte[] Slice(int count) => ReadBytes(count);

        public void Skip(int count)
        {
            Require(count);
            _position += count;
        }

        public int ReadInt32BigEndian()
        {
            Require(4);
            int value = (data[_position] << 24) | (data[_position + 1] << 16) | (data[_position + 2] << 8) | data[_position + 3];
            _position += 4;
            return value;
        }

        public int ReadUInt16BigEndian()
        {
            Require(2);
            int value = (data[_position] << 8) | data[_position + 1];
            _position += 2;
            return value;
        }

        public long ReadVariableLength()
        {
            long value = 0;
            for (int byteIndex = 0; byteIndex < 4; byteIndex++)
            {
                int current = ReadByte();
                value = (value << 7) | (uint)(current & 0x7F);
                if ((current & 0x80) == 0)
                {
                    return value;
                }
            }

            throw new InvalidDataException("Invalid variable-length value in the MIDI file.");
        }

        private void Require(int count)
        {
            if (count < 0 || _position + count > _end)
            {
                throw new InvalidDataException("The MIDI file is truncated.");
            }
        }
    }
}
