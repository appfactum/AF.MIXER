namespace AF.Mixer.Dsp;

/// <summary>
/// Langsame, zufällige Schwankung, wie sie temperaturabhängige analoge Oszillatoren zeigen.
/// Erzeugt allokationsfrei einen geglätteten Zufallsverlauf (für den Echtzeit-Thread geeignet).
/// </summary>
public sealed class AnalogDrift
{
    private uint _randomState;
    private double _currentValue;
    private double _targetValue;
    private int _samplesUntilNewTarget;
    private double _smoothingCoefficient;
    private int _targetIntervalSamples;

    /// <summary>Erzeugt eine Drift-Quelle mit eigenem Startwert, damit Oszillatoren unabhängig schwanken.</summary>
    public AnalogDrift(uint seed)
    {
        _randomState = seed == 0 ? 0x9E3779B9u : seed;
    }

    /// <summary>Bereitet die Drift auf eine Abtastrate vor.</summary>
    /// <param name="sampleRate">Abtastrate in Hz.</param>
    /// <param name="changesPerSecond">Wie oft pro Sekunde ein neues Ziel gewählt wird.</param>
    public void Prepare(double sampleRate, double changesPerSecond = 0.7)
    {
        _targetIntervalSamples = Math.Max(1, (int)(sampleRate / changesPerSecond));
        _smoothingCoefficient = AudioMath.OnePoleCoefficient(1000.0 / changesPerSecond, sampleRate);
        _samplesUntilNewTarget = 0;
    }

    /// <summary>Nächster Driftwert im Bereich −1 bis +1.</summary>
    public double NextValue()
    {
        if (_samplesUntilNewTarget <= 0)
        {
            _targetValue = NextRandomBipolar();
            _samplesUntilNewTarget = _targetIntervalSamples;
        }

        _samplesUntilNewTarget--;
        _currentValue += (_targetValue - _currentValue) * _smoothingCoefficient;
        return _currentValue;
    }

    /// <summary>Gleichverteilte Zufallszahl −1 bis +1 (Xorshift32).</summary>
    public double NextRandomBipolar()
    {
        uint stateValue = _randomState;
        stateValue ^= stateValue << 13;
        stateValue ^= stateValue >> 17;
        stateValue ^= stateValue << 5;
        _randomState = stateValue;
        return (stateValue / (double)uint.MaxValue * 2.0) - 1.0;
    }
}
