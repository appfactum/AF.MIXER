namespace AF.Mixer.Model.Interchange;

/// <summary>Eine Note aus einer MIDI-Datei (Positionen in Viertelnoten ab Dateianfang).</summary>
/// <param name="StartBeat">Beginn.</param>
/// <param name="LengthBeats">Dauer.</param>
/// <param name="NoteNumber">MIDI-Note.</param>
/// <param name="Velocity">Anschlag 0–1.</param>
public sealed record ImportedMidiNote(double StartBeat, double LengthBeats, int NoteNumber, double Velocity)
{
    /// <summary>Loslass-Anschlag 0–1; null ohne Angabe.</summary>
    public double? ReleaseVelocity { get; init; }

    /// <summary>Ausdruck dieser Note; null ohne.</summary>
    public List<NoteExpressionPoint>? Expression { get; init; }
}

/// <summary>Eine Instrumentspur aus einer MIDI-Datei (je Spur und Kanal eine).</summary>
/// <param name="Name">Name (Spurname der Datei; leer, wenn die Datei keinen nennt).</param>
/// <param name="Channel">MIDI-Kanal 0–15.</param>
/// <param name="Program">General-MIDI-Programm 0–127 (0 ohne Programmwechsel).</param>
/// <param name="IsDrums">True auf Kanal 10.</param>
/// <param name="Notes">Noten, nach Beginn sortiert.</param>
public sealed record ImportedMidiTrack(string Name, int Channel, int Program, bool IsDrums, IReadOnlyList<ImportedMidiNote> Notes)
{
    /// <summary>Bankwahl, Controller 0, beim ersten Programmwechsel (0, wenn die Datei keine nennt).</summary>
    public int BankMsb { get; init; }

    /// <summary>Bankwahl, Controller 32, beim ersten Programmwechsel.</summary>
    public int BankLsb { get; init; }

    /// <summary>Lautstärke des Kanals (Controller 7, 0 … 127); null, wenn die Datei keine nennt.</summary>
    public int? Volume { get; init; }

    /// <summary>Panorama des Kanals (Controller 10, 0 … 127, 64 = Mitte); null ohne Angabe.</summary>
    public int? Pan { get; init; }

    /// <summary>Hall-Anteil (Controller 91, 0 … 127); null ohne Angabe.</summary>
    public int? Reverb { get; init; }

    /// <summary>Chorus-Anteil (Controller 93, 0 … 127); null ohne Angabe.</summary>
    public int? Chorus { get; init; }

    /// <summary>Bereich des Pitch-Bend-Rads in Halbtönen (RPN 0); null ohne Angabe.</summary>
    public int? BendRangeSemitones { get; init; }

    /// <summary>Gruppe 0 … 15 (nur MIDI-2.0-Clip-Dateien).</summary>
    public int Group { get; init; }

    /// <summary>Verläufe von Tonhöhenrad, Modulationsrad, Pedalen und Druck, in Schlägen ab Dateianfang.</summary>
    public IReadOnlyList<ClipControllerPoint> Controllers { get; init; } = [];

    /// <summary>System-Exclusive-Nachrichten.</summary>
    public IReadOnlyList<ClipSystemExclusive> SystemExclusives { get; init; } = [];

    /// <summary>Programmwechsel nach dem ersten: Position in Schlägen und neues Programm.</summary>
    public IReadOnlyList<(double Beat, int Program)> ProgramChanges { get; init; } = [];
}

/// <summary>Inhalt einer MIDI-Datei, bereit zum Übernehmen ins Projekt.</summary>
/// <param name="Name">Name (Spurname der ersten Spur).</param>
/// <param name="Tracks">Spuren mit Noten.</param>
/// <param name="StartTempo">Tempo am Anfang in BPM.</param>
/// <param name="TempoChanges">Tempowechsel danach (als Sprünge).</param>
/// <param name="Numerator">Zähler der Anfangstaktart.</param>
/// <param name="Denominator">Nenner der Anfangstaktart.</param>
/// <param name="TimeSignatureChanges">Taktartwechsel danach (auf ganze Takte gerundet).</param>
/// <param name="KeyRootPitchClass">Grundton laut Datei, null ohne Tonartangabe.</param>
/// <param name="KeyIsMinor">Moll laut Datei.</param>
/// <param name="LengthBeats">Ende der letzten Note.</param>
public sealed record MidiImportResult(
    string Name,
    IReadOnlyList<ImportedMidiTrack> Tracks,
    double StartTempo,
    IReadOnlyList<TempoChangeDefinition> TempoChanges,
    int Numerator,
    int Denominator,
    IReadOnlyList<TimeSignatureChangeDefinition> TimeSignatureChanges,
    int? KeyRootPitchClass,
    bool KeyIsMinor,
    double LengthBeats)
{
    /// <summary>
    /// Standard, den die Datei ansagt (Reset-Befehl am Anfang): „GM“, „GM2“, „GS“ oder „XG“; leer ohne Ansage.
    /// Bestimmt, wie Bankwahl-Befehle zu lesen sind.
    /// </summary>
    public string Standard { get; init; } = string.Empty;

    /// <summary>Zahl aller Noten.</summary>
    public int NoteCount => Tracks.Sum(track => track.Notes.Count);

    /// <summary>Übernimmt Tempo, Taktart und (wenn angegeben) Tonart ins Projekt.</summary>
    public void ApplyTempoAndMeter(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        project.TempoBeatsPerMinute = StartTempo;
        project.TempoChanges = [.. TempoChanges.Select(change => new TempoChangeDefinition { Beat = change.Beat, BeatsPerMinute = change.BeatsPerMinute, IsRamp = change.IsRamp })];
        project.TimeSignatureNumerator = Numerator;
        project.TimeSignatureDenominator = Denominator;
        project.TimeSignatureChanges = [.. TimeSignatureChanges.Select(change => new TimeSignatureChangeDefinition { Bar = change.Bar, Numerator = change.Numerator, Denominator = change.Denominator })];
        if (KeyRootPitchClass is int root)
        {
            project.KeyRootPitchClass = root;
            project.KeyIsMinor = KeyIsMinor;
        }
    }

    /// <summary>Clip mit den Noten einer Spur ab <paramref name="startBeat"/> (Länge auf ganze Takte aufgerundet).</summary>
    public static MidiClipDefinition CreateClip(ImportedMidiTrack track, double startBeat, MeterMap meter, string name)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(meter);
        double lastEnd = track.Notes.Count == 0 ? 0.0 : track.Notes.Max(note => note.StartBeat + note.LengthBeats);
        int endBar = meter.BarAtBeat(startBeat + lastEnd - 1e-6) + 1;
        double length = Math.Max(meter.BarLengthAt(startBeat), meter.BarStartBeat(endBar) - startBeat);
        return new MidiClipDefinition
        {
            Name = name,
            StartBeat = startBeat,
            LengthBeats = length,
            Notes = [.. track.Notes.Select(note => new NoteDefinition
            {
                StartBeat = note.StartBeat,
                LengthBeats = note.LengthBeats,
                NoteNumber = note.NoteNumber,
                Velocity = note.Velocity,
                ReleaseVelocity = note.ReleaseVelocity,
                Expression = note.Expression is null ? null : [.. note.Expression],
            })],
            Controllers = track.Controllers.Count > 0 ? [.. track.Controllers] : null,
            SystemExclusives = track.SystemExclusives.Count > 0 ? [.. track.SystemExclusives] : null,
        };
    }
}

/// <summary>
/// Liest Noten, Tempo, Taktart und Tonart aus einer Standard-MIDI-Datei. Format 0 wird nach Kanälen aufgeteilt,
/// in Format 1 jede Spur (und darin jeder benutzte Kanal) zu einer eigenen Spur.
/// </summary>
public static class MidiFileImport
{
    private const double MinimumNoteBeats = 1.0 / 64.0;

    /// <summary>Liest eine Datei.</summary>
    /// <exception cref="InvalidDataException">Wenn die Datei keine gültige Standard-MIDI-Datei ist.</exception>
    public static MidiImportResult Load(string filePath)
    {
        Span<byte> start = stackalloc byte[8];
        using (FileStream stream = File.OpenRead(filePath))
        {
            start = start[..stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false)];
        }

        return AF.Mixer.Midi.MidiClipFile.IsClipFile(start)
            ? MidiClipInterchange.Import(AF.Mixer.Midi.MidiClipFile.Load(filePath))
            : Import(StandardMidiFile.Load(filePath));
    }

    /// <summary>Wertet eine gelesene Datei aus.</summary>
    public static MidiImportResult Import(StandardMidiFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        double ticksPerQuarter = file.TicksPerQuarter;
        List<MidiFileEvent> allEvents = [.. file.Tracks.SelectMany(track => track.Events)];

        // Tempo: erster Wert am Anfang, danach Sprünge (gleiche Werte zusammengefasst).
        List<(double Beat, double Tempo)> tempos = [.. allEvents
            .Where(midiEvent => midiEvent.Kind == MidiFileEventKind.Tempo)
            .OrderBy(midiEvent => midiEvent.Tick)
            .Select(midiEvent => (midiEvent.Tick / ticksPerQuarter, Math.Round(60_000_000.0 / midiEvent.Data1, 3)))];
        double startTempo = 120.0;
        List<TempoChangeDefinition> tempoChanges = [];
        foreach ((double beat, double tempo) in tempos)
        {
            double clamped = Math.Clamp(tempo, TempoMap.MinimumBeatsPerMinute, TempoMap.MaximumBeatsPerMinute);
            if (beat < 1e-9)
            {
                startTempo = clamped;
                continue;
            }

            double previous = tempoChanges.Count > 0 ? tempoChanges[^1].BeatsPerMinute : startTempo;
            if (Math.Abs(previous - clamped) < 0.005)
            {
                continue;
            }

            if (tempoChanges.Count > 0 && Math.Abs(tempoChanges[^1].Beat - beat) < 1e-9)
            {
                tempoChanges[^1].BeatsPerMinute = clamped;
                continue;
            }

            tempoChanges.Add(new TempoChangeDefinition { Beat = beat, BeatsPerMinute = clamped });
        }

        // Taktart: am Anfang die erste, danach Wechsel auf den Takt gerechnet, in dem sie stehen.
        int numerator = 4;
        int denominator = 4;
        List<TimeSignatureChangeDefinition> signatureChanges = [];
        ProjectDocument meterProject = new();
        foreach (MidiFileEvent signature in allEvents.Where(midiEvent => midiEvent.Kind == MidiFileEventKind.TimeSignature).OrderBy(midiEvent => midiEvent.Tick))
        {
            int signatureNumerator = Math.Clamp(signature.Data1, 1, 32);
            int signatureDenominator = signature.Data2 is 2 or 4 or 8 or 16 ? signature.Data2 : 4;
            double beat = signature.Tick / ticksPerQuarter;
            if (beat < 1e-9)
            {
                numerator = signatureNumerator;
                denominator = signatureDenominator;
                meterProject.TimeSignatureNumerator = numerator;
                meterProject.TimeSignatureDenominator = denominator;
                continue;
            }

            MeterMap meter = MeterMap.FromProject(meterProject);
            int bar = meter.BarAtBeat(beat);
            if (beat - meter.BarStartBeat(bar) > meter.BarLengthAt(beat) / 2.0)
            {
                bar++;
            }

            MeterSegment current = meter.SegmentAtBar(bar);
            if (current.Numerator == signatureNumerator && current.Denominator == signatureDenominator)
            {
                continue;
            }

            meterProject.TimeSignatureChanges.RemoveAll(change => change.Bar == bar);
            meterProject.TimeSignatureChanges.Add(new TimeSignatureChangeDefinition { Bar = Math.Max(1, bar), Numerator = signatureNumerator, Denominator = signatureDenominator });
        }

        signatureChanges.AddRange(meterProject.TimeSignatureChanges.OrderBy(change => change.Bar));

        // Tonart: die erste Angabe.
        int? keyRoot = null;
        bool keyIsMinor = false;
        if (allEvents.Where(midiEvent => midiEvent.Kind == MidiFileEventKind.KeySignature).MinBy(midiEvent => midiEvent.Tick) is MidiFileEvent keySignature)
        {
            keyIsMinor = keySignature.Data2 == 1;
            int majorRoot = (((keySignature.Data1 * 7) % 12) + 12) % 12;
            keyRoot = keyIsMinor ? (majorRoot + 9) % 12 : majorRoot;
        }

        List<ImportedMidiTrack> tracks = [];
        string fileName = file.Tracks.Count > 0 ? file.Tracks[0].Name : string.Empty;
        foreach (MidiFileTrack track in file.Tracks)
        {
            tracks.AddRange(ExtractTracks(track, ticksPerQuarter, file.Format == 0));
        }

        double length = tracks.SelectMany(track => track.Notes).Select(note => note.StartBeat + note.LengthBeats).DefaultIfEmpty(0.0).Max();
        return new MidiImportResult(fileName, tracks, startTempo, tempoChanges, numerator, denominator, signatureChanges, keyRoot, keyIsMinor, length)
        {
            Standard = DetectStandard(allEvents),
        };
    }

    // Reset-Befehle: „GM ein“ (7E 7F 09 01), „GM2 ein“ (7E 7F 09 03), GS-Reset (41 .. 42 12 40 00 7F 00), „XG ein“
    // (43 1n 4C 00 00 7E 00). Der letzte Befehl vor den Noten gilt; GS und XG gehen dem schlichten „GM ein“ vor.
    private static string DetectStandard(List<MidiFileEvent> events)
    {
        string standard = string.Empty;
        foreach (MidiFileEvent midiEvent in events.Where(candidate => candidate.Kind == MidiFileEventKind.SystemExclusive && candidate.Payload is not null).OrderBy(candidate => candidate.Tick))
        {
            byte[] data = midiEvent.Payload!;
            int start = data.Length > 0 && data[0] == 0xF0 ? 1 : 0;
            ReadOnlySpan<byte> body = data.AsSpan(start);
            if (body.Length >= 4 && body[0] == 0x7E && body[2] == 0x09 && body[3] == 0x03)
            {
                standard = "GM2";
            }
            else if (body.Length >= 4 && body[0] == 0x7E && body[2] == 0x09 && body[3] == 0x01)
            {
                standard = standard.Length == 0 ? "GM" : standard;
            }
            else if (body.Length >= 8 && body[0] == 0x41 && body[2] == 0x42 && body[3] == 0x12 && body[4] == 0x40 && body[5] == 0x00 && body[6] == 0x7F)
            {
                standard = "GS";
            }
            else if (body.Length >= 7 && body[0] == 0x43 && (body[1] & 0xF0) == 0x10 && body[2] == 0x4C && body[3] == 0x00 && body[4] == 0x00 && body[5] == 0x7E)
            {
                standard = "XG";
            }
        }

        return standard;
    }

    private static IEnumerable<ImportedMidiTrack> ExtractTracks(MidiFileTrack track, double ticksPerQuarter, bool isSingleTrackFile)
    {
        Dictionary<int, List<ImportedMidiNote>> notesByChannel = [];
        Dictionary<int, int> programByChannel = [];
        Dictionary<int, int> currentProgram = [];
        Dictionary<int, (int Msb, int Lsb)> bankNow = [];
        Dictionary<int, (int Msb, int Lsb)> bankByChannel = [];
        Dictionary<int, List<(double Beat, int Program)>> programChanges = [];
        Dictionary<(int Channel, int Controller), int> firstController = [];
        Dictionary<int, (int Msb, int Lsb)> selectedParameter = [];
        Dictionary<int, int> bendRangeByChannel = [];
        HashSet<int> channelsWithNotes = [];
        Dictionary<(int Channel, int Note), Queue<(long Tick, int Velocity)>> openNotes = [];
        Dictionary<int, List<ClipControllerPoint>> controllersByChannel = [];
        Dictionary<(int Channel, int Note), List<(long Tick, double Value)>> pressures = [];
        List<ClipSystemExclusive> systemExclusives = [];
        long lastTick = 0;
        foreach (MidiFileEvent midiEvent in track.Events.Select((midiEvent, index) => (midiEvent, index))
                     .OrderBy(entry => entry.midiEvent.Tick)
                     .ThenBy(entry => entry.midiEvent.Kind == MidiFileEventKind.NoteOff ? 0 : 1)
                     .ThenBy(entry => entry.index)
                     .Select(entry => entry.midiEvent))
        {
            lastTick = Math.Max(lastTick, midiEvent.Tick);
            CollectControlData(midiEvent, ticksPerQuarter, controllersByChannel, pressures, systemExclusives);
            switch (midiEvent.Kind)
            {
                case MidiFileEventKind.ProgramChange:
                    if (!channelsWithNotes.Contains(midiEvent.Channel) || !programByChannel.ContainsKey(midiEvent.Channel))
                    {
                        // Vor der ersten Note (oder der erste Wechsel überhaupt): der Klang, mit dem der Kanal beginnt.
                        programByChannel[midiEvent.Channel] = midiEvent.Data1;
                        bankByChannel[midiEvent.Channel] = bankNow.GetValueOrDefault(midiEvent.Channel);
                    }
                    else if (currentProgram.GetValueOrDefault(midiEvent.Channel, programByChannel.GetValueOrDefault(midiEvent.Channel)) != midiEvent.Data1)
                    {
                        if (!programChanges.TryGetValue(midiEvent.Channel, out List<(double Beat, int Program)>? changes))
                        {
                            changes = [];
                            programChanges[midiEvent.Channel] = changes;
                        }

                        changes.Add((midiEvent.Tick / ticksPerQuarter, midiEvent.Data1));
                    }

                    currentProgram[midiEvent.Channel] = midiEvent.Data1;
                    break;
                case MidiFileEventKind.ControlChange:
                    (int msb, int lsb) = bankNow.GetValueOrDefault(midiEvent.Channel);
                    (int parameterMsb, int parameterLsb) = selectedParameter.GetValueOrDefault(midiEvent.Channel, (127, 127));
                    switch (midiEvent.Data1)
                    {
                        case 0:
                            bankNow[midiEvent.Channel] = (midiEvent.Data2, lsb);
                            break;
                        case 32:
                            bankNow[midiEvent.Channel] = (msb, midiEvent.Data2);
                            break;
                        case 7 or 10 or 91 or 93:
                            firstController.TryAdd((midiEvent.Channel, midiEvent.Data1), midiEvent.Data2);
                            break;
                        case 101:
                            selectedParameter[midiEvent.Channel] = (midiEvent.Data2, parameterLsb);
                            break;
                        case 100:
                            selectedParameter[midiEvent.Channel] = (parameterMsb, midiEvent.Data2);
                            break;
                        case 6 when parameterMsb == 0 && parameterLsb == 0:
                            bendRangeByChannel.TryAdd(midiEvent.Channel, Math.Clamp(midiEvent.Data2, 0, 24));
                            break;
                    }

                    break;
                case MidiFileEventKind.NoteOn:
                    channelsWithNotes.Add(midiEvent.Channel);
                    (int, int) key = (midiEvent.Channel, midiEvent.Data1);
                    if (!openNotes.TryGetValue(key, out Queue<(long Tick, int Velocity)>? queue))
                    {
                        queue = new Queue<(long Tick, int Velocity)>();
                        openNotes[key] = queue;
                    }

                    queue.Enqueue((midiEvent.Tick, midiEvent.Data2));
                    break;
                case MidiFileEventKind.NoteOff:
                    if (openNotes.TryGetValue((midiEvent.Channel, midiEvent.Data1), out Queue<(long Tick, int Velocity)>? openQueue) && openQueue.Count > 0)
                    {
                        (long startTick, int velocity) = openQueue.Dequeue();
                        AddNote(notesByChannel, midiEvent.Channel, midiEvent.Data1, startTick, midiEvent.Tick, velocity, ticksPerQuarter);
                    }

                    break;
            }
        }

        // Nie losgelassene Noten enden mit dem letzten Ereignis der Spur.
        foreach (((int channel, int note), Queue<(long Tick, int Velocity)> queue) in openNotes)
        {
            foreach ((long startTick, int velocity) in queue)
            {
                AddNote(notesByChannel, channel, note, startTick, Math.Max(lastTick, startTick + 1), velocity, ticksPerQuarter);
            }
        }

        AttachPressures(notesByChannel, pressures, ticksPerQuarter);
        bool hasSeveralChannels = notesByChannel.Count > 1;
        int firstChannel = notesByChannel.Count > 0 ? notesByChannel.Keys.Min() : -1;
        foreach ((int channel, List<ImportedMidiNote> notes) in notesByChannel.OrderBy(entry => entry.Key))
        {
            // In Format 0 ist der Spurname meist der Songtitel; dann bleibt der Name leer (die Oberfläche nennt den Kanal).
            string trackName = isSingleTrackFile ? string.Empty : track.Name.Trim();
            string name = hasSeveralChannels && trackName.Length > 0
                ? trackName + " #" + (channel + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : trackName;
            yield return new ImportedMidiTrack(
                name,
                channel,
                programByChannel.GetValueOrDefault(channel),
                channel == MidiFileExport.DrumChannel,
                [.. notes.OrderBy(note => note.StartBeat).ThenBy(note => note.NoteNumber)])
            {
                BankMsb = bankByChannel.GetValueOrDefault(channel).Msb,
                BankLsb = bankByChannel.GetValueOrDefault(channel).Lsb,
                Volume = firstController.TryGetValue((channel, 7), out int volume) ? volume : null,
                Pan = firstController.TryGetValue((channel, 10), out int pan) ? pan : null,
                Reverb = firstController.TryGetValue((channel, 91), out int reverb) ? reverb : null,
                Chorus = firstController.TryGetValue((channel, 93), out int chorus) ? chorus : null,
                BendRangeSemitones = bendRangeByChannel.TryGetValue(channel, out int bendRange) ? bendRange : null,
                ProgramChanges = programChanges.TryGetValue(channel, out List<(double Beat, int Program)>? laterChanges) ? laterChanges : [],
                Controllers = controllersByChannel.TryGetValue(channel, out List<ClipControllerPoint>? controllers) ? ThinControllers(controllers) : [],
                SystemExclusives = channel == firstChannel ? systemExclusives : [],
            };
        }
    }

    /// <summary>Verläufe ohne überflüssige Werte; Regler, die immer in Ruhelage bleiben, entfallen.</summary>
    internal static List<ClipControllerPoint> ThinControllers(List<ClipControllerPoint> controllers) =>
    [
        .. controllers.GroupBy(point => point.Controller)
            .Where(group => group.Any(point => Math.Abs(point.Value) > 1e-4))
            .SelectMany(group => ClipExpression.Thin([.. group.OrderBy(point => point.Beat)], 1e-4, point => point.Beat, point => point.Value))
            .OrderBy(point => point.Beat),
    ];

    private static void CollectControlData(
        MidiFileEvent midiEvent,
        double ticksPerQuarter,
        Dictionary<int, List<ClipControllerPoint>> controllers,
        Dictionary<(int Channel, int Note), List<(long Tick, double Value)>> pressures,
        List<ClipSystemExclusive> systemExclusives)
    {
        (int Controller, double Value)? point = midiEvent.Kind switch
        {
            MidiFileEventKind.PitchBend => (ClipControllerPoint.PitchBend, Math.Clamp((midiEvent.Data1 - 8192) / 8192.0, -1.0, 1.0)),
            MidiFileEventKind.ChannelPressure => (ClipControllerPoint.ChannelPressure, midiEvent.Data1 / 127.0),
            MidiFileEventKind.ControlChange when midiEvent.Data1 is 1 or 2 or 11 or 64 or 66 or 67 or 74 => (midiEvent.Data1, midiEvent.Data2 / 127.0),
            _ => null,
        };
        if (point is var (controller, value))
        {
            if (!controllers.TryGetValue(midiEvent.Channel, out List<ClipControllerPoint>? points))
            {
                controllers[midiEvent.Channel] = points = [];
            }

            points.Add(new ClipControllerPoint(controller, midiEvent.Tick / ticksPerQuarter, value));
        }
        else if (midiEvent.Kind == MidiFileEventKind.PolyPressure)
        {
            if (!pressures.TryGetValue((midiEvent.Channel, midiEvent.Data1), out List<(long Tick, double Value)>? values))
            {
                pressures[(midiEvent.Channel, midiEvent.Data1)] = values = [];
            }

            values.Add((midiEvent.Tick, midiEvent.Data2 / 127.0));
        }
        else if (midiEvent.Kind == MidiFileEventKind.SystemExclusive && midiEvent.Payload is { Length: > 1 } payload && payload[^1] == 0xF7)
        {
            systemExclusives.Add(new ClipSystemExclusive(midiEvent.Tick / ticksPerQuarter, [0xF0, .. payload]));
        }
    }

    // Druck einzelner Tasten gehört zu der Note, die gerade klingt.
    private static void AttachPressures(Dictionary<int, List<ImportedMidiNote>> notesByChannel, Dictionary<(int Channel, int Note), List<(long Tick, double Value)>> pressures, double ticksPerQuarter)
    {
        foreach (((int channel, int noteNumber), List<(long Tick, double Value)> values) in pressures)
        {
            if (!notesByChannel.TryGetValue(channel, out List<ImportedMidiNote>? notes))
            {
                continue;
            }

            for (int noteIndex = 0; noteIndex < notes.Count; noteIndex++)
            {
                ImportedMidiNote note = notes[noteIndex];
                if (note.NoteNumber != noteNumber)
                {
                    continue;
                }

                List<NoteExpressionPoint> points = [.. values.Select(entry => (Beat: (entry.Tick / ticksPerQuarter) - note.StartBeat, entry.Value))
                    .Where(entry => entry.Beat >= -1e-9 && entry.Beat < note.LengthBeats)
                    .Select(entry => new NoteExpressionPoint(NoteExpressionKind.Pressure, Math.Max(0.0, entry.Beat), entry.Value))];
                if (points.Count > 0)
                {
                    notes[noteIndex] = note with { Expression = points };
                }
            }
        }
    }

    private static void AddNote(Dictionary<int, List<ImportedMidiNote>> notesByChannel, int channel, int noteNumber, long startTick, long endTick, int velocity, double ticksPerQuarter)
    {
        if (!notesByChannel.TryGetValue(channel, out List<ImportedMidiNote>? notes))
        {
            notes = [];
            notesByChannel[channel] = notes;
        }

        double startBeat = startTick / ticksPerQuarter;
        double lengthBeats = Math.Max(MinimumNoteBeats, (endTick - startTick) / ticksPerQuarter);
        notes.Add(new ImportedMidiNote(startBeat, lengthBeats, noteNumber, Math.Clamp(velocity / 127.0, 0.0, 1.0)));
    }
}
