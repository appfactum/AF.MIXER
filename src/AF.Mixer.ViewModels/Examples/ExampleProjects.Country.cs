using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>Drei Country-Songs mit Klavier und Orgel: „Sonntag auf der Veranda“, „Nachtzug“ und „Letzte Runde“.</summary>
public static partial class ExampleProjects
{
    /// <summary>
    /// „Sonntag auf der Veranda“ (F-Dur): Country-Gospel mit Klavier und Orgel, verminderten Durchgängen und Moll-Subdominante.
    /// </summary>
    private static ProjectDocument CreateSundayPorch(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, 184, 5, isMinor: false);
        const string verseChords = "F F A7 A7 Dm Dm Cm7 F7 Bb Bdim F D7 Gm7 C7 F C7";
        const string chorusChords = "Bb Bdim F F E7 A7 Dm D7 G7 G7 Bb Bbm F C7 F F7";
        builder.Section("intro", "Bb Bdim F D7 G7 C7 F C7");
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("bridge", "Dm Dm A7 A7 Cm7 Cm7 D7 D7 Gm7 Gm7 Bbm Bbm F D7 Gm7 C7");
        builder.Section("chorus", chorusChords);
        builder.Section("outro", "Bb Bdim F D7 Bbm C7 F F");
        const string verse = "1:1:C4 2:1:F4 3:1:G4 4:3:A4 7:1:G4 8:3:A4 11:1:G4 12:2:E4 14:2:C#4 17:1:D4 18:1:F4 19:1:A4 20:3:D5 23:1:C5 24:3:Bb4 27:1:G4 28:3:A4 31:1:C5"
            + " 32:3:D5 35:1:D5 36:2:F5 38:1:D5 39:1:B4 40:3:C5 43:1:A4 44:2:F#4 46:2:A4 48:2:Bb4 50:1:A4 51:1:G4 52:2:E4 54:2:G4 56:4:F4";
        const string chorus = "0:2:D5 2:1:F5 3:1:D5 4:3:F5 7:1:D5 8:4:C5 12:1:A4 13:1:C5 14:2:F5 16:3:E5 19:1:D5 20:2:C#5 22:1:E5 23:1:G5 24:4:F5 28:1:D5 29:1:C5 30:2:A4"
            + " 32:3:B4 35:1:D5 36:2:F5 38:2:D5 40:3:D5 43:1:Bb4 44:3:Db5 47:1:Bb4 48:2:C5 50:1:A4 51:1:F4 52:2:G4 54:2:E4 56:6:F4";

        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "piano.upright-saloon", "track-blue", -9.0);
        builder.Comp(piano, 0, 8, "B-------S-----c-", 62, 0.66);
        builder.Comp(piano, 8, 24, "B-------C---..c-B-------S-----..", 58, 0.62);
        builder.Comp(piano, 24, 40, "B-----c-C---c-c-", 60, 0.7);
        builder.Comp(piano, 40, 56, "B-------C-----..", 58, 0.6);
        builder.Comp(piano, 56, 72, "B-----c-C---c-c-", 60, 0.72);
        builder.Comp(piano, 72, 78, "B-------S-----c-", 62, 0.66);
        builder.Comp(piano, 78, 80, "S---------------", 62, 0.7);

        // Strophe: Das Klavier singt selbst; die kurzen Läufe füllen die Atempausen.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Keys, "keys.honky-tonk", "track-amber", -3.0);
        builder.Play(lead, 0, "4:0.5:D5 4.5:0.5:F5 5:0.5:G#5 5.5:0.5:B5 6:2:D6 8:1:C6 9:0.5:A5 9.5:0.5:F5 10:2:C5 12:1:F#5 13:1:A5 14:2:C6 16:1:B5 17:0.5:G5 17.5:0.5:F5 18:2:D5 20:1:E5 21:1:G5 22:1:Bb5 23:1:E5 24:4:F5");
        builder.Play(lead, 8, verse);
        builder.Play(lead, 8, "13:0.5:E5 13.5:0.5:G5 14:0.5:A5 14.5:0.5:G5 15:1:E5 61:0.5:G4 61.5:0.5:Bb4 62:0.5:C5 62.5:0.5:E5 63:1:G5");
        builder.Harmonize(lead, 1);
        TrackDefinition organ = builder.Melody("Example_Track_Organ", InstrumentKind.Organ, "organ.gospel-soul-ballad", "track-orange", -10.5);
        builder.Comp(organ, 16, 24, "C---------------", 64, 0.55);
        builder.Play(organ, 24, chorus);
        builder.Harmonize(organ, 1);
        builder.Comp(organ, 40, 48, "C---------------", 62, 0.6);
        builder.Play(organ, 48, "0:3:D5 3:1:Bb4 4:2:G4 6:2:Bb4 8:3:Db5 11:1:Bb4 12:2:F4 14:2:Bb4 16:2:C5 18:2:A4 20:2:F#4 22:2:C5 24:2:Bb4 26:2:D5 28:2:E5 30:2:G5");
        builder.Comp(organ, 56, 72, "C---------------", 62, 0.6);
        builder.Comp(organ, 72, 80, "C---------------", 64, 0.55);

        TrackDefinition fiddle = builder.Melody("Example_Track_Fiddle", InstrumentKind.GmSynth, "gm.0.110", "track-green", -13.0);
        builder.Play(fiddle, 40, "0:4:A4 4:2:F4 6:2:D4 8:4:G4 12:2:E4 14:2:C#4 16:4:Eb4 20:3:G4 23:1:Bb4 24:4:A4 28:4:F#4");
        builder.Play(fiddle, 56, chorus);
        builder.Harmonize(fiddle, 1);
        builder.Play(fiddle, 72, "0:3:D5 3:1:F5 4:4:D5 8:3:C5 11:1:A4 12:4:F#4 16:4:F4 20:4:E4 24:7:F4");
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.GmSynth, "gm.0.32", "track-violet", -10.5);
        builder.SteppingBass(bass, 4, 78, 31);
        builder.Riff(bass, 78, 80, "R---------------", 29, 0.85);
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.analog-classic", "track-red", -12.0);
        builder.Drums(drums, 8, 24, (Kick, "X..............."), (Rim, "........x......."), (HatClosed, "x...o...x...o..."));
        builder.Drums(drums, 24, 40, (Kick, "X...........o..."), (Snare, "........x......."), (HatClosed, "x...o...x...o..."), (Tambourine, "........o......."));
        builder.Drums(drums, 40, 54, (Kick, "X..............."), (Rim, "........x......."), (HatClosed, "o.......o......."));
        builder.Drums(drums, 54, 56, (Snare, "....o...x...x.x."), (Kick, "X..............."));
        builder.Drums(drums, 56, 76, (Kick, "X...........o..."), (Snare, "........x......."), (HatClosed, "x...o...x...o..."), (Tambourine, "........o......."));
        builder.Hits(drums, 24, "0:49:0.5");
        builder.Hits(drums, 56, "0:49:0.6");
        return builder.Finish();
    }

    private static void produceSundayPorch(SongProducer song)
    {
        TrackDefinition piano = song.Track("Example_Track_Piano");
        TrackDefinition lead = song.Track("Example_Track_Lead");
        TrackDefinition organ = song.Track("Example_Track_Organ");
        TrackDefinition fiddle = song.Track("Example_Track_Fiddle");
        countryMix(song, 10);
        song.Room(1, 1.6, 18);
        saloonPiano(piano, -0.25);
        saloonPiano(lead, 0.1);
        drawbars(organ, 0.25, 0.24);
        acoustic(fiddle, 200, 1, 0.34);
    }

    /// <summary>
    /// „Nachtzug“ (A-Dur): schneller Zug-Beat mit Honky-Tonk-Klavier, der Refrain biegt nach C-Dur ab.
    /// </summary>
    private static ProjectDocument CreateNightTrain(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, 216, 9, isMinor: false);
        const string verseChords = "A A C#7 C#7 F#m F#m D D#dim A F#7 B7 E7 A D A E7";
        const string chorusChords = "D D C#7 C#7 F#m F#m C C D Dm A F#7 Bm7 E7 A A7";
        builder.Section("intro", "A A C C D Dm A E7");
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("bridge", "F#m F#m C#7 C#7 A A B7 B7 D D C C Bm7 Bm7 E7 E7");
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("outro", "D Dm A F#7 C D A A");
        const string verse = "0:1:E4 1:1:A4 2:1:B4 3:2:C#5 5:1:B4 6:2:A4 8:1:G#4 9:1:B4 10:1:C#5 11:2:B4 13:1:G#4 14:2:F4 16:1:F#4 17:1:A4 18:1:C#5 19:3:F#5 22:2:E5 24:3:D5 27:1:E5 28:2:F#5 30:2:D#5"
            + " 32:3:E5 35:1:C#5 36:2:A#4 38:2:C#5 40:2:D#5 42:1:B4 43:1:A4 44:2:G#4 46:2:B4 48:3:A4 51:1:B4 52:2:A4 54:2:F#4 56:3:E4";
        const string chorus = "0:3:F#5 3:1:E5 4:2:D5 6:2:A4 8:3:F5 11:1:D#5 12:2:C#5 14:2:G#4 16:3:A4 19:1:C#5 20:3:F#5 23:1:E5 24:2:E5 26:1:G5 27:1:E5 28:4:C5"
            + " 32:3:D5 35:1:E5 36:2:F5 38:2:D5 40:3:C#5 43:1:E5 44:2:C#5 46:2:A#4 48:2:B4 50:1:D5 51:1:F#5 52:2:E5 54:2:G#4 56:6:A4";

        // Linke Hand rollt, rechte Hand schlägt nach.
        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "keys.honky-tonk", "track-blue", -10.5);
        builder.Comp(piano, 0, 8, "B---S---b---c---", 62, 0.68);
        builder.Comp(piano, 8, 24, "....C.......C...", 60, 0.6);
        builder.Comp(piano, 24, 40, "B---C-c-b---C-c-", 62, 0.7);
        builder.Comp(piano, 40, 56, "B---C---b---C---", 57, 0.62);
        builder.Comp(piano, 56, 72, "....C.......C.c.", 60, 0.62);
        builder.Comp(piano, 72, 94, "B---C-c-b---C-c-", 62, 0.72);
        builder.Comp(piano, 94, 96, "S-------........S---------------", 62, 0.8);
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Keys, "piano.upright-saloon", "track-amber", -1.5);
        builder.Play(lead, 8, verse);
        builder.Harmonize(lead, 1);

        // Bridge: Klaviersolo, das durch die fremden Akkorde klettert.
        builder.Play(lead, 40, "0:0.5:F#5 0.5:0.5:A5 1:0.5:C#6 1.5:0.5:A5 2:1:F#5 3:0.5:E5 3.5:0.5:F#5 4:1:A5 5:0.5:G#5 5.5:0.5:F#5 6:2:C#5"
            + " 8:0.5:F5 8.5:0.5:G#5 9:0.5:B5 9.5:0.5:G#5 10:1:F5 11:1:D#5 12:1:C#5 13:0.5:F5 13.5:0.5:G#5 14:2:B5"
            + " 16:1:C#6 17:0.5:B5 17.5:0.5:A5 18:1:E5 19:0.5:C#5 19.5:0.5:E5 20:1:A5 21:0.5:C#6 21.5:0.5:B5 22:2:A5 24:0.5:D#5 24.5:0.5:F#5 25:0.5:A5 25.5:0.5:F#5 26:1:D#5 27:1:B4 28:1:D#5 29:1:F#5 30:2:A5"
            + " 32:1:A5 33:0.5:F#5 33.5:0.5:D5 34:1:A4 35:1:D5 36:1:F#5 37:1:A5 38:2:D6 40:1:C6 41:0.5:G5 41.5:0.5:E5 42:1:C5 43:1:E5 44:1:G5 45:1:C6 46:2:E6"
            + " 48:1:D6 49:0.5:B5 49.5:0.5:A5 50:1:F#5 51:1:D5 52:1:B4 53:1:D5 54:2:F#5 56:0.5:E5 56.5:0.5:G#5 57:0.5:B5 57.5:0.5:D6 58:1:E6 59:1:D6 60:1:B5 61:1:G#5 62:2:E5");
        TrackDefinition organ = builder.Melody("Example_Track_Organ", InstrumentKind.Organ, "organ.rock-southern", "track-orange", -9.0);
        builder.Play(organ, 24, chorus);
        builder.Harmonize(organ);
        builder.Comp(organ, 40, 56, "C---------------", 62, 0.5);
        builder.Play(organ, 56, verse);
        builder.Play(organ, 56, verse, -12);
        builder.Comp(organ, 72, 94, "C---------------", 62, 0.6);
        builder.Comp(organ, 94, 96, "C-------........C---------------", 62, 0.7);
        TrackDefinition fiddle = builder.Melody("Example_Track_Fiddle", InstrumentKind.GmSynth, "gm.0.110", "track-green", -13.0);
        builder.Play(fiddle, 0, "0:1:A4 1:1:C#5 2:2:E5 4:1:F#5 5:1:E5 6:2:C#5 8:1:C5 9:1:E5 10:2:G5 12:1:A5 13:1:G5 14:2:E5 16:3:F#5 19:1:E5 20:3:F5 23:1:D5 24:4:C#5 28:4:B4");
        builder.Play(fiddle, 72, chorus);
        builder.Harmonize(fiddle, 1);
        builder.Play(fiddle, 88, "0:3:F#5 3:1:A5 4:3:F5 7:1:D5 8:3:E5 11:1:C#5 12:4:A#4 16:2:G4 18:2:C5 20:2:D5 22:2:F#5 24:2:A5 28:4:A4");
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.GmSynth, "gm.0.32", "track-violet", -10.0);
        builder.SteppingBass(bass, 4, 94, 28, withFifthOnThree: true);
        builder.Riff(bass, 94, 96, "R-------........R---------------", 33, 0.9);
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.acoustic-studio", "track-red", -13.5);
        builder.Drums(drums, 4, 24, (Kick, "X.......o......."), (Snare, "g.g.x.g.g.g.x.g."));
        builder.Drums(drums, 24, 40, (Kick, "X.......X......."), (Snare, "g.g.X.g.g.g.X.g."), (Tambourine, "....o.......o..."));
        builder.Drums(drums, 40, 56, (Kick, "X.......o......."), (Rim, "....x.......x..."), (HatClosed, "o...o...o...o..."));
        builder.Drums(drums, 56, 72, (Kick, "X.......o......."), (Snare, "g.g.x.g.g.g.x.g."));
        builder.Drums(drums, 72, 94, (Kick, "X.......X......."), (Snare, "g.g.X.g.g.g.X.g."), (Tambourine, "....o.......o..."));
        builder.Hits(drums, 94, "0:36:1 0:38:0.9 0:49:0.6");
        builder.Hits(drums, 95, "0:36:1 0:49:0.7");
        return builder.Finish();
    }

    private static void produceNightTrain(SongProducer song)
    {
        TrackDefinition piano = song.Track("Example_Track_Piano");
        TrackDefinition lead = song.Track("Example_Track_Lead");
        TrackDefinition organ = song.Track("Example_Track_Organ");
        TrackDefinition fiddle = song.Track("Example_Track_Fiddle");
        countryMix(song, 10);
        saloonPiano(piano, -0.25);
        saloonPiano(lead, 0.1);
        drawbars(organ, 0.25, 0.16);
        acoustic(fiddle, 200, 1, 0.26);
    }

    /// <summary>
    /// „Letzte Runde“ (C-Dur): langsamer Country-Song, der Refrain steht eine kleine Terz höher in Es-Dur.
    /// </summary>
    private static ProjectDocument CreateLastRound(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, 140, 0, isMinor: false);
        const string verseChords = "C C Gm7 Gm7 Dm7 Dm7 Fm Fm C C A7 A7 Dm7 Fm C C";
        const string chorusChords = "Eb Eb Bb Bb Fm7 Fm7 Ab Ab Eb Eb G7 G7 Cm F7 Dm7 G7";
        builder.Section("intro", "C Gm7 Dm7 Fm");
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("verse", verseChords);
        builder.Section("chorus", chorusChords);
        builder.Section("outro", "C Gm7 Fmaj7 Fm C C");
        const string verse = "0:3:E4 3:1:G4 4:3:C5 7:1:B4 8:3:Bb4 11:1:A4 12:4:G4 16:3:F4 19:1:A4 20:3:D5 23:1:C5 24:3:C5 27:1:Bb4 28:4:Ab4"
            + " 32:3:G4 35:1:C5 36:3:E5 39:1:D5 40:3:C#5 43:1:B4 44:4:A4 48:2:D5 50:2:C5 52:2:Ab4 54:2:F4 56:6:G4";
        const string chorus = "0:3:G4 3:1:Bb4 4:3:Eb5 7:1:F5 8:4:D5 12:2:Bb4 14:2:F5 16:3:Eb5 19:1:C5 20:3:Ab4 23:1:C5 24:3:Eb5 27:1:C5 28:4:Ab4"
            + " 32:3:G4 35:1:Bb4 36:3:Eb5 39:1:G5 40:4:F5 44:2:D5 46:2:B4 48:3:C5 51:1:Eb5 52:2:A4 54:2:C5 56:3:D5 59:1:F5 60:2:D5 62:2:B4";

        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "keys.ballad-grand", "track-blue", -9.5);
        builder.Comp(piano, 0, 4, "B-------S-------", 62, 0.8);
        builder.Comp(piano, 4, 20, "B-------C-----c-B---c---S-------", 57, 0.56);
        builder.Comp(piano, 20, 36, "B---c---C---c-c-", 58, 0.66);
        builder.Comp(piano, 36, 52, "B-------C-----c-B---c---S-------", 57, 0.58);
        builder.Comp(piano, 52, 68, "B---c---C---c-c-", 58, 0.7);
        builder.Comp(piano, 68, 72, "B-------S-------", 60, 0.58);
        builder.Comp(piano, 72, 74, "S--------------.", 60, 0.55);

        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Keys, "keys.suitcase-tine", "track-amber", -1.0);
        builder.Play(lead, 4, verse);
        builder.Harmonize(lead, 1);
        builder.Play(lead, 36, "5:1:G5 6:1:E5 7:1:C5 13:1:D5 14:1:F5 15:1:Bb5 21:1:A5 22:1:F5 23:1:D5 29:1:Ab5 30:1:F5 31:1:C5 45:1:E5 46:1:G5 47:1:C#6 58:1:C5 59:1:E5 60:3:G5");
        TrackDefinition organ = builder.Melody("Example_Track_Organ", InstrumentKind.Organ, "organ.ballad-soft-rock", "track-orange", -9.5);
        builder.Comp(organ, 12, 20, "C---------------", 64, 0.45);
        builder.Comp(organ, 20, 36, "C---------------", 62, 0.6);
        builder.Play(organ, 36, verse);
        builder.Play(organ, 36, verse, -12);
        builder.Comp(organ, 52, 72, "C---------------", 62, 0.62);
        builder.Riff(organ, 72, 74, "R---------------", 60, 0.5);
        TrackDefinition fiddle = builder.Melody("Example_Track_Fiddle", InstrumentKind.GmSynth, "gm.0.110", "track-green", -12.0);
        builder.Play(fiddle, 20, chorus);
        builder.Play(fiddle, 52, chorus);
        builder.Harmonize(fiddle, 1);
        builder.Play(fiddle, 68, "0:3:E5 3:1:D5 4:4:Bb4 8:3:A4 11:1:C5 12:4:Ab4 16:7:G4");
        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.GmSynth, "gm.0.33", "track-violet", -10.5);
        builder.SteppingBass(bass, 4, 72, 29);
        builder.Riff(bass, 72, 74, "R---------------", 36, 0.75);
        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.acoustic-songwriter", "track-red", -12.0);
        builder.Drums(drums, 4, 20, (Kick, "X..............."), (Rim, "........x......."), (HatClosed, "o...o...o...o..."));
        builder.Drums(drums, 20, 36, (Kick, "X.........o....."), (Snare, "........x......."), (HatClosed, "x...o...x...o..."));
        builder.Drums(drums, 36, 52, (Kick, "X..............."), (Rim, "........x......."), (HatClosed, "o...o...o...o..."));
        builder.Drums(drums, 52, 68, (Kick, "X.........o....."), (Snare, "........x......."), (HatClosed, "x...o...x...o..."), (Tambourine, "........o......."));
        foreach (int bar in (int[])[19, 51])
        {
            builder.Hits(drums, bar, "3:45:0.6 3.5:41:0.7");
            builder.Hits(drums, bar + 1, "0:49:0.5");
        }

        return builder.Finish();
    }

    private static void produceLastRound(SongProducer song)
    {
        TrackDefinition piano = song.Track("Example_Track_Piano");
        TrackDefinition lead = song.Track("Example_Track_Lead");
        TrackDefinition organ = song.Track("Example_Track_Organ");
        TrackDefinition fiddle = song.Track("Example_Track_Fiddle");
        countryMix(song, 10);
        song.Room(1, 2.2, 24);
        saloonPiano(piano, -0.2);
        SongProducer.Chain(lead, 0.0, clean(120, -2, 2), Effect("chorus", ("mix", 25)));
        SongProducer.Sends(lead, 0.22, 0.12);
        lead.Pan = 0.2;
        drawbars(organ, 0.25, 0.28);
        acoustic(fiddle, 200, 1, 0.36);
    }

    // ── Bausteine ───────────────────────────────────────────────────────────────────────────────────────────

    // Notiert im Alla-breve: Ein Takt ist ein halber gefühlter Takt, so wechseln die Akkorde auch mitten im Takt.

    private static void countryMix(SongProducer song, double inputGain)
    {
        song.Room(0, 1.1, 14);
        song.Echo(4, 18, 4_000);
        SongProducer.Chain(song.Track("Example_Track_Bass"), 0.0, Effect("saturation", ("drive", 9), ("character", 1), ("output", -2)), Effect("eq", ("lowCut", 48), ("midFrequency", 700), ("midGain", 2)), Effect("compressor", ("threshold", -24), ("ratio", 3), ("attack", 20), ("release", 120), ("makeup", 3)));
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, 0.0, drumChain(2, 35, 3));
        SongProducer.Sends(drums, 0.16, 0.0);
        humanize(drums, 5, 0.15);
        song.Master(-1, 4, 1, inputGain, 3);
    }

    private static void acoustic(TrackDefinition track, double lowCut, double air, double reverb, double echo = 0.0)
    {
        SongProducer.Chain(track, 0.0, clean(lowCut, -3, air, 5_000), Effect("compressor", ("threshold", -24), ("ratio", 2.5), ("attack", 15), ("release", 120), ("makeup", 3)));
        // Fiddle: Der De-Esser nimmt dem Bogenstrich die Schärfe.
        SongProducer.Chain(track, 0.0, Effect("deesser"));
        SongProducer.Sends(track, reverb, echo);
        humanize(track, 6, 0.14);
    }

    // Klavier: etwas Röhre, Glanz und ein wenig Raum.
    private static void saloonPiano(TrackDefinition piano, double pan)
    {
        SongProducer.Chain(piano, 0.0, Effect("saturation", ("drive", 6), ("character", 1), ("output", -1), ("mix", 40)), clean(85, -3, 7, 3_500), Effect("compressor", ("threshold", -22), ("ratio", 2.5), ("attack", 18), ("release", 140), ("makeup", 2)));
        SongProducer.Sends(piano, 0.16, 0.0);
        piano.Pan = pan;
        humanize(piano, 7, 0.16);
    }

    private static void drawbars(TrackDefinition organ, double pan, double reverb)
    {
        SongProducer.Chain(organ, 0.0, Effect("saturation", ("drive", 8), ("character", 2), ("output", -2), ("mix", 50)), clean(140, -2, 1, 5_000), widen(18, 2, 0.7));
        SongProducer.Sends(organ, reverb, 0.0);
        organ.Pan = pan;
    }
}
