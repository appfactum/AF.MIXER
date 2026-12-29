using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// „Aggregatzustände“: ein filmisches Stück für AF Materia in d-Moll – eine eigene Komposition. Zupffigur, Cello, Flöte,
/// Vibrafon, Bass, Glocke, Trommeln und Fremdkörper kommen aus demselben Instrument; dazu Streicher aus AF Schwarm und ein
/// Kit von AF Pads. Die Automation von „Material“ macht aus der Zupffigur im Lauf des Stücks erst Gummi, dann Holz, Glas
/// und Stahl.
/// </summary>
public static partial class ExampleProjects
{
    private static ProjectDocument CreateMatter(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 96, keyRoot: 2, isMinor: true);
        builder.Section("intro", "Dm Bb F C Dm Bb Gm A");
        builder.Section("verse", "Dm C Bb F Gm Dm Bb A");
        builder.Section("prechorus", "Gm Bb C A");
        builder.Section("chorus", "Dm Bb F C Dm Bb Gm A");
        builder.Section("breakdown", "Bb C Dm Dm Bb C Gm A");
        builder.Section("chorus", "Dm Bb F C Dm Bb Gm A");
        builder.Section("outro", "Dm Bb Gm Dm");
        const int verse = 8;
        const int preChorus = 16;
        const int chorus = 20;
        const int breakdown = 28;
        const int finalChorus = 36;
        const int outro = 44;
        const int end = 48;

        // Zupffigur: Dreiergruppen gegen den Viertakter; sie läuft durch und wandert von Gummi bis Stahl.
        TrackDefinition pluck = builder.Melody("Example_Track_Pluck", InstrumentKind.Materia, "materia.moonwood", "track-amber", -8.0);
        builder.Arpeggio(pluck, 0, 4, "0-.2..1-.3..2-..", 57, 0.62);
        builder.Arpeggio(pluck, 4, chorus, "0..2..1..3.2.4..0..2..1..4.3.2.1", 57, 0.7);
        builder.Arpeggio(pluck, chorus, breakdown, "0.24.213.42.3124", 57, 0.78);
        builder.Arpeggio(pluck, breakdown, breakdown + 4, "0-......3-......", 57, 0.6);
        builder.Arpeggio(pluck, breakdown + 4, finalChorus, "0..2..1..3.2.4..", 57, 0.68);
        builder.Arpeggio(pluck, finalChorus, outro, "0.24.213.42.3124", 57, 0.82);
        builder.Arpeggio(pluck, outro, end - 1, "0-.2..1-.3..2-..", 57, 0.58);
        automateInstrument(builder, pluck, "material", (0, 6), (4, 14), (verse, 30), (preChorus, 45), (chorus, 62), (breakdown, 72), (finalChorus, 97), (outro, 90), (end, 30));

        // Cello: singt die Strophe, antwortet im Zwischenspiel und trägt das Ende.
        TrackDefinition cello = builder.Melody("Example_Track_Cello", InstrumentKind.Materia, "materia.solo-cello", "track-coral", -5.0);
        builder.Play(cello, verse, "0:1.5:D4 1.5:0.5:E4 2:2:F4 4:1.5:E4 5.5:0.5:D4 6:2:C4 8:1.5:D4 9.5:0.5:C4 10:2:Bb3 12:3:A3 15:1:C4"
            + " 16:1.5:Bb3 17.5:0.5:C4 18:2:D4 20:1.5:F4 21.5:0.5:E4 22:2:D4 24:1:D4 25:1:F4 26:2:G4 28:4:E4");
        builder.Play(cello, preChorus, "0:2:D4 2:2:G4 4:2:F4 6:2:Bb4 8:2:G4 10:2:C5 12:2:A4 14:2:C#5");
        builder.Play(cello, breakdown, "0:3:D4 3:1:F4 4:4:E4 8:3:A3 11:1:D4 12:4:F4 16:3:D4 19:1:F4 20:2:G4 22:2:E4 24:2:D4 26:2:Bb3 28:4:C#4");
        builder.Play(cello, outro, "0:3:F4 3:1:E4 4:4:D4 8:2:Bb3 10:2:G3 12:4:A3");

        // Refrain-Melodie: Holzflöte, im letzten Refrain von vier Bögen eine Oktave tiefer verdoppelt.
        const string anthem = "0:1.5:A4 1.5:0.5:D5 2:1.5:F5 3.5:0.5:E5 4:3:D5 7:1:F5 8:1.5:C5 9.5:0.5:F5 10:1.5:A5 11.5:0.5:G5 12:3:E5 15:1:C5"
            + " 16:1.5:A4 17.5:0.5:D5 18:1.5:F5 19.5:0.5:G5 20:1.5:F5 21.5:0.5:D5 22:2:Bb4 24:1:D5 25:1:G5 26:1:Bb5 27:1:G5 28:1.5:A5 29.5:0.5:G5 30:2:E5";
        TrackDefinition flute = builder.Melody("Example_Track_Flute", InstrumentKind.Materia, "materia.wood-flute", "track-green", -7.0);
        builder.Play(flute, chorus, anthem);
        builder.Play(flute, finalChorus, anthem);
        TrackDefinition bows = builder.Melody("Example_Track_Lead", InstrumentKind.Materia, "materia.string-section", "track-violet", -9.0);
        builder.Play(bows, finalChorus, anthem, -12);

        // Vibrafon: glitzert über dem Refrain und zwischen den Cello-Phrasen.
        TrackDefinition vibes = builder.Melody("Example_Track_Vibes", InstrumentKind.Materia, "materia.vibes", "track-blue", -10.0);
        builder.Play(vibes, 4, "2:2:A5 6:2:F5 10:2:D5 14:2:E5");
        builder.Arpeggio(vibes, chorus, breakdown, "....4-....3-..5-", 69, 0.7);
        builder.Play(vibes, breakdown, "2:2:F5 6:2:G5 10:1:A5 11:1:D5 14:2:F5 18:2:F5 22:2:G5 26:2:Bb5 30:2:A5");
        builder.Arpeggio(vibes, finalChorus, outro, "..3-..4-..5-..3-", 69, 0.74);
        builder.Play(vibes, outro, "2:2:A5 6:2:F5 10:2:D5 14:2:A5");

        // Fläche und Streicher: gestrichenes Glas, im Refrain dazu der Schwarm.
        TrackDefinition pad = builder.ChordTrack("Example_Track_Pad", InstrumentKind.Materia, "materia.glass-tide", "track-teal", -13.0, 60, ChordPattern.Sustain);
        TrackDefinition strings = builder.ChordTrack("Example_Track_Strings", InstrumentKind.Swarm, "swarm.great-strings", "track-blue", -13.0, 62, ChordPattern.Sustain);
        double chorusStart = builder.BarStart(chorus);
        strings.Clips.RemoveAll(clip => clip.StartBeat < chorusStart || (clip.StartBeat >= builder.BarStart(breakdown) && clip.StartBeat < builder.BarStart(finalChorus)));

        TrackDefinition bass = builder.Melody("Example_Track_Bass", InstrumentKind.Materia, "materia.upright", "track-green", -6.0);
        builder.Riff(bass, verse, preChorus, "R-----..F---R-..", 36, 0.76);
        builder.Riff(bass, preChorus, chorus, "R---R---R---O-F-", 36, 0.8);
        builder.Riff(bass, chorus, breakdown, "R-.R..O-R-.F..O-", 36, 0.86);
        builder.Riff(bass, breakdown + 4, finalChorus, "R-----......F---", 36, 0.74);
        builder.Riff(bass, finalChorus, outro, "R-.R..O-R-.F..O-", 36, 0.9);
        builder.Riff(bass, outro, end, "R---------------", 36, 0.72);

        // Fremdkörper im Zwischenspiel: Der Klang verlässt die wirkliche Welt.
        TrackDefinition alien = builder.Melody("Example_Track_Alien", InstrumentKind.Materia, "materia.liquid-steel", "track-violet", -12.0);
        builder.Arpeggio(alien, breakdown, breakdown + 4, "..0-....2-..1-..", 62, 0.7);
        builder.Arpeggio(alien, breakdown + 4, finalChorus, "0-..2-..1-..3-2-", 62, 0.76);

        // Glocke auf den Anfängen der großen Teile.
        TrackDefinition bell = builder.Melody("Example_Track_Bells", InstrumentKind.Materia, "materia.cathedral", "track-amber", -5.0);
        foreach (int bar in (int[])[0, chorus, breakdown, finalChorus, outro])
        {
            builder.Play(bell, bar, bar == breakdown ? "0:8:Bb3" : "0:8:D4");
        }

        // Gestimmte Felle: rollen unter der Strophe und treiben den Refrain.
        TrackDefinition skins = builder.Melody("Example_Track_Percussion", InstrumentKind.Materia, "materia.tuned-skins", "track-coral", -9.0);
        builder.Riff(skins, verse + 4, preChorus, "R.....F...R.....", 45, 0.66);
        builder.Riff(skins, preChorus, chorus, "R..F..R.R..F.RFO", 45, 0.74);
        builder.Riff(skins, chorus, breakdown, "R..R..F...R.O.F.", 45, 0.8);
        builder.Riff(skins, breakdown + 6, finalChorus, "R.F.R.F.R.F.RFOO", 45, 0.8);
        builder.Riff(skins, finalChorus, outro, "R..R..F.R.R.O.FO", 45, 0.86);

        TrackDefinition drums = builder.Melody("Example_Track_Drums", InstrumentKind.Pads, "pads.analog-classic", "track-grey", -13.0);
        builder.Drums(drums, preChorus, chorus, (Kick, "X.......X......."), (HatClosed, "..g...g...g...g."));
        builder.Drums(drums, preChorus + 3, chorus, (Snare, "........g.g.o.xx"));
        foreach (int start in (int[])[chorus, finalChorus])
        {
            builder.Drums(drums, start, start + 1, (Crash, "x..............."));
            builder.Drums(drums, start, start + 7, (Kick, "X.....x...X....."), (Snare, "....X.......X..g"), (HatClosed, "o.g.o.g.o.g.o.gg"));
            builder.Drums(drums, start + 7, start + 8, (Kick, "X.....x...X....."), (Snare, "....X.....g.o.xX"), (HatClosed, "o.g.o.g.o.g....."));
        }

        builder.Drums(drums, finalChorus - 1, finalChorus, (Snare, "........g.g.ooxx"));
        return builder.Finish();
    }

    // Fahrt eines Instrument-Reglers über die Takte.
    private static void automateInstrument(ExampleBuilder builder, TrackDefinition track, string macro, params (int Bar, double Value)[] points)
        => track.AutomationLanes.Add(new AutomationLaneDefinition
        {
            TargetKey = RoutingKeys.InstrumentMacro(macro),
            Points = [.. points.Select(point => new AutomationPoint { Beat = builder.BarStart(point.Bar), Value = point.Value })],
        });

    // ── Aggregatzustände: weiter Raum, die Körper bleiben nah ────────────────────────────────────────────────
    private static void produceMatter(SongProducer song)
    {
        song.Hall(78, 2.9, 28);
        song.Echo(6, 38, 5_000);
        TrackDefinition pluck = song.Track("Example_Track_Pluck");
        SongProducer.Chain(pluck, 5.5, clean(130, -2, 1));
        SongProducer.Sends(pluck, 0.2, 0.22);
        TrackDefinition cello = song.Track("Example_Track_Cello");
        SongProducer.Chain(cello, 0.5, clean(80, -2, 1, 5_000));
        SongProducer.Sends(cello, 0.32, 0.08);
        TrackDefinition flute = song.Track("Example_Track_Flute");
        SongProducer.Chain(flute, 1.0, clean(200, -1, 2));
        SongProducer.Sends(flute, 0.34, 0.18);
        TrackDefinition bows = song.Track("Example_Track_Lead");
        SongProducer.Chain(bows, 2.5, clean(140, -2, 2));
        SongProducer.Sends(bows, 0.34, 0.0);
        TrackDefinition vibes = song.Track("Example_Track_Vibes");
        SongProducer.Chain(vibes, 3.5, clean(250, -2, 2), Effect("tremolo", ("sync", 6), ("depth", 25), ("shape", 0), ("smooth", 60), ("stereo", 100)));
        SongProducer.Sends(vibes, 0.36, 0.3);
        TrackDefinition pad = song.Track("Example_Track_Pad");
        SongProducer.Chain(pad, 6.0, clean(180, -3, 0));
        TrackDefinition strings = song.Track("Example_Track_Strings");
        SongProducer.Chain(strings, 0.0, clean(160, -3, 2), widen(25, 4));
        SongProducer.Sends(strings, 0.3, 0.0);
        SongProducer.Chain(song.Track("Example_Track_Bass"), -1.0, bassChain(8, 2, -2));
        TrackDefinition alien = song.Track("Example_Track_Alien");
        SongProducer.Chain(alien, 6.5, clean(200, -2, 1));
        SongProducer.Sends(alien, 0.38, 0.35);
        TrackDefinition bell = song.Track("Example_Track_Bells");
        SongProducer.Chain(bell, 0.0, clean(70, -2, 1));
        SongProducer.Sends(bell, 0.45, 0.0);
        TrackDefinition skins = song.Track("Example_Track_Percussion");
        SongProducer.Chain(skins, 3.5, clean(60, -2, 2));
        SongProducer.Sends(skins, 0.24, 0.0);
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, 2.5, drumChain(2, 30, 3));
        SongProducer.Sends(drums, 0.18, 0.0);
        song.Master(-1, 4, 1, 9.0);
        song.Lift(1);
        song.BuildUps(35, 4, "chorus", noise: 12, wash: 50);
    }
}
