namespace AF.Mixer.Dsp.Analysis;

/// <summary>Gefundene Schleife.</summary>
/// <param name="Start">Schleifenanfang (Samples).</param>
/// <param name="End">Schleifenende (exklusiv).</param>
/// <param name="CrossfadeLength">Empfohlene Überblendung (Samples).</param>
/// <param name="Quality">Ähnlichkeit an der Naht −1 … 1.</param>
public readonly record struct LoopPoints(long Start, long End, long CrossfadeLength, double Quality);

/// <summary>
/// Findet Schleifenpunkte im eingeschwungenen Teil eines Samples: steigende Nulldurchgänge, deren Umgebung vor
/// Anfang und Ende möglichst gleich klingt, damit der Sprung nicht hörbar ist.
/// </summary>
public static class LoopFinder
{
    /// <summary>Kürzeste Schleife in Sekunden.</summary>
    public const double MinimumLoopSeconds = 0.25;

    /// <summary>Findet eine Schleife zwischen <paramref name="start"/> und <paramref name="end"/>; null, wenn das Sample zu kurz ist.</summary>
    public static LoopPoints? Find(float[] mono, int sampleRate, long start = 0, long end = 0)
    {
        ArgumentNullException.ThrowIfNull(mono);
        long to = end <= 0 ? mono.Length : Math.Min(end, mono.Length);
        long from = Math.Clamp(start, 0, to);
        long length = to - from;
        long minimumLoop = Math.Max((long)(MinimumLoopSeconds * sampleRate), (long)(0.15 * length));
        if (length < (long)(0.5 * sampleRate) || length < minimumLoop * 2)
        {
            return null;
        }

        int window = Math.Min(1_024, (int)(0.02 * sampleRate));
        long searchStart = from + Math.Max(window, (long)(0.3 * length));
        long searchEnd = to - (long)(0.03 * length);
        List<long> ends = RisingCrossings(mono, Math.Max(searchStart + minimumLoop, searchEnd - (long)(0.2 * length)), searchEnd, 40);
        double bestScore = double.NegativeInfinity;
        LoopPoints? best = null;
        foreach (long loopEnd in ends)
        {
            List<long> starts = RisingCrossings(mono, searchStart, loopEnd - minimumLoop, 150);
            foreach (long loopStart in starts)
            {
                double correlation = Similarity(mono, loopStart - window, loopEnd - window, window);
                double levelDifference = Math.Abs(AudioFeatures.RmsDecibels(mono, loopStart - window, loopStart) - AudioFeatures.RmsDecibels(mono, loopEnd - window, loopEnd));
                double score = correlation - (0.5 * levelDifference / 6.0);
                if (score > bestScore)
                {
                    bestScore = score;
                    long crossfade = Math.Min((long)(0.05 * sampleRate), Math.Min(loopStart - from, (loopEnd - loopStart) / 4));
                    best = new LoopPoints(loopStart, loopEnd, crossfade, correlation);
                }
            }
        }

        return best;
    }

    private static List<long> RisingCrossings(float[] mono, long from, long to, int maximum)
    {
        List<long> crossings = [];
        for (long index = Math.Max(1, from); index < Math.Min(mono.Length, to); index++)
        {
            if (mono[index - 1] < 0f && mono[index] >= 0f)
            {
                crossings.Add(index);
            }
        }

        if (crossings.Count <= maximum)
        {
            return crossings;
        }

        double step = (double)crossings.Count / maximum;
        return [.. Enumerable.Range(0, maximum).Select(index => crossings[(int)(index * step)])];
    }

    private static double Similarity(float[] mono, long firstStart, long secondStart, int length)
    {
        double product = 0.0, squareFirst = 0.0, squareSecond = 0.0;
        for (int index = 0; index < length; index++)
        {
            double a = mono[firstStart + index], b = mono[secondStart + index];
            product += a * b;
            squareFirst += a * a;
            squareSecond += b * b;
        }

        return squareFirst <= 1e-12 || squareSecond <= 1e-12 ? 0.0 : product / Math.Sqrt(squareFirst * squareSecond);
    }
}
