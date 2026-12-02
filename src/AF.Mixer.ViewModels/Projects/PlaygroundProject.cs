using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Projects;

/// <summary>
/// Spielplatz-Projekt: ein fertiges Jam-Set im Clip-Launcher – Drums, Bass, Akkorde, Arpeggio und Lead in vier Szenen,
/// a-Moll mit Skalen-Sperre, 110 BPM. Sofort spielbar; nichts muss gespeichert werden.
/// </summary>
public static class PlaygroundProject
{
    /// <summary>Anzahl der Szenen.</summary>
    public const int SceneCount = 4;

    /// <summary>Länge jedes Clips in Schlägen (vier Takte).</summary>
    public const double ClipBeats = 16.0;

    private const int Kick = 36;
    private const int Snare = 38;
    private const int Clap = 39;
    private const int HatClosed = 42;
    private const int HatOpen = 46;
    private const int Crash = 49;

    // a-Moll: Am – F – C – G, je ein Takt.
    private static readonly int[] Roots = [45, 41, 48, 43];
    private static readonly int[][] Chords = [[57, 60, 64], [53, 57, 60], [55, 60, 64], [55, 59, 62]];
    private static readonly (double Beat, double Length, int Note)[] Melody =
    [
        (0.0, 1.5, 76), (1.5, 0.5, 74), (2.0, 1.0, 72), (3.0, 1.0, 69),
        (4.0, 1.5, 72), (5.5, 0.5, 69), (6.0, 2.0, 67),
        (8.0, 1.0, 72), (9.0, 1.0, 74), (10.0, 1.5, 76), (11.5, 0.5, 79),
        (12.0, 2.0, 76), (14.0, 1.0, 74), (15.0, 1.0, 71),
    ];

    /// <summary>Erzeugt das Jam-Set (Texte über <paramref name="text"/>: Name, Szenen, Spuren).</summary>
    public static ProjectDocument Create(Func<string, string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ProjectDocument project = new()
        {
            Name = text("Playground_Name"),
            TempoBeatsPerMinute = 110.0,
            KeyRootPitchClass = 9,
            KeyIsMinor = true,
            LaunchQuantizationBeats = 4.0,
        };
        string[] sceneKeys = ["Intro", "Groove", "Lift", "Drop"];
        string[] sceneColors = ["track-grey", "track-blue", "track-amber", "track-red"];
        for (int scene = 0; scene < SceneCount; scene++)
        {
            project.Scenes.Add(new SceneDefinition { Name = text("Playground_Scene_" + sceneKeys[scene]), ColorToken = sceneColors[scene] });
        }

        TrackDefinition drums = Track(text("Playground_Track_Drums"), InstrumentKind.Pads, "pads.pop-dance", "track-red", -6.0, isMelodic: false);
        TrackDefinition bass = Track(text("Playground_Track_Bass"), InstrumentKind.Poly, "poly.ju60-bass", "track-green", -8.0, isMelodic: true);
        TrackDefinition chords = Track(text("Playground_Track_Chords"), InstrumentKind.Poly, "poly.ju60-eighties-pad", "track-teal", -12.0, isMelodic: true);
        TrackDefinition arp = Track(text("Playground_Track_Arp"), InstrumentKind.Wavetable, "wave.wave-pluck", "track-violet", -13.0, isMelodic: true);
        TrackDefinition lead = Track(text("Playground_Track_Lead"), InstrumentKind.Wavetable, "wave.glass-lead", "track-blue", -11.0, isMelodic: true);
        chords.SetSendLevel(0, 0.25);
        arp.SetSendLevel(0, 0.2);
        arp.SetSendLevel(1, 0.25);
        lead.SetSendLevel(0, 0.3);
        lead.SetSendLevel(1, 0.2);
        project.Tracks.AddRange([drums, bass, chords, arp, lead]);

        // Wie die Beispielprojekte: der Schutz-Limiter der Summe hebt das Set auf eine gute Abhörlautstärke.
        project.MasterEffects.Add(new EffectDefinition
        {
            Kind = "limiter",
            Parameters = new Dictionary<string, double> { ["inputGain"] = 10.0, ["ceiling"] = -0.5, ["release"] = 120.0 },
        });

        for (int scene = 0; scene < SceneCount; scene++)
        {
            string name = project.Scenes[scene].Name;
            Slot(drums, scene, name, DrumNotes(scene));
            if (scene > 0)
            {
                Slot(bass, scene, name, BassNotes(scene));
            }

            Slot(chords, scene, name, ChordNotes(scene));
            if (scene >= 2)
            {
                Slot(arp, scene, name, ArpNotes(scene));
            }

            if (scene == 3)
            {
                Slot(lead, scene, name, [.. Melody.Select(note => Note(note.Beat, note.Length, note.Note, 0.8))]);
            }
        }

        return project;
    }

    private static TrackDefinition Track(string name, InstrumentKind kind, string preset, string color, double volume, bool isMelodic) => new()
    {
        Name = name,
        InstrumentKind = kind,
        PresetIdentifier = preset,
        ColorToken = color,
        VolumeDecibels = volume,
        MidiEffects = new MidiEffectsDefinition { IsEnabled = isMelodic, IsScaleLocked = isMelodic },
    };

    private static void Slot(TrackDefinition track, int scene, string name, List<NoteDefinition> notes)
    {
        MidiClipDefinition clip = new() { Name = name, StartBeat = 0.0, LengthBeats = ClipBeats };
        clip.Notes.AddRange(notes);
        track.LauncherSlots.Add(new LauncherSlotDefinition { SceneIndex = scene, Clip = clip });
    }

    private static NoteDefinition Note(double beat, double length, int note, double velocity)
        => new() { StartBeat = beat, LengthBeats = length, NoteNumber = note, Velocity = velocity };

    private static List<NoteDefinition> DrumNotes(int scene)
    {
        List<NoteDefinition> notes = [];
        for (int beat = 0; beat < (int)ClipBeats; beat++)
        {
            bool isBackbeat = beat % 2 == 1;
            if (scene == 0)
            {
                if (beat % 4 == 0)
                {
                    notes.Add(Note(beat, 0.25, Kick, 0.8));
                }

                notes.Add(Note(beat + 0.5, 0.25, HatClosed, 0.45));
                continue;
            }

            notes.Add(Note(beat, 0.25, Kick, 0.95));
            if (isBackbeat)
            {
                notes.Add(Note(beat, 0.25, scene == 1 ? Snare : Clap, 0.9));
            }

            if (scene == 3)
            {
                notes.Add(Note(beat + 0.5, 0.25, HatOpen, 0.6));
            }
            else
            {
                notes.Add(Note(beat, 0.25, HatClosed, 0.5));
                notes.Add(Note(beat + 0.5, 0.25, HatClosed, 0.7));
            }

            // Aufbau: im letzten Takt ein Snare-Wirbel in Sechzehnteln, der lauter wird.
            if (scene == 2 && beat >= 12)
            {
                for (int step = 0; step < 4; step++)
                {
                    double position = beat + (step * 0.25);
                    notes.Add(Note(position, 0.2, Snare, 0.4 + ((position - 12.0) / 4.0 * 0.6)));
                }
            }
        }

        if (scene == 3)
        {
            notes.Add(Note(0.0, 1.0, Crash, 0.85));
        }

        return notes;
    }

    private static List<NoteDefinition> BassNotes(int scene)
    {
        List<NoteDefinition> notes = [];
        for (int bar = 0; bar < 4; bar++)
        {
            int root = Roots[bar];
            for (int eighth = 0; eighth < 8; eighth++)
            {
                double beat = (bar * 4) + (eighth * 0.5);
                bool isPlayed = scene switch
                {
                    1 => eighth is 0 or 3 or 4 or 6,
                    2 => eighth % 2 == 0,
                    _ => true,
                };
                if (isPlayed)
                {
                    int note = scene == 3 && eighth % 2 == 1 ? root + 12 : root;
                    notes.Add(Note(beat, 0.45, note - 12, eighth == 0 ? 0.95 : 0.8));
                }
            }
        }

        return notes;
    }

    private static List<NoteDefinition> ChordNotes(int scene)
    {
        List<NoteDefinition> notes = [];
        for (int bar = 0; bar < 4; bar++)
        {
            foreach (int note in Chords[bar])
            {
                notes.Add(Note(bar * 4, 3.9, note, scene == 0 ? 0.55 : 0.7));
            }
        }

        return notes;
    }

    private static List<NoteDefinition> ArpNotes(int scene)
    {
        List<NoteDefinition> notes = [];
        double step = scene == 2 ? 0.5 : 0.25;
        for (int bar = 0; bar < 4; bar++)
        {
            int[] chord = [.. Chords[bar], Chords[bar][0] + 12];
            int index = 0;
            for (double beat = 0; beat < 4.0 - 1e-9; beat += step)
            {
                notes.Add(Note((bar * 4) + beat, step * 0.9, chord[index % chord.Length] + 12, index % 4 == 0 ? 0.85 : 0.65));
                index++;
            }
        }

        return notes;
    }
}
