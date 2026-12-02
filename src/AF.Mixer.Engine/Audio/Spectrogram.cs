using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Spektrum einer Aufnahme über die Zeit, für die Spektrum-Ansicht des Audio-Editors: je Zeitschritt eine Spalte, je
/// Tonhöhenband eine Zeile (unten tief, logarithmisch – jede Oktave gleich hoch), Werte 0 (−90 dB) … 255 (0 dB).
/// </summary>
public sealed class Spectrogram
{
    /// <summary>Tiefste dargestellte Frequenz.</summary>
    public const double MinimumHertz = 40.0;

    /// <summary>Anzahl der Zeilen (Tonhöhenbänder).</summary>
    public const int Rows = 128;

    private const int FrameSize = 2048;
    private const int HopSize = 512;
    private readonly byte[] _values;

    private Spectrogram(byte[] values, int columns, double secondsPerColumn, double maximumHertz)
    {
        _values = values;
        Columns = columns;
        SecondsPerColumn = secondsPerColumn;
        MaximumHertz = maximumHertz;
    }

    /// <summary>Anzahl der Spalten (Zeitschritte).</summary>
    public int Columns { get; }

    /// <summary>Dauer eines Zeitschritts.</summary>
    public double SecondsPerColumn { get; }

    /// <summary>Höchste dargestellte Frequenz.</summary>
    public double MaximumHertz { get; }

    /// <summary>Wert an einer Stelle (0 … 255); außerhalb 0.</summary>
    /// <param name="column">Spalte.</param>
    /// <param name="row">Zeile, 0 = tiefstes Band.</param>
    public byte ValueAt(int column, int row)
        => column < 0 || column >= Columns || row < 0 || row >= Rows ? (byte)0 : _values[(column * Rows) + row];

    /// <summary>Frequenz in der Mitte einer Zeile (auch Bruchteile von Zeilen).</summary>
    /// <param name="row">Zeile.</param>
    public double HertzOfRow(double row) => MinimumHertz * Math.Pow(MaximumHertz / MinimumHertz, Math.Clamp(row, 0.0, Rows) / Rows);

    /// <summary>Zeile zu einer Frequenz (auch Bruchteile).</summary>
    /// <param name="hertz">Frequenz.</param>
    public double RowOfHertz(double hertz)
        => Rows * Math.Log(Math.Clamp(hertz, MinimumHertz, MaximumHertz) / MinimumHertz) / Math.Log(MaximumHertz / MinimumHertz);

    /// <summary>Berechnet das Spektrum einer Aufnahme.</summary>
    /// <param name="source">Aufnahme.</param>
    public static Spectrogram Compute(AudioSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double rate = source.SampleRate;
        double maximumHertz = Math.Min(18_000.0, rate / 2.0);
        int columns = Math.Max(0, ((source.FrameCount - FrameSize) / HopSize) + 1);
        byte[] values = new byte[columns * Rows];
        if (columns == 0)
        {
            return new Spectrogram(values, 0, HopSize / rate, maximumHertz);
        }

        // Je Zeile: von welchem bis zu welchem Band der Transformation.
        double binHertz = rate / FrameSize;
        double ratio = maximumHertz / MinimumHertz;
        (int From, int To)[] bands = new (int, int)[Rows];
        for (int row = 0; row < Rows; row++)
        {
            double low = MinimumHertz * Math.Pow(ratio, row / (double)Rows);
            double high = MinimumHertz * Math.Pow(ratio, (row + 1) / (double)Rows);
            int from = Math.Clamp((int)Math.Round(low / binHertz), 1, FrameSize / 2);
            int to = Math.Clamp((int)Math.Round(high / binHertz), from, FrameSize / 2);
            bands[row] = (from, to);
        }

        float[] window = new float[FrameSize];
        for (int index = 0; index < FrameSize; index++)
        {
            window[index] = (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / FrameSize)));
        }

        ComplexFft fft = new(FrameSize);
        float[] real = new float[FrameSize];
        float[] imaginary = new float[FrameSize];
        // Ein Sinus mit voller Aussteuerung ergibt 0 dB.
        float scale = 4f / FrameSize;
        for (int column = 0; column < columns; column++)
        {
            int start = column * HopSize;
            for (int index = 0; index < FrameSize; index++)
            {
                real[index] = (source.Left[start + index] + source.Right[start + index]) * 0.5f * window[index];
                imaginary[index] = 0f;
            }

            fft.Transform(real, imaginary, inverse: false);
            for (int row = 0; row < Rows; row++)
            {
                float strongest = 0f;
                for (int bin = bands[row].From; bin <= bands[row].To; bin++)
                {
                    strongest = Math.Max(strongest, (real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin]));
                }

                double decibels = 10.0 * Math.Log10(Math.Max(1e-12, strongest * scale * scale));
                values[(column * Rows) + row] = (byte)Math.Clamp(Math.Round((decibels + 90.0) / 90.0 * 255.0), 0.0, 255.0);
            }
        }

        return new Spectrogram(values, columns, HopSize / rate, maximumHertz);
    }
}
