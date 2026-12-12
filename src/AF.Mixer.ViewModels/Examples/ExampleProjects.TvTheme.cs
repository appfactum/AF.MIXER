using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Neonküste“: ein Instrumental im Stil der Titelmusiken von Krimiserien der mittleren 80er – eine eigene Komposition
/// (Melodie, Harmonie und Rhythmen sind neu geschrieben). Typisch für den Stil: Sechzehntel-Sequenzbass ohne Pause,
/// Drumcomputer mit Gated Snare und Simmons-Fahrten, Brass-Stabs, ein schneidender Sync-Lead mit Echo und eine weite
/// Fläche darunter; Moll, zügiges Tempo, Abschnitte wie bei einem Fernsehthema (Thema A, Thema B, Solo).
/// </summary>
public static partial class ExampleProjects
{
    // ── TV-Thema der 80er: „Neonküste“ (f-Moll, 122 BPM) ──────────────────────────────────────────────────────────────
    private static ProjectDocument CreateTvTheme(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 122, keyRoot: 5, isMinor: true);
        builder.Section("intro", "Fm Fm Db Eb Fm Fm Db Eb");
        builder.Section("verse", "Fm Db Eb Fm Fm Db Bbm C");
        builder.Section("chorus", "Db Eb Cm Fm Db Eb C C");
        builder.Section("verse", "Fm Db Eb Fm Fm Db Bbm C");
        builder.Section("chorus", "Db Eb Cm Fm Db Eb C C");
        builder.Section("bridge", "Bbm Bbm Fm Fm Db Db C C");
        builder.Section("chorus", "Db Eb Cm Fm Db Eb C C");
        builder.Section("outro", "Fm Db Eb Fm");

        // Drumcomputer: Kit mit kurzem, hartem Gated Reverb auf der Snare.
        TrackDefinition drums = builder.Melody("Example_Track_DrumMachine", InstrumentKind.Pads, "pads.pop-synth", "track-red", -8.0);
        drums.InstrumentData = PadsSerializer.Encode(EightiesKit("Neon Coast 80s", gateHoldMilliseconds: 90, snareSend: 0.9));
        WriteTvThemeDrums(builder, drums);

        // Sequenzbass: Sechzehntel ohne Pause, Oktaven und Quinten – der Motor des Stücks.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Poly, "poly.jp8-deep-bass", "track-violet", -4.0);
        bass.SendLevels = [0.0, 0.1];
        builder.Riff(bass, 0, 4, "R.RRR.RRR.RRR.RO", 29, 0.78);
        builder.Riff(bass, 4, 40, "RRORRROFRRORRFOR", 29);
        builder.Riff(bass, 40, 46, "R.R.R.RRR.R.R.RO", 29, 0.78);
        builder.Riff(bass, 46, 48, "RRRRRRRRRRRRRROO", 29, 0.9);
        builder.Riff(bass, 48, 59, "RRORRROFRRORRFOR", 29);
        builder.Riff(bass, 59, 60, "R---------------", 29);

        // Weite Fläche aus dem OB-X, durch einen langsamen Phaser.
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Poly, "poly.obx-pwm-pad", "track-teal", -12.0, 60, ChordPattern.Sustain);
        pad.Effects = [Effect("phaser", ("rate", 0.2), ("depth", 55), ("center", 800), ("feedback", 30), ("mix", 35))];
        pad.SendLevels = [0.3, 0.0];

        // Pulsierendes Arpeggio in Sechzehnteln über zwei Oktaven (Thema A, Solo).
        TrackDefinition arp = builder.ChordTrack("Example_Track_Arp", InstrumentKind.Poly, "poly.obx-pulse-arp", "track-blue", -14.0, 64, ChordPattern.Sustain);
        KeepSections(builder.Project, arp, "verse", "bridge");
        arp.Arpeggiator = new ArpeggiatorDefinition { IsEnabled = true, Mode = 2, RateIndex = 2, Octaves = 2, Gate = 0.45 };
        arp.Pan = 0.25;
        arp.SendLevels = [0.15, 0.2];

        // Brass-Stabs im Thema B: gespielt werden Grundtöne, der Akkord-MIDI-Effekt baut die Dreiklänge der Tonart.
        TrackDefinition stabs = builder.Melody("Example_Track_Stabs", InstrumentKind.Poly, "poly.obx-fanfare-brass", "track-orange", -9.0);
        stabs.MidiEffects = new MidiEffectsDefinition { IsEnabled = true, ChordMode = 6 };
        stabs.Pan = -0.15;
        stabs.SendLevels = [0.2, 0.0];
        foreach (int chorusBar in (int[])[16, 32, 48])
        {
            // Nur über den Akkorden der Tonart (die Dominante C-Dur am Ende spielen Fläche und Lead).
            builder.Riff(stabs, chorusBar, chorusBar + 6, "R-..R-....R-R---", 53, 0.9);
        }

        // Sync-Lead mit punktiertem Echo: Thema A, Thema B, Solo im Mittelteil.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Poly, "poly.jp8-sync-lead", "track-green", -10.0);
        lead.Effects = [Effect("delay", ("sync", 6), ("feedback", 28), ("mix", 20))];
        lead.SendLevels = [0.2, 0.0];
        const string themeA = "0:1.5:C5 1.5:0.5:Ab4 2:1:F4 3:1:G4 4:1.5:Ab4 5.5:0.5:F4 6:2:Db5 8:1:Bb4 9:1:Eb5 10:1:G5 11:1:F5 12:3:Eb5 15:1:C5"
            + " 16:1.5:C5 17.5:0.5:Eb5 18:1:F5 19:1:Ab5 20:1.5:G5 21.5:0.5:F5 22:2:Db5 24:1:Bb4 25:1:Db5 26:1:F5 27:1:Db5 28:2:E5 30:1:G5 31:1:Bb5";
        const string themeB = "0:2:Ab5 2:1:F5 3:1:Ab5 4:2:G5 6:1:Eb5 7:1:Bb4 8:1.5:C5 9.5:0.5:Eb5 10:2:G5 12:3:F5 15:1:C5"
            + " 16:2:Ab5 18:1:Bb5 19:1:C6 20:2:Bb5 22:1:G5 23:1:Eb5 24:4:E5 28:2:G5 30:2:C5";
        const string solo = "0:0.5:F5 0.5:0.5:Db5 1:0.5:Bb4 1.5:0.5:Db5 2:1:F5 3:1:Ab5 4:3:Bb5 7:1:Ab5 8:0.5:C6 8.5:0.5:Ab5 9:0.5:F5 9.5:0.5:C5 10:2:F5 12:4:Ab5"
            + " 16:1:Db5 17:1:F5 18:1:Ab5 19:1:Db6 20:4:C6 24:2:Bb5 26:2:G5 28:4:E5";
        builder.Play(lead, 8, themeA);
        builder.Play(lead, 16, themeB);
        builder.Play(lead, 24, themeA);
        builder.Play(lead, 32, themeB);
        builder.Play(lead, 40, solo);
        builder.Play(lead, 48, themeB);
        builder.Play(lead, 56, "0:2:C5 2:2:Ab4 4:2:Bb4 6:2:G4 8:8:F4");

        // Glocken aus dem DX7: Signal im Intro, Antworten im Thema B.
        TrackDefinition bells = builder.Melody("Example_Track_Bells", InstrumentKind.FmSynth, "dx7rom.tub-bells", "track-amber", -13.0);
        bells.Pan = 0.3;
        bells.SendLevels = [0.35, 0.15];
        builder.Play(bells, 4, "0:2:F5 2:2:C5 4:2:Ab5 6:2:F5 8:2:Ab5 10:2:F5 12:4:Bb5");
        foreach (int chorusBar in (int[])[16, 32])
        {
            builder.Play(bells, chorusBar, "12:2:C6 14:2:Ab5 28:2:E5 30:2:G5");
        }

        // VCA-Gruppe „Synths“: Fläche, Arpeggio und Stabs mit einem Fader.
        VcaGroupDefinition synths = new() { Name = text("Example_Vca_Synths"), ColorToken = "track-teal" };
        builder.Project.VcaGroups.Add(synths);
        foreach (TrackDefinition member in (TrackDefinition[])[pad, arp, stabs])
        {
            member.VcaGroupIdentifier = synths.Identifier;
        }

        // Bus 1 des Kits (Gated Room) als eigener Kanal im Mixer.
        PadsBusChannels.Set(builder.Project, drums, 0, true, string.Format(CultureInfo.CurrentCulture, text("Pads_BusChannelName"), drums.Name, 1));
        PadsBusChannels.FindChannel(builder.Project, drums, 0)!.VolumeDecibels = drums.VolumeDecibels + 3.0;
        // Gegenstimme (Tape-Lead aus AF Mono) beantwortet die Melodie in der zweiten Strophe.
        TrackDefinition counter = builder.Melody("Example_Track_Counter", InstrumentKind.MonoSynth, "mono.tape-lead", "track-blue", -13.0);
        counter.Pan = -0.3;
        counter.SendLevels = [0.25, 0.35];
        const string answer = "4:0.5:C5 4.5:0.5:Eb5 5:1:F5 6:2:Ab5 12:0.5:G5 12.5:0.5:F5 13:1:Eb5 14:2:C5";
        builder.Play(counter, 24, answer);
        builder.Play(counter, 28, answer);

        // Riser in den letzten vier Takten der Bridge, Gate-Akkorde (Saw) im letzten Refrain.
        TrackDefinition riser = builder.Melody("Example_Track_Riser", InstrumentKind.Supersaw, "saw.fx.riser", "track-grey", -18.0);
        riser.SendLevels = [0.3, 0.3];
        builder.Play(riser, 44, "0:16:F4");
        TrackDefinition gate = builder.ChordTrack("Example_Track_Gate", InstrumentKind.Supersaw, "saw.gate.trance-1", "track-violet", -19.0, 65, ChordPattern.Sustain);
        KeepBars(builder, gate, 48);
        gate.SendLevels = [0.2, 0.2];
        return builder.Finish();
    }

    private static void WriteTvThemeDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const string sixteenths = "xoxoxoxoxoxoxoxo";
        const string backbeat = "....X.......X...";

        // Intro: erst nur Hi-Hats, dann die Kick, am Ende jeder Hälfte eine Simmons-Fahrt.
        builder.Drums(drums, 0, 3, (HatClosed, sixteenths));
        builder.Drums(drums, 3, 4, (HatClosed, "xoxoxoxo........"));
        builder.TomFill(drums, 3, 2.0, TomHigh, 7, 5, 3, 0, -3, -5, -7, -10);
        builder.Drums(drums, 4, 7, (Kick, "X.......X......."), (Snare, backbeat), (HatClosed, sixteenths));
        builder.Drums(drums, 7, 8, (Kick, "X.......X......."), (Snare, "....X..........."), (HatClosed, "xoxoxoxo........"));
        builder.TomFill(drums, 7, 2.0, TomMid, 9, 7, 4, 2, -1, -4, -7, -9);

        // Thema A: treibende Kick, harte Gated Snare, Sechzehntel-Hats, Kuhglocke in der zweiten Hälfte.
        foreach (int start in (int[])[8, 24])
        {
            builder.Drums(drums, start, start + 7, (Kick, "X.....X.X.....x."), (Snare, backbeat), (HatClosed, sixteenths));
            builder.Drums(drums, start + 4, start + 7, (Cowbell, "......x.......x."));
            builder.Drums(drums, start + 7, start + 8, (Kick, "X.....X.X......."), (Snare, "....X..........."), (HatClosed, "xoxoxoxoxoxo...."));
            builder.TomFill(drums, start + 7, 3.0, TomLow, 6, 3, 0, -3);
        }

        // Thema B: Clap zur Snare, offene Hi-Hat, Becken am Anfang, Flams am Ende.
        foreach (int start in (int[])[16, 32, 48])
        {
            builder.Drums(drums, start, start + 1, (Crash, "X..............."));
            builder.Drums(drums, start, start + 7, (Kick, "X.....X.X.....X."), (Snare, backbeat), (Clap, backbeat), (HatClosed, "xoxoxoxoxoxoxo.."), (HatOpen, "..............x."));
            builder.Drums(drums, start + 7, start + 8, (Kick, "X.....X.X......."), (Snare, "....X.......F.F."), (Clap, "....X..........."), (HatClosed, "xoxoxoxoxoxo...."));
        }

        // Solo: halbes Tempo mit Tamburin, am Ende eine lange Tom-Fahrt quer über alle Toms.
        builder.Drums(drums, 40, 47, (Kick, "X.......X..X...."), (Snare, "........X......."), (HatClosed, "x.x.x.x.x.x.x.x."), (Tambourine, "....x.......x..."));
        builder.Drums(drums, 47, 48, (Kick, "X..............."));
        builder.TomFill(drums, 47, 0.0, TomHigh, 12, 10, 8, 6, 4, 2, 0, -2, -4, -6, -8, -10, -12, -14, -16, -18);

        // Schluss: Groove, dann ein letzter Schlag mit Becken.
        builder.Drums(drums, 56, 59, (Kick, "X.....X.X.....x."), (Snare, backbeat), (HatClosed, sixteenths));
        builder.Drums(drums, 59, 60, (Kick, "X..............."), (Snare, "X..............."), (Crash, "X..............."));
    }
}
