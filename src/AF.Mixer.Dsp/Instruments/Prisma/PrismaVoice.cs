using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>
/// Eine Stimme von AF Prisma. Alle 128 Samples rechnet sie für jeden Teilton Tonhöhe, Stärke und Ort neu aus – Morph,
/// Brechung, Relief, Ausklang und Fächer in einem Durchgang; dazwischen drehen sich nur die Zeiger der Teiltöne weiter.
/// </summary>
public sealed partial class PrismaVoice : PolyphonicVoice
{
    internal const int ChunkSize = 32;

    private const double StealFadeMilliseconds = 4.0;
    private const int ModSourceCount = (int)PrismaModSource.Macro8 + 1;
    private const int DestinationCount = (int)PrismaModDestination.FxReverb + 1;

    private readonly PrismaSynthesizer _owner;
    private readonly MonoEnvelope _amplitudeEnvelope = new();
    private readonly MonoEnvelope[] _modulationEnvelopes = [new(), new()];
    private readonly WaveLfoRuntime[] _lfos;
    private readonly WaveStepRuntime _steps = new();
    private readonly double[] _sources = new double[ModSourceCount];
    private readonly double[] _destinations = new double[DestinationCount];
    private readonly float[] _left = new float[ChunkSize];
    private readonly float[] _right = new float[ChunkSize];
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
    private float _previousGain;
    private float _previousLeftPan;
    private float _previousRightPan;
    private bool _isSounding;
    private int _fadeLength = 192;
    private int _fadeRemaining;
    private bool _hasPendingNote;
    private bool _isPendingReleased;
    private int _pendingNote;
    private float _pendingVelocity;

    internal PrismaVoice(PrismaSynthesizer owner, int index)
    {
        _owner = owner;
        Index = index;
        _lfos = [.. Enumerable.Range(0, PrismaParameters.LfoCount).Select(lfo => new WaveLfoRuntime(0x7E1A_0000u + ((uint)index * 31u) + (uint)lfo))];
    }

    /// <summary>Platz der Stimme im Instrument.</summary>
    public int Index { get; }

    /// <inheritdoc />
    public override bool IsActive => _isSounding || _hasPendingNote;

    /// <inheritdoc />
    public override bool IsReleasing => !_hasPendingNote && _amplitudeEnvelope.IsReleasing;

    /// <summary>Aktuelle Tonhöhe als MIDI-Note (mit Glide).</summary>
    public double CurrentNote => _currentNote;

    internal double Modulation(PrismaModDestination destination) => _destinations[(int)destination];

    internal double SourceValue(PrismaModSource source) => _sources[(int)source];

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

        preparePartials(sampleRate);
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
        PrismaParameters parameters = _owner.Current;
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

        _steps.Restart();

        _amplitudeEnvelope.Trigger();
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Trigger();
        }

        _isSounding = true;
        evaluateModulation(parameters, 0.0);
        startPartials(parameters, keepsRinging);
    }

    private void configure(PrismaParameters parameters)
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

    private double modulated(PrismaModDestination destination) => _destinations[(int)destination];

    private void evaluateModulation(PrismaParameters parameters, double seconds)
    {
        double[] sources = _sources;
        for (int index = 0; index < _lfos.Length; index++)
        {
            WaveLfoSettings lfo = parameters.Lfos[index];
            sources[(int)PrismaModSource.Lfo1 + index] = lfo.IsPerVoice
                ? _lfos[index].Advance(lfo, PrismaSynthesizer.LfoRate(lfo, _owner.Tempo, modulated(PrismaModDestination.Lfo1Rate + index)), seconds)
                : _owner.GlobalLfo(index, _chunkIndex);
        }

        int[] activeSlots = parameters.Runtime?.ActiveSlots ?? [];
        if (activeSlots.Length == 0)
        {
            Array.Clear(_destinations);
            return;
        }

        sources[(int)PrismaModSource.Envelope1] = _modulationEnvelopes[0].CurrentLevel;
        sources[(int)PrismaModSource.Envelope2] = _modulationEnvelopes[1].CurrentLevel;
        sources[(int)PrismaModSource.AmplitudeEnvelope] = _amplitudeEnvelope.CurrentLevel;
        WaveStepModulatorSettings steps = parameters.Steps;
        sources[(int)PrismaModSource.Steps] = steps.IsPerVoice
            ? _steps.Advance(steps, _owner.Tempo / (60.0 * WaveSync.Beats(steps.Division)), seconds)
            : _owner.GlobalStep(_chunkIndex);
        sources[(int)PrismaModSource.Place] = (_places[0] * 2.0) - 1.0;
        sources[(int)PrismaModSource.LiveLevel] = _owner.LiveLevel;
        sources[(int)PrismaModSource.Velocity] = _velocity;
        sources[(int)PrismaModSource.KeyTrack] = Math.Clamp((_currentNote - 60.0) / 24.0, -1.0, 1.0);
        sources[(int)PrismaModSource.Aftertouch] = _owner.PressureOf(this);
        sources[(int)PrismaModSource.ModWheel] = _owner.ModulationWheel;
        sources[(int)PrismaModSource.PitchBend] = _owner.GlobalBend;
        sources[(int)PrismaModSource.Breath] = _owner.Breath;
        sources[(int)PrismaModSource.Slide] = _owner.SlideOf(this);
        sources[(int)PrismaModSource.RandomPerNote] = _randomPerNote;
        sources[(int)PrismaModSource.PadX] = parameters.PadX;
        sources[(int)PrismaModSource.PadY] = parameters.PadY;
        sources[(int)PrismaModSource.PadZ] = parameters.PadZ;
        for (int macro = 0; macro < PrismaParameters.MacroCount; macro++)
        {
            sources[(int)PrismaModSource.Macro1 + macro] = parameters.MacroValues[macro];
        }

        Array.Clear(_destinations);
        foreach (int slotIndex in activeSlots)
        {
            PrismaModulationSlot slot = parameters.Matrix[slotIndex];
            double value = sources[(int)slot.Source] * slot.Amount;
            _destinations[(int)slot.Destination] += slot.Via == PrismaModSource.None ? value : value * sources[(int)slot.Via];
        }
    }

    private void renderChunk(int offset, Span<float> leftOutput, Span<float> rightOutput)
    {
        PrismaParameters parameters = _owner.Current;
        PrismaRuntime runtime = parameters.Runtime!;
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
        double vibrato = parameters.ModWheelVibrato <= 0.0 ? 0.0 : _owner.ModulationWheel * parameters.ModWheelVibrato * _sources[(int)PrismaModSource.Lfo3];
        _playedPitch = _currentNote + _owner.PitchBendSemitones(this) + vibrato + (modulated(PrismaModDestination.Pitch) * 24.0) + (_centsOffset / 100.0);

        Span<float> left = _left.AsSpan(0, count);
        Span<float> right = _right.AsSpan(0, count);
        left.Clear();
        right.Clear();
        renderPartials(parameters, runtime, left, right);
        applyAmplifier(left, right, leftOutput, rightOutput);
        if (!_amplitudeEnvelope.IsActive)
        {
            quiet();
        }
    }

    private void applyAmplifier(ReadOnlySpan<float> left, ReadOnlySpan<float> right, Span<float> leftOutput, Span<float> rightOutput)
    {
        double pan = Math.Clamp(_pan + modulated(PrismaModDestination.Pan), -1.0, 1.0);
        double angle = (pan + 1.0) * Math.PI / 4.0;
        float leftPan = (float)(Math.Cos(angle) * Math.Sqrt(2.0));
        float rightPan = (float)(Math.Sin(angle) * Math.Sqrt(2.0));
        float target = (float)(_unisonGain * _velocityGain * Math.Max(0.0, 1.0 + modulated(PrismaModDestination.Amplitude)));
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

}
