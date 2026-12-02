using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Kanal-EQ: Tiefensperre, Tiefen-Kuhschwanz, parametrische Mitte, Höhen-Kuhschwanz, Höhensperre –
/// das, was man an einem Mischpult-Kanal erwartet. Sperren bei 20 Hz bzw. 20 kHz sind aus.
/// </summary>
public sealed class EqualizerEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "eq";

    private const int LowCutIndex = 0;
    private const int LowFrequencyIndex = 1;
    private const int LowGainIndex = 2;
    private const int MidFrequencyIndex = 3;
    private const int MidGainIndex = 4;
    private const int MidQualityIndex = 5;
    private const int HighFrequencyIndex = 6;
    private const int HighGainIndex = 7;
    private const int HighCutIndex = 8;

    private readonly BiquadFilter[] _leftFilters = [new(), new(), new(), new(), new()];
    private readonly BiquadFilter[] _rightFilters = [new(), new(), new(), new(), new()];
    private readonly bool[] _isFilterActive = new bool[5];

    /// <summary>Erzeugt den EQ.</summary>
    public EqualizerEffect()
        : base(
        [
            new("lowCut", new("Low cut", "Tiefensperre"), 20, 500, 20, ParameterUnit.Hertz, IsLogarithmic: true),
            new("lowFrequency", new("Low freq", "Tiefen-Freq."), 40, 500, 100, ParameterUnit.Hertz, IsLogarithmic: true),
            new("lowGain", new("Low", "Tiefen"), -15, 15, 0, ParameterUnit.Decibels),
            new("midFrequency", new("Mid freq", "Mitten-Freq."), 150, 8_000, 1_000, ParameterUnit.Hertz, IsLogarithmic: true),
            new("midGain", new("Mid", "Mitten"), -15, 15, 0, ParameterUnit.Decibels),
            new("midQuality", new("Mid width (Q)", "Mitten-Güte (Q)"), 0.3, 6, 1, ParameterUnit.None, IsLogarithmic: true),
            new("highFrequency", new("High freq", "Höhen-Freq."), 1_500, 16_000, 8_000, ParameterUnit.Hertz, IsLogarithmic: true),
            new("highGain", new("High", "Höhen"), -15, 15, 0, ParameterUnit.Decibels),
            new("highCut", new("High cut", "Höhensperre"), 1_000, 20_000, 20_000, ParameterUnit.Hertz, IsLogarithmic: true),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Signal nach dem EQ für die Spektrum-Anzeige der EQ-Karte.</summary>
    public SampleTap OutputTap { get; } = new(8_192);

    /// <summary>
    /// Frequenzgang des EQ für die angegebenen Parameterwerte in dB – für die Kurve der EQ-Karte. Rechnet mit eigenen
    /// Filtern, berührt also den laufenden Effekt nicht.
    /// </summary>
    public static void ComputeResponse(Func<string, double> parameterValue, double sampleRate, ReadOnlySpan<double> frequenciesHz, Span<double> responseDecibels)
    {
        ArgumentNullException.ThrowIfNull(parameterValue);
        (BiquadFilterType FilterType, double Frequency, double Quality, double Gain, bool IsActive)[] bands =
        [
            (BiquadFilterType.HighPass, parameterValue("lowCut"), 0.707, 0.0, parameterValue("lowCut") > 20.5),
            (BiquadFilterType.LowShelf, parameterValue("lowFrequency"), 0.707, parameterValue("lowGain"), Math.Abs(parameterValue("lowGain")) > 0.05),
            (BiquadFilterType.Peak, parameterValue("midFrequency"), parameterValue("midQuality"), parameterValue("midGain"), Math.Abs(parameterValue("midGain")) > 0.05),
            (BiquadFilterType.HighShelf, parameterValue("highFrequency"), 0.707, parameterValue("highGain"), Math.Abs(parameterValue("highGain")) > 0.05),
            (BiquadFilterType.LowPass, parameterValue("highCut"), 0.707, 0.0, parameterValue("highCut") < 19_500),
        ];
        responseDecibels.Clear();
        BiquadFilter bandFilter = new();
        foreach ((BiquadFilterType filterType, double frequency, double quality, double gain, bool isActive) in bands)
        {
            if (!isActive)
            {
                continue;
            }

            bandFilter.Configure(filterType, frequency, quality, sampleRate, gain);
            for (int frequencyIndex = 0; frequencyIndex < frequenciesHz.Length; frequencyIndex++)
            {
                responseDecibels[frequencyIndex] += bandFilter.MagnitudeDecibelsAt(frequenciesHz[frequencyIndex], sampleRate);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        ConfigureBand(0, BiquadFilterType.HighPass, GetParameter(LowCutIndex), 0.707, 0.0, GetParameter(LowCutIndex) > 20.5);
        ConfigureBand(1, BiquadFilterType.LowShelf, GetParameter(LowFrequencyIndex), 0.707, GetParameter(LowGainIndex), Math.Abs(GetParameter(LowGainIndex)) > 0.05);
        ConfigureBand(2, BiquadFilterType.Peak, GetParameter(MidFrequencyIndex), GetParameter(MidQualityIndex), GetParameter(MidGainIndex), Math.Abs(GetParameter(MidGainIndex)) > 0.05);
        ConfigureBand(3, BiquadFilterType.HighShelf, GetParameter(HighFrequencyIndex), 0.707, GetParameter(HighGainIndex), Math.Abs(GetParameter(HighGainIndex)) > 0.05);
        ConfigureBand(4, BiquadFilterType.LowPass, GetParameter(HighCutIndex), 0.707, 0.0, GetParameter(HighCutIndex) < 19_500);
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        for (int bandIndex = 0; bandIndex < _leftFilters.Length; bandIndex++)
        {
            _leftFilters[bandIndex].Reset();
            _rightFilters[bandIndex].Reset();
        }
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        for (int bandIndex = 0; bandIndex < _isFilterActive.Length; bandIndex++)
        {
            if (!_isFilterActive[bandIndex])
            {
                continue;
            }

            _leftFilters[bandIndex].ProcessBlock(leftChannel);
            _rightFilters[bandIndex].ProcessBlock(rightChannel);
        }

        OutputTap.Write(leftChannel, rightChannel);
    }

    private void ConfigureBand(int bandIndex, BiquadFilterType filterType, double frequencyHz, double quality, double gainDecibels, bool isActive)
    {
        bool wasActive = _isFilterActive[bandIndex];
        _isFilterActive[bandIndex] = isActive;
        _leftFilters[bandIndex].Configure(filterType, frequencyHz, quality, SampleRate, gainDecibels);
        _rightFilters[bandIndex].Configure(filterType, frequencyHz, quality, SampleRate, gainDecibels);
        if (isActive && !wasActive)
        {
            _leftFilters[bandIndex].Reset();
            _rightFilters[bandIndex].Reset();
        }
    }
}

/// <summary>
/// Kompressor mit weichem Knie: Spitzenwert-Erkennung (beide Kanäle gekoppelt), Einschwing- und Ausklingzeit
/// im logarithmischen Bereich, Aufholverstärkung und Mischung für Parallelkompression.
/// Die aktuelle Pegelreduktion wird für die Anzeige veröffentlicht.
/// </summary>
public sealed class CompressorEffect : AudioEffect, IGainReductionSource
{
    /// <summary>Kennung.</summary>
    public const string Kind = "compressor";

    private const int ThresholdIndex = 0;
    private const int RatioIndex = 1;
    private const int AttackIndex = 2;
    private const int ReleaseIndex = 3;
    private const int KneeIndex = 4;
    private const int MakeupIndex = 5;
    private const int MixIndex = 6;

    private double _envelopeDecibels;
    private double _attackCoefficient;
    private double _releaseCoefficient;
    private double _threshold;
    private double _ratio;
    private double _knee;
    private double _makeupGain;
    private double _wetAmount;
    private double _gainReductionDecibels;
    private ISidechainSignal? _sidechainSignal;
    private int _sidechainFilterMode;
    private double _keyFilterState1;
    private double _keyFilterState2;
    private double _lowPassCoefficient;
    private double _highPassCoefficient;

    /// <summary>Erzeugt den Kompressor.</summary>
    public CompressorEffect()
        : base(
        [
            new("threshold", new("Threshold", "Schwelle"), -60, 0, -18, ParameterUnit.Decibels),
            new("ratio", new("Ratio", "Verhältnis"), 1, 20, 4, ParameterUnit.Ratio, IsLogarithmic: true),
            new("attack", new("Attack", "Attack"), 0.1, 100, 10, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("release", new("Release", "Release"), 10, 1_000, 120, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("knee", new("Knee", "Knie"), 0, 12, 6, ParameterUnit.Decibels),
            new("makeup", new("Makeup", "Aufholen"), 0, 24, 0, ParameterUnit.Decibels),
            new("mix", new("Mix", "Mischung"), 0, 100, 100, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Aktuelle Pegelreduktion in dB (positiv), für die Anzeige.</summary>
    public double GainReductionDecibels => Volatile.Read(ref _gainReductionDecibels);

    /// <summary>Sidechain: Signal einer anderen Spur steuert die Pegelreduktion (null = eigenes Signal).</summary>
    public ISidechainSignal? SidechainSignal
    {
        get => Volatile.Read(ref _sidechainSignal);
        set => Volatile.Write(ref _sidechainSignal, value);
    }

    /// <summary>Filter des Steuersignals: 0 = aus, 1 = nur Tiefen (Kick), 2 = nur Höhen.</summary>
    public int SidechainFilterMode
    {
        get => Volatile.Read(ref _sidechainFilterMode);
        set => Volatile.Write(ref _sidechainFilterMode, Math.Clamp(value, 0, 2));
    }

    // 20 · log10(2): dB je Verdopplung.
    private const double DecibelsPerOctave = 6.020599913279624;

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        _lowPassCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * 150.0 / sampleRate);
        _highPassCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * 2_000.0 / sampleRate);
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _threshold = GetParameter(ThresholdIndex);
        _ratio = GetParameter(RatioIndex);
        _knee = GetParameter(KneeIndex);
        _makeupGain = AudioMath.DecibelsToGain(GetParameter(MakeupIndex));
        _wetAmount = GetParameter(MixIndex) / 100.0;
        _attackCoefficient = Math.Exp(-1.0 / (GetParameter(AttackIndex) * 0.001 * SampleRate));
        _releaseCoefficient = Math.Exp(-1.0 / (GetParameter(ReleaseIndex) * 0.001 * SampleRate));
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        _envelopeDecibels = -120.0;
        _keyFilterState1 = 0.0;
        _keyFilterState2 = 0.0;
        Volatile.Write(ref _gainReductionDecibels, 0.0);
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        double maximumReduction = 0.0;
        ISidechainSignal? sidechain = SidechainSignal;
        ReadOnlySpan<float> keyLeft = leftChannel;
        ReadOnlySpan<float> keyRight = rightChannel;
        if (sidechain is not null && sidechain.TryGetBlock(timing.TimelineSample, leftChannel.Length, out ReadOnlySpan<float> sidechainLeft, out ReadOnlySpan<float> sidechainRight))
        {
            keyLeft = sidechainLeft;
            keyRight = sidechainRight;
        }
        int filterMode = SidechainFilterMode;
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            double inputLeft = leftChannel[frameIndex];
            double inputRight = rightChannel[frameIndex];
            double peakLevel = KeyLevel(keyLeft[frameIndex], keyRight[frameIndex], filterMode);
            double inputDecibels = peakLevel > 1e-6 ? DecibelsPerOctave * Math.Log2(peakLevel) : -120.0;
            double coefficient = inputDecibels > _envelopeDecibels ? _attackCoefficient : _releaseCoefficient;
            _envelopeDecibels = inputDecibels + (coefficient * (_envelopeDecibels - inputDecibels));

            double reductionDecibels = ComputeGainReduction(_envelopeDecibels);
            maximumReduction = Math.Max(maximumReduction, reductionDecibels);

            // 10^(−dB/20) über die schnelle Zweierpotenz (Fehler unter 10⁻⁷); ohne Reduktion nur die Aufholverstärkung.
            double gain = (reductionDecibels > 0.0 ? AudioMath.FastExp2(-reductionDecibels / DecibelsPerOctave) : 1.0) * _makeupGain;
            double wetGain = (_wetAmount * gain) + (1.0 - _wetAmount);
            leftChannel[frameIndex] = (float)(inputLeft * wetGain);
            rightChannel[frameIndex] = (float)(inputRight * wetGain);
        }

        Volatile.Write(ref _gainReductionDecibels, maximumReduction);
    }

    // Steuerpegel; mit Filter zwei einpolige Stufen auf der Mono-Summe (Tiefpass) bzw. deren Rest (Hochpass).
    private double KeyLevel(float left, float right, int filterMode)
    {
        if (filterMode == 0)
        {
            return Math.Max(Math.Abs(left), Math.Abs(right));
        }

        double mono = (left + right) * 0.5;
        if (filterMode == 1)
        {
            _keyFilterState1 += _lowPassCoefficient * (mono - _keyFilterState1);
            _keyFilterState2 += _lowPassCoefficient * (_keyFilterState1 - _keyFilterState2);
            return Math.Abs(_keyFilterState2) * 2.0;
        }

        _keyFilterState1 += _highPassCoefficient * (mono - _keyFilterState1);
        return Math.Abs(mono - _keyFilterState1) * 2.0;
    }

    /// <summary>Pegelreduktion in dB für einen Eingangspegel (weiches Knie, quadratischer Übergang).</summary>
    private double ComputeGainReduction(double levelDecibels) => GainReduction(levelDecibels, _threshold, _ratio, _knee);

    /// <summary>
    /// Kennlinie des Kompressors: Pegelreduktion in dB (positiv) für einen Pegel, eine Schwelle, ein Verhältnis und
    /// ein Knie – dieselbe Rechnung wie im Effekt, auch für das Bild auf der Gerätekarte.
    /// </summary>
    public static double GainReduction(double levelDecibels, double thresholdDecibels, double ratio, double kneeDecibels)
    {
        double overshoot = levelDecibels - thresholdDecibels;
        double slope = 1.0 - (1.0 / Math.Max(1.0, ratio));
        if (kneeDecibels > 0.0 && Math.Abs(overshoot) <= kneeDecibels / 2.0)
        {
            double kneePosition = overshoot + (kneeDecibels / 2.0);
            return slope * kneePosition * kneePosition / (2.0 * kneeDecibels);
        }

        return overshoot > 0.0 ? slope * overshoot : 0.0;
    }
}

/// <summary>
/// Brickwall-Limiter mit 1,5 ms Vorausschau: Die Verstärkung sinkt rechtzeitig vor einer Spitze, sodass
/// die Obergrenze (Ceiling) nicht überschritten wird. Ideal als letztes Glied im Master gegen Übersteuerung.
/// </summary>
public sealed class LimiterEffect : AudioEffect, IGainReductionSource
{
    /// <summary>Kennung.</summary>
    public const string Kind = "limiter";

    private const int InputGainIndex = 0;
    private const int CeilingIndex = 1;
    private const int ReleaseIndex = 2;
    private const double LookaheadSeconds = 0.0015;

    private float[] _leftDelay = [];
    private float[] _rightDelay = [];
    private int _delayLength;
    private int _writeIndex;
    private double _currentGain = 1.0;
    private double _gainStep;
    private int _rampSamplesRemaining;
    private double _inputGain;
    private double _ceiling;
    private double _releaseCoefficient;
    private double _gainReductionDecibels;

    /// <summary>Erzeugt den Limiter.</summary>
    public LimiterEffect()
        : base(
        [
            new("inputGain", new("Gain", "Verstärkung"), -12, 18, 0, ParameterUnit.Decibels),
            new("ceiling", new("Ceiling", "Obergrenze"), -12, 0, -0.3, ParameterUnit.Decibels),
            new("release", new("Release", "Release"), 10, 500, 80, ParameterUnit.Milliseconds, IsLogarithmic: true),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Aktuelle Pegelreduktion in dB (positiv).</summary>
    public double GainReductionDecibels => Volatile.Read(ref _gainReductionDecibels);

    /// <inheritdoc />
    /// <inheritdoc />
    protected override int ProcessingLatencySamples => _delayLength;

    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        _delayLength = Math.Max(1, (int)(LookaheadSeconds * sampleRate));
        _leftDelay = new float[_delayLength];
        _rightDelay = new float[_delayLength];
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _inputGain = AudioMath.DecibelsToGain(GetParameter(InputGainIndex));
        _ceiling = AudioMath.DecibelsToGain(GetParameter(CeilingIndex));
        _releaseCoefficient = Math.Exp(-1.0 / (GetParameter(ReleaseIndex) * 0.001 * SampleRate));
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        Array.Clear(_leftDelay);
        Array.Clear(_rightDelay);
        _currentGain = 1.0;
        _rampSamplesRemaining = 0;
        _writeIndex = 0;
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        double lowestGain = 1.0;
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            double inputLeft = leftChannel[frameIndex] * _inputGain;
            double inputRight = rightChannel[frameIndex] * _inputGain;
            double peakLevel = Math.Max(Math.Abs(inputLeft), Math.Abs(inputRight));
            double requiredGain = peakLevel > _ceiling ? _ceiling / peakLevel : 1.0;

            // Abwärts: linear innerhalb der Vorausschau erreichen; aufwärts: exponentiell zurück.
            double targetDuringRamp = _currentGain + (_gainStep * _rampSamplesRemaining);
            if (requiredGain < Math.Min(_currentGain, targetDuringRamp))
            {
                _gainStep = (requiredGain - _currentGain) / _delayLength;
                _rampSamplesRemaining = _delayLength;
            }

            if (_rampSamplesRemaining > 0)
            {
                _currentGain += _gainStep;
                _rampSamplesRemaining--;
            }
            else
            {
                _currentGain = 1.0 + ((_currentGain - 1.0) * _releaseCoefficient);
            }

            double delayedLeft = _leftDelay[_writeIndex];
            double delayedRight = _rightDelay[_writeIndex];
            _leftDelay[_writeIndex] = (float)inputLeft;
            _rightDelay[_writeIndex] = (float)inputRight;
            _writeIndex = (_writeIndex + 1) % _delayLength;

            // Sicherheitsnetz: nie über die Obergrenze.
            leftChannel[frameIndex] = (float)Math.Clamp(delayedLeft * _currentGain, -_ceiling, _ceiling);
            rightChannel[frameIndex] = (float)Math.Clamp(delayedRight * _currentGain, -_ceiling, _ceiling);
            lowestGain = Math.Min(lowestGain, _currentGain);
        }

        Volatile.Write(ref _gainReductionDecibels, -20.0 * Math.Log10(Math.Max(lowestGain, 1e-6)));
    }
}
