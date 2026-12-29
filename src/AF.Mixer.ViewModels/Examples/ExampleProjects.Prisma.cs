using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Spektralfarben“: helle Elektronik für AF Prisma in E-Dur – eine eigene Komposition. Fläche, Zupfer, Bass, Klavier,
/// Melodie, Chor, Streicher und Glocken entstehen aus einzelnen Teiltönen; dazu ein Filzklavier aus AF Keys und ein Kit von
/// AF Pads. Die Automation
/// verwandelt die Fläche im Lauf des Stücks von einer hellen Obertonreihe in Metall, das der Magnet auf den Akkord stimmt.
/// </summary>
public static partial class ExampleProjects
{
    private static ProjectDocument CreateSpectralColours(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 100, keyRoot: 4, isMinor: false);
        builder.Section("intro", "E C#m A B");
        builder.Section("verse", "E C#m A B E C#m F#m B");
        builder.Section("prechorus", "A B C#m B");
        builder.Section("chorus", "A E B C#m A E F#m B");
        builder.Section("breakdown", "F#m A C#m B F#m A E B");
        builder.Section("chorus", "A E B C#m A E F#m B");
        builder.Section("outro", "A B E E");
        const int verse = 4;
        const int preChorus = 12;
        const int chorus = 16;
        const int breakdown = 24;
        const int finalChorus = 32;
        const int outro = 40;
        const int end = 44;

        // Fläche: Ihr Morph wandert von der Obertonreihe zum Metall und im Zwischenspiel zurück.
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Prisma, "prisma.chord-crystal", "track-violet", -8.0, 59, ChordPattern.Sustain);
        automateInstrument(builder, pad, "morph", (0, -30), (verse, -12), (preChorus, 0), (chorus, 18), (breakdown, -35), (breakdown + 4, -10), (finalChorus, 30), (outro, 10), (end, -30));
        automateInstrument(builder, pad, "brightness", (0, -30), (verse, -22), (preChorus, -5), (chorus, 6), (breakdown, -26), (finalChorus, 12), (outro, -5), (end, -45));

        // Klavier: das Motiv der Strophe; am Ende kehrt es allein zurück.
        const string motif = "0:1:G#4 1:1:B4 2:2:E5 4:1:D#5 5:1:C#5 6:2:G#4 8:1:A4 9:1:C#5 10:2:E5 12:1.5:D#5 13.5:0.5:C#5 14:2:B4"
            + " 16:1:G#4 17:1:B4 18:2:G#5 20:1:F#5 21:1:E5 22:2:C#5 24:1:A4 25:1:C#5 26:2:F#5 28:1.5:D#5 29.5:0.5:C#5 30:2:B4";
        TrackDefinition piano = builder.Melody("Example_Track_Piano", InstrumentKind.Prisma, "prisma.light-piano", "track-amber", -5.5);
        builder.Play(piano, verse, motif);
        builder.Play(piano, outro, "0:1:A4 1:1:C#5 2:2:E5 4:1.5:F#5 5.5:0.5:E5 6:2:D#5 8:1:G#4 9:1:B4 10:5:E5");

        // Zupfer: Primzahl-Teiltöne, erst sparsam, im Refrain durchlaufend.
        TrackDefinition pluck = builder.Melody("Example_Track_Pluck", InstrumentKind.Prisma, "prisma.prime-pluck", "track-teal", -9.0);
        builder.Arpeggio(pluck, 0, verse, "0.....3...2.....", 64, 0.5);
        builder.Arpeggio(pluck, verse + 4, preChorus, "0..2..4...3.2...", 64, 0.56);
        builder.Arpeggio(pluck, preChorus, chorus, "0.2.3.4.5.4.3.2.", 64, 0.62);
        builder.Arpeggio(pluck, chorus, breakdown, "0.2.4.3.5.3.4.2.", 64, 0.7);
        builder.Arpeggio(pluck, breakdown + 4, finalChorus, "0..2..4...3.2...", 64, 0.56);
        builder.Arpeggio(pluck, finalChorus, outro, "0.2.4.3.5.3.4.2.", 64, 0.76);
        builder.Arpeggio(pluck, outro, end - 1, "0.....3...2.....", 64, 0.5);

        // Filterfolge: Achtelschritte öffnen und schließen das Relief.
        TrackDefinition sequence = builder.ChordTrack("Example_Track_Arp", InstrumentKind.Prisma, "prisma.light-sequence", "track-blue", -14.5, 64, ChordPattern.Sustain);
        double sequenceStart = builder.BarStart(preChorus);
        double pauseStart = builder.BarStart(breakdown);
        double pauseEnd = builder.BarStart(breakdown + 4);
        double sequenceEnd = builder.BarStart(outro);
        sequence.Clips.RemoveAll(clip => clip.StartBeat < sequenceStart || (clip.StartBeat >= pauseStart && clip.StartBeat < pauseEnd) || clip.StartBeat >= sequenceEnd);

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Prisma, "prisma.solid-spectrum", "track-green", -9.0);
        builder.Riff(bass, verse, preChorus, "R-------R-----F.", 35, 0.74);
        builder.Riff(bass, preChorus, chorus, "R-..R-..R-..R-F.", 35, 0.78);
        builder.Riff(bass, chorus, breakdown, "R-R...R-..R-F-O.", 35, 0.84);
        builder.Riff(bass, breakdown + 4, finalChorus, "R---------------", 35, 0.72);
        builder.Riff(bass, finalChorus, outro, "R-R...R-..R-F-O.", 35, 0.9);
        builder.Riff(bass, outro, end, "R---------------", 35, 0.7);

        // Streicher: Gegenstimme in der zweiten Strophenhälfte und unter den Refrains.
        TrackDefinition strings = builder.Melody("Example_Track_Strings", InstrumentKind.Prisma, "prisma.chamber-of-mirrors", "track-coral", -9.5);
        builder.Play(strings, verse + 4, "0:4:B3 4:4:C#4 8:4:C#4 12:3.8:D#4");
        builder.Play(strings, preChorus, "0:4:C#4 0:4:E4 4:4:D#4 4:4:F#4 8:4:E4 8:4:G#4 12:3.8:D#4 12:3.8:B4");
        builder.Play(strings, chorus, "0:4:E4 4:4:B3 8:4:D#4 12:4:C#4 16:4:E4 20:4:G#4 24:4:F#4 28:3.8:D#4");
        builder.Play(strings, finalChorus, "0:4:E4 0:4:A4 4:4:E4 4:4:B4 8:4:F#4 8:4:B4 12:4:E4 12:4:G#4 16:4:E4 16:4:A4 20:4:G#4 20:4:B4 24:4:F#4 24:4:A4 28:3.8:F#4 28:3.8:B4");

        const string anthem = "0:1.5:C#5 1.5:0.5:E5 2:2:A5 4:1.5:G#5 5.5:0.5:F#5 6:2:E5 8:1.5:F#5 9.5:0.5:E5 10:1:D#5 11:1:F#5 12:3:E5 15:0.5:D#5 15.5:0.5:E5"
            + " 16:1.5:C#5 17.5:0.5:E5 18:2:A5 20:1.5:B5 21.5:0.5:A5 22:2:G#5 24:1.5:A5 25.5:0.5:G#5 26:1:F#5 27:1:C#5 28:1.5:D#5 29.5:0.5:E5 30:1.8:F#5";
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Prisma, "prisma.human-lead", "track-amber", -5.5);
        builder.Play(lead, chorus, anthem);
        builder.Play(lead, finalChorus, anthem);

        // Filzklavier: Melodie eine Oktave tiefer im letzten Refrain, am Ende die Akkorde.
        TrackDefinition felt = builder.Melody("Example_Track_Keys", InstrumentKind.Keys, "keys.felt-upright", "track-grey", -10.0);
        builder.Play(felt, finalChorus, anthem, -12);
        builder.Play(felt, outro, "0:3.8:A3 0:3.8:E4 4:3.8:B3 4:3.8:F#4 8:7:G#3 8:7:B3 8:7:E4");

        // Singendes Cello: die einsame Stimme im Zwischenspiel, halb Saite, halb Mensch.
        TrackDefinition cello = builder.Melody("Example_Track_Cello", InstrumentKind.Prisma, "prisma.cello-voice", "track-coral", -5.5);
        builder.Play(cello, breakdown, "0:3:A3 3:1:C#4 4:4:E4 8:3:G#4 11:1:E4 12:3.5:D#4 16:3:C#4 19:1:F#4 20:3:E4 23:1:G#4 24:4:B4 28:2:A4 30:1.8:F#4");

        // Chor: Antwort vor dem Refrain, im letzten Refrain ein weiter Satz darüber.
        TrackDefinition voices = builder.Melody("Example_Track_Choir", InstrumentKind.Prisma, "prisma.singing-light", "track-violet", -13.0);
        builder.Play(voices, preChorus, "0:4:E5 0:4:C#5 4:4:F#5 4:4:D#5 8:4:G#5 8:4:E5 12:3.8:F#5 12:3.8:D#5");
        builder.Play(voices, finalChorus, "0:4:C#5 0:4:E5 4:4:B4 4:4:E5 8:4:D#5 8:4:F#5 12:4:C#5 12:4:E5 16:4:C#5 16:4:E5 20:4:E5 20:4:G#5 24:4:C#5 24:4:F#5 28:3.8:D#5 28:3.8:F#5");

        // Glocken: einzelne Lichter auf den Anfängen der Teile, vom Magneten auf den Akkord gestimmt.
        TrackDefinition bells = builder.Melody("Example_Track_Bells", InstrumentKind.Prisma, "prisma.tuned-bells", "track-teal", -9.0);
        foreach (int bar in (int[])[0, verse, verse + 4, breakdown, breakdown + 4])
        {
            builder.Play(bells, bar, bar >= breakdown ? "0:3:C#5 0.75:3:F#5 1.5:2.5:A5" : "0:3:E5 0.75:3:G#5 1.5:2.5:B5");
        }

        foreach (int bar in (int[])[preChorus, chorus, chorus + 4, finalChorus, finalChorus + 4, outro])
        {
            builder.Play(bells, bar, "0:3:E5 0.75:3:A5 1.5:2.5:C#6");
        }

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.pop-synth", "track-grey", -8.5);
        builder.Drums(drums, verse + 4, preChorus, (Kick, "X.......x......."), (HatClosed, "..g...g...g...g."));
        builder.Drums(drums, preChorus, chorus, (Kick, "X...x...x...x..."), (HatClosed, "g.g.g.g.g.g.g.g."));
        foreach (int start in (int[])[chorus, finalChorus])
        {
            builder.Drums(drums, start, start + 1, (Crash, "x..............."));
            builder.Drums(drums, start, start + 7, (Kick, "X.....X.X....x.."), (Snare, "....X.......X..g"), (HatClosed, "o.g.o.g.o.g.o.gg"));
            builder.Drums(drums, start + 7, start + 8, (Kick, "X.....X.X......."), (Snare, "....X...g.o.oxxX"), (HatClosed, "o.g.o.g........."));
        }

        builder.Drums(drums, breakdown + 4, finalChorus, (Kick, "X.......x......."), (HatClosed, "..g...g...g...g."));
        builder.Drums(drums, chorus - 1, chorus, (Snare, "........g.o.o.xX"));
        builder.Drums(drums, finalChorus - 1, finalChorus, (Snare, "........g.o.o.xX"));
        return builder.Finish();
    }

    // ── Spektralfarben: hell und weit, der Bass trocken in der Mitte ─────────────────────────────────────────
    private static void produceSpectralColours(SongProducer song)
    {
        song.Hall(60, 2.4, 24);
        song.Echo(6, 34, 5_200);
        TrackDefinition pad = song.Track("Example_Track_Pad");
        SongProducer.Chain(pad, 2.0, clean(150, -2, 1), pump(30));
        TrackDefinition piano = song.Track("Example_Track_Piano");
        SongProducer.Chain(piano, 3.0, clean(130, -1, 1));
        SongProducer.Sends(piano, 0.26, 0.14);
        TrackDefinition pluck = song.Track("Example_Track_Pluck");
        SongProducer.Chain(pluck, 2.0, clean(200, -1, 1));
        SongProducer.Sends(pluck, 0.18, 0.2);
        TrackDefinition sequence = song.Track("Example_Track_Arp");
        SongProducer.Chain(sequence, 2.0, clean(240, -2, 1), pump(36));
        SongProducer.Sends(sequence, 0.12, 0.1);
        SongProducer.Chain(song.Track("Example_Track_Bass"), 1.5, bassChain(8, 2, -1));
        TrackDefinition strings = song.Track("Example_Track_Strings");
        SongProducer.Chain(strings, 0.0, clean(160, -2, 1), widen(15, 3));
        SongProducer.Sends(strings, 0.24, 0.0);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Chain(lead, 0.0, clean(200, -1, 1));
        SongProducer.Sends(lead, 0.24, 0.18);
        TrackDefinition felt = song.Track("Example_Track_Keys");
        SongProducer.Chain(felt, 3.0, clean(130, -2, 1));
        SongProducer.Sends(felt, 0.24, 0.0);
        TrackDefinition cello = song.Track("Example_Track_Cello");
        SongProducer.Chain(cello, 0.0, clean(90, -1, 1));
        SongProducer.Sends(cello, 0.32, 0.18);
        TrackDefinition voices = song.Track("Example_Track_Choir");
        SongProducer.Chain(voices, 1.0, clean(220, -2, 1), widen(20, 3));
        SongProducer.Sends(voices, 0.32, 0.0);
        TrackDefinition bells = song.Track("Example_Track_Bells");
        SongProducer.Chain(bells, 1.0, clean(300, -1, 0));
        SongProducer.Sends(bells, 0.34, 0.24);
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, 2.0, drumChain(2, 24, 2));
        SongProducer.Sends(drums, 0.12, 0.0);
        song.Master(-1, 4, 1, 8.0);
        song.Lift(1);
        song.BuildUps(30, 4, "chorus", noise: 14, wash: 40);
    }
}
