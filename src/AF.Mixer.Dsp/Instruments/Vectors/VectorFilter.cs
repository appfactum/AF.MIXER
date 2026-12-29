using System.Runtime.Intrinsics;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>
/// Sauberes Stereofilter (12 dB, stufenlos Tiefpass → Bandpass → Hochpass → Kerbe): rechnet beide Kanäle in einem Zug und
/// gleitet je Sample zur neuen Grenzfrequenz. Kostet einen Bruchteil der gesättigten Filterkerne, deshalb Standard der Stimmen.
/// </summary>
internal sealed class VectorFilter
{
    private const double BandGain = 1.4;
    private double _sampleRate = 48_000.0;
    private Vector128<double> _band;
    private Vector128<double> _low;
    private double _lastStart = -1.0;
    private double _lastGain;

    /// <summary>Stellt die Abtastrate ein.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        Reset();
    }

    /// <summary>Löscht den Zustand.</summary>
    public void Reset()
    {
        _band = Vector128<double>.Zero;
        _low = Vector128<double>.Zero;
        _lastStart = -1.0;
    }

    /// <summary>Filtert beide Kanäle; die Grenzfrequenz läuft von <paramref name="cutoffStart"/> nach <paramref name="cutoffEnd"/>.</summary>
    public void Process(Span<float> left, Span<float> right, double cutoffStart, double cutoffEnd, double resonance, double morph, double mix)
    {
        double gain = cutoffStart == _lastStart ? _lastGain : gainOf(cutoffStart);
        double targetGain = cutoffEnd == cutoffStart ? gain : gainOf(cutoffEnd);
        (_lastStart, _lastGain) = (cutoffEnd, targetGain);
        double step = (targetGain - gain) / left.Length;
        double damping = 2.0 * (1.0 - (Math.Clamp(resonance, 0.0, 1.0) * 0.985));
        (double lowShare, double bandShare, double highShare) = morph switch
        {
            <= 0.0 => (1.0, 0.0, 0.0),
            <= 1.0 => (1.0 - morph, BandGain * morph, 0.0),
            <= 2.0 => (0.0, BandGain * (2.0 - morph), morph - 1.0),
            _ => (Math.Min(1.0, morph - 2.0), 0.0, 1.0),
        };
        double dry = 1.0 - mix;
        Vector128<double> band = _band;
        Vector128<double> low = _low;
        for (int frame = 0; frame < left.Length; frame++)
        {
            gain += step;
            double feedback = damping + gain;
            Vector128<double> input = Vector128.Create((double)left[frame], right[frame]);
            Vector128<double> highPass = (input - (band * feedback) - low) * (1.0 / (1.0 + (gain * feedback)));
            Vector128<double> part = highPass * gain;
            Vector128<double> bandPass = part + band;
            band = part + bandPass;
            Vector128<double> rise = bandPass * gain;
            Vector128<double> lowPass = rise + low;
            low = rise + lowPass;
            Vector128<double> output = (input * dry) + (((lowPass * lowShare) + (bandPass * bandShare) + (highPass * highShare)) * mix);
            left[frame] = (float)output[0];
            right[frame] = (float)output[1];
        }

        // Winzige Reste löschen: Sie würden das Rechnen im Ausklang bremsen.
        Vector128<double> floor = Vector128.Create(1e-15);
        _band = Vector128.ConditionalSelect(Vector128.LessThan(Vector128.Abs(band), floor), Vector128<double>.Zero, band);
        _low = Vector128.ConditionalSelect(Vector128.LessThan(Vector128.Abs(low), floor), Vector128<double>.Zero, low);
    }

    private double gainOf(double cutoff) => Math.Tan(Math.PI * Math.Clamp(cutoff, 8.0, _sampleRate * 0.45) / _sampleRate);
}
