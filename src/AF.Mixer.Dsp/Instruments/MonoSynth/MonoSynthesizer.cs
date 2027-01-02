using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// AF Mono – analog modellierter monofoner Synthesizer. Drei Oszillatoren mit stufenloser Wellenform, Sync und
/// linearer FM, Sub-Oszillator, farbiges Rauschen, Ringmodulator und Rückkopplung laufen in einen Mixer mit
/// Sättigung, dann in eines von vier Filtern (Ladder auch dual) und den Verstärker. Dieser Klangkern rechnet mit
/// vierfacher Abtastrate (Sparmodus: zweifach). Dazu zwei DAHDSR-Hüllkurven mit Loop, zwei LFOs, der Mod-Mix des
/// Model D, zehn Modulationsplätze, das X/Y-Pad, Notenpriorität, drei Glide-Arten, Duo-Modus, Stereobreite und eine
/// färbende Ausgangsstufe. Alle Zufallsquellen haben feste Startwerte: Zweimal rendern ergibt dasselbe.
/// </summary>
public sealed partial class MonoSynthesizer : IInstrument, ITempoAwareInstrument
{
    private const int OscillatorCount = 3;
    private const int DestinationCount = (int)MonoModulationDestination.VocoderOriginal + 1;
    private const int SourceCount = (int)MonoModulationSource.VoicePitch + 1;
    private const double MaximumDriftCents = 6.0;
    private const double MaximumNoteVarianceCents = 2.5;
    private const double OscillatorMixHeadroom = 0.55;
    private const double MixerKnee = 0.6;
    private const double MixerCeiling = 1.0;
    private const double OutputKnee = 0.6;
    private static readonly double[] StartPhases = [0.0, 0.06, 0.12];
    private const double MaximumFmDepth = 3.0;
    private const double FeedbackGain = 1.6;
    private const double HighRateThreshold = 80_000.0;
    private const double MixerBandwidthHz = 30_000.0;
    private const double FadedOutLevel = 0.03;
    private const double LowRangeSemitones = -84.0;
    private const double MonoBassHz = 150.0;

    private readonly AnalogOscillator[] _oscillators = [new(), new(), new()];
    private readonly AnalogOscillator _subOscillator = new();
    private readonly AnalogDrift[] _oscillatorDrifts = [new(0x1234_5678u), new(0x8765_4321u), new(0x0BAD_F00Du)];
    private readonly AnalogDrift _noteVariance = new(0x7A11_0C8Au);
    private readonly ColoredNoise _noise = new(0xC0FF_EE11u);
    private readonly ColoredNoise _modulationNoise = new(0x51DE_C0DEu) { Color = NoiseColor.Red };
    private readonly ColoredNoise _floorNoise = new(0xF100_12A5u);
    private readonly AnalogDrift _filterDrift = new(0x5EED_1234u);
    private readonly MonoEnvelope _filterEnvelope = new();
    private readonly MonoEnvelope _amplitudeEnvelope = new();
    private readonly MonoLfo _lfo1 = new(0x0001_F001u);
    private readonly MonoLfo _lfo2 = new(0x0002_F002u);
    private readonly HeldNoteList _heldNotes = new();
    private readonly ParameterSmoother _outputGain = new(0.0);
    private readonly Channel _left = new();
    private readonly Channel _right = new();
    private readonly double[] _noteOffsetsCents = new double[OscillatorCount];
    private readonly double[] _pitch = new double[OscillatorCount];
    private readonly double[] _targetPitch = new double[OscillatorCount];
    private readonly double[] _glideStep = new double[OscillatorCount];
    private readonly double[] _sources = new double[SourceCount];
    private readonly double[] _destinations = new double[DestinationCount];
    private readonly double[] _increments = new double[OscillatorCount];
    private readonly double[] _levels = new double[OscillatorCount];

    private double _sampleRate = 48_000.0;
    private int _oversamplingFactor = 4;
    private double _tempo = 120.0;
    private double _glideCoefficient = 1.0;
    private double _glideSamples = 1.0;
    private double _velocity = 0.8;
    private double _aftertouch;
    private double _modWheel;
    private double _pitchBend;
    private readonly double[] _notePitches = new double[128];
    private int _expressionNote;
    private double _breath;
    private double _randomPerNote;
    private double _keyNote = 60.0;
    private double _previousAmplitude;
    private double _feedbackSample;
    private double _oscillator3Value;
    private double _modulationNoiseValue;
    private double _sideLowPassState;
    private double _sideLowPassCoefficient;
    private double _sideSecondLowPassState;
    private MonoSynthParameters _parameters;

    /// <summary>Erzeugt den Synthesizer mit den übergebenen (oder Standard-)Parametern.</summary>
    public MonoSynthesizer(MonoSynthParameters? parameters = null)
    {
        // Puls gleichphasig zum Sägezahn: Sägezahn und Rechteck verstärken sich statt sich auszulöschen.
        foreach (AnalogOscillator oscillator in _oscillators)
        {
            oscillator.IsPulseAlignedWithSaw = true;
        }

        _subOscillator.IsPulseAlignedWithSaw = true;
        _parameters = MonoSynthMorph.Resolve(parameters ?? new MonoSynthParameters());
    }

    /// <summary>
    /// Aktuelle Klangparameter. Änderungen an einzelnen Werten wirken ab dem nächsten Block;
    /// Überabtastung und Gleitzeit werden mit <see cref="ApplyParameters"/> übernommen.
    /// </summary>
    public MonoSynthParameters Parameters => _parameters;

    /// <summary>True, solange der Synthesizer hörbaren Klang erzeugt.</summary>
    public bool IsSounding => _amplitudeEnvelope.IsActive;

    /// <summary>
    /// Summe der Modulation auf ein Ziel im letzten Block (−1 … +1 je Platz, Anteil des Reglerwegs; Plätze und Pad-Ziele),
    /// NaN, solange keine Note klingt oder das Ziel unbekannt ist. Für die Anzeige im Editor (Punkt auf dem Ring).
    /// </summary>
    public double LiveModulation(MonoModulationDestination destination)
        => IsSounding && destination > MonoModulationDestination.None && (int)destination < _destinations.Length ? _destinations[(int)destination] : double.NaN;

    /// <summary>Aktueller Überabtastungsfaktor des Klangkerns (1, 2 oder 4).</summary>
    public int OversamplingFactor => _oversamplingFactor;

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute)
    {
        _tempo = Math.Clamp(beatsPerMinute, 20.0, 400.0);
        _vocoder.SetTempo(_tempo);
    }

    /// <inheritdoc />
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate;
        _filterEnvelope.Prepare(sampleRate);
        _amplitudeEnvelope.Prepare(sampleRate);
        _lfo1.Prepare(sampleRate);
        _lfo2.Prepare(sampleRate);
        _outputGain.Prepare(sampleRate, 30.0);
        _left.PrepareOutput(sampleRate);
        _right.PrepareOutput(sampleRate);
        foreach (AnalogDrift oscillatorDrift in _oscillatorDrifts)
        {
            oscillatorDrift.Prepare(sampleRate, 0.6);
        }

        _filterDrift.Prepare(sampleRate, 0.3);
        _sideLowPassCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * MonoBassHz / sampleRate);
        _oversamplingFactor = 0;
        ApplyParameters();
        _outputGain.SnapToTarget();
        _vocoder.Prepare(sampleRate, maximumBlockSize);
        _vocoder.SetTempo(_tempo);
        Reset();
    }

    /// <summary>Lädt neue Parameter (z. B. ein Preset).</summary>
    public void LoadParameters(MonoSynthParameters parameters)
    {
        _parameters = parameters.PadMode == PadMode.Morph ? MonoSynthMorph.Resolve(parameters) : parameters;
        ApplyParameters();
    }

    /// <summary>Übernimmt abgeleitete Werte (Hüllkurven, Gleitzeit, Ausgangspegel, Überabtastung).</summary>
    public void ApplyParameters()
    {
        loadVocoder();
        ConfigureEnvelopes();
        _glideCoefficient = AudioMath.OnePoleCoefficient(_parameters.GlideMilliseconds / 3.0, _sampleRate);
        _glideSamples = Math.Max(1.0, _parameters.GlideMilliseconds * 0.001 * _sampleRate);
        _outputGain.TargetValue = AudioMath.DecibelsToGain(_parameters.OutputGainDecibels);
        _left.Ladder.Slope = _parameters.FilterSlope;
        _right.Ladder.Slope = _parameters.FilterSlope;

        int factor = _parameters.Oversampling == OversamplingMode.Eco ? 2 : 4;
        if (_sampleRate >= HighRateThreshold)
        {
            factor /= 2;
        }

        if (factor != _oversamplingFactor)
        {
            _oversamplingFactor = factor;
            _left.PrepareCore(_sampleRate * factor, factor);
            _right.PrepareCore(_sampleRate * factor, factor);
        }
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
        _vocoder.HandleEvent(in midiEvent);
        switch (midiEvent.EventType)
        {
            case MidiEventType.NoteOn when midiEvent.Velocity > 0f:
                StartNote(midiEvent.NoteNumber, midiEvent.Velocity);
                break;
            case MidiEventType.NoteOn:
            case MidiEventType.NoteOff:
                StopNote(midiEvent.NoteNumber);
                break;
            case MidiEventType.AllNotesOff:
                _heldNotes.Clear();
                Array.Clear(_notePitches);
                _isVoiceKeyDown = false;
                _filterEnvelope.ReleaseNote();
                _amplitudeEnvelope.ReleaseNote();
                break;
            case MidiEventType.ModulationWheel:
                _modWheel = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.PitchBend:
                _pitchBend = Math.Clamp(midiEvent.Velocity, -1f, 1f);
                break;
            case MidiEventType.NotePitch:
                _notePitches[midiEvent.NoteNumber & 127] = midiEvent.Velocity;
                break;
            case MidiEventType.ChannelPressure:
            case MidiEventType.PolyPressure:
                _aftertouch = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.Breath:
                _breath = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            default:
                break;
        }
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        if (!_usesVoice)
        {
            renderSynth(leftChannel, rightChannel);
            return;
        }

        renderWithVoice(leftChannel[..frameCount], rightChannel[..frameCount]);
    }

    private void renderSynth(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        if (!_amplitudeEnvelope.IsActive)
        {
            leftChannel[..frameCount].Clear();
            rightChannel[..frameCount].Clear();
            _previousAmplitude = 0.0;
            _feedbackSample = 0.0;
            return;
        }

        MonoSynthParameters parameters = _parameters;
        OscillatorSettings[] oscillatorSettings = parameters.Oscillators;
        int factor = _oversamplingFactor;
        double oversampledRate = _sampleRate * factor;
        double inverseFactor = 1.0 / factor;
        double driftCents = parameters.AnalogDriftAmount * MaximumDriftCents;
        double velocityFilterOctaves = parameters.VelocityToFilterOctaves * (_velocity - 0.5);
        double velocityAmplitude = 1.0 - parameters.VelocityToAmplitude + (parameters.VelocityToAmplitude * _velocity);

        FilterCharacter character = parameters.FilterCharacter;
        DualFilterMode dualMode = character == FilterCharacter.Ladder ? parameters.DualFilterMode : DualFilterMode.Off;
        bool isDualStereo = dualMode == DualFilterMode.ParallelStereo;
        bool isSerial = dualMode == DualFilterMode.SerialHighLowPass;
        double width = isDualStereo ? 0.0 : Math.Clamp(parameters.StereoWidth, 0.0, 1.0);
        bool isWide = width > 0.0;
        bool isStereo = isDualStereo || isWide;
        IMonoFilterCore leftFilter = _left.Select(character);
        IMonoFilterCore rightFilter = isDualStereo ? _right.Ladder : _right.Select(character);
        double serialResonance = parameters.FilterResonance * 0.5;
        double bleed = parameters.AnalogBleed * 0.01;
        double noiseFloor = parameters.AnalogNoiseFloor * 3e-4;
        OutputColor color = parameters.OutputColor;
        bool isSynced = parameters.Oscillator2Sync;
        double subDivider = parameters.SubOscillatorMode == SubOscillatorMode.SquareOneOctaveDown ? 0.5 : 0.25;
        _noise.Color = parameters.NoiseColor;
        MonoModulationSlot[] slots = parameters.ModulationSlots;
        PadAssignment[] padAssignments = parameters.PadAssignments;
        double lfo1Base = parameters.Lfo1.EffectiveRateHz(_tempo);
        double lfo2Base = parameters.Lfo2.EffectiveRateHz(_tempo);

        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            // ---- Quellen ----
            double lfo1 = _lfo1.Next(parameters.Lfo1.Waveform, lfo1Base * AudioMath.FastExp2(_destinations[(int)MonoModulationDestination.Lfo1Rate] * 4.0));
            double lfo2 = _lfo2.Next(parameters.Lfo2.Waveform, lfo2Base * AudioMath.FastExp2(_destinations[(int)MonoModulationDestination.Lfo2Rate] * 4.0));
            double filterEnvelopeLevel = _filterEnvelope.NextSample();
            double amplitudeEnvelopeLevel = _amplitudeEnvelope.NextSample();
            _modulationNoiseValue += (_modulationNoise.Next() - _modulationNoiseValue) * 0.02;
            double modMix = (_oscillator3Value * (1.0 - parameters.ModMixNoise)) + (_modulationNoiseValue * 3.0 * parameters.ModMixNoise);
            FillSources(lfo1, lfo2, filterEnvelopeLevel, amplitudeEnvelopeLevel, modMix, parameters);
            _sources[(int)MonoModulationSource.VoiceLevel] = _usesVoice ? _vocoder.LevelAt(frameIndex / VocoderUnit.ModulationChunk) : 0.0;

            // ---- Ziele ----
            Array.Clear(_destinations);
            for (int slotIndex = 0; slotIndex < slots.Length; slotIndex++)
            {
                MonoModulationSlot slot = slots[slotIndex];
                if (slot.IsActive)
                {
                    double via = slot.Via == MonoModulationSource.None ? 1.0 : _sources[(int)slot.Via];
                    _destinations[(int)slot.Destination] += _sources[(int)slot.Source] * via * slot.Amount;
                }
            }

            for (int assignmentIndex = 0; assignmentIndex < padAssignments.Length; assignmentIndex++)
            {
                PadAssignment assignment = padAssignments[assignmentIndex];
                if (assignment.Destination != MonoModulationDestination.None && assignment.Amount != 0.0)
                {
                    double axis = assignment.Axis switch
                    {
                        PadAxis.X => parameters.PadX,
                        PadAxis.Y => parameters.PadY,
                        _ => parameters.PadZ,
                    };
                    _destinations[(int)assignment.Destination] += axis * assignment.Amount;
                }
            }

            // ---- Tonhöhen ----
            AdvanceGlide(parameters.GlideCurve);
            double commonPitch = (_pitchBend * parameters.PitchBendRangeSemitones)
                + _notePitches[_expressionNote]
                + (_modWheel * modMix * parameters.ModWheelPitchSemitones)
                + (Destination(MonoModulationDestination.Pitch) * 24.0)
                + nextVoicePitch();
            for (int oscillatorIndex = 0; oscillatorIndex < OscillatorCount; oscillatorIndex++)
            {
                OscillatorSettings settings = oscillatorSettings[oscillatorIndex];
                double driftOffsetCents = _oscillatorDrifts[oscillatorIndex].NextValue() * driftCents;
                double baseNote = settings.KeyboardTracking ? _pitch[oscillatorIndex] : 60.0;
                double note = baseNote
                    + (settings.OctaveOffset * 12.0)
                    + settings.SemitoneOffset
                    + (settings.IsLowRange ? LowRangeSemitones : 0.0)
                    + ((settings.FineTuneCents + driftOffsetCents + _noteOffsetsCents[oscillatorIndex]) / 100.0)
                    + commonPitch
                    + (Destination(MonoModulationDestination.Oscillator1Pitch + oscillatorIndex) * 24.0);
                _increments[oscillatorIndex] = 440.0 * AudioMath.FastExp2((note - 69.0) / 12.0) / oversampledRate;

                double shapeOffset = Destination(MonoModulationDestination.Shape) * 2.0;
                if (oscillatorIndex < 2)
                {
                    shapeOffset += Destination(MonoModulationDestination.Oscillator1Shape + oscillatorIndex) * 2.0;
                }

                ConfigureOscillator(_oscillators[oscillatorIndex], settings, shapeOffset, Destination(MonoModulationDestination.PulseWidth) * 0.45);
                _levels[oscillatorIndex] = Math.Clamp(settings.Level + Destination(MonoModulationDestination.Oscillator1Level + oscillatorIndex), 0.0, 1.0);
            }

            double subLevel = Math.Clamp(parameters.SubOscillatorLevel + Destination(MonoModulationDestination.SubLevel), 0.0, 1.0);
            double noiseLevel = Math.Clamp(parameters.NoiseLevel + Destination(MonoModulationDestination.NoiseLevel), 0.0, 1.0);
            double ringLevel = Math.Clamp(parameters.RingModulatorLevel, 0.0, 1.0);
            double feedbackLevel = Math.Clamp(parameters.FeedbackLevel + Destination(MonoModulationDestination.Feedback), 0.0, 1.0);
            double fmDepth = Math.Clamp(parameters.Oscillator2FmAmount + Destination(MonoModulationDestination.Oscillator2Fm), 0.0, 1.0) * MaximumFmDepth;
            MixerStage mixer = MixerStage.Create(parameters.MixerDrive + Destination(MonoModulationDestination.MixerDrive));

            // ---- Filter ----
            double keyTrackingOctaves = parameters.FilterKeyTracking * (_keyNote + _voicePitchOffset - 60.0) / 12.0;
            double cutoffOctaveOffset = (parameters.FilterEnvelopeAmountOctaves * filterEnvelopeLevel)
                + keyTrackingOctaves
                + velocityFilterOctaves
                + (_modWheel * modMix * parameters.ModWheelFilterOctaves)
                + (Destination(MonoModulationDestination.Cutoff) * 5.0)
                + (_filterDrift.NextValue() * parameters.AnalogDriftAmount * 0.05);
            double cutoffHz = parameters.FilterCutoffHz * AudioMath.FastExp2(cutoffOctaveOffset);
            double resonance = Math.Clamp(parameters.FilterResonance + Destination(MonoModulationDestination.Resonance), 0.0, 1.05);
            double drive = Math.Clamp(parameters.FilterDrive + (Destination(MonoModulationDestination.FilterDrive) * 6.0), 0.5, 8.0);
            double highPassHz = parameters.HighPassCutoffHz * AudioMath.FastExp2(Destination(MonoModulationDestination.HighPassCutoff) * 5.0);
            double morph = Math.Clamp(parameters.MultimodeMorph + (Destination(MonoModulationDestination.MultimodeMorph) * 3.0), 0.0, 3.0);
            double spacing = Math.Clamp(parameters.FilterSpacingOctaves + (Destination(MonoModulationDestination.Spacing) * 3.0), -3.0, 3.0);
            _left.ConfigureFilters(parameters, highPassHz, morph);
            _right.ConfigureFilters(parameters, highPassHz, morph);
            if (isDualStereo)
            {
                leftFilter.SetCutoff(cutoffHz * AudioMath.FastExp2(-spacing / 2.0));
                rightFilter.SetCutoff(cutoffHz * AudioMath.FastExp2(spacing / 2.0));
            }
            else
            {
                leftFilter.SetCutoff(cutoffHz);
                if (isWide)
                {
                    rightFilter.SetCutoff(cutoffHz);
                }

                if (isSerial)
                {
                    _left.SerialHighPass.SetCutoff(cutoffHz * AudioMath.FastExp2(spacing));
                    _right.SerialHighPass.SetCutoff(cutoffHz * AudioMath.FastExp2(spacing));
                }
            }

            // ---- Verstärker ----
            double amplitude = amplitudeEnvelopeLevel * velocityAmplitude
                * Math.Clamp(1.0 + Destination(MonoModulationDestination.Amplitude), 0.0, 2.0);
            double amplitudeStep = (amplitude - _previousAmplitude) * inverseFactor;
            double noiseSample = noiseLevel > 0.0 ? _noise.Next() * noiseLevel : 0.0;

            for (int subIndex = 0; subIndex < factor; subIndex++)
            {
                double first = _oscillators[0].Next(_increments[0]);
                double second = _oscillators[1].Next(_increments[1] * (1.0 + (fmDepth * first)), isSynced ? _oscillators[0].LastWrapTime : -1.0);
                double third = _oscillators[2].Next(_increments[2]);
                _oscillator3Value = third;
                first += second * bleed;

                double sub = subLevel > 0.0 ? _subOscillator.Next(_increments[0] * subDivider) * subLevel : 0.0;
                double common = sub + noiseSample + (ringLevel > 0.0 ? first * second * ringLevel : 0.0)
                    + (feedbackLevel > 0.0 ? AudioMath.FastTanh(_feedbackSample * FeedbackGain) * feedbackLevel : 0.0);
                double gain = _previousAmplitude + (amplitudeStep * (subIndex + 1));

                double leftSum;
                double rightSum;
                if (isWide)
                {
                    double spread = width * 0.6;
                    leftSum = common + (first * _levels[0]) + (second * _levels[1] * (1.0 + spread)) + (third * _levels[2] * (1.0 - spread));
                    rightSum = common + (first * _levels[0]) + (second * _levels[1] * (1.0 - spread)) + (third * _levels[2] * (1.0 + spread));
                }
                else
                {
                    leftSum = common + (first * _levels[0]) + (second * _levels[1]) + (third * _levels[2]);
                    rightSum = leftSum;
                }

                double leftSample = _left.ProcessCore(leftFilter, mixer.Process(leftSum), resonance, drive, isSerial, serialResonance, gain, color);
                if (isStereo)
                {
                    double rightSample = _right.ProcessCore(rightFilter, mixer.Process(rightSum), resonance, drive, isSerial, serialResonance, gain, color);
                    _feedbackSample = 0.5 * (leftSample + rightSample);
                }
                else
                {
                    _feedbackSample = leftSample;
                }
            }

            _previousAmplitude = amplitude;
            double outputGain = _outputGain.NextValue();
            double floor = noiseFloor > 0.0 ? _floorNoise.Next() * noiseFloor : 0.0;
            double leftOut = _left.Decimate(factor);
            if (isStereo)
            {
                double rightOut = _right.Decimate(factor);

                // Bass bleibt mittig: nur der Seitenanteil oberhalb von etwa 150 Hz (12 dB/Oktave) bleibt stereo.
                double middle = 0.5 * (leftOut + rightOut);
                double side = 0.5 * (leftOut - rightOut);
                _sideLowPassState += (side - _sideLowPassState) * _sideLowPassCoefficient;
                double firstHighSide = side - _sideLowPassState;
                _sideSecondLowPassState += (firstHighSide - _sideSecondLowPassState) * _sideLowPassCoefficient;
                double highSide = firstHighSide - _sideSecondLowPassState;
                leftChannel[frameIndex] = (float)_left.FinishOutput(((middle + highSide) * outputGain) + floor);
                rightChannel[frameIndex] = (float)_right.FinishOutput(((middle - highSide) * outputGain) + floor);
            }
            else
            {
                float sample = (float)_left.FinishOutput((leftOut * outputGain) + floor);
                leftChannel[frameIndex] = sample;
                rightChannel[frameIndex] = sample;
            }
        }
    }

    /// <inheritdoc />
    public void Reset()
    {
        _heldNotes.Clear();
        _filterEnvelope.Reset();
        _amplitudeEnvelope.Reset();
        _left.Reset();
        _right.Reset();
        _previousAmplitude = 0.0;
        _feedbackSample = 0.0;
        _sideLowPassState = 0.0;
        _sideSecondLowPassState = 0.0;
        _oscillator3Value = 0.0;
        Array.Clear(_destinations);
        resetVoice();
        // Frei laufende Oszillatoren starten wie bei echter Hardware nicht exakt gleichphasig, aber nah beieinander:
        // Gleich gestimmte Oszillatoren verstärken sich zu Beginn, statt starr wie einer zu klingen.
        for (int oscillatorIndex = 0; oscillatorIndex < _oscillators.Length; oscillatorIndex++)
        {
            _oscillators[oscillatorIndex].Reset(StartPhases[oscillatorIndex]);
        }

        _subOscillator.Reset();
    }

    private double Destination(MonoModulationDestination destination) => _destinations[(int)destination];

    private void FillSources(double lfo1, double lfo2, double filterEnvelope, double amplitudeEnvelope, double modMix, MonoSynthParameters parameters)
    {
        _sources[(int)MonoModulationSource.Lfo1] = lfo1;
        _sources[(int)MonoModulationSource.Lfo2] = lfo2;
        _sources[(int)MonoModulationSource.FilterEnvelope] = filterEnvelope;
        _sources[(int)MonoModulationSource.AmplitudeEnvelope] = amplitudeEnvelope;
        _sources[(int)MonoModulationSource.Oscillator3] = _oscillator3Value;
        _sources[(int)MonoModulationSource.Noise] = Math.Clamp(_modulationNoiseValue * 3.0, -1.0, 1.0);
        _sources[(int)MonoModulationSource.ModMix] = modMix;
        _sources[(int)MonoModulationSource.Velocity] = _velocity;
        _sources[(int)MonoModulationSource.Aftertouch] = _aftertouch;
        _sources[(int)MonoModulationSource.ModWheel] = _modWheel;
        _sources[(int)MonoModulationSource.PitchBend] = _pitchBend;
        _sources[(int)MonoModulationSource.KeyTrack] = Math.Clamp((_keyNote - 60.0) / 24.0, -1.0, 1.0);
        _sources[(int)MonoModulationSource.PadX] = parameters.PadX;
        _sources[(int)MonoModulationSource.PadY] = parameters.PadY;
        _sources[(int)MonoModulationSource.PadZ] = parameters.PadZ;
        _sources[(int)MonoModulationSource.RandomPerNote] = _randomPerNote;
        _sources[(int)MonoModulationSource.Breath] = _breath;
        _sources[(int)MonoModulationSource.VoiceUnvoiced] = _usesVoice ? _vocoder.Unvoiced : 0.0;
        _sources[(int)MonoModulationSource.VoicePitch] = _voicePitchSource;
    }

    private static void ConfigureOscillator(AnalogOscillator oscillator, OscillatorSettings settings, double shapeOffset, double pulseWidthOffset)
    {
        oscillator.IsSine = settings.Shape is null && settings.Waveform == Waveform.Sine;
        double baseShape = MonoSynthMorph.ShapeOf(settings);
        oscillator.Shape = baseShape + shapeOffset;
        bool usesPulseWidth = settings.Shape is not null || settings.Waveform == Waveform.Pulse;
        double basePulseWidth = usesPulseWidth ? Math.Clamp(settings.PulseWidth, 0.05, 0.95) - 0.5 : 0.0;
        oscillator.PulseWidthOffset = basePulseWidth + pulseWidthOffset;
    }

    private void ConfigureEnvelopes()
    {
        MonoSynthParameters parameters = _parameters;
        double filterScale = AudioMath.FastExp2(-parameters.FilterEnvelope.KeyTimeScaling * (_keyNote - 60.0) / 12.0);
        double amplitudeScale = AudioMath.FastExp2(-parameters.AmplitudeEnvelope.KeyTimeScaling * (_keyNote - 60.0) / 12.0);
        _filterEnvelope.Configure(parameters.FilterEnvelope, filterScale, parameters.ReleaseFollowsDecay);
        _amplitudeEnvelope.Configure(parameters.AmplitudeEnvelope, amplitudeScale, parameters.ReleaseFollowsDecay);
        _subOscillator.Shape = 3.0;
        _subOscillator.PulseWidthOffset = parameters.SubOscillatorMode == SubOscillatorMode.PulseTwoOctavesDown ? -0.25 : 0.0;
    }

    private void AdvanceGlide(GlideCurve curve)
    {
        for (int oscillatorIndex = 0; oscillatorIndex < OscillatorCount; oscillatorIndex++)
        {
            double difference = _targetPitch[oscillatorIndex] - _pitch[oscillatorIndex];
            if (difference == 0.0)
            {
                continue;
            }

            if (curve == GlideCurve.Exponential)
            {
                _pitch[oscillatorIndex] += difference * _glideCoefficient;
                if (Math.Abs(difference) < 1e-6)
                {
                    _pitch[oscillatorIndex] = _targetPitch[oscillatorIndex];
                }

                continue;
            }

            double step = _glideStep[oscillatorIndex];
            _pitch[oscillatorIndex] = Math.Abs(step) >= Math.Abs(difference) ? _targetPitch[oscillatorIndex] : _pitch[oscillatorIndex] + step;
        }

        _keyNote = _parameters.IsDuoMode ? _pitch[1] : _pitch[0];
    }

    // Neue Zielnoten je Oszillator (Duo: Osc 1 tiefste, Osc 2/3 höchste Taste) – mit oder ohne Gleiten.
    private void SetTargets(int primaryNote, bool shouldGlide)
    {
        _expressionNote = primaryNote & 127;
        MonoSynthParameters parameters = _parameters;
        int lowest = parameters.IsDuoMode ? _heldNotes.LowestNoteNumber : primaryNote;
        int highest = parameters.IsDuoMode ? _heldNotes.HighestNoteNumber : primaryNote;
        for (int oscillatorIndex = 0; oscillatorIndex < OscillatorCount; oscillatorIndex++)
        {
            int note = oscillatorIndex == 0 ? (lowest < 0 ? primaryNote : lowest) : (highest < 0 ? primaryNote : highest);
            _targetPitch[oscillatorIndex] = note;
            bool glides = shouldGlide && parameters.Oscillators[oscillatorIndex].Glides;
            if (!glides)
            {
                _pitch[oscillatorIndex] = note;
                _glideStep[oscillatorIndex] = 0.0;
                continue;
            }

            double difference = note - _pitch[oscillatorIndex];
            _glideStep[oscillatorIndex] = parameters.GlideCurve == GlideCurve.LinearRate
                ? Math.Sign(difference) * 12.0 / _glideSamples
                : difference / _glideSamples;
        }

        _keyNote = parameters.IsDuoMode ? _pitch[1] : _pitch[0];
    }

    private int PriorityNote() => _parameters.NotePriority switch
    {
        NotePriority.Lowest => _heldNotes.LowestNoteNumber,
        NotePriority.Highest => _heldNotes.HighestNoteNumber,
        _ => _heldNotes.TopNoteNumber,
    };

    private void StartNote(int noteNumber, float velocity)
    {
        bool isLegato = _heldNotes.Count > 0;
        int previousNote = isLegato ? PriorityNote() : -1;
        _heldNotes.Push(noteNumber);
        int playingNote = PriorityNote();
        if (isLegato && playingNote == previousNote && !_parameters.IsDuoMode)
        {
            // Die gespielte Note bleibt (z. B. tiefste Taste hat Vorrang): nichts ändert sich.
            return;
        }

        bool shouldGlide = _parameters.GlideMilliseconds > 0.0
            && _amplitudeEnvelope.IsActive
            && (_parameters.GlideMode == GlideMode.Always || (_parameters.GlideMode == GlideMode.LegatoOnly && isLegato));
        SetTargets(playingNote, shouldGlide);

        // Gebundenes Spiel startet die Hüllkurven nicht neu – außer der Ton ist schon (fast) verklungen, etwa bei
        // gezupften Klängen ohne Sustain: dann wäre die neue Taste sonst stumm.
        bool hasFadedOut = _amplitudeEnvelope.CurrentLevel < FadedOutLevel;
        if (!isLegato || _parameters.LegatoRetriggersEnvelopes || hasFadedOut)
        {
            _velocity = velocity;
            ConfigureEnvelopes();
            _filterEnvelope.Trigger();
            _amplitudeEnvelope.Trigger();
            if (_parameters.Lfo1.IsKeyReset)
            {
                _lfo1.Restart();
            }

            if (_parameters.Lfo2.IsKeyReset)
            {
                _lfo2.Restart();
            }

            _lfo1.StartFade(_parameters.Lfo1.FadeInMilliseconds);
            _lfo2.StartFade(_parameters.Lfo2.FadeInMilliseconds);

            // Jeder neue Anschlag trifft die Oszillatoren minimal anders gestimmt – wie bei einem echten Gerät.
            double varianceCents = _parameters.AnalogDriftAmount * MaximumNoteVarianceCents;
            for (int oscillatorIndex = 0; oscillatorIndex < OscillatorCount; oscillatorIndex++)
            {
                _noteOffsetsCents[oscillatorIndex] = _noteVariance.NextRandomBipolar() * varianceCents;
            }

            _randomPerNote = _noteVariance.NextRandomBipolar();
        }
    }

    private void StopNote(int noteNumber)
    {
        _heldNotes.Remove(noteNumber);
        if (_heldNotes.Count == 0)
        {
            _filterEnvelope.ReleaseNote();
            _amplitudeEnvelope.ReleaseNote();
            return;
        }

        // Zurück zur nach Priorität spielenden, noch gehaltenen Taste – gebunden wie bei klassischen Monosynths.
        bool shouldGlide = _parameters.GlideMilliseconds > 0.0 && _parameters.GlideMode != GlideMode.Off;
        SetTargets(PriorityNote(), shouldGlide);
    }

    /// <summary>
    /// Analoger Mixer wie bei Grandmother und Model D: Die Pegel addieren sich (ein zweiter Oszillator macht lauter und
    /// dichter, statt die anderen leiser zu rechnen). Ein einzelner voller Oszillator bleibt sauber; darüber biegt eine
    /// weiche Kennlinie die Spitzen gegen die Obergrenze – der Filtereingang wird angefahren. „Mixer-Drive“ hebt den
    /// Pegel in diese Stufe weiter an (bis vierfach) und gleicht den Ausgang dabei nur teilweise aus.
    /// </summary>
    private readonly struct MixerStage
    {
        private readonly double _preGain;
        private readonly double _postGain;

        private MixerStage(double preGain, double postGain)
        {
            _preGain = preGain;
            _postGain = postGain;
        }

        public static MixerStage Create(double mixerDrive)
        {
            double drive = Math.Clamp(mixerDrive, 0.0, 1.0);
            double preGain = OscillatorMixHeadroom * (1.0 + (3.0 * drive));
            return new MixerStage(preGain / MixerCeiling, MixerCeiling / Math.Sqrt(1.0 + drive));
        }

        public double Process(double sum) => AudioMath.SoftKnee(sum * _preGain, MixerKnee, MixerCeiling) * _postGain;
    }

    /// <summary>Ein Kanal des Klangkerns: Mixer-Bandbreite, Filter, Verstärker, Färbung, Dezimierung.</summary>
    private sealed class Channel
    {
        private readonly HalfBandDecimator _firstDecimator = new(31, 8.0);
        private readonly HalfBandDecimator _secondDecimator = new(95, 9.0);
        private readonly BiquadFilter _mixerBandwidth = new();
        private readonly DcBlocker _dcBlocker = new();
        private readonly double[] _block = new double[4];
        private int _writeIndex;
        private double _colorState;
        private double _warmCoefficient;
        private double _tapeCoefficient;
        private bool _hasBandwidth;

        public NonlinearLadderFilter Ladder { get; } = new() { IsWarmDrive = true };

        public MultimodeFilter SerialHighPass { get; } = new() { Morph = 2.0 };

        private MsFilter Ms { get; } = new();

        private CurtisFilter Curtis { get; } = new();

        private MultimodeFilter Multimode { get; } = new();

        public IMonoFilterCore Select(FilterCharacter character) => character switch
        {
            FilterCharacter.Ms => Ms,
            FilterCharacter.Curtis => Curtis,
            FilterCharacter.Multimode => Multimode,
            _ => Ladder,
        };

        public void PrepareOutput(double sampleRate) => _dcBlocker.Prepare(sampleRate);

        public void PrepareCore(double oversampledRate, int factor)
        {
            Ladder.Prepare(oversampledRate);
            SerialHighPass.Prepare(oversampledRate);
            Ms.Prepare(oversampledRate);
            Curtis.Prepare(oversampledRate);
            Multimode.Prepare(oversampledRate);
            _hasBandwidth = factor > 1;
            if (_hasBandwidth)
            {
                _mixerBandwidth.Configure(BiquadFilterType.LowPass, Math.Min(MixerBandwidthHz, oversampledRate * 0.3), 0.7071, oversampledRate);
            }

            _warmCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * 12_000.0 / oversampledRate);
            _tapeCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * 8_500.0 / oversampledRate);
            Reset();
        }

        public void ConfigureFilters(MonoSynthParameters parameters, double highPassHz, double morph)
        {
            Ms.HighPassCutoffHz = highPassHz;
            Ms.HighPassResonance = parameters.HighPassResonance;
            Multimode.Morph = morph;
        }

        public double ProcessCore(IMonoFilterCore filter, double mixed, double resonance, double drive, bool isSerial, double serialResonance, double gain, OutputColor color)
        {
            double input = _hasBandwidth ? _mixerBandwidth.Process(mixed) : mixed;
            if (isSerial)
            {
                input = SerialHighPass.Process(input, serialResonance, 1.0);
            }

            double sample = filter.Process(input, resonance, drive) * gain;
            double colored = color switch
            {
                OutputColor.Warm => Damp(AudioMath.FastTanh(sample * 1.5) / 1.5, _warmCoefficient),
                OutputColor.Tape => Damp(TapeSaturate(sample), _tapeCoefficient),
                _ => sample,
            };
            _block[_writeIndex++] = colored;
            return sample;
        }

        public double Decimate(int factor)
        {
            _writeIndex = 0;
            return factor switch
            {
                4 => _secondDecimator.Process(_firstDecimator.Process(_block[0], _block[1]), _firstDecimator.Process(_block[2], _block[3])),
                2 => _secondDecimator.Process(_block[0], _block[1]),
                _ => _block[0],
            };
        }

        // Ausgangsstufe: bis 0,6 unverändert, darüber weich gegen 1 (0 dBFS) – verdichtet Spitzen wie der analoge
        // Ausgangsverstärker, statt hart zu übersteuern.
        public double FinishOutput(double sample) => AudioMath.SoftKnee(_dcBlocker.Process(sample), OutputKnee, 1.0);

        public void Reset()
        {
            Ladder.Reset();
            SerialHighPass.Reset();
            Ms.Reset();
            Curtis.Reset();
            Multimode.Reset();
            _mixerBandwidth.Reset();
            _dcBlocker.Reset();
            _firstDecimator.Reset();
            _secondDecimator.Reset();
            _colorState = 0.0;
            _writeIndex = 0;
        }

        private double Damp(double sample, double coefficient)
        {
            _colorState = AudioMath.FlushTiny(_colorState + ((sample - _colorState) * coefficient));
            return _colorState;
        }

        // Asymmetrisch wie ein Bandgerät nahe der Sättigung: positive Spitzen runder als negative.
        private static double TapeSaturate(double sample)
        {
            double driven = sample * 1.8;
            return (driven >= 0.0 ? AudioMath.FastTanh(driven) : AudioMath.FastTanh(driven * 1.2) / 1.2) / 1.6;
        }
    }
}
