using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Organ;

/// <summary>
/// Die Werksklänge der AF Organ in sieben Kategorien. Neue Klänge spielen geteilt (links vom C4 das untere Manual),
/// die fünf ursprünglichen Registrierungen bleiben unverändert.
/// </summary>
public static partial class OrganPresets
{
    private static readonly Dictionary<string, string> Categories = new(StringComparer.Ordinal)
    {
        ["organ.jazz"] = OrganPresetCategories.Jazz,
        ["organ.full-gospel"] = OrganPresetCategories.GospelSoul,
        ["organ.rock"] = OrganPresetCategories.RockBlues,
        ["organ.soft-ballad"] = OrganPresetCategories.BalladPop,
        ["organ.cathedral"] = OrganPresetCategories.ChurchPads,
    };

    private static InstrumentPreset<TonewheelOrganParameters> JazzTrio { get; } = Preset("organ.jazz-trio", "Jazz Trio", "Jazz-Trio", OrganPresetCategories.Jazz, s =>
            {
                s.Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionThirdHarmonic = true;
                s.IsPercussionFast = true;
                s.KeyClick = 0.6;
                s.Drive = 0.18;
            });

    private static InstrumentPreset<TonewheelOrganParameters> JazzBebop { get; } = Preset("organ.jazz-bebop", "Bebop Lines", "Bebop-Linien", OrganPresetCategories.Jazz, s =>
            {
                s.Drawbars = [8, 0, 8, 0, 0, 0, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionThirdHarmonic = true;
                s.IsPercussionFast = true;
                s.VibratoMode = OrganVibratoMode.Off;
                s.KeyClick = 0.7;
                s.Drive = 0.15;
            });

    private static InstrumentPreset<TonewheelOrganParameters> JazzSoul { get; } = Preset("organ.jazz-soul", "Soul Jazz", "Soul-Jazz", OrganPresetCategories.Jazz, s =>
            {
                s.Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 8];
                s.KeyClick = 0.6;
                s.Drive = 0.28;
            });

    private static InstrumentPreset<TonewheelOrganParameters> JazzBallad { get; } = Preset("organ.jazz-ballad", "Jazz Ballad", "Jazz-Ballade", OrganPresetCategories.Jazz, s =>
            {
                s.Drawbars = [8, 3, 8, 0, 0, 0, 0, 0, 0];
                s.KeyClick = 0.3;
                s.Drive = 0.08;
                s.Expression = 0.85;
            });

    private static InstrumentPreset<TonewheelOrganParameters> JazzWalking { get; } = Preset("organ.jazz-walking", "Walking Bass Trio", "Walking-Bass-Trio", OrganPresetCategories.Jazz, s =>
            {
                s.Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 0];
                s.KeyboardMode = OrganKeyboardMode.SplitWithPedal;
                s.PedalSplitNote = 48;
                s.PedalDrawbars = [8, 4];
                s.LowerDrawbars = [0, 0, 8, 6, 0, 0, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionThirdHarmonic = true;
                s.IsPercussionFast = true;
                s.KeyClick = 0.6;
            });

    private static InstrumentPreset<TonewheelOrganParameters> JazzLateNight { get; } = Preset("organ.jazz-late-night", "Late Night Club", "Nachtclub", OrganPresetCategories.Jazz, s =>
            {
                s.Drawbars = [6, 8, 8, 0, 0, 0, 0, 0, 0];
                s.VibratoMode = OrganVibratoMode.Chorus2;
                s.KeyClick = 0.4;
                s.Drive = 0.12;
                s.SpringReverb = 0.15;
            });

    private static InstrumentPreset<TonewheelOrganParameters> JazzFunk { get; } = Preset("organ.jazz-funk", "Jazz Funk", "Jazz-Funk", OrganPresetCategories.Jazz, s =>
            {
                s.Drawbars = [8, 8, 8, 8, 0, 0, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionThirdHarmonic = true;
                s.IsPercussionFast = true;
                s.VibratoMode = OrganVibratoMode.Off;
                s.KeyClick = 0.75;
                s.Drive = 0.32;
            });

    private static InstrumentPreset<TonewheelOrganParameters> JazzCool { get; } = Preset("organ.jazz-cool", "Cool Combo", "Cool-Combo", OrganPresetCategories.Jazz, s =>
            {
                s.Drawbars = [0, 0, 8, 8, 0, 0, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionSoft = true;
                s.VibratoMode = OrganVibratoMode.Chorus1;
                s.KeyClick = 0.4;
            });

    private static InstrumentPreset<TonewheelOrganParameters> JazzFusion { get; } = Preset("organ.jazz-fusion", "Fusion Lead", "Fusion-Lead", OrganPresetCategories.Jazz, s =>
            {
                s.Drawbars = [8, 8, 8, 8, 8, 8, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionThirdHarmonic = true;
                s.IsPercussionFast = true;
                s.RotarySpeed = RotarySpeed.Fast;
                s.Drive = 0.42;
                s.LeslieDrive = 0.3;
            });

    private static InstrumentPreset<TonewheelOrganParameters> GospelShout { get; } = Preset("organ.gospel-shout", "Shout Chorus", "Shout-Chorus", OrganPresetCategories.GospelSoul, s =>
            {
                s.Drawbars = [8, 8, 8, 8, 8, 8, 8, 8, 8];
                s.RotarySpeed = RotarySpeed.Fast;
                s.KeyClick = 0.7;
                s.Drive = 0.5;
                s.LeslieDrive = 0.3;
            });

    private static InstrumentPreset<TonewheelOrganParameters> GospelComping { get; } = Preset("organ.gospel-comping", "Sunday Comping", "Sonntags-Begleitung", OrganPresetCategories.GospelSoul, s =>
            {
                s.Drawbars = [8, 8, 8, 8, 0, 0, 0, 0, 0];
                s.KeyClick = 0.55;
                s.Drive = 0.22;
            });

    private static InstrumentPreset<TonewheelOrganParameters> GospelSoulBallad { get; } = Preset("organ.gospel-soul-ballad", "Soul Ballad", "Soul-Ballade", OrganPresetCategories.GospelSoul, s =>
            {
                s.Drawbars = [0, 0, 8, 6, 0, 0, 0, 0, 0];
                s.KeyClick = 0.25;
                s.Drive = 0.1;
                s.Expression = 0.8;
                s.SpringReverb = 0.2;
            });

    private static InstrumentPreset<TonewheelOrganParameters> GospelMotown { get; } = Preset("organ.gospel-motown", "Motown Bounce", "Motown-Groove", OrganPresetCategories.GospelSoul, s =>
            {
                s.Drawbars = [8, 0, 8, 8, 0, 0, 0, 0, 8];
                s.VibratoMode = OrganVibratoMode.Chorus2;
                s.IsPercussionEnabled = true;
                s.IsPercussionFast = true;
                s.KeyClick = 0.6;
                s.Drive = 0.25;
            });

    private static InstrumentPreset<TonewheelOrganParameters> GospelFills { get; } = Preset("organ.gospel-fills", "Gospel Fills", "Gospel-Fills", OrganPresetCategories.GospelSoul, s =>
            {
                s.Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 8];
                s.IsPercussionEnabled = true;
                s.IsPercussionThirdHarmonic = true;
                s.IsPercussionFast = true;
                s.RotarySpeed = RotarySpeed.Fast;
                s.KeyClick = 0.65;
                s.Drive = 0.35;
            });

    private static InstrumentPreset<TonewheelOrganParameters> GospelChoir { get; } = Preset("organ.gospel-choir", "Choir Swell", "Chor-Schwellen", OrganPresetCategories.GospelSoul, s =>
            {
                s.Drawbars = [8, 6, 8, 6, 8, 6, 0, 0, 0];
                s.KeyClick = 0.2;
                s.Drive = 0.15;
                s.Expression = 0.7;
                s.SpringReverb = 0.25;
            });

    private static InstrumentPreset<TonewheelOrganParameters> GospelFunkySoul { get; } = Preset("organ.gospel-funky-soul", "Funky Soul", "Funky Soul", OrganPresetCategories.GospelSoul, s =>
            {
                s.Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionThirdHarmonic = true;
                s.IsPercussionFast = true;
                s.VibratoMode = OrganVibratoMode.Off;
                s.LeslieModel = OrganLeslieModel.Leslie147;
                s.KeyClick = 0.8;
                s.Drive = 0.4;
            });

    private static InstrumentPreset<TonewheelOrganParameters> RockHard { get; } = Preset("organ.rock-hard", "Hard Rock Grind", "Hardrock-Brett", OrganPresetCategories.RockBlues, s =>
            {
                s.Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 0];
                s.VibratoMode = OrganVibratoMode.Off;
                s.LeslieModel = OrganLeslieModel.Leslie147;
                s.KeyClick = 0.85;
                s.Drive = 0.85;
                s.LeslieDrive = 0.6;
            });

    private static InstrumentPreset<TonewheelOrganParameters> RockBlues { get; } = Preset("organ.rock-blues", "Blues Shuffle", "Blues-Shuffle", OrganPresetCategories.RockBlues, s =>
            {
                s.Drawbars = [8, 8, 8, 8, 0, 0, 0, 0, 0];
                s.KeyClick = 0.6;
                s.Drive = 0.38;
            });

    private static InstrumentPreset<TonewheelOrganParameters> RockProg { get; } = Preset("organ.rock-prog", "Prog Swirl", "Prog-Wirbel", OrganPresetCategories.RockBlues, s =>
            {
                s.Drawbars = [8, 8, 8, 8, 8, 8, 8, 8, 8];
                s.RotarySpeed = RotarySpeed.Fast;
                s.Drive = 0.6;
                s.LeslieDrive = 0.4;
                s.KeyClick = 0.7;
            });

    private static InstrumentPreset<TonewheelOrganParameters> RockSouthern { get; } = Preset("organ.rock-southern", "Southern Rock", "Southern Rock", OrganPresetCategories.RockBlues, s =>
            {
                s.Drawbars = [8, 0, 8, 8, 0, 0, 0, 0, 8];
                s.RotarySpeed = RotarySpeed.Fast;
                s.KeyClick = 0.65;
                s.Drive = 0.45;
            });

    private static InstrumentPreset<TonewheelOrganParameters> RockScream { get; } = Preset("organ.rock-scream", "Screaming Lead", "Schreiendes Solo", OrganPresetCategories.RockBlues, s =>
            {
                s.Drawbars = [8, 8, 8, 8, 8, 8, 8, 8, 8];
                s.RotarySpeed = RotarySpeed.Fast;
                s.LeslieModel = OrganLeslieModel.Leslie147;
                s.VibratoMode = OrganVibratoMode.Off;
                s.Drive = 1.0;
                s.LeslieDrive = 0.8;
                s.KeyClick = 0.8;
            });

    private static InstrumentPreset<TonewheelOrganParameters> RockSixties { get; } = Preset("organ.rock-sixties", "Sixties Beat", "Sixties-Beat", OrganPresetCategories.RockBlues, s =>
            {
                s.Drawbars = [0, 0, 8, 8, 0, 0, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionFast = true;
                s.VibratoMode = OrganVibratoMode.Vibrato3;
                s.KeyClick = 0.6;
                s.Drive = 0.3;
            });

    private static InstrumentPreset<TonewheelOrganParameters> RockRiff { get; } = Preset("organ.rock-riff", "Organ Riff", "Orgel-Riff", OrganPresetCategories.RockBlues, s =>
            {
                s.Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionFast = true;
                s.VibratoMode = OrganVibratoMode.Off;
                s.KeyClick = 0.8;
                s.Drive = 0.6;
            });

    private static InstrumentPreset<TonewheelOrganParameters> BalladPopPad { get; } = Preset("organ.ballad-pop-pad", "Pop Pad", "Pop-Fläche", OrganPresetCategories.BalladPop, s =>
            {
                s.Drawbars = [0, 0, 8, 8, 0, 0, 0, 0, 0];
                s.KeyClick = 0.1;
                s.Drive = 0.05;
                s.Expression = 0.8;
                s.SpringReverb = 0.2;
            });

    private static InstrumentPreset<TonewheelOrganParameters> BalladFlute { get; } = Preset("organ.ballad-flute", "Flute Ballad", "Flöten-Ballade", OrganPresetCategories.BalladPop, s =>
            {
                s.Drawbars = [0, 0, 8, 0, 4, 0, 0, 0, 0];
                s.VibratoMode = OrganVibratoMode.Vibrato1;
                s.KeyClick = 0.15;
                s.Drive = 0.05;
                s.SpringReverb = 0.25;
            });

    private static InstrumentPreset<TonewheelOrganParameters> BalladSoftRock { get; } = Preset("organ.ballad-soft-rock", "Soft Rock Chords", "Softrock-Akkorde", OrganPresetCategories.BalladPop, s =>
            {
                s.Drawbars = [8, 0, 8, 4, 0, 0, 0, 0, 0];
                s.KeyClick = 0.35;
                s.Drive = 0.15;
            });

    private static InstrumentPreset<TonewheelOrganParameters> BalladReggae { get; } = Preset("organ.ballad-reggae", "Reggae Bubble", "Reggae-Bubble", OrganPresetCategories.BalladPop, s =>
            {
                s.Drawbars = [8, 0, 8, 0, 0, 0, 0, 0, 0];
                s.IsPercussionEnabled = true;
                s.IsPercussionFast = true;
                s.VibratoMode = OrganVibratoMode.Off;
                s.IsRotarySpeakerEnabled = false;
                s.KeyClick = 0.8;
                s.Drive = 0.2;
            });

    private static InstrumentPreset<TonewheelOrganParameters> BalladIndie { get; } = Preset("organ.ballad-indie", "Indie Warmth", "Indie-Wärme", OrganPresetCategories.BalladPop, s =>
            {
                s.Drawbars = [8, 0, 6, 0, 0, 0, 0, 0, 0];
                s.VibratoMode = OrganVibratoMode.Chorus2;
                s.Age = 0.6;
                s.Leakage = 0.4;
                s.KeyClick = 0.35;
                s.Drive = 0.18;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ComboVoxGarage { get; } = Preset("organ.combo-vox-garage", "Garage Vox", "Garagen-Vox", OrganPresetCategories.Combo, s =>
            {
                s.Model = OrganModel.Vox;
                s.VoxDrawbars = [6, 8, 6, 0, 8, 4];
                s.ComboVibrato = ComboVibrato.Light;
                s.IsRotarySpeakerEnabled = false;
                s.Drive = 0.2;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ComboVoxPsych { get; } = Preset("organ.combo-vox-psych", "Psychedelic Vox", "Psychedelische Vox", OrganPresetCategories.Combo, s =>
            {
                s.Model = OrganModel.Vox;
                s.VoxDrawbars = [0, 8, 8, 8, 4, 8];
                s.ComboVibrato = ComboVibrato.Heavy;
                s.IsComboVibratoFast = true;
                s.Drive = 0.25;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ComboVoxSurf { get; } = Preset("organ.combo-vox-surf", "Surf Vox", "Surf-Vox", OrganPresetCategories.Combo, s =>
            {
                s.Model = OrganModel.Vox;
                s.VoxDrawbars = [8, 8, 0, 0, 8, 0];
                s.IsRotarySpeakerEnabled = false;
                s.SpringReverb = 0.5;
                s.Drive = 0.1;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ComboVoxBright { get; } = Preset("organ.combo-vox-bright", "Bright Continental", "Helle Continental", OrganPresetCategories.Combo, s =>
            {
                s.Model = OrganModel.Vox;
                s.VoxDrawbars = [0, 8, 6, 6, 0, 8];
                s.IsRotarySpeakerEnabled = false;
                s.Drive = 0.3;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ComboFarfisaSka { get; } = Preset("organ.combo-farfisa-ska", "Ska Farfisa", "Ska-Farfisa", OrganPresetCategories.Combo, s =>
            {
                s.Model = OrganModel.Farfisa;
                s.FarfisaVoices = [false, false, true, false, false, true, true, false];
                s.IsRotarySpeakerEnabled = false;
                s.Drive = 0.15;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ComboFarfisaSixties { get; } = Preset("organ.combo-farfisa-sixties", "Sixties Farfisa", "Sixties-Farfisa", OrganPresetCategories.Combo, s =>
            {
                s.Model = OrganModel.Farfisa;
                s.FarfisaVoices = [false, false, true, true, false, false, true, false];
                s.ComboVibrato = ComboVibrato.Light;
                s.IsComboVibratoFast = true;
                s.IsRotarySpeakerEnabled = false;
                s.Drive = 0.2;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ComboFarfisaSpace { get; } = Preset("organ.combo-farfisa-space", "Space Farfisa", "Weltraum-Farfisa", OrganPresetCategories.Combo, s =>
            {
                s.Model = OrganModel.Farfisa;
                s.FarfisaVoices = [true, true, true, false, false, true, true, true];
                s.ComboVibrato = ComboVibrato.Heavy;
                s.SpringReverb = 0.3;
                s.Drive = 0.15;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ComboFarfisaSolo { get; } = Preset("organ.combo-farfisa-solo", "Farfisa Solo", "Farfisa-Solo", OrganPresetCategories.Combo, s =>
            {
                s.Model = OrganModel.Farfisa;
                s.FarfisaVoices = [false, false, false, true, true, true, false, true];
                s.FarfisaBooster = 0.8;
                s.FarfisaBrilliance = 0.8;
                s.IsRotarySpeakerEnabled = false;
                s.Drive = 0.35;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ChurchChapel { get; } = Preset("organ.church-chapel", "Little Chapel", "Kleine Kapelle", OrganPresetCategories.ChurchPads, s =>
            {
                s.Drawbars = [0, 0, 8, 6, 4, 0, 0, 0, 0];
                s.VibratoMode = OrganVibratoMode.Off;
                s.IsRotarySpeakerEnabled = false;
                s.KeyClick = 0.0;
                s.Drive = 0.0;
                s.SpringReverb = 0.4;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ChurchWarmPad { get; } = Preset("organ.church-warm-pad", "Warm Pad", "Warme Fläche", OrganPresetCategories.ChurchPads, s =>
            {
                s.Drawbars = [8, 6, 8, 0, 0, 0, 0, 0, 0];
                s.KeyClick = 0.0;
                s.Drive = 0.08;
                s.Expression = 0.75;
                s.SpringReverb = 0.3;
            });

    private static InstrumentPreset<TonewheelOrganParameters> ChurchWidePad { get; } = Preset("organ.church-wide-pad", "Wide Pad", "Breite Fläche", OrganPresetCategories.ChurchPads, s =>
            {
                s.Drawbars = [8, 0, 8, 8, 0, 8, 0, 0, 8];
                s.KeyClick = 0.0;
                s.Drive = 0.1;
                s.MicrophoneWidth = 1.0;
                s.SpringReverb = 0.35;
            });

    private static InstrumentPreset<TonewheelOrganParameters> FxMorph { get; } = Preset("organ.fx-morph", "Morph Registrations", "Morph-Registrierungen", OrganPresetCategories.ModernEffects, s =>
            {
                s.Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 0];
                s.PadMode = PadMode.Morph;
                s.MorphCorners = [Corner("888000000"), Corner("888888888"), Corner("008800000"), Corner("800000008")];
                s.KeyClick = 0.5;
            });

    private static InstrumentPreset<TonewheelOrganParameters> FxStoppedRotor { get; } = Preset("organ.fx-stopped-rotor", "Stopped Rotor", "Stehender Rotor", OrganPresetCategories.ModernEffects, s =>
            {
                s.Drawbars = [8, 8, 8, 8, 0, 0, 0, 0, 0];
                s.RotarySpeed = RotarySpeed.Stopped;
                s.KeyClick = 0.5;
                s.Drive = 0.3;
            });

    private static InstrumentPreset<TonewheelOrganParameters> FxChordPad { get; } = Preset("organ.fx-chord-pad", "Chord Pad Player", "Akkord-Pad", OrganPresetCategories.ModernEffects, s =>
            {
                s.Drawbars = [0, 0, 8, 8, 0, 0, 0, 0, 0];
                s.PadPlayMode = PadPlayMode.Chord;
                s.PadScale = PadScale.Major;
                s.PadNoteNumber = 60;
                s.KeyClick = 0.2;
                s.SpringReverb = 0.25;
            });

    private static InstrumentPreset<TonewheelOrganParameters> FxLofi { get; } = Preset("organ.fx-lofi", "Lo-Fi Organ", "Lo-Fi-Orgel", OrganPresetCategories.ModernEffects, s =>
            {
                s.Drawbars = [8, 0, 8, 6, 0, 0, 0, 0, 0];
                s.Age = 1.0;
                s.Leakage = 0.8;
                s.Crosstalk = 0.6;
                s.Drive = 0.4;
                s.Expression = 0.7;
                s.SpringReverb = 0.3;
                s.MicrophoneWidth = 0.3;
            });

    private static List<InstrumentPreset<TonewheelOrganParameters>> BuildAll()
    {
        List<InstrumentPreset<TonewheelOrganParameters>> presets =
        [
            JazzPercussion, JazzTrio, JazzBebop, JazzSoul, JazzBallad, JazzWalking, JazzLateNight, JazzFunk, JazzCool, JazzFusion,
            FullGospel, GospelShout, GospelComping, GospelSoulBallad, GospelMotown, GospelFills, GospelChoir, GospelFunkySoul,
            RockOrgan, RockHard, RockBlues, RockProg, RockSouthern, RockScream, RockSixties, RockRiff,
            SoftBallad, BalladPopPad, BalladFlute, BalladSoftRock, BalladReggae, BalladIndie,
            ComboVoxGarage, ComboVoxPsych, ComboVoxSurf, ComboVoxBright, ComboFarfisaSka, ComboFarfisaSixties, ComboFarfisaSpace, ComboFarfisaSolo,
            Cathedral, ChurchChapel, ChurchWarmPad, ChurchWidePad,
            FxMorph, FxStoppedRotor, FxChordPad, FxLofi,
        ];
        return presets;
    }

    // Neuer Werksklang: geteilt bei C4, sonst die Grundeinstellungen der Orgel; Kategorie wird vermerkt.
    private static InstrumentPreset<TonewheelOrganParameters> Preset(string identifier, string english, string german, string category, Action<TonewheelOrganParameters> configure)
    {
        Categories[identifier] = category;
        return new InstrumentPreset<TonewheelOrganParameters>(identifier, new LocalizedName(english, german), () =>
        {
            TonewheelOrganParameters sound = new()
            {
                KeyboardMode = OrganKeyboardMode.Split,
                SplitNote = 60,
                Name = english,
                Category = category,
            };
            configure(sound);
            return sound.Normalize();
        });
    }

    // Registrierung für eine Morph-Ecke.
    private static TonewheelOrganParameters Corner(string drawbars) => new TonewheelOrganParameters
    {
        Drawbars = [.. drawbars.Select(digit => (double)(digit - '0'))],
        KeyboardMode = OrganKeyboardMode.Split,
    }.Normalize();
}
