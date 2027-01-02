using System.Numerics;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Materia;

/// <summary>
/// AF Materia: polyfoner Synthesizer mit berechneten Körpern. Schlag und Reibung bringen zwei Körper aus wählbarer Form
/// und stufenlosem Material zum Schwingen, die sich gegenseitig anregen. Dazu Filter, zwei freie Hüllkurven, drei LFOs,
/// Schritte, Matrix, mitschwingende Saiten und Effekte. Zweimal rendern ergibt dasselbe.
/// </summary>
public sealed class MateriaSynthesizer : PolyphonicInstrument<MateriaVoice>, ITempoAwareInstrument, ITransportAwareInstrument
{
    /// <summary>Höchste Stimmenzahl.</summary>
    public const int MaximumVoices = 32;

    /// <summary>Zahl der Teiltöne je Körper, die die Bühne zeigt.</summary>
    public const int StagePartials = 32;

    /// <summary>Gemeinsamer Pegel aller Klänge vor dem Lautstärkeregler.</summary>
    internal const double OutputHeadroom = 0.42;

    private const int MinimumCapacityFrames = 4_096;

    private readonly SaturationEffect _drive = new();
    private readonly ChorusEffect _chorus = new();
    private readonly DelayEffect _delay = new();
    private readonly ReverbEffect _reverb = new();
    private readonly double[] _sentValues = new double[32];
    private readonly double[] _effectModulation = new double[4];
    private readonly WaveLfoRuntime[] _globalLfos = [new WaveLfoRuntime(0x4A7E_0001u), new WaveLfoRuntime(0x4A7E_0002u), new WaveLfoRuntime(0x4A7E_0003u)];
    private readonly WaveStepRuntime _globalSteps = new();
    private readonly MateriaSympatheticStrings _strings = new();
    private readonly float[] _stageA = new float[StagePartials];
    private readonly float[] _stageB = new float[StagePartials];
    private double[][] _globalLfoValues = [new double[256], new double[256], new double[256]];
    private double[] _globalStepValues = new double[256];
    private MateriaParameters _parameters;
    private int _parameterVersion;
    private double _tempo = 120.0;
    private double _transportBeat;
    private bool _isTransportPlaying;
    private uint _noteCounter;
    private double _lastNote = double.NaN;
    private double _playedNote = double.NaN;
    private double _outputGain;
    private double _smoothedGain;
    private int _hitTotal;
    private int _stageHits;
    private float _stageVelocity;
    private float _stageFriction;

    /// <summary>Erzeugt das Instrument.</summary>
    public MateriaSynthesizer(MateriaParameters? parameters = null)
        : base(MaximumVoices, () => null!)
    {
        _parameters = PrepareForPlaying(parameters ?? new MateriaParameters());
        for (int index = 0; index < Voices.Length; index++)
        {
            Voices[index] = new MateriaVoice(this, index);
        }

        _outputGain = gainOf(_parameters);
        _smoothedGain = _outputGain;
        Array.Fill(_sentValues, double.NaN);
    }

    /// <summary>Aktuelle Parameter.</summary>
    public MateriaParameters Parameters => _parameters;

    /// <summary>Tempo in BPM.</summary>
    public double Tempo => _tempo;

    /// <summary>Die Stimmen (für Anzeige und Tests, nicht für den Echtzeit-Thread).</summary>
    public IReadOnlyList<MateriaVoice> VoiceList => Voices;

    internal MateriaParameters Current => _parameters;

    internal int ParameterVersion => _parameterVersion;

    internal bool IsAnyKeyHeld { get; private set; }

    /// <summary>Zuvor gespielte Note (Start des Gleitens); NaN = noch keine.</summary>
    internal double LastNote => _lastNote;

    internal double ModulationWheel => ModulationWheelPosition;

    internal double Breath => BreathPosition;

    internal double GlobalBend => GlobalPitchBend;

    /// <summary>Wie viel Hall gerade wirkt (0 … 1, für Anzeige und Tests).</summary>
    internal double EffectiveReverbMix { get; private set; }

    /// <summary>
    /// Laufender Schritt des Schritt-Modulators (Anzeige); −1, solange keine Stimme klingt.
    /// </summary>
    public int LiveStep => newest() is not { } voice
        ? -1
        : Math.Clamp(_parameters.Steps.IsPerVoice ? voice.StepIndex : _globalSteps.Step, 0, Math.Max(0, _parameters.Steps.Length - 1));

    /// <inheritdoc />
    protected override int VoiceLimit => _parameters.VoiceCount;

    /// <inheritdoc />
    protected override int VoicesPerNote => _parameters.Unison;

    /// <inheritdoc />
    protected override PolyphonicPlayMode PlayMode => _parameters.PlayMode;

    /// <inheritdoc />
    protected override bool IsMpeEnabled => _parameters.IsMpeEnabled;

    /// <inheritdoc />
    public override double MpePitchBendSemitones => _parameters.MpePitchBendRange;

    /// <summary>
    /// Bereitet Parameter für den Echtzeit-Thread vor: löst den Morph des Pads auf, begrenzt alle Werte und sammelt die
    /// aktiven Plätze der Matrix. Außerhalb des Echtzeit-Threads aufrufen.
    /// </summary>
    public static MateriaParameters PrepareForPlaying(MateriaParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        MateriaParameters prepared = MateriaMorph.Resolve(parameters.Normalize()).Normalize();
        prepared.ActiveSlots = [.. Enumerable.Range(0, prepared.Matrix.Length).Where(index => prepared.Matrix[index].IsActive)];
        prepared.HoldsForFriction = prepared.Friction.Level > 0.0
            || prepared.Matrix.Any(slot => slot.IsActive && slot.Destination == MateriaModDestination.FrictionLevel);
        return prepared;
    }

    /// <summary>Übernimmt vorbereitete Parameter – im Echtzeit-Thread ohne Allokation; klingende Stimmen folgen.</summary>
    public void LoadParameters(MateriaParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        _parameters = parameters;
        _parameterVersion++;
        _outputGain = gainOf(parameters);
    }

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute) => _tempo = Math.Clamp(double.IsFinite(beatsPerMinute) ? beatsPerMinute : 120.0, 20.0, 400.0);

    /// <inheritdoc />
    public void SetTransport(double startBeat, bool isPlaying)
    {
        _transportBeat = double.IsFinite(startBeat) ? startBeat : 0.0;
        _isTransportPlaying = isPlaying;
    }

    /// <summary>
    /// Modulation eines Matrix-Ziels in der zuletzt angeschlagenen klingenden Stimme (Summe der Plätze). Für die Anzeige
    /// im Editor; NaN, wenn gerade keine Stimme klingt.
    /// </summary>
    public double LiveModulation(MateriaModDestination destination) => newest()?.Modulation(destination) ?? double.NaN;

    /// <summary>
    /// Kopiert, was die Bühne zeigt: die Stärke der ersten Teiltöne beider Körper der zuletzt angeschlagenen Stimme.
    /// Aus dem UI-Thread; der Klang wird dabei nie angehalten.
    /// </summary>
    public MateriaStageState CopyStage(Span<float> bodyA, Span<float> bodyB)
    {
        _stageA.AsSpan(0, Math.Min(bodyA.Length, StagePartials)).CopyTo(bodyA);
        _stageB.AsSpan(0, Math.Min(bodyB.Length, StagePartials)).CopyTo(bodyB);
        return new MateriaStageState(Volatile.Read(ref _stageHits), Volatile.Read(ref _stageVelocity), Volatile.Read(ref _stageFriction));
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        int chunks = (Math.Max(MinimumCapacityFrames, maximumBlockSize) / MateriaVoice.ChunkSize) + 2;
        _globalLfoValues = [new double[chunks], new double[chunks], new double[chunks]];
        _globalStepValues = new double[chunks];
        _drive.Prepare(sampleRate, maximumBlockSize);
        _chorus.Prepare(sampleRate, maximumBlockSize);
        _delay.Prepare(sampleRate, maximumBlockSize);
        _reverb.Prepare(sampleRate, maximumBlockSize);
        _strings.Prepare(sampleRate);
        Array.Fill(_sentValues, double.NaN);
        base.Prepare(sampleRate, maximumBlockSize);
        Reset();
    }

    /// <inheritdoc />
    public override void Reset()
    {
        base.Reset();
        _drive.RequestReset();
        _chorus.RequestReset();
        _delay.RequestReset();
        _reverb.RequestReset();
        _strings.Silence();
        Array.Clear(_effectModulation);
        Array.Clear(_stageA);
        Array.Clear(_stageB);
        _noteCounter = 0;
        _lastNote = double.NaN;
        _playedNote = double.NaN;
        _smoothedGain = _outputGain;
        foreach (WaveLfoRuntime lfo in _globalLfos)
        {
            lfo.Restart(0.0);
        }

        _globalSteps.Restart();
    }

    internal double PitchBendSemitones(MateriaVoice voice) => (GlobalPitchBend * _parameters.PitchBendRange) + (NotePitchBend(voice) * _parameters.MpePitchBendRange) + NotePitch(voice);

    internal double PressureOf(MateriaVoice voice) => NotePressure(voice);

    internal double SlideOf(MateriaVoice voice) => NoteSlide(voice);

    internal double GlobalLfo(int lfoIndex, int chunkIndex) => _globalLfoValues[lfoIndex][Math.Clamp(chunkIndex, 0, _globalLfoValues[lfoIndex].Length - 1)];

    internal double GlobalStep(int chunkIndex) => _globalStepValues[Math.Clamp(chunkIndex, 0, _globalStepValues.Length - 1)];

    internal static double LfoRate(WaveLfoSettings settings, double tempo, double rateModulation)
    {
        double rate = settings.IsTempoSynced ? WaveSync.Hertz(settings.Division, tempo) : settings.RateHz;
        return rateModulation == 0.0 ? rate : rate * AudioMath.FastExp2(rateModulation * 4.0);
    }

    /// <summary>
    /// Startwert für den Zufall eines Anschlags. Im laufenden Lied aus Note und Stelle (auf ein Viertel gerundet), damit
    /// derselbe Ton bei jeder Wiedergabe und beim Export gleich klingt; live zählt jeder Anschlag weiter.
    /// </summary>
    internal uint NoteSeed(int noteNumber, int unisonIndex)
    {
        uint place = _isTransportPlaying ? (uint)(int)Math.Round(_transportBeat * 4.0) : 0x8000_0000u + _noteCounter;
        uint seed = 2_166_136_261u;
        seed = (seed ^ (uint)noteNumber) * 16_777_619u;
        seed = (seed ^ place) * 16_777_619u;
        seed = (seed ^ (uint)unisonIndex) * 16_777_619u;
        return seed ^ (seed >> 15);
    }

    /// <inheritdoc />
    protected override void OnNoteStarting(int noteNumber, float velocity, bool isAnyKeyHeld)
    {
        IsAnyKeyHeld = isAnyKeyHeld;
        _noteCounter++;
        _lastNote = _playedNote;
        _playedNote = noteNumber;
    }

    /// <inheritdoc />
    protected override void OnRenderStarting(int frameCount)
    {
        MateriaParameters parameters = _parameters;
        int chunks = Math.Min(((frameCount + MateriaVoice.ChunkSize - 1) / MateriaVoice.ChunkSize), _globalStepValues.Length);
        for (int chunk = 0; chunk < chunks; chunk++)
        {
            double seconds = Math.Min(MateriaVoice.ChunkSize, frameCount - (chunk * MateriaVoice.ChunkSize)) / SampleRate;
            for (int index = 0; index < MateriaParameters.LfoCount; index++)
            {
                WaveLfoSettings lfo = parameters.Lfos[index];
                if (!lfo.IsPerVoice)
                {
                    _globalLfoValues[index][chunk] = _globalLfos[index].Advance(lfo, LfoRate(lfo, _tempo, 0.0), seconds);
                }
            }

            if (!parameters.Steps.IsPerVoice)
            {
                _globalStepValues[chunk] = _globalSteps.Advance(parameters.Steps, _tempo / (60.0 * WaveSync.Beats(parameters.Steps.Division)), seconds);
            }
        }
    }

    /// <inheritdoc />
    protected override void ProcessOutput(Span<float> leftChannel, Span<float> rightChannel)
    {
        MateriaParameters parameters = _parameters;
        MateriaVoice? voice = newest();
        publishStage(voice);
        double sympathetic = Math.Clamp(parameters.Sympathetic + (voice?.Modulation(MateriaModDestination.Sympathetic) ?? 0.0), 0.0, 1.0);
        _strings.Process(leftChannel, rightChannel, (float)sympathetic);
        double step = leftChannel.IsEmpty ? 0.0 : (_outputGain - _smoothedGain) / leftChannel.Length;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            _smoothedGain += step;
            leftChannel[frame] *= (float)_smoothedGain;
            rightChannel[frame] *= (float)_smoothedGain;
        }

        processEffects(parameters, voice, leftChannel, rightChannel);
    }

    private static double gainOf(MateriaParameters parameters)
        => OutputHeadroom * parameters.Volume * AudioMath.DecibelsToGain(parameters.OutputTrimDecibels);

    private MateriaVoice? newest()
    {
        MateriaVoice? found = null;
        foreach (MateriaVoice voice in Voices)
        {
            if (voice.IsActive && (found is null || voice.StartOrder > found.StartOrder))
            {
                found = voice;
            }
        }

        return found;
    }

    private void publishStage(MateriaVoice? voice)
    {
        int hits = 0;
        foreach (MateriaVoice candidate in Voices)
        {
            hits += candidate.HitCount;
        }

        if (hits != _hitTotal)
        {
            _hitTotal = hits;
            Volatile.Write(ref _stageHits, hits);
            Volatile.Write(ref _stageVelocity, (float)(voice?.Velocity ?? 0.0));
        }

        Volatile.Write(ref _stageFriction, (float)(voice?.FrictionLevel ?? 0.0));
        if (voice is null)
        {
            Array.Clear(_stageA);
            Array.Clear(_stageB);
            return;
        }

        voice.BodyA.CopyAmplitudes(_stageA);
        voice.BodyB.CopyAmplitudes(_stageB);
    }

    // Verzerrung → Chorus → Delay → Hall, dieselben Bausteine wie bei AF Wave. Die Modulation kommt von der zuletzt
    // angeschlagenen Stimme; klingt keine mehr, bleibt der letzte Wert stehen, damit Fahnen nicht springen.
    private void processEffects(MateriaParameters parameters, MateriaVoice? voice, Span<float> leftChannel, Span<float> rightChannel)
    {
        if (voice is not null)
        {
            for (int slot = 0; slot < _effectModulation.Length; slot++)
            {
                _effectModulation[slot] = voice.Modulation(MateriaModDestination.FxDrive + slot);
            }
        }

        WaveEffectSettings effects = parameters.Effects;
        EffectTiming timing = new(SampleRate, SampleRate * 60.0 / _tempo, 0, true);
        WaveDriveSettings drive = effects.Drive;
        send(_drive, 0, "drive", Math.Clamp(drive.Amount + _effectModulation[0], 0.0, 1.0) * 36.0);
        send(_drive, 1, "character", (double)drive.Type);
        send(_drive, 2, "tone", drive.Tone * 12.0);
        send(_drive, 3, "output", 0.0);
        send(_drive, 4, "mix", drive.Mix * 100.0);
        _drive.IsBypassed = !drive.IsEnabled;
        _drive.Process(leftChannel, rightChannel, timing);

        WaveChorusSettings chorus = effects.Chorus;
        send(_chorus, 5, "rate", chorus.RateHz);
        send(_chorus, 6, "depth", 0.1 * Math.Pow(100.0, chorus.Depth));
        send(_chorus, 7, "delay", 7.0 + (chorus.Depth * 8.0));
        send(_chorus, 8, "feedback", chorus.Feedback * 100.0);
        send(_chorus, 9, "mix", Math.Clamp(chorus.Mix + _effectModulation[1], 0.0, 1.0) * 100.0);
        _chorus.IsBypassed = !chorus.IsEnabled;
        _chorus.Process(leftChannel, rightChannel, timing);

        double space = parameters.SpaceOffset;
        WaveDelaySettings delay = effects.Delay;
        double delayMix = Math.Clamp((delay.IsEnabled ? delay.Mix : 0.0) + _effectModulation[2] + (space * 0.15), 0.0, 1.0);
        send(_delay, 10, "sync", NoteDivisions.All.Count);
        send(_delay, 11, "time", delay.IsTempoSynced ? Math.Clamp(WaveSync.Beats(delay.Division) * 60_000.0 / _tempo, 1.0, 2_000.0) : delay.TimeMilliseconds);
        send(_delay, 12, "feedback", delay.Feedback * 100.0);
        send(_delay, 13, "pingPong", delay.IsPingPong ? 1.0 : 0.0);
        send(_delay, 14, "lowCut", 150.0);
        send(_delay, 15, "highCut", delay.HighCutHz);
        send(_delay, 16, "mix", delayMix * 100.0);
        _delay.IsBypassed = delayMix <= 0.001;
        _delay.Process(leftChannel, rightChannel, timing);

        WaveReverbSettings reverb = effects.Reverb;
        double reverbMix = Math.Clamp((reverb.IsEnabled ? reverb.Mix : 0.0) + _effectModulation[3] + (space * 0.35), 0.0, 1.0);
        bool isReverbOn = reverbMix > 0.001;
        EffectiveReverbMix = isReverbOn ? reverbMix : 0.0;
        send(_reverb, 17, "size", reverb.Size * 100.0);
        send(_reverb, 18, "decay", reverb.DecaySeconds);
        send(_reverb, 19, "damping", reverb.Damping * 100.0);
        send(_reverb, 20, "preDelay", reverb.PreDelayMilliseconds);
        send(_reverb, 21, "lowCut", reverb.LowCutHz);
        send(_reverb, 22, "width", 100.0);
        send(_reverb, 23, "mix", reverbMix * 100.0);
        _reverb.IsBypassed = !isReverbOn;
        _reverb.Process(leftChannel, rightChannel, timing);
    }

    // Nur Geänderte weitergeben: jedes Setzen lässt den Effekt seine Koeffizienten neu berechnen.
    private void send(AudioEffect effect, int slot, string identifier, double value)
    {
        if (_sentValues[slot] != value)
        {
            _sentValues[slot] = value;
            effect.SetParameter(identifier, value);
        }
    }
}

/// <summary>Was die Bühne neben den Teiltönen zeigt.</summary>
/// <param name="HitCount">Zahl der Aufschläge; ändert sie sich, hat der Schlägel getroffen.</param>
/// <param name="Velocity">Stärke des letzten Anschlags 0 … 1.</param>
/// <param name="Friction">Wie stark gerade gerieben wird 0 … 1.</param>
public readonly record struct MateriaStageState(int HitCount, float Velocity, float Friction);

/// <summary>
/// 24 mitschwingende Saiten (C3 bis H4) mit je vier Teiltönen, gemeinsam für alle Stimmen. Alle Halbtöne sind da, es
/// klingen aber nur die, deren Töne im Gespielten vorkommen – so passen sie von selbst zur Tonart.
/// </summary>
internal sealed class MateriaSympatheticStrings
{
    private const int StringCount = 24;
    private const int PartialsPerString = 4;
    private const int LowestNote = 48;
    private const float DecaySeconds = 5f;
    private const float SilentLevel = 1e-9f;

    private static readonly int s_length = ((StringCount * PartialsPerString) + Vector<float>.Count - 1) / Vector<float>.Count * Vector<float>.Count;

    private readonly float[] _real = new float[s_length];
    private readonly float[] _imaginary = new float[s_length];
    private readonly float[] _cosines = new float[s_length];
    private readonly float[] _sines = new float[s_length];
    private readonly float[] _inputs = new float[s_length];
    private readonly float[] _leftWeights = new float[s_length];
    private readonly float[] _rightWeights = new float[s_length];
    private float _level;
    private bool _isRinging;

    /// <summary>Stimmt die Saiten für eine Abtastrate.</summary>
    public void Prepare(double sampleRate)
    {
        for (int index = 0; index < StringCount * PartialsPerString; index++)
        {
            int stringIndex = index / PartialsPerString;
            int partial = (index % PartialsPerString) + 1;
            double hertz = AudioMath.NoteNumberToFrequency(LowestNote + stringIndex) * partial;
            double radius = Math.Exp(-6.9078 * (1.0 + (0.25 * partial)) / (DecaySeconds * sampleRate));
            double angle = 2.0 * Math.PI * hertz / sampleRate;
            _cosines[index] = (float)(radius * Math.Cos(angle));
            _sines[index] = (float)(radius * Math.Sin(angle));
            _inputs[index] = (float)((1.0 - radius) * 5.0 / Math.Sqrt(partial));
            double place = ((stringIndex * 7) % StringCount) / (double)(StringCount - 1);
            _leftWeights[index] = (float)Math.Cos(place * Math.PI / 2.0);
            _rightWeights[index] = (float)Math.Sin(place * Math.PI / 2.0);
        }

        Silence();
    }

    /// <summary>Bringt die Saiten zur Ruhe.</summary>
    public void Silence()
    {
        Array.Clear(_real);
        Array.Clear(_imaginary);
        _level = 0f;
        _isRinging = false;
    }

    /// <summary>Regt die Saiten mit dem Gespielten an und mischt sie dazu.</summary>
    public void Process(Span<float> left, Span<float> right, float level)
    {
        if (level <= 0f && _level <= 1e-4f)
        {
            if (_isRinging)
            {
                Silence();
            }

            return;
        }

        float energy = 0f;
        float step = left.IsEmpty ? 0f : (level - _level) / left.Length;
        for (int frame = 0; frame < left.Length; frame++)
        {
            _level += step;
            float drive = (left[frame] + right[frame]) * 0.5f;
            energy += drive * drive;
            if (!_isRinging && drive == 0f)
            {
                continue;
            }

            _isRinging = true;
            Vector<float> forces = new(drive);
            Vector<float> floor = new(1e-20f);
            Vector<float> leftSum = Vector<float>.Zero;
            Vector<float> rightSum = Vector<float>.Zero;
            for (int start = 0; start < s_length; start += Vector<float>.Count)
            {
                Vector<float> real = new Vector<float>(_real, start) + (forces * new Vector<float>(_inputs, start)) + floor;
                Vector<float> imaginary = new(_imaginary, start);
                Vector<float> cosine = new(_cosines, start);
                Vector<float> sine = new(_sines, start);
                Vector<float> nextImaginary = (real * sine) + (imaginary * cosine);
                ((real * cosine) - (imaginary * sine)).CopyTo(_real, start);
                nextImaginary.CopyTo(_imaginary, start);
                leftSum += nextImaginary * new Vector<float>(_leftWeights, start);
                rightSum += nextImaginary * new Vector<float>(_rightWeights, start);
            }

            left[frame] += Vector.Sum(leftSum) * _level;
            right[frame] += Vector.Sum(rightSum) * _level;
        }

        if (energy == 0f && _isRinging)
        {
            float rest = 0f;
            foreach (float value in _real)
            {
                rest = MathF.Max(rest, MathF.Abs(value));
            }

            if (rest < SilentLevel)
            {
                Silence();
                _level = level;
            }
        }
    }
}
