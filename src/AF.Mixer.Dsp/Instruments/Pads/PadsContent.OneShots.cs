using static AF.Mixer.Dsp.Instruments.Pads.PadsFactorySynth;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>
/// Die 400 Werks-One-Shots: 60 Kicks, 24 808-Bässe (alle zwölf Töne, sauber und verzerrt), 56 Snares und Rims,
/// 32 Claps und Snaps, 64 Hi-Hats, 28 Becken, 32 Toms, 64 Percussion-Klänge und 40 Effekte. Jeder Klang wird beim
/// ersten Gebrauch aus seinem Rezept gerechnet (immer gleich, ohne mitgelieferte Dateien).
/// </summary>
public static partial class PadsContent
{
    private static readonly string[] s_noteNames = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    // Familie: Schlüssel, Name, Art, Anzahl, Rezept (Zufall, Lage 0 … 1 in der Familie, Nummer ab 0), eigener Name je Nummer.
    private sealed record Family(string Key, string Name, PadsSoundCategory Category, int Count, Func<Random, double, int, float[]> Render,
        Func<int, string>? NameOf = null);

    private static readonly Family[] s_families =
    [
        // ---- Kicks (60) ----
        new("kick-sub", "Sub Kick", PadsSoundCategory.Kick, 10, (random, spread, _) =>
        {
            float[] buffer = Buffer(1.0);
            double frequency = 44.0 + (14.0 * spread);
            Sine(buffer, frequency * 4.0, frequency, 0.025 + (0.01 * random.NextDouble()), 0.25 + (0.25 * spread) + (0.05 * random.NextDouble()), 1.0);
            Noise(buffer, random, 0.003, 0.15, filter: Filter.LowPass, cutoffHz: 4_000.0);
            Saturate(buffer, 1.3);
            return buffer;
        }),
        new("kick-punch", "Punch Kick", PadsSoundCategory.Kick, 10, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.8);
            double frequency = 55.0 + (15.0 * spread);
            Sine(buffer, frequency * 6.0, frequency, 0.012, 0.15 + (0.12 * spread), 1.0);
            Sine(buffer, frequency * 2.0, frequency * 2.0, 0.01, 0.03, 0.2);
            Noise(buffer, random, 0.004, 0.4, filter: Filter.HighPass, cutoffHz: 2_000.0 + (1_000.0 * random.NextDouble()));
            Saturate(buffer, 2.0);
            return buffer;
        }),
        new("kick-round", "Round Kick", PadsSoundCategory.Kick, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(1.0);
            double frequency = 50.0 + (8.0 * spread);
            Sine(buffer, frequency * 3.0, frequency, 0.04, 0.28 + (0.2 * spread), 1.0);
            Noise(buffer, random, 0.002, 0.25, filter: Filter.LowPass, cutoffHz: 4_000.0);
            Saturate(buffer, 1.2);
            return buffer;
        }),
        new("kick-hard", "Hard Kick", PadsSoundCategory.Kick, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.8);
            double frequency = 48.0 + (8.0 * spread);
            Sine(buffer, frequency * 8.0, frequency, 0.01, 0.18 + (0.15 * spread), 1.0, shape: 0.2);
            Noise(buffer, random, 0.003, 0.25, filter: Filter.BandPass, cutoffHz: 3_000.0);
            Saturate(buffer, 3.0 + (2.0 * spread));
            Svf(buffer, Filter.LowPass, 5_000.0 + (3_000.0 * random.NextDouble()));
            return buffer;
        }),
        new("kick-acoustic", "Acoustic Kick", PadsSoundCategory.Kick, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.6);
            double frequency = 58.0 + (16.0 * spread);
            Modes(buffer, frequency, [(1.0, 1.0, 0.12 + (0.08 * spread)), (1.59, 0.35, 0.05), (2.14, 0.2, 0.03), (2.65, 0.1, 0.02)], 1.0, 0.4, 0.02);
            Noise(buffer, random, 0.006, 0.35, filter: Filter.LowPass, cutoffHz: 3_000.0 + (1_500.0 * random.NextDouble()));
            return Room(buffer, 0.35, 0.12, 0.3);
        }),
        new("kick-lofi", "Lo-Fi Kick", PadsSoundCategory.Kick, 8, (random, spread, index) =>
        {
            float[] buffer = Buffer(0.9);
            double frequency = 50.0 + (10.0 * spread);
            Sine(buffer, frequency * 3.5, frequency, 0.035, 0.25 + (0.15 * random.NextDouble()), 1.0);
            Noise(buffer, random, 0.004, 0.2, filter: Filter.LowPass, cutoffHz: 2_500.0);
            Crush(buffer, 8 + (index % 3), 2 + (index % 2));
            Svf(buffer, Filter.LowPass, 3_500.0);
            return buffer;
        }),
        new("kick-boom", "Boom Kick", PadsSoundCategory.Kick, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(1.8);
            double frequency = 40.0 + (8.0 * spread);
            Sine(buffer, frequency * 3.0, frequency, 0.06, 0.5 + (0.3 * spread) + (0.1 * random.NextDouble()), 1.0);
            Saturate(buffer, 1.5);
            return buffer;
        }),

        // ---- 808 (24): zwölf Töne C1 … H1, sauber und verzerrt ----
        new("808", "808", PadsSoundCategory.Kick, 24, (random, _, index) =>
        {
            float[] buffer = Buffer(2.5);
            double frequency = 440.0 * Math.Pow(2.0, ((24 + (index % 12)) - 69) / 12.0);
            Sine(buffer, frequency * 2.2, frequency, 0.05, 0.7 + (0.1 * random.NextDouble()), 1.0);
            if (index >= 12)
            {
                Saturate(buffer, 3.0);
                Svf(buffer, Filter.LowPass, 6_000.0);
            }

            return buffer;
        }, index => "808 " + (index >= 12 ? "Dirty " : "Clean ") + s_noteNames[index % 12]),

        // ---- Snares und Rims (56) ----
        new("snare-electro", "Electro Snare", PadsSoundCategory.Snare, 10, ElectroSnare),
        new("snare-crack", "Crack Snare", PadsSoundCategory.Snare, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.5);
            double tone = 220.0 + (50.0 * spread);
            Sine(buffer, tone * 2.0, tone, 0.006, 0.04, 0.5);
            Noise(buffer, random, 0.07 + (0.04 * spread), 1.0, filter: Filter.HighPass, cutoffHz: 2_000.0 + (800.0 * random.NextDouble()));
            Saturate(buffer, 2.0);
            return buffer;
        }),
        new("snare-fat", "Fat Snare", PadsSoundCategory.Snare, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.6);
            double tone = 160.0 + (30.0 * spread);
            Sine(buffer, tone * 1.8, tone, 0.015, 0.08, 0.8);
            Noise(buffer, random, 0.18 + (0.08 * spread), 0.7, filter: Filter.LowPass, cutoffHz: 7_000.0);
            return Room(buffer, 0.5, 0.18, 0.5);
        }),
        new("snare-acoustic", "Acoustic Snare", PadsSoundCategory.Snare, 10, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.6);
            double frequency = 185.0 + (40.0 * spread);
            Modes(buffer, frequency, [(1.0, 1.0, 0.07), (1.59, 0.6, 0.05), (2.14, 0.4, 0.04), (2.3, 0.3, 0.035), (2.65, 0.2, 0.03)], 0.6, 0.15, 0.01);
            Noise(buffer, random, 0.16 + (0.06 * spread), 0.9, attackSeconds: 0.001, filter: Filter.BandPass, cutoffHz: 4_500.0 + (1_500.0 * random.NextDouble()), resonance: 0.6);
            return Room(buffer, 0.4, 0.15, 0.4);
        }),
        new("rim", "Rim", PadsSoundCategory.Snare, 10, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.15);
            Sine(buffer, 1_700.0 + (300.0 * spread), 1_700.0 + (300.0 * spread), 0.01, 0.012, 0.8);
            Sine(buffer, 450.0 + (100.0 * random.NextDouble()), 450.0, 0.01, 0.025, 0.6);
            Noise(buffer, random, 0.004, 0.3, filter: Filter.HighPass, cutoffHz: 3_000.0);
            return buffer;
        }),
        new("snare-lofi", "Lo-Fi Snare", PadsSoundCategory.Snare, 10, (random, spread, index) =>
        {
            float[] buffer = ElectroSnare(random, spread, index);
            Crush(buffer, 8 + (index % 4), 2 + (index % 2));
            Svf(buffer, Filter.LowPass, 5_000.0);
            return buffer;
        }),

        // ---- Claps und Snaps (32) ----
        new("clap", "Clap", PadsSoundCategory.Clap, 12, (random, spread, index) =>
        {
            float[] buffer = Buffer(0.6);
            Clap(buffer, random, 3 + (index % 2), 0.009 + (0.004 * spread), 0.12 + (0.12 * spread), 1_100.0 + (500.0 * random.NextDouble()), 1.0);
            return buffer;
        }),
        new("clap-room", "Room Clap", PadsSoundCategory.Clap, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.5);
            Clap(buffer, random, 4, 0.011, 0.15, 1_200.0 + (300.0 * random.NextDouble()), 1.0);
            return Room(buffer, 0.7 + (0.3 * spread), 0.35, 0.7);
        }),
        new("snap", "Snap", PadsSoundCategory.Clap, 6, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.2);
            Noise(buffer, random, 0.03 + (0.02 * spread), 1.0, filter: Filter.BandPass, cutoffHz: 2_800.0 + (600.0 * spread), resonance: 2.5);
            Sine(buffer, 1_600.0, 1_600.0, 0.01, 0.015, 0.3);
            return buffer;
        }),
        new("clap-stack", "Stack Clap", PadsSoundCategory.Clap, 6, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.7);
            Clap(buffer, random, 6, 0.006, 0.2 + (0.1 * spread), 1_500.0, 1.0);
            Clap(buffer, random, 3, 0.012, 0.15, 900.0, 0.6);
            return buffer;
        }),

        // ---- Hi-Hats (64) ----
        new("hat-closed", "Closed Hat", PadsSoundCategory.HiHat, 12, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.25);
            Noise(buffer, random, 0.025 + (0.03 * spread), 1.0, filter: Filter.HighPass, cutoffHz: 7_000.0 + (1_500.0 * random.NextDouble()));
            return buffer;
        }),
        new("hat-metal", "Metal Hat", PadsSoundCategory.HiHat, 12, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.3);
            Metal(buffer, 300.0 + (250.0 * spread), 0.02 + (0.03 * random.NextDouble()), 1.0, 7_000.0);
            return buffer;
        }),
        new("hat-open", "Open Hat", PadsSoundCategory.HiHat, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(1.4);
            Noise(buffer, random, 0.25 + (0.2 * spread), 1.0, holdSeconds: 0.02, filter: Filter.HighPass, cutoffHz: 6_500.0 + (1_000.0 * random.NextDouble()));
            return buffer;
        }),
        new("hat-open-metal", "Metal Open Hat", PadsSoundCategory.HiHat, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(1.6);
            Metal(buffer, 320.0 + (200.0 * spread), 0.3 + (0.25 * random.NextDouble()), 1.0, 6_000.0, holdSeconds: 0.01);
            return buffer;
        }),
        new("hat-pedal", "Pedal Hat", PadsSoundCategory.HiHat, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.3);
            Noise(buffer, random, 0.04, 1.0, attackSeconds: 0.003, filter: Filter.HighPass, cutoffHz: 5_000.0 + (1_000.0 * spread));
            Metal(buffer, 350.0 + (100.0 * random.NextDouble()), 0.03, 0.5, 5_000.0, attackSeconds: 0.003);
            return buffer;
        }),
        new("hat-trap", "Trap Hat", PadsSoundCategory.HiHat, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.15);
            Noise(buffer, random, 0.012 + (0.01 * spread), 1.0, filter: Filter.HighPass, cutoffHz: 9_000.0);
            Metal(buffer, 480.0 + (60.0 * random.NextDouble()), 0.012, 0.4, 9_000.0);
            return buffer;
        }),
        new("hat-lofi", "Lo-Fi Hat", PadsSoundCategory.HiHat, 8, (random, spread, index) =>
        {
            float[] buffer = Buffer(0.3);
            Noise(buffer, random, 0.03 + (0.03 * spread), 1.0, filter: Filter.HighPass, cutoffHz: 6_000.0);
            Crush(buffer, 6 + (index % 3), 3);
            Svf(buffer, Filter.LowPass, 9_000.0);
            return buffer;
        }),

        // ---- Becken (28) ----
        new("crash", "Crash", PadsSoundCategory.Cymbal, 10, Crash),
        new("ride", "Ride", PadsSoundCategory.Cymbal, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(3.5);
            Metal(buffer, 400.0 + (100.0 * spread), 1.2 + (0.5 * random.NextDouble()), 0.5, 5_000.0, bandHz: 8_000.0);
            Modes(buffer, 600.0 + (100.0 * spread), [(1.0, 0.4, 0.6), (2.76, 0.25, 0.4), (5.4, 0.15, 0.3)], 0.5);
            Noise(buffer, random, 0.6, 0.15, filter: Filter.HighPass, cutoffHz: 7_000.0);
            return buffer;
        }),
        new("ride-bell", "Ride Bell", PadsSoundCategory.Cymbal, 4, (random, spread, _) =>
        {
            float[] buffer = Buffer(2.5);
            Modes(buffer, 700.0 + (200.0 * spread), [(1.0, 1.0, 0.9), (2.32, 0.5, 0.6), (3.86, 0.35, 0.45), (5.1, 0.2, 0.3)], 0.8);
            Metal(buffer, 450.0 + (50.0 * random.NextDouble()), 0.4, 0.2, 6_000.0);
            return buffer;
        }),
        new("china", "China", PadsSoundCategory.Cymbal, 3, (random, spread, index) =>
        {
            float[] buffer = Crash(random, spread, index);
            Saturate(buffer, 2.5);
            Svf(buffer, Filter.BandPass, 3_500.0, 0.5);
            return buffer;
        }),
        new("splash", "Splash", PadsSoundCategory.Cymbal, 3, (random, spread, _) =>
        {
            float[] buffer = Buffer(1.2);
            Noise(buffer, random, 0.3 + (0.1 * spread), 0.8, attackSeconds: 0.001, filter: Filter.HighPass, cutoffHz: 5_000.0);
            Metal(buffer, 350.0, 0.25, 0.5, 5_000.0);
            return buffer;
        }),

        // ---- Toms (32): von tief nach hoch ----
        new("tom-electro", "Electro Tom", PadsSoundCategory.Tom, 12, (_, spread, _) =>
        {
            float[] buffer = Buffer(1.0);
            double frequency = 80.0 * Math.Pow(2.0, 1.7 * spread);
            Sine(buffer, frequency * 1.8, frequency, 0.06, 0.18 + (0.1 * (1.0 - spread)), 1.0);
            return buffer;
        }),
        new("tom-acoustic", "Acoustic Tom", PadsSoundCategory.Tom, 12, (random, spread, _) =>
        {
            float[] buffer = Buffer(1.0);
            double frequency = 75.0 * Math.Pow(2.0, 1.6 * spread);
            Modes(buffer, frequency, [(1.0, 1.0, 0.25 + (0.15 * (1.0 - spread))), (1.5, 0.35, 0.12), (2.0, 0.15, 0.08), (2.44, 0.1, 0.06)], 1.0, 0.12, 0.02);
            Noise(buffer, random, 0.01, 0.2, filter: Filter.LowPass, cutoffHz: 3_000.0);
            return Room(buffer, 0.4, 0.12, 0.4);
        }),
        new("tom-synth", "Synth Tom", PadsSoundCategory.Tom, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.9);
            double frequency = 90.0 * Math.Pow(2.0, 1.5 * spread);
            Sine(buffer, frequency * 3.0, frequency, 0.09, 0.22, 1.0, shape: 0.4);
            Noise(buffer, random, 0.02, 0.15, filter: Filter.BandPass, cutoffHz: frequency * 8.0);
            return buffer;
        }),

        // ---- Percussion (64) ----
        new("cowbell", "Cowbell", PadsSoundCategory.Percussion, 6, (_, spread, _) =>
        {
            float[] buffer = Buffer(0.6);
            double scale = 0.9 + (0.2 * spread);
            Sine(buffer, 540.0 * scale, 540.0 * scale, 0.01, 0.08 + (0.06 * spread), 0.6, shape: 0.8);
            Sine(buffer, 800.0 * scale, 800.0 * scale, 0.01, 0.07 + (0.05 * spread), 0.5, shape: 0.8);
            Svf(buffer, Filter.BandPass, 2_000.0, 1.0);
            return buffer;
        }),
        new("clave", "Clave", PadsSoundCategory.Percussion, 6, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.15);
            double frequency = 2_200.0 + (400.0 * spread);
            Sine(buffer, frequency, frequency, 0.01, 0.018 + (0.01 * random.NextDouble()), 1.0);
            return buffer;
        }),
        new("woodblock", "Woodblock", PadsSoundCategory.Percussion, 6, (_, spread, _) =>
        {
            float[] buffer = Buffer(0.2);
            Modes(buffer, 900.0 + (400.0 * spread), [(1.0, 1.0, 0.03), (2.1, 0.4, 0.015), (3.4, 0.2, 0.01)], 1.0);
            return buffer;
        }),
        new("conga", "Conga", PadsSoundCategory.Percussion, 8, (random, spread, index) =>
        {
            float[] buffer = Buffer(0.7);
            Modes(buffer, 180.0 + (200.0 * spread), [(1.0, 1.0, 0.15), (1.58, 0.35, 0.07), (2.1, 0.2, 0.05)], 1.0, 0.08);
            Noise(buffer, random, 0.01, 0.3 * (index % 2), filter: Filter.BandPass, cutoffHz: 2_000.0);
            return buffer;
        }),
        new("bongo", "Bongo", PadsSoundCategory.Percussion, 6, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.4);
            Modes(buffer, 300.0 + (220.0 * spread), [(1.0, 1.0, 0.08), (1.6, 0.4, 0.04), (2.3, 0.2, 0.03)], 1.0, 0.1);
            Noise(buffer, random, 0.006, 0.2, filter: Filter.BandPass, cutoffHz: 3_000.0);
            return buffer;
        }),
        new("shaker", "Shaker", PadsSoundCategory.Percussion, 8, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.4);
            Noise(buffer, random, 0.05 + (0.04 * spread), 1.0, attackSeconds: 0.001 + (0.002 * spread), holdSeconds: 0.015,
                filter: Filter.BandPass, cutoffHz: 7_000.0 + (2_000.0 * random.NextDouble()), resonance: 0.8);
            return buffer;
        }),
        new("tambourine", "Tambourine", PadsSoundCategory.Percussion, 6, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.6);
            Metal(buffer, 1_100.0 + (300.0 * spread), 0.12 + (0.1 * spread), 0.7, 7_000.0, bandHz: 9_000.0);
            Noise(buffer, random, 0.08, 0.5, filter: Filter.HighPass, cutoffHz: 8_000.0);
            return buffer;
        }),
        new("triangle", "Triangle", PadsSoundCategory.Percussion, 4, (_, spread, _) =>
        {
            float[] buffer = Buffer(3.0);
            Modes(buffer, 1_800.0 + (600.0 * spread), [(1.0, 1.0, 1.2), (2.76, 0.4, 0.9), (5.4, 0.25, 0.7), (8.9, 0.15, 0.5)], 0.7);
            return buffer;
        }),
        new("cabasa", "Cabasa", PadsSoundCategory.Percussion, 4, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.25);
            Noise(buffer, random, 0.03 + (0.02 * spread), 1.0, attackSeconds: 0.004, filter: Filter.HighPass, cutoffHz: 9_000.0);
            return buffer;
        }),
        new("timbale", "Timbale", PadsSoundCategory.Percussion, 4, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.9);
            Modes(buffer, 380.0 + (160.0 * spread), [(1.0, 1.0, 0.25), (1.5, 0.5, 0.15), (2.2, 0.3, 0.1)], 1.0, 0.05);
            Metal(buffer, 600.0, 0.08, 0.2, 4_000.0);
            Noise(buffer, random, 0.01, 0.3, filter: Filter.HighPass, cutoffHz: 3_000.0);
            return buffer;
        }),
        new("agogo", "Agogo", PadsSoundCategory.Percussion, 6, (_, spread, _) =>
        {
            float[] buffer = Buffer(1.0);
            Modes(buffer, 700.0 + (400.0 * spread), [(1.0, 1.0, 0.25), (2.7, 0.45, 0.15), (4.9, 0.2, 0.1)], 1.0);
            return buffer;
        }),

        // ---- Effekte (40) ----
        new("riser", "Riser", PadsSoundCategory.Effect, 6, (random, spread, _) =>
        {
            double seconds = 1.5 + (0.5 * spread);
            float[] buffer = Buffer(seconds);
            Noise(buffer, random, 100.0, 1.0, filter: Filter.BandPass, cutoffHz: 300.0, resonance: 1.5, cutoffEndHz: 8_000.0 + (4_000.0 * random.NextDouble()), sweepSeconds: seconds / 2.5);
            Sine(buffer, 200.0, 1_200.0, seconds / 2.0, 100.0, 0.3);
            Shape(buffer, position => position * position);
            return buffer;
        }),
        new("downlifter", "Downlifter", PadsSoundCategory.Effect, 6, (random, spread, _) =>
        {
            double seconds = 1.2 + (0.6 * spread);
            float[] buffer = Buffer(seconds);
            Noise(buffer, random, 100.0, 1.0, filter: Filter.BandPass, cutoffHz: 8_000.0, resonance: 1.5, cutoffEndHz: 200.0, sweepSeconds: seconds / 3.0);
            Sine(buffer, 1_200.0, 80.0, seconds / 3.0, seconds / 2.0, 0.4);
            Shape(buffer, position => Math.Exp(-3.0 * position));
            return buffer;
        }),
        new("impact", "Impact", PadsSoundCategory.Effect, 6, (random, spread, _) =>
        {
            float[] buffer = Buffer(2.0);
            Sine(buffer, 140.0, 34.0 + (6.0 * spread), 0.08, 0.6 + (0.4 * spread), 1.0);
            Noise(buffer, random, 0.12, 0.7, filter: Filter.LowPass, cutoffHz: 2_000.0, cutoffEndHz: 300.0, sweepSeconds: 0.3);
            Saturate(buffer, 1.5);
            return Room(buffer, 1.2, 0.5, 1.2);
        }),
        new("zap", "Zap", PadsSoundCategory.Effect, 6, (random, spread, _) =>
        {
            float[] buffer = Buffer(0.5);
            Sine(buffer, 4_000.0 + (3_000.0 * spread), 60.0 + (40.0 * random.NextDouble()), 0.025 + (0.03 * spread), 0.12, 1.0, shape: 0.3);
            return buffer;
        }),
        new("reverse-cymbal", "Reverse Cymbal", PadsSoundCategory.Effect, 6, (random, spread, index) =>
        {
            float[] buffer = Crash(random, 0.2 + (0.6 * spread), index);
            buffer = Finish(buffer);
            Reverse(buffer);
            return buffer;
        }),
        new("noise-sweep", "Noise Sweep", PadsSoundCategory.Effect, 4, (random, spread, _) =>
        {
            float[] buffer = Buffer(1.5);
            Noise(buffer, random, 0.35 + (0.2 * spread), 1.0, filter: Filter.LowPass, cutoffHz: 12_000.0, cutoffEndHz: 300.0, sweepSeconds: 0.15);
            return buffer;
        }),
        new("glitch", "Glitch", PadsSoundCategory.Effect, 6, (random, _, index) =>
        {
            float[] buffer = Buffer(0.45);
            int position = 0;
            while (position < buffer.Length)
            {
                int length = (int)((0.02 + (0.04 * random.NextDouble())) * SampleRate);
                bool isTone = random.NextDouble() < 0.6;
                bool isOn = random.NextDouble() < 0.75;
                double frequency = 100.0 * Math.Pow(20.0, random.NextDouble());
                double phase = 0.0;
                for (int sample = position; sample < Math.Min(buffer.Length, position + length); sample++)
                {
                    phase += frequency / SampleRate;
                    phase -= Math.Floor(phase);
                    double value = isTone ? (phase < 0.5 ? 0.6 : -0.6) : ((random.NextDouble() * 2.0) - 1.0) * 0.5;
                    buffer[sample] = isOn ? (float)value : 0f;
                }

                position += length;
            }

            Crush(buffer, 5 + (index % 3), 3 + (index % 3));
            Svf(buffer, Filter.LowPass, 8_000.0);
            return buffer;
        }),
    ];

    private static readonly Lazy<Dictionary<string, (Family Family, int Index)>> s_byKey = new(() =>
    {
        Dictionary<string, (Family, int)> keys = new(StringComparer.Ordinal);
        foreach (Family family in s_families)
        {
            for (int index = 0; index < family.Count; index++)
            {
                keys[KeyOf(family, index)] = (family, index);
            }
        }

        return keys;
    });

    /// <summary>Ebene, die einen Werks-Klang spielt.</summary>
    public static PadLayerSettings Layer(string factoryKey, double levelDecibels = 0.0, double tuneSemitones = 0.0, double pan = 0.0)
        => new() { Source = PadLayerSource.Factory, FactoryKey = factoryKey, LevelDecibels = levelDecibels, TuneSemitones = tuneSemitones, Pan = pan };

    /// <summary>Schlüssel eines One-Shots aus Familie und Nummer (ab 1), etwa „kick-sub“, 3 → „kick-sub-03“.</summary>
    public static string Key(string family, int number) => FormattableString.Invariant($"{family}-{number:00}");

    /// <summary>Anzahl der One-Shots einer Familie (0, wenn es sie nicht gibt).</summary>
    public static int CountOf(string family) => s_families.FirstOrDefault(candidate => candidate.Key == family)?.Count ?? 0;

    /// <summary>Name eines Werks-Klangs (One-Shot oder Loop); null, wenn der Schlüssel unbekannt ist.</summary>
    public static string? NameOf(string factoryKey)
    {
        if (s_byKey.Value.TryGetValue(factoryKey ?? string.Empty, out (Family Family, int Index) entry))
        {
            return OneShotName(entry.Family, entry.Index);
        }

        return LoopIndex(factoryKey) is int loop ? Loops[loop].Name : null;
    }

    /// <summary>Rechnet einen Werks-Klang; null, wenn der Schlüssel unbekannt ist.</summary>
    public static PadSample? Render(string factoryKey)
    {
        if (s_byKey.Value.TryGetValue(factoryKey ?? string.Empty, out (Family Family, int Index) entry))
        {
            double spread = entry.Family.Count > 1 ? entry.Index / (double)(entry.Family.Count - 1) : 0.5;
            Random random = new(Seed(factoryKey!));
            float[] samples = Finish(entry.Family.Render(random, spread, entry.Index));
            return new PadSample(OneShotName(entry.Family, entry.Index), samples, null, SampleRate);
        }

        return LoopIndex(factoryKey) is int loop ? RenderLoop(loop) : null;
    }

    private static void AddFactoryOneShots(List<PadsOneShot> shots)
    {
        foreach (Family family in s_families)
        {
            for (int index = 0; index < family.Count; index++)
            {
                shots.Add(new PadsOneShot(OneShotName(family, index), family.Category, Layer(KeyOf(family, index))));
            }
        }
    }

    static partial void AddOneShots(List<PadsOneShot> shots) => AddFactoryOneShots(shots);

    private static string KeyOf(Family family, int index) => Key(family.Key, index + 1);

    private static string OneShotName(Family family, int index)
        => family.NameOf?.Invoke(index) ?? FormattableString.Invariant($"{family.Name} {index + 1:00}");

    // Hüllkurve über die ganze Länge (Lage 0 … 1).
    private static void Shape(float[] buffer, Func<double, double> gain)
    {
        for (int index = 0; index < buffer.Length; index++)
        {
            buffer[index] *= (float)gain(index / (double)buffer.Length);
        }
    }

    private static float[] ElectroSnare(Random random, double spread, int index)
    {
        _ = index;
        float[] buffer = Buffer(0.5);
        double tone = 180.0 + (60.0 * spread);
        Sine(buffer, tone * 1.6, tone, 0.01, 0.06, 0.6);
        Sine(buffer, tone * 1.95, tone * 1.5, 0.01, 0.04, 0.3);
        Noise(buffer, random, 0.10 + (0.08 * spread), 0.8, filter: Filter.BandPass, cutoffHz: 4_000.0 + (2_000.0 * random.NextDouble()), resonance: 0.8);
        Noise(buffer, random, 0.05, 0.3, filter: Filter.HighPass, cutoffHz: 1_500.0);
        return buffer;
    }

    private static float[] Crash(Random random, double spread, int index)
    {
        _ = index;
        float[] buffer = Buffer(3.0);
        Noise(buffer, random, 0.9 + (0.6 * spread), 0.7, attackSeconds: 0.002, filter: Filter.HighPass, cutoffHz: 4_000.0);
        Metal(buffer, 250.0 + (150.0 * random.NextDouble()), 0.8 + (0.5 * spread), 0.6, 3_500.0);
        Svf(buffer, Filter.LowPass, 14_000.0);
        return buffer;
    }
}
