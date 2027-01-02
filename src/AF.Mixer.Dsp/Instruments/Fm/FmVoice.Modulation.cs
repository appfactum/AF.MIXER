namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Modulation einer FM-Stimme (Etappe 4): Stimmenfilter, LFO 2 und 3, zwei Modulations-Hüllkurven, Modulationsmatrix,
/// Tonhöhenrad und MPE. Gerechnet wird alle 16 Samples; Pegel, Lautstärke und Panorama gleiten dazwischen.
/// Ohne Modulation (alle Ziele 0) rechnet die Stimme Sample für Sample wie zuvor.
/// </summary>
public sealed partial class FmVoice
{
    private const int SourceCount = (int)FmModulationSource.PadZ + 1;
    private const int DestinationCount = (int)FmModulationDestination.Operator8Pitch + 1;
    private const double LevelUnitsPerModulationUnit = 2_048.0;
    private const double MaximumModulatedLevelUnits = 4_096.0;

    private readonly double[] _sourceValues = new double[SourceCount];
    private readonly double[] _destinationValues = new double[DestinationCount];
    private readonly double[] _levelOffsets = new double[OperatorCount + 1];
    private readonly double[] _levelOffsetSteps = new double[OperatorCount + 1];
    private readonly double[] _operatorPitchOctaves = new double[OperatorCount + 1];
    private readonly ModulationEnvelope _modEnvelope1 = new();
    private readonly ModulationEnvelope _modEnvelope2 = new();
    private readonly VoiceLfo _lfo2 = new(0x2545F491u);
    private readonly VoiceLfo _lfo3 = new(0x9E3779B1u);
    private readonly VoiceFilter _leftFilter = new();
    private readonly VoiceFilter _rightFilter = new();
    private uint _randomState = 0x6C078965u;
    private double _velocity;
    private double _noteRandom;
    private double _modulationPitchOctaves;
    private double _modulatedFeedbackScale = -1.0;
    private bool _hasLevelModulation;
    private bool _hasOperatorPitchModulation;
    private bool _hasGainModulation;
    private bool _isFilterOn;
    private double _leftGain = 1.0;
    private double _rightGain = 1.0;
    private double _leftGainStep;
    private double _rightGainStep;

    // Ziel-Felder, die eine Stimme gerade benutzt (aus der Matrix), damit unbenutzte Pfade nichts kosten.
    private bool _usesLevelDestinations;
    private bool _usesOperatorPitchDestinations;
    private bool _usesGainDestinations;
    private bool _usesFeedbackDestination;
    private bool _usesLfo2;
    private bool _usesLfo3;

    private static readonly FmModulationSlot EmptySlot = new();

    /// <summary>Wert einer Quelle bei der letzten Berechnung (für Tests und Anzeige).</summary>
    internal double SourceValue(FmModulationSource source) => _sourceValues[(int)source];

    /// <summary>Wert eines Ziels bei der letzten Berechnung (für Tests und Anzeige).</summary>
    internal double DestinationValue(FmModulationDestination destination) => _destinationValues[(int)destination];

    // Welche Teile der Modulation der Klang braucht (bei jedem Anschlag und jeder Klangänderung).
    private void ConfigureModulation(FmPatch patch)
    {
        _usesLevelDestinations = false;
        _usesOperatorPitchDestinations = false;
        _usesGainDestinations = false;
        _usesFeedbackDestination = false;
        _usesLfo2 = false;
        _usesLfo3 = false;
        foreach (FmModulationSlot slot in patch.ModulationSlots)
        {
            if (!slot.IsActive)
            {
                continue;
            }

            _usesLfo2 |= slot.Source == FmModulationSource.Lfo2 || slot.Via == FmModulationSource.Lfo2;
            _usesLfo3 |= slot.Source == FmModulationSource.Lfo3 || slot.Via == FmModulationSource.Lfo3;
            switch (slot.Destination)
            {
                case FmModulationDestination.Volume or FmModulationDestination.Pan:
                    _usesGainDestinations = true;
                    break;
                case FmModulationDestination.Feedback:
                    _usesFeedbackDestination = true;
                    break;
                case FmModulationDestination.ModulatorLevels:
                case >= FmModulationDestination.Operator1Level and <= FmModulationDestination.Operator8Level:
                    _usesLevelDestinations = true;
                    break;
                case >= FmModulationDestination.Operator1Pitch and <= FmModulationDestination.Operator8Pitch:
                    _usesOperatorPitchDestinations = true;
                    break;
            }
        }

        bool wasFilterOn = _isFilterOn;
        _isFilterOn = patch.Filter.Type != FmFilterType.Off;
        if (_isFilterOn && !wasFilterOn)
        {
            _leftFilter.Reset();
            _rightFilter.Reset();
        }

        if (!_usesFeedbackDestination)
        {
            _modulatedFeedbackScale = -1.0;
        }

        if (!_usesLevelDestinations && _hasLevelModulation)
        {
            Array.Clear(_levelOffsets);
            Array.Clear(_levelOffsetSteps);
            _hasLevelModulation = false;
        }

        if (!_usesOperatorPitchDestinations && _hasOperatorPitchModulation)
        {
            Array.Clear(_operatorPitchOctaves);
            _hasOperatorPitchModulation = false;
        }

        if (!_usesGainDestinations && _hasGainModulation)
        {
            _leftGain = 1.0;
            _rightGain = 1.0;
            _leftGainStep = 0.0;
            _rightGainStep = 0.0;
            _hasGainModulation = false;
        }
    }

    // Anschlag: Hüllkurven und LFOs neu, Zufallswert und Anschlag merken.
    private void StartModulation(FmPatch patch, float velocity, bool isLegato)
    {
        _velocity = Math.Clamp(velocity, 0f, 1f);
        _noteRandom = NextRandom(ref _randomState);
        if (!isLegato)
        {
            _modEnvelope1.Start(patch.ModEnvelope1);
            _modEnvelope2.Start(patch.ModEnvelope2);
            _lfo2.Start(patch.Lfo2, _synthesizer?.FreeLfoPhase(0) ?? 0.0);
            _lfo3.Start(patch.Lfo3, _synthesizer?.FreeLfoPhase(1) ?? 0.0);
            if (_isFilterOn)
            {
                _leftFilter.Reset();
                _rightFilter.Reset();
            }
        }

        _modulatedFeedbackScale = -1.0;
    }

    private void ReleaseModulation()
    {
        _modEnvelope1.Release();
        _modEnvelope2.Release();
    }

    // Alle 16 Samples: Quellen lesen, Matrix rechnen, Ziele vorbereiten.
    private void UpdateModulation(FmPatch patch, int controlFrames)
    {
        FmSynthesizer? synthesizer = _synthesizer;
        if (synthesizer is null)
        {
            return;
        }

        double seconds = controlFrames / _sampleRate;
        double[] sources = _sourceValues;
        double[] destinations = _destinationValues;

        // Hüllkurven laufen immer (das Filter nutzt Hüllkurve 1 auch ohne Matrix-Platz).
        sources[(int)FmModulationSource.ModEnvelope1] = _modEnvelope1.Advance(patch.ModEnvelope1, seconds);
        sources[(int)FmModulationSource.ModEnvelope2] = _modEnvelope2.Advance(patch.ModEnvelope2, seconds);
        double tempo = synthesizer.TempoBeatsPerMinute;
        sources[(int)FmModulationSource.Lfo2] = _usesLfo2
            ? _lfo2.Advance(patch.Lfo2, patch.Lfo2.EffectiveRateHz(tempo) * Math.Pow(2.0, destinations[(int)FmModulationDestination.Lfo2Rate] * 4.0), seconds)
            : 0.0;
        sources[(int)FmModulationSource.Lfo3] = _usesLfo3
            ? _lfo3.Advance(patch.Lfo3, patch.Lfo3.EffectiveRateHz(tempo) * Math.Pow(2.0, destinations[(int)FmModulationDestination.Lfo3Rate] * 4.0), seconds)
            : 0.0;
        sources[(int)FmModulationSource.Velocity] = _velocity;
        sources[(int)FmModulationSource.KeyTrack] = Math.Clamp((_baseNoteNumber - 60.0) / 60.0, -1.0, 1.0);
        sources[(int)FmModulationSource.ModWheel] = synthesizer.ModulationWheel;
        double globalBend = synthesizer.GlobalBend;
        double noteBend = synthesizer.NoteBendOf(this);
        sources[(int)FmModulationSource.PitchBend] = Math.Clamp(globalBend + noteBend, -1.0, 1.0);
        sources[(int)FmModulationSource.Aftertouch] = synthesizer.NotePressureOf(this);
        sources[(int)FmModulationSource.Breath] = synthesizer.Breath;
        sources[(int)FmModulationSource.Slide] = synthesizer.NoteSlideOf(this);
        sources[(int)FmModulationSource.Lfo1] = _lfo?.BipolarValue ?? 0.0;
        sources[(int)FmModulationSource.Random] = _noteRandom;
        double[] macros = patch.MacroValues;
        sources[(int)FmModulationSource.Macro1] = macros[0];
        sources[(int)FmModulationSource.Macro2] = macros[1];
        sources[(int)FmModulationSource.Macro3] = macros[2];
        sources[(int)FmModulationSource.Macro4] = macros[3];
        sources[(int)FmModulationSource.PadX] = patch.PadX;
        sources[(int)FmModulationSource.PadY] = patch.PadY;
        sources[(int)FmModulationSource.PadZ] = patch.PadZ;

        Array.Clear(destinations);
        FmModulationSlot[] slots = patch.ModulationSlots;
        for (int slotIndex = 0; slotIndex < slots.Length; slotIndex++)
        {
            FmModulationSlot slot = slots[slotIndex] ?? EmptySlot;
            if (!slot.IsActive)
            {
                continue;
            }

            double value = sources[(int)slot.Source] * slot.Amount;
            if (slot.Via != FmModulationSource.None)
            {
                value *= sources[(int)slot.Via];
            }

            destinations[(int)slot.Destination] += value;
        }

        // Tonhöhe: Matrix (1 = 12 Halbtöne), Tonhöhenrad, MPE-Rad der Note.
        _modulationPitchOctaves = destinations[(int)FmModulationDestination.Pitch]
            + (globalBend * patch.PitchBendRange / 12.0)
            + (noteBend * patch.MpePitchBendRange / 12.0)
            + (synthesizer.NotePitchOf(this) / 12.0);

        if (_usesOperatorPitchDestinations)
        {
            for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
            {
                _operatorPitchOctaves[operatorNumber] = destinations[(int)FmModulationDestination.Operator1Pitch + operatorNumber - 1];
            }

            _hasOperatorPitchModulation = true;
        }

        if (_usesLevelDestinations)
        {
            double modulatorOffset = destinations[(int)FmModulationDestination.ModulatorLevels];
            for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
            {
                double target = (destinations[(int)FmModulationDestination.Operator1Level + operatorNumber - 1]
                    + (_isCarrier[operatorNumber] ? 0.0 : modulatorOffset)) * LevelUnitsPerModulationUnit;
                _levelOffsetSteps[operatorNumber] = (target - _levelOffsets[operatorNumber]) / controlFrames;
            }

            _hasLevelModulation = true;
        }

        if (_usesGainDestinations)
        {
            double volumeDecibels = Math.Min(12.0, destinations[(int)FmModulationDestination.Volume] * 36.0);
            double volume = Math.Pow(10.0, volumeDecibels / 20.0);
            double pan = Math.Clamp(destinations[(int)FmModulationDestination.Pan], -1.0, 1.0);
            double leftTarget = volume * (pan <= 0.0 ? 1.0 : 1.0 - pan);
            double rightTarget = volume * (pan >= 0.0 ? 1.0 : 1.0 + pan);
            if (!_hasGainModulation)
            {
                _leftGain = leftTarget;
                _rightGain = rightTarget;
            }

            _leftGainStep = (leftTarget - _leftGain) / controlFrames;
            _rightGainStep = (rightTarget - _rightGain) / controlFrames;
            _hasGainModulation = true;
        }

        if (_usesFeedbackDestination)
        {
            double feedbackAmount = Math.Clamp(patch.FeedbackAmount + (destinations[(int)FmModulationDestination.Feedback] * 7.0), 0.0, 7.0);
            _modulatedFeedbackScale = feedbackAmount <= 0.0 ? 0.0 : 0.5 * Math.Pow(2.0, feedbackAmount - 8);
            _feedbackScale = _modulatedFeedbackScale;
        }

        if (_isFilterOn)
        {
            FmFilterSettings filter = patch.Filter;
            double cutoffOctaves = Math.Log2(filter.CutoffHz)
                + (destinations[(int)FmModulationDestination.FilterCutoff] * 8.0)
                + (filter.EnvelopeAmount * sources[(int)FmModulationSource.ModEnvelope1] * 6.0)
                + (filter.KeyTracking * (_baseNoteNumber - 60.0) / 12.0)
                + (filter.VelocityAmount * _velocity * 4.0);
            double cutoffHz = Math.Clamp(Math.Pow(2.0, cutoffOctaves), FmFilterSettings.MinimumCutoffHz, Math.Min(FmFilterSettings.MaximumCutoffHz, _sampleRate * 0.45));
            double resonance = Math.Clamp(filter.Resonance + destinations[(int)FmModulationDestination.FilterResonance], 0.0, 1.0);
            double coefficient = Math.Tan(Math.PI * cutoffHz / _sampleRate);
            _leftFilter.Configure(filter.Type, coefficient, resonance, filter.Drive);
            _rightFilter.Configure(filter.Type, coefficient, resonance, filter.Drive);
        }
    }

    // Je Ausgabe-Sample: Pegelversatz der Operatoren gleitet zum Ziel.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private double ModulatedLevelUnits(int operatorNumber, double levelUnits)
    {
        double offset = _levelOffsets[operatorNumber] + _levelOffsetSteps[operatorNumber];
        _levelOffsets[operatorNumber] = offset;
        return Math.Min(MaximumModulatedLevelUnits, levelUnits + offset);
    }

    // Filter und Lautstärke/Panorama der Stimme (in der Ausgabe-Abtastrate).
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ProcessVoiceOutput(ref double left, ref double right)
    {
        if (_isFilterOn)
        {
            left = _leftFilter.Process(left);
            right = _rightFilter.Process(right);
        }

        if (_hasGainModulation)
        {
            _leftGain += _leftGainStep;
            _rightGain += _rightGainStep;
            left *= _leftGain;
            right *= _rightGain;
        }

        if (_hasUnisonShaping)
        {
            left *= _unisonLeftGain;
            right *= _unisonRightGain;
        }
    }

    private static double NextRandom(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state * (1.0 / uint.MaxValue) * 2.0) - 1.0;
    }

    /// <summary>Modulations-Hüllkurve im Steuertakt: Verzögerung, Anstieg (linear), Halten, Abfall und Ausklang (exponentiell).</summary>
    private sealed class ModulationEnvelope
    {
        // Erreicht nach der eingestellten Zeit 1 % des Abstands (e^−4,6).
        private const double TimeConstantFactor = 4.6;
        private Stage _stage = Stage.Idle;
        private double _value;
        private double _stageSeconds;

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

        public void Start(FmEnvelopeSettings settings)
        {
            _value = 0.0;
            _stageSeconds = 0.0;
            _stage = settings.DelaySeconds > 0.0 ? Stage.Delay : Stage.Attack;
        }

        public void Release()
        {
            if (_stage != Stage.Idle)
            {
                _stage = Stage.Release;
            }
        }

        public double Advance(FmEnvelopeSettings settings, double seconds)
        {
            switch (_stage)
            {
                case Stage.Delay:
                    _stageSeconds += seconds;
                    if (_stageSeconds >= settings.DelaySeconds)
                    {
                        _stage = Stage.Attack;
                        _stageSeconds = 0.0;
                    }

                    break;
                case Stage.Attack:
                    _value = settings.AttackSeconds <= 0.0 ? 1.0 : _value + (seconds / settings.AttackSeconds);
                    if (_value >= 1.0)
                    {
                        _value = 1.0;
                        _stage = Stage.Hold;
                        _stageSeconds = 0.0;
                    }

                    break;
                case Stage.Hold:
                    _stageSeconds += seconds;
                    if (_stageSeconds >= settings.HoldSeconds)
                    {
                        _stage = Stage.Decay;
                    }

                    break;
                case Stage.Decay:
                    _value = settings.DecaySeconds <= 0.0
                        ? settings.Sustain
                        : settings.Sustain + ((_value - settings.Sustain) * Math.Exp(-TimeConstantFactor * seconds / settings.DecaySeconds));
                    if (Math.Abs(_value - settings.Sustain) < 1e-4)
                    {
                        _stage = Stage.Sustain;
                    }

                    break;
                case Stage.Sustain:
                    _value = settings.Sustain;
                    break;
                case Stage.Release:
                    _value = settings.ReleaseSeconds <= 0.0 ? 0.0 : _value * Math.Exp(-TimeConstantFactor * seconds / settings.ReleaseSeconds);
                    if (_value < 1e-5)
                    {
                        _value = 0.0;
                        _stage = Stage.Idle;
                    }

                    break;
            }

            return _value;
        }
    }

    /// <summary>LFO einer Stimme im Steuertakt, mit Verzögerung und Einblenden.</summary>
    private sealed class VoiceLfo(uint seed)
    {
        private uint _randomState = seed;
        private double _phase;
        private double _elapsedSeconds;
        private double _heldValue;
        private double _randomFrom;
        private double _randomTo;

        public void Start(FmLfoSettings settings, double freePhase)
        {
            _phase = settings.IsKeySyncOn ? settings.StartPhase : freePhase;
            _elapsedSeconds = 0.0;
            _heldValue = NextRandom(ref _randomState);
            _randomFrom = _heldValue;
            _randomTo = NextRandom(ref _randomState);
        }

        public double Advance(FmLfoSettings settings, double rateHz, double seconds)
        {
            _elapsedSeconds += seconds;
            _phase += rateHz * seconds;
            if (_phase >= 1.0)
            {
                _phase -= Math.Floor(_phase);
                _heldValue = NextRandom(ref _randomState);
                _randomFrom = _randomTo;
                _randomTo = NextRandom(ref _randomState);
            }

            double value = settings.Waveform switch
            {
                FmLfoWaveform.Sine => SineTable.Lookup(_phase),
                FmLfoWaveform.Triangle => _phase < 0.25 ? 4.0 * _phase : _phase < 0.75 ? 2.0 - (4.0 * _phase) : (4.0 * _phase) - 4.0,
                FmLfoWaveform.SawUp => (2.0 * _phase) - 1.0,
                FmLfoWaveform.SawDown => 1.0 - (2.0 * _phase),
                FmLfoWaveform.Square => _phase < 0.5 ? 1.0 : -1.0,
                FmLfoWaveform.SampleAndHold => _heldValue,
                _ => _randomFrom + ((_randomTo - _randomFrom) * (0.5 - (0.5 * Math.Cos(Math.PI * _phase)))),
            };

            if (_elapsedSeconds < settings.DelaySeconds)
            {
                return 0.0;
            }

            return settings.FadeSeconds <= 0.0 ? value : value * Math.Min(1.0, (_elapsedSeconds - settings.DelaySeconds) / settings.FadeSeconds);
        }
    }

    /// <summary>
    /// Zustandsvariablen-Filter (Topologie mit Trapezregel, stabil bei schnellen Änderungen). Tiefpass 24 dB = zwei Stufen,
    /// die erste mit fester, sanfter Güte. Übersteuerung: weiche Sättigung vor dem Filter.
    /// </summary>
    private sealed class VoiceFilter
    {
        private const double FirstStageDamping = 1.848;
        private FmFilterType _type;
        private double _coefficient = 0.5;
        private double _damping = 2.0;
        private double _driveGain = 1.0;
        private double _driveMakeUp = 1.0;
        private bool _isDriven;
        private double _band1;
        private double _low1;
        private double _band2;
        private double _low2;

        public void Reset()
        {
            _band1 = 0.0;
            _low1 = 0.0;
            _band2 = 0.0;
            _low2 = 0.0;
        }

        public void Configure(FmFilterType type, double coefficient, double resonance, double drive)
        {
            _type = type;
            _coefficient = coefficient;
            _damping = 2.0 - (1.96 * resonance);
            _isDriven = drive > 0.0;
            _driveGain = 1.0 + (drive * 7.0);
            _driveMakeUp = 1.0 / (1.0 + (drive * 2.0));
        }

        public double Process(double input)
        {
            if (_isDriven)
            {
                input = SoftClip(input * _driveGain) * _driveMakeUp;
            }

            double g = _coefficient;
            if (_type == FmFilterType.LowPass24)
            {
                double first = Stage(input, g, FirstStageDamping, ref _band1, ref _low1, out _, out _);
                return Stage(first, g, _damping, ref _band2, ref _low2, out _, out _);
            }

            double low = Stage(input, g, _damping, ref _band1, ref _low1, out double band, out double high);
            return _type switch
            {
                FmFilterType.LowPass12 => low,
                FmFilterType.BandPass => band * _damping,
                FmFilterType.HighPass => high,
                FmFilterType.Notch => input - (_damping * band),
                _ => input,
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double Stage(double input, double g, double damping, ref double bandState, ref double lowState, out double band, out double high)
        {
            high = (input - ((g + damping) * bandState) - lowState) / (1.0 + (g * (g + damping)));
            band = (g * high) + bandState;
            double low = (g * band) + lowState;
            bandState = (g * high) + band;
            lowState = (g * band) + low;
            return low;
        }

        // Weiche Sättigung (rationale Näherung von tanh), begrenzt auf ±1.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double SoftClip(double value)
        {
            double clamped = Math.Clamp(value, -3.0, 3.0);
            double square = clamped * clamped;
            return clamped * (27.0 + square) / (27.0 + (9.0 * square));
        }
    }
}
