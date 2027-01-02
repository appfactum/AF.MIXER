using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.General;

/// <summary>
/// AF GMSynth: spielt einen Klang der Projekt-Klangbank (SoundFont oder DLS) – so wie der MIDI-Synthesizer in Windows,
/// aber mit wählbarer Bank, mehr Stimmen, sauberer Interpolation sowie Hall und Chorus. Eine Spur spielt einen Klang
/// oder ein Schlagzeug-Set.
/// </summary>
public sealed class GmSynth : PolyphonicInstrument<GmVoice>
{
    /// <summary>Höchste Stimmenzahl.</summary>
    public const int MaximumVoices = 512;

    /// <summary>Stimmen in der Betriebsart „Wie Windows“.</summary>
    public const int CompatibleVoices = 32;

    /// <summary>Schichten (Zonen) je Note.</summary>
    internal const int LayersPerVoice = 6;

    private const double MasterGain = 0.7;

    private readonly BiquadFilter[] _compatibleFilters = [new(), new(), new(), new()];
    private readonly GmReverb _reverb = new();
    private readonly GmChorus _chorus = new();
    private GmSynthParameters _parameters;
    private float[] _reverbBus = [];
    private float[] _chorusBus = [];
    private int _busLength;
    private int _lastNote = -1;
    private double _sampleRate = 48_000.0;

    /// <summary>Erzeugt das Instrument aus vorbereiteten Einstellungen (<see cref="PrepareForPlaying(GmSynthParameters)"/>).</summary>
    public GmSynth(GmSynthParameters parameters)
        : base(VoiceCountFor(parameters), () => new GmVoice())
    {
        ArgumentNullException.ThrowIfNull(parameters);
        _parameters = parameters;
        foreach (GmVoice voice in Voices)
        {
            voice.Owner = this;
        }
    }

    /// <summary>Hinweis für die Oberfläche: „no-bank“, wenn keine Bank einen Klang liefert, „fallback“ bei Ersatzklang.</summary>
    public string? LoadProblem => _parameters.PreparedZones.Count == 0 ? "no-bank" : _parameters.PreparedIsFallback ? "fallback" : null;

    /// <summary>Stimmenzahl dieses Instruments.</summary>
    public int VoiceCapacity => Voices.Length;

    internal GmSynthParameters Parameters => _parameters;

    internal IReadOnlyList<SampleZone> Zones => _parameters.PreparedZones;

    internal bool IsCompatible => _parameters.PreparedMode == GmSynthMode.Compatible;

    internal double BendSemitones(GmVoice voice) => (GlobalPitchBend * _parameters.BendRangeSemitones) + NotePitch(voice);

    internal double ModWheel => ModulationWheelPosition;

    internal bool HasEffects => !IsCompatible && _parameters.UseInternalEffects;

    internal Span<float> ReverbBus => _reverbBus.AsSpan(0, _busLength);

    internal Span<float> ChorusBus => _chorusBus.AsSpan(0, _busLength);

    /// <summary>
    /// Bereitet Einstellungen zum Spielen vor: sucht den Klang in der Projekt-Bank und merkt Zonen, Betriebsart und
    /// Stimmenzahl. Legt Speicher an und liest gegebenenfalls Samples – nie im Audio-Thread aufrufen.
    /// </summary>
    public static GmSynthParameters PrepareForPlaying(GmSynthParameters parameters)
        => PrepareForPlaying(parameters, GmBankHost.Current, GmBankHost.Mode, GmBankHost.VoiceLimit, GmBankHost.BankSelect);

    /// <summary>Wie <see cref="PrepareForPlaying(GmSynthParameters)"/>, aber mit ausdrücklich genannter Bank und Betriebsart.</summary>
    public static GmSynthParameters PrepareForPlaying(GmSynthParameters parameters, GmBankSet bankSet, GmSynthMode mode, int voiceLimit, GmBankSelectMode bankSelect)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(bankSet);
        parameters.Normalize();
        (int bank, bool isDrums) = GmBankSelect.Resolve(bankSelect, parameters.BankMsb, parameters.BankLsb, parameters.IsDrums);
        GmResolvedPreset? resolved = bankSet.Resolve(bank, parameters.Program, isDrums);
        parameters.PreparedZones = resolved?.Zones ?? [];
        parameters.PreparedSoundName = resolved?.Preset.Name ?? string.Empty;
        parameters.PreparedBankName = resolved?.Bank.Name ?? string.Empty;
        parameters.PreparedIsFallback = resolved?.IsFallback ?? false;
        parameters.PreparedMode = mode;
        parameters.PreparedVoiceLimit = mode == GmSynthMode.Compatible ? CompatibleVoices : Math.Clamp(voiceLimit, CompatibleVoices, MaximumVoices);
        return parameters;
    }

    /// <summary>Übernimmt neue, vorbereitete Einstellungen (ohne Speicher anzulegen; klingende Noten laufen weiter).</summary>
    public void LoadParameters(GmSynthParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        _parameters = parameters;
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _sampleRate = sampleRate;
        int length = Math.Max(64, maximumBlockSize);
        _reverbBus = new float[length];
        _chorusBus = new float[length];
        _reverb.Prepare(sampleRate);
        _chorus.Prepare(sampleRate);
        foreach (BiquadFilter filter in _compatibleFilters)
        {
            filter.Configure(BiquadFilterType.LowPass, Math.Min(9_500.0, sampleRate * 0.45), 0.707, sampleRate);
            filter.Reset();
        }
    }

    /// <inheritdoc />
    public override void Reset()
    {
        base.Reset();
        _lastNote = -1;
        _reverb.Reset();
        _chorus.Reset();
        foreach (BiquadFilter filter in _compatibleFilters)
        {
            filter.Reset();
        }
    }

    /// <summary>Verstummt Schichten der genannten Ausschlussgruppe (z. B. offene Hi-Hat, wenn die geschlossene kommt).</summary>
    internal void Choke(int groupNumber, GmVoice except)
    {
        foreach (GmVoice voice in Voices)
        {
            if (!ReferenceEquals(voice, except) && voice.IsActive)
            {
                voice.ChokeGroup(groupNumber);
            }
        }
    }

    internal int TakeLastNote(int noteNumber)
    {
        int previous = _lastNote;
        _lastNote = noteNumber;
        return previous;
    }

    /// <inheritdoc />
    protected override void OnRenderStarting(int frameCount)
    {
        // Größere Blöcke als angekündigt kommen nicht vor; sicherheitshalber bleiben die Effektwege dann stumm.
        _busLength = Math.Min(frameCount, _reverbBus.Length);
        _reverbBus.AsSpan(0, _busLength).Clear();
        _chorusBus.AsSpan(0, _busLength).Clear();
    }

    /// <inheritdoc />
    protected override void ProcessOutput(Span<float> leftChannel, Span<float> rightChannel)
    {
        if (HasEffects)
        {
            int count = Math.Min(_busLength, leftChannel.Length);
            _chorus.ProcessAdding(_chorusBus.AsSpan(0, count), leftChannel[..count], rightChannel[..count]);
            _reverb.ProcessAdding(_reverbBus.AsSpan(0, count), leftChannel[..count], rightChannel[..count]);
        }

        float gain = (float)(_parameters.Volume * _parameters.Volume * MasterGain);
        for (int index = 0; index < leftChannel.Length; index++)
        {
            leftChannel[index] *= gain;
            rightChannel[index] *= gain;
        }

        if (IsCompatible)
        {
            _compatibleFilters[0].ProcessBlock(leftChannel);
            _compatibleFilters[1].ProcessBlock(leftChannel);
            _compatibleFilters[2].ProcessBlock(rightChannel);
            _compatibleFilters[3].ProcessBlock(rightChannel);
        }
    }

    private static int VoiceCountFor(GmSynthParameters? parameters)
        => parameters is null ? 64
            : parameters.PreparedMode == GmSynthMode.Compatible ? CompatibleVoices
            : Math.Clamp(parameters.PreparedVoiceLimit, CompatibleVoices, MaximumVoices);
}

/// <summary>Eine Note des AF GMSynth: bis zu sechs Schichten (Zonen) der Bank, die zusammen klingen.</summary>
public sealed class GmVoice : PolyphonicVoice
{
    private const int ChunkSize = 32;
    private const double ChokeSeconds = 0.006;
    private const double FloorDecibels = -100.0;

    private readonly Layer[] _layers = [.. Enumerable.Range(0, GmSynth.LayersPerVoice).Select(_ => new Layer())];
    private double _sampleRate = 48_000.0;
    private bool _isReleasing;
    private double _glideSemitones;
    private double _glideStep;
    private double _age;

    internal GmSynth? Owner { get; set; }

    /// <inheritdoc />
    public override bool IsActive
    {
        get
        {
            foreach (Layer layer in _layers)
            {
                if (layer.IsActive)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <inheritdoc />
    public override bool IsReleasing => _isReleasing;

    /// <inheritdoc />
    public override void Prepare(double sampleRate) => _sampleRate = sampleRate;

    /// <inheritdoc />
    public override void Start(int noteNumber, float velocity, bool isStolen)
    {
        foreach (Layer layer in _layers)
        {
            layer.Stop();
        }

        _isReleasing = false;
        _age = 0.0;
        if (Owner is not { } owner)
        {
            return;
        }

        GmSynthParameters parameters = owner.Parameters;
        int previousNote = owner.TakeLastNote(noteNumber);
        double glideSeconds = parameters.IsDrums ? 0.0 : parameters.PortamentoMilliseconds / 1_000.0;
        _glideSemitones = glideSeconds > 0.0 && previousNote >= 0 ? previousNote - noteNumber : 0.0;
        _glideStep = glideSeconds > 0.0 ? -_glideSemitones / (glideSeconds * _sampleRate) : 0.0;

        int midiVelocity = Math.Clamp((int)Math.Round(velocity * 127f), 1, 127);
        IReadOnlyList<SampleZone> zones = owner.Zones;
        int layerIndex = 0;
        for (int zoneIndex = 0; zoneIndex < zones.Count && layerIndex < _layers.Length; zoneIndex++)
        {
            SampleZone zone = zones[zoneIndex];
            if (zone.Trigger != SampleTrigger.Attack || !zone.Matches(noteNumber, midiVelocity, 0, 0.0))
            {
                continue;
            }

            if (zone.OffByGroupNumber > 0)
            {
                owner.Choke(zone.OffByGroupNumber, this);
            }

            _layers[layerIndex++].Start(zone, noteNumber, midiVelocity, velocity, _sampleRate);
        }
    }

    /// <inheritdoc />
    public override void Release()
    {
        _isReleasing = true;
        foreach (Layer layer in _layers)
        {
            layer.Release();
        }
    }

    /// <inheritdoc />
    public override void Silence()
    {
        _isReleasing = false;
        foreach (Layer layer in _layers)
        {
            layer.Stop();
        }
    }

    internal void ChokeGroup(int groupNumber)
    {
        foreach (Layer layer in _layers)
        {
            if (layer.IsActive && layer.Zone is { } zone && zone.GroupNumber == groupNumber)
            {
                layer.Choke(_sampleRate);
            }
        }
    }

    /// <inheritdoc />
    public override void RenderAdding(Span<float> leftChannel, Span<float> rightChannel)
    {
        if (Owner is not { } owner)
        {
            return;
        }

        GmSynthParameters parameters = owner.Parameters;
        bool hasEffects = owner.HasEffects;
        Span<float> reverbBus = owner.ReverbBus;
        Span<float> chorusBus = owner.ChorusBus;
        int frameCount = leftChannel.Length;
        for (int offset = 0; offset < frameCount; offset += ChunkSize)
        {
            int count = Math.Min(ChunkSize, frameCount - offset);
            double staticSemitones = (parameters.IsDrums ? 0.0 : parameters.TransposeSemitones) + (parameters.FineCents / 100.0) + owner.BendSemitones(this) + _glideSemitones;
            foreach (Layer layer in _layers)
            {
                if (!layer.IsActive)
                {
                    continue;
                }

                bool sendsFit = hasEffects && offset + count <= reverbBus.Length;
                layer.Render(
                    leftChannel.Slice(offset, count),
                    rightChannel.Slice(offset, count),
                    sendsFit ? reverbBus.Slice(offset, count) : default,
                    sendsFit ? chorusBus.Slice(offset, count) : default,
                    parameters,
                    staticSemitones,
                    owner.ModWheel,
                    _age,
                    IsKeyHeld || IsSustainedByPedal,
                    owner.IsCompatible);
            }

            _age += count / _sampleRate;
            if (_glideSemitones != 0.0)
            {
                double next = _glideSemitones + (_glideStep * count);
                _glideSemitones = Math.Sign(next) != Math.Sign(_glideSemitones) ? 0.0 : next;
            }
        }
    }

    private enum Stage
    {
        Off,
        Delay,
        Attack,
        Hold,
        Decay,
        Sustain,
        Release,
    }

    // Eine Schicht: ein Sample mit Tonhöhe, Lautstärke-Hüllkurve, Filter, Vibrato und Effekt-Anteilen.
    private sealed class Layer
    {
        private readonly BiquadFilter _filter = new();
        private double _sampleRate = 48_000.0;
        private double _position;
        private double _baseSemitones;
        private double _rateRatio;
        private Stage _stage;
        private double _stageTime;
        private double _amplitude;
        private double _levelDecibels;
        private double _releaseRate;
        private double _lastGain;
        private double _gainLeft;
        private double _gainRight;
        private double _modEnvelope;
        private double _modReleaseStart;
        private double _modTime;
        private bool _isReleaseRateOpen;
        private double _lfoPhase;
        private double _configuredCutoff;
        private bool _hasFilter;
        private bool _isReleased;
        private bool _isChoked;

        public bool IsActive => _stage != Stage.Off;

        public SampleZone? Zone { get; private set; }

        public void Start(SampleZone zone, int noteNumber, int midiVelocity, float velocity, double sampleRate)
        {
            Zone = zone;
            _sampleRate = sampleRate;
            _position = zone.StartIndex;
            _baseSemitones = ((noteNumber - zone.RootKey) * zone.KeyTrackingCents / 100.0) + (zone.TuneCents / 100.0);
            _rateRatio = zone.Sample.SampleRate / sampleRate;
            _stage = zone.DelaySeconds > 0.0 ? Stage.Delay : Stage.Attack;
            _stageTime = 0.0;
            _amplitude = 0.0;
            _levelDecibels = 0.0;
            _lastGain = 0.0;
            _modEnvelope = 0.0;
            _modReleaseStart = 0.0;
            _modTime = 0.0;
            _isReleaseRateOpen = false;
            _lfoPhase = 0.0;
            _isReleased = false;
            _isChoked = false;
            _configuredCutoff = 0.0;
            _hasFilter = false;
            _filter.Reset();

            double gain = zone.VelocityGain(midiVelocity, velocity) * Math.Pow(10.0, zone.VolumeDecibels / 20.0);
            double angle = (Math.Clamp(zone.Pan, -1.0, 1.0) + 1.0) * Math.PI / 4.0;
            _gainLeft = gain * Math.Cos(angle) * Math.Sqrt(2.0);
            _gainRight = gain * Math.Sin(angle) * Math.Sqrt(2.0);
        }

        public void Release()
        {
            if (_stage is Stage.Off or Stage.Release)
            {
                return;
            }

            _isReleased = true;
            _modReleaseStart = _modEnvelope;
            _levelDecibels = _amplitude > 0.0 ? Math.Max(FloorDecibels, 20.0 * Math.Log10(_amplitude)) : FloorDecibels;
            _stage = Stage.Release;
            _stageTime = 0.0;
            _isReleaseRateOpen = true;
        }

        public void Choke(double sampleRate)
        {
            if (_stage == Stage.Off)
            {
                return;
            }

            _sampleRate = sampleRate;
            Release();
            _isChoked = true;
            _isReleaseRateOpen = true;
        }

        public void Stop()
        {
            _stage = Stage.Off;
            Zone = null;
        }

        public void Render(Span<float> left, Span<float> right, Span<float> reverb, Span<float> chorus, GmSynthParameters parameters, double staticSemitones, double modWheel, double age, bool isKeyHeld, bool isCompatible)
        {
            if (Zone is not { } zone)
            {
                _stage = Stage.Off;
                return;
            }

            int count = left.Length;
            double seconds = count / _sampleRate;

            // Lautstärke-Hüllkurve: Zielwert am Ende dieses Abschnitts.
            double target = AdvanceEnvelope(zone, parameters, seconds);
            AdvanceModEnvelope(zone, seconds);

            // Tonhöhe: Taste, Stimmung, Rad, Portamento, Vibrato, zweite Hüllkurve.
            double vibratoCents = zone.VibratoCents + (zone.ModWheelVibratoCents * modWheel);
            double semitones = _baseSemitones + staticSemitones + (zone.PitchEnvelopeCents * _modEnvelope / 100.0);
            if (vibratoCents != 0.0 && age >= zone.VibratoDelaySeconds)
            {
                _lfoPhase += zone.VibratoRateHz * seconds;
                _lfoPhase -= Math.Floor(_lfoPhase);
                semitones += Math.Sin(_lfoPhase * 2.0 * Math.PI) * vibratoCents / 100.0;
            }

            double increment = _rateRatio * Math.Pow(2.0, semitones / 12.0);
            ConfigureFilter(zone, parameters);

            float[] samples = zone.Sample.Samples;
            bool isLooping = zone.LoopMode == SampleLoopMode.Continuous || (zone.LoopMode == SampleLoopMode.Sustain && isKeyHeld && !_isReleased);
            long loopStart = zone.LoopStartIndex;
            long loopEnd = zone.LoopEndIndex;
            long end = zone.EndIndex;
            double loopLength = loopEnd - loopStart;
            double gainStep = (target - _lastGain) / count;
            double gain = _lastGain;
            bool hasSends = !reverb.IsEmpty;
            double reverbSend = hasSends ? Math.Clamp(zone.ReverbSend + parameters.Reverb, 0.0, 1.0) : 0.0;
            double chorusSend = hasSends ? Math.Clamp(zone.ChorusSend + parameters.Chorus, 0.0, 1.0) : 0.0;
            double position = _position;
            for (int index = 0; index < count; index++)
            {
                if (isLooping)
                {
                    if (position >= loopEnd)
                    {
                        position = loopStart + ((position - loopStart) % loopLength);
                    }
                }
                else if (position >= end - 1)
                {
                    _stage = Stage.Off;
                    break;
                }

                long whole = (long)position;
                double fraction = position - whole;
                double value;
                if (isCompatible)
                {
                    double first = samples[whole];
                    double second = SampleAt(samples, whole + 1, loopStart, loopEnd, end, isLooping);
                    value = first + ((second - first) * fraction);
                }
                else
                {
                    double before = SampleAt(samples, whole - 1, loopStart, loopEnd, end, isLooping);
                    double first = samples[whole];
                    double second = SampleAt(samples, whole + 1, loopStart, loopEnd, end, isLooping);
                    double after = SampleAt(samples, whole + 2, loopStart, loopEnd, end, isLooping);
                    double a = ((3.0 * (first - second)) - before + after) * 0.5;
                    double b = (2.0 * second) + before - ((5.0 * first) + after) * 0.5;
                    double c = (second - before) * 0.5;
                    value = (((((a * fraction) + b) * fraction) + c) * fraction) + first;
                }

                if (_hasFilter)
                {
                    value = _filter.Process(value);
                }

                gain += gainStep;
                value *= gain;
                left[index] += (float)(value * _gainLeft);
                right[index] += (float)(value * _gainRight);
                if (hasSends)
                {
                    double mono = value * (_gainLeft + _gainRight) * 0.5;
                    reverb[index] += (float)(mono * reverbSend);
                    chorus[index] += (float)(mono * chorusSend);
                }

                position += increment;
            }

            _position = position;
            _lastGain = target;
            if (_hasFilter)
            {
                _filter.FlushDenormals();
            }

            if (_stage == Stage.Release && _levelDecibels <= FloorDecibels)
            {
                _stage = Stage.Off;
            }
        }

        private static double SampleAt(float[] samples, long index, long loopStart, long loopEnd, long end, bool isLooping)
        {
            if (isLooping)
            {
                if (index >= loopEnd)
                {
                    index = loopStart + (index - loopEnd);
                }
            }
            else if (index >= end)
            {
                return 0.0;
            }

            return index < 0 || index >= samples.Length ? 0.0 : samples[index];
        }

        // Anstieg linear im Pegel, Abfall und Ausklang linear in dB (wie SoundFont und DLS es beschreiben: die Zeit
        // gilt für 100 dB Weg).
        private double AdvanceEnvelope(SampleZone zone, GmSynthParameters parameters, double seconds)
        {
            _stageTime += seconds;
            switch (_stage)
            {
                case Stage.Delay:
                    if (_stageTime >= zone.DelaySeconds)
                    {
                        _stage = Stage.Attack;
                        _stageTime = 0.0;
                    }

                    _amplitude = 0.0;
                    break;
                case Stage.Attack:
                    double attack = zone.AttackSeconds + (parameters.Attack * parameters.Attack * 2.0);
                    _amplitude = attack <= 0.0015 ? 1.0 : Math.Min(1.0, _stageTime / attack);
                    if (_amplitude >= 1.0)
                    {
                        _stage = zone.HoldSeconds > 0.0 ? Stage.Hold : Stage.Decay;
                        _stageTime = 0.0;
                        _levelDecibels = 0.0;
                    }

                    break;
                case Stage.Hold:
                    _amplitude = 1.0;
                    if (_stageTime >= zone.HoldSeconds)
                    {
                        _stage = Stage.Decay;
                        _stageTime = 0.0;
                    }

                    break;
                case Stage.Decay:
                    double sustainDecibels = zone.SustainLevel <= 0.00001 ? FloorDecibels : Math.Max(FloorDecibels, 20.0 * Math.Log10(zone.SustainLevel));
                    _levelDecibels -= 100.0 * seconds / Math.Max(0.001, zone.DecaySeconds);
                    if (_levelDecibels <= sustainDecibels)
                    {
                        _levelDecibels = sustainDecibels;
                        _stage = Stage.Sustain;
                    }

                    _amplitude = _levelDecibels <= FloorDecibels ? 0.0 : Math.Pow(10.0, _levelDecibels / 20.0);
                    if (_stage == Stage.Sustain && _amplitude <= 0.0)
                    {
                        _stage = Stage.Off;
                    }

                    break;
                case Stage.Sustain:
                    break;
                case Stage.Release:
                    if (_isReleaseRateOpen)
                    {
                        _isReleaseRateOpen = false;
                        double release = _isChoked ? ChokeSeconds : Math.Clamp(zone.ReleaseSeconds * Math.Pow(4.0, parameters.Release), 0.005, 60.0);
                        _releaseRate = 100.0 / release;
                    }

                    _levelDecibels -= _releaseRate * seconds;
                    _amplitude = _levelDecibels <= FloorDecibels ? 0.0 : Math.Pow(10.0, _levelDecibels / 20.0);
                    break;
            }

            return _amplitude;
        }

        // Zweite Hüllkurve (Filter, Tonhöhe): linear auf 1, dann linear auf den Haltepegel, nach dem Loslassen auf 0.
        private void AdvanceModEnvelope(SampleZone zone, double seconds)
        {
            if (zone.FilterEnvelopeCents == 0.0 && zone.PitchEnvelopeCents == 0.0)
            {
                return;
            }

            if (_isReleased)
            {
                double release = Math.Max(0.005, zone.ModEnvelopeReleaseSeconds);
                _modEnvelope = Math.Max(0.0, _modEnvelope - (Math.Max(_modReleaseStart, 0.0001) * seconds / release));
                return;
            }

            _modTime += seconds;
            double attack = zone.ModEnvelopeAttackSeconds;
            if (_modTime < attack)
            {
                _modEnvelope = _modTime / attack;
                return;
            }

            double decay = Math.Max(0.005, zone.ModEnvelopeDecaySeconds);
            _modEnvelope = Math.Max(zone.ModEnvelopeSustainLevel, 1.0 - ((_modTime - attack) / decay));
        }

        // Filter der Zone, verschoben durch „Helligkeit“ (0,5 = wie in der Bank) und die zweite Hüllkurve.
        private void ConfigureFilter(SampleZone zone, GmSynthParameters parameters)
        {
            double brightness = (parameters.Brightness - 0.5) * 2.0;
            double zoneCutoff = zone.FilterCutoffHz > 0.0 ? zone.FilterCutoffHz : 20_000.0;
            if (zone.FilterCutoffHz <= 0.0 && brightness >= 0.0 && zone.FilterEnvelopeCents == 0.0)
            {
                _hasFilter = false;
                return;
            }

            double octaves = (brightness >= 0.0 ? brightness * 3.0 : brightness * 5.0) + (zone.FilterEnvelopeCents * _modEnvelope / 1_200.0);
            double cutoff = Math.Clamp(zoneCutoff * Math.Pow(2.0, octaves), 60.0, _sampleRate * 0.45);
            if (cutoff >= 19_000.0 || cutoff >= _sampleRate * 0.44)
            {
                _hasFilter = false;
                return;
            }

            if (!_hasFilter || Math.Abs(cutoff - _configuredCutoff) > _configuredCutoff * 0.01)
            {
                _filter.Configure(BiquadFilterType.LowPass, cutoff, Math.Clamp(zone.FilterQuality, 0.5, 8.0), _sampleRate);
                _configuredCutoff = cutoff;
            }

            _hasFilter = true;
        }
    }
}

/// <summary>Einfacher, dichter Hall für AF GMSynth (acht Kammfilter und vier Allpässe je Seite).</summary>
internal sealed class GmReverb
{
    private static readonly int[] CombLengths = [1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617];
    private static readonly int[] AllpassLengths = [556, 441, 341, 225];
    private const int StereoSpread = 23;
    private const float Feedback = 0.84f;
    private const float Damping = 0.25f;
    private const float InputGain = 0.03f;
    private const float WetGain = 2.2f;

    private float[][] _combs = [];
    private float[][] _allpasses = [];
    private readonly int[] _combPositions = new int[16];
    private readonly float[] _combStates = new float[16];
    private readonly int[] _allpassPositions = new int[8];

    public void Prepare(double sampleRate)
    {
        double scale = sampleRate / 44_100.0;
        _combs = new float[16][];
        _allpasses = new float[8][];
        for (int index = 0; index < 8; index++)
        {
            _combs[index] = new float[Math.Max(8, (int)(CombLengths[index] * scale))];
            _combs[index + 8] = new float[Math.Max(8, (int)((CombLengths[index] + StereoSpread) * scale))];
        }

        for (int index = 0; index < 4; index++)
        {
            _allpasses[index] = new float[Math.Max(4, (int)(AllpassLengths[index] * scale))];
            _allpasses[index + 4] = new float[Math.Max(4, (int)((AllpassLengths[index] + StereoSpread) * scale))];
        }

        Reset();
    }

    public void Reset()
    {
        foreach (float[] comb in _combs)
        {
            Array.Clear(comb);
        }

        foreach (float[] allpass in _allpasses)
        {
            Array.Clear(allpass);
        }

        Array.Clear(_combPositions);
        Array.Clear(_combStates);
        Array.Clear(_allpassPositions);
    }

    public void ProcessAdding(ReadOnlySpan<float> input, Span<float> left, Span<float> right)
    {
        if (_combs.Length == 0)
        {
            return;
        }

        for (int index = 0; index < input.Length; index++)
        {
            float dry = input[index] * InputGain;
            float wetLeft = 0f;
            float wetRight = 0f;
            for (int comb = 0; comb < 16; comb++)
            {
                float[] buffer = _combs[comb];
                int position = _combPositions[comb];
                float output = buffer[position];
                float state = (output * (1f - Damping)) + (_combStates[comb] * Damping);
                _combStates[comb] = Math.Abs(state) < 1e-20f ? 0f : state;
                buffer[position] = dry + (state * Feedback);
                _combPositions[comb] = position + 1 >= buffer.Length ? 0 : position + 1;
                if (comb < 8)
                {
                    wetLeft += output;
                }
                else
                {
                    wetRight += output;
                }
            }

            for (int allpass = 0; allpass < 8; allpass++)
            {
                float[] buffer = _allpasses[allpass];
                int position = _allpassPositions[allpass];
                float buffered = buffer[position];
                float value = allpass < 4 ? wetLeft : wetRight;
                float output = buffered - value;
                buffer[position] = value + (buffered * 0.5f);
                _allpassPositions[allpass] = position + 1 >= buffer.Length ? 0 : position + 1;
                if (allpass < 4)
                {
                    wetLeft = output;
                }
                else
                {
                    wetRight = output;
                }
            }

            left[index] += wetLeft * WetGain;
            right[index] += wetRight * WetGain;
        }
    }
}

/// <summary>Stereo-Chorus für AF GMSynth: eine Verzögerung, die links und rechts versetzt schwingt.</summary>
internal sealed class GmChorus
{
    private const double BaseSeconds = 0.012;
    private const double DepthSeconds = 0.004;
    private const double RateHz = 0.6;
    private const float WetGain = 0.9f;

    private float[] _buffer = [];
    private int _writePosition;
    private double _phase;
    private double _sampleRate = 48_000.0;

    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _buffer = new float[(int)(sampleRate * 0.05) + 8];
        Reset();
    }

    public void Reset()
    {
        Array.Clear(_buffer);
        _writePosition = 0;
        _phase = 0.0;
    }

    public void ProcessAdding(ReadOnlySpan<float> input, Span<float> left, Span<float> right)
    {
        if (_buffer.Length == 0)
        {
            return;
        }

        double phaseStep = RateHz / _sampleRate;
        for (int index = 0; index < input.Length; index++)
        {
            _buffer[_writePosition] = input[index];
            double leftDelay = (BaseSeconds + (DepthSeconds * Math.Sin(_phase * 2.0 * Math.PI))) * _sampleRate;
            double rightDelay = (BaseSeconds + (DepthSeconds * Math.Cos(_phase * 2.0 * Math.PI))) * _sampleRate;
            left[index] += Read(leftDelay) * WetGain;
            right[index] += Read(rightDelay) * WetGain;
            _writePosition = _writePosition + 1 >= _buffer.Length ? 0 : _writePosition + 1;
            _phase += phaseStep;
            if (_phase >= 1.0)
            {
                _phase -= 1.0;
            }
        }
    }

    private float Read(double delaySamples)
    {
        double position = _writePosition - delaySamples;
        if (position < 0.0)
        {
            position += _buffer.Length;
        }

        int whole = (int)position;
        float fraction = (float)(position - whole);
        float first = _buffer[whole];
        float second = _buffer[whole + 1 >= _buffer.Length ? 0 : whole + 1];
        return first + ((second - first) * fraction);
    }
}
