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
/// Melodisch bewusst anders als die übrigen Beispiele: Statt schrittweiser Linien im lang-kurz-Rhythmus spricht die
/// Strophe tief und rhythmisch auf wiederholten Tönen; der Refrain baut auf wiederholten Tönen im 3-3-2-Rhythmus der
/// Sechzehntel und springt in Akkordtönen; der Vor-Refrain springt in Oktaven, Strophe und Breakdown färben phrygisch
/// (C über h-Moll) und mit dem Leitton Ais der Dominante Fis-Dur.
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

        // Orchester-Hits (DX7 „ORCHESTRA“): Akkorde aus Grundton, Terz und Quinte, folgen auch der Rückung.
        TrackDefinition hits = builder.Melody("Example_Track_Hits", InstrumentKind.FmSynth, "dx7rom.orchestra", "track-amber", -11.0);
        hits.SendLevels = [0.3, 0.0];
        StackedHits(builder, hits, 0, 4, "R-..............R-..R-..........", 54);
        StackedHits(builder, hits, 4, 8, "R-..........R.R.", 54);
        StackedHits(builder, hits, 8, 16, "............................R.R.", 54);
        StackedHits(builder, hits, 28, 36, "............................R.R.", 54);
        foreach (int chorusBar in (int[])[20, 40, 56])
        {
            StackedHits(builder, hits, chorusBar, chorusBar + 1, "R-..............", 54, 1.0);
            StackedHits(builder, hits, chorusBar + 6, chorusBar + 8, "R-..R-..R-..R-..R-..R-..R---....", 54, 0.95);
        }

        // Brass-Stabs auf den Offbeats im Refrain.
        TrackDefinition stabs = builder.Melody("Example_Track_Stabs", InstrumentKind.Poly, "poly.jp8-stab-brass", "track-orange", -11.0);
        stabs.Pan = 0.2;
        stabs.SendLevels = [0.15, 0.1];
        foreach (int chorusBar in (int[])[20, 40, 56])
        {
            StackedHits(builder, stabs, chorusBar, chorusBar + 6, "..R...R...R...R.", 59, 0.85);
        }

        // Streicher in Vor-Refrain und Refrain, Synth-Stimmen im Breakdown und im Schluss.
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Poly, "poly.juno60-strings-2", "track-teal", -13.0, 64, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "prechorus", "chorus");
        strings.SendLevels = [0.3, 0.0];
        TrackDefinition voices = builder.ChordTrack("Example_Track_Choir", InstrumentKind.FmSynth, "dx7rom.syn-vox", "track-blue", -13.0, 62, ChordPattern.Sustain);
        KeepSections(builder.Project, voices, "breakdown", "outro");
        voices.SendLevels = [0.4, 0.1];

        // Lead (statt der Stimme): Strophe tief und sprechend, Vor-Refrain in Oktavsprüngen, Refrain im 3-3-2-Rhythmus.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Poly, "poly.jp8-unison-lead", "track-green", -10.0);
        lead.Effects = [Effect("delay", ("sync", 4), ("feedback", 22), ("mix", 14))];
        lead.SendLevels = [0.2, 0.0];
        const string motif = "0:0.5:B3 0.5:0.5:C4 1:0.5:B3 1.5:0.5:F#3 2:2:B3 8:0.5:C4 8.5:0.5:E4 9:0.5:C4 9.5:0.5:G3 10:2:C4 12:0.5:A#3 12.5:0.5:C#4 13:0.5:F#4 13.5:0.5:A#4 14:2:C#5";
        const string verse = "0:0.75:F#4 0.75:0.75:F#4 1.5:0.5:D4 2:1:B3 3.5:0.5:C4 4:0.75:E4 4.75:0.75:E4 5.5:0.5:C4 6:1.5:G4 7.5:0.5:F#4"
            + " 8:0.75:F#4 8.75:0.75:F#4 9.5:0.5:D4 10:0.5:B3 10.5:0.5:D4 11:1:F#4 12:1:A#4 13:0.5:C#5 13.5:0.5:A#4 14:2:F#4"
            + " 16:0.75:F#4 16.75:0.75:F#4 17.5:0.5:D4 18:1:B3 19.5:0.5:C4 20:0.75:G4 20.75:0.75:G4 21.5:0.5:E4 22:1.5:C5 23.5:0.5:B4"
            + " 24:1:B4 25:0.5:D5 25.5:0.5:B4 26:1:G4 27:1:D4 28:0.5:C#4 28.5:0.5:F#4 29:0.5:A#4 29.5:0.5:C#5 30:2:E5";
        const string preChorus = "0:0.5:D4 0.5:0.5:D5 1:0.5:B4 1.5:0.5:G4 2:2:D5 4:0.5:E4 4.5:0.5:E5 5:0.5:C#5 5.5:0.5:A4 6:2:E5"
            + " 8:0.5:G4 8.5:0.5:G5 9:0.5:D5 9.5:0.5:B4 10:2:G5 12:0.5:A4 12.5:0.5:A5 13:0.5:E5 13.5:0.5:C#5 14:2:A5";
        const string chorus = "0:0.75:G5 0.75:0.75:G5 1.5:0.5:B5 2:1:E5 3:0.5:G5 3.5:0.5:F#5 4:0.75:F#5 4.75:0.75:F#5 5.5:0.5:A#5 6:1:C#5 7:0.5:E5 7.5:0.5:D5"
            + " 8:0.75:D5 8.75:0.75:D5 9.5:0.5:F#5 10:1:B4 11:1:F#5 12:1.5:A5 13.5:0.5:F#5 14:2:D5"
            + " 16:0.75:G5 16.75:0.75:G5 17.5:0.5:B5 18:1:D6 19:0.5:B5 19.5:0.5:G5 20:0.75:A5 20.75:0.75:A5 21.5:0.5:C#6 22:1:E6 23:0.5:C#6 23.5:0.5:A5"
            + " 24:0.5:A#5 24.5:0.5:C#6 25:0.5:A#5 25.5:0.5:F#5 26:2:C#6 28:4:F#5";
        const string breakdownRiff = "0:0.5:B4 0.5:0.5:C5 1:0.5:B4 1.5:0.5:F#4 2:1:B4 3:1:D5 4:0.5:C5 4.5:0.5:E5 5:0.5:C5 5.5:0.5:G4 6:2:C5";
        builder.Play(lead, 4, motif);
        builder.Play(lead, 8, verse);
        builder.Play(lead, 16, preChorus);
        builder.Play(lead, 20, chorus);
        builder.Play(lead, 28, verse);
        builder.Play(lead, 36, preChorus);
        builder.Play(lead, 40, chorus);
        builder.Play(lead, 48, breakdownRiff);
        builder.Play(lead, 50, breakdownRiff);
        builder.Play(lead, 52, breakdownRiff + " 8:1:B4 9:1:D5 10:2:G5 12:1:F#5 13:1:A#5 14:2:C#6");
        builder.Play(lead, 56, chorus, transpose: 2);
        builder.Play(lead, 64, "0:0.75:G#5 0.75:0.75:G#5 1.5:0.5:E5 2:2:C#5 4:2:D5 6:2:A4 8:8:C#5");

        PadsBusChannels.Set(builder.Project, drums, 0, true, string.Format(CultureInfo.CurrentCulture, text("Pads_BusChannelName"), drums.Name, 1));
        // Breakdown: Gate-Akkorde aus AF Saw im Offbeat-Rhythmus.
        TrackDefinition gate = builder.ChordTrack("Example_Track_Gate", InstrumentKind.Supersaw, "saw.gate.offbeat", "track-violet", -16.0, 64, ChordPattern.Sustain);
        KeepSections(builder.Project, gate, "breakdown");
        gate.SendLevels = [0.2, 0.25];

        // Oktav-Lead (Saw) als Gegenstimme im letzten, gerückten Refrain.
        TrackDefinition counter = builder.Melody("Example_Track_Counter", InstrumentKind.Supersaw, "saw.lead.octave", "track-blue", -17.0);
        counter.Pan = 0.3;
        counter.SendLevels = [0.2, 0.3];
        int lastChorus = builder.SectionBar(8);
        builder.Arpeggio(counter, lastChorus, lastChorus + 8, "0..1..2.3..2..1.", 76, 0.62);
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
