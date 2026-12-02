using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Bausteine zum Berechnen von Wellen: aus Obertönen (additiv, per inverser FFT) oder aus einer Formel über eine
/// Periode (achtfach überabgetastet, dann auf die Obertöne der Wellenlänge begrenzt – so entstehen auch aus Sprüngen
/// saubere Wellen).
/// </summary>
public static class WavetableSynthesis
{
    private const int TimeDomainOversampling = 8;
    private static readonly Lazy<ComplexFft> s_oversampledFft = new(() => new ComplexFft(Wavetable.FrameSize * TimeDomainOversampling));

    /// <summary>Höchster nutzbarer Oberton einer Welle.</summary>
    public const int HighestHarmonic = (Wavetable.FrameSize / 2) - 1;

    /// <summary>
    /// Welle aus Obertönen: x(t) = Σ a(h)·sin(2π·h·t + φ(h)) für h = 1 … <paramref name="harmonicCount"/>.
    /// </summary>
    /// <param name="harmonicCount">Höchster Oberton (bis 1023).</param>
    /// <param name="amplitude">Amplitude je Oberton.</param>
    /// <param name="phase">Phase je Oberton (Bogenmaß); null = 0.</param>
    public static float[] FromHarmonics(int harmonicCount, Func<int, double> amplitude, Func<int, double>? phase = null)
    {
        ArgumentNullException.ThrowIfNull(amplitude);
        int size = Wavetable.FrameSize;
        float[] real = new float[size];
        float[] imaginary = new float[size];
        int count = Math.Clamp(harmonicCount, 1, HighestHarmonic);
        for (int harmonic = 1; harmonic <= count; harmonic++)
        {
            double magnitude = amplitude(harmonic);
            if (magnitude == 0.0 || !double.IsFinite(magnitude))
            {
                continue;
            }

            double angle = (phase?.Invoke(harmonic) ?? 0.0) - (Math.PI / 2.0);
            double scaled = magnitude * size / 2.0;
            real[harmonic] = (float)(scaled * Math.Cos(angle));
            imaginary[harmonic] = (float)(scaled * Math.Sin(angle));
            real[size - harmonic] = real[harmonic];
            imaginary[size - harmonic] = -imaginary[harmonic];
        }

        Wavetable.SharedFft().Transform(real, imaginary, inverse: true);
        float[] frame = new float[size];
        for (int index = 0; index < size; index++)
        {
            frame[index] = real[index] / size;
        }

        return frame;
    }

    /// <summary>
    /// Welle aus einer Formel über eine Periode (Phase 0 … 1 → Wert), bandbegrenzt auf die Obertöne der Wellenlänge.
    /// </summary>
    public static float[] FromFunction(Func<double, double> shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        int size = Wavetable.FrameSize * TimeDomainOversampling;
        float[] real = new float[size];
        float[] imaginary = new float[size];
        for (int index = 0; index < size; index++)
        {
            double value = shape((double)index / size);
            real[index] = double.IsFinite(value) ? (float)value : 0f;
        }

        s_oversampledFft.Value.Transform(real, imaginary, inverse: false);
        double[] magnitudes = new double[HighestHarmonic + 1];
        double[] phases = new double[HighestHarmonic + 1];
        for (int harmonic = 1; harmonic <= HighestHarmonic; harmonic++)
        {
            double re = real[harmonic];
            double im = imaginary[harmonic];
            magnitudes[harmonic] = 2.0 * Math.Sqrt((re * re) + (im * im)) / size;
            phases[harmonic] = Math.Atan2(im, re) + (Math.PI / 2.0);
        }

        return FromHarmonics(HighestHarmonic, harmonic => magnitudes[harmonic], harmonic => phases[harmonic]);
    }

    /// <summary>Überblendet zwei Wellen (0 = erste, 1 = zweite).</summary>
    public static float[] Blend(float[] first, float[] second, double amount)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        float weight = (float)Math.Clamp(amount, 0.0, 1.0);
        float[] result = new float[Wavetable.FrameSize];
        for (int index = 0; index < result.Length; index++)
        {
            result[index] = first[index] + ((second[index] - first[index]) * weight);
        }

        return result;
    }

    /// <summary>Folge von Wellen, die eine Reihe von Stützwellen gleichmäßig durchläuft.</summary>
    public static float[][] Morph(int frameCount, IReadOnlyList<float[]> keyFrames)
    {
        ArgumentNullException.ThrowIfNull(keyFrames);
        int count = Math.Clamp(frameCount, 1, Wavetable.MaximumFrameCount);
        float[][] frames = new float[count][];
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            double position = count == 1 ? 0.0 : (double)frameIndex / (count - 1) * (keyFrames.Count - 1);
            int first = Math.Min((int)Math.Floor(position), keyFrames.Count - 1);
            int second = Math.Min(first + 1, keyFrames.Count - 1);
            frames[frameIndex] = Blend(keyFrames[first], keyFrames[second], position - first);
        }

        return frames;
    }

    /// <summary>Folge von Wellen aus einer Formel je Position 0 … 1.</summary>
    public static float[][] Sequence(int frameCount, Func<double, float[]> frameAt)
    {
        ArgumentNullException.ThrowIfNull(frameAt);
        int count = Math.Clamp(frameCount, 1, Wavetable.MaximumFrameCount);
        float[][] frames = new float[count][];
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            frames[frameIndex] = frameAt(count == 1 ? 0.0 : (double)frameIndex / (count - 1));
        }

        return frames;
    }
}
