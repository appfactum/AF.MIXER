using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Wanderkarte“: melodische Elektronik für AF Vector in fis-Moll – eine eigene Komposition. Fläche, Bass, Glasfiguren,
/// Taktbewegung, Stimmen, Melodie und der Tiefenraum kommen aus demselben Instrument; dazu ein Flügel aus AF Keys und ein
/// Kit von AF Pads. Die Automation schiebt den Ort der Fläche im Lauf des Stücks quer über die Karte.
/// </summary>
public static partial class ExampleProjects
{
    private static ProjectDocument CreateAtlas(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 104, keyRoot: 6, isMinor: true);
        builder.Section("intro", "F#m D A E F#m D Bm C#m");
        builder.Section("verse", "F#m D A E F#m D Bm C#m");
        builder.Section("prechorus", "Bm D E C#m");
        builder.Section("chorus", "D E F#m A D E C#m F#m");
        builder.Section("breakdown", "D A E F#m D A Bm C#m");
        builder.Section("chorus", "D E F#m A D E C#m F#m");
        builder.Section("outro", "D E F#m F#m");
        const int verse = 8;
        const int preChorus = 16;
        const int chorus = 20;
        const int breakdown = 28;
        const int finalChorus = 36;
        const int outro = 44;
        const int end = 48;

        // Fläche: trägt das ganze Stück; ihr Ort wandert von den dunklen Quellen links zu den hellen rechts.
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Vector, "vector.northern-light", "track-blue", -9.0, 60, ChordPattern.Sustain);
        automateInstrument(builder, pad, "placeX", (0, 22), (verse, 34), (preChorus, 46), (chorus, 68), (breakdown, 30), (breakdown + 4, 50), (finalChorus, 78), (outro, 60), (end, 20));
        automateInstrument(builder, pad, "brightness", (0, -40), (verse, -25), (preChorus, -5), (chorus, 15), (breakdown, -30), (finalChorus, 25), (outro, 0), (end, -50));

        // Tiefer Raum am Anfang und im Zwischenspiel.
        TrackDefinition drone = builder.Melody("Example_Track_Drone", InstrumentKind.Vector, "vector.event-horizon", "track-grey", -14.0);
        builder.Play(drone, 0, "0:15:F#3 16:15:F#3");
        builder.Play(drone, breakdown, "0:12:D3 12:4:F#3 16:15:D3");

        // Glasfigur: Dreiergruppen gegen den Viertakter; jeder Ton beginnt an einer anderen Stelle des Wegs.
        TrackDefinition glass = builder.Melody("Example_Track_Pluck", InstrumentKind.Vector, "vector.ice-map", "track-teal", -8.0);
        builder.Arpeggio(glass, 2, verse, "0..2..4..3..1...", 66, 0.56);
        builder.Arpeggio(glass, verse, preChorus, "0..2..4..3..1.2.", 66, 0.62);
        builder.Arpeggio(glass, preChorus, chorus, "0.2.4.3.1.2.4.5.", 66, 0.68);
        builder.Arpeggio(glass, chorus, breakdown, "0..2.4..3..1.4.2", 66, 0.74);
        builder.Arpeggio(glass, breakdown + 4, finalChorus, "4.....2.....3...", 66, 0.6);
        builder.Arpeggio(glass, finalChorus, outro, "0..2.4..3..1.4.2", 66, 0.78);
        builder.Arpeggio(glass, outro, end - 1, "0..2..4..3..1...", 66, 0.54);

        // Taktbewegung: springt im Sechzehntelraster von Quelle zu Quelle, immer passend zur Stelle im Song.
        TrackDefinition pulse = builder.ChordTrack("Example_Track_Pulse", InstrumentKind.Vector, "vector.time-travel", "track-violet", -14.0, 57, ChordPattern.Sustain);
        double pulseStart = builder.BarStart(preChorus);
        double pauseStart = builder.BarStart(breakdown);
        double pauseEnd = builder.BarStart(breakdown + 4);
        double pulseEnd = builder.BarStart(outro);
        pulse.Clips.RemoveAll(clip => clip.StartBeat < pulseStart || (clip.StartBeat >= pauseStart && clip.StartBeat < pauseEnd) || clip.StartBeat >= pulseEnd);

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Vector, "vector.compass-bass", "track-green", -5.0);
        builder.Riff(bass, verse, preChorus, "R-----..R--.F...", 36, 0.78);
        builder.Riff(bass, preChorus, chorus, "R--.R--.R--.O-F-", 36, 0.82);
        builder.Riff(bass, chorus, breakdown, "R-.R..O.R-.R.F..", 36, 0.88);
        builder.Riff(bass, breakdown + 4, finalChorus, "R-------....F---", 36, 0.74);
        builder.Riff(bass, finalChorus, outro, "R-.R..O.R-.R.FO.", 36, 0.92);
        builder.Riff(bass, outro, end, "R---------------", 36, 0.72);

        // Flügel: das Motiv der Strophe, das am Ende allein zurückkehrt.
        const string motif = "0:1:C#5 1:0.5:A4 1.5:2.5:F#4 4:1:A4 5:0.5:F#4 5.5:2.5:D5 8:1:C#5 9:0.5:E5 9.5:2.5:A4 12:1:B4 13:0.5:G#4 13.5:2.5:E4"
            + " 16:1:F#4 17:0.5:A4 17.5:2.5:C#5 20:1:D5 21:0.5:A4 21.5:2.5:F#5 24:1:D5 25:0.5:B4 25.5:2.5:F#4 28:1:E5 29:0.5:C#5 29.5:2.5:G#4";
        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Keys, "keys.hall-grand", "track-amber", -8.0);
        builder.Play(piano, verse, motif);
        builder.Play(piano, breakdown, "0:1:F#5 1:0.5:D5 1.5:2.5:A4 4:1:E5 5:0.5:C#5 5.5:2.5:A4 8:1:B4 9:0.5:E5 9.5:2.5:G#5 12:1:F#5 13:0.5:C#5 13.5:2.5:A4");
        builder.Play(piano, outro, "0:1:F#5 1:0.5:D5 1.5:2.5:A4 4:1:G#5 5:0.5:E5 5.5:2.5:B4 8:1:C#5 9:0.5:A4 9.5:6:F#4");

        // Stimmen: Vokale, die im Kreis wandern – erst als Antwort, im letzten Refrain als zweite Melodie.
        TrackDefinition vowels = builder.Melody("Example_Track_Vowels", InstrumentKind.Vector, "vector.vowel-circle", "track-coral", -11.0);
        builder.Play(vowels, preChorus, "0:4:D5 4:4:F#5 8:4:E5 12:3.5:G#5");
        builder.Play(vowels, breakdown, "0:3:A4 3:1:B4 4:4:C#5 8:3:B4 11:1:G#4 12:4:A4 16:3:F#5 19:1:E5 20:4:C#5 24:4:D5 28:3.5:E5");
        builder.Play(vowels, finalChorus, "0:4:F#4 4:4:G#4 8:4:A4 12:4:C#5 16:4:A4 20:4:B4 24:4:G#4 28:4:A4");

        const string anthem = "0:1.5:A4 1.5:0.5:F#4 2:1:A4 3:1:D5 4:1.5:B4 5.5:0.5:G#4 6:2:E5 8:1.5:C#5 9.5:0.5:A4 10:1:C#5 11:1:F#5 12:3:E5 15:1:C#5"
            + " 16:1.5:D5 17.5:0.5:A4 18:1:D5 19:1:F#5 20:1.5:E5 21.5:0.5:B4 22:2:G#5 24:1.5:G#5 25.5:0.5:F#5 26:1:E5 27:1:C#5 28:4:F#5";
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Vector, "vector.silver-thread", "track-amber", -5.0);
        builder.Play(lead, chorus, anthem);
        builder.Play(lead, finalChorus, anthem);
        builder.Play(lead, breakdown + 4, "0:2:F#4 2:2:A4 4:4:C#5 8:2:D5 10:2:F#5 12:4:E5");

        // Glocken: einzelne Lichter auf den Anfängen der Teile.
        TrackDefinition bells = builder.Melody("Example_Track_Bells", InstrumentKind.Vector, "vector.aurora-chimes", "track-violet", -12.0);
        foreach (int bar in (int[])[0, 4, verse, preChorus, chorus, breakdown, finalChorus, outro])
        {
            builder.Play(bells, bar, "0:4:F#5 0.5:3.5:C#6");
        }

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.house-deep", "track-grey", -9.0);
        builder.Drums(drums, verse, preChorus, (Kick, "X.........X....."), (HatClosed, "..g...o...g...og"));
        builder.Drums(drums, verse + 4, preChorus, (Snare, "....x.......x..."));
        builder.Drums(drums, preChorus, chorus, (Kick, "X...X...X...X..."), (Snare, "....x.......x..."), (HatClosed, "..o...o...o...og"));
        foreach (int start in (int[])[chorus, finalChorus])
        {
            builder.Drums(drums, start, start + 1, (Crash, "x..............."));
            builder.Drums(drums, start, start + 7, (Kick, "X...X...X...X..."), (Snare, "....X.......X..g"), (HatClosed, "g.x.g.x.g.x.g.xo"));
            builder.Drums(drums, start + 7, start + 8, (Kick, "X...X...X......."), (Snare, "....X.....g.o.xX"), (HatClosed, "g.x.g.x.g......."));
        }

        builder.Drums(drums, breakdown + 4, finalChorus, (Kick, "X.........X....."), (HatClosed, "..g...g...g...g."));
        builder.Drums(drums, finalChorus - 1, finalChorus, (Snare, "g.g.o.o.o.x.x.xX"));
        return builder.Finish();
    }

    // ── Wanderkarte: weit und klar, die Fläche atmet mit der Bassdrum ────────────────────────────────────────
    private static void produceAtlas(SongProducer song)
    {
        song.Hall(72, 2.6, 24);
        song.Echo(6, 40, 5_500);
        TrackDefinition pad = song.Track("Example_Track_Pad");
        SongProducer.Chain(pad, 2.0, clean(150, -2, 1), pump(38));
        TrackDefinition drone = song.Track("Example_Track_Drone");
        SongProducer.Chain(drone, 2.0, clean(50, -2, 0));
        TrackDefinition glass = song.Track("Example_Track_Pluck");
        SongProducer.Chain(glass, 2.0, clean(250, -1, 1));
        SongProducer.Sends(glass, 0.24, 0.26);
        TrackDefinition pulse = song.Track("Example_Track_Pulse");
        SongProducer.Chain(pulse, 4.0, clean(220, -2, 1), pump(50));
        SongProducer.Sends(pulse, 0.12, 0.12);
        SongProducer.Chain(song.Track("Example_Track_Bass"), 1.5, bassChain(8, 2, -2));
        TrackDefinition piano = song.Track("Example_Track_Piano");
        SongProducer.Chain(piano, 3.5, clean(160, -2, 2));
        SongProducer.Sends(piano, 0.3, 0.18);
        TrackDefinition vowels = song.Track("Example_Track_Vowels");
        SongProducer.Chain(vowels, 2.0, clean(200, -2, 2), widen(20, 3));
        SongProducer.Sends(vowels, 0.34, 0.12);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Chain(lead, -6.0, clean(180, -1, 2));
        SongProducer.Sends(lead, 0.26, 0.24);
        TrackDefinition bells = song.Track("Example_Track_Bells");
        SongProducer.Chain(bells, 1.5, clean(300, -1, 1));
        SongProducer.Sends(bells, 0.4, 0.3);
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, 2.5, drumChain(2, 30, 3));
        SongProducer.Sends(drums, 0.1, 0.0);
        song.Master(-1, 4, 1, 9.0);
        song.Lift(1);
        song.BuildUps(35, 4, "chorus", noise: 14, wash: 45);
    }
}
