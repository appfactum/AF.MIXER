namespace AF.Mixer.Dsp;

/// <summary>Phasen einer ADSR-Hüllkurve.</summary>
public enum EnvelopeStage
{
    /// <summary>Ruhezustand, Ausgang 0.</summary>
    Idle,

    /// <summary>Anstieg nach dem Tastenanschlag.</summary>
    Attack,

    /// <summary>Abfall auf den Haltepegel.</summary>
    Decay,

    /// <summary>Haltepegel, solange die Taste gedrückt ist.</summary>
    Sustain,

    /// <summary>Ausklingen nach dem Loslassen.</summary>
    Release,
}

/// <summary>
/// ADSR-Hüllkurve mit dem exponentiellen Verlauf eines analogen RC-Glieds.
/// Der Anstieg zielt – wie bei Kondensator-Schaltungen – über 1 hinaus und wird bei 1 abgeschnitten,
/// dadurch wirkt er knackig statt weich. Abfall und Ausklang nähern sich ihrem Ziel asymptotisch.
/// Ein erneuter Anschlag startet beim aktuellen Pegel (kein Knacksen).
/// </summary>
public sealed class AnalogEnvelope
{
    private const double AttackTargetRatio = 0.3;
    private const double DecayReleaseTargetRatio = 0.0001;

    private double _sampleRate = 48_000.0;
    private double _currentLevel;
    private double _attackCoefficient;
    private double _attackBase;
    private double _decayCoefficient;
    private double _decayBase;
    private double _releaseCoefficient;
    private double _releaseBase;
    private double _attackMilliseconds = 5.0;
    private double _decayMilliseconds = 300.0;
    private double _sustainLevel = 0.7;
    private double _releaseMilliseconds = 200.0;

    /// <summary>Aktuelle Phase.</summary>
    public EnvelopeStage Stage { get; private set; } = EnvelopeStage.Idle;

    /// <summary>Aktueller Ausgangspegel 0 bis 1.</summary>
    public double CurrentLevel => _currentLevel;

    /// <summary>True, solange die Hüllkurve nicht im Ruhezustand ist.</summary>
    public bool IsActive => Stage != EnvelopeStage.Idle;

    /// <summary>Bereitet die Hüllkurve auf eine Abtastrate vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        RecalculateCoefficients();
    }

    /// <summary>Setzt alle vier Zeiten bzw. Pegel.</summary>
    public void Configure(double attackMilliseconds, double decayMilliseconds, double sustainLevel, double releaseMilliseconds)
    {
        _attackMilliseconds = Math.Max(0.1, attackMilliseconds);
        _decayMilliseconds = Math.Max(1.0, decayMilliseconds);
        _sustainLevel = Math.Clamp(sustainLevel, 0.0, 1.0);
        _releaseMilliseconds = Math.Max(1.0, releaseMilliseconds);
        RecalculateCoefficients();
    }

    /// <summary>Startet die Hüllkurve beim aktuellen Pegel neu.</summary>
    public void Trigger() => Stage = EnvelopeStage.Attack;

    /// <summary>Beginnt das Ausklingen.</summary>
    public void ReleaseNote()
    {
        if (Stage != EnvelopeStage.Idle)
        {
            Stage = EnvelopeStage.Release;
        }
    }

    /// <summary>Setzt sofort auf 0 zurück.</summary>
    public void Reset()
    {
        _currentLevel = 0.0;
        Stage = EnvelopeStage.Idle;
    }

    /// <summary>Berechnet den nächsten Pegel.</summary>
    public double NextSample()
    {
        switch (Stage)
        {
            case EnvelopeStage.Attack:
                _currentLevel = _attackBase + (_currentLevel * _attackCoefficient);
                if (_currentLevel >= 1.0)
                {
                    _currentLevel = 1.0;
                    Stage = EnvelopeStage.Decay;
                }

                break;
            case EnvelopeStage.Decay:
                _currentLevel = _decayBase + (_currentLevel * _decayCoefficient);
                if (_currentLevel <= _sustainLevel + 1e-5)
                {
                    _currentLevel = _sustainLevel;
                    Stage = EnvelopeStage.Sustain;
                }

                break;
            case EnvelopeStage.Sustain:
                _currentLevel = _sustainLevel;
                break;
            case EnvelopeStage.Release:
                _currentLevel = _releaseBase + (_currentLevel * _releaseCoefficient);
                if (_currentLevel <= AudioMath.SilenceThresholdLinear)
                {
                    _currentLevel = 0.0;
                    Stage = EnvelopeStage.Idle;
                }

                break;
            case EnvelopeStage.Idle:
            default:
                _currentLevel = 0.0;
                break;
        }

        return _currentLevel;
    }

    private void RecalculateCoefficients()
    {
        _attackCoefficient = SegmentCoefficient(_attackMilliseconds, AttackTargetRatio);
        _attackBase = (1.0 + AttackTargetRatio) * (1.0 - _attackCoefficient);

        _decayCoefficient = SegmentCoefficient(_decayMilliseconds, DecayReleaseTargetRatio);
        _decayBase = (_sustainLevel - DecayReleaseTargetRatio) * (1.0 - _decayCoefficient);

        _releaseCoefficient = SegmentCoefficient(_releaseMilliseconds, DecayReleaseTargetRatio);
        _releaseBase = -DecayReleaseTargetRatio * (1.0 - _releaseCoefficient);
    }

    private double SegmentCoefficient(double durationMilliseconds, double targetRatio)
    {
        double durationInSamples = Math.Max(1.0, durationMilliseconds * 0.001 * _sampleRate);
        return Math.Exp(-Math.Log((1.0 + targetRatio) / targetRatio) / durationInSamples);
    }
}
