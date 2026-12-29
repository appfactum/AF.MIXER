using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Materia;

/// <summary>
/// Eine Stimme von AF Materia: Schlag und Reibung regen Körper A an, die Kopplung bringt Körper B ins Spiel, dahinter
/// Filter und Verstärker. Modulation und Stimmung werden je Abschnitt von 32 Samples berechnet; die Körper selbst rechnen
/// Sample für Sample, weil sie aufeinander und auf den Bogen zurückwirken.
/// </summary>
public sealed class MateriaVoice : PolyphonicVoice
{
    internal const int ChunkSize = 32;
    private const double StealFadeMilliseconds = 4.0;
    private const float SilentEnergy = 2e-9f;
    private const float RunawayEnergy = 1e5f;
    private const int SourceCount = (int)MateriaModSource.Macro8 + 1;
    private const int DestinationCount = (int)MateriaModDestination.FxReverb + 1;

    private readonly MateriaSynthesizer _owner;
    private readonly MateriaBody _bodyA = new();
    private readonly MateriaBody _bodyB = new();
    private readonly MateriaStrike _strike = new();
    private readonly MateriaFriction _frictionA = new();
    private readonly MateriaFriction _frictionB = new();
    private readonly MonoEnvelope _amplitudeEnvelope = new();
    private readonly MonoEnvelope _frictionEnvelope = new();
    private readonly MonoEnvelope[] _modulationEnvelopes = [new(), new()];
    private readonly WaveLfoRuntime[] _lfos;
    private readonly WaveStepRuntime _steps = new();
    private readonly WaveFilterUnit _filter = new();
    private readonly double[] _sources = new double[SourceCount];
    private readonly double[] _destinations = new double[DestinationCount];
    private readonly float[] _left = new float[ChunkSize];
    private readonly float[] _right = new float[ChunkSize];
    private readonly float[] _smoothed = new float[SmoothedCount];
    private double _sampleRate = 48_000.0;
    private int _configuredVersion = -1;
    private int _chunkIndex;
    private double _note = 60.0;
    private double _currentNote = 60.0;
    private double _glideCoefficient = 1.0;
    private bool _hasPlayed;
    private int _playingNote = -1;
    private double _velocity = 0.8;
    private double _velocityGain = 1.0;
    private double _randomPerNote;
    private double _positionOffset;
    private double _centsOffset;
    private double _pan;
    private double _unisonGain = 1.0;
    private double _elapsedSeconds;
    private double _cutoff = 1_000.0;
    private bool _hasCutoff;
    private float _previousGain;
    private float _frequencyA = 261f;
    private float _frequencyB = 261f;
    private float _driveHold;
    private float _seriesLimit = 1f;
    private bool _isSounding;
    private bool _needsSnap = true;
    private int _fadeLength = 192;
    private int _fadeRemaining;
    private bool _hasPendingNote;
    private bool _isPendingReleased;
    private int _pendingNote;
    private float _pendingVelocity;

    // Plätze der geglätteten Werte.
    private const int MaterialA = 0;
    private const int MaterialB = 1;
    private const int PositionA = 2;
    private const int PositionB = 3;
    private const int DampingA = 4;
    private const int DampingB = 5;
    private const int LeftA = 6;
    private const int RightA = 7;
    private const int LeftB = 8;
    private const int RightB = 9;
    private const int ContactA = 10;
    private const int ContactB = 11;
    private const int CouplingAmount = 12;
    private const int GainA = 13;
    private const int GainB = 14;
    private const int DetuneA = 15;
    private const int DetuneB = 16;
    private const int DecayA = 17;
    private const int DecayB = 18;
    private const int SmoothedCount = 19;

    internal MateriaVoice(MateriaSynthesizer owner, int index)
    {
        _owner = owner;
        Index = index;
        _lfos = [.. Enumerable.Range(0, MateriaParameters.LfoCount).Select(lfo => new WaveLfoRuntime(0x3A7E_0000u + ((uint)index * 31u) + (uint)lfo))];
    }

    /// <summary>Platz der Stimme im Instrument.</summary>
    public int Index { get; }

    /// <inheritdoc />
    public override bool IsActive => _isSounding || _hasPendingNote;

    /// <inheritdoc />
    public override bool IsReleasing => !_hasPendingNote && _amplitudeEnvelope.IsReleasing;

    /// <summary>Aktuelle Tonhöhe als MIDI-Note (mit Glide).</summary>
    public double CurrentNote => _currentNote;

    /// <summary>Körper A (für die Bühne und Tests).</summary>
    internal MateriaBody BodyA => _bodyA;

    /// <summary>Körper B (für die Bühne und Tests).</summary>
    internal MateriaBody BodyB => _bodyB;

    /// <summary>Zahl der Aufschläge seit Beginn (für die Bühne).</summary>
    internal int HitCount => _strike.HitCount;

    /// <summary>Anschlagstärke der klingenden Note.</summary>
    internal double Velocity => _velocity;

    /// <summary>Wie stark die Reibung gerade wirkt 0 … 1 (für die Bühne).</summary>
    internal double FrictionLevel { get; private set; }

    internal double Modulation(MateriaModDestination destination) => _destinations[(int)destination];

    internal double SourceValue(MateriaModSource source) => _sources[(int)source];

    /// <summary>Laufender Schritt des eigenen Schritt-Modulators.</summary>
    internal int StepIndex => _steps.Step;

    /// <inheritdoc />
    public override void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _bodyA.Prepare(sampleRate);
        _bodyB.Prepare(sampleRate);
        _amplitudeEnvelope.Prepare(sampleRate);
        _frictionEnvelope.Prepare(sampleRate);
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Prepare(sampleRate);
        }

        _filter.Prepare(sampleRate);
        _fadeLength = Math.Max(1, (int)(StealFadeMilliseconds * 0.001 * sampleRate));
        _configuredVersion = -1;
        Silence();
    }

    /// <inheritdoc />
    public override void Start(int noteNumber, float velocity, bool isStolen)
    {
        bool isSameNote = noteNumber == _playingNote;
        bool isMono = _owner.Current.PlayMode != PolyphonicPlayMode.Poly;
        if (isStolen && (_hasPendingNote || (_isSounding && !isSameNote && !isMono)))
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

        // Dieselbe Taste noch einmal: Der Schlägel trifft den Körper, der noch schwingt.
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
        _frictionEnvelope.ReleaseNote();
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

            renderChunk(leftChannel.Slice(done, count), rightChannel.Slice(done, count));
            done += count;
            _chunkIndex = done / ChunkSize;
        }
    }

    private void quiet()
    {
        _bodyA.Silence();
        _bodyB.Silence();
        _strike.Stop();
        _amplitudeEnvelope.Reset();
        _frictionEnvelope.Reset();
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Reset();
        }

        _filter.Reset();
        _hasCutoff = false;
        _previousGain = 0f;
        _driveHold = 0f;
        _seriesLimit = 1f;
        _isSounding = false;
        _needsSnap = true;
        FrictionLevel = 0.0;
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
        MateriaParameters parameters = _owner.Current;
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

        // Zufall des Anschlags: hängt nur von Note und Stelle im Lied ab, damit Wiedergabe und Export gleich klingen.
        uint seed = _owner.NoteSeed(noteNumber, UnisonIndex);
        double humanize = parameters.Humanize;
        _randomPerNote = randomOf(seed, 1u);
        _positionOffset = randomOf(seed, 2u) * 0.08 * humanize;
        _centsOffset = randomOf(seed, 3u) * 5.0 * humanize;
        double strength = 1.0 + (randomOf(seed, 4u) * 0.15 * humanize);
        double hardnessOffset = randomOf(seed, 5u) * 0.12 * humanize;
        _strike.Restart(seed ^ 0x55AA_1234u);
        _frictionA.Restart(seed ^ 0x1234_55AAu);
        _frictionB.Restart(seed ^ 0x7777_1111u);
        if (UnisonCount > 1)
        {
            double place = ((2.0 * UnisonIndex) / (UnisonCount - 1)) - 1.0;
            _centsOffset += place * parameters.UnisonCents;
            _pan = place * 0.7 * parameters.Width;
            _positionOffset += place * 0.05;
            _unisonGain = 1.0 / Math.Sqrt(UnisonCount);
        }
        else
        {
            _pan = 0.0;
            _unisonGain = 1.0;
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
        _elapsedSeconds = 0.0;
        _amplitudeEnvelope.Trigger();
        _frictionEnvelope.Trigger();
        foreach (MonoEnvelope envelope in _modulationEnvelopes)
        {
            envelope.Trigger();
        }

        _isSounding = true;
        _velocityGain = 1.0 - parameters.VelocityToAmplitude + (parameters.VelocityToAmplitude * _velocity * _velocity);

        // Modulation einmal auswerten, damit Anschlag, Druck und Makros schon auf den Schlag wirken.
        evaluateModulation(parameters, 0.0);
        MateriaStrikeSettings strike = parameters.Strike;
        double level = Math.Clamp(strike.Level + modulated(MateriaModDestination.StrikeLevel), 0.0, 1.5);
        if (level > 0.0)
        {
            double hardness = strike.Hardness + modulated(MateriaModDestination.Hardness) + hardnessOffset + ((_velocity - 0.75) * 0.8 * strike.VelocityToHardness);
            double noise = Math.Clamp(strike.Noise + modulated(MateriaModDestination.StrikeNoise), 0.0, 1.0);
            double frequency = AudioMath.NoteNumberToFrequency(noteNumber + parameters.Bodies[0].PitchSemitones);
            double bounceSeconds = strike.IsBounceSynced ? WaveSync.Beats(strike.BounceDivision) * 60.0 / _owner.Tempo : 0.0;
            _strike.Hit(strike, (float)(level * strength * _velocityGain), (float)Math.Clamp(hardness, 0.0, 1.0), (float)noise, (float)frequency, (float)_sampleRate, bounceSeconds);
        }

        _bodyA.Wake();
        _bodyB.Wake();
    }

    private void configure(MateriaParameters parameters)
    {
        _configuredVersion = _owner.ParameterVersion;
        _amplitudeEnvelope.Configure(parameters.AmplitudeEnvelope, 1.0, releaseFollowsDecay: false);
        _frictionEnvelope.Configure(parameters.Friction.Envelope, 1.0, releaseFollowsDecay: false);
        for (int index = 0; index < _modulationEnvelopes.Length; index++)
        {
            _modulationEnvelopes[index].Configure(parameters.ModulationEnvelopes[index], 1.0, releaseFollowsDecay: false);
        }

        bool isSoft = parameters.Friction.Kind == MateriaFrictionKind.Breath;
        if (_bodyA.Configure(parameters.Bodies[0].Shape, parameters.Bodies[0].Partials, isSoft))
        {
            _bodyA.Wake();
        }

        if (_bodyB.Configure(parameters.Bodies[1].Shape, parameters.Bodies[1].Partials, isSoft))
        {
            _bodyB.Wake();
        }

        _glideCoefficient = parameters.GlideMilliseconds <= 0.0
            ? 1.0
            : 1.0 - Math.Exp(-ChunkSize / (parameters.GlideMilliseconds * 0.001 * _sampleRate / 3.0));
    }

    private double modulated(MateriaModDestination destination) => _destinations[(int)destination];

    private void evaluateModulation(MateriaParameters parameters, double seconds)
    {
        double[] sources = _sources;
        for (int index = 0; index < _lfos.Length; index++)
        {
            WaveLfoSettings lfo = parameters.Lfos[index];
            sources[(int)MateriaModSource.Lfo1 + index] = lfo.IsPerVoice
                ? _lfos[index].Advance(lfo, MateriaSynthesizer.LfoRate(lfo, _owner.Tempo, modulated(MateriaModDestination.Lfo1Rate + index)), seconds)
                : _owner.GlobalLfo(index, _chunkIndex);
        }

        int[] activeSlots = parameters.ActiveSlots ?? [];
        if (activeSlots.Length == 0)
        {
            Array.Clear(_destinations);
            return;
        }

        sources[(int)MateriaModSource.Envelope1] = _modulationEnvelopes[0].CurrentLevel;
        sources[(int)MateriaModSource.Envelope2] = _modulationEnvelopes[1].CurrentLevel;
        sources[(int)MateriaModSource.FrictionEnvelope] = _frictionEnvelope.CurrentLevel;
        sources[(int)MateriaModSource.AmplitudeEnvelope] = _amplitudeEnvelope.CurrentLevel;
        WaveStepModulatorSettings steps = parameters.Steps;
        sources[(int)MateriaModSource.Steps] = steps.IsPerVoice
            ? _steps.Advance(steps, _owner.Tempo / (60.0 * WaveSync.Beats(steps.Division)), seconds)
            : _owner.GlobalStep(_chunkIndex);
        sources[(int)MateriaModSource.EnergyA] = Math.Min(1.0, Math.Sqrt(_bodyA.Energy));
        sources[(int)MateriaModSource.EnergyB] = Math.Min(1.0, Math.Sqrt(_bodyB.Energy));
        sources[(int)MateriaModSource.Velocity] = _velocity;
        sources[(int)MateriaModSource.KeyTrack] = Math.Clamp((_currentNote - 60.0) / 24.0, -1.0, 1.0);
        sources[(int)MateriaModSource.Aftertouch] = _owner.PressureOf(this);
        sources[(int)MateriaModSource.ModWheel] = _owner.ModulationWheel;
        sources[(int)MateriaModSource.PitchBend] = _owner.GlobalBend;
        sources[(int)MateriaModSource.Breath] = _owner.Breath;
        sources[(int)MateriaModSource.Slide] = _owner.SlideOf(this);
        sources[(int)MateriaModSource.RandomPerNote] = _randomPerNote;
        sources[(int)MateriaModSource.PadX] = parameters.PadX;
        sources[(int)MateriaModSource.PadY] = parameters.PadY;
        sources[(int)MateriaModSource.PadZ] = parameters.PadZ;
        for (int macro = 0; macro < MateriaParameters.MacroCount; macro++)
        {
            sources[(int)MateriaModSource.Macro1 + macro] = parameters.MacroValues[macro];
        }

        Array.Clear(_destinations);
        foreach (int slotIndex in activeSlots)
        {
            MateriaModulationSlot slot = parameters.Matrix[slotIndex];
            double value = sources[(int)slot.Source] * slot.Amount;
            _destinations[(int)slot.Destination] += slot.Via == MateriaModSource.None ? value : value * sources[(int)slot.Via];
        }
    }

    // Nähert einen Wert in wenigen Millisekunden an sein Ziel an (kein Knacken bei Sprüngen).
    private float smooth(int slot, double target)
    {
        float goal = (float)target;
        float value = _needsSnap ? goal : _smoothed[slot] + ((goal - _smoothed[slot]) * 0.2f);
        if (MathF.Abs(value - goal) < 1e-4f * MathF.Max(1f, MathF.Abs(goal)))
        {
            value = goal;
        }

        _smoothed[slot] = value;
        return value;
    }

    private void tuneBodies(MateriaParameters parameters)
    {
        double vibrato = parameters.ModWheelVibrato <= 0.0 ? 0.0 : _owner.ModulationWheel * parameters.ModWheelVibrato * _sources[(int)MateriaModSource.Lfo3];
        double note = _currentNote + _owner.PitchBendSemitones(this) + vibrato + (modulated(MateriaModDestination.Pitch) * 24.0) + (_centsOffset / 100.0);
        for (int index = 0; index < MateriaParameters.BodyCount; index++)
        {
            MateriaBodySettings settings = parameters.Bodies[index];
            if (index == 1 && !settings.IsEnabled)
            {
                continue;
            }

            MateriaBody body = index == 0 ? _bodyA : _bodyB;
            int shift = index * (MateriaModDestination.MaterialB - MateriaModDestination.MaterialA);
            double semitones = settings.PitchSemitones + (modulated(MateriaModDestination.PitchA + shift) * 24.0)
                + (settings.Tension <= 0.0 ? 0.0 : settings.Tension * 5.0 * Math.Min(1.5, body.Energy * 1.5));
            double frequency = Math.Clamp(AudioMath.NoteNumberToFrequency(note + semitones), 8.0, _sampleRate * 0.4);
            double decay = settings.DecaySeconds * Math.Pow(4.0, parameters.LengthOffset) * Math.Pow(261.6 / frequency, 0.35);
            decay *= AudioMath.FastExp2(4.0 * modulated(MateriaModDestination.DecayA + shift));
            double middle = (settings.PickupLeft + settings.PickupRight) * 0.5;
            double pickup = modulated(MateriaModDestination.PickupA + shift);
            MateriaBodyState state = new()
            {
                Frequency = (float)frequency,
                DecaySeconds = smooth(DecayA + index, Math.Clamp(decay, 0.01, 60.0)),
                Detune = smooth(DetuneA + index, Math.Clamp(settings.Detune + modulated(MateriaModDestination.DetuneA + shift), 0.0, 1.0)),
                Material = smooth(MaterialA + index, Math.Clamp(settings.Material + modulated(MateriaModDestination.MaterialA + shift), 0.0, 1.0)),
                Damping = smooth(DampingA + index, Math.Clamp(settings.Damping + modulated(MateriaModDestination.DampingA + shift) - (parameters.BrightnessOffset * 0.4), 0.0, 1.0)),
                Position = smooth(PositionA + index, Math.Clamp(settings.Position + modulated(MateriaModDestination.PositionA + shift) + _positionOffset, 0.0, 1.0)),
                PickupLeft = smooth(LeftA + (index * 2), Math.Clamp(middle + ((settings.PickupLeft - middle) * parameters.Width) + pickup, 0.0, 1.0)),
                PickupRight = smooth(RightA + (index * 2), Math.Clamp(middle + ((settings.PickupRight - middle) * parameters.Width) + pickup, 0.0, 1.0)),
                Contact = smooth(ContactA + index, Math.Clamp((index == 0 ? parameters.ContactA : parameters.ContactB) + modulated(MateriaModDestination.Contact), 0.0, 1.0)),
            };
            body.Tune(in state);
            if (index == 0)
            {
                _frequencyA = (float)frequency;
            }
            else
            {
                _frequencyB = (float)frequency;
            }
        }
    }

    private void renderChunk(Span<float> leftOutput, Span<float> rightOutput)
    {
        MateriaParameters parameters = _owner.Current;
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

        for (int frame = 0; frame < count; frame++)
        {
            _frictionEnvelope.NextSample();
        }

        evaluateModulation(parameters, seconds);
        tuneBodies(parameters);
        _elapsedSeconds += seconds;

        bool hasB = parameters.Bodies[1].IsEnabled;
        MateriaCoupling coupling = parameters.Coupling;
        double balance = Math.Clamp(parameters.Balance + modulated(MateriaModDestination.Balance), -1.0, 1.0);
        float amount = smooth(CouplingAmount, Math.Clamp(parameters.CouplingAmount + modulated(MateriaModDestination.Coupling), 0.0, 1.0));
        float gainA = smooth(GainA, hasB ? Math.Min(1.0, 1.0 - balance) : 1.0);
        float gainB = smooth(GainB, hasB ? Math.Min(1.0, 1.0 + balance) : 0.0);
        _needsSnap = false;

        // ---- Reibung ----
        MateriaFrictionSettings friction = parameters.Friction;
        double frictionLevel = Math.Clamp(friction.Level + modulated(MateriaModDestination.FrictionLevel), 0.0, 1.0) * _frictionEnvelope.CurrentLevel
            * (0.4 + (0.6 * _velocity));
        FrictionLevel = frictionLevel;
        bool isRubbed = frictionLevel > 1e-4;
        bool rubsB = isRubbed && hasB && coupling == MateriaCoupling.Parallel && amount > 0f;
        if (isRubbed)
        {
            float pressure = (float)Math.Clamp(friction.Pressure + modulated(MateriaModDestination.FrictionPressure), 0.0, 1.0);
            float speed = (float)Math.Clamp(friction.Speed + modulated(MateriaModDestination.FrictionSpeed), 0.0, 1.0);
            float onset = (float)Math.Exp(-_elapsedSeconds / 0.12);
            _bodyA.Wake();
            _frictionA.Configure(_bodyA, friction.Kind, (float)frictionLevel, pressure, speed, (float)friction.Grain, onset, _frequencyA, (float)_sampleRate);
            if (rubsB)
            {
                _bodyB.Wake();
                _frictionB.Configure(_bodyB, friction.Kind, (float)(frictionLevel * amount), pressure, speed, (float)friction.Grain, onset, _frequencyB, (float)_sampleRate);
            }
        }

        // ---- Federn ----
        bool isStriking = _strike.IsActive;
        float omega = MathF.Tau * MathF.Min(_frequencyA, _frequencyB) / (float)_sampleRate;
        float spring = 0f;
        float drive = 0f;
        float strikeB = 0f;
        if (hasB)
        {
            switch (coupling)
            {
                case MateriaCoupling.Parallel:
                    strikeB = amount * 1.2f;
                    break;
                case MateriaCoupling.Series:
                    // A treibt B. Trifft A einen Ton von B genau, wüchse B sehr laut: Der Antrieb gibt dann nach.
                    _driveHold = MathF.Max(MathF.Sqrt(_bodyA.Energy), _driveHold * 0.9995f);
                    float excess = MathF.Sqrt(_bodyB.Energy) / ((_driveHold * (0.25f + (0.65f * amount))) + 1e-5f);
                    _seriesLimit += ((1f / (1f + (excess * excess * excess * excess))) - _seriesLimit) * 0.25f;
                    drive = 4f * amount * MathF.Sqrt(MathF.Min(omega, 0.1f) * _bodyB.FrictionLoss) * _seriesLimit;
                    break;
                default:
                    // Die Energie soll wandern, die Tonhöhe bleiben: Gleiche Teiltöne schweben um ihren Ton herum statt zu
                    // steigen (kein Eigenanteil der Feder), und hohe Töne schweben kaum schneller als tiefe.
                    float lowest = MathF.Min(_frequencyA, _frequencyB);
                    spring = MathF.Min(amount * 0.05f * omega * Math.Clamp(MathF.Sqrt(200f / lowest), 0.3f, 1f), 0.7f / MathF.Max(0.05f, _bodyA.ContactStiffness + _bodyB.ContactStiffness));
                    strikeB = amount * 0.5f;
                    break;
            }

            if (_bodyA.ActiveLength > 0 && amount > 0f)
            {
                _bodyB.Wake();
            }

            if (spring > 0f && _bodyB.ActiveLength > 0)
            {
                _bodyA.Wake();
            }
        }

        (float rattleA, float gapA) = rattleOf(parameters.Bodies[0], _bodyA);
        (float rattleB, float gapB) = hasB ? rattleOf(parameters.Bodies[1], _bodyB) : (0f, 0f);

        Span<float> left = _left.AsSpan(0, count);
        Span<float> right = _right.AsSpan(0, count);
        float leftB = 0f;
        float rightB = 0f;
        for (int frame = 0; frame < count; frame++)
        {
            float strike = isStriking ? _strike.Next() : 0f;
            float forceA = strike + (isRubbed ? _frictionA.Next(_bodyA.SpeedValue) : 0f);
            float contactA = _bodyA.ContactValue;
            float contactB = _bodyB.ContactValue;
            float stopA = rattleA > 0f && contactA > gapA ? rattleA * (gapA - contactA) : 0f;
            float leftA = 0f;
            float rightA = 0f;
            _bodyA.Step(forceA, (spring * contactB) + stopA, ref leftA, ref rightA);
            if (hasB)
            {
                float forceB = (strike * strikeB) + (rubsB ? _frictionB.Next(_bodyB.SpeedValue) : 0f);
                float stopB = rattleB > 0f && contactB > gapB ? rattleB * (gapB - contactB) : 0f;
                _bodyB.Step(forceB, ((drive + spring) * contactA) + stopB, ref leftB, ref rightB);
            }

            left[frame] = (leftA * gainA) + (leftB * gainB);
            right[frame] = (rightA * gainA) + (rightB * gainB);
        }

        bool isExcited = isRubbed || _strike.IsActive;
        _bodyA.Measure(isExcited || spring > 0f);
        _bodyB.Measure(isExcited || (hasB && amount > 0f && _bodyA.Energy > SilentEnergy));
        if (!(_bodyA.Energy < RunawayEnergy) || !(_bodyB.Energy < RunawayEnergy))
        {
            // Sollte nie vorkommen: lieber still als laut.
            quiet();
            return;
        }

        applyFilter(parameters, left, right);
        applyAmplifier(parameters, left, right, leftOutput, rightOutput);
        bool isWaiting = parameters.HoldsForFriction && _frictionEnvelope.IsActive && !_frictionEnvelope.IsReleasing;
        if (!_amplitudeEnvelope.IsActive || (!isExcited && !isWaiting && _bodyA.Energy < SilentEnergy && (!hasB || _bodyB.Energy < SilentEnergy)))
        {
            quiet();
        }
    }

    // Rasseln: Federkraft des Stegs und der Abstand, ab dem der Körper ihn trifft.
    private static (float Stiffness, float Gap) rattleOf(MateriaBodySettings settings, MateriaBody body)
    {
        if (settings.Rattle <= 0.0)
        {
            return (0f, 0f);
        }

        float rattle = (float)settings.Rattle;
        return ((0.1f + (0.45f * rattle)) / MathF.Max(0.1f, body.ContactStiffness), 0.3f * (1f - rattle) * (1f - rattle) + 0.002f);
    }

    private void applyFilter(MateriaParameters parameters, Span<float> left, Span<float> right)
    {
        WaveFilterSettings settings = parameters.Filter;
        if (!settings.IsEnabled)
        {
            return;
        }

        double octaves = Math.Log2(settings.CutoffHz)
            + (settings.KeyTracking * (_currentNote - 60.0) / 12.0)
            + (settings.EnvelopeOctaves * _modulationEnvelopes[0].CurrentLevel)
            + (settings.VelocityOctaves * (_velocity - 0.5) * 2.0)
            + (parameters.BrightnessOffset * 3.0)
            + (modulated(MateriaModDestination.Cutoff) * 6.0);
        double cutoff = Math.Clamp(Math.Pow(2.0, octaves), 16.0, 20_000.0);
        double start = _hasCutoff ? _cutoff : cutoff;
        _cutoff = cutoff;
        _hasCutoff = true;
        double resonance = Math.Clamp(settings.Resonance + modulated(MateriaModDestination.Resonance), 0.0, 1.0);
        double filterDrive = Math.Clamp(settings.Drive * Math.Pow(2.0, 3.0 * modulated(MateriaModDestination.FilterDrive)), 1.0, 16.0);
        _filter.Process(left, right, settings.Type, start, cutoff, resonance, filterDrive, settings.Morph, settings.Mix);
    }

    private void applyAmplifier(MateriaParameters parameters, ReadOnlySpan<float> left, ReadOnlySpan<float> right, Span<float> leftOutput, Span<float> rightOutput)
    {
        double pan = Math.Clamp(_pan + modulated(MateriaModDestination.Pan), -1.0, 1.0);
        double angle = (pan + 1.0) * Math.PI / 4.0;
        float leftPan = (float)(Math.Cos(angle) * Math.Sqrt(2.0));
        float rightPan = (float)(Math.Sin(angle) * Math.Sqrt(2.0));
        float target = (float)(_unisonGain * Math.Max(0.0, 1.0 + modulated(MateriaModDestination.Amplitude)));
        float gain = _previousGain == 0f ? target : _previousGain;
        float step = (target - gain) / left.Length;
        _previousGain = target;
        for (int frame = 0; frame < left.Length; frame++)
        {
            gain += step;
            float level = gain * (float)_amplitudeEnvelope.NextSample();
            if (_hasPendingNote)
            {
                level *= (float)_fadeRemaining / _fadeLength;
                _fadeRemaining = Math.Max(0, _fadeRemaining - 1);
            }

            leftOutput[frame] += left[frame] * level * leftPan;
            rightOutput[frame] += right[frame] * level * rightPan;
        }
    }

    // Unabhängige Zufallswerte −1 … +1 aus einem Startwert.
    private static double randomOf(uint seed, uint index)
    {
        uint value = seed + (index * 0x9E37_79B9u);
        value = (value ^ (value >> 16)) * 0x85EB_CA6Bu;
        value = (value ^ (value >> 13)) * 0xC2B2_AE35u;
        value ^= value >> 16;
        return (value * (2.0 / uint.MaxValue)) - 1.0;
    }
}
