using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Eine Wavetable von AF Wave: bis zu 256 Wellen zu je 2048 Werten. Für die Wiedergabe entstehen je Welle
/// bandbegrenzte Stufen im Abstand einer halben Oktave (per FFT: Obertöne über der Grenze werden entfernt), damit
/// hohe Töne keine Spiegeltöne erzeugen. Die Stufen werden einmal außerhalb des Echtzeit-Threads berechnet
/// (<see cref="EnsureBandLimited"/>) und danach nur noch gelesen.
/// </summary>
public sealed class Wavetable
{
    /// <summary>Werte je Welle.</summary>
    public const int FrameSize = 2048;

    /// <summary>Höchste Zahl der Wellen.</summary>
    public const int MaximumFrameCount = 256;

    /// <summary>Anzahl der bandbegrenzten Stufen (halbe Oktaven von 1023 Obertönen bis zum Grundton).</summary>
    public const int LevelCount = 21;

    /// <summary>Werte einer Stufe samt Schutzwert am Ende (für die lineare Interpolation).</summary>
    internal const int LevelStride = FrameSize + 1;

    private const int HighestHarmonic = (FrameSize / 2) - 1;
    private static readonly Lazy<ComplexFft> s_fft = new(() => new ComplexFft(FrameSize));

    private readonly float[][] _frames;
    private readonly Lock _gate = new();
    private float[][]? _levels;
    private float[][]? _spectra;

    /// <summary>Legt eine Tabelle an; jede Welle wird gleichanteilfrei gemacht, die ganze Tabelle auf Spitze 1 gebracht.</summary>
    /// <param name="identifier">Kennung (Werkstabelle „analog.basic“ oder „user:…“).</param>
    /// <param name="frames">Wellen zu je <see cref="FrameSize"/> Werten (mindestens eine).</param>
    /// <param name="normalize">Gleichanteil entfernen und auf Spitze 1 bringen.</param>
    public Wavetable(string identifier, IReadOnlyList<float[]> frames, bool normalize = true)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0)
        {
            throw new ArgumentException("A wavetable needs at least one frame.", nameof(frames));
        }

        Identifier = identifier ?? string.Empty;
        int count = Math.Min(frames.Count, MaximumFrameCount);
        _frames = new float[count][];
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            float[] source = frames[frameIndex];
            if (source.Length != FrameSize)
            {
                throw new ArgumentException("Every frame must have " + FrameSize.ToString(CultureInfo.InvariantCulture) + " values.", nameof(frames));
            }

            _frames[frameIndex] = (float[])source.Clone();
        }

        if (normalize)
        {
            Normalize(_frames);
        }
    }

    /// <summary>Kennung.</summary>
    public string Identifier { get; }

    /// <summary>Zahl der Wellen.</summary>
    public int FrameCount => _frames.Length;

    /// <summary>Die bandbegrenzten Stufen sind berechnet.</summary>
    public bool IsBandLimited => Volatile.Read(ref _levels) is not null;

    /// <summary>Höchster Oberton einer Stufe (Stufe 0: 1023, jede weitere Stufe eine halbe Oktave weniger).</summary>
    public static int HarmonicLimit(int level)
    {
        int clamped = Math.Clamp(level, 0, LevelCount - 1);
        return Math.Clamp((int)Math.Floor((1024.0 * Math.Pow(2.0, -clamped / 2.0)) + 1e-9), 1, HighestHarmonic);
    }

    /// <summary>
    /// Stufe (mit Bruchteil) für eine Frequenz: ab dieser Stufe liegen alle Obertöne unter der halben Abtastrate.
    /// </summary>
    public static double LevelForFrequency(double frequencyHz, double sampleRate)
    {
        double ratio = Math.Max(1e-9, Math.Abs(frequencyHz)) * FrameSize / Math.Max(1.0, sampleRate);
        return 2.0 * Math.Log2(ratio);
    }

    /// <summary>Rohwerte einer Welle (gleichanteilfrei, nicht bandbegrenzt).</summary>
    public ReadOnlySpan<float> Frame(int frameIndex) => _frames[Math.Clamp(frameIndex, 0, _frames.Length - 1)];

    /// <summary>Berechnet die bandbegrenzten Stufen (einmalig; außerhalb des Echtzeit-Threads aufrufen).</summary>
    public void EnsureBandLimited()
    {
        if (Volatile.Read(ref _levels) is not null)
        {
            return;
        }

        lock (_gate)
        {
            if (_levels is not null)
            {
                return;
            }

            float[][] levels = new float[_frames.Length][];
            float[] real = new float[FrameSize];
            float[] imaginary = new float[FrameSize];
            float[] spectrumReal = new float[FrameSize];
            float[] spectrumImaginary = new float[FrameSize];
            ComplexFft fft = SharedFft();
            for (int frameIndex = 0; frameIndex < _frames.Length; frameIndex++)
            {
                _frames[frameIndex].AsSpan().CopyTo(spectrumReal);
                Array.Clear(spectrumImaginary);
                fft.Transform(spectrumReal, spectrumImaginary, inverse: false);

                float[] frameLevels = new float[LevelCount * LevelStride];
                for (int level = 0; level < LevelCount; level++)
                {
                    int limit = HarmonicLimit(level);
                    Array.Clear(real);
                    Array.Clear(imaginary);
                    for (int harmonic = 1; harmonic <= limit; harmonic++)
                    {
                        real[harmonic] = spectrumReal[harmonic];
                        imaginary[harmonic] = spectrumImaginary[harmonic];
                        real[FrameSize - harmonic] = spectrumReal[FrameSize - harmonic];
                        imaginary[FrameSize - harmonic] = spectrumImaginary[FrameSize - harmonic];
                    }

                    fft.Transform(real, imaginary, inverse: true);

                    int offset = level * LevelStride;
                    const float scale = 1f / FrameSize;
                    for (int index = 0; index < FrameSize; index++)
                    {
                        frameLevels[offset + index] = real[index] * scale;
                    }

                    frameLevels[offset + FrameSize] = frameLevels[offset];
                }

                levels[frameIndex] = frameLevels;
            }

            Volatile.Write(ref _levels, levels);
        }
    }

    /// <summary>
    /// Berechnet die Spektren aller Wellen (für Spektral-Warps; einmalig, außerhalb des Echtzeit-Threads aufrufen).
    /// Je Welle: Real- und Imaginärteil der Obertöne 0 … 1023 hintereinander.
    /// </summary>
    public void EnsureSpectra()
    {
        if (Volatile.Read(ref _spectra) is not null)
        {
            return;
        }

        lock (_gate)
        {
            if (_spectra is not null)
            {
                return;
            }

            float[][] spectra = new float[_frames.Length][];
            float[] real = new float[FrameSize];
            float[] imaginary = new float[FrameSize];
            ComplexFft fft = SharedFft();
            for (int frameIndex = 0; frameIndex < _frames.Length; frameIndex++)
            {
                _frames[frameIndex].AsSpan().CopyTo(real);
                Array.Clear(imaginary);
                fft.Transform(real, imaginary, inverse: false);
                float[] spectrum = new float[FrameSize];
                real.AsSpan(0, FrameSize / 2).CopyTo(spectrum);
                imaginary.AsSpan(0, FrameSize / 2).CopyTo(spectrum.AsSpan(FrameSize / 2));
                spectrum[0] = 0f;
                spectrum[FrameSize / 2] = 0f;
                spectra[frameIndex] = spectrum;
            }

            Volatile.Write(ref _spectra, spectra);
        }
    }

    /// <summary>Spektrum einer Welle (nach <see cref="EnsureSpectra"/>): Realteile 0 … 1023, dann Imaginärteile; sonst null.</summary>
    internal float[]? SpectrumOf(int frameIndex)
    {
        float[][]? spectra = Volatile.Read(ref _spectra);
        return spectra?[Math.Clamp(frameIndex, 0, spectra.Length - 1)];
    }

    /// <summary>
    /// Stärke der Obertöne 1 … <paramref name="count"/> einer Welle (für Anzeige und Spektral-Bearbeitung), bezogen auf
    /// eine Sinuswelle der Amplitude 1.
    /// </summary>
    public double[] HarmonicMagnitudes(int frameIndex, int count = 64)
    {
        int harmonics = Math.Clamp(count, 1, HighestHarmonic);
        float[] real = new float[FrameSize];
        float[] imaginary = new float[FrameSize];
        Frame(frameIndex).CopyTo(real);
        SharedFft().Transform(real, imaginary, inverse: false);

        double[] magnitudes = new double[harmonics];
        for (int harmonic = 1; harmonic <= harmonics; harmonic++)
        {
            magnitudes[harmonic - 1] = 2.0 * Math.Sqrt((real[harmonic] * (double)real[harmonic]) + (imaginary[harmonic] * (double)imaginary[harmonic])) / FrameSize;
        }

        return magnitudes;
    }

    /// <summary>Bandbegrenzte Stufen einer Welle (nach <see cref="EnsureBandLimited"/>); sonst null.</summary>
    internal float[]? LevelsOf(int frameIndex)
    {
        float[][]? levels = Volatile.Read(ref _levels);
        return levels?[Math.Clamp(frameIndex, 0, levels.Length - 1)];
    }

    /// <summary>FFT der Wellenlänge (nur lesende Tabellen, von mehreren Threads nutzbar).</summary>
    internal static ComplexFft SharedFft() => s_fft.Value;

    private static void Normalize(float[][] frames)
    {
        double peak = 0.0;
        foreach (float[] frame in frames)
        {
            double mean = 0.0;
            foreach (float value in frame)
            {
                mean += value;
            }

            mean /= FrameSize;
            for (int index = 0; index < FrameSize; index++)
            {
                float value = (float)(frame[index] - mean);
                frame[index] = float.IsFinite(value) ? value : 0f;
                peak = Math.Max(peak, Math.Abs(frame[index]));
            }
        }

        if (peak > 1e-9)
        {
            float scale = (float)(1.0 / peak);
            foreach (float[] frame in frames)
            {
                for (int index = 0; index < FrameSize; index++)
                {
                    frame[index] *= scale;
                }
            }
        }
    }
}
