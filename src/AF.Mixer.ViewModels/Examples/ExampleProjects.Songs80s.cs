using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// Drei Beispiele im Stil der mittleren 80er Jahre (Etappe 16): Synthpop, New Wave und eine Synth-Ballade. Alles ist
/// ausgeschrieben – Schlagzeug, Bass, Akkorde und Melodien – und zeigt AF Wave, AF Poly und AF Pads zusammen mit
/// Gated Reverb, Parameter-Locks, MIDI-Effekten, VCA-Gruppe, Taktart- und Tempowechsel, Rückung und Faltungshall.
/// Die Stücke sind eigene Kompositionen.
/// </summary>
public static partial class ExampleProjects
{
    // ── Synthpop: „Neonherz“ ────────────────────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateSynthPop(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 118, keyRoot: 2, isMinor: true);
        builder.Section("intro", "Dm Bb F C");
        builder.Section("verse", "Dm Bb F C Dm Bb F C");
        builder.Section("prechorus", "Gm Bb C C");
        builder.Section("chorus", "F C Dm Bb F C Bb C");
        builder.Section("verse", "Dm Bb F C Dm Bb F C");
        builder.Section("prechorus", "Gm Bb C C");
        builder.Section("chorus", "F C Dm Bb F C Bb C");
        builder.Section("bridge", "Gm Dm Gm A");
        builder.Section("chorus", "F C Dm Bb F C Bb C");
        builder.Section("outro", "Dm Bb F Dm");

        // Drumcomputer aus AF Pads: eigenes Kit mit Gated Reverb auf Bus 1 (eigener Kanal im Mixer, siehe unten).
        TrackDefinition drums = builder.Melody("Example_Track_DrumMachine", InstrumentKind.Pads, "pads.pop-synth", "track-red", -8.0);
        drums.InstrumentData = PadsSerializer.Encode(EightiesKit("Neon 80s", gateHoldMilliseconds: 60, snareSend: 0.8));
        WriteSynthPopDrums(builder, drums);

        // Juno-Bass in pumpenden Achteln mit Oktavsprüngen.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Poly, "poly.ju60-bass", "track-violet", -2.0);
        builder.Riff(bass, 2, 4, "R.......R.......", 28);
        builder.Riff(bass, 4, 12, "R.R.O.R.R.R.O.R.", 28);
        builder.Riff(bass, 12, 16, "R.R.R.R.R.R.R.R.", 28);
        builder.Riff(bass, 16, 24, "R.O.R.O.R.O.R.O.", 28);
        builder.Riff(bass, 24, 32, "R.R.O.R.R.R.O.R.", 28);
        builder.Riff(bass, 32, 36, "R.R.R.R.R.R.R.R.", 28);
        builder.Riff(bass, 36, 44, "R.O.R.O.R.O.R.O.", 28);
        builder.Riff(bass, 44, 48, "R-------F-------", 28);
        builder.Riff(bass, 48, 59, "R.O.R.O.R.O.R.O.", 28);
        builder.Riff(bass, 59, 60, "R---------------", 28);

        // Juno-Fläche mit Chorus, durch einen Phaser.
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Poly, "poly.ju60-eighties-pad", "track-teal", -9.0, 62, ChordPattern.Sustain);
        pad.Effects = [Effect("phaser", ("rate", 0.25), ("depth", 60), ("center", 900), ("feedback", 35), ("mix", 40))];
        pad.SendLevels = [0.25, 0.0];

        // Arpeggio aus AF Wave: gehaltene Akkorde, der Arpeggiator spielt Sechzehntel über zwei Oktaven.
        TrackDefinition arp = builder.ChordTrack("Example_Track_Arp", InstrumentKind.Wavetable, "wave.wave-pluck", "track-blue", -12.0, 64, ChordPattern.Sustain);
        arp.Arpeggiator = new ArpeggiatorDefinition { IsEnabled = true, Mode = 0, RateIndex = 2, Octaves = 2, Gate = 0.5 };
        arp.Pan = -0.2;
        arp.SendLevels = [0.15, 0.25];

        // Brass-Stabs: gespielt werden nur Grundtöne, der MIDI-Effekt „Akkord: Dreiklang der Tonart“ baut die Akkorde.
        TrackDefinition stabs = builder.Melody("Example_Track_Stabs", InstrumentKind.Poly, "poly.obx-jump-brass", "track-orange", -8.0);
        stabs.MidiEffects = new MidiEffectsDefinition { IsEnabled = true, ChordMode = 6 };
        stabs.Pan = 0.15;
        stabs.SendLevels = [0.2, 0.0];
        foreach (int chorusBar in (int[])[16, 36, 48])
        {
            builder.Riff(stabs, chorusBar, chorusBar + 8, "R-....R-....R---", 53, 0.9);
        }

        // Melodie (AF Wave, gläserner Lead).
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Wavetable, "wave.glass-lead", "track-green", -9.0);
        lead.SendLevels = [0.2, 0.2];
        const string verse = "0:1:A4 1:0.5:F4 1.5:0.5:A4 2:1.5:D5 3.5:0.5:C5 4:1:D5 5:1:Bb4 6:1.5:F4 7.5:0.5:G4 8:1.5:A4 9.5:0.5:C5 10:1:A4 11:1:F4 12:2:G4 14:1.5:E4"
            + " 16:1:A4 17:0.5:F4 17.5:0.5:A4 18:1.5:D5 19.5:0.5:E5 20:1:F5 21:1:D5 22:1.5:Bb4 23.5:0.5:A4 24:1:A4 25:1:C5 26:1:F5 27:1:E5 28:3:C5";
        const string preChorus = "0:1.5:D5 1.5:0.5:Bb4 2:2:G4 4:1.5:D5 5.5:0.5:F5 6:2:D5 8:1:E5 9:1:G5 10:1:E5 11:1:C5 12:4:E5";
        const string chorus = "0:1.5:A5 1.5:0.5:G5 2:1:F5 3:1:C5 4:1.5:E5 5.5:0.5:D5 6:1:C5 7:1:G4 8:1.5:F5 9.5:0.5:E5 10:1:D5 11:1:A4 12:1.5:D5 13.5:0.5:C5 14:1:Bb4 15:1:D5"
            + " 16:1.5:A5 17.5:0.5:G5 18:1:F5 19:1:C5 20:1.5:E5 21.5:0.5:D5 22:1:C5 23:1:E5 24:1.5:F5 25.5:0.5:G5 26:1:F5 27:1:D5 28:2:E5 30:1:D5 31:1:C5";
        builder.Play(lead, 4, verse);
        builder.Play(lead, 12, preChorus);
        builder.Play(lead, 16, chorus);
        builder.Play(lead, 24, verse);
        builder.Play(lead, 32, preChorus);
        builder.Play(lead, 36, chorus);
        builder.Play(lead, 44, "0:4:Bb4 4:4:A4 8:4:D5 12:4:C#5");
        builder.Play(lead, 48, chorus);
        builder.Play(lead, 56, "0:1.5:A5 1.5:0.5:G5 2:1:F5 3:1:D5 4:4:D5 8:4:C5 12:4:D5");

        // Röhrenglocken des DX7 (ROM-Klang) als Akzente.
        TrackDefinition bells = builder.Melody("Example_Track_Bells", InstrumentKind.FmSynth, "dx7rom.tub-bells", "track-amber", -12.0);
        bells.Pan = 0.3;
        bells.SendLevels = [0.35, 0.15];
        builder.Play(bells, 0, "0:4:A5 4:4:F5 8:4:C6 12:4:E5");
        builder.Play(bells, 44, "0:4:D6 4:4:A5 8:4:Bb5 12:4:C#6");
        builder.Play(bells, 48, "0:2:A5 8:2:F5 16:2:A5 24:2:F5");

        // VCA-Gruppe „Synths“: Fläche, Arpeggio und Stabs mit einem Fader.
        VcaGroupDefinition synths = new() { Name = text("Example_Vca_Synths"), ColorToken = "track-teal" };
        builder.Project.VcaGroups.Add(synths);
        foreach (TrackDefinition member in (TrackDefinition[])[pad, arp, stabs])
        {
            member.VcaGroupIdentifier = synths.Identifier;
        }

        // Bus 1 des Kits (Gated Room) als eigener Kanal im Mixer, direkt hinter dem Drumcomputer.
        PadsBusChannels.Set(builder.Project, drums, 0, true, string.Format(CultureInfo.CurrentCulture, text("Pads_BusChannelName"), drums.Name, 1));
        PadsBusChannels.FindChannel(builder.Project, drums, 0)!.VolumeDecibels = drums.VolumeDecibels + 3.0;
        // Zweite Strophe: Chorus-E-Piano (AF Keys) auf dem „und“ – die Strophe klingt anders als die erste.
        TrackDefinition keys = builder.ChordTrack("Example_Track_Keys", InstrumentKind.Keys, "keys.chorus-tine", "track-blue", -14.0, 62, ChordPattern.Offbeat);
        KeepBars(builder, keys, 24);
        keys.Pan = 0.3;
        keys.SendLevels = [0.25, 0.15];

        // Celesta-Arpeggio (Juno) in zweitem und letztem Refrain.
        TrackDefinition celesta = builder.Melody("Example_Track_Celesta", InstrumentKind.Poly, "poly.juno60-celesta", "track-amber", -15.0);
        celesta.Pan = -0.35;
        celesta.SendLevels = [0.3, 0.3];
        builder.Arpeggio(celesta, 36, 44, "0.1.2.3.2.1.2.1.", 76, 0.6);
        builder.Arpeggio(celesta, 48, 56, "0.1.2.3.2.1.2.1.", 76, 0.66);

        // Riser über die Bridge, dann ein Schimmer eine Oktave höher im letzten Refrain und im Schluss.
        TrackDefinition riser = builder.Melody("Example_Track_Riser", InstrumentKind.Supersaw, "saw.fx.riser", "track-grey", -18.0);
        riser.SendLevels = [0.3, 0.3];
        builder.Play(riser, 44, "0:16:D4");
        TrackDefinition shimmer = builder.ChordTrack("Example_Track_Shimmer", InstrumentKind.Supersaw, "saw.pad.shimmer", "track-teal", -19.0, 74, ChordPattern.Sustain);
        KeepBars(builder, shimmer, 48, 56);
        shimmer.SendLevels = [0.4, 0.0];
        return builder.Finish();
    }

    private static void WriteSynthPopDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const string eighths = "x.x.x.x.x.x.x.x.";
        const string backbeat = "....X.......X...";

        // Intro: erst Hi-Hats, dann die Kick, am Ende eine Tom-Fahrt mit Tonhöhen-Locks.
        builder.Drums(drums, 0, 2, (HatClosed, "o.o.o.o.o.o.o.o."));
        builder.Drums(drums, 2, 4, (Kick, "X.......X......."), (HatClosed, eighths));
        builder.TomFill(drums, 3, 2.0, TomMid, 7, 5, 3, 1, -1, -3, -5, -7);

        // Strophen.
        foreach (int start in (int[])[4, 24])
        {
            builder.Drums(drums, start, start + 8, (Kick, "X.....x.X......."), (Snare, backbeat), (HatClosed, eighths));
            builder.Drums(drums, start + 4, start + 8, (Cowbell, "..x.......x....."));
        }

        // Vor dem Refrain: Kick auf allen Vierteln, Clap dazu, Sechzehntel-Hats, Tom-Fahrt im letzten Takt.
        foreach (int start in (int[])[12, 32])
        {
            builder.Drums(drums, start, start + 3, (Kick, "X...X...X...X..."), (Snare, backbeat), (Clap, backbeat), (HatClosed, "xoxoxoxoxoxoxoxo"));
            builder.Drums(drums, start + 3, start + 4, (Kick, "X...X..........."), (Snare, "....X..........."), (HatClosed, "xoxoxoxo........"));
            builder.TomFill(drums, start + 3, 2.0, TomHigh, 9, 7, 5, 3, 0, -3, -6, -9);
        }

        // Refrains: Snare mit Clap, offene Hi-Hat, Tamburin, Becken am Anfang, Flam am Ende.
        foreach (int start in (int[])[16, 36, 48])
        {
            builder.Drums(drums, start, start + 7, (Kick, "X.....x.X.....x."), (Snare, backbeat), (Clap, backbeat), (HatClosed, "x.x.x.x.x.x.x..."), (HatOpen, "..............x."), (Tambourine, backbeat));
            builder.Drums(drums, start + 7, start + 8, (Kick, "X.....x.X......."), (Snare, "....X.......F.F."), (Clap, "....X..........."), (HatClosed, "x.x.x.x.x.x....."));
            builder.Drums(drums, start, start + 1, (Crash, "X..............."));
        }

        // Bridge: halbes Tempo, am Ende eine lange Tom-Fahrt.
        builder.Drums(drums, 44, 47, (Kick, "X.......X......."), (Snare, "........X......."), (HatClosed, "o.o.o.o.o.o.o.o."));
        builder.Drums(drums, 47, 48, (Kick, "X..............."));
        builder.TomFill(drums, 47, 0.0, TomMid, 12, 10, 8, 6, 5, 3, 1, 0, -1, -3, -5, -6, -8, -10, -12, -12);

        // Schluss.
        builder.Drums(drums, 56, 59, (Kick, "X.......X......."), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 59, 60, (Kick, "X..............."), (Crash, "X..............."));
    }

    // ── New Wave: „Kalte Fenster“ ───────────────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateNewWave(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 136, keyRoot: 4, isMinor: true);
        builder.Section("intro", "Em Em C C Em Em C D");
        builder.Section("verse", "Em D C D Em D C D");
        builder.Section("prechorus", "Am C Em D D:2");
        builder.Section("chorus", "G D Em C G D C D");
        builder.Section("verse", "Em D C D Em D C D");
        builder.Section("prechorus", "Am C Em D D:2");
        builder.Section("chorus", "G D Em C G D C D");
        builder.Section("breakdown", "Em C Em C");
        builder.Section("chorus", "G D Em C G D C D");
        builder.Section("outro", "Em C Em Em");

        // Schlagzeug: Werks-Kit „Rock-Raum“ von AF Pads; Flams und Drags sind Parameter-Locks einzelner Schläge.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.acoustic-rock-room", "track-red", -9.0);
        WriteNewWaveDrums(builder, drums);

        // Treibender Achtel-Bass.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Poly, "poly.p5-pluck-bass", "track-violet", -2.0);
        builder.Riff(bass, 0, 50, "R.R.R.R.R.R.R.R.", 28);
        builder.Riff(bass, 54, 65, "R.R.R.R.R.R.R.R.", 28);
        builder.Riff(bass, 65, 66, "R---------------", 28);

        // Melodiebass hoch auf dem Hals (Strophen und Breakdown).
        TrackDefinition highBass = builder.Melody("Example_Track_HighBass", InstrumentKind.Wavetable, "wave.pluck-bass", "track-blue", -7.0);
        highBass.Pan = 0.1;
        highBass.SendLevels = [0.1, 0.0];
        const string verseLine = "0:1:B3 1:0.5:G3 1.5:0.5:E3 2:1:B3 3:1:D4 4:1:A3 5:0.5:F#3 5.5:0.5:D3 6:2:A3 8:1:G3 9:0.5:E3 9.5:0.5:C3 10:1:G3 11:1:B3 12:1.5:A3 13.5:0.5:F#3 14:2:D4";
        const string verseAnswer = "0:1:E4 1:0.5:D4 1.5:0.5:B3 2:1:G3 3:1:B3 4:1:F#4 5:0.5:E4 5.5:0.5:D4 6:2:A3 8:1:E4 9:0.5:C4 9.5:0.5:G3 10:1:E4 11:1:G4 12:2:F#4 14:2:A3";
        foreach (int verseBar in (int[])[8, 29])
        {
            builder.Play(highBass, verseBar, verseLine);
            builder.Play(highBass, verseBar + 4, verseAnswer);
        }

        builder.Play(highBass, 50, "0:1:E4 1:1:D4 2:1:B3 3:1:G3 4:2:C4 6:1:B3 7:1:G3 8:1:E4 9:1:F#4 10:1:G4 11:1:B4 12:4:A4");

        // Zupf-Arpeggien aus AF Wave mit Chorus und punktiertem Echo – der Platz der Gitarre.
        TrackDefinition pluck = builder.ChordTrack("Example_Track_Pluck", InstrumentKind.Wavetable, "wave.harp", "track-teal", -8.0, 64, ChordPattern.Sustain);
        pluck.Arpeggiator = new ArpeggiatorDefinition { IsEnabled = true, Mode = 2, RateIndex = 5, Octaves = 2, Gate = 0.6 };
        pluck.Effects = [Effect("chorus", ("rate", 0.8), ("depth", 3), ("delay", 12), ("mix", 50)), Effect("delay", ("sync", 6), ("feedback", 30), ("mix", 22))];
        pluck.Pan = -0.25;
        pluck.SendLevels = [0.15, 0.0];

        // OB-X-Streicher durch einen langsamen Phaser (Vor-Refrain, Refrain, Breakdown).
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Poly, "poly.obx-warm-strings", "track-amber", -11.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "prechorus", "chorus", "breakdown");
        strings.Effects = [Effect("phaser", ("rate", 0.3), ("depth", 70), ("feedback", 40), ("mix", 50))];
        strings.SendLevels = [0.25, 0.0];

        // Sync-Lead: Riff im Intro und im Schluss, Linie vor dem Refrain, Hook im Refrain.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Poly, "poly.obx-sync-lead", "track-green", -10.0);
        lead.SendLevels = [0.15, 0.2];
        const string riff = "0:0.5:E5 0.5:0.5:B4 1:0.5:G4 1.5:0.5:B4 2:0.5:E5 2.5:0.5:F#5 3:1:G5 4:0.5:F#5 4.5:0.5:E5 5:0.5:D5 5.5:0.5:B4 6:2:E5";
        const string riffTurn = "0:0.5:E5 0.5:0.5:C5 1:0.5:G4 1.5:0.5:C5 2:2:E5 4:0.5:F#5 4.5:0.5:D5 5:0.5:A4 5.5:0.5:D5 6:2:F#5";
        const string preChorus = "0:2:C5 2:2:E5 4:2:G5 6:2:E5 8:2:B4 10:2:G5 12:4:F#5 16:1:F#5 17:1:A5";
        const string hook = "0:1.5:B5 1.5:0.5:A5 2:1:G5 3:1:D5 4:1.5:F#5 5.5:0.5:E5 6:1:D5 7:1:A4 8:1.5:G5 9.5:0.5:F#5 10:1:E5 11:1:B4 12:2:C5 14:1:E5 15:1:G5"
            + " 16:1.5:B5 17.5:0.5:A5 18:1:G5 19:1:D5 20:1.5:F#5 21.5:0.5:E5 22:1:D5 23:1:A5 24:1.5:G5 25.5:0.5:E5 26:1:C5 27:1:E5 28:2:F#5 30:2:A5";
        builder.Play(lead, 4, riff);
        builder.Play(lead, 6, riffTurn);
        foreach (int preBar in (int[])[16, 37])
        {
            builder.Play(lead, preBar, preChorus);
        }

        foreach (int chorusBar in (int[])[21, 42, 54])
        {
            builder.Play(lead, chorusBar, hook);
        }

        builder.Play(lead, 62, riff);
        builder.Play(lead, 64, "0:8:E5");
        // Combo-Orgel (Farfisa) in Achteln in den Refrains – der klassische New-Wave-Klang.
        TrackDefinition organ = builder.ChordTrack("Example_Track_Organ", InstrumentKind.Organ, "organ.combo-farfisa-sixties", "track-amber", -15.0, 67, ChordPattern.Pulse8);
        KeepSections(builder.Project, organ, "chorus");
        organ.Pan = 0.35;
        organ.SendLevels = [0.15, 0.0];

        // Gezupfte Gitarre (Juno) als Gegenbewegung in den Strophen.
        TrackDefinition guitar = builder.Melody("Example_Track_Guitar", InstrumentKind.Poly, "poly.juno60-guitar", "track-blue", -14.0);
        guitar.Pan = -0.35;
        guitar.SendLevels = [0.2, 0.25];
        foreach (int verseSection in (int[])[1, 4])
        {
            int start = builder.SectionBar(verseSection);
            builder.Arpeggio(guitar, start, start + 8, "0.1.2.1.0.1.2.3.", 62, 0.66);
        }

        // Breakdown: spektraler Schimmer aus AF Wave statt Gitarren.
        TrackDefinition shimmer = builder.ChordTrack("Example_Track_Shimmer", InstrumentKind.Wavetable, "wave.spectral-shimmer", "track-teal", -16.0, 69, ChordPattern.Sustain);
        KeepSections(builder.Project, shimmer, "breakdown", "outro");
        shimmer.SendLevels = [0.4, 0.2];
        return builder.Finish();
    }

    private static void WriteNewWaveDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const string eighths = "x.x.x.x.x.x.x.x.";
        const string backbeat = "....X.......X...";
        builder.Drums(drums, 0, 1, (Crash, "X..............."));
        builder.Drums(drums, 0, 4, (Kick, "X.......X......."), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 4, 7, (Kick, "X.....X.X......."), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 7, 8, (Kick, "X.....X.X......."), (Snare, "....X.......D.xx"), (HatClosed, "x.x.x.x.x.x....."));

        foreach (int verseBar in (int[])[8, 29])
        {
            builder.Drums(drums, verseBar, verseBar + 8, (Kick, "X.....x.X.....x."), (Snare, backbeat), (HatClosed, eighths));
        }

        // Vor dem Refrain: Viertel-Kick, dann der 2/4-Takt mit Flams.
        foreach (int preBar in (int[])[16, 37])
        {
            builder.Drums(drums, preBar, preBar + 4, (Kick, "X...X...X...X..."), (Snare, backbeat), (HatClosed, "x.o.x.o.x.o.x.o."));
            builder.Drums(drums, preBar + 4, preBar + 5, (Kick, "X..............."), (Snare, "F.F.XxXx........"));
        }

        foreach (int chorusBar in (int[])[21, 42, 54])
        {
            builder.Drums(drums, chorusBar, chorusBar + 1, (Crash, "X..............."));
            builder.Drums(drums, chorusBar, chorusBar + 7, (Kick, "X.....x.X.....x."), (Snare, backbeat), (HatClosed, "x.x.x.x.x.x.x..."), (HatOpen, "..............x."), (Tambourine, backbeat));
            builder.Drums(drums, chorusBar + 7, chorusBar + 8, (Kick, "X.....x.X......."), (Snare, "....X.......F.F."), (HatClosed, "x.x.x.x.x.x....."));
        }

        // Breakdown: halbes Tempo, Tom-Fahrt mit Tonhöhen-Locks am Ende.
        builder.Drums(drums, 50, 53, (Kick, "X.......X......."), (Snare, "........X......."), (HatClosed, "o...o...o...o..."));
        builder.Drums(drums, 53, 54, (Kick, "X..............."));
        builder.TomFill(drums, 53, 2.0, TomHigh, 7, 5, 2, 0, -2, -4, -7, -9);

        builder.Drums(drums, 62, 65, (Kick, "X.....x.X.....x."), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 65, 66, (Kick, "X..............."), (Crash, "X..............."));
    }

    // ── Synth-Ballade: „Spiegelsaal“ ────────────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateBallad(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 92, keyRoot: 3, isMinor: false);
        builder.Section("intro", "Eb Cm Ab Bb");
        builder.Section("verse", "Eb Bb Cm Ab Eb Bb Ab Bb");
        builder.Section("chorus", "Ab Bb Gm Cm Ab Bb Eb Eb");
        builder.Section("verse", "Eb Bb Cm Ab Eb Bb Ab Bb");
        builder.Section("chorus", "Ab Bb Gm Cm Ab Bb Eb Eb");
        builder.Section("bridge", "Fm Gm Ab B");
        builder.Section("chorus", "A B G#m C#m A B E E");
        builder.Section("outro", "A B E E");

        // Das E-Piano des DX7 (ROM-Klang „E.PIANO 1“) mit Chorus.
        TrackDefinition piano = builder.ChordTrack("Example_Track_Keys", InstrumentKind.FmSynth, "dx7rom.e-piano-1", "track-blue", -5.0, 64, ChordPattern.Ballad);
        piano.Effects = [Effect("chorus", ("rate", 0.6), ("depth", 3), ("delay", 12), ("mix", 35))];
        piano.SendLevels = [0.25, 0.0];

        // Jupiter-Streicher ab dem ersten Refrain, PPG-Chor in den Refrains.
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Poly, "poly.jp8-silk-strings", "track-amber", -12.0, 60, ChordPattern.Sustain);
        foreach (MidiClipDefinition clip in strings.Clips.Where(clip => clip.StartBeat < builder.SectionStart(2)).ToList())
        {
            strings.Clips.Remove(clip);
        }

        strings.SendLevels = [0.3, 0.0];
        TrackDefinition choir = builder.ChordTrack("Example_Track_Choir", InstrumentKind.Wavetable, "wave.ppg-choir", "track-violet", -14.0, 67, ChordPattern.Sustain);
        KeepSections(builder.Project, choir, "chorus");
        choir.SendLevels = [0.35, 0.0];

        // DX7-Bass.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.FmSynth, "dx7rom.bass-1", "track-green", -3.0);
        builder.Riff(bass, 2, 4, "R-------R-------", 28);
        builder.Riff(bass, 4, 12, "R-------R---F---", 28);
        builder.Riff(bass, 12, 20, "R-----R-R---F---", 28);
        builder.Riff(bass, 20, 28, "R-------R---F---", 28);
        builder.Riff(bass, 28, 36, "R-----R-R---F---", 28);
        builder.Riff(bass, 36, 40, "R-------R-------", 28);
        builder.Riff(bass, 40, 48, "R-----R-R---F---", 28);
        builder.Riff(bass, 48, 52, "R---------------", 28);

        // Drumcomputer mit langem Gated Reverb.
        TrackDefinition drums = builder.Melody("Example_Track_DrumMachine", InstrumentKind.Pads, "pads.pop-synth", "track-red", -8.0);
        drums.InstrumentData = PadsSerializer.Encode(EightiesKit("Mirror 80s", gateHoldMilliseconds: 220, snareSend: 0.8));
        WriteBalladDrums(builder, drums);

        // Melodie (AF Poly); der letzte Refrain steht einen Halbton höher (Rückung nach E-Dur).
        TrackDefinition lead = builder.Melody("Example_Track_Melody", InstrumentKind.Poly, "poly.p5-poly-lead", "track-orange", -7.0);
        lead.SendLevels = [0.3, 0.2];
        const string verse = "0:1:G4 1:1:Bb4 2:1.5:Eb5 3.5:0.5:D5 4:1:D5 5:1:Bb4 6:2:F4 8:1:G4 9:1:C5 10:1.5:Eb5 11.5:0.5:D5 12:3:C5"
            + " 16:1:G4 17:1:Bb4 18:1.5:Eb5 19.5:0.5:F5 20:1:F5 21:1:D5 22:2:Bb4 24:1:C5 25:1:Eb5 26:1:Ab5 27:1:G5 28:3:F5";
        const string chorus = "0:1.5:Eb5 1.5:0.5:F5 2:2:Ab5 4:1.5:G5 5.5:0.5:F5 6:2:D5 8:1.5:Bb4 9.5:0.5:D5 10:2:G5 12:1.5:G5 13.5:0.5:F5 14:2:Eb5"
            + " 16:1.5:Eb5 17.5:0.5:F5 18:2:Ab5 20:1:Bb5 21:1:Ab5 22:1:G5 23:1:F5 24:2:G5 26:2:Eb5 28:4:Eb5";
        builder.Play(lead, 4, verse);
        builder.Play(lead, 12, chorus);
        builder.Play(lead, 20, verse);
        builder.Play(lead, 28, chorus);
        builder.Play(lead, 36, "0:2:C5 2:2:Ab4 4:2:D5 6:2:Bb4 8:2:Eb5 10:2:C5 12:2:D#5 14:2:F#5");
        builder.Play(lead, 40, chorus, transpose: 1);
        builder.Play(lead, 48, "0:2:C#5 2:2:E5 4:2:D#5 6:2:F#5 8:8:E5");

        // Glocken aus AF Wave im Intro und am Schluss.
        TrackDefinition bells = builder.Melody("Example_Track_Bells", InstrumentKind.Wavetable, "wave.fm-bell", "track-teal", -10.0);
        bells.Pan = -0.2;
        bells.SendLevels = [0.4, 0.2];
        builder.Play(bells, 0, "0:1:Bb5 1:1:G5 2:2:Eb5 4:1:G5 5:1:Eb5 6:2:C5 8:1:C6 9:1:Ab5 10:2:Eb5 12:2:D5 14:2:F5");
        builder.Play(bells, 48, "0:2:E6 2:2:C#6 4:2:F#6 6:2:D#6 8:8:B5");

        // Faltungshall (Konzertsaal) statt des algorithmischen Halls.
        builder.Project.ReturnBuses[0].Effects = [Effect(ConvolutionReverbEffect.Kind, ("type", 1), ("decay", 2.6), ("damping", 40), ("preDelay", 25), ("mix", 100))];

        // Ritardando auf der Tempospur: im Schluss von 92 auf 70 BPM.
        double outro = builder.SectionStart(7);
        builder.Project.TempoChanges.Add(new TempoChangeDefinition { Beat = outro, BeatsPerMinute = 92.0 });
        builder.Project.TempoChanges.Add(new TempoChangeDefinition { Beat = outro + 14.0, BeatsPerMinute = 70.0, IsRamp = true });
        // Flügel (AF Keys) mit gebrochenen Akkorden in der zweiten Strophe und im letzten Refrain nach der Rückung.
        TrackDefinition grand = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "keys.ballad-grand", "track-blue", -13.0);
        grand.Pan = -0.2;
        grand.SendLevels = [0.35, 0.0];
        builder.Arpeggio(grand, 20, 28, "0...1...2...3.2.", 60, 0.6);
        builder.Arpeggio(grand, 40, 52, "0.1.2.3.4.3.2.1.", 60, 0.62);

        // Gospel-Orgel trägt Bridge und letzten Refrain.
        TrackDefinition organ = builder.ChordTrack("Example_Track_Organ", InstrumentKind.Organ, "organ.gospel-soul-ballad", "track-amber", -17.0, 57, ChordPattern.Sustain);
        KeepBars(builder, organ, 36, 40);
        organ.Pan = 0.25;
        organ.SendLevels = [0.3, 0.0];
        return builder.Finish();
    }

    private static void WriteBalladDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const string backbeat = "....X.......X...";
        builder.TomFill(drums, 3, 2.0, TomMid, 9, 6, 3, 0, -3, -6, -9, -12);

        // Erste Strophe nur mit Rimshot, die zweite mit der großen Snare.
        builder.Drums(drums, 4, 12, (Kick, "X.......X.x....."), (Rim, backbeat), (HatClosed, "o.o.o.o.o.o.o.o."));
        builder.Drums(drums, 20, 28, (Kick, "X.......X.x....."), (Snare, backbeat), (HatClosed, "o.o.o.o.o.o.o.o."));
        foreach (int chorusBar in (int[])[12, 28, 40])
        {
            builder.Drums(drums, chorusBar, chorusBar + 1, (Crash, "X..............."));
            builder.Drums(drums, chorusBar, chorusBar + 7, (Kick, "X.......X.x....."), (Snare, backbeat), (HatClosed, "x.x.x.x.x.x.x.x."), (Shaker, "..x...x...x...x."));
            builder.Drums(drums, chorusBar + 7, chorusBar + 8, (Kick, "X.......X......."), (Snare, "....X..........."), (HatClosed, "x.x.x.x.x.x....."));
            builder.TomFill(drums, chorusBar + 7, 3.0, TomLow, 6, 3, 0, -3);
        }

        // Bridge: nur Kick und Snare, dann eine lange Tom-Fahrt vor der Rückung.
        builder.Drums(drums, 36, 39, (Kick, "X..............."), (Snare, "........X......."));
        builder.TomFill(drums, 39, 0.0, TomMid, 12, 11, 9, 7, 6, 4, 2, 0, -1, -3, -5, -6, -8, -10, -12, -12);
        builder.Drums(drums, 48, 49, (Crash, "X..............."), (Kick, "X..............."));
        builder.Drums(drums, 49, 51, (Kick, "X.......X......."), (Snare, "........X......."));
        builder.Drums(drums, 51, 52, (Kick, "X..............."), (Crash, "X..............."));
    }

    // Behält nur die Clips (je Abschnitt einer), die an den genannten Takten beginnen.
    private static void KeepBars(ExampleBuilder builder, TrackDefinition track, params int[] sectionStartBars)
    {
        double[] starts = [.. sectionStartBars.Select(builder.BarStart)];
        track.Clips.RemoveAll(clip => !starts.Any(start => Math.Abs(start - clip.StartBeat) < 1e-6));
    }

    // Entfernt die Clips einer Spur außerhalb der genannten Abschnittsarten.
    private static void KeepSections(ProjectDocument project, TrackDefinition track, params string[] kinds)
    {
        foreach (MidiClipDefinition clip in track.Clips.ToList())
        {
            SongSection? section = project.Sections.FirstOrDefault(candidate => Math.Abs(candidate.StartBeat - clip.StartBeat) < 1e-6);
            if (section is null || !kinds.Contains(section.KindKey))
            {
                track.Clips.Remove(clip);
            }
        }
    }
}
