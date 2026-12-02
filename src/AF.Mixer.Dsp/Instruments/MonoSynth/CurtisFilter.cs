namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// Curtis-Filter (CEM 3320 im Pro-One): vier OTA-Stufen mit Rückkopplung, 24 dB/Oktave. Anders als beim Transistor-
/// Ladder sättigt jede Stufe auf der Differenz von Eingang und Ausgang (tanh der OTA-Eingangsspannung); dadurch bleibt
/// der Sweep glatt und offen, die Resonanz singt heller. Zero-Delay-Feedback mit pro Sample linearisierten Kennlinien.
/// </summary>
internal sealed class CurtisFilter : IMonoFilterCore
{
    private const int StageCount = 4;
    private const double MaximumFeedback = 4.06;
    private const double OtaScale = 1.3;
    private const double BassCompensation = 0.3;
    private const double TuningExponent = 1.45;

    private readonly double[] _states = new double[StageCount];
    private readonly double[] _slopes = [1.0, 1.0, 1.0, 1.0];
    private readonly double[] _differences = new double[StageCount];
    private double _sampleRate = 192_000.0;
    private double _warpedGain;
    private double _averageSlope = 1.0;
    private double _slopeSmoothing = 0.002;

    /// <inheritdoc />
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _slopeSmoothing = 1.0 - Math.Exp(-1.0 / (0.004 * sampleRate));
        SetCutoff(1_000.0);
        Reset();
    }

    /// <inheritdoc />
    public void Reset()
    {
        Array.Clear(_states);
        Array.Clear(_differences);
        Array.Fill(_slopes, 1.0);
        _averageSlope = 1.0;
    }

    /// <inheritdoc />
    public void SetCutoff(double cutoffHz) => _warpedGain = FilterMath.WarpedGain(cutoffHz, _sampleRate);

    /// <inheritdoc />
    public double Process(double inputSample, double resonance, double drive)
    {
        double feedback = Math.Clamp(resonance, 0.0, 1.05) * MaximumFeedback;
        double tuningWeight = Math.Clamp(feedback - 3.0, 0.0, 1.0);
        // Ausgleich mit (1 + x)^1,45 als Reihe dritter Ordnung (x klein): stärker als linear, weil die OTA-Kennlinie
        // die Polfrequenz über den Schwingungszyklus ungleichmäßig senkt (Exponent gemessen).
        double deviation = (_averageSlope - 1.0) * tuningWeight;
        const double secondTerm = TuningExponent * (TuningExponent - 1.0) / 2.0;
        const double thirdTerm = secondTerm * (TuningExponent - 2.0) / 3.0;
        double compensation = 1.0 + (deviation * (TuningExponent + (deviation * (secondTerm + (deviation * thirdTerm)))));
        double gain = _warpedGain / compensation;
        double safeDrive = Math.Max(0.1, drive);

        // Eingangsstufe mit viel Reserve: erst hohe Drive-Werte färben.
        double input = AudioMath.FastTanh(inputSample * safeDrive * 0.5) * 2.0 * (1.0 + (BassCompensation * feedback));

        double chainGain = 1.0;
        double chainOffset = 0.0;
        for (int stage = 0; stage < StageCount; stage++)
        {
            double effective = gain * _slopes[stage];
            double denominator = 1.0 + effective;
            double stageGain = effective / denominator;
            chainOffset = (stageGain * chainOffset) + (_states[stage] / denominator);
            chainGain *= stageGain;
        }

        double lastStage = ((chainGain * input) + chainOffset) / (1.0 + (feedback * chainGain));
        double stageInput = input - (feedback * lastStage);
        double output = 0.0;
        double slopeSum = 0.0;
        for (int stage = 0; stage < StageCount; stage++)
        {
            double effective = gain * _slopes[stage];
            double stageOutput = ((effective * stageInput) + _states[stage]) / (1.0 + effective);
            double integratorStep = stageOutput - _states[stage];
            _states[stage] = AudioMath.FlushTiny(stageOutput + integratorStep);
            _differences[stage] = stageInput - stageOutput;
            _slopes[stage] = FilterMath.TanhSlope(_differences[stage] * OtaScale);
            slopeSum += _slopes[stage];
            stageInput = stageOutput;
            output = stageOutput;
        }

        _averageSlope += ((slopeSum / StageCount) - _averageSlope) * _slopeSmoothing;
        return output / Math.Sqrt(Math.Max(1.0, safeDrive));
    }
}
