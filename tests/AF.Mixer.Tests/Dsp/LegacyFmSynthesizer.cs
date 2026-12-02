using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Fm;

namespace AF.Mixer.Tests.Dsp;

// Unveränderte Kopie des FM-Kerns vor dem Umbau auf 8 Operatoren (Stand 17.11.2026): Referenz für den Gleichklang-Test.

/// <summary>
/// Polyphoner 6-Operator-FM-Synthesizer, der DX7-Voices (auch aus .syx-Dateien) originalgetreu spielt:
/// 32 Algorithmen, Phasenmodulation mit Rückkopplung, DX7-Hüllkurven, Tastatur-Pegel- und Ratenskalierung,
/// Anschlagdynamik, Tonhöhen-Hüllkurve, LFO mit sechs Wellenformen und Verzögerung.
/// Das Modulationsrad steuert Vibrato (wie die Werkseinstellung des Originals).
/// </summary>
internal sealed class LegacyFmSynthesizer : PolyphonicInstrument<LegacyFmVoice>
{
    /// <summary>Anzahl Stimmen (wie beim Original).</summary>
    public const int VoiceCount = 16;

    private const double LfoMaximumDelaySeconds = 5.0;
    private static readonly double[] PitchModulationSensitivityTable = [0, 10, 20, 33, 55, 92, 153, 255];

    private readonly SharedLfoState _lfo = new();
    private readonly AnalogDrift _sampleAndHoldSource = new(0x5EED);
    private readonly DcBlocker _leftDcBlocker = new();
    private readonly DcBlocker _rightDcBlocker = new();
    private Dx7VoiceData _voiceData;
    private double _lfoPhase;
    private double _lfoDelayElapsedSeconds;
    private double _sampleAndHoldValue;

    /// <summary>Erzeugt den Synthesizer mit einer Voice.</summary>
    public LegacyFmSynthesizer(Dx7VoiceData voiceData)
        : base(VoiceCount, () => new LegacyFmVoice())
    {
        _voiceData = voiceData;
        foreach (LegacyFmVoice voice in Voices)
        {
            voice.Attach(this, _lfo);
        }
    }

    /// <summary>Gespielte Voice.</summary>
    public Dx7VoiceData VoiceData => _voiceData;

    internal Dx7VoiceData CurrentVoiceData => _voiceData;

    /// <summary>Lädt eine andere Voice (wirkt ab dem nächsten Anschlag; nicht im Echtzeit-Thread aufrufen).</summary>
    public void LoadVoice(Dx7VoiceData voiceData) => _voiceData = voiceData;

    /// <inheritdoc />
    protected override void OnNoteStarting(int noteNumber, float velocity, bool isAnyKeyHeld)
    {
        if (!isAnyKeyHeld)
        {
            _lfoDelayElapsedSeconds = 0.0;
            if (_voiceData[Dx7Layout.LfoKeySyncIndex] != 0)
            {
                _lfoPhase = 0.0;
            }
        }
    }

    /// <inheritdoc />
    protected override void ProcessOutput(Span<float> leftChannel, Span<float> rightChannel)
    {
        // Der LFO läuft blockweise weiter; die Stimmen lesen seinen Wert beim nächsten Block.
        AdvanceLfo(leftChannel.Length);

        // Rückkopplung und asymmetrische Modulation erzeugen einen Gleichanteil (gemessen bis 0,0017) – wie am
        // Ausgang des Originals entfernt ihn ein Koppelkondensator.
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            leftChannel[frameIndex] = (float)_leftDcBlocker.Process(leftChannel[frameIndex]);
            rightChannel[frameIndex] = (float)_rightDcBlocker.Process(rightChannel[frameIndex]);
        }
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _leftDcBlocker.Prepare(sampleRate, 5.0);
        _rightDcBlocker.Prepare(sampleRate, 5.0);
    }

    private void AdvanceLfo(int frameCount)
    {
        double lfoFrequencyHz = 0.0628 * Math.Exp(0.06733 * _voiceData[Dx7Layout.LfoSpeedIndex]);
        double elapsedSeconds = frameCount / SampleRate;
        double previousPhase = _lfoPhase;
        _lfoPhase += lfoFrequencyHz * elapsedSeconds;
        if (_lfoPhase >= 1.0)
        {
            _lfoPhase -= Math.Floor(_lfoPhase);
        }

        if (_lfoPhase < previousPhase)
        {
            _sampleAndHoldValue = _sampleAndHoldSource.NextRandomBipolar();
        }

        double bipolarValue = _voiceData[Dx7Layout.LfoWaveformIndex] switch
        {
            0 => _lfoPhase < 0.5 ? (4.0 * _lfoPhase) - 1.0 : 3.0 - (4.0 * _lfoPhase),
            1 => 1.0 - (2.0 * _lfoPhase),
            2 => (2.0 * _lfoPhase) - 1.0,
            3 => _lfoPhase < 0.5 ? 1.0 : -1.0,
            4 => SineTable.Lookup(_lfoPhase),
            _ => _sampleAndHoldValue,
        };

        double delaySetting = _voiceData[Dx7Layout.LfoDelayIndex] / 99.0;
        double delaySeconds = delaySetting * delaySetting * LfoMaximumDelaySeconds;
        _lfoDelayElapsedSeconds += elapsedSeconds;
        double delayRamp = delaySeconds <= 0.0 ? 1.0 : Math.Clamp((_lfoDelayElapsedSeconds - (delaySeconds * 0.5)) / (delaySeconds * 0.5), 0.0, 1.0);

        double pitchDepth = Math.Clamp((_voiceData[Dx7Layout.LfoPitchModulationDepthIndex] / 99.0) + (ModulationWheelPosition * 0.5), 0.0, 1.0);
        double pitchSensitivity = PitchModulationSensitivityTable[_voiceData[Dx7Layout.PitchModulationSensitivityIndex]] / 255.0;
        _lfo.PitchOffsetOctaves = bipolarValue * pitchDepth * pitchSensitivity * delayRamp;
        _lfo.AmplitudeDepth = (_voiceData[Dx7Layout.LfoAmplitudeModulationDepthIndex] / 99.0) * delayRamp;
        _lfo.UnipolarValue = (bipolarValue + 1.0) * 0.5;
    }

    /// <summary>Vom LFO berechnete Werte, die alle Stimmen lesen.</summary>
    internal sealed class SharedLfoState
    {
        public double PitchOffsetOctaves { get; set; }

        public double AmplitudeDepth { get; set; }

        public double UnipolarValue { get; set; }
    }
}

/// <summary>Eine Stimme des FM-Synthesizers: sechs Operatoren mit Hüllkurven.</summary>
internal sealed class LegacyFmVoice : PolyphonicVoice
{
    private const int OperatorCount = 6;
    private const int ControlIntervalFrames = 16;
    private const double OutputGain = 0.18;
    // Wie im neuen Kern: unter dem DX7-Pegelboden gilt die Stimme als verklungen (vorher blieb sie ewig aktiv).
    private const double SilenceAmplitude = 1_120.0 / 16_777_216.0;
    private const double MaximumAmplitudeModulationUnits = 1_024.0;
    private const double LevelUnitsPerOctave = 256.0;
    private const double LevelOffsetOctaves = 14.0;
    private static readonly double[] AmplitudeModulationSensitivityTable = [0.0, 66.0 / 255.0, 109.0 / 255.0, 1.0];
    private static readonly int[] VelocityTable =
    [
        0, 70, 86, 97, 106, 114, 121, 126, 132, 138, 142, 148, 152, 156, 160, 163, 166, 170, 173, 174, 178, 181, 184, 186, 189, 190, 194, 196, 198, 200, 202, 205,
        206, 209, 211, 214, 216, 218, 220, 222, 224, 225, 227, 229, 230, 232, 233, 235, 237, 238, 240, 241, 242, 243, 244, 246, 246, 248, 249, 250, 251, 252, 253, 254,
    ];

    private static readonly int[] ExponentialScaleTable = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 14, 16, 19, 23, 27, 33, 39, 47, 56, 66, 80, 94, 110, 126, 142, 158, 174, 190, 206, 222, 238, 250];

    private readonly Dx7Envelope[] _envelopes = CreateEnvelopes();
    private readonly double[] _phases = new double[OperatorCount + 1];
    private readonly double[] _phaseIncrements = new double[OperatorCount + 1];
    private readonly double[] _operatorOutputs = new double[OperatorCount + 1];
    private readonly double[] _amplitudeModulationUnits = new double[OperatorCount + 1];
    private readonly double[] _ratioFrequencyMultipliers = new double[OperatorCount + 1];
    private readonly double[] _fixedFrequenciesHz = new double[OperatorCount + 1];
    private readonly bool[] _isFixedFrequency = new bool[OperatorCount + 1];
    private readonly int[] _rateBuffer = new int[4];
    private readonly int[] _levelBuffer = new int[4];
    private readonly PitchEnvelope _pitchEnvelope = new();
    private LegacyFmSynthesizer? _synthesizer;
    private LegacyFmSynthesizer.SharedLfoState? _lfo;
    private Dx7VoiceData? _voiceData;
    private Dx7Algorithm _algorithm = Dx7Algorithms.Get(1);
    private double _sampleRate = 48_000.0;
    private double _feedbackScale;
    private double _carrierNormalization = 1.0;
    private double _feedbackHistoryNewest;
    private double _feedbackHistoryOlder;
    private double _baseNoteNumber;
    private int _framesUntilControlUpdate;
    private bool _isActive;
    private bool _isReleasing;

    /// <inheritdoc />
    public override bool IsActive => _isActive;

    /// <inheritdoc />
    public override bool IsReleasing => _isReleasing;

    /// <inheritdoc />
    public override void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            _envelopes[operatorNumber].Prepare(sampleRate);
        }

        _pitchEnvelope.Prepare(sampleRate);
    }

    /// <inheritdoc />
    public override void Start(int noteNumber, float velocity, bool isStolen)
    {
        if (_synthesizer is null)
        {
            return;
        }

        Dx7VoiceData voiceData = _synthesizer.CurrentVoiceData;
        _voiceData = voiceData;
        _algorithm = Dx7Algorithms.Get(voiceData.AlgorithmNumber);
        _carrierNormalization = 1.0 / Math.Sqrt(Math.Max(1, _algorithm.CarrierCount));
        int feedbackAmount = voiceData[Dx7Layout.FeedbackIndex];
        _feedbackScale = feedbackAmount == 0 ? 0.0 : 0.5 * Math.Pow(2.0, feedbackAmount - 8);
        int transposedNote = Math.Clamp(noteNumber + voiceData[Dx7Layout.TransposeIndex] - 24, 0, 127);
        _baseNoteNumber = transposedNote;
        int midiVelocity = Math.Clamp((int)Math.Round(velocity * 127.0), 1, 127);
        bool isKeySyncOn = voiceData[Dx7Layout.OscillatorKeySyncIndex] != 0;

        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            for (int stageIndex = 0; stageIndex < 4; stageIndex++)
            {
                _rateBuffer[stageIndex] = voiceData.OperatorParameter(operatorNumber, Dx7Layout.RateOffset + stageIndex);
                _levelBuffer[stageIndex] = voiceData.OperatorParameter(operatorNumber, Dx7Layout.LevelOffset + stageIndex);
            }

            int outputLevel = Dx7Envelope.ScaleOutputLevel(voiceData.OperatorParameter(operatorNumber, Dx7Layout.OutputLevelOffset));
            outputLevel += ScaleLevel(
                transposedNote,
                voiceData.OperatorParameter(operatorNumber, Dx7Layout.BreakPointOffset),
                voiceData.OperatorParameter(operatorNumber, Dx7Layout.LeftDepthOffset),
                voiceData.OperatorParameter(operatorNumber, Dx7Layout.RightDepthOffset),
                voiceData.OperatorParameter(operatorNumber, Dx7Layout.LeftCurveOffset),
                voiceData.OperatorParameter(operatorNumber, Dx7Layout.RightCurveOffset));
            outputLevel = Math.Min(127, outputLevel) << 5;
            outputLevel += ScaleVelocity(midiVelocity, voiceData.OperatorParameter(operatorNumber, Dx7Layout.VelocitySensitivityOffset));
            outputLevel = Math.Max(0, outputLevel);
            int rateScaling = ScaleRate(transposedNote, voiceData.OperatorParameter(operatorNumber, Dx7Layout.RateScalingOffset));
            _envelopes[operatorNumber].Start(_rateBuffer, _levelBuffer, outputLevel, rateScaling);

            ConfigureOperatorFrequency(voiceData, operatorNumber);
            _amplitudeModulationUnits[operatorNumber] = AmplitudeModulationSensitivityTable[voiceData.OperatorParameter(operatorNumber, Dx7Layout.AmplitudeModulationSensitivityOffset)];
            if (isKeySyncOn || !isStolen)
            {
                _phases[operatorNumber] = 0.0;
            }

            _operatorOutputs[operatorNumber] = 0.0;
        }

        _feedbackHistoryNewest = 0.0;
        _feedbackHistoryOlder = 0.0;
        _pitchEnvelope.Start(voiceData);
        _framesUntilControlUpdate = 0;
        _isActive = true;
        _isReleasing = false;
    }

    /// <inheritdoc />
    public override void Release()
    {
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            _envelopes[operatorNumber].Release();
        }

        _pitchEnvelope.Release();
        _isReleasing = true;
    }

    /// <inheritdoc />
    public override void Silence()
    {
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            _envelopes[operatorNumber].Stop();
        }

        _isActive = false;
        _isReleasing = false;
    }

    /// <inheritdoc />
    public override void RenderAdding(Span<float> leftChannel, Span<float> rightChannel)
    {
        if (_lfo is null || _voiceData is null)
        {
            return;
        }

        Dx7Algorithm algorithm = _algorithm;
        int feedbackSource = algorithm.FeedbackSourceOperator;
        int feedbackTarget = algorithm.FeedbackTargetOperator;
        ReadOnlySpan<int> modulatorMasks = algorithm.ModulatorMasks;
        double loudestCarrierAmplitude = 0.0;
        double amplitudeModulation = _lfo.AmplitudeDepth * (1.0 - _lfo.UnipolarValue) * MaximumAmplitudeModulationUnits;

        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            if (_framesUntilControlUpdate <= 0)
            {
                UpdatePhaseIncrements();
                _framesUntilControlUpdate = ControlIntervalFrames;
            }

            _framesUntilControlUpdate--;
            _pitchEnvelope.Advance();
            double carrierSum = 0.0;

            for (int operatorNumber = OperatorCount; operatorNumber >= 1; operatorNumber--)
            {
                double phaseModulation = 0.0;
                int modulatorMask = modulatorMasks[operatorNumber];
                while (modulatorMask != 0)
                {
                    int modulatorNumber = System.Numerics.BitOperations.TrailingZeroCount(modulatorMask);
                    phaseModulation += _operatorOutputs[modulatorNumber];
                    modulatorMask &= modulatorMask - 1;
                }

                if (operatorNumber == feedbackTarget && _feedbackScale > 0.0)
                {
                    phaseModulation += (_feedbackHistoryNewest + _feedbackHistoryOlder) * _feedbackScale;
                }

                double levelUnits = (_envelopes[operatorNumber].NextLevel() / 65_536.0) - (amplitudeModulation * _amplitudeModulationUnits[operatorNumber]);
                double amplitude = AudioMath.FastExp2((levelUnits / LevelUnitsPerOctave) - LevelOffsetOctaves);
                double operatorOutput = amplitude * SineTable.Lookup(_phases[operatorNumber] + phaseModulation);
                _phases[operatorNumber] += _phaseIncrements[operatorNumber];
                if (_phases[operatorNumber] >= 1.0)
                {
                    _phases[operatorNumber] -= 1.0;
                }

                _operatorOutputs[operatorNumber] = operatorOutput;
                if (operatorNumber == feedbackSource)
                {
                    _feedbackHistoryOlder = _feedbackHistoryNewest;
                    _feedbackHistoryNewest = operatorOutput;
                }

                if (algorithm.IsCarrier(operatorNumber))
                {
                    carrierSum += operatorOutput;
                    loudestCarrierAmplitude = Math.Max(loudestCarrierAmplitude, amplitude);
                }
            }

            // Mehr Träger = lauter; mit √n ausgleichen, damit alle Algorithmen ähnlich laut sind.
            float outputSample = (float)(carrierSum * OutputGain * _carrierNormalization);
            leftChannel[frameIndex] += outputSample;
            rightChannel[frameIndex] += outputSample;
        }

        if (_isReleasing && loudestCarrierAmplitude < SilenceAmplitude)
        {
            _isActive = false;
            _isReleasing = false;
        }
    }

    private static Dx7Envelope[] CreateEnvelopes()
    {
        Dx7Envelope[] envelopes = new Dx7Envelope[OperatorCount + 1];
        for (int operatorNumber = 0; operatorNumber <= OperatorCount; operatorNumber++)
        {
            envelopes[operatorNumber] = new Dx7Envelope();
        }

        return envelopes;
    }

    internal void Attach(LegacyFmSynthesizer synthesizer, LegacyFmSynthesizer.SharedLfoState lfo)
    {
        _synthesizer = synthesizer;
        _lfo = lfo;
    }

    /// <summary>Tastatur-Pegelskalierung: Pegel ändert sich links und rechts vom Trennpunkt (Kurven −LIN, −EXP, +EXP, +LIN).</summary>
    internal static int ScaleLevel(int noteNumber, int breakPoint, int leftDepth, int rightDepth, int leftCurve, int rightCurve)
    {
        // Trennpunkt 0 = A-1 (MIDI 21), 39 = C3 (MIDI 60).
        int semitonesFromBreakPoint = noteNumber - (breakPoint + 21);
        return semitonesFromBreakPoint >= 0
            ? ScaleCurve((semitonesFromBreakPoint + 1) / 3, rightDepth, rightCurve)
            : ScaleCurve((-semitonesFromBreakPoint + 1) / 3, leftDepth, leftCurve);
    }

    /// <summary>Anschlagdynamik eines Operators (Empfindlichkeit 0–7).</summary>
    internal static int ScaleVelocity(int midiVelocity, int sensitivity)
    {
        int velocityValue = VelocityTable[Math.Clamp(midiVelocity, 0, 127) >> 1] - 239;
        return ((sensitivity * velocityValue) + 7) >> 3 << 4;
    }

    /// <summary>Ratenskalierung: höhere Töne laufen schneller ab (Empfindlichkeit 0–7).</summary>
    internal static int ScaleRate(int noteNumber, int sensitivity)
    {
        int keyGroup = Math.Clamp((noteNumber / 3) - 7, 0, 31);
        return (sensitivity * keyGroup) >> 3;
    }

    private static int ScaleCurve(int keyGroup, int depth, int curve)
    {
        int scale = curve is 0 or 3
            ? (keyGroup * depth * 329) >> 12
            : (ExponentialScaleTable[Math.Min(keyGroup, ExponentialScaleTable.Length - 1)] * depth * 329) >> 15;
        return curve < 2 ? -scale : scale;
    }

    private void ConfigureOperatorFrequency(Dx7VoiceData voiceData, int operatorNumber)
    {
        int coarse = voiceData.OperatorParameter(operatorNumber, Dx7Layout.FrequencyCoarseOffset);
        int fine = voiceData.OperatorParameter(operatorNumber, Dx7Layout.FrequencyFineOffset);
        int detune = voiceData.OperatorParameter(operatorNumber, Dx7Layout.DetuneOffset);
        bool isFixed = voiceData.OperatorParameter(operatorNumber, Dx7Layout.OscillatorModeOffset) == 1;
        _isFixedFrequency[operatorNumber] = isFixed;
        if (isFixed)
        {
            _fixedFrequenciesHz[operatorNumber] = Math.Pow(10.0, (coarse & 3) + (fine / 100.0));
            return;
        }

        double coarseMultiplier = coarse == 0 ? 0.5 : coarse;
        double baseFrequencyHz = AudioMath.NoteNumberToFrequency(_baseNoteNumber);
        double logFrequency = Math.Log2(baseFrequencyHz);

        // Verstimmung wie beim Original: in tiefen Lagen stärker als in hohen.
        double detuneOctavesPerStep = 0.0209 * Math.Exp(-0.396 * logFrequency) / 7.0 * logFrequency;
        double detuneFactor = Math.Pow(2.0, detuneOctavesPerStep * (detune - 7));
        _ratioFrequencyMultipliers[operatorNumber] = coarseMultiplier * (1.0 + (fine / 100.0)) * detuneFactor;
    }

    private void UpdatePhaseIncrements()
    {
        double pitchOffsetOctaves = _pitchEnvelope.CurrentOffsetOctaves + (_lfo?.PitchOffsetOctaves ?? 0.0);
        double baseFrequencyHz = AudioMath.NoteNumberToFrequency(_baseNoteNumber) * Math.Pow(2.0, pitchOffsetOctaves);
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            double operatorFrequencyHz = _isFixedFrequency[operatorNumber]
                ? _fixedFrequenciesHz[operatorNumber]
                : baseFrequencyHz * _ratioFrequencyMultipliers[operatorNumber];
            _phaseIncrements[operatorNumber] = Math.Min(0.49, operatorFrequencyHz / _sampleRate);
        }
    }

    /// <summary>Tonhöhen-Hüllkurve: vier Raten/Pegel, Pegel 50 = keine Verstimmung, 0/99 ≈ ±4 Oktaven.</summary>
    private sealed class PitchEnvelope
    {
        private readonly double[] _targetOffsets = new double[4];
        private readonly double[] _stepsPerSample = new double[4];
        private double _currentOffset;
        private int _stageIndex;
        private bool _isKeyDown;
        private bool _isFlat;
        private double _sampleRate = 48_000.0;

        public double CurrentOffsetOctaves => _currentOffset;

        public void Prepare(double sampleRate) => _sampleRate = sampleRate;

        public void Start(Dx7VoiceData voiceData)
        {
            _isFlat = true;
            for (int stageIndex = 0; stageIndex < 4; stageIndex++)
            {
                int level = voiceData[Dx7Layout.PitchLevelIndex + stageIndex];
                int rate = voiceData[Dx7Layout.PitchRateIndex + stageIndex];
                _isFlat &= level == 50;
                _targetOffsets[stageIndex] = LevelToOctaves(level);
                double levelsPerSecond = 0.5 * Math.Pow(2.0, rate / 9.5);
                _stepsPerSample[stageIndex] = levelsPerSecond * (8.0 / 99.0) / _sampleRate;
            }

            // Startpunkt ist L4 (wie beim Original).
            _currentOffset = _isFlat ? 0.0 : _targetOffsets[3];
            _stageIndex = 0;
            _isKeyDown = true;
        }

        public void Release()
        {
            _isKeyDown = false;
            _stageIndex = 3;
        }

        public void Advance()
        {
            if (_isFlat || _stageIndex > 3 || (_stageIndex == 3 && _isKeyDown))
            {
                return;
            }

            double target = _targetOffsets[_stageIndex];
            double step = _stepsPerSample[_stageIndex];
            if (Math.Abs(target - _currentOffset) <= step)
            {
                _currentOffset = target;
                _stageIndex++;
                return;
            }

            _currentOffset += Math.Sign(target - _currentOffset) * step;
        }

        private static double LevelToOctaves(int level)
        {
            double normalized = (level - 50) / (level >= 50 ? 49.0 : 50.0);
            return 4.0 * Math.Sign(normalized) * Math.Pow(Math.Abs(normalized), 2.2);
        }
    }
}


/// <summary>Lage der DX7-Parameter (Kopie der internen Konstanten).</summary>
internal static class Dx7Layout
{
    public const int RateOffset = 0;
    public const int LevelOffset = 4;
    public const int BreakPointOffset = 8;
    public const int LeftDepthOffset = 9;
    public const int RightDepthOffset = 10;
    public const int LeftCurveOffset = 11;
    public const int RightCurveOffset = 12;
    public const int RateScalingOffset = 13;
    public const int AmplitudeModulationSensitivityOffset = 14;
    public const int VelocitySensitivityOffset = 15;
    public const int OutputLevelOffset = 16;
    public const int OscillatorModeOffset = 17;
    public const int FrequencyCoarseOffset = 18;
    public const int FrequencyFineOffset = 19;
    public const int DetuneOffset = 20;
    public const int PitchRateIndex = 126;
    public const int PitchLevelIndex = 130;
    public const int AlgorithmIndex = 134;
    public const int FeedbackIndex = 135;
    public const int OscillatorKeySyncIndex = 136;
    public const int LfoSpeedIndex = 137;
    public const int LfoDelayIndex = 138;
    public const int LfoPitchModulationDepthIndex = 139;
    public const int LfoAmplitudeModulationDepthIndex = 140;
    public const int LfoKeySyncIndex = 141;
    public const int LfoWaveformIndex = 142;
    public const int PitchModulationSensitivityIndex = 143;
    public const int TransposeIndex = 144;
    public const int NameIndex = 145;
}
