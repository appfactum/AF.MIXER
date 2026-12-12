using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Sperrstunde“: dunkler Nacht-Pop der mittleren 80er – eine eigene Komposition (Melodie, Harmonie und Rhythmen sind neu
/// geschrieben). Typisch für den Stil: mittleres Tempo, pulsierender Achtelbass, ein gedämpftes, gitarrenartiges Riff,
/// große Gated Snare, ein Chor, der im Refrain in stampfenden Vierteln ruft, und eine Stimme, die darauf antwortet.
/// </summary>
/// <remarks>
/// Melodisch eigen: Die Strophe singt lange, vorgezogene Töne über den Taktstrich mit dorischer Farbe (C-Dur über
/// g-Moll); der Vor-Refrain steigt in Vierteltriolen; im Refrain ruft der Chor in gleichmäßigen Vierteln, die Stimme
/// antwortet mit hohen, gehaltenen Tönen auf den Offbeats.
/// </remarks>
public static partial class ExampleProjects
{
    // ── Nacht-Pop der 80er: „Sperrstunde“ (g-Moll, 106 BPM) ──────────────────────────────────────────────────────────
    private static ProjectDocument CreateNightPop(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 106, keyRoot: 7, isMinor: true);
        builder.Section("intro", "Gm Gm Eb F Gm Gm Eb F");
        builder.Section("verse", "Gm C Gm C Eb Bb C D");
        builder.Section("prechorus", "Eb F Eb D");
        builder.Section("chorus", "Gm Bb F C Gm Bb Eb D");
        builder.Section("verse", "Gm C Gm C Eb Bb C D");
        builder.Section("prechorus", "Eb F Eb D");
        builder.Section("chorus", "Gm Bb F C Gm Bb Eb D");
        builder.Section("breakdown", "Cm Gm Cm D");
        builder.Section("chorus", "Gm Bb F C Gm Bb Eb D");
        builder.Section("outro", "Gm Eb F Gm");

        // Drumcomputer mit großer Gated Snare (Bus 1 als eigener Kanal im Mixer).
        TrackDefinition drums = builder.Melody("Example_Track_DrumMachine", InstrumentKind.Pads, "pads.pop-synth", "track-red", -8.0);
        drums.InstrumentData = PadsSerializer.Encode(EightiesKit("Curfew 80s", gateHoldMilliseconds: 140, snareSend: 0.85));
        WriteNightPopDrums(builder, drums);

        // Pulsierender Achtelbass.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Poly, "poly.p5-pluck-bass", "track-violet", -3.0);
        builder.Riff(bass, 4, 48, "R.R.R.R.R.R.R.O.", 31);
        builder.Riff(bass, 48, 52, "R---------------", 31, 0.75);
        builder.Riff(bass, 52, 63, "R.R.R.R.R.R.R.O.", 31);
        builder.Riff(bass, 63, 64, "R---------------", 31);

        // Gedämpftes Clavinet als gitarrenartiges Riff (Intro, Strophen, Schluss), mit Achtel-Echo.
        TrackDefinition riff = builder.Melody("Example_Track_Riff", InstrumentKind.Keys, "keys.muted-clav", "track-amber", -9.0);
        riff.Effects = [Effect("delay", ("sync", 4), ("feedback", 20), ("mix", 16))];
        riff.Pan = -0.25;
        riff.SendLevels = [0.1, 0.0];
        foreach ((int from, int to) in ((int, int)[])[(0, 16), (28, 36), (48, 52), (60, 63)])
        {
            builder.Riff(riff, from, to, "R.RFR.RSR.RFS.F.", 43, 0.8);
        }

        // Stabs im Refrain: Akkorde auf der Eins und als Synkope am Taktende.
        TrackDefinition stabs = builder.Melody("Example_Track_Stabs", InstrumentKind.Poly, "poly.obx-poly-stab", "track-orange", -11.0);
        stabs.Pan = 0.2;
        stabs.SendLevels = [0.2, 0.0];
        foreach (int chorusBar in (int[])[20, 40, 52])
        {
            StackedHits(builder, stabs, chorusBar, chorusBar + 8, "R---......R-..R-", 55, 0.88);
        }

        StackedHits(builder, stabs, 4, 8, "R---............", 55, 0.8);

        // Streicher ab dem Vor-Refrain.
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Poly, "poly.jp8-silk-strings", "track-teal", -14.0, 62, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "prechorus", "chorus", "breakdown");
        strings.SendLevels = [0.3, 0.0];

        // Chor: ruft im Refrain in gleichmäßigen Vierteln.
        TrackDefinition choir = builder.Melody("Example_Track_Choir", InstrumentKind.Wavetable, "wave.aah-choir", "track-blue", -10.0);
        choir.SendLevels = [0.35, 0.0];
        const string chant = "0:1:D5 1:1:D5 2:1:D5 3:1:Bb4 4:1:F5 5:1:F5 6:1:F5 7:1:D5 8:1:C5 9:1:C5 10:1:C5 11:1:A4 12:1:E5 13:1:E5 14:2:C5"
            + " 16:1:D5 17:1:D5 18:1:D5 19:1:G5 20:1:F5 21:1:F5 22:1:F5 23:1:Bb5 24:1:G5 25:1:G5 26:1:G5 27:1:Eb5 28:4:F#5";
        foreach (int chorusBar in (int[])[20, 40, 52])
        {
            builder.Play(choir, chorusBar, chant);
        }

        builder.Play(choir, 60, "0:1:D5 1:1:D5 2:1:D5 3:1:Bb4 4:1:Eb5 5:1:Eb5 6:1:Eb5 7:1:G4 8:1:C5 9:1:C5 10:1:C5 11:1:A4 12:4:G4");

        // Stimme (Vokal-Lead aus AF Wave).
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Wavetable, "wave.vowel-lead", "track-green", -8.0);
        lead.SendLevels = [0.25, 0.15];
        const string verse = "0.5:1:D5 1.5:2.5:Bb4 4.5:1:E5 5.5:2.5:C5 8.5:1:D5 9.5:1:F5 10.5:1.5:G5 12.5:1:E5 13.5:2.5:G4"
            + " 16.5:1:G5 17.5:2.5:Eb5 20.5:1:F5 21.5:2.5:D5 24:0.667:E5 24.667:0.667:G5 25.333:0.667:E5 26:2:C5 28:0.667:D5 28.667:0.667:F#5 29.333:0.667:A5 30:2:D5";
        const string preChorus = "0:0.667:G4 0.667:0.667:Bb4 1.333:0.667:Eb5 2:2:G5 4:0.667:A4 4.667:0.667:C5 5.333:0.667:F5 6:2:A5"
            + " 8:0.667:Bb4 8.667:0.667:Eb5 9.333:0.667:G5 10:2:Bb5 12:4:A5";
        const string answers = "2.5:1.5:G5 6.5:1.5:Bb5 10.5:1.5:A5 14.5:1.5:G5 18.5:1.5:Bb5 22.5:1.5:D6 26.5:1.5:Bb5 30:2:A5";
        foreach (int verseBar in (int[])[8, 28])
        {
            builder.Play(lead, verseBar, verse);
            builder.Play(lead, verseBar + 8, preChorus);
            builder.Play(lead, verseBar + 12, answers);
        }

        builder.Play(lead, 48, "0:3:Eb4 3:1:G4 4:4:D4 8:3:Eb4 11:1:C5 12:4:A4");
        builder.Play(lead, 52, answers);

        PadsBusChannels.Set(builder.Project, drums, 0, true, string.Format(CultureInfo.CurrentCulture, text("Pads_BusChannelName"), drums.Name, 1));
        PadsBusChannels.FindChannel(builder.Project, drums, 0)!.VolumeDecibels = drums.VolumeDecibels + 3.0;
        // Kristall-Pluck (AF Saw) als Glitzer in zweitem und letztem Refrain.
        TrackDefinition sparkle = builder.Melody("Example_Track_Sparkle", InstrumentKind.Supersaw, "saw.pluck.crystal", "track-amber", -17.0);
        sparkle.Pan = 0.35;
        sparkle.SendLevels = [0.3, 0.35];
        foreach (int chorusSection in (int[])[6, 8])
        {
            int start = builder.SectionBar(chorusSection);
            builder.Arpeggio(sparkle, start, start + 8, "0..2..1..3..2...", 74, 0.62);
        }

        // Phaser-E-Piano (AF Keys) in der zweiten Strophe und im Breakdown.
        TrackDefinition keys = builder.ChordTrack("Example_Track_Keys", InstrumentKind.Keys, "keys.phaser-tine", "track-blue", -14.0, 62, ChordPattern.LaidBack);
        KeepBars(builder, keys, builder.SectionBar(4), builder.SectionBar(7));
        keys.Pan = -0.3;
        keys.SendLevels = [0.3, 0.0];

        // Abwärts-Effekt (AF Wave) auf jeden Refrain-Anfang.
        TrackDefinition fx = builder.Melody("Example_Track_Fx", InstrumentKind.Wavetable, "wave.crash-down", "track-grey", -18.0);
        fx.SendLevels = [0.35, 0.2];
        foreach (int chorusSection in (int[])[3, 6, 8])
        {
            builder.Play(fx, builder.SectionBar(chorusSection), "0:8:G4");
        }
        return builder.Finish();
    }

    private static void WriteNightPopDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const string kick = "X.....x.X.x.....";
        const string backbeat = "....X.......X...";
        const string eighths = "x.o.x.o.x.o.x.o.";

        // Intro: nur Hi-Hat, dann der Groove; Tom-Fahrt in die Strophe.
        builder.Drums(drums, 0, 4, (HatClosed, eighths));
        builder.Drums(drums, 4, 7, (Kick, kick), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 7, 8, (Kick, "X.....x.X......."), (Snare, "....X..........."), (HatClosed, "x.o.x.o........."));
        builder.TomFill(drums, 7, 2.0, TomMid, 7, 5, 2, 0, -2, -5, -7, -10);

        foreach (int start in (int[])[8, 28])
        {
            builder.Drums(drums, start, start + 8, (Kick, kick), (Snare, backbeat), (HatClosed, eighths));

            // Vor-Refrain: Kick auf allen Vierteln, Snare verdichtet sich.
            builder.Drums(drums, start + 8, start + 11, (Kick, "X...X...X...X..."), (Snare, backbeat), (HatClosed, eighths));
            builder.Drums(drums, start + 11, start + 12, (Kick, "X...X...X...X..."), (Snare, "....X...x.x.XXXX"));
        }

        foreach (int start in (int[])[20, 40, 52])
        {
            builder.Drums(drums, start, start + 1, (Crash, "X..............."));
            builder.Drums(drums, start, start + 7, (Kick, kick), (Snare, backbeat), (Clap, backbeat), (HatClosed, "x.o.x.o.x.o.x..."), (HatOpen, "..............x."), (Tambourine, "..x...x...x...x."));
            builder.Drums(drums, start + 7, start + 8, (Kick, "X.....x.X......."), (Snare, "....X.......F.F."), (Clap, "....X..........."), (HatClosed, "x.o.x.o.x.o....."));
        }

        // Breakdown: halbes Tempo, lange Tom-Fahrt zurück in den Refrain.
        builder.Drums(drums, 48, 51, (Kick, "X.......X......."), (Snare, "........X......."), (HatClosed, "o...o...o...o..."));
        builder.Drums(drums, 51, 52, (Kick, "X..............."));
        builder.TomFill(drums, 51, 2.0, TomHigh, 9, 7, 4, 2, -1, -3, -6, -8);

        builder.Drums(drums, 60, 63, (Kick, kick), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 63, 64, (Kick, "X..............."), (Snare, "X..............."), (Crash, "X..............."));
    }
}
