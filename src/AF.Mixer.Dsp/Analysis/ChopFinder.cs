namespace AF.Mixer.Dsp.Analysis;

/// <summary>Wie Chops gefunden werden.</summary>
public enum ChopFindMode
{
    /// <summary>Die besten Stellen: starke Einsätze auf Schlägen und Taktanfängen, ohne Wiederholungen.</summary>
    Best,

    /// <summary>Im Taktraster ab einer Stelle.</summary>
    Grid,

    /// <summary>Zufällig auf Schlägen.</summary>
    Random,

    /// <summary>In gleich lange Teile.</summary>
    Equal,
}

/// <summary>Ein gefundener Ausschnitt (Samples, Ende exklusiv).</summary>
/// <param name="Start">Anfang.</param>
/// <param name="End">Ende.</param>
public readonly record struct ChopRegion(long Start, long End);

/// <summary>Findet Chops in einem Song (außerhalb des Audio-Threads).</summary>
public static class ChopFinder
{
    /// <summary>Findet höchstens <paramref name="count"/> Chops, nach ihrer Lage sortiert.</summary>
    /// <param name="mono">Signal.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="mode">Art.</param>
    /// <param name="count">Gewünschte Zahl.</param>
    /// <param name="tempo">Erkanntes Tempo (null: ohne Taktraster).</param>
    /// <param name="gridBeats">Rasterweite in Schlägen (Raster) bzw. Länge der besten Stellen.</param>
    /// <param name="fromSample">Anfang des Rasters.</param>
    /// <param name="seed">Startwert des Zufalls.</param>
    public static IReadOnlyList<ChopRegion> Find(float[] mono, int sampleRate, ChopFindMode mode, int count, TempoEstimate? tempo, double gridBeats = 4.0, long fromSample = 0, int seed = 1)
    {
        ArgumentNullException.ThrowIfNull(mono);
        count = Math.Max(1, count);
        long length = mono.Length;
        double beat = tempo is { } known ? known.BeatSeconds * sampleRate : 0.5 * sampleRate;
        return mode switch
        {
            ChopFindMode.Grid => Grid(length, beat, tempo, sampleRate, count, Math.Max(0.25, gridBeats), fromSample),
            ChopFindMode.Random => RandomBeats(length, beat, tempo, sampleRate, count, seed),
            ChopFindMode.Equal => Equal(length, count, fromSample),
            _ => Best(mono, sampleRate, count, tempo, beat, Math.Max(1.0, gridBeats)),
        };
    }

    private static List<ChopRegion> Best(float[] mono, int sampleRate, int count, TempoEstimate? tempo, double beat, double lengthBeats)
    {
        OnsetEnvelope onsets = AudioFeatures.Onsets(mono, sampleRate);
        float[] strength = onsets.Strength;
        List<(long Position, double Score)> candidates = [];
        if (tempo is { } known)
        {
            double first = known.FirstDownbeatSeconds * sampleRate;
            long firstIndex = (long)Math.Floor(-first / beat);
            for (long beatIndex = firstIndex; ; beatIndex++)
            {
                double position = first + (beatIndex * beat);
                if (position >= mono.Length - beat)
                {
                    break;
                }

                if (position < 0)
                {
                    continue;
                }

                (long snapped, double peak) = SnapToOnset(onsets, position, radiusFrames: 3);
                long bar = ((beatIndex % 4) + 4) % 4;
                double weight = bar == 0 ? 2.0 : bar == 2 ? 1.4 : 1.0;
                candidates.Add((snapped, peak * weight));
            }
        }
        else
        {
            double mean = strength.Average(value => (double)value);
            double deviation = Math.Sqrt(strength.Average(value => (value - mean) * (value - mean)));
            int minimumGap = (int)(0.1 * onsets.FrameRate);
            int last = -minimumGap;
            for (int frame = 1; frame < strength.Length - 1; frame++)
            {
                if (strength[frame] > mean + deviation && strength[frame] >= strength[frame - 1] && strength[frame] >= strength[frame + 1] && frame - last >= minimumGap)
                {
                    candidates.Add(((long)onsets.SampleOf(frame), strength[frame]));
                    last = frame;
                }
            }
        }

        long chopLength = (long)(tempo is null ? sampleRate : lengthBeats * beat);
        double minimumSpacing = tempo is null ? 0.15 * sampleRate : 0.9 * beat;
        List<(long Position, double[] Feature)> chosen = [];
        foreach (bool checkSimilarity in (bool[])[true, false])
        {
            foreach ((long position, double _) in candidates.OrderByDescending(candidate => candidate.Score))
            {
                if (chosen.Count >= count)
                {
                    break;
                }

                if (chosen.Any(other => Math.Abs(other.Position - position) < minimumSpacing))
                {
                    continue;
                }

                double[] feature = Feature(mono, sampleRate, position, position + (long)Math.Min(beat, chopLength));
                if (checkSimilarity && chosen.Any(other => IsRepeat(other.Feature, feature)))
                {
                    continue;
                }

                chosen.Add((position, feature));
            }
        }

        return [.. chosen.Select(entry => entry.Position).Order().Select(start => new ChopRegion(start, Math.Min(mono.Length, start + chopLength)))];
    }

    private static List<ChopRegion> Grid(long length, double beat, TempoEstimate? tempo, int sampleRate, int count, double gridBeats, long fromSample)
    {
        double step = gridBeats * beat;
        double origin = tempo is { } known ? known.FirstDownbeatSeconds * sampleRate : 0.0;
        // Ab der Stelle auf den nächsten Rasterpunkt (Schlagraster), wie Serato ab der Abspielposition.
        double first = origin + (Math.Round((fromSample - origin) / beat) * beat);
        while (first < 0)
        {
            first += beat;
        }

        List<ChopRegion> regions = [];
        for (double position = first; position < length - 1 && regions.Count < count; position += step)
        {
            regions.Add(new ChopRegion((long)Math.Round(position), Math.Min(length, (long)Math.Round(position + step))));
        }

        return regions;
    }

    private static List<ChopRegion> RandomBeats(long length, double beat, TempoEstimate? tempo, int sampleRate, int count, int seed)
    {
        double origin = tempo is { } known ? known.FirstDownbeatSeconds * sampleRate : 0.0;
        List<long> beats = [];
        for (double position = origin - (Math.Floor(origin / beat) * beat); position < length - beat; position += beat)
        {
            beats.Add((long)Math.Round(position));
        }

        Random random = new(seed);
        int[] lengths = [1, 2, 4];
        return [.. beats.OrderBy(_ => random.Next()).Take(count).Order()
            .Select(start => new ChopRegion(start, Math.Min(length, start + (long)(lengths[random.Next(lengths.Length)] * beat))))];
    }

    private static List<ChopRegion> Equal(long length, int count, long fromSample)
    {
        long from = Math.Clamp(fromSample, 0, Math.Max(0, length - count));
        double part = (double)(length - from) / count;
        return [.. Enumerable.Range(0, count).Select(index => new ChopRegion(from + (long)Math.Round(index * part), from + (long)Math.Round((index + 1) * part)))];
    }

    private static (long Position, double Peak) SnapToOnset(OnsetEnvelope onsets, double position, int radiusFrames)
    {
        int center = (int)Math.Round(onsets.FrameOf(position));
        int bestFrame = -1;
        double peak = 0.0;
        for (int frame = Math.Max(0, center - radiusFrames); frame <= Math.Min(onsets.Strength.Length - 1, center + radiusFrames); frame++)
        {
            if (onsets.Strength[frame] > peak)
            {
                peak = onsets.Strength[frame];
                bestFrame = frame;
            }
        }

        // Ohne klaren Einsatz bleibt der Rasterpunkt.
        return bestFrame < 0 || peak <= 0.0 ? ((long)Math.Max(0, position), 0.0) : ((long)Math.Max(0, onsets.SampleOf(bestFrame)), peak);
    }

    // Klangbild des Anfangs: Tonklassen und Pegel.
    private static double[] Feature(float[] mono, int sampleRate, long start, long end)
    {
        double[] chroma = AudioFeatures.Chroma(mono, sampleRate, start, end);
        return [.. chroma, Math.Max(-60.0, AudioFeatures.RmsDecibels(mono, start, end)) / 60.0];
    }

    private static bool IsRepeat(double[] first, double[] second)
    {
        double product = 0.0, squareFirst = 0.0, squareSecond = 0.0;
        for (int index = 0; index < 12; index++)
        {
            product += first[index] * second[index];
            squareFirst += first[index] * first[index];
            squareSecond += second[index] * second[index];
        }

        double cosine = squareFirst <= 0 || squareSecond <= 0 ? 0.0 : product / Math.Sqrt(squareFirst * squareSecond);
        return cosine > 0.995 && Math.Abs(first[12] - second[12]) * 60.0 < 1.5;
    }
}
