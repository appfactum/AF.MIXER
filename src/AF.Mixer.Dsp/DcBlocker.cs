namespace AF.Mixer.Dsp;

/// <summary>
/// Sehr tiefer Hochpass (etwa 8 Hz), der Gleichanteile entfernt – wie der Koppelkondensator
/// am Ausgang analoger Geräte. Verhindert, dass Asymmetrien (Pulsbreite, Sättigung) den Headroom verringern.
/// </summary>
public sealed class DcBlocker
{
    private double _previousInput;
    private double _previousOutput;
    private double _feedbackCoefficient = 0.999;

    /// <summary>Bereitet den Filter auf eine Abtastrate vor.</summary>
    public void Prepare(double sampleRate, double cornerFrequencyHz = 8.0)
    {
        _feedbackCoefficient = Math.Exp(-2.0 * Math.PI * cornerFrequencyHz / sampleRate);
        Reset();
    }

    /// <summary>Löscht den Zustand.</summary>
    public void Reset()
    {
        _previousInput = 0.0;
        _previousOutput = 0.0;
    }

    /// <summary>Filtert ein Sample.</summary>
    public double Process(double inputSample)
    {
        double outputSample = inputSample - _previousInput + (_feedbackCoefficient * _previousOutput);
        _previousInput = inputSample;
        _previousOutput = outputSample;
        return outputSample;
    }
}
