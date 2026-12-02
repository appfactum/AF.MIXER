using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Organ;

/// <summary>
/// Leslie-Kabinett der AF Organ: Röhrenverstärker, Frequenzweiche bei 800 Hz (Linkwitz-Riley, komplementär über
/// einen Allpass), oben ein rotierendes Horn mit Richtwirkung, unten eine rotierende Trommel. Zwei Mikrofone mit
/// einstellbarer Breite und Entfernung nehmen Dopplereffekt, Pegelschwankung und – beim Horn – den hellen Klang ab,
/// wenn das Horn auf das Mikrofon zeigt. Die Rotoren beschleunigen und bremsen mit eigener Trägheit; die Bremse
/// hält sie an. Gerechnet wird mit Zeigern, die alle <see cref="ControlInterval"/> Samples neu angesetzt werden.
/// </summary>
public sealed class OrganLeslie
{
    /// <summary>Samples je Steuerschritt (Drehzahl, Zeiger-Schrittweite).</summary>
    public const int ControlInterval = 16;

    private const double CrossoverFrequencyHz = 800.0;
    private const double HornDopplerSeconds = 0.00045;
    private const double DrumDopplerSeconds = 0.00016;
    private const double BaseDelaySeconds = 0.0012;
    private const double RampSettleFactor = 3.0; // e^−3 ≈ 5 %: nach der Rampenzeit sind 95 % erreicht.

    private readonly BiquadFilter _lowPassFirst = new();
    private readonly BiquadFilter _lowPassSecond = new();
    private readonly BiquadFilter _allPass = new();
    private readonly BiquadFilter _hornVoicing = new();
    private readonly FractionalDelayLine _hornDelay = new();
    private readonly FractionalDelayLine _drumDelay = new();
    private double _sampleRate = 48_000.0;
    private int _controlCountdown;

    private double _hornSine;
    private double _hornCosine = 1.0;
    private double _hornStepSine;
    private double _hornStepCosine = 1.0;
    private double _drumSine = 0.6;
    private double _drumCosine = 0.8;
    private double _drumStepSine;
    private double _drumStepCosine = 1.0;
    private double _hornAngle;
    private double _drumAngle = 0.1;

    private double _leftHornTone;
    private double _rightHornTone;
    private double _toneAway;
    private double _toneToward;

    private OrganLeslieModel _configuredModel = (OrganLeslieModel)(-1);
    private double _micCosine = 1.0;
    private double _micSine;
    private double _hornDepth;
    private double _drumDepth;
    private double _crossMix;
    private double _hornGain = 1.0;
    private double _drumGain = 1.0;
    private double _driveGain = 1.0;
    private double _driveMakeup = 1.0;
    private double _hornSlowHz = 0.8;
    private double _hornFastHz = 400.0 / 60.0;
    private double _drumSlowHz = 40.0 / 60.0;
    private double _drumFastHz = 340.0 / 60.0;
    private double _hornUpSeconds = 1.5;
    private double _hornDownSeconds = 2.5;
    private double _drumUpSeconds = 5.0;
    private double _drumDownSeconds = 7.5;

    /// <summary>Gewählte Geschwindigkeit; die Rotoren folgen mit Trägheit.</summary>
    public RotarySpeed Speed { get; set; } = RotarySpeed.Slow;

    /// <summary>
    /// Stufenloser Zuschlag zum Tempo (−1 … +1), z. B. vom Pad: zum Schalter (langsam = 0, schnell = 1) addiert und
    /// auf 0 … 1 begrenzt. Die Rotoren folgen mit ihrer Trägheit.
    /// </summary>
    public double TempoOffset { get; set; }

    /// <summary>Aktuelle Horndrehzahl in Hz.</summary>
    public double HornSpeedHz { get; private set; } = 0.8;

    /// <summary>Aktuelle Trommeldrehzahl in Hz.</summary>
    public double DrumSpeedHz { get; private set; } = 40.0 / 60.0;

    /// <summary>Hornstellung in Umdrehungen 0 bis 1 (für die Anzeige).</summary>
    public double HornAngle => _hornAngle;

    /// <summary>Trommelstellung in Umdrehungen 0 bis 1 (für die Anzeige).</summary>
    public double DrumAngle => _drumAngle;

    /// <summary>Bereitet Filter und Verzögerungen vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _lowPassFirst.Configure(BiquadFilterType.LowPass, CrossoverFrequencyHz, 0.7071, sampleRate);
        _lowPassSecond.Configure(BiquadFilterType.LowPass, CrossoverFrequencyHz, 0.7071, sampleRate);
        _allPass.Configure(BiquadFilterType.AllPass, CrossoverFrequencyHz, 0.7071, sampleRate);
        int maximumDelaySamples = (int)Math.Ceiling((BaseDelaySeconds + HornDopplerSeconds + 0.002) * sampleRate);
        _hornDelay.Prepare(maximumDelaySamples);
        _drumDelay.Prepare(maximumDelaySamples);
        _toneAway = OnePoleCoefficient(3_200.0);
        _toneToward = OnePoleCoefficient(15_000.0);
        _configuredModel = (OrganLeslieModel)(-1);
        _controlCountdown = 0;
    }

    /// <summary>Übernimmt Modell, Balance, Mikrofone, Verstärker und Rotor-Kennwerte (blockweise aufrufen).</summary>
    public void Configure(TonewheelOrganParameters parameters)
    {
        if (parameters.LeslieModel != _configuredModel)
        {
            _configuredModel = parameters.LeslieModel;
            if (_configuredModel == OrganLeslieModel.Leslie147)
            {
                _hornVoicing.Configure(BiquadFilterType.Peak, 2_500.0, 0.9, _sampleRate, 2.0);
            }
            else
            {
                _hornVoicing.Configure(BiquadFilterType.Peak, 1_900.0, 1.2, _sampleRate, 3.0);
            }
        }

        bool is147 = _configuredModel == OrganLeslieModel.Leslie147;
        double micAngle = parameters.MicrophoneWidth * Math.PI * 0.5;
        _micCosine = Math.Cos(micAngle);
        _micSine = Math.Sin(micAngle);
        double closeness = 1.0 - (0.55 * parameters.MicrophoneDistance);
        _hornDepth = 0.62 * closeness;
        _drumDepth = 0.34 * closeness;
        _crossMix = 0.22 * parameters.MicrophoneDistance;

        double balance = parameters.LeslieBalance;
        _hornGain = (balance < 0.0 ? 1.0 + balance : 1.0) * (is147 ? 1.06 : 1.0);
        _drumGain = (balance > 0.0 ? 1.0 - balance : 1.0) * (is147 ? 0.94 : 1.0);

        double drive = parameters.LeslieDrive;
        _driveGain = 1.0 + (drive * (is147 ? 6.0 : 4.5));
        _driveMakeup = Math.Pow(_driveGain, -0.75);

        _hornSlowHz = parameters.HornSlowRpm / 60.0;
        _hornFastHz = parameters.HornFastRpm / 60.0;
        _drumSlowHz = parameters.DrumSlowRpm / 60.0;
        _drumFastHz = parameters.DrumFastRpm / 60.0;
        _hornUpSeconds = parameters.HornRampUpSeconds;
        _hornDownSeconds = parameters.HornRampDownSeconds;
        _drumUpSeconds = parameters.DrumRampUpSeconds;
        _drumDownSeconds = parameters.DrumRampDownSeconds;
    }

    /// <summary>Setzt die Rotoren sofort auf die Zielgeschwindigkeit (beim Laden, ohne Hochlaufen).</summary>
    public void SnapToTarget()
    {
        (double hornTarget, double drumTarget) = TargetSpeeds();
        HornSpeedHz = hornTarget;
        DrumSpeedHz = drumTarget;
        _controlCountdown = 0;
    }

    /// <summary>Verarbeitet ein Mono-Signal zu Stereo.</summary>
    public void Process(double inputSample, out double leftOutput, out double rightOutput)
    {
        if (--_controlCountdown < 0)
        {
            UpdateControl();
        }

        // Röhrenverstärker des Kabinetts: kubische Sättigung (nur ungerade Obertöne, wenig Spiegelfrequenzen).
        double amplified = inputSample;
        if (_driveGain > 1.0001)
        {
            double driven = Math.Clamp(inputSample * _driveGain * 0.6, -1.0, 1.0);
            amplified = (driven - (driven * driven * driven / 3.0)) / 0.6 * _driveMakeup;
        }

        double low = _lowPassSecond.Process(_lowPassFirst.Process(amplified));
        double high = _allPass.Process(amplified) - low;
        _hornDelay.Write(_hornVoicing.Process(high) * _hornGain);
        _drumDelay.Write(low * _drumGain);

        // Rotoren einen Schritt weiterdrehen.
        double hornSine = (_hornSine * _hornStepCosine) + (_hornCosine * _hornStepSine);
        _hornCosine = (_hornCosine * _hornStepCosine) - (_hornSine * _hornStepSine);
        _hornSine = hornSine;
        double drumSine = (_drumSine * _drumStepCosine) + (_drumCosine * _drumStepSine);
        _drumCosine = (_drumCosine * _drumStepCosine) - (_drumSine * _drumStepSine);
        _drumSine = drumSine;

        // Mikrofone bei −φ (links) und +φ (rechts): sin/cos der relativen Winkel aus den Additionstheoremen.
        double hornSineCos = _hornSine * _micCosine;
        double hornCosineSin = _hornCosine * _micSine;
        double hornCosineCos = _hornCosine * _micCosine;
        double hornSineSin = _hornSine * _micSine;
        double hornLeft = ReadHorn(hornSineCos + hornCosineSin, hornCosineCos - hornSineSin, ref _leftHornTone);
        double hornRight = ReadHorn(hornSineCos - hornCosineSin, hornCosineCos + hornSineSin, ref _rightHornTone);

        double drumSineCos = _drumSine * _micCosine;
        double drumCosineSin = _drumCosine * _micSine;
        double drumCosineCos = _drumCosine * _micCosine;
        double drumSineSin = _drumSine * _micSine;
        double drumLeft = ReadDrum(drumSineCos + drumCosineSin, drumCosineCos - drumSineSin);
        double drumRight = ReadDrum(drumSineCos - drumCosineSin, drumCosineCos + drumSineSin);

        double left = hornLeft + drumLeft;
        double right = hornRight + drumRight;
        leftOutput = (left * (1.0 - _crossMix)) + (right * _crossMix);
        rightOutput = (right * (1.0 - _crossMix)) + (left * _crossMix);
    }

    /// <summary>Löscht den Zustand.</summary>
    public void Reset()
    {
        _hornDelay.Clear();
        _drumDelay.Clear();
        _lowPassFirst.Reset();
        _lowPassSecond.Reset();
        _allPass.Reset();
        _hornVoicing.Reset();
        _leftHornTone = 0.0;
        _rightHornTone = 0.0;
    }

    private double ReadHorn(double relativeSine, double relativeCosine, ref double toneState)
    {
        double facing = 0.5 * (1.0 + relativeCosine);
        double delaySamples = (BaseDelaySeconds + (HornDopplerSeconds * relativeSine)) * _sampleRate;
        double sample = _hornDelay.Read(delaySamples);

        // Richtwirkung: zeigt das Horn zum Mikrofon, kommen die Höhen voll an, abgewandt klingt es dumpfer.
        double coefficient = _toneAway + ((_toneToward - _toneAway) * facing);
        toneState = AudioMath.FlushTiny(toneState + ((sample - toneState) * coefficient));
        return toneState * (1.0 - (_hornDepth * (1.0 - facing)));
    }

    private double ReadDrum(double relativeSine, double relativeCosine)
    {
        double facing = 0.5 * (1.0 + relativeCosine);
        double delaySamples = (BaseDelaySeconds + (DrumDopplerSeconds * relativeSine)) * _sampleRate;
        return _drumDelay.Read(delaySamples) * (1.0 - (_drumDepth * (1.0 - facing)));
    }

    private void UpdateControl()
    {
        _controlCountdown = ControlInterval - 1;
        double blockSeconds = ControlInterval / _sampleRate;
        (double hornTarget, double drumTarget) = TargetSpeeds();
        HornSpeedHz = Approach(HornSpeedHz, hornTarget, _hornUpSeconds, _hornDownSeconds, blockSeconds);
        DrumSpeedHz = Approach(DrumSpeedHz, drumTarget, _drumUpSeconds, _drumDownSeconds, blockSeconds);

        double hornStep = 2.0 * Math.PI * HornSpeedHz / _sampleRate;
        double drumStep = 2.0 * Math.PI * DrumSpeedHz / _sampleRate;
        _hornStepSine = Math.Sin(hornStep);
        _hornStepCosine = Math.Cos(hornStep);
        _drumStepSine = Math.Sin(drumStep);
        _drumStepCosine = Math.Cos(drumStep);

        // Zeiger gegen Rundungsdrift normieren und die Winkel für die Anzeige mitführen.
        double hornScale = 1.0 / Math.Sqrt((_hornSine * _hornSine) + (_hornCosine * _hornCosine));
        _hornSine *= hornScale;
        _hornCosine *= hornScale;
        double drumScale = 1.0 / Math.Sqrt((_drumSine * _drumSine) + (_drumCosine * _drumCosine));
        _drumSine *= drumScale;
        _drumCosine *= drumScale;
        _hornAngle = Wrap(_hornAngle + (HornSpeedHz * blockSeconds));
        _drumAngle = Wrap(_drumAngle + (DrumSpeedHz * blockSeconds));
    }

    private (double Horn, double Drum) TargetSpeeds()
    {
        if (Speed == RotarySpeed.Stopped)
        {
            return (0.0, 0.0);
        }

        double tempo = Math.Clamp((Speed == RotarySpeed.Fast ? 1.0 : 0.0) + TempoOffset, 0.0, 1.0);
        return (_hornSlowHz + ((_hornFastHz - _hornSlowHz) * tempo), _drumSlowHz + ((_drumFastHz - _drumSlowHz) * tempo));
    }

    private static double Approach(double current, double target, double upSeconds, double downSeconds, double blockSeconds)
    {
        double rampSeconds = target > current ? upSeconds : downSeconds;
        double factor = 1.0 - Math.Exp(-RampSettleFactor * blockSeconds / rampSeconds);
        double next = current + ((target - current) * factor);
        return Math.Abs(target - next) < 1e-6 ? target : next;
    }

    private static double Wrap(double cycles) => cycles - Math.Floor(cycles);

    private double OnePoleCoefficient(double cutoffHz) => 1.0 - Math.Exp(-2.0 * Math.PI * Math.Min(cutoffHz, 0.45 * _sampleRate) / _sampleRate);
}
