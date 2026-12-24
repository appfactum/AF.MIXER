namespace AF.Mixer.Model;

/// <summary>
/// Erzeugt das Demo-Projekt der Etappe 1: ein kurzes Stück in a-Moll mit Acid-Bass, Sub-Bass und Lead,
/// das die Klangqualität des Mono-Synths hörbar macht (Resonanz, Slide, Portamento, Drift).
/// </summary>
public static class DemoProjectFactory
{
    private const int NoteA1 = 33;
    private const double SixteenthNote = 0.25;

    /// <summary>
    /// Demo der mitgelieferten Instrumente: Flügel, Glocken und eine Wave-Fläche im Intro, dann AF Pads, FM-Bass und
    /// E-Piano, im Refrain Orgel, Mono-Lead, Juno-Streicher (AF Poly mit Chorus) und ein Saw-Arpeggio, zum Schluss wieder
    /// Flügel. a-Moll, 124 BPM.
    /// </summary>
    public static ProjectDocument CreateInstrumentShowcase()
    {
        ProjectDocument projectDocument = new()
        {
            Name = "AF.MIXER Instrument Showcase",
            TempoBeatsPerMinute = 124.0,
            KeyRootPitchClass = 9,
            KeyIsMinor = true,
            Sections =
            [
                new SongSection { KindKey = "intro", StartBeat = 0, LengthBeats = 16, ColorToken = "track-grey" },
                new SongSection { KindKey = "verse", StartBeat = 16, LengthBeats = 32, ColorToken = "track-blue" },
                new SongSection { KindKey = "chorus", StartBeat = 48, LengthBeats = 32, ColorToken = "track-orange" },
                new SongSection { KindKey = "outro", StartBeat = 80, LengthBeats = 16, ColorToken = "track-grey" },
            ],
        };

        int[][] chordVoicings = [[57, 60, 64, 67], [53, 57, 60, 64], [55, 59, 60, 64], [55, 59, 62, 64]];
        int[] bassRoots = [45, 41, 48, 43];

        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Drums",
            ColorToken = "track-red",
            InstrumentKind = InstrumentKind.Pads,
            PresetIdentifier = "pads.pop-dance",
            VolumeDecibels = -11.5,
            Effects = [new EffectDefinition { Kind = "compressor", Parameters = new() { ["threshold"] = -20, ["ratio"] = 4, ["attack"] = 15, ["release"] = 80, ["makeup"] = 4 } }],
            SendLevels = [0.15, 0.0],
            Clips = [CreateDrumClip(16, 64)],
        });
        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Bass",
            ColorToken = "track-violet",
            InstrumentKind = InstrumentKind.MonoSynth,
            PresetIdentifier = "mono.round-bass",
            VolumeDecibels = -3.0,
            Clips = [CreateOffbeatBassClip(16, 64, bassRoots)],
        });
        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "E-Piano",
            ColorToken = "track-teal",
            InstrumentKind = InstrumentKind.Keys,
            PresetIdentifier = "epiano.classic-tine",
            VolumeDecibels = -12.0,
            Pan = -0.2,
            SendLevels = [0.35, 0.2],
            Clips = [CreateChordStabClip(16, 64, chordVoicings)],
        });
        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Organ",
            ColorToken = "track-amber",
            InstrumentKind = InstrumentKind.Organ,
            PresetIdentifier = "organ.soft-ballad",
            VolumeDecibels = -10.0,
            Pan = 0.2,
            SendLevels = [0.3, 0.0],
            Clips = [CreateSustainedChordClip(48, 32, chordVoicings, octaveShift: 12, "Organ Pad")],
        });
        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Lead",
            ColorToken = "track-green",
            InstrumentKind = InstrumentKind.Poly,
            PresetIdentifier = "poly.p5-soft-horn-brass",
            VolumeDecibels = -12.0,
            Pan = 0.1,
            Effects = [new EffectDefinition { Kind = "chorus", Parameters = new() { ["mix"] = 35 } }],
            SendLevels = [0.35, 0.45],
            Clips = [CreateChordLeadClip(startBeat: 48, lengthBeats: 32, chordVoicings)],
        });
        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Piano",
            ColorToken = "track-blue",
            InstrumentKind = InstrumentKind.Keys,
            PresetIdentifier = "piano.concert-grand",
            VolumeDecibels = -7.0,
            SendLevels = [0.45, 0.0],
            Clips =
            [
                CreateSustainedChordClip(0, 16, chordVoicings, octaveShift: 0, "Piano Intro", withBassNote: true),
                CreateSustainedChordClip(80, 16, chordVoicings, octaveShift: 0, "Piano Outro", withBassNote: true),
            ],
        });
        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Bells",
            ColorToken = "track-orange",
            InstrumentKind = InstrumentKind.FmSynth,
            PresetIdentifier = "fm.crystal-bells",
            VolumeDecibels = -7.5,
            Pan = 0.35,
            SendLevels = [0.5, 0.4],
            Clips = [CreateArpeggioClip(0, 16, chordVoicings), CreateArpeggioClip(80, 16, chordVoicings)],
        });
        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Juno Strings",
            ColorToken = "track-teal",
            InstrumentKind = InstrumentKind.Poly,
            PresetIdentifier = "poly.juno60-strings-1",
            VolumeDecibels = -10.5,
            Pan = -0.25,
            SendLevels = [0.35, 0.0],
            Clips = [CreateSustainedChordClip(48, 32, chordVoicings, octaveShift: 0, "Strings")],
        });
        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Glass Pad",
            ColorToken = "track-blue",
            InstrumentKind = InstrumentKind.Wavetable,
            PresetIdentifier = "wave.glass-pad",
            VolumeDecibels = -16.0,
            Pan = 0.2,
            SendLevels = [0.4, 0.0],
            Clips =
            [
                CreateSustainedChordClip(0, 16, chordVoicings, octaveShift: 12, "Pad Intro"),
                CreateSustainedChordClip(80, 16, chordVoicings, octaveShift: 12, "Pad Outro"),
            ],
        });

        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Supersaw Arp",
            ColorToken = "track-violet",
            InstrumentKind = InstrumentKind.Supersaw,
            PresetIdentifier = "supersaw.pluck",
            VolumeDecibels = -14.5,
            Arpeggiator = new ArpeggiatorDefinition { IsEnabled = true, Mode = 2, RateIndex = 2, Octaves = 2, Gate = 0.6 },
            Effects = [new EffectDefinition { Kind = "pump", Parameters = new() { ["depth"] = 70 } }],
            SendLevels = [0.25, 0.35],
            Clips = [CreateSustainedChordClip(48, 32, chordVoicings, octaveShift: 12, "Arp Chords")],
        });

        projectDocument.EnsureDefaultMixerSetup();
        projectDocument.MasterEffects.First(effect => effect.Kind == "limiter").Parameters["inputGain"] = 8.0;
        return projectDocument;
    }

    /// <summary>Baut das Demo-Projekt.</summary>
    public static ProjectDocument CreateStageOneDemo()
    {
        ProjectDocument projectDocument = new()
        {
            Name = "AF.MIXER Demo – Stage 1",
            TempoBeatsPerMinute = 124.0,
            KeyRootPitchClass = 9,
            KeyIsMinor = true,
            Sections =
            [
                new SongSection { KindKey = "intro", StartBeat = 0, LengthBeats = 16, ColorToken = "track-grey" },
                new SongSection { KindKey = "verse", StartBeat = 16, LengthBeats = 32, ColorToken = "track-blue" },
                new SongSection { KindKey = "outro", StartBeat = 48, LengthBeats = 8, ColorToken = "track-grey" },
            ],
        };

        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Acid Bass",
            ColorToken = "track-green",
            PresetIdentifier = "mono.acid-bass",
            VolumeDecibels = -7.0,
            Pan = 0.0,
            Clips = [CreateAcidBassClip(startBeat: 0, lengthBeats: 48)],
        });

        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Sub",
            ColorToken = "track-violet",
            PresetIdentifier = "mono.sine-sub",
            VolumeDecibels = 0.0,
            Clips = [CreateSubBassClip(startBeat: 16, lengthBeats: 32)],
        });

        projectDocument.Tracks.Add(new TrackDefinition
        {
            Name = "Lead",
            ColorToken = "track-orange",
            PresetIdentifier = "mono.classic-lead",
            VolumeDecibels = -11.0,
            Pan = 0.15,
            Clips = [CreateLeadClip(startBeat: 16, lengthBeats: 40)],
        });

        return projectDocument;
    }

    private static MidiClipDefinition CreateAcidBassClip(double startBeat, double lengthBeats)
    {
        // Ein Takt Sechzehntel-Pattern: Halbtonschritte relativ zu A1, Akzente, gebundene Slides.
        (int SemitoneOffset, double Velocity, bool IsSlide)[] patternSteps =
        [
            (0, 1.0, false), (0, 0.6, false), (12, 0.9, true), (0, 0.6, false),
            (3, 0.8, false), (0, 0.6, false), (15, 1.0, true), (12, 0.7, false),
            (0, 1.0, false), (7, 0.7, true), (0, 0.6, false), (10, 0.9, false),
            (0, 0.6, false), (12, 1.0, true), (3, 0.7, false), (5, 0.8, true),
        ];

        MidiClipDefinition clip = new() { Name = "Acid Pattern", StartBeat = startBeat, LengthBeats = lengthBeats };
        int stepCount = (int)(lengthBeats / SixteenthNote);
        for (int stepIndex = 0; stepIndex < stepCount; stepIndex++)
        {
            (int semitoneOffset, double velocity, bool isSlide) = patternSteps[stepIndex % patternSteps.Length];
            bool isRest = stepIndex % 16 == 11 && (stepIndex / 16) % 2 == 1;
            if (isRest)
            {
                continue;
            }

            // Slide: Note überlappt die nächste, damit der Synth legato gleitet.
            double noteLength = isSlide ? SixteenthNote * 1.2 : SixteenthNote * 0.55;
            clip.Notes.Add(new NoteDefinition
            {
                StartBeat = stepIndex * SixteenthNote,
                LengthBeats = noteLength,
                NoteNumber = NoteA1 + 12 + semitoneOffset,
                Velocity = velocity,
            });
        }

        return clip;
    }

    private static MidiClipDefinition CreateSubBassClip(double startBeat, double lengthBeats)
    {
        int[] rootNotesPerBar = [NoteA1 + 12, NoteA1 + 12, NoteA1 + 8, NoteA1 + 10];
        MidiClipDefinition clip = new() { Name = "Sub Roots", StartBeat = startBeat, LengthBeats = lengthBeats };
        int barCount = (int)(lengthBeats / 4.0);
        for (int barIndex = 0; barIndex < barCount; barIndex++)
        {
            clip.Notes.Add(new NoteDefinition
            {
                StartBeat = barIndex * 4.0,
                LengthBeats = 3.75,
                NoteNumber = rootNotesPerBar[barIndex % rootNotesPerBar.Length],
                Velocity = 0.9,
            });
        }

        return clip;
    }

    // Melodie in mittlerer Lage als oberster Ton von Akkorden (ein Akkord je Takt), vier Takte, wiederholt.
    private static MidiClipDefinition CreateChordLeadClip(double startBeat, double lengthBeats, int[][] chordVoicings)
    {
        (double StartBeat, double LengthBeats, int NoteNumber)[] phrase =
        [
            (0.0, 1.5, 64), (1.5, 0.5, 67), (2.0, 2.0, 69),
            (4.0, 1.0, 69), (5.0, 1.0, 67), (6.0, 2.0, 64),
            (8.0, 1.5, 67), (9.5, 0.5, 64), (10.0, 1.0, 62), (11.0, 1.0, 64),
            (12.0, 3.0, 62), (15.0, 1.0, 59),
        ];
        const double phraseBeats = 16.0;
        const int lowestNote = 50;
        MidiClipDefinition clip = new() { Name = "Lead Chords", StartBeat = startBeat, LengthBeats = lengthBeats };
        for (double phraseStart = 0.0; phraseStart < lengthBeats; phraseStart += phraseBeats)
        {
            foreach ((double noteStart, double noteLength, int melodyNote) in phrase)
            {
                int[] chord = chordVoicings[(int)(noteStart / 4.0) % chordVoicings.Length];
                IEnumerable<int> lowerNotes = Enumerable.Range(lowestNote, Math.Max(0, melodyNote - 2 - lowestNote)).Reverse()
                    .Where(note => chord.Any(chordNote => (chordNote - note) % 12 == 0)).Take(2);
                foreach (int note in lowerNotes.Prepend(melodyNote))
                {
                    clip.Notes.Add(new NoteDefinition { StartBeat = phraseStart + noteStart, LengthBeats = noteLength - 0.05, NoteNumber = note, Velocity = note == melodyNote ? 0.75 : 0.6 });
                }
            }
        }

        return clip;
    }

    private static MidiClipDefinition CreateLeadClip(double startBeat, double lengthBeats)
    {
        // Melodie in a-Moll über vier Takte, zweimal gespielt, mit gebundenen Tönen für das Portamento.
        (double StartBeat, double LengthBeats, int NoteNumber)[] phrase =
        [
            (0.0, 1.5, 76), (1.5, 0.5, 79), (2.0, 2.0, 81),
            (4.0, 1.0, 79), (5.0, 1.0, 76), (6.0, 2.0, 74),
            (8.0, 1.5, 72), (9.5, 0.5, 74), (10.0, 1.0, 76), (11.0, 1.0, 72),
            (12.0, 3.0, 69), (15.0, 1.0, 71),
        ];

        MidiClipDefinition clip = new() { Name = "Lead Melody", StartBeat = startBeat, LengthBeats = lengthBeats };
        int repetitionCount = (int)(lengthBeats / 16.0);
        for (int repetitionIndex = 0; repetitionIndex < repetitionCount; repetitionIndex++)
        {
            foreach ((double phraseStartBeat, double phraseLengthBeats, int noteNumber) in phrase)
            {
                clip.Notes.Add(new NoteDefinition
                {
                    StartBeat = (repetitionIndex * 16.0) + phraseStartBeat,
                    LengthBeats = phraseLengthBeats + 0.05,
                    NoteNumber = noteNumber,
                    Velocity = 0.75,
                });
            }
        }

        clip.Notes.Add(new NoteDefinition { StartBeat = repetitionCount * 16.0, LengthBeats = 6.0, NoteNumber = 69, Velocity = 0.7 });
        return clip;
    }

    private static MidiClipDefinition CreateDrumClip(double startBeat, double lengthBeats)
    {
        const int kickNote = 36;
        const int snareNote = 38;
        const int clapNote = 39;
        const int closedHatNote = 42;
        const int openHatNote = 46;
        const int crashNote = 49;
        int[] fillToms = [48, 48, 45, 45, 43, 43, 41, 41];
        MidiClipDefinition clip = new() { Name = "Groove", StartBeat = startBeat, LengthBeats = lengthBeats };

        // Becken auf jedem Abschnittsanfang (alle 32 Schläge), Tom-Fill im letzten Takt davor.
        for (int sectionBeat = 0; sectionBeat < (int)lengthBeats; sectionBeat += 32)
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = sectionBeat, LengthBeats = 0.25, NoteNumber = crashNote, Velocity = 0.9 });
            for (int fillIndex = 0; fillIndex < fillToms.Length && sectionBeat + 30 < lengthBeats; fillIndex++)
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = sectionBeat + 30 + (fillIndex * 0.25), LengthBeats = 0.25, NoteNumber = fillToms[fillIndex], Velocity = 0.75 + (fillIndex * 0.03) });
            }

            clip.Notes.Add(new NoteDefinition { StartBeat = sectionBeat + 29.5, LengthBeats = 0.25, NoteNumber = snareNote, Velocity = 0.6 });
        }

        for (int beatIndex = 0; beatIndex < (int)lengthBeats; beatIndex++)
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = beatIndex, LengthBeats = 0.25, NoteNumber = kickNote, Velocity = 0.8 });
            if (beatIndex % 2 == 1)
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = beatIndex, LengthBeats = 0.25, NoteNumber = clapNote, Velocity = 0.85 });
            }

            bool isOpenHatBeat = beatIndex % 8 == 7;
            clip.Notes.Add(new NoteDefinition { StartBeat = beatIndex + 0.5, LengthBeats = 0.25, NoteNumber = isOpenHatBeat ? openHatNote : closedHatNote, Velocity = 0.8 });
            clip.Notes.Add(new NoteDefinition { StartBeat = beatIndex + 0.25, LengthBeats = 0.25, NoteNumber = closedHatNote, Velocity = 0.45 });
            clip.Notes.Add(new NoteDefinition { StartBeat = beatIndex + 0.75, LengthBeats = 0.25, NoteNumber = closedHatNote, Velocity = 0.5 });
        }

        return clip;
    }

    private static MidiClipDefinition CreateOffbeatBassClip(double startBeat, double lengthBeats, int[] bassRoots)
    {
        MidiClipDefinition clip = new() { Name = "Offbeat Bass", StartBeat = startBeat, LengthBeats = lengthBeats };
        for (int beatIndex = 0; beatIndex < (int)lengthBeats; beatIndex++)
        {
            int rootNote = bassRoots[(beatIndex / 4) % bassRoots.Length];
            clip.Notes.Add(new NoteDefinition { StartBeat = beatIndex + 0.5, LengthBeats = 0.35, NoteNumber = rootNote, Velocity = beatIndex % 4 == 3 ? 0.95 : 0.8 });
        }

        return clip;
    }

    private static MidiClipDefinition CreateChordStabClip(double startBeat, double lengthBeats, int[][] chordVoicings)
    {
        MidiClipDefinition clip = new() { Name = "Chords", StartBeat = startBeat, LengthBeats = lengthBeats };
        for (int barIndex = 0; barIndex < (int)(lengthBeats / 4); barIndex++)
        {
            foreach (int chordNote in chordVoicings[barIndex % chordVoicings.Length])
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = (barIndex * 4) + 0.0, LengthBeats = 1.4, NoteNumber = chordNote, Velocity = 0.7 });
                clip.Notes.Add(new NoteDefinition { StartBeat = (barIndex * 4) + 1.5, LengthBeats = 0.4, NoteNumber = chordNote, Velocity = 0.55 });
                clip.Notes.Add(new NoteDefinition { StartBeat = (barIndex * 4) + 2.5, LengthBeats = 1.4, NoteNumber = chordNote, Velocity = 0.85 });
            }
        }

        return clip;
    }

    private static MidiClipDefinition CreateSustainedChordClip(double startBeat, double lengthBeats, int[][] chordVoicings, int octaveShift, string clipName, bool withBassNote = false)
    {
        MidiClipDefinition clip = new() { Name = clipName, StartBeat = startBeat, LengthBeats = lengthBeats };
        for (int barIndex = 0; barIndex < (int)(lengthBeats / 4); barIndex++)
        {
            int[] chordNotes = chordVoicings[barIndex % chordVoicings.Length];
            for (int noteIndex = 0; noteIndex < chordNotes.Length; noteIndex++)
            {
                clip.Notes.Add(new NoteDefinition
                {
                    StartBeat = (barIndex * 4) + (withBassNote ? noteIndex * 0.06 : 0.0),
                    LengthBeats = 3.9,
                    NoteNumber = chordNotes[noteIndex] + octaveShift,
                    Velocity = 0.6 + (noteIndex * 0.04),
                });
            }

            if (withBassNote)
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = barIndex * 4, LengthBeats = 3.9, NoteNumber = chordNotes[0] - 12, Velocity = 0.7 });
            }
        }

        return clip;
    }

    private static MidiClipDefinition CreateArpeggioClip(double startBeat, double lengthBeats, int[][] chordVoicings)
    {
        MidiClipDefinition clip = new() { Name = "Bell Arpeggio", StartBeat = startBeat, LengthBeats = lengthBeats };
        int[] arpeggioOrder = [0, 2, 1, 3, 2, 1, 3, 2];
        for (int stepIndex = 0; stepIndex < (int)(lengthBeats * 2); stepIndex++)
        {
            int[] chordNotes = chordVoicings[(stepIndex / 8) % chordVoicings.Length];
            clip.Notes.Add(new NoteDefinition
            {
                StartBeat = stepIndex * 0.5,
                LengthBeats = 0.45,
                NoteNumber = chordNotes[arpeggioOrder[stepIndex % arpeggioOrder.Length]] + 24,
                Velocity = stepIndex % 2 == 0 ? 0.8 : 0.6,
            });
        }

        return clip;
    }
}
