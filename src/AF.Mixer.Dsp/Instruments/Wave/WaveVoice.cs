using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Eine Stimme von AF Wave: drei Wavetable-Oszillatoren mit Unison, Sub und Rauschen, Verstärker mit Hüllkurve 1.
/// Rechnet in Abschnitten zu 32 Samples; Tonhöhe, Position und Pegel ändern sich je Abschnitt (Position linear
/// innerhalb des Abschnitts). Läuft im Echtzeit-Thread ohne Allokation.
/// </summary>
public sealed partial class WaveVoice : PolyphonicVoice
{
    internal const int ChunkSize = 32;

    private readonly WavetableSynthesizer _owner;
    private readonly WaveOscillator[] _oscillators = [new(), new(), new()];
    private readonly double[] _positions = new double[WaveParameters.OscillatorCount];
    private readonly bool[] _hasPosition = new bool[WaveParameters.OscillatorCount];
    private readonly AnalogOscillator _sub = new();
    private readonly ColoredNoise _noise;
    private readonly MonoEnvelope _amplitudeEnvelope = new();
    private readonly EnvelopeSettings _scaledEnvelope = new();
    private readonly float[] _left = new float[ChunkSize];
    private readonly float[] _right = new float[ChunkSize];
    private double _sampleRate = 48_000.0;
    private double _currentNote = 60.0;
    private double _targetNote = 60.0;
    private double _glidePerSample;
    private float _velocity = 0.8f;
    private uint _randomState;
    private int _configuredVersion = -1;

    /// <summary>Position, die ein Oszillator gerade spielt (für die Anzeige).</summary>
    internal double CurrentPosition(int oscillatorIndex) => _positions[oscillatorIndex];

    /// <summary>Laufender Schritt des eigenen Schritt-Modulators (je Stimme).</summary>
    internal int StepIndex => _steps.Step;

    internal WaveVoice(WavetableSynthesizer owner, int index)
    {
        _owner = owner;
        _randomState = 0x51A5_E000u + ((uint)index * 0x9E37_79B9u);
        _noise = new ColoredNoise(0xA11C_E000u + (uint)index);
        _lfos = [.. Enumerable.Range(0, WaveParameters.LfoCount).Select(lfo => new WaveLfoRuntime(0x1F00_0000u + ((uint)index * 31u) + (uint)lfo))];
        foreach (WaveOscillator oscillator in _oscillators)
        {
            oscillator.PrepareSpectral();
        }
    }

    /// <inheritdoc />
    public override bool IsActive => _amplitudeEnvelope.IsActive;

    /// <inheritdoc />
    public override bool IsReleasing => _amplitudeEnvelope.IsReleasing;

    /// <summary>Aktuelle Tonhöhe (gleitend) als Notennummer.</summary>
    public double CurrentNote => _currentNote;

    /// <summary>Pegel der Lautstärke-Hüllkurve 0 … 1.</summary>
    public double EnvelopeLevel => _amplitudeEnvelope.CurrentLevel;

    /// <inheritdoc />
    public override void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _amplitudeEnvelope.Prepare(sampleRate);
        _noise.Color = NoiseColor.White;
        PrepareMore(sampleRate);
    }

    /// <inheritdoc />
    public override void Start(int noteNumber, float velocity, bool isStolen)
    {
        WaveParameters parameters = _owner.Current;
        _velocity = Math.Clamp(velocity, 0f, 1f);
        _targetNote = noteNumber;
        double glideFrom = _owner.TakeGlideStart(noteNumber);
        _currentNote = double.IsNaN(glideFrom) ? noteNumber : glideFrom;
        double glideSamples = parameters.GlideMilliseconds * _sampleRate / 1_000.0;
        _glidePerSample = glideSamples >= 1.0 ? Math.Abs(_targetNote - _currentNote) / glideSamples : 0.0;
        ConfigureEnvelopes(parameters);
        for (int index = 0; index < WaveParameters.OscillatorCount; index++)
        {
            WaveOscillatorSettings settings = parameters.Oscillators[index];
            _oscillators[index].Configure(settings, parameters.WidthScale);
            _oscillators[index].Start(settings, ref _randomState);
            _hasPosition[index] = false;
        }

        _sub.Reset();
        UpdateOversampling(parameters);
        StartMore(parameters, noteNumber, isStolen);
        _amplitudeEnvelope.Trigger();
    }

    /// <inheritdoc />
    public override void ChangeNote(int noteNumber, float velocity)
    {
        // Legato: Tonhöhe gleitet (oder springt), Hüllkurven laufen weiter.
        WaveParameters parameters = _owner.Current;
        _targetNote = noteNumber;
        double glideSamples = parameters.GlideMilliseconds * _sampleRate / 1_000.0;
        _glidePerSample = glideSamples >= 1.0 ? Math.Abs(_targetNote - _currentNote) / glideSamples : 0.0;
        if (_glidePerSample == 0.0)
        {
            _currentNote = noteNumber;
        }
    }

    /// <inheritdoc />
    public override void Release()
    {
        _amplitudeEnvelope.ReleaseNote();
        ReleaseMore();
    }

    /// <inheritdoc />
    public override void Silence()
    {
        _amplitudeEnvelope.Reset();
        SilenceMore();
    }

    /// <inheritdoc />
    public override void RenderAdding(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        int done = 0;
        _chunkIndex = 0;
        while (done < frameCount && _amplitudeEnvelope.IsActive)
        {
            int count = Math.Min(ChunkSize, frameCount - done);
            RenderChunk(leftChannel.Slice(done, count), rightChannel.Slice(done, count));
            done += count;
        }
    }

    private void RenderChunk(Span<float> leftOutput, Span<float> rightOutput)
    {
        WaveParameters parameters = _owner.Current;
        if (_configuredVersion != _owner.ParameterVersion)
        {
            ConfigureEnvelopes(parameters);
            for (int index = 0; index < WaveParameters.OscillatorCount; index++)
            {
                _oscillators[index].Configure(parameters.Oscillators[index], parameters.WidthScale);
            }

            UpdateOversampling(parameters);
        }

        int count = leftOutput.Length;
        Span<float> left = _left.AsSpan(0, count);
        Span<float> right = _right.AsSpan(0, count);
        left.Clear();
        right.Clear();

        AdvanceGlide(count);
        double bend = _owner.PitchBendSemitones(this);
        double note = _currentNote + bend;
        double baseFrequency = AudioMath.NoteNumberToFrequency(note);
        BeginModulation(parameters, count);

        RenderSources(parameters, left, right, note, baseFrequency, count);

        ProcessVoice(parameters, left, right);

        double velocityGain = 1.0 - parameters.VelocityToAmplitude + (parameters.VelocityToAmplitude * _velocity * _velocity);
        float gain = (float)(velocityGain * _owner.OutputGain * AmplitudeModulation());
        for (int index = 0; index < count; index++)
        {
            float envelope = (float)_amplitudeEnvelope.NextSample();
            leftOutput[index] += left[index] * envelope * gain;
            rightOutput[index] += right[index] * envelope * gain;
        }

        EndModulation(count);
    }

    internal static double OscillatorFrequency(WaveOscillatorSettings settings, double note, double baseFrequency)
        => settings.IsRatioMode
            ? baseFrequency * settings.Ratio * Math.Pow(2.0, settings.FineCents / 1_200.0)
            : AudioMath.NoteNumberToFrequency(note + (settings.Octave * 12) + settings.Semitones + (settings.FineCents / 100.0));

    internal static (float Left, float Right) PanGains(double pan, double level)
    {
        double angle = (Math.Clamp(pan, -1.0, 1.0) + 1.0) * Math.PI / 4.0;
        double gain = level * Math.Sqrt(2.0);
        return ((float)(gain * Math.Cos(angle)), (float)(gain * Math.Sin(angle)));
    }

    private void ConfigureEnvelopes(WaveParameters parameters)
    {
        _configuredVersion = _owner.ParameterVersion;
        EnvelopeSettings settings = parameters.Envelopes[0];
        CopyEnvelope(settings, _scaledEnvelope, parameters.ReleaseScale);
        _amplitudeEnvelope.Configure(_scaledEnvelope, KeyTimeScale(settings) * TempoTimeScale(parameters, 0), releaseFollowsDecay: false);
        ConfigureMoreEnvelopes(parameters);
    }

    internal double KeyTimeScale(EnvelopeSettings settings)
        => settings.KeyTimeScaling <= 0.0 ? 1.0 : Math.Pow(2.0, -(_targetNote - 60.0) / 12.0 * settings.KeyTimeScaling);

    internal static void CopyEnvelope(EnvelopeSettings source, EnvelopeSettings target, double releaseScale)
    {
        target.AttackMilliseconds = source.AttackMilliseconds;
        target.DecayMilliseconds = source.DecayMilliseconds;
        target.SustainLevel = source.SustainLevel;
        target.ReleaseMilliseconds = source.ReleaseMilliseconds * releaseScale;
        target.DelayMilliseconds = source.DelayMilliseconds;
        target.HoldMilliseconds = source.HoldMilliseconds;
        target.Curve = source.Curve;
        target.IsLooping = source.IsLooping;
        target.KeyTimeScaling = source.KeyTimeScaling;
    }

    private void AdvanceGlide(int count)
    {
        if (_currentNote == _targetNote)
        {
            return;
        }

        double step = _glidePerSample * count;
        if (step <= 0.0 || Math.Abs(_targetNote - _currentNote) <= step)
        {
            _currentNote = _targetNote;
        }
        else
        {
            _currentNote += Math.Sign(_targetNote - _currentNote) * step;
        }
    }

    // ---- Haken für die Etappen W2–W4 (Warp, Filter, Modulation) ----

    partial void PrepareMore(double sampleRate);

    partial void StartMore(WaveParameters parameters, int noteNumber, bool isStolen);

    partial void ReleaseMore();

    partial void SilenceMore();

    partial void ConfigureMoreEnvelopes(WaveParameters parameters);

    partial void BeginModulation(WaveParameters parameters, int count);

    partial void EndModulation(int count);

    partial void ProcessVoice(WaveParameters parameters, Span<float> left, Span<float> right);
}
