namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Phaser: sechs Allpass-Stufen, deren Frequenz ein LFO logarithmisch um die Mitte bewegt; mit dem trockenen Signal
/// gemischt entstehen wandernde Kerben. Rechts läuft der LFO um 90° versetzt (Stereo-Breite).
/// </summary>
public sealed class PhaserEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "phaser";

    private const int RateIndex = 0;
    private const int DepthIndex = 1;
    private const int CenterIndex = 2;
    private const int FeedbackIndex = 3;
    private const int MixIndex = 4;
    private const int StageCount = 6;
    private const int ControlInterval = 16;

    private readonly double[] _leftStates = new double[StageCount * 2];
    private readonly double[] _rightStates = new double[StageCount * 2];
    private double _phase;
    private double _publishedPhase;
    private double _phaseIncrement;
    private double _depthOctaves;
    private double _center;
    private double _feedback;
    private double _wetAmount;
    private double _leftFeedbackSample;
    private double _rightFeedbackSample;

    /// <summary>Erzeugt den Phaser.</summary>
    public PhaserEffect()
        : base(
        [
            new("rate", new("Rate", "Tempo"), 0.02, 8, 0.4, ParameterUnit.Hertz, IsLogarithmic: true),
            new("depth", new("Depth", "Tiefe"), 0, 100, 70, ParameterUnit.Percent),
            new("center", new("Center", "Mitte"), 200, 4_000, 900, ParameterUnit.Hertz, IsLogarithmic: true),
            new("feedback", new("Feedback", "Rückkopplung"), -90, 90, 40, ParameterUnit.Percent),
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
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _phaseIncrement = GetParameter(RateIndex) / SampleRate;
        _depthOctaves = GetParameter(DepthIndex) / 100.0 * 2.5;
        _center = GetParameter(CenterIndex);
        _feedback = GetParameter(FeedbackIndex) / 100.0;
        _wetAmount = GetParameter(MixIndex) / 100.0;
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        Array.Clear(_leftStates);
        Array.Clear(_rightStates);
        _leftFeedbackSample = 0.0;
        _rightFeedbackSample = 0.0;
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        double leftCoefficient = 0.0;
        double rightCoefficient = 0.0;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            if (frame % ControlInterval == 0)
            {
                leftCoefficient = Coefficient(Math.Sin(2.0 * Math.PI * _phase));
                rightCoefficient = Coefficient(Math.Cos(2.0 * Math.PI * _phase));
            }

            _phase += _phaseIncrement;
            if (_phase >= 1.0)
            {
                _phase -= 1.0;
            }

            double left = leftChannel[frame];
            double right = rightChannel[frame];
            double leftWet = RunStages(left + (_feedback * _leftFeedbackSample), leftCoefficient, _leftStates);
            double rightWet = RunStages(right + (_feedback * _rightFeedbackSample), rightCoefficient, _rightStates);
            _leftFeedbackSample = AudioMath.FlushTiny(leftWet);
            _rightFeedbackSample = AudioMath.FlushTiny(rightWet);
            leftChannel[frame] = (float)((left * (1.0 - (_wetAmount * 0.5))) + (leftWet * _wetAmount * 0.5));
            rightChannel[frame] = (float)((right * (1.0 - (_wetAmount * 0.5))) + (rightWet * _wetAmount * 0.5));
        }

        for (int index = 0; index < _leftStates.Length; index++)
        {
            _leftStates[index] = AudioMath.FlushTiny(_leftStates[index]);
            _rightStates[index] = AudioMath.FlushTiny(_rightStates[index]);
        }

        Volatile.Write(ref _publishedPhase, _phase);
    }

    // Allpass erster Ordnung: a = (tan(πf/fs) − 1) / (tan(πf/fs) + 1).
    private double Coefficient(double modulation)
    {
        double frequency = Math.Clamp(_center * Math.Pow(2.0, _depthOctaves * modulation), 20.0, SampleRate * 0.45);
        double tangent = Math.Tan(Math.PI * frequency / SampleRate);
        return (tangent - 1.0) / (tangent + 1.0);
    }

    private static double RunStages(double input, double coefficient, double[] states)
    {
        double signal = input;
        for (int stage = 0; stage < StageCount; stage++)
        {
            double previousInput = states[stage * 2];
            double previousOutput = states[(stage * 2) + 1];
            double output = (coefficient * signal) + previousInput - (coefficient * previousOutput);
            states[stage * 2] = signal;
            states[(stage * 2) + 1] = output;
            signal = output;
        }

        return signal;
    }
}

/// <summary>
/// Build-up-Makro für Übergänge: Ein Regler „Menge“ fährt gleichzeitig einen Hochpass nach oben (mit wachsender
/// Resonanz), blendet ein ansteigendes Rauschen ein und gibt ein tempo-synchrones Echo („Wash“) dazu. Bei 0 % ist der
/// Effekt vollständig neutral – gedacht zum Automatisieren über die letzten Takte vor dem Drop.
/// </summary>
public sealed class BuildUpEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "buildup";

    private const int AmountIndex = 0;
    private const int FilterIndex = 1;
    private const int ResonanceIndex = 2;
    private const int NoiseIndex = 3;
    private const int WashIndex = 4;
    private const int ControlInterval = 32;
    private const double MaximumDelaySeconds = 2.0;

    private readonly BiquadFilter _leftHighPass = new();
    private readonly BiquadFilter _rightHighPass = new();
    private readonly BiquadFilter _noiseBand = new();
    private float[] _leftDelay = [];
    private float[] _rightDelay = [];
    private int _delayWrite;
    private double _amount;
    private double _smoothedAmount;
    private double _smoothing;
    private double _maximumFrequency;
    private double _maximumResonance;
    private double _noiseLevel;
    private double _washLevel;
    private uint _noiseSeed = 0x9E3779B9;
    private int _tailRemaining;

    /// <summary>Erzeugt den Effekt.</summary>
    public BuildUpEffect()
        : base(
        [
            new("amount", new("Amount", "Menge"), 0, 100, 0, ParameterUnit.Percent),
            new("filter", new("Filter range", "Filterbereich"), 200, 8_000, 1_500, ParameterUnit.Hertz, IsLogarithmic: true),
            new("resonance", new("Resonance", "Resonanz"), 0, 100, 50, ParameterUnit.Percent),
            new("noise", new("Noise riser", "Rauschen"), 0, 100, 40, ParameterUnit.Percent),
            new("wash", new("Echo wash", "Echo-Fahne"), 0, 100, 40, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Höchste Menge in diesem Block (0…1; für Tests und Anzeige).</summary>
    public double CurrentAmount => Volatile.Read(ref _smoothedAmount);

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        int length = (int)(sampleRate * MaximumDelaySeconds) + 1;
        _leftDelay = new float[length];
        _rightDelay = new float[length];
        _smoothing = 1.0 - Math.Exp(-ControlInterval / (0.02 * sampleRate));
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _amount = GetParameter(AmountIndex) / 100.0;
        _maximumFrequency = GetParameter(FilterIndex);
        _maximumResonance = GetParameter(ResonanceIndex) / 100.0;
        _noiseLevel = GetParameter(NoiseIndex) / 100.0;
        _washLevel = GetParameter(WashIndex) / 100.0;
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        _leftHighPass.Reset();
        _rightHighPass.Reset();
        _noiseBand.Reset();
        Array.Clear(_leftDelay);
        Array.Clear(_rightDelay);
        _delayWrite = 0;
        _tailRemaining = 0;
        _smoothedAmount = _amount;
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        if (_amount <= 0.0 && _smoothedAmount < 1e-4)
        {
            _smoothedAmount = 0.0;
            if (_tailRemaining <= 0)
            {
                return;
            }

            _tailRemaining -= leftChannel.Length;
        }
        else
        {
            _tailRemaining = _leftDelay.Length;
        }

        int delaySamples = Math.Clamp((int)(timing.SamplesPerBeat * 0.75), 1, _leftDelay.Length - 1);
        double noiseGain = 0.0;
        double washGain = 0.0;
        double feedback = 0.0;
        double amountForBlock = _smoothedAmount;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            if (frame % ControlInterval == 0)
            {
                _smoothedAmount += _smoothing * (_amount - _smoothedAmount);
                amountForBlock = _smoothedAmount;
                double shaped = amountForBlock * amountForBlock;
                double frequency = 20.0 * Math.Pow(_maximumFrequency / 20.0, amountForBlock);
                double quality = 0.707 + (shaped * _maximumResonance * 5.0);
                _leftHighPass.Configure(BiquadFilterType.HighPass, frequency, quality, SampleRate);
                _rightHighPass.Configure(BiquadFilterType.HighPass, frequency, quality, SampleRate);
                _noiseBand.Configure(BiquadFilterType.BandPass, 400.0 * Math.Pow(20.0, amountForBlock), 1.2, SampleRate);
                noiseGain = shaped * amountForBlock * _noiseLevel * 0.35;
                washGain = amountForBlock * _washLevel * 0.6;
                feedback = amountForBlock * _washLevel * 0.55;
            }

            double left = amountForBlock < 1e-4 ? leftChannel[frame] : _leftHighPass.Process(leftChannel[frame]);
            double right = amountForBlock < 1e-4 ? rightChannel[frame] : _rightHighPass.Process(rightChannel[frame]);
            double noise = noiseGain > 0.0 ? _noiseBand.Process(NextNoise()) * noiseGain * 3.0 : 0.0;

            int readIndex = _delayWrite - delaySamples;
            if (readIndex < 0)
            {
                readIndex += _leftDelay.Length;
            }

            // Ping-Pong: links speist rechts und umgekehrt.
            double echoLeft = _leftDelay[readIndex];
            double echoRight = _rightDelay[readIndex];
            _leftDelay[_delayWrite] = (float)AudioMath.FlushTiny(((left + noise) * washGain) + (echoRight * feedback));
            _rightDelay[_delayWrite] = (float)AudioMath.FlushTiny(echoLeft * feedback);
            if (++_delayWrite >= _leftDelay.Length)
            {
                _delayWrite = 0;
            }

            leftChannel[frame] = (float)(left + noise + echoLeft);
            rightChannel[frame] = (float)(right + noise + echoRight);
        }

        _leftHighPass.FlushDenormals();
        _rightHighPass.FlushDenormals();
        _noiseBand.FlushDenormals();
    }

    // Deterministisches Rauschen (Xorshift), damit Export und Wiedergabe gleich klingen.
    private double NextNoise()
    {
        _noiseSeed ^= _noiseSeed << 13;
        _noiseSeed ^= _noiseSeed >> 17;
        _noiseSeed ^= _noiseSeed << 5;
        return (_noiseSeed / (double)uint.MaxValue * 2.0) - 1.0;
    }
}

/// <summary>
/// Stimmgerät: lässt das Signal unverändert durch (oder schaltet es stumm) und merkt sich die letzten ~85 ms; die
/// Anzeige fragt mit <see cref="Analyze"/> die erkannte Tonhöhe ab (Rechnung im Oberflächen-Thread).
/// </summary>
public sealed class TunerEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "tuner";

    private const int ReferenceIndex = 0;
    private const int MuteIndex = 1;
    private const int HistoryLength = 2_048;

    private readonly float[] _history = new float[HistoryLength];
    private int _writePosition;
    private int _decimation = 2;
    private int _decimationCounter;
    private double _decimationSum;
    private bool _isMuted;
    private double _reference = 440.0;

    /// <summary>Erzeugt das Stimmgerät.</summary>
    public TunerEffect()
        : base(
        [
            new("reference", new("Reference A4", "Kammerton A4"), 415, 466, 440, ParameterUnit.Hertz),
            new("mute", new("Mute while tuning", "Stumm beim Stimmen"), 0, 1, 0, ParameterUnit.None, StepCount: 1),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Erkennt die Tonhöhe der letzten Samples (beliebiger Thread außer dem Audio-Thread).</summary>
    public Analysis.PitchReading? Analyze()
    {
        float[] snapshot = new float[HistoryLength];
        int end = Volatile.Read(ref _writePosition);
        for (int index = 0; index < HistoryLength; index++)
        {
            snapshot[index] = _history[(end + index) % HistoryLength];
        }

        double effectiveRate = SampleRate / Math.Max(1, Volatile.Read(ref _decimation));
        return Analysis.PitchDetector.Detect(snapshot, effectiveRate, Volatile.Read(ref _reference));
    }

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
        => Volatile.Write(ref _decimation, Math.Max(1, (int)Math.Round(sampleRate / 24_000.0)));

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        Volatile.Write(ref _reference, GetParameter(ReferenceIndex));
        _isMuted = GetParameter(MuteIndex) >= 0.5;
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        Array.Clear(_history);
        _decimationCounter = 0;
        _decimationSum = 0.0;
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        int position = _writePosition;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            _decimationSum += (leftChannel[frame] + rightChannel[frame]) * 0.5;
            if (++_decimationCounter >= _decimation)
            {
                _history[position] = (float)(_decimationSum / _decimationCounter);
                position = (position + 1) % HistoryLength;
                _decimationCounter = 0;
                _decimationSum = 0.0;
            }
        }

        Volatile.Write(ref _writePosition, position);
        if (_isMuted)
        {
            leftChannel.Clear();
            rightChannel.Clear();
        }
    }
}
