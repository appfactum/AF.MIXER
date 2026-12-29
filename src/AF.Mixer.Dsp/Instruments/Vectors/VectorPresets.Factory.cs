using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using Group = AF.Mixer.Dsp.Instruments.Vectors.VectorPresetCategories;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>Die 64 Werksklänge von AF Vector.</summary>
public static partial class VectorPresets
{
    // Pegelabgleich je Klang in dB (gemessen: der lautere von kurzem und gehaltenem C-Dur-Akkord, Ziel −20 LUFS).
    private static readonly Dictionary<string, double> s_trims = new(StringComparer.Ordinal)
    {
        ["northern-light"] = -3.4, // gemessen -16.6 LUFS
        ["velvet-field"] = 0.5, // gemessen -20.5 LUFS; gehalten
        ["four-winds"] = -0.4, // gemessen -19.6 LUFS; gehalten
        ["slow-tide"] = 0.5, // gemessen -20.5 LUFS
        ["analog-square"] = 2.4, // gemessen -22.4 LUFS
        ["paper-lantern"] = 0.3, // gemessen -20.3 LUFS
        ["golden-hour"] = -0.1, // gemessen -19.9 LUFS
        ["moon-cloud"] = -0.8, // gemessen -19.2 LUFS; gehalten
        ["eight-stations"] = -1.6, // gemessen -18.4 LUFS
        ["caravan"] = -0.1, // gemessen -19.9 LUFS
        ["deep-dive"] = -4.3, // gemessen -15.7 LUFS; gehalten
        ["long-road"] = 0.1, // gemessen -20.1 LUFS
        ["passing-trains"] = -4.5, // gemessen -15.5 LUFS
        ["seasons"] = -1.0, // gemessen -19.0 LUFS
        ["satellite"] = -2.7, // gemessen -17.3 LUFS
        ["homecoming"] = -4.6, // gemessen -15.4 LUFS
        ["vowel-circle"] = -1.5, // gemessen -18.5 LUFS
        ["cathedral-choir"] = -1.1, // gemessen -18.9 LUFS
        ["talking-stones"] = 1.1, // gemessen -21.1 LUFS
        ["whisper-garden"] = -2.6, // gemessen -17.4 LUFS; gehalten
        ["robot-psalm"] = 1.6, // gemessen -21.6 LUFS
        ["lullaby"] = -0.4, // gemessen -19.6 LUFS
        ["throat-song"] = -0.6, // gemessen -19.4 LUFS
        ["glass-voices"] = -2.4, // gemessen -17.6 LUFS
        ["ice-map"] = 2.5, // gemessen -22.5 LUFS
        ["music-of-spheres"] = -4.9, // gemessen -15.1 LUFS; gehalten
        ["frost-bell"] = 2.3, // gemessen -22.3 LUFS
        ["tin-stars"] = 7.3, // gemessen -27.3 LUFS
        ["prayer-bowl"] = -0.2, // gemessen -19.8 LUFS
        ["glass-harp-trail"] = -1.8, // gemessen -18.2 LUFS
        ["toy-piano-planet"] = 9.7, // gemessen -29.7 LUFS
        ["aurora-chimes"] = 5.6, // gemessen -25.6 LUFS
        ["compass-bass"] = 2.8, // gemessen -22.8 LUFS
        ["moving-floor"] = -1.5, // gemessen -18.5 LUFS
        ["fm-anchor"] = 3.1, // gemessen -23.1 LUFS
        ["sub-orbit"] = -0.3, // gemessen -19.7 LUFS
        ["growl-map"] = -2.6, // gemessen -17.4 LUFS
        ["rubber-route"] = 6.3, // gemessen -26.3 LUFS
        ["tectonic"] = -4.3, // gemessen -15.7 LUFS
        ["step-digger"] = 0.5, // gemessen -20.5 LUFS
        ["wanderer"] = 4.8, // gemessen -24.8 LUFS
        ["silver-thread"] = 4.0, // gemessen -24.0 LUFS
        ["brass-bearing"] = 1.4, // gemessen -21.4 LUFS
        ["pixel-pilgrim"] = 2.3, // gemessen -22.3 LUFS
        ["sync-voyager"] = 4.5, // gemessen -24.5 LUFS
        ["breath-line"] = 1.9, // gemessen -21.9 LUFS
        ["acid-atlas"] = 3.5, // gemessen -23.5 LUFS
        ["feather-lead"] = 5.5, // gemessen -25.5 LUFS
        ["time-travel"] = -1.1, // gemessen -18.9 LUFS
        ["wave-train"] = -1.9, // gemessen -18.1 LUFS; gehalten
        ["clockwork-coast"] = 0.6, // gemessen -20.6 LUFS
        ["pulse-meridian"] = -0.8, // gemessen -19.2 LUFS
        ["polyrhythm"] = -1.2, // gemessen -18.8 LUFS
        ["dice-road"] = 1.4, // gemessen -21.4 LUFS
        ["strobe-city"] = -0.8, // gemessen -19.2 LUFS
        ["ratchet-river"] = 1.2, // gemessen -21.2 LUFS
        ["event-horizon"] = -2.4, // gemessen -17.6 LUFS; gehalten
        ["rain-window"] = 2.9, // gemessen -22.9 LUFS
        ["insect-parliament"] = 2.2, // gemessen -22.2 LUFS
        ["magnetic-storm"] = -6.0, // gemessen -14.0 LUFS
        ["underground-lake"] = -0.5, // gemessen -19.5 LUFS
        ["broken-radio"] = -4.4, // gemessen -15.6 LUFS
        ["dream-machine"] = -2.7, // gemessen -17.3 LUFS
        ["black-tide"] = -1.9, // gemessen -18.1 LUFS; gehalten
    };

    private static IReadOnlyList<(InstrumentPreset<VectorParameters>, string)> createAll() =>
    [
        // ---- Flächen ----
        create("northern-light", "Northern Light", "Nordlicht", Group.Pad, VectorBlend.Merge, 0.36, sound =>
        {
            wave(sound, "digital.ppg-3", 0.4, 0.12, 0.26).spot(space: 0.3, pan: -0.3);
            wave(sound, "vocal.choir", 0.1, 0.3, 0.24).spot(space: 0.5);
            wave(sound, "additive.flutes", 0.4, 0.52, 0.54);
            wave(sound, "additive.glass", 0.5, 0.72, 0.2).spot(space: 0.6, pan: 0.3);
            wave(sound, "analog.pwm", 0.4, 0.9, 0.24).spot(-0.2);
            wave(sound, "analog.basic", 0.66, 0.1, 0.76).spot(-0.25);
            wave(sound, "vocal.aeiou-female", 0.55, 0.42, 0.84).spot(space: 0.3);
            wave(sound, "fm.bell", 0.4, 0.9, 0.76).spot(space: 0.5);
            travel(sound, VectorPathShape.Eight, 11.0, 0.25);
            orbit(sound, 0.18, 0.4);
            envelope(sound, 350, 1_000, 1.0, 1_400);
            filter(sound, 7_000);
            hall(sound, 0.22, 3.6);
        }),
        create("velvet-field", "Velvet Field", "Samtfeld", Group.Pad, VectorBlend.Merge, 0.3, sound =>
        {
            wave(sound, "additive.strings", 0.4, 0.15, 0.3).spot(pan: -0.3);
            wave(sound, "analog.saw-filter", 0.45, 0.85, 0.3).spot(pan: 0.3);
            wave(sound, "additive.hollow", 0.4, 0.2, 0.8);
            wave(sound, "analog.sine-tri", 0.6, 0.8, 0.8);
            travel(sound, VectorPathShape.Circle, 14.0, 0.3);
            unison(sound, 2, 11, 0.35);
            envelope(sound, 500, 1_000, 1.0, 1_600);
            filter(sound, 3_200, 0.08);
            chorus(sound, 0.35);
            hall(sound, 0.24, 3.0);
        }),
        create("four-winds", "Four Winds", "Vier Winde", Group.Pad, VectorBlend.Mix, 0.4, sound =>
        {
            wave(sound, "digital.ppg-1", 0.3, 0.14, 0.2).spot(pan: -0.4);
            wave(sound, "digital.ppg-5", 0.6, 0.86, 0.2).spot(pan: 0.4);
            wave(sound, "vocal.ooh-pad", 0.3, 0.14, 0.8);
            wave(sound, "additive.spectral-saw", 0.4, 0.86, 0.8);
            travel(sound, VectorPathShape.Star, 9.0, 0.2, smoothness: 0.8);
            envelope(sound, 280, 1_000, 1.0, 1_200);
            filter(sound, 5_000, 0.12);
            chorus(sound, 0.3, 0.35);
            hall(sound, 0.22);
        }),
        create("slow-tide", "Slow Tide", "Langsame Flut", Group.Pad, VectorBlend.Merge, 0.35, sound =>
        {
            wave(sound, "analog.basic", 0.05, 0.12, 0.7).spot(-0.2);
            wave(sound, "additive.pairs", 0.5, 0.45, 0.3);
            wave(sound, "analog.basic", 0.66, 0.85, 0.6).spot(0.1, 0.4);
            noise(sound, 0.55, 0.65, 0.95, 0.25).spot(space: 0.7);
            travel(sound, VectorPathShape.Zigzag, 12.0, 0.15, VectorPathEnd.PingPong);
            envelope(sound, 700, 1_000, 1.0, 2_000);
            filter(sound, 2_600, 0.18);
            hall(sound, 0.28, 4.2, 0.8);
        }),
        create("analog-square", "Analogue Quarter", "Analoges Viertel", Group.Pad, VectorBlend.Mix, 0.35, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.15, 0.25).spot(pan: -0.35);
            wave(sound, "analog.pwm", 0.3, 0.85, 0.25).spot(pan: 0.35);
            wave(sound, "analog.basic", 0.66, 0.15, 0.8, -12, 0.8);
            wave(sound, "analog.pwm", 0.6, 0.85, 0.8, 12, 0.5);
            travel(sound, VectorPathShape.Circle, 7.0, 0.4);
            unison(sound, 2, 13, 0.5);
            envelope(sound, 220, 1_200, 0.9, 900);
            sweep(sound, 600, 1_800, 0.4);
            filter(sound, 1_200, 0.2, 1.6);
            chorus(sound, 0.4);
            hall(sound, 0.16);
        }),
        create("paper-lantern", "Paper Lantern", "Papierlaterne", Group.Pad, VectorBlend.Merge, 0.3, sound =>
        {
            wave(sound, "additive.flutes", 0.2, 0.2, 0.4);
            wave(sound, "additive.reed", 0.4, 0.5, 0.75);
            wave(sound, "vocal.hum", 0.4, 0.8, 0.35);
            travel(sound, VectorPathShape.Circle, 8.0, 0.5);
            orbit(sound, 0.25, 0.8, VectorOrbitShape.Jitter);
            envelope(sound, 160, 900, 0.9, 900);
            filter(sound, 4_200);
            hall(sound, 0.2);
        }),
        create("golden-hour", "Golden Hour", "Goldene Stunde", Group.Pad, VectorBlend.Merge, 0.32, sound =>
        {
            wave(sound, "additive.brass", 0.35, 0.15, 0.6).spot(-0.15);
            wave(sound, "additive.strings", 0.6, 0.5, 0.25);
            wave(sound, "analog.saw-square", 0.3, 0.85, 0.6).spot(-0.1);
            wave(sound, "additive.octaves", 0.4, 0.5, 0.9).spot(space: 0.4);
            travel(sound, VectorPathShape.Eight, 10.0, 0.3);
            unison(sound, 3, 12, 0.3);
            envelope(sound, 260, 1_000, 1.0, 1_000);
            sweep(sound, 900, 2_000, 0.6);
            filter(sound, 1_600, 0.1, 1.5);
            hall(sound, 0.22);
        }),
        create("moon-cloud", "Moon Cloud", "Mondwolke", Group.Pad, VectorBlend.Merge, 0.25, sound =>
        {
            wave(sound, "additive.tilt", 0.3, 0.2, 0.3).spot(space: 0.4, pan: -0.5);
            wave(sound, "vocal.aah-pad", 0.4, 0.8, 0.3).spot(space: 0.5, pan: 0.5);
            wave(sound, "analog.half-sine", 0.4, 0.5, 0.85, -12);
            noise(sound, 0.75, 0.5, 0.05, 0.15).spot(space: 0.9);
            travel(sound, VectorPathShape.Spiral, 18.0, 0.4, VectorPathEnd.PingPong);
            unison(sound, 2, 8, 0.6);
            envelope(sound, 900, 1_000, 1.0, 2_600);
            filter(sound, 3_600);
            hall(sound, 0.32, 5.0, 0.85);
        }),

        // ---- Reisen ----
        create("eight-stations", "Eight Stations", "Acht Stationen", Group.Journey, VectorBlend.Merge, 0.5, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.06, 0.5);
            wave(sound, "vocal.aeiou-male", 0.2, 0.2, 0.15);
            wave(sound, "additive.drawbars", 0.5, 0.34, 0.85);
            wave(sound, "fm.1-3", 0.4, 0.47, 0.2);
            wave(sound, "digital.ppg-7", 0.5, 0.6, 0.8);
            wave(sound, "additive.bells", 0.4, 0.73, 0.2);
            wave(sound, "vocal.yeah", 0.6, 0.86, 0.8);
            wave(sound, "analog.sync", 0.4, 0.95, 0.4);
            travel(sound, VectorPathShape.Zigzag, 16.0, 0.0, VectorPathEnd.PingPong);
            orbit(sound, 0.12, 0.6);
            envelope(sound, 120, 1_000, 1.0, 1_200);
            filter(sound, 6_500);
            hall(sound, 0.22);
        }),
        create("caravan", "Caravan", "Karawane", Group.Journey, VectorBlend.Merge, 0.45, sound =>
        {
            wave(sound, "additive.reed", 0.6, 0.1, 0.6);
            wave(sound, "vocal.nasal", 0.4, 0.35, 0.35);
            wave(sound, "analog.phased-saw", 0.5, 0.6, 0.65).spot(-0.15);
            wave(sound, "additive.fibonacci", 0.4, 0.9, 0.4).spot(space: 0.5);
            draw(sound, 0.08, 0.7, 0.22, 0.45, 0.35, 0.6, 0.5, 0.3, 0.64, 0.62, 0.8, 0.5, 0.93, 0.35);
            travel(sound, VectorPathShape.Custom, 13.0, 0.1, VectorPathEnd.PingPong);
            orbit(sound, 0.2, 0.35, VectorOrbitShape.Pendulum);
            envelope(sound, 200, 1_000, 1.0, 1_000);
            filter(sound, 4_800);
            echo(sound, 0.18);
            hall(sound, 0.22);
        }),
        create("deep-dive", "Deep Dive", "Tauchgang", Group.Journey, VectorBlend.Merge, 0.4, sound =>
        {
            wave(sound, "additive.glass", 0.7, 0.5, 0.05).spot(0.3, 0.2);
            wave(sound, "vocal.choir", 0.4, 0.3, 0.35).spot(0.0, 0.3);
            wave(sound, "analog.saw-filter", 0.5, 0.7, 0.55).spot(-0.2, 0.4);
            wave(sound, "analog.sine-tri", 0.3, 0.5, 0.95).spot(-0.5, 0.7);
            draw(sound, 0.5, 0.02, 0.35, 0.25, 0.62, 0.45, 0.45, 0.7, 0.5, 0.96);
            travel(sound, VectorPathShape.Custom, 9.0, 0.0, VectorPathEnd.PingPong);
            envelope(sound, 40, 1_000, 1.0, 1_800);
            hall(sound, 0.26, 4.0, 0.8);
        }),
        create("long-road", "Long Road", "Lange Straße", Group.Journey, VectorBlend.Mix, 0.5, sound =>
        {
            wave(sound, "digital.ppg-2", 0.2, 0.08, 0.3);
            wave(sound, "digital.ppg-4", 0.5, 0.36, 0.7);
            wave(sound, "digital.ppg-6", 0.7, 0.64, 0.3);
            wave(sound, "digital.ppg-8", 0.4, 0.92, 0.7);
            travel(sound, VectorPathShape.Zigzag, 20.0, 0.12, VectorPathEnd.PingPong);
            unison(sound, 2, 10, 0.15);
            envelope(sound, 80, 1_000, 1.0, 900);
            filter(sound, 4_000, 0.2);
            chorus(sound, 0.35);
            hall(sound, 0.2);
        }),
        create("passing-trains", "Passing Trains", "Vorbeifahrt", Group.Journey, VectorBlend.Merge, 0.42, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.05, 0.5).spot(-0.5, 0.8, -1.0);
            wave(sound, "analog.sync-tri", 0.6, 0.5, 0.5).spot(0.2, 0.0, 0.0, 0.4);
            wave(sound, "analog.basic", 1.0, 0.95, 0.5).spot(-0.5, 0.8, 1.0);
            draw(sound, 0.02, 0.5, 0.3, 0.42, 0.7, 0.58, 0.98, 0.5);
            travel(sound, VectorPathShape.Custom, 5.0, 0.0, VectorPathEnd.PingPong);
            envelope(sound, 200, 1_000, 1.0, 1_600);
            hall(sound, 0.12, 3.4, 0.75);
        }),
        create("seasons", "Seasons", "Jahreszeiten", Group.Journey, VectorBlend.Merge, 0.55, sound =>
        {
            wave(sound, "additive.flutes", 0.5, 0.15, 0.25).spot(0.0, 0.2);
            wave(sound, "additive.brass", 0.5, 0.85, 0.25).spot(-0.05);
            wave(sound, "additive.reed", 0.4, 0.85, 0.8).spot(-0.2, 0.3);
            wave(sound, "additive.glass", 0.4, 0.15, 0.8, 12, 0.7).spot(0.1, 0.8);
            march(sound, VectorPathShape.Circle, 4.0, scope: VectorPathScope.Song);
            orbit(sound, 0.1, 0.5);
            envelope(sound, 150, 1_000, 1.0, 1_200);
            filter(sound, 7_500);
            hall(sound, 0.2);
        }),
        create("satellite", "Satellite", "Satellit", Group.Journey, VectorBlend.Merge, 0.5, sound =>
        {
            wave(sound, "fm.2-1", 0.4, 0.5, 0.5);
            wave(sound, "vocal.wow", 0.5, 0.2, 0.3).spot(pan: -0.6);
            wave(sound, "digital.vosim", 0.5, 0.8, 0.3).spot(pan: 0.6);
            wave(sound, "additive.prime", 0.6, 0.5, 0.95).spot(space: 0.6);
            travel(sound, VectorPathShape.Circle, 22.0, 0.35);
            orbit(sound, 0.6, 0.55, oval: 0.7);
            envelope(sound, 300, 1_000, 1.0, 1_400);
            filter(sound, 5_500);
            hall(sound, 0.25, 3.4);
        }),
        create("homecoming", "Homecoming", "Heimkehr", Group.Journey, VectorBlend.Merge, 0.42, sound =>
        {
            wave(sound, "vocal.robot", 0.3, 0.05, 0.1).spot(0.0, 0.8);
            wave(sound, "analog.sync-sine", 0.6, 0.3, 0.8).spot(0.0, 0.5);
            wave(sound, "additive.strings", 0.5, 0.65, 0.3).spot(0.0, 0.3);
            wave(sound, "additive.octaves", 0.3, 0.92, 0.6);
            draw(sound, 0.03, 0.1, 0.18, 0.55, 0.34, 0.85, 0.5, 0.5, 0.68, 0.28, 0.92, 0.6);
            travel(sound, VectorPathShape.Custom, 6.0, 0.0, VectorPathEnd.Stay);
            unison(sound, 2, 9, 0.1);
            envelope(sound, 60, 1_000, 1.0, 1_300);
            filter(sound, 5_200);
            hall(sound, 0.18);
        }),

        // ---- Stimmen und Chöre ----
        create("vowel-circle", "Vowel Circle", "Vokalkreis", Group.Voice, VectorBlend.Merge, 0.45, sound =>
        {
            wave(sound, "vocal.aeiou-female", 0.0, 0.5, 0.1);
            wave(sound, "vocal.aeiou-female", 0.25, 0.86, 0.35);
            wave(sound, "vocal.aeiou-female", 0.5, 0.75, 0.85);
            wave(sound, "vocal.aeiou-female", 0.75, 0.25, 0.85);
            wave(sound, "vocal.aeiou-female", 1.0, 0.14, 0.35);
            travel(sound, VectorPathShape.Circle, 6.0, 0.4);
            unison(sound, 3, 14, 0.2);
            envelope(sound, 180, 1_000, 1.0, 800);
            filter(sound, 6_000);
            hall(sound, 0.26, 3.0);
        }),
        create("cathedral-choir", "Cathedral Choir", "Domchor", Group.Voice, VectorBlend.Merge, 0.3, sound =>
        {
            wave(sound, "vocal.choir", 0.1, 0.2, 0.3).spot(pan: -0.5);
            wave(sound, "vocal.aah-pad", 0.3, 0.8, 0.3).spot(pan: 0.5);
            wave(sound, "vocal.ooh-pad", 0.4, 0.5, 0.85);
            travel(sound, VectorPathShape.Eight, 12.0, 0.5);
            unison(sound, 4, 15, 0.6);
            envelope(sound, 320, 1_000, 1.0, 1_200);
            filter(sound, 4_500, 0.05);
            hall(sound, 0.4, 5.0, 0.9);
        }),
        create("talking-stones", "Talking Stones", "Sprechende Steine", Group.Voice, VectorBlend.Merge, 0.6, sound =>
        {
            wave(sound, "vocal.aeiou-male", 0.0, 0.15, 0.3);
            wave(sound, "vocal.aeiou-male", 0.5, 0.5, 0.8);
            wave(sound, "vocal.aeiou-male", 0.9, 0.85, 0.3);
            wave(sound, "vocal.throat", 0.4, 0.5, 0.15);
            march(sound, VectorPathShape.Star, 1.0, VectorTimeGrid.Eighth, smoothness: 0.0);
            envelope(sound, 8, 700, 0.7, 350);
            filter(sound, 3_800, 0.15);
            hall(sound, 0.16);
        }),
        create("whisper-garden", "Whisper Garden", "Flüstergarten", Group.Voice, VectorBlend.Merge, 0.4, sound =>
        {
            wave(sound, "vocal.whisper", 0.4, 0.2, 0.3).spot(space: 0.5, pan: -0.6);
            wave(sound, "vocal.hum", 0.3, 0.5, 0.7);
            wave(sound, "vocal.child", 0.5, 0.8, 0.3).spot(space: 0.5, pan: 0.6);
            noise(sound, 0.7, 0.5, 0.05, 0.22).spot(space: 0.8);
            travel(sound, VectorPathShape.Eight, 7.0, 0.5);
            orbit(sound, 0.35, 1.4, VectorOrbitShape.Jitter);
            envelope(sound, 220, 1_000, 0.95, 1_300);
            filter(sound, 5_500);
            hall(sound, 0.32, 3.8);
        }),
        create("robot-psalm", "Robot Psalm", "Roboterpsalm", Group.Voice, VectorBlend.Modulate, 0.4, sound =>
        {
            wave(sound, "vocal.robot", 0.4, 0.2, 0.5);
            wave(sound, "vocal.aeiou-male", 0.4, 0.5, 0.3);
            wave(sound, "digital.vosim", 0.4, 0.8, 0.5);
            travel(sound, VectorPathShape.Circle, 5.0, 0.2);
            envelope(sound, 30, 900, 0.9, 500);
            filter(sound, 4_200, 0.15);
            chorus(sound, 0.35);
            hall(sound, 0.24);
        }),
        create("lullaby", "Lullaby", "Schlaflied", Group.Voice, VectorBlend.Merge, 0.35, sound =>
        {
            wave(sound, "vocal.hum", 0.5, 0.25, 0.5);
            wave(sound, "vocal.o-u", 0.4, 0.6, 0.3);
            wave(sound, "additive.flutes", 0.2, 0.85, 0.65);
            travel(sound, VectorPathShape.Circle, 7.5, 0.3);
            envelope(sound, 90, 900, 0.85, 700);
            sound.ModWheelVibrato = 0.35;
            filter(sound, 3_400);
            hall(sound, 0.24);
        }),
        create("throat-song", "Throat Song", "Kehlgesang", Group.Voice, VectorBlend.Merge, 0.45, sound =>
        {
            wave(sound, "vocal.throat", 0.2, 0.1, 0.6, -12);
            wave(sound, "vocal.throat", 0.8, 0.45, 0.25, -12);
            wave(sound, "analog.resonant", 0.5, 0.75, 0.7, -12);
            wave(sound, "analog.resonant", 0.9, 0.93, 0.3, -12);
            travel(sound, VectorPathShape.Eight, 8.0, 0.1);
            orbit(sound, 0.15, 1.1);
            envelope(sound, 70, 1_000, 1.0, 500);
            filter(sound, 3_600, 0.2);
            hall(sound, 0.18);
        }),
        create("glass-voices", "Glass Voices", "Gläserne Stimmen", Group.Voice, VectorBlend.Merge, 0.38, sound =>
        {
            wave(sound, "vocal.aah-pad", 0.6, 0.15, 0.5);
            wave(sound, "additive.glass", 0.6, 0.5, 0.2).spot(space: 0.5);
            wave(sound, "vocal.e-i", 0.5, 0.85, 0.5);
            wave(sound, "fm.tine", 0.4, 0.5, 0.88).spot(space: 0.4);
            travel(sound, VectorPathShape.Star, 10.0, 0.4);
            envelope(sound, 140, 1_000, 0.9, 1_300);
            filter(sound, 6_800);
            hall(sound, 0.28, 3.6);
        }),

        // ---- Glas und Glocken ----
        create("ice-map", "Ice Map", "Eiskarte", Group.Glass, VectorBlend.Merge, 0.45, sound =>
        {
            wave(sound, "additive.glass", 0.3, 0.2, 0.3);
            wave(sound, "fm.bell", 0.6, 0.5, 0.75);
            wave(sound, "additive.bells", 0.5, 0.8, 0.3);
            wave(sound, "fm.tine", 0.6, 0.95, 0.85).spot(space: 0.5);
            travel(sound, VectorPathShape.Circle, 4.0, 0.6);
            envelope(sound, 2, 2_600, 0.0, 1_600);
            hall(sound, 0.28, 3.4);
        }),
        create("music-of-spheres", "Music of the Spheres", "Sphärenmusik", Group.Glass, VectorBlend.Merge, 0.35, sound =>
        {
            wave(sound, "additive.sine-stack", 0.4, 0.2, 0.4).spot(space: 0.4, pan: -0.5);
            wave(sound, "additive.glass", 0.6, 0.5, 0.15).spot(space: 0.6);
            wave(sound, "additive.octaves", 0.5, 0.8, 0.4).spot(space: 0.4, pan: 0.5);
            wave(sound, "fm.1-4", 0.35, 0.5, 0.85);
            travel(sound, VectorPathShape.Spiral, 15.0, 0.5, VectorPathEnd.PingPong);
            orbit(sound, 0.3, 0.25);
            envelope(sound, 500, 1_000, 1.0, 2_800);
            hall(sound, 0.34, 5.5, 0.9);
        }),
        create("frost-bell", "Frost Bell", "Frostglocke", Group.Glass, VectorBlend.Modulate, 0.35, sound =>
        {
            wave(sound, "analog.sine-tri", 0.0, 0.2, 0.5);
            wave(sound, "fm.1-7", 0.3, 0.5, 0.3);
            wave(sound, "fm.1-5", 0.5, 0.8, 0.6);
            draw(sound, 0.75, 0.5, 0.5, 0.35, 0.25, 0.5, 0.18, 0.5);
            travel(sound, VectorPathShape.Custom, 1.6, end: VectorPathEnd.Stay);
            envelope(sound, 1, 3_000, 0.0, 2_000);
            hall(sound, 0.26, 3.8);
        }),
        create("tin-stars", "Tin Stars", "Blechsterne", Group.Glass, VectorBlend.Mix, 0.6, sound =>
        {
            wave(sound, "fm.tine", 0.7, 0.2, 0.3, 12);
            wave(sound, "additive.bells", 0.7, 0.8, 0.3);
            wave(sound, "additive.prime", 0.5, 0.5, 0.85);
            march(sound, VectorPathShape.Star, 0.5, VectorTimeGrid.Sixteenth, true);
            envelope(sound, 1, 1_300, 0.0, 700);
            echo(sound, 0.25);
            hall(sound, 0.2);
        }),
        create("prayer-bowl", "Prayer Bowl", "Gebetsschale", Group.Glass, VectorBlend.Merge, 0.3, sound =>
        {
            wave(sound, "additive.pairs", 0.4, 0.3, 0.4, -12);
            wave(sound, "additive.bells", 0.3, 0.7, 0.4, -12).spot(space: 0.3);
            wave(sound, "additive.cluster", 0.3, 0.5, 0.9, -12).spot(space: 0.6);
            orbit(sound, 0.55, 0.35);
            envelope(sound, 12, 7_000, 0.0, 3_500);
            hall(sound, 0.3, 5.0, 0.85);
        }),
        create("glass-harp-trail", "Glass Trail", "Glasspur", Group.Glass, VectorBlend.Merge, 0.4, sound =>
        {
            wave(sound, "additive.glass", 0.2, 0.1, 0.5).spot(pan: -0.6);
            wave(sound, "additive.flutes", 0.6, 0.4, 0.3);
            wave(sound, "additive.glass", 0.8, 0.7, 0.7).spot(pan: 0.4);
            wave(sound, "texture.glass", 0.4, 0.95, 0.3, level: 0.6).spot(space: 0.6, pan: 0.7);
            travel(sound, VectorPathShape.Zigzag, 6.0, 0.5, VectorPathEnd.PingPong);
            envelope(sound, 90, 1_000, 0.9, 1_500);
            hall(sound, 0.3, 4.0);
        }),
        create("toy-piano-planet", "Toy Planet", "Spielzeugplanet", Group.Glass, VectorBlend.Merge, 0.5, sound =>
        {
            wave(sound, "fm.1-3", 0.55, 0.2, 0.5);
            wave(sound, "digital.chip-triangle", 0.3, 0.5, 0.2);
            wave(sound, "fm.3-1", 0.4, 0.8, 0.5);
            sound.VelocityToY = 0.8;
            sound.KeyToX = 0.6;
            orbit(sound, 0.3, 3.0, VectorOrbitShape.Flower);
            envelope(sound, 1, 1_000, 0.0, 500);
            chorus(sound, 0.2);
            hall(sound, 0.16);
        }),
        create("aurora-chimes", "Aurora Chimes", "Polarlichtspiel", Group.Glass, VectorBlend.Merge, 0.42, sound =>
        {
            wave(sound, "fm.bell", 0.3, 0.15, 0.3).spot(pan: -0.7);
            wave(sound, "fm.bell", 0.8, 0.5, 0.75);
            wave(sound, "additive.fibonacci", 0.6, 0.85, 0.3).spot(pan: 0.7);
            noise(sound, 0.95, 0.5, 0.1, 0.12).spot(space: 0.8);
            travel(sound, VectorPathShape.Eight, 3.2, 0.8);
            envelope(sound, 1, 2_200, 0.0, 1_400);
            echo(sound, 0.28, WaveSyncDivision.DottedEighth, 0.45);
            hall(sound, 0.28, 3.6);
        }),

        // ---- Bässe ----
        create("compass-bass", "Compass Bass", "Kompassbass", Group.Bass, VectorBlend.Merge, 0.45, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.2, 0.3);
            wave(sound, "analog.basic", 1.0, 0.8, 0.3);
            wave(sound, "analog.sine-tri", 0.4, 0.5, 0.85);
            draw(sound, 0.25, 0.3, 0.55, 0.45, 0.5, 0.75);
            travel(sound, VectorPathShape.Custom, 0.7, end: VectorPathEnd.Stay);
            envelope(sound, 2, 500, 0.75, 120);
            sweep(sound, 1, 350, 0.1);
            filter(sound, 420, 0.25, 2.6, WaveFilterType.Ladder24);
            sound.Width = 0.0;
        }),
        create("moving-floor", "Moving Floor", "Wandernder Boden", Group.Bass, VectorBlend.Merge, 0.5, sound =>
        {
            wave(sound, "analog.saw-square", 0.3, 0.15, 0.4);
            wave(sound, "vocal.o-u", 0.4, 0.5, 0.7);
            wave(sound, "analog.resonant", 0.4, 0.85, 0.35);
            march(sound, VectorPathShape.Circle, 0.5);
            envelope(sound, 3, 600, 0.9, 140);
            filter(sound, 1_100, 0.2, type: WaveFilterType.Ladder24);
            drive(sound, 0.25);
            sound.Width = 0.1;
        }),
        create("fm-anchor", "FM Anchor", "FM-Anker", Group.Bass, VectorBlend.Modulate, 0.4, sound =>
        {
            wave(sound, "analog.sine-tri", 0.0, 0.25, 0.5);
            wave(sound, "fm.1-1", 0.5, 0.55, 0.4);
            wave(sound, "fm.1-2", 0.6, 0.85, 0.6);
            draw(sound, 0.7, 0.5, 0.45, 0.45, 0.28, 0.5);
            travel(sound, VectorPathShape.Custom, 0.45, end: VectorPathEnd.Stay);
            envelope(sound, 1, 700, 0.55, 110);
            filter(sound, 2_600);
            sound.Width = 0.0;
        }),
        create("sub-orbit", "Sub Orbit", "Unterlaufbahn", Group.Bass, VectorBlend.Mix, 0.35, sound =>
        {
            wave(sound, "analog.basic", 0.0, 0.5, 0.75).spot(reach: 1.0);
            wave(sound, "analog.basic", 0.33, 0.2, 0.2);
            wave(sound, "analog.pwm", 0.3, 0.8, 0.2, 12, 0.35);
            orbit(sound, 0.4, 1.5);
            envelope(sound, 4, 600, 0.95, 160);
            filter(sound, 900, 0.1);
            sound.Width = 0.0;
        }),
        create("growl-map", "Growl Map", "Knurrkarte", Group.Bass, VectorBlend.Merge, 0.6, sound =>
        {
            wave(sound, "vocal.aeiou-male", 0.0, 0.1, 0.5);
            wave(sound, "analog.sync", 0.6, 0.37, 0.25);
            wave(sound, "vocal.aeiou-male", 0.6, 0.63, 0.75);
            wave(sound, "digital.formant-chip", 0.5, 0.9, 0.4);
            march(sound, VectorPathShape.Zigzag, 0.5, end: VectorPathEnd.PingPong);
            envelope(sound, 2, 600, 0.95, 90);
            filter(sound, 2_400, 0.15);
            drive(sound, 0.4, WaveDriveType.Tape);
            sound.Width = 0.2;
            solo(sound, 60);
        }),
        create("rubber-route", "Rubber Route", "Gummiroute", Group.Bass, VectorBlend.Merge, 0.4, sound =>
        {
            wave(sound, "analog.pwm", 0.3, 0.2, 0.5);
            wave(sound, "analog.saw-filter", 0.6, 0.6, 0.3);
            wave(sound, "analog.half-sine", 0.5, 0.85, 0.7);
            draw(sound, 0.2, 0.5, 0.45, 0.3, 0.8, 0.65);
            travel(sound, VectorPathShape.Custom, 0.35, end: VectorPathEnd.Stay);
            envelope(sound, 1, 380, 0.35, 90);
            sweep(sound, 1, 220);
            filter(sound, 500, 0.4, 2.2);
            sound.Width = 0.05;
        }),
        create("tectonic", "Tectonic", "Tektonik", Group.Bass, VectorBlend.Merge, 0.35, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.15, 0.4, -12).spot(pan: -0.2);
            wave(sound, "additive.brass", 0.6, 0.5, 0.7, -12);
            wave(sound, "analog.phased-saw", 0.4, 0.85, 0.4, -12).spot(pan: 0.2);
            travel(sound, VectorPathShape.Eight, 6.0);
            unison(sound, 3, 16, 0.3);
            envelope(sound, 25, 1_000, 1.0, 350);
            filter(sound, 560, 0.15);
            drive(sound, 0.3);
            hall(sound, 0.08);
        }),
        create("step-digger", "Step Digger", "Schrittgräber", Group.Bass, VectorBlend.Merge, 0.7, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.15, 0.25);
            wave(sound, "analog.basic", 1.0, 0.85, 0.25);
            wave(sound, "fm.1-2", 0.7, 0.15, 0.8);
            wave(sound, "digital.bits-saw", 0.6, 0.85, 0.8);
            march(sound, VectorPathShape.Star, 0.5, VectorTimeGrid.Sixteenth, true);
            envelope(sound, 1, 500, 0.8, 80);
            filter(sound, 1_300, 0.3, type: WaveFilterType.Ladder24);
            drive(sound, 0.2);
            sound.Width = 0.05;
        }),

        // ---- Melodie ----
        create("wanderer", "Wanderer", "Wanderer", Group.Lead, VectorBlend.Merge, 0.4, sound =>
        {
            wave(sound, "analog.basic", 0.5, 0.2, 0.4);
            wave(sound, "vocal.a-o", 0.4, 0.5, 0.75);
            wave(sound, "analog.pwm", 0.35, 0.8, 0.4);
            travel(sound, VectorPathShape.Eight, 4.5);
            envelope(sound, 12, 600, 0.9, 260);
            filter(sound, 4_200, 0.15);
            solo(sound, 70);
            sound.ModWheelVibrato = 0.4;
            echo(sound, 0.18);
            hall(sound, 0.16);
        }),
        create("silver-thread", "Silver Thread", "Silberfaden", Group.Lead, VectorBlend.Merge, 0.35, sound =>
        {
            wave(sound, "additive.flutes", 0.3, 0.2, 0.5);
            wave(sound, "additive.glass", 0.4, 0.55, 0.25);
            wave(sound, "analog.sync-sine", 0.4, 0.85, 0.6);
            sound.VelocityToY = 0.7;
            travel(sound, VectorPathShape.Circle, 5.0);
            envelope(sound, 25, 700, 0.9, 380);
            filter(sound, 6_500);
            solo(sound, 90);
            sound.ModWheelVibrato = 0.4;
            hall(sound, 0.24);
        }),
        create("brass-bearing", "Brass Bearing", "Blechpeilung", Group.Lead, VectorBlend.Merge, 0.4, sound =>
        {
            wave(sound, "additive.brass", 0.2, 0.2, 0.7).spot(-0.2);
            wave(sound, "additive.brass", 0.8, 0.6, 0.25);
            wave(sound, "analog.basic", 0.66, 0.9, 0.6);
            draw(sound, 0.15, 0.75, 0.5, 0.35, 0.65, 0.3);
            travel(sound, VectorPathShape.Custom, 0.35, end: VectorPathEnd.Stay);
            unison(sound, 2, 8, 0.1);
            envelope(sound, 18, 500, 0.85, 200);
            sweep(sound, 60, 700, 0.5);
            filter(sound, 1_500, 0.1, 1.7);
            hall(sound, 0.16);
        }),
        create("pixel-pilgrim", "Pixel Pilgrim", "Pixelpilger", Group.Lead, VectorBlend.Mix, 0.6, sound =>
        {
            wave(sound, "digital.chip-pulse", 0.2, 0.2, 0.3);
            wave(sound, "digital.chip-pulse", 0.7, 0.8, 0.3);
            wave(sound, "digital.chip-triangle", 0.5, 0.5, 0.8);
            march(sound, VectorPathShape.Star, 0.5, VectorTimeGrid.ThirtySecond, true);
            envelope(sound, 1, 500, 0.7, 120);
            echo(sound, 0.22);
            hall(sound, 0.1);
        }),
        create("sync-voyager", "Sync Voyager", "Sync-Reisender", Group.Lead, VectorBlend.Merge, 0.45, sound =>
        {
            wave(sound, "analog.sync", 0.1, 0.1, 0.6);
            wave(sound, "analog.sync", 0.5, 0.45, 0.3);
            wave(sound, "analog.square-sync", 0.6, 0.75, 0.7);
            wave(sound, "analog.sync", 1.0, 0.95, 0.3);
            travel(sound, VectorPathShape.Zigzag, 3.0, 0.0, VectorPathEnd.PingPong);
            unison(sound, 2, 10, 0.05);
            envelope(sound, 4, 600, 0.9, 200);
            filter(sound, 5_000, 0.1);
            solo(sound, 50);
            echo(sound, 0.2);
            hall(sound, 0.12);
        }),
        create("breath-line", "Breath Line", "Atemlinie", Group.Lead, VectorBlend.Merge, 0.35, sound =>
        {
            wave(sound, "additive.flutes", 0.2, 0.3, 0.5);
            wave(sound, "additive.reed", 0.3, 0.7, 0.45);
            noise(sound, 0.62, 0.5, 0.02, 0.5).spot(reach: 0.4);
            draw(sound, 0.45, 0.15, 0.35, 0.45, 0.5, 0.6);
            travel(sound, VectorPathShape.Custom, 0.4, end: VectorPathEnd.Stay);
            orbit(sound, 0.15, 4.6, VectorOrbitShape.Circle);
            envelope(sound, 45, 600, 0.9, 220);
            filter(sound, 4_800);
            sound.ModWheelVibrato = 0.4;
            hall(sound, 0.22);
        }),
        create("acid-atlas", "Acid Atlas", "Säureatlas", Group.Lead, VectorBlend.Merge, 0.5, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.2, 0.3);
            wave(sound, "analog.resonant", 0.6, 0.5, 0.7);
            wave(sound, "analog.basic", 1.0, 0.8, 0.3);
            march(sound, VectorPathShape.Circle, 1.0);
            envelope(sound, 1, 350, 0.5, 80);
            sweep(sound, 1, 260);
            filter(sound, 520, 0.68, 2.8, WaveFilterType.Ladder24);
            drive(sound, 0.35);
            solo(sound, 60);
            sound.Width = 0.05;
            echo(sound, 0.14);
        }),
        create("feather-lead", "Feather", "Feder", Group.Lead, VectorBlend.Merge, 0.35, sound =>
        {
            wave(sound, "analog.sine-tri", 0.4, 0.3, 0.6);
            wave(sound, "additive.odd-even", 0.4, 0.7, 0.4);
            wave(sound, "vocal.i-u", 0.6, 0.5, 0.1).spot(space: 0.3);
            travel(sound, VectorPathShape.Circle, 3.0);
            envelope(sound, 8, 1_100, 0.45, 320);
            filter(sound, 5_200);
            chorus(sound, 0.3);
            hall(sound, 0.22);
        }),

        // ---- Rhythmus ----
        create("time-travel", "Beat Journey", "Taktreise", Group.Rhythm, VectorBlend.Merge, 0.8, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.12, 0.5).spot(-0.15);
            wave(sound, "fm.bell", 0.5, 0.3, 0.2).spot(space: 0.3, pan: -0.4);
            wave(sound, "vocal.yeah", 0.4, 0.3, 0.8);
            wave(sound, "digital.ppg-3", 0.5, 0.5, 0.5);
            wave(sound, "additive.glass", 0.6, 0.72, 0.2).spot(space: 0.4, pan: 0.4);
            wave(sound, "analog.sync", 0.5, 0.72, 0.8);
            wave(sound, "additive.flutes", 0.3, 0.9, 0.5);
            march(sound, VectorPathShape.Star, 1.0, VectorTimeGrid.Sixteenth, true, VectorPathScope.Song);
            envelope(sound, 3, 1_000, 1.0, 250);
            filter(sound, 5_000, 0.15);
            echo(sound, 0.16);
            hall(sound, 0.14);
        }),
        create("wave-train", "Wave Train", "Wellenzug", Group.Rhythm, VectorBlend.Merge, 0.45, sound =>
        {
            sequence(wave(sound, "digital.ppg-1", 0.3, 0.2, 0.3), WaveSyncDivision.Eighth, 0.15, VectorSequenceContent.Tables, 0.0, 0.4, 0.15, 0.7, 0.3, 0.55, 0.1, 0.9);
            sequence(wave(sound, "additive.drawbars", 0.3, 0.8, 0.3), WaveSyncDivision.Sixteenth, 0.1, VectorSequenceContent.Tables, 0.2, 0.8, 0.4, 0.6, 0.1, 1.0);
            wave(sound, "vocal.choir", 0.2, 0.5, 0.85).spot(space: 0.4);
            travel(sound, VectorPathShape.Circle, 9.0);
            envelope(sound, 10, 1_000, 1.0, 400);
            filter(sound, 4_600, 0.12);
            chorus(sound, 0.25);
            hall(sound, 0.18);
        }),
        create("clockwork-coast", "Clockwork Coast", "Uhrwerkküste", Group.Rhythm, VectorBlend.Mix, 0.75, sound =>
        {
            wave(sound, "fm.1-4", 0.5, 0.2, 0.2, 12);
            wave(sound, "analog.pwm", 0.2, 0.8, 0.2);
            wave(sound, "additive.bells", 0.5, 0.2, 0.8);
            wave(sound, "analog.basic", 0.66, 0.8, 0.8, -12);
            march(sound, VectorPathShape.Zigzag, 0.5, VectorTimeGrid.Sixteenth, true, end: VectorPathEnd.PingPong);
            envelope(sound, 1, 900, 0.75, 160);
            filter(sound, 4_000, 0.2);
            echo(sound, 0.2);
        }),
        create("pulse-meridian", "Pulse Meridian", "Pulsmeridian", Group.Rhythm, VectorBlend.Merge, 0.4, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.2, 0.4);
            wave(sound, "additive.strings", 0.5, 0.8, 0.4);
            wave(sound, "analog.pwm", 0.4, 0.5, 0.85);
            travel(sound, VectorPathShape.Circle, 8.0);
            unison(sound, 2, 12, 0.2);
            sound.Steps.Division = WaveSyncDivision.Eighth;
            sound.Modulate(VectorModSource.Steps, VectorModDestination.Amplitude, 0.7).Modulate(VectorModSource.Steps, VectorModDestination.Cutoff, 0.2);
            envelope(sound, 4, 1_000, 1.0, 220);
            filter(sound, 2_400, 0.2);
            hall(sound, 0.16);
        }),
        create("polyrhythm", "Three over Four", "Drei gegen Vier", Group.Rhythm, VectorBlend.Merge, 0.7, sound =>
        {
            sequence(wave(sound, "vocal.aeiou-female", 0.0, 0.2, 0.4), WaveSyncDivision.EighthTriplet, 0.2, VectorSequenceContent.Positions, 0.0, 0.5, 1.0);
            sequence(wave(sound, "digital.ppg-6", 0.0, 0.8, 0.4), WaveSyncDivision.Sixteenth, 0.1, VectorSequenceContent.Positions, 0.1, 0.9, 0.4, 0.7);
            wave(sound, "additive.octaves", 0.5, 0.5, 0.9);
            march(sound, VectorPathShape.Eight, 2.0);
            envelope(sound, 3, 1_000, 1.0, 260);
            filter(sound, 4_800);
            hall(sound, 0.18);
        }),
        create("dice-road", "Dice Road", "Würfelweg", Group.Rhythm, VectorBlend.Merge, 0.5, sound =>
        {
            VectorSourceSettings first = sequence(wave(sound, "fm.1-3", 0.2, 0.25, 0.4), WaveSyncDivision.Sixteenth, 0.1, VectorSequenceContent.Positions, 0.0, 0.3, 0.6, 1.0, 0.2, 0.8);
            first.Sequence.Mode = VectorSequenceMode.Random;
            VectorSourceSettings second = sequence(wave(sound, "analog.basic", 0.2, 0.75, 0.4), WaveSyncDivision.Eighth, 0.2, VectorSequenceContent.Tables, 0.0, 0.2, 0.5, 0.8, 1.0);
            (second.Sequence.Mode, second.Sequence.Chance) = (VectorSequenceMode.Random, 0.7);
            wave(sound, "additive.flutes", 0.4, 0.5, 0.9);
            travel(sound, VectorPathShape.Eight, 6.0, 0.4);
            envelope(sound, 2, 900, 0.8, 300);
            filter(sound, 4_400, 0.15);
            echo(sound, 0.2);
            hall(sound, 0.14);
        }),
        create("strobe-city", "Strobe City", "Stroboskopstadt", Group.Rhythm, VectorBlend.Merge, 0.7, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.15, 0.3).spot(pan: -0.6);
            wave(sound, "analog.sync", 0.7, 0.85, 0.3).spot(pan: 0.6);
            wave(sound, "analog.basic", 1.0, 0.5, 0.8).spot(-0.4);
            march(sound, VectorPathShape.Star, 0.25, VectorTimeGrid.Sixteenth, true, VectorPathScope.Song);
            unison(sound, 3, 14, 0.0);
            envelope(sound, 2, 800, 0.95, 160);
            filter(sound, 5_500, 0.1);
            hall(sound, 0.14);
        }),
        create("ratchet-river", "Ratchet River", "Ratschenfluss", Group.Rhythm, VectorBlend.Modulate, 0.5, sound =>
        {
            wave(sound, "analog.sine-tri", 0.3, 0.2, 0.5);
            sequence(wave(sound, "fm.1-2", 0.3, 0.5, 0.3), WaveSyncDivision.ThirtySecond, 0.3, VectorSequenceContent.Positions, 0.1, 0.4, 0.8, 0.2, 0.6, 1.0, 0.3, 0.7);
            wave(sound, "digital.walsh", 0.4, 0.8, 0.6);
            march(sound, VectorPathShape.Circle, 1.0);
            envelope(sound, 2, 900, 0.85, 220);
            filter(sound, 4_200, 0.1);
            echo(sound, 0.18);
            hall(sound, 0.12);
        }),

        // ---- Räume und Fremdes ----
        create("event-horizon", "Event Horizon", "Ereignishorizont", Group.Strange, VectorBlend.Merge, 0.3, sound =>
        {
            wave(sound, "texture.rumble", 0.4, 0.5, 0.95, -12).spot(-0.4, 0.5);
            wave(sound, "analog.saw-filter", 0.3, 0.15, 0.4, -12).spot(-0.2, 0.6, -0.7);
            wave(sound, "texture.metal", 0.4, 0.85, 0.4, level: 0.7).spot(0.0, 0.8, 0.7);
            noise(sound, 0.25, 0.5, 0.05, 0.5).spot(space: 0.9);
            travel(sound, VectorPathShape.Spiral, 14.0, 0.3, VectorPathEnd.PingPong);
            envelope(sound, 900, 1_000, 1.0, 3_000);
            hall(sound, 0.36, 7.0, 1.0);
        }),
        create("rain-window", "Rain on the Window", "Regen am Fenster", Group.Strange, VectorBlend.Merge, 0.5, sound =>
        {
            noise(sound, 0.85, 0.2, 0.3, 0.5).spot(space: 0.3, pan: -0.5);
            wave(sound, "additive.flutes", 0.3, 0.5, 0.75);
            noise(sound, 0.6, 0.8, 0.3, 0.5).spot(space: 0.5, pan: 0.5);
            orbit(sound, 0.8, 2.3, VectorOrbitShape.Jitter, 0.8);
            travel(sound, VectorPathShape.Circle, 9.0, 0.4);
            envelope(sound, 200, 1_000, 1.0, 1_800);
            hall(sound, 0.28, 4.0);
        }),
        create("insect-parliament", "Insect Parliament", "Insektenparlament", Group.Strange, VectorBlend.Modulate, 0.4, sound =>
        {
            wave(sound, "digital.glitch", 0.4, 0.2, 0.3, 12, 0.8).spot(pan: -0.7);
            wave(sound, "fm.5-1", 0.6, 0.5, 0.75);
            wave(sound, "digital.random-steps", 0.5, 0.8, 0.3, 12, 0.8).spot(pan: 0.7);
            travel(sound, VectorPathShape.Star, 1.7, 0.7, smoothness: 0.2);
            orbit(sound, 0.4, 7.0, VectorOrbitShape.Jitter);
            envelope(sound, 40, 900, 0.8, 700);
            filter(sound, 6_500);
            echo(sound, 0.22, WaveSyncDivision.Sixteenth, 0.4);
            hall(sound, 0.22);
        }),
        create("magnetic-storm", "Magnetic Storm", "Magnetsturm", Group.Strange, VectorBlend.Modulate, 0.3, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.15, 0.4);
            wave(sound, "fm.feedback", 0.7, 0.5, 0.2);
            wave(sound, "digital.ring-bits", 0.5, 0.85, 0.6);
            wave(sound, "texture.static", 0.5, 0.5, 0.95, level: 0.6).spot(space: 0.5);
            travel(sound, VectorPathShape.Eight, 4.0, 0.5);
            orbit(sound, 0.5, 3.3, VectorOrbitShape.Flower);
            envelope(sound, 120, 1_000, 1.0, 1_200);
            filter(sound, 3_200, 0.3);
            drive(sound, 0.35);
            hall(sound, 0.24, 3.8);
        }),
        create("underground-lake", "Underground Lake", "Unterirdischer See", Group.Strange, VectorBlend.Merge, 0.35, sound =>
        {
            wave(sound, "analog.half-sine", 0.2, 0.2, 0.7).spot(-0.3, 0.7);
            wave(sound, "additive.hollow", 0.6, 0.5, 0.35).spot(space: 0.6);
            wave(sound, "texture.mist", 0.4, 0.8, 0.7, level: 0.6).spot(-0.1, 0.9);
            draw(sound, 0.2, 0.75, 0.35, 0.5, 0.5, 0.3, 0.7, 0.55, 0.85, 0.75, 0.5, 0.9);
            travel(sound, VectorPathShape.Custom, 10.0, 0.4);
            envelope(sound, 15, 3_500, 0.35, 2_600);
            echo(sound, 0.25, WaveSyncDivision.Quarter, 0.5);
            hall(sound, 0.32, 6.0, 0.95);
        }),
        create("broken-radio", "Broken Radio", "Kaputtes Radio", Group.Strange, VectorBlend.Mix, 0.85, sound =>
        {
            noise(sound, 0.55, 0.15, 0.3, 0.6);
            wave(sound, "vocal.robot", 0.5, 0.4, 0.75).spot(-0.15);
            wave(sound, "digital.bitcrush", 0.6, 0.65, 0.3);
            wave(sound, "texture.static", 0.4, 0.9, 0.7, level: 0.7);
            travel(sound, VectorPathShape.Star, 1.1, 0.6, smoothness: 0.0);
            sound.Path.TimeGrid = VectorTimeGrid.ThirtySecond;
            envelope(sound, 5, 900, 0.9, 300);
            filter(sound, 1_900, 0.35, type: WaveFilterType.Multimode);
            sound.Filter.Morph = 1.0;
            drive(sound, 0.4);
            hall(sound, 0.1);
        }),
        create("dream-machine", "Dream Machine", "Traummaschine", Group.Strange, VectorBlend.Merge, 0.35, sound =>
        {
            sequence(wave(sound, "texture.shimmer", 0.3, 0.2, 0.3), WaveSyncDivision.Quarter, 1.0, VectorSequenceContent.Tables, 0.1, 0.5, 0.9, 0.3).spot(space: 0.6, pan: -0.5);
            wave(sound, "vocal.choir", 0.3, 0.8, 0.3).spot(space: 0.6, pan: 0.5);
            wave(sound, "additive.pairs", 0.6, 0.5, 0.8, 7).spot(space: 0.4);
            travel(sound, VectorPathShape.Spiral, 11.0, 0.6, VectorPathEnd.PingPong);
            unison(sound, 2, 14, 0.5);
            envelope(sound, 600, 1_000, 1.0, 2_600);
            filter(sound, 5_200);
            chorus(sound, 0.4, 0.3);
            hall(sound, 0.34, 6.0, 0.95);
        }),
        create("black-tide", "Black Tide", "Schwarze Flut", Group.Strange, VectorBlend.Merge, 0.3, sound =>
        {
            wave(sound, "analog.basic", 0.66, 0.2, 0.3, -12).spot(-0.2, 0.3, -0.6);
            wave(sound, "vocal.throat", 0.6, 0.8, 0.3, -12).spot(-0.1, 0.3, 0.6);
            wave(sound, "additive.cluster", 0.6, 0.5, 0.85, -12).spot(-0.3, 0.6);
            travel(sound, VectorPathShape.Circle, 13.0, 0.4);
            unison(sound, 3, 22, 0.7);
            envelope(sound, 700, 1_000, 1.0, 2_600);
            filter(sound, 1_050, 0.25);
            drive(sound, 0.25);
            hall(sound, 0.3, 5.5, 0.9);
        }),
    ];
}
