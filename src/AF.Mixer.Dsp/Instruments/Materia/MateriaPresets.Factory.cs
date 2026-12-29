using AF.Mixer.Dsp.Instruments.Wave;
using static AF.Mixer.Dsp.Instruments.Materia.MateriaCoupling;
using static AF.Mixer.Dsp.Instruments.Materia.MateriaFrictionKind;
using static AF.Mixer.Dsp.Instruments.Materia.MateriaModDestination;
using static AF.Mixer.Dsp.Instruments.Materia.MateriaModSource;
using static AF.Mixer.Dsp.Instruments.Materia.MateriaShape;
using static AF.Mixer.Dsp.Instruments.Materia.MateriaStrikeKind;
using Group = AF.Mixer.Dsp.Instruments.Materia.MateriaPresetCategories;

namespace AF.Mixer.Dsp.Instruments.Materia;

/// <summary>Die Werksklänge von AF Materia: acht Gruppen zu je acht Klängen.</summary>
public static partial class MateriaPresets
{
    // Pegelabgleich in dB je Klang (gemessen wie in InstrumentLevelCalibration beschrieben).
    private static readonly Dictionary<string, double> s_trims = new(StringComparer.Ordinal)
    {
        ["moonwood"] = 0.3, // gemessen -20.3 LUFS
        ["nylon"] = 7.6, // gemessen -27.6 LUFS
        ["glass-harp"] = 3.5, // gemessen -23.5 LUFS
        ["sitar-dust"] = 3.3, // gemessen -23.3 LUFS
        ["koto-rain"] = 6.3, // gemessen -26.3 LUFS
        ["steel-thread"] = 0.6, // gemessen -20.6 LUFS
        ["rubber-band"] = 6.1, // gemessen -26.1 LUFS
        ["thumb-piano"] = 3.1, // gemessen -23.1 LUFS
        ["rosewood"] = 4.4, // gemessen -24.4 LUFS
        ["vibes"] = 2.7, // gemessen -22.7 LUFS
        ["clay-pot"] = 8.9, // gemessen -30.6 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["tuned-skins"] = 5.4, // gemessen -26.7 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["stone-steps"] = 4.4, // gemessen -24.4 LUFS
        ["felt-hammer"] = 10.3, // gemessen -30.3 LUFS
        ["music-box"] = 4.1, // gemessen -24.1 LUFS
        ["paper-drum"] = 2.7, // gemessen -26.7 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["solo-cello"] = -9.8, // gemessen -10.2 LUFS
        ["bowed-glass"] = -4.1, // gemessen -15.9 LUFS
        ["wood-flute"] = 0.7, // gemessen -20.7 LUFS
        ["string-section"] = -7.9, // gemessen -12.1 LUFS
        ["bottle-choir"] = 0.9, // gemessen -20.9 LUFS; gehalten
        ["rusty-fiddle"] = -9.2, // gemessen -10.8 LUFS
        ["pluck-and-bow"] = -2.2, // gemessen -17.8 LUFS; gehalten
        ["saw-song"] = 3.5, // gemessen -23.5 LUFS
        ["cathedral"] = -3.5, // gemessen -16.5 LUFS
        ["tubular"] = -1.2, // gemessen -18.8 LUFS
        ["gong-sun"] = 5.4, // gemessen -25.4 LUFS
        ["singing-bowl"] = 0.2, // gemessen -20.2 LUFS; gehalten
        ["ice-chimes"] = 6.5, // gemessen -26.5 LUFS
        ["anvil"] = 1.8, // gemessen -21.8 LUFS
        ["wire-spring"] = -5.4, // gemessen -14.6 LUFS
        ["tin-toys"] = 8.1, // gemessen -28.1 LUFS
        ["upright"] = 6.9, // gemessen -26.9 LUFS
        ["iron-bass"] = -1.9, // gemessen -18.1 LUFS
        ["sub-membrane"] = 5.0, // gemessen -25.0 LUFS
        ["growl"] = -7.7, // gemessen -12.3 LUFS
        ["tube-bass"] = 10.7, // gemessen -30.7 LUFS
        ["slap-spring"] = 4.6, // gemessen -24.6 LUFS
        ["deep-bar"] = 1.8, // gemessen -21.8 LUFS
        ["legato-gum"] = 2.8, // gemessen -22.8 LUFS
        ["breathing-stone"] = -0.3, // gemessen -19.7 LUFS; gehalten
        ["glass-tide"] = -4.7, // gemessen -15.3 LUFS; gehalten
        ["warm-current"] = -7.9, // gemessen -12.1 LUFS; gehalten
        ["organ-of-pipes"] = -1.2, // gemessen -18.8 LUFS
        ["frozen-choir"] = 4.7, // gemessen -24.7 LUFS; gehalten
        ["spark-field"] = -8.3, // gemessen -11.7 LUFS; gehalten
        ["cloud-harp"] = 8.3, // gemessen -28.3 LUFS
        ["slow-metal"] = 0.6, // gemessen -20.6 LUFS; gehalten
        ["bouncing-ball"] = 4.1, // gemessen -24.1 LUFS
        ["sixteenth-hammer"] = 0.2, // gemessen -20.2 LUFS
        ["stepping-stones"] = 4.8, // gemessen -24.8 LUFS
        ["bow-pulse"] = -13.8, // gemessen -6.2 LUFS
        ["clockwork"] = 4.1, // gemessen -24.1 LUFS
        ["wobble-plate"] = 6.2, // gemessen -26.2 LUFS
        ["rain-sticks"] = 4.3, // gemessen -24.3 LUFS
        ["morse"] = 9.6, // gemessen -30.4 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["foreign-body"] = -0.0, // gemessen -20.0 LUFS
        ["bent-space"] = 1.9, // gemessen -21.9 LUFS
        ["liquid-steel"] = 1.6, // gemessen -21.6 LUFS
        ["insect"] = 2.3, // gemessen -22.3 LUFS
        ["reverse-gravity"] = -6.0, // gemessen -14.0 LUFS; gehalten
        ["machine-room"] = -4.0, // gemessen -16.0 LUFS
        ["whale-metal"] = 1.1, // gemessen -21.1 LUFS; gehalten
        ["broken-star"] = -1.9, // gemessen -18.1 LUFS
    };

    private static List<(InstrumentPreset<MateriaParameters> Preset, string Category)> createAll() =>
    [
        // ---- Zupfen ----
        create("moonwood", "Moonwood", "Mondholz", Group.Pluck, StretchedString, 0.62, 3.4, 0.24, sound =>
        {
            strike(sound, Pick, 0.55, 0.2);
            second(sound, Plate, 0.36, 0.9, Series, 0.42);
            sound.Sympathetic = 0.15;
            hall(sound, 0.18);
        }),
        create("nylon", "Nylon Heart", "Nylonherz", Group.Pluck, StretchedString, 0.42, 2.2, 0.3, sound =>
        {
            strike(sound, Finger, 0.6, 0.25);
            second(sound, Plate, 0.28, 0.45, Series, 0.5, pitch: -5);
            sound.Bodies[0].Tension = 0.12;
            hall(sound, 0.14);
        }),
        create("glass-harp", "Glass Harp", "Glasharfe", Group.Pluck, StretchedString, 0.86, 5.0, 0.17, sound =>
        {
            strike(sound, Pick, 0.7, 0.08);
            second(sound, Glass, 0.8, 4.0, Interaction, 0.3, pitch: 12);
            release(sound, 1_500);
            hall(sound, 0.28, 3.2);
        }),
        create("sitar-dust", "Sitar Dust", "Sitarstaub", Group.Pluck, StretchedString, 0.88, 5.5, 0.1, sound =>
        {
            strike(sound, Pick, 0.72, 0.15);
            sound.Bodies[0].Rattle = 0.55;
            sound.Bodies[0].Tension = 0.25;
            second(sound, Skin, 0.35, 0.5, Series, 0.3, pitch: -12);
            sound.Sympathetic = 0.45;
            hall(sound, 0.16);
        }),
        create("koto-rain", "Koto Rain", "Kotoregen", Group.Pluck, StretchedString, 0.7, 2.4, 0.08, sound =>
        {
            strike(sound, Pick, 0.8, 0.3);
            sound.Bodies[0].Tension = 0.45;
            second(sound, Tube, 0.3, 0.35, Series, 0.35);
            echo(sound, 0.16);
            hall(sound, 0.18);
        }),
        create("steel-thread", "Steel Thread", "Stahlfaden", Group.Pluck, StretchedString, 0.96, 6.0, 0.14, sound =>
        {
            strike(sound, Pick, 0.85, 0.25);
            sound.Bodies[0].Partials = 80;
            sound.Unison = 2;
            sound.UnisonCents = 5;
            second(sound, Plate, 0.4, 0.6, Series, 0.3);
            chorus(sound, 0.2);
            hall(sound, 0.15);
        }),
        create("rubber-band", "Rubber Band", "Gummiband", Group.Pluck, StretchedString, 0.08, 0.7, 0.35, sound =>
        {
            strike(sound, Finger, 0.85, 0.2);
            sound.Bodies[0].Tension = 0.85;
            second(sound, Tube, 0.2, 0.25, Series, 0.55);
        }),
        create("thumb-piano", "Thumb Piano", "Daumenklavier", Group.Pluck, Bar, 0.72, 1.6, 0.38, sound =>
        {
            strike(sound, Finger, 0.9, 0.3);
            sound.Bodies[0].Rattle = 0.2;
            second(sound, Tube, 0.25, 0.4, Series, 0.5);
            hall(sound, 0.14);
        }),

        // ---- Schlagen ----
        create("rosewood", "Rosewood Marimba", "Rosenholz-Marimba", Group.Strike, Bar, 0.27, 1.5, 0.46, sound =>
        {
            strike(sound, Felt, 0.75, 0.12);
            second(sound, Tube, 0.3, 0.8, Series, 0.55);
            hall(sound, 0.16);
        }),
        create("vibes", "Slow Vibraphone", "Langsames Vibrafon", Group.Strike, Bar, 0.92, 7.0, 0.44, sound =>
        {
            strike(sound, Felt, 0.7, 0.05);
            second(sound, Tube, 0.6, 3.0, Series, 0.35);
            lfo(sound, 0, WaveLfoShape.Sine, 4.6);
            sound.Lfos[0].IsPerVoice = false;
            sound.Modulate(Lfo1, Amplitude, 0.22);
            release(sound, 900);
            hall(sound, 0.22);
        }),
        create("clay-pot", "Clay Pots", "Tontöpfe", Group.Strike, Skin, 0.34, 0.5, 0.42, sound =>
        {
            strike(sound, Finger, 0.7, 0.35);
            sound.Bodies[0].Tension = 0.3;
            second(sound, Tube, 0.42, 0.45, Interaction, 0.6, pitch: -7);
            hall(sound, 0.14);
        }),
        create("tuned-skins", "Tuned Skins", "Gestimmte Felle", Group.Strike, Skin, 0.28, 1.1, 0.36, sound =>
        {
            strike(sound, Wood, 0.55, 0.3);
            sound.Bodies[0].Tension = 0.4;
            second(sound, Skin, 0.24, 0.8, Interaction, 0.5, pitch: -12);
            hall(sound, 0.18, 1.6);
        }),
        create("stone-steps", "Stone Steps", "Steinstufen", Group.Strike, Bar, 0.5, 0.9, 0.3, sound =>
        {
            strike(sound, Wood, 0.8, 0.35);
            second(sound, Plate, 0.48, 0.7, Series, 0.3);
            hall(sound, 0.26, 2.8, 0.75);
        }),
        create("felt-hammer", "Felt Hammer", "Filzhammer", Group.Strike, StretchedString, 0.8, 7.0, 0.12, sound =>
        {
            strike(sound, Felt, 0.6, 0.18);
            sound.Unison = 2;
            sound.UnisonCents = 2.5;
            second(sound, Plate, 0.3, 0.7, Series, 0.35, pitch: -12);
            sound.Sympathetic = 0.12;
            sound.AmplitudeEnvelope.ReleaseMilliseconds = 260;
            hall(sound, 0.18);
        }),
        create("music-box", "Winter Music Box", "Winter-Spieluhr", Group.Strike, Bar, 0.96, 4.5, 0.2, sound =>
        {
            strike(sound, Metal, 0.45, 0.12);
            sound.Bodies[0].PitchSemitones = 12;
            second(sound, Plate, 0.3, 0.3, Series, 0.25);
            release(sound, 1_800);
            hall(sound, 0.28, 3.0);
        }),
        create("paper-drum", "Paper Drum", "Papiertrommel", Group.Strike, Skin, 0.1, 0.35, 0.4, sound =>
        {
            strike(sound, Wood, 0.7, 0.55);
            sound.Bodies[0].Rattle = 0.3;
            second(sound, Tube, 0.15, 0.2, Series, 0.4);
        }),

        // ---- Streichen und Blasen ----
        create("solo-cello", "Dark Cello", "Dunkles Cello", Group.Bow, StretchedString, 0.55, 2.0, 0.11, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.85, 0.5, 0.5, 0.18, 160, 260);
            second(sound, Plate, 0.3, 0.5, Series, 0.5, pitch: -12);
            sound.Lfos[2].RateHz = 5.4;
            sound.Lfos[2].DelayMilliseconds = 350;
            sound.Lfos[2].FadeMilliseconds = 700;
            sound.Lfos[2].IsPerVoice = true;
            sound.Modulate(Lfo3, Pitch, 0.006);
            hall(sound, 0.22);
        }),
        create("bowed-glass", "Bowed Glass", "Gestrichenes Glas", Group.Bow, Glass, 0.78, 5.0, 0.3, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.75, 0.25, 0.4, 0.05, 500, 700);
            second(sound, Glass, 0.8, 5.0, Interaction, 0.35, pitch: 0.1);
            release(sound, 1_600);
            hall(sound, 0.3, 3.4);
        }),
        create("wood-flute", "Wooden Flute", "Holzflöte", Group.Bow, Tube, 0.4, 0.8, 0.16, sound =>
        {
            rub(sound, MateriaFrictionKind.Breath, 0.85, 0.35, 0.5, 0.3, 60, 120, 0.15);
            strike(sound, Finger, 0.7, 0.8, 0.15);
            release(sound, 180);
            sound.Lfos[2].DelayMilliseconds = 300;
            sound.Lfos[2].FadeMilliseconds = 600;
            sound.Lfos[2].IsPerVoice = true;
            sound.Modulate(Lfo3, FrictionLevel, 0.12);
            hall(sound, 0.22);
        }),
        create("string-section", "Four Bows", "Vier Bögen", Group.Bow, StretchedString, 0.6, 1.8, 0.13, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.8, 0.45, 0.5, 0.25, 240, 380);
            sound.Unison = 4;
            sound.UnisonCents = 11;
            sound.VoiceCount = 32;
            sound.Humanize = 0.6;
            second(sound, Plate, 0.3, 0.4, Series, 0.4, pitch: -7);
            release(sound, 420);
            hall(sound, 0.26, 2.8);
        }),
        create("bottle-choir", "Bottle Choir", "Flaschenchor", Group.Bow, Tube, 0.62, 1.4, 0.2, sound =>
        {
            rub(sound, MateriaFrictionKind.Breath, 0.8, 0.15, 0.4, 0.5, 220, 320);
            second(sound, Tube, 0.6, 1.2, Interaction, 0.45, pitch: 0.12);
            sound.Unison = 2;
            sound.UnisonCents = 8;
            release(sound, 500);
            chorus(sound, 0.25);
            hall(sound, 0.28, 3.0);
        }),
        create("rusty-fiddle", "Rusty Fiddle", "Rostige Fiedel", Group.Bow, StretchedString, 0.82, 1.6, 0.07, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.85, 0.72, 0.6, 0.55, 70, 160);
            sound.Bodies[0].Rattle = 0.05;
            second(sound, Plate, 0.35, 0.4, Series, 0.5);
            sound.Modulate(Lfo3, Pitch, 0.008);
            drive(sound, 0.12);
            hall(sound, 0.14);
        }),
        create("pluck-and-bow", "Pluck, then Bow", "Gezupft, dann gestrichen", Group.Bow, StretchedString, 0.7, 3.0, 0.15, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.32, 0.4, 0.5, 0.15, 1_100, 300, 0.8);
            sound.Friction.Envelope.DelayMilliseconds = 350;
            strike(sound, Pick, 0.6, 0.2);
            sound.Strike.Level = 1.0;
            second(sound, Plate, 0.32, 0.7, Series, 0.4);
            hall(sound, 0.22);
        }),
        create("saw-song", "Singing Saw", "Singende Säge", Group.Bow, Bar, 0.9, 3.0, 0.42, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.8, 0.2, 0.35, 0.04, 260, 420);
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 160;
            sound.Bodies[0].PitchSemitones = 12;
            sound.Lfos[2].RateHz = 6.0;
            sound.Modulate(Lfo3, Pitch, 0.014);
            release(sound, 700);
            hall(sound, 0.3, 3.0);
        }),

        // ---- Glocken und Metall ----
        create("cathedral", "Cathedral Bell", "Domglocke", Group.Metal, Bell, 0.9, 12.0, 0.3, sound =>
        {
            strike(sound, Metal, 0.35, 0.15);
            second(sound, Bell, 0.88, 11.0, Interaction, 0.25, pitch: 0.08);
            release(sound, 5_000);
            hall(sound, 0.32, 4.5, 0.85);
        }),
        create("tubular", "Tubular Morning", "Röhrenglocken am Morgen", Group.Metal, Bell, 0.95, 8.0, 0.18, sound =>
        {
            strike(sound, Wood, 0.6, 0.12);
            sound.Bodies[0].Detune = 0.15;
            release(sound, 3_500);
            hall(sound, 0.26, 3.4);
        }),
        create("gong-sun", "Rising Gong", "Aufgehender Gong", Group.Metal, Plate, 0.84, 11.0, 0.42, sound =>
        {
            strike(sound, Felt, 0.35, 0.05);
            sound.Bodies[0].Partials = 96;
            sound.Bodies[0].PitchSemitones = -12;
            sound.Modulate(MateriaModSource.Envelope2, DampingA, -0.35);
            sound.ModulationEnvelopes[1].AttackMilliseconds = 1_500;
            sound.Bodies[0].Damping = 0.75;
            release(sound, 4_000);
            hall(sound, 0.24, 3.8);
        }),
        create("singing-bowl", "Singing Bowl", "Klangschale", Group.Metal, Glass, 0.93, 14.0, 0.28, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.55, 0.15, 0.3, 0.05, 2_200, 1_500, 0.6);
            strike(sound, Felt, 0.6, 0.05, 0.6);
            second(sound, Glass, 0.92, 13.0, Interaction, 0.2, pitch: 0.06);
            release(sound, 6_000);
            hall(sound, 0.28, 4.0);
        }),
        create("ice-chimes", "Ice Chimes", "Eiszapfen", Group.Metal, Glass, 0.7, 2.4, 0.2, sound =>
        {
            strike(sound, Wood, 0.55, 0.3);
            sound.Bodies[0].PitchSemitones = 12;
            sound.Strike.Bounce = 0.25;
            second(sound, Glass, 0.75, 1.8, MateriaCoupling.Parallel, 0.4, pitch: 19);
            echo(sound, 0.22, WaveSyncDivision.Eighth);
            hall(sound, 0.32, 3.6);
        }),
        create("anvil", "Anvil Choir", "Ambosschor", Group.Metal, Bar, 1.0, 2.2, 0.12, sound =>
        {
            strike(sound, Metal, 0.9, 0.5);
            sound.Bodies[0].Detune = 0.35;
            second(sound, Plate, 0.95, 1.6, Interaction, 0.6);
            hall(sound, 0.2, 2.0);
        }),
        create("wire-spring", "Wire and Spring", "Draht und Feder", Group.Metal, StretchedString, 1.0, 9.0, 0.06, sound =>
        {
            strike(sound, Metal, 0.75, 0.3);
            sound.Bodies[0].Detune = 0.5;
            sound.Bodies[0].Partials = 96;
            second(sound, Plate, 0.98, 6.0, Interaction, 0.8, pitch: -24);
            release(sound, 2_500);
            hall(sound, 0.22);
        }),
        create("tin-toys", "Tin Toys", "Blechspielzeug", Group.Metal, Plate, 0.76, 0.6, 0.25, sound =>
        {
            strike(sound, Wood, 0.75, 0.3);
            sound.Bodies[0].Rattle = 0.45;
            second(sound, Tube, 0.7, 0.4, Series, 0.4);
            echo(sound, 0.12);
        }),

        // ---- Bässe ----
        create("upright", "Upright Shadow", "Kontrabass-Schatten", Group.Bass, StretchedString, 0.36, 1.7, 0.27, sound =>
        {
            strike(sound, Finger, 0.55, 0.35);
            sound.Bodies[0].Tension = 0.2;
            second(sound, Plate, 0.25, 0.4, Series, 0.55, pitch: 7);
            release(sound, 160);
        }),
        create("iron-bass", "Iron Bass", "Eisenbass", Group.Bass, StretchedString, 0.93, 2.6, 0.1, sound =>
        {
            strike(sound, Pick, 0.8, 0.2);
            second(sound, Bar, 0.85, 0.8, Series, 0.4);
            filter(sound, 2_200, 0.15, 1.5, WaveFilterType.Ladder24);
            drive(sound, 0.25);
            release(sound, 180);
        }),
        create("sub-membrane", "Sub Membrane", "Sub-Membran", Group.Bass, Skin, 0.12, 0.9, 0.5, sound =>
        {
            strike(sound, Felt, 0.9, 0.05);
            sound.Bodies[0].Tension = 0.5;
            sound.Bodies[0].Partials = 12;
            sound.Width = 0.0;
            drive(sound, 0.18);
            release(sound, 220);
        }),
        create("growl", "Bow Growl", "Bogenknurren", Group.Bass, StretchedString, 0.8, 1.5, 0.06, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.85, 0.75, 0.6, 0.35, 25, 120, 0.4);
            filter(sound, 900, 0.3, 2.2, WaveFilterType.Ladder24, 0.4);
            sound.ModulationEnvelopes[0].DecayMilliseconds = 500;
            sound.ModulationEnvelopes[0].SustainLevel = 0.35;
            drive(sound, 0.3);
            sound.Width = 0.3;
            release(sound, 150);
        }),
        create("tube-bass", "Drainpipe Bass", "Regenrohr-Bass", Group.Bass, Tube, 0.46, 0.8, 0.12, sound =>
        {
            strike(sound, Finger, 0.7, 0.3);
            second(sound, Tube, 0.4, 0.7, Interaction, 0.6, pitch: 12);
            sound.Width = 0.3;
            release(sound, 200);
        }),
        create("slap-spring", "Slap Spring", "Schnappbass", Group.Bass, StretchedString, 0.74, 1.4, 0.05, sound =>
        {
            strike(sound, Pick, 0.95, 0.45);
            sound.Bodies[0].Rattle = 0.4;
            sound.Bodies[0].Tension = 0.35;
            second(sound, Plate, 0.3, 0.3, Series, 0.35);
            release(sound, 120);
        }),
        create("deep-bar", "Deep Bar", "Tiefer Stab", Group.Bass, Bar, 0.35, 1.9, 0.48, sound =>
        {
            strike(sound, Felt, 0.8, 0.1);
            second(sound, Tube, 0.3, 1.0, Series, 0.6);
            sound.Width = 0.35;
            release(sound, 260);
        }),
        create("legato-gum", "Legato Gum", "Kaugummi-Legato", Group.Bass, StretchedString, 0.3, 1.8, 0.31, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.7, 0.3, 0.5, 0.05, 15, 100, 0.6);
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 90;
            filter(sound, 700, 0.35, 1.8, WaveFilterType.Ladder24, 0.5);
            sound.Width = 0.2;
            release(sound, 140);
        }),

        // ---- Flächen ----
        create("breathing-stone", "Breathing Stone", "Atmender Stein", Group.Pad, Plate, 0.6, 4.0, 0.35, sound =>
        {
            rub(sound, MateriaFrictionKind.Noise, 0.75, 0.25, 0.4, 0.35, 1_200, 1_400);
            second(sound, Tube, 0.5, 2.5, Interaction, 0.5);
            lfo(sound, 0, WaveLfoShape.Sine, 0.12);
            sound.Modulate(Lfo1, MaterialA, 0.25).Modulate(Lfo2, FrictionPressure, 0.25);
            release(sound, 2_200);
            hall(sound, 0.38, 5.0, 0.8);
        }),
        create("glass-tide", "Glass Tide", "Glasflut", Group.Pad, Glass, 0.8, 7.0, 0.3, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.65, 0.2, 0.4, 0.1, 700, 1_800);
            sound.Strike.Kind = MateriaStrikeKind.Felt;
            sound.Strike.Level = 0.2;
            second(sound, StretchedString, 0.75, 6.0, Interaction, 0.4, pitch: 0.07);
            lfo(sound, 0, WaveLfoShape.Sine, 0.17);
            sound.Modulate(Lfo1, Balance, 0.6).Modulate(Lfo2, PickupA, 0.2);
            release(sound, 3_000);
            chorus(sound, 0.3, 0.3);
            hall(sound, 0.4, 5.5, 0.85);
        }),
        create("warm-current", "Warm Current", "Warme Strömung", Group.Pad, StretchedString, 0.5, 2.5, 0.2, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.75, 0.3, 0.45, 0.2, 900, 1_300);
            sound.Unison = 2;
            sound.UnisonCents = 12;
            sound.VoiceCount = 32;
            second(sound, Plate, 0.35, 1.0, Series, 0.4);
            filter(sound, 2_400, 0.08);
            sound.Modulate(Lfo1, Cutoff, 0.08);
            release(sound, 1_600);
            chorus(sound, 0.35);
            hall(sound, 0.34, 4.0);
        }),
        create("organ-of-pipes", "Forest of Pipes", "Pfeifenwald", Group.Pad, Tube, 0.55, 1.8, 0.15, sound =>
        {
            rub(sound, MateriaFrictionKind.Breath, 0.8, 0.3, 0.5, 0.35, 420, 700);
            second(sound, Tube, 0.55, 1.6, MateriaCoupling.Parallel, 0.5, pitch: 12);
            release(sound, 900);
            hall(sound, 0.38, 5.0, 0.85);
        }),
        create("frozen-choir", "Frozen Choir", "Eischor", Group.Pad, Bell, 0.74, 5.0, 0.24, sound =>
        {
            rub(sound, MateriaFrictionKind.Noise, 0.7, 0.35, 0.4, 0.15, 1_000, 1_500);
            filter(sound, 1_800, 0.2, 0.0, WaveFilterType.Formant);
            sound.Filter.Mix = 0.6;
            lfo(sound, 0, WaveLfoShape.SmoothRandom, 0.25);
            sound.Modulate(Lfo1, Cutoff, 0.12);
            release(sound, 2_400);
            hall(sound, 0.42, 6.0, 0.9);
        }),
        create("spark-field", "Field of Sparks", "Funkenfeld", Group.Pad, StretchedString, 0.85, 5.0, 0.18, sound =>
        {
            rub(sound, Sparks, 0.8, 0.5, 0.55, 0.6, 600, 1_200);
            second(sound, Glass, 0.8, 4.0, Series, 0.4, pitch: 12);
            sound.Sympathetic = 0.35;
            release(sound, 2_600);
            hall(sound, 0.36, 4.5);
        }),
        create("cloud-harp", "Cloud Harp", "Wolkenharfe", Group.Pad, StretchedString, 0.72, 9.0, 0.3, sound =>
        {
            strike(sound, Felt, 0.35, 0.02, 0.6);
            rub(sound, Sparks, 0.5, 0.2, 0.35, 0.7, 800, 1_600, 0.6);
            sound.Unison = 2;
            sound.UnisonCents = 9;
            release(sound, 3_500);
            echo(sound, 0.25);
            hall(sound, 0.42, 6.0, 0.9);
        }),
        create("slow-metal", "Slow Metal", "Langsames Metall", Group.Pad, Plate, 0.9, 10.0, 0.4, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.6, 0.35, 0.4, 0.3, 1_800, 2_200);
            second(sound, Plate, 0.88, 9.0, Interaction, 0.5, pitch: 7);
            lfo(sound, 0, WaveLfoShape.Sine, 0.08);
            sound.Modulate(Lfo1, PositionA, 0.2).Modulate(Lfo1, Contact, 0.25);
            release(sound, 3_200);
            hall(sound, 0.36, 5.0, 0.85);
        }),

        // ---- Rhythmisches ----
        create("bouncing-ball", "Bouncing Ball", "Springender Ball", Group.Rhythm, Bar, 0.55, 0.8, 0.35, sound =>
        {
            strike(sound, Wood, 0.65, 0.2);
            sound.Strike.Bounce = 0.75;
            second(sound, Tube, 0.4, 0.5, Series, 0.45);
            echo(sound, 0.15);
            hall(sound, 0.16);
        }),
        create("sixteenth-hammer", "Sixteenth Hammer", "Sechzehntel-Hammer", Group.Rhythm, StretchedString, 0.68, 0.7, 0.18, sound =>
        {
            strike(sound, Wood, 0.6, 0.2);
            sound.Strike.Bounce = 0.9;
            sound.Strike.IsBounceSynced = true;
            second(sound, Plate, 0.35, 0.4, Series, 0.4);
            steps(sound, WaveSyncDivision.Sixteenth, 0.0, 0.6, 0.2, 0.9, 0.1, 0.5, 0.3, 0.8);
            sound.Modulate(Steps, PositionA, 0.35).Modulate(Steps, DampingA, -0.3);
            echo(sound, 0.18);
        }),
        create("stepping-stones", "Stepping Stones", "Trittsteine", Group.Rhythm, Bar, 0.5, 2.5, 0.4, sound =>
        {
            strike(sound, Wood, 0.6, 0.15);
            second(sound, Glass, 0.7, 2.0, Series, 0.4, pitch: 12);
            steps(sound, WaveSyncDivision.Eighth, 0.0, 0.5, -0.4, 0.8, 0.2, -0.6, 0.6, -0.2);
            sound.Modulate(Steps, MaterialA, 0.4).Modulate(Steps, Balance, 0.6);
            echo(sound, 0.2);
            hall(sound, 0.18);
        }),
        create("bow-pulse", "Pulsing Bow", "Pulsierender Bogen", Group.Rhythm, StretchedString, 0.72, 1.0, 0.12, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.35, 0.45, 0.5, 0.15, 10, 120);
            steps(sound, WaveSyncDivision.Eighth, 1.0, -0.6, 0.5, -0.6, 0.8, -0.3, 0.6, -0.6);
            sound.Steps.IsPerVoice = false;
            sound.Modulate(Steps, FrictionLevel, 0.55).Modulate(Steps, FrictionPressure, 0.2);
            second(sound, Plate, 0.35, 0.5, Series, 0.4);
            hall(sound, 0.16);
        }),
        create("clockwork", "Clockwork", "Uhrwerk", Group.Rhythm, Plate, 0.88, 0.5, 0.2, sound =>
        {
            strike(sound, Metal, 0.7, 0.3);
            sound.Strike.Bounce = 0.6;
            sound.Strike.IsBounceSynced = true;
            sound.Strike.BounceDivision = WaveSyncDivision.EighthTriplet;
            second(sound, Bar, 0.8, 0.8, MateriaCoupling.Parallel, 0.6, pitch: 12);
            echo(sound, 0.16, WaveSyncDivision.EighthTriplet);
            hall(sound, 0.14);
        }),
        create("wobble-plate", "Wobble Plate", "Wackelplatte", Group.Rhythm, Plate, 0.65, 2.5, 0.3, sound =>
        {
            strike(sound, Wood, 0.6, 0.15);
            sound.Lfos[0].IsTempoSynced = true;
            sound.Lfos[0].Division = WaveSyncDivision.Eighth;
            sound.Modulate(Lfo1, PitchA, 0.02).Modulate(Lfo1, PickupA, 0.35).Modulate(Lfo1, Pan, 0.5);
            second(sound, Skin, 0.3, 0.8, Series, 0.4, pitch: -12);
            hall(sound, 0.18);
        }),
        create("rain-sticks", "Rainstick", "Regenmacher", Group.Rhythm, Tube, 0.32, 0.35, 0.2, sound =>
        {
            rub(sound, Sparks, 0.9, 0.85, 0.7, 0.75, 80, 500);
            second(sound, Bar, 0.3, 0.3, MateriaCoupling.Parallel, 0.6, pitch: 7);
            sound.Lfos[0].IsTempoSynced = true;
            sound.Lfos[0].Division = WaveSyncDivision.Half;
            sound.Modulate(Lfo1, FrictionSpeed, 0.25).Modulate(Lfo1, Pan, 0.5);
            echo(sound, 0.15);
            hall(sound, 0.2);
        }),
        create("morse", "Morse Wire", "Morsedraht", Group.Rhythm, StretchedString, 0.9, 0.25, 0.3, sound =>
        {
            strike(sound, Pick, 0.7, 0.1);
            sound.Strike.Bounce = 1.0;
            sound.Strike.IsBounceSynced = true;
            sound.Strike.BounceDivision = WaveSyncDivision.Eighth;
            steps(sound, WaveSyncDivision.Eighth, 0.0, 0.0, 0.5, 0.0, 0.291667, 0.0, 0.5, 0.0);
            sound.Modulate(Steps, Pitch, 1.0);
            echo(sound, 0.2, WaveSyncDivision.DottedEighth, 0.45);
        }),

        // ---- Fremdes ----
        create("foreign-body", "Foreign Body", "Fremdkörper", Group.Alien, Alien, 0.8, 6.0, 0.31, sound =>
        {
            strike(sound, Metal, 0.5, 0.2);
            sound.Bodies[0].Detune = 0.65;
            second(sound, Glass, 0.82, 7.0, Interaction, 0.5);
            release(sound, 3_000);
            hall(sound, 0.28, 3.6);
        }),
        create("bent-space", "Bent Space", "Gekrümmter Raum", Group.Alien, Alien, 0.75, 5.0, 0.25, sound =>
        {
            strike(sound, Wood, 0.55, 0.1);
            sound.Bodies[0].Detune = 0.25;
            sound.ModulationEnvelopes[1].AttackMilliseconds = 2_500;
            sound.Modulate(MateriaModSource.Envelope2, DetuneA, 0.5);
            second(sound, Alien, 0.7, 5.0, Interaction, 0.4).Detune = 0.3;
            release(sound, 2_600);
            hall(sound, 0.32, 4.5);
        }),
        create("liquid-steel", "Liquid Steel", "Flüssiger Stahl", Group.Alien, Bar, 0.97, 5.0, 0.3, sound =>
        {
            strike(sound, Metal, 0.5, 0.1);
            sound.Bodies[0].Tension = 1.0;
            lfo(sound, 0, WaveLfoShape.SmoothRandom, 1.6);
            sound.Modulate(Lfo1, PitchA, 0.05).Modulate(EnergyA, DetuneA, 0.6).Modulate(Lfo1, PickupA, 0.3);
            second(sound, Plate, 0.9, 4.0, Interaction, 0.6);
            release(sound, 2_000);
            hall(sound, 0.26);
        }),
        create("insect", "Glass Insect", "Glasinsekt", Group.Alien, Glass, 0.6, 0.6, 0.15, sound =>
        {
            rub(sound, Sparks, 0.85, 0.9, 0.85, 0.5, 20, 200);
            sound.Bodies[0].PitchSemitones = 12;
            sound.Bodies[0].Rattle = 0.4;
            lfo(sound, 0, WaveLfoShape.SampleAndHold, 9.0);
            sound.Modulate(Lfo1, PitchA, 0.12).Modulate(Lfo2, FrictionSpeed, 0.4);
            echo(sound, 0.2, WaveSyncDivision.Sixteenth);
        }),
        create("reverse-gravity", "Reverse Gravity", "Umgekehrte Schwerkraft", Group.Alien, Skin, 0.7, 4.0, 0.4, sound =>
        {
            rub(sound, MateriaFrictionKind.Noise, 0.8, 0.5, 0.5, 0.2, 1_800, 60);
            sound.ModulationEnvelopes[1].AttackMilliseconds = 1_800;
            sound.Modulate(MateriaModSource.Envelope2, Pitch, 0.25).Modulate(MateriaModSource.Envelope2, MaterialA, 0.3);
            second(sound, Plate, 0.8, 3.0, Series, 0.5);
            release(sound, 400);
            hall(sound, 0.3, 3.0);
        }),
        create("machine-room", "Machine Room", "Maschinenraum", Group.Alien, Tube, 0.85, 3.0, 0.1, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.7, 0.9, 0.7, 0.6, 300, 500, 0.5);
            sound.Bodies[0].PitchSemitones = -12;
            sound.Bodies[0].Rattle = 0.5;
            second(sound, Plate, 0.9, 2.5, Series, 0.6);
            drive(sound, 0.35);
            hall(sound, 0.28, 3.0, 0.8);
        }),
        create("whale-metal", "Whale Metal", "Walgesang", Group.Alien, StretchedString, 0.88, 4.0, 0.2, sound =>
        {
            rub(sound, MateriaFrictionKind.Bow, 0.75, 0.3, 0.4, 0.1, 900, 1_200);
            sound.PlayMode = PolyphonicPlayMode.Legato;
            sound.GlideMilliseconds = 900;
            sound.Bodies[0].PitchSemitones = -12;
            lfo(sound, 1, WaveLfoShape.SmoothRandom, 0.35);
            sound.Modulate(Lfo2, Pitch, 0.08);
            second(sound, Tube, 0.7, 3.0, Interaction, 0.6);
            release(sound, 2_200);
            echo(sound, 0.25, WaveSyncDivision.Quarter, 0.5);
            hall(sound, 0.45, 7.0, 0.95);
        }),
        create("broken-star", "Broken Star", "Zerbrochener Stern", Group.Alien, Alien, 0.92, 8.0, 0.18, sound =>
        {
            strike(sound, Metal, 0.8, 0.35);
            sound.Bodies[0].Detune = 0.95;
            sound.Strike.Bounce = 0.5;
            second(sound, Bell, 0.85, 6.0, MateriaCoupling.Parallel, 0.4, pitch: 7);
            sound.Modulate(RandomPerNote, DetuneA, 0.3).Modulate(RandomPerNote, Pan, 0.6);
            release(sound, 3_500);
            echo(sound, 0.28);
            hall(sound, 0.36, 5.0, 0.85);
        }),
    ];
}
