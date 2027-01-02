using System.Text;
using AF.Mixer.Midi;

namespace AF.Mixer.Model.Interchange;

/// <summary>
/// Projekte und Clips als MIDI-Clip-Datei (SMF2, .midi2): Anschlag in 16 Bit, Regler in 32 Bit und Ausdruck einzelner
/// Noten bleiben vollständig erhalten. Jede Spur bekommt einen eigenen Kanal; nach 15 Spuren beginnt eine neue Gruppe.
/// </summary>
public static class MidiClipInterchange
{
    private const double PerNoteBendSemitones = 48.0;
    private const int TrackNameBank = 1;
    private const int ClipNameStatus = 3;
    private const double MinimumNoteBeats = 1.0 / 64.0;

    /// <summary>Wandelt ein Projekt in eine Clip-Datei (ohne stumme Spuren und Audiospuren).</summary>
    public static MidiClipFile FromProject(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        MidiClipFile file = new(MidiFileExport.TicksPerQuarter);
        AddConductor(file, MidiFileExport.CreateConductorTrack(project, project.Name, 0.0));
        int melodicCount = 0;
        int drumCount = 0;
        foreach (TrackDefinition track in project.Tracks)
        {
            if (track.InstrumentKind == InstrumentKind.Audio || track.IsMuted)
            {
                continue;
            }

            bool isDrums = track.IsDrumTrack();
            int slot = isDrums ? drumCount++ : melodicCount++;
            int group = (isDrums ? slot : slot / 15) & 0xF;
            int melodicChannel = slot % 15;
            int channel = isDrums ? MidiFileExport.DrumChannel : melodicChannel >= MidiFileExport.DrumChannel ? melodicChannel + 1 : melodicChannel;
            AddTrackHeader(file, track, channel, group);
            foreach (MidiClipDefinition clip in track.Clips.Where(clip => !clip.IsAudio))
            {
                AddClip(file, clip, clip.StartBeat, channel, group);
            }
        }

        SortPackets(file);
        file.EndTick = file.Packets.Count == 0 ? 0 : file.Packets.Max(timed => timed.Tick);
        return file;
    }

    /// <summary>Wandelt einen Clip in eine Clip-Datei (beginnt bei 0).</summary>
    public static MidiClipFile FromClip(ProjectDocument project, TrackDefinition track, MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(clip);
        MidiClipFile file = new(MidiFileExport.TicksPerQuarter);
        AddConductor(file, MidiFileExport.CreateConductorTrack(project, string.IsNullOrWhiteSpace(clip.Name) ? track.Name : clip.Name, clip.StartBeat));
        int channel = track.IsDrumTrack() ? MidiFileExport.DrumChannel : 0;
        AddTrackHeader(file, track, channel, 0);
        AddClip(file, clip, 0.0, channel, 0);
        SortPackets(file);
        file.EndTick = ToTicks(clip.LengthBeats);
        return file;
    }

    /// <summary>Wertet eine Clip-Datei aus: je benutztem Kanal eine Spur.</summary>
    public static MidiImportResult Import(MidiClipFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        double ticksPerQuarter = file.TicksPerQuarter;
        MidiFileTrack conductor = new();
        SortedDictionary<int, ChannelReader> channels = [];
        Dictionary<int, List<byte>> names = [];
        List<byte> clipName = [];
        SystemExclusiveAssembler assembler = new();
        MidiTranslator translator = new();
        List<(int Group, ClipSystemExclusive Message)> messages = [];
        foreach (TimedPacket timed in file.Packets)
        {
            UniversalMidiPacket packet = timed.Packet;
            double beat = timed.Tick / ticksPerQuarter;
            switch (packet.MessageType)
            {
                case UmpMessageType.FlexData:
                    ReadFlexData(packet, timed.Tick, conductor, names, clipName);
                    break;
                case UmpMessageType.SystemExclusive7:
                    if (assembler.Add(packet) is { } message && !message.IsCapabilityInquiry)
                    {
                        messages.Add((packet.Group, new ClipSystemExclusive(beat, message.ToFramedBytes())));
                    }

                    break;
                case UmpMessageType.Midi1ChannelVoice or UmpMessageType.Midi2ChannelVoice:
                    if (translator.TryToMidi2(packet, out UniversalMidiPacket voice))
                    {
                        int key = (packet.Group << 4) | packet.Channel;
                        if (!channels.TryGetValue(key, out ChannelReader? reader))
                        {
                            channels[key] = reader = new ChannelReader();
                        }

                        reader.Read(voice, beat);
                    }

                    break;
            }
        }

        // Tempo, Taktart und Tonart wertet derselbe Weg aus wie bei Standard-MIDI-Dateien.
        conductor.Events.Insert(0, new MidiFileEvent(0, MidiFileEventKind.TrackName, Text: Encoding.UTF8.GetString([.. clipName])));
        StandardMidiFile conductorFile = new(1, file.TicksPerQuarter);
        conductorFile.Tracks.Add(conductor);
        MidiImportResult tempo = MidiFileImport.Import(conductorFile);
        double endBeat = file.EndTick / ticksPerQuarter;
        List<ImportedMidiTrack> tracks = [];
        foreach ((int key, ChannelReader reader) in channels)
        {
            reader.Finish(endBeat);
            if (reader.Notes.Count == 0)
            {
                continue;
            }

            int channel = key & 0xF;
            string name = names.TryGetValue(key, out List<byte>? nameBytes) ? Encoding.UTF8.GetString([.. nameBytes]) : string.Empty;
            bool isFirstOfGroup = !tracks.Exists(track => track.Group == key >> 4);
            tracks.Add(new ImportedMidiTrack(name, channel, reader.Program, channel == MidiFileExport.DrumChannel, [.. reader.Notes.OrderBy(note => note.StartBeat).ThenBy(note => note.NoteNumber)])
            {
                Group = key >> 4,
                BankMsb = reader.Bank >> 7,
                BankLsb = reader.Bank & 0x7F,
                Volume = reader.Volume,
                Pan = reader.Pan,
                Controllers = MidiFileImport.ThinControllers(reader.Controllers),
                SystemExclusives = isFirstOfGroup ? [.. messages.Where(entry => entry.Group == key >> 4).Select(entry => entry.Message)] : [],
            });
        }

        return tempo with { Tracks = tracks, LengthBeats = tracks.SelectMany(track => track.Notes).Select(note => note.StartBeat + note.LengthBeats).DefaultIfEmpty(0.0).Max() };
    }

    private static void AddConductor(MidiClipFile file, MidiFileTrack conductor)
    {
        foreach (UniversalMidiPacket packet in MidiClipFile.TextPackets(TrackNameBank, ClipNameStatus, conductor.Name))
        {
            file.Packets.Add(new TimedPacket(0, packet));
        }

        foreach (MidiFileEvent midiEvent in conductor.Events)
        {
            switch (midiEvent.Kind)
            {
                case MidiFileEventKind.Tempo:
                    file.Packets.Add(new TimedPacket(midiEvent.Tick, UniversalMidiPacket.Tempo(60_000_000.0 / midiEvent.Data1)));
                    break;
                case MidiFileEventKind.TimeSignature:
                    file.Packets.Add(new TimedPacket(midiEvent.Tick, UniversalMidiPacket.TimeSignature(midiEvent.Data1, midiEvent.Data2)));
                    break;
                case MidiFileEventKind.KeySignature:
                    file.Packets.Add(new TimedPacket(midiEvent.Tick, new UniversalMidiPacket(
                        UniversalMidiPacket.FlexHeader(0, 5, 0),
                        ((uint)(midiEvent.Data1 & 0xF) << 28) | ((uint)TonicLetter(midiEvent.Data1, midiEvent.Data2 == 1) << 24))));
                    break;
            }
        }
    }

    private static void AddTrackHeader(MidiClipFile file, TrackDefinition track, int channel, int group)
    {
        // Name der Spur: als Text an den Kanal statt an die Gruppe gerichtet.
        foreach (UniversalMidiPacket packet in MidiClipFile.TextPackets(TrackNameBank, 0, track.Name, group))
        {
            file.Packets.Add(new TimedPacket(0, packet with { Word0 = (packet.Word0 & 0xFFC0_FFFFu) | ((uint)channel << 16) }));
        }

        int? bank = track.GmProgram() is { Bank: not 0 } general && channel != MidiFileExport.DrumChannel ? general.Bank << 7 : null;
        file.Packets.Add(new TimedPacket(0, UniversalMidiPacket.ProgramChange(channel, MidiFileExport.GeneralMidiProgram(track), bank, group)));
        double volume = Math.Pow(10.0, Math.Min(0.0, track.VolumeDecibels) / 40.0);
        file.Packets.Add(new TimedPacket(0, UniversalMidiPacket.ControlChange(channel, 7, MidiScaling.FromUnit32(volume), group)));
        file.Packets.Add(new TimedPacket(0, UniversalMidiPacket.ControlChange(channel, 10, MidiScaling.FromBipolar32(track.Pan), group)));
        file.Packets.Add(new TimedPacket(0, UniversalMidiPacket.RegisteredController(channel, 0, UniversalMidiPacket.PerNotePitchBendRangeIndex, (uint)PerNoteBendSemitones << 25, group)));
    }

    private static void AddClip(MidiClipFile file, MidiClipDefinition clip, double clipStartInFile, int channel, int group)
    {
        foreach (ClipControllerPoint point in clip.Controllers ?? [])
        {
            if (point.Beat >= 0.0 && point.Beat < clip.LengthBeats)
            {
                file.Packets.Add(new TimedPacket(ToTicks(clipStartInFile + point.Beat), point.Controller switch
                {
                    ClipControllerPoint.PitchBend => UniversalMidiPacket.PitchBend(channel, MidiScaling.FromBipolar32(point.Value), group),
                    ClipControllerPoint.ChannelPressure => UniversalMidiPacket.ChannelPressure(channel, MidiScaling.FromUnit32(point.Value), group),
                    _ => UniversalMidiPacket.ControlChange(channel, point.Controller, MidiScaling.FromUnit32(point.Value), group),
                }));
            }
        }

        foreach (ClipSystemExclusive message in clip.SystemExclusives ?? [])
        {
            ReadOnlySpan<uint> words = SystemExclusivePackets.FromSevenBit(message.Data, group);
            while (UniversalMidiPacket.TryRead(ref words, out UniversalMidiPacket packet))
            {
                file.Packets.Add(new TimedPacket(ToTicks(clipStartInFile + message.Beat), packet));
            }
        }

        foreach (PlayedNote played in MidiFileExport.PlayedNotes(clip))
        {
            NoteDefinition note = played.Note;
            int noteNumber = Math.Clamp(note.NoteNumber, 0, 127);
            long startTick = ToTicks(clipStartInFile + played.StartBeat);
            long endTick = Math.Max(startTick + 1, ToTicks(clipStartInFile + played.EndBeat));
            if (note.Expression is { Count: > 0 } expression && played.IsFirstRepeat)
            {
                // Zuerst alte Werte der Taste löschen, dann die Werte der Note.
                file.Packets.Add(new TimedPacket(startTick, UniversalMidiPacket.PerNoteManagement(channel, noteNumber, detach: false, reset: true, group)));
                foreach (NoteExpressionPoint point in expression)
                {
                    long tick = ToTicks(clipStartInFile + played.StartBeat + Math.Max(0.0, point.Beat));
                    if (tick < endTick)
                    {
                        file.Packets.Add(new TimedPacket(tick, ToPacket(point, channel, noteNumber, group)));
                    }
                }
            }

            file.Packets.Add(new TimedPacket(startTick, UniversalMidiPacket.NoteOn(channel, noteNumber, Math.Max((ushort)1, MidiScaling.FromUnit16(note.Velocity)), group: group)));
            file.Packets.Add(new TimedPacket(endTick, UniversalMidiPacket.NoteOff(channel, noteNumber, note.ReleaseVelocity is double release ? MidiScaling.FromUnit16(release) : (ushort)0x8000, group)));
        }
    }

    // Gleichzeitige Nachrichten: Loslassen vor allem anderen, Anschläge zuletzt.
    private static void SortPackets(MidiClipFile file)
    {
        List<TimedPacket> ordered = [.. file.Packets.Select((timed, index) => (timed, index)).OrderBy(entry => entry.timed.Tick).ThenBy(entry => OrderOf(entry.timed.Packet)).ThenBy(entry => entry.index).Select(entry => entry.timed)];
        file.Packets.Clear();
        file.Packets.AddRange(ordered);
    }

    private static int OrderOf(in UniversalMidiPacket packet) => packet.MessageType != UmpMessageType.Midi2ChannelVoice
        ? 0
        : (Midi2Status)packet.Status switch
        {
            Midi2Status.NoteOff => 1,
            Midi2Status.NoteOn => 3,
            _ => 2,
        };

    private static UniversalMidiPacket ToPacket(in NoteExpressionPoint point, int channel, int note, int group) => point.Kind switch
    {
        NoteExpressionKind.Pitch => UniversalMidiPacket.PerNotePitchBend(channel, note, MidiScaling.FromBipolar32(point.Value / PerNoteBendSemitones), group),
        NoteExpressionKind.Pressure => UniversalMidiPacket.PolyPressure(channel, note, MidiScaling.FromUnit32(point.Value), group),
        NoteExpressionKind.Timbre => UniversalMidiPacket.RegisteredPerNoteController(channel, note, PerNoteControllers.Brightness, point.Value < 0.0 ? 0x8000_0000u : MidiScaling.FromUnit32(point.Value), group),
        NoteExpressionKind.Volume => UniversalMidiPacket.RegisteredPerNoteController(channel, note, PerNoteControllers.Expression, MidiScaling.FromUnit32(point.Value), group),
        _ => UniversalMidiPacket.RegisteredPerNoteController(channel, note, PerNoteControllers.Pan, MidiScaling.FromBipolar32(point.Value), group),
    };

    private static void ReadFlexData(in UniversalMidiPacket packet, long tick, MidiFileTrack conductor, Dictionary<int, List<byte>> names, List<byte> clipName)
    {
        int statusBank = packet.Data1;
        int status = packet.Data2;
        bool isForChannel = ((packet.Word0 >> 20) & 3) == 0;
        switch (statusBank, status)
        {
            case (0, 0) when packet.Word1 > 0:
                conductor.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.Tempo, Data1: (int)Math.Clamp(packet.Word1 / 100, 1u, 0xFF_FFFFu)));
                break;
            case (0, 1):
                conductor.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.TimeSignature, Data1: Math.Max(1, (int)(packet.Word1 >> 24)), Data2: 1 << Math.Min((int)((packet.Word1 >> 16) & 0xFF), 6)));
                break;
            case (0, 5):
                int sharps = (int)packet.Word1 >> 28;
                int tonic = (int)((packet.Word1 >> 24) & 0xF);
                if (sharps is >= -7 and <= 7)
                {
                    conductor.Events.Add(new MidiFileEvent(tick, MidiFileEventKind.KeySignature, Data1: sharps, Data2: tonic != 0 && tonic == TonicLetter(sharps, isMinor: true) ? 1 : 0));
                }

                break;
            case (TrackNameBank, _) when isForChannel:
                int key = (packet.Group << 4) | packet.Channel;
                if (!names.TryGetValue(key, out List<byte>? name))
                {
                    names[key] = name = [];
                }

                name.AddRange(MidiClipFile.TextBytes(packet));
                break;
            case (TrackNameBank, ClipNameStatus):
                clipName.AddRange(MidiClipFile.TextBytes(packet));
                break;
        }
    }

    // Grundton als Buchstabe (A = 1 … G = 7) zu einer Zahl von Vorzeichen.
    private static int TonicLetter(int sharps, bool isMinor)
    {
        // Jede Quinte geht vier Buchstaben weiter; C-Dur beginnt bei C, a-Moll bei A.
        int letter = (isMinor ? 0 : 2) + (sharps * 4);
        return (((letter % 7) + 7) % 7) + 1;
    }

    private static long ToTicks(double beats) => (long)Math.Round(Math.Max(0.0, beats) * MidiFileExport.TicksPerQuarter);

    /// <summary>Sammelt Noten, Ausdruck und Regler eines Kanals.</summary>
    private sealed class ChannelReader
    {
        private readonly Dictionary<int, OpenNote> _open = [];
        private readonly Dictionary<(int Note, NoteExpressionKind Kind), double> _values = [];
        private double _perNoteBendRange = PerNoteBendSemitones;

        public List<ImportedMidiNote> Notes { get; } = [];

        public List<ClipControllerPoint> Controllers { get; } = [];

        public int Program { get; private set; }

        public int Bank { get; private set; }

        public int? Volume { get; private set; }

        public int? Pan { get; private set; }

        public void Read(in UniversalMidiPacket packet, double beat)
        {
            int number = packet.Data1 & 0x7F;
            uint value = packet.Word1;
            switch ((Midi2Status)packet.Status)
            {
                case Midi2Status.NoteOn:
                    Close(number, beat, null);
                    OpenNote opened = new(beat, MidiScaling.ToUnit16((ushort)(value >> 16)));
                    if (packet.Data2 == 3)
                    {
                        _values[(number, NoteExpressionKind.Pitch)] = ((value & 0xFFFF) / 512.0) - number;
                    }

                    foreach (NoteExpressionKind kind in Enum.GetValues<NoteExpressionKind>())
                    {
                        if (_values.TryGetValue((number, kind), out double current) && current != NoteExpressionPoint.NeutralValue(kind))
                        {
                            opened.Expression.Add(new NoteExpressionPoint(kind, 0.0, current));
                        }
                    }

                    _open[number] = opened;
                    break;
                case Midi2Status.NoteOff:
                    ushort release = (ushort)(value >> 16);
                    Close(number, beat, release == 0x8000 ? null : MidiScaling.ToUnit16(release));
                    break;
                case Midi2Status.PolyPressure:
                    Express(number, NoteExpressionKind.Pressure, MidiScaling.ToUnit32(value), beat);
                    break;
                case Midi2Status.PerNotePitchBend:
                    Express(number, NoteExpressionKind.Pitch, MidiScaling.ToBipolar32(value) * _perNoteBendRange, beat);
                    break;
                case Midi2Status.RegisteredPerNoteController:
                    switch (packet.Data2)
                    {
                        case PerNoteControllers.Pitch:
                            Express(number, NoteExpressionKind.Pitch, (value / 33_554_432.0) - number, beat);
                            break;
                        case PerNoteControllers.Volume or PerNoteControllers.Expression:
                            Express(number, NoteExpressionKind.Volume, MidiScaling.ToUnit32(value), beat);
                            break;
                        case PerNoteControllers.Pan:
                            Express(number, NoteExpressionKind.Pan, MidiScaling.ToBipolar32(value), beat);
                            break;
                        case PerNoteControllers.Brightness:
                            Express(number, NoteExpressionKind.Timbre, MidiScaling.ToUnit32(value), beat);
                            break;
                    }

                    break;
                case Midi2Status.PerNoteManagement when (packet.Word0 & 1) != 0:
                    foreach (NoteExpressionKind kind in Enum.GetValues<NoteExpressionKind>())
                    {
                        _values.Remove((number, kind));
                    }

                    break;
                case Midi2Status.RegisteredController when number == 0 && packet.Data2 == UniversalMidiPacket.PerNotePitchBendRangeIndex:
                    _perNoteBendRange = (value >> 25) + (((value >> 18) & 0x7F) / 100.0);
                    break;
                case Midi2Status.ProgramChange when Notes.Count == 0 && _open.Count == 0:
                    Program = (int)((value >> 24) & 0x7F);
                    Bank = (packet.Word0 & 1) != 0 ? (int)(((value >> 1) & 0x3F80) | (value & 0x7F)) : 0;
                    break;
                case Midi2Status.ControlChange when number == 7:
                    Volume ??= (int)(value >> 25);
                    break;
                case Midi2Status.ControlChange when number == 10:
                    Pan ??= (int)(value >> 25);
                    break;
                case Midi2Status.ControlChange when number < 120:
                    Controllers.Add(new ClipControllerPoint(number, beat, MidiScaling.ToUnit32(value)));
                    break;
                case Midi2Status.ChannelPressure:
                    Controllers.Add(new ClipControllerPoint(ClipControllerPoint.ChannelPressure, beat, MidiScaling.ToUnit32(value)));
                    break;
                case Midi2Status.PitchBend:
                    Controllers.Add(new ClipControllerPoint(ClipControllerPoint.PitchBend, beat, MidiScaling.ToBipolar32(value)));
                    break;
            }
        }

        public void Finish(double endBeat)
        {
            foreach (int note in _open.Keys.ToArray())
            {
                Close(note, endBeat, null);
            }
        }

        private void Express(int note, NoteExpressionKind kind, double value, double beat)
        {
            _values[(note, kind)] = value;
            if (_open.TryGetValue(note, out OpenNote? open))
            {
                open.Expression.Add(new NoteExpressionPoint(kind, beat - open.StartBeat, value));
            }
        }

        private void Close(int note, double beat, double? releaseVelocity)
        {
            if (_open.Remove(note, out OpenNote? open))
            {
                Notes.Add(new ImportedMidiNote(open.StartBeat, Math.Max(MinimumNoteBeats, beat - open.StartBeat), note, open.Velocity)
                {
                    ReleaseVelocity = releaseVelocity,
                    Expression = open.Expression.Count > 0 ? open.Expression : null,
                });
            }
        }

        private sealed class OpenNote(double startBeat, double velocity)
        {
            public double StartBeat { get; } = startBeat;

            public double Velocity { get; } = velocity;

            public List<NoteExpressionPoint> Expression { get; } = [];
        }
    }
}
