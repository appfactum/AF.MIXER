using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Analysis;

/// <summary>Einsatz-Hüllkurve eines Signals (spektraler Fluss), ganz und im Bassbereich.</summary>
/// <param name="Strength">Stärke der Einsätze je Rahmen (≥ 0, Mittelwert abgezogen).</param>
/// <param name="LowStrength">Dasselbe nur unter 150 Hz (Bassdrum).</param>
/// <param name="FrameRate">Rahmen je Sekunde.</param>
/// <param name="HopSize">Samples je Rahmen.</param>
/// <param name="LatencySamples">Ein Einsatz im Rahmen n liegt bei n × <paramref name="HopSize"/> + diesem Versatz.</param>
public sealed record OnsetEnvelope(float[] Strength, float[] LowStrength, double FrameRate, int HopSize, int LatencySamples)
{
    /// <summary>Lage eines Rahmens im Signal (Samples).</summary>
    public double SampleOf(double frame) => (frame * HopSize) + LatencySamples;

    /// <summary>Rahmen einer Lage im Signal.</summary>
    public double FrameOf(double sample) => (sample - LatencySamples) / HopSize;
}

/// <summary>Gemeinsame Merkmale für die Analyse im AF Sampler (außerhalb des Audio-Threads).</summary>
public static class AudioFeatures
{
    /// <summary>Klassische Pegelprofile der Tonleiterstufen (Krumhansl–Kessler), Dur.</summary>
    internal static readonly double[] MajorProfile = [6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88];

    /// <summary>Dasselbe für Moll.</summary>
    internal static readonly double[] MinorProfile = [6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17];

    /// <summary>Mono-Summe zweier Kanäle (rechts null: links).</summary>
    public static float[] Mono(float[] left, float[]? right)
    {
        ArgumentNullException.ThrowIfNull(left);
        if (right is null)
        {
            return left;
        }

        float[] mono = new float[Math.Min(left.Length, right.Length)];
        for (int index = 0; index < mono.Length; index++)
        {
            mono[index] = 0.5f * (left[index] + right[index]);
        }

        return mono;
    }

    /// <summary>Einsatz-Hüllkurve: logarithmischer spektraler Fluss mit FFT 1024, Rahmen alle 512 Samples.</summary>
    public static OnsetEnvelope Onsets(float[] mono, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(mono);
        const int size = 1024, hop = 512;
        int frames = Math.Max(1, ((mono.Length - size) / hop) + 1);
        float[] strength = new float[frames];
        float[] low = new float[frames];
        ComplexFft fft = new(size);
        float[] window = Hann(size);
        float[] real = new float[size], imaginary = new float[size];
        float[] previous = new float[(size / 2) + 1];
        float[] current = new float[(size / 2) + 1];
        float[] previousLow = new float[(size / 2) + 1];
        int lowBins = Math.Max(2, (int)(150.0 * size / sampleRate));
        for (int frame = 0; frame < frames; frame++)
        {
            int offset = frame * hop;
            for (int index = 0; index < size; index++)
            {
                real[index] = offset + index < mono.Length ? mono[offset + index] * window[index] : 0f;
                imaginary[index] = 0f;
            }

            fft.Transform(real, imaginary, inverse: false);
            double flux = 0.0, lowFlux = 0.0;
            for (int bin = 1; bin <= size / 2; bin++)
            {
                float magnitude = MathF.Sqrt((real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin]));
                current[bin] = MathF.Log(1f + (100f * magnitude));
                flux += Math.Max(0f, current[bin] - previous[bin]);
                if (bin <= lowBins)
                {
                    // Im Bass linear, damit breitbandiges Rauschen (Snare) nicht so viel zählt wie die Bassdrum.
                    lowFlux += Math.Max(0f, magnitude - previousLow[bin]);
                    previousLow[bin] = magnitude;
                }
            }

            (previous, current) = (current, previous);
            strength[frame] = (float)flux;
            low[frame] = (float)lowFlux;
        }

        double frameRate = (double)sampleRate / hop;
        RemoveLocalMean(strength, (int)(0.5 * frameRate));
        RemoveLocalMean(low, (int)(0.5 * frameRate));
        if (frames > 0)
        {
            strength[0] = 0f;
            low[0] = 0f;
        }

        return new OnsetEnvelope(strength, low, frameRate, hop, (size / 2) - (hop / 2));
    }

    /// <summary>
    /// Chromagramm (Anteil der zwölf Tonklassen, Summe 1) eines Ausschnitts zwischen 65 Hz und 2 kHz; jeder Rahmen zählt
    /// gleich, damit laute Stellen nicht überwiegen.
    /// </summary>
    public static double[] Chroma(float[] mono, int sampleRate, long start = 0, long end = 0)
    {
        ArgumentNullException.ThrowIfNull(mono);
        const int size = 8192, hop = 4096;
        long to = end <= 0 ? mono.Length : Math.Min(end, mono.Length);
        long from = Math.Clamp(start, 0, Math.Max(0, to - 1));
        double[] total = new double[12];
        ComplexFft fft = new(size);
        float[] window = Hann(size);
        float[] real = new float[size], imaginary = new float[size];
        int lowBin = Math.Max(1, (int)(65.0 * size / sampleRate)), highBin = Math.Min(size / 2, (int)(2_000.0 * size / sampleRate));
        int[] pitchClassOfBin = new int[highBin + 1];
        for (int bin = lowBin; bin <= highBin; bin++)
        {
            double midi = 69.0 + (12.0 * Math.Log2(bin * (double)sampleRate / size / 440.0));
            pitchClassOfBin[bin] = (((int)Math.Round(midi) % 12) + 12) % 12;
        }

        double[] frameChroma = new double[12];
        for (long offset = from; offset < to; offset += hop)
        {
            for (int index = 0; index < size; index++)
            {
                long position = offset + index;
                real[index] = position < to ? mono[position] * window[index] : 0f;
                imaginary[index] = 0f;
            }

            fft.Transform(real, imaginary, inverse: false);
            Array.Clear(frameChroma);
            double frameSum = 0.0;
            for (int bin = lowBin; bin <= highBin; bin++)
            {
                double magnitude = Math.Sqrt((real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin]));
                frameChroma[pitchClassOfBin[bin]] += magnitude;
                frameSum += magnitude;
            }

            if (frameSum > 1e-6)
            {
                for (int pitchClass = 0; pitchClass < 12; pitchClass++)
                {
                    total[pitchClass] += frameChroma[pitchClass] / frameSum;
                }
            }
        }

        double sum = total.Sum();
        if (sum > 0.0)
        {
            for (int pitchClass = 0; pitchClass < 12; pitchClass++)
            {
                total[pitchClass] /= sum;
            }
        }

        return total;
    }

    /// <summary>Pegel in dB (Effektivwert) eines Ausschnitts; −120 bei Stille.</summary>
    public static double RmsDecibels(float[] samples, long start = 0, long end = 0)
    {
        ArgumentNullException.ThrowIfNull(samples);
        long to = end <= 0 ? samples.Length : Math.Min(end, samples.Length);
        long from = Math.Clamp(start, 0, to);
        double sum = 0.0;
        for (long index = from; index < to; index++)
        {
            sum += samples[index] * samples[index];
        }

        double meanSquare = sum / Math.Max(1, to - from);
        return meanSquare <= 1e-12 ? -120.0 : 10.0 * Math.Log10(meanSquare);
    }

    /// <summary>Pearson-Korrelation zweier gleich langer Folgen.</summary>
    internal static double Correlation(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        double meanFirst = 0.0, meanSecond = 0.0;
        for (int index = 0; index < first.Length; index++)
        {
            meanFirst += first[index];
            meanSecond += second[index];
        }

        meanFirst /= first.Length;
        meanSecond /= second.Length;
        double product = 0.0, squareFirst = 0.0, squareSecond = 0.0;
        for (int index = 0; index < first.Length; index++)
        {
            double a = first[index] - meanFirst, b = second[index] - meanSecond;
            product += a * b;
            squareFirst += a * a;
            squareSecond += b * b;
        }

        return squareFirst <= 1e-18 || squareSecond <= 1e-18 ? 0.0 : product / Math.Sqrt(squareFirst * squareSecond);
    }

    private static float[] Hann(int size)
    {
        float[] window = new float[size];
        for (int index = 0; index < size; index++)
        {
            window[index] = (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / size)));
        }

        return window;
    }

    // Zieht den gleitenden Mittelwert ab und schneidet negative Werte ab (betont Einsätze gegen Dauerklang).
    private static void RemoveLocalMean(float[] values, int halfWidth)
    {
        if (values.Length == 0)
        {
            return;
        }

        halfWidth = Math.Max(1, halfWidth);
        double[] prefix = new double[values.Length + 1];
        for (int index = 0; index < values.Length; index++)
        {
            prefix[index + 1] = prefix[index] + values[index];
        }

        float[] result = new float[values.Length];
        for (int index = 0; index < values.Length; index++)
        {
            int from = Math.Max(0, index - halfWidth), to = Math.Min(values.Length, index + halfWidth + 1);
            double mean = (prefix[to] - prefix[from]) / (to - from);
            result[index] = (float)Math.Max(0.0, values[index] - mean);
        }

        Array.Copy(result, values, values.Length);
    }
}
