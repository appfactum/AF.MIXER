using AF.Mixer.Engine.Nodes;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Zugvögel“: ein filmisches Stück rund um AF Schwarm – eine eigene Komposition. Ein Klavier und drei Stimmen beginnen,
/// über den Regler „Stimmen“ wächst der Schwarm auf 64. Vor jedem Refrain zieht die Automation der Spannung den Chor
/// auseinander, auf der Eins landen alle auf dem Akkord. Der Schluss wechselt nach E-Dur,
/// der Schwarm schrumpft wieder auf drei Stimmen.
/// </summary>
public static partial class ExampleProjects
{
    // ── Filmisch: „Zugvögel“ (e-Moll, 104 BPM) ───────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateMigration(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 104, keyRoot: 4, isMinor: true);
        builder.Section("intro", "Em C G D");
        builder.Section("verse", "Em C G D Em C Am B");
        builder.Section("prechorus", "Am C D B");
        builder.Section("chorus", "C D Em G C D B Em");
        builder.Section("breakdown", "C G Am B");
        builder.Section("bridge", "Am C D B");
        builder.Section("chorus", "C D Em G C D B Em");
        builder.Section("outro", "C D E E E");
        double prechorus = builder.SectionStart(2);
        double chorus = builder.SectionStart(3);
        double breakdown = builder.SectionStart(4);
        double bridge = builder.SectionStart(5);
        double finalChorus = builder.SectionStart(6);
        double lastBar = builder.SongLengthBeats - 4.0;

        // Klavier: Melodie des Intros, der Strophe und des Zwischenspiels über gebrochenen Akkorden.
        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "keys.chamber-grand", "track-blue", -2.5);
        piano.SendLevels = [0.35, 0.0];
        builder.Play(piano, 0, "0:2:B4 2:1:G4 3:1:A4 4:3:G4 7:1:E4 8:2:D5 10:2:B4 12:4:A4");
        builder.Play(piano, 4, "0:1.5:B4 1.5:0.5:A4 2:2:G4 4:1.5:G4 5.5:0.5:A4 6:2:E4 8:1.5:B4 9.5:0.5:C5 10:2:D5 12:3:A4 15:1:F#4"
            + " 16:1.5:G4 17.5:0.5:A4 18:2:B4 20:1.5:C5 21.5:0.5:B4 22:2:G4 24:1.5:E5 25.5:0.5:D5 26:2:C5 28:2:B4 30:2:D#5");
        builder.Play(piano, 24, "0:3:G4 3:0.5:A4 3.5:0.5:B4 4:3:B4 7:1:D5 8:3:C5 11:1:A4 12:2:B4 14:2:D#5");
        builder.Arpeggio(piano, 0, 4, "0-------2-------", 48, 0.42);
        builder.Arpeggio(piano, 4, 16, "0-1-2-3-2-1-2-1-", 48, 0.46);
        builder.Arpeggio(piano, 24, 32, "0-1-2-3-2-1-2-1-", 48, 0.44);

        // Der Schwarm: von drei Stimmen auf 64, im Zwischenspiel noch einmal von vorn.
        TrackDefinition flock = builder.ChordTrack("Example_Track_Swarm", InstrumentKind.Swarm, "swarm.golden-hour", "track-amber", -10.5, 60, ChordPattern.Sustain);
        Legato(flock);
        foreach (NoteDefinition note in flock.Clips[^1].Notes.Where(note => note.StartBeat >= 16.0))
        {
            note.LengthBeats = 2.0;
        }

        flock.InstrumentMacros["flight"] = 1.0;
        Automate(flock, "voices", (0, 3), (20, 3), (prechorus, 40), (chorus, 64), (breakdown - 0.1, 64), (breakdown, 3), (breakdown + 8, 3), (finalChorus, 64), (lastBar - 4, 64), (lastBar + 1, 3));
        Automate(flock, "light", (0, 52), (chorus, 72), (breakdown, 50), (finalChorus, 76));

        // Streicher in Sechzehnteln ab der zweiten Hälfte der Strophe.
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Swarm, "swarm.spiccato", "track-teal", -12.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "verse", "prechorus", "chorus", "bridge");
        strings.Clips[0].Notes.RemoveAll(note => note.StartBeat < 16.0);
        Legato(strings);
        Automate(strings, "light", (32, 30), (chorus, 80), (bridge, 35), (finalChorus, 85));

        // Chor: Die Spannung zieht ihn auseinander, auf der Eins des Refrains ist er wieder beisammen.
        TrackDefinition choir = builder.ChordTrack("Example_Track_Choir", InstrumentKind.Swarm, "swarm.angels", "track-violet", -9.5, 64, ChordPattern.Sustain);
        KeepSections(builder.Project, choir, "prechorus", "chorus", "bridge", "outro");
        Legato(choir);
        EndBefore(choir, lastBar);
        choir.InstrumentMacros["flight"] = 0.5;
        Automate(choir, "tension", (prechorus, 0), (prechorus + 8, 5), (chorus - 1, 75), (chorus - 0.1, 0), (bridge, 0), (bridge + 8, 8), (finalChorus - 1, 85), (finalChorus - 0.1, 0));

        TrackDefinition brass = builder.ChordTrack("Example_Track_Brass", InstrumentKind.Swarm, "swarm.triumph", "track-red", -7.0, 57, ChordPattern.Sustain);
        KeepSections(builder.Project, brass, "chorus", "outro");
        Legato(brass);
        EndBefore(brass, lastBar);
        brass.InstrumentMacros["flight"] = 0.25;

        // Thema des Refrains: ein weiter Bogen aufwärts, am Ende die Quinte hinab zum Grundton.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Swarm, "swarm.anthem-lead", "track-orange", -7.0);
        lead.InstrumentMacros["low"] = 25;
        lead.SendLevels = [0.2, 0.0];
        const string theme = "0:3:G5 3:0.5:A5 3.5:0.5:B5 4:3:A5 7:0.5:G5 7.5:0.5:F#5 8:2:G5 10:1:E5 11:1:G5 12:3:B5 15:1:D6"
            + " 16:2:C6 18:1:B5 19:1:G5 20:2:A5 22:1:F#5 23:1:A5 24:2:F#5 26:1:D#5 27:1:F#5 28:4:E5";
        builder.Play(lead, 16, theme);
        builder.Play(lead, 32, theme);
        builder.Play(lead, 40, "0:2:G5 2:2:C6 4:2:A5 6:2:F#5 8:8:G#5");

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Wavetable, "wave.sub-foundation", "track-green", -10.5);
        builder.Riff(bass, 8, 16, "R---------------", 28);
        builder.Riff(bass, 16, 24, "R-----R-R-----R-", 28);
        builder.Riff(bass, 28, 32, "R---------------", 28);
        builder.Riff(bass, 32, 40, "R-----R-R-----R-", 28);
        builder.Riff(bass, 40, 44, "R---------------", 28);

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.fx-cinematic", "track-grey", -9.0);
        WriteMigrationDrums(builder, drums);
        return builder.Finish();
    }

    // Große Trommeln: Strophe angedeutet, Refrain voll, vor jedem Refrain ein Wirbel und eine Lücke auf der letzten Zählzeit.
    private static void WriteMigrationDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const int deep = 85;
        const int middle = 77;
        const int quick = 69;
        const int thump = 84;
        const int boom = 36;
        const int riser = 37;
        const int strike = 72;
        const int cymbal = 74;
        const string deepPattern = "X.....x...X...x.X.....x...X..xx.";
        const string middlePattern = "....x.......x.......x.....x.x...";

        builder.Drums(drums, 8, 12, (deep, "x...............o.........o....."));
        foreach (int build in (int[])[12, 28])
        {
            builder.Drums(drums, build, build + 2, (deep, deepPattern), (middle, "............o.........o.....o..."));
            builder.Drums(drums, build + 2, build + 3, (deep, "x.x.x.x.x.x.x.x."), (middle, "....x.......x..."));
            builder.Drums(drums, build + 3, build + 4, (deep, "xxxxxxxxXXXX...."), (middle, "..x...x.x.x....."), (riser, "x..............."));
        }

        foreach (int start in (int[])[16, 32])
        {
            builder.Drums(drums, start, start + 8, (deep, deepPattern), (middle, middlePattern), (quick, "g.oxg.oxg.oxg.ox"), (strike, "........X......."));
            builder.Drums(drums, start, start + 1, (boom, "X..............."), (thump, "X..............."), (cymbal, "X..............."));
            builder.Drums(drums, start + 4, start + 5, (boom, "x..............."), (cymbal, "x..............."));
        }

        builder.Drums(drums, 24, 25, (boom, "X..............."));
        builder.Drums(drums, 40, 42, (deep, "X.......x...x..."), (cymbal, "x..............."));
        builder.Drums(drums, 42, 43, (boom, "X..............."), (thump, "X..............."), (cymbal, "X..............."));
    }

    // Akkorde ohne Lücke: Jeder klingt genau bis zum nächsten, so fliegt der Schwarm, statt neu anzusetzen.
    private static void Legato(TrackDefinition track)
    {
        foreach (NoteDefinition note in track.Clips.SelectMany(clip => clip.Notes))
        {
            note.LengthBeats = Math.Ceiling(note.LengthBeats);
        }
    }

    // Entfernt die Noten ab einem Schlag, damit der Ausklang noch ins Stück passt.
    private static void EndBefore(TrackDefinition track, double beat)
    {
        foreach (MidiClipDefinition clip in track.Clips)
        {
            clip.Notes.RemoveAll(note => clip.StartBeat + note.StartBeat >= beat - 1e-6);
        }
    }

    private static void Automate(TrackDefinition track, string macro, params (double Beat, double Value)[] points)
        => track.AutomationLanes.Add(new AutomationLaneDefinition
        {
            TargetKey = RoutingKeys.InstrumentMacro(macro),
            Points = [.. points.Select(point => new AutomationPoint { Beat = point.Beat, Value = point.Value })],
        });
}
