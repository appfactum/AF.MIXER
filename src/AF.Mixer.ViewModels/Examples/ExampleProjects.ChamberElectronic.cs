using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>Zwei klassische Stücke für Klavier und Streicher mit elektronischem Einschlag: „Uhrwerk“ und „Nachtgarten“.</summary>
public static partial class ExampleProjects
{
    /// <summary>
    /// „Uhrwerk“: Quintfall-Sequenz in d-Moll. Klavier, Pizzicato und Violine laufen wie ein barockes Räderwerk, in der
    /// Mitte übernehmen Breakbeat, Reese-Bass und Arpeggio.
    /// </summary>
    private static ProjectDocument CreateClockwork(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, 120, 2, isMinor: true);
        const string cycle = "Dm Gm C F Bb Em7b5 A Dm";
        builder.Section("intro", cycle);
        builder.Section("verse", cycle);
        builder.Section("chorus", cycle);
        builder.Section("breakdown", "Gm Dm A A");
        builder.Section("drop", cycle);
        builder.Section("drop", cycle);
        builder.Section("bridge", "Bb Gm Em7b5 A");
        builder.Section("chorus", cycle);
        builder.Section("outro", "Gm A Dm Dm");

        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "keys.chamber-grand", "track-blue", -5.0);
        builder.Arpeggio(piano, 0, 58, "0243423402434234", 62, 0.72);
        builder.Riff(piano, 0, 58, "R-------O-------", 38, 0.66);
        builder.Play(piano, 58, "0:6:D3 0:6:A3 0:6:F4 0:6:D5");
        TrackDefinition pizzicato = builder.Melody("Example_Track_Pizzicato", InstrumentKind.GmSynth, "gm.0.45", "track-amber", -6.5);
        builder.Arpeggio(pizzicato, 8, 28, "0...2.1.0...2.1.", 60, 0.78);
        builder.Arpeggio(pizzicato, 44, 58, "0...2.1.0...2.1.", 60, 0.78);

        // Die Melodie steigt in Sequenzen ab, wie im Quintfall üblich.
        TrackDefinition violin = builder.Melody("Example_Track_Violin", InstrumentKind.GmSynth, "gm.0.40", "track-orange", -10.5);
        const string melody = "0:2:F5 2:1:E5 3:1:D5 4:2:D5 6:2:Bb4 8:2:E5 10:1:D5 11:1:C5 12:2:C5 14:2:A4 16:2:D5 18:1:C5 19:1:Bb4 20:2:Bb4 22:2:G4 24:1:A4 25:1:C#5 26:1:E5 27:1:G5 28:4:F5";
        foreach (int bar in (int[])[16, 36, 48])
        {
            builder.Play(violin, bar, melody);
        }

        builder.Play(violin, 56, "0:2:D5 2:2:Bb4 4:2:C#5 6:2:E5 8:7:D5");
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.GmSynth, "gm.0.48", "track-teal", -16.5, 60, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "chorus", "breakdown", "drop", "bridge", "outro");
        TrackDefinition cello = builder.Melody("Example_Track_Cello", InstrumentKind.GmSynth, "gm.0.42", "track-red", -9.0);
        builder.Riff(cello, 8, 28, "R---R---R---R---", 38, 0.72);
        builder.Riff(cello, 44, 58, "R---R---R---R---", 38, 0.72);

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.breaks-big-beat", "track-grey", -14.0);
        builder.Drums(drums, 28, 44, (Kick, "X..x..X...X..x.."), (Snare, "....X..g.g..X..g"), (HatClosed, "x.x.x.x.x.x.x.x."));
        builder.Drums(drums, 36, 44, (HatOpen, "..o...o...o...o."));
        builder.Drums(drums, 26, 28, (HatClosed, "xxxxxxxxxxxxxxxx"));
        builder.Hits(drums, 27, "2:38:0.6 2.25:38:0.65 2.5:38:0.7 2.75:38:0.75 3:38:0.8 3.25:38:0.85 3.5:38:0.9 3.75:38:0.95");
        builder.Hits(drums, 28, "0:49:0.8");
        builder.Hits(drums, 36, "0:49:0.8");
        TrackDefinition reese = builder.Melody("Example_Track_Bass", InstrumentKind.Wavetable, "wave.reese-classic", "track-violet", -10.0);
        builder.Riff(reese, 28, 44, "R--R--R-R--R--F-", 38, 0.85);
        TrackDefinition sequence = builder.Melody("Example_Track_Arp", InstrumentKind.Poly, "poly.ju60-arp-pulse", "track-green", -8.0);
        builder.Arpeggio(sequence, 24, 44, "0243423402434234", 62, 0.75);
        return builder.Finish();
    }

    private static void produceClockwork(SongProducer song)
    {
        TrackDefinition piano = song.Track("Example_Track_Piano");
        TrackDefinition pizzicato = song.Track("Example_Track_Pizzicato");
        TrackDefinition violin = song.Track("Example_Track_Violin");
        TrackDefinition strings = song.Track("Example_Track_Strings");
        TrackDefinition cello = song.Track("Example_Track_Cello");
        TrackDefinition drums = song.Track("Example_Track_Drums");
        TrackDefinition reese = song.Track("Example_Track_Bass");
        TrackDefinition sequence = song.Track("Example_Track_Arp");
        song.Room(3, 1.8, 20);
        song.Echo(4, 35, 5_000);
        concertPiano(piano, 0.22);
        orchestral(pizzicato, 150, 4, 0.25, 0.3);
        orchestral(violin, 190, 1, -0.15, 0.38);
        orchestral(strings, 190, 3, 0.0, 0.4);
        orchestral(cello, 60, 2, 0.2, 0.28);
        SongProducer.Chain(drums, 0.0, drumChain(3, 55, 7));
        SongProducer.Sends(drums, 0.16, 0.0);
        SongProducer.Chain(reese, 0.0, [.. bassChain(14, 3, -1)]);
        EffectDefinition opening = lowPass(8_000, 30);
        SongProducer.Chain(sequence, 0.0, clean(200, -2, 2), opening, widen(35));
        song.Sweep(sequence, opening, "cutoff", 3, 250, 6_000, 8_000);
        SongProducer.Sends(sequence, 0.2, 0.3);
        song.Master(-1, 3, 2, 10, 4);
        song.Lift(1);
    }

    /// <summary>
    /// „Nachtgarten“: Romantisches Klavierstück in Es-Dur mit Streichern. Im Zwischenspiel zerhackt ein Tremolo die
    /// Streicher, danach kommen ein verschleppter Beat, tiefer Bass und Glocken dazu.
    /// </summary>
    private static ProjectDocument CreateNightGarden(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, 72, 3, isMinor: false);
        const string verseChords = "Eb Bb Cm Gm Ab Eb Fm7 Bb";
        const string chorusChords = "Ab Bb Gm Cm Ab Fm7 Bb Eb";
        builder.Section("intro", "Eb Cm Ab Bb");
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("breakdown", "Cm Gm Ab Bb");
        builder.Section("chorus", chorusChords);
        builder.Section("outro", "Ab Bb Eb Eb");

        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "keys.hall-grand", "track-blue", -4.0);
        builder.Arpeggio(piano, 0, 34, "0.2.3.4.3.2.1.2.", 51, 0.5);
        builder.Riff(piano, 0, 34, "R---------------", 34, 0.55);
        builder.Play(piano, 0, "2:1:Bb4 3:1:G4 4:3:G4 7:1:Eb4 8:2:C5 10:2:Ab4 12:3:F4");
        const string verse = "0:2:G4 2:1:Bb4 3:1:Eb5 4:3:D5 7:1:C5 8:2:Eb5 10:1:D5 11:1:C5 12:4:Bb4 16:2:C5 18:1:Bb4 19:1:Ab4 20:2:G4 22:2:Bb4 24:1.5:Ab4 25.5:0.5:G4 26:2:C5 28:4:F4";
        const string chorus = "0:2:Eb5 2:1:C5 3:1:Eb5 4:2:F5 6:2:D5 8:2:G5 10:1:F5 11:1:D5 12:3:Eb5 15:1:C5 16:2:C5 18:1:Eb5 19:1:G5 20:3:Ab5 23:1:G5 24:1.5:F5 25.5:0.5:Eb5 26:1:D5 27:1:F5 28:4:Eb5";
        builder.Play(piano, 4, verse);
        builder.Play(piano, 12, chorus);
        builder.Play(piano, 24, chorus);
        builder.Play(piano, 32, "0:2:C5 2:2:Eb5 4:2:D5 6:2:F5 8:7:Eb5 8:7:Bb3 8:7:G4");
        TrackDefinition violin = builder.Melody("Example_Track_Violins", InstrumentKind.GmSynth, "gm.0.49", "track-orange", -15.0);
        builder.Play(violin, 12, chorus);
        builder.Play(violin, 24, chorus);
        builder.Harmonize(violin, 1);
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.GmSynth, "gm.0.48", "track-teal", -12.5, 58, ChordPattern.Sustain);
        KeepSections(builder.Project, strings, "verse", "chorus", "breakdown", "outro");
        TrackDefinition cello = builder.Melody("Example_Track_Cello", InstrumentKind.GmSynth, "gm.0.42", "track-red", -9.0);
        builder.Play(cello, 4, "0:4:Eb3 4:4:D3 8:4:C3 12:4:Bb2 16:4:Ab2 20:4:G2 24:4:F2 28:2:Bb2 30:2:D3");
        builder.Riff(cello, 12, 20, "R-------F-------", 39, 0.7);
        builder.Riff(cello, 20, 32, "R-------F-------", 39, 0.7);

        // Elektronik: verschlepptes Schlagzeug, tiefer Bass, eine gläserne Sequenz.
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.hiphop-lofi-study", "track-grey", -10.0);
        builder.Drums(drums, 20, 24, (HatClosed, "x.o.x.oox.o.x.oo"), (Rim, "........x......."));
        builder.Drums(drums, 24, 32, (Kick, "X.....x...X....."), (Snare, "........X......."), (HatClosed, "x.o.x.oox.oxx.oo"), (Shaker, "..g...g...g...g."));
        ExampleBuilder.Swing(drums, 57);
        TrackDefinition sub = builder.Melody("Example_Track_Bass", InstrumentKind.Wavetable, "wave.sub-foundation", "track-violet", -9.0);
        builder.Riff(sub, 24, 32, "R-----R---R-----", 39, 0.8);
        TrackDefinition glass = builder.Melody("Example_Track_Bells", InstrumentKind.FmSynth, "fm8.music-box", "track-green", -5.0);
        builder.Arpeggio(glass, 20, 32, "4.2.3.24.2.3.4.2", 74, 0.55);
        return builder.Finish();
    }

    private static void produceNightGarden(SongProducer song)
    {
        TrackDefinition piano = song.Track("Example_Track_Piano");
        TrackDefinition violin = song.Track("Example_Track_Violins");
        TrackDefinition strings = song.Track("Example_Track_Strings");
        TrackDefinition cello = song.Track("Example_Track_Cello");
        TrackDefinition drums = song.Track("Example_Track_Drums");
        TrackDefinition sub = song.Track("Example_Track_Bass");
        TrackDefinition glass = song.Track("Example_Track_Bells");
        song.Room(1, 3.4, 36);
        song.Echo(6, 45, 4_500);
        concertPiano(piano, 0.34);
        orchestral(violin, 190, 2, -0.2, 0.45);
        EffectDefinition chopper = Effect("tremolo", ("sync", 5), ("depth", 0), ("shape", 0), ("smooth", 35), ("stereo", 60));
        orchestral(strings, 150, 3, 0.0, 0.42);
        SongProducer.Chain(strings, 0.0, chopper, widen(30, 4));
        song.BySection(strings, chopper, "depth", 0, 2, ("breakdown", 80));
        orchestral(cello, 60, 2, 0.2, 0.34);
        SongProducer.Chain(drums, 0.0, drumChain(2, 45, 5));
        SongProducer.Sends(drums, 0.2, 0.04);
        SongProducer.Chain(sub, 0.0, bassChain(14, 4, -2));
        SongProducer.Chain(glass, 0.0, clean(300, 0, 1), widen(30));
        SongProducer.Sends(glass, 0.35, 0.4);
        song.Master(-1, 3, 1, 11, 3);
        song.Lift(1);
    }

    // ── Klassik: Bausteine ──────────────────────────────────────────────────────────────────────────────────

    // Streicher aus der Klangbank: langsamer Einsatz, Raum, Glanz.
    private static void orchestral(TrackDefinition track, double lowCut, double air, double pan, double reverb)
    {
        SongProducer.Chain(track, 0.0, clean(lowCut, -2, air, 5_000));
        SongProducer.Sends(track, reverb, 0.0);
        track.Pan = pan;
        humanize(track, 10, 0.12);
    }

    private static void concertPiano(TrackDefinition piano, double reverb)
    {
        SongProducer.Chain(piano, 0.0, Effect("saturation", ("drive", 6), ("character", 1), ("output", -1), ("mix", 50)), clean(60, -3, 6, 3_500));
        SongProducer.Sends(piano, reverb, 0.0);
        humanize(piano, 7, 0.16);
    }
}
