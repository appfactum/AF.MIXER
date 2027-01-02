using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Saw;

/// <summary>
/// AF Saw: Stapel-Synth für große Leads, Plucks, Flächen und Akkorde. Zwei Stapel verstimmter Wellen je Stimme, Sub und
/// Rauschen, Filter, drei Hüllkurven, zwei LFOs, Matrix – und Rhythmus im Instrument: ein Gate mit 16 Schritten und
/// Pumpen im Takt. Dahinter Chorus, Delay, Hall und Mono-Bass. Zweimal rendern ergibt dasselbe.
/// </summary>
public sealed class SawSynthesizer : PolyphonicInstrument<SawVoice>, ITempoAwareInstrument, ITransportAwareInstrument
{
    /// <summary>Höchste Stimmenzahl.</summary>
    public const int MaximumVoices = 32;

    /// <summary>Gemeinsamer Pegel aller Klänge vor dem Lautstärkeregler.</summary>
    internal const double OutputHeadroom = 0.6;

    private const int MinimumCapacityFrames = 4_096;
    private const double PumpSmoothingMilliseconds = 3.0;

    private readonly HalfBandDecimator _decimatorLeft = new(95, 9.0);
    private readonly HalfBandDecimator _decimatorRight = new(95, 9.0);
    private readonly WaveLfoRuntime[] _globalLfos = [new WaveLfoRuntime(0x5A57_0001u), new WaveLfoRuntime(0x5A57_0002u)];
    private readonly PolyChorus _chorus = new();
    private readonly DelayEffect _delay = new();
    private readonly ReverbEffect _reverb = new();
    private readonly double[] _sentValues = new double[16];
    private SawParameters _parameters;
    private int _parameterVersion;
    private double _tempo = 120.0;
    private int _factor = 2;
    private double[] _mixLeft = [];
    private double[] _mixRight = [];
    private int _capacityFrames;
    private double[][] _globalLfoValues = [[], []];
    private double[] _gateLeft = [];
    private double[] _gateRight = [];
    private double[] _pump = [];
    private double[] _gateSource = [];
    private double[] _gateFilter = [];
    private double _gateSmoothLeft = 1.0;
    private double _gateSmoothRight = 1.0;
    private double _pumpSmooth = 1.0;
    private bool _isGateOnAmplitude;
    private bool _hasPump;
    private double _freeBeat;
    private double _transportBeat;
    private bool _isTransportPlaying;
    private OnePoleTpt _monoBassFilter;
    private double _effectSampleRate = 48_000.0;
    private double _trimGain = 1.0;

    /// <summary>Erzeugt das Instrument.</summary>
    public SawSynthesizer(SawParameters? parameters = null)
        : base(MaximumVoices, () => null!)
    {
        _parameters = (parameters ?? new SawParameters()).Normalize();
        for (int index = 0; index < Voices.Length; index++)
        {
            Voices[index] = new SawVoice(this, index);
        }

        _trimGain = AudioMath.DecibelsToGain(_parameters.OutputTrimDecibels);

        Array.Fill(_sentValues, double.NaN);
    }

    /// <summary>Aktuelle Parameter.</summary>
    public SawParameters Parameters => _parameters;

    /// <summary>Überabtastung des Klangkerns (1 oder 2).</summary>
    public int OversamplingFactor => _factor;

    /// <summary>Tempo in BPM.</summary>
    public double Tempo => _tempo;

    /// <summary>Die Stimmen (für Anzeige und Tests, nicht für den Echtzeit-Thread).</summary>
    public IReadOnlyList<SawVoice> VoiceList => Voices;

    /// <summary>Schritt des Gates, der gerade läuft (Anzeige); −1, wenn das Gate aus ist.</summary>
    public int CurrentGateStep { get; private set; } = -1;

    /// <summary>Stand des Pumpens 0 (ganz abgesenkt) … 1 (offen), für die Anzeige.</summary>
    public double CurrentPumpLevel { get; private set; } = 1.0;

    /// <summary>Stand des Gates 0 (Pause) … 1 (offen), für die Anzeige.</summary>
    public double CurrentGateLevel { get; private set; } = 1.0;

    /// <summary>Wie viel Hall gerade wirkt (0 … 1, für Anzeige und Tests).</summary>
    internal double EffectiveReverbMix { get; private set; }

    internal SawParameters Current => _parameters;

    internal int ParameterVersion => _parameterVersion;

    internal int Factor => _factor;

    internal double OversampledRate => SampleRate * _factor;

    internal double[] MixLeft => _mixLeft;

    internal double[] MixRight => _mixRight;

    internal int CapacityFrames => _capacityFrames;

    internal bool IsAnyKeyHeld { get; private set; }

    internal double ModulationWheel => ModulationWheelPosition;

    internal double Breath => BreathPosition;

    internal double GlobalBend => GlobalPitchBend;

    /// <inheritdoc />
    protected override int VoiceLimit => _parameters.VoiceCount;

    /// <inheritdoc />
    protected override PolyphonicPlayMode PlayMode => _parameters.PlayMode;

    /// <inheritdoc />
    protected override VoiceAllocation Allocation => VoiceAllocation.Rotate;

    /// <inheritdoc />
    protected override bool IsMpeEnabled => _parameters.IsMpeEnabled;

    /// <inheritdoc />
    public override double MpePitchBendSemitones => _parameters.MpePitchBendRange;

    /// <summary>
    /// Bereitet Parameter für den Echtzeit-Thread vor: löst den Morph des Pads auf und begrenzt alle Werte. Außerhalb des
    /// Echtzeit-Threads aufrufen.
    /// </summary>
    public static SawParameters PrepareForPlaying(SawParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return SawMorph.Resolve(parameters.Normalize()).Normalize();
    }

    /// <summary>Übernimmt neue (begrenzte) Parameter – im Echtzeit-Thread ohne Allokation.</summary>
    public void LoadParameters(SawParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        _parameters = parameters;
        _parameterVersion++;
        _trimGain = AudioMath.DecibelsToGain(parameters.OutputTrimDecibels);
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
    public double LiveModulation(SawModDestination destination)
    {
        SawVoice? newest = Newest();
        return newest is null ? double.NaN : newest.Modulation(destination);
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        _capacityFrames = Math.Max(MinimumCapacityFrames, maximumBlockSize);
        _mixLeft = new double[_capacityFrames * 2];
        _mixRight = new double[_capacityFrames * 2];
        _gateLeft = new double[_capacityFrames];
        _gateRight = new double[_capacityFrames];
        _pump = new double[_capacityFrames];
        int chunks = (_capacityFrames / SawVoice.ChunkSize) + 1;
        _gateSource = new double[chunks];
        _gateFilter = new double[chunks];
        _globalLfoValues = [new double[chunks], new double[chunks]];
        _effectSampleRate = sampleRate;
        _chorus.Prepare(sampleRate);
        _delay.Prepare(sampleRate, maximumBlockSize);
        _reverb.Prepare(sampleRate, maximumBlockSize);
        Array.Fill(_sentValues, double.NaN);
        base.Prepare(sampleRate, maximumBlockSize);
        Reset();
    }

    /// <inheritdoc />
    public override void Reset()
    {
        base.Reset();
        _decimatorLeft.Reset();
        _decimatorRight.Reset();
        _chorus.Reset();
        _delay.RequestReset();
        _reverb.RequestReset();
        _monoBassFilter.Reset();
        _gateSmoothLeft = _gateSmoothRight = _pumpSmooth = 1.0;
        _freeBeat = 0.0;
        foreach (WaveLfoRuntime lfo in _globalLfos)
        {
            lfo.Restart(0.0);
        }
    }

    internal double PitchBendSemitones(SawVoice voice) => (GlobalPitchBend * _parameters.PitchBendRange) + (NotePitchBend(voice) * _parameters.MpePitchBendRange) + NotePitch(voice);

    internal double PressureOf(SawVoice voice) => NotePressure(voice);

    internal double SlideOf(SawVoice voice) => NoteSlide(voice);

    internal double GlobalLfo(int lfoIndex, int chunkIndex)
    {
        double[] values = _globalLfoValues[lfoIndex];
        return values.Length == 0 ? 0.0 : values[Math.Clamp(chunkIndex, 0, values.Length - 1)];
    }

    internal double GateSource(int chunkIndex) => _gateSource.Length == 0 ? 1.0 : _gateSource[Math.Clamp(chunkIndex, 0, _gateSource.Length - 1)];

    internal double GateFilter(int chunkIndex) => _gateFilter.Length == 0 ? 1.0 : _gateFilter[Math.Clamp(chunkIndex, 0, _gateFilter.Length - 1)];

    internal static double LfoRate(WaveLfoSettings settings, double tempo, double rateModulation)
    {
        double rate = settings.IsTempoSynced ? WaveSync.Hertz(settings.Division, tempo) : settings.RateHz;
        return rateModulation == 0.0 ? rate : rate * AudioMath.FastExp2(rateModulation * 4.0);
    }

    /// <summary>
    /// Stand des Gates an einer Stelle im Takt: Schritt, Seite und Pegel 0 … 1 vor Glättung und Tiefe. Für die
    /// Wiedergabe und die Anzeige.
    /// </summary>
    public static (int Step, double Level) GateAt(SawGateSettings gate, double beat)
    {
        ArgumentNullException.ThrowIfNull(gate);
        double position = Math.Max(0.0, beat) / WaveSync.Beats(gate.Division);
        double swing = gate.Swing * 0.5;
        double pair = position - (Math.Floor(position / 2.0) * 2.0);
        bool isOdd = pair >= 1.0 + swing;
        double fraction = isOdd ? (pair - 1.0 - swing) / (1.0 - swing) : pair / (1.0 + swing);
        long stepNumber = ((long)Math.Floor(position / 2.0) * 2) + (isOdd ? 1 : 0);
        int step = (int)(stepNumber % gate.StepCount);
        return (step, fraction < gate.Length ? gate.Steps[step] : 0.0);
    }

    /// <summary>Verlauf des Pumpens an einer Stelle im Takt: 0 (ganz abgesenkt) … 1 (offen), vor der Tiefe.</summary>
    public static double PumpAt(SawPumpSettings pump, double beat)
    {
        ArgumentNullException.ThrowIfNull(pump);
        double position = Math.Max(0.0, beat) / WaveSync.Beats(pump.Division);
        double phase = position - Math.Floor(position);
        double steepness = 14.0 - (11.0 * pump.Shape);
        return (1.0 - Math.Exp(-steepness * phase)) / (1.0 - Math.Exp(-steepness));
    }

    /// <inheritdoc />
    protected override void OnNoteStarting(int noteNumber, float velocity, bool isAnyKeyHeld)
    {
        IsAnyKeyHeld = isAnyKeyHeld;
        if (!isAnyKeyHeld)
        {
            // Erste Taste nach einer Pause: der freie Takt von Gate und Pumpen beginnt neu.
            _freeBeat = 0.0;
        }
    }

    /// <inheritdoc />
    protected override void OnRenderStarting(int frameCount)
    {
        SawParameters parameters = _parameters;
        int factor = parameters.Quality == SawQuality.High && SampleRate < 80_000.0 ? 2 : 1;
        if (factor != _factor)
        {
            _factor = factor;
            _decimatorLeft.Reset();
            _decimatorRight.Reset();
        }

        int frames = Math.Min(frameCount, _capacityFrames);
        Array.Clear(_mixLeft, 0, frames * factor);
        Array.Clear(_mixRight, 0, frames * factor);
        int chunks = Math.Min((frames + SawVoice.ChunkSize - 1) / SawVoice.ChunkSize, _globalLfoValues[0].Length);
        double seconds = SawVoice.ChunkSize / SampleRate;
        for (int lfoIndex = 0; lfoIndex < SawParameters.LfoCount; lfoIndex++)
        {
            WaveLfoSettings settings = parameters.Lfos[lfoIndex];
            if (settings.IsPerVoice)
            {
                continue;
            }

            double rate = LfoRate(settings, _tempo, 0.0);
            double[] values = _globalLfoValues[lfoIndex];
            for (int chunk = 0; chunk < chunks; chunk++)
            {
                values[chunk] = _globalLfos[lfoIndex].Advance(settings, rate, seconds);
            }
        }

        PrepareRhythm(parameters, frames);
    }

    /// <inheritdoc />
    protected override (double[] Left, double[] Right, int SamplesPerFrame)? VoiceBus => (_mixLeft, _mixRight, _factor);

    /// <inheritdoc />
    protected override void ProcessOutput(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(Math.Min(leftChannel.Length, rightChannel.Length), _capacityFrames);
        SawParameters parameters = _parameters;
        double gain = OutputHeadroom * parameters.Volume * _trimGain;
        double[] left = _mixLeft;
        double[] right = _mixRight;
        bool isGated = _isGateOnAmplitude;
        if (_factor == 2)
        {
            for (int frame = 0; frame < frameCount; frame++)
            {
                int offset = frame * 2;
                double leftSample = _decimatorLeft.Process(left[offset], left[offset + 1]) * gain;
                double rightSample = _decimatorRight.Process(right[offset], right[offset + 1]) * gain;
                leftChannel[frame] = (float)(isGated ? leftSample * _gateLeft[frame] : leftSample);
                rightChannel[frame] = (float)(isGated ? rightSample * _gateRight[frame] : rightSample);
            }
        }
        else
        {
            for (int frame = 0; frame < frameCount; frame++)
            {
                double leftSample = left[frame] * gain;
                double rightSample = right[frame] * gain;
                leftChannel[frame] = (float)(isGated ? leftSample * _gateLeft[frame] : leftSample);
                rightChannel[frame] = (float)(isGated ? rightSample * _gateRight[frame] : rightSample);
            }
        }

        ProcessEffects(parameters, leftChannel[..frameCount], rightChannel[..frameCount]);
        if (_hasPump)
        {
            for (int frame = 0; frame < frameCount; frame++)
            {
                float pump = (float)_pump[frame];
                leftChannel[frame] *= pump;
                rightChannel[frame] *= pump;
            }
        }
    }

    private SawVoice? Newest()
    {
        SawVoice? newest = null;
        foreach (SawVoice voice in Voices)
        {
            if (voice.IsActive && (newest is null || voice.StartOrder > newest.StartOrder))
            {
                newest = voice;
            }
        }

        return newest;
    }

    // Rechnet Gate und Pumpen für den Block voraus: je Sample für die Lautstärke, je Abschnitt für Filter und Matrix.
    private void PrepareRhythm(SawParameters parameters, int frames)
    {
        SawGateSettings gate = parameters.Gate;
        SawPumpSettings pump = parameters.Pump;
        double beatsPerFrame = _tempo / 60.0 / SampleRate;
        double freeStart = _freeBeat;
        _freeBeat += frames * beatsPerFrame;
        if (_freeBeat > 1e9)
        {
            _freeBeat = 0.0;
        }

        SawVoice? newest = (gate.IsEnabled || pump.IsEnabled) ? Newest() : null;
        double rhythm = parameters.RhythmAmount;

        // ---- Gate ----
        _isGateOnAmplitude = false;
        if (!gate.IsEnabled)
        {
            CurrentGateStep = -1;
            CurrentGateLevel = 1.0;
            _gateSmoothLeft = _gateSmoothRight = 1.0;
            int chunks = Math.Min((frames + SawVoice.ChunkSize - 1) / SawVoice.ChunkSize, _gateSource.Length);
            Array.Fill(_gateSource, 1.0, 0, chunks);
            Array.Fill(_gateFilter, 1.0, 0, chunks);
        }
        else
        {
            double gateStart = gate.Start == SawRhythmStart.WithBar && _isTransportPlaying ? _transportBeat : freeStart;
            double depth = Math.Clamp(gate.Depth + (newest?.Modulation(SawModDestination.GateDepth) ?? 0.0), 0.0, 1.0) * rhythm;
            double stepSeconds = WaveSync.Beats(gate.Division) * 60.0 / _tempo;
            double smoothingSeconds = 0.001 + (gate.Smoothing * 0.5 * stepSeconds);
            double coefficient = 1.0 - Math.Exp(-1.0 / (smoothingSeconds * SampleRate));
            double stereo = gate.Stereo;
            bool onAmplitude = gate.Target is SawGateTarget.Amplitude or SawGateTarget.Both;
            bool onFilter = gate.Target is SawGateTarget.Filter or SawGateTarget.Both;
            double smoothLeft = _gateSmoothLeft;
            double smoothRight = _gateSmoothRight;
            int step = 0;
            for (int frame = 0; frame < frames; frame++)
            {
                (step, double level) = GateAt(gate, gateStart + (frame * beatsPerFrame));
                double side = (step % 2 == 0 ? -1.0 : 1.0) * stereo;
                smoothLeft += ((level * (1.0 - Math.Max(0.0, side))) - smoothLeft) * coefficient;
                smoothRight += ((level * (1.0 + Math.Min(0.0, side))) - smoothRight) * coefficient;
                _gateLeft[frame] = 1.0 - (depth * (1.0 - smoothLeft));
                _gateRight[frame] = 1.0 - (depth * (1.0 - smoothRight));
                if (frame % SawVoice.ChunkSize == 0)
                {
                    int chunk = frame / SawVoice.ChunkSize;
                    if (chunk < _gateSource.Length)
                    {
                        double mono = Math.Max(smoothLeft, smoothRight);
                        _gateSource[chunk] = mono;
                        _gateFilter[chunk] = onFilter ? 1.0 - (depth * (1.0 - mono)) : 1.0;
                    }
                }
            }

            _gateSmoothLeft = smoothLeft;
            _gateSmoothRight = smoothRight;
            _isGateOnAmplitude = onAmplitude && depth > 0.0;
            CurrentGateStep = step;
            CurrentGateLevel = Math.Max(smoothLeft, smoothRight);
        }

        // ---- Pumpen ----
        _hasPump = false;
        if (!pump.IsEnabled)
        {
            _pumpSmooth = 1.0;
            CurrentPumpLevel = 1.0;
        }
        else
        {
            double pumpStart = _isTransportPlaying ? _transportBeat : freeStart;
            double depth = Math.Clamp(pump.Depth + (newest?.Modulation(SawModDestination.PumpDepth) ?? 0.0), 0.0, 1.0) * rhythm;
            double coefficient = 1.0 - Math.Exp(-1.0 / (PumpSmoothingMilliseconds * 0.001 * SampleRate));
            double smooth = _pumpSmooth;
            for (int frame = 0; frame < frames; frame++)
            {
                double target = 1.0 - (depth * (1.0 - PumpAt(pump, pumpStart + (frame * beatsPerFrame))));
                smooth += (target - smooth) * coefficient;
                _pump[frame] = smooth;
            }

            _pumpSmooth = smooth;
            _hasPump = depth > 0.0;
            CurrentPumpLevel = smooth;
        }
    }

    private void ProcessEffects(SawParameters parameters, Span<float> leftChannel, Span<float> rightChannel)
    {
        SawEffectSettings effects = parameters.Effects;

        // Mono-Bass: unterhalb der Frequenz bleibt nur die Mitte (die Seite läuft durch einen Hochpass).
        if (effects.MonoBassHz >= 20.0)
        {
            double warped = FilterMath.WarpedGain(effects.MonoBassHz, _effectSampleRate);
            double filterGain = warped / (1.0 + warped);
            for (int frame = 0; frame < leftChannel.Length; frame++)
            {
                double mid = (leftChannel[frame] + rightChannel[frame]) * 0.5;
                double side = _monoBassFilter.HighPass((leftChannel[frame] - rightChannel[frame]) * 0.5, filterGain);
                leftChannel[frame] = (float)(mid + side);
                rightChannel[frame] = (float)(mid - side);
            }
        }

        _chorus.Process(leftChannel, rightChannel, effects.Chorus.Mode, effects.Chorus.Mix, parameters.WidthScale);
        double samplesPerBeat = _effectSampleRate * 60.0 / _tempo;
        EffectTiming timing = new(_effectSampleRate, samplesPerBeat, 0, true);
        double space = parameters.SpaceOffset;
        WaveDelaySettings delay = effects.Delay;
        double delayMix = Math.Clamp((delay.IsEnabled ? delay.Mix : 0.0) + (space * 0.15), 0.0, 1.0);
        bool isDelayOn = delay.IsEnabled ? delayMix > 0.0 : delayMix > 0.001;
        double delayMilliseconds = delay.IsTempoSynced
            ? Math.Clamp(WaveSync.Beats(delay.Division) * 60_000.0 / _tempo, 1.0, 2_000.0)
            : delay.TimeMilliseconds;
        Send(_delay, 0, "sync", NoteDivisions.All.Count);
        Send(_delay, 1, "time", delayMilliseconds);
        Send(_delay, 2, "feedback", delay.Feedback * 100.0);
        Send(_delay, 3, "pingPong", delay.IsPingPong ? 1.0 : 0.0);
        Send(_delay, 4, "lowCut", 150.0);
        Send(_delay, 5, "highCut", delay.HighCutHz);
        Send(_delay, 6, "mix", delayMix * 100.0);
        _delay.IsBypassed = !isDelayOn;
        _delay.Process(leftChannel, rightChannel, timing);

        WaveReverbSettings reverb = effects.Reverb;
        double reverbMix = Math.Clamp((reverb.IsEnabled ? reverb.Mix : 0.0) + (space * 0.35), 0.0, 1.0);
        bool isReverbOn = reverb.IsEnabled ? reverbMix > 0.0 : reverbMix > 0.001;
        EffectiveReverbMix = isReverbOn ? reverbMix : 0.0;
        Send(_reverb, 7, "size", reverb.Size * 100.0);
        Send(_reverb, 8, "decay", reverb.DecaySeconds);
        Send(_reverb, 9, "damping", reverb.Damping * 100.0);
        Send(_reverb, 10, "preDelay", reverb.PreDelayMilliseconds);
        Send(_reverb, 11, "lowCut", reverb.LowCutHz);
        Send(_reverb, 12, "width", 100.0);
        Send(_reverb, 13, "mix", reverbMix * 100.0);
        _reverb.IsBypassed = !isReverbOn;
        _reverb.Process(leftChannel, rightChannel, timing);
    }

    // Nur Geänderte weitergeben: jedes Setzen lässt den Effekt seine Koeffizienten neu berechnen.
    private void Send(AudioEffect effect, int slot, string identifier, double value)
    {
        if (_sentValues[slot] != value)
        {
            _sentValues[slot] = value;
            effect.SetParameter(identifier, value);
        }
    }
}
