using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Drums;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Art eines One-Shots (Farbe und Form auf der Klangkarte).</summary>
public enum PadsSoundCategory
{
    /// <summary>Bassdrum.</summary>
    Kick,

    /// <summary>Snare und Rim.</summary>
    Snare,

    /// <summary>Clap.</summary>
    Clap,

    /// <summary>Hi-Hat.</summary>
    HiHat,

    /// <summary>Becken.</summary>
    Cymbal,

    /// <summary>Tom.</summary>
    Tom,

    /// <summary>Percussion (Kuhglocke, Shaker …).</summary>
    Percussion,

    /// <summary>Effekte und alles Übrige.</summary>
    Effect,
}

/// <summary>Merkmale eines Klangs für die Klangkarte.</summary>
/// <param name="Brightness">Spektraler Schwerpunkt als log2(Hz), etwa 5 (32 Hz) … 14 (16 kHz).</param>
/// <param name="Length">Länge bis −40 dB als log2(s).</param>
/// <param name="Noisiness">Geräuschanteil 0 (Ton) … 1 (Rauschen), spektrale Flachheit.</param>
/// <param name="LowEnergy">Anteil der Energie unter 200 Hz 0 … 1.</param>
public readonly record struct PadsSoundFeatures(double Brightness, double Length, double Noisiness, double LowEnergy)
{
    /// <summary>Abstand im Merkmalsraum (je Merkmal grob auf gleiche Spanne gebracht).</summary>
    public double DistanceTo(PadsSoundFeatures other)
    {
        double brightness = (Brightness - other.Brightness) / 3.0;
        double length = (Length - other.Length) / 2.0;
        double noisiness = (Noisiness - other.Noisiness) / 0.3;
        double low = (LowEnergy - other.LowEnergy) / 0.3;
        return Math.Sqrt((brightness * brightness) + (length * length) + (noisiness * noisiness) + (low * low));
    }
}

/// <summary>Ein Klang auf der Klangkarte.</summary>
/// <param name="Key">Eindeutiger Schlüssel (Datei oder Synth-Klang).</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Layer">Ebene, die den Klang spielt (zum Ablegen auf ein Pad).</param>
/// <param name="Features">Merkmale.</param>
/// <param name="Category">Art.</param>
/// <param name="X">Lage waagrecht 0 … 1.</param>
/// <param name="Y">Lage senkrecht 0 … 1.</param>
public sealed record PadsMapEntry(string Key, string Name, PadLayerSettings Layer, PadsSoundFeatures Features, PadsSoundCategory Category, double X, double Y);

/// <summary>Ein Klang für die Klangkarte (vor der Analyse).</summary>
/// <param name="Key">Eindeutiger Schlüssel.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Layer">Ebene, die den Klang spielt.</param>
/// <param name="Category">Art, wenn bekannt (sonst aus Name und Merkmalen).</param>
public sealed record PadsMapSource(string Key, string Name, PadLayerSettings Layer, PadsSoundCategory? Category = null);

/// <summary>
/// Klangkarte wie bei XO: Jeder One-Shot wird vermessen (Helligkeit, Länge, Geräuschanteil, Bassanteil), die Merkmale
/// werden per Hauptkomponenten auf zwei Achsen gebracht – ähnliche Klänge liegen nah beieinander. „Ähnlicher Klang“
/// sucht den nächsten Nachbarn. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class PadsSoundMap
{
    private const int AnalysisSize = 4_096;

    // Stimmung, Länge und Klangfarbe der Synth-Varianten.
    private static readonly (double Tune, double Decay, double Tone)[] s_variations = [(0.0, 1.0, 0.5), (-3.0, 1.6, 0.35), (3.0, 0.6, 0.7)];

    /// <summary>Vermisst einen Klang (die ersten 4 096 Samples für das Spektrum, die ganze Länge für das Ausklingen).</summary>
    public static PadsSoundFeatures Analyze(PadSample sample, int start = 0, int end = -1)
    {
        ArgumentNullException.ThrowIfNull(sample);
        float[] mono = PadsSlicer.MonoSum(sample.Left, sample.Right);
        end = end < 0 ? mono.Length : Math.Min(end, mono.Length);
        start = Math.Clamp(start, 0, Math.Max(0, end - 1));
        int length = Math.Max(1, end - start);

        // Länge: bis die Hüllkurve 40 dB unter die Spitze fällt.
        float peak = 0f;
        for (int index = start; index < end; index++)
        {
            peak = Math.Max(peak, Math.Abs(mono[index]));
        }

        int last = end - 1;
        float threshold = peak * 0.01f;
        while (last > start && Math.Abs(mono[last]) < threshold)
        {
            last--;
        }

        double seconds = Math.Max(0.005, (last - start + 1) / (double)sample.SampleRate);

        // Spektrum über das Hann-gefensterte Anfangsstück.
        ComplexFft fft = new(AnalysisSize);
        float[] real = new float[AnalysisSize];
        float[] imaginary = new float[AnalysisSize];
        int count = Math.Min(AnalysisSize, length);
        for (int index = 0; index < count; index++)
        {
            double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / Math.Max(1, count - 1)));
            real[index] = (float)(mono[start + index] * window);
        }

        fft.Transform(real, imaginary, inverse: false);
        double weighted = 0.0;
        double total = 0.0;
        double low = 0.0;
        double logSum = 0.0;
        int bins = 0;
        double binWidth = sample.SampleRate / (double)AnalysisSize;
        for (int bin = 1; bin < AnalysisSize / 2; bin++)
        {
            double frequency = bin * binWidth;
            if (frequency > 20_000.0)
            {
                break;
            }

            double power = (real[bin] * (double)real[bin]) + (imaginary[bin] * (double)imaginary[bin]) + 1e-18;
            weighted += frequency * power;
            total += power;
            low += frequency < 200.0 ? power : 0.0;
            logSum += Math.Log(power);
            bins++;
        }

        double centroid = total > 0.0 ? weighted / total : 1_000.0;
        double flatness = bins > 0 && total > 0.0 ? Math.Exp(logSum / bins) / (total / bins) : 0.0;
        return new PadsSoundFeatures(Math.Log2(Math.Max(20.0, centroid)), Math.Log2(seconds), Math.Clamp(Math.Pow(flatness, 0.25), 0.0, 1.0), total > 0.0 ? low / total : 0.0);
    }

    /// <summary>Art eines Klangs: zuerst nach dem Namen (Kick, Snare, Hat …), sonst nach den Merkmalen.</summary>
    public static PadsSoundCategory Classify(string name, PadsSoundFeatures features)
    {
        if (PadsImport.NamedNote(name ?? string.Empty) is int note)
        {
            return note switch
            {
                35 or 36 => PadsSoundCategory.Kick,
                37 or 38 or 40 => PadsSoundCategory.Snare,
                39 => PadsSoundCategory.Clap,
                42 or 44 or 46 => PadsSoundCategory.HiHat,
                49 or 51 or 52 or 55 or 57 or 59 => PadsSoundCategory.Cymbal,
                41 or 43 or 45 or 47 or 48 or 50 => PadsSoundCategory.Tom,
                _ => PadsSoundCategory.Percussion,
            };
        }

        double centroid = Math.Pow(2.0, features.Brightness);
        double seconds = Math.Pow(2.0, features.Length);
        return features switch
        {
            { LowEnergy: > 0.55 } when centroid < 400.0 => PadsSoundCategory.Kick,
            { Noisiness: > 0.45 } when centroid > 5_000.0 => seconds > 0.6 ? PadsSoundCategory.Cymbal : PadsSoundCategory.HiHat,
            { Noisiness: > 0.35 } when centroid is > 800.0 and <= 5_000.0 => PadsSoundCategory.Snare,
            { Noisiness: <= 0.35 } when centroid < 800.0 => PadsSoundCategory.Tom,
            _ when seconds > 2.0 => PadsSoundCategory.Effect,
            _ => PadsSoundCategory.Percussion,
        };
    }

    /// <summary>
    /// Baut die Karte: vermisst alle Klänge (lädt sie über den Zwischenspeicher; unlesbare fallen weg) und legt sie über
    /// die zwei Hauptkomponenten der Merkmale aus (Lage 0,05 … 0,95).
    /// </summary>
    public static IReadOnlyList<PadsMapEntry> Build(IEnumerable<PadsMapSource> sounds, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(sounds);
        List<(PadsMapSource Source, PadsSoundFeatures Features)> analyzed = [];
        foreach (PadsMapSource source in sounds)
        {
            cancellation.ThrowIfCancellationRequested();
            if (PadSamples.Load(source.Layer) is { Length: > 16 } sample)
            {
                int start = (int)(source.Layer.StartFraction * sample.Length);
                int end = (int)(source.Layer.EndFraction * sample.Length);
                analyzed.Add((source, Analyze(sample, start, end)));
            }
        }

        if (analyzed.Count == 0)
        {
            return [];
        }

        double[][] points = [.. analyzed.Select(item => Vector(item.Features))];
        (double[] first, double[] second) = PrincipalAxes(points);
        double[] xs = [.. points.Select(point => Dot(point, first))];
        double[] ys = [.. points.Select(point => Dot(point, second))];
        double Scale(double value, double[] all) => all.Max() - all.Min() < 1e-9 ? 0.5 : Math.Clamp(0.05 + (0.9 * (value - all.Min()) / (all.Max() - all.Min())), 0.05, 0.95);
        return [.. analyzed.Select((item, index) => new PadsMapEntry(
            item.Source.Key, item.Source.Name, item.Source.Layer, item.Features, item.Source.Category ?? Classify(item.Source.Name, item.Features), Scale(xs[index], xs), Scale(ys[index], ys)))];
    }

    /// <summary>Nächster Nachbar zu Merkmalen (ohne einen Schlüssel); null bei leerer Karte.</summary>
    public static PadsMapEntry? Nearest(IReadOnlyList<PadsMapEntry> map, PadsSoundFeatures features, string? excludeKey = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        return map.Where(entry => entry.Key != excludeKey).MinBy(entry => entry.Features.DistanceTo(features));
    }

    /// <summary>
    /// Werks-Klänge für die Karte: alle Synth-Klänge der Drum-Maschine in beiden Schaltungsstilen mit Varianten von
    /// Stimmung, Länge und Klangfarbe (der Werks-Inhalt von Etappe D6 kommt dazu).
    /// </summary>
    public static IEnumerable<PadsMapSource> FactorySounds()
    {
        foreach (DrumSoundKind kind in Enum.GetValues<DrumSoundKind>())
        {
            foreach (DrumCircuitStyle style in Enum.GetValues<DrumCircuitStyle>())
            {
                foreach ((double tune, double decay, double tone) in s_variations)
                {
                    PadLayerSettings layer = PadsKits.Synth(kind, style, tune, decay, tone);
                    string name = DrumKitPresets.SoundName(kind).English + (style == DrumCircuitStyle.Punchy ? " Punch" : " Classic")
                        + (tune < 0 ? " Low" : tune > 0 ? " High" : string.Empty);
                    yield return new PadsMapSource(layer.SoundKey, name, layer);
                }
            }
        }

        foreach (PadsMapSource extra in MoreFactorySounds())
        {
            yield return extra;
        }
    }

    /// <summary>WAV-Dateien eines Ordners (mit Unterordnern, höchstens <paramref name="maximum"/>).</summary>
    public static IEnumerable<PadsMapSource> FolderSounds(string folder, int maximum = 2_000)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        try
        {
            return [.. Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive })
                .Where(PadsImport.IsSampleFile)
                .Take(maximum)
                .Select(path => new PadsMapSource("file:" + path, Path.GetFileNameWithoutExtension(path), new PadLayerSettings { Source = PadLayerSource.File, FilePath = path }))];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    // Weitere Werks-Klänge (Etappe D6).
    private static IEnumerable<PadsMapSource> MoreFactorySounds() => PadsContent.OneShots.Select(shot => new PadsMapSource(shot.Layer.SoundKey, shot.Name, shot.Layer, shot.Category));

    private static double[] Vector(PadsSoundFeatures features) => [features.Brightness / 3.0, features.Length / 2.0, features.Noisiness / 0.3, features.LowEnergy / 0.3];

    private static double Dot(double[] first, double[] second)
    {
        double sum = 0.0;
        for (int index = 0; index < first.Length; index++)
        {
            sum += first[index] * second[index];
        }

        return sum;
    }

    // Die zwei Hauptachsen der (zentrierten) Merkmale per Potenzverfahren.
    private static (double[] First, double[] Second) PrincipalAxes(double[][] points)
    {
        int dimensions = points[0].Length;
        double[] mean = new double[dimensions];
        foreach (double[] point in points)
        {
            for (int dimension = 0; dimension < dimensions; dimension++)
            {
                mean[dimension] += point[dimension] / points.Length;
            }
        }

        double[,] covariance = new double[dimensions, dimensions];
        foreach (double[] point in points)
        {
            for (int row = 0; row < dimensions; row++)
            {
                for (int column = 0; column < dimensions; column++)
                {
                    covariance[row, column] += (point[row] - mean[row]) * (point[column] - mean[column]);
                }
            }
        }

        double[] first = PowerIteration(covariance, null);
        double[] second = PowerIteration(covariance, first);
        return (first, second);
    }

    private static double[] PowerIteration(double[,] matrix, double[]? orthogonalTo)
    {
        int dimensions = matrix.GetLength(0);
        double[] vector = [.. Enumerable.Range(0, dimensions).Select(index => 1.0 + (0.1 * index))];
        for (int iteration = 0; iteration < 100; iteration++)
        {
            if (orthogonalTo is not null)
            {
                double projection = Dot(vector, orthogonalTo);
                for (int index = 0; index < dimensions; index++)
                {
                    vector[index] -= projection * orthogonalTo[index];
                }
            }

            double[] next = new double[dimensions];
            for (int row = 0; row < dimensions; row++)
            {
                for (int column = 0; column < dimensions; column++)
                {
                    next[row] += matrix[row, column] * vector[column];
                }
            }

            double norm = Math.Sqrt(Dot(next, next));
            if (norm < 1e-12)
            {
                // Keine Streuung in dieser Richtung: eine feste Achse senkrecht zur ersten.
                double[] fallback = new double[dimensions];
                fallback[orthogonalTo is null ? 0 : 1] = 1.0;
                return fallback;
            }

            vector = [.. next.Select(value => value / norm)];
        }

        return vector;
    }
}
