using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>
/// AF Vector: polyfoner Synthesizer mit einer Klangkarte. Bis zu acht Quellen liegen als Orte auf der Karte, jede Note
/// wandert auf einem Weg hindurch und klingt nach dem, was in ihrer Nähe liegt. Dazu Filter, zwei freie Hüllkurven, drei
/// LFOs, Schritte, Matrix und Effekte. Zweimal rendern ergibt dasselbe.
/// </summary>
public sealed class VectorSynthesizer : PolyphonicInstrument<VectorVoice>, ITempoAwareInstrument, ITransportAwareInstrument
{
    /// <summary>Höchste Stimmenzahl.</summary>
    public const int MaximumVoices = 32;

    /// <summary>Zahl der Obertöne, die die Bühne zeigt.</summary>
    public const int StageHarmonics = 40;

    /// <summary>Gemeinsamer Pegel aller Klänge vor dem Lautstärkeregler.</summary>
    internal const double OutputHeadroom = 0.135;

    private const int MinimumCapacityFrames = 4_096;

    private readonly SaturationEffect _drive = new();
    private readonly ChorusEffect _chorus = new();
    private readonly DelayEffect _delay = new();
    private readonly ReverbEffect _reverb = new();
    private readonly double[] _sentValues = new double[32];
    private readonly double[] _effectModulation = new double[4];
    private readonly WaveLfoRuntime[] _globalLfos = [new WaveLfoRuntime(0x5C1D_0001u), new WaveLfoRuntime(0x5C1D_0002u), new WaveLfoRuntime(0x5C1D_0003u)];
    private readonly WaveStepRuntime _globalSteps = new();
    private readonly ReverbEffect _space = new();
    private readonly VectorTraveller[] _stage = new VectorTraveller[MaximumVoices];
    private readonly float[] _stageWeights = new float[VectorParameters.SourceCount];
    private readonly float[] _stageHarmonics = new float[StageHarmonics];
    private double[][] _globalLfoValues = [new double[256], new double[256], new double[256]];
    private double[] _globalStepValues = new double[256];
    private VectorParameters _parameters;
    private int _parameterVersion;
    private double _tempo = 120.0;
    private double _transportBeat;
    private bool _isTransportPlaying;
    private uint _noteCounter;
    private double _lastNote = double.NaN;
    private double _playedNote = double.NaN;
    private double _outputGain;
    private double _smoothedGain;
    private double _sharedSeconds;
    private double _songSeconds;
    private double _spaceTail;
    private int _stageCount;
    private float _auditionX;
    private float _auditionY;
    private bool _isAuditioning;

    /// <summary>Erzeugt das Instrument.</summary>
    public VectorSynthesizer(VectorParameters? parameters = null)
        : base(MaximumVoices, () => null!)
    {
        _parameters = PrepareForPlaying(parameters ?? new VectorParameters());
        for (int index = 0; index < Voices.Length; index++)
        {
            Voices[index] = new VectorVoice(this, index);
        }

        _outputGain = gainOf(_parameters);
        _smoothedGain = _outputGain;
        Array.Fill(_sentValues, double.NaN);
    }

    /// <summary>Aktuelle Parameter.</summary>
    public VectorParameters Parameters => _parameters;

    /// <summary>Tempo in BPM.</summary>
    public double Tempo => _tempo;

    /// <summary>Die Stimmen (für Anzeige und Tests, nicht für den Echtzeit-Thread).</summary>
    public IReadOnlyList<VectorVoice> VoiceList => Voices;

    internal VectorParameters Current => _parameters;

    internal int ParameterVersion => _parameterVersion;

    /// <summary>Rechenwerk für die Wellen (die Stimmen rechnen nacheinander).</summary>
    internal VectorSpectrumEngine Spectra { get; } = new();

    /// <summary>Summe der Hallanteile der Orte, links.</summary>
    internal float[] LeftSend { get; private set; } = new float[MinimumCapacityFrames];

    /// <summary>Summe der Hallanteile der Orte, rechts.</summary>
    internal float[] RightSend { get; private set; } = new float[MinimumCapacityFrames];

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

    /// <summary>Zahl der Aufnahmen, deren Datei fehlt.</summary>
    public int MissingFileCount => _parameters.Runtime?.MissingFileCount ?? 0;

    /// <summary>Ort, an dem Noten vom Editor klingen (Klick auf die Karte); null = der Weg des Klangs.</summary>
    internal VectorPoint? AuditionPlace => Volatile.Read(ref _isAuditioning) ? new VectorPoint(_auditionX, _auditionY) : null;

    /// <summary>
    /// Hört die Karte an einem Ort ab: Bis <see cref="EndAudition"/> bleiben neu angeschlagene Noten genau dort. Aus dem
    /// UI-Thread, auch während des Ziehens.
    /// </summary>
    public void AuditionAt(double x, double y)
    {
        _auditionX = (float)Math.Clamp(x, 0.0, 1.0);
        _auditionY = (float)Math.Clamp(y, 0.0, 1.0);
        Volatile.Write(ref _isAuditioning, true);
    }

    /// <summary>Beendet das Abhören; klingende Noten bleiben an ihrem Ort, neue folgen wieder dem Weg.</summary>
    public void EndAudition() => Volatile.Write(ref _isAuditioning, false);

    /// <summary>Laufender Schritt der Wellenfolge einer Quelle (Anzeige); −1, solange keine Stimme klingt.</summary>
    public int LiveSequenceStep(int sourceIndex) => newest() is { } voice ? voice.SequenceStep(sourceIndex) : -1;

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
    /// Bereitet Parameter für den Echtzeit-Thread vor: löst den Morph des Pads auf, begrenzt alle Werte und lädt
    /// Wellen und Aufnahmen. Außerhalb des Echtzeit-Threads aufrufen.
    /// </summary>
    public static VectorParameters PrepareForPlaying(VectorParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        VectorParameters prepared = VectorMorph.Resolve(parameters.Normalize()).Normalize();
        prepared.Runtime = VectorRuntime.Create(prepared);
        return prepared;
    }

    /// <summary>Übernimmt vorbereitete Parameter – im Echtzeit-Thread ohne Allokation; klingende Stimmen folgen.</summary>
    public void LoadParameters(VectorParameters parameters)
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
        if (isPlaying)
        {
            _songSeconds = _transportBeat * 60.0 / _tempo;
        }
    }

    /// <summary>
    /// Modulation eines Matrix-Ziels in der zuletzt angeschlagenen klingenden Stimme (Summe der Plätze). Für die Anzeige
    /// im Editor; NaN, wenn gerade keine Stimme klingt.
    /// </summary>
    public double LiveModulation(VectorModDestination destination) => newest()?.Modulation(destination) ?? double.NaN;

    /// <summary>
    /// Kopiert, was die Karte zeigt: alle klingenden Noten mit ihrem Ort, dazu die Anteile der Quellen und die Obertöne der
    /// zuletzt angeschlagenen Stimme. Liefert die Zahl der Noten. Aus dem UI-Thread; der Klang wird dabei nie angehalten.
    /// </summary>
    public int CopyStage(Span<VectorTraveller> travellers, Span<float> weights, Span<float> harmonics)
    {
        int count = Math.Min(Volatile.Read(ref _stageCount), travellers.Length);
        _stage.AsSpan(0, count).CopyTo(travellers);
        _stageWeights.AsSpan(0, Math.Min(weights.Length, _stageWeights.Length)).CopyTo(weights);
        _stageHarmonics.AsSpan(0, Math.Min(harmonics.Length, _stageHarmonics.Length)).CopyTo(harmonics);
        return count;
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        int chunks = (Math.Max(MinimumCapacityFrames, maximumBlockSize) / VectorVoice.ChunkSize) + 2;
        _globalLfoValues = [new double[chunks], new double[chunks], new double[chunks]];
        _globalStepValues = new double[chunks];
        _drive.Prepare(sampleRate, maximumBlockSize);
        _chorus.Prepare(sampleRate, maximumBlockSize);
        _delay.Prepare(sampleRate, maximumBlockSize);
        _reverb.Prepare(sampleRate, maximumBlockSize);
        _space.Prepare(sampleRate, maximumBlockSize);
        LeftSend = new float[Math.Max(MinimumCapacityFrames, maximumBlockSize)];
        RightSend = new float[LeftSend.Length];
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
        _space.RequestReset();
        _spaceTail = 0.0;
        _sharedSeconds = 0.0;
        _songSeconds = 0.0;
        Array.Clear(_effectModulation);
        Array.Clear(_stageWeights);
        Array.Clear(_stageHarmonics);
        _stageCount = 0;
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

    internal double PitchBendSemitones(VectorVoice voice) => (GlobalPitchBend * _parameters.PitchBendRange) + (NotePitchBend(voice) * _parameters.MpePitchBendRange) + NotePitch(voice);

    internal double PressureOf(VectorVoice voice) => NotePressure(voice);

    internal double SlideOf(VectorVoice voice) => NoteSlide(voice);

    internal double GlobalLfo(int lfoIndex, int chunkIndex) => _globalLfoValues[lfoIndex][Math.Clamp(chunkIndex, 0, _globalLfoValues[lfoIndex].Length - 1)];

    internal double GlobalStep(int chunkIndex) => _globalStepValues[Math.Clamp(chunkIndex, 0, _globalStepValues.Length - 1)];

    /// <summary>Zeit des Wegs in Sekunden zu Beginn des Blocks: gemeinsam oder nach der Position im Song.</summary>
    internal double PathClock(VectorPathScope scope) => scope == VectorPathScope.Song ? _songSeconds : _sharedSeconds;

    /// <summary>Schrittweite des Zeitrasters in Schlägen.</summary>
    internal static double GridBeats(VectorTimeGrid grid) => grid switch
    {
        VectorTimeGrid.Half => 2.0,
        VectorTimeGrid.Quarter => 1.0,
        VectorTimeGrid.Eighth => 0.5,
        VectorTimeGrid.EighthTriplet => 1.0 / 3.0,
        VectorTimeGrid.Sixteenth => 0.25,
        _ => 0.125,
    };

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
        if (!isAnyKeyHeld && ActiveVoiceCount == 0)
        {
            // Nach einer Pause beginnt der gemeinsame Weg von vorn: Wiedergabe und Export klingen gleich.
            _sharedSeconds = 0.0;
        }

        _lastNote = _playedNote;
        _playedNote = noteNumber;
    }

    /// <inheritdoc />
    protected override void OnRenderStarting(int frameCount)
    {
        VectorParameters parameters = _parameters;
        LeftSend.AsSpan(0, frameCount).Clear();
        RightSend.AsSpan(0, frameCount).Clear();
        int chunks = Math.Min(((frameCount + VectorVoice.ChunkSize - 1) / VectorVoice.ChunkSize), _globalStepValues.Length);
        for (int chunk = 0; chunk < chunks; chunk++)
        {
            double seconds = Math.Min(VectorVoice.ChunkSize, frameCount - (chunk * VectorVoice.ChunkSize)) / SampleRate;
            for (int index = 0; index < VectorParameters.LfoCount; index++)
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
        VectorParameters parameters = _parameters;
        VectorVoice? voice = newest();
        publishStage(voice);
        double blockSeconds = leftChannel.Length / SampleRate;
        _sharedSeconds += blockSeconds;
        _songSeconds += blockSeconds;
        processSpace(parameters, voice is not null, leftChannel, rightChannel);
        double step = leftChannel.IsEmpty ? 0.0 : (_outputGain - _smoothedGain) / leftChannel.Length;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            _smoothedGain += step;
            leftChannel[frame] *= (float)_smoothedGain;
            rightChannel[frame] *= (float)_smoothedGain;
        }

        processEffects(parameters, voice, leftChannel, rightChannel);
    }

    private static double gainOf(VectorParameters parameters)
        => OutputHeadroom * parameters.Volume * AudioMath.DecibelsToGain(parameters.OutputTrimDecibels);

    private VectorVoice? newest()
    {
        VectorVoice? found = null;
        foreach (VectorVoice voice in Voices)
        {
            if (voice.IsActive && (found is null || voice.StartOrder > found.StartOrder))
            {
                found = voice;
            }
        }

        return found;
    }

    private void publishStage(VectorVoice? voice)
    {
        int count = 0;
        foreach (VectorVoice candidate in Voices)
        {
            if (candidate.IsActive)
            {
                _stage[count++] = new VectorTraveller((float)candidate.PlaceX, (float)candidate.PlaceY, (float)candidate.StageLevel, (candidate.StartOrder * MaximumVoices) + candidate.Index);
            }
        }

        Volatile.Write(ref _stageCount, count);
        if (voice is not null)
        {
            voice.Weights.CopyTo(_stageWeights);
            float level = (float)voice.StageLevel;
            ReadOnlySpan<float> strengths = voice.StageStrengths;
            for (int harmonic = 0; harmonic < _stageHarmonics.Length; harmonic++)
            {
                _stageHarmonics[harmonic] = strengths[harmonic] * level;
            }
        }
        else
        {
            Array.Clear(_stageHarmonics);
        }
    }

    // Hallanteile der Orte: eigener Hall mit den Werten des Hall-Effekts, nur der Raum ohne das trockene Signal.
    private void processSpace(VectorParameters parameters, bool isSounding, Span<float> leftChannel, Span<float> rightChannel)
    {
        bool hasSpace = parameters.Runtime?.HasSpace == true;
        WaveReverbSettings reverb = parameters.Effects.Reverb;
        if (hasSpace && isSounding)
        {
            _spaceTail = reverb.DecaySeconds * 2.0;
        }

        if (_spaceTail <= 0.0)
        {
            return;
        }

        _spaceTail -= leftChannel.Length / SampleRate;
        send(_space, 24, "size", reverb.Size * 100.0);
        send(_space, 25, "decay", reverb.DecaySeconds);
        send(_space, 26, "damping", reverb.Damping * 100.0);
        send(_space, 27, "preDelay", reverb.PreDelayMilliseconds);
        send(_space, 28, "lowCut", reverb.LowCutHz);
        send(_space, 29, "width", 100.0);
        send(_space, 30, "mix", 100.0);
        Span<float> left = LeftSend.AsSpan(0, leftChannel.Length);
        Span<float> right = RightSend.AsSpan(0, leftChannel.Length);
        _space.Process(left, right, new EffectTiming(SampleRate, SampleRate * 60.0 / _tempo, 0, true));
        for (int frame = 0; frame < left.Length; frame++)
        {
            leftChannel[frame] += left[frame];
            rightChannel[frame] += right[frame];
        }
    }

    // Verzerrung → Chorus → Delay → Hall, dieselben Bausteine wie bei AF Wave. Die Modulation kommt von der zuletzt
    // angeschlagenen Stimme; klingt keine mehr, bleibt der letzte Wert stehen, damit Fahnen nicht springen.
    private void processEffects(VectorParameters parameters, VectorVoice? voice, Span<float> leftChannel, Span<float> rightChannel)
    {
        if (voice is not null)
        {
            for (int slot = 0; slot < _effectModulation.Length; slot++)
            {
                _effectModulation[slot] = voice.Modulation(VectorModDestination.FxDrive + slot);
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

/// <summary>Eine klingende Note auf der Karte.</summary>
/// <param name="X">Links … rechts 0 … 1.</param>
/// <param name="Y">Oben … unten 0 … 1.</param>
/// <param name="Level">Hörbarkeit 0 … 1.</param>
/// <param name="Identity">Kennung des Anschlags (für den Schweif).</param>
public readonly record struct VectorTraveller(float X, float Y, float Level, long Identity);
