using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Glasfassade“: ein schlankes Synth-Instrumental der mittleren 80er – eine eigene Komposition (Melodie, Harmonie und
/// Rhythmen sind neu geschrieben). Bewusst sparsam arrangiert, damit jedes Instrument für sich zu hören ist: trockener
/// Drumcomputer mit Handclaps, synkopierter Bass, ein kurzes, rhythmisches Riff auf einem Clavinet-artigen Synth (kein
/// Square-Lead), eine Marimba, die Thema B und die Bridge singt, und eine leise Fläche.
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

        // Das Riff: kurz und rhythmisch auf einem Clavinet-artigen Synth – eine punktierte Figur, deren Antwort sich
        // jedes Mal etwas ändert. Leises Slapback-Echo.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Poly, "poly.obx-clav-keys", "track-green", -17.5);
        ShapePoly(lead, sound =>
        {
            sound.Oscillators[0].PulseWidth = 0.32;
            sound.Oscillators[1].Level = 0.15;
            sound.FilterMode = 0.0;
            sound.FilterCutoffHz = 1_700.0;
            sound.FilterResonance = 0.15;
            sound.FilterEnvelopeOctaves = 1.8;
            sound.FilterVelocityOctaves = 0.8;
        });
        lead.Effects = [Effect("delay", ("sync", 3), ("feedback", 12), ("mix", 12))];
        lead.SendLevels = [0.15, 0.0];
        const string call = "0:0.25:G4 0.75:0.25:G4 1.5:0.25:C5 2.5:0.25:Bb4 3:0.5:C5";
        const string riffOpen = call + " 4:0.25:Ab4 4.5:0.25:Ab4 5:0.25:C5 5.75:0.25:Eb5 6.5:0.25:F5 7:0.5:Eb5"
            + " 8:0.25:G4 8.75:0.25:G4 9.5:0.25:C5 10.5:0.25:Bb4 11:0.5:C5 12:0.25:B4 12.5:0.25:B4 13:0.25:D5 13.75:0.25:F5 14.5:1:G5";
        const string riffClose = call + " 4:0.25:Ab4 4.5:0.25:Ab4 5:0.25:C5 5.75:0.25:Eb5 6.5:0.25:F5 7:0.5:Eb5"
            + " 8:0.25:G4 8.75:0.25:G4 9.5:0.25:C5 10.5:0.25:Bb4 11:0.5:C5 12:0.25:D5 12.5:0.25:D5 13:0.25:B4 13.75:0.25:G4 14.5:1:C5";
        foreach (int verseBar in (int[])[4, 16, 32])
        {
            builder.Play(lead, verseBar, riffOpen);
            builder.Play(lead, verseBar + 4, riffClose);
        }

        builder.Play(lead, 40, call + " 4:4:C5");
        ExampleBuilder.LowerHighSections(lead, 66.0);
        builder.Harmonize(lead);

        // Marimba: singt Thema B und spielt die Bridge allein; im Intro ein leiser Puls.
        TrackDefinition marimba = builder.Melody("Example_Track_Marimba", InstrumentKind.FmSynth, "fm.marimba", "track-amber", -9.0);
        marimba.Pan = 0.25;
        marimba.SendLevels = [0.3, 0.0];
        const string themeB = "0:1.5:C5 1.5:0.5:Eb5 2:2:Ab5 4:1.5:D5 5.5:0.5:F5 6:2:Bb5 8:1.5:Eb5 9.5:0.5:G5 10:2:Bb5 12:3:B4 15:1:D5";
        builder.Play(marimba, 12, themeB);
        builder.Play(marimba, 28, themeB);
        builder.Play(marimba, 24, "0:1.5:F5 1.5:0.5:Ab5 2:2:C6 4:1.5:G5 5.5:0.5:B5 6:2:D6 8:1.5:Ab5 9.5:0.5:C6 10:2:Eb6 12:2:D6 14:2:B5");
        builder.Play(marimba, 0, "0:0.5:C5 2:0.5:G4 4:0.5:Ab4 6:0.5:C5 8:0.5:Eb5 10:0.5:C5 12:0.5:D5 14:0.5:B4");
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
