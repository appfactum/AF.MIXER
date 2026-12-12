using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Glasfassade“: ein schlankes Synth-Instrumental der mittleren 80er – eine eigene Komposition (Melodie, Harmonie und
/// Rhythmen sind neu geschrieben). Bewusst sparsam arrangiert, damit jedes Instrument für sich zu hören ist: trockener
/// Drumcomputer mit Handclaps, synkopierter Bass, ein staccato gespielter Square-Lead mit Sprüngen und Pausen, eine
/// Marimba, die antwortet, und eine leise Fläche nur in Thema B, Bridge und Schluss.
/// </summary>
public static partial class ExampleProjects
{
    // ── Synth-Instrumental der 80er: „Glasfassade“ (c-Moll, 112 BPM) ─────────────────────────────────────────────────
    private static ProjectDocument CreateSynthInstrumental(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 112, keyRoot: 0, isMinor: true);
        builder.Section("intro", "Cm Fm Cm G");
        builder.Section("verse", "Cm Fm Cm G Cm Fm Cm G");
        builder.Section("chorus", "Ab Bb Eb G");
        builder.Section("verse", "Cm Fm Cm G Cm Fm Cm G");
        builder.Section("bridge", "Fm G Ab G");
        builder.Section("chorus", "Ab Bb Eb G");
        builder.Section("verse", "Cm Fm Cm G Cm Fm Cm G");
        builder.Section("outro", "Cm Fm Cm Cm");

        // Drumcomputer fast trocken: kurzes Gate, wenig Hall – die Handclaps stehen vorn.
        TrackDefinition drums = builder.Melody("Example_Track_DrumMachine", InstrumentKind.Pads, "pads.pop-synth", "track-red", -9.0);
        drums.InstrumentData = PadsSerializer.Encode(EightiesKit("Glass 80s", gateHoldMilliseconds: 30, snareSend: 0.25));
        WriteSynthInstrumentalDrums(builder, drums);

        // Synkopierter Bass in Achteln und Sechzehnteln; in der Bridge lange Töne.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Poly, "poly.ju60-bass", "track-violet", -4.0);
        builder.Riff(bass, 0, 24, "R..RR.R.R..RO.R.", 31);
        builder.Riff(bass, 24, 28, "R-------R---F---", 31, 0.75);
        builder.Riff(bass, 28, 43, "R..RR.R.R..RO.R.", 31);
        builder.Riff(bass, 43, 44, "R---------------", 31);

        // Leise Fläche nur in Thema B, Bridge und Schluss.
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Poly, "poly.ju60-air-pad", "track-teal", -15.0, 62, ChordPattern.Sustain);
        KeepSections(builder.Project, pad, "chorus", "bridge", "outro");
        pad.SendLevels = [0.3, 0.0];

        // Square-Lead, staccato: kurze Töne, Sprünge, viele Pausen; leises Slapback-Echo.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Poly, "poly.ju60-square-lead", "track-green", -9.0);
        lead.Effects = [Effect("delay", ("sync", 3), ("feedback", 12), ("mix", 12))];
        lead.SendLevels = [0.15, 0.0];
        const string hook = "0:0.25:G4 0.5:0.25:G4 0.75:0.25:C5 1.5:0.25:Bb4 2:0.5:G4 3:0.25:Eb5 3.5:0.25:D5"
            + " 4:0.25:C5 4.75:0.25:Ab4 5.5:0.25:F4 6:0.75:C5 7.5:0.25:Ab4"
            + " 8:0.25:G4 8.5:0.25:G4 8.75:0.25:C5 9.5:0.25:Eb5 10:0.5:G5 11:0.25:F5 11.5:0.25:Eb5";
        const string hookOpen = hook + " 12:0.25:D5 12.75:0.25:B4 13.5:0.25:G4 14:1:D5";
        const string hookClose = hook + " 12:0.25:D5 12.5:0.25:F5 13:0.25:Eb5 13.5:0.25:D5 14:1:B4";
        const string themeB = "0:0.5:C5 0.5:0.5:Eb5 1:1:Ab5 2.5:0.25:G5 3:0.5:Eb5 4:0.5:D5 4.5:0.5:F5 5:1:Bb5 6.5:0.25:Ab5 7:0.5:F5"
            + " 8:0.75:G5 8.75:0.25:Eb5 9.5:0.5:Bb4 10:1:Eb5 12:0.25:D5 12.5:0.25:F5 13:0.25:B4 13.5:0.25:D5 14:2:G5";
        foreach (int verseBar in (int[])[4, 16, 32])
        {
            builder.Play(lead, verseBar, hookOpen);
            builder.Play(lead, verseBar + 4, hookClose);
        }

        builder.Play(lead, 12, themeB);
        builder.Play(lead, 28, themeB);
        builder.Play(lead, 40, "0:0.25:G4 0.5:0.25:G4 0.75:0.25:C5 1.5:0.25:Bb4 2:0.5:G4 4:0.25:C5 4.75:0.25:Ab4 5.5:0.25:F4 6:0.75:C5 8:4:C5");

        // Marimba: antwortet in den Pausen des Hooks (zweite Runde), spielt die Bridge allein.
        TrackDefinition marimba = builder.Melody("Example_Track_Marimba", InstrumentKind.FmSynth, "fm.marimba", "track-amber", -10.0);
        marimba.Pan = 0.3;
        marimba.SendLevels = [0.25, 0.0];
        const string answer = "6:0.25:G5 6.5:0.25:F5 7:0.25:Eb5 14:0.25:B5 14.5:0.25:G5 15:0.25:D5";
        foreach (int verseBar in (int[])[16, 32])
        {
            builder.Play(marimba, verseBar, answer);
            builder.Play(marimba, verseBar + 4, answer);
        }

        builder.Play(marimba, 24, "0:0.5:F5 0.5:0.5:C5 1:0.5:Ab4 1.5:0.5:C5 2:1:F5 4:0.5:D5 4.5:0.5:B4 5:0.5:G4 5.5:0.5:B4 6:1:D5"
            + " 8:0.5:Eb5 8.5:0.5:C5 9:0.5:Ab4 9.5:0.5:C5 10:1:Eb5 12:0.5:D5 12.5:0.5:B4 13:0.5:G4 13.5:0.5:F4 14:2:G4");
        builder.Play(marimba, 0, "0:0.5:C5 2:0.5:G4 4:0.5:Ab4 6:0.5:C5 8:0.5:Eb5 10:0.5:C5 12:0.5:D5 14:0.5:B4");
        // Gläserne Sequenz (AF Mono) hebt die letzte Runde von Thema A an.
        TrackDefinition sequence = builder.Melody("Example_Track_Sequence", InstrumentKind.MonoSynth, "mono.glass-sequence", "track-blue", -17.0);
        sequence.Pan = -0.3;
        sequence.SendLevels = [0.2, 0.3];
        builder.Arpeggio(sequence, 32, 40, "0.2.1.2.0.2.1.2.", 67, 0.6);
        return builder.Finish();
    }

    private static void WriteSynthInstrumentalDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const string kick = "X.......X.x.....";
        const string backbeat = "....X.......X...";
        const string hats = "x.o.x.o.x.o.x.o.";

        // Intro: Kick und Hi-Hats, Claps ab dem dritten Takt.
        builder.Drums(drums, 0, 2, (Kick, kick), (HatClosed, hats));
        builder.Drums(drums, 2, 4, (Kick, kick), (Clap, backbeat), (HatClosed, hats));

        // Thema A: Clap mit leiser Snare, Hi-Hats in Achteln; am Ende jeder Runde zwei Toms.
        foreach (int start in (int[])[4, 16, 32])
        {
            builder.Drums(drums, start, start + 8, (Kick, kick), (Clap, backbeat), (Snare, "....o.......o..."), (HatClosed, hats));
            builder.TomFill(drums, start + 7, 3.0, TomMid, 3, -2, -5, -9);
        }

        // Thema B: dazu Shaker in Sechzehnteln und ein Becken am Anfang.
        foreach (int start in (int[])[12, 28])
        {
            builder.Drums(drums, start, start + 1, (Crash, "X..............."));
            builder.Drums(drums, start, start + 4, (Kick, kick), (Clap, backbeat), (Snare, "....x.......x..."), (HatClosed, hats), (Shaker, "g.x.g.x.g.x.g.x."));
        }

        // Bridge: nur Kick und Rimshot, die Marimba hat den Platz.
        builder.Drums(drums, 24, 28, (Kick, "X.......X......."), (Rim, "....x.......x..x"));

        // Schluss.
        builder.Drums(drums, 40, 43, (Kick, kick), (Clap, backbeat), (HatClosed, hats));
        builder.Drums(drums, 43, 44, (Kick, "X..............."), (Clap, "X..............."), (Crash, "X..............."));
    }
}
