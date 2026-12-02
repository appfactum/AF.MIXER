namespace AF.Mixer.Dsp.Effects;

/// <summary>Effekt mit Pegelreduktion (Anzeige im Geräte-Kasten).</summary>
public interface IGainReductionSource
{
    /// <summary>Aktuelle Pegelreduktion in dB (positiv).</summary>
    double GainReductionDecibels { get; }
}

/// <summary>
/// Noise-Gate: Unter der Schwelle wird das Signal auf „Bereich“ abgesenkt (Brummen, Übersprechen, Atem zwischen
/// Phrasen). Mit Halten und 4 dB Hysterese, damit das Gate bei ausklingenden Tönen nicht flattert.
/// </summary>
public sealed class GateEffect : AudioEffect, IGainReductionSource
{
    /// <summary>Kennung.</summary>
    public const string Kind = "gate";

    private const int ThresholdIndex = 0;
    private const int RangeIndex = 1;
    private const int AttackIndex = 2;
    private const int HoldIndex = 3;
    private const int ReleaseIndex = 4;
    private const double HysteresisDecibels = 4.0;

    private double _openThreshold;
    private double _closeThreshold;
    private double _floorGain;
    private double _attackCoefficient;
    private double _releaseCoefficient;
    private double _detectorRelease;
    private int _holdSamples;
    private double _envelope;
    private double _gain = 1.0;
    private bool _isOpen;
    private int _holdRemaining;
    private double _gainReductionDecibels;

    /// <summary>Erzeugt das Gate.</summary>
    public GateEffect()
        : base(
        [
            new("threshold", new("Threshold", "Schwelle"), -80, 0, -45, ParameterUnit.Decibels),
            new("range", new("Range", "Bereich"), -80, 0, -60, ParameterUnit.Decibels),
            new("attack", new("Attack", "Attack"), 0.1, 50, 1, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("hold", new("Hold", "Halten"), 0, 500, 40, ParameterUnit.Milliseconds),
            new("release", new("Release", "Release"), 5, 1_000, 120, ParameterUnit.Milliseconds, IsLogarithmic: true),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <inheritdoc />
    public double GainReductionDecibels => Volatile.Read(ref _gainReductionDecibels);

    /// <summary>True, solange das Gate offen ist.</summary>
    public bool IsOpen => Volatile.Read(ref _isOpen);

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize) => _detectorRelease = Math.Exp(-1.0 / (0.01 * sampleRate));

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _openThreshold = AudioMath.DecibelsToGain(GetParameter(ThresholdIndex));
        _closeThreshold = AudioMath.DecibelsToGain(GetParameter(ThresholdIndex) - HysteresisDecibels);
        _floorGain = AudioMath.DecibelsToGain(GetParameter(RangeIndex));
        _attackCoefficient = Math.Exp(-1.0 / (GetParameter(AttackIndex) * 0.001 * SampleRate));
        _releaseCoefficient = Math.Exp(-1.0 / (GetParameter(ReleaseIndex) * 0.001 * SampleRate));
        _holdSamples = (int)(GetParameter(HoldIndex) * 0.001 * SampleRate);
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        _envelope = 0.0;
        _gain = _floorGain > 0 ? _floorGain : 1.0;
        _isOpen = false;
        _holdRemaining = 0;
        Volatile.Write(ref _gainReductionDecibels, 0.0);
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        double lowestGain = 1.0;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            double level = Math.Max(Math.Abs(leftChannel[frame]), Math.Abs(rightChannel[frame]));
            _envelope = level > _envelope ? level : level + (_detectorRelease * (_envelope - level));
            if (_envelope >= _openThreshold)
            {
                _isOpen = true;
                _holdRemaining = _holdSamples;
            }
            else if (_isOpen && _envelope < _closeThreshold)
            {
                if (_holdRemaining > 0)
                {
                    _holdRemaining--;
                }
                else
                {
                    _isOpen = false;
                }
            }

            double target = _isOpen ? 1.0 : _floorGain;
            double coefficient = target > _gain ? _attackCoefficient : _releaseCoefficient;
            _gain = target + (coefficient * (_gain - target));
            leftChannel[frame] = (float)(leftChannel[frame] * _gain);
            rightChannel[frame] = (float)(rightChannel[frame] * _gain);
            lowestGain = Math.Min(lowestGain, _gain);
        }

        Volatile.Write(ref _gainReductionDecibels, -AudioMath.GainToDecibels(Math.Max(1e-6, lowestGain)));
    }
}

/// <summary>
/// De-Esser: senkt nur die Zischlaute (S, Z, Sch) ab. Ein Hochpass über der eingestellten Frequenz steuert die
/// Absenkung, und nur der Höhenanteil (Linkwitz-Riley-Weiche) wird leiser – der Rest der Stimme bleibt im Pegel
/// unberührt.
/// </summary>
public sealed class DeEsserEffect : AudioEffect, IGainReductionSource
{
    /// <summary>Kennung.</summary>
    public const string Kind = "deesser";

    private const int FrequencyIndex = 0;
    private const int ThresholdIndex = 1;
    private const int RangeIndex = 2;
    private const int ListenIndex = 3;
    private const double Ratio = 4.0;

    private readonly BiquadFilter _detector = new();

    // Linkwitz-Riley-Weiche 4. Ordnung je Kanal: [0,1] Tiefpass, [2,3] Hochpass.
    private readonly BiquadFilter[] _leftSplit = [new(), new(), new(), new()];
    private readonly BiquadFilter[] _rightSplit = [new(), new(), new(), new()];
    private double _threshold;
    private double _maximumReduction;
    private bool _isListening;
    private double _envelopeDecibels = -120.0;
    private double _attack;
    private double _release;
    private double _gainReductionDecibels;

    /// <summary>Erzeugt den De-Esser.</summary>
    public DeEsserEffect()
        : base(
        [
            new("frequency", new("Frequency", "Frequenz"), 2_000, 12_000, 6_000, ParameterUnit.Hertz, IsLogarithmic: true),
            new("threshold", new("Threshold", "Schwelle"), -50, 0, -24, ParameterUnit.Decibels),
            new("range", new("Range", "Bereich"), 0, 20, 8, ParameterUnit.Decibels),
            new("listen", new("Listen", "Abhören"), 0, 1, 0, ParameterUnit.None, StepCount: 1),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <inheritdoc />
    public double GainReductionDecibels => Volatile.Read(ref _gainReductionDecibels);

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        _attack = Math.Exp(-1.0 / (0.0005 * sampleRate));
        _release = Math.Exp(-1.0 / (0.06 * sampleRate));
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        double frequency = GetParameter(FrequencyIndex);
        _detector.Configure(BiquadFilterType.HighPass, frequency, 0.707, SampleRate);
        for (int index = 0; index < 4; index++)
        {
            BiquadFilterType type = index < 2 ? BiquadFilterType.LowPass : BiquadFilterType.HighPass;
            _leftSplit[index].Configure(type, frequency, 0.7071, SampleRate);
            _rightSplit[index].Configure(type, frequency, 0.7071, SampleRate);
        }
        _threshold = GetParameter(ThresholdIndex);
        _maximumReduction = GetParameter(RangeIndex);
        _isListening = GetParameter(ListenIndex) >= 0.5;
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        _detector.Reset();
        for (int index = 0; index < 4; index++)
        {
            _leftSplit[index].Reset();
            _rightSplit[index].Reset();
        }

        _envelopeDecibels = -120.0;
        Volatile.Write(ref _gainReductionDecibels, 0.0);
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        double maximum = 0.0;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            double left = leftChannel[frame];
            double right = rightChannel[frame];
            double key = Math.Abs(_detector.Process((left + right) * 0.5));
            double keyDecibels = key > 1e-6 ? 20.0 * Math.Log10(key) : -120.0;
            double coefficient = keyDecibels > _envelopeDecibels ? _attack : _release;
            _envelopeDecibels = keyDecibels + (coefficient * (_envelopeDecibels - keyDecibels));
            double reduction = Math.Clamp((_envelopeDecibels - _threshold) * (1.0 - (1.0 / Ratio)), 0.0, _maximumReduction);
            maximum = Math.Max(maximum, reduction);
            double gain = AudioMath.DecibelsToGain(-reduction);
            // Tiefen und Höhen sind bei Linkwitz-Riley gleichphasig: ihre Summe hat überall den Pegel des Eingangs.
            double lowLeft = _leftSplit[1].Process(_leftSplit[0].Process(left));
            double highLeft = _leftSplit[3].Process(_leftSplit[2].Process(left));
            double lowRight = _rightSplit[1].Process(_rightSplit[0].Process(right));
            double highRight = _rightSplit[3].Process(_rightSplit[2].Process(right));
            if (_isListening)
            {
                leftChannel[frame] = (float)highLeft;
                rightChannel[frame] = (float)highRight;
            }
            else
            {
                leftChannel[frame] = (float)(lowLeft + (gain * highLeft));
                rightChannel[frame] = (float)(lowRight + (gain * highRight));
            }
        }

        _detector.FlushDenormals();
        for (int index = 0; index < 4; index++)
        {
            _leftSplit[index].FlushDenormals();
            _rightSplit[index].FlushDenormals();
        }

        Volatile.Write(ref _gainReductionDecibels, maximum);
    }
}

/// <summary>
/// Dreiband-Kompressor: Linkwitz-Riley-Weichen (4. Ordnung, phasenrichtig summiert) teilen in Tiefen, Mitten und Höhen;
/// jedes Band hat eigene Schwelle und Verstärkung, Verhältnis und Zeiten gelten für alle. Für Mastering und Bus.
/// </summary>
public sealed class MultibandCompressorEffect : AudioEffect, IGainReductionSource
{
    /// <summary>Kennung.</summary>
    public const string Kind = "multiband";

    private const int LowCrossoverIndex = 0;
    private const int HighCrossoverIndex = 1;
    private const int LowThresholdIndex = 2;
    private const int MidThresholdIndex = 3;
    private const int HighThresholdIndex = 4;
    private const int RatioIndex = 5;
    private const int AttackIndex = 6;
    private const int ReleaseIndex = 7;
    private const int LowGainIndex = 8;
    private const int MidGainIndex = 9;
    private const int HighGainIndex = 10;

    private readonly Crossover[] _crossovers = [new(), new()];
    private readonly double[] _envelopes = new double[6];
    private readonly double[] _thresholds = new double[3];
    private readonly double[] _bandLevels = [-120.0, -120.0, -120.0];
    private readonly double[] _bandReductions = new double[3];
    private readonly double[] _gains = new double[3];
    private double _ratioSlope;
    private double _attack;
    private double _release;
    private double _gainReductionDecibels;

    /// <summary>Erzeugt den Kompressor.</summary>
    public MultibandCompressorEffect()
        : base(
        [
            new("lowCrossover", new("Low / mid", "Tiefen / Mitten"), 60, 1_000, 200, ParameterUnit.Hertz, IsLogarithmic: true),
            new("highCrossover", new("Mid / high", "Mitten / Höhen"), 1_000, 12_000, 3_000, ParameterUnit.Hertz, IsLogarithmic: true),
            new("lowThreshold", new("Low threshold", "Schwelle Tiefen"), -60, 0, -18, ParameterUnit.Decibels),
            new("midThreshold", new("Mid threshold", "Schwelle Mitten"), -60, 0, -18, ParameterUnit.Decibels),
            new("highThreshold", new("High threshold", "Schwelle Höhen"), -60, 0, -18, ParameterUnit.Decibels),
            new("ratio", new("Ratio", "Verhältnis"), 1, 10, 3, ParameterUnit.Ratio, IsLogarithmic: true),
            new("attack", new("Attack", "Attack"), 0.5, 100, 10, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("release", new("Release", "Release"), 20, 1_000, 150, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("lowGain", new("Low gain", "Verstärkung Tiefen"), -12, 12, 0, ParameterUnit.Decibels),
            new("midGain", new("Mid gain", "Verstärkung Mitten"), -12, 12, 0, ParameterUnit.Decibels),
            new("highGain", new("High gain", "Verstärkung Höhen"), -12, 12, 0, ParameterUnit.Decibels),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <inheritdoc />
    public double GainReductionDecibels => Volatile.Read(ref _gainReductionDecibels);

    /// <summary>Pegel eines Bandes (0 Tiefen, 1 Mitten, 2 Höhen) im letzten Block in dB (Hüllkurve).</summary>
    public double BandLevelDecibels(int band) => Volatile.Read(ref _bandLevels[Math.Clamp(band, 0, 2)]);

    /// <summary>Größte Pegelreduktion eines Bandes im letzten Block in dB (positiv).</summary>
    public double BandGainReductionDecibels(int band) => Volatile.Read(ref _bandReductions[Math.Clamp(band, 0, 2)]);

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        double low = GetParameter(LowCrossoverIndex);
        double high = Math.Max(low * 1.5, GetParameter(HighCrossoverIndex));
        _crossovers[0].Configure(low, high, SampleRate);
        _crossovers[1].Configure(low, high, SampleRate);
        _thresholds[0] = GetParameter(LowThresholdIndex);
        _thresholds[1] = GetParameter(MidThresholdIndex);
        _thresholds[2] = GetParameter(HighThresholdIndex);
        _gains[0] = AudioMath.DecibelsToGain(GetParameter(LowGainIndex));
        _gains[1] = AudioMath.DecibelsToGain(GetParameter(MidGainIndex));
        _gains[2] = AudioMath.DecibelsToGain(GetParameter(HighGainIndex));
        _ratioSlope = 1.0 - (1.0 / GetParameter(RatioIndex));
        _attack = Math.Exp(-1.0 / (GetParameter(AttackIndex) * 0.001 * SampleRate));
        _release = Math.Exp(-1.0 / (GetParameter(ReleaseIndex) * 0.001 * SampleRate));
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        _crossovers[0].Reset();
        _crossovers[1].Reset();
        Array.Fill(_envelopes, -120.0);
        Volatile.Write(ref _gainReductionDecibels, 0.0);
        for (int band = 0; band < 3; band++)
        {
            Volatile.Write(ref _bandLevels[band], -120.0);
            Volatile.Write(ref _bandReductions[band], 0.0);
        }
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        Span<double> bandsLeft = stackalloc double[3];
        Span<double> bandsRight = stackalloc double[3];
        Span<double> bandLevels = stackalloc double[3] { -120.0, -120.0, -120.0 };
        Span<double> bandReductions = stackalloc double[3];
        double maximum = 0.0;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            _crossovers[0].Split(leftChannel[frame], bandsLeft);
            _crossovers[1].Split(rightChannel[frame], bandsRight);
            double outputLeft = 0.0;
            double outputRight = 0.0;
            for (int band = 0; band < 3; band++)
            {
                double level = Math.Max(Math.Abs(bandsLeft[band]), Math.Abs(bandsRight[band]));
                double levelDecibels = level > 1e-6 ? 20.0 * Math.Log10(level) : -120.0;
                double coefficient = levelDecibels > _envelopes[band] ? _attack : _release;
                _envelopes[band] = levelDecibels + (coefficient * (_envelopes[band] - levelDecibels));
                double reduction = Math.Max(0.0, (_envelopes[band] - _thresholds[band]) * _ratioSlope);
                maximum = Math.Max(maximum, reduction);
                bandLevels[band] = Math.Max(bandLevels[band], _envelopes[band]);
                bandReductions[band] = Math.Max(bandReductions[band], reduction);
                double gain = AudioMath.DecibelsToGain(-reduction) * _gains[band];
                outputLeft += bandsLeft[band] * gain;
                outputRight += bandsRight[band] * gain;
            }

            leftChannel[frame] = (float)outputLeft;
            rightChannel[frame] = (float)outputRight;
        }

        _crossovers[0].FlushDenormals();
        _crossovers[1].FlushDenormals();
        Volatile.Write(ref _gainReductionDecibels, maximum);
        for (int band = 0; band < 3; band++)
        {
            Volatile.Write(ref _bandLevels[band], bandLevels[band]);
            Volatile.Write(ref _bandReductions[band], bandReductions[band]);
        }
    }

    // Dreiband-Weiche eines Kanals: LR4 bei f1 und f2; das Tiefenband durchläuft den Allpass von f2, damit die Summe
    // aller Bänder (ohne Kompression) nur in der Phase vom Eingang abweicht.
    private sealed class Crossover
    {
        private readonly BiquadFilter[] _lowPass1 = [new(), new()];
        private readonly BiquadFilter[] _highPass1 = [new(), new()];
        private readonly BiquadFilter[] _lowPass2 = [new(), new()];
        private readonly BiquadFilter[] _highPass2 = [new(), new()];
        private readonly BiquadFilter _lowAllPass = new();

        public void Configure(double low, double high, double sampleRate)
        {
            foreach (BiquadFilter filter in _lowPass1)
            {
                filter.Configure(BiquadFilterType.LowPass, low, 0.7071, sampleRate);
            }

            foreach (BiquadFilter filter in _highPass1)
            {
                filter.Configure(BiquadFilterType.HighPass, low, 0.7071, sampleRate);
            }

            foreach (BiquadFilter filter in _lowPass2)
            {
                filter.Configure(BiquadFilterType.LowPass, high, 0.7071, sampleRate);
            }

            foreach (BiquadFilter filter in _highPass2)
            {
                filter.Configure(BiquadFilterType.HighPass, high, 0.7071, sampleRate);
            }

            _lowAllPass.Configure(BiquadFilterType.AllPass, high, 0.7071, sampleRate);
        }

        public void Split(double input, Span<double> bands)
        {
            double low = _lowPass1[1].Process(_lowPass1[0].Process(input));
            double rest = _highPass1[1].Process(_highPass1[0].Process(input));
            bands[0] = _lowAllPass.Process(low);
            bands[1] = _lowPass2[1].Process(_lowPass2[0].Process(rest));
            bands[2] = _highPass2[1].Process(_highPass2[0].Process(rest));
        }

        public void Reset()
        {
            foreach (BiquadFilter filter in _lowPass1.Concat(_highPass1).Concat(_lowPass2).Concat(_highPass2))
            {
                filter.Reset();
            }

            _lowAllPass.Reset();
        }

        public void FlushDenormals()
        {
            for (int index = 0; index < 2; index++)
            {
                _lowPass1[index].FlushDenormals();
                _highPass1[index].FlushDenormals();
                _lowPass2[index].FlushDenormals();
                _highPass2[index].FlushDenormals();
            }

            _lowAllPass.FlushDenormals();
        }
    }
}
