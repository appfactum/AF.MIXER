using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>
/// Eine Stimme von AF Vector: wandert über die Karte und klingt nach den Quellen in ihrer Nähe. Alle 256 Samples bestimmt
/// sie ihren Ort und rechnet daraus neue Wellen, dazwischen wird übergeblendet. Modulation und Stimmung folgen alle
/// 32 Samples.
/// </summary>
public sealed class VectorVoice : PolyphonicVoice
{
    internal const int ChunkSize = 32;
    internal const int HopSize = 256;
    private const double StealFadeMilliseconds = 4.0;
    private const int ModSourceCount = (int)VectorModSource.Macro8 + 1;
    private const int DestinationCount = (int)VectorModDestination.FxReverb + 1;
    private const int GroupLimit = VectorParameters.SourceCount;

    private readonly VectorSynthesizer _owner;
    private readonly MonoEnvelope _amplitudeEnvelope = new();
    private readonly MonoEnvelope[] _modulationEnvelopes = [new(), new()];
    private readonly WaveLfoRuntime[] _lfos;
    private readonly WaveStepRuntime _steps = new();
    private readonly WaveFilterUnit _filter = new();
    private readonly VectorFilter _cleanFilter = new();
    private readonly double[] _sources = new double[ModSourceCount];
    private readonly double[] _destinations = new double[DestinationCount];
    private readonly float[] _left = new float[ChunkSize];
    private readonly float[] _right = new float[ChunkSize];
    private readonly float[] _weights = new float[VectorParameters.SourceCount];
    private readonly VectorShare[] _shares = new VectorShare[VectorParameters.SourceCount * 2];
    private readonly VectorShare[] _previousShares = new VectorShare[VectorParameters.SourceCount * 2];
    private readonly VectorSequenceState[] _sequences = new VectorSequenceState[VectorParameters.SourceCount];
    private readonly Tone[] _tones = [.. Enumerable.Range(0, GroupLimit).Select(_ => new Tone())];
    private readonly double[] _recordingPlaces = new double[VectorParameters.SourceCount];
    private readonly float[] _recordingGains = new float[VectorParameters.SourceCount];
    private readonly float[] _recordingTargets = new float[VectorParameters.SourceCount];
    private readonly float[] _stageStrengths = new float[VectorSynthesizer.StageHarmonics];
    private double _sampleRate = 48_000.0;
    private int _configuredVersion = -1;
    private int _preparedVersion = -1;
    private int _chunkIndex;
    private int _hopRemaining;
    private int _previousShareCount = -1;
    private int _previousLimitKey;
    private double _note = 60.0;
    private double _currentNote = 60.0;
    private double _playedPitch = 60.0;
    private double _glideCoefficient = 1.0;
    private bool _hasPlayed;
    private int _playingNote = -1;
    private double _velocity = 0.8;
    private double _velocityGain = 1.0;
    private double _randomPerNote;
    private double _centsOffset;
    private double _pan;
    private double _unisonGain = 1.0;
    private double _unisonPlace;
    private uint _seed;
    private double _elapsedSeconds;
    private double _pathSeconds;
    private double _heldPathSeconds;
    private double _orbitTurns;
    private long _gridStep;
    private double _cutoff = 1_000.0;
    private bool _hasCutoff;
    private float _previousGain;
    private float _previousLeftPan;
    private float _previousRightPan;
    private float _previousSend;
    private float _noiseGain;
    private float _noiseTarget;
    private float _noiseColor;
    private uint _noiseState = 1;
    private float _noiseLeft1;
    private float _noiseLeft2;
    private float _noiseRight1;
    private float _noiseRight2;
    private float _noiseLeftLow;
    private float _noiseRightLow;
    private float _placeFilter;
    private float _placePan;
    private float _placeSpace;
    private float _smoothFilter;
    private float _smoothPan;
    private float _smoothSpace;
    private bool _isSounding;
    private VectorPoint? _auditionPlace;
    private int _fadeLength = 192;
    private int _fadeRemaining;
    private bool _hasPendingNote;
    private bool _isPendingReleased;
    private int _pendingNote;
    private float _pendingVelocity;

    internal VectorVoice(VectorSynthesizer owner, int index)
    {
        _owner = owner;
        Index = index;
        _lfos = [.. Enumerable.Range(0, VectorParameters.LfoCount).Select(lfo => new WaveLfoRuntime(0x6B3D_0000u + ((uint)index * 31u) + (uint)lfo))];
    }

    /// <summary>Platz der Stimme im Instrument.</summary>
    public int Index { get; }

    /// <inheritdoc />
    public override bool IsActive => _isSounding || _hasPendingNote;

    /// <inheritdoc />
    public override bool IsReleasing => !_hasPendingNote && _amplitudeEnvelope.IsReleasing;

    /// <summary>Aktuelle Tonhöhe als MIDI-Note (mit Glide).</summary>
    public double CurrentNote => _currentNote;

    /// <summary>Ort der Stimme links … rechts 0 … 1.</summary>
    public double PlaceX { get; private set; } = 0.5;

    /// <summary>Ort der Stimme oben … unten 0 … 1.</summary>
    public double PlaceY { get; private set; } = 0.5;

    /// <summary>Anteile der Quellen an dieser Stimme.</summary>
    internal ReadOnlySpan<float> Weights => _weights;

    /// <summary>Stärke der Obertöne (für die Bühne).</summary>
    internal ReadOnlySpan<float> StageStrengths => _stageStrengths;

    /// <summary>Hörbarkeit der Stimme 0 … 1 (für die Bühne).</summary>
    internal double StageLevel => _isSounding ? _amplitudeEnvelope.CurrentLevel * _velocityGain : 0.0;

    internal double Modulation(VectorModDestination destination) => _destinations[(int)destination];

    internal double SourceValue(VectorModSource source) => _sources[(int)source];

    /// <summary>Laufender Schritt des eigenen Schritt-Modulators.</summary>
    internal int StepIndex => _steps.Step;

    /// <summary>Laufender Schritt der Wellenfolge einer Quelle.</summary>
    internal int SequenceStep(int sourceIndex) => _sequences[sourceIndex].Index;

    /// <inheritdoc />
    public override void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _amplitudeEnvelope.Prepare(sampleRate);
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Prepare(sampleRate);
        }

        _filter.Prepare(sampleRate);
        _cleanFilter.Prepare(sampleRate);
        _fadeLength = Math.Max(1, (int)(StealFadeMilliseconds * 0.001 * sampleRate));
        _configuredVersion = -1;
        Silence();
    }

    /// <inheritdoc />
    public override void Start(int noteNumber, float velocity, bool isStolen)
    {
        bool isMono = _owner.Current.PlayMode != PolyphonicPlayMode.Poly;
        if (isStolen && (_hasPendingNote || (_isSounding && !isMono)))
        {
            // Eine Note übernimmt die klingende Stimme: erst kurz ausblenden, dann neu beginnen.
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

        begin(noteNumber, velocity, keepsRinging: _isSounding);
    }

    /// <inheritdoc />
    public override void ChangeNote(int noteNumber, float velocity)
    {
        _playingNote = noteNumber;
        _note = noteNumber;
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
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.ReleaseNote();
        }
    }

    /// <inheritdoc />
    public override void Silence()
    {
        quiet();
        _hasPendingNote = false;
        _isPendingReleased = false;
        _fadeRemaining = 0;
        _playingNote = -1;
        _hasPlayed = false;
        Array.Clear(_destinations);
    }

    /// <inheritdoc />
    public override void RenderAdding(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        int done = 0;
        _chunkIndex = 0;
        while (done < frameCount && IsActive)
        {
            int count = Math.Min(ChunkSize, frameCount - done);
            if (_hasPendingNote)
            {
                if (_fadeRemaining <= 0 || !_isSounding)
                {
                    beginPendingNote();
                }
                else
                {
                    count = Math.Min(count, _fadeRemaining);
                }
            }

            count = _hopRemaining > 0 ? Math.Min(count, _hopRemaining) : count;
            renderChunk(done, leftChannel.Slice(done, count), rightChannel.Slice(done, count));
            done += count;
            _chunkIndex = done / ChunkSize;
        }
    }

    // Unabhängige Zufallswerte −1 … +1 aus einem Startwert.
    internal static double RandomOf(uint seed, uint index)
    {
        uint value = seed + (index * 0x9E37_79B9u);
        value = (value ^ (value >> 16)) * 0x85EB_CA6Bu;
        value = (value ^ (value >> 13)) * 0xC2B2_AE35u;
        value ^= value >> 16;
        return (value * (2.0 / uint.MaxValue)) - 1.0;
    }

    private void quiet()
    {
        _amplitudeEnvelope.Reset();
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Reset();
        }

        foreach (Tone tone in _tones)
        {
            tone.IsSilent = true;
        }

        _filter.Reset();
        _cleanFilter.Reset();
        _hasCutoff = false;
        _previousGain = 0f;
        _noiseGain = 0f;
        _noiseTarget = 0f;
        Array.Clear(_recordingGains);
        Array.Clear(_recordingTargets);
        _isSounding = false;
        _hopRemaining = 0;
        _previousShareCount = -1;
    }

    private void beginPendingNote()
    {
        quiet();
        _hasPendingNote = false;
        begin(_pendingNote, _pendingVelocity, keepsRinging: false);
        if (_isPendingReleased)
        {
            _isPendingReleased = false;
            Release();
        }
    }

    private void begin(int noteNumber, float velocity, bool keepsRinging)
    {
        VectorParameters parameters = _owner.Current;
        if (!keepsRinging)
        {
            quiet();
        }

        bool glides = parameters.GlideMilliseconds > 0.0 && (_hasPlayed || !double.IsNaN(_owner.LastNote)) && (!parameters.IsGlideLegatoOnly || _owner.IsAnyKeyHeld);
        if (glides && !keepsRinging && !double.IsNaN(_owner.LastNote))
        {
            _currentNote = _owner.LastNote;
        }
        else if (!glides)
        {
            _currentNote = noteNumber;
        }

        _hasPlayed = true;
        _playingNote = noteNumber;
        _note = noteNumber;
        _velocity = Math.Clamp(velocity, 0f, 1f);
        _velocityGain = 1.0 - parameters.VelocityToAmplitude + (parameters.VelocityToAmplitude * _velocity * _velocity);

        // Zufall des Anschlags: hängt nur von Note und Stelle im Lied ab, damit Wiedergabe und Export gleich klingen.
        _seed = _owner.NoteSeed(noteNumber, UnisonIndex);
        _randomPerNote = RandomOf(_seed, 1u);
        _centsOffset = RandomOf(_seed, 2u) * 6.0 * parameters.Drift;
        if (UnisonCount > 1)
        {
            double side = ((2.0 * UnisonIndex) / (UnisonCount - 1)) - 1.0;
            _centsOffset += side * parameters.UnisonCents;
            _pan = side * 0.8 * parameters.Width;
            _unisonGain = 1.0 / Math.Sqrt(UnisonCount);
            _unisonPlace = (double)UnisonIndex / UnisonCount;
        }
        else
        {
            _pan = 0.0;
            _unisonGain = 1.0;
            _unisonPlace = 0.0;
        }

        configure(parameters);
        for (int index = 0; index < _lfos.Length; index++)
        {
            WaveLfoSettings lfo = parameters.Lfos[index];
            if (lfo.IsPerVoice && lfo.IsRetriggered)
            {
                _lfos[index].Restart(lfo.Phase);
            }
        }

        _auditionPlace = _owner.AuditionPlace;
        _steps.Restart();
        _elapsedSeconds = 0.0;
        _pathSeconds = 0.0;
        _heldPathSeconds = 0.0;
        _orbitTurns = 0.0;
        _gridStep = 0;
        _noiseState = _seed | 1u;
        for (int index = 0; index < VectorParameters.SourceCount; index++)
        {
            VectorSourceSettings source = parameters.Sources[index];
            _sequences[index].Restart(source.Sequence, _seed + ((uint)index * 7_919u));
            _recordingPlaces[index] = parameters.Runtime?.Recordings[index] is { } recording ? startOf(source, recording) : 0.0;
        }

        if (!keepsRinging)
        {
            for (int index = 0; index < _tones.Length; index++)
            {
                double phase = (RandomOf(_seed, 10u + (uint)index) + 1.0) * 0.5;
                (_tones[index].PhaseLeft, _tones[index].PhaseRight) = (phase, phase);
            }
        }

        _amplitudeEnvelope.Trigger();
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Trigger();
        }

        _isSounding = true;
        _hopRemaining = 0;
        evaluateModulation(parameters, 0.0);
    }

    private static double startOf(VectorSourceSettings source, VectorRecording recording) => source.Position * 0.95 * (recording.Left.Length - 8);

    private void configure(VectorParameters parameters)
    {
        _configuredVersion = _owner.ParameterVersion;
        _amplitudeEnvelope.Configure(parameters.AmplitudeEnvelope, 1.0, releaseFollowsDecay: false);
        for (int index = 0; index < _modulationEnvelopes.Length; index++)
        {
            _modulationEnvelopes[index].Configure(parameters.ModulationEnvelopes[index], 1.0, releaseFollowsDecay: false);
        }

        _glideCoefficient = parameters.GlideMilliseconds <= 0.0
            ? 1.0
            : 1.0 - Math.Exp(-ChunkSize / (parameters.GlideMilliseconds * 0.001 * _sampleRate / 3.0));
    }

    private double modulated(VectorModDestination destination) => _destinations[(int)destination];

    private void evaluateModulation(VectorParameters parameters, double seconds)
    {
        double[] sources = _sources;
        for (int index = 0; index < _lfos.Length; index++)
        {
            WaveLfoSettings lfo = parameters.Lfos[index];
            sources[(int)VectorModSource.Lfo1 + index] = lfo.IsPerVoice
                ? _lfos[index].Advance(lfo, VectorSynthesizer.LfoRate(lfo, _owner.Tempo, modulated(VectorModDestination.Lfo1Rate + index)), seconds)
                : _owner.GlobalLfo(index, _chunkIndex);
        }

        int[] activeSlots = parameters.Runtime?.ActiveSlots ?? [];
        if (activeSlots.Length == 0)
        {
            Array.Clear(_destinations);
            return;
        }

        sources[(int)VectorModSource.Envelope1] = _modulationEnvelopes[0].CurrentLevel;
        sources[(int)VectorModSource.Envelope2] = _modulationEnvelopes[1].CurrentLevel;
        sources[(int)VectorModSource.AmplitudeEnvelope] = _amplitudeEnvelope.CurrentLevel;
        WaveStepModulatorSettings steps = parameters.Steps;
        sources[(int)VectorModSource.Steps] = steps.IsPerVoice
            ? _steps.Advance(steps, _owner.Tempo / (60.0 * WaveSync.Beats(steps.Division)), seconds)
            : _owner.GlobalStep(_chunkIndex);
        sources[(int)VectorModSource.PlaceX] = (PlaceX * 2.0) - 1.0;
        sources[(int)VectorModSource.PlaceY] = (PlaceY * 2.0) - 1.0;
        for (int index = 0; index < _weights.Length; index++)
        {
            sources[(int)VectorModSource.Near1 + index] = _weights[index];
        }

        sources[(int)VectorModSource.Velocity] = _velocity;
        sources[(int)VectorModSource.KeyTrack] = Math.Clamp((_currentNote - 60.0) / 24.0, -1.0, 1.0);
        sources[(int)VectorModSource.Aftertouch] = _owner.PressureOf(this);
        sources[(int)VectorModSource.ModWheel] = _owner.ModulationWheel;
        sources[(int)VectorModSource.PitchBend] = _owner.GlobalBend;
        sources[(int)VectorModSource.Breath] = _owner.Breath;
        sources[(int)VectorModSource.Slide] = _owner.SlideOf(this);
        sources[(int)VectorModSource.RandomPerNote] = _randomPerNote;
        sources[(int)VectorModSource.PadX] = parameters.PadX;
        sources[(int)VectorModSource.PadY] = parameters.PadY;
        sources[(int)VectorModSource.PadZ] = parameters.PadZ;
        for (int macro = 0; macro < VectorParameters.MacroCount; macro++)
        {
            sources[(int)VectorModSource.Macro1 + macro] = parameters.MacroValues[macro];
        }

        Array.Clear(_destinations);
        foreach (int slotIndex in activeSlots)
        {
            VectorModulationSlot slot = parameters.Matrix[slotIndex];
            double value = sources[(int)slot.Source] * slot.Amount;
            _destinations[(int)slot.Destination] += slot.Via == VectorModSource.None ? value : value * sources[(int)slot.Via];
        }
    }

    private void renderChunk(int offset, Span<float> leftOutput, Span<float> rightOutput)
    {
        VectorParameters parameters = _owner.Current;
        VectorRuntime runtime = parameters.Runtime!;
        if (_configuredVersion != _owner.ParameterVersion)
        {
            configure(parameters);
        }

        int count = leftOutput.Length;
        double seconds = count / _sampleRate;
        _currentNote += (_note - _currentNote) * _glideCoefficient;
        for (int index = 0; index < _modulationEnvelopes.Length; index++)
        {
            for (int frame = 0; frame < count; frame++)
            {
                _modulationEnvelopes[index].NextSample();
            }
        }

        evaluateModulation(parameters, seconds);
        double vibrato = parameters.ModWheelVibrato <= 0.0 ? 0.0 : _owner.ModulationWheel * parameters.ModWheelVibrato * _sources[(int)VectorModSource.Lfo3];
        double sway = parameters.Drift <= 0.0 ? 0.0 : Math.Sin((_elapsedSeconds * (1.7 + _randomPerNote)) + (_randomPerNote * 9.0)) * 3.0 * parameters.Drift;
        _playedPitch = _currentNote + _owner.PitchBendSemitones(this) + vibrato + (modulated(VectorModDestination.Pitch) * 24.0) + ((_centsOffset + sway) / 100.0);

        if (_hopRemaining <= 0)
        {
            travel(parameters, runtime, offset / _sampleRate);
            rebuild(parameters, runtime);
            _hopRemaining = HopSize;
        }

        float fade = 1f - ((float)_hopRemaining / HopSize);
        Span<float> left = _left.AsSpan(0, count);
        Span<float> right = _right.AsSpan(0, count);
        left.Clear();
        right.Clear();
        double spreadCents = parameters.Width * 3.5;
        for (int group = 0; group < runtime.GroupPitches.Length; group++)
        {
            double frequency = Math.Clamp(AudioMath.NoteNumberToFrequency(_playedPitch + runtime.GroupPitches[group]), 4.0, _sampleRate * 0.45);
            _tones[group].Render(left, right, frequency / _sampleRate, spreadCents, fade, 1f / HopSize);
        }

        if (runtime.HasNoise)
        {
            renderNoise(left, right, fade);
        }

        if (runtime.HasRecordings)
        {
            renderRecordings(parameters, runtime, left, right, fade);
        }

        _hopRemaining -= count;
        _elapsedSeconds += seconds;
        double speed = AudioMath.FastExp2((parameters.SpeedOffset * 2.0) + (modulated(VectorModDestination.PathSpeed) * 4.0));
        _pathSeconds += seconds * speed;
        _orbitTurns += seconds * parameters.Orbit.RateHz * AudioMath.FastExp2((parameters.SpeedOffset * 2.0) + (modulated(VectorModDestination.OrbitSpeed) * 4.0));
        applyFilter(parameters, runtime, left, right);
        applyAmplifier(parameters, runtime, offset, left, right, leftOutput, rightOutput);
        if (!_amplitudeEnvelope.IsActive)
        {
            quiet();
        }
    }

    // Bestimmt den Ort auf der Karte: Mitte, Weg, Umlauf, Spielweise und Modulation.
    private void travel(VectorParameters parameters, VectorRuntime runtime, double secondsIntoBlock)
    {
        VectorPathSettings path = parameters.Path;
        double pathSeconds;
        double orbitTurns = _orbitTurns;
        double grid = path.TimeGrid == VectorTimeGrid.Off ? 0.0 : VectorSynthesizer.GridBeats(path.TimeGrid) * 60.0 / _owner.Tempo;
        if (path.Scope == VectorPathScope.Note)
        {
            if (grid > 0.0)
            {
                long step = (long)Math.Floor((_elapsedSeconds / grid) + 1e-3);
                if (step != _gridStep)
                {
                    _gridStep = step;
                    _heldPathSeconds = _pathSeconds;
                }

                pathSeconds = _heldPathSeconds;
            }
            else
            {
                pathSeconds = _pathSeconds;
            }
        }
        else
        {
            double clock = _owner.PathClock(path.Scope) + secondsIntoBlock;
            clock = grid > 0.0 ? Math.Floor((clock / grid) + 1e-3) * grid : clock;
            double speed = Math.Pow(4.0, parameters.SpeedOffset);
            pathSeconds = clock * speed;
            orbitTurns = clock * speed * parameters.Orbit.RateHz;
        }

        double duration = path.IsTempoSynced ? path.DurationBars * 240.0 / _owner.Tempo : path.DurationSeconds;
        double progress = pathSeconds / Math.Max(0.01, duration) * runtime.Segments;
        if (path.Scope == VectorPathScope.Note)
        {
            double share = _playingNote * 0.381_966;
            progress += path.Spread * (share - Math.Floor(share)) * runtime.Segments;
        }

        progress += parameters.Scatter * _unisonPlace * runtime.Segments;
        VectorPoint onPath = VectorMap.Along(runtime.Points, progress, path.End, path.LoopStart, path.Smoothness);
        double size = Math.Clamp(parameters.Orbit.Size + modulated(VectorModDestination.OrbitSize), 0.0, 1.0);
        VectorPoint orbit = VectorMap.OrbitAt(parameters.Orbit.Shape, size, orbitTurns + _unisonPlace + (_playingNote * 0.1), parameters.Orbit.Oval, parameters.Orbit.Rotation);
        double depth = Math.Clamp(parameters.Depth + modulated(VectorModDestination.Depth), 0.0, 1.0);
        double x = parameters.CenterX + ((onPath.X - 0.5) * depth) + orbit.X + (parameters.KeyToX * (_currentNote - 60.0) / 48.0) + modulated(VectorModDestination.PlaceX);
        double y = parameters.CenterY + ((onPath.Y - 0.5) * depth) + orbit.Y - (parameters.VelocityToY * (_velocity - 0.5)) + modulated(VectorModDestination.PlaceY);
        if (parameters.Drift > 0.0)
        {
            x += RandomOf(_seed, 4u) * 0.02 * parameters.Drift;
            y += RandomOf(_seed, 5u) * 0.06 * parameters.Drift;
        }

        if (UnisonCount > 1 && path.Shape == VectorPathShape.Still)
        {
            (double sine, double cosine) = Math.SinCos(Math.Tau * _unisonPlace);
            x += cosine * parameters.Scatter * 0.12;
            y += sine * parameters.Scatter * 0.3;
        }

        if (_auditionPlace is not null)
        {
            // Klick auf die Karte: Die Note bleibt unter dem Mauszeiger, solange er gedrückt ist.
            _auditionPlace = _owner.AuditionPlace ?? _auditionPlace;
            (x, y) = (_auditionPlace.Value.X, _auditionPlace.Value.Y);
        }

        x = Math.Clamp(x, 0.0, 1.0);
        y = Math.Clamp(y, 0.0, 1.0);
        double sharpness = Math.Clamp(parameters.Sharpness + modulated(VectorModDestination.Sharpness), 0.0, 1.0);
        VectorMap.Weights(parameters.Sources, x, y, sharpness, _weights);
        if (path.SnapsToSources && _auditionPlace is null)
        {
            int nearest = 0;
            for (int index = 1; index < _weights.Length; index++)
            {
                nearest = _weights[index] > _weights[nearest] ? index : nearest;
            }

            (x, y) = (parameters.Sources[nearest].X, parameters.Sources[nearest].Y);
            VectorMap.Weights(parameters.Sources, x, y, sharpness, _weights);
        }

        (PlaceX, PlaceY) = (x, y);
    }

    // Rechnet aus den Anteilen die Wellen des nächsten Abschnitts.
    private void rebuild(VectorParameters parameters, VectorRuntime runtime)
    {
        bool isFirst = _previousShareCount < 0;
        int shareCount = 0;
        float noise = 0f;
        float noisePower = 0f;
        double color = 0.0;
        double filterOffset = 0.0;
        double pan = 0.0;
        double space = 0.0;
        Span<float> groupWeights = stackalloc float[GroupLimit];
        Span<float> groupLevels = stackalloc float[GroupLimit];
        groupWeights.Clear();
        groupLevels.Clear();
        double allWaves = modulated(VectorModDestination.WavePosition);
        for (int index = 0; index < VectorParameters.SourceCount; index++)
        {
            float weight = _weights[index];
            VectorSourceSettings source = parameters.Sources[index];
            _recordingTargets[index] = 0f;
            uint sequenceSeed = _seed + ((uint)index * 7_919u);
            float turn = 1f;
            if (source.Sequence.Mode != VectorSequenceMode.Off && source.IsSpectral && source.IsEnabled)
            {
                turn = _sequences[index].Advance(source.Sequence, _elapsedSeconds, WaveSync.Beats(source.Sequence.Division) * 60.0 / _owner.Tempo, sequenceSeed);
            }

            if (weight <= 0f)
            {
                continue;
            }

            filterOffset += weight * source.FilterOffset;
            pan += weight * source.Pan;
            space += weight * source.Space;
            double level = Math.Clamp(source.Level + modulated(VectorModDestination.Level1 + index), 0.0, 1.5) * (1.0 - (source.VelocityToLevel * (1.0 - _velocity)));
            double position = Math.Clamp(source.Position + allWaves + modulated(VectorModDestination.Wave1 + index), 0.0, 1.0);
            switch (source.Kind)
            {
                case VectorSourceKind.Noise:
                    noise += weight;
                    noisePower += weight * (float)level;
                    color += weight * position;
                    break;
                case VectorSourceKind.Recording:
                    if (runtime.Recordings[index] is { } recording)
                    {
                        _recordingTargets[index] = MathF.Sqrt(weight) * (float)level * recording.Gain;
                    }

                    break;
                default:
                    int group = runtime.GroupOf[index];
                    if (group < 0 || runtime.Waves[index] is not { } wave)
                    {
                        break;
                    }

                    float loudness = weight * (float)level;
                    groupWeights[group] += weight;
                    groupLevels[group] += loudness;
                    VectorSequenceState sequence = _sequences[index];
                    if (source.Sequence.Mode == VectorSequenceMode.Off)
                    {
                        addShare(ref shareCount, wave, position, loudness, source.Phase, group);
                    }
                    else if (runtime.StepWaves[index] is { Length: > 0 } waves)
                    {
                        addShare(ref shareCount, waves[Math.Min(sequence.Index, waves.Length - 1)], position, loudness * turn, source.Phase, group);
                        addShare(ref shareCount, waves[Math.Min(sequence.PreviousIndex, waves.Length - 1)], position, loudness * (1f - turn), source.Phase, group);
                    }
                    else
                    {
                        double shift = position - source.Position;
                        addShare(ref shareCount, wave, Math.Clamp(sequence.Value + shift, 0.0, 1.0), loudness * turn, source.Phase, group);
                        addShare(ref shareCount, wave, Math.Clamp(sequence.PreviousValue + shift, 0.0, 1.0), loudness * (1f - turn), source.Phase, group);
                    }

                    break;
            }
        }

        _placeFilter = (float)filterOffset;
        _placePan = (float)pan;
        _placeSpace = (float)Math.Clamp(space + modulated(VectorModDestination.Space), 0.0, 1.0);
        _noiseGain = isFirst ? 0f : _noiseTarget;
        _noiseTarget = noise <= 0f ? 0f : MathF.Sqrt(noise) * (noisePower / noise);
        _noiseColor = noise <= 0f ? _noiseColor : (float)(color / noise);
        if (isFirst)
        {
            (_smoothFilter, _smoothPan, _smoothSpace) = (_placeFilter, _placePan, _placeSpace);
            _noiseGain = _noiseTarget;
            _recordingTargets.CopyTo(_recordingGains, 0);
        }

        double highest = AudioMath.NoteNumberToFrequency(_playedPitch);
        int limitKey = (int)Math.Min(4_096.0, _sampleRate * 0.45 / (highest * 1.01));
        bool isUnchanged = !isFirst && _preparedVersion == _owner.ParameterVersion && limitKey == _previousLimitKey && isSameAsBefore(shareCount);
        _previousLimitKey = limitKey;
        _preparedVersion = _owner.ParameterVersion;
        if (isUnchanged)
        {
            foreach (Tone tone in _tones)
            {
                tone.Hold();
            }

            return;
        }

        _shares.AsSpan(0, shareCount).CopyTo(_previousShares);
        _previousShareCount = shareCount;
        VectorSpectrumEngine engine = _owner.Spectra;
        Array.Clear(_stageStrengths);
        for (int group = 0; group < _tones.Length; group++)
        {
            Tone tone = _tones[group];
            if (group >= runtime.GroupPitches.Length)
            {
                tone.IsSilent = true;
                continue;
            }

            float gain = groupWeights[group] <= 0f ? 0f : MathF.Sqrt(groupWeights[group]) * (groupLevels[group] / groupWeights[group]);
            if (gain <= 0f && tone.IsSilent)
            {
                continue;
            }

            double ratio = Math.Pow(2.0, runtime.GroupPitches[group] / 12.0);
            int limit = Math.Max(1, (int)(_sampleRate * 0.45 / (highest * ratio * 1.01)));
            tone.Swap(isFirst);
            tone.Length = engine.Build(_shares.AsSpan(0, shareCount), group, parameters.Blend, limit, gain, tone.Current);
            tone.FinishSwap(gain, isFirst);
            if (gain > 0f && UnisonIndex == 0)
            {
                ReadOnlySpan<float> strengths = engine.Strengths;
                int seen = Math.Min(strengths.Length - 1, (int)(_stageStrengths.Length / ratio) + 1);
                for (int harmonic = 1; harmonic <= seen; harmonic++)
                {
                    int place = (int)Math.Round(harmonic * ratio) - 1;
                    if (place >= 0 && place < _stageStrengths.Length)
                    {
                        _stageStrengths[place] = MathF.Max(_stageStrengths[place], strengths[harmonic] * gain);
                    }
                }
            }
        }
    }

    private void addShare(ref int count, VectorWave wave, double position, float weight, double phase, int group)
    {
        if (weight > 0f && count < _shares.Length)
        {
            _shares[count++] = new VectorShare { Wave = wave, Position = position, Weight = weight, Phase = phase, Group = group };
        }
    }

    private bool isSameAsBefore(int count)
    {
        if (count != _previousShareCount)
        {
            return false;
        }

        for (int index = 0; index < count; index++)
        {
            ref VectorShare now = ref _shares[index];
            ref VectorShare before = ref _previousShares[index];
            if (!ReferenceEquals(now.Wave, before.Wave) || Math.Abs(now.Position - before.Position) > 1e-4 || MathF.Abs(now.Weight - before.Weight) > 5e-4f || now.Phase != before.Phase || now.Group != before.Group)
            {
                return false;
            }
        }

        return true;
    }

    // Rauschen: zwei Tiefpässe je Kanal, bei hellen Farben zusätzlich ein Hochpass; der Pegel bleibt gleich.
    private void renderNoise(Span<float> left, Span<float> right, float fade)
    {
        float cutoff = 180f * MathF.Pow(2f, _noiseColor * 6.6f);
        float nyquist = (float)_sampleRate * 0.5f;
        float low = 1f - MathF.Exp(-MathF.Tau * MathF.Min(cutoff, nyquist * 0.9f) / (float)_sampleRate);
        float high = 1f - MathF.Exp(-MathF.Tau * MathF.Min(cutoff * 0.3f, nyquist * 0.5f) / (float)_sampleRate);
        float bright = Math.Clamp((_noiseColor - 0.45f) * 4f, 0f, 1f);
        float scale = 1.21f / MathF.Sqrt(Math.Clamp(1.25f * cutoff / nyquist, 0.004f, 1f));
        uint state = _noiseState;
        float step = 1f / HopSize;
        for (int frame = 0; frame < left.Length; frame++)
        {
            state = (state * 1_664_525u) + 1_013_904_223u;
            float first = ((int)state) * (1f / 2_147_483_648f);
            state = (state * 1_664_525u) + 1_013_904_223u;
            float second = ((int)state) * (1f / 2_147_483_648f);
            _noiseLeft1 += low * (first - _noiseLeft1);
            _noiseLeft2 += low * (_noiseLeft1 - _noiseLeft2);
            _noiseRight1 += low * (second - _noiseRight1);
            _noiseRight2 += low * (_noiseRight1 - _noiseRight2);
            _noiseLeftLow += high * (_noiseLeft2 - _noiseLeftLow);
            _noiseRightLow += high * (_noiseRight2 - _noiseRightLow);
            float gain = (_noiseGain + ((_noiseTarget - _noiseGain) * (fade + (frame * step)))) * scale;
            left[frame] += (_noiseLeft2 - (_noiseLeftLow * bright)) * gain;
            right[frame] += (_noiseRight2 - (_noiseRightLow * bright)) * gain;
        }

        _noiseState = state;
    }

    private void renderRecordings(VectorParameters parameters, VectorRuntime runtime, Span<float> left, Span<float> right, float fade)
    {
        for (int index = 0; index < VectorParameters.SourceCount; index++)
        {
            if (runtime.Recordings[index] is not { } recording)
            {
                continue;
            }

            VectorSourceSettings source = parameters.Sources[index];
            double pitch = source.PitchSemitones + (source.FineCents / 100.0) + (source.IsTonal ? _playedPitch - source.RootNote : 0.0);
            double rate = Math.Clamp(recording.SampleRate / _sampleRate * Math.Pow(2.0, pitch / 12.0), 0.001, 32.0);
            double end = recording.Left.Length - 4;
            double begin = Math.Min(startOf(source, recording), end - 32.0);
            double span = end - begin;
            double overlap = Math.Min(recording.SampleRate * 0.08, span * 0.25);
            double place = _recordingPlaces[index];
            float from = _recordingGains[index];
            float to = _recordingTargets[index];
            if (from <= 0f && to <= 0f)
            {
                // Ungehört läuft die Aufnahme weiter, damit sie beim Näherkommen nicht von vorn beginnt.
                place += rate * left.Length;
                _recordingPlaces[index] = place < end ? place : begin + overlap + ((place - end) % Math.Max(1.0, span - overlap));
                continue;
            }

            for (int frame = 0; frame < left.Length; frame++)
            {
                if (place >= end || place < 0.0)
                {
                    place = begin + overlap;
                }

                float gain = from + ((to - from) * (fade + ((float)frame / HopSize)));
                float leftValue = read(recording.Left, place);
                float rightValue = read(recording.Right, place);
                double rest = end - place;
                if (rest < overlap)
                {
                    // Nahtlose Schleife: Das Ende blendet in das Stück vor dem Einstieg über.
                    float part = (float)(rest / overlap);
                    double partner = begin + overlap - rest;
                    (float sine, float cosine) = MathF.SinCos(part * MathF.PI * 0.5f);
                    leftValue = (leftValue * sine) + (read(recording.Left, partner) * cosine);
                    rightValue = (rightValue * sine) + (read(recording.Right, partner) * cosine);
                }

                left[frame] += leftValue * gain;
                right[frame] += rightValue * gain;
                place += rate;
            }

            _recordingPlaces[index] = place;
            if (_hopRemaining - left.Length <= 0)
            {
                _recordingGains[index] = to;
            }
        }
    }

    private static float read(float[] samples, double place)
    {
        int whole = (int)place;
        float part = (float)(place - whole);
        float before = samples[Math.Max(0, whole - 1)];
        float from = samples[whole];
        float to = samples[whole + 1];
        float after = samples[whole + 2];
        return hermite(before, from, to, after, part);
    }

    private static float hermite(float before, float from, float to, float after, float part)
    {
        float slope = 0.5f * (to - before);
        float bend = before - (2.5f * from) + (2f * to) - (0.5f * after);
        float twist = (0.5f * (after - before)) + (1.5f * (from - to));
        return (((((twist * part) + bend) * part) + slope) * part) + from;
    }

    private void applyFilter(VectorParameters parameters, VectorRuntime runtime, Span<float> left, Span<float> right)
    {
        WaveFilterSettings settings = parameters.Filter;
        if (!settings.IsEnabled && !runtime.HasFilterOffsets)
        {
            return;
        }

        _smoothFilter += (_placeFilter - _smoothFilter) * 0.2f;
        double octaves = (_smoothFilter * 4.0) + (parameters.BrightnessOffset * 3.0) + (modulated(VectorModDestination.Cutoff) * 6.0);
        double resonance = 0.0;
        double drive = 1.0;
        double mix = 1.0;
        WaveFilterType type = WaveFilterType.Multimode;
        double morph = 0.0;
        if (settings.IsEnabled)
        {
            octaves += Math.Log2(settings.CutoffHz)
                + (settings.KeyTracking * (_currentNote - 60.0) / 12.0)
                + (settings.EnvelopeOctaves * _modulationEnvelopes[0].CurrentLevel)
                + (settings.VelocityOctaves * (_velocity - 0.5) * 2.0);
            resonance = Math.Clamp(settings.Resonance + modulated(VectorModDestination.Resonance), 0.0, 1.0);
            drive = Math.Clamp(settings.Drive * Math.Pow(2.0, 3.0 * modulated(VectorModDestination.FilterDrive)), 1.0, 16.0);
            type = settings.Type;
            mix = settings.Mix;
            morph = settings.Morph;
        }
        else
        {
            octaves += Math.Log2(16_000.0);
        }

        double cutoff = Math.Clamp(Math.Pow(2.0, octaves), 16.0, 20_000.0);
        double start = _hasCutoff ? _cutoff : cutoff;
        _cutoff = cutoff;
        _hasCutoff = true;
        if (type == WaveFilterType.Multimode && drive <= 1.0)
        {
            _cleanFilter.Process(left, right, start, cutoff, resonance, morph, mix);
        }
        else
        {
            _filter.Process(left, right, type, start, cutoff, resonance, drive, morph, mix);
        }
    }

    private void applyAmplifier(VectorParameters parameters, VectorRuntime runtime, int offset, ReadOnlySpan<float> left, ReadOnlySpan<float> right, Span<float> leftOutput, Span<float> rightOutput)
    {
        _smoothPan += (_placePan - _smoothPan) * 0.2f;
        _smoothSpace += (_placeSpace - _smoothSpace) * 0.2f;
        double pan = Math.Clamp(_pan + _smoothPan + modulated(VectorModDestination.Pan), -1.0, 1.0);
        double angle = (pan + 1.0) * Math.PI / 4.0;
        float leftPan = (float)(Math.Cos(angle) * Math.Sqrt(2.0));
        float rightPan = (float)(Math.Sin(angle) * Math.Sqrt(2.0));
        float target = (float)(_unisonGain * _velocityGain * Math.Max(0.0, 1.0 + modulated(VectorModDestination.Amplitude)));
        bool isFirst = _previousGain == 0f;
        float gain = isFirst ? target : _previousGain;
        float leftGain = isFirst ? leftPan : _previousLeftPan;
        float rightGain = isFirst ? rightPan : _previousRightPan;
        float send = isFirst ? _smoothSpace : _previousSend;
        float part = 1f / left.Length;
        float gainStep = (target - gain) * part;
        float leftStep = (leftPan - leftGain) * part;
        float rightStep = (rightPan - rightGain) * part;
        float sendStep = (_smoothSpace - send) * part;
        (_previousGain, _previousLeftPan, _previousRightPan, _previousSend) = (target, leftPan, rightPan, _smoothSpace);
        bool sends = runtime.HasSpace;
        Span<float> leftSend = sends ? _owner.LeftSend.AsSpan(offset, left.Length) : default;
        Span<float> rightSend = sends ? _owner.RightSend.AsSpan(offset, left.Length) : default;
        for (int frame = 0; frame < left.Length; frame++)
        {
            gain += gainStep;
            leftGain += leftStep;
            rightGain += rightStep;
            send += sendStep;
            float level = gain * (float)_amplitudeEnvelope.NextSample();
            if (_hasPendingNote)
            {
                level *= (float)_fadeRemaining / _fadeLength;
                _fadeRemaining = Math.Max(0, _fadeRemaining - 1);
            }

            float leftValue = left[frame] * level * leftGain;
            float rightValue = right[frame] * level * rightGain;
            leftOutput[frame] += leftValue;
            rightOutput[frame] += rightValue;
            if (sends)
            {
                leftSend[frame] += leftValue * send;
                rightSend[frame] += rightValue * send;
            }
        }
    }

    /// <summary>Eine Tonhöhengruppe: die Welle von eben, die Welle des nächsten Abschnitts und zwei Leseköpfe.</summary>
    private sealed class Tone
    {
        private float[] _previous = new float[VectorSpectrumEngine.MaximumTable + VectorSpectrumEngine.GuardSamples];
        private int _previousLength = 256;
        private bool _isHeld;

        /// <summary>Welle, in die übergeblendet wird.</summary>
        public float[] Current { get; private set; } = new float[VectorSpectrumEngine.MaximumTable + VectorSpectrumEngine.GuardSamples];

        /// <summary>Länge der neuen Welle.</summary>
        public int Length { get; set; } = 256;

        /// <summary>Beide Wellen sind still.</summary>
        public bool IsSilent { get; set; } = true;

        /// <summary>Phase links 0 … 1.</summary>
        public double PhaseLeft { get; set; }

        /// <summary>Phase rechts 0 … 1.</summary>
        public double PhaseRight { get; set; }

        /// <summary>Macht die laufende Welle zur vorigen; die neue wird danach geschrieben.</summary>
        public void Swap(bool isFirst)
        {
            (_previous, Current) = (Current, _previous);
            _previousLength = Length;
            if (IsSilent && !isFirst)
            {
                Array.Clear(_previous, 0, _previousLength + VectorSpectrumEngine.GuardSamples);
            }

            _isHeld = false;
        }

        /// <summary>Schließt den Wechsel ab; beim ersten Mal klingt sofort die neue Welle.</summary>
        public void FinishSwap(float gain, bool isFirst)
        {
            _isHeld = isFirst;
            IsSilent = gain <= 0f && (_wasSilent || isFirst);
            _wasSilent = gain <= 0f;
        }

        private bool _wasSilent = true;

        /// <summary>Die Welle bleibt, wie sie ist: kein Übergang nötig.</summary>
        public void Hold()
        {
            _isHeld = true;
            IsSilent |= _wasSilent;
        }

        /// <summary>Liest beide Wellen mit weichem Übergang; <paramref name="increment"/> in Perioden je Sample.</summary>
        public void Render(Span<float> left, Span<float> right, double increment, double spreadCents, float fade, float fadeStep)
        {
            if (IsSilent)
            {
                return;
            }

            double detune = Math.Pow(2.0, spreadCents / 2_400.0);
            double leftStep = increment / detune;
            double rightStep = increment * detune;
            double leftPhase = PhaseLeft;
            double rightPhase = PhaseRight;
            float[] current = Current;
            float[] previous = _previous;
            int length = Length;
            int previousLength = _previousLength;
            for (int frame = 0; frame < left.Length; frame++)
            {
                float leftValue = readTable(current, length, leftPhase);
                float rightValue = readTable(current, length, rightPhase);
                if (!_isHeld)
                {
                    float before = readTable(previous, previousLength, leftPhase);
                    leftValue = before + ((leftValue - before) * fade);
                    before = readTable(previous, previousLength, rightPhase);
                    rightValue = before + ((rightValue - before) * fade);
                    fade += fadeStep;
                }

                left[frame] += leftValue;
                right[frame] += rightValue;
                leftPhase += leftStep;
                leftPhase -= (int)leftPhase;
                rightPhase += rightStep;
                rightPhase -= (int)rightPhase;
            }

            (PhaseLeft, PhaseRight) = (leftPhase, rightPhase);
        }

        private static float readTable(float[] table, int length, double phase)
        {
            float place = (float)(phase * length);
            int whole = Math.Min((int)place, length - 1);
            float part = place - whole;
            return hermite(table[whole], table[whole + 1], table[whole + 2], table[whole + 3], part);
        }
    }
}
