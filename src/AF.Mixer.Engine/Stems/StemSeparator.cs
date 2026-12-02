using AF.Mixer.Engine.Audio;

namespace AF.Mixer.Engine.Stems;

/// <summary>Ein Modell, das einen Abschnitt in vier Stems trennt (ONNX im Helfer-Prozess, in Tests ein Ersatz).</summary>
public interface IStemModel
{
    /// <summary>
    /// Trennt einen Abschnitt. <paramref name="input"/> = links, dann rechts (je <see cref="StemModelInfo.SegmentLength"/>
    /// Samples, 44,1 kHz); <paramref name="output"/> = vier Stems in der Reihenfolge drums, bass, other, vocals, je links
    /// und rechts.
    /// </summary>
    void Separate(ReadOnlySpan<float> input, Span<float> output);
}

/// <summary>Fortschritt einer Trennung.</summary>
/// <param name="Segment">Fertige Abschnitte.</param>
/// <param name="SegmentCount">Alle Abschnitte.</param>
/// <param name="ReadyFrames">Bis hierhin (Samples bei 44,1 kHz) sind die Stems endgültig.</param>
public readonly record struct StemProgress(int Segment, int SegmentCount, long ReadyFrames)
{
    /// <summary>Anteil 0 … 1.</summary>
    public double Fraction => SegmentCount <= 0 ? 0.0 : (double)Segment / SegmentCount;
}

/// <summary>Die vier Stems eines Songs (je links und rechts).</summary>
/// <param name="Drums">Drums.</param>
/// <param name="Bass">Bass.</param>
/// <param name="Other">Melodie und Harmonie.</param>
/// <param name="Vocals">Gesang.</param>
/// <param name="SampleRate">Abtastrate.</param>
public sealed record StemSet(AudioSource Drums, AudioSource Bass, AudioSource Other, AudioSource Vocals, double SampleRate)
{
    /// <summary>Stems in der Reihenfolge der Dateinamen vocals, other, bass, drums (wie <see cref="Dsp.Instruments.Sampler.SamplerStem"/>).</summary>
    public IReadOnlyList<AudioSource> InSamplerOrder => [Vocals, Other, Bass, Drums];

    /// <summary>Auf eine andere Abtastrate und Länge gebracht (Stems in der Abtastrate des Songs).</summary>
    public StemSet ResampledTo(double sampleRate, int frameCount)
    {
        if (Math.Abs(sampleRate - SampleRate) < 0.5 && Drums.FrameCount == frameCount)
        {
            return this;
        }

        AudioSource Convert(AudioSource source)
        {
            AudioSource resampled = Math.Abs(sampleRate - SampleRate) < 0.5 ? source : AudioProcessing.Resample(source, sampleRate);
            float[] left = new float[frameCount], right = new float[frameCount];
            Array.Copy(resampled.Left, left, Math.Min(frameCount, resampled.FrameCount));
            Array.Copy(resampled.Right, right, Math.Min(frameCount, resampled.FrameCount));
            return new AudioSource(left, right, sampleRate);
        }

        return new StemSet(Convert(Drums), Convert(Bass), Convert(Other), Convert(Vocals), sampleRate);
    }
}

/// <summary>
/// Trennt einen Song mit einem Modell in Abschnitten von 7,8 s mit einem Viertel Überlappung und dreieckigen
/// Gewichten (wie Demucs), normalisiert wie Demucs (Mittelwert und Streuung der Mono-Summe) und rechnet auf die
/// Abtastrate des Songs zurück. Außerhalb des Audio-Threads; kann abgebrochen werden.
/// </summary>
public static class StemSeparator
{
    /// <summary>Überlappung der Abschnitte.</summary>
    public const double Overlap = 0.25;

    /// <summary>Trennt einen Song.</summary>
    /// <param name="song">Song in beliebiger Abtastrate.</param>
    /// <param name="model">Modell.</param>
    /// <param name="progress">Fortschritt (auch, welche Stelle schon endgültig ist).</param>
    /// <param name="partialSink">Bekommt nach jedem Abschnitt den neu fertigen Teil (44,1 kHz): Anfang, dann je Stem links/rechts.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    public static StemSet Separate(AudioSource song, IStemModel model, IProgress<StemProgress>? progress = null, Action<long, float[][]>? partialSink = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(song);
        ArgumentNullException.ThrowIfNull(model);
        AudioSource input = Math.Abs(song.SampleRate - StemModelInfo.SampleRate) < 0.5 ? song : AudioProcessing.Resample(song, StemModelInfo.SampleRate);
        int length = input.FrameCount;
        int segment = StemModelInfo.SegmentLength;
        int stride = (int)(segment * (1.0 - Overlap));

        // Normalisieren wie Demucs: Mittelwert und Streuung der Mono-Summe.
        double sum = 0.0, square = 0.0;
        for (int index = 0; index < length; index++)
        {
            double mono = 0.5 * (input.Left[index] + input.Right[index]);
            sum += mono;
            square += mono * mono;
        }

        double mean = length > 0 ? sum / length : 0.0;
        double deviation = length > 1 ? Math.Sqrt(Math.Max(1e-12, (square / length) - (mean * mean))) : 1.0;
        deviation = Math.Max(deviation, 1e-4);

        float[][] output = new float[8][];
        for (int channel = 0; channel < 8; channel++)
        {
            output[channel] = new float[length];
        }

        double[] weightSum = new double[length];
        float[] weights = TriangleWeights(segment);
        float[] chunkInput = new float[2 * segment];
        float[] chunkOutput = new float[8 * segment];
        int segmentCount = Math.Max(1, (int)Math.Ceiling(Math.Max(0, length - segment) / (double)stride) + 1);
        long published = 0;
        for (int segmentIndex = 0; segmentIndex < segmentCount; segmentIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int offset = segmentIndex * stride;
            int count = Math.Max(0, Math.Min(segment, length - offset));
            Array.Clear(chunkInput);
            for (int index = 0; index < count; index++)
            {
                chunkInput[index] = (float)((input.Left[offset + index] - mean) / deviation);
                chunkInput[segment + index] = (float)((input.Right[offset + index] - mean) / deviation);
            }

            model.Separate(chunkInput, chunkOutput);
            for (int index = 0; index < count; index++)
            {
                float weight = weights[index];
                weightSum[offset + index] += weight;
                for (int channel = 0; channel < 8; channel++)
                {
                    output[channel][offset + index] += chunkOutput[(channel * segment) + index] * weight;
                }
            }

            // Bis zum Anfang des nächsten Abschnitts ist alles endgültig.
            long ready = segmentIndex == segmentCount - 1 ? length : Math.Min(length, offset + stride);
            if (partialSink is not null && ready > published)
            {
                partialSink(published, Finalize(output, weightSum, published, ready, mean, deviation));
            }

            published = ready;
            progress?.Report(new StemProgress(segmentIndex + 1, segmentCount, ready));
        }

        float[][] result = Finalize(output, weightSum, 0, length, mean, deviation);
        double rate = song.SampleRate;
        AudioSource Stem(int stem)
        {
            AudioSource source = new(result[2 * stem], result[(2 * stem) + 1], StemModelInfo.SampleRate);
            if (Math.Abs(rate - StemModelInfo.SampleRate) < 0.5)
            {
                return source;
            }

            AudioSource resampled = AudioProcessing.Resample(source, rate);
            return Trim(resampled, song.FrameCount);
        }

        return new StemSet(Stem(0), Stem(1), Stem(2), Stem(3), rate);
    }

    // Gewichtete Summe → Mittel; dann wie Demucs zurück: × Streuung + Mittelwert.
    private static float[][] Finalize(float[][] output, double[] weightSum, long from, long to, double mean, double deviation)
    {
        int count = (int)(to - from);
        float[][] part = new float[8][];
        for (int channel = 0; channel < 8; channel++)
        {
            part[channel] = new float[count];
            for (int index = 0; index < count; index++)
            {
                long position = from + index;
                double weight = weightSum[position];
                part[channel][index] = weight > 0.0 ? (float)((output[channel][position] / weight * deviation) + mean) : 0f;
            }
        }

        return part;
    }

    private static float[] TriangleWeights(int segment)
    {
        float[] weights = new float[segment];
        int half = segment / 2;
        for (int index = 0; index < segment; index++)
        {
            weights[index] = index < half ? index + 1 : segment - index;
        }

        float largest = weights.Max();
        for (int index = 0; index < segment; index++)
        {
            weights[index] /= largest;
        }

        return weights;
    }

    private static AudioSource Trim(AudioSource source, int length)
    {
        if (source.FrameCount == length)
        {
            return source;
        }

        float[] left = new float[length], right = new float[length];
        Array.Copy(source.Left, left, Math.Min(length, source.FrameCount));
        Array.Copy(source.Right, right, Math.Min(length, source.FrameCount));
        return new AudioSource(left, right, source.SampleRate);
    }
}
