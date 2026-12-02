namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Die übrigen Werkstabellen von AF Wave (Etappe W6): weitere Analog- und Additiv-Tabellen sowie die Familien Vokal, FM,
/// Digital und Textur – zusammen rund 120 Tabellen. Alles wird aus Formeln berechnet (Zufall mit fester Saat), jede Welle
/// ist exakt periodisch und bandbegrenzt.
/// </summary>
public static partial class WavetableFactoryTables
{
    private const double VoiceFundamentalHz = 130.0;

    // Formanten (Hz) der Vokale A, E, I, O, U: Männer- und Frauenstimme.
    private static readonly double[][] MaleVowels = [[730, 1090, 2440], [530, 1840, 2480], [270, 2290, 3010], [570, 840, 2410], [300, 870, 2240]];
    private static readonly double[][] FemaleVowels = [[850, 1220, 2810], [610, 2330, 2990], [310, 2790, 3310], [590, 920, 2710], [370, 950, 2670]];

    static partial void AddMoreTables(List<WavetableInfo> tables)
    {
        AddMoreAnalog(tables);
        AddMoreAdditive(tables);
        AddVocal(tables);
        AddFm(tables);
        AddDigital(tables);
        AddTexture(tables);
    }

    // ---- Analog ----

    private static void AddMoreAnalog(List<WavetableInfo> tables)
    {
        void Add(string id, string english, string german, Func<float[][]> generate) => tables.Add(new("analog." + id, new(english, german), WavetableFamilies.Analog, generate));

        Add("sine-tri", "Sine to Triangle", "Sinus zu Dreieck", () => WavetableSynthesis.Morph(Frames, [Sine(), Triangle()]));
        Add("tri-square", "Triangle to Square", "Dreieck zu Rechteck", () => WavetableSynthesis.Morph(Frames, [Triangle(), Square()]));
        Add("saw-square", "Saw to Square", "Säge zu Rechteck", () => WavetableSynthesis.Morph(Frames, [Saw(), Square()]));
        Add("pwm-narrow", "Narrow Pulse", "Schmaler Puls", () => WavetableSynthesis.Sequence(Frames, position => Pulse(0.15 - (0.14 * position))));
        Add("sync-tri", "Triangle Sync", "Dreieck-Sync", () => SyncTable(phase => 1.0 - (4.0 * Math.Abs(phase - 0.5)), 6.0));
        Add("sync-sine", "Sine Sync", "Sinus-Sync", () => SyncTable(phase => Math.Sin(2.0 * Math.PI * phase), 7.0));
        Add("saw-octave", "Saw and Octave", "Säge mit Oktave", () => WavetableSynthesis.Sequence(Frames, position =>
            WavetableSynthesis.FromHarmonics(WavetableSynthesis.HighestHarmonic, harmonic =>
                (2.0 / (Math.PI * harmonic) * (harmonic % 2 == 0 ? -1.0 : 1.0)) + (harmonic % 2 == 0 ? position * 2.0 / (Math.PI * harmonic) : 0.0))));
        Add("phased-saw", "Phased Saws", "Phasen-Sägen", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            // Zwei Sägen mit wachsendem Phasenversatz: Kammfilter-Lücken wandern durch das Spektrum.
            double offset = 0.5 * position;
            return WavetableSynthesis.FromFunction(phase => (Ramp(phase) + Ramp(phase + offset)) * 0.5);
        }));
        Add("resonant", "Resonant Square", "Resonantes Rechteck", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double cutoff = 2.0 + (Math.Pow(position, 2.0) * 100.0);
            return WavetableSynthesis.FromHarmonics(WavetableSynthesis.HighestHarmonic, harmonic =>
            {
                if (harmonic % 2 == 0)
                {
                    return 0.0;
                }

                double response = 1.0 / Math.Sqrt(1.0 + Math.Pow(harmonic / cutoff, 8.0));
                double peak = 1.0 + (2.5 * Math.Exp(-Math.Pow((harmonic - cutoff) / Math.Max(1.0, cutoff * 0.12), 2.0)));
                return 4.0 / (Math.PI * harmonic) * response * peak;
            });
        }));
        Add("square-filter", "Filtered Square", "Gefiltertes Rechteck", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double cutoff = 1.0 + (Math.Pow(position, 2.5) * 200.0);
            return WavetableSynthesis.FromHarmonics(WavetableSynthesis.HighestHarmonic, harmonic =>
                harmonic % 2 == 1 ? 4.0 / (Math.PI * harmonic) / Math.Sqrt(1.0 + Math.Pow(harmonic / cutoff, 4.0)) : 0.0);
        }));
        Add("half-sine", "Half Sine", "Halbsinus", () => WavetableSynthesis.Sequence(Frames, position =>
            WavetableSynthesis.FromFunction(phase =>
            {
                double sine = Math.Sin(2.0 * Math.PI * phase);
                return sine >= 0.0 ? sine : sine * (1.0 - position);
            })));
        Add("ramp-fold", "Folded Ramp", "Gefaltete Rampe", () => WavetableSynthesis.Sequence(Frames, position =>
            WavetableSynthesis.FromFunction(phase => Math.Sin(Ramp(phase) * Math.PI / 2.0 * (1.0 + (6.0 * position))))));
        Add("trapezoid", "Trapezoid", "Trapez", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            // Rechteck mit flacher werdenden Flanken bis zum Dreieck.
            double edge = 0.005 + (0.245 * position);
            return WavetableSynthesis.FromFunction(phase =>
            {
                double value = phase < 0.5 ? 1.0 : -1.0;
                double distance = Math.Min(Math.Abs(phase - 0.5), Math.Min(phase, 1.0 - phase));
                return distance < edge ? value * distance / edge : value;
            });
        }));
        Add("pulse-pair", "Pulse Pair", "Pulspaar", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double gap = 0.1 + (0.4 * position);
            return WavetableSynthesis.FromFunction(phase => (phase < 0.08 ? 1.0 : 0.0) + (phase >= gap && phase < gap + 0.08 ? 1.0 : 0.0) - 0.16);
        }));
    }

    // ---- Additiv ----

    private static void AddMoreAdditive(List<WavetableInfo> tables)
    {
        void Add(string id, string english, string german, Func<float[][]> generate) => tables.Add(new("additive." + id, new(english, german), WavetableFamilies.Additive, generate));

        Add("flutes", "Flute Stops", "Flötenregister", () => WavetableSynthesis.Morph(Frames,
        [
            WavetableSynthesis.FromHarmonics(4, harmonic => harmonic == 1 ? 1.0 : 0.0),
            WavetableSynthesis.FromHarmonics(4, harmonic => harmonic is 1 or 2 ? 1.0 / harmonic : 0.0),
            WavetableSynthesis.FromHarmonics(8, harmonic => harmonic is 1 or 2 or 4 ? 1.0 / harmonic : 0.0),
            WavetableSynthesis.FromHarmonics(8, harmonic => harmonic is 1 or 2 or 3 or 4 or 8 ? 1.0 / Math.Sqrt(harmonic) : 0.0),
        ]));
        Add("prime", "Prime Harmonics", "Primzahl-Obertöne", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int limit = 2 + (int)Math.Round(position * 60.0);
            return WavetableSynthesis.FromHarmonics(limit, harmonic => harmonic == 1 || IsPrime(harmonic) ? 1.0 / Math.Sqrt(harmonic) : 0.0);
        }));
        Add("fibonacci", "Fibonacci", "Fibonacci", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int[] numbers = [1, 2, 3, 5, 8, 13, 21, 34, 55, 89];
            int used = 1 + (int)Math.Round(position * (numbers.Length - 1));
            return WavetableSynthesis.FromHarmonics(89, harmonic => Array.IndexOf(numbers, harmonic) is >= 0 and var index && index < used ? 1.0 / (1.0 + (index * 0.4)) : 0.0);
        }));
        Add("tilt", "Spectral Tilt", "Spektrale Neigung", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double exponent = 2.0 - (1.6 * position);
            return WavetableSynthesis.FromHarmonics(256, harmonic => 1.0 / Math.Pow(harmonic, exponent));
        }));
        Add("comb", "Comb Spectrum", "Kammspektrum", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double spacing = 2.0 + (10.0 * position);
            return WavetableSynthesis.FromHarmonics(128, harmonic => (0.5 + (0.5 * Math.Cos(2.0 * Math.PI * harmonic / spacing))) / harmonic);
        }));
        Add("pairs", "Harmonic Pairs", "Obertonpaare", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int pair = 2 + (int)Math.Round(position * 14.0);
            return WavetableSynthesis.FromHarmonics(64, harmonic => harmonic == 1 ? 1.0 : (harmonic % pair is 0 or 1 ? 0.6 / Math.Sqrt(harmonic) : 0.0));
        }));
        Add("cluster", "Harmonic Cluster", "Obertonhaufen", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double center = 2.0 + (40.0 * position);
            return WavetableSynthesis.FromHarmonics(96, harmonic => (harmonic == 1 ? 0.6 : 0.0) + Math.Exp(-Math.Pow((harmonic - center) / 3.0, 2.0)));
        }));
        Add("square-stack", "Odd Stack", "Ungerade Reihe", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int count = 1 + (2 * (int)Math.Round(position * 31.0));
            return WavetableSynthesis.FromHarmonics(count, harmonic => harmonic % 2 == 1 ? 1.0 / harmonic : 0.0);
        }));
        Add("sine-stack", "Equal Stack", "Gleiche Obertöne", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int count = 1 + (int)Math.Round(position * 15.0);
            return WavetableSynthesis.FromHarmonics(count, _ => 1.0);
        }));
        Add("hollow", "Hollow", "Hohl", () => WavetableSynthesis.Sequence(Frames, position =>
            WavetableSynthesis.FromHarmonics(64, harmonic => (harmonic <= 4 ? 1.0 - (position * (5 - harmonic) / 4.0) : 1.0) / harmonic)));
        Add("glass", "Glass", "Glas", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double center = 9.0 + (14.0 * position);
            return WavetableSynthesis.FromHarmonics(64, harmonic => (harmonic == 1 ? 0.8 : 0.0) + (0.7 * Math.Exp(-Math.Pow((harmonic - center) / 2.5, 2.0))));
        }));
        Add("reed", "Reed", "Rohrblatt", () => WavetableSynthesis.Sequence(Frames, position =>
            WavetableSynthesis.FromHarmonics(96, harmonic =>
            {
                double odd = harmonic % 2 == 1 ? 1.0 : 0.25 + (0.5 * position);
                double formant = 1.0 + (1.5 * Math.Exp(-Math.Pow((harmonic - 7.0) / 2.5, 2.0)));
                return odd * formant / harmonic;
            })));
        Add("brass", "Brass", "Blech", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            // Je lauter, desto mehr Obertöne (wie ein Blechbläser).
            double brightness = 2.0 + (40.0 * Math.Pow(position, 1.5));
            return WavetableSynthesis.FromHarmonics(128, harmonic => Math.Exp(-harmonic / brightness) * (harmonic == 1 ? 0.7 : 1.0) / Math.Sqrt(harmonic));
        }));
        Add("strings", "Strings", "Streicher", () => WavetableSynthesis.Sequence(Frames, position =>
            WavetableSynthesis.FromHarmonics(256, harmonic =>
            {
                double body = 1.0 + (0.8 * Math.Exp(-Math.Pow((harmonic * VoiceFundamentalHz - 500.0) / 300.0, 2.0))) + (0.6 * Math.Exp(-Math.Pow((harmonic * VoiceFundamentalHz - 2_800.0) / 900.0, 2.0)));
                return body / Math.Pow(harmonic, 1.1 - (0.25 * position));
            }, harmonic => harmonic * 0.7)));
        Add("octaves", "Octave Stack", "Oktavreihe", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int count = 1 + (int)Math.Round(position * 6.0);
            return WavetableSynthesis.FromHarmonics(64, harmonic => IsPowerOfTwo(harmonic) && Math.Log2(harmonic) < count ? 1.0 / Math.Sqrt(harmonic) : 0.0);
        }));
    }

    // ---- Vokal ----

    private static void AddVocal(List<WavetableInfo> tables)
    {
        void Add(string id, string english, string german, Func<float[][]> generate) => tables.Add(new("vocal." + id, new(english, german), WavetableFamilies.Vocal, generate));
        static float[][] Vowels(double[][] set, int[] order, double tilt = 1.0) => WavetableSynthesis.Sequence(Frames, position =>
        {
            double scaled = position * (order.Length - 1);
            int first = Math.Min((int)scaled, order.Length - 2);
            double blend = scaled - first;
            double[] formants = [.. Enumerable.Range(0, 3).Select(index => set[order[first]][index] + ((set[order[first + 1]][index] - set[order[first]][index]) * blend))];
            return VoiceFrame(formants, tilt);
        });

        Add("aeiou-male", "A-E-I-O-U Male", "A-E-I-O-U Mann", () => Vowels(MaleVowels, [0, 1, 2, 3, 4]));
        Add("aeiou-female", "A-E-I-O-U Female", "A-E-I-O-U Frau", () => Vowels(FemaleVowels, [0, 1, 2, 3, 4]));
        Add("a-o", "Ah to Oh", "A zu O", () => Vowels(MaleVowels, [0, 3]));
        Add("e-i", "Eh to Ee", "E zu I", () => Vowels(FemaleVowels, [1, 2]));
        Add("o-u", "Oh to Oo", "O zu U", () => Vowels(MaleVowels, [3, 4]));
        Add("i-u", "Ee to Oo", "I zu U", () => Vowels(FemaleVowels, [2, 4]));
        Add("yeah", "Yeah", "Yeah", () => Vowels(MaleVowels, [2, 1, 0]));
        Add("wow", "Wow", "Wau", () => Vowels(MaleVowels, [4, 0, 3, 4]));
        Add("aah-pad", "Aah Pad", "Aah-Fläche", () => Vowels(FemaleVowels, [0, 0], tilt: 1.3));
        Add("ooh-pad", "Ooh Pad", "Uuh-Fläche", () => Vowels(FemaleVowels, [4, 3], tilt: 1.5));
        Add("choir", "Choir", "Chor", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            // Mischung aus Männer- und Frauen-A, mit der Position heller.
            double[] formants = [.. Enumerable.Range(0, 3).Select(index => MaleVowels[0][index] + ((FemaleVowels[0][index] - MaleVowels[0][index]) * position))];
            return VoiceFrame(formants, 1.4 - (0.4 * position));
        }));
        Add("whisper", "Whisper", "Flüstern", () =>
        {
            uint seed = 0x51_5Eu;
            return WavetableSynthesis.Sequence(Frames, position =>
            {
                double[] formants = [.. Enumerable.Range(0, 3).Select(index => FemaleVowels[0][index] + ((FemaleVowels[2][index] - FemaleVowels[0][index]) * position))];
                double[] phases = [.. Enumerable.Range(0, 1024).Select(_ => NextRandom(ref seed) * 2.0 * Math.PI)];
                return WavetableSynthesis.FromHarmonics(400, harmonic => FormantGain(harmonic * VoiceFundamentalHz, formants, 1.6) * 0.3 / Math.Pow(harmonic, 0.3), harmonic => phases[harmonic]);
            });
        });
        Add("robot", "Robot", "Roboter", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            // Vokalfahrt mit grob gestuften Obertönen.
            double[] formants = [.. Enumerable.Range(0, 3).Select(index => MaleVowels[0][index] + ((MaleVowels[2][index] - MaleVowels[0][index]) * position))];
            return WavetableSynthesis.FromHarmonics(160, harmonic => Math.Round(FormantGain(harmonic * VoiceFundamentalHz, formants, 1.0) * 4.0) / 4.0 / Math.Sqrt(harmonic));
        }));
        Add("throat", "Throat", "Kehle", () => Vowels([[300, 700, 2200], [500, 900, 2300], [700, 1100, 2400]], [0, 1, 2, 1], tilt: 0.8));
        Add("child", "Child", "Kind", () => Vowels([[1000, 1500, 3200], [700, 2600, 3500], [400, 3000, 3800], [700, 1100, 3200], [450, 1100, 3100]], [0, 1, 2, 3, 4]));
        Add("formant-sweep", "Formant Sweep", "Formant-Fahrt", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double center = 250.0 * Math.Pow(14.0, position);
            return WavetableSynthesis.FromHarmonics(300, harmonic => (0.15 + Math.Exp(-Math.Pow((harmonic * VoiceFundamentalHz - center) / (center * 0.18), 2.0))) / Math.Sqrt(harmonic));
        }));
        Add("hum", "Hum to Ah", "Summen zu A", () => Vowels([[250, 1200, 2400], [400, 1000, 2400], [730, 1090, 2440]], [0, 1, 2], tilt: 1.6));
        Add("nasal", "Nasal", "Nasal", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double[] formants = [250.0, 1000.0 + (1200.0 * position), 2500.0];
            return WavetableSynthesis.FromHarmonics(240, harmonic =>
            {
                double frequency = harmonic * VoiceFundamentalHz;
                double antiFormant = 1.0 - (0.85 * Math.Exp(-Math.Pow((frequency - 700.0) / 150.0, 2.0)));
                return FormantGain(frequency, formants, 1.0) * antiFormant / Math.Sqrt(harmonic);
            });
        }));
    }

    // ---- FM ----

    private static void AddFm(List<WavetableInfo> tables)
    {
        void Add(string id, string english, string german, Func<float[][]> generate) => tables.Add(new("fm." + id, new(english, german), WavetableFamilies.Fm, generate));
        static float[][] TwoOperator(int carrier, int modulator, double maximumIndex) => WavetableSynthesis.Sequence(Frames, position =>
        {
            double index = maximumIndex * position;
            return WavetableSynthesis.FromFunction(phase => Math.Sin((2.0 * Math.PI * carrier * phase) + (index * Math.Sin(2.0 * Math.PI * modulator * phase))));
        });

        (int Carrier, int Modulator, double Index)[] pairs =
        [
            (1, 1, 6.0), (1, 2, 5.0), (1, 3, 5.0), (1, 4, 4.0), (1, 5, 4.0), (1, 7, 3.0),
            (1, 6, 3.5), (2, 1, 5.0), (3, 1, 4.0), (4, 1, 4.0), (5, 1, 3.0), (2, 3, 4.0), (3, 2, 4.0), (2, 5, 3.5), (3, 4, 3.5),
        ];
        foreach ((int carrier, int modulator, double index) in pairs)
        {
            int c = carrier;
            int m = modulator;
            double i = index;
            Add($"{c}-{m}", $"FM {c}:{m}", $"FM {c}:{m}", () => TwoOperator(c, m, i));
        }

        Add("bell", "FM Bell 2:7", "FM-Glocke 2:7", () => TwoOperator(2, 7, 3.0));
        Add("metal", "FM Metal 5:7", "FM-Metall 5:7", () => TwoOperator(5, 7, 4.0));
        Add("feedback", "Feedback FM", "Rückkopplungs-FM", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            // Operator mit Rückkopplung: y = sin(θ + β·y), mit wachsendem β zur Säge.
            double beta = 1.4 * position;
            return WavetableSynthesis.FromFunction(phase =>
            {
                double theta = 2.0 * Math.PI * phase;
                double value = Math.Sin(theta);
                for (int iteration = 0; iteration < 24; iteration++)
                {
                    value = Math.Sin(theta + (beta * value));
                }

                return value;
            });
        }));
        Add("cascade", "Cascade FM", "Kaskaden-FM", () => WavetableSynthesis.Sequence(Frames, position =>
            WavetableSynthesis.FromFunction(phase => Math.Sin((2.0 * Math.PI * phase) + (3.0 * position * Math.Sin((4.0 * Math.PI * phase) + (2.0 * position * Math.Sin(6.0 * Math.PI * phase))))))));
        Add("parallel", "Two Modulators", "Zwei Modulatoren", () => WavetableSynthesis.Sequence(Frames, position =>
            WavetableSynthesis.FromFunction(phase => Math.Sin((2.0 * Math.PI * phase) + (2.5 * position * Math.Sin(2.0 * Math.PI * phase)) + (1.5 * position * Math.Sin(10.0 * Math.PI * phase))))));
        Add("ratio-sweep", "Ratio Steps", "Verhältnis-Stufen", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int ratio = 1 + (int)Math.Floor(position * 7.999);
            return WavetableSynthesis.FromFunction(phase => Math.Sin((2.0 * Math.PI * phase) + (2.0 * Math.Sin(2.0 * Math.PI * ratio * phase))));
        }));
        Add("tine", "FM Tine", "FM-Zunge", () => WavetableSynthesis.Sequence(Frames, position =>
            WavetableSynthesis.FromFunction(phase => Math.Sin((2.0 * Math.PI * phase) + (1.2 * position * Math.Sin(2.0 * Math.PI * phase)) + (0.6 * position * Math.Sin(28.0 * Math.PI * phase))))));
    }

    // ---- Digital ----

    private static void AddDigital(List<WavetableInfo> tables)
    {
        void Add(string id, string english, string german, Func<float[][]> generate) => tables.Add(new("digital." + id, new(english, german), WavetableFamilies.Digital, generate));

        // PPG-artige Tabellen: Stützwellen aus Zufallsspektren (feste Saat), hart oder weich durchlaufen.
        for (int number = 1; number <= 8; number++)
        {
            int table = number;
            Add($"ppg-{table}", $"PPG Style {table}", $"PPG-Art {table}", () =>
            {
                uint seed = (uint)(0x9E37 * table) + 17u;
                int keyCount = 4 + (table % 4);
                double tilt = 0.6 + (0.15 * (table % 5));
                int width = 16 + (8 * (table % 4));
                float[][] keys = [.. Enumerable.Range(0, keyCount).Select(_ =>
                {
                    double[] amplitudes = [.. Enumerable.Range(0, width + 1).Select(harmonic => harmonic == 0 ? 0.0 : NextRandom(ref seed) / Math.Pow(harmonic, tilt))];
                    amplitudes[1] = Math.Max(amplitudes[1], 0.5);
                    return WavetableSynthesis.FromHarmonics(width, harmonic => amplitudes[harmonic]);
                })];
                return WavetableSynthesis.Morph(Frames, keys);
            });
        }

        Add("bits-saw", "Bit Saw", "Bit-Säge", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double levels = Math.Pow(2.0, 8.0 - (6.0 * position));
            return WavetableSynthesis.FromFunction(phase => Math.Round(Ramp(phase) * levels) / levels);
        }));
        Add("chip-pulse", "Chip Pulse", "Chip-Puls", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double[] duties = [0.125, 0.25, 0.5, 0.75];
            return Pulse(duties[Math.Min(3, (int)(position * 4.0))]);
        }));
        Add("chip-triangle", "Chip Triangle", "Chip-Dreieck", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double steps = 16.0 - (12.0 * position);
            return WavetableSynthesis.FromFunction(phase => Math.Round((1.0 - (4.0 * Math.Abs(phase - 0.5))) * steps / 2.0) / (steps / 2.0));
        }));
        Add("bitcrush", "Bitcrushed Sine", "Bitreduzierter Sinus", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double levels = Math.Pow(2.0, 10.0 - (9.0 * position));
            return WavetableSynthesis.FromFunction(phase => Math.Round(Math.Sin(2.0 * Math.PI * phase) * levels) / levels);
        }));
        Add("downsample", "Sample Rate", "Abtastrate", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double steps = Math.Round(128.0 * Math.Pow(0.03, position));
            return WavetableSynthesis.FromFunction(phase => Math.Sin(2.0 * Math.PI * Math.Floor(phase * steps) / steps));
        }));
        Add("walsh", "Walsh", "Walsh", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int sequency = 1 + (int)Math.Floor(position * 15.999);
            return WavetableSynthesis.FromFunction(phase => Walsh(sequency, phase));
        }));
        Add("random-steps", "Random Steps", "Zufallsstufen", () =>
        {
            uint seed = 0xC0FFEEu;
            double[][] patterns = [.. Enumerable.Range(0, 9).Select(_ => Enumerable.Range(0, 16).Select(_ => (NextRandom(ref seed) * 2.0) - 1.0).ToArray())];
            float[][] keys = [.. patterns.Select(pattern => WavetableSynthesis.FromFunction(phase => pattern[(int)(phase * 16.0) % 16]))];
            return WavetableSynthesis.Morph(Frames, keys);
        });
        Add("glitch", "Glitch", "Glitch", () =>
        {
            uint seed = 0xBADC0DEu;
            return WavetableSynthesis.Sequence(Frames, position =>
            {
                double[] chunk = [.. Enumerable.Range(0, 8).Select(_ => NextRandom(ref seed))];
                return WavetableSynthesis.FromFunction(phase =>
                {
                    int segment = (int)(phase * 8.0) % 8;
                    return chunk[segment] < position ? Math.Round(Math.Sin(2.0 * Math.PI * phase * (segment + 1)) * 4.0) / 4.0 : Math.Sin(2.0 * Math.PI * phase);
                });
            });
        });
        Add("vosim", "VOSIM", "VOSIM", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            // Pulsfolge aus sin²-Pulsen mit abnehmender Höhe (Formantsynthese der 70er).
            int pulses = 2 + (int)Math.Round(position * 6.0);
            return WavetableSynthesis.FromFunction(phase =>
            {
                double width = 0.8 / pulses;
                int pulse = (int)(phase / width);
                if (pulse >= pulses)
                {
                    return -0.2;
                }

                double inner = (phase - (pulse * width)) / width;
                return (Math.Pow(Math.Sin(Math.PI * inner), 2.0) * Math.Pow(0.8, pulse)) - 0.2;
            });
        }));
        Add("sync-bits", "Bit Sync", "Bit-Sync", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double ratio = 1.0 + (5.0 * position);
            return WavetableSynthesis.FromFunction(phase => Math.Round(Ramp(phase * ratio) * 8.0) / 8.0);
        }));
        Add("formant-chip", "Chip Formant", "Chip-Formant", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int ratio = 2 + (int)Math.Round(position * 10.0);
            return WavetableSynthesis.FromFunction(phase => Math.Round(Math.Sin(2.0 * Math.PI * ratio * phase) * (1.0 - phase) * 6.0) / 6.0);
        }));
        Add("binary", "Binary Harmonics", "Binäre Obertöne", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            // Die Wellennummer als Bitmuster: Bit n schaltet den Oberton 2n+1 ein.
            int pattern = 1 + (int)Math.Round(position * 254.0);
            return WavetableSynthesis.FromHarmonics(17, harmonic => harmonic % 2 == 1 && ((pattern >> (harmonic / 2)) & 1) == 1 ? 1.0 / Math.Sqrt(harmonic) : 0.0);
        }));
        Add("stepped-sine", "Stepped Sine", "Stufensinus", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            double steps = Math.Round(4.0 + (28.0 * (1.0 - position)));
            return WavetableSynthesis.FromFunction(phase => Math.Sin(2.0 * Math.PI * Math.Round(phase * steps) / steps));
        }));
        Add("ring-bits", "Ring Bits", "Ring-Bits", () => WavetableSynthesis.Sequence(Frames, position =>
        {
            int ratio = 2 + (int)Math.Round(position * 13.0);
            return WavetableSynthesis.FromFunction(phase => Math.Sign(Math.Sin(2.0 * Math.PI * phase)) * Math.Sign(Math.Sin(2.0 * Math.PI * ratio * phase)) * 0.8);
        }));
    }

    // ---- Textur ----

    private static void AddTexture(List<WavetableInfo> tables)
    {
        void Add(string id, string english, string german, uint seed, Func<double, int, double> spectrum, int harmonics = 1_000)
            => tables.Add(new("texture." + id, new(english, german), WavetableFamilies.Texture, () => NoiseTable(seed, spectrum, harmonics)));

        Add("white", "White Noise", "Weißes Rauschen", 11, (_, _) => 1.0);
        Add("pink", "Pink Noise", "Rosa Rauschen", 12, (_, harmonic) => 1.0 / Math.Sqrt(harmonic));
        Add("brown", "Brown Noise", "Braunes Rauschen", 13, (_, harmonic) => 1.0 / harmonic);
        Add("band", "Band Sweep", "Bandfahrt", 14, (position, harmonic) => Gauss(harmonic, 4.0 * Math.Pow(100.0, position), 0.4));
        Add("high", "High Air", "Helle Luft", 15, (position, harmonic) => harmonic < 40.0 + (200.0 * position) ? 0.02 : 1.0 / Math.Pow(harmonic / 100.0, 0.5));
        Add("air", "Air", "Luft", 16, (position, harmonic) => Gauss(harmonic, 200.0 + (300.0 * position), 0.8) + (0.1 * Gauss(harmonic, 30.0, 0.5)));
        Add("metal", "Metal Dust", "Metallstaub", 17, (position, harmonic) => (harmonic * 2_654_435_761u % 97) < 6 + (20.0 * position) ? 1.0 / Math.Pow(harmonic, 0.4) : 0.0);
        Add("wind", "Wind", "Wind", 18, (position, harmonic) => Gauss(harmonic, 15.0 + (25.0 * Math.Sin(position * Math.PI)), 0.6));
        Add("breath", "Breath", "Atem", 19, (position, harmonic) =>
            FormantGain(harmonic * VoiceFundamentalHz, [FemaleVowels[0][0] + (position * 400.0), FemaleVowels[0][1], FemaleVowels[0][2]], 2.5) / Math.Pow(harmonic, 0.2), 400);
        Add("rumble", "Rumble", "Grollen", 20, (position, harmonic) => Gauss(harmonic, 2.0 + (6.0 * position), 0.6), 200);
        Add("shimmer", "Shimmer", "Schimmern", 21, (position, harmonic) => harmonic > 60 ? Gauss(harmonic, 120.0 + (180.0 * position), 0.5) : 0.0);
        Add("hollow", "Hollow Noise", "Hohles Rauschen", 22, (position, harmonic) => (0.5 + (0.5 * Math.Cos(2.0 * Math.PI * harmonic / (3.0 + (9.0 * position))))) / Math.Sqrt(harmonic));
        Add("mist", "Spectral Mist", "Spektralnebel", 23, (position, harmonic) => (harmonic <= 32 ? 1.0 : (1.0 - position) * 0.3) / Math.Sqrt(harmonic));
        Add("glass", "Glass Noise", "Glasrauschen", 24, (position, harmonic) => Gauss(harmonic, 40.0 + (80.0 * position), 0.15) + Gauss(harmonic, 90.0 + (100.0 * position), 0.1));
        Add("grain", "Grain", "Körnung", 25, (position, harmonic) => (harmonic % (2 + (int)(position * 10.0)) == 0 ? 1.0 : 0.15) / Math.Sqrt(harmonic));
        Add("dust", "Dust", "Staub", 26, (position, harmonic) => 0.3 + (0.7 * Math.Abs(Math.Sin(harmonic * (0.3 + position)))) / Math.Pow(harmonic, 0.7));
        Add("static", "Static", "Knistern", 27, (position, harmonic) => harmonic > 100 ? 1.0 - (0.5 * position) : 0.1);
        Add("tide", "Tide", "Gezeiten", 28, (position, harmonic) => Gauss(harmonic, 6.0 * Math.Pow(30.0, Math.Sin(position * Math.PI)), 0.5) + (0.2 / harmonic));
    }

    // ---- Hilfen ----

    private static float[][] SyncTable(Func<double, double> slave, double maximumRatio) => WavetableSynthesis.Sequence(Frames, position =>
    {
        double ratio = 1.0 + ((maximumRatio - 1.0) * position);
        return WavetableSynthesis.FromFunction(phase =>
        {
            double slavePhase = phase * ratio;
            return slave(slavePhase - Math.Floor(slavePhase));
        });
    });

    private static double Ramp(double phase) => (2.0 * (phase - Math.Floor(phase))) - 1.0;

    private static bool IsPrime(int value)
    {
        if (value < 2)
        {
            return false;
        }

        for (int divisor = 2; divisor * divisor <= value; divisor++)
        {
            if (value % divisor == 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;

    private static double Walsh(int sequency, double phase)
    {
        // Walsh-Funktion als Produkt von Rechteck-Funktionen (Rademacher) nach den Bits der Folge.
        int index = (int)(phase * 1_024.0) & 1_023;
        double value = 1.0;
        for (int bit = 0; bit < 5; bit++)
        {
            if (((sequency >> bit) & 1) == 1 && ((index >> (9 - bit)) & 1) == 1)
            {
                value = -value;
            }
        }

        return value;
    }

    // Verstärkung der drei Formanten (Glocken in Hz) an einer Frequenz.
    private static double FormantGain(double frequency, IReadOnlyList<double> formants, double bandwidthScale)
    {
        double gain = 0.02;
        for (int index = 0; index < formants.Count; index++)
        {
            double bandwidth = (60.0 + (40.0 * index) + (formants[index] * 0.06)) * bandwidthScale;
            gain += Math.Exp(-Math.Pow((frequency - formants[index]) / bandwidth, 2.0)) / (1.0 + (index * 0.5));
        }

        return gain;
    }

    private static float[] VoiceFrame(IReadOnlyList<double> formants, double tilt)
        => WavetableSynthesis.FromHarmonics(320, harmonic => FormantGain(harmonic * VoiceFundamentalHz, formants, 1.0) / Math.Pow(harmonic, 0.5 * tilt));

    private static double Gauss(double harmonic, double center, double widthInOctaves)
    {
        double octaves = Math.Log2(Math.Max(1.0, harmonic) / Math.Max(1.0, center));
        return Math.Exp(-octaves * octaves / (2.0 * widthInOctaves * widthInOctaves));
    }

    // Rauschtabelle: Spektrum je Position, zufällige (je Welle neue) Phasen mit fester Saat.
    private static float[][] NoiseTable(uint seed, Func<double, int, double> spectrum, int harmonics)
    {
        uint state = seed * 2_654_435_761u;
        return WavetableSynthesis.Sequence(Frames, position =>
        {
            double[] phases = new double[harmonics + 1];
            for (int harmonic = 1; harmonic <= harmonics; harmonic++)
            {
                phases[harmonic] = NextRandom(ref state) * 2.0 * Math.PI;
            }

            return WavetableSynthesis.FromHarmonics(harmonics, harmonic => spectrum(position, harmonic), harmonic => phases[harmonic]);
        });
    }

    private static double NextRandom(ref uint state)
    {
        uint value = state == 0 ? 0x9E37_79B9u : state;
        value ^= value << 13;
        value ^= value >> 17;
        value ^= value << 5;
        state = value;
        return (value >> 8) / 16_777_216.0;
    }
}
