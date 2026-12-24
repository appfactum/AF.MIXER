using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Drehmoment“: Hi-NRG der mittleren 80er – eine eigene Komposition (Melodie, Harmonie und Rhythmen sind neu
/// geschrieben). Typisch für den Stil: Kick auf jedem Viertel, galoppierender Oktavbass in Sechzehnteln, offene Hi-Hat auf
/// den Offbeats, Orchester-Hits und Brass-Stabs, Streicher im Refrain, eine Rückung um einen Ganzton vor dem letzten
/// Refrain.
/// </summary>
/// <remarks>
/// Erkennungszeichen sind die Orchester-Hits und der galoppierende Bass; die Melodie singt wie eine Stimme: Strophe auf
/// wiederholten Tönen mit Abgang, Vor-Refrain mit Tonwiederholungen, die sich hochschrauben, Refrain mit einer Zeile, die
/// zweimal kommt und dann in die Höhe geht.
/// </remarks>
public static partial class ExampleProjects
{
    // ── Hi-NRG der 80er: „Drehmoment“ (h-Moll, 130 BPM, letzter Refrain in cis-Moll) ─────────────────────────────────
    private static ProjectDocument CreateHiNrg(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 130, keyRoot: 11, isMinor: true);
        builder.Section("intro", "Bm Bm C Bm Bm Bm C F#");
        builder.Section("verse", "Bm C Bm F# Bm C G F#");
        builder.Section("prechorus", "G A G A");
        builder.Section("chorus", "Em F# Bm D G A F# F#");
        builder.Section("verse", "Bm C Bm F# Bm C G F#");
        builder.Section("prechorus", "G A G A");
        builder.Section("chorus", "Em F# Bm D G A F# F#");
        builder.Section("breakdown", "Bm C Bm C Bm C G F#");
        builder.Section("chorus", "F#m G# C#m E A B G# G#");
        builder.Section("outro", "C#m D C#m C#m");

        // Drumcomputer: kurzes Gate, Clap und Snare zusammen auf 2 und 4.
        TrackDefinition drums = builder.Melody("Example_Track_DrumMachine", InstrumentKind.Pads, "pads.pop-synth", "track-red", -8.0);
        drums.InstrumentData = PadsSerializer.Encode(EightiesKit("Torque 80s", gateHoldMilliseconds: 50, snareSend: 0.6));
        WriteHiNrgDrums(builder, drums);

        // Galoppierender Oktavbass: Sechzehntel, die Oktave immer auf dem zweiten Sechzehntel nach dem Grundton.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Poly, "poly.jp8-deep-bass", "track-violet", -4.0);
        builder.Riff(bass, 0, 4, "R...R...R...R...", 30, 0.8);
        builder.Riff(bass, 4, 48, "R.ROR.ROR.ROR.RO", 30);
        builder.Riff(bass, 48, 52, "R-------R-------", 30, 0.75);
        builder.Riff(bass, 52, 55, "R.ROR.ROR.ROR.RO", 30);
        builder.Riff(bass, 55, 56, "RRRRRRRROOOOOOOO", 30, 0.9);
        builder.Riff(bass, 56, 67, "R.ROR.ROR.ROR.RO", 30);
        builder.Riff(bass, 67, 68, "R---------------", 30);

        // Orchester-Hits (DX7 „ORCHESTRA“): das Erkennungszeichen – im Intro allein mit der Kick, im Refrain auf der Eins
        // und als Kette am Ende. Akkorde aus Grundton, Terz und Quinte, folgen auch der Rückung.
        TrackDefinition hits = builder.Melody("Example_Track_Hits", InstrumentKind.FmSynth, "dx7rom.orchestra", "track-amber", -11.0);
        hits.SendLevels = [0.3, 0.0];
        StackedHits(builder, hits, 0, 4, "R-..............R-..R-..........", 54);
        StackedHits(builder, hits, 4, 8, "R-..........R.R.", 54);
        foreach (int chorusBar in (int[])[20, 40, 56])
        {
            StackedHits(builder, hits, chorusBar, chorusBar + 1, "R-..............", 54, 1.0);
            StackedHits(builder, hits, chorusBar + 6, chorusBar + 8, "R-..R-..R-..R-..R-..R-..R---....", 54, 0.95);
        }

        StackedHits(builder, hits, 48, 52, "R-..............................", 54, 0.9);

        // Brass-Stabs auf den Offbeats nur im Refrain.
        TrackDefinition stabs = builder.Melody("Example_Track_Stabs", InstrumentKind.Poly, "poly.jp8-stab-brass", "track-orange", -14.0);
        stabs.Pan = 0.2;
        stabs.SendLevels = [0.15, 0.1];
        foreach (int chorusBar in (int[])[20, 40, 56])
        {
            StackedHits(builder, stabs, chorusBar, chorusBar + 6, "..R...R...R...R.", 59, 0.8);
        }

        // Streicher in Vor-Refrain, Refrain und Breakdown.
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Poly, "poly.juno60-strings-2", "track-teal", -14.0, 64, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "prechorus", "chorus", "breakdown");
        strings.SendLevels = [0.3, 0.0];

        // Stimme (warme Akkorde aus AF Poly), mit Echo und Hall etwas nach hinten gesetzt.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Poly, "poly.p5-poly-lead", "track-green", -17.5);
        ShapeWarmLead(lead);
        lead.Effects = [Effect("delay", ("sync", 4), ("feedback", 22), ("mix", 16))];
        lead.SendLevels = [0.3, 0.0];
        const string verse = "0.5:0.5:F#4 1:0.5:F#4 1.5:0.5:F#4 2:0.5:E4 2.5:1.5:D4 4.5:0.5:E4 5:0.5:E4 5.5:0.5:E4 6:0.5:D4 6.5:1.5:C4"
            + " 8.5:0.5:D4 9:0.5:D4 9.5:0.5:F#4 10:2:B4 12.5:0.5:A#4 13:1:F#4 14:2:C#4"
            + " 16.5:0.5:F#4 17:0.5:F#4 17.5:0.5:F#4 18:0.5:E4 18.5:1.5:D4 20.5:0.5:E4 21:0.5:E4 21.5:0.5:E4 22:0.5:D4 22.5:1.5:C4"
            + " 24.5:0.5:D4 25:0.5:D4 25.5:0.5:G4 26:2:B4 28.5:0.5:A#4 29:0.5:C#5 29.5:2.5:F#4";
        const string preChorus = "0:1:B4 1:1:B4 2:1:A4 3:1:B4 4:2:C#5 6:2:A4 8:1:B4 9:1:B4 10:1:A4 11:1:B4 12:4:C#5";
        const string chorus = "0:1:B4 1:1:E5 2:1:D5 3:1:B4 4:3:C#5 7:1:A#4 8:1:B4 9:1:F#5 10:1:E5 11:1:D5 12:3:D5 15:1:B4"
            + " 16:1:B4 17:1:E5 18:1:D5 19:1:B4 20:2:C#5 22:2:E5 24:3:F#5 27:1:E5 28:3.5:C#5";
        builder.Play(lead, 8, verse);
        builder.Play(lead, 16, preChorus);
        builder.Play(lead, 20, chorus);
        builder.Play(lead, 28, verse);
        builder.Play(lead, 36, preChorus);
        builder.Play(lead, 40, chorus);
        builder.Play(lead, 56, chorus, transpose: 2);
        builder.Play(lead, 64, "0:3:G#5 3:1:E5 4:4:C#5 8:8:C#5");
        ExampleBuilder.LowerHighSections(lead);
        builder.Harmonize(lead);

        PadsBusChannels.Set(builder.Project, drums, 0, true, string.Format(CultureInfo.CurrentCulture, text("Pads_BusChannelName"), drums.Name, 1));
        return builder.Finish();
    }

    // Akkord-Hits: dasselbe Muster für Grundton, Terz und Quinte (und die Oktave darüber), je Takt nach dem Akkord.
    private static void StackedHits(ExampleBuilder builder, TrackDefinition track, int fromBar, int toBar, string pattern, int lowestRoot, double velocity = 0.9)
    {
        foreach (char symbol in "RTFO")
        {
            builder.Riff(track, fromBar, toBar, pattern.Replace('R', symbol), lowestRoot, velocity * (symbol == 'R' ? 1.0 : 0.85));
        }
    }

    private static void WriteHiNrgDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const string four = "X...X...X...X...";
        const string backbeat = "....X.......X...";
        const string closed = "xg.gxg.gxg.gxg.g";
        const string open = "..x...x...x...x.";

        // Intro: erst nur die Kick, dann Clap und Hi-Hats, am Ende eine Tom-Fahrt.
        builder.Drums(drums, 0, 4, (Kick, four));
        builder.Drums(drums, 4, 7, (Kick, four), (Clap, backbeat), (HatClosed, closed), (HatOpen, open));
        builder.Drums(drums, 7, 8, (Kick, "X...X..........."), (Clap, "....X..........."), (HatClosed, "xg.gxg.g........"));
        builder.TomFill(drums, 7, 2.0, TomHigh, 7, 5, 2, 0, -2, -5, -7, -10);

        // Strophen: Kick auf allen Vierteln, Clap und Snare zusammen, galoppierende Hi-Hats.
        foreach (int start in (int[])[8, 28])
        {
            builder.Drums(drums, start, start + 8, (Kick, four), (Snare, backbeat), (Clap, backbeat), (HatClosed, closed), (HatOpen, open));
        }

        // Vor-Refrain: Snare-Wirbel, der sich im letzten Takt zu Sechzehnteln verdichtet.
        foreach (int start in (int[])[16, 36])
        {
            builder.Drums(drums, start, start + 3, (Kick, four), (Clap, backbeat), (HatClosed, closed), (HatOpen, open), (Snare, "....X.......X.x."));
            builder.Drums(drums, start + 3, start + 4, (Kick, four), (Snare, "x.x.x.x.xxxxXXXX"), (Clap, "....X.......X..."));
        }

        // Refrains: dazu Tamburin auf den Offbeats und ein Becken am Anfang.
        foreach (int start in (int[])[20, 40, 56])
        {
            builder.Drums(drums, start, start + 1, (Crash, "X..............."));
            builder.Drums(drums, start, start + 7, (Kick, four), (Snare, backbeat), (Clap, backbeat), (HatClosed, closed), (HatOpen, open), (Tambourine, "..x...x...x...x."));
            builder.Drums(drums, start + 7, start + 8, (Kick, four), (Snare, "....X.......F.F."), (Clap, "....X..........."), (HatClosed, closed));
        }

        // Breakdown: erst nur Clap und Hi-Hat, dann kommt die Kick zurück; Tom-Fahrt quer über alle Toms vor der Rückung.
        builder.Drums(drums, 48, 52, (Clap, backbeat), (HatClosed, "x...x...x...x..."));
        builder.Drums(drums, 52, 55, (Kick, four), (Clap, backbeat), (HatClosed, closed));
        builder.Drums(drums, 55, 56, (Kick, "X..............."));
        builder.TomFill(drums, 55, 0.0, TomHigh, 12, 10, 8, 6, 4, 2, 0, -2, -4, -6, -8, -10, -12, -14, -16, -18);

        // Schluss.
        builder.Drums(drums, 64, 67, (Kick, four), (Snare, backbeat), (Clap, backbeat), (HatClosed, closed), (HatOpen, open));
        builder.Drums(drums, 67, 68, (Kick, "X..............."), (Clap, "X..............."), (Crash, "X..............."));
    }
}
