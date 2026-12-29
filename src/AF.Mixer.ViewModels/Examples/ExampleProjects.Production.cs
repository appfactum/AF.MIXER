using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>
/// Die Produktion der Beispielprojekte: Effektketten je Spur, Hall und Echo passend zum Stil, Fahrten über die Abschnitte
/// und die Kette der Summe. Leitlinien: Der Bass bekommt Obertöne, damit man ihn auch auf kleinen Boxen hört; Flächen
/// machen unten Platz und strahlen oben; Strophen sind trockener und schmaler als Refrains; Melodien bleiben weich.
/// </summary>
public static partial class ExampleProjects
{
    private static void produce(SongProducer song, ExampleProjectKind kind)
    {
        switch (kind)
        {
            case ExampleProjectKind.Electronic: produceElectronic(song); break;
            case ExampleProjectKind.LoFi: produceLoFi(song); break;
            case ExampleProjectKind.Funk: produceFunk(song); break;
            case ExampleProjectKind.Jazz: produceJazz(song); break;
            case ExampleProjectKind.SynthPop: produceSynthPop(song); break;
            case ExampleProjectKind.NewWave: produceNewWave(song); break;
            case ExampleProjectKind.Ballad: produceBallad(song); break;
            case ExampleProjectKind.TvTheme: produceTvTheme(song); break;
            case ExampleProjectKind.HiNrg: produceHiNrg(song); break;
            case ExampleProjectKind.SynthInstrumental: produceSynthInstrumental(song); break;
            case ExampleProjectKind.NightPop: produceNightPop(song); break;
            case ExampleProjectKind.Industrial: produceIndustrial(song); break;
            case ExampleProjectKind.Migration: produceMigration(song); break;
            case ExampleProjectKind.PianoBallad: producePianoBallad(song); break;
            case ExampleProjectKind.Waltz: produceWaltz(song); break;
            case ExampleProjectKind.Orbit: produceOrbit(song); break;
            case ExampleProjectKind.Matter: produceMatter(song); break;
            case ExampleProjectKind.Atlas: produceAtlas(song); break;
            case ExampleProjectKind.Observatory: produceObservatory(song); break;
            case ExampleProjectKind.SpectralColours: produceSpectralColours(song); break;
            case ExampleProjectKind.Clockwork: produceClockwork(song); break;
            case ExampleProjectKind.NightGarden: produceNightGarden(song); break;
            case ExampleProjectKind.Gravity: produceGravity(song); break;
            case ExampleProjectKind.Undertow: produceUndertow(song); break;
            case ExampleProjectKind.RedAlert: produceRedAlert(song); break;
            case ExampleProjectKind.SundayPorch: produceSundayPorch(song); break;
            case ExampleProjectKind.NightTrain: produceNightTrain(song); break;
            case ExampleProjectKind.Circuit: produceCircuit(song); break;
            case ExampleProjectKind.LastRound: produceLastRound(song); break;
            default: producePop(song); break;
        }
    }

    // ── Bausteine ───────────────────────────────────────────────────────────────────────────────────────────

    // Equalizer für eine Spur: unten aufräumen, Mulm bei 350 Hz senken, oben Glanz geben.
    private static EffectDefinition clean(double lowCut, double mudDecibels, double airDecibels, double airFrequency = 7_000)
        => Effect("eq", ("lowCut", lowCut), ("midFrequency", 350), ("midGain", mudDecibels), ("midQuality", 0.9), ("highFrequency", airFrequency), ("highGain", airDecibels));

    // Schlagzeug: Glanz, parallele Kompression (die Schläge bleiben, der Körper wächst) und etwas Band.
    private static EffectDefinition[] drumChain(double airDecibels, double parallelPercent, double drive = 4.0) =>
    [
        Effect("eq", ("lowCut", 32), ("lowFrequency", 60), ("lowGain", -2), ("midFrequency", 380), ("midGain", -3), ("highFrequency", 8_000), ("highGain", airDecibels)),
        Effect("compressor", ("threshold", -30), ("ratio", 5), ("attack", 12), ("release", 90), ("makeup", 10), ("mix", parallelPercent)),
        Effect("saturation", ("drive", drive), ("character", 0), ("output", -1)),
    ];

    // Bass: Röhren-Sättigung für Obertöne, danach Tiefen zügeln und Kontur geben, zuletzt gleichmäßig machen.
    private static EffectDefinition[] bassChain(double drive, double bodyDecibels, double lowDecibels = -4.0) =>
    [
        Effect("saturation", ("drive", drive), ("character", 1), ("tone", 2), ("output", -4)),
        Effect("eq", ("lowCut", 32), ("lowFrequency", 62), ("lowGain", lowDecibels), ("midFrequency", 750), ("midGain", bodyDecibels), ("midQuality", 0.6), ("highCut", 6_000)),
        Effect("compressor", ("threshold", -24), ("ratio", 4), ("attack", 20), ("release", 120), ("makeup", 4)),
    ];

    private static EffectDefinition widen(double mixPercent, double depth = 4.0, double rate = 0.45) => Effect("chorus", ("rate", rate), ("depth", depth), ("delay", 14), ("mix", mixPercent));

    private static EffectDefinition pump(double depthPercent, double release = 60) => Effect("pump", ("rate", 8), ("depth", depthPercent), ("release", release));

    private static EffectDefinition lowPass(double cutoff, double resonance = 15) => Effect("filter", ("type", 0), ("cutoff", cutoff), ("resonance", resonance));

    // Spielt wie von Hand: kleine Abweichungen in Zeit und Anschlag.
    private static void humanize(TrackDefinition track, double timingMilliseconds, double velocity)
        => track.Humanizer = new HumanizerDefinition { IsEnabled = true, TimingMilliseconds = timingMilliseconds, Velocity = velocity, Length = 0.1 };

    // ── Pop: offenes Klavier, breite Refrains, Echo-Würfe in den Refrain ────────────────────────────────────────
    private static void producePop(SongProducer song)
    {
        song.Hall(72, 2.2, 28);
        song.Echo(6, 32, 5_500);
        SongProducer.Chain(song.Track("Example_Track_Drums"), -3.2, drumChain(4, 45));
        SongProducer.Chain(song.Track("Example_Track_Bass"), -2.7, bassChain(16, 4));
        TrackDefinition piano = song.Track("Example_Track_Piano");
        EffectDefinition opening = lowPass(20_000, 5);
        SongProducer.Chain(piano, -0.7, Effect("saturation", ("drive", 7), ("character", 1), ("output", -2), ("mix", 60)), clean(120, -3, 5, 5_000), Effect("compressor", ("threshold", -24), ("ratio", 2.5), ("attack", 25), ("release", 140), ("makeup", 3)), opening);
        SongProducer.Sends(piano, 0.22, 0.05);
        song.Sweep(piano, opening, "cutoff", 0, 700, 9_000, 20_000);
        humanize(piano, 6, 0.15);
        TrackDefinition strings = song.Track("Example_Track_Strings");
        SongProducer.Chain(strings, 3.5, clean(260, -2, 5), widen(40));
        SongProducer.Sends(strings, 0.38, 0.0);
        TrackDefinition melody = song.Track("Example_Track_Melody");
        SongProducer.Before(melody, clean(190, -2, 3));
        SongProducer.Chain(melody, 2.1);
        SongProducer.Sends(melody, 0.26, 0.12);
        song.BySection(melody, RoutingKeys.Send(0), 0.32, 2, ("verse", 0.18), ("bridge", 0.5));
        song.EchoThrows(melody, 0.6, 2, "chorus", "bridge", "outro");
        song.Master(-2, 3, 3, 12.0);
        song.Lift(1.5);
        song.BuildUps(35, 4, "chorus", noise: 12);
    }

    // ── Elektronisch: pumpende Akkorde und Flächen, Chopper im Breakdown, Aufbau in den Drop ─────────────────────
    private static void produceElectronic(SongProducer song)
    {
        song.Hall(80, 3.0, 20);
        song.Echo(6, 45, 6_000);
        SongProducer.Chain(song.Track("Example_Track_Drums"), -2.5, drumChain(4, 40));
        TrackDefinition bass = song.Track("Example_Track_Bass");
        SongProducer.Chain(bass, -3.8, [.. bassChain(18, 5), pump(60, 45)]);
        TrackDefinition acid = song.Track("Example_Track_Acid");
        SongProducer.Chain(acid, 0.1, Effect("overdrive", ("drive", 16), ("character", 0), ("level", -5)), clean(110, -2, 2), pump(45));
        SongProducer.Sends(acid, 0.08, 0.25);
        TrackDefinition chords = song.Track("Example_Track_Chords");
        EffectDefinition chordFilter = lowPass(18_000, 30);
        EffectDefinition chordPump = pump(55);
        SongProducer.Chain(chords, 3.6, clean(200, -2, 3), chordFilter, widen(35), chordPump);
        song.Sweep(chords, chordFilter, "cutoff", 0, 350, 7_000, 18_000);
        TrackDefinition arp = song.Track("Example_Track_Arp");
        SongProducer.Chain(arp, 1.9, clean(250, -1, 3), Effect("phaser", ("rate", 0.15), ("depth", 60), ("center", 1_400), ("feedback", 45), ("mix", 40)));
        SongProducer.Sends(arp, 0.3, 0.4);
        TrackDefinition pad = song.Track("Example_Track_Pad");
        EffectDefinition chopper = Effect("tremolo", ("sync", 2), ("depth", 0), ("shape", 0), ("smooth", 25), ("stereo", 40));
        SongProducer.Chain(pad, 6.1, clean(180, -2, 4), chopper, widen(40, 5));
        song.BySection(pad, chopper, "depth", 0, 8, ("breakdown", 75));
        SongProducer.Sends(pad, 0.4, 0.0);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Chain(lead, 1.8, clean(250, -1, 2), widen(45, 6));
        song.EchoThrows(lead, 0.7, 4, "drop");
        song.Master(-2, 3, 4, 14.7);
        song.Lift(1.5);
        song.BuildUps(80, 8, "drop", noise: 30);
    }

    // ── Lo-Fi: Bandleiern, Plattenspieler-Filter im Intro, kleiner Raum ─────────────────────────────────────
    private static void produceLoFi(SongProducer song)
    {
        song.Room(0, 1.0, 14);
        song.Echo(8, 38, 3_000);
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, -4.4, Effect("compressor", ("threshold", -30), ("ratio", 5), ("attack", 10), ("release", 100), ("makeup", 10), ("mix", 55)), Effect("eq", ("lowCut", 35), ("midFrequency", 400), ("midGain", -3), ("highFrequency", 5_000), ("highGain", 4)));
        SongProducer.Sends(drums, 0.14, 0.0);
        TrackDefinition keys = song.Track("Example_Track_Keys");
        SongProducer.Chain(keys, 2.8, clean(110, -3, 5, 3_500), Effect("tremolo", ("sync", 8), ("depth", 28), ("shape", 0), ("smooth", 60), ("stereo", 100)));
        SongProducer.Sends(keys, 0.3, 0.06);
        SongProducer.Chain(song.Track("Example_Track_Bass"), -1.9, bassChain(20, 5, -5));
        TrackDefinition melody = song.Track("Example_Track_Melody");
        SongProducer.Chain(melody, 0.8, Effect("saturation", ("drive", 8), ("character", 0), ("output", -3)), clean(220, 0, -1, 5_000), widen(45, 7, 0.3));
        song.EchoThrows(melody, 0.75, 2, "chorus", "bridge", "outro");
        TrackDefinition flute = song.Track("Example_Track_Flute");
        SongProducer.Chain(flute, 1.2, Effect("saturation", ("drive", 10), ("character", 1), ("output", -4)), clean(250, 0, 2), widen(35));
        EffectDefinition vinyl = Effect("eq", ("lowCut", 20), ("highCut", 20_000));
        song.Master(-3, 4, 3, 15.6, 5);
        song.Lift(1);
        song.Project.MasterEffects.Insert(0, vinyl);
        muffleIntro(song, vinyl, 380, 2_600);
    }

    // ── Funk: Auto-Wah auf dem Clavinet, drehende Orgel, kompakte Bläser ───────────────────────────────────────
    private static void produceFunk(SongProducer song)
    {
        song.Room(0, 0.9, 12);
        song.Echo(4, 25, 4_500);
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, -3.1, drumChain(4, 45, 6));
        SongProducer.Sends(drums, 0.16, 0.0);
        humanize(drums, 4, 0.12);
        SongProducer.Chain(song.Track("Example_Track_Bass"), -3.3, bassChain(14, 5, -3));
        TrackDefinition clav = song.Track("Example_Track_Clav");
        SongProducer.Before(clav, Effect("wah", ("mode", 1), ("range", 0), ("pedal", 25), ("movement", 60), ("resonance", 45), ("mix", 70)), Effect("overdrive", ("drive", 10), ("character", 0), ("level", 0)));
        SongProducer.Chain(clav, 0.0, clean(170, -3, 5, 4_500));
        SongProducer.Sends(clav, 0.16, 0.05);
        TrackDefinition organ = song.Track("Example_Track_Organ");
        SongProducer.Chain(organ, 0.2, Effect("overdrive", ("drive", 12), ("character", 1), ("level", -4)), clean(180, -3, 4), widen(40, 3, 5.5));
        SongProducer.Sends(organ, 0.25, 0.0);
        TrackDefinition brass = song.Track("Example_Track_Brass");
        SongProducer.Chain(brass, 0.6, Effect("saturation", ("drive", 10), ("character", 1), ("tone", 3), ("output", -4)), clean(200, -4, 5, 4_000), Effect("compressor", ("threshold", -22), ("ratio", 3), ("attack", 15), ("release", 100), ("makeup", 3)), widen(42));
        song.EchoThrows(brass, 0.6, 2, "verse", "breakdown", "outro");
        song.Master(-1, 4, 3, 12.4);
        song.Lift(1);
    }

    // ── Jazz: ein echter Raum, Leslie-Schweben, keine sichtbare Technik ────────────────────────────────────────
    private static void produceJazz(SongProducer song)
    {
        song.Room(1, 1.7, 24);
        song.Echo(8, 18, 4_000);
        TrackDefinition organ = song.Track("Example_Track_Organ");
        SongProducer.Chain(organ, -4.7, Effect("overdrive", ("drive", 7), ("character", 0), ("level", 1)), clean(140, -2, 3, 4_000), widen(35, 2.5, 5.8));
        song.BySection(organ, organ.Effects[^1], "rate", 0.9, 4, ("chorus", 5.8), ("outro", 5.8));
        TrackDefinition vibes = song.Track("Example_Track_Vibes");
        SongProducer.Chain(vibes, 0.3, clean(240, 0, 1), Effect("tremolo", ("sync", 8), ("depth", 35), ("shape", 0), ("smooth", 70), ("stereo", 100)));
        SongProducer.Sends(vibes, 0.38, 0.1);
        TrackDefinition piano = song.Track("Example_Track_Piano");
        SongProducer.Chain(piano, 3.3, Effect("saturation", ("drive", 8), ("character", 1), ("output", -2), ("mix", 60)), clean(130, -4, 7, 3_000));
        SongProducer.Sends(piano, 0.3, 0.0);
        humanize(piano, 9, 0.2);
        SongProducer.Chain(song.Track("Example_Track_Bass"), -3.6, bassChain(12, 4, -4));
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, -0.8, drumChain(1, 30, 2));
        SongProducer.Sends(drums, 0.22, 0.0);
        humanize(drums, 6, 0.15);
        song.Master(-2, 2, 0, 12.4, 2);
        song.Lift(0.5);
    }

    // ── Synthpop: Chorus überall, Pumpen im Refrain, große Würfe ──────────────────────────────────────────────
    private static void produceSynthPop(SongProducer song)
    {
        song.Hall(76, 2.6, 30);
        song.Echo(6, 40, 6_000);
        SongProducer.Chain(song.Track("Example_Track_DrumMachine"), -3.0, drumChain(4, 45));
        SongProducer.Chain(song.GatedRoom, 0.9, clean(150, -2, 2));
        SongProducer.Chain(song.Track("Example_Track_Bass"), -5.5, bassChain(16, 5));
        TrackDefinition riff = song.Track("Example_Track_Riff");
        SongProducer.Chain(riff, 5.1, Effect("saturation", ("drive", 7), ("character", 1), ("output", -3)), clean(180, -3, 4), widen(45, 4));
        SongProducer.Sends(riff, 0.3, 0.12);
        TrackDefinition pad = song.Track("Example_Track_Pad");
        EffectDefinition padFilter = lowPass(12_000, 12);
        EffectDefinition padPump = pump(0);
        SongProducer.Chain(pad, 4.4, clean(190, -2, 5, 5_000), padFilter, Effect("phaser", ("rate", 0.12), ("depth", 60), ("center", 1_100), ("feedback", 35), ("mix", 40)), padPump);
        song.BySection(pad, padFilter, "cutoff", 12_000, 4, ("verse", 2_200), ("intro", 3_500));
        song.BySection(pad, padPump, "depth", 0, 0.5, ("chorus", 55));
        SongProducer.Sends(pad, 0.36, 0.0);
        TrackDefinition stabs = song.Track("Example_Track_Stabs");
        SongProducer.Chain(stabs, 3.5, clean(200, -3, 4, 5_000), widen(35));
        SongProducer.Sends(stabs, 0.25, 0.18);
        TrackDefinition melody = song.Track("Example_Track_Melody");
        SongProducer.Before(melody, clean(200, -3, 3, 4_000), Effect("compressor", ("threshold", -30), ("ratio", 4), ("attack", 8), ("release", 120), ("makeup", 5)));
        SongProducer.Chain(melody, 2.2, widen(30, 3));
        song.EchoThrows(melody, 0.6, 2, "chorus", "breakdown", "outro");
        song.Master(-2, 3, 4, 17.2);
        song.Lift(1.5);
        song.BuildUps(45, 4, "chorus", noise: 18);
    }

    // ── New Wave: Gitarre durch einen Clean-Amp, kühler Hall, federnder Bass ──────────────────────────────────
    private static void produceNewWave(SongProducer song)
    {
        song.Hall(68, 2.4, 35);
        song.Echo(5, 42, 5_000);
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, -5.0, drumChain(2, 50, 6));
        SongProducer.Sends(drums, 0.12, 0.0);
        SongProducer.Chain(song.Track("Example_Track_Bass"), -4.2, [.. bassChain(16, 5), widen(22, 3)]);
        TrackDefinition guitar = song.Track("Example_Track_Guitar");
        SongProducer.Before(guitar, Effect("amp", ("model", 0), ("gain", 30), ("treble", 3), ("presence", 60), ("cabinet", 1), ("room", 20), ("master", 0)), Effect("eq", ("lowCut", 140), ("highFrequency", 4_000), ("highGain", 4)));
        SongProducer.Chain(guitar, -0.4, widen(40, 5));
        SongProducer.Sends(guitar, 0.26, 0.1);
        TrackDefinition strings = song.Track("Example_Track_Strings");
        EffectDefinition stringFilter = lowPass(12_000, 10);
        SongProducer.Chain(strings, 4.6, clean(200, -3, 5, 5_000), stringFilter, widen(40, 5));
        song.BySection(strings, stringFilter, "cutoff", 12_000, 6, ("intro", 2_500), ("verse", 3_000), ("breakdown", 2_000));
        SongProducer.Sends(strings, 0.4, 0.0);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Chain(lead, 3.6, Effect("saturation", ("drive", 12), ("character", 1), ("tone", 3), ("output", -5)), clean(170, -3, 3, 4_000), widen(30, 3));
        song.EchoThrows(lead, 0.6, 2, "chorus", "breakdown", "outro");
        song.Master(-2, 3, 3, 14.9);
        song.Lift(1.5);
    }

    // ── Ballade: riesiger Saal, schwebendes E-Piano, Refrains gehen auf ───────────────────────────────────────
    private static void produceBallad(SongProducer song)
    {
        song.Room(1, 3.0, 38);
        song.Echo(8, 35, 4_500);
        TrackDefinition keys = song.Track("Example_Track_Keys");
        SongProducer.Before(keys, clean(130, -3, 5, 5_000));
        SongProducer.Chain(keys, 2.1, Effect("tremolo", ("sync", 10), ("depth", 25), ("shape", 0), ("smooth", 80), ("stereo", 100)));
        SongProducer.Chain(song.Track("Example_Track_Bass"), -4.4, bassChain(14, 5, -4));
        TrackDefinition strings = song.Track("Example_Track_Strings");
        EffectDefinition stringFilter = lowPass(14_000, 5);
        SongProducer.Chain(strings, 4.3, clean(200, -3, 5), stringFilter, widen(35, 5));
        song.BySection(strings, stringFilter, "cutoff", 14_000, 8, ("intro", 2_800), ("verse", 3_200), ("outro", 4_000));
        SongProducer.Sends(strings, 0.42, 0.0);
        TrackDefinition drums = song.Track("Example_Track_DrumMachine");
        SongProducer.Chain(drums, -2.8, drumChain(3, 40));
        SongProducer.Sends(drums, 0.12, 0.0);
        TrackDefinition melody = song.Track("Example_Track_Melody");
        SongProducer.Before(melody, clean(220, -2, 2), widen(40, 4));
        SongProducer.Chain(melody, 1.8);
        TrackDefinition sax = song.Track("Example_Track_Sax");
        SongProducer.Chain(sax, -1.4, clean(180, -2, 2), Effect("compressor", ("threshold", -28), ("ratio", 3), ("attack", 15), ("release", 150), ("makeup", 4)), widen(18, 2));
        SongProducer.Sends(sax, 0.42, 0.18);
        song.Master(-1, 3, 2, 11.6);
        song.Lift(1.5);
    }

    // ── TV-Thema: treibender Sequenzbass, Phaser-Fläche, Würfe auf dem Sync-Lead ───────────────────────────────
    private static void produceTvTheme(SongProducer song)
    {
        song.Hall(74, 2.3, 28);
        song.Echo(6, 38, 6_000);
        SongProducer.Chain(song.Track("Example_Track_DrumMachine"), -2.3, drumChain(4, 45));
        SongProducer.Chain(song.GatedRoom, 0.8, clean(140, -2, 2));
        TrackDefinition bass = song.Track("Example_Track_Bass");
        EffectDefinition bassFilter = lowPass(5_000, 28);
        SongProducer.Chain(bass, -4.7, [.. bassChain(18, 5), bassFilter]);
        song.Sweep(bass, bassFilter, "cutoff", 0, 260, 3_500, 5_000);
        SongProducer.Sends(bass, 0.0, 0.08);
        TrackDefinition pad = song.Track("Example_Track_Pad");
        SongProducer.Before(pad, clean(180, -3, 5, 5_000));
        SongProducer.Chain(pad, 4.3, widen(40, 5));
        SongProducer.Sends(pad, 0.4, 0.0);
        TrackDefinition stabs = song.Track("Example_Track_Stabs");
        SongProducer.Chain(stabs, 2.7, Effect("saturation", ("drive", 8), ("character", 1), ("output", -3)), clean(150, -3, 3), widen(35));
        SongProducer.Sends(stabs, 0.28, 0.14);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Before(lead, clean(190, -2, 3, 4_500), widen(48, 4));
        SongProducer.Chain(lead, 2.6);
        SongProducer.Sends(lead, 0.28, 0.05);
        song.EchoThrows(lead, 0.6, 2, "verse", "bridge", "outro");
        song.Master(-2, 3, 4, 12.4);
        song.Lift(1.2);
        song.BuildUps(50, 4, "chorus", noise: 20);
    }

    // ── Hi-NRG: alles atmet mit der Kick, Aufbau vor jedem Refrain ──────────────────────────────────────────────
    private static void produceHiNrg(SongProducer song)
    {
        song.Hall(74, 2.0, 22);
        song.Echo(4, 40, 6_500);
        SongProducer.Chain(song.Track("Example_Track_DrumMachine"), -1.6, drumChain(5, 45));
        SongProducer.Chain(song.GatedRoom, 1.0, clean(150, -2, 1));
        TrackDefinition bass = song.Track("Example_Track_Bass");
        SongProducer.Chain(bass, -4.7, [.. bassChain(20, 6), pump(45, 40)]);
        TrackDefinition hits = song.Track("Example_Track_Hits");
        SongProducer.Chain(hits, 1.3, clean(90, -2, 4, 5_000), Effect("saturation", ("drive", 6), ("character", 0), ("output", -2)), widen(30));
        SongProducer.Sends(hits, 0.4, 0.2);
        TrackDefinition stabs = song.Track("Example_Track_Stabs");
        SongProducer.Chain(stabs, 2.1, clean(200, -2, 4, 5_000), widen(35));
        SongProducer.Sends(stabs, 0.22, 0.2);
        TrackDefinition strings = song.Track("Example_Track_Strings");
        SongProducer.Chain(strings, 5.7, clean(250, -2, 4), Effect("phaser", ("rate", 0.18), ("depth", 55), ("center", 1_500), ("feedback", 30), ("mix", 35)), pump(60, 55));
        SongProducer.Sends(strings, 0.35, 0.0);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Before(lead, clean(180, -3, 4, 4_500), widen(40, 4));
        SongProducer.Chain(lead, 3.9);
        song.EchoThrows(lead, 0.6, 2, "verse", "breakdown", "outro");
        song.Master(-2, 3, 4, 13.1);
        song.Lift(1.5);
        song.BuildUps(65, 8, "chorus", noise: 28);
    }

    // ── Synth-Instrumental: wenige Spuren, jede mit eigenem Raum ──────────────────────────────────────────────
    private static void produceSynthInstrumental(SongProducer song)
    {
        song.Hall(66, 2.0, 30);
        song.Echo(6, 42, 5_500);
        TrackDefinition drums = song.Track("Example_Track_DrumMachine");
        SongProducer.Chain(drums, -3.6, drumChain(3, 45));
        SongProducer.Sends(drums, 0.08, 0.0);
        SongProducer.Chain(song.Track("Example_Track_Bass"), -5.5, bassChain(16, 5));
        TrackDefinition pad = song.Track("Example_Track_Pad");
        EffectDefinition padFilter = lowPass(10_000, 15);
        SongProducer.Chain(pad, 3.9, clean(200, -2, 1), padFilter, widen(45, 6));
        song.BySection(pad, padFilter, "cutoff", 10_000, 6, ("intro", 1_800), ("verse", 3_000), ("outro", 2_500));
        SongProducer.Sends(pad, 0.4, 0.0);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Before(lead, Effect("saturation", ("drive", 7), ("character", 1), ("output", -3)), clean(160, -3, 4, 4_500), widen(35, 3));
        SongProducer.Chain(lead, 4.7);
        SongProducer.Sends(lead, 0.24, 0.12);
        song.EchoThrows(lead, 0.7, 1.5, "chorus", "bridge", "verse", "outro");
        TrackDefinition marimba = song.Track("Example_Track_Marimba");
        SongProducer.Chain(marimba, 0.5, clean(200, 0, 4, 3_500), widen(20, 2));
        SongProducer.Sends(marimba, 0.34, 0.25);
        song.Master(-2, 2, 3, 15.0);
        song.Lift(1);
    }

    // ── Nacht-Pop: dunkler Hall, breiter Chor, Clavinet mit Phaser ───────────────────────────────────────────
    private static void produceNightPop(SongProducer song)
    {
        song.Hall(80, 2.8, 34);
        song.Echo(6, 40, 5_000);
        SongProducer.Chain(song.Track("Example_Track_DrumMachine"), -2.6, drumChain(3, 45));
        SongProducer.Chain(song.GatedRoom, 0.8, clean(140, -2, 1));
        SongProducer.Chain(song.Track("Example_Track_Bass"), -5.2, bassChain(16, 5));
        TrackDefinition riff = song.Track("Example_Track_Riff");
        SongProducer.Before(riff, Effect("overdrive", ("drive", 9), ("character", 0), ("level", 0)), clean(170, -2, 5, 4_000), Effect("phaser", ("rate", 0.25), ("depth", 60), ("center", 1_200), ("feedback", 40), ("mix", 40)));
        SongProducer.Chain(riff, -4.1);
        SongProducer.Sends(riff, 0.18, 0.1);
        TrackDefinition strings = song.Track("Example_Track_Strings");
        EffectDefinition stringFilter = lowPass(12_000, 8);
        SongProducer.Chain(strings, 3.5, clean(210, -2, 4), stringFilter, widen(35, 5));
        song.BySection(strings, stringFilter, "cutoff", 12_000, 4, ("intro", 2_200), ("verse", 2_600), ("breakdown", 3_500));
        TrackDefinition choir = song.Track("Example_Track_Choir");
        SongProducer.Chain(choir, 3.5, clean(180, -2, 4, 5_000), widen(35, 4));
        SongProducer.Sends(choir, 0.45, 0.0);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Chain(lead, 0.9, clean(200, -4, 3, 4_000), Effect("compressor", ("threshold", -30), ("ratio", 4), ("attack", 8), ("release", 120), ("makeup", 6)), widen(28, 3));
        song.EchoThrows(lead, 0.6, 2, "chorus", "breakdown", "outro");
        song.Master(-2, 3, 3, 13.5);
        song.Lift(1.5);
        song.BuildUps(35, 4, "chorus", noise: 12);
    }

    // ── Industrial: Verzerrer, Amp und enger Metallraum ─────────────────────────────────────────────────────
    private static void produceIndustrial(SongProducer song)
    {
        song.Room(2, 1.6, 12);
        song.Echo(3, 48, 3_800);
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, -5.9, drumChain(5, 60, 12));
        SongProducer.Sends(drums, 0.2, 0.0);
        TrackDefinition bass = song.Track("Example_Track_Bass");
        SongProducer.Chain(bass, -1.5, Effect("distortion", ("gain", 22), ("diode", 0), ("tone", -2), ("level", -10), ("lows", 80), ("mix", 45)), Effect("eq", ("lowCut", 34), ("lowFrequency", 62), ("lowGain", -3), ("midFrequency", 900), ("midGain", 3), ("highCut", 5_500)), Effect("compressor", ("threshold", -24), ("ratio", 4), ("attack", 15), ("release", 110), ("makeup", 3)));
        TrackDefinition riff = song.Track("Example_Track_Riff");
        SongProducer.Before(riff, Effect("amp", ("model", 2), ("gain", 48), ("mid", 2), ("presence", 45), ("cabinet", 2), ("room", 20), ("master", -6)), clean(120, -2, 2, 4_000));
        SongProducer.Chain(riff, -6.2, widen(45, 4));
        SongProducer.Sends(riff, 0.18, 0.0);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Chain(lead, 3.3, Effect("phaser", ("rate", 0.3), ("depth", 70), ("center", 900), ("feedback", 55), ("mix", 45)), clean(200, 0, -1, 4_000), widen(25, 3));
        song.EchoThrows(lead, 0.7, 1, "verse", "breakdown", "outro");
        TrackDefinition drone = song.Track("Example_Track_Drone");
        SongProducer.Chain(drone, 0.8, Effect("saturation", ("drive", 22), ("character", 2), ("output", -6)), Effect("filter", ("type", 0), ("cutoff", 1_200), ("resonance", 40), ("lfoDepth", 45), ("lfoRate", 11)), clean(60, -2, 0), widen(50, 7, 0.2));
        SongProducer.Sends(drone, 0.4, 0.0);
        TrackDefinition stabs = song.Track("Example_Track_Stabs");
        SongProducer.Chain(stabs, 2.1, clean(130, -2, 1), widen(40, 5));
        SongProducer.Sends(stabs, 0.3, 0.2);
        song.Master(-2, 4, 4, 15.4, 6);
        song.Lift(1);
        song.BuildUps(55, 4, "chorus", noise: 30);
    }

    // ── Zugvögel: weite Landschaft, Schwärme schimmern, das Schlagzeug kommt aus der Ferne ───────────────────────
    private static void produceMigration(SongProducer song)
    {
        song.Room(3, 3.8, 40);
        song.Echo(8, 40, 5_000);
        TrackDefinition piano = song.Track("Example_Track_Piano");
        SongProducer.Chain(piano, 2.6, Effect("saturation", ("drive", 9), ("character", 1), ("output", -2), ("mix", 60)), clean(120, -4, 7, 3_000));
        SongProducer.Sends(piano, 0.4, 0.14);
        humanize(piano, 8, 0.15);
        TrackDefinition flock = song.Track("Example_Track_Swarm");
        SongProducer.Chain(flock, 3.7, clean(150, -2, 4), Effect("phaser", ("rate", 0.08), ("depth", 55), ("center", 1_600), ("feedback", 25), ("mix", 30)));
        SongProducer.Sends(flock, 0.3, 0.0);
        TrackDefinition strings = song.Track("Example_Track_Strings");
        SongProducer.Chain(strings, 2.0, clean(170, -2, 3));
        SongProducer.Sends(strings, 0.32, 0.12);
        TrackDefinition choir = song.Track("Example_Track_Choir");
        SongProducer.Chain(choir, 2.9, clean(170, -2, 3), widen(25, 4));
        SongProducer.Sends(choir, 0.35, 0.0);
        TrackDefinition brass = song.Track("Example_Track_Brass");
        SongProducer.Chain(brass, 1.3, Effect("saturation", ("drive", 7), ("character", 1), ("output", -3)), clean(90, -2, 1));
        SongProducer.Sends(brass, 0.3, 0.0);
        TrackDefinition lead = song.Track("Example_Track_Lead");
        SongProducer.Chain(lead, 1.0, clean(200, 0, -2, 5_000), widen(20, 3));
        SongProducer.Sends(lead, 0.35, 0.12);
        SongProducer.Chain(song.Track("Example_Track_Bass"), -0.1, bassChain(20, 5, -4));
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, -1.4, drumChain(3, 45, 7));
        SongProducer.Sends(drums, 0.28, 0.0);
        song.Master(-3, 1, 2, 8.2);
        song.BuildUps(40, 4, "chorus", noise: 15, wash: 60);
    }

    // ── Klavierballade: Flügel im Saal, Streicher öffnen sich im Refrain ──────────────────────────────────────
    private static void producePianoBallad(SongProducer song)
    {
        song.Room(1, 2.8, 32);
        song.Echo(8, 30, 4_000);
        TrackDefinition piano = song.Track("Example_Track_Piano");
        SongProducer.Chain(piano, 1.1, Effect("saturation", ("drive", 8), ("character", 1), ("output", -2), ("mix", 55)), clean(90, -4, 8, 3_000), Effect("compressor", ("threshold", -26), ("ratio", 2), ("attack", 30), ("release", 200), ("makeup", 2)));
        SongProducer.Sends(piano, 0.34, 0.0);
        humanize(piano, 9, 0.18);
        TrackDefinition horn = song.Track("Example_Track_Melody");
        SongProducer.Chain(horn, 3.2, Effect("saturation", ("drive", 9), ("character", 1), ("tone", 2), ("output", -4)), clean(170, -3, 4, 3_500), widen(22, 3));
        SongProducer.Sends(horn, 0.42, 0.12);
        TrackDefinition strings = song.Track("Example_Track_Strings");
        EffectDefinition stringFilter = lowPass(14_000, 5);
        SongProducer.Chain(strings, 4.1, clean(140, -3, 6, 5_000), stringFilter, widen(25, 4));
        song.BySection(strings, stringFilter, "cutoff", 14_000, 8, ("intro", 2_500), ("verse", 3_000), ("outro", 3_500));
        SongProducer.Sends(strings, 0.35, 0.0);
        SongProducer.Chain(song.Track("Example_Track_Bass"), -3.5, bassChain(12, 4, -3));
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, -3.4, drumChain(3, 45, 3));
        SongProducer.Sends(drums, 0.3, 0.0);
        song.Master(-1, 4, 0, 11.6, 3);
        song.Lift(1);
    }

    // ── Walzer: Bandecho auf der Flöte, schwebendes E-Piano, warmer Raum ─────────────────────────────────────
    private static void produceWaltz(SongProducer song)
    {
        song.Room(1, 2.4, 28);
        song.Echo(8, 36, 3_600);
        TrackDefinition keys = song.Track("Example_Track_Keys");
        SongProducer.Chain(keys, 1.5, Effect("saturation", ("drive", 7), ("character", 0), ("output", -2)), clean(110, -4, 3, 4_000), Effect("tremolo", ("sync", 8), ("depth", 32), ("shape", 0), ("smooth", 70), ("stereo", 100)));
        humanize(keys, 9, 0.18);
        TrackDefinition flute = song.Track("Example_Track_Flute");
        SongProducer.Chain(flute, 3.7, Effect("saturation", ("drive", 12), ("character", 1), ("output", -5)), Effect("eq", ("lowCut", 230), ("midFrequency", 850), ("midGain", -3), ("highFrequency", 3_500), ("highGain", 4)), widen(28, 3));
        SongProducer.Sends(flute, 0.4, 0.16);
        song.EchoThrows(flute, 0.5, 2, "chorus", "breakdown", "outro");
        TrackDefinition pad = song.Track("Example_Track_Pad");
        SongProducer.Chain(pad, 5.7, clean(120, -2, 7, 4_000), Effect("phaser", ("rate", 0.1), ("depth", 50), ("center", 900), ("feedback", 20), ("mix", 30)));
        SongProducer.Sends(pad, 0.35, 0.0);
        TrackDefinition organ = song.Track("Example_Track_Organ");
        SongProducer.Chain(organ, 3.3, clean(170, -3, 3, 3_500), widen(40, 2.5, 4.5));
        SongProducer.Chain(song.Track("Example_Track_Bass"), -3.7, bassChain(12, 4, -3));
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, -3.8, drumChain(2, 35, 2));
        SongProducer.Sends(drums, 0.24, 0.0);
        song.Master(-1, 4, 0, 12.2, 3);
        song.Lift(1);
    }

    // ── Umlaufbahnen: Echos kreisen, Fläche und Streicher atmen im Takt ───────────────────────────────────────
    private static void produceOrbit(SongProducer song)
    {
        song.Hall(82, 3.4, 25);
        song.Echo(6, 48, 5_500);
        TrackDefinition pad = song.Track("Example_Track_Pad");
        EffectDefinition padPump = pump(0, 65);
        SongProducer.Chain(pad, 4.1, clean(200, -2, 2), Effect("phaser", ("rate", 0.1), ("depth", 60), ("center", 1_300), ("feedback", 35), ("mix", 35)), padPump);
        song.BySection(pad, padPump, "depth", 0, 2, ("chorus", 65), ("prechorus", 35));
        TrackDefinition drums = song.Track("Example_Track_Drums");
        SongProducer.Chain(drums, -4.0, drumChain(6, 45, 6));
        SongProducer.Sends(drums, 0.08, 0.05);
        SongProducer.Chain(song.Track("Example_Track_Bass"), -1.8, bassChain(20, 6, -4));
        TrackDefinition pluck = song.Track("Example_Track_Pluck");
        SongProducer.Chain(pluck, 3.7, Effect("saturation", ("drive", 6), ("character", 1), ("output", -2)), clean(150, -3, 5, 4_500), widen(25, 3));
        SongProducer.Sends(pluck, 0.25, 0.3);
        TrackDefinition bells = song.Track("Example_Track_Bells");
        SongProducer.Chain(bells, 1.6, clean(200, -2, 6, 3_500), Effect("tremolo", ("sync", 6), ("depth", 30), ("shape", 0), ("smooth", 60), ("stereo", 100)));
        SongProducer.Sends(bells, 0.42, 0.3);
        TrackDefinition strings = song.Track("Example_Track_Strings");
        SongProducer.Chain(strings, 3.6, clean(150, -2, 4), widen(25, 4));
        SongProducer.Sends(strings, 0.35, 0.0);
        song.Master(-2, 0, 3, 11.0);
        song.Lift(1.5);
        song.BuildUps(55, 8, "chorus", noise: 20, wash: 60);
    }

    // Das Intro klingt wie aus einem kleinen Lautsprecher; zum ersten Takt der Strophe geht das Bild auf.
    private static void muffleIntro(SongProducer song, EffectDefinition equalizer, double lowCut, double highCut)
    {
        double opening = song.Project.Sections[1].StartBeat;
        foreach ((string parameter, double narrow, double open) in (ReadOnlySpan<(string, double, double)>)[("lowCut", lowCut, 20.0), ("highCut", highCut, 20_000.0)])
        {
            song.Project.MasterAutomation.Add(new AutomationLaneDefinition
            {
                TargetKey = RoutingKeys.EffectParameter(equalizer.Identifier, parameter),
                Points =
                [
                    new AutomationPoint { Beat = 0.0, Value = narrow },
                    new AutomationPoint { Beat = opening - 0.25, Value = narrow },
                    new AutomationPoint { Beat = opening, Value = open },
                ],
            });
        }
    }
}
