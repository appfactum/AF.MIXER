using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Modul „Stimme“: bringt die Stimme der Spur (andere Spur, Mikrofon, Aufnahme oder mitgelieferter Satz) ins Rack.
/// Ausgänge: Audio, Pegel (0–10 V), Gate und Tonhöhe (1 V/Okt). Eine Aufnahme beginnt mit der Taste oder am Eingang
/// „Start“; „Tempo“ ändert ihre Geschwindigkeit (1 V = doppelt so schnell), nicht ihre Klangfarbe.
/// </summary>
public sealed class RackVoiceProcessor : RackModuleProcessor
{
    private const double TargetLevel = 0.12;
    private const double GateOnLevel = 0.03;
    private const double GateOffLevel = 0.012;

    private readonly VoiceSamplePlayer _player = new();
    private readonly VoicePitchTracker _pitch = new();
    private readonly float[] _frame = new float[1];
    private readonly int _levelParameter;
    private readonly int _levelingParameter;
    private readonly int _startInput;
    private readonly int _speedInput;
    private readonly int _audioOutput;
    private readonly int _levelOutput;
    private readonly int _gateOutput;
    private readonly int _pitchOutput;
    private RackGateDetector _start;
    private double _previous;
    private double _current;
    private double _envelope;
    private double _slowLevel;
    private double _leveling = 1.0;
    private double _envelopeAttack;
    private double _envelopeRelease;
    private double _slowRelease;
    private double _baseRate = 48_000.0;
    private bool _isGateOpen;
    private int _heardNoteCount;
    private float _meterLevel;
    private float _meterNote = float.NaN;

    /// <summary>Erzeugt das Modul.</summary>
    public RackVoiceProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _levelParameter = ParameterIndex("level");
        _levelingParameter = ParameterIndex("leveling");
        _startInput = InputIndex("start");
        _speedInput = InputIndex("speed");
        _audioOutput = OutputIndex("audio");
        _levelOutput = OutputIndex("level");
        _gateOutput = OutputIndex("gate");
        _pitchOutput = OutputIndex("pitch");
    }

    /// <summary>Pegel 0 … 1 für die Anzeige.</summary>
    public float MeterLevel => Volatile.Read(ref _meterLevel);

    /// <summary>Tonhöhe als MIDI-Note für die Anzeige; NaN = kein Ton.</summary>
    public float MeterNote => Volatile.Read(ref _meterNote);

    /// <inheritdoc />
    public override void Reset()
    {
        _player.Stop();
        _pitch.Reset();
        _start.Reset();
        _previous = _current = _envelope = _slowLevel = 0.0;
        _leveling = 1.0;
        _isGateOpen = false;
        _meterLevel = 0f;
        _meterNote = float.NaN;
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        int factor = Context.OversamplingFactor;
        VoiceInput input = Context.Voice ?? BuiltInVoices.DefaultInput;
        bool isStartPatched = inputs.IsPatched(_startInput);
        double[] start = inputs.Buffers[_startInput];
        double[] speedCv = inputs.Buffers[_speedInput];
        double[] audio = Outputs[_audioOutput];
        double[] level = Outputs[_levelOutput];
        double[] gate = Outputs[_gateOutput];
        double[] pitch = Outputs[_pitchOutput];
        double gain = Math.Pow(10.0, Parameter(_levelParameter) / 20.0);
        double leveling = Parameter(_levelingParameter);
        (double speed, double beats) = input.Sample is { } sample
            ? input.IsTempoFitted ? VoiceSamplePlayer.Fit(sample, Context.Tempo) : (1.0, sample.DurationSeconds * Context.Tempo / 60.0)
            : (1.0, 0.0);
        if (!isStartPatched && _heardNoteCount != Context.NoteOnCount)
        {
            _heardNoteCount = Context.NoteOnCount;
            _player.Start();
        }

        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            if (_start.Rising(start[sampleIndex]) && isStartPatched)
            {
                _player.Start();
            }

            int subSample = sampleIndex % factor;
            if (subSample == 0)
            {
                nextFrame(input, sampleIndex / factor, speed * Math.Pow(2.0, Math.Clamp(speedCv[sampleIndex], -2.0, 2.0)), beats, gain, leveling);
            }

            double fraction = (subSample + 1.0) / factor;
            audio[sampleIndex] = (_previous + ((_current - _previous) * fraction)) * RackVolts.FullScale;
            level[sampleIndex] = Math.Min(RackVolts.GateHigh, _envelope * 25.0);
            gate[sampleIndex] = _isGateOpen ? RackVolts.GateHigh : 0.0;
            pitch[sampleIndex] = double.IsNaN(_pitch.Note) ? 0.0 : RackVolts.FromNoteNumber(_pitch.Note);
        }

        Volatile.Write(ref _meterLevel, (float)Math.Clamp((Math.Log10(_envelope + 1e-6) + 3.0) / 2.5, 0.0, 1.0));
        Volatile.Write(ref _meterNote, _pitch.IsVoiced ? (float)_pitch.Note : float.NaN);
    }

    /// <inheritdoc />
    protected override void OnPrepare()
    {
        _baseRate = Context.SampleRate / Context.OversamplingFactor;
        _player.Prepare(_baseRate);
        _pitch.Prepare(_baseRate);
        _envelopeAttack = 1.0 - Math.Exp(-1.0 / (0.004 * _baseRate));
        _envelopeRelease = 1.0 - Math.Exp(-1.0 / (0.06 * _baseRate));
        _slowRelease = 1.0 - Math.Exp(-1.0 / (1.5 * _baseRate));
        _ = BuiltInVoices.DefaultInput;
    }

    private void nextFrame(VoiceInput input, int frame, double speed, double beats, double gain, double leveling)
    {
        double value;
        if (input.Signal is not null)
        {
            value = Context.VoiceSampleAt(frame);
        }
        else if (input.Sample is { } sample)
        {
            _player.Render(sample, speed, input.IsLooped ? (long)(beats * 60.0 / Context.Tempo * _baseRate) : 0, _frame);
            value = _frame[0];
        }
        else
        {
            value = 0.0;
        }

        value *= gain;
        double magnitude = Math.Abs(value);
        _envelope += (magnitude > _envelope ? _envelopeAttack : _envelopeRelease) * (magnitude - _envelope);
        _slowLevel += (_envelope > _slowLevel ? _envelopeAttack * 0.2 : _slowRelease) * (_envelope - _slowLevel);
        if (_slowLevel > 1e-3)
        {
            double wanted = leveling <= 0.0 ? 1.0 : Math.Clamp(Math.Pow(TargetLevel / _slowLevel, leveling), 0.05, 30.0);
            _leveling += 0.002 * (wanted - _leveling);
        }

        _previous = _current;
        _current = value * _leveling;
        _frame[0] = (float)value;
        _pitch.Process(_frame);
        _isGateOpen = _isGateOpen ? _envelope > GateOffLevel : _envelope > GateOnLevel;
    }
}

/// <summary>
/// Modul „Vocoder“: formt den Träger (L/R) mit einer Stimme aus einem beliebigen Signal. Rechnet mit der einfachen
/// Abtastrate; Steuereingänge für Formant und Klarheit, „Halten“ friert den Klang der Stimme ein. Dazu Steuerspannungen
/// aus der Stimme: Zischlaut als Gate, Tiefen, Mitten und Höhen (0–10 V).
/// </summary>
public sealed class RackVocoderProcessor : RackModuleProcessor
{
    private const int MaximumFrames = BlockSize;

    private readonly VocoderCore _core = new();
    private readonly VocoderSettings _settings = new() { IsEnabled = true };
    private readonly HalfBandDecimator _leftDecimator = new(31, 8.0);
    private readonly HalfBandDecimator _rightDecimator = new(31, 8.0);
    private readonly HalfBandDecimator _voiceDecimator = new(31, 8.0);
    private readonly float[] _left = new float[MaximumFrames];
    private readonly float[] _right = new float[MaximumFrames];
    private readonly float[] _voice = new float[MaximumFrames];
    private readonly int _bands;
    private readonly int _character;
    private readonly int _mapping;
    private readonly int _formant;
    private readonly int _unvoiced;
    private readonly int _clarity;
    private readonly int _attack;
    private readonly int _release;
    private readonly int _width;
    private readonly int _hold;
    private readonly int _leftInput;
    private readonly int _rightInput;
    private readonly int _voiceInput;
    private readonly int _formantInput;
    private readonly int _clarityInput;
    private readonly int _holdInput;
    private readonly int _leftOutput;
    private readonly int _rightOutput;
    private readonly int _unvoicedOutput;
    private readonly int _lowOutput;
    private readonly int _middleOutput;
    private readonly int _highOutput;
    private RackGateDetector _holdGate;
    private double _pendingLeft;
    private double _pendingRight;
    private double _pendingVoice;
    private double _previousLeft;
    private double _previousRight;
    private double _currentLeft;
    private double _currentRight;
    private bool _isUnvoiced;

    /// <summary>Erzeugt das Modul.</summary>
    public RackVocoderProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _bands = ParameterIndex("bands");
        _character = ParameterIndex("character");
        _mapping = ParameterIndex("mapping");
        _formant = ParameterIndex("formant");
        _unvoiced = ParameterIndex("unvoiced");
        _clarity = ParameterIndex("clarity");
        _attack = ParameterIndex("attack");
        _release = ParameterIndex("release");
        _width = ParameterIndex("width");
        _hold = ParameterIndex("hold");
        _leftInput = InputIndex("left");
        _rightInput = InputIndex("right");
        _voiceInput = InputIndex("voice");
        _formantInput = InputIndex("formant");
        _clarityInput = InputIndex("clarity");
        _holdInput = InputIndex("hold");
        _leftOutput = OutputIndex("left");
        _rightOutput = OutputIndex("right");
        _unvoicedOutput = OutputIndex("unvoiced");
        _lowOutput = OutputIndex("low");
        _middleOutput = OutputIndex("middle");
        _highOutput = OutputIndex("high");
    }

    /// <summary>Rechenkern (nur zum Ablesen für das LCD).</summary>
    public VocoderCore Core => _core;

    /// <inheritdoc />
    public override void Reset()
    {
        _core.Reset();
        _leftDecimator.Reset();
        _rightDecimator.Reset();
        _voiceDecimator.Reset();
        _holdGate.Reset();
        _previousLeft = _previousRight = _currentLeft = _currentRight = 0.0;
        _isUnvoiced = false;
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] left = inputs.Buffers[_leftInput];
        double[] right = inputs.Buffers[inputs.IsPatched(_rightInput) ? _rightInput : _leftInput];
        double[] voice = inputs.Buffers[_voiceInput];
        _holdGate.Rising(inputs.Buffers[_holdInput][firstSample]);
        configure();
        _core.IsHeld = _holdGate.IsHigh;
        _core.FormantModulation = inputs.Buffers[_formantInput][firstSample] * 12.0;
        _core.ClarityModulation = inputs.Buffers[_clarityInput][firstSample] / RackVolts.GateHigh;

        bool isOversampled = Context.OversamplingFactor == 2;
        int frameCount = 0;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            if (isOversampled && sampleIndex % 2 == 0)
            {
                _pendingLeft = left[sampleIndex];
                _pendingRight = right[sampleIndex];
                _pendingVoice = voice[sampleIndex];
                continue;
            }

            _left[frameCount] = (float)((isOversampled ? _leftDecimator.Process(_pendingLeft, left[sampleIndex]) : left[sampleIndex]) / RackVolts.FullScale);
            _right[frameCount] = (float)((isOversampled ? _rightDecimator.Process(_pendingRight, right[sampleIndex]) : right[sampleIndex]) / RackVolts.FullScale);
            _voice[frameCount] = (float)((isOversampled ? _voiceDecimator.Process(_pendingVoice, voice[sampleIndex]) : voice[sampleIndex]) / RackVolts.FullScale);
            frameCount++;
        }

        _core.Process(_voice.AsSpan(0, frameCount), _left.AsSpan(0, frameCount), _right.AsSpan(0, frameCount));
        double[] leftOut = Outputs[_leftOutput];
        double[] rightOut = Outputs[_rightOutput];
        int frame = 0;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            if (isOversampled && sampleIndex % 2 == 0)
            {
                leftOut[sampleIndex] = _currentLeft;
                rightOut[sampleIndex] = _currentRight;
                continue;
            }

            _previousLeft = _currentLeft;
            _previousRight = _currentRight;
            _currentLeft = _left[frame] * RackVolts.FullScale;
            _currentRight = _right[frame] * RackVolts.FullScale;
            frame++;
            leftOut[sampleIndex] = isOversampled ? 0.5 * (_previousLeft + _currentLeft) : _currentLeft;
            rightOut[sampleIndex] = isOversampled ? 0.5 * (_previousRight + _currentRight) : _currentRight;
        }

        _isUnvoiced = _isUnvoiced ? _core.UnvoicedAmount > 0.3 : _core.UnvoicedAmount > 0.6;
        (double low, double middle, double high) = _core.VoiceRegions();
        int count = endSample - firstSample;
        Array.Fill(Outputs[_unvoicedOutput], _isUnvoiced ? RackVolts.GateHigh : 0.0, firstSample, count);
        Array.Fill(Outputs[_lowOutput], low * RackVolts.GateHigh, firstSample, count);
        Array.Fill(Outputs[_middleOutput], middle * RackVolts.GateHigh, firstSample, count);
        Array.Fill(Outputs[_highOutput], high * RackVolts.GateHigh, firstSample, count);
    }

    /// <inheritdoc />
    protected override void OnPrepare()
    {
        _core.Prepare(Context.SampleRate / Context.OversamplingFactor);
        configure();
    }

    private void configure()
    {
        IReadOnlyList<int> counts = VocoderSettings.BandCounts;
        _settings.BandCount = counts[Math.Clamp((int)Parameter(_bands), 0, counts.Count - 1)];
        _settings.Character = (VocoderCharacter)(int)Parameter(_character);
        _settings.Mapping = (VocoderBandMapping)(int)Parameter(_mapping);
        _settings.FormantSemitones = Parameter(_formant);
        _settings.Unvoiced = Parameter(_unvoiced);
        _settings.Clarity = Parameter(_clarity);
        _settings.AttackMilliseconds = Parameter(_attack);
        _settings.ReleaseMilliseconds = Parameter(_release);
        _settings.Width = Parameter(_width);
        _settings.IsFrozen = Parameter(_hold) >= 0.5;
        _settings.Leveling = 0.0;
        _core.Configure(_settings);
    }
}
