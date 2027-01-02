namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Polyphoner FM-Synthesizer mit bis zu acht Operatoren (<see cref="FmPatch"/>): freie Modulationsmatrix,
/// Wellenformen mit Spektralformen, Operator-Modi (FM, Ring, Filter, Filter-FM, Wavefolder), DX7-Hüllkurven,
/// Tastatur-Pegel- und Ratenskalierung, Anschlagdynamik, Tonhöhen-Hüllkurve und LFO.
/// DX7-Voices (auch aus .syx-Dateien) klingen wie beim reinen DX7-Kern: dieselbe Rechnung, Sample für Sample.
/// Klänge mit Obertönen über den Sinus hinaus rechnet er doppelt so schnell und filtert Spiegelfrequenzen heraus.
/// Das Modulationsrad steuert Vibrato (wie die Werkseinstellung des DX7). Dazu kommen Stimmenfilter, LFO 2 und 3,
/// zwei Modulations-Hüllkurven, eine Modulationsmatrix, Tonhöhenrad, Aftertouch, Blaswandler und MPE.
/// </summary>
public sealed class FmSynthesizer : PolyphonicInstrument<FmVoice>, ITempoAwareInstrument
{
    /// <summary>Anzahl Stimmen.</summary>
    public const int VoiceCount = 32;

    private const double LfoMaximumDelaySeconds = 5.0;
    private static readonly double[] PitchModulationSensitivityTable = [0, 10, 20, 33, 55, 92, 153, 255];

    private readonly SharedLfoState _lfo = new();
    private readonly AnalogDrift _sampleAndHoldSource = new(0x5EED);
    private readonly DcBlocker _leftDcBlocker = new();
    private readonly DcBlocker _rightDcBlocker = new();
    private FmPatch _patch;
    private double _lfoPhase;
    private double _lfoDelayElapsedSeconds;
    private double _sampleAndHoldValue;
    private double _tempoBeatsPerMinute = 120.0;
    private double _lastPitchNote = -1.0;
    private double _glideFromPitchNote = -1.0;
    private bool _isLegatoStart;
    private double _vintageLeft;
    private double _vintageRight;
    private readonly double[] _freeLfoPhases = new double[2];

    /// <summary>Erzeugt den Synthesizer mit einem Klang.</summary>
    public FmSynthesizer(FmPatch patch)
        : base(VoiceCount, () => new FmVoice())
    {
        _patch = PrepareForPlaying(patch);
        foreach (FmVoice voice in Voices)
        {
            voice.Attach(this, _lfo);
        }
    }

    /// <summary>Erzeugt den Synthesizer mit einer DX7-Voice.</summary>
    public FmSynthesizer(Dx7VoiceData voiceData)
        : this(FmPatch.FromDx7(voiceData))
    {
    }

    /// <summary>Gespielter Klang (nicht verändern; für Änderungen <see cref="LoadPatch"/>).</summary>
    public FmPatch Patch => _patch;

    internal FmPatch CurrentPatch => Volatile.Read(ref _patch);

    internal double TempoBeatsPerMinute => _tempoBeatsPerMinute;

    internal double ModulationWheel => ModulationWheelPosition;

    internal double Breath => BreathPosition;

    internal double GlobalBend => GlobalPitchBend;

    internal double NoteBendOf(FmVoice voice) => NotePitchBend(voice);

    internal double NotePitchOf(FmVoice voice) => NotePitch(voice);

    /// <summary>Druck auf die Note einer Stimme.</summary>
    internal double NotePressureOf(FmVoice voice) => NotePressure(voice);

    internal double NoteSlideOf(FmVoice voice) => NoteSlide(voice);

    /// <summary>Phase des frei laufenden LFO 2 (Index 0) bzw. 3 (Index 1) – Startpunkt für Stimmen ohne Neustart.</summary>
    internal double FreeLfoPhase(int index) => _freeLfoPhases[index];

    /// <inheritdoc />
    protected override bool IsMpeEnabled => _patch.IsMpeEnabled;

    /// <inheritdoc />
    public override double MpePitchBendSemitones => _patch.MpePitchBendRange;

    /// <inheritdoc />
    protected override PolyphonicPlayMode PlayMode => _patch.PlayMode;

    /// <inheritdoc />
    protected override int VoicesPerNote => _patch.UnisonVoices;

    /// <inheritdoc />
    protected override float ShapeVelocity(float velocity) => _patch.VelocityCurve switch
    {
        FmVelocityCurve.Soft => MathF.Pow(velocity, 0.6f),
        FmVelocityCurve.Hard => MathF.Pow(velocity, 1.8f),
        FmVelocityCurve.Fixed => 0.8f,
        _ => velocity,
    };

    /// <summary>Startpunkt fürs Portamento des gerade angeschlagenen Tons (false = ohne Gleiten).</summary>
    internal bool TryGetGlideStart(out double fromPitchNote)
    {
        FmPatch patch = _patch;
        fromPitchNote = _glideFromPitchNote;
        return patch.PortamentoSeconds > 0.0 && _glideFromPitchNote >= 0.0 && (!patch.IsPortamentoLegatoOnly || _isLegatoStart);
    }

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute)
    {
        if (double.IsFinite(beatsPerMinute) && beatsPerMinute > 0.0)
        {
            _tempoBeatsPerMinute = beatsPerMinute;
        }
    }

    /// <summary>Lädt einen anderen Klang (nicht im Echtzeit-Thread aufrufen: kopiert und legt Wellenformen an).</summary>
    public void LoadPatch(FmPatch patch) => LoadPreparedPatch(PrepareForPlaying(patch));

    /// <summary>
    /// Übernimmt einen mit <see cref="PrepareForPlaying"/> vorbereiteten Klang (echtzeitfähig, im Audio-Thread).
    /// Klingende Stimmen übernehmen Verschaltung, Frequenzen, Wellenformen, Modi und Panorama sofort;
    /// Pegel und Hüllkurven gelten ab dem nächsten Anschlag.
    /// </summary>
    public void LoadPreparedPatch(FmPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        Volatile.Write(ref _patch, patch);
        foreach (FmVoice voice in Voices)
        {
            if (voice.IsActive)
            {
                voice.ApplyPatchChange(patch);
            }
        }
    }

    /// <summary>Bereitet einen Klang zum Spielen vor: eigene Kopie, Werte begrenzt, Wellenformen angelegt.</summary>
    public static FmPatch PrepareForPlaying(FmPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        FmPatch playable = patch.Clone().Normalize();
        FmWaveTables.Prepare(playable);
        return playable;
    }

    /// <summary>Lädt eine DX7-Voice.</summary>
    public void LoadVoice(Dx7VoiceData voiceData) => LoadPatch(FmPatch.FromDx7(voiceData));

    /// <inheritdoc />
    protected override void OnNoteStarting(int noteNumber, float velocity, bool isAnyKeyHeld)
    {
        // Portamento gleitet von der zuletzt angeschlagenen Tonhöhe (für alle Unisono-Stimmen gleich).
        _glideFromPitchNote = _lastPitchNote;
        _lastPitchNote = Math.Clamp(noteNumber + _patch.TransposeSemitones, 0, 127);
        _isLegatoStart = isAnyKeyHeld;
        if (!isAnyKeyHeld)
        {
            _lfoDelayElapsedSeconds = 0.0;
            if (_patch.IsLfoKeySyncOn)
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

        // Rückkopplung und asymmetrische Modulation erzeugen einen Gleichanteil – wie am Ausgang des DX7
        // entfernt ihn ein Koppelkondensator.
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            leftChannel[frameIndex] = (float)_leftDcBlocker.Process(leftChannel[frameIndex]);
            rightChannel[frameIndex] = (float)_rightDcBlocker.Process(rightChannel[frameIndex]);
        }

        double vintage = _patch.VintageAmount;
        if (vintage > 0.0)
        {
            ApplyVintage(leftChannel, rightChannel, vintage);
        }
    }

    // Vintage: Höhen sanft gedämpft (20 → 9 kHz) und gröber gewandelt (16 → 11 Bit) wie bei frühen Digitalgeräten.
    private void ApplyVintage(Span<float> leftChannel, Span<float> rightChannel, double amount)
    {
        double cutoffHz = 20_000.0 - (11_000.0 * amount);
        double coefficient = 1.0 - Math.Exp(-2.0 * Math.PI * Math.Min(cutoffHz, SampleRate * 0.45) / SampleRate);
        double step = Math.Pow(2.0, -(15.0 - (5.0 * amount)));
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            _vintageLeft += coefficient * (leftChannel[frameIndex] - _vintageLeft);
            _vintageRight += coefficient * (rightChannel[frameIndex] - _vintageRight);
            leftChannel[frameIndex] = (float)(Math.Round(_vintageLeft / step) * step);
            rightChannel[frameIndex] = (float)(Math.Round(_vintageRight / step) * step);
        }
    }

    /// <inheritdoc />
    public override void Reset()
    {
        base.Reset();
        _lastPitchNote = -1.0;
        _glideFromPitchNote = -1.0;
        _vintageLeft = 0.0;
        _vintageRight = 0.0;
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
        FmPatch patch = _patch;
        double lfoFrequencyHz = 0.0628 * Math.Exp(0.06733 * patch.LfoSpeed);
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

        double bipolarValue = patch.LfoWaveform switch
        {
            0 => _lfoPhase < 0.5 ? (4.0 * _lfoPhase) - 1.0 : 3.0 - (4.0 * _lfoPhase),
            1 => 1.0 - (2.0 * _lfoPhase),
            2 => (2.0 * _lfoPhase) - 1.0,
            3 => _lfoPhase < 0.5 ? 1.0 : -1.0,
            4 => SineTable.Lookup(_lfoPhase),
            _ => _sampleAndHoldValue,
        };

        double delaySetting = patch.LfoDelay / 99.0;
        double delaySeconds = delaySetting * delaySetting * LfoMaximumDelaySeconds;
        _lfoDelayElapsedSeconds += elapsedSeconds;
        double delayRamp = delaySeconds <= 0.0 ? 1.0 : Math.Clamp((_lfoDelayElapsedSeconds - (delaySeconds * 0.5)) / (delaySeconds * 0.5), 0.0, 1.0);

        double pitchDepth = Math.Clamp((patch.LfoPitchDepth / 99.0) + (ModulationWheelPosition * 0.5), 0.0, 1.0);
        double pitchSensitivity = PitchModulationSensitivityTable[patch.PitchModulationSensitivity] / 255.0;
        _lfo.PitchOffsetOctaves = bipolarValue * pitchDepth * pitchSensitivity * delayRamp;
        _lfo.AmplitudeDepth = (patch.LfoAmplitudeDepth / 99.0) * delayRamp;
        _lfo.UnipolarValue = (bipolarValue + 1.0) * 0.5;
        _lfo.BipolarValue = bipolarValue * delayRamp;

        // Frei laufende LFO 2 und 3: gemeinsamer Takt für Stimmen ohne Neustart beim Anschlag.
        _freeLfoPhases[0] = AdvancePhase(_freeLfoPhases[0], patch.Lfo2.EffectiveRateHz(_tempoBeatsPerMinute) * elapsedSeconds);
        _freeLfoPhases[1] = AdvancePhase(_freeLfoPhases[1], patch.Lfo3.EffectiveRateHz(_tempoBeatsPerMinute) * elapsedSeconds);
    }

    private static double AdvancePhase(double phase, double increment)
    {
        phase += increment;
        return phase >= 1.0 ? phase - Math.Floor(phase) : phase;
    }

    /// <summary>Vom LFO berechnete Werte, die alle Stimmen lesen.</summary>
    internal sealed class SharedLfoState
    {
        public double PitchOffsetOctaves { get; set; }

        public double AmplitudeDepth { get; set; }

        public double UnipolarValue { get; set; }

        public double BipolarValue { get; set; }
    }
}

/// <summary>Eine Stimme des FM-Synthesizers: acht Operatoren mit Hüllkurven, Matrix und Modi.</summary>
public sealed partial class FmVoice : PolyphonicVoice
{
    private const int OperatorCount = FmPatch.OperatorCount;
    private const int ControlIntervalFrames = 16;
    private const double OutputGain = 0.18;
    // Unterhalb dieses Pegels gilt ein Operator beim DX7 als stumm (Dexed: kLevelThresh = 1120 in Q24). Der Boden der
    // Hüllkurve (Pegel 0) liegt mit 2^−14 knapp darunter – so werden losgelassene Stimmen wieder frei.
    private const double SilenceAmplitude = 1_120.0 / 16_777_216.0;
    private const double MaximumAmplitudeModulationUnits = 1_024.0;
    private const double LevelUnitsPerOctave = 256.0;
    private const double LevelOffsetOctaves = 14.0;
    private const int OversamplingFactor = 2;
    private const double SkipAmplitude = 1e-7;
    private static readonly double[] AmplitudeModulationSensitivityTable = [0.0, 66.0 / 255.0, 109.0 / 255.0, 1.0];
    private static readonly int[] VelocityTable =
    [
        0, 70, 86, 97, 106, 114, 121, 126, 132, 138, 142, 148, 152, 156, 160, 163, 166, 170, 173, 174, 178, 181, 184, 186, 189, 190, 194, 196, 198, 200, 202, 205,
        206, 209, 211, 214, 216, 218, 220, 222, 224, 225, 227, 229, 230, 232, 233, 235, 237, 238, 240, 241, 242, 243, 244, 246, 246, 248, 249, 250, 251, 252, 253, 254,
    ];

    private static readonly int[] ExponentialScaleTable = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 14, 16, 19, 23, 27, 33, 39, 47, 56, 66, 80, 94, 110, 126, 142, 158, 174, 190, 206, 222, 238, 250];

    private static readonly float[]?[] NoWaveTables = new float[]?[3];

    private readonly Dx7Envelope[] _envelopes = CreateEnvelopes();
    private readonly double[] _phases = new double[OperatorCount + 1];
    private readonly double[] _phaseIncrements = new double[OperatorCount + 1];
    private readonly double[] _operatorOutputs = new double[OperatorCount + 1];
    private readonly double[] _amplitudes = new double[OperatorCount + 1];
    private readonly int[] _activeOperators = new int[OperatorCount];
    private readonly bool[] _isSineFm = new bool[OperatorCount + 1];
    private readonly bool[] _isSimpleOperator = new bool[OperatorCount + 1];
    private int _activeOperatorCount;
    private readonly double[] _amplitudeModulationUnits = new double[OperatorCount + 1];
    private readonly double[] _ratioFrequencyMultipliers = new double[OperatorCount + 1];
    private readonly double[] _fixedFrequenciesHz = new double[OperatorCount + 1];
    private readonly bool[] _isFixedFrequency = new bool[OperatorCount + 1];
    private readonly bool[] _isEnabled = new bool[OperatorCount + 1];
    private readonly bool[] _isCarrier = new bool[OperatorCount + 1];
    private readonly FmOperatorMode[] _modes = new FmOperatorMode[OperatorCount + 1];
    private readonly FmWaveform[] _waveforms = new FmWaveform[OperatorCount + 1];
    private readonly float[]?[][] _waveTables = new float[]?[OperatorCount + 1][];
    private readonly float[]?[] _activeWaveTables = new float[]?[OperatorCount + 1];
    private readonly double[] _modeAmounts = new double[OperatorCount + 1];
    private readonly double[] _leftGains = new double[OperatorCount + 1];
    private readonly double[] _rightGains = new double[OperatorCount + 1];
    private readonly int[] _sourceCounts = new int[OperatorCount + 1];
    private readonly int[] _sources = new int[(OperatorCount + 1) * OperatorCount];
    private readonly double[] _sourceDepths = new double[(OperatorCount + 1) * OperatorCount];
    private readonly double[] _filterCoefficients = new double[OperatorCount + 1];
    private readonly double[] _filterLow = new double[OperatorCount + 1];
    private readonly double[] _filterBand = new double[OperatorCount + 1];
    private readonly uint[] _noiseStates = new uint[OperatorCount + 1];
    private readonly double[] _sampleAndHoldValues = new double[OperatorCount + 1];
    private readonly int[] _rateBuffer = new int[4];
    private readonly int[] _levelBuffer = new int[4];
    private readonly PitchEnvelope _pitchEnvelope = new();
    private readonly HalfBandDecimator _leftDecimator = new();
    private readonly HalfBandDecimator _rightDecimator = new();
    private FmSynthesizer? _synthesizer;
    private FmSynthesizer.SharedLfoState? _lfo;
    private FmPatch? _patch;
    private double _sampleRate = 48_000.0;
    private double _renderSampleRate = 48_000.0;
    private int _oversampling = 1;
    private double _feedbackScale;
    private int _feedbackSource;
    private int _feedbackTarget;
    private double _carrierNormalization = 1.0;
    private double _patchGain = 1.0;
    private double _feedbackHistoryNewest;
    private double _feedbackHistoryOlder;
    private double _baseNoteNumber;
    private int _framesUntilControlUpdate;
    private double _loudestCarrierAmplitude;
    private bool _isActive;
    private bool _isReleasing;

    /// <inheritdoc />
    public override bool IsActive => _isActive;

    /// <inheritdoc />
    public override bool IsReleasing => _isReleasing;

    /// <inheritdoc />
    public override void Prepare(double sampleRate)
    {
        // Hüllkurven laufen immer mit der Ausgabe-Abtastrate; nur die Operatoren rechnen bei Überabtastung doppelt.
        _sampleRate = sampleRate;
        _renderSampleRate = sampleRate * _oversampling;
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            _envelopes[operatorNumber].Prepare(sampleRate);
            _noiseStates[operatorNumber] = (uint)(0x9E3779B9u * (uint)operatorNumber) | 1u;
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

        FmPatch patch = _synthesizer.CurrentPatch;
        ConfigureVoice(patch);
        int transposedNote = Math.Clamp(noteNumber + patch.TransposeSemitones, 0, 127);
        _baseNoteNumber = transposedNote;
        StartPlay(patch);
        int midiVelocity = Math.Clamp((int)Math.Round(velocity * 127.0), 1, 127);
        bool isKeySyncOn = patch.IsOscillatorKeySyncOn;

        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            FmOperatorSettings op = patch.Operators[operatorNumber - 1];
            _isEnabled[operatorNumber] = op.IsEnabled;
            _isCarrier[operatorNumber] = op.IsCarrier;
            _operatorOutputs[operatorNumber] = 0.0;
            _filterLow[operatorNumber] = 0.0;
            _filterBand[operatorNumber] = 0.0;
            if (!op.IsEnabled)
            {
                _envelopes[operatorNumber].Stop();
                continue;
            }

            for (int stageIndex = 0; stageIndex < 4; stageIndex++)
            {
                _rateBuffer[stageIndex] = op.Rates[stageIndex];
                _levelBuffer[stageIndex] = op.Levels[stageIndex];
            }

            int outputLevel = Dx7Envelope.ScaleOutputLevel(op.OutputLevel);
            outputLevel += ScaleLevel(transposedNote, op.BreakPoint, op.LeftDepth, op.RightDepth, op.LeftCurve, op.RightCurve);
            outputLevel = Math.Min(127, outputLevel) << 5;
            outputLevel += ScaleVelocity(midiVelocity, op.VelocitySensitivity);
            outputLevel = Math.Max(0, outputLevel);
            int rateScaling = ScaleRate(transposedNote, op.RateScaling);
            _envelopes[operatorNumber].Start(_rateBuffer, _levelBuffer, outputLevel, rateScaling);

            ConfigureOperator(op, operatorNumber);
            if (isKeySyncOn || !isStolen)
            {
                _phases[operatorNumber] = 0.0;
            }
        }

        ConfigureRouting(patch);
        OffsetUnisonPhases();
        StartModulation(patch, velocity, isLegato: false);
        _feedbackHistoryNewest = 0.0;
        _feedbackHistoryOlder = 0.0;
        _pitchEnvelope.Start(patch);
        _framesUntilControlUpdate = 0;
        _isActive = true;
        _isReleasing = false;
    }

    /// <summary>
    /// Neuer Klang während die Stimme klingt (Audio-Thread): Verschaltung, Frequenzen, Wellenformen, Modi, Panorama und
    /// Rückkopplung sofort; Pegel und Hüllkurven bleiben bis zum nächsten Anschlag. Neu eingeschaltete Operatoren
    /// setzen erst mit dem nächsten Anschlag ein.
    /// </summary>
    internal void ApplyPatchChange(FmPatch patch)
    {
        ConfigureVoice(patch);
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            FmOperatorSettings op = patch.Operators[operatorNumber - 1];
            if (!op.IsEnabled)
            {
                _isEnabled[operatorNumber] = false;
                continue;
            }

            if (_isEnabled[operatorNumber])
            {
                _isCarrier[operatorNumber] = op.IsCarrier;
                ConfigureOperator(op, operatorNumber);
            }
        }

        ConfigureRouting(patch);
        _framesUntilControlUpdate = 0;
    }

    // Werte der ganzen Stimme: Überabtastung, Trägerzahl, Rückkopplung.
    private void ConfigureVoice(FmPatch patch)
    {
        _patch = patch;
        int oversampling = patch.NeedsOversampling ? OversamplingFactor : 1;
        if (oversampling != _oversampling)
        {
            _oversampling = oversampling;
            _renderSampleRate = _sampleRate * oversampling;
            _leftDecimator.Reset();
            _rightDecimator.Reset();
        }

        _carrierNormalization = 1.0 / Math.Sqrt(Math.Max(1, patch.CarrierCount));
        _patchGain = patch.VolumeDecibels == 0.0 ? 1.0 : Math.Pow(10.0, patch.VolumeDecibels / 20.0);
        double feedbackAmount = patch.FeedbackAmount;
        _feedbackScale = feedbackAmount <= 0.0 ? 0.0 : 0.5 * Math.Pow(2.0, feedbackAmount - 8);
        _feedbackSource = patch.FeedbackSource;
        _feedbackTarget = patch.FeedbackTarget;
        ConfigureModulation(patch);
    }

    // Feste Werte eines Operators (ohne Hüllkurve und Pegel).
    private void ConfigureOperator(FmOperatorSettings op, int operatorNumber)
    {
        ConfigureOperatorFrequency(op, operatorNumber);
        _amplitudeModulationUnits[operatorNumber] = AmplitudeModulationSensitivityTable[op.AmplitudeModulationSensitivity];
        _modes[operatorNumber] = op.Mode;
        _waveforms[operatorNumber] = op.Waveform;
        _isSineFm[operatorNumber] = op.Mode == FmOperatorMode.FrequencyModulation && op.Waveform == FmWaveform.Sine;
        _isSimpleOperator[operatorNumber] = op.Mode is FmOperatorMode.FrequencyModulation or FmOperatorMode.RingModulation or FmOperatorMode.WaveFolder;
        _waveTables[operatorNumber] = FmWaveTables.TryGet(op.Waveform, op.Skirt, op.Resonance) ?? NoWaveTables;
        _modeAmounts[operatorNumber] = op.ModeAmount;
        _leftGains[operatorNumber] = op.Pan <= 0.0 ? 1.0 : 1.0 - op.Pan;
        _rightGains[operatorNumber] = op.Pan >= 0.0 ? 1.0 : 1.0 + op.Pan;
    }

    // Modulatoren je Operator (aufsteigend, wie der DX7 sie addiert) und Rechenreihenfolge 8 → 1.
    private void ConfigureRouting(FmPatch patch)
    {
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            int sourceCount = 0;
            if (_isEnabled[operatorNumber])
            {
                for (int modulatorNumber = 1; modulatorNumber <= OperatorCount; modulatorNumber++)
                {
                    double depth = patch.ModulationDepths[((modulatorNumber - 1) * OperatorCount) + operatorNumber - 1];
                    if (depth > 0.0 && patch.Operators[modulatorNumber - 1].IsEnabled)
                    {
                        _sources[(operatorNumber * OperatorCount) + sourceCount] = modulatorNumber;
                        _sourceDepths[(operatorNumber * OperatorCount) + sourceCount] = depth;
                        sourceCount++;
                    }
                }
            }

            _sourceCounts[operatorNumber] = sourceCount;
        }

        _activeOperatorCount = 0;
        for (int operatorNumber = OperatorCount; operatorNumber >= 1; operatorNumber--)
        {
            if (_isEnabled[operatorNumber])
            {
                _activeOperators[_activeOperatorCount++] = operatorNumber;
            }
        }
    }

    /// <inheritdoc />
    public override void Release()
    {
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            _envelopes[operatorNumber].Release();
        }

        _pitchEnvelope.Release();
        ReleaseModulation();
        _isReleasing = true;
    }

    /// <inheritdoc />
    public override void Silence()
    {
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            _envelopes[operatorNumber].Stop();
        }

        _leftDecimator.Reset();
        _rightDecimator.Reset();
        _isActive = false;
        _isReleasing = false;
    }

    /// <inheritdoc />
    public override void RenderAdding(Span<float> leftChannel, Span<float> rightChannel)
    {
        if (_lfo is null || _patch is null)
        {
            return;
        }

        _loudestCarrierAmplitude = 0.0;
        double amplitudeModulation = _lfo.AmplitudeDepth * (1.0 - _lfo.UnipolarValue) * MaximumAmplitudeModulationUnits;
        double outputScale = OutputGain * _carrierNormalization * _patchGain;
        if (_oversampling == 1)
        {
            for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
            {
                AdvanceControl(amplitudeModulation);
                RenderSample(out double leftSum, out double rightSum);
                if (_isFilterOn || _hasGainModulation || _hasUnisonShaping)
                {
                    ProcessVoiceOutput(ref leftSum, ref rightSum);
                }

                // Gleiche Rechenreihenfolge wie der DX7-Kern: Summe · Pegel · Normierung.
                leftChannel[frameIndex] += (float)(leftSum * OutputGain * _carrierNormalization * _patchGain);
                rightChannel[frameIndex] += (float)(rightSum * OutputGain * _carrierNormalization * _patchGain);
            }
        }
        else
        {
            for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
            {
                AdvanceControl(amplitudeModulation);
                RenderSample(out double firstLeft, out double firstRight);
                RenderSample(out double secondLeft, out double secondRight);
                double left = _leftDecimator.Process(firstLeft, secondLeft);
                double right = _rightDecimator.Process(firstRight, secondRight);
                if (_isFilterOn || _hasGainModulation || _hasUnisonShaping)
                {
                    ProcessVoiceOutput(ref left, ref right);
                }

                leftChannel[frameIndex] += (float)(left * outputScale);
                rightChannel[frameIndex] += (float)(right * outputScale);
            }
        }

        if (_isReleasing && _loudestCarrierAmplitude < SilenceAmplitude)
        {
            _isActive = false;
            _isReleasing = false;
            _leftDecimator.Reset();
            _rightDecimator.Reset();
        }
    }

    internal void Attach(FmSynthesizer synthesizer, FmSynthesizer.SharedLfoState lfo)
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

    private static Dx7Envelope[] CreateEnvelopes()
    {
        Dx7Envelope[] envelopes = new Dx7Envelope[OperatorCount + 1];
        for (int operatorNumber = 0; operatorNumber <= OperatorCount; operatorNumber++)
        {
            envelopes[operatorNumber] = new Dx7Envelope();
        }

        return envelopes;
    }

    private static int ScaleCurve(int keyGroup, int depth, int curve)
    {
        int scale = curve is 0 or 3
            ? (keyGroup * depth * 329) >> 12
            : (ExponentialScaleTable[Math.Min(keyGroup, ExponentialScaleTable.Length - 1)] * depth * 329) >> 15;
        return curve < 2 ? -scale : scale;
    }

    // Einmal je Ausgabe-Sample: Frequenzen (alle 16 Samples), Tonhöhen-Hüllkurve und Pegel aller Operatoren.
    private void AdvanceControl(double amplitudeModulation)
    {
        if (_framesUntilControlUpdate <= 0)
        {
            if (_patch is not null)
            {
                AdvancePlay(_patch);
                UpdateModulation(_patch, ControlIntervalFrames);
            }

            UpdatePhaseIncrements();
            _framesUntilControlUpdate = ControlIntervalFrames;
        }

        _framesUntilControlUpdate--;
        _pitchEnvelope.Advance();
        for (int operatorNumber = OperatorCount; operatorNumber >= 1; operatorNumber--)
        {
            if (_isEnabled[operatorNumber])
            {
                double levelUnits = (_envelopes[operatorNumber].NextLevel() / 65_536.0) - (amplitudeModulation * _amplitudeModulationUnits[operatorNumber]);
                if (_hasLevelModulation)
                {
                    levelUnits = ModulatedLevelUnits(operatorNumber, levelUnits);
                }
                double amplitude = AudioMath.FastExp2((levelUnits / LevelUnitsPerOctave) - LevelOffsetOctaves);
                _amplitudes[operatorNumber] = amplitude;
                if (_isCarrier[operatorNumber])
                {
                    _loudestCarrierAmplitude = Math.Max(_loudestCarrierAmplitude, amplitude);
                }
            }
        }
    }

    // Ein Sample in der Rechen-Abtastrate (bei Überabtastung zweimal je Ausgabe-Sample).
    private void RenderSample(out double leftSum, out double rightSum)
    {
        leftSum = 0.0;
        rightSum = 0.0;

        // Ohne Grenzprüfungen: alle Felder haben feste Länge (Operatoren 1–8, Quellen 9 · 8).
        ref double outputs = ref MemoryMarshal.GetArrayDataReference(_operatorOutputs);
        ref double phases = ref MemoryMarshal.GetArrayDataReference(_phases);
        ref double increments = ref MemoryMarshal.GetArrayDataReference(_phaseIncrements);
        ref double amplitudes = ref MemoryMarshal.GetArrayDataReference(_amplitudes);
        ref int sources = ref MemoryMarshal.GetArrayDataReference(_sources);
        ref double sourceDepths = ref MemoryMarshal.GetArrayDataReference(_sourceDepths);
        ref int activeOperators = ref MemoryMarshal.GetArrayDataReference(_activeOperators);

        for (int activeIndex = 0; activeIndex < _activeOperatorCount; activeIndex++)
        {
            int operatorNumber = Unsafe.Add(ref activeOperators, activeIndex);
            double amplitude = Unsafe.Add(ref amplitudes, operatorNumber);
            double phase = Unsafe.Add(ref phases, operatorNumber);
            double operatorOutput;
            if (amplitude < SkipAmplitude && _isSimpleOperator[operatorNumber])
            {
                // Unhörbar leise (unter −140 dB): nur die Phase weiterdrehen.
                operatorOutput = 0.0;
            }
            else
            {
                // Eingang: Summe der Modulatoren (höhere Nummern aus diesem Sample, sonst aus dem vorigen).
                double modulationInput = 0.0;
                int sourceBase = operatorNumber * OperatorCount;
                int sourceCount = _sourceCounts[operatorNumber];
                for (int sourceIndex = 0; sourceIndex < sourceCount; sourceIndex++)
                {
                    modulationInput += Unsafe.Add(ref outputs, Unsafe.Add(ref sources, sourceBase + sourceIndex)) * Unsafe.Add(ref sourceDepths, sourceBase + sourceIndex);
                }

                if (operatorNumber == _feedbackTarget && _feedbackScale > 0.0)
                {
                    modulationInput += (_feedbackHistoryNewest + _feedbackHistoryOlder) * _feedbackScale;
                }

                operatorOutput = _isSineFm[operatorNumber]
                    ? amplitude * SineTable.Lookup(phase + modulationInput)
                    : _modes[operatorNumber] switch
                    {
                        FmOperatorMode.FrequencyModulation => amplitude * Wave(operatorNumber, phase + modulationInput),
                        FmOperatorMode.RingModulation => amplitude * Wave(operatorNumber, phase) * (sourceCount > 0 ? modulationInput : 1.0),
                        FmOperatorMode.Filter => amplitude * Filter(operatorNumber, sourceCount > 0 ? modulationInput : Wave(operatorNumber, phase), 0.0),
                        FmOperatorMode.FilterFm => amplitude * Filter(operatorNumber, Wave(operatorNumber, phase), modulationInput),
                        _ => amplitude * Fold((Wave(operatorNumber, phase) + modulationInput) * (1.0 + (_modeAmounts[operatorNumber] * 7.0))),
                    };
            }

            phase += Unsafe.Add(ref increments, operatorNumber);
            if (phase >= 1.0)
            {
                phase -= 1.0;
                if (_waveforms[operatorNumber] == FmWaveform.NoiseSampleAndHold)
                {
                    _sampleAndHoldValues[operatorNumber] = NextNoise(operatorNumber);
                }
            }

            Unsafe.Add(ref phases, operatorNumber) = phase;
            Unsafe.Add(ref outputs, operatorNumber) = operatorOutput;
            if (operatorNumber == _feedbackSource)
            {
                _feedbackHistoryOlder = _feedbackHistoryNewest;
                _feedbackHistoryNewest = operatorOutput;
            }

            if (_isCarrier[operatorNumber])
            {
                leftSum += operatorOutput * _leftGains[operatorNumber];
                rightSum += operatorOutput * _rightGains[operatorNumber];
            }
        }
    }


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private double Wave(int operatorNumber, double phaseCycles)
    {
        switch (_waveforms[operatorNumber])
        {
            case FmWaveform.Sine:
                return SineTable.Lookup(phaseCycles);
            case FmWaveform.Noise:
                return NextNoise(operatorNumber);
            case FmWaveform.NoiseSampleAndHold:
                return _sampleAndHoldValues[operatorNumber];
            default:
                float[]? table = _activeWaveTables[operatorNumber];
                return table is null ? SineTable.Lookup(phaseCycles) : FmWaveTables.Lookup(table, phaseCycles);
        }
    }

    // Tiefpass (Zustandsvariablen-Filter) mit der Operatorfrequenz als Eckfrequenz; der Eingang verschiebt sie bei Filter-FM.
    private double Filter(int operatorNumber, double input, double cutoffModulation)
    {
        double coefficient = _filterCoefficients[operatorNumber];
        if (cutoffModulation != 0.0)
        {
            coefficient = Math.Min(1.2, coefficient * AudioMath.FastExp2(Math.Clamp(cutoffModulation * 2.0, -8.0, 4.0)));
        }

        // Filter: Stärke = Resonanz; Filter-FM: feste, deutliche Resonanz (Stärke verschiebt die Eckfrequenz).
        double damping = _modes[operatorNumber] == FmOperatorMode.FilterFm ? 0.7 : 2.0 - (1.9 * _modeAmounts[operatorNumber]);
        double low = _filterLow[operatorNumber];
        double band = _filterBand[operatorNumber];
        double high = (input - ((coefficient + damping) * band) - low) / (1.0 + (coefficient * (coefficient + damping)));
        double newBand = (coefficient * high) + band;
        double newLow = (coefficient * newBand) + low;
        _filterBand[operatorNumber] = (coefficient * high) + newBand;
        _filterLow[operatorNumber] = (coefficient * newBand) + newLow;
        return newLow;
    }

    // Weiches Falten: sin(π/2 · x) – bleibt in ±1, jede Überschreitung kehrt die Welle um.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static double Fold(double value) => SineTable.Lookup(value * 0.25);

    private double NextNoise(int operatorNumber)
    {
        uint state = _noiseStates[operatorNumber];
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _noiseStates[operatorNumber] = state;
        return (state * (1.0 / uint.MaxValue) * 2.0) - 1.0;
    }

    private void ConfigureOperatorFrequency(FmOperatorSettings op, int operatorNumber)
    {
        _isFixedFrequency[operatorNumber] = op.IsFixedFrequency;
        if (op.IsFixedFrequency)
        {
            _fixedFrequenciesHz[operatorNumber] = Math.Pow(10.0, (op.Coarse & 3) + (op.Fine / 100.0));
            return;
        }

        double coarseMultiplier = op.Coarse == 0 ? 0.5 : op.Coarse;
        double baseFrequencyHz = AudioMath.NoteNumberToFrequency(_baseNoteNumber);
        double logFrequency = Math.Log2(baseFrequencyHz);

        // Verstimmung wie beim DX7: in tiefen Lagen stärker als in hohen.
        double detuneOctavesPerStep = 0.0209 * Math.Exp(-0.396 * logFrequency) / 7.0 * logFrequency;
        double detuneFactor = Math.Pow(2.0, detuneOctavesPerStep * (op.Detune - 7));
        _ratioFrequencyMultipliers[operatorNumber] = coarseMultiplier * (1.0 + (op.Fine / 100.0)) * detuneFactor;
    }

    private void UpdatePhaseIncrements()
    {
        double pitchOffsetOctaves = _pitchEnvelope.CurrentOffsetOctaves + (_lfo?.PitchOffsetOctaves ?? 0.0) + _modulationPitchOctaves
            + _unisonPitchOctaves + _driftOctaves;
        double baseFrequencyHz = AudioMath.NoteNumberToFrequency(_pitchNote) * Math.Pow(2.0, pitchOffsetOctaves);
        double maximumIncrement = 0.49;
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            if (!_isEnabled[operatorNumber])
            {
                continue;
            }

            double operatorFrequencyHz = _isFixedFrequency[operatorNumber]
                ? _fixedFrequenciesHz[operatorNumber]
                : baseFrequencyHz * _ratioFrequencyMultipliers[operatorNumber];
            if (_hasOperatorPitchModulation && _operatorPitchOctaves[operatorNumber] != 0.0)
            {
                operatorFrequencyHz *= Math.Pow(2.0, _operatorPitchOctaves[operatorNumber]);
            }

            double increment = Math.Min(maximumIncrement, operatorFrequencyHz / _renderSampleRate);
            _phaseIncrements[operatorNumber] = increment;
            _activeWaveTables[operatorNumber] = _waveTables[operatorNumber][FmWaveTables.BandFor(increment)];
            if (_modes[operatorNumber] == FmOperatorMode.Filter)
            {
                // Eckfrequenz = Operatorfrequenz (bilineare Vorverzerrung).
                _filterCoefficients[operatorNumber] = Math.Tan(Math.PI * Math.Min(0.45, increment));
            }
            else if (_modes[operatorNumber] == FmOperatorMode.FilterFm)
            {
                // Grund-Eckfrequenz: Grundton bis 16-fach darüber (Stärke), der Eingang verschiebt sie.
                _filterCoefficients[operatorNumber] = Math.Tan(Math.PI * Math.Min(0.45, increment * Math.Pow(2.0, _modeAmounts[operatorNumber] * 4.0)));
            }
        }
    }

    /// <summary>
    /// Halbband-Tiefpass mit Halbierung der Abtastrate (31 Koeffizienten, Blackman-Fenster): entfernt die Spiegelfrequenzen
    /// der überabgetasteten Rechnung.
    /// </summary>
    private sealed class HalfBandDecimator
    {
        private const int TapCount = 31;
        private static readonly double[] Coefficients = CreateCoefficients();
        private static readonly int[] NonZeroTaps = [.. Enumerable.Range(0, TapCount).Where(tapIndex => Coefficients[tapIndex] != 0.0)];
        private static readonly double[] NonZeroCoefficients = [.. NonZeroTaps.Select(tapIndex => Coefficients[tapIndex])];
        private readonly double[] _history = new double[TapCount * 2];
        private int _writeIndex;

        public void Reset()
        {
            Array.Clear(_history);
            _writeIndex = 0;
        }

        public double Process(double first, double second)
        {
            Push(first);
            Push(second);
            double sum = 0.0;
            int newestIndex = _writeIndex - 1 + TapCount;
            for (int index = 0; index < NonZeroTaps.Length; index++)
            {
                sum += NonZeroCoefficients[index] * _history[newestIndex - NonZeroTaps[index]];
            }

            return sum;
        }

        private void Push(double value)
        {
            // Doppelt gespeichert, damit das Fenster ohne Modulo gelesen werden kann.
            _history[_writeIndex] = value;
            _history[_writeIndex + TapCount] = value;
            _writeIndex = (_writeIndex + 1) % TapCount;
        }

        private static double[] CreateCoefficients()
        {
            double[] coefficients = new double[TapCount];
            int center = TapCount / 2;
            double sum = 0.0;
            for (int tapIndex = 0; tapIndex < TapCount; tapIndex++)
            {
                int offset = tapIndex - center;
                double sinc = offset == 0 ? 0.5 : offset % 2 == 0 ? 0.0 : Math.Sin(Math.PI * offset / 2.0) / (Math.PI * offset);
                double window = 0.42 - (0.5 * Math.Cos(2.0 * Math.PI * tapIndex / (TapCount - 1))) + (0.08 * Math.Cos(4.0 * Math.PI * tapIndex / (TapCount - 1)));
                coefficients[tapIndex] = sinc * window;
                sum += coefficients[tapIndex];
            }

            for (int tapIndex = 0; tapIndex < TapCount; tapIndex++)
            {
                coefficients[tapIndex] /= sum;
            }

            return coefficients;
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

        public void Start(FmPatch patch)
        {
            _isFlat = true;
            for (int stageIndex = 0; stageIndex < 4; stageIndex++)
            {
                int level = patch.PitchLevels[stageIndex];
                int rate = patch.PitchRates[stageIndex];
                _isFlat &= level == 50;
                _targetOffsets[stageIndex] = LevelToOctaves(level);
                double levelsPerSecond = 0.5 * Math.Pow(2.0, rate / 9.5);
                _stepsPerSample[stageIndex] = levelsPerSecond * (8.0 / 99.0) / _sampleRate;
            }

            // Startpunkt ist L4 (wie beim DX7).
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
