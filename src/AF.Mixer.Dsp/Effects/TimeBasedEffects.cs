using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Algorithmischer Hall: Vorverzögerung, vier Diffusions-Allpässe und ein Feedback-Delay-Netz aus acht Leitungen
/// mit Hadamard-Matrix, frequenzabhängiger Dämpfung und leichter Modulation (verhindert metallisches Klingeln).
/// Die Nachhallzeit wird in Sekunden (RT60) eingestellt.
/// </summary>
public sealed class ReverbEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "reverb";

    private const int LineCount = 8;
    private const int SizeIndex = 0;
    private const int DecayIndex = 1;
    private const int DampingIndex = 2;
    private const int PreDelayIndex = 3;
    private const int LowCutIndex = 4;
    private const int WidthIndex = 5;
    private const int MixIndex = 6;
    private const double MaximumSizeFactor = 2.0;
    private static readonly double[] BaseLineSeconds = [0.0297, 0.0371, 0.0411, 0.0437, 0.0533, 0.0599, 0.0677, 0.0731];
    private static readonly double[] DiffuserSeconds = [0.0047, 0.0036, 0.0127, 0.0093];

    private readonly FractionalDelayLine[] _lines = [.. Enumerable.Range(0, LineCount).Select(_ => new FractionalDelayLine())];
    private readonly double[] _lineDelaySamples = new double[LineCount];
    private readonly double[] _lineFeedbackGains = new double[LineCount];
    private readonly double[] _lineDampingStates = new double[LineCount];
    private readonly double[] _lineOutputs = new double[LineCount];
    private readonly FractionalDelayLine[] _diffusers = [.. Enumerable.Range(0, 4).Select(_ => new FractionalDelayLine())];
    private readonly double[] _diffuserDelaySamples = new double[4];
    private readonly FractionalDelayLine _preDelay = new();
    private readonly BiquadFilter _leftLowCut = new();
    private readonly BiquadFilter _rightLowCut = new();
    private double _preDelaySamples;
    private double _dampingCoefficient;
    private double _wetAmount;
    private double _width;
    private double _modulationPhase;

    /// <summary>Erzeugt den Hall.</summary>
    public ReverbEffect()
        : base(
        [
            new("size", new("Size", "Größe"), 0, 100, 60, ParameterUnit.Percent),
            new("decay", new("Decay", "Nachhall"), 0.2, 15, 2.4, ParameterUnit.Seconds, IsLogarithmic: true),
            new("damping", new("Damping", "Dämpfung"), 0, 100, 45, ParameterUnit.Percent),
            new("preDelay", new("Pre-delay", "Vorverzögerung"), 0, 200, 20, ParameterUnit.Milliseconds),
            new("lowCut", new("Low cut", "Tiefensperre"), 20, 1_000, 180, ParameterUnit.Hertz, IsLogarithmic: true),
            new("width", new("Width", "Breite"), 0, 100, 100, ParameterUnit.Percent),
            new("mix", new("Mix", "Mischung"), 0, 100, 25, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        for (int lineIndex = 0; lineIndex < LineCount; lineIndex++)
        {
            _lines[lineIndex].Prepare((int)(BaseLineSeconds[lineIndex] * MaximumSizeFactor * sampleRate) + 64);
        }

        for (int diffuserIndex = 0; diffuserIndex < _diffusers.Length; diffuserIndex++)
        {
            _diffuserDelaySamples[diffuserIndex] = DiffuserSeconds[diffuserIndex] * sampleRate;
            _diffusers[diffuserIndex].Prepare((int)_diffuserDelaySamples[diffuserIndex] + 8);
        }

        _preDelay.Prepare((int)(0.21 * sampleRate));
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        double sizeFactor = 0.5 + (GetParameter(SizeIndex) / 100.0 * (MaximumSizeFactor - 0.5));
        double decaySeconds = GetParameter(DecayIndex);
        for (int lineIndex = 0; lineIndex < LineCount; lineIndex++)
        {
            double delaySeconds = BaseLineSeconds[lineIndex] * sizeFactor;
            _lineDelaySamples[lineIndex] = delaySeconds * SampleRate;

            // RT60: nach „decaySeconds“ ist der Pegel um 60 dB gefallen.
            _lineFeedbackGains[lineIndex] = Math.Pow(10.0, -3.0 * delaySeconds / decaySeconds);
        }

        _dampingCoefficient = 0.05 + (GetParameter(DampingIndex) / 100.0 * 0.6);
        _preDelaySamples = Math.Max(2.0, GetParameter(PreDelayIndex) * 0.001 * SampleRate);
        _leftLowCut.Configure(BiquadFilterType.HighPass, GetParameter(LowCutIndex), 0.707, SampleRate);
        _rightLowCut.Configure(BiquadFilterType.HighPass, GetParameter(LowCutIndex), 0.707, SampleRate);
        _wetAmount = GetParameter(MixIndex) / 100.0;
        _width = GetParameter(WidthIndex) / 100.0;
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        foreach (FractionalDelayLine line in _lines)
        {
            line.Clear();
        }

        foreach (FractionalDelayLine diffuser in _diffusers)
        {
            diffuser.Clear();
        }

        _preDelay.Clear();
        Array.Clear(_lineDampingStates);
        Array.Clear(_lineOutputs);
        _leftLowCut.Reset();
        _rightLowCut.Reset();
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        const double DiffusionGain = 0.6;
        const double HadamardScale = 0.35355339059327373;
        double modulationIncrement = 0.37 / SampleRate;

        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            double dryLeft = leftChannel[frameIndex];
            double dryRight = rightChannel[frameIndex];
            _preDelay.Write((dryLeft + dryRight) * 0.5);
            double diffusedSample = _preDelay.Read(_preDelaySamples);

            // Diffusion: Schroeder-Allpässe verteilen den Impuls zeitlich.
            for (int diffuserIndex = 0; diffuserIndex < _diffusers.Length; diffuserIndex++)
            {
                double delayedSample = _diffusers[diffuserIndex].Read(_diffuserDelaySamples[diffuserIndex]);
                double feedbackSample = diffusedSample + (DiffusionGain * delayedSample);
                _diffusers[diffuserIndex].Write(feedbackSample);
                diffusedSample = delayedSample - (DiffusionGain * feedbackSample);
            }

            _modulationPhase += modulationIncrement;
            if (_modulationPhase >= 1.0)
            {
                _modulationPhase -= 1.0;
            }

            double modulation = SineTable.Lookup(_modulationPhase) * 0.0007 * SampleRate;
            for (int lineIndex = 0; lineIndex < LineCount; lineIndex++)
            {
                double lineModulation = lineIndex < 2 ? (lineIndex == 0 ? modulation : -modulation) : 0.0;
                double lineSample = _lines[lineIndex].Read(_lineDelaySamples[lineIndex] + lineModulation);
                _lineDampingStates[lineIndex] += (lineSample - _lineDampingStates[lineIndex]) * (1.0 - _dampingCoefficient);
                _lineOutputs[lineIndex] = _lineDampingStates[lineIndex] * _lineFeedbackGains[lineIndex];
            }

            // Schnelle Hadamard-Transformation (8 × 8), energieerhaltend.
            HadamardInPlace(_lineOutputs);
            double wetLeft = 0.0;
            double wetRight = 0.0;
            for (int lineIndex = 0; lineIndex < LineCount; lineIndex++)
            {
                double mixedSample = _lineOutputs[lineIndex] * HadamardScale;
                double inputSign = (lineIndex & 1) == 0 ? 1.0 : -1.0;
                _lines[lineIndex].Write(mixedSample + (diffusedSample * inputSign * 0.5));
                if ((lineIndex & 1) == 0)
                {
                    wetLeft += mixedSample;
                }
                else
                {
                    wetRight += mixedSample;
                }
            }

            wetLeft = _leftLowCut.Process(wetLeft);
            wetRight = _rightLowCut.Process(wetRight);
            double wetMid = (wetLeft + wetRight) * 0.5;
            double wetSide = (wetLeft - wetRight) * 0.5 * _width;
            leftChannel[frameIndex] = (float)((dryLeft * (1.0 - _wetAmount)) + ((wetMid + wetSide) * _wetAmount));
            rightChannel[frameIndex] = (float)((dryRight * (1.0 - _wetAmount)) + ((wetMid - wetSide) * _wetAmount));
        }
    }

    private static void HadamardInPlace(double[] values)
    {
        for (int blockSize = 1; blockSize < values.Length; blockSize *= 2)
        {
            for (int blockStart = 0; blockStart < values.Length; blockStart += blockSize * 2)
            {
                for (int offset = blockStart; offset < blockStart + blockSize; offset++)
                {
                    double firstValue = values[offset];
                    double secondValue = values[offset + blockSize];
                    values[offset] = firstValue + secondValue;
                    values[offset + blockSize] = firstValue - secondValue;
                }
            }
        }
    }
}

/// <summary>
/// Echo/Delay: tempo-synchron (Notenwerte) oder frei in Millisekunden, Rückkopplung mit Hoch- und Tiefpass
/// (jede Wiederholung wird dunkler, wie bei Band-Echos), optional Ping-Pong zwischen links und rechts.
/// </summary>
public sealed class DelayEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "delay";

    private const int SyncIndex = 0;
    private const int TimeIndex = 1;
    private const int FeedbackIndex = 2;
    private const int PingPongIndex = 3;
    private const int LowCutIndex = 4;
    private const int HighCutIndex = 5;
    private const int MixIndex = 6;
    private const double MaximumDelaySeconds = 4.0;

    private readonly FractionalDelayLine _leftLine = new();
    private readonly FractionalDelayLine _rightLine = new();
    private readonly BiquadFilter _leftLowCut = new();
    private readonly BiquadFilter _rightLowCut = new();
    private readonly BiquadFilter _leftHighCut = new();
    private readonly BiquadFilter _rightHighCut = new();
    private readonly ParameterSmoother _delaySamples = new(12_000);
    private double _feedback;
    private double _wetAmount;
    private bool _isPingPong;
    private bool _shouldSnapDelayTime = true;

    /// <summary>Erzeugt das Delay.</summary>
    public DelayEffect()
        : base(
        [
            new("sync", new("Sync", "Takt"), 0, NoteDivisions.All.Count, 6, ParameterUnit.Choice, Choices: [.. NoteDivisions.Names, new("Free (ms)", "Frei (ms)")]),
            new("time", new("Time", "Zeit"), 1, 2_000, 375, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("feedback", new("Feedback", "Rückkopplung"), 0, 95, 35, ParameterUnit.Percent),
            new("pingPong", new("Ping-pong", "Ping-Pong"), 0, 1, 0, ParameterUnit.Choice, Choices: [new("Off", "Aus"), new("On", "Ein")]),
            new("lowCut", new("Low cut", "Tiefensperre"), 20, 2_000, 150, ParameterUnit.Hertz, IsLogarithmic: true),
            new("highCut", new("High cut", "Höhensperre"), 1_000, 20_000, 7_000, ParameterUnit.Hertz, IsLogarithmic: true),
            new("mix", new("Mix", "Mischung"), 0, 100, 25, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        _leftLine.Prepare((int)(MaximumDelaySeconds * sampleRate));
        _rightLine.Prepare((int)(MaximumDelaySeconds * sampleRate));
        _delaySamples.Prepare(sampleRate, 80.0);
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _feedback = GetParameter(FeedbackIndex) / 100.0;
        _wetAmount = GetParameter(MixIndex) / 100.0;
        _isPingPong = ChoiceParameter(PingPongIndex) == 1;
        _leftLowCut.Configure(BiquadFilterType.HighPass, GetParameter(LowCutIndex), 0.707, SampleRate);
        _rightLowCut.Configure(BiquadFilterType.HighPass, GetParameter(LowCutIndex), 0.707, SampleRate);
        _leftHighCut.Configure(BiquadFilterType.LowPass, GetParameter(HighCutIndex), 0.707, SampleRate);
        _rightHighCut.Configure(BiquadFilterType.LowPass, GetParameter(HighCutIndex), 0.707, SampleRate);
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        _leftLine.Clear();
        _rightLine.Clear();
        _leftLowCut.Reset();
        _rightLowCut.Reset();
        _leftHighCut.Reset();
        _rightHighCut.Reset();
        _shouldSnapDelayTime = true;
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        int syncChoice = ChoiceParameter(SyncIndex);
        double delaySeconds = syncChoice < NoteDivisions.All.Count
            ? NoteDivisions.BeatsAt(syncChoice) * timing.SamplesPerBeat / timing.SampleRate
            : GetParameter(TimeIndex) * 0.001;
        _delaySamples.TargetValue = Math.Clamp(delaySeconds, 0.001, MaximumDelaySeconds - 0.01) * SampleRate;
        if (_shouldSnapDelayTime)
        {
            _delaySamples.SnapToTarget();
            _shouldSnapDelayTime = false;
        }

        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            double currentDelay = _delaySamples.NextValue();
            double dryLeft = leftChannel[frameIndex];
            double dryRight = rightChannel[frameIndex];
            double echoLeft = _leftHighCut.Process(_leftLowCut.Process(_leftLine.Read(currentDelay)));
            double echoRight = _rightHighCut.Process(_rightLowCut.Process(_rightLine.Read(currentDelay)));

            if (_isPingPong)
            {
                // Eingang nur links einspeisen, Rückkopplung über Kreuz: Echos springen zwischen den Seiten.
                _leftLine.Write(((dryLeft + dryRight) * 0.5) + (echoRight * _feedback));
                _rightLine.Write(echoLeft * _feedback);
            }
            else
            {
                _leftLine.Write(dryLeft + (echoLeft * _feedback));
                _rightLine.Write(dryRight + (echoRight * _feedback));
            }

            leftChannel[frameIndex] = (float)((dryLeft * (1.0 - (_wetAmount * 0.5))) + (Math.Tanh(echoLeft) * _wetAmount));
            rightChannel[frameIndex] = (float)((dryRight * (1.0 - (_wetAmount * 0.5))) + (Math.Tanh(echoRight) * _wetAmount));
        }
    }
}

/// <summary>
/// Chorus/Flanger: zwei modulierte Verzögerungen mit 90° Phasenversatz zwischen links und rechts.
/// Kurze Grundverzögerung und Rückkopplung ergeben einen Flanger.
/// </summary>
public sealed class ChorusEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "chorus";

    private const int RateIndex = 0;
    private const int DepthIndex = 1;
    private const int BaseDelayIndex = 2;
    private const int FeedbackIndex = 3;
    private const int MixIndex = 4;

    private readonly FractionalDelayLine _leftLine = new();
    private readonly FractionalDelayLine _rightLine = new();
    private double _phase;
    private double _phaseIncrement;
    private double _publishedPhase;
    private double _depthSamples;
    private double _baseDelaySamples;
    private double _feedback;
    private double _wetAmount;
    private double _leftFeedbackSample;
    private double _rightFeedbackSample;

    /// <summary>Erzeugt den Chorus.</summary>
    public ChorusEffect()
        : base(
        [
            new("rate", new("Rate", "Tempo"), 0.05, 8, 0.8, ParameterUnit.Hertz, IsLogarithmic: true),
            new("depth", new("Depth", "Tiefe"), 0.1, 10, 3, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("delay", new("Delay", "Verzögerung"), 0.5, 30, 12, ParameterUnit.Milliseconds, IsLogarithmic: true),
            new("feedback", new("Feedback", "Rückkopplung"), -90, 90, 0, ParameterUnit.Percent),
            new("mix", new("Mix", "Mischung"), 0, 100, 50, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Stellung des LFO (0…1; links Sinus, rechts Kosinus) beim letzten Block.</summary>
    public double LfoPhase => Volatile.Read(ref _publishedPhase);

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        _leftLine.Prepare((int)(0.05 * sampleRate));
        _rightLine.Prepare((int)(0.05 * sampleRate));
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _phaseIncrement = GetParameter(RateIndex) / SampleRate;
        _depthSamples = GetParameter(DepthIndex) * 0.001 * SampleRate;
        _baseDelaySamples = GetParameter(BaseDelayIndex) * 0.001 * SampleRate;
        _feedback = GetParameter(FeedbackIndex) / 100.0;
        _wetAmount = GetParameter(MixIndex) / 100.0;
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        _leftLine.Clear();
        _rightLine.Clear();
        _leftFeedbackSample = 0.0;
        _rightFeedbackSample = 0.0;
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            _phase += _phaseIncrement;
            if (_phase >= 1.0)
            {
                _phase -= 1.0;
            }

            double leftModulation = 0.5 * (1.0 + SineTable.Lookup(_phase));
            double rightModulation = 0.5 * (1.0 + SineTable.Lookup(_phase + 0.25));
            double dryLeft = leftChannel[frameIndex];
            double dryRight = rightChannel[frameIndex];
            _leftLine.Write(dryLeft + (_leftFeedbackSample * _feedback));
            _rightLine.Write(dryRight + (_rightFeedbackSample * _feedback));
            _leftFeedbackSample = _leftLine.Read(_baseDelaySamples + (_depthSamples * leftModulation));
            _rightFeedbackSample = _rightLine.Read(_baseDelaySamples + (_depthSamples * rightModulation));
            leftChannel[frameIndex] = (float)((dryLeft * (1.0 - (_wetAmount * 0.5))) + (_leftFeedbackSample * _wetAmount * 0.7));
            rightChannel[frameIndex] = (float)((dryRight * (1.0 - (_wetAmount * 0.5))) + (_rightFeedbackSample * _wetAmount * 0.7));
        }

        Volatile.Write(ref _publishedPhase, _phase);
    }
}
