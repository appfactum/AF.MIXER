using System.Collections.Concurrent;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Nebula;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>Gruppen der Werksspektren.</summary>
public enum PrismaSpectrumFamily
{
    /// <summary>Stimmen.</summary>
    Voice,

    /// <summary>Streicher und Saiten.</summary>
    Strings,

    /// <summary>Bläser.</summary>
    Winds,

    /// <summary>Glocken, Glas und Klangstäbe.</summary>
    Struck,

    /// <summary>Formen, die es in der Natur nicht gibt.</summary>
    Shape,

    /// <summary>Wind und Wasser.</summary>
    Nature,
}

/// <summary>Ein Werksspektrum: Name, Gruppe und ob es von selbst ausklingt.</summary>
public sealed class PrismaFactorySpectrum
{
    private readonly Func<PrismaSpectrum> _create;

    internal PrismaFactorySpectrum(string identifier, LocalizedName name, PrismaSpectrumFamily family, bool isDecaying, Func<PrismaSpectrum> create)
    {
        Identifier = identifier;
        Name = name;
        Family = family;
        IsDecaying = isDecaying;
        _create = create;
    }

    /// <summary>Kennung.</summary>
    public string Identifier { get; }

    /// <summary>Name.</summary>
    public LocalizedName Name { get; }

    /// <summary>Gruppe.</summary>
    public PrismaSpectrumFamily Family { get; }

    /// <summary>Angeschlagen oder gezupft: klingt von selbst aus und läuft deshalb nur einmal.</summary>
    public bool IsDecaying { get; }

    internal PrismaSpectrum Create() => _create();
}

/// <summary>
/// Die Werksspektren von AF Prisma. Gehaltene Klänge entstehen durch Zerlegen der berechneten Aufnahmen von AF Nebula;
/// echte Instrumente spielt dabei AF GMSynth. Glas, Metall und freie Formen werden Teilton für Teilton aufgestellt. Kein Download, klare Rechte.
/// </summary>
public static class PrismaFactorySpectra
{
    /// <summary>Spektrum neuer Klänge.</summary>
    public const string DefaultIdentifier = "voice.woman";

    private const double FramesPerSecond = 100.0;
    private const int StrikeRate = 48_000;
    private static readonly ConcurrentDictionary<string, WeakReference<PrismaSpectrum>> s_cache = new(StringComparer.Ordinal);
    private static readonly double[] s_bell = [0.5, 1.0, 1.183, 1.506, 2.0, 2.514, 2.662, 3.011, 4.166, 5.433, 6.796, 8.215, 9.76, 11.4, 13.1, 14.9, 16.8, 18.7, 20.7, 22.8, 24.9, 27.1, 29.4, 31.8];
    private static readonly double[] s_plate = [1.0, 1.594, 2.136, 2.296, 2.653, 2.918, 3.156, 3.501, 3.6, 3.652, 4.06, 4.154, 4.6, 4.83, 5.13, 5.41, 5.54, 5.98, 6.21, 6.53, 6.85, 7.07, 7.34, 7.71, 8.02, 8.45, 8.86, 9.31, 9.74, 10.3, 10.9, 11.5];

    /// <summary>Alle Werksspektren.</summary>
    public static IReadOnlyList<PrismaFactorySpectrum> All { get; } =
    [
        analyzed("voice.choir", "Choir", "Chor", PrismaSpectrumFamily.Voice),
        analyzed("voice.woman", "Woman Singing", "Frauenstimme", PrismaSpectrumFamily.Voice),
        analyzed("voice.man", "Man Singing", "Männerstimme", PrismaSpectrumFamily.Voice),
        analyzed("voice.throat", "Throat Singing", "Kehlgesang", PrismaSpectrumFamily.Voice),
        analyzed("voice.whisper", "Whisper", "Flüstern", PrismaSpectrumFamily.Voice),
        analyzed("strings.cello", "Cello", "Cello", PrismaSpectrumFamily.Strings),
        analyzed("strings.violin", "Violin", "Geige", PrismaSpectrumFamily.Strings),
        analyzed("strings.ensemble", "String Ensemble", "Streicher", PrismaSpectrumFamily.Strings),
        struck("strings.guitar", "Nylon Guitar", "Konzertgitarre", PrismaSpectrumFamily.Strings, () => sampled(0, 24, 52, 6.0) ?? plucked(164.81, 0.13, 0.52, 5.0, 0.00006, 0.35, 0.5, 31)),
        struck("strings.harp", "Harp", "Harfe", PrismaSpectrumFamily.Strings, () => sampled(0, 46, 60, 4.0) ?? plucked(261.63, 0.42, 0.34, 6.0, 0.00003, 0.3, 0.25, 32)),
        struck("strings.piano", "Grand Piano", "Flügel", PrismaSpectrumFamily.Strings, () => sampled(0, 0, 57, 9.0) ?? plucked(220.0, 0.12, 0.28, 9.0, 0.0003, 0.28, 0.6, 33)),
        analyzed("winds.flute", "Flute", "Flöte", PrismaSpectrumFamily.Winds),
        analyzed("winds.bamboo", "Bamboo Flute", "Bambusflöte", PrismaSpectrumFamily.Winds),
        analyzed("winds.clarinet", "Clarinet", "Klarinette", PrismaSpectrumFamily.Winds),
        analyzed("winds.horn", "Horn", "Horn", PrismaSpectrumFamily.Winds),
        new("winds.organ", new LocalizedName("Pipe Organ", "Kirchenorgel"), PrismaSpectrumFamily.Winds, isDecaying: false, () => BankRecorder.HasBank ? PrismaAnalyzer.Analyze(NebulaRecording.LoadFactory("winds.organ")) : organ()),
        struck("struck.bell", "Church Bell", "Kirchenglocke", PrismaSpectrumFamily.Struck, () => sampled(8, 14, 57, 8.0) ?? ringing(220.0, s_bell, 0.88, 12.0, 0.18, 0.05, 0.5, 41)),
        struck("struck.bowl", "Singing Bowl", "Klangschale", PrismaSpectrumFamily.Struck, () => ringing(220.0, [1.0, 2.83, 5.42, 8.77, 12.85, 17.6], 0.62, 16.0, 0.1, 0.1, 0.12, 42)),
        struck("struck.plate", "Steel Plate", "Stahlplatte", PrismaSpectrumFamily.Struck, () => ringing(220.0, s_plate, 0.95, 9.0, 0.25, 0.05, 0.7, 43)),
        struck("struck.glass", "Wine Glass", "Weinglas", PrismaSpectrumFamily.Struck, () => ringing(440.0, [1.0, 2.32, 4.25, 6.63, 9.38, 12.6, 16.1], 0.7, 7.0, 0.4, 0.25, 0.3, 44)),
        struck("struck.chimes", "Glass Chimes", "Glasspiel", PrismaSpectrumFamily.Struck, () => ringing(880.0, [1.0, 2.01, 2.76, 4.07, 5.4, 7.2, 8.93], 0.8, 4.0, 0.7, 0.3, 0.35, 45)),
        struck("struck.musicbox", "Music Box", "Spieluhr", PrismaSpectrumFamily.Struck, () => sampled(0, 10, 72, 1.6) ?? ringing(523.25, [1.0, 2.0, 3.01, 6.27, 9.1, 17.5], 0.62, 4.5, 0.5, 0.5, 0.5, 46)),
        struck("struck.tine", "Electric Piano", "E-Piano", PrismaSpectrumFamily.Struck, () => sampled(0, 4, 57, 6.0) ?? ringing(220.0, [1.0, 2.0, 3.0, 4.0, 5.0, 6.0, 7.0, 8.0, 17.6, 18.6], 0.55, 7.0, 0.35, 0.5, 0.2, 47)),
        struck("struck.kalimba", "Kalimba", "Kalimba", PrismaSpectrumFamily.Struck, () => sampled(0, 108, 62, 1.2) ?? ringing(293.66, [1.0, 2.0, 5.9, 6.4, 11.9, 17.1], 0.5, 3.5, 0.6, 0.9, 0.6, 48)),
        struck("struck.marimba", "Marimba", "Marimba", PrismaSpectrumFamily.Struck, () => sampled(0, 12, 57, 2.0) ?? ringing(220.0, [1.0, 3.93, 9.55, 17.4, 26.9], 0.42, 2.2, 1.4, 2.2, 0.7, 49)),
        shape("shape.saw", "Bright Row", "Helle Reihe", (partial, _) => 1.0 / partial),
        shape("shape.odd", "Hollow Row", "Hohle Reihe", (partial, _) => partial % 2 == 1 ? 1.0 / partial : 0.0),
        shape("shape.soft", "Soft Row", "Weiche Reihe", (partial, _) => 1.0 / Math.Pow(partial, 1.9)),
        shape("shape.pulse", "Breathing Pulse", "Atmender Puls", (partial, time) => Math.Abs(Math.Sin(Math.PI * partial * (0.27 + (0.2 * Math.Sin(time * Math.Tau / 8.0))))) / partial),
        shape("shape.primes", "Prime Numbers", "Primzahlen", (partial, time) => isPrime(partial) ? (0.7 + (0.3 * Math.Sin((time * Math.Tau / 8.0 * (1 + (partial % 3))) + partial))) / Math.Pow(partial, 0.75) : 0.0),
        shape("shape.fibonacci", "Fibonacci", "Fibonacci", (partial, _) => partial is 1 or 2 or 3 or 5 or 8 or 13 or 21 or 34 or 55 or 89 ? 1.0 / Math.Pow(partial, 0.55) : 0.0),
        shape("shape.octaves", "Endless Octaves", "Endlose Oktaven", (partial, time) => isPowerOfTwo(partial) ? Math.Exp(-Math.Pow((Math.Log2(partial) - 2.6 - (1.6 * Math.Sin(time * Math.Tau / 8.0))) / 1.7, 2.0)) : 0.0),
        shape("shape.wave", "Travelling Wave", "Laufende Welle", (partial, time) => Math.Pow(0.5 + (0.5 * Math.Cos((partial * 0.55) - (time * Math.Tau / 2.0))), 3.0) / Math.Pow(partial, 0.8)),
        shape("shape.towers", "Three Towers", "Drei Türme", (partial, time) => (tower(partial, 3.0 + (2.0 * Math.Sin(time * Math.Tau / 8.0)), 1.1) + (0.7 * tower(partial, 11.0 + (5.0 * Math.Sin((time * Math.Tau / 4.0) + 1.0)), 1.8)) + (0.4 * tower(partial, 27.0 + (8.0 * Math.Sin((time * Math.Tau / 8.0) + 3.0)), 2.5))) + (partial == 1 ? 0.5 : 0.0)),
        free("shape.cluster", "Metal Cluster", "Metallwolke", 48, partial => 1.0 + (0.37 * partial) + (0.11 * Math.Sin(partial * 2.4)), (partial, time) => Math.Pow(0.94, partial) * (0.6 + (0.4 * Math.Sin((time * Math.Tau / 8.0 * (1 + (partial % 4))) + (partial * 1.7))))),
        free("shape.mirror", "Undertones", "Untertöne", 24, partial => 4.0 / (24 - partial), (partial, time) => Math.Pow(0.93, 23 - partial) * (0.75 + (0.25 * Math.Sin((time * Math.Tau / 8.0 * (1 + (partial % 3))) + partial)))),
        free("shape.stardust", "Stardust", "Sternenstaub", 64, partial => partial == 0 ? 1.0 : Math.Pow(2.0, 1.0 + (partial * 0.058) + (0.02 * Math.Sin(partial * 5.1))), (partial, time) => partial == 0 ? 0.6 : 0.35 * Math.Pow(Math.Max(0.0, Math.Sin((time * Math.Tau / 8.0 * (1 + (partial * 7 % 5))) + (partial * 2.1))), 6.0)),
        analyzed("nature.wind", "Wind", "Wind", PrismaSpectrumFamily.Nature),
        analyzed("nature.waves", "Waves", "Meeresbrandung", PrismaSpectrumFamily.Nature),
    ];

    /// <summary>Sucht ein Werksspektrum.</summary>
    public static PrismaFactorySpectrum? Find(string? identifier) => All.FirstOrDefault(spectrum => spectrum.Identifier == identifier);

    /// <summary>Lädt ein Werksspektrum (geteilt; rechnet beim ersten Mal, nicht im Echtzeit-Thread).</summary>
    public static PrismaSpectrum Load(string? identifier)
    {
        PrismaFactorySpectrum recipe = Find(identifier) ?? Find(DefaultIdentifier)!;
        lock (recipe)
        {
            if (s_cache.TryGetValue(recipe.Identifier, out WeakReference<PrismaSpectrum>? reference) && reference.TryGetTarget(out PrismaSpectrum? known))
            {
                return known;
            }

            PrismaSpectrum created = recipe.Create();
            s_cache[recipe.Identifier] = new WeakReference<PrismaSpectrum>(created);
            return created;
        }
    }

    private static PrismaFactorySpectrum analyzed(string identifier, string english, string german, PrismaSpectrumFamily family)
        => new(identifier, new LocalizedName(english, german), family, isDecaying: false, () => PrismaAnalyzer.Analyze(NebulaRecording.LoadFactory(identifier)));

    // Ein Anschlag eines echten Instruments, gespielt von AF GMSynth aus der mitgelieferten Klangbank; null ohne Bank.
    private static PrismaSpectrum? sampled(int bankNumber, int program, int key, double seconds)
    {
        NebulaStudio studio = new(seconds, (uint)(program + 1));
        if (!BankRecorder.Play(studio, bankNumber, program, key, [new BankNote(0.0, 0.8, seconds)], room: 0.0))
        {
            return null;
        }

        (float[] left, float[] right) = studio.Finish();
        double root = 440.0 * Math.Pow(2.0, (key - 69) / 12.0);
        return PrismaAnalyzer.Analyze(new NebulaRecording(string.Empty, left, right, NebulaFactoryRecordings.SampleRate, root, isSteady: true));
    }

    private static PrismaFactorySpectrum struck(string identifier, string english, string german, PrismaSpectrumFamily family, Func<PrismaSpectrum> create)
        => new(identifier, new LocalizedName(english, german), family, isDecaying: true, create);

    // Obertonreihe mit freier Stärke über der Zeit; acht Sekunden, nahtlos schleifbar.
    private static PrismaFactorySpectrum shape(string identifier, string english, string german, Func<int, double, double> level)
        => new(identifier, new LocalizedName(english, german), PrismaSpectrumFamily.Shape, isDecaying: false, () => build(german, true, 110.0, 512, partial => partial + 1.0, (partial, time) => level(partial + 1, time), 8.0, null, null));

    private static PrismaFactorySpectrum free(string identifier, string english, string german, int count, Func<int, double> ratio, Func<int, double, double> level)
        => new(identifier, new LocalizedName(english, german), PrismaSpectrumFamily.Shape, isDecaying: false, () => build(german, false, 220.0, count, ratio, level, 8.0, null, null));

    // Gezupfte oder angeschlagene Saite: Zupfpunkt nimmt Teiltöne heraus, hohe verklingen schneller, Steife streckt sie.
    private static PrismaSpectrum plucked(double root, double point, double softness, double seconds, double stiffness, double damping, double knock, int seed)
    {
        const int Count = 96;
        Random random = new(seed);
        double[] beats = [.. Enumerable.Range(0, Count).Select(_ => random.NextDouble())];
        return build(string.Empty, false, root, Count, partial => (partial + 1) * Math.Sqrt((1.0 + (stiffness * (partial + 1) * (partial + 1))) / (1.0 + stiffness)),
            (partial, time) =>
            {
                int harmonic = partial + 1;
                double frequency = root * harmonic;
                double strength = Math.Abs(Math.Sin(Math.PI * harmonic * point)) / Math.Pow(harmonic, 0.9) * Math.Exp(-frequency * softness / 1_600.0);
                double rate = damping * (0.6 + (0.055 * harmonic) + (0.0012 * harmonic * harmonic));

                // Zwei Schwingungsebenen: eine verklingt schnell, die andere trägt den Nachklang.
                double sound = (0.72 * Math.Exp(-time * rate * 3.4)) + (0.28 * Math.Exp(-time * rate));
                return strength * sound * (1.0 + (0.12 * Math.Sin((time * (1.0 + (3.0 * beats[partial]))) + (beats[partial] * 6.0))));
            }, seconds, null, burst(seed, knock, 0.0028, 2_600.0));
    }

    // Angeschlagener Körper mit eigenen Teiltönen.
    private static PrismaSpectrum ringing(double root, double[] ratios, double slope, double seconds, double damping, double highDamping, double knock, int seed)
    {
        Random random = new(seed);
        (double Depth, double Rate, double Phase)[] beats = [.. ratios.Select(_ => (0.06 + (0.16 * random.NextDouble()), 0.6 + (3.4 * random.NextDouble()), random.NextDouble() * Math.Tau))];
        return build(string.Empty, false, root, ratios.Length, partial => ratios[partial],
            (partial, time) => Math.Pow(slope, partial) * Math.Exp(-time * (damping + (highDamping * Math.Sqrt(ratios[partial]) * partial))) * (1.0 + (beats[partial].Depth * Math.Sin((time * beats[partial].Rate) + beats[partial].Phase))),
            seconds, null, burst(seed, knock, 0.0016, 5_200.0));
    }

    private static PrismaSpectrum build(string name, bool isHarmonic, double root, int count, Func<int, double> ratio, Func<int, double, double> level, double seconds, Func<double, int, double>? noise, float[]? strike)
    {
        int frames = (int)(seconds * FramesPerSecond);
        int partials = (count + 7) / 8 * 8;
        float[] ratios = new float[partials];
        for (int partial = 0; partial < partials; partial++)
        {
            ratios[partial] = partial < count ? (float)Math.Log2(ratio(partial)) : ratios[partial - 1] + 0.05f;
        }

        float[] levels = new float[frames * partials];
        float[] bands = new float[frames * PrismaSpectrum.NoiseBandCount];
        for (int frame = 0; frame < frames; frame++)
        {
            double time = frame / FramesPerSecond;
            for (int partial = 0; partial < count; partial++)
            {
                levels[(frame * partials) + partial] = (float)Math.Max(0.0, level(partial, time));
            }

            for (int band = 0; noise is not null && band < PrismaSpectrum.NoiseBandCount; band++)
            {
                bands[(frame * PrismaSpectrum.NoiseBandCount) + band] = (float)noise(time, band);
            }
        }

        return PrismaSpectrum.Build(name, isHarmonic, root, FramesPerSecond, ratios, levels, new float[frames], bands, strike ?? [], StrikeRate);
    }

    // Principale in 8', 4', 2 2/3' und 2': Jedes Register ist eine eigene Obertonreihe und atmet für sich.
    private static PrismaSpectrum organ()
    {
        (int Multiple, double Strength, double Softness, double Turns)[] ranks = [(1, 1.0, 1.35, 3.0), (2, 0.62, 1.3, 5.0), (3, 0.24, 1.5, 7.0), (4, 0.34, 1.2, 9.0)];
        return build(string.Empty, true, 220.0, 88, partial => partial + 1.0, (partial, time) =>
        {
            int harmonic = partial + 1;
            double sum = 0.0;
            foreach ((int multiple, double strength, double softness, double turns) in ranks)
            {
                sum += harmonic % multiple == 0 ? strength / Math.Pow(harmonic / multiple, softness) * (1.0 + (0.05 * Math.Sin((time * Math.Tau * turns / 8.0) + multiple))) : 0.0;
            }

            return sum * Math.Exp(-harmonic / 30.0);
        }, 8.0, (_, band) => band is >= 3 and <= 6 ? 0.006 : 0.002, burst(51, 0.12, 0.012, 3_200.0));
    }

    // Kurzer Stoß aus gefiltertem Rauschen: Plektrum, Hammer oder Klöppel.
    private static float[] burst(int seed, double strength, double decaySeconds, double brightness)
    {
        Random random = new(seed);
        float[] samples = new float[(int)(0.05 * StrikeRate)];
        double follow = 1.0 - Math.Exp(-Math.Tau * brightness / StrikeRate);
        double smooth = 0.0;
        double slow = 0.0;
        for (int frame = 0; frame < samples.Length; frame++)
        {
            double time = frame / (double)StrikeRate;
            smooth += follow * ((random.NextDouble() * 2.0) - 1.0 - smooth);
            slow += 0.02 * (smooth - slow);
            double shape = Math.Min(1.0, time / 0.0004) * ((0.8 * Math.Exp(-time / decaySeconds)) + (0.2 * Math.Exp(-time / (decaySeconds * 5.0))));
            samples[frame] = (float)((smooth - slow) * shape * strength);
        }

        return samples;
    }

    private static double tower(int partial, double center, double width) => Math.Exp(-Math.Pow((partial - center) / width, 2.0));

    private static bool isPrime(int number)
    {
        if (number < 2)
        {
            return number == 1; // Der Grundton gehört dazu.
        }

        for (int divisor = 2; divisor * divisor <= number; divisor++)
        {
            if (number % divisor == 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool isPowerOfTwo(int number) => System.Numerics.BitOperations.IsPow2(number);
}
