namespace AF.Mixer.Dsp.Analysis;

/// <summary>Erkanntes Tempo mit Taktraster.</summary>
/// <param name="BeatsPerMinute">Tempo.</param>
/// <param name="FirstBeatSeconds">Erster Schlag.</param>
/// <param name="FirstDownbeatSeconds">Erste Eins (Taktbeginn bei 4/4).</param>
/// <param name="Confidence">Sicherheit 0 … 1.</param>
public readonly record struct TempoEstimate(double BeatsPerMinute, double FirstBeatSeconds, double FirstDownbeatSeconds, double Confidence)
{
    /// <summary>Dauer eines Schlags in Sekunden.</summary>
    public double BeatSeconds => 60.0 / BeatsPerMinute;

    /// <summary>Position eines Schlags (ab der ersten Eins) in Sekunden.</summary>
    public double BeatTime(double beatIndex) => FirstDownbeatSeconds + (beatIndex * BeatSeconds);
}

/// <summary>
/// Erkennt Tempo und Taktraster: Autokorrelation der Einsatz-Hüllkurve zwischen 60 und 200 BPM mit Vorliebe für
/// 120 BPM, dann die Lage der Schläge (Kamm über die Hüllkurve) und der Eins (stärkste Bassdrum-Einsätze).
/// </summary>
public static class TempoDetector
{
    /// <summary>Langsamstes Tempo.</summary>
    public const double MinimumBpm = 60.0;

    /// <summary>Schnellstes Tempo.</summary>
    public const double MaximumBpm = 200.0;

    /// <summary>Erkennt das Tempo; null, wenn das Stück zu kurz oder ohne Einsätze ist.</summary>
    public static TempoEstimate? Detect(float[] mono, int sampleRate) => Detect(AudioFeatures.Onsets(mono, sampleRate));

    /// <summary>Erkennt das Tempo aus einer Einsatz-Hüllkurve.</summary>
    public static TempoEstimate? Detect(OnsetEnvelope onsets)
    {
        ArgumentNullException.ThrowIfNull(onsets);
        float[] strength = onsets.Strength;
        double frameRate = onsets.FrameRate;
        int minimumLag = (int)Math.Floor(frameRate * 60.0 / MaximumBpm);
        int maximumLag = (int)Math.Ceiling(frameRate * 60.0 / MinimumBpm);
        if (strength.Length < maximumLag * 4 || strength.Sum(value => (double)value) <= 1e-6)
        {
            return null;
        }

        double[] correlation = new double[maximumLag + 2];
        for (int lag = minimumLag - 1; lag <= maximumLag + 1; lag++)
        {
            double sum = 0.0;
            for (int index = 0; index + lag < strength.Length; index++)
            {
                sum += strength[index] * strength[index + lag];
            }

            correlation[lag] = sum / (strength.Length - lag);
        }

        double bestScore = double.NegativeInfinity, average = 0.0;
        int bestLag = minimumLag;
        for (int lag = minimumLag; lag <= maximumLag; lag++)
        {
            double bpm = 60.0 * frameRate / lag;
            double prior = Math.Exp(-0.5 * Math.Pow(Math.Log2(bpm / 120.0) / 0.9, 2.0));
            // Die doppelte Periode stützt den Schlag (Takt-Struktur).
            double support = 2 * lag <= maximumLag ? 0.5 * correlation[2 * lag] : 0.0;
            double score = (correlation[lag] + support) * prior;
            average += correlation[lag];
            if (score > bestScore)
            {
                bestScore = score;
                bestLag = lag;
            }
        }

        average /= maximumLag - minimumLag + 1;
        double before = correlation[bestLag - 1], peak = correlation[bestLag], after = correlation[bestLag + 1];
        double denominator = before - (2.0 * peak) + after;
        double refinedLag = bestLag + (Math.Abs(denominator) > 1e-12 ? 0.5 * (before - after) / denominator : 0.0);
        double period = Math.Clamp(refinedLag, minimumLag, maximumLag);
        double beatsPerMinute = 60.0 * frameRate / period;

        // Lage der Schläge: Kamm mit der gefundenen Periode über alle Versätze.
        double bestPhaseScore = double.NegativeInfinity;
        double bestPhase = 0.0;
        for (int phase = 0; phase < (int)Math.Ceiling(period); phase++)
        {
            double sum = 0.0;
            for (double position = phase; position < strength.Length; position += period)
            {
                sum += Peak(strength, position, 1);
            }

            if (sum > bestPhaseScore)
            {
                bestPhaseScore = sum;
                bestPhase = phase;
            }
        }

        // Eins: der Schlag von vier mit den stärksten Bass-Einsätzen.
        int bestDownbeat = 0;
        double bestDownbeatScore = double.NegativeInfinity;
        for (int beatOffset = 0; beatOffset < 4; beatOffset++)
        {
            double sum = 0.0;
            for (double position = bestPhase + (beatOffset * period); position < onsets.LowStrength.Length; position += 4.0 * period)
            {
                sum += Peak(onsets.LowStrength, position, 1) + (0.25 * Peak(strength, position, 1));
            }

            if (sum > bestDownbeatScore)
            {
                bestDownbeatScore = sum;
                bestDownbeat = beatOffset;
            }
        }

        double sampleRate = frameRate * onsets.HopSize;
        double firstBeat = onsets.SampleOf(bestPhase) / sampleRate;
        double firstDownbeat = firstBeat + (bestDownbeat * period / frameRate);
        double confidence = Math.Clamp((peak / Math.Max(1e-12, average) - 1.0) / 3.0, 0.0, 1.0);
        return new TempoEstimate(beatsPerMinute, firstBeat, firstDownbeat, confidence);
    }

    private static double Peak(float[] values, double position, int radius)
    {
        int center = (int)Math.Round(position);
        double largest = 0.0;
        for (int index = Math.Max(0, center - radius); index <= Math.Min(values.Length - 1, center + radius); index++)
        {
            largest = Math.Max(largest, values[index]);
        }

        return largest;
    }
}
