namespace AF.Mixer.Model.Interchange;

/// <summary>
/// Projekt oder Clip als Standard-MIDI-Datei (Format 1): Spur 1 trägt Tempo, Taktart und Tonart, danach eine Spur
/// je Instrumentspur mit Name, Kanal, Programm (General MIDI, so gut es passt), Lautstärke, Panorama und Noten.
/// Noten klingen wie in der Wiedergabe (Swing, Wirbel, Wahrscheinlichkeit, Stumm). Gleitende Tempoübergänge werden in
/// Sechzehntel-Stufen geschrieben, deren Dauer genau stimmt.
/// </summary>
public static class MidiFileExport
{
    /// <summary>Zeitbasis der geschriebenen Dateien.</summary>
    public const int TicksPerQuarter = 960;

    /// <summary>Kanal der Schlagzeugspuren (General MIDI: Kanal 10).</summary>
    public const int DrumChannel = 9;

    private const double RampStepBeats = 0.25;

    /// <summary>Wandelt ein Projekt in eine MIDI-Datei.</summary>
    /// <param name="project">Projekt.</param>
    /// <param name="includeMutedTracks">True: auch stummgeschaltete Spuren schreiben.</param>
    public static StandardMidiFile FromProject(ProjectDocument project, bool includeMutedTracks = false)
    {
        ArgumentNullException.ThrowIfNull(project);
        StandardMidiFile file = new(1, TicksPerQuarter);
        file.Tracks.Add(CreateConductorTrack(project, project.Name, 0.0));
        int nextChannel = 0;
        foreach (TrackDefinition track in project.Tracks)
        {
            if (track.InstrumentKind == InstrumentKind.Audio || (track.IsMuted && !includeMutedTracks))
            {
                continue;
            }

            bool isDrums = track.IsDrumTrack();
            int channel = isDrums ? DrumChannel : nextChannel;
            if (!isDrums)
            {
                nextChannel = (nextChannel + 1) % 16;
                if (nextChannel == DrumChannel)
                {
                    nextChannel++;
                }
            }

            MidiFileTrack midiTrack = CreateInstrumentTrack(track, channel);
            foreach (MidiClipDefinition clip in track.Clips.Where(clip => !clip.IsAudio))
            {
                AddClipNotes(midiTrack, clip, clip.StartBeat, channel);
            }

            file.Tracks.Add(midiTrack);
        }

        return file;
    }

    /// <summary>Wandelt einen Clip in eine MIDI-Datei (Clip beginnt bei Takt 1; Tempo und Taktart ab Clipanfang).</summary>
    public static StandardMidiFile FromClip(ProjectDocument project, TrackDefinition track, MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(clip);
        StandardMidiFile file = new(1, TicksPerQuarter);
        string name = string.IsNullOrWhiteSpace(clip.Name) ? track.Name : clip.Name;
        file.Tracks.Add(CreateConductorTrack(project, name, clip.StartBeat));
        int channel = track.IsDrumTrack() ? DrumChannel : 0;
        MidiFileTrack midiTrack = CreateInstrumentTrack(track, channel);
        AddClipNotes(midiTrack, clip, 0.0, channel);
        file.Tracks.Add(midiTrack);
        return file;
    }

    /// <summary>General-MIDI-Programm, das dem Instrument einer Spur am nächsten kommt.</summary>
    public static int GeneralMidiProgram(TrackDefinition track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.GmProgram() is { } general)
        {
            // AF GMSynth: genau das gewählte Programm.
            return general.Program;
        }

        string preset = track.PresetIdentifier.ToUpperInvariant();
        return track.InstrumentKind switch
        {
            InstrumentKind.Keys or InstrumentKind.Piano or InstrumentKind.ElectricPiano when preset.Contains("CLAV", StringComparison.Ordinal) => 7,
            InstrumentKind.Keys or InstrumentKind.Piano or InstrumentKind.ElectricPiano when preset.Contains("HARPSI", StringComparison.Ordinal) || preset.Contains("CEMB", StringComparison.Ordinal) => 6,
            InstrumentKind.Keys or InstrumentKind.ElectricPiano when preset.Contains("EPIANO", StringComparison.Ordinal) || preset.Contains("TINE", StringComparison.Ordinal) || preset.Contains("REED", StringComparison.Ordinal) || track.InstrumentKind == InstrumentKind.ElectricPiano => 4,
            InstrumentKind.Keys or InstrumentKind.Piano => 0,
            InstrumentKind.Organ => 16,
            InstrumentKind.FmSynth when preset.Contains("BASS", StringComparison.Ordinal) => 38,
            InstrumentKind.FmSynth => 5,
            InstrumentKind.MonoSynth when preset.Contains("BASS", StringComparison.Ordinal) => 38,
            InstrumentKind.MonoSynth when preset.Contains("PAD", StringComparison.Ordinal) || preset.Contains("DRONE", StringComparison.Ordinal) => 89,
            InstrumentKind.MonoSynth => 81,
            InstrumentKind.Supersaw when preset.Contains("PAD", StringComparison.Ordinal) => 90,
            InstrumentKind.Supersaw => 81,
            InstrumentKind.Wavetable when preset.Contains("BASS", StringComparison.Ordinal) => 39,
            InstrumentKind.Wavetable when preset.Contains("PAD", StringComparison.Ordinal) || preset.Contains("STRING", StringComparison.Ordinal) => 89,
            InstrumentKind.Wavetable => 81,
            InstrumentKind.Poly when preset.Contains("BASS", StringComparison.Ordinal) => 38,
            InstrumentKind.Poly when preset.Contains("BRASS", StringComparison.Ordinal) => 62,
            InstrumentKind.Poly when preset.Contains("PAD", StringComparison.Ordinal) || preset.Contains("STRING", StringComparison.Ordinal) => 50,
            InstrumentKind.Poly => 90,
            InstrumentKind.Rack when preset.Contains("BASS", StringComparison.Ordinal) => 38,
            InstrumentKind.Rack => 81,
            InstrumentKind.Swarm => 94,
            InstrumentKind.Materia when preset.Contains("BASS", StringComparison.Ordinal) => 32,
            InstrumentKind.Materia => 12,
            InstrumentKind.Vector when preset.Contains("BASS", StringComparison.Ordinal) => 32,
            InstrumentKind.Vector when preset.Contains("LEAD", StringComparison.Ordinal) => 81,
            InstrumentKind.Vector => 95,
            InstrumentKind.Nebula when preset.Contains("BASS", StringComparison.Ordinal) => 32,
            InstrumentKind.Nebula when preset.Contains("LEAD", StringComparison.Ordinal) => 81,
            InstrumentKind.Nebula => 95,
            InstrumentKind.Prisma when preset.Contains("BASS", StringComparison.Ordinal) => 32,
            InstrumentKind.Prisma when preset.Contains("LEAD", StringComparison.Ordinal) => 81,
            InstrumentKind.Prisma => 95,
            _ => 0,
        };
    }

    /// <summary>Vorzeichen der Tonart (−7 … +7) für Grundton und Tongeschlecht.</summary>
    public static int KeySignatureSharps(int rootPitchClass, bool isMinor)
    {
        int majorRoot = ((rootPitchClass % 12) + 12 + (isMinor ? 3 : 0)) % 12;
        return majorRoot switch
        {
            0 => 0,
            7 => 1,
            2 => 2,
            9 => 3,
            4 => 4,
            11 => 5,
            6 => 6,
            1 => -5,
            8 => -4,
            3 => -3,
            10 => -2,
            _ => -1,
        };
    }

    private static MidiFileTrack CreateConductorTrack(ProjectDocument project, string name, double startBeat)
    {
        MidiFileTrack conductor = new();
        conductor.Events.Add(new MidiFileEvent(0, MidiFileEventKind.TrackName, Text: name));

        MeterMap meter = MeterMap.FromProject(project);
        MeterSegment startSegment = meter.SegmentAtBeat(startBeat);
        conductor.Events.Add(new MidiFileEvent(0, MidiFileEventKind.TimeSignature, Data1: startSegment.Numerator, Data2: startSegment.Denominator));
        foreach (MeterSegment segment in meter.Segments.Where(segment => segment.StartBeat > startBeat + 1e-9))
        {
            conductor.Events.Add(new MidiFileEvent(ToTicks(segment.StartBeat - startBeat), MidiFileEventKind.TimeSignature, Data1: segment.Numerator, Data2: segment.Denominator));
        }

        conductor.Events.Add(new MidiFileEvent(0, MidiFileEventKind.KeySignature, Data1: KeySignatureSharps(project.KeyRootPitchClass, project.KeyIsMinor), Data2: project.KeyIsMinor ? 1 : 0));

        TempoMap tempo = TempoMap.FromProject(project);
        conductor.Events.Add(new MidiFileEvent(0, MidiFileEventKind.Tempo, Data1: MicrosecondsPerQuarter(tempo.TempoAt(startBeat))));
        for (int pointIndex = 1; pointIndex < tempo.PointCount; pointIndex++)
        {
            double pointBeat = tempo.PointBeat(pointIndex);
            if (tempo.PointIsRamp(pointIndex))
            {
                // Rampe in Stufen: jede Stufe mit dem Tempo, das ihre Dauer genau trifft.
                double rampStart = tempo.PointBeat(pointIndex - 1);
                for (double stepStart = rampStart; stepStart < pointBeat - 1e-9; stepStart += RampStepBeats)
                {
                    double stepEnd = Math.Min(pointBeat, stepStart + RampStepBeats);
                    if (stepEnd <= startBeat)
                    {
                        continue;
                    }

                    double seconds = tempo.BeatToSeconds(stepEnd) - tempo.BeatToSeconds(stepStart);
                    double stepTempo = (stepEnd - stepStart) * 60.0 / Math.Max(1e-9, seconds);
                    conductor.Events.Add(new MidiFileEvent(ToTicks(Math.Max(0.0, stepStart - startBeat)), MidiFileEventKind.Tempo, Data1: MicrosecondsPerQuarter(stepTempo)));
                }
            }

            if (pointBeat > startBeat)
            {
                conductor.Events.Add(new MidiFileEvent(ToTicks(pointBeat - startBeat), MidiFileEventKind.Tempo, Data1: MicrosecondsPerQuarter(tempo.PointTempo(pointIndex))));
            }
        }

        return conductor;
    }

    private static MidiFileTrack CreateInstrumentTrack(TrackDefinition track, int channel)
    {
        MidiFileTrack midiTrack = new();
        midiTrack.Events.Add(new MidiFileEvent(0, MidiFileEventKind.TrackName, Text: track.Name));
        if (track.GmProgram() is { } general)
        {
            // AF GMSynth: Bank (Variation) und Programm wie gewählt; beim Schlagzeug ist das Programm die Nummer des Sets.
            if (general.Bank != 0 && channel != DrumChannel)
            {
                midiTrack.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, channel, 0, general.Bank));
            }

            midiTrack.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ProgramChange, channel, general.Program));
        }
        else if (channel != DrumChannel)
        {
            midiTrack.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ProgramChange, channel, GeneralMidiProgram(track)));
        }

        // Lautstärke nach der General-MIDI-Kurve (dB = 40 · log10(Wert/127)), Panorama 0–127.
        int volume = (int)Math.Round(127.0 * Math.Pow(10.0, Math.Min(0.0, track.VolumeDecibels) / 40.0));
        int pan = (int)Math.Round(64.0 + (Math.Clamp(track.Pan, -1.0, 1.0) * 63.0));
        midiTrack.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, channel, 7, Math.Clamp(volume, 0, 127)));
        midiTrack.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, channel, 10, Math.Clamp(pan, 0, 127)));
        return midiTrack;
    }

    // Wie NoteEventSequence: Swing, Wirbel, Wahrscheinlichkeit und Stumm wie in der Wiedergabe.
    private static void AddClipNotes(MidiFileTrack midiTrack, MidiClipDefinition clip, double clipStartInFile, int channel)
    {
        foreach (NoteDefinition note in clip.Notes)
        {
            if (note.StartBeat >= clip.LengthBeats || !NoteTiming.Sounds(clip, note, clip.StartBeat + note.StartBeat))
            {
                continue;
            }

            double noteStart = NoteTiming.PlayedStartBeat(clip, note);
            double noteEnd = Math.Min(noteStart + note.LengthBeats, clip.LengthBeats);
            if (noteEnd <= noteStart)
            {
                continue;
            }

            int velocity = Math.Clamp((int)Math.Round(note.Velocity * 127.0), 1, 127);
            int repeatCount = NoteTiming.RepeatCount(note);
            double repeatLength = (noteEnd - noteStart) / repeatCount;
            for (int repeatIndex = 0; repeatIndex < repeatCount; repeatIndex++)
            {
                double repeatStart = noteStart + (repeatIndex * repeatLength);
                double repeatEnd = repeatIndex == repeatCount - 1 ? noteEnd : repeatStart + (repeatLength * 0.9);
                long startTick = ToTicks(clipStartInFile + repeatStart);
                long endTick = Math.Max(startTick + 1, ToTicks(clipStartInFile + repeatEnd));
                midiTrack.Events.Add(new MidiFileEvent(startTick, MidiFileEventKind.NoteOn, channel, Math.Clamp(note.NoteNumber, 0, 127), velocity));
                midiTrack.Events.Add(new MidiFileEvent(endTick, MidiFileEventKind.NoteOff, channel, Math.Clamp(note.NoteNumber, 0, 127), 64));
            }
        }
    }

    private static long ToTicks(double beats) => (long)Math.Round(Math.Max(0.0, beats) * TicksPerQuarter);

    private static int MicrosecondsPerQuarter(double beatsPerMinute) => (int)Math.Round(60_000_000.0 / Math.Max(1.0, beatsPerMinute));
}
