namespace AF.Mixer.Dsp;

/// <summary>
/// Halbband-Tiefpass mit Halbierung der Abtastrate (gefensterter Sinc, Kaiser-Fenster). Jeder zweite Koeffizient ist
/// null, gerechnet werden nur die übrigen. Mehrere Stufen hintereinander ergeben 4- oder 8-fache Dezimierung.
/// </summary>
public sealed class HalfBandDecimator
{
    private readonly int _tapCount;
    private readonly int[] _nonZeroTaps;
    private readonly double[] _nonZeroCoefficients;
    private readonly double[] _history;
    private int _writeIndex;

    /// <summary>Erzeugt den Dezimierer.</summary>
    /// <param name="tapCount">Ungerade Filterlänge (mehr = steilere Flanke, mehr Latenz).</param>
    /// <param name="kaiserBeta">Fensterparameter (8 ≈ 80 dB, 9 ≈ 90 dB Sperrdämpfung).</param>
    public HalfBandDecimator(int tapCount, double kaiserBeta)
    {
        if (tapCount < 3 || tapCount % 2 == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tapCount), "The tap count must be odd and at least 3.");
        }

        _tapCount = tapCount;
        double[] coefficients = CreateCoefficients(tapCount, kaiserBeta);
        _nonZeroTaps = [.. Enumerable.Range(0, tapCount).Where(tapIndex => coefficients[tapIndex] != 0.0)];
        _nonZeroCoefficients = [.. _nonZeroTaps.Select(tapIndex => coefficients[tapIndex])];
        _history = new double[tapCount * 2];
    }

    /// <summary>Verzögerung in Samples der Eingangsrate.</summary>
    public int LatencyInInputSamples => (_tapCount - 1) / 2;

    /// <summary>Löscht den inneren Zustand.</summary>
    public void Reset()
    {
        Array.Clear(_history);
        _writeIndex = 0;
    }

    /// <summary>Nimmt zwei Eingangssamples und liefert ein Ausgangssample.</summary>
    public double Process(double first, double second)
    {
        Push(first);
        Push(second);
        double sum = 0.0;
        int newestIndex = _writeIndex - 1 + _tapCount;
        for (int index = 0; index < _nonZeroTaps.Length; index++)
        {
            sum += _nonZeroCoefficients[index] * _history[newestIndex - _nonZeroTaps[index]];
        }

        return sum;
    }

    private void Push(double value)
    {
        // Doppelt gespeichert, damit das Fenster ohne Modulo gelesen werden kann.
        _history[_writeIndex] = value;
        _history[_writeIndex + _tapCount] = value;
        _writeIndex = (_writeIndex + 1) % _tapCount;
    }

    private static double[] CreateCoefficients(int tapCount, double kaiserBeta)
    {
        double[] coefficients = new double[tapCount];
        int center = tapCount / 2;
        double windowNormalization = BesselI0(kaiserBeta);
        double sum = 0.0;
        for (int tapIndex = 0; tapIndex < tapCount; tapIndex++)
        {
            int offset = tapIndex - center;
            double sinc = offset == 0 ? 0.5 : offset % 2 == 0 ? 0.0 : Math.Sin(Math.PI * offset / 2.0) / (Math.PI * offset);
            double ratio = (double)offset / center;
            double window = BesselI0(kaiserBeta * Math.Sqrt(Math.Max(0.0, 1.0 - (ratio * ratio)))) / windowNormalization;
            coefficients[tapIndex] = sinc * window;
            sum += coefficients[tapIndex];
        }

        for (int tapIndex = 0; tapIndex < tapCount; tapIndex++)
        {
            coefficients[tapIndex] /= sum;
        }

        return coefficients;
    }

    // Modifizierte Bessel-Funktion erster Art, Ordnung 0 (Reihenentwicklung).
    private static double BesselI0(double value)
    {
        double sum = 1.0;
        double term = 1.0;
        double halfValue = value / 2.0;
        for (int index = 1; index < 50; index++)
        {
            term *= halfValue / index;
            double squared = term * term;
            sum += squared;
            if (squared < sum * 1e-17)
            {
                break;
            }
        }

        return sum;
    }
}
