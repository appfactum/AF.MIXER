namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// Multimode-Filter mit 12 dB/Oktave (Oberheim SEM, ARP 4023): State-Variable-Filter als Zero-Delay-Feedback-Struktur.
/// Die Form überblendet stufenlos Tiefpass (0) → Bandpass (1) → Hochpass (2) → Notch (3). Eine weiche Begrenzung des
/// Bandpass-Integrators hält die Selbstoszillation bei voller Resonanz rund und stabil.
/// </summary>
internal sealed class MultimodeFilter : IMonoFilterCore
{
    private const double BandPassGain = 1.4;

    private double _sampleRate = 192_000.0;
    private double _g;
    private double _bandState;
    private double _lowState;

    /// <summary>Form 0 (Tiefpass) bis 3 (Notch).</summary>
    public double Morph { get; set; }

    /// <inheritdoc />
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        SetCutoff(1_000.0);
        Reset();
    }

    /// <inheritdoc />
    public void Reset()
    {
        _bandState = 0.0;
        _lowState = 0.0;
    }

    /// <inheritdoc />
    public void SetCutoff(double cutoffHz) => _g = FilterMath.WarpedGain(cutoffHz, _sampleRate);

    /// <inheritdoc />
    public double Process(double inputSample, double resonance, double drive)
    {
        double g = _g;
        double damping = 2.0 * (1.0 - (Math.Clamp(resonance, 0.0, 1.04) * 1.03));
        double safeDrive = Math.Max(0.1, drive);
        double input = AudioMath.FastTanh(inputSample * safeDrive * 0.7) / 0.7;

        double highPass = (input - ((damping + g) * _bandState) - _lowState) / (1.0 + (g * (damping + g)));
        double bandPass = (g * highPass) + _bandState;
        double lowPass = (g * bandPass) + _lowState;
        _bandState = AudioMath.FlushTiny(AudioMath.FastTanh(((g * highPass) + bandPass) * 0.5) * 2.0);
        _lowState = AudioMath.FlushTiny((g * bandPass) + lowPass);

        double morph = Math.Clamp(Morph, 0.0, 3.0);
        double output;
        if (morph <= 1.0)
        {
            output = lowPass + (((bandPass * BandPassGain) - lowPass) * morph);
        }
        else if (morph <= 2.0)
        {
            double weight = morph - 1.0;
            output = (bandPass * BandPassGain * (1.0 - weight)) + (highPass * weight);
        }
        else
        {
            double weight = morph - 2.0;
            output = (highPass * (1.0 - weight)) + ((lowPass + highPass) * weight);
        }

        return output / Math.Sqrt(Math.Max(1.0, safeDrive));
    }
}
