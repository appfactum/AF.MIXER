using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using Group = AF.Mixer.Dsp.Instruments.Prisma.PrismaPresetCategories;
using Origin = AF.Mixer.Dsp.Instruments.Prisma.PrismaModSource;
using Target = AF.Mixer.Dsp.Instruments.Prisma.PrismaModDestination;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>Die 64 Werksklänge von AF Prisma.</summary>
public static partial class PrismaPresets
{
    // Pegelabgleich je Klang in dB (gemessen: der lautere von kurzem und gehaltenem C-Dur-Akkord, Ziel −20 LUFS).
    private static readonly Dictionary<string, double> s_trims = new(StringComparer.Ordinal)
    {
        ["glass-choir"] = -1.6, // gemessen -18.4 LUFS
        ["first-light"] = 0.6, // gemessen -20.6 LUFS; gehalten
        ["rainbow-drift"] = 1.7, // gemessen -21.7 LUFS; gehalten
        ["slow-prism"] = 4.8, // gemessen -24.8 LUFS; gehalten
        ["warm-spectrum"] = 3.0, // gemessen -23.0 LUFS
        ["chord-crystal"] = -4.8, // gemessen -15.2 LUFS
        ["polar-night"] = -7.1, // gemessen -12.9 LUFS; gehalten
        ["infinite-stairs"] = -10.0, // gemessen -10.0 LUFS; gehalten
        ["singing-light"] = -0.8, // gemessen -19.2 LUFS
        ["cello-voice"] = -1.3, // gemessen -18.7 LUFS; gehalten
        ["bell-with-breath"] = -2.2, // gemessen -17.8 LUFS
        ["stone-choir"] = -1.6, // gemessen -18.4 LUFS
        ["vowel-window"] = 1.6, // gemessen -21.6 LUFS; gehalten
        ["whisper-harmony"] = -1.1, // gemessen -18.9 LUFS
        ["overtone-monk"] = -3.8, // gemessen -16.2 LUFS; gehalten
        ["scale-angels"] = -3.6, // gemessen -16.4 LUFS
        ["silk-violin"] = -1.7, // gemessen -18.3 LUFS; gehalten
        ["glass-clarinet"] = 0.3, // gemessen -20.3 LUFS
        ["morning-horns"] = 2.0, // gemessen -22.0 LUFS; gehalten
        ["bow-and-breath"] = 1.6, // gemessen -21.6 LUFS; gehalten
        ["chamber-of-mirrors"] = 1.0, // gemessen -21.0 LUFS
        ["wooden-wind"] = 4.2, // gemessen -24.2 LUFS
        ["cathedral-organ"] = -2.1, // gemessen -17.9 LUFS
        ["ghost-quartet"] = -1.6, // gemessen -18.4 LUFS; gehalten
        ["prism-bells"] = -3.9, // gemessen -16.1 LUFS
        ["tuned-bells"] = -5.1, // gemessen -14.9 LUFS
        ["frozen-bowl"] = -6.2, // gemessen -13.8 LUFS
        ["music-box-moon"] = -1.3, // gemessen -18.7 LUFS
        ["ice-harp"] = -1.0, // gemessen -19.0 LUFS
        ["bent-steel"] = -4.5, // gemessen -15.5 LUFS
        ["wind-chime-garden"] = -4.0, // gemessen -16.0 LUFS
        ["singing-goblet"] = -1.3, // gemessen -18.7 LUFS
        ["light-piano"] = -0.7, // gemessen -19.3 LUFS
        ["soft-tines"] = -2.0, // gemessen -18.0 LUFS
        ["nylon-prism"] = -1.3, // gemessen -18.7 LUFS
        ["piano-to-choir"] = 2.9, // gemessen -22.9 LUFS
        ["kalimba-rain"] = 0.1, // gemessen -20.1 LUFS
        ["prime-pluck"] = 4.6, // gemessen -24.6 LUFS
        ["glass-marimba"] = -1.2, // gemessen -18.8 LUFS
        ["velocity-prism"] = -3.8, // gemessen -16.2 LUFS
        ["solid-spectrum"] = -5.8, // gemessen -14.2 LUFS
        ["bowed-depth"] = -0.9, // gemessen -19.1 LUFS
        ["throat-engine"] = -3.9, // gemessen -16.1 LUFS
        ["plucked-iron"] = 0.6, // gemessen -20.6 LUFS
        ["sub-prism"] = -3.4, // gemessen -16.6 LUFS
        ["steep-wall"] = -4.1, // gemessen -15.9 LUFS
        ["horn-floor"] = 1.2, // gemessen -21.2 LUFS; gehalten
        ["metal-root"] = -2.8, // gemessen -17.2 LUFS
        ["laser-violin"] = 4.0, // gemessen -24.0 LUFS; gehalten
        ["human-lead"] = 5.4, // gemessen -25.4 LUFS
        ["hollow-star"] = -0.8, // gemessen -19.2 LUFS
        ["bright-comet"] = -0.3, // gemessen -19.7 LUFS
        ["flute-machine"] = 2.6, // gemessen -22.6 LUFS; gehalten
        ["comb-whistle"] = 9.7, // gemessen -29.7 LUFS; gehalten
        ["horn-of-glass"] = 0.4, // gemessen -20.4 LUFS
        ["undertone-lead"] = -0.4, // gemessen -19.6 LUFS
        ["light-sequence"] = -3.0, // gemessen -17.0 LUFS
        ["colour-wheel"] = -5.6, // gemessen -14.4 LUFS
        ["rotating-comb"] = 6.1, // gemessen -26.1 LUFS
        ["breathing-lattice"] = -7.8, // gemessen -12.2 LUFS
        ["star-dust-field"] = -5.1, // gemessen -14.9 LUFS
        ["ocean-organ"] = -4.4, // gemessen -15.6 LUFS
        ["falling-metal"] = -6.1, // gemessen -13.9 LUFS
        ["live-prism"] = 2.1, // gemessen -22.1 LUFS; gehalten
    };

    private static IReadOnlyList<(InstrumentPreset<PrismaParameters>, string)> createAll() =>
    [
        // ---- Flächen ----
        create("glass-choir", "Glass Choir", "Gläserner Chor", Group.Pad, sound =>
        {
            between(sound, "voice.choir", "struck.glass", 0.35);
            sound.Sources[1].path(0.0, 0.05);
            relief(sound, 7_000, 9);
            fade(sound, 0.35, blur: 60);
            spread(sound, 0.85, 0.4, 0.25, 0.35);
            envelope(sound, 350, 1_000, 1.0, 1_800);
            sway(sound, 0.11, Target.Morph, 0.22);
            hall(sound, 0.28, 4.2, 0.8);
        }),
        create("first-light", "First Light", "Erstes Licht", Group.Pad, sound =>
        {
            between(sound, "strings.ensemble", "shape.wave", 0.4);
            relief(sound, 2_400, 18, 0.12, 2.2);
            fade(sound, 0.7, blur: 120);
            spread(sound, 0.9, 0.5, 0.2, 0.3, PrismaFanPattern.LowToHigh);
            envelope(sound, 500, 1_000, 1.0, 2_000);
            sweep(sound, 3_500, 4_000, 0.5);
            hall(sound, 0.26, 3.8);
        }),
        create("rainbow-drift", "Rainbow Drift", "Regenbogendrift", Group.Pad, sound =>
        {
            between(sound, "shape.saw", "shape.wave", 0.6);
            relief(sound, 5_000, 9);
            fade(sound, 0.3, blur: 180);
            spread(sound, 1.0, 0.8, 0.15, 0.5);
            unison(sound, 2, 7);
            envelope(sound, 450, 1_000, 1.0, 1_700);
            chorus(sound, 0.25);
            hall(sound, 0.24, 3.4);
        }),
        create("slow-prism", "Slow Prism", "Langsames Prisma", Group.Pad, sound =>
        {
            between(sound, "winds.organ", "voice.choir", 0.5);
            split(sound, 0.0, 0.5, 0.7, 0.6);
            relief(sound, 4_200, 12, 0.1);
            fade(sound, 0.45, blur: 400);
            spread(sound, 0.8, 0.4, 0.12, 0.4);
            sway(sound, 0.07, Target.MorphColor, 0.5);
            envelope(sound, 800, 1_000, 1.0, 2_400);
            hall(sound, 0.32, 5.0, 0.9);
        }),
        create("warm-spectrum", "Warm Spectrum", "Warmes Spektrum", Group.Pad, sound =>
        {
            between(sound, "strings.cello", "winds.horn", 0.5);
            relief(sound, 2_600, 12, 0.08);
            fade(sound, 0.25, blur: 90, tilt: -0.1);
            spread(sound, 0.7, 0.3, 0.3, 0.35);
            unison(sound, 2, 9);
            envelope(sound, 320, 1_000, 1.0, 1_300);
            hall(sound, 0.2, 2.8);
        }),
        create("chord-crystal", "Chord Crystal", "Akkordkristall", Group.Pad, sound =>
        {
            between(sound, "shape.saw", "struck.plate", 0.45);
            sound.Sources[1].path(0.0, 0.04);
            magnet(sound, PrismaMagnetTarget.Chord);
            relief(sound, 6_500, 9);
            fade(sound, 0.4, blur: 150);
            spread(sound, 0.95, 0.6, 0.2, 0.45);
            envelope(sound, 380, 1_000, 1.0, 2_200);
            sway(sound, 0.09, Target.Morph, 0.3);
            hall(sound, 0.3, 4.6, 0.85);
        }),
        create("polar-night", "Polar Night", "Polarnacht", Group.Pad, sound =>
        {
            between(sound, "shape.octaves", "winds.flute", 0.45);
            sound.Sources[1].levels(noise: 0.9);
            relief(sound, 3_800, 12);
            fade(sound, 0.4, blur: 250);
            spread(sound, 0.8, 0.6, 0.18, 0.4);
            envelope(sound, 900, 1_000, 1.0, 2_600);
            hall(sound, 0.36, 6.0, 0.95);
        }),
        create("infinite-stairs", "Infinite Stairs", "Endlose Treppe", Group.Pad, sound =>
        {
            between(sound, "shape.octaves", "shape.fibonacci", 0.3);
            magnet(sound, PrismaMagnetTarget.Scale);
            relief(sound, 3_600, 12);
            fade(sound, 0.3, blur: 100);
            spread(sound, 0.9, 0.5, 0.3, 0.3);
            envelope(sound, 300, 1_000, 1.0, 1_600);
            sway(sound, 0.08, Target.Morph, 0.6, WaveLfoShape.Triangle);
            hall(sound, 0.28, 4.0);
        }),

        // ---- Stimmen ----
        create("singing-light", "Singing Light", "Singendes Licht", Group.Voice, sound =>
        {
            between(sound, "voice.woman", "voice.choir", 0.3);
            relief(sound, 9_000, 9);
            fade(sound, 0.15);
            spread(sound, 0.5, 0.2, 0.3, 0.1);
            envelope(sound, 90, 1_000, 1.0, 600);
            hall(sound, 0.24, 2.8);
        }),
        create("cello-voice", "Cello That Sings", "Singendes Cello", Group.Voice, sound =>
        {
            between(sound, "strings.cello", "voice.woman", 0.55);
            relief(sound, 7_500, 9);
            spread(sound, 0.45, 0.2, 0.3, 0.1);
            envelope(sound, 70, 1_000, 1.0, 420);
            sway(sound, 0.16, Target.Morph, 0.35);
            hall(sound, 0.18, 2.2);
        }),
        create("bell-with-breath", "Bell With Breath", "Glocke mit Atem", Group.Voice, sound =>
        {
            between(sound, "voice.woman", "struck.bell", 0.5);
            split(sound, 0.0, 0.35, 0.75, 0.2);
            relief(sound, 8_000, 9);
            spread(sound, 0.7, 0.3, 0.3, 0.25);
            envelope(sound, 8, 1_000, 1.0, 1_400);
            hall(sound, 0.26, 3.2);
        }),
        create("stone-choir", "Stone Choir", "Steinerner Chor", Group.Voice, sound =>
        {
            between(sound, "voice.man", "winds.organ", 0.35);
            relief(sound, 4_500, 12);
            fade(sound, 0.25, blur: 60);
            spread(sound, 0.8, 0.3, 0.2, 0.35);
            unison(sound, 2, 10, 0.8);
            envelope(sound, 220, 1_000, 1.0, 1_500);
            hall(sound, 0.38, 5.5, 0.95);
        }),
        create("vowel-window", "Vowel Window", "Vokalfenster", Group.Voice, sound =>
        {
            between(sound, "shape.saw", "voice.choir", 0.25);
            relief(sound, 900, 48, 0.4, type: PrismaReliefType.Vowel, keyTracking: 0.0);
            spread(sound, 0.6, 0.3, 0.4, 0.2);
            unison(sound, 2, 9);
            envelope(sound, 120, 1_000, 1.0, 700);
            sway(sound, 0.18, Target.Cutoff, 0.3);
            hall(sound, 0.22, 2.8);
        }),
        create("whisper-harmony", "Whisper Harmony", "Flüsterharmonie", Group.Voice, sound =>
        {
            between(sound, "voice.whisper", "voice.choir", 0.4);
            split(sound, 1.0, 1.0, 0.3, 0.0);
            sound.Sources[0].levels(noise: 0.75);
            relief(sound, 9_000, 6);
            spread(sound, 0.9, 0.5, 0.3, 0.3);
            envelope(sound, 160, 1_000, 1.0, 900);
            hall(sound, 0.28, 3.4);
        }),
        create("overtone-monk", "Overtone Monk", "Obertonmönch", Group.Voice, sound =>
        {
            between(sound, "voice.throat", "shape.towers", 0.35);
            relief(sound, 5_500, 12);
            spread(sound, 0.55, 0.3, 0.2, 0.15);
            envelope(sound, 180, 1_000, 1.0, 900);
            sway(sound, 0.13, Target.Morph, 0.3);
            hall(sound, 0.3, 4.4, 0.85);
        }),
        create("scale-angels", "Angels In Key", "Engel in der Tonleiter", Group.Voice, sound =>
        {
            between(sound, "voice.choir", "shape.cluster", 0.4);
            magnet(sound, PrismaMagnetTarget.Scale);
            relief(sound, 6_500, 9);
            fade(sound, 0.35, blur: 120);
            spread(sound, 1.0, 0.6, 0.2, 0.4);
            envelope(sound, 300, 1_000, 1.0, 1_700);
            hall(sound, 0.32, 4.6, 0.85);
        }),

        // ---- Saiten und Bläser ----
        create("silk-violin", "Silk Violin", "Seidene Geige", Group.Acoustic, sound =>
        {
            between(sound, "strings.violin", "winds.flute", 0.3);
            relief(sound, 8_000, 9);
            spread(sound, 0.4, 0.2, 0.3, 0.1);
            envelope(sound, 80, 1_000, 1.0, 380);
            hall(sound, 0.18, 2.2);
        }),
        create("glass-clarinet", "Glass Clarinet", "Gläserne Klarinette", Group.Acoustic, sound =>
        {
            between(sound, "winds.clarinet", "struck.glass", 0.3);
            split(sound, 0.0, 0.3, 0.1, 0.2);
            relief(sound, 6_000, 12);
            spread(sound, 0.45, 0.2, 0.3, 0.15);
            envelope(sound, 40, 1_000, 1.0, 320);
            hall(sound, 0.2, 2.4);
        }),
        create("morning-horns", "Morning Horns", "Morgenhörner", Group.Acoustic, sound =>
        {
            between(sound, "winds.horn", "strings.ensemble", 0.3);
            relief(sound, 1_600, 12, 0.1, 1.8);
            fade(sound, 0.3);
            spread(sound, 0.6, 0.2, 0.3, 0.25);
            unison(sound, 2, 7);
            envelope(sound, 90, 1_000, 1.0, 500);
            sweep(sound, 260, 900, 0.6);
            sound.VelocityOctaves = 1.0;
            hall(sound, 0.22, 2.6);
        }),
        create("bow-and-breath", "Bow And Breath", "Bogen und Atem", Group.Acoustic, sound =>
        {
            between(sound, "strings.cello", "winds.bamboo", 0.45);
            sound.Sources[1].levels(noise: 0.8);
            relief(sound, 6_500, 9);
            spread(sound, 0.5, 0.3, 0.3, 0.15);
            envelope(sound, 100, 1_000, 1.0, 480);
            sway(sound, 0.21, Target.MorphNoise, 0.4);
            hall(sound, 0.2, 2.4);
        }),
        create("chamber-of-mirrors", "Chamber Of Mirrors", "Spiegelkammer", Group.Acoustic, sound =>
        {
            between(sound, "strings.ensemble", "strings.violin", 0.5);
            relief(sound, 5_200, 9);
            fade(sound, 0.2, blur: 40);
            spread(sound, 0.95, 0.4, 0.3, 0.4);
            unison(sound, 3, 11, 0.8);
            envelope(sound, 150, 1_000, 1.0, 650);
            hall(sound, 0.24, 2.8);
        }),
        create("wooden-wind", "Wooden Wind", "Hölzerner Wind", Group.Acoustic, sound =>
        {
            between(sound, "winds.bamboo", "struck.marimba", 0.35);
            split(sound, 0.1, 0.3, 0.55, 0.3);
            relief(sound, 7_000, 9);
            spread(sound, 0.5, 0.2, 0.3, 0.15);
            envelope(sound, 6, 1_000, 1.0, 420);
            hall(sound, 0.22, 2.4);
        }),
        create("cathedral-organ", "Coloured Windows", "Kirchenfenster", Group.Acoustic, sound =>
        {
            between(sound, "winds.organ", "winds.clarinet", 0.3);
            relief(sound, 8_000, 6);
            spread(sound, 0.75, 0.3, 0.2, 0.25, PrismaFanPattern.Alternating);
            envelope(sound, 30, 1_000, 1.0, 500);
            hall(sound, 0.4, 5.5, 0.95);
        }),
        create("ghost-quartet", "Ghost Quartet", "Geisterquartett", Group.Acoustic, sound =>
        {
            between(sound, "strings.violin", "nature.wind", 0.35);
            split(sound, 0.0, 0.0, 0.6, 0.7);
            sound.Sources[1].levels(noise: 0.7);
            relief(sound, 4_800, 12);
            fade(sound, 0.3, blur: 200);
            spread(sound, 0.8, 0.5, 0.25, 0.4);
            envelope(sound, 260, 1_000, 1.0, 1_100);
            hall(sound, 0.32, 4.2, 0.85);
        }),

        // ---- Glas und Glocken ----
        create("prism-bells", "Prism Bells", "Prismenglocken", Group.Glass, sound =>
        {
            between(sound, "struck.bell", "struck.glass", 0.4);
            relief(sound, 9_000, 9);
            spread(sound, 0.85, 0.3, 0.3, 0.2);
            envelope(sound, 1, 1_000, 1.0, 1_800);
            hall(sound, 0.24, 3.2);
        }),
        create("tuned-bells", "Bells In Tune", "Glocken im Akkord", Group.Glass, sound =>
        {
            between(sound, "struck.bell", "struck.plate", 0.3);
            magnet(sound, PrismaMagnetTarget.Chord);
            relief(sound, 8_500, 9);
            spread(sound, 0.8, 0.3, 0.3, 0.25);
            envelope(sound, 1, 1_000, 1.0, 1_900);
            hall(sound, 0.26, 3.4);
        }),
        create("frozen-bowl", "Frozen Bowl", "Gefrorene Klangschale", Group.Glass, sound =>
        {
            between(sound, "struck.bowl", "voice.choir", 0.25);
            sound.Sources[0].path(0.0, 0.03);
            relief(sound, 6_000, 9);
            fade(sound, 0.4);
            spread(sound, 0.8, 0.5, 0.2, 0.5);
            envelope(sound, 120, 1_000, 1.0, 2_600);
            hall(sound, 0.34, 5.0, 0.9);
        }),
        create("music-box-moon", "Music Box Moon", "Spieluhrmond", Group.Glass, sound =>
        {
            between(sound, "struck.musicbox", "struck.chimes", 0.3);
            relief(sound, 10_000, 9);
            spread(sound, 0.7, 0.3, 0.3, 0.15);
            envelope(sound, 1, 1_000, 1.0, 1_100);
            echo(sound, 0.16);
            hall(sound, 0.24, 2.8);
        }),
        create("ice-harp", "Ice Harp", "Eisharfe", Group.Glass, sound =>
        {
            between(sound, "strings.harp", "struck.glass", 0.45);
            relief(sound, 8_000, 9);
            spread(sound, 0.8, 0.3, 0.4, 0.15);
            envelope(sound, 1, 1_000, 1.0, 1_300);
            hall(sound, 0.26, 3.0);
        }),
        create("bent-steel", "Bent Steel", "Gebogener Stahl", Group.Glass, sound =>
        {
            between(sound, "struck.plate", "struck.bowl", 0.35);
            refract(sound, 0.12, 0.1);
            relief(sound, 7_000, 9);
            spread(sound, 0.9, 0.4, 0.4, 0.3);
            envelope(sound, 1, 1_000, 1.0, 2_200);
            hall(sound, 0.28, 3.8);
        }),
        create("wind-chime-garden", "Chime Garden", "Windspielgarten", Group.Glass, sound =>
        {
            between(sound, "struck.chimes", "shape.stardust", 0.45);
            magnet(sound, PrismaMagnetTarget.Scale);
            relief(sound, 9_500, 6);
            spread(sound, 1.0, 0.6, 0.3, 0.3);
            envelope(sound, 1, 1_000, 1.0, 1_700);
            hall(sound, 0.32, 4.0, 0.85);
        }),
        create("singing-goblet", "Singing Goblet", "Singender Kelch", Group.Glass, sound =>
        {
            between(sound, "struck.glass", "winds.flute", 0.35);
            split(sound, 0.0, 0.2, 1.0, 0.8);
            sound.Sources[1].levels(noise: 0.4);
            relief(sound, 7_500, 9);
            spread(sound, 0.7, 0.4, 0.3, 0.3);
            envelope(sound, 220, 1_000, 1.0, 1_300);
            hall(sound, 0.28, 3.6);
        }),

        // ---- Tasten und Gezupftes ----
        create("light-piano", "Light Piano", "Lichtklavier", Group.Keys, sound =>
        {
            between(sound, "strings.piano", "struck.tine", 0.3);
            relief(sound, 7_000, 9);
            sound.VelocityOctaves = 1.0;
            spread(sound, 0.5, 0.1, 0.3, 0.1);
            envelope(sound, 1, 1_000, 1.0, 320);
            hall(sound, 0.16, 2.0);
        }),
        create("soft-tines", "Soft Tines", "Weiche Zungen", Group.Keys, sound =>
        {
            between(sound, "struck.tine", "shape.soft", 0.2);
            relief(sound, 4_200, 9);
            sound.VelocityOctaves = 1.6;
            spread(sound, 0.6, 0.5, 0.9, 0.2);
            envelope(sound, 1, 1_000, 1.0, 340);
            chorus(sound, 0.25);
            hall(sound, 0.14, 1.8);
        }),
        create("nylon-prism", "Nylon Prism", "Nylonprisma", Group.Keys, sound =>
        {
            between(sound, "strings.guitar", "strings.harp", 0.35);
            relief(sound, 6_500, 9);
            sound.VelocityOctaves = 1.0;
            spread(sound, 0.55, 0.1, 0.3, 0.1);
            envelope(sound, 1, 1_000, 1.0, 420);
            hall(sound, 0.18, 2.0);
        }),
        create("piano-to-choir", "Piano Becomes Choir", "Klavier wird Chor", Group.Keys, sound =>
        {
            between(sound, "strings.piano", "voice.choir", 0.0);
            sound.Modulate(Origin.Envelope2, Target.Morph, 0.85);
            sound.ModulationEnvelopes[1].AttackMilliseconds = 1_800;
            relief(sound, 6_500, 9);
            spread(sound, 0.7, 0.3, 0.3, 0.2);
            envelope(sound, 1, 1_000, 1.0, 1_000);
            hall(sound, 0.26, 3.2);
        }),
        create("kalimba-rain", "Kalimba Rain", "Kalimbaregen", Group.Keys, sound =>
        {
            between(sound, "struck.kalimba", "struck.marimba", 0.35);
            relief(sound, 7_500, 9);
            spread(sound, 0.6, 0.1, 0.3, 0.1);
            envelope(sound, 1, 1_000, 1.0, 600);
            echo(sound, 0.2);
            hall(sound, 0.18, 2.0);
        }),
        create("prime-pluck", "Prime Pluck", "Primzahlzupfer", Group.Keys, sound =>
        {
            between(sound, "shape.primes", "strings.harp", 0.5);
            split(sound, 0.0, 0.25, 1.0, 1.0);
            relief(sound, 2_500, 18, 0.2, 2.6);
            fade(sound, 0.0, 0.25);
            spread(sound, 0.75, 0.2, 0.3, 0.1);
            envelope(sound, 1, 900, 0.0, 380);
            sweep(sound, 1, 260);
            echo(sound, 0.2);
            hall(sound, 0.14, 1.6);
        }),
        create("glass-marimba", "Glass Marimba", "Glasmarimba", Group.Keys, sound =>
        {
            between(sound, "struck.marimba", "struck.glass", 0.45);
            relief(sound, 8_000, 9);
            spread(sound, 0.65, 0.2, 0.3, 0.1);
            envelope(sound, 1, 1_000, 1.0, 700);
            hall(sound, 0.2, 2.4);
        }),
        create("velocity-prism", "Touch Prism", "Anschlagprisma", Group.Keys, sound =>
        {
            between(sound, "strings.guitar", "struck.chimes", 0.4);
            sound.VelocityToMorph = 0.9;
            relief(sound, 7_000, 9);
            spread(sound, 0.65, 0.2, 0.3, 0.1);
            envelope(sound, 1, 1_000, 1.0, 800);
            hall(sound, 0.2, 2.4);
        }),

        // ---- Bässe ----
        create("solid-spectrum", "Solid Spectrum", "Festes Spektrum", Group.Bass, sound =>
        {
            between(sound, "shape.saw", "shape.odd", 0.35);
            relief(sound, 420, 24, 0.2, 2.4);
            sound.BassGuard = 1.0;
            fade(sound, 0.0);
            spread(sound, 0.35, 0.2, 0.3, 0.0);
            envelope(sound, 1, 700, 0.75, 130);
            sweep(sound, 1, 240, 0.15);
            drive(sound, 0.18);
        }),
        create("bowed-depth", "Bowed Depth", "Gestrichene Tiefe", Group.Bass, sound =>
        {
            between(sound, "strings.cello", "shape.saw", 0.4);
            relief(sound, 1_100, 12, 0.1);
            sound.BassGuard = 1.0;
            spread(sound, 0.4, 0.2, 0.3, 0.15);
            envelope(sound, 35, 1_000, 1.0, 260);
            hall(sound, 0.08, 1.4);
        }),
        create("throat-engine", "Throat Engine", "Kehlmotor", Group.Bass, sound =>
        {
            between(sound, "voice.throat", "shape.pulse", 0.5);
            relief(sound, 700, 36, 0.6, type: PrismaReliefType.Vowel, keyTracking: 0.0);
            sound.BassGuard = 1.0;
            spread(sound, 0.4, 0.2, 0.3, 0.0);
            envelope(sound, 3, 800, 0.85, 140);
            sway(sound, 1.7, Target.Cutoff, 0.3);
            drive(sound, 0.25);
        }),
        create("plucked-iron", "Plucked Iron", "Gezupftes Eisen", Group.Bass, sound =>
        {
            between(sound, "strings.guitar", "shape.saw", 0.35);
            split(sound, 0.0, 0.5, 0.2, 0.0);
            relief(sound, 900, 18, 0.15, 1.8);
            sound.BassGuard = 1.0;
            spread(sound, 0.35, 0.1, 0.3, 0.0);
            envelope(sound, 1, 1_400, 0.3, 160);
            sweep(sound, 1, 320);
        }),
        create("sub-prism", "Sub Prism", "Unterlicht", Group.Bass, sound =>
        {
            between(sound, "shape.soft", "shape.octaves", 0.2);
            relief(sound, 500, 24);
            sound.BassGuard = 1.0;
            spread(sound, 0.2, 0.1, 0.3, 0.0);
            envelope(sound, 4, 900, 0.9, 180);
            drive(sound, 0.12);
        }),
        create("steep-wall", "Steep Wall", "Steile Wand", Group.Bass, sound =>
        {
            between(sound, "shape.saw", "shape.primes", 0.3);
            relief(sound, 260, 144, 0.7, 3.4);
            sound.BassGuard = 1.0;
            spread(sound, 0.45, 0.2, 0.3, 0.0);
            envelope(sound, 1, 600, 0.6, 120);
            sweep(sound, 1, 420, 0.1);
        }),
        create("horn-floor", "Horn Floor", "Hornboden", Group.Bass, sound =>
        {
            between(sound, "winds.horn", "shape.soft", 0.35);
            relief(sound, 800, 12, 0.1, 1.2);
            sound.BassGuard = 1.0;
            unison(sound, 2, 5);
            spread(sound, 0.4, 0.2, 0.3, 0.1);
            envelope(sound, 18, 900, 0.9, 220);
            sweep(sound, 40, 500, 0.4);
        }),
        create("metal-root", "Metal Root", "Metallwurzel", Group.Bass, sound =>
        {
            between(sound, "shape.saw", "struck.plate", 0.4);
            split(sound, 0.25, 0.3, 0.6, 0.6);
            magnet(sound, PrismaMagnetTarget.Scale);
            relief(sound, 1_200, 18, 0.2, 1.4);
            sound.BassGuard = 1.0;
            spread(sound, 0.5, 0.2, 0.3, 0.1);
            envelope(sound, 1, 1_200, 0.4, 200);
            sweep(sound, 1, 380);
            drive(sound, 0.2);
        }),

        // ---- Melodie ----
        create("laser-violin", "Beam Violin", "Strahlengeige", Group.Lead, sound =>
        {
            between(sound, "strings.violin", "shape.saw", 0.5);
            relief(sound, 5_500, 12, 0.15);
            solo(sound, 70);
            unison(sound, 2, 7);
            spread(sound, 0.45, 0.2, 0.3, 0.1);
            envelope(sound, 18, 1_000, 1.0, 260);
            echo(sound, 0.18);
            hall(sound, 0.16, 2.2);
        }),
        create("human-lead", "Human Lead", "Menschliche Führung", Group.Lead, sound =>
        {
            between(sound, "voice.woman", "shape.pulse", 0.4);
            relief(sound, 6_500, 12, 0.1);
            solo(sound, 80);
            spread(sound, 0.4, 0.2, 0.3, 0.1);
            envelope(sound, 25, 1_000, 1.0, 280);
            echo(sound, 0.18);
            hall(sound, 0.16, 2.2);
        }),
        create("hollow-star", "Hollow Star", "Hohler Stern", Group.Lead, sound =>
        {
            between(sound, "shape.odd", "winds.clarinet", 0.5);
            relief(sound, 3_600, 12, 0.15, 1.0);
            solo(sound, 60);
            spread(sound, 0.4, 0.2, 0.3, 0.05);
            envelope(sound, 8, 1_000, 1.0, 240);
            sweep(sound, 5, 500, 0.3);
            echo(sound, 0.2);
        }),
        create("bright-comet", "Bright Comet", "Heller Komet", Group.Lead, sound =>
        {
            between(sound, "shape.saw", "shape.wave", 0.3);
            relief(sound, 3_200, 24, 0.3, 2.0);
            unison(sound, 3, 12);
            spread(sound, 0.7, 0.3, 0.3, 0.1);
            envelope(sound, 3, 1_000, 0.9, 320);
            sweep(sound, 2, 600, 0.3);
            echo(sound, 0.2);
            hall(sound, 0.16, 2.2);
        }),
        create("flute-machine", "Flute Machine", "Flötenmaschine", Group.Lead, sound =>
        {
            between(sound, "winds.flute", "shape.pulse", 0.35);
            relief(sound, 6_000, 9);
            solo(sound, 45);
            spread(sound, 0.4, 0.2, 0.3, 0.05);
            envelope(sound, 20, 1_000, 1.0, 220);
            echo(sound, 0.18);
            hall(sound, 0.14, 1.8);
        }),
        create("comb-whistle", "Comb Whistle", "Kammpfeife", Group.Lead, sound =>
        {
            between(sound, "shape.saw", "winds.flute", 0.35);
            relief(sound, 262, 60, 0.8, type: PrismaReliefType.Comb, keyTracking: 1.0);
            solo(sound, 60);
            spread(sound, 0.5, 0.3, 0.4, 0.1);
            envelope(sound, 10, 1_000, 1.0, 260);
            sway(sound, 0.35, Target.Cutoff, 0.12);
            echo(sound, 0.2);
            hall(sound, 0.14, 1.8);
        }),
        create("horn-of-glass", "Horn Of Glass", "Horn aus Glas", Group.Lead, sound =>
        {
            between(sound, "winds.horn", "struck.glass", 0.35);
            split(sound, 0.0, 0.4, 0.0, 0.3);
            relief(sound, 5_000, 9);
            spread(sound, 0.5, 0.2, 0.3, 0.15);
            envelope(sound, 45, 1_000, 1.0, 380);
            hall(sound, 0.24, 2.8);
        }),
        create("undertone-lead", "Undertone Lead", "Untertonführung", Group.Lead, sound =>
        {
            between(sound, "shape.saw", "shape.mirror", 0.35);
            magnet(sound, PrismaMagnetTarget.Scale);
            relief(sound, 4_500, 12, 0.1);
            solo(sound, 60);
            spread(sound, 0.55, 0.3, 0.3, 0.1);
            envelope(sound, 8, 1_000, 1.0, 300);
            echo(sound, 0.2);
            hall(sound, 0.16, 2.2);
        }),

        // ---- Bewegung und Landschaften ----
        create("light-sequence", "Light Sequence", "Lichtfolge", Group.Motion, sound =>
        {
            between(sound, "shape.saw", "struck.plate", 0.2);
            sound.Sources[1].path(0.0, 0.03);
            magnet(sound, PrismaMagnetTarget.Chord);
            relief(sound, 1_800, 24, 0.3);
            steps(sound, Target.Cutoff, 0.5, [0.9, 0.1, 0.5, 0.2, 1.0, 0.3, 0.6, 0.0]);
            spread(sound, 0.8, 0.3, 0.3, 0.1);
            envelope(sound, 3, 1_000, 1.0, 380);
            echo(sound, 0.2);
            hall(sound, 0.16, 2.2);
        }),
        create("colour-wheel", "Colour Wheel", "Farbrad", Group.Motion, sound =>
        {
            between(sound, "shape.primes", "shape.odd", 0.5);
            steps(sound, Target.Morph, 0.5, [-1.0, -0.4, 0.8, 0.1, -0.7, 1.0, 0.3, -0.2]);
            relief(sound, 3_800, 12, 0.15);
            spread(sound, 0.85, 0.4, 0.4, 0.1);
            envelope(sound, 4, 1_000, 1.0, 420);
            echo(sound, 0.22);
            hall(sound, 0.16, 2.2);
        }),
        create("rotating-comb", "Rotating Comb", "Kreisender Kamm", Group.Motion, sound =>
        {
            between(sound, "strings.ensemble", "shape.saw", 0.5);
            relief(sound, 500, 40, 0.7, type: PrismaReliefType.Comb, keyTracking: 0.0);
            sway(sound, 0.1, Target.Cutoff, 0.4, WaveLfoShape.Triangle);
            spread(sound, 0.9, 0.5, 0.2, 0.3);
            envelope(sound, 200, 1_000, 1.0, 1_200);
            hall(sound, 0.24, 3.2);
        }),
        create("breathing-lattice", "Breathing Lattice", "Atmendes Gitter", Group.Motion, sound =>
        {
            between(sound, "shape.fibonacci", "voice.choir", 0.4);
            sway(sound, 0.25, Target.Amplitude, 0.3);
            sound.Modulate(Origin.Lfo2, Target.Stretch, 0.08);
            sound.Lfos[1].RateHz = 0.09;
            relief(sound, 5_500, 9);
            fade(sound, 0.3, blur: 100);
            spread(sound, 0.95, 0.6, 0.3, 0.4);
            envelope(sound, 300, 1_000, 1.0, 1_500);
            hall(sound, 0.3, 4.2, 0.85);
        }),
        create("star-dust-field", "Stardust Field", "Sternenstaubfeld", Group.Motion, sound =>
        {
            between(sound, "shape.stardust", "winds.organ", 0.25);
            magnet(sound, PrismaMagnetTarget.Scale);
            sound.Sources[0].path(1.4);
            relief(sound, 9_000, 6);
            spread(sound, 1.0, 0.8, 0.3, 0.3);
            envelope(sound, 300, 1_000, 1.0, 2_000);
            hall(sound, 0.38, 5.5, 0.95);
        }),
        create("ocean-organ", "Ocean Organ", "Meeresorgel", Group.Motion, sound =>
        {
            between(sound, "nature.waves", "winds.organ", 0.6);
            split(sound, 1.0, 1.0, 0.5, 0.0);
            sound.Sources[0].levels(noise: 0.8);
            relief(sound, 3_600, 9);
            spread(sound, 0.9, 0.5, 0.15, 0.4);
            envelope(sound, 600, 1_000, 1.0, 2_200);
            hall(sound, 0.34, 5.0, 0.9);
        }),
        create("falling-metal", "Falling Metal", "Fallendes Metall", Group.Motion, sound =>
        {
            between(sound, "shape.cluster", "struck.bowl", 0.35);
            sound.Modulate(Origin.Envelope2, Target.Shift, -0.4);
            sound.ModulationEnvelopes[1].AttackMilliseconds = 6_000;
            relief(sound, 6_000, 9);
            fade(sound, 0.2, 0.15);
            spread(sound, 1.0, 0.6, 0.25, 0.4);
            envelope(sound, 40, 1_000, 1.0, 2_600);
            hall(sound, 0.36, 5.5, 0.95);
        }),
        create("live-prism", "Live Prism", "Live-Prisma", Group.Motion, sound =>
        {
            between(sound, "strings.ensemble", "voice.choir", 0.5);
            sound.Sources[1].Kind = PrismaSourceKind.Live;
            sound.Sources[1].path(0.0);
            split(sound, 0.0, 0.7, 0.9, 0.8);
            relief(sound, 9_000, 6);
            spread(sound, 0.7, 0.3, 0.3, 0.2);
            envelope(sound, 30, 1_000, 1.0, 500);
            hall(sound, 0.2, 2.6);
        }),
    ];
}
