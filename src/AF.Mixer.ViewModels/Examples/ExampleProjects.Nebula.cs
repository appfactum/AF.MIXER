using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Sternwarte“: filmische Elektronik für AF Nebula in h-Moll – eine eigene Komposition. Chor, Harfe, Cello, Geige, Flöte,
/// Glas, Bass und Pulsschlag entstehen aus Körnern von Aufnahmen; dazu ein Filzklavier aus AF Keys und ein Kit von AF Pads.
/// Die Automation fährt mit dem Ort der Fläche durch die Aufnahme und macht ihre Körner zum Refrain hin dichter.
/// </summary>
public static partial class ExampleProjects
{
    private static ProjectDocument CreateObservatory(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 82, keyRoot: 11, isMinor: true);
        builder.Section("intro", "Bm G D A Bm G Em F#");
        builder.Section("verse", "Bm G D A Bm G Em F#");
        builder.Section("prechorus", "Em G A F#");
        builder.Section("chorus", "G D A Bm G D A F#");
        builder.Section("breakdown", "Em Bm G D Em Bm G F#");
        builder.Section("chorus", "G D A Bm G D A F#");
        builder.Section("outro", "G A Bm Bm");
        const int verse = 8;
        const int preChorus = 16;
        const int chorus = 20;
        const int breakdown = 28;
        const int finalChorus = 36;
        const int outro = 44;
        const int end = 48;

        // Fläche: trägt das ganze Stück. Der Ort wandert durch die Aufnahme, die Körner werden zum Refrain hin dichter.
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Nebula, "nebula.star-mist", "track-teal", -8.0, 60, ChordPattern.Sustain);
        automateInstrument(builder, pad, "position", (0, -10), (verse, 0), (preChorus, 14), (chorus, 34), (breakdown, -5), (breakdown + 4, 12), (finalChorus, 42), (outro, 20), (end, -10));
        automateInstrument(builder, pad, "density", (0, -45), (verse, -25), (preChorus, 0), (chorus, 20), (breakdown, -40), (finalChorus, 30), (outro, 0), (end, -60));
        automateInstrument(builder, pad, "brightness", (0, -35), (verse, -20), (preChorus, 0), (chorus, 12), (breakdown, -25), (finalChorus, 20), (outro, 0), (end, -50));

        // Mönche: der Boden unter Anfang und Zwischenspiel.
        TrackDefinition drone = builder.Melody("Example_Track_Drone", InstrumentKind.Nebula, "nebula.monks-at-dawn", "track-grey", -12.5);
        builder.Play(drone, 0, "0:15:B2 16:8:B2 24:7.5:E3");
        builder.Play(drone, breakdown, "0:4:E3 4:4:B2 8:4:G2 12:4:D3 16:4:E3 20:4:B2 24:4:G2 28:3.5:F#2");

        // Harfe: ruhige Dreier gegen den Viertakter, im Refrain dichter.
        TrackDefinition harp = builder.Melody("Example_Track_Pluck", InstrumentKind.Nebula, "nebula.nylon-rain", "track-blue", -6.5);
        builder.Arpeggio(harp, 4, verse, "0.....2.....4...", 59, 0.5);
        builder.Arpeggio(harp, verse, preChorus, "0..2..4..3..2...", 59, 0.58);
        builder.Arpeggio(harp, preChorus, chorus, "0..2..4..5..4.3.", 59, 0.64);
        builder.Arpeggio(harp, chorus, breakdown, "0.2.4.3.5.4.2.3.", 59, 0.7);
        builder.Arpeggio(harp, breakdown + 4, finalChorus, "0.....3.....4...", 59, 0.54);
        builder.Arpeggio(harp, finalChorus, outro, "0.2.4.3.5.4.2.4.", 59, 0.74);
        builder.Arpeggio(harp, outro, end - 1, "0.....2.....4...", 59, 0.5);

        // Körnertakt: Sechzehntel aus einer Aufnahme, immer passend zur Stelle im Song.
        TrackDefinition pulse = builder.ChordTrack("Example_Track_Pulse", InstrumentKind.Nebula, "nebula.choir-pulse", "track-violet", -12.0, 57, ChordPattern.Sustain);
        double pulseStart = builder.BarStart(preChorus);
        double pauseStart = builder.BarStart(breakdown);
        double pauseEnd = builder.BarStart(breakdown + 4);
        double pulseEnd = builder.BarStart(outro);
        pulse.Clips.RemoveAll(clip => clip.StartBeat < pulseStart || (clip.StartBeat >= pauseStart && clip.StartBeat < pauseEnd) || clip.StartBeat >= pulseEnd);

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Nebula, "nebula.solid-ground", "track-green", -8.0);
        builder.Riff(bass, verse, preChorus, "R-------------F.", 36, 0.74);
        builder.Riff(bass, preChorus, chorus, "R-----R---F-----", 36, 0.78);
        builder.Riff(bass, chorus, breakdown, "R-----R-..R-F-O-", 36, 0.84);
        builder.Riff(bass, breakdown + 4, finalChorus, "R---------------", 36, 0.72);
        builder.Riff(bass, finalChorus, outro, "R-----R-..R-F-O-", 36, 0.9);
        builder.Riff(bass, outro, end, "R---------------", 36, 0.7);

        // Filzklavier: das Motiv der Strophe; am Ende kehrt es allein zurück.
        const string motif = "0:1.5:F#4 1.5:0.5:B4 2:2:D5 4:1.5:B4 5.5:0.5:D5 6:2:G4 8:1.5:A4 9.5:0.5:D5 10:2:F#5 12:1.5:E5 13.5:0.5:C#5 14:2:A4"
            + " 16:1.5:F#4 17.5:0.5:B4 18:2:D5 20:1.5:D5 21.5:0.5:B4 22:2:G4 24:1.5:G4 25.5:0.5:B4 26:2:E5 28:2:C#5 30:2:A#4";
        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "keys.felt-upright", "track-amber", -6.0);
        builder.Play(piano, verse, motif);
        builder.Play(piano, outro, "0:1.5:B4 1.5:0.5:D5 2:2:G5 4:1.5:E5 5.5:0.5:C#5 6:2:A4 8:1.5:F#4 9.5:0.5:B4 10:6:D5");

        // Cello: Gegenstimme in der zweiten Strophenhälfte und unter den Refrains.
        TrackDefinition cello = builder.Melody("Example_Track_Cello", InstrumentKind.Nebula, "nebula.solo-cello-cloud", "track-coral", -10.0);
        builder.Play(cello, verse + 4, "0:4:D4 4:4:B3 8:3:G3 11:1:A3 12:4:A#3");
        builder.Play(cello, preChorus, "0:4:G3 4:4:B3 8:4:C#4 12:3.5:A#3");
        builder.Play(cello, chorus, "0:4:D4 4:4:A3 8:4:E4 12:4:D4 16:4:B3 20:4:A3 24:4:C#4 28:3.5:F#3");
        builder.Play(cello, finalChorus, "0:4:D4 4:4:F#4 8:4:E4 12:4:F#4 16:4:G4 20:4:A4 24:4:E4 28:3.5:F#4");

        const string anthem = "0:2:B4 2:1:D5 3:1:E5 4:3:F#5 7:1:E5 8:2:C#5 10:1:A4 11:1:C#5 12:3.5:D5 15.5:0.5:C#5"
            + " 16:2:B4 18:1:D5 19:1:G5 20:3:F#5 23:1:D5 24:2:E5 26:1:C#5 27:1:E5 28:2:C#5 30:1.8:A#4";
        TrackDefinition lead = builder.Melody("Example_Track_Violin", InstrumentKind.Nebula, "nebula.violin-comet", "track-amber", -6.5);
        builder.Play(lead, chorus, anthem);
        builder.Play(lead, finalChorus, anthem);

        // Flöte: die einsame Stimme im Zwischenspiel.
        TrackDefinition flute = builder.Melody("Example_Track_Flute", InstrumentKind.Nebula, "nebula.flute-of-dust", "track-blue", -7.0);
        builder.Play(flute, breakdown, "0:3:G4 3:1:B4 4:4:F#4 8:3:D5 11:1:B4 12:3.5:A4 16:3:B4 19:1:E5 20:3:D5 23:1:F#5 24:4:G5 28:2:F#5 30:1.8:E5");

        // Stimmen: Antwort vor dem Refrain, im letzten Refrain ein weiter Satz darüber.
        TrackDefinition voices = builder.Melody("Example_Track_Choir", InstrumentKind.Nebula, "nebula.thousand-angels", "track-violet", -11.0);
        builder.Play(voices, preChorus, "0:4:G4 0:4:B4 4:4:B4 4:4:D5 8:4:C#5 8:4:E5 12:3.8:C#5 12:3.8:F#5");
        builder.Play(voices, finalChorus, "0:4:G4 0:4:D5 4:4:A4 4:4:D5 8:4:A4 8:4:E5 12:4:B4 12:4:F#5 16:4:B4 16:4:G5 20:4:A4 20:4:F#5 24:4:C#5 24:4:E5 28:3.8:C#5 28:3.8:F#5");

        // Glas: einzelne Lichter auf den Anfängen der Teile.
        TrackDefinition bells = builder.Melody("Example_Track_Bells", InstrumentKind.Nebula, "nebula.glass-rainbow", "track-teal", -13.0);
        foreach (int bar in (int[])[0, 4, verse, preChorus, chorus, chorus + 4, breakdown, finalChorus, finalChorus + 4, outro])
        {
            builder.Play(bells, bar, "0:3:D5 0.75:3:F#5 1.5:2.5:B5");
        }

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.hiphop-lofi-study", "track-grey", -9.0);
        builder.Drums(drums, verse + 4, preChorus, (Kick, "X.........x....."), (HatClosed, "....g.......g..."));
        builder.Drums(drums, preChorus, chorus, (Kick, "X.....x...x....."), (Snare, "........x......."), (HatClosed, "g...g...g...g.g."));
        foreach (int start in (int[])[chorus, finalChorus])
        {
            builder.Drums(drums, start, start + 1, (Crash, "x..............."));
            builder.Drums(drums, start, start + 7, (Kick, "X.....X...X....."), (Snare, "........X......g"), (HatClosed, "o.g.o.g.o.g.o.gg"));
            builder.Drums(drums, start + 7, start + 8, (Kick, "X.....X........."), (Snare, "........X.g.oxxX"), (HatClosed, "o.g.o.g........."));
        }

        builder.Drums(drums, breakdown + 4, finalChorus, (Kick, "X..............."), (HatClosed, "....g.......g..."));
        builder.Drums(drums, finalChorus - 1, finalChorus, (Snare, "........g.o.o.xX"));
        return builder.Finish();
    }

    // ── Sternwarte: großer dunkler Raum, die Melodie nah davor ───────────────────────────────────────────────
    private static void produceObservatory(SongProducer song)
    {
        song.Hall(80, 3.2, 30);
        song.Echo(6, 38, 4_800);
        TrackDefinition pad = song.Track("Example_Track_Pad");
        SongProducer.Chain(pad, 2.0, clean(140, -2, 1), pump(22));
        TrackDefinition drone = song.Track("Example_Track_Drone");
        SongProducer.Chain(drone, 2.0, clean(60, -2, 0));
        TrackDefinition harp = song.Track("Example_Track_Pluck");
        SongProducer.Chain(harp, 2.0, clean(180, -1, 2));
        SongProducer.Sends(harp, 0.26, 0.24);
        TrackDefinition pulse = song.Track("Example_Track_Pulse");
        SongProducer.Chain(pulse, 2.0, clean(220, -2, 1), pump(30));
        SongProducer.Sends(pulse, 0.14, 0.1);
        SongProducer.Chain(song.Track("Example_Track_Bass"), 1.5, bassChain(6, 2, -2));
        TrackDefinition piano = song.Track("Example_Track_Piano");
        SongProducer.Chain(piano, 3.5, clean(130, -2, 2));
        SongProducer.Sends(piano, 0.32, 0.16);
        TrackDefinition cello = song.Track("Example_Track_Cello");
        SongProducer.Chain(cello, 0.0, clean(90, -2, 1));
        SongProducer.Sends(cello, 0.28, 0.0);
        TrackDefinition lead = song.Track("Example_Track_Violin");
        SongProducer.Chain(lead, 0.0, clean(200, -2, 1));
        SongProducer.Sends(lead, 0.3, 0.18);
        TrackDefinition flute = song.Track("Example_Track_Flute");
        SongProducer.Chain(flute, 0.0, clean(200, -1, 1));
        SongProducer.Sends(flute, 0.36, 0.22);
        TrackDefinition voices = song.Track("Example_Track_Choir");
        SongProducer.Chain(voices, 1.0, clean(200, -2, 1), widen(20, 3));
        SongProducer.Sends(voices, 0.34, 0.0);
        TrackDefinition bells = song.Track("Example_Track_Bells");
        SongProducer.Chain(bells, 1.0, clean(300, -1, 1));
        SongProducer.Sends(bells, 0.4, 0.26);
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, 2.0, drumChain(2, 24, 2));
        SongProducer.Sends(drums, 0.18, 0.0);
        song.Master(-1, 4, 1, 8.0);
        song.Lift(1);
        song.BuildUps(30, 4, "chorus", noise: 12, wash: 45);
    }
}
