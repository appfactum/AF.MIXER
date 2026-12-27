using System.Numerics;

namespace AF.Mixer.Dsp.Vocoder;

/// <summary>
/// Verfolgt die Tonhöhe einer einstimmigen Stimme in Echtzeit (60 bis 1000 Hz): normierte Autokorrelation nach
/// McLeod auf etwa 12 kHz, alle 128 Werte, mit Median über drei Messungen gegen Oktavsprünge. Allokiert nichts.
/// </summary>
public sealed class VoicePitchTracker
{
    private const int WindowLength = 384;
    private const int HopLength = 128;
    private const int MaximumLag = 200;
    private const int HistoryLength = WindowLength + MaximumLag;
    private const double MinimumClarity = 0.72;

    private readonly float[] _history = new float[HistoryLength + HopLength];
    private readonly double[] _similarity = new double[MaximumLag + 2];
    private readonly double[] _recent = new double[3];
    private int _decimation = 4;
    private double _reducedRate = 12_000.0;
    private double _lowPass;
    private double _firstState;
    private double _secondState;
    private double _sum;
    private int _sumCount;
    private int _filled;
    private int _recentCount;

    /// <summary>Tonhöhe als MIDI-Note mit Nachkommastellen; bleibt stehen, solange kein Ton erkannt wird. NaN = noch keiner.</summary>
    public double Note { get; private set; } = double.NaN;

    /// <summary>Gerade ist ein Ton zu hören.</summary>
    public bool IsVoiced { get; private set; }

    /// <summary>Bereitet die Erkennung vor.</summary>
    public void Prepare(double sampleRate)
    {
        _decimation = Math.Max(1, (int)Math.Round(sampleRate / 12_000.0));
        _reducedRate = sampleRate / _decimation;
        _lowPass = 1.0 - Math.Exp(-2.0 * Math.PI * 1_100.0 / sampleRate);
        Reset();
    }

    /// <summary>Löscht den Verlauf.</summary>
    public void Reset()
    {
        Array.Clear(_history);
        _firstState = _secondState = _sum = 0.0;
        _sumCount = _filled = _recentCount = 0;
        Note = double.NaN;
        IsVoiced = false;
    }

    /// <summary>Nimmt einen Abschnitt der Stimme auf.</summary>
    public void Process(ReadOnlySpan<float> voice)
    {
        foreach (float sample in voice)
        {
            _firstState += _lowPass * (sample - _firstState);
            _secondState += _lowPass * (_firstState - _secondState);
            _sum += _secondState;
            if (++_sumCount < _decimation)
            {
                continue;
            }

            _history[HistoryLength + _filled] = (float)(_sum / _decimation);
            _sum = 0.0;
            _sumCount = 0;
            if (++_filled == HopLength)
            {
                Array.Copy(_history, HopLength, _history, 0, HistoryLength);
                _filled = 0;
                measure();
            }
        }
    }

    private void measure()
    {
        ReadOnlySpan<float> window = _history.AsSpan(MaximumLag, WindowLength);
        double energy = dot(window, window);
        if (energy < WindowLength * 1e-7)
        {
            IsVoiced = false;
            _recentCount = 0;
            return;
        }

        int minimumLag = Math.Max(4, (int)(_reducedRate / 1_000.0));
        int maximumLag = Math.Min(MaximumLag, (int)(_reducedRate / 60.0));
        double shiftedEnergy = dot(_history.AsSpan(MaximumLag - minimumLag + 1, WindowLength), _history.AsSpan(MaximumLag - minimumLag + 1, WindowLength));
        double highest = 0.0;
        for (int lag = minimumLag - 1; lag <= maximumLag; lag++)
        {
            int start = MaximumLag - lag;
            ReadOnlySpan<float> shifted = _history.AsSpan(start, WindowLength);
            double value = 2.0 * dot(window, shifted) / (energy + shiftedEnergy + 1e-12);
            _similarity[lag] = value;
            highest = Math.Max(highest, value);

            // Energie des Fensters für die nächste Verschiebung: vorn eins dazu, hinten eins weg.
            if (start > 0)
            {
                double entering = _history[start - 1];
                double leaving = _history[start + WindowLength - 1];
                shiftedEnergy = Math.Max(0.0, shiftedEnergy + (entering * entering) - (leaving * leaving));
            }
        }

        // Erste deutliche Spitze statt der höchsten: sonst rutscht die Erkennung eine Oktave tiefer.
        int best = -1;
        for (int lag = minimumLag; lag < maximumLag; lag++)
        {
            if (_similarity[lag] > highest * 0.88 && _similarity[lag] >= _similarity[lag - 1] && _similarity[lag] > _similarity[lag + 1])
            {
                best = lag;
                break;
            }
        }

        if (best < 0 || _similarity[best] < MinimumClarity)
        {
            IsVoiced = false;
            _recentCount = 0;
            return;
        }

        double before = _similarity[best - 1];
        double after = _similarity[best + 1];
        double curvature = before - (2.0 * _similarity[best]) + after;
        double exactLag = best + (Math.Abs(curvature) > 1e-12 ? Math.Clamp(0.5 * (before - after) / curvature, -0.5, 0.5) : 0.0);
        double note = 69.0 + (12.0 * Math.Log2(_reducedRate / exactLag / 440.0));
        _recent[2] = _recent[1];
        _recent[1] = _recent[0];
        _recent[0] = note;
        _recentCount = Math.Min(3, _recentCount + 1);
        Note = _recentCount < 3
            ? note
            : Math.Max(Math.Min(_recent[0], _recent[1]), Math.Min(Math.Max(_recent[0], _recent[1]), _recent[2]));
        IsVoiced = true;
    }

    private static double dot(ReadOnlySpan<float> first, ReadOnlySpan<float> second)
    {
        Vector<float> sum = Vector<float>.Zero;
        int width = Vector<float>.Count;
        int index = 0;
        for (; index <= first.Length - width; index += width)
        {
            sum += new Vector<float>(first[index..]) * new Vector<float>(second[index..]);
        }

        double total = Vector.Sum(sum);
        for (; index < first.Length; index++)
        {
            total += first[index] * second[index];
        }

        return total;
    }
}
