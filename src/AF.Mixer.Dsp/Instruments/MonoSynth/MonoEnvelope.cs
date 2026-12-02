namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// DAHDSR-Hüllkurve von AF Mono mit dem Verlauf eines analogen RC-Glieds. Die Kurvenform reicht von linear bis
/// exponentiell, im Loop wiederholen sich Anstieg und Abfall bei gehaltener Taste, und der Model-D-Schalter lässt das
/// Ausklingen der Abfallzeit folgen. Ein neuer Anschlag startet beim aktuellen Pegel (kein Knacksen).
/// </summary>
public sealed class MonoEnvelope
{
    private const double MinimumDecayRatio = 0.0001;

    private double _sampleRate = 48_000.0;
    private double _level;
    private double _attackCoefficient;
    private double _attackBase;
    private double _decayCoefficient;
    private double _decayBase;
    private double _releaseCoefficient;
    private double _releaseBase;
    private double _sustain = 0.7;
    private int _delaySamples;
    private int _holdSamples;
    private int _counter;
    private bool _isLooping;
    private bool _isGateOpen;
    private Stage _stage = Stage.Idle;

    private enum Stage
    {
        Idle,
        Delay,
        Attack,
        Hold,
        Decay,
        Sustain,
        Release,
    }

    /// <summary>Aktueller Pegel 0 … 1.</summary>
    public double CurrentLevel => _level;

    /// <summary>Nicht im Ruhezustand.</summary>
    public bool IsActive => _stage != Stage.Idle;

    /// <summary>Im Ausklingen.</summary>
    public bool IsReleasing => _stage == Stage.Release;

    /// <summary>Bereitet auf eine Abtastrate vor.</summary>
    public void Prepare(double sampleRate) => _sampleRate = sampleRate;

    /// <summary>Übernimmt Zeiten und Form.</summary>
    /// <param name="settings">Einstellungen.</param>
    /// <param name="timeScale">Faktor für alle Zeiten (Zeiten nach Tonhöhe).</param>
    /// <param name="releaseFollowsDecay">Model-D-Schalter: Ausklingen mit der Abfallzeit.</param>
    public void Configure(EnvelopeSettings settings, double timeScale, bool releaseFollowsDecay)
    {
        ArgumentNullException.ThrowIfNull(settings);
        double scale = Math.Clamp(double.IsFinite(timeScale) ? timeScale : 1.0, 0.05, 20.0);
        double curve = Math.Clamp(settings.Curve, 0.0, 1.0);
        double attackRatio = 0.3 + ((1.0 - curve) * 4.7);
        double decayCurve = settings.DecayCurve is { } own && double.IsFinite(own) ? Math.Clamp(own, 0.0, 1.0) : curve;
        double decayRatio = DecayRatio(decayCurve);
        _sustain = Math.Clamp(settings.SustainLevel, 0.0, 1.0);
        double decayMilliseconds = Math.Max(1.0, settings.DecayMilliseconds) * scale;
        double releaseMilliseconds = (releaseFollowsDecay ? Math.Max(1.0, settings.DecayMilliseconds) : Math.Max(1.0, settings.ReleaseMilliseconds)) * scale;

        _attackCoefficient = Coefficient(Math.Max(0.1, settings.AttackMilliseconds) * scale, attackRatio);
        _attackBase = (1.0 + attackRatio) * (1.0 - _attackCoefficient);
        _decayCoefficient = Coefficient(decayMilliseconds, decayRatio);
        _decayBase = (_sustain - decayRatio) * (1.0 - _decayCoefficient);
        _releaseCoefficient = Coefficient(releaseMilliseconds, decayRatio);
        _releaseBase = -decayRatio * (1.0 - _releaseCoefficient);
        _delaySamples = (int)(Math.Max(0.0, settings.DelayMilliseconds) * scale * 0.001 * _sampleRate);
        _holdSamples = (int)(Math.Max(0.0, settings.HoldMilliseconds) * scale * 0.001 * _sampleRate);
        _isLooping = settings.IsLooping;
    }

    /// <summary>Anschlag: startet (nach der Verzögerung) beim aktuellen Pegel.</summary>
    public void Trigger()
    {
        _isGateOpen = true;
        if (_delaySamples > 0)
        {
            _stage = Stage.Delay;
            _counter = _delaySamples;
        }
        else
        {
            _stage = Stage.Attack;
        }
    }

    /// <summary>Taste losgelassen.</summary>
    public void ReleaseNote()
    {
        _isGateOpen = false;
        if (_stage != Stage.Idle)
        {
            _stage = Stage.Release;
        }
    }

    /// <summary>Sofort still.</summary>
    public void Reset()
    {
        _level = 0.0;
        _stage = Stage.Idle;
        _isGateOpen = false;
    }

    /// <summary>Nächster Pegel.</summary>
    public double NextSample()
    {
        switch (_stage)
        {
            case Stage.Delay:
                if (--_counter <= 0)
                {
                    _stage = Stage.Attack;
                }

                break;
            case Stage.Attack:
                _level = _attackBase + (_level * _attackCoefficient);
                if (_level >= 1.0)
                {
                    _level = 1.0;
                    _counter = _holdSamples;
                    _stage = _holdSamples > 0 ? Stage.Hold : Stage.Decay;
                }

                break;
            case Stage.Hold:
                if (--_counter <= 0)
                {
                    _stage = Stage.Decay;
                }

                break;
            case Stage.Decay:
                _level = _decayBase + (_level * _decayCoefficient);
                if (_level <= _sustain + 1e-4)
                {
                    _level = _sustain;
                    _stage = _isLooping && _isGateOpen ? Stage.Attack : Stage.Sustain;
                }

                break;
            case Stage.Sustain:
                _level = _sustain;
                break;
            case Stage.Release:
                _level = _releaseBase + (_level * _releaseCoefficient);
                if (_level <= AudioMath.SilenceThresholdLinear)
                {
                    _level = 0.0;
                    _stage = Stage.Idle;
                }

                break;
            default:
                _level = 0.0;
                break;
        }

        return _level;
    }

    /// <summary>Ziel unter null (als Anteil des Wegs), auf das Abfall und Ausklang bei dieser Kurvenform zulaufen.</summary>
    public static double DecayRatio(double curve)
        => Math.Exp(Math.Log(0.6) + ((Math.Log(MinimumDecayRatio) - Math.Log(0.6)) * Math.Clamp(curve, 0.0, 1.0)));

    /// <summary>Kurvenform, bei der Abfall und Ausklang auf das Ziel <paramref name="ratio"/> unter null zulaufen.</summary>
    public static double DecayCurveFor(double ratio)
        => Math.Clamp((Math.Log(Math.Clamp(ratio, MinimumDecayRatio, 0.6)) - Math.Log(0.6)) / (Math.Log(MinimumDecayRatio) - Math.Log(0.6)), 0.0, 1.0);

    private double Coefficient(double milliseconds, double targetRatio)
    {
        double samples = Math.Max(1.0, milliseconds * 0.001 * _sampleRate);
        return Math.Exp(-Math.Log((1.0 + targetRatio) / targetRatio) / samples);
    }
}
