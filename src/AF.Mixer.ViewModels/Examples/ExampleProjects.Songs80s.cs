using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// Drei Songs im Stil der mittleren 80er Jahre: Synthpop, New Wave und eine Ballade. Gebaut wie Lieder der Zeit, nicht
/// wie Spielemusik: wenige Spuren, ein Riff, das man wiedererkennt (Bläser-Synth, Gitarre, E-Piano), eine Melodie wie
/// eine Gesangsstimme mit Motiven, Pausen und langen Schlusstönen, und Abschnitte, in denen Instrumente bewusst
/// aussetzen. Dazu Gated Reverb, Parameter-Locks, Akkord-MIDI-Effekt, VCA-Gruppe, 2/4-Takte, Rückung, Ritardando und
/// Faltungshall. Die Stücke sind eigene Kompositionen.
/// </summary>
public static partial class ExampleProjects
{
    // ── Synthpop: „Neonherz“ (d-Moll, 118 BPM) ─────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateSynthPop(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 118, keyRoot: 2, isMinor: true);
        builder.Section("intro", "Dm Bb F C Dm Bb F C");
        builder.Section("verse", "Dm Bb F C Dm Bb F C");
        builder.Section("prechorus", "Gm Bb C C");
        builder.Section("chorus", "F C Dm Bb F C Bb C");
        builder.Section("breakdown", "Dm Bb F C");
        builder.Section("verse", "Dm Bb F C Dm Bb F C");
        builder.Section("prechorus", "Gm Bb C C");
        builder.Section("chorus", "F C Dm Bb F C Bb C");
        builder.Section("bridge", "Gm Dm Gm A");
        builder.Section("chorus", "F C Dm Bb F C Bb C");
        builder.Section("outro", "Dm Bb F C");
        int[] verses = [8, 32];
        int[] choruses = [20, 44, 56];

        // Drumcomputer: eigenes Kit mit Gated Reverb auf Bus 1 (eigener Kanal im Mixer, siehe unten).
        TrackDefinition drums = builder.Melody("Example_Track_DrumMachine", InstrumentKind.Pads, "pads.pop-synth", "track-red", -8.0);
        drums.InstrumentData = PadsSerializer.Encode(EightiesKit("Neon 80s", gateHoldMilliseconds: 60, snareSend: 0.8));
        WriteSynthPopDrums(builder, drums);

        // Bass: gerade Achtel wie ein Sequenzer, im Refrain mit Oktaven. Setzt in den ersten vier Takten aus.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Poly, "poly.ju60-bass", "track-violet", -3.0);
        builder.Riff(bass, 4, 20, "R.R.R.R.R.R.R.R.", 26);
        builder.Riff(bass, 20, 32, "R.R.O.R.R.R.O.R.", 26);
        builder.Riff(bass, 32, 44, "R.R.R.R.R.R.R.R.", 26);
        builder.Riff(bass, 44, 52, "R.R.O.R.R.R.O.R.", 26);
        builder.Riff(bass, 52, 56, "R-------R-------", 26, 0.76);
        builder.Riff(bass, 56, 67, "R.R.O.R.R.R.O.R.", 26);
        builder.Riff(bass, 67, 68, "R---------------", 26);

        // Das Riff: ein Bläser-Synth in Akkorden, synkopiert – zweimal derselbe Rhythmus, die Spitze wandert.
        // Es eröffnet den Song, kommt nach dem ersten Refrain zurück und trägt den letzten Refrain und den Schluss.
        TrackDefinition riff = builder.Melody("Example_Track_Riff", InstrumentKind.Poly, "poly.obx-jump-brass", "track-orange", -17.5);
        ShapePoly(riff, sound =>
        {
            sound.FilterCutoffHz = 1_200.0;
            sound.FilterResonance = 0.12;
            sound.FilterEnvelopeOctaves = 2.3;
            sound.FilterEnvelope.AttackMilliseconds = 18.0;
        });
        riff.SendLevels = [0.15, 0.1];
        const string hook = "0:0.5:A4 0.5:0.25:A4 0.75:1.25:D5 2.5:0.5:C5 3:1:A4 4:0.5:G4 4.5:0.25:G4 4.75:1.25:Bb4 6.5:0.5:A4 7:1:F4"
            + " 8:0.5:A4 8.5:0.25:A4 8.75:1.25:C5 10.5:0.5:Bb4 11:1:A4 12:0.5:G4 12.5:0.25:G4 12.75:1.25:E5 14.5:0.5:D5 15:1:C5";
        foreach (int bar in (int[])[0, 4, 28, 64])
        {
            builder.Play(riff, bar, hook, transpose: -12);
        }

        builder.Harmonize(riff);

        // Juno-Fläche nur in Strophen und Bridge, leise unter der Melodie.
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Poly, "poly.ju60-eighties-pad", "track-teal", -15.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, pad, "verse", "prechorus", "bridge");
        pad.SendLevels = [0.25, 0.0];

        // Refrain: Bläser-Akkorde auf der Eins und dem „und“ der Zwei – gespielt werden nur Grundtöne, der MIDI-Effekt
        // „Akkord: Dreiklang der Tonart“ baut die Akkorde.
        TrackDefinition stabs = builder.Melody("Example_Track_Stabs", InstrumentKind.Poly, "poly.jp8-stab-brass", "track-amber", -13.0);
        stabs.MidiEffects = new MidiEffectsDefinition { IsEnabled = true, ChordMode = 6 };
        stabs.Pan = 0.2;
        stabs.SendLevels = [0.2, 0.0];
        foreach (int chorusBar in choruses)
        {
            builder.Riff(stabs, chorusBar, chorusBar + 8, "R-....R---......", 53, 0.85);
        }

        // Melodie wie eine Gesangsstimme (Vokal-Lead aus AF Wave), etwas zurückgenommen, mit Hall und Echo.
        TrackDefinition melody = builder.Melody("Example_Track_Melody", InstrumentKind.Wavetable, "wave.vowel-lead", "track-green", -13.0);
        melody.SendLevels = [0.3, 0.2];

        // Strophe: Motiv aus drei gleichen Tönen und einem Abgang, zweimal gefragt, zweimal beantwortet.
        const string verse = "0.5:0.5:A4 1:0.5:A4 1.5:0.5:A4 2:1:G4 3:0.5:F4 3.5:2:D4 6:0.5:F4 6.5:1.5:G4"
            + " 8.5:0.5:A4 9:0.5:A4 9.5:0.5:A4 10:1:C5 11:0.5:A4 11.5:2:G4 14:0.5:E4 14.5:1.5:F4"
            + " 16.5:0.5:A4 17:0.5:A4 17.5:0.5:A4 18:1:G4 19:0.5:F4 19.5:2:D4 22:0.5:F4 22.5:1.5:G4"
            + " 24.5:0.5:A4 25:0.5:A4 25.5:0.5:A4 26:1:C5 27:0.5:D5 27.5:1.5:C5 29.5:0.5:A4 30:2:G4";
        const string preChorus = "0:1.5:D5 1.5:0.5:C5 2:2:Bb4 4:1.5:D5 5.5:0.5:C5 6:2:F5 8:1:E5 9:1:D5 10:1:C5 11:1:D5 12:3.5:E5";

        // Refrain: lang–kurz–lang, die Spitze F5; die erste Zeile kommt wieder, die letzte führt zurück zum Anfang.
        const string chorus = "0:1.5:A4 1.5:0.5:C5 2:2:F5 4:0.5:E5 4.5:0.5:D5 5:1:C5 6:2:G4"
            + " 8:1.5:A4 9.5:0.5:C5 10:2:F5 12:0.5:G5 12.5:0.5:F5 13:1:D5 14:2:Bb4"
            + " 16:1.5:A4 17.5:0.5:C5 18:2:F5 20:0.5:E5 20.5:0.5:D5 21:1:C5 22:2:G4"
            + " 24:1:D5 25:1:F5 26:1:G5 27:1:F5 28:2:E5 30:1:D5 31:0.75:C5";
        foreach (int verseBar in verses)
        {
            builder.Play(melody, verseBar, verse);
            builder.Play(melody, verseBar + 8, preChorus);
        }

        foreach (int chorusBar in choruses)
        {
            builder.Play(melody, chorusBar, chorus);
        }

        builder.Play(melody, 52, "0:4:Bb4 4:4:A4 8:4:D5 12:4:C#5");
        ExampleBuilder.LowerHighSections(melody, 72.0);
        ShortenWaveGlide(melody, 12.0);

        // VCA-Gruppe „Synths“: Fläche, Riff und Stabs mit einem Fader.
        VcaGroupDefinition synths = new() { Name = text("Example_Vca_Synths"), ColorToken = "track-teal" };
        builder.Project.VcaGroups.Add(synths);
        foreach (TrackDefinition member in (TrackDefinition[])[pad, riff, stabs])
        {
            member.VcaGroupIdentifier = synths.Identifier;
        }

        // Bus 1 des Kits (Gated Room) als eigener Kanal im Mixer, direkt hinter dem Drumcomputer.
        PadsBusChannels.Set(builder.Project, drums, 0, true, string.Format(CultureInfo.CurrentCulture, text("Pads_BusChannelName"), drums.Name, 1));
        PadsBusChannels.FindChannel(builder.Project, drums, 0)!.VolumeDecibels = drums.VolumeDecibels + 3.0;
        return builder.Finish();
    }

    private static void WriteSynthPopDrums(ExampleBuilder builder, TrackDefinition drums)
    {
        const string eighths = "x.x.x.x.x.x.x.x.";
        const string backbeat = "....X.......X...";
        const string groove = "X.......X.x.....";

        // Intro: vier Takte nur Kick und Hi-Hat unter dem Riff, dann der volle Beat; Tom-Fahrt mit Tonhöhen-Locks.
        builder.Drums(drums, 0, 4, (Kick, "X.......X......."), (HatClosed, eighths));
        builder.Drums(drums, 4, 8, (Kick, groove), (Snare, backbeat), (HatClosed, eighths));
        builder.TomFill(drums, 7, 2.0, TomMid, 7, 5, 3, 1, -1, -3, -5, -7);

        // Strophen schlank, vor dem Refrain Kick auf jedem Viertel und Clap.
        foreach (int verse in (int[])[8, 32])
        {
            builder.Drums(drums, verse, verse + 8, (Kick, groove), (Snare, backbeat), (HatClosed, eighths));
            builder.Drums(drums, verse + 8, verse + 11, (Kick, "X...X...X...X..."), (Snare, backbeat), (Clap, backbeat), (HatClosed, eighths));
            builder.Drums(drums, verse + 11, verse + 12, (Kick, "X...X..........."), (Snare, "....X..........."), (HatClosed, "x.x.x.x........."));
            builder.TomFill(drums, verse + 11, 2.0, TomHigh, 9, 7, 5, 3, 0, -3, -6, -9);
        }

        // Refrains: Snare mit Clap, Tamburin, Becken am Anfang, Flam am Ende.
        foreach (int chorus in (int[])[20, 44, 56])
        {
            builder.Drums(drums, chorus, chorus + 7, (Kick, groove), (Snare, backbeat), (Clap, backbeat), (HatClosed, eighths), (Tambourine, backbeat));
            builder.Drums(drums, chorus + 7, chorus + 8, (Kick, groove), (Snare, "....X.......F.F."), (Clap, "....X..........."), (HatClosed, "x.x.x.x.x.x....."));
            builder.Drums(drums, chorus, chorus + 1, (Crash, "X..............."));
        }

        // Zwischenspiel mit dem Riff, Bridge im halben Tempo mit langer Tom-Fahrt, Schluss.
        builder.Drums(drums, 28, 32, (Kick, groove), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 52, 55, (Kick, "X..............."), (Snare, "........X......."), (HatClosed, "o...o...o...o..."));
        builder.TomFill(drums, 55, 0.0, TomMid, 12, 10, 8, 6, 5, 3, 1, 0, -1, -3, -5, -6, -8, -10, -12, -12);
        builder.Drums(drums, 64, 67, (Kick, groove), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 67, 68, (Kick, "X..............."), (Crash, "X..............."));
    }

    // ── New Wave: „Kalte Fenster“ (e-Moll, 136 BPM) ────────────────────────────────────────────────────────────────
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
        builder.Section("breakdown", "Em Em C C");
        builder.Section("chorus", "G D Em C G D C D");
        builder.Section("outro", "Em Em C C");
        int[] verses = [8, 29];
        int[] choruses = [21, 42, 54];

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.acoustic-rock-room", "track-red", -9.0);
        WriteNewWaveDrums(builder, drums, verses, choruses);

        // Bass: gezupfte Achtel auf dem Grundton, treibend und gleichmäßig.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Poly, "poly.p5-pluck-bass", "track-violet", -3.0);
        builder.Riff(bass, 4, 50, "R.R.R.R.R.R.R.R.", 28);
        builder.Riff(bass, 54, 62, "R.R.R.R.R.R.R.R.", 28);
        builder.Riff(bass, 62, 66, "R-------R-------", 28, 0.76);

        // Das Riff: eine Gitarre mit Chorus, Phaser und Echo um einen liegenden Ton (E5 bzw. C5) – der Klang des Songs.
        TrackDefinition guitar = builder.Melody("Example_Track_Guitar", InstrumentKind.Poly, "poly.juno60-guitar", "track-blue", -9.0);
        guitar.InstrumentMacros["brightness"] = -25;
        guitar.Effects = [Effect("phaser", ("rate", 0.3), ("depth", 50), ("center", 1_200), ("feedback", 30), ("mix", 35)), Effect("delay", ("time", 3), ("feedback", 30), ("mix", 22))];
        guitar.SendLevels = [0.2, 0.0];
        const string riff = "0:0.5:E5 0.5:0.5:B4 1:0.5:G5 1.5:0.5:B4 2:1:F#5 3:0.5:E5 3.5:0.5:B4 4:0.5:D5 4.5:0.5:B4 5:1.5:E5 6.5:1.5:B4"
            + " 8:0.5:E5 8.5:0.5:C5 9:0.5:G5 9.5:0.5:C5 10:1:F#5 11:0.5:E5 11.5:0.5:C5 12:0.5:D5 12.5:0.5:C5 13:1.5:B4 14.5:1.5:G4";
        foreach (int bar in (int[])[0, 4, 50, 62])
        {
            builder.Play(guitar, bar, riff);
        }

        // In den Strophen nur der liegende Ton in Achteln – die Gitarre bleibt hörbar, macht aber Platz.
        foreach (int verseBar in verses)
        {
            builder.Riff(guitar, verseBar, verseBar + 8, "O.O.O.O.O.O.O.O.", 64, 0.6);
        }

        // Streicher-Fläche nur in den Refrains.
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Poly, "poly.obx-warm-strings", "track-amber", -14.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "chorus");
        strings.SendLevels = [0.3, 0.0];

        // Melodie (weicher Lead aus AF Wave): in der Strophe tief und knapp, im Refrain weit und offen.
        TrackDefinition melody = builder.Melody("Example_Track_Lead", InstrumentKind.Wavetable, "wave.soft-lead", "track-green", -12.0);
        melody.SendLevels = [0.3, 0.25];
        const string verse = "0.5:0.5:E4 1:0.5:G4 1.5:1:B4 2.5:1.5:A4 4.5:0.5:F#4 5:0.5:A4 5.5:1:B4 6.5:1.5:G4"
            + " 8.5:0.5:E4 9:0.5:G4 9.5:1:B4 10.5:0.5:C5 11:1:B4 12.5:0.5:A4 13:0.5:G4 13.5:2.5:F#4"
            + " 16.5:0.5:E4 17:0.5:G4 17.5:1:B4 18.5:1.5:A4 20.5:0.5:F#4 21:0.5:A4 21.5:1:B4 22.5:1.5:G4"
            + " 24.5:0.5:E4 25:0.5:G4 25.5:1:B4 26.5:0.5:C5 27:1:B4 28.5:0.5:A4 29:0.5:B4 29.5:2.5:A4";
        const string preChorus = "0:2:C5 2:2:B4 4:2:E5 6:2:D5 8:1:B4 9:1:G4 10:2:A4 12:1.5:A4 13.5:0.5:B4 14:2:D5 16:2:F#5";
        const string chorus = "0:1:D5 1:1:G5 2:2:F#5 4:1:D5 5:1:E5 6:2:D5 8:1:B4 9:1:E5 10:1.5:D5 11.5:0.5:B4 12:4:C5"
            + " 16:1:D5 17:1:G5 18:2:F#5 20:1:A5 21:1:G5 22:2:F#5 24:1:E5 25:1:D5 26:2:E5 28:3.5:F#5";
        foreach (int verseBar in verses)
        {
            builder.Play(melody, verseBar, verse);
            builder.Play(melody, verseBar + 8, preChorus);
        }

        foreach (int chorusBar in choruses)
        {
            builder.Play(melody, chorusBar, chorus);
        }

        builder.Play(melody, 66 - 2, "0:8:E5");
        ExampleBuilder.LowerHighSections(melody);
        ShortenWaveGlide(melody, 12.0);
        return builder.Finish();
    }

    private static void WriteNewWaveDrums(ExampleBuilder builder, TrackDefinition drums, int[] verses, int[] choruses)
    {
        const string eighths = "x.x.x.x.x.x.x.x.";
        const string backbeat = "....X.......X...";
        builder.Drums(drums, 0, 4, (HatClosed, eighths), (Kick, "X..............."));
        builder.Drums(drums, 4, 7, (Kick, "X.....X.X......."), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 7, 8, (Kick, "X.....X.X......."), (Snare, "....X.......D.xx"), (HatClosed, "x.x.x.x.x.x....."));
        foreach (int verseBar in verses)
        {
            builder.Drums(drums, verseBar, verseBar + 8, (Kick, "X.....X.X......."), (Rim, backbeat), (HatClosed, eighths));
            builder.Drums(drums, verseBar + 8, verseBar + 12, (Kick, "X...X...X...X..."), (Snare, backbeat), (HatClosed, eighths));
            builder.Drums(drums, verseBar + 12, verseBar + 13, (Snare, "F.D."));
        }

        foreach (int chorusBar in choruses)
        {
            builder.Drums(drums, chorusBar, chorusBar + 1, (Crash, "X..............."));
            builder.Drums(drums, chorusBar, chorusBar + 8, (Kick, "X.....X.X......."), (Snare, backbeat), (HatOpen, "..x...x...x...x."), (HatClosed, "x...x...x...x..."));
            builder.Drums(drums, chorusBar + 7, chorusBar + 8, (Snare, "............xxxx"));
        }

        // Breakdown: nur Toms und Riff, dann Schluss.
        builder.Drums(drums, 50, 54, (TomLow, "X.....X.X......."), (HatClosed, eighths));
        builder.Drums(drums, 62, 65, (Kick, "X.....X.X......."), (Snare, backbeat), (HatClosed, eighths));
        builder.Drums(drums, 65, 66, (Kick, "X..............."), (Crash, "X..............."));
    }

    // ── Ballade: „Spiegelsaal“ (Es-Dur, 92 BPM) ────────────────────────────────────────────────────────────────────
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

        // E-Piano des DX7: Akkorde auf 1 und 3, im Intro und Schluss mit seiner eigenen Melodie darüber – das Erkennungszeichen.
        TrackDefinition keys = builder.ChordTrack("Example_Track_Keys", InstrumentKind.FmSynth, "dx7rom.e-piano-1", "track-blue", -6.0, 60, ChordPattern.Ballad);
        keys.Effects = [Effect("chorus", ("rate", 0.5), ("depth", 4), ("mix", 30))];
        keys.SendLevels = [0.3, 0.0];
        builder.Play(keys, 0, "0:1.5:G5 1.5:0.5:F5 2:2:Eb5 4:1.5:G5 5.5:0.5:Bb5 6:2:G5 8:1.5:C6 9.5:0.5:Bb5 10:2:Ab5 12:4:F5");
        builder.Play(keys, 48, "0:1.5:G#5 1.5:0.5:F#5 2:2:E5 4:1.5:G#5 5.5:0.5:B5 6:2:G#5 8:8:G#5", transpose: 0);

        // Bundloser Bass, lange Töne; in der ersten Strophe nur auf der Eins.
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.FmSynth, "dx7rom.fretless-1", "track-violet", -4.0);
        builder.Riff(bass, 4, 12, "R---------------", 27, 0.75);
        builder.Riff(bass, 12, 36, "R-------R---F---", 27);
        builder.Riff(bass, 36, 40, "R---------------", 27);
        builder.Riff(bass, 40, 48, "R-------R---F---", 27);
        builder.Riff(bass, 48, 52, "R---------------", 27, 0.72);

        // Juno-Streicher erst ab dem ersten Refrain.
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Poly, "poly.juno60-strings-1", "track-amber", -14.0, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "chorus", "bridge", "outro");
        strings.SendLevels = [0.35, 0.0];

        // Drumcomputer mit langem Gated Reverb, erst ab der ersten Strophe.
        TrackDefinition drums = builder.Melody("Example_Track_DrumMachine", InstrumentKind.Pads, "pads.pop-synth", "track-red", -9.0);
        drums.InstrumentData = PadsSerializer.Encode(EightiesKit("Mirror 80s", gateHoldMilliseconds: 220, snareSend: 0.8));
        WriteBalladDrums(builder, drums);

        // Melodie auf einem zweiten DX7-E-Piano – warm statt scharf, mit viel Hall und etwas Echo. Strophe ruhig und tief,
        // Refrain mit großem Bogen; der letzte Refrain steht einen Halbton höher (Rückung nach E-Dur).
        TrackDefinition melody = builder.Melody("Example_Track_Melody", InstrumentKind.FmSynth, "dx7rom.e-piano-1", "track-green", -7.0);
        melody.Effects = [Effect("delay", ("sync", 6), ("feedback", 25), ("mix", 18))];
        melody.SendLevels = [0.6, 0.0];
        melody.Pan = 0.1;
        const string verse = "0.5:0.5:Bb4 1:1:G4 2:1:G4 3:0.5:F4 3.5:2.5:Eb4 6:0.5:Eb4 6.5:0.5:F4 7:1:G4"
            + " 8.5:0.5:Bb4 9:1:C5 10:1:Bb4 11:0.5:G4 11.5:2.5:Ab4 14.5:0.5:G4 15:1:F4"
            + " 16.5:0.5:Bb4 17:1:G4 18:1:G4 19:0.5:Ab4 19.5:2.5:Bb4 22:0.5:Bb4 22.5:0.5:C5 23:1:D5"
            + " 24.5:0.5:Eb5 25:1:C5 26:1:Bb4 27:1:Ab4 28:3.5:F4";
        const string chorus = "0:1.5:C5 1.5:0.5:Bb4 2:2:Eb5 4:1.5:D5 5.5:0.5:C5 6:2:Bb4 8:1:Bb4 9:1:D5 10:2:G5 12:1.5:G5 13.5:0.5:F5 14:2:Eb5"
            + " 16:1.5:C5 17.5:0.5:Bb4 18:2:Eb5 20:1:F5 21:1:G5 22:2:Ab5 24:2:G5 26:2:F5 28:3.5:Eb5";
        builder.Play(melody, 4, verse);
        builder.Play(melody, 12, chorus);
        builder.Play(melody, 20, verse);
        builder.Play(melody, 28, chorus);
        builder.Play(melody, 40, chorus, transpose: 1);

        // Das Saxofon des DX7 übernimmt die Bridge – das Solo, das zu einer 80er-Ballade gehört.
        TrackDefinition sax = builder.Melody("Example_Track_Sax", InstrumentKind.FmSynth, "dx7rom.sax-bc", "track-orange", -9.0);
        sax.SendLevels = [0.35, 0.15];
        builder.Play(sax, 35, "3:0.5:Bb4 3.5:0.5:Bb4");
        builder.Play(sax, 36, "0:1.5:C5 1.5:0.5:Eb5 2:2:F5 4:1:G5 5:1:Bb5 6:2:Ab5 8:1:C6 9:1:Bb5 10:1:Ab5 11:1:F5 12:2:F#5 14:1:D#5 15:1:B4");

        // Faltungshall (Konzertsaal) statt des algorithmischen Halls.
        builder.Project.ReturnBuses[0].Effects = [Effect(ConvolutionReverbEffect.Kind, ("type", 1), ("decay", 2.6), ("damping", 40), ("preDelay", 25), ("mix", 100))];

        // Ritardando auf der Tempospur: im Schluss von 92 auf 70 BPM.
        double outro = builder.SectionStart(7);
        builder.Project.TempoChanges.Add(new TempoChangeDefinition { Beat = outro, BeatsPerMinute = 92.0 });
        builder.Project.TempoChanges.Add(new TempoChangeDefinition { Beat = outro + 14.0, BeatsPerMinute = 70.0, IsRamp = true });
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
            builder.Drums(drums, chorusBar, chorusBar + 7, (Kick, "X.......X.x....."), (Snare, backbeat), (HatClosed, "x.x.x.x.x.x.x.x."));
            builder.Drums(drums, chorusBar + 7, chorusBar + 8, (Kick, "X.......X......."), (Snare, "....X..........."), (HatClosed, "x.x.x.x.x.x....."));
            builder.TomFill(drums, chorusBar + 7, 3.0, TomLow, 6, 3, 0, -3);
        }

        // Bridge: nur Kick und Snare unter dem Saxofon, dann eine lange Tom-Fahrt vor der Rückung.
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
