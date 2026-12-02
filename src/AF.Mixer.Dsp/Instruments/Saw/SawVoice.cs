using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Saw;

/// <summary>
/// Eine Stimme von AF Saw: zwei Stapel mit je bis zu neun verstimmten Wellen (im Stereobild verteilt), Sub und Rauschen,
/// ein Filter je Seite, drei Hüllkurven, zwei LFOs und die Matrix. Tonhöhe, Filter und Modulation werden je Abschnitt
/// von 8 Samples berechnet.
/// </summary>
public sealed class SawVoice : PolyphonicVoice
{
    internal const int ChunkSize = 8;
    private const double StealFadeMilliseconds = 3.0;
    private const double SilentLevel = 0.001;
    private const double SpreadCents = 6.0;
    private const double DriftCents = 2.0;
    private const double GateFilterOctaves = 4.0;
    private const double PulseWidthDepth = 0.45;
    private const int SourceCount = (int)SawModSource.Gate + 1;
    private const int DestinationCount = (int)SawModDestination.PumpDepth + 1;

    // Kennlinie und Abstände des klassischen Supersaw-Oszillators (sieben Sägezähne).
    private static readonly double[] DetuneCurveCoefficients =
    [
        0.0030115596, 0.6717417634, -24.1878824391, 404.2703938388, -3425.0836591318, 17019.9518580080,
        -53046.9642751875, 106649.6679158292, -138150.6761080548, 111363.4808729368, -50818.8652045924, 10028.7312891634,
    ];

    private static readonly double[] ClassicSevenOffsets = [-0.11002313, -0.06288439, -0.01952356, 0.0, 0.01991221, 0.06216538, 0.10745242];

    private readonly SawSynthesizer _owner;
    private readonly PolyBlepOscillator[][] _oscillators;
    private readonly double[][] _positions = [new double[SawStackSettings.MaximumVoices], new double[SawStackSettings.MaximumVoices]];
    private readonly double[][] _classicOffsets = [new double[SawStackSettings.MaximumVoices], new double[SawStackSettings.MaximumVoices]];
    private readonly double[][] _pans = [new double[SawStackSettings.MaximumVoices], new double[SawStackSettings.MaximumVoices]];
    private readonly double[][] _gainsLeft = [new double[SawStackSettings.MaximumVoices], new double[SawStackSettings.MaximumVoices]];
    private readonly double[][] _gainsRight = [new double[SawStackSettings.MaximumVoices], new double[SawStackSettings.MaximumVoices]];
    private readonly int[] _counts = new int[SawParameters.StackCount];
    private readonly bool[] _isStackActive = new bool[SawParameters.StackCount];
    private readonly LadderFilter _ladderLeft = new();
    private readonly LadderFilter _ladderRight = new();
    private readonly MonoEnvelope _amplitudeEnvelope = new();
    private readonly MonoEnvelope _filterEnvelope = new();
    private readonly MonoEnvelope _modulationEnvelope = new();
    private readonly EnvelopeSettings _scaledAmplitudeEnvelope = new();
    private readonly AnalogDrift _drift;
    private readonly AnalogDrift _random;
    private readonly double _spread;
    private readonly WaveLfoRuntime[] _lfos = new WaveLfoRuntime[SawParameters.LfoCount];
    private readonly double[] _lfoValues = new double[SawParameters.LfoCount];
    private readonly double[] _lfoRateModulation = new double[SawParameters.LfoCount];
    private readonly bool[] _usesLfo = new bool[SawParameters.LfoCount];
    private readonly double[] _sources = new double[SourceCount];
    private readonly double[] _destinations = new double[DestinationCount];
    private double _sampleRate = 48_000.0;
    private double _coreRate = 96_000.0;
    private int _configuredVersion = -1;
    private int _configuredFactor;
    private double _note = 60.0;
    private double _currentNote = 60.0;
    private double _glideCoefficient = 1.0;
    private bool _hasPlayed;
    private int _playingNote = -1;
    private double _velocity = 0.8;
    private double _velocityGain = 1.0;
    private double _previousGain;
    private double _subPhase;
    private uint _noiseState;
    private OnePoleTpt _noiseFilter;
    private double _noiseFilterGain = 1.0;
    private bool _hasNoiseFilter;
    private double _stateLeftLow;
    private double _stateLeftBand;
    private double _stateRightLow;
    private double _stateRightBand;
    private double _noteElapsedMilliseconds;
    private double _randomPerNote;
    private uint _noteRandomState;
    private bool _hasMatrix;
    private double _vibratoSemitones;
    private int _fadeLength = 144;
    private int _fadeRemaining;
    private bool _hasPendingNote;
    private bool _isPendingReleased;
    private int _pendingNote;
    private float _pendingVelocity;

    internal SawVoice(SawSynthesizer owner, int index)
    {
        _owner = owner;
        Index = index;
        uint seed = 0x5A57_0000u + ((uint)index * 0x9E37_79B9u);
        _drift = new AnalogDrift(seed ^ 0x1357_9BDFu);
        _random = new AnalogDrift(seed ^ 0x2468_ACE0u);
        _spread = _random.NextRandomBipolar();
        _noiseState = seed ^ 0x7777_8888u;
        _noteRandomState = seed ^ 0x00C0_FFEEu;
        _oscillators = [.. Enumerable.Range(0, SawParameters.StackCount).Select(_ =>
            Enumerable.Range(0, SawStackSettings.MaximumVoices).Select(_ => new PolyBlepOscillator { Waveform = Waveform.Sawtooth }).ToArray())];
        foreach (PolyBlepOscillator[] stack in _oscillators)
        {
            foreach (PolyBlepOscillator oscillator in stack)
            {
                oscillator.ResetPhase((_random.NextRandomBipolar() + 1.0) * 0.5);
            }
        }

        for (int lfo = 0; lfo < _lfos.Length; lfo++)
        {
            _lfos[lfo] = new WaveLfoRuntime(seed + 0x51u + (uint)lfo);
        }
    }

    /// <summary>Platz der Stimme im Instrument.</summary>
    public int Index { get; }

    /// <inheritdoc />
    public override bool IsActive => _amplitudeEnvelope.IsActive || _hasPendingNote;

    /// <inheritdoc />
    public override bool IsReleasing => !_hasPendingNote && _amplitudeEnvelope.IsReleasing;

    /// <summary>Pegel der Lautstärkehüllkurve 0 … 1 (Anzeige).</summary>
    public double EnvelopeLevel => _amplitudeEnvelope.CurrentLevel;

    /// <summary>Aktuelle Tonhöhe als MIDI-Note (mit Glide).</summary>
    public double CurrentNote => _currentNote;

    /// <summary>Platz im Stereobild −1 … +1.</summary>
    public double Pan { get; private set; }

    /// <summary>Verstimmungskennlinie des klassischen Supersaw (Polynom nach Messungen am Original), 0 … 1.</summary>
    public static double DetuneCurve(double detuneAmount)
    {
        double amount = Math.Clamp(detuneAmount, 0.0, 1.0);
        double result = 0.0;
        for (int power = DetuneCurveCoefficients.Length - 1; power >= 0; power--)
        {
            result = (result * amount) + DetuneCurveCoefficients[power];
        }

        return Math.Max(0.0, result);
    }

    /// <summary>Lage einer Welle im Stapel −1 … +1 (0 = Mitte).</summary>
    public static double StackPosition(int index, int count)
        => count <= 1 ? 0.0 : (index - ((count - 1) / 2.0)) / ((count - 1) / 2.0);

    /// <summary>Abstand einer Welle zur Mitte bei voller klassischer Verstimmung (Anteil der Frequenz).</summary>
    public static double ClassicOffset(int index, int count)
    {
        if (count == ClassicSevenOffsets.Length)
        {
            return ClassicSevenOffsets[index];
        }

        // Andere Zahlen: dieselbe Form (innen eng, außen weit), zwischen den Stützstellen des Originals.
        double position = StackPosition(index, count);
        double distance = Math.Abs(position) * 3.0;
        double[] points = [0.0, 0.01971789, 0.06252489, 0.10873778];
        int lower = Math.Min((int)distance, 2);
        double value = points[lower] + ((points[lower + 1] - points[lower]) * (distance - lower));
        return Math.Sign(position) * value;
    }

    /// <summary>Platz einer Welle im Stereobild bei voller Breite −1 … +1: abwechselnd links und rechts, außen weiter.</summary>
    public static double StackPan(int index, int count)
    {
        double position = StackPosition(index, count);
        if (position == 0.0)
        {
            return 0.0;
        }

        int steps = (int)Math.Round(Math.Abs(index - ((count - 1) / 2.0)) + 0.25);
        double side = (steps % 2 == 1) == (position < 0.0) ? -1.0 : 1.0;
        return side * (0.4 + (0.6 * Math.Abs(position)));
    }

    internal double Modulation(SawModDestination destination) => _destinations[(int)destination];

    internal double LfoValue(int lfoIndex) => _lfoValues[lfoIndex];

    /// <inheritdoc />
    public override void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _amplitudeEnvelope.Prepare(sampleRate);
        _filterEnvelope.Prepare(sampleRate);
        _modulationEnvelope.Prepare(sampleRate);
        _drift.Prepare(sampleRate / ChunkSize, 0.35);
        _fadeLength = Math.Max(1, (int)Math.Round(StealFadeMilliseconds * 0.001 * sampleRate));
        _configuredVersion = -1;
        _configuredFactor = 0;
    }

    /// <inheritdoc />
    public override void Start(int noteNumber, float velocity, bool isStolen)
    {
        if (isStolen && _owner.Current.PlayMode != PolyphonicPlayMode.Poly && !_hasPendingNote && _amplitudeEnvelope.IsActive)
        {
            Begin(noteNumber, velocity, resetState: false);
            return;
        }

        bool isAudible = _amplitudeEnvelope.IsActive && (_amplitudeEnvelope.CurrentLevel > SilentLevel || _previousGain > SilentLevel);
        if (isStolen && (_hasPendingNote || (isAudible && noteNumber != _playingNote)))
        {
            // Eine andere Note übernimmt die klingende Stimme: erst kurz ausblenden, dann neu beginnen.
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
        _playingNote = noteNumber;
        _note = noteNumber;
        _hasPlayed = true;
        if (_owner.Current.GlideMilliseconds <= 0.0)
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

        _amplitudeEnvelope.ReleaseNote();
        _filterEnvelope.ReleaseNote();
        _modulationEnvelope.ReleaseNote();
    }

    /// <inheritdoc />
    public override void Silence()
    {
        _amplitudeEnvelope.Reset();
        _filterEnvelope.Reset();
        _modulationEnvelope.Reset();
        _hasPendingNote = false;
        _isPendingReleased = false;
        _fadeRemaining = 0;
        _previousGain = 0.0;
        _playingNote = -1;
        ResetFilters();
        Array.Clear(_destinations);
        Array.Clear(_lfoValues);
        Array.Clear(_lfoRateModulation);
        _vibratoSemitones = 0.0;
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

    private void ResetFilters()
    {
        _ladderLeft.Reset();
        _ladderRight.Reset();
        _stateLeftLow = _stateLeftBand = _stateRightLow = _stateRightBand = 0.0;
        _noiseFilter.Reset();
    }

    private void Begin(int noteNumber, float velocity, bool resetState)
    {
        SawParameters parameters = _owner.Current;
        bool glides = parameters.GlideMilliseconds > 0.0 && _hasPlayed
            && (!parameters.IsGlideLegatoOnly || _owner.IsAnyKeyHeld || (parameters.PlayMode != PolyphonicPlayMode.Poly && !resetState));
        if (!glides)
        {
            _currentNote = noteNumber;
        }

        _hasPlayed = true;
        _playingNote = noteNumber;
        _note = noteNumber;
        _velocity = Math.Clamp(velocity, 0f, 1f);
        _velocityGain = 1.0 - parameters.VelocityToAmplitude + (parameters.VelocityToAmplitude * _velocity);
        if (resetState)
        {
            ResetFilters();
            _previousGain = 0.0;
            _amplitudeEnvelope.Reset();
            _filterEnvelope.Reset();
            _modulationEnvelope.Reset();
            for (int stack = 0; stack < SawParameters.StackCount; stack++)
            {
                bool isReset = parameters.Stacks[stack].PhaseMode == SawPhaseMode.Reset;
                foreach (PolyBlepOscillator oscillator in _oscillators[stack])
                {
                    // Frei: jeder Anschlag beginnt anders. Neu: alle Wellen beginnen gemeinsam.
                    oscillator.ResetPhase(isReset ? 0.0 : (_random.NextRandomBipolar() + 1.0) * 0.5);
                }
            }

            _subPhase = 0.0;
        }

        Configure(parameters);
        _noteElapsedMilliseconds = 0.0;
        uint state = _noteRandomState;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _noteRandomState = state;
        _randomPerNote = (state * (2.0 / uint.MaxValue)) - 1.0;
        for (int index = 0; index < _lfos.Length; index++)
        {
            WaveLfoSettings lfo = parameters.Lfos[index];
            if (lfo.IsPerVoice && lfo.IsRetriggered)
            {
                _lfos[index].Restart(lfo.Phase);
            }
        }

        _amplitudeEnvelope.Trigger();
        _filterEnvelope.Trigger();
        _modulationEnvelope.Trigger();
    }

    private void BeginPendingNote()
    {
        _hasPendingNote = false;
        _amplitudeEnvelope.Reset();
        _filterEnvelope.Reset();
        _modulationEnvelope.Reset();
        Begin(_pendingNote, _pendingVelocity, resetState: true);
        if (_isPendingReleased)
        {
            _isPendingReleased = false;
            Release();
        }
    }

    private void Configure(SawParameters parameters)
    {
        _configuredVersion = _owner.ParameterVersion;
        int factor = _owner.Factor;
        if (_configuredFactor != factor)
        {
            _configuredFactor = factor;
            _coreRate = _sampleRate * factor;
            _ladderLeft.Prepare(_coreRate);
            _ladderRight.Prepare(_coreRate);
            _stateLeftLow = _stateLeftBand = _stateRightLow = _stateRightBand = 0.0;
        }

        // Einsatz: Faktor ¼ … 4 auf die Einschwingzeit der Lautstärke.
        EnvelopeSettings amplitude = parameters.AmplitudeEnvelope;
        _scaledAmplitudeEnvelope.AttackMilliseconds = amplitude.AttackMilliseconds * Math.Pow(4.0, parameters.AttackOffset);
        _scaledAmplitudeEnvelope.DecayMilliseconds = amplitude.DecayMilliseconds;
        _scaledAmplitudeEnvelope.SustainLevel = amplitude.SustainLevel;
        _scaledAmplitudeEnvelope.ReleaseMilliseconds = amplitude.ReleaseMilliseconds;
        _scaledAmplitudeEnvelope.DelayMilliseconds = amplitude.DelayMilliseconds;
        _scaledAmplitudeEnvelope.HoldMilliseconds = amplitude.HoldMilliseconds;
        _scaledAmplitudeEnvelope.Curve = amplitude.Curve;
        _scaledAmplitudeEnvelope.DecayCurve = amplitude.DecayCurve;
        _scaledAmplitudeEnvelope.IsLooping = amplitude.IsLooping;
        _amplitudeEnvelope.Configure(_scaledAmplitudeEnvelope, 1.0, releaseFollowsDecay: false);
        _filterEnvelope.Configure(parameters.FilterEnvelope, 1.0, releaseFollowsDecay: false);
        _modulationEnvelope.Configure(parameters.ModulationEnvelope, 1.0, releaseFollowsDecay: false);

        for (int stack = 0; stack < SawParameters.StackCount; stack++)
        {
            SawStackSettings settings = parameters.Stacks[stack];
            int count = settings.Voices;
            _counts[stack] = count;
            Waveform waveform = settings.Waveform switch
            {
                SawWaveform.Pulse => Waveform.Pulse,
                SawWaveform.Triangle => Waveform.Triangle,
                _ => Waveform.Sawtooth,
            };
            for (int index = 0; index < count; index++)
            {
                _oscillators[stack][index].Waveform = waveform;
                _positions[stack][index] = StackPosition(index, count);
                _classicOffsets[stack][index] = ClassicOffset(index, count);
                _pans[stack][index] = StackPan(index, count);
            }
        }

        _hasNoiseFilter = parameters.NoiseCutoffHz < 19_500.0;
        double warped = FilterMath.WarpedGain(parameters.NoiseCutoffHz, _coreRate);
        _noiseFilterGain = warped / (1.0 + warped);
        _ladderLeft.Slope = _ladderRight.Slope = parameters.FilterType == SawFilterType.LowPass12 ? LadderFilterSlope.TwoPole : LadderFilterSlope.FourPole;
        _glideCoefficient = parameters.GlideMilliseconds <= 0.0
            ? 1.0
            : 1.0 - Math.Exp(-ChunkSize / (parameters.GlideMilliseconds * 0.001 * _sampleRate / 3.0));
        Pan = Math.Clamp(PanPattern(Index) * parameters.PanSpread * Math.Min(1.0, parameters.WidthScale), -1.0, 1.0);

        _hasMatrix = false;
        Array.Clear(_usesLfo);
        _usesLfo[1] = parameters.ModWheelVibrato > 0.0;
        foreach (SawModulationSlot slot in parameters.Matrix)
        {
            if (!slot.IsActive)
            {
                continue;
            }

            _hasMatrix = true;
            MarkLfo(slot.Source);
            MarkLfo(slot.Via);
        }

        if (!_hasMatrix)
        {
            Array.Clear(_destinations);
            Array.Clear(_lfoRateModulation);
        }
    }

    /// <summary>Fester Platz jeder Stimme im Stereobild −1 … +1 (für die Panorama-Streuung).</summary>
    public static double PanPattern(int index) => (((index * 11) % 32) / 15.5) - 1.0;

    private void MarkLfo(SawModSource source)
    {
        if (source == SawModSource.Lfo1)
        {
            _usesLfo[0] = true;
        }
        else if (source == SawModSource.Lfo2)
        {
            _usesLfo[1] = true;
        }
    }

    private double Mod(SawModDestination destination) => _destinations[(int)destination];

    private void EvaluateModulation(SawParameters parameters, int chunkIndex)
    {
        double seconds = ChunkSize / _sampleRate;
        _noteElapsedMilliseconds += seconds * 1_000.0;
        double motion = parameters.MotionScale;
        for (int index = 0; index < _lfos.Length; index++)
        {
            if (!_usesLfo[index])
            {
                _lfoValues[index] = 0.0;
                continue;
            }

            WaveLfoSettings settings = parameters.Lfos[index];
            double value = settings.IsPerVoice
                ? _lfos[index].Advance(settings, SawSynthesizer.LfoRate(settings, _owner.Tempo, _lfoRateModulation[index]), seconds)
                : _owner.GlobalLfo(index, chunkIndex);
            _lfoValues[index] = value * Fade(settings, _noteElapsedMilliseconds);
        }

        _vibratoSemitones = _usesLfo[1] ? _owner.ModulationWheel * parameters.ModWheelVibrato * _lfoValues[1] * motion : 0.0;
        if (!_hasMatrix)
        {
            return;
        }

        _sources[(int)SawModSource.Lfo1] = _lfoValues[0];
        _sources[(int)SawModSource.Lfo2] = _lfoValues[1];
        _sources[(int)SawModSource.ModulationEnvelope] = _modulationEnvelope.CurrentLevel;
        _sources[(int)SawModSource.FilterEnvelope] = _filterEnvelope.CurrentLevel;
        _sources[(int)SawModSource.AmplitudeEnvelope] = _amplitudeEnvelope.CurrentLevel;
        _sources[(int)SawModSource.Velocity] = _velocity;
        _sources[(int)SawModSource.KeyTrack] = Math.Clamp((_currentNote - 60.0) / 24.0, -1.0, 1.0);
        _sources[(int)SawModSource.Aftertouch] = _owner.PressureOf(this);
        _sources[(int)SawModSource.ModWheel] = _owner.ModulationWheel;
        _sources[(int)SawModSource.PitchBend] = _owner.GlobalBend;
        _sources[(int)SawModSource.Breath] = _owner.Breath;
        _sources[(int)SawModSource.Slide] = _owner.SlideOf(this);
        _sources[(int)SawModSource.PadX] = parameters.PadX;
        _sources[(int)SawModSource.PadY] = parameters.PadY;
        _sources[(int)SawModSource.PadZ] = parameters.PadZ;
        for (int macro = 0; macro < SawParameters.MacroCount; macro++)
        {
            _sources[(int)SawModSource.Macro1 + macro] = parameters.MacroValues[macro];
        }

        _sources[(int)SawModSource.RandomPerNote] = _randomPerNote;
        _sources[(int)SawModSource.Gate] = _owner.GateSource(chunkIndex);
        Array.Clear(_destinations);
        foreach (SawModulationSlot slot in parameters.Matrix)
        {
            if (!slot.IsActive)
            {
                continue;
            }

            double value = _sources[(int)slot.Source] * slot.Amount;
            if (slot.Via != SawModSource.None)
            {
                value *= _sources[(int)slot.Via];
            }

            if (slot.Source is SawModSource.Lfo1 or SawModSource.Lfo2)
            {
                value *= motion;
            }

            _destinations[(int)slot.Destination] += value;
        }

        _lfoRateModulation[0] = Mod(SawModDestination.Lfo1Rate);
        _lfoRateModulation[1] = Mod(SawModDestination.Lfo2Rate);
    }

    private static double Fade(WaveLfoSettings settings, double elapsedMilliseconds)
    {
        if (elapsedMilliseconds < settings.DelayMilliseconds)
        {
            return 0.0;
        }

        return settings.FadeMilliseconds <= 0.0
            ? 1.0
            : Math.Clamp((elapsedMilliseconds - settings.DelayMilliseconds) / settings.FadeMilliseconds, 0.0, 1.0);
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

    // Stellt die Wellen eines Stapels für den nächsten Abschnitt ein; liefert, ob er klingt.
    private bool ConfigureStack(SawParameters parameters, int stack, double note, double widthScale)
    {
        SawStackSettings settings = parameters.Stacks[stack];
        bool isFirst = stack == 0;
        double level = Math.Clamp(settings.Level + Mod(isFirst ? SawModDestination.StackALevel : SawModDestination.StackBLevel), 0.0, 1.0);
        if (level <= 0.0)
        {
            return false;
        }

        int count = _counts[stack];
        double stackNote = note + (settings.Octave * 12) + settings.Semitones + (settings.FineCents / 100.0)
            + (Mod(isFirst ? SawModDestination.StackAPitch : SawModDestination.StackBPitch) * 24.0);
        double frequency = 440.0 * AudioMath.FastExp2((stackNote - 69.0) / 12.0);
        double detune = Math.Clamp(settings.Detune + Mod(isFirst ? SawModDestination.StackADetune : SawModDestination.StackBDetune), 0.0, 1.0);
        double blend = Math.Clamp(settings.Blend + Mod(isFirst ? SawModDestination.StackABlend : SawModDestination.StackBBlend), 0.0, 1.0);
        double width = Math.Clamp((settings.Width * widthScale) + Mod(SawModDestination.Width), 0.0, 1.0);
        double pulseWidth = Math.Clamp(settings.PulseWidth + (Mod(SawModDestination.PulseWidth) * PulseWidthDepth), 0.05, 0.95);

        // Pegel der mittleren und der seitlichen Wellen nach der Mischkennlinie des Vorbilds; bei anderer Zahl bleibt die
        // Leistung der Seiten gleich.
        double centerGain = count == 1 ? 1.0 : (-0.55366 * blend) + 0.99785;
        double sideGain = (-0.73764 * blend * blend) + (1.2841 * blend) + 0.044372;
        if (count > 1 && count != 7)
        {
            sideGain *= Math.Sqrt(6.0 / (count - (count % 2)));
        }

        SawDetuneCurve curve = settings.Curve;
        double classicSpread = curve == SawDetuneCurve.Classic ? DetuneCurve(detune) : 0.0;
        double cents = curve == SawDetuneCurve.Wide ? 100.0 * detune : 50.0 * detune;
        PolyBlepOscillator[] oscillators = _oscillators[stack];
        double[] positions = _positions[stack];
        double[] offsets = _classicOffsets[stack];
        double[] pans = _pans[stack];
        double[] gainsLeft = _gainsLeft[stack];
        double[] gainsRight = _gainsRight[stack];
        double rate = _coreRate;
        for (int index = 0; index < count; index++)
        {
            double position = positions[index];
            double ratio = curve == SawDetuneCurve.Classic
                ? 1.0 + (offsets[index] * classicSpread)
                : AudioMath.FastExp2(position * cents / 1_200.0);
            PolyBlepOscillator oscillator = oscillators[index];
            oscillator.SetFrequency(frequency * ratio, rate);
            oscillator.PulseWidth = pulseWidth;
            double gain = level * (position == 0.0 ? centerGain : sideGain);
            double pan = pans[index] * width;
            gainsLeft[index] = gain * (1.0 - Math.Max(0.0, pan));
            gainsRight[index] = gain * (1.0 + Math.Min(0.0, pan));
        }

        return true;
    }

    private int RenderChunk(int start, int count)
    {
        SawParameters parameters = _owner.Current;
        if (_configuredVersion != _owner.ParameterVersion || _configuredFactor != _owner.Factor)
        {
            Configure(parameters);
        }

        if (_currentNote != _note)
        {
            _currentNote += (_note - _currentNote) * _glideCoefficient;
            if (Math.Abs(_note - _currentNote) < 0.001)
            {
                _currentNote = _note;
            }
        }

        int chunkIndex = start / ChunkSize;
        EvaluateModulation(parameters, chunkIndex);
        int factor = _owner.Factor;
        double inverseFactor = 1.0 / factor;
        double rate = _coreRate;

        // ---- Tonhöhe ----
        double driftCents = ((_spread * SpreadCents) + (_drift.NextValue() * DriftCents)) * parameters.Drift;
        double note = _currentNote + _owner.PitchBendSemitones(this) + (Mod(SawModDestination.Pitch) * 24.0) + _vibratoSemitones + (driftCents / 100.0);
        _isStackActive[0] = ConfigureStack(parameters, 0, note, parameters.WidthScale);
        _isStackActive[1] = ConfigureStack(parameters, 1, note, parameters.WidthScale);
        bool hasFirst = _isStackActive[0];
        bool hasSecond = _isStackActive[1];
        int firstCount = _counts[0];
        int secondCount = _counts[1];
        PolyBlepOscillator[] first = _oscillators[0];
        PolyBlepOscillator[] second = _oscillators[1];
        double[] firstLeft = _gainsLeft[0];
        double[] firstRight = _gainsRight[0];
        double[] secondLeft = _gainsLeft[1];
        double[] secondRight = _gainsRight[1];

        double subLevel = Math.Clamp(parameters.SubLevel + Mod(SawModDestination.SubLevel), 0.0, 1.0) * 2.0;
        double subIncrement = 440.0 * AudioMath.FastExp2((note - 69.0) / 12.0) / (parameters.SubOctaves == 2 ? 4.0 : 2.0) / rate;
        bool isSubSquare = parameters.IsSubSquare;
        double noiseLevel = Math.Clamp(parameters.NoiseLevel + Mod(SawModDestination.NoiseLevel), 0.0, 1.0);

        // ---- Filter ----
        double octaves = (parameters.FilterEnvelopeOctaves * _filterEnvelope.CurrentLevel)
            + (parameters.BrightnessOffset * 3.0)
            + (parameters.FilterKeyTracking * (_currentNote - 60.0) / 12.0)
            + (parameters.FilterVelocityOctaves * (_velocity - 0.5))
            + (Mod(SawModDestination.Cutoff) * 5.0)
            + ((_owner.GateFilter(chunkIndex) - 1.0) * GateFilterOctaves);
        double cutoffHz = Math.Clamp(parameters.FilterCutoffHz * AudioMath.FastExp2(octaves), 20.0, Math.Min(20_000.0, rate * 0.45));
        double resonance = Math.Clamp(parameters.FilterResonance + Mod(SawModDestination.Resonance), 0.0, 1.0);
        double drive = 1.0 + (parameters.FilterDrive * 3.0);
        SawFilterType filterType = parameters.FilterType;
        bool isLadder = filterType is SawFilterType.LowPass24 or SawFilterType.LowPass12;
        double svfGain = FilterMath.WarpedGain(cutoffHz, rate);
        double svfDamping = 2.0 - (1.9 * resonance);
        double svfScale = 1.0 / (1.0 + (svfGain * (svfGain + svfDamping)));
        bool isBandPass = filterType == SawFilterType.BandPass;
        bool isSvfDriven = !isLadder && parameters.FilterDrive > 0.0;

        // ---- Lautstärke und Panorama ----
        double amplitudeScale = Math.Clamp(1.0 + Mod(SawModDestination.Amplitude), 0.0, 2.0);
        double pan = Math.Clamp(Pan + Mod(SawModDestination.Pan), -1.0, 1.0);
        double panLeft = Math.Min(1.0, 1.0 - pan);
        double panRight = Math.Min(1.0, 1.0 + pan);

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
            _modulationEnvelope.NextSample();
            double target = _amplitudeEnvelope.NextSample() * _velocityGain * fade * amplitudeScale;
            double gain = _previousGain;
            double step = (target - gain) * inverseFactor;
            for (int sub = 0; sub < factor; sub++)
            {
                double sumLeft = 0.0;
                double sumRight = 0.0;
                if (hasFirst)
                {
                    for (int wave = 0; wave < firstCount; wave++)
                    {
                        double sample = first[wave].NextSample();
                        sumLeft += sample * firstLeft[wave];
                        sumRight += sample * firstRight[wave];
                    }
                }

                if (hasSecond)
                {
                    for (int wave = 0; wave < secondCount; wave++)
                    {
                        double sample = second[wave].NextSample();
                        sumLeft += sample * secondLeft[wave];
                        sumRight += sample * secondRight[wave];
                    }
                }

                if (noiseLevel > 0.0)
                {
                    double noise = NextNoise();
                    noise = (_hasNoiseFilter ? _noiseFilter.LowPass(noise, _noiseFilterGain) : noise) * noiseLevel;
                    sumLeft += noise;
                    sumRight += noise;
                }

                sumLeft *= 0.5;
                sumRight *= 0.5;
                double filteredLeft;
                double filteredRight;
                if (isLadder)
                {
                    filteredLeft = _ladderLeft.Process(sumLeft, cutoffHz, resonance, drive);
                    filteredRight = _ladderRight.Process(sumRight, cutoffHz, resonance, drive);
                }
                else
                {
                    if (isSvfDriven)
                    {
                        sumLeft = AudioMath.FastTanh(sumLeft * drive) / drive * 1.6;
                        sumRight = AudioMath.FastTanh(sumRight * drive) / drive * 1.6;
                    }

                    // Zustandsvariablenfilter (12 dB): Bandpass oder Hochpass.
                    double highLeft = (sumLeft - ((svfDamping + svfGain) * _stateLeftBand) - _stateLeftLow) * svfScale;
                    double bandLeft = (svfGain * highLeft) + _stateLeftBand;
                    _stateLeftLow = (svfGain * bandLeft * 2.0) + _stateLeftLow;
                    _stateLeftBand = (svfGain * highLeft) + bandLeft;
                    double highRight = (sumRight - ((svfDamping + svfGain) * _stateRightBand) - _stateRightLow) * svfScale;
                    double bandRight = (svfGain * highRight) + _stateRightBand;
                    _stateRightLow = (svfGain * bandRight * 2.0) + _stateRightLow;
                    _stateRightBand = (svfGain * highRight) + bandRight;
                    filteredLeft = isBandPass ? bandLeft : highLeft;
                    filteredRight = isBandPass ? bandRight : highRight;
                }

                if (subLevel > 0.0)
                {
                    _subPhase += subIncrement;
                    if (_subPhase >= 1.0)
                    {
                        _subPhase -= 1.0;
                    }

                    double subSample = SineTable.Lookup(_subPhase);
                    if (isSubSquare)
                    {
                        subSample = AudioMath.FastTanh(subSample * 6.0) * 0.6;
                    }

                    subSample *= subLevel;
                    filteredLeft += subSample;
                    filteredRight += subSample;
                }

                gain += step;
                left[position] += filteredLeft * gain * panLeft;
                right[position] += filteredRight * gain * panRight;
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

        // Sehr kleine Werte in den Filtern enden als Null (sonst rechnet die CPU langsam weiter).
        if (Math.Abs(_stateLeftLow) < 1e-18)
        {
            _stateLeftLow = 0.0;
        }

        if (Math.Abs(_stateRightLow) < 1e-18)
        {
            _stateRightLow = 0.0;
        }

        return rendered;
    }
}
