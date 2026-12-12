using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Maschinenhalle“: ein dunkler Industrial-Shuffle – eine eigene Komposition (Linien, Harmonie und Rhythmen sind neu
/// geschrieben). Wenig Pop, wenig Akkorde: Das Stück lebt von einstimmigen Synth-Linien über einem stampfenden Groove –
/// ein bluesiges Riff, ein knurrender Bass, eine pulsierende Sequenz, ein schneidender Sync-Lead und ein Maschinen-Drone.
/// </summary>
/// <remarks>
/// Notiert im halben Tempo (64 BPM, gefühlt 128): Ein Sechzehntel ist eine gefühlte Achtel, der Swing der Clips (67 %)
/// macht daraus den Shuffle – so wie man ihn auch im Drum-Editor programmiert. Die Kick stampft auf jeder gefühlten
/// Viertel, Clap und Snare auf 2 und 4.
/// </remarks>
public static partial class ExampleProjects
{
    private const double ShuffleSwingPercent = 67.0;

    // ── Industrial: „Maschinenhalle“ (cis-Moll, 64 BPM notiert, Shuffle) ──────────────────────────────────────────────
    private static ProjectDocument CreateIndustrial(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 64, keyRoot: 1, isMinor: true);
        builder.Section("intro", "C#m C#m C#m C#m");
        builder.Section("verse", "C#m C#m E C#m");
        builder.Section("chorus", "E F# C#m G#");
        builder.Section("verse", "C#m C#m E C#m");
        builder.Section("chorus", "E F# C#m G#");
        builder.Section("breakdown", "C#m C#m C#m C#m");
        builder.Section("chorus", "E F# C#m G#");
        builder.Section("outro", "C#m C#m");

        // Schlagzeug: Werks-Kit „Industrial“ von AF Pads.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.techno-industrial", "track-red", -7.0);
        drums.SendLevels = [0.1, 0.0];
        WriteIndustrialDrums(builder, drums);

        // Knurrender Bass (AF Mono): Grundton, kleine Septime, Terz und Quinte im Shuffle.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.MonoSynth, "mono.growl-bass", "track-violet", -7.0);
        builder.Riff(bass, 1, 20, "R..RR.S.R..RT.F.", 37);
        builder.Riff(bass, 22, 29, "R..RR.S.R..RT.F.", 37);
        builder.Riff(bass, 29, 30, "R---------------", 37);

        // Das Riff: bluesige, einstimmige Linie mit der verminderten Quinte (G) – trocken, mit kurzem Echo.
        TrackDefinition riff = builder.Melody("Example_Track_Riff", InstrumentKind.Poly, "poly.p5-sync-keys", "track-amber", -6.0);
        riff.Effects = [Effect("delay", ("sync", 3), ("feedback", 15), ("mix", 12))];
        riff.Pan = -0.2;
        const string riffA = "0:0.25:C#4 0.75:0.25:E4 1:0.25:F#4 1.75:0.25:G4 2:0.5:G#4 2.75:0.25:F#4 3:0.25:E4 3.5:0.5:C#4";
        const string riffB = "0:0.25:C#4 0.75:0.25:E4 1:0.25:F#4 1.75:0.25:G#4 2:0.5:B4 2.75:0.25:G#4 3:0.25:F#4 3.25:0.25:E4 3.5:0.5:C#4";
        foreach (int bar in (int[])[2, 4, 6, 12, 14, 24, 26, 28])
        {
            builder.Play(riff, bar, riffA);
            if (bar < 28)
            {
                builder.Play(riff, bar + 1, riffB);
            }
        }

        builder.Play(riff, 22, riffA, transpose: -12);
        builder.Play(riff, 23, riffB, transpose: -12);
        builder.Play(riff, 29, "0:4:C#4");

        // Sequenz: pulsierende Sechzehntel mit Oktave und Septime (Refrains, Breakdown).
        TrackDefinition sequence = builder.Melody("Example_Track_Sequence", InstrumentKind.MonoSynth, "mono.dark-sequence", "track-blue", -12.0);
        sequence.Pan = 0.3;
        sequence.SendLevels = [0.1, 0.15];
        foreach ((int from, int to) in ((int, int)[])[(8, 12), (16, 24), (24, 28)])
        {
            builder.Riff(sequence, from, to, "RRORRRORRRORRSOR", 49, 0.75);
        }

        // Sync-Lead: lange, absteigende Linie über den Refrains, kurze Einwürfe in der zweiten Strophe.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.MonoSynth, "mono.screaming-sync", "track-green", -11.0);
        lead.SendLevels = [0.2, 0.2];
        const string line = "0:2:B5 2:2:G#5 4:2:A#5 6:2:F#5 8:1.5:G#5 9.5:0.5:E5 10:2:C#5 12:2:D#5 14:2:C5";
        foreach (int chorusBar in (int[])[8, 16, 24])
        {
            builder.Play(lead, chorusBar, line);
        }

        builder.Play(lead, 12, "3.5:0.5:G#5 7.5:0.5:B5 11.5:0.5:G#5 15:1:E5");

        // Maschinen-Drone: liegender Grundton in Intro, Breakdown und Schluss.
        TrackDefinition drone = builder.Melody("Example_Track_Drone", InstrumentKind.MonoSynth, "mono.machine-drone", "track-teal", -14.0);
        drone.SendLevels = [0.3, 0.0];
        builder.Riff(drone, 0, 4, "R---------------", 37, 0.7);
        builder.Riff(drone, 20, 24, "R---------------", 37, 0.7);
        builder.Riff(drone, 28, 30, "R---------------", 37, 0.7);

        // Harte FM-Akkorde (DX7 „HEAVYMETAL“) nur auf den Akkordwechseln der Refrains.
        TrackDefinition stabs = builder.Melody("Example_Track_Stabs", InstrumentKind.FmSynth, "dx7rom.heavymetal", "track-orange", -13.0);
        stabs.Pan = 0.15;
        stabs.SendLevels = [0.15, 0.0];
        foreach (int chorusBar in (int[])[8, 16, 24])
        {
            StackedHits(builder, stabs, chorusBar, chorusBar + 4, "R---......R-....", 49, 0.85);
        }

        // Shuffle: alle Clips mit Swing.
        foreach (MidiClipDefinition clip in builder.Project.Tracks.SelectMany(track => track.Clips))
        {
            clip.SwingPercent = ShuffleSwingPercent;
        }

        // Kathedralen-Orgel im Breakdown, Metall-Atem (AF Wave) im Intro und Schluss – beide im Shuffle wie der Rest.
        TrackDefinition organ = builder.ChordTrack("Example_Track_Organ", InstrumentKind.Organ, "organ.cathedral", "track-amber", -16.0, 55, ChordPattern.Sustain);
        KeepSections(builder.Project, organ, "breakdown");
        organ.SendLevels = [0.4, 0.0];
        ExampleBuilder.Swing(organ, ShuffleSwingPercent);
        TrackDefinition atmosphere = builder.Melody("Example_Track_Atmosphere", InstrumentKind.Wavetable, "wave.metal-breath", "track-grey", -17.0);
        atmosphere.SendLevels = [0.4, 0.2];
        builder.Play(atmosphere, 0, "0:16:C#3");
        builder.Play(atmosphere, builder.SectionBar(7), "0:8:C#3");
        ExampleBuilder.Swing(atmosphere, ShuffleSwingPercent);
        return builder.Finish();
    }

    private static void WriteIndustrialDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const string stomp = "X.X.X.X.X.X.X.X.";
        const string backbeat = "..X...X...X...X.";
        const string shuffle = "xoxoxoxoxoxoxoxo";
        const string metal = "...x.......x..x.";

        // Intro: erst nur der Drone, dann stampft die Kick, dann Clap.
        builder.Drums(drums, 1, 2, (Kick, stomp));
        builder.Drums(drums, 2, 4, (Kick, stomp), (Clap, backbeat));

        // Strophen: Stampfen mit Clap, Shuffle-Hi-Hat, Metall auf den Synkopen.
        foreach (int start in (int[])[4, 12])
        {
            builder.Drums(drums, start, start + 4, (Kick, stomp), (Clap, backbeat), (HatClosed, shuffle), (Cowbell, metal));
        }

        // Refrains: dazu die Snare.
        foreach (int start in (int[])[8, 16, 24])
        {
            builder.Drums(drums, start, start + 3, (Kick, stomp), (Snare, backbeat), (Clap, backbeat), (HatClosed, shuffle), (Cowbell, metal));
            builder.Drums(drums, start + 3, start + 4, (Kick, stomp), (Snare, "..X...X...X.XXXX"), (Clap, backbeat), (HatClosed, "xoxoxoxoxoxo...."));
        }

        // Breakdown: Hi-Hat und Metall allein, dann kommt die Kick zurück.
        builder.Drums(drums, 20, 22, (HatClosed, shuffle), (Cowbell, metal));
        builder.Drums(drums, 22, 24, (Kick, stomp), (HatClosed, shuffle), (Cowbell, metal));

        builder.Drums(drums, 28, 29, (Kick, stomp), (Clap, backbeat), (HatClosed, shuffle));
        builder.Drums(drums, 29, 30, (Kick, "X..............."), (Clap, "X..............."));
    }
}
