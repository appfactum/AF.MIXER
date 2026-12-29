using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Sechster Film: alle Effekte, je ein Take – acht Schläge ohne, dann mit Effekt, dann ein Regler in Bewegung.</summary>
public sealed class EffectFilmScenes(MainViewModel main, IFilmAudio audio)
{
    private const double TakeBeats = 24.0;
    private static readonly int[] s_am = [57, 60, 64];
    private static readonly int[] s_f = [53, 57, 60];
    private static readonly int[] s_c = [55, 60, 64];
    private static readonly int[] s_g = [55, 59, 62];
    private static readonly int[] s_dm = [57, 62, 65];
    private static readonly int[] s_em = [55, 59, 64];

    // Höhe des Bereichs, bei der die Karte ohne Rollbalken und ohne Leerraum passt.
    internal static readonly Dictionary<string, double> s_docks = new() { ["amp"] = 644, ["arp"] = 403, ["buildup"] = 508, ["chorus"] = 508, ["compressor"] = 540, ["convolution"] = 540, ["deesser"] = 448, ["delay"] = 572, ["distortion"] = 540, ["eq"] = 500, ["filter"] = 500, ["gate"] = 524, ["groove"] = 371, ["humanizer"] = 339, ["keylock"] = 487, ["limiter"] = 436, ["midifx"] = 487, ["multiband"] = 580, ["overdrive"] = 468, ["phaser"] = 508, ["pump"] = 468, ["reverb"] = 508, ["saturation"] = 468, ["tremolo"] = 532, ["tuner"] = 448, ["wah"] = 532, ["vocoder"] = 600 };

    /// <summary>Richtet die Szene ein.</summary>
    public FilmScript Create(string scene)
    {
        FilmPointer.Card = null;
        return scene switch
        {
            "e_open" => song(32.0, 16.0),
            "e_outro" => song(32.0, 0.0),
            "e_midifx" or "e_keylock" or "e_arp" or "e_humanizer" or "e_groove" => midiTake(scene[2..]),
            _ => take(scene[2..]),
        };
    }

    private FilmScript take(string kind)
    {
        EffectTour tour = new(main, audio, TakeBeats);
        string shown = "Take";
        double dock = s_docks[kind];
        tour.Switch(8.0, kind);
        switch (kind)
        {
            case "eq":
                drumsAndPiano(tour);
                tour.Master("eq", ("lowCut", 400), ("highCut", 3_200), ("midFrequency", 1_500), ("midGain", 6), ("midQuality", 1.4));
                shown = string.Empty;
                say(tour, "The full band", "Only the middle is left, like on a telephone", "The mid band travels up and down");
                tour.DragBand(16.0, 22.5, 1_500, 350, 6_000, 700);
                break;
            case "filter":
                EffectTour.Effect(saw(tour, "saw.chords.soft", -9.0, s_am, s_f).Effects, kind, false, ("type", 0), ("cutoff", 260), ("resonance", 55), ("lfoRate", 5));
                say(tour, "Bright synth chords", "The low-pass takes the highs away, then opens up", "Its LFO makes the sound wobble in time");
                tour.Turn(10.0, 14.6, kind, "cutoff", 260, 3_000);
                tour.Turn(16.6, 19.0, kind, "lfoDepth", 0, 80);
                break;
            case "wah":
                EffectTour.Effect(clav(tour).Effects, kind, false, ("mode", 1), ("range", 1), ("pedal", 25), ("movement", 45), ("resonance", 45));
                say(tour, "A dry clavinet", "The wah opens with every note you hit", "More movement, more quack");
                tour.Turn(16.0, 19.0, kind, "movement", 45, 90);
                break;
            case "compressor":
                EffectTour.Effect(drums(tour, "pads.acoustic-vintage-funk", -6.0).Effects, kind, false, ("threshold", -22), ("ratio", 5), ("attack", 0.2), ("release", 90), ("makeup", 6));
                say(tour, "Loud hits, quiet details", "The body of every hit comes forward", "Lower threshold, more make-up: quiet parts right up front");
                shown = "Drums";
                tour.Turn(14.4, 16.6, kind, "threshold", -22, -34);
                tour.Turn(18.4, 20.6, kind, "makeup", 6, 13);
                break;
            case "multiband":
                drumsAndPiano(tour, 5.0);
                tour.Master("multiband", ("lowThreshold", -24), ("midThreshold", -26), ("highThreshold", -30), ("ratio", 4), ("attack", 10), ("release", 150), ("lowGain", 3), ("midGain", 3), ("highGain", 5));
                shown = string.Empty;
                say(tour, "Drums, bass and piano", "Lows, mids and highs are compressed separately", "Now only the lows are pressed down");
                tour.Turn(16.0, 20.0, kind, "lowThreshold", -24, -50);
                break;
            case "limiter":
                drumsAndPiano(tour);
                tour.Master("limiter", ("inputGain", 0), ("ceiling", -3.0), ("release", 60));
                shown = string.Empty;
                say(tour, "A mix with room to spare", "The ceiling is set, nothing gets past it", "Louder and louder, but never above the ceiling");
                tour.Turn(15.0, 21.0, kind, "inputGain", 0, 14);
                break;
            case "gate":
                TrackDefinition snare = tour.Drums("pads.pop-synth", -8.0, (36, "x.......x......."), (38, "....X.......X..."));
                EffectTour.Effect(snare.Effects, "reverb", true, ("size", 85), ("decay", 2.6), ("damping", 25), ("preDelay", 0), ("mix", 60));
                EffectTour.Effect(snare.Effects, kind, false, ("threshold", -20), ("range", -80), ("attack", 0.1), ("hold", 90), ("release", 30));
                say(tour, "Drums with a long reverb", "The gate cuts the tail: the famous 80s snare", "A longer release lets it breathe again");
                shown = "Drums";
                tour.Turn(16.0, 20.0, kind, "release", 30, 700);
                break;
            case "deesser":
                TrackDefinition hats = tour.Drums("pads.house-chicago", -5.0, (36, "o.......o......."), (42, "XxXxXxXxXxXxXxXx"), (46, "..X...X...X...X."));
                EffectTour.Effect(hats.Effects, kind, false, ("frequency", 5_500), ("threshold", -45), ("range", 9));
                say(tour, "Sharp, hissing hi-hats", "Hiss is turned down whenever it gets too loud", "Made for voices, handy for cymbals too");
                shown = "Drums";
                tour.Turn(16.0, 20.0, kind, "range", 9, 20);
                break;
            case "pump":
                EffectTour.Effect(saw(tour, "saw.pad.warm", -9.0, s_am, s_f).Effects, kind, false, ("rate", 8), ("depth", 70), ("release", 40));
                tour.Drums("pads.house-deep", -11.0, (36, "X..."));
                say(tour, "A pad, straight through", "It ducks on every beat, with no sidechain to set up", "Release decides how slowly it swells back");
                tour.Turn(16.0, 20.0, kind, "release", 40, 100);
                break;
            case "saturation":
                EffectTour.Effect(bass(tour, "mono.round-bass", -6.0).Effects, kind, false, ("drive", 14), ("character", 1), ("output", -5));
                say(tour, "A round, soft bass", "New overtones: warm like tape", "More drive, more overtones");
                tour.Turn(16.0, 20.0, kind, "drive", 14, 34);
                break;
            case "overdrive":
                EffectTour.Effect(riff(tour, "keys.suitcase-tine", -6.0).Effects, kind, false, ("drive", 24), ("character", 1), ("level", -9));
                say(tour, "A clean electric piano", "It starts to growl when you play harder", "From a little dirt to a lot");
                tour.Turn(16.0, 20.0, kind, "drive", 24, 38);
                break;
            case "distortion":
                EffectTour.Effect(power(tour, "poly.juno60-guitar", -8.0).Effects, kind, false, ("gain", 28), ("level", -13), ("lows", 60));
                say(tour, "Plain fifths on a synth", "Hard clipping turns them into power chords", "All the way up");
                tour.Turn(16.0, 20.0, kind, "gain", 28, 48);
                break;
            case "amp":
                EffectTour.Effect(riff(tour, "dx7rom.guitar-1", -5.0).Effects, kind, false, ("model", 1), ("gain", 45), ("cabinet", 2), ("master", -5), ("room", 15));
                say(tour, "A guitar sound, straight into the desk", "Now through an amp, a cabinet and a microphone", "Turning up the gain");
                tour.Turn(16.0, 20.0, kind, "gain", 45, 85);
                break;
            case "chorus":
                EffectTour.Effect(riff(tour, "fm.tine-epiano", -7.0).Effects, kind, false, ("rate", 0.5), ("depth", 4), ("delay", 16), ("mix", 55));
                say(tour, "One dry electric piano", "Detuned copies make it wide and soft", "More depth: it starts to float");
                tour.Turn(16.0, 20.0, kind, "depth", 4, 9.5);
                break;
            case "phaser":
                EffectTour.Effect(saw(tour, "saw.pad.strings", -9.0, s_am, s_c).Effects, kind, false, ("rate", 0.25), ("depth", 100), ("center", 1_300), ("feedback", 78), ("mix", 50));
                say(tour, "Still strings", "Notches sweep through the sound", "Faster: from a slow swirl to a flutter");
                tour.Turn(16.0, 20.0, kind, "rate", 0.25, 3.5);
                break;
            case "tremolo":
                EffectTour.Effect(saw(tour, "saw.pad.warm", -8.0, s_f, s_g).Effects, kind, false, ("sync", 5), ("depth", 55), ("shape", 0), ("smooth", 20));
                say(tour, "A steady pad", "The volume swings in time", "Full depth cuts it into pieces");
                tour.Turn(16.0, 19.0, kind, "depth", 55, 100);
                break;
            case "reverb":
                EffectTour.Effect(plucks(tour, "fm.marimba", -5.0).Effects, kind, false, ("size", 70), ("decay", 2.2), ("damping", 40), ("preDelay", 20), ("mix", 34));
                say(tour, "Short, dry notes", "Now they ring out in a hall", "Decay: from a hall to endless space");
                tour.Turn(14.5, 18.0, kind, "decay", 2.2, 12);
                break;
            case "convolution":
                EffectTour.Effect(plucks(tour, "keys.studio-upright", -4.0).Effects, kind, false, ("type", 0), ("decay", 0.6), ("damping", 40), ("preDelay", 11), ("mix", 38));
                say(tour, "A dry piano", "Now it stands in a small room", "And now in a concert hall");
                tour.Click(16.0, () => new FilmFocus(parameter(tour, kind, "type"), "Knob"), () =>
                {
                    main.Devices!.ChangeParameter(tour.Card(kind).Definition, "type", 1);
                    main.Devices!.ChangeParameter(tour.Card(kind).Definition, "decay", 3.0);
                });
                break;
            case "delay":
                TrackDefinition single = tour.Notes(tour.Track("Take", "fm.marimba", -4.0), (0, 0.4, 69, 0.85), (0.5, 0.4, 72, 0.8), (4, 0.4, 67, 0.85), (4.5, 0.4, 64, 0.8));
                EffectTour.Effect(single.Effects, kind, false, ("sync", 5), ("feedback", 45), ("pingPong", 1), ("mix", 38));
                say(tour, "Two notes, then silence", "Echoes bounce from left to right", "More feedback, more echoes");
                tour.Turn(15.0, 18.5, kind, "feedback", 45, 82);
                break;
            case "buildup":
                drumsAndPiano(tour);
                tour.Master("buildup", ("filter", 3_000), ("resonance", 60), ("noise", 45), ("wash", 45));
                shown = string.Empty;
                say(tour, "The groove as it is", "One knob for the whole build-up, from 0 to 100", "And back to zero: the drop");
                tour.Turn(9.6, 15.8, kind, "amount", 0, 100);
                tour.Do(16.0, "Drop", () => main.Devices!.ChangeParameter(tour.Card(kind).Definition, "amount", 0));
                break;
            case "tuner":
                TrackDefinition strings = tour.Notes(tour.Track("Take", "dx7rom.guitar-1", -5.0), (0, 1.9, 45, 0.85), (2, 1.9, 50, 0.85), (4, 1.9, 55, 0.85), (6, 1.9, 59, 0.85));
                EffectTour.Effect(strings.Effects, kind, false, ("reference", 440));
                say(tour, "Four single notes", "It names every note and shows how far off it is", "Reference at 446 Hz: the same notes now read flat");
                tour.Turn(16.0, 17.6, kind, "reference", 440, 446);
                break;
            default:
                throw new InvalidOperationException(kind);
        }

        return tour.Build(shown, current => current.Card(kind), dock, kind != "limiter");
    }

    private FilmScript midiTake(string kind)
    {
        EffectTour tour = new(main, audio, TakeBeats);
        Func<EffectTour, object> card;
        double dock = s_docks[kind];
        switch (kind)
        {
            case "midifx":
                TrackDefinition single = tour.Notes(tour.Track("Take", "keys.chorus-tine", -6.0), (0, 1.9, 57, 0.8), (2, 1.9, 60, 0.75), (4, 1.9, 65, 0.8), (6, 1.9, 64, 0.75));
                single.MidiEffects = new MidiEffectsDefinition { ChordMode = 6 };
                card = current => current.Shown.MidiEffects!;
                tour.Switch(7.75, "MIDI effects", () => tour.Shown.MidiEffects!, () => tour.Shown.MidiEffects!.IsEnabled = true);
                say(tour, "One finger, one note", "Each note becomes a chord in the key of the song", "Strum: the notes arrive one after another");
                tour.Turn(15.6, 17.6, "Strum", () => tour.Shown.MidiEffects!, value => tour.Shown.MidiEffects!.StrumMilliseconds = value, 0, 110);
                break;
            case "keylock":
                TrackDefinition wrong = tour.Notes(tour.Track("Take", "keys.studio-upright", -4.0),
                    [.. new[] { 57, 61, 64, 66, 69, 68, 64, 61, 63, 65, 70, 72, 73, 70, 66, 63 }.Select((note, index) => (index * 0.5, 0.46, note, 0.8))]);
                wrong.MidiEffects = new MidiEffectsDefinition { IsScaleLocked = true };
                card = current => current.Shown.MidiEffects!;
                tour.Switch(7.75, "MIDI effects", () => tour.Shown.MidiEffects!, () => tour.Shown.MidiEffects!.IsEnabled = true);
                say(tour, "A melody full of wrong notes", "Lock to key moves each one into A minor", "Random velocity makes every note different");
                tour.Turn(16.0, 18.0, "Random", () => tour.Shown.MidiEffects!, value => tour.Shown.MidiEffects!.VelocityRandomPercent = value, 0, 80);
                break;
            case "arp":
                TrackDefinition held = tour.Chords(tour.Track("Take", "saw.pluck.soft", -7.0), 0.8, (0, 3.95, s_am), (4, 3.95, s_f));
                held.Arpeggiator = new ArpeggiatorDefinition { RateIndex = 2, Octaves = 1, Gate = 0.7 };
                card = current => current.Shown.Arpeggiator!;
                tour.Switch(7.75, "Arpeggiator", () => tour.Shown.Arpeggiator!, () => tour.Shown.Arpeggiator!.IsEnabled = true);
                say(tour, "Two held chords", "The same chords, played note by note in time", "Octaves: the pattern climbs higher");
                tour.Turn(15.0, 17.0, "Octaves", () => tour.Shown.Arpeggiator!, value => tour.Shown.Arpeggiator!.Octaves = Math.Round(value), 1, 3);
                break;
            case "humanizer":
                TrackDefinition rigid = tour.Notes(tour.Track("Take", "keys.studio-upright", -4.0),
                    [.. Enumerable.Range(0, 32).Select(index => (index * 0.25, 0.2, (index < 16 ? s_am : s_c)[(index % 4) % 3] + (index % 8 >= 4 ? 12 : 0), 0.75))]);
                card = current => current.Shown.Humanizer!;
                rigid.Humanizer = new HumanizerDefinition { TimingMilliseconds = 14.0, Velocity = 0.6, Length = 0.3 };
                tour.Switch(7.75, "Humanizer", () => tour.Shown.Humanizer!, () => tour.Shown.Humanizer!.IsEnabled = true);
                say(tour, "Every note exactly the same", "Small differences in timing and velocity", "Too much of it sounds sloppy");
                tour.Turn(16.0, 18.0, "Timing", () => tour.Shown.Humanizer!, value => tour.Shown.Humanizer!.TimingMilliseconds = value, 14, 50);
                break;
            default:
                TrackDefinition straight = tour.Drums("pads.hiphop-boom-bap", -6.0, (36, "X......x..X....."), (38, "....X.......X..."), (42, "xxxxxxxxxxxxxxxx"));
                straight.Groove = new GrooveDefinition { Template = 1, Amount = 0.55, Accent = 0.4 };
                straight.Name = "Take";
                card = current => current.Shown.Groove!;
                tour.Switch(7.75, "Groove", () => tour.Shown.Groove!, () => tour.Shown.Groove!.IsEnabled = true);
                say(tour, "Straight sixteenths", "Every second sixteenth comes late: swing", "Full amount: a triplet feel");
                tour.Turn(16.0, 18.0, "Amount", () => tour.Shown.Groove!, value => tour.Shown.Groove!.AmountPercent = value, 55, 100);
                break;
        }

        return tour.Build("Take", card, dock);
    }

    // Kleines Stück für Anfang und Ende: erst trocken, ab einem Schlag mit allen Effekten.
    private FilmScript song(double length, double switchBeat)
    {
        EffectTour tour = new(main, audio, length);
        bool isOn = switchBeat <= 0.0;
        TrackDefinition kit = tour.Drums("pads.house-deep", -15.0, (36, "X...X...X...X..."), (39, "....x.......x..."), (42, "..x...x...x...xo"), (46, "......x........."));
        EffectTour.Effect(kit.Effects, "compressor", isOn, ("threshold", -22), ("ratio", 4), ("attack", 15), ("release", 80), ("makeup", 4));
        TrackDefinition low = bass(tour, "mono.round-bass", -12.0);
        low.Name = "Bass";
        EffectTour.Effect(low.Effects, "saturation", isOn, ("drive", 14), ("character", 0), ("output", -5));
        TrackDefinition pad = tour.Chords(tour.Track("Pad", "saw.pad.warm", -12.0, "track-blue"), 0.7, (0, 4, s_am), (4, 4, s_f));
        EffectTour.Effect(pad.Effects, "phaser", isOn, ("rate", 0.3), ("depth", 80), ("feedback", 45));
        EffectTour.Effect(pad.Effects, "pump", isOn, ("rate", 8), ("depth", 95), ("release", 70));
        TrackDefinition keys = riff(tour, "fm.tine-epiano", -10.0);
        keys.Name = "Keys";
        EffectTour.Effect(keys.Effects, "chorus", isOn, ("rate", 0.5), ("depth", 5), ("delay", 16), ("mix", 55));
        EffectTour.Effect(keys.Effects, "convolution", isOn, ("type", 2), ("decay", 1.8), ("mix", 28));
        TrackDefinition pluck = tour.Notes(tour.Track("Marimba", "fm.marimba", -4.0, "track-amber"), (0, 0.3, 69, 0.85), (0.75, 0.3, 72, 0.75), (1.5, 0.3, 76, 0.8), (3, 0.3, 74, 0.7), (4, 0.3, 72, 0.85), (4.75, 0.3, 69, 0.75), (5.5, 0.3, 77, 0.8), (7, 0.3, 76, 0.7));
        EffectTour.Effect(pluck.Effects, "eq", isOn, ("lowCut", 180), ("highGain", 3));
        EffectTour.Effect(pluck.Effects, "filter", isOn, ("cutoff", 5_000), ("resonance", 35), ("lfoDepth", 25), ("lfoRate", 11));
        EffectTour.Effect(pluck.Effects, "delay", isOn, ("sync", 6), ("feedback", 45), ("pingPong", 1), ("mix", 45));
        EffectTour.Effect(pluck.Effects, "reverb", isOn, ("size", 85), ("decay", 5.5), ("mix", 40));
        low.Clips[0].Name = "Bass";
        keys.Clips[0].Name = "Keys";
        if (!isOn)
        {
            FilmFocus button() => new(tour.Shown, "Named", RackName: "+ Effect");
            tour.Do(1.5, "Zeiger", () => FilmPointer.Focus = button());
            tour.Do(3.9, "Drücken", () => FilmPointer.IsPressed = true);
            tour.Do(4.0, "Menü auf", () => FilmPointer.Menu = button());
            tour.Do(4.4, "Loslassen", () => FilmPointer.IsPressed = false);
            tour.Do(12.0, "Menü zu", () =>
            {
                FilmPointer.Menu = null;
                FilmPointer.Focus = null;
            });
            tour.Do(switchBeat, "Alle Effekte an", () =>
            {
                foreach (DeviceTargetViewModel target in main.Devices!.Targets)
                {
                    foreach (EffectViewModel effect in target.Effects.Where(effect => effect.Definition.IsBypassed).ToList())
                    {
                        main.Devices!.SetBypassed(effect.Definition, false);
                    }
                }
            });
        }

        return tour.Build("Marimba", null, 380.0);
    }

    private static void say(EffectTour tour, string dry, string wet, string moved)
    {
        tour.Say(0.0, 8.0, "OFF", dry);
        tour.Say(8.0, 16.0, "ON", wet);
        tour.Say(16.0, 24.0, "ON", moved);
    }

    private static EffectParameterViewModel parameter(EffectTour tour, string kind, string name) => tour.Card(kind).Parameters.First(candidate => candidate.Info.Identifier == name);

    private static void drumsAndPiano(EffectTour tour, double louder = 0.0)
    {
        tour.Drums("pads.pop-radio", -10.0 + louder, (36, "X.....x.X......."), (38, "....X.......X..."), (42, "x.o.x.o.x.o.x.o."));
        bass(tour, "mono.round-bass", -12.0 + louder).Name = "Bass";
        tour.Chords(tour.Track("Piano", "keys.studio-upright", -10.0 + louder), 0.75, (0, 1.4, s_am), (1.5, 0.4, s_am), (2.5, 1.3, s_am), (4, 1.4, s_f), (5.5, 0.4, s_f), (6.5, 1.3, s_g));
    }

    private static TrackDefinition saw(EffectTour tour, string preset, double decibels, int[] first, int[] second)
        => tour.Chords(tour.Track("Take", preset, decibels), 0.75, (0, 3.98, [first[0] - 12, .. first]), (4, 3.98, [second[0] - 12, .. second]));

    private static TrackDefinition drums(EffectTour tour, string preset, double decibels)
        => tour.Drums(preset, decibels, (36, "o.....o.o.o....."), (38, "....X..o.o..X..o"), (42, "x.o.x.o.x.o.x.o."));

    private static TrackDefinition clav(EffectTour tour) => tour.Notes(tour.Track("Take", "keys.funk-clav", -4.0),
        (0, 0.4, 45, 0.95), (0.75, 0.2, 57, 0.7), (1.25, 0.2, 60, 0.85), (1.75, 0.2, 57, 0.6), (2, 0.2, 55, 0.8), (2.5, 0.4, 57, 0.95), (3.25, 0.2, 52, 0.6), (3.5, 0.3, 55, 0.8),
        (4, 0.4, 45, 0.95), (4.75, 0.2, 57, 0.7), (5.25, 0.2, 62, 0.85), (5.75, 0.2, 60, 0.6), (6, 0.2, 57, 0.8), (6.5, 0.4, 55, 0.95), (7.25, 0.2, 52, 0.7), (7.5, 0.3, 43, 0.8));

    private static TrackDefinition bass(EffectTour tour, string preset, double decibels) => tour.Notes(tour.Track("Take", preset, decibels, "track-green"),
        (0, 0.9, 45, 0.9), (1.5, 0.4, 45, 0.75), (2, 0.4, 57, 0.8), (3, 0.8, 52, 0.8), (4, 0.9, 41, 0.9), (5.5, 0.4, 41, 0.75), (6, 0.4, 53, 0.8), (7, 0.8, 48, 0.8));

    private static TrackDefinition riff(EffectTour tour, string preset, double decibels) => tour.Notes(tour.Track("Take", preset, decibels),
        (0, 1.4, 45, 0.8), (0, 1.4, 57, 0.7), (0, 1.4, 60, 0.7), (0, 1.4, 64, 0.8), (1.5, 0.4, 67, 0.7), (2, 0.9, 64, 0.8), (3, 0.9, 60, 0.7),
        (4, 1.4, 41, 0.8), (4, 1.4, 57, 0.7), (4, 1.4, 60, 0.7), (4, 1.4, 65, 0.8), (5.5, 0.4, 67, 0.7), (6, 0.9, 65, 0.8), (7, 0.9, 60, 0.7));

    private static TrackDefinition power(EffectTour tour, string preset, double decibels) => tour.Chords(tour.Track("Take", preset, decibels), 0.85,
        (0, 1.4, [45, 52, 57]), (1.5, 0.4, [45, 52, 57]), (2, 0.4, [45, 52, 57]), (3, 0.9, [48, 55, 60]), (4, 1.4, [41, 48, 53]), (5.5, 0.4, [41, 48, 53]), (6, 0.4, [41, 48, 53]), (7, 0.9, [43, 50, 55]));

    private static TrackDefinition plucks(EffectTour tour, string preset, double decibels) => tour.Notes(tour.Track("Take", preset, decibels),
        (0, 0.3, 57, 0.85), (0, 0.3, 64, 0.8), (0.5, 0.3, 69, 0.8), (1, 0.3, 72, 0.85), (4, 0.3, 53, 0.85), (4, 0.3, 60, 0.8), (4.5, 0.3, 69, 0.8), (5, 0.3, 67, 0.85));
}
