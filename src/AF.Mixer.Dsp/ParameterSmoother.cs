namespace AF.Mixer.Dsp;

/// <summary>
/// Glättet Parameteränderungen (z. B. Fader, Regler), damit keine Knackser entstehen.
/// </summary>
public sealed class ParameterSmoother
{
    private double _currentValue;
    private double _targetValue;
    private double _coefficient = 1.0;

    /// <summary>Erzeugt einen Glätter mit Startwert.</summary>
    public ParameterSmoother(double initialValue)
    {
        _currentValue = initialValue;
        _targetValue = initialValue;
    }

    /// <summary>Aktueller (geglätteter) Wert.</summary>
    public double CurrentValue => _currentValue;

    /// <summary>Zielwert, auf den hin geglättet wird.</summary>
    public double TargetValue
    {
        get => _targetValue;
        set => _targetValue = value;
    }

    /// <summary>Legt die Glättungszeit fest.</summary>
    public void Prepare(double sampleRate, double smoothingMilliseconds = 20.0)
        => _coefficient = AudioMath.OnePoleCoefficient(smoothingMilliseconds, sampleRate);

    /// <summary>Setzt den aktuellen Wert (z. B. nach einer Rampe der Automation); das Ziel bleibt.</summary>
    public void SetCurrentValue(double value) => _currentValue = value;

    /// <summary>Springt sofort auf den Zielwert.</summary>
    public void SnapToTarget() => _currentValue = _targetValue;

    /// <summary>Nächster geglätteter Wert.</summary>
    public double NextValue()
    {
        _currentValue += (_targetValue - _currentValue) * _coefficient;
        return _currentValue;
    }
}
