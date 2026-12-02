namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// MS-Filter nach dem Korg-35-Aufbau (Sallen-Key) des MS-20: ein resonanter Hochpass vor einem resonanten Tiefpass,
/// beide als Zero-Delay-Feedback-Struktur. In der Rückkopplung sitzt eine asymmetrische Diodenbegrenzung – sie macht
/// die Resonanz bissig und lässt das Filter bei hoher Resonanz „kreischen“, statt sauber zu klingeln.
/// Die Grenzfrequenz (Tiefpass) kommt über <see cref="SetCutoff"/>, der Hochpass hat eine eigene.
/// </summary>
internal sealed class MsFilter : IMonoFilterCore
{
    private const double MinimumK = 0.01;
    private const double MaximumK = 2.12;

    private OnePoleTpt _lowPass1;
    private OnePoleTpt _lowPass2;
    private OnePoleTpt _lowFeedbackHighPass;
    private OnePoleTpt _highPass1;
    private OnePoleTpt _highPass2;
    private OnePoleTpt _highFeedbackLowPass;
    private double _sampleRate = 192_000.0;
    private double _lowGain;
    private double _lowG;
    private double _highGain;
    private double _highG;

    /// <summary>Grenzfrequenz des Hochpasses in Hz (20 Hz = praktisch offen).</summary>
    public double HighPassCutoffHz { get; set; } = 20.0;

    /// <summary>Resonanz des Hochpasses 0 bis 1.</summary>
    public double HighPassResonance { get; set; }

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
        _lowPass1.Reset();
        _lowPass2.Reset();
        _lowFeedbackHighPass.Reset();
        _highPass1.Reset();
        _highPass2.Reset();
        _highFeedbackLowPass.Reset();
    }

    /// <inheritdoc />
    public void SetCutoff(double cutoffHz)
    {
        _lowG = FilterMath.WarpedGain(cutoffHz, _sampleRate);
        _lowGain = _lowG / (1.0 + _lowG);
        _highG = FilterMath.WarpedGain(HighPassCutoffHz, _sampleRate);
        _highGain = _highG / (1.0 + _highG);
    }

    /// <inheritdoc />
    public double Process(double inputSample, double resonance, double drive)
    {
        double safeDrive = Math.Max(0.1, drive);
        double input = inputSample * safeDrive;
        double highPassed = HighPass(input, ResonanceToK(HighPassResonance));
        double lowPassed = LowPass(highPassed, ResonanceToK(resonance));
        return lowPassed / Math.Sqrt(Math.Max(1.0, safeDrive));
    }

    private static double ResonanceToK(double resonance) => MinimumK + (Math.Clamp(resonance, 0.0, 1.06) * (MaximumK - MinimumK));

    // Korg-35-Tiefpass: Tiefpass → Knoten (mit Rückkopplung über Tiefpass 2 und Hochpass) → Tiefpass 2 → ·K.
    private double LowPass(double input, double k)
    {
        double g = _lowG;
        double gain = _lowGain;
        double alpha0 = 1.0 / (1.0 - (k * gain) + (k * gain * gain));
        double betaLow = (k - (k * gain)) / (1.0 + g);
        double betaHigh = -1.0 / (1.0 + g);

        double first = _lowPass1.LowPass(input, gain);
        double feedback = (_lowFeedbackHighPass.State * betaHigh) + (_lowPass2.State * betaLow);
        double node = FilterMath.DiodeClip(alpha0 * (first + feedback));
        double output = k * _lowPass2.LowPass(node, gain);
        _lowFeedbackHighPass.HighPass(output, gain);
        return output / k;
    }

    // Korg-35-Hochpass: Hochpass → Knoten → ·K, Rückkopplung über Hochpass 2 und Tiefpass.
    private double HighPass(double input, double k)
    {
        double g = _highG;
        double gain = _highGain;
        double alpha0 = 1.0 / (1.0 - (k * gain) + (k * gain * gain));
        double betaHigh = -gain / (1.0 + g);
        double betaLow = 1.0 / (1.0 + g);

        double first = _highPass1.HighPass(input, gain);
        double feedback = (_highPass2.State * betaHigh) + (_highFeedbackLowPass.State * betaLow);
        double output = FilterMath.DiodeClip(k * ((alpha0 * first) + feedback));
        _highFeedbackLowPass.LowPass(_highPass2.HighPass(output, gain), gain);
        return output / k;
    }
}
