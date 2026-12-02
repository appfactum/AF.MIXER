using System.Numerics;

namespace AF.Mixer.Dsp.Analysis;

/// <summary>
/// Betragsspektrum (FFT mit Hann-Fenster) für die Spektrum-Anzeige im EQ. Läuft im UI-Thread auf einer
/// Kopie aus <see cref="SampleTap"/>; die Arbeitsfelder werden wiederverwendet.
/// </summary>
public sealed class SpectrumAnalyzer
{
    private readonly double[] _real;
    private readonly double[] _imaginary;
    private readonly double[] _window;
    private readonly float[] _samples;

    /// <summary>Erzeugt den Analysator; <paramref name="size"/> muss eine Zweierpotenz sein.</summary>
    public SpectrumAnalyzer(int size = 4_096)
    {
        if (!BitOperations.IsPow2(size) || size < 64)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "Size must be a power of two of at least 64.");
        }

        Size = size;
        _real = new double[size];
        _imaginary = new double[size];
        _samples = new float[size];
        _window = new double[size];
        for (int sampleIndex = 0; sampleIndex < size; sampleIndex++)
        {
            _window[sampleIndex] = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * sampleIndex / (size - 1)));
        }
    }

    /// <summary>FFT-Größe.</summary>
    public int Size { get; }

    /// <summary>
    /// Liest die jüngsten Samples aus <paramref name="sampleTap"/> und liefert den Pegel in dBFS für jede
    /// der angegebenen Frequenzen (Werte zwischen zwei FFT-Fächern werden interpoliert).
    /// </summary>
    public void Analyze(SampleTap sampleTap, double sampleRate, ReadOnlySpan<double> frequenciesHz, Span<double> levelsDecibels)
    {
        sampleTap.CopyLatest(_samples);
        Analyze(_samples, sampleRate, frequenciesHz, levelsDecibels);
    }

    /// <summary>Wie oben, aber aus vorhandenen Samples (Länge = <see cref="Size"/>).</summary>
    public void Analyze(ReadOnlySpan<float> samples, double sampleRate, ReadOnlySpan<double> frequenciesHz, Span<double> levelsDecibels)
    {
        double windowGain = 0.0;
        for (int sampleIndex = 0; sampleIndex < Size; sampleIndex++)
        {
            double sampleValue = sampleIndex < samples.Length ? samples[sampleIndex] : 0.0;
            _real[sampleIndex] = sampleValue * _window[sampleIndex];
            _imaginary[sampleIndex] = 0.0;
            windowGain += _window[sampleIndex];
        }

        TransformInPlace(_real, _imaginary);
        double binWidthHz = sampleRate / Size;
        double normalization = 2.0 / windowGain;
        for (int frequencyIndex = 0; frequencyIndex < frequenciesHz.Length; frequencyIndex++)
        {
            double binPosition = Math.Clamp(frequenciesHz[frequencyIndex] / binWidthHz, 1.0, (Size / 2) - 2.0);
            int lowerBin = (int)binPosition;
            double fraction = binPosition - lowerBin;
            double lowerMagnitude = Math.Sqrt((_real[lowerBin] * _real[lowerBin]) + (_imaginary[lowerBin] * _imaginary[lowerBin]));
            double upperMagnitude = Math.Sqrt((_real[lowerBin + 1] * _real[lowerBin + 1]) + (_imaginary[lowerBin + 1] * _imaginary[lowerBin + 1]));
            double magnitude = (lowerMagnitude + ((upperMagnitude - lowerMagnitude) * fraction)) * normalization;
            levelsDecibels[frequencyIndex] = magnitude <= 1e-9 ? -180.0 : 20.0 * Math.Log10(magnitude);
        }
    }

    /// <summary>
    /// Rechnet das Spektrum der Samples (Länge = <see cref="Size"/>, kürzere werden mit Stille aufgefüllt) und hält es für
    /// <see cref="ReadBands"/> bereit – eine Transformation für mehrere Auswertungen.
    /// </summary>
    public void Transform(ReadOnlySpan<float> samples)
    {
        double windowGain = 0.0;
        for (int sampleIndex = 0; sampleIndex < Size; sampleIndex++)
        {
            double sampleValue = sampleIndex < samples.Length ? samples[sampleIndex] : 0.0;
            _real[sampleIndex] = sampleValue * _window[sampleIndex];
            _imaginary[sampleIndex] = 0.0;
            windowGain += _window[sampleIndex];
        }

        TransformInPlace(_real, _imaginary);
        _normalization = 2.0 / windowGain;
    }

    private double _normalization = 1.0;

    /// <summary>
    /// Pegel in dBFS je Band aus dem zuletzt mit <see cref="Transform"/> gerechneten Spektrum: der größte Betrag aller
    /// FFT-Fächer zwischen zwei Grenzen (<paramref name="edgesHz"/> hat ein Element mehr als die Bänder). Schmale Bänder
    /// ohne eigenes Fach lesen den interpolierten Wert in ihrer Mitte – so geht kein schmaler Ton zwischen Messpunkten verloren.
    /// </summary>
    public void ReadBands(double sampleRate, ReadOnlySpan<double> edgesHz, Span<double> levelsDecibels)
    {
        double binWidthHz = sampleRate / Size;
        int lastBin = (Size / 2) - 2;
        for (int band = 0; band < levelsDecibels.Length && band + 1 < edgesHz.Length; band++)
        {
            double lowerPosition = Math.Clamp(edgesHz[band] / binWidthHz, 1.0, lastBin);
            double upperPosition = Math.Clamp(edgesHz[band + 1] / binWidthHz, 1.0, lastBin);
            double centerPosition = 0.5 * (lowerPosition + upperPosition);
            int centerBin = (int)centerPosition;
            double fraction = centerPosition - centerBin;
            double magnitude = Magnitude(centerBin) + ((Magnitude(centerBin + 1) - Magnitude(centerBin)) * fraction);
            for (int bin = (int)Math.Ceiling(lowerPosition); bin <= (int)Math.Floor(upperPosition); bin++)
            {
                magnitude = Math.Max(magnitude, Magnitude(bin));
            }

            magnitude *= _normalization;
            levelsDecibels[band] = magnitude <= 1e-9 ? -180.0 : 20.0 * Math.Log10(magnitude);
        }
    }

    private double Magnitude(int bin) => Math.Sqrt((_real[bin] * _real[bin]) + (_imaginary[bin] * _imaginary[bin]));

    /// <summary>Iterative Radix-2-FFT (Cooley-Tukey), in place.</summary>
    public static void TransformInPlace(Span<double> real, Span<double> imaginary)
    {
        int size = real.Length;
        for (int index = 1, reversed = 0; index < size; index++)
        {
            int bit = size >> 1;
            for (; (reversed & bit) != 0; bit >>= 1)
            {
                reversed ^= bit;
            }

            reversed ^= bit;
            if (index < reversed)
            {
                (real[index], real[reversed]) = (real[reversed], real[index]);
                (imaginary[index], imaginary[reversed]) = (imaginary[reversed], imaginary[index]);
            }
        }

        for (int segmentLength = 2; segmentLength <= size; segmentLength <<= 1)
        {
            double angle = -2.0 * Math.PI / segmentLength;
            double stepReal = Math.Cos(angle);
            double stepImaginary = Math.Sin(angle);
            for (int segmentStart = 0; segmentStart < size; segmentStart += segmentLength)
            {
                double twiddleReal = 1.0;
                double twiddleImaginary = 0.0;
                int halfLength = segmentLength / 2;
                for (int offset = 0; offset < halfLength; offset++)
                {
                    int evenIndex = segmentStart + offset;
                    int oddIndex = evenIndex + halfLength;
                    double oddReal = (real[oddIndex] * twiddleReal) - (imaginary[oddIndex] * twiddleImaginary);
                    double oddImaginary = (real[oddIndex] * twiddleImaginary) + (imaginary[oddIndex] * twiddleReal);
                    real[oddIndex] = real[evenIndex] - oddReal;
                    imaginary[oddIndex] = imaginary[evenIndex] - oddImaginary;
                    real[evenIndex] += oddReal;
                    imaginary[evenIndex] += oddImaginary;
                    double nextTwiddleReal = (twiddleReal * stepReal) - (twiddleImaginary * stepImaginary);
                    twiddleImaginary = (twiddleReal * stepImaginary) + (twiddleImaginary * stepReal);
                    twiddleReal = nextTwiddleReal;
                }
            }
        }
    }
}
