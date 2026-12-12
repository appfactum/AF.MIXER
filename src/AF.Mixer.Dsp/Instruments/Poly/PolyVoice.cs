using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Eine Stimme von AF Poly: zwei Oszillatoren aus AF Mono (PolyBLEP/PolyBLAMP, Wellen mischbar, Sync), Sub, Rauschen,
/// Mixer mit Sättigung, Hochpass, Hauptfilter und Verstärker, alles mit der Überabtastung des Instruments. Tonhöhe,
/// Grenzfrequenz und Drift ändern sich je Abschnitt von 8 Samples; die Hüllkurven laufen je Sample. Jede Stimme hat
/// feste kleine Abweichungen (Vintage) aus ihrem eigenen Startwert: Gleiche Noten ergeben bitgleiche Ausgabe.
/// Die Stimme rechnet in die überabgetasteten Summen des Instruments, das einmal für alle dezimiert.
/// </summary>
public sealed partial class PolyVoice : PolyphonicVoice
{
    /// <summary>Ausgangssamples je Abschnitt (Tonhöhe und Grenzfrequenz werden je Abschnitt gesetzt).</summary>
    internal const int ChunkSize = 8;

    /// <summary>Höchste feste Verstimmung je Stimme bei Vintage 100 % in Cent.</summary>
    internal const double MaximumSpreadCents = 8.0;

    private const double MaximumSpreadOctaves = 1.0 / 6.0;
    private const double MaximumTimeSpread = 0.1;
    private const double DriftCents = 1.5;
    private const double CutoffDriftOctaves = 0.03;
    private const double DcoStability = 0.1;
    private const double StealFadeMilliseconds = 3.0;
    private const double MixerHeadroom = 0.55;
    // Knick des analogen Mixers: ein voller Oszillator (0,6) bleibt linear, zwei addieren sich hörbar und sättigen weich.
    private const double MixerKnee = 0.7;
    private const double MixerCeiling = 1.6;

    // Analoge Modelle (P-5, JP-8, OB-X): Pegel vor dem Filter (+6 dB, dahinter wieder ab), damit die Sättigung der
    // Resonanz hörbar mitspielt.
    private const double AnalogFilterLevel = 2.0;
    private const double SilentLevel = 0.001;
    private const double SelfOscillationStart = 0.25;
    private const double MinimumCutoffOctave = 3.0;
    private const double MaximumCrossModDepth = 3.0;
    private const double PolyModPitchSemitones = 48.0;
    private const double PolyModOscillatorOctaves = 3.0;
    private const double PolyModPulseWidth = 0.45;
    private const double PolyModFilterEnvelopeOctaves = 6.0;
    private const double PolyModFilterOscillatorOctaves = 4.0;

    private readonly PolySynthesizer _owner;
    private readonly AnalogOscillator _first = new();
    private readonly AnalogOscillator _second = new();
    private readonly AnalogOscillator _sub = new();
    private readonly MonoEnvelope _filterEnvelope = new();
    private readonly MonoEnvelope _amplitudeEnvelope = new();
    private readonly EnvelopeSettings _scaledFilterEnvelope = new();
    private readonly EnvelopeSettings _scaledAmplitudeEnvelope = new();
    private readonly PolyFilter _filter = new();
    private readonly AnalogDrift _firstDrift;
    private readonly AnalogDrift _secondDrift;
    private readonly AnalogDrift _cutoffDrift;
    private readonly double _firstSpread;
    private readonly double _secondSpread;
    private readonly double _cutoffSpread;
    private readonly double _timeSpread;
    private OnePoleTpt _highPass;
    private uint _noiseState;
    private double _sampleRate = 48_000.0;
    private double _note = 60.0;
    private double _currentNote = 60.0;
    private double _glideCoefficient = 1.0;
    private bool _hasPlayed;
    private int _playingNote = -1;
    private bool _isSecondLayer;
    private int _unisonIndex;
    private int _unisonCount = 1;
    private int _side;
    private double _layerGain = 1.0;
    private double _stackGain = 1.0;
    private double _velocity = 0.8;
    private double _velocityGain = 1.0;
    private double _previousGain;
    private int _configuredVersion = -1;

    // Aus den Parametern abgeleitet (je Parameterstand).
    private double _baseCutoffOctave;
    private double _highPassGain;
    private bool _hasHighPass;
    private double _mixerScale = 1.0;
    private double _mixerPreGain = 1.0;
    private double _mixerPostGain = 1.0;
    private bool _isMixerSaturating;
    private bool _isAnalogMixer;
    private double _firstLevel;
    private double _secondLevel;
    private double _subLevel;
    private double _noiseLevel;
    private double _subRatio = 0.5;
    private bool _hasNoiseFilter;
    private double _filterInputScale = 1.0;
    private double _filterOutputScale = 1.0;
    private double _noiseFilterGain = 1.0;
    private double _maximumCutoffOctave = 14.5;
    private OnePoleTpt _noiseFilter;
    private double _panLeft = 1.0;
    private double _panRight = 1.0;

    // Stimmenklau: die alte Note blendet in 3 ms aus, dann beginnt die neue.
    private int _fadeLength = 144;
    private int _fadeRemaining;
    private bool _hasPendingNote;
    private bool _isPendingReleased;
    private int _pendingNote;
    private float _pendingVelocity;

    internal PolyVoice(PolySynthesizer owner, int index)
    {
        _owner = owner;
        Index = index;
        uint seed = 0x9015_0000u + ((uint)index * 0x9E37_79B9u);
        _firstDrift = new AnalogDrift(seed ^ 0x1111_2222u);
        _secondDrift = new AnalogDrift(seed ^ 0x3333_4444u);
        _cutoffDrift = new AnalogDrift(seed ^ 0x5555_6666u);
        _noiseState = seed ^ 0x7777_8888u;
        AnalogDrift spread = new(seed ^ 0xABCD_EF01u);
        _firstSpread = spread.NextRandomBipolar();
        _secondSpread = spread.NextRandomBipolar();
        _cutoffSpread = spread.NextRandomBipolar();
        _timeSpread = spread.NextRandomBipolar();

        // Freilaufende Oszillatoren: jede Stimme beginnt bei einer anderen (festen) Phase.
        _first.Reset((spread.NextRandomBipolar() + 1.0) * 0.5);
        _second.Reset((spread.NextRandomBipolar() + 1.0) * 0.5);
        _sub.SetMix(0.0, 0.0, 1.0, 0.5);
        CreateModulation();
    }

    /// <summary>Nummer der Stimme (bestimmt ihre Vintage-Abweichungen).</summary>
    public int Index { get; }

    /// <inheritdoc />
    public override bool IsActive => _amplitudeEnvelope.IsActive || _hasPendingNote;

    /// <inheritdoc />
    public override bool IsReleasing => !_hasPendingNote && _amplitudeEnvelope.IsReleasing;

    /// <summary>Pegel der Lautstärke-Hüllkurve 0 … 1.</summary>
    public double EnvelopeLevel => _amplitudeEnvelope.CurrentLevel;

    /// <summary>Feste Verstimmung von Oszillator 1 dieser Stimme bei Vintage 100 % (−1 … +1 × 8 Cent).</summary>
    public double FirstSpread => _firstSpread;

    /// <summary>Feste Abweichung der Grenzfrequenz bei Vintage 100 % (−1 … +1 × 1/6 Oktave).</summary>
    public double CutoffSpread => _cutoffSpread;

    /// <summary>Feste Abweichung der Hüllkurvenzeiten bei Vintage 100 % (−1 … +1 × 10 %).</summary>
    public double TimeSpread => _timeSpread;

    /// <summary>Gehört zu Ebene B.</summary>
    public bool IsSecondLayer => _isSecondLayer;

    /// <summary>Aktuelle (gleitende) Tonhöhe als Notennummer.</summary>
    public double CurrentNote => _currentNote;

    /// <summary>Panorama der Stimme −1 (links) … +1 (rechts).</summary>
    public double Pan { get; private set; }

    /// <summary>Fester Platz einer Stimme im Stereobild bei voller Panorama-Streuung (−1 … +1).</summary>
    internal static double PanPattern(int index) => (((index * 11) % 32) / 15.5) - 1.0;

    /// <inheritdoc />
    public override void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _filterEnvelope.Prepare(sampleRate);
        _amplitudeEnvelope.Prepare(sampleRate);
        double chunkRate = sampleRate / ChunkSize;
        _firstDrift.Prepare(chunkRate, 0.35);
        _secondDrift.Prepare(chunkRate, 0.3);
        _cutoffDrift.Prepare(chunkRate, 0.25);
        _filter.Prepare(_owner.OversampledRate);
        _fadeLength = Math.Max(1, (int)Math.Round(StealFadeMilliseconds * 0.001 * sampleRate));
        _configuredVersion = -1;
        PrepareMore(sampleRate);
    }

    /// <inheritdoc />
    public override void Start(int noteNumber, float velocity, bool isStolen)
    {
        if (isStolen && _owner.Current.PlayMode != PolyphonicPlayMode.Poly && !_hasPendingNote && _amplitudeEnvelope.IsActive)
        {
            // Mono: neu anschlagen ab dem aktuellen Pegel, die Tonhöhe springt oder gleitet – ohne Ausblenden.
            Begin(noteNumber, velocity, resetState: false);
            return;
        }

        bool isAudible = _amplitudeEnvelope.IsActive && (_amplitudeEnvelope.CurrentLevel > SilentLevel || _previousGain > SilentLevel);
        if (isStolen && (_hasPendingNote || (isAudible && noteNumber != _playingNote)))
        {
            // Eine andere Note übernimmt die klingende Stimme: erst ausblenden, dann neu beginnen.
            if (!_hasPendingNote)
            {
                _fadeRemaining = _fadeLength;
            }

            _hasPendingNote = true;
            _isPendingReleased = false;
            _pendingNote = noteNumber;
            _pendingVelocity = velocity;
            return;
        }

        bool isRetrigger = isStolen && isAudible && noteNumber == _playingNote;
        Begin(noteNumber, velocity, resetState: !isRetrigger);
    }

    /// <inheritdoc />
    public override void ChangeNote(int noteNumber, float velocity)
    {
        // Legato: die Hüllkurven laufen weiter, die Tonhöhe gleitet (oder springt ohne Glide).
        PolyParameters layer = _owner.LayerOf(_isSecondLayer);
        _playingNote = noteNumber;
        _note = noteNumber;
        _hasPlayed = true;
        if (layer.GlideMilliseconds <= 0.0)
        {
            _currentNote = noteNumber;
        }
    }

    /// <inheritdoc />
    public override void Release()
    {
        if (_hasPendingNote)
        {
            _isPendingReleased = true;
            return;
        }

        _filterEnvelope.ReleaseNote();
        _amplitudeEnvelope.ReleaseNote();
        ReleaseMore();
    }

    /// <inheritdoc />
    public override void Silence()
    {
        _filterEnvelope.Reset();
        _amplitudeEnvelope.Reset();
        _hasPendingNote = false;
        _isPendingReleased = false;
        _fadeRemaining = 0;
        _previousGain = 0.0;
        _playingNote = -1;
        _filter.Reset();
        _highPass.Reset();
        SilenceMore();
    }

    /// <inheritdoc />
    public override void RenderAdding(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(Math.Min(leftChannel.Length, rightChannel.Length), _owner.CapacityFrames);
        int done = 0;
        while (done < frameCount && IsActive)
        {
            done += RenderChunk(done, Math.Min(ChunkSize, frameCount - done));
        }
    }

    // Rechnet bis zu count Ausgangssamples ab Position start; liefert, wie viele es waren (ein Stimmenklau endet
    // mitten im Abschnitt, damit die neue Note mit eigenen Werten beginnt).
    private int RenderChunk(int start, int count)
    {
        PolyParameters parameters = _owner.LayerOf(_isSecondLayer);
        if (_configuredVersion != _owner.ParameterVersion)
        {
            Configure(parameters);
        }

        AdvanceGlide();
        EvaluateModulation(parameters, start / ChunkSize);

        int factor = _owner.Factor;
        double oversampledRate = _owner.OversampledRate;
        double inverseFactor = 1.0 / factor;

        // ---- Tonhöhe ----
        double vintage = parameters.Vintage;
        double pitchSpread = vintage * (parameters.OscillatorModel == PolyOscillatorModel.Dco ? DcoStability : 1.0);
        double bend = _owner.PitchBendSemitones(this) + PitchModulation(parameters);
        PolyOscillatorSettings firstSettings = parameters.Oscillators[0];
        PolyOscillatorSettings secondSettings = parameters.Oscillators[1];
        double unisonCents = UnisonPosition * Math.Max(0.0, parameters.UnisonDetuneCents + (Mod(PolyModDestination.UnisonDetune) * 50.0));
        double firstCents = firstSettings.FineCents + unisonCents + (((_firstSpread * MaximumSpreadCents) + (_firstDrift.NextValue() * DriftCents)) * pitchSpread);
        double secondCents = secondSettings.FineCents + unisonCents + (((_secondSpread * MaximumSpreadCents) + (_secondDrift.NextValue() * DriftCents)) * pitchSpread);
        // Poly-Mod (Prophet): Filterhüllkurve und Oszillator 2 auf Tonhöhe und Pulsbreite von Oszillator 1 und das Filter.
        double envelopeLevel = _filterEnvelope.CurrentLevel;
        double polyModOffset = Mod(PolyModDestination.PolyModAmount);
        double envelopeAmount = Math.Clamp(parameters.PolyModFilterEnvelope + polyModOffset, -1.0, 1.0) * envelopeLevel;
        double oscillatorAmount = Math.Clamp(parameters.PolyModOscillator + polyModOffset, 0.0, 1.0);
        bool toPitch = parameters.PolyModToPitch;
        bool toPulseWidth = parameters.PolyModToPulseWidth;
        bool toFilter = parameters.PolyModToFilter;
        double crossDepth = Math.Clamp(parameters.CrossModAmount + Mod(PolyModDestination.CrossMod), 0.0, 1.0) * MaximumCrossModDepth;
        bool hasOscillatorPolyMod = oscillatorAmount > 0.0 && (toPitch || toPulseWidth || toFilter);
        bool hasAudioRatePitch = crossDepth > 0.0 || (toPitch && oscillatorAmount > 0.0);
        bool hasAudioRatePulseWidth = toPulseWidth && oscillatorAmount > 0.0;
        bool hasAudioRateCutoff = toFilter && oscillatorAmount > 0.0;
        double pitchOctaves = toPitch ? oscillatorAmount * PolyModOscillatorOctaves : 0.0;
        double pulseWidthBase = (toPulseWidth ? envelopeAmount * PolyModPulseWidth : 0.0) + (Mod(PolyModDestination.Oscillator1PulseWidth) * PolyModPulseWidth);
        double pulseWidthDepth = oscillatorAmount * PolyModPulseWidth;
        double firstNote = _currentNote + bend + (firstSettings.Octave * 12) + firstSettings.Semitones + (firstCents / 100.0)
            + (toPitch ? envelopeAmount * PolyModPitchSemitones : 0.0) + (Mod(PolyModDestination.Oscillator1Pitch) * 24.0);
        double secondNote = _currentNote + bend + (secondSettings.Octave * 12) + secondSettings.Semitones + (secondCents / 100.0)
            + (Mod(PolyModDestination.Oscillator2Pitch) * 24.0);
        double firstIncrement = 440.0 * AudioMath.FastExp2((firstNote - 69.0) / 12.0) / oversampledRate;
        double secondIncrement = 440.0 * AudioMath.FastExp2((secondNote - 69.0) / 12.0) / oversampledRate;
        double subIncrement = firstIncrement * _subRatio;

        // ---- Grenzfrequenz ----
        double cutoffOctave = _baseCutoffOctave
            + (parameters.FilterEnvelopeOctaves * _filterEnvelope.CurrentLevel)
            + (parameters.FilterKeyTracking * (_currentNote - 60.0) / 12.0)
            + (parameters.FilterVelocityOctaves * (_velocity - 0.5))
            + (((_cutoffSpread * MaximumSpreadOctaves) + (_cutoffDrift.NextValue() * CutoffDriftOctaves)) * vintage)
            + (toFilter ? envelopeAmount * PolyModFilterEnvelopeOctaves : 0.0)
            + CutoffModulation(parameters);
        double resonance = Math.Clamp(parameters.FilterResonance + Mod(PolyModDestination.Resonance), 0.0, 1.0);
        double maximumCutoffOctave = _maximumCutoffOctave;
        _filter.SetCutoff(AudioMath.FastExp2(Math.Clamp(cutoffOctave, MinimumCutoffOctave, maximumCutoffOctave)), resonance);
        double cutoffDepth = oscillatorAmount * PolyModFilterOscillatorOctaves;
        if (!hasAudioRatePulseWidth)
        {
            _first.PulseWidthOffset = pulseWidthBase;
        }

        _second.PulseWidthOffset = Mod(PolyModDestination.Oscillator2PulseWidth) * PolyModPulseWidth;

        bool isSynced = parameters.IsSynced;
        bool needsSecond = _secondLevel > 0.0 || isSynced || crossDepth > 0.0 || hasOscillatorPolyMod;
        double firstLevel = _firstLevel;
        double secondLevel = _secondLevel;
        double subLevel = _subLevel;
        double noiseLevel = _noiseLevel;
        double highPassGain = _highPassGain;
        bool hasHighPass = _hasHighPass;
        double panLeft = _panLeft;
        double panRight = _panRight;
        double amplitudeScale = 1.0;
        if (_hasMatrix)
        {
            firstLevel = Math.Clamp(firstLevel + Mod(PolyModDestination.Oscillator1Level), 0.0, 1.0);
            secondLevel = Math.Clamp(secondLevel + Mod(PolyModDestination.Oscillator2Level), 0.0, 1.0);
            subLevel = Math.Clamp(subLevel + Mod(PolyModDestination.SubLevel), 0.0, 1.0);
            noiseLevel = Math.Clamp(noiseLevel + Mod(PolyModDestination.NoiseLevel), 0.0, PolyParameters.MaximumNoiseLevel);
            amplitudeScale = Math.Clamp(1.0 + Mod(PolyModDestination.Amplitude), 0.0, 2.0);
            double highPassModulation = Mod(PolyModDestination.HighPass);
            if (highPassModulation != 0.0)
            {
                double highPassHz = parameters.HighPassHz * AudioMath.FastExp2(highPassModulation * 5.0);
                hasHighPass = highPassHz > 10.5;
                double warped = FilterMath.WarpedGain(highPassHz, oversampledRate);
                highPassGain = warped / (1.0 + warped);
            }

            double panModulation = Mod(PolyModDestination.Pan);
            if (panModulation != 0.0)
            {
                (panLeft, panRight) = PanGains(Math.Clamp(Pan + panModulation, -1.0, 1.0));
            }
        }
        double filterInputScale = _filterInputScale;
        double filterOutputScale = _filterOutputScale;
        double[] left = _owner.MixLeft;
        double[] right = _owner.MixRight;
        int position = start * factor;
        int rendered = 0;
        for (int index = 0; index < count; index++)
        {
            double fade = 1.0;
            if (_hasPendingNote)
            {
                _fadeRemaining--;
                fade = Math.Max(0.0, (double)_fadeRemaining / _fadeLength);
            }

            _filterEnvelope.NextSample();
            double target = _amplitudeEnvelope.NextSample() * _velocityGain * fade * amplitudeScale;
            double gain = _previousGain;
            double step = (target - gain) * inverseFactor;
            for (int sub = 0; sub < factor; sub++)
            {
                double second = needsSecond ? _second.Next(secondIncrement) : 0.0;
                double increment = firstIncrement;
                if (hasAudioRatePitch)
                {
                    increment *= (1.0 + (crossDepth * second)) * (pitchOctaves > 0.0 ? AudioMath.FastExp2(pitchOctaves * second) : 1.0);
                }

                if (hasAudioRatePulseWidth)
                {
                    _first.PulseWidthOffset = pulseWidthBase + (pulseWidthDepth * second);
                }

                if (hasAudioRateCutoff)
                {
                    _filter.SetCutoff(AudioMath.FastExp2(Math.Clamp(cutoffOctave + (cutoffDepth * second), MinimumCutoffOctave, maximumCutoffOctave)), resonance);
                }

                double first = firstLevel > 0.0 ? _first.Next(increment, isSynced ? _second.LastWrapTime : -1.0) : 0.0;
                double sum = (first * firstLevel) + (second * secondLevel);
                if (subLevel > 0.0)
                {
                    sum += _sub.Next(subIncrement) * subLevel;
                }

                if (noiseLevel > 0.0)
                {
                    double noise = NextNoise();
                    sum += (_hasNoiseFilter ? _noiseFilter.LowPass(noise, _noiseFilterGain) : noise) * noiseLevel;
                }

                double mixed = _isAnalogMixer
                    ? AudioMath.SoftKnee(sum * _mixerPreGain, MixerKnee, MixerCeiling) * _mixerPostGain
                    : _isMixerSaturating ? AudioMath.FastTanh(sum * _mixerPreGain) * _mixerPostGain : sum * _mixerScale;
                if (hasHighPass)
                {
                    mixed = _highPass.HighPass(mixed, highPassGain);
                }

                gain += step;
                double output = _filter.Process(mixed * filterInputScale) * (gain * filterOutputScale);
                left[position] += output * panLeft;
                right[position] += output * panRight;
                position++;
            }

            _previousGain = target;
            rendered++;
            if (_hasPendingNote && _fadeRemaining <= 0)
            {
                BeginPendingNote();
                break;
            }

            if (!_amplitudeEnvelope.IsActive && !_hasPendingNote)
            {
                break;
            }
        }

        _filter.FlushDenormals();
        return rendered;
    }

    private void BeginPendingNote()
    {
        _hasPendingNote = false;
        _filterEnvelope.Reset();
        _amplitudeEnvelope.Reset();
        Begin(_pendingNote, _pendingVelocity, resetState: true);
        if (_isPendingReleased)
        {
            _isPendingReleased = false;
            Release();
        }
    }

    private void Begin(int noteNumber, float velocity, bool resetState)
    {
        PolyParameters root = _owner.Current;
        PolyVoiceRole role = _owner.RoleOf(noteNumber, UnisonIndex);
        _isSecondLayer = role.IsSecondLayer;
        _unisonIndex = role.UnisonIndex;
        _unisonCount = role.UnisonCount;
        _side = role.Side;
        _layerGain = role.LayerGain;
        PolyParameters parameters = _owner.LayerOf(_isSecondLayer);

        // Glide: polyfon gleitet jede Stimme von ihrer eigenen vorigen Note (Poly-Glide), mono vom aktuellen Ton.
        bool glides = parameters.GlideMilliseconds > 0.0 && _hasPlayed
            && (!parameters.IsGlideLegatoOnly || _owner.IsAnyKeyHeld || (root.PlayMode != PolyphonicPlayMode.Poly && !resetState));
        if (!glides)
        {
            _currentNote = noteNumber;
        }

        _hasPlayed = true;
        _playingNote = noteNumber;
        _note = noteNumber;
        _velocity = Math.Clamp(velocity, 0f, 1f);
        _velocityGain = 1.0 - parameters.VelocityToAmplitude + (parameters.VelocityToAmplitude * _velocity * _velocity);
        if (resetState)
        {
            _filter.Reset();
            _highPass.Reset();
            _previousGain = 0.0;
            _filterEnvelope.Reset();
            _amplitudeEnvelope.Reset();
        }

        Configure(parameters);
        StartMore(parameters, noteNumber, resetState);
        if (resetState && parameters.FilterResonance * PolyFilter.MaximumFeedback >= PolyFilter.SelfOscillationFeedback
            && parameters.FilterType != PolyFilterType.Sem)
        {
            // Volle Resonanz: das Filter schwingt wie im Gerät schon beim Anschlag (sonst baute sich der Ton erst auf).
            _filter.Excite(SelfOscillationStart);
        }

        _filterEnvelope.Trigger();
        _amplitudeEnvelope.Trigger();
    }

    private void Configure(PolyParameters parameters)
    {
        _configuredVersion = _owner.ParameterVersion;
        PolyParameters root = _owner.Current;
        double vintage = parameters.Vintage;
        double timeScale = 1.0 + (_timeSpread * MaximumTimeSpread * vintage);
        double releaseScale = root.ReleaseScale;
        CopyEnvelope(parameters.FilterEnvelope, _scaledFilterEnvelope, releaseScale);
        _filterEnvelope.Configure(_scaledFilterEnvelope, timeScale * KeyTimeScale(parameters.FilterEnvelope), releaseFollowsDecay: false);
        if (parameters.IsAmplitudeGated)
        {
            _scaledAmplitudeEnvelope.AttackMilliseconds = 1.5;
            _scaledAmplitudeEnvelope.DecayMilliseconds = 1.0;
            _scaledAmplitudeEnvelope.SustainLevel = 1.0;
            _scaledAmplitudeEnvelope.ReleaseMilliseconds = 6.0 * releaseScale;
            _scaledAmplitudeEnvelope.DelayMilliseconds = 0.0;
            _scaledAmplitudeEnvelope.HoldMilliseconds = 0.0;
            _scaledAmplitudeEnvelope.Curve = 0.5;
            _scaledAmplitudeEnvelope.DecayCurve = null;
            _scaledAmplitudeEnvelope.IsLooping = false;
            _amplitudeEnvelope.Configure(_scaledAmplitudeEnvelope, 1.0, releaseFollowsDecay: false);
        }
        else
        {
            CopyEnvelope(parameters.AmplitudeEnvelope, _scaledAmplitudeEnvelope, releaseScale);
            _amplitudeEnvelope.Configure(_scaledAmplitudeEnvelope, timeScale * KeyTimeScale(parameters.AmplitudeEnvelope), releaseFollowsDecay: false);
        }

        // Wärme: mehr Sättigung in Mixer und Filter, etwas weniger Höhen.
        double warmth = root.WarmthOffset;
        double mixerDrive = Math.Clamp(parameters.MixerDrive + (warmth * 0.6), 0.0, 1.0);
        double filterDrive = Math.Clamp(parameters.FilterDrive + (warmth * 0.4), 0.0, 1.0);
        _baseCutoffOctave = Math.Log2(parameters.FilterCutoffHz) + (root.BrightnessOffset * 3.0) - (warmth * 0.5);
        // P-5, JP-8 und OB-X klingen wie ihre analogen Vorbilder; das JU-60 bleibt bei seiner Juno-Kalibrierung.
        bool isAnalogModel = parameters.Model != PolyModel.Ju60;
        _filter.Configure(parameters.FilterType, filterDrive, parameters.FilterMode, isAnalogModel);

        PolyOscillatorSettings first = parameters.Oscillators[0];
        PolyOscillatorSettings second = parameters.Oscillators[1];

        // Puls gleichphasig zum steigenden Sägezahn: Säge und Puls verstärken Grundton und ungerade Obertöne, statt
        // zusammen nur einen gespiegelten Sägezahn zu ergeben.
        _first.IsPulseInverted = isAnalogModel || first.IsPulseInverted;
        _second.IsPulseInverted = isAnalogModel || second.IsPulseInverted;
        _first.SetMix(first.Triangle, first.Saw, first.Pulse, first.PulseWidth);
        _second.SetMix(second.Triangle, second.Saw, second.Pulse, second.PulseWidth);
        _firstLevel = first.Level;
        _secondLevel = second.Level;
        _subLevel = parameters.SubLevel;
        _noiseLevel = parameters.NoiseLevel;
        _subRatio = parameters.SubOctaves == 2 ? 0.25 : 0.5;
        double levelSum = _firstLevel + _secondLevel + _subLevel + _noiseLevel;
        _isMixerSaturating = mixerDrive > 0.0;
        _mixerScale = parameters.IsMixerSumming ? MixerHeadroom : MixerHeadroom / Math.Max(1.0, levelSum);
        _filterInputScale = AudioMath.DecibelsToGain(-parameters.FilterHeadroomDecibels) * (isAnalogModel ? AnalogFilterLevel : 1.0);
        _filterOutputScale = 1.0 / _filterInputScale;
        _hasNoiseFilter = parameters.NoiseCutoffHz < 19_999.0;
        double noiseGain = FilterMath.WarpedGain(parameters.NoiseCutoffHz, _owner.OversampledRate);
        _noiseFilterGain = noiseGain / (1.0 + noiseGain);
        _maximumCutoffOctave = Math.Log2(Math.Min(PolyParameters.MaximumCutoffHz, 0.45 * _owner.OversampledRate));
        _mixerPreGain = 0.5 * (1.0 + (3.0 * mixerDrive));
        _mixerPostGain = MixerHeadroom / AudioMath.FastTanh(_mixerPreGain);
        _isAnalogMixer = isAnalogModel;
        if (isAnalogModel)
        {
            // Analoger Mixer: Pegel addieren sich; ein voller Oszillator bleibt sauber, darüber sättigt der Mixer weich
            // und fährt das Filter an. Das OB-X übersteuert am frühesten, das JP-8 bleibt am saubersten.
            double heat = parameters.Model switch
            {
                PolyModel.Obx => 1.3,
                PolyModel.Jp8 => 0.9,
                _ => 1.1,
            };
            _mixerPreGain = MixerHeadroom * heat * (1.0 + (3.0 * mixerDrive));
            _mixerPostGain = 1.0 / (heat * Math.Sqrt(1.0 + mixerDrive));
        }

        _hasHighPass = parameters.HighPassHz > 10.5;
        double highPass = FilterMath.WarpedGain(parameters.HighPassHz, _owner.OversampledRate);
        _highPassGain = highPass / (1.0 + highPass);

        // Panorama: Binaural ganz links oder rechts, sonst fester Platz der Stimme plus Breite des Unison-Stapels.
        double width = root.WidthScale;
        double pan = _side != 0
            ? _side
            : Math.Clamp(((parameters.PanSpread * PanPattern(Index)) + (parameters.UnisonWidth * UnisonPosition)) * width, -1.0, 1.0);
        Pan = pan;
        _stackGain = _layerGain / Math.Sqrt(_unisonCount * (_side != 0 ? 2.0 : 1.0));
        (_panLeft, _panRight) = PanGains(pan);
        double chunkMilliseconds = ChunkSize * 1_000.0 / _sampleRate;
        _glideCoefficient = parameters.GlideMilliseconds > 0.0 ? 1.0 - Math.Exp(-chunkMilliseconds * 3.0 / parameters.GlideMilliseconds) : 1.0;
        ConfigureMore(parameters);
    }

    // Gleichleistungs-Panorama (Mitte: beide Kanäle voll) mal Pegel des Stapels.
    private (double Left, double Right) PanGains(double pan)
    {
        double angle = (pan + 1.0) * Math.PI / 4.0;
        return (Math.Cos(angle) * Math.Sqrt(2.0) * _stackGain, Math.Sin(angle) * Math.Sqrt(2.0) * _stackGain);
    }

    // Platz im Unison-Stapel −1 … +1 (0 ohne Unison).
    private double UnisonPosition => _unisonCount <= 1 ? 0.0 : ((2.0 * _unisonIndex) / (_unisonCount - 1)) - 1.0;

    private void AdvanceGlide()
    {
        double difference = _note - _currentNote;
        if (difference == 0.0)
        {
            return;
        }

        _currentNote = Math.Abs(difference) < 0.0005 ? _note : _currentNote + (difference * _glideCoefficient);
    }

    private double KeyTimeScale(EnvelopeSettings settings)
        => settings.KeyTimeScaling <= 0.0 ? 1.0 : AudioMath.FastExp2(-(_note - 60.0) / 12.0 * settings.KeyTimeScaling);

    private static void CopyEnvelope(EnvelopeSettings source, EnvelopeSettings target, double releaseScale)
    {
        target.AttackMilliseconds = source.AttackMilliseconds;
        target.DecayMilliseconds = source.DecayMilliseconds;
        target.SustainLevel = source.SustainLevel;
        target.ReleaseMilliseconds = source.ReleaseMilliseconds * releaseScale;
        target.DelayMilliseconds = source.DelayMilliseconds;
        target.HoldMilliseconds = source.HoldMilliseconds;
        target.Curve = source.Curve;
        target.DecayCurve = source.DecayCurve;
        target.IsLooping = source.IsLooping;
        target.KeyTimeScaling = source.KeyTimeScaling;
    }

    private double NextNoise()
    {
        uint state = _noiseState;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _noiseState = state;
        return (state * (2.0 / uint.MaxValue)) - 1.0;
    }

    // ---- Haken für die Etappen P2–P4 (Poly-Mod, Stimmen, Modulation) ----

    private double PitchModulation(PolyParameters parameters)
    {
        double value = 0.0;
        AddPitchModulation(parameters, ref value);
        return value;
    }

    private double CutoffModulation(PolyParameters parameters)
    {
        double value = 0.0;
        AddCutoffModulation(parameters, ref value);
        return value;
    }

    partial void PrepareMore(double sampleRate);

    partial void StartMore(PolyParameters parameters, int noteNumber, bool isFresh);

    partial void ReleaseMore();

    partial void SilenceMore();

    partial void ConfigureMore(PolyParameters parameters);

    partial void AddPitchModulation(PolyParameters parameters, ref double semitones);

    partial void AddCutoffModulation(PolyParameters parameters, ref double octaves);
}
