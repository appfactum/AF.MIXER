using System.Collections.Concurrent;
using AF.Mixer.Dsp.Instruments.Nebula;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>Spielfertige Daten eines Klangs: geladene Spektren und aktive Plätze der Matrix.</summary>
internal sealed class PrismaRuntime
{
    private static readonly ConcurrentDictionary<string, WeakReference<PrismaSpectrum>> s_cache = new(StringComparer.Ordinal);

    private PrismaRuntime(PrismaParameters parameters)
    {
        for (int index = 0; index < PrismaParameters.SourceCount; index++)
        {
            PrismaSourceSettings source = parameters.Sources[index];
            Spectra[index] = Load(source);
            MissingFileCount += Spectra[index] is null && source.Kind != PrismaSourceKind.Live ? 1 : 0;
            RootOctaves[index] = Spectra[index] is { } spectrum
                ? Math.Log2(spectrum.RootFrequency) + (source.RootNote >= 0.0 ? (source.RootNote - spectrum.RootNote) / 12.0 : 0.0)
                : Math.Log2(220.0);
        }

        ActiveSlots = [.. Enumerable.Range(0, parameters.Matrix.Length).Where(index => parameters.Matrix[index].IsActive)];
        Relief = ReliefOf(parameters.DrawnRelief);
    }

    /// <summary>Spektrum je Quelle (null = live oder nicht gefunden).</summary>
    public PrismaSpectrum?[] Spectra { get; } = new PrismaSpectrum?[PrismaParameters.SourceCount];

    /// <summary>Grundton je Quelle in Oktaven über 1 Hz.</summary>
    public double[] RootOctaves { get; } = new double[PrismaParameters.SourceCount];

    /// <summary>Aktive Plätze der Matrix.</summary>
    public int[] ActiveSlots { get; }

    /// <summary>Gezeichnetes Relief als Zweierlogarithmus der Verstärkung.</summary>
    public float[] Relief { get; }

    /// <summary>Zahl der Aufnahmen, die sich nicht laden ließen.</summary>
    public int MissingFileCount { get; }

    /// <summary>Lädt und rechnet alles, was der Klang zum Spielen braucht (nicht im Echtzeit-Thread).</summary>
    public static PrismaRuntime Create(PrismaParameters parameters) => new(parameters);

    /// <summary>Gezeichnetes Relief als Zweierlogarithmus: ganz oben unverändert, ganz unten stumm.</summary>
    public static float[] ReliefOf(double[] heights) => [.. heights.Select(height => height <= 0.0 ? -20f : (float)((height - 1.0) * 10.0))];

    /// <summary>Spektrum einer Quelle: Werk, gezeichnet, im Klang gespeichert oder Datei.</summary>
    public static PrismaSpectrum? Load(PrismaSourceSettings source) => source.Kind switch
    {
        PrismaSourceKind.Factory => PrismaFactorySpectra.Load(source.FactoryIdentifier),
        PrismaSourceKind.Drawn => draw(source.Drawn),
        PrismaSourceKind.Recording => cached(source.AudioIdentifier.Length > 0 ? source.AudioIdentifier : source.FilePath, () =>
            (source.AudioIdentifier.Length > 0 ? NebulaRecording.LoadEmbedded(source.AudioIdentifier, source.Name) : null) ?? NebulaRecording.LoadFile(source.FilePath)),
        _ => null,
    };

    private static PrismaSpectrum? cached(string key, Func<NebulaRecording?> load)
    {
        if (s_cache.TryGetValue(key, out WeakReference<PrismaSpectrum>? reference) && reference.TryGetTarget(out PrismaSpectrum? known))
        {
            return known;
        }

        if (load() is not { } recording)
        {
            return null;
        }

        PrismaSpectrum spectrum = PrismaAnalyzer.Analyze(recording);
        s_cache[key] = new WeakReference<PrismaSpectrum>(spectrum);
        return spectrum;
    }

    private static PrismaSpectrum draw(double[] heights)
    {
        int count = heights.Length;
        float[] levels = new float[count * 2];
        for (int partial = 0; partial < count; partial++)
        {
            float level = heights[partial] <= 0.0 ? 0f : (float)Math.Pow(2.0, (heights[partial] - 1.0) * 10.0);
            levels[partial] = level;
            levels[count + partial] = level;
        }

        return PrismaSpectrum.Build(string.Empty, true, 220.0, 1.0, [.. Enumerable.Range(1, count).Select(harmonic => (float)Math.Log2(harmonic))], levels, new float[2], new float[2 * PrismaSpectrum.NoiseBandCount], [], 48_000);
    }
}
