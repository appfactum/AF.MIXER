using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>
/// AF Nebula: polyfoner Granular-Synthesizer. Bis zu vier Wolken zerlegen Aufnahmen oder den Live-Eingang in kurze Körner
/// und stimmen sie auf die Taste. Dazu Filter, zwei freie Hüllkurven, drei LFOs, Schritte, Matrix und Effekte. Zweimal
/// rendern ergibt dasselbe.
/// </summary>
public sealed partial class NebulaSynthesizer : PolyphonicInstrument<NebulaVoice>, ITempoAwareInstrument, ITransportAwareInstrument
{
    /// <summary>Höchste Stimmenzahl.</summary>
    public const int MaximumVoices = 32;

    /// <summary>Gemeinsamer Pegel aller Klänge vor dem Lautstärkeregler.</summary>
    internal const double OutputHeadroom = 0.75;

    private const int EventCapacity = 4_096;
    private const int MinimumCapacityFrames = 4_096;

    private readonly SaturationEffect _drive = new();
    private readonly ChorusEffect _chorus = new();
    private readonly DelayEffect _delay = new();
    private readonly ReverbEffect _reverb = new();
    private readonly double[] _sentValues = new double[32];
    private readonly double[] _effectModulation = new double[4];
    private readonly WaveLfoRuntime[] _globalLfos = [new WaveLfoRuntime(0x5C1D_0001u), new WaveLfoRuntime(0x5C1D_0002u), new WaveLfoRuntime(0x5C1D_0003u)];
    private readonly WaveStepRuntime _globalSteps = new();
    private readonly NebulaGrainEvent[] _events = new NebulaGrainEvent[EventCapacity];
    private double[][] _globalLfoValues = [new double[256], new double[256], new double[256]];
    private double[] _globalStepValues = new double[256];
    private NebulaParameters _parameters;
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
    private int _grainCount;
    private long _eventCount;
    private long _renderedFrames;
    private float _auditionX;
    private float _auditionY;
    private bool _isAuditioning;

    /// <summary>Erzeugt das Instrument.</summary>
    public NebulaSynthesizer(NebulaParameters? parameters = null)
        : base(MaximumVoices, () => null!)
    {
        _parameters = PrepareForPlaying(parameters ?? new NebulaParameters());
        for (int index = 0; index < Voices.Length; index++)
        {
            Voices[index] = new NebulaVoice(this, index);
        }

        _outputGain = gainOf(_parameters);
        _smoothedGain = _outputGain;
        Array.Fill(_sentValues, double.NaN);
    }

    /// <summary>Aktuelle Parameter.</summary>
    public NebulaParameters Parameters => _parameters;

    /// <summary>Tempo in BPM.</summary>
    public double Tempo => _tempo;

    /// <summary>Die Stimmen (für Anzeige und Tests, nicht für den Echtzeit-Thread).</summary>
    public IReadOnlyList<NebulaVoice> VoiceList => Voices;

    internal NebulaParameters Current => _parameters;

    internal int ParameterVersion => _parameterVersion;

    /// <summary>Speicher des Live-Eingangs.</summary>
    internal NebulaLiveInput Live { get; } = new();

    /// <summary>Lautstärke des Live-Eingangs 0 … 1.</summary>
    public double LiveLevel => Math.Min(1.0, Live.Level);

    /// <summary>Gemessene Tonhöhe des Live-Eingangs als MIDI-Note; NaN = kein Ton.</summary>
    public double LiveNote => Live.Frequency > 0f ? 69.0 + (12.0 * Math.Log2(Live.Frequency / 440.0)) : double.NaN;

    /// <summary>Der Live-Eingang ist eingefroren.</summary>
    internal bool IsLiveFrozen => _parameters.IsLiveFrozen;

    /// <summary>Samples, die das Instrument seit <see cref="Reset"/> gerechnet hat (Uhr der Körner für die Anzeige).</summary>
    public long RenderedFrames => Volatile.Read(ref _renderedFrames);

    /// <summary>Abtastrate, mit der das Instrument rechnet.</summary>
    public double OutputRate => SampleRate;

    /// <summary>Zahl der klingenden Körner aller Stimmen.</summary>
    public int GrainCount => Volatile.Read(ref _grainCount);

    /// <summary>Töne der Tonleiter des Songs als Bitmaske (Bit 0 = C).</summary>
    internal int ScaleMask => VoiceInput?.ScaleMask ?? SongScaleMask;

    /// <summary>Der Song läuft.</summary>
    internal bool IsTransportPlaying => _isTransportPlaying;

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

    /// <summary>Ort, an dem Noten vom Editor klingen (Klick in das Bild); null = der Ort des Klangs.</summary>
    internal (float X, float Y)? AuditionPlace => Volatile.Read(ref _isAuditioning) ? (_auditionX, _auditionY) : null;

    /// <summary>
    /// Hört die Aufnahme an einem Ort ab: Bis <see cref="EndAudition"/> bleiben neu angeschlagene Noten genau dort. Aus dem
    /// UI-Thread, auch während des Ziehens.
    /// </summary>
    public void AuditionAt(double x, double y)
    {
        _auditionX = (float)Math.Clamp(x, 0.0, 1.0);
        _auditionY = (float)Math.Clamp(y, 0.0, 1.0);
        Volatile.Write(ref _isAuditioning, true);
    }

    /// <summary>Beendet das Abhören; klingende Noten bleiben an ihrem Ort, neue folgen wieder dem Klang.</summary>
    public void EndAudition() => Volatile.Write(ref _isAuditioning, false);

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
    /// die Aufnahmen. Außerhalb des Echtzeit-Threads aufrufen.
    /// </summary>
    public static NebulaParameters PrepareForPlaying(NebulaParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        NebulaParameters prepared = NebulaMorph.Resolve(parameters.Normalize()).Normalize();
        prepared.Runtime = NebulaRuntime.Create(prepared);
        return prepared;
    }

    /// <summary>Übernimmt vorbereitete Parameter – im Echtzeit-Thread ohne Allokation; klingende Stimmen folgen.</summary>
    public void LoadParameters(NebulaParameters parameters)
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
    public double LiveModulation(NebulaModDestination destination) => newest()?.Modulation(destination) ?? double.NaN;

    /// <summary>
    /// Kopiert die Körner, die seit <paramref name="cursor"/> begonnen haben, und rückt den Zeiger weiter. Aus dem
    /// UI-Thread; der Klang wird dabei nie angehalten.
    /// </summary>
    public int CopyGrains(ref long cursor, Span<NebulaGrainEvent> target)
    {
        long end = Volatile.Read(ref _eventCount);
        long start = cursor > end ? 0 : Math.Max(cursor, end - Math.Min(EventCapacity / 2, target.Length));
        int count = (int)(end - start);
        for (int index = 0; index < count; index++)
        {
            target[index] = _events[(start + index) % EventCapacity];
        }

        cursor = end;
        return count;
    }

    /// <summary>Die letzten Sekunden des Live-Eingangs als Aufnahme (UI-Thread).</summary>
    public (float[] Left, float[] Right, int SampleRate) CaptureLive(double seconds)
    {
        (float[] left, float[] right) = Live.Copy(seconds);
        return (left, right, (int)SampleRate);
    }

    /// <summary>Aufnahme einer Wolke, wie sie gerade gespielt wird; null bei Live-Eingang, ausgeschaltet oder nicht gefunden.</summary>
    public NebulaRecording? RecordingOf(int cloudIndex) => _parameters.Runtime?.Recordings[cloudIndex];

    /// <summary>Klangkarte der gespielten Aufnahmen.</summary>
    public NebulaStarMap? StarMap => _parameters.Runtime?.Map;

    /// <summary>Spitzen des Live-Eingangs, links das Neueste (UI-Thread).</summary>
    public void CopyLiveWaveform(Span<float> peaks) => Live.CopyPeaks(peaks);

    /// <summary>Nimmt ein Korn in Anspruch; false, wenn die Obergrenze erreicht ist.</summary>
    internal bool TryTakeGrain(int limit)
    {
        if (_grainCount >= limit)
        {
            return false;
        }

        _grainCount++;
        return true;
    }

    /// <summary>Gibt Körner frei.</summary>
    internal void ReleaseGrains(int count) => _grainCount -= count;

    /// <summary>Meldet ein begonnenes Korn für die Anzeige.</summary>
    internal void PublishGrain(in NebulaGrainEvent grain)
    {
        _events[_eventCount % EventCapacity] = grain;
        Volatile.Write(ref _eventCount, _eventCount + 1);
    }

    /// <summary>Position im Song in Schlägen, <paramref name="frames"/> Samples nach dem Beginn des Abschnitts.</summary>
    internal double BeatAt(double frames) => _transportBeat + (frames * _tempo / (60.0 * SampleRate));

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        int chunks = (Math.Max(MinimumCapacityFrames, maximumBlockSize) / NebulaVoice.ChunkSize) + 2;
        _globalLfoValues = [new double[chunks], new double[chunks], new double[chunks]];
        _globalStepValues = new double[chunks];
        _drive.Prepare(sampleRate, maximumBlockSize);
        _chorus.Prepare(sampleRate, maximumBlockSize);
        _delay.Prepare(sampleRate, maximumBlockSize);
        _reverb.Prepare(sampleRate, maximumBlockSize);
        Live.Prepare(sampleRate);
        prepareLive(Math.Max(MinimumCapacityFrames, maximumBlockSize));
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
        Live.Clear();
        _sharedSeconds = 0.0;
        _songSeconds = 0.0;
        Array.Clear(_effectModulation);
        _grainCount = 0;
        _eventCount = 0;
        _renderedFrames = 0;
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

    internal double PitchBendSemitones(NebulaVoice voice) => (GlobalPitchBend * _parameters.PitchBendRange) + (NotePitchBend(voice) * _parameters.MpePitchBendRange) + NotePitch(voice);

    internal double PressureOf(NebulaVoice voice) => NotePressure(voice);

    internal double SlideOf(NebulaVoice voice) => NoteSlide(voice);

    internal double GlobalLfo(int lfoIndex, int chunkIndex) => _globalLfoValues[lfoIndex][Math.Clamp(chunkIndex, 0, _globalLfoValues[lfoIndex].Length - 1)];

    internal double GlobalStep(int chunkIndex) => _globalStepValues[Math.Clamp(chunkIndex, 0, _globalStepValues.Length - 1)];

    /// <summary>Zeit des Laufs in Sekunden zu Beginn des Blocks: gemeinsam oder nach der Position im Song.</summary>
    internal double ScanClock(NebulaScope scope) => scope == NebulaScope.Song ? _songSeconds : _sharedSeconds;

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
            // Nach einer Pause beginnt der gemeinsame Lauf von vorn: Wiedergabe und Export klingen gleich.
            _sharedSeconds = 0.0;
        }

        _lastNote = _playedNote;
        _playedNote = noteNumber;
    }

    /// <inheritdoc />
    protected override void OnRenderStarting(int frameCount)
    {
        NebulaParameters parameters = _parameters;
        fetchLive(frameCount);
        int chunks = Math.Min(((frameCount + NebulaVoice.ChunkSize - 1) / NebulaVoice.ChunkSize), _globalStepValues.Length);
        for (int chunk = 0; chunk < chunks; chunk++)
        {
            double seconds = Math.Min(NebulaVoice.ChunkSize, frameCount - (chunk * NebulaVoice.ChunkSize)) / SampleRate;
            for (int index = 0; index < NebulaParameters.LfoCount; index++)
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
        NebulaParameters parameters = _parameters;
        NebulaVoice? voice = newest();
        double blockSeconds = leftChannel.Length / SampleRate;
        _sharedSeconds += blockSeconds;
        _songSeconds += blockSeconds;
        _transportBeat += blockSeconds * _tempo / 60.0;
        Volatile.Write(ref _renderedFrames, _renderedFrames + leftChannel.Length);
        double step = leftChannel.IsEmpty ? 0.0 : (_outputGain - _smoothedGain) / leftChannel.Length;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            _smoothedGain += step;
            leftChannel[frame] *= (float)_smoothedGain;
            rightChannel[frame] *= (float)_smoothedGain;
        }

        processEffects(parameters, voice, leftChannel, rightChannel);
    }

    private static double gainOf(NebulaParameters parameters)
        => OutputHeadroom * parameters.Volume * AudioMath.DecibelsToGain(parameters.OutputTrimDecibels);

    private NebulaVoice? newest()
    {
        NebulaVoice? found = null;
        foreach (NebulaVoice voice in Voices)
        {
            if (voice.IsActive && (found is null || voice.StartOrder > found.StartOrder))
            {
                found = voice;
            }
        }

        return found;
    }

    // Verzerrung → Chorus → Delay → Hall, dieselben Bausteine wie bei AF Wave. Die Modulation kommt von der zuletzt
    // angeschlagenen Stimme; klingt keine mehr, bleibt der letzte Wert stehen, damit Fahnen nicht springen.
    private void processEffects(NebulaParameters parameters, NebulaVoice? voice, Span<float> leftChannel, Span<float> rightChannel)
    {
        if (voice is not null)
        {
            for (int slot = 0; slot < _effectModulation.Length; slot++)
            {
                _effectModulation[slot] = voice.Modulation(NebulaModDestination.FxDrive + slot);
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
