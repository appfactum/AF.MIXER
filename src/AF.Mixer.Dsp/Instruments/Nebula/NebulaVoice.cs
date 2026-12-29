using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>
/// Eine Stimme von AF Nebula: lässt für jede Wolke Körner beginnen, stimmt sie auf die Taste und hält ihre Summe gleich
/// laut. Modulation und Stimmung folgen alle 32 Samples; Körner beginnen auf das Sample genau.
/// </summary>
public sealed class NebulaVoice : PolyphonicVoice
{
    internal const int ChunkSize = 32;

    /// <summary>Höchste Zahl gleichzeitiger Körner einer Stimme.</summary>
    internal const int MaximumGrains = 192;

    private const int PeriodPiece = 16;
    private const double StealFadeMilliseconds = 4.0;
    private const int ModSourceCount = (int)NebulaModSource.Macro8 + 1;
    private const int DestinationCount = (int)NebulaModDestination.FxReverb + 1;

    private readonly NebulaSynthesizer _owner;
    private readonly MonoEnvelope _amplitudeEnvelope = new();
    private readonly MonoEnvelope[] _modulationEnvelopes = [new(), new()];
    private readonly WaveLfoRuntime[] _lfos;
    private readonly WaveStepRuntime _steps = new();
    private readonly WaveFilterUnit _filter = new();
    private readonly Vectors.VectorFilter _cleanFilter = new();
    private readonly double[] _sources = new double[ModSourceCount];
    private readonly double[] _destinations = new double[DestinationCount];
    private readonly float[] _left = new float[ChunkSize];
    private readonly float[] _right = new float[ChunkSize];
    private readonly float[] _mix = new float[ChunkSize * 2];
    private readonly CloudState[] _clouds = new CloudState[NebulaParameters.CloudCount];
    private readonly NebulaGrain[] _grains = new NebulaGrain[MaximumGrains];
    private int _grainCount;
    private double _sampleRate = 48_000.0;
    private int _configuredVersion = -1;
    private int _chunkIndex;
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
    private double _cutoff = 1_000.0;
    private bool _hasCutoff;
    private float _previousGain;
    private float _previousLeftPan;
    private float _previousRightPan;
    private bool _isSounding;
    private (float X, float Y)? _auditionPlace;
    private int _fadeLength = 192;
    private int _fadeRemaining;
    private bool _hasPendingNote;
    private bool _isPendingReleased;
    private int _pendingNote;
    private float _pendingVelocity;

    internal NebulaVoice(NebulaSynthesizer owner, int index)
    {
        _owner = owner;
        Index = index;
        _lfos = [.. Enumerable.Range(0, NebulaParameters.LfoCount).Select(lfo => new WaveLfoRuntime(0x7E1A_0000u + ((uint)index * 31u) + (uint)lfo))];
    }

    /// <summary>Platz der Stimme im Instrument.</summary>
    public int Index { get; }

    /// <inheritdoc />
    public override bool IsActive => _isSounding || _hasPendingNote;

    /// <inheritdoc />
    public override bool IsReleasing => !_hasPendingNote && _amplitudeEnvelope.IsReleasing;

    /// <summary>Aktuelle Tonhöhe als MIDI-Note (mit Glide).</summary>
    public double CurrentNote => _currentNote;

    /// <summary>Zahl der klingenden Körner.</summary>
    public int GrainCount => _grainCount;

    internal double Modulation(NebulaModDestination destination) => _destinations[(int)destination];

    internal double SourceValue(NebulaModSource source) => _sources[(int)source];

    /// <summary>Laufender Schritt des eigenen Schritt-Modulators.</summary>
    internal int StepIndex => _steps.Step;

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

        for (int index = 0; index < _grainCount; index++)
        {
            _grains[index].Data = null!;
        }

        _owner.ReleaseGrains(_grainCount);
        _grainCount = 0;
        _filter.Reset();
        _cleanFilter.Reset();
        _hasCutoff = false;
        _previousGain = 0f;
        _isSounding = false;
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
        NebulaParameters parameters = _owner.Current;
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
        _centsOffset = RandomOf(_seed, 2u) * 1.5;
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
        for (int index = 0; index < _clouds.Length; index++)
        {
            _clouds[index].Restart(_seed + ((uint)index * 7_919u), keepsRinging);
        }

        _amplitudeEnvelope.Trigger();
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Trigger();
        }

        _isSounding = true;
        evaluateModulation(parameters, 0.0);
    }

    private void configure(NebulaParameters parameters)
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

    private double modulated(NebulaModDestination destination) => _destinations[(int)destination];

    private void evaluateModulation(NebulaParameters parameters, double seconds)
    {
        double[] sources = _sources;
        for (int index = 0; index < _lfos.Length; index++)
        {
            WaveLfoSettings lfo = parameters.Lfos[index];
            sources[(int)NebulaModSource.Lfo1 + index] = lfo.IsPerVoice
                ? _lfos[index].Advance(lfo, NebulaSynthesizer.LfoRate(lfo, _owner.Tempo, modulated(NebulaModDestination.Lfo1Rate + index)), seconds)
                : _owner.GlobalLfo(index, _chunkIndex);
        }

        int[] activeSlots = parameters.Runtime?.ActiveSlots ?? [];
        if (activeSlots.Length == 0)
        {
            Array.Clear(_destinations);
            return;
        }

        sources[(int)NebulaModSource.Envelope1] = _modulationEnvelopes[0].CurrentLevel;
        sources[(int)NebulaModSource.Envelope2] = _modulationEnvelopes[1].CurrentLevel;
        sources[(int)NebulaModSource.AmplitudeEnvelope] = _amplitudeEnvelope.CurrentLevel;
        WaveStepModulatorSettings steps = parameters.Steps;
        sources[(int)NebulaModSource.Steps] = steps.IsPerVoice
            ? _steps.Advance(steps, _owner.Tempo / (60.0 * WaveSync.Beats(steps.Division)), seconds)
            : _owner.GlobalStep(_chunkIndex);
        sources[(int)NebulaModSource.Place] = (_clouds[0].Place * 2.0) - 1.0;
        sources[(int)NebulaModSource.LiveLevel] = _owner.LiveLevel;
        sources[(int)NebulaModSource.Velocity] = _velocity;
        sources[(int)NebulaModSource.KeyTrack] = Math.Clamp((_currentNote - 60.0) / 24.0, -1.0, 1.0);
        sources[(int)NebulaModSource.Aftertouch] = _owner.PressureOf(this);
        sources[(int)NebulaModSource.ModWheel] = _owner.ModulationWheel;
        sources[(int)NebulaModSource.PitchBend] = _owner.GlobalBend;
        sources[(int)NebulaModSource.Breath] = _owner.Breath;
        sources[(int)NebulaModSource.Slide] = _owner.SlideOf(this);
        sources[(int)NebulaModSource.RandomPerNote] = _randomPerNote;
        sources[(int)NebulaModSource.PadX] = parameters.PadX;
        sources[(int)NebulaModSource.PadY] = parameters.PadY;
        sources[(int)NebulaModSource.PadZ] = parameters.PadZ;
        for (int macro = 0; macro < NebulaParameters.MacroCount; macro++)
        {
            sources[(int)NebulaModSource.Macro1 + macro] = parameters.MacroValues[macro];
        }

        Array.Clear(_destinations);
        foreach (int slotIndex in activeSlots)
        {
            NebulaModulationSlot slot = parameters.Matrix[slotIndex];
            double value = sources[(int)slot.Source] * slot.Amount;
            _destinations[(int)slot.Destination] += slot.Via == NebulaModSource.None ? value : value * sources[(int)slot.Via];
        }
    }

    private void renderChunk(int offset, Span<float> leftOutput, Span<float> rightOutput)
    {
        NebulaParameters parameters = _owner.Current;
        NebulaRuntime runtime = parameters.Runtime!;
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
        double vibrato = parameters.ModWheelVibrato <= 0.0 ? 0.0 : _owner.ModulationWheel * parameters.ModWheelVibrato * _sources[(int)NebulaModSource.Lfo3];
        _playedPitch = _currentNote + _owner.PitchBendSemitones(this) + vibrato + (modulated(NebulaModDestination.Pitch) * 24.0) + (_centsOffset / 100.0);

        Span<float> left = _left.AsSpan(0, count);
        Span<float> right = _right.AsSpan(0, count);
        left.Clear();
        right.Clear();
        for (int index = 0; index < NebulaParameters.CloudCount; index++)
        {
            if (parameters.Clouds[index].IsEnabled)
            {
                renderCloud(parameters, runtime, index, offset, left, right);
            }
            else if (_grainCount > 0)
            {
                dropCloud(index);
            }
        }

        applyFilter(parameters, runtime, left, right);
        applyAmplifier(left, right, leftOutput, rightOutput);
        if (!_amplitudeEnvelope.IsActive)
        {
            quiet();
        }
    }

    // Eine Wolke für einen Abschnitt: neue Körner beginnen, klingende weiterlesen, Summe gleich laut halten.
    private void renderCloud(NebulaParameters parameters, NebulaRuntime runtime, int index, int offset, Span<float> left, Span<float> right)
    {
        NebulaCloudSettings cloud = parameters.Clouds[index];
        ref CloudState state = ref _clouds[index];
        NebulaRecording? recording = runtime.Recordings[index];
        NebulaLiveInput? live = cloud.Source == NebulaSourceKind.Live ? _owner.Live : null;
        int count = left.Length;
        double seconds = count / _sampleRate;
        double note = 60.0 + ((_playedPitch - 60.0) * cloud.KeyTracking) + cloud.PitchSemitones + (cloud.FineCents / 100.0);
        double frequency = Math.Clamp(AudioMath.NoteNumberToFrequency(note), 4.0, _sampleRate * 0.45);
        double increment = frequency / _sampleRate;
        state.ScanSeconds += seconds * cloud.Scan * AudioMath.FastExp2((parameters.ScanOffset * 2.0) + (modulated(NebulaModDestination.Scan) * 4.0));
        if (recording is not null || live is { Written: > 4_096 })
        {
            CloudContext context = new(parameters, runtime, cloud, index, recording, live, note, increment);
            startGrains(context, ref state, offset, count);
        }

        Span<float> mix = _mix.AsSpan(0, count * 2);
        mix.Clear();
        float coherent = 0f;
        float power = 0f;
        for (int slot = 0; slot < _grainCount; slot++)
        {
            ref NebulaGrain grain = ref _grains[slot];
            if (grain.Cloud != index)
            {
                continue;
            }

            if (recording is null && live is null)
            {
                removeGrain(slot--);
                continue;
            }

            float window = grain.KeepsFormant && recording is not null
                ? renderPeriods(ref grain, recording, state.Phase, increment, mix)
                : renderGrain(ref grain, recording, live, cloud, state.Phase, increment, mix);
            coherent += window;
            power += window * window;
            if (grain.Age >= grain.Length)
            {
                removeGrain(slot--);
            }
        }

        // Ausgleich nach der tatsächlichen Überlappung: dichte Wolken sind nicht lauter als dünne. Einzelne Körner
        // behalten ihre Form, deshalb gilt der Ausgleich erst ab einer mittleren Überlappung von eins.
        float floor = 1f - (0.7f * (float)Math.Clamp(state.Overlap - 0.8, 0.0, 1.0));
        float share = cloud.Tuning == NebulaTuning.InPhase && recording is not null ? recording.Coherence * (1f - (0.6f * (float)cloud.IntervalChance)) : 0f;
        float target = 0.9f / MathF.Sqrt(MathF.Max(floor * floor, (power * (1f - share)) + (coherent * coherent * share)));
        double level = Math.Clamp(cloud.Level + modulated(NebulaModDestination.Level1 + index), 0.0, 1.5);
        double angle = (Math.Clamp(cloud.Pan, -1.0, 1.0) + 1.0) * Math.PI / 4.0;
        float loudness = (float)(level * level * AudioMath.DecibelsToGain(cloud.GainDecibels));
        state.Balance = state.Balance <= 0f ? target : state.Balance + ((target - state.Balance) * 0.12f);
        float leftTarget = state.Balance * loudness * (float)(Math.Cos(angle) * Math.Sqrt(2.0));
        float rightTarget = state.Balance * loudness * (float)(Math.Sin(angle) * Math.Sqrt(2.0));
        float leftGain = state.HasGain ? state.LeftGain : leftTarget;
        float rightGain = state.HasGain ? state.RightGain : rightTarget;
        float leftStep = (leftTarget - leftGain) / count;
        float rightStep = (rightTarget - rightGain) / count;
        for (int frame = 0; frame < count; frame++)
        {
            leftGain += leftStep;
            rightGain += rightStep;
            left[frame] += mix[2 * frame] * leftGain;
            right[frame] += mix[(2 * frame) + 1] * rightGain;
        }

        (state.LeftGain, state.RightGain, state.HasGain) = (leftTarget, rightTarget, true);
        float core = (float)(Math.Clamp(cloud.Core + modulated(NebulaModDestination.Core), 0.0, 1.0) * 0.42) * loudness;
        if (core > 1e-5f || state.CoreGain > 1e-5f)
        {
            renderCore(ref state, core, increment, left, right);
        }

        state.Phase += increment * count;
    }

    // Weicher Grundton mit etwas zweitem Teilton.
    private static void renderCore(ref CloudState state, float target, double increment, Span<float> left, Span<float> right)
    {
        float gain = state.CoreGain;
        float step = (target - gain) / left.Length;
        double phase = state.Phase;
        for (int frame = 0; frame < left.Length; frame++)
        {
            float turn = (float)(phase - Math.Floor(phase));
            (float sine, float cosine) = MathF.SinCos(turn * MathF.Tau);
            gain += step;
            float value = sine * (1f + (0.24f * cosine)) * gain;
            left[frame] += value;
            right[frame] += value;
            phase += increment;
        }

        state.CoreGain = target;
    }

    private void startGrains(in CloudContext context, ref CloudState state, int offset, int count)
    {
        NebulaCloudSettings cloud = context.Cloud;
        double density = cloud.Density * AudioMath.FastExp2((context.Parameters.DensityOffset * 2.0) + (modulated(NebulaModDestination.Density) * 3.0) + (modulated(NebulaModDestination.Density1 + context.Index) * 3.0));
        density = Math.Clamp(density, 0.25, 400.0);
        double size = cloud.SizeMilliseconds * 0.001 * AudioMath.FastExp2((context.Parameters.SizeOffset * 2.0) + (modulated(NebulaModDestination.GrainSize) * 3.0) + (modulated(NebulaModDestination.Size1 + context.Index) * 3.0));
        size = Math.Clamp(size, 0.004, 2.0);
        bool isOnBeat = cloud.Flow == NebulaFlow.Beat;
        double division = WaveSync.Beats(cloud.Division);
        double samplesPerBeat = _sampleRate * 60.0 / _owner.Tempo;
        double gap = isOnBeat ? division * samplesPerBeat : _sampleRate / density;
        state.Overlap = size * _sampleRate / gap * 0.5;
        if (state.IsFresh)
        {
            state.IsFresh = false;
            state.NextStart = 0.0;
            if (isOnBeat && _owner.IsTransportPlaying)
            {
                // Im laufenden Song sitzen die Körner auf dem Raster; knapp zu früh gespielte Tasten warten darauf.
                double beat = _owner.BeatAt(offset) / division;
                double wait = (Math.Ceiling(beat - 1e-6) - beat) * gap;
                state.NextStart = wait < gap * 0.3 ? wait : 0.0;
            }
            else if (!isOnBeat && state.Overlap > 1.0)
            {
                // Dichte Wolken stehen sofort: Einige Körner sind schon unterwegs.
                int ahead = Math.Min(24, (int)(state.Overlap * 1.2));
                for (int index = 0; index < ahead; index++)
                {
                    startGrain(context, ref state, 0, size, (state.NextRandom() * 0.8) + 0.05);
                }
            }
        }

        while (state.NextStart < count)
        {
            int start = Math.Max(0, (int)state.NextStart);
            double chance = cloud.Chance;
            if (chance >= 1.0 || state.NextRandom() < chance)
            {
                startGrain(context, ref state, start, size, 0.0);
            }

            if (isOnBeat && _owner.IsTransportPlaying)
            {
                double beat = _owner.BeatAt(offset + state.NextStart) / division;
                state.NextStart += (Math.Floor(beat + 1.0 + 1e-6) - beat) * gap;
            }
            else
            {
                double unrest = cloud.Flow == NebulaFlow.Flowing ? cloud.Unrest * 0.95 : 0.0;
                state.NextStart += gap * (1.0 + (((state.NextRandom() * 2.0) - 1.0) * unrest));
            }
        }

        state.NextStart -= count;
    }

    // Beginnt ein Korn: Größe, Ort, Tonhöhe, Lage. <paramref name="head"/> > 0: Das Korn ist schon so weit gelaufen.
    private void startGrain(in CloudContext context, ref CloudState state, int start, double size, double head)
    {
        if (_grainCount >= MaximumGrains || !_owner.TryTakeGrain(context.Parameters.GrainLimit))
        {
            return;
        }

        NebulaCloudSettings cloud = context.Cloud;
        double tuning = tuningOf(cloud, context, ref state, out double cents);
        bool isReversed = cloud.Reverse + modulated(NebulaModDestination.Reverse) is double reverse && reverse > 0.0 && state.NextRandom() < reverse;
        double unrest = cloud.Flow == NebulaFlow.Flowing ? cloud.Unrest * 0.35 : 0.0;
        size *= 1.0 + (((state.NextRandom() * 2.0) - 1.0) * unrest);
        double place = placeOf(context, ref state, out float mapX, out float mapY);
        NebulaRecording? recording = context.Recording;
        double rate = recording is null ? 1.0 : recording.SampleRate / _sampleRate;
        double frames = recording?.Length ?? context.Live!.Capacity;
        double frame = place * frames;
        if (recording is null)
        {
            // Live: 0 = gerade eben, 1 = so alt wie der Speicher lang ist.
            frame = place * (frames * 0.96);
        }

        double native = nativeFrequency(cloud, recording, context.Live, recording is null ? liveFrame(context.Live!, frame) : frame);
        double target = context.Increment * _sampleRate * tuning;
        bool isLocked = cloud.Tuning == NebulaTuning.InPhase && recording is { IsPitched: true } && !isReversed;
        double ratio = isLocked ? tuning : tuning * AudioMath.FastExp2(cents / 1_200.0);
        double step = target / native * rate;
        double formant = isLocked ? Math.Clamp(cloud.Formant + modulated(NebulaModDestination.Formant), 0.0, 1.0) : 0.0;
        bool keepsFormant = formant > 0.01;
        double length = Math.Max(48.0, size * _sampleRate);
        double travel = (keepsFormant ? rate : step) * length;
        if (travel > frames * 0.9)
        {
            length *= frames * 0.9 / travel;
            travel = frames * 0.9;
        }

        if (recording is null)
        {
            // Der Leser darf den Schreiber nicht einholen und nicht hinter das Ende des Speichers fallen.
            double lead = isReversed ? 64.0 : Math.Max(64.0, (_owner.IsLiveFrozen ? travel : travel - length) + 64.0);
            double delay = Math.Min(lead + frame, frames - 2_048.0 - (isReversed ? travel : 0.0) - length);
            frame = context.Live!.Written - Math.Max(lead, delay);
        }
        else
        {
            frame = isReversed ? Math.Clamp(frame, travel, frames - 2.0) : Math.Clamp(frame, 0.0, Math.Max(0.0, frames - travel - 2.0));
        }

        ref NebulaGrain grain = ref _grains[_grainCount++];
        grain = default;
        double phase = (state.Phase + (context.Increment * start)) * tuning;
        if (isLocked)
        {
            double difference = phase - recording!.PhaseAt(frame);
            frame += (difference - Math.Floor(difference)) * recording.SampleRate / native;
            frame = Math.Min(frame, frames - 2.0);
        }

        grain.Length = (int)length;
        double softness = Math.Clamp(cloud.Softness + modulated(NebulaModDestination.Softness), 0.0, 1.0);
        double peak = 0.5 + (0.48 * Math.Clamp(cloud.Tilt + modulated(NebulaModDestination.Tilt), -1.0, 1.0));
        double edge = Math.Min(length * 0.45, _sampleRate * 0.0015);
        grain.Attack = (int)Math.Max(edge, length * peak * softness);
        grain.Fall = (int)Math.Min(length - edge, length - (length * (1.0 - peak) * softness));
        grain.Fall = Math.Max(grain.Fall, grain.Attack);
        grain.Age = head > 0.0 ? 0 : -start;
        if (head > 0.0)
        {
            // Mitten im Korn beginnen: verkürztes Korn mit eigenem kurzem Anstieg.
            int rest = (int)(length * (1.0 - head));
            grain.Length = Math.Max(48, rest);
            grain.Attack = Math.Min(grain.Length / 3, (int)(_sampleRate * 0.012));
            grain.Fall = Math.Max(grain.Attack, grain.Length - Math.Max(grain.Length / 3, (int)(length * (1.0 - peak) * softness * 0.6)));
        }

        double loud = 1.0 - (cloud.LevelScatter * 0.85 * state.NextRandom());
        double spread = Math.Clamp(cloud.Spread + modulated(NebulaModDestination.Spread), 0.0, 1.0) * context.Parameters.Width;
        double angle = ((((state.NextRandom() * 2.0) - 1.0) * spread) + 1.0) * Math.PI / 4.0;
        grain.LeftGain = (float)(Math.Cos(angle) * Math.Sqrt(2.0) * loud);
        grain.RightGain = (float)(Math.Sin(angle) * Math.Sqrt(2.0) * loud);
        grain.Brightness = 1f;
        if (cloud.FilterScatter > 0.0)
        {
            double cutoff = 18_000.0 * AudioMath.FastExp2(-7.0 * cloud.FilterScatter * state.NextRandom());
            grain.Brightness = (float)(1.0 - Math.Exp(-Math.Tau * Math.Min(cutoff, _sampleRate * 0.45) / _sampleRate));
        }

        grain.Cloud = (byte)context.Index;
        grain.IsReversed = isReversed;
        grain.IsLocked = isLocked;
        grain.Ratio = ratio;
        if (recording is not null)
        {
            // Hohe Töne lesen eine gröbere Auflösung, sonst spiegeln ihre Obertöne zurück.
            double read = keepsFormant ? step * Math.Pow(rate / step, formant) : step;
            int level = Math.Clamp((int)Math.Floor(Math.Log2(Math.Max(read, 1e-6)) + 0.35), 0, NebulaRecording.LevelCount - 1);
            grain.Data = recording.Levels[level];
            grain.LevelScale = 1.0 / (1 << level);
            if (keepsFormant)
            {
                grain.KeepsFormant = true;
                grain.FormantStep = read;
                grain.SourceFrame = frame;
                grain.Pulse = (long)Math.Floor(phase);
                grain.Mark = markAt(recording, frame);
                grain.NextMark = grain.Mark;
            }
        }
        else
        {
            grain.Data = context.Live!.Data;
            grain.LevelScale = 1.0;
        }

        grain.Place = toFixed((frame * grain.LevelScale) + NebulaRecording.GuardFrames);
        state.Place = place;
        double shownPlace = recording is null ? place : frame / frames;
        _owner.PublishGrain(new NebulaGrainEvent(_owner.RenderedFrames + offsetOf(start), context.Index, (float)shownPlace, mapX, mapY, (float)(grain.Length / _sampleRate),
            (float)((isReversed ? -travel : travel) / frames), (float)(context.Note + (12.0 * Math.Log2(ratio))), (float)(loud * cloud.Level * StageLevel)));
    }

    private int offsetOf(int start) => (_chunkIndex * ChunkSize) + start;

    /// <summary>Hörbarkeit der Stimme 0 … 1 (für die Anzeige).</summary>
    internal double StageLevel => _isSounding ? Math.Max(0.15, _amplitudeEnvelope.CurrentLevel) * _velocityGain : 0.0;

    private static long toFixed(double place) => (long)(place * 4_294_967_296.0);

    private static double liveFrame(NebulaLiveInput live, double delay) => live.Written - 1_500.0 - delay;

    // Stelle in der Aufnahme, an der eine Schwingung beginnt, möglichst nah an der gewünschten.
    private static double markAt(NebulaRecording recording, double frame)
    {
        double phase = recording.PhaseAt(frame);
        return Math.Clamp(frame + ((Math.Round(phase) - phase) * recording.SampleRate / recording.FrequencyAt(frame)), 0.0, recording.Length - 2.0);
    }

    // Tonhöhe, die eine Stelle der Aufnahme von selbst hat.
    private static double nativeFrequency(NebulaCloudSettings cloud, NebulaRecording? recording, NebulaLiveInput? live, double frame)
    {
        double measured = recording?.FrequencyAt(frame) ?? live!.FrequencyAt(frame);
        double root = cloud.RootNote >= 0.0 ? AudioMath.NoteNumberToFrequency(cloud.RootNote) : recording is { IsPitched: true } ? recording.RootFrequency : 261.625_565;
        if (cloud.Tuning == NebulaTuning.Free || measured <= 0.0)
        {
            return root;
        }

        if (recording is not null && cloud.RootNote >= 0.0)
        {
            // Von Hand gesetzter Grundton: Die gemessene Kurve wird so verschoben, dass ihre Mitte darauf liegt.
            measured *= root / recording.RootFrequency;
        }

        double tracking = cloud.Tuning == NebulaTuning.InPhase ? 1.0 : cloud.Tracking;
        return tracking >= 1.0 || recording is null ? measured : root * Math.Pow(measured / root, tracking);
    }

    // Intervall und Verstimmung eines Korns.
    private double tuningOf(NebulaCloudSettings cloud, in CloudContext context, ref CloudState state, out double cents)
    {
        cents = ((state.NextRandom() * 2.0) - 1.0) * Math.Clamp(cloud.DetuneCents + (modulated(NebulaModDestination.Detune) * 100.0), 0.0, 200.0);
        double chance = cloud.IntervalChance + modulated(NebulaModDestination.Interval);
        double draw = state.NextRandom();
        double choice = state.NextRandom();
        if (chance <= 0.0 || draw >= chance)
        {
            return 1.0;
        }

        switch (cloud.Intervals)
        {
            case NebulaIntervals.Octave:
                return 2.0;
            case NebulaIntervals.OctaveDown:
                return 0.5;
            case NebulaIntervals.Fifth:
                return 1.5;
            case NebulaIntervals.Both:
                return choice < 0.4 ? 2.0 : choice < 0.75 ? 1.5 : choice < 0.9 ? 3.0 : 0.5;
            default:
                int mask = _owner.ScaleMask;
                int note = (int)Math.Round(context.Note);
                int steps = 1 + (int)(choice * 6.99);
                int interval = 0;
                while (steps > 0 && interval < 14)
                {
                    interval++;
                    steps -= (mask >> ((note + interval) % 12)) & 1;
                }

                return AudioMath.FastExp2(interval / 12.0);
        }
    }

    // Ort des nächsten Korns 0 … 1 in der ganzen Aufnahme.
    private double placeOf(in CloudContext context, ref CloudState state, out float mapX, out float mapY)
    {
        NebulaCloudSettings cloud = context.Cloud;
        NebulaParameters parameters = context.Parameters;
        double span = cloud.End - cloud.Begin;
        bool isByTimbre = parameters.Order == NebulaOrder.Timbre && context.Recording is not null;
        double scan = cloud.Scope == NebulaScope.Note
            ? state.ScanSeconds
            : _owner.ScanClock(cloud.Scope) * cloud.Scan * Math.Pow(4.0, parameters.ScanOffset);
        double length = isByTimbre ? 8.0 : (context.Recording?.Seconds ?? NebulaLiveInput.Seconds) * span;
        double share = NoteNumber * 0.381_966;
        double place = cloud.Position + parameters.PositionOffset + modulated(NebulaModDestination.Position) + modulated(NebulaModDestination.Position1 + context.Index)
            + (scan / Math.Max(0.05, length))
            + (cloud.NoteOffset * (share - Math.Floor(share)) * 0.5)
            + (cloud.KeyToPosition * (_currentNote - 60.0) / 48.0)
            + (cloud.VelocityToPosition * (_velocity - 0.5))
            + (parameters.Scatter * _unisonPlace * 0.5);
        double spray = Math.Clamp(cloud.Spray + (parameters.SprayOffset * 0.5) + modulated(NebulaModDestination.Spray), 0.0, 1.0);
        double texture = cloud.Texture + modulated(NebulaModDestination.Texture);
        if (_auditionPlace is not null)
        {
            _auditionPlace = _owner.AuditionPlace ?? _auditionPlace;
            place = isByTimbre ? _auditionPlace.Value.X : (_auditionPlace.Value.X - cloud.Begin) / span;
            texture = _auditionPlace.Value.Y;
        }

        double first = (state.NextRandom() * 2.0) - 1.0;
        double second = (state.NextRandom() * 2.0) - 1.0;
        mapX = 0f;
        mapY = 0f;
        if (isByTimbre)
        {
            double reach = 0.015 + (spray * 0.3);
            double x = fold(place, cloud.Travel) + (first * reach);
            double y = texture + (second * reach * 1.6);
            if (context.Runtime.Map.TryFind(context.Index, (float)x, (float)y, out NebulaStar star))
            {
                (mapX, mapY) = (star.X, star.Y);
                return star.Place;
            }
        }

        return cloud.Begin + (fold(place + (first * spray * 0.5), cloud.Travel) * span);
    }

    private static double fold(double place, NebulaTravel travel) => travel switch
    {
        NebulaTravel.Loop => place - Math.Floor(place),
        NebulaTravel.PingPong => 1.0 - Math.Abs(1.0 - (place - (2.0 * Math.Floor(place * 0.5)))),
        _ => Math.Clamp(place, 0.0, 1.0),
    };

    // Liest ein Korn einen Abschnitt weiter; liefert die mittlere Hüllkurve.
    private float renderGrain(ref NebulaGrain grain, NebulaRecording? recording, NebulaLiveInput? live, NebulaCloudSettings cloud, double cloudPhase, double increment, Span<float> mix)
    {
        int count = mix.Length / 2;
        int skipped = 0;
        if (grain.Age < 0)
        {
            skipped = Math.Min(count, -grain.Age);
            grain.Age += skipped;
            if (skipped == count)
            {
                return 0f;
            }
        }

        int frames = Math.Min(count - skipped, grain.Length - grain.Age);
        double place = (double)grain.Place / 4_294_967_296.0;
        double frame = (place - NebulaRecording.GuardFrames) / grain.LevelScale;
        double native = nativeFrequency(cloud, recording, live, frame);
        double rate = recording is null ? 1.0 : recording.SampleRate / _sampleRate;
        double step = increment * _sampleRate * grain.Ratio / native * rate;
        if (grain.IsLocked)
        {
            // Phase nachführen: Der Fehler verschwindet in wenigen Abschnitten, ohne dass die Tonhöhe hörbar nachgibt.
            double error = recording!.PhaseAt(frame) - ((cloudPhase + (increment * skipped)) * grain.Ratio);
            error -= Math.Round(error);
            step -= error * 0.2 * recording.SampleRate / native / count;
        }

        double move = step * grain.LevelScale * (grain.IsReversed ? -1.0 : 1.0);
        double last = (grain.Data.Length / 2) - NebulaRecording.GuardFrames - 1.0;
        if (live is not null)
        {
            // Im Ring steht der Ort als fortlaufende Zahl; gelesen wird an der Stelle im Speicher.
            place = NebulaRecording.GuardFrames + (frame - (Math.Floor(frame / live.Capacity) * live.Capacity));
            if (grain.IsReversed && place + (move * frames) < NebulaRecording.GuardFrames)
            {
                place += live.Capacity;
                move = Math.Max(move, (last - 900.0 - place) / frames);
            }

            move = Math.Clamp(move, -30.0, 30.0);
        }
        else if (place + (move * frames) > last)
        {
            move = Math.Max(0.0, (last - place) / frames);
        }
        else if (place + (move * frames) < NebulaRecording.GuardFrames)
        {
            move = Math.Min(0.0, (NebulaRecording.GuardFrames - place) / frames);
        }

        float window = grain.WindowAt(grain.Age);
        float nextWindow = grain.WindowAt(grain.Age + frames);
        float leftGain = window * grain.LeftGain;
        float rightGain = window * grain.RightGain;
        float leftStep = (nextWindow - window) * grain.LeftGain / frames;
        float rightStep = (nextWindow - window) * grain.RightGain / frames;
        Span<float> target = mix.Slice(skipped * 2, frames * 2);
        long start = toFixed(place);
        long fixedStep = toFixed(move);
        if (grain.Brightness < 0.97f)
        {
            long kept = grain.Place;
            grain.Place = start;
            NebulaKernel.ReadFiltered(ref grain, fixedStep, target, leftGain, rightGain, leftStep, rightStep);
            grain.Place = kept;
        }
        else
        {
            NebulaKernel.Read(grain.Data, start, fixedStep, target, leftGain, rightGain, leftStep, rightStep);
        }

        grain.Place += fixedStep * frames;
        grain.Age += frames;
        return 0.5f * (window + nextWindow) * frames / count;
    }

    // Setzt ein Korn aus einzelnen Perioden der Aufnahme zusammen: Die Taste bestimmt, wie dicht sie folgen, die Aufnahme
    // bestimmt ihren Klang. So behält eine Stimme beim Transponieren ihren Charakter.
    private float renderPeriods(ref NebulaGrain grain, NebulaRecording recording, double cloudPhase, double increment, Span<float> mix)
    {
        int count = mix.Length / 2;
        int skipped = 0;
        if (grain.Age < 0)
        {
            skipped = Math.Min(count, -grain.Age);
            grain.Age += skipped;
            if (skipped == count)
            {
                return 0f;
            }
        }

        int frames = Math.Min(count - skipped, grain.Length - grain.Age);
        float window = grain.WindowAt(grain.Age);
        float nextWindow = grain.WindowAt(grain.Age + frames);
        double rate = recording.SampleRate / _sampleRate;
        double turn = increment * grain.Ratio;
        double phase = (cloudPhase + (increment * skipped)) * grain.Ratio;
        double period = 1.0 / turn;
        double sourcePeriod = recording.SampleRate / recording.FrequencyAt(grain.SourceFrame) / grain.FormantStep;
        double reach = Math.Min(1.0, sourcePeriod / period);
        float loudness = (float)(1.0 / Math.Sqrt(reach));
        double lastFrame = recording.Length - 2.0;
        int done = 0;
        while (done < frames)
        {
            long pulse = (long)Math.Floor(phase);
            if (pulse != grain.Pulse)
            {
                grain.Pulse = pulse;
                grain.Mark = grain.NextMark;
                grain.NextMark = markAt(recording, grain.SourceFrame);
            }

            // Kurze Stücke bis zur nächsten Periode: Darin läuft jede Fensterkurve nahezu gerade.
            double part = phase - pulse;
            int piece = Math.Min(Math.Min(PeriodPiece, frames - done), Math.Max(1, (int)Math.Ceiling((1.0 - part) * period)));
            float from = (window + ((nextWindow - window) * done / frames)) * loudness;
            float to = (window + ((nextWindow - window) * (done + piece) / frames)) * loudness;
            Span<float> target = mix.Slice((skipped + done) * 2, piece * 2);
            double partEnd = part + (piece * turn);
            readPeriod(ref grain, grain.Mark, part, partEnd, reach, period, lastFrame, target, from, to);
            readPeriod(ref grain, grain.NextMark, part - 1.0, partEnd - 1.0, reach, period, lastFrame, target, from, to);
            phase += piece * turn;
            grain.SourceFrame = Math.Min(lastFrame, grain.SourceFrame + (piece * rate));
            done += piece;
        }

        grain.Age += frames;
        return 0.5f * (window + nextWindow) * frames / count;
    }

    // Ein Stück einer Periode; der Abstand zu ihrer Mitte läuft von <paramref name="start"/> nach <paramref name="end"/>.
    private static void readPeriod(ref NebulaGrain grain, double mark, double start, double end, double reach, double period, double lastFrame, Span<float> target, float from, float to)
    {
        float startGain = NebulaKernel.Rise((float)(1.0 - (Math.Abs(start) / reach))) * from;
        float endGain = NebulaKernel.Rise((float)(1.0 - (Math.Abs(end) / reach))) * to;
        if (startGain <= 0f && endGain <= 0f)
        {
            return;
        }

        int frames = target.Length / 2;
        double step = grain.FormantStep;
        double frame = mark + (start * period * step);
        if (frame < 0.0 || frame + (frames * step) > lastFrame)
        {
            return;
        }

        float change = (endGain - startGain) / frames;
        NebulaKernel.Read(grain.Data, toFixed((frame * grain.LevelScale) + NebulaRecording.GuardFrames), toFixed(step * grain.LevelScale), target,
            startGain * grain.LeftGain, startGain * grain.RightGain, change * grain.LeftGain, change * grain.RightGain);
    }

    private void removeGrain(int slot)
    {
        _grainCount--;
        _grains[slot] = _grains[_grainCount];
        _grains[_grainCount].Data = null!;
        _owner.ReleaseGrains(1);
    }

    private void dropCloud(int index)
    {
        for (int slot = 0; slot < _grainCount; slot++)
        {
            if (_grains[slot].Cloud == index)
            {
                removeGrain(slot--);
            }
        }
    }

    private void applyFilter(NebulaParameters parameters, NebulaRuntime runtime, Span<float> left, Span<float> right)
    {
        WaveFilterSettings settings = parameters.Filter;
        if (!settings.IsEnabled && !runtime.HasFilterMotion)
        {
            return;
        }

        double octaves = (parameters.BrightnessOffset * 3.0) + (modulated(NebulaModDestination.Cutoff) * 6.0);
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
            resonance = Math.Clamp(settings.Resonance + modulated(NebulaModDestination.Resonance), 0.0, 1.0);
            drive = Math.Clamp(settings.Drive * Math.Pow(2.0, 3.0 * modulated(NebulaModDestination.FilterDrive)), 1.0, 16.0);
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

    private void applyAmplifier(ReadOnlySpan<float> left, ReadOnlySpan<float> right, Span<float> leftOutput, Span<float> rightOutput)
    {
        double pan = Math.Clamp(_pan + modulated(NebulaModDestination.Pan), -1.0, 1.0);
        double angle = (pan + 1.0) * Math.PI / 4.0;
        float leftPan = (float)(Math.Cos(angle) * Math.Sqrt(2.0));
        float rightPan = (float)(Math.Sin(angle) * Math.Sqrt(2.0));
        float target = (float)(_unisonGain * _velocityGain * Math.Max(0.0, 1.0 + modulated(NebulaModDestination.Amplitude)));
        bool isFirst = _previousGain == 0f;
        float gain = isFirst ? target : _previousGain;
        float leftGain = isFirst ? leftPan : _previousLeftPan;
        float rightGain = isFirst ? rightPan : _previousRightPan;
        float part = 1f / left.Length;
        float gainStep = (target - gain) * part;
        float leftStep = (leftPan - leftGain) * part;
        float rightStep = (rightPan - rightGain) * part;
        (_previousGain, _previousLeftPan, _previousRightPan) = (target, leftPan, rightPan);
        for (int frame = 0; frame < left.Length; frame++)
        {
            gain += gainStep;
            leftGain += leftStep;
            rightGain += rightStep;
            float level = gain * (float)_amplitudeEnvelope.NextSample();
            if (_hasPendingNote)
            {
                level *= (float)_fadeRemaining / _fadeLength;
                _fadeRemaining = Math.Max(0, _fadeRemaining - 1);
            }

            leftOutput[frame] += left[frame] * level * leftGain;
            rightOutput[frame] += right[frame] * level * rightGain;
        }
    }

    /// <summary>Alles, was für den Beginn eines Korns feststeht.</summary>
    private readonly ref struct CloudContext(NebulaParameters parameters, NebulaRuntime runtime, NebulaCloudSettings cloud, int index, NebulaRecording? recording, NebulaLiveInput? live, double note, double increment)
    {
        public readonly NebulaParameters Parameters = parameters;
        public readonly NebulaRuntime Runtime = runtime;
        public readonly NebulaCloudSettings Cloud = cloud;
        public readonly int Index = index;
        public readonly NebulaRecording? Recording = recording;
        public readonly NebulaLiveInput? Live = live;
        public readonly double Note = note;
        public readonly double Increment = increment;
    }

    /// <summary>Laufender Zustand einer Wolke in dieser Stimme.</summary>
    private struct CloudState
    {
        public bool IsFresh;
        public bool HasGain;
        public double NextStart;
        public double ScanSeconds;
        public double Phase;
        public double Overlap;
        public double Place;
        public float Balance;
        public float LeftGain;
        public float RightGain;
        public float CoreGain;
        private uint _random;

        /// <summary>Beginnt eine Note; bei gebundenem Spiel laufen Phase und Pegel weiter.</summary>
        public void Restart(uint seed, bool keepsRinging)
        {
            (double phase, float balance, float leftGain, float rightGain, float coreGain) = (Phase, Balance, LeftGain, RightGain, CoreGain);
            this = default;
            IsFresh = true;
            _random = (seed ^ (seed >> 16)) * 0x85EB_CA6Bu | 1u;
            if (keepsRinging)
            {
                (Phase, Balance, LeftGain, RightGain, CoreGain, HasGain) = (phase, balance, leftGain, rightGain, coreGain, true);
            }
        }

        /// <summary>Nächster Zufallswert 0 … 1.</summary>
        public double NextRandom()
        {
            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;
            return _random * (1.0 / 4_294_967_296.0);
        }
    }
}
