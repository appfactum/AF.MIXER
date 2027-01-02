using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Sampler;

/// <summary>
/// Sample-Player des AF Sampler für SF2-, SFZ- und eigene Klänge: mehrere Zonen pro Taste (Anschlagsschichten,
/// Anschlagskurven und -überblendungen), Wechselfolgen und Zufallsauswahl, Schleifen mit Überblendung, Ein- und
/// Ausblenden, Hüllkurven, Filter, Zonen beim Loslassen, gegenseitiges Abwürgen von Gruppen, Haltepedal, Mono oder
/// Poly. Gelesen wird mit kubischer Interpolation; Tonhöhe und Abtastrate werden angepasst.
/// </summary>
public sealed class Sampler : PolyphonicInstrument<SamplerVoice>, ITempoAwareInstrument
{
    /// <summary>Anzahl Stimmen.</summary>
    public const int VoiceCount = 64;

    /// <summary>Höchstzahl gleichzeitig ausgelöster Zonen pro Anschlag (und noch einmal so viele beim Loslassen).</summary>
    public const int MaximumLayersPerNote = 8;

    private readonly SampleZone[] _matchedZones = new SampleZone[MaximumLayersPerNote];
    private readonly int[] _noteOnVelocities = new int[128];
    private readonly int[] _noteHits = new int[128];
    private readonly AudioEffect?[] _effects = new AudioEffect?[SamplerToneSettings.MaximumEffects];
    private SamplerToneSettings _tone = new();
    private bool _isToneNeutral = true;
    private double _glideSeconds;
    private double _sampleRate = 48_000.0;
    private int _blockCapacity = 1_024;
    private long _renderedFrames;
    private double _freeLfoPhase;
    private readonly AnalogDrift _randomSource = new(0x5A3B);
    private IReadOnlyList<SampleZone> _zones;
    private int _matchedZoneCount;
    private long _sequenceCounter;
    private bool _isMonophonic;

    /// <summary>Erzeugt den Sampler mit Zonen (leer = stumm).</summary>
    public Sampler(IReadOnlyList<SampleZone> zones, double volume = 0.8)
        : base(VoiceCount, () => new SamplerVoice())
    {
        _zones = zones;
        Volume = volume;
        foreach (SamplerVoice voice in Voices)
        {
            voice.Owner = this;
        }
    }

    /// <summary>Erzeugt den Sampler aus vorbereiteten Parametern (<see cref="PrepareForPlaying"/>).</summary>
    public Sampler(SamplerParameters parameters)
        : this([], parameters?.Volume ?? 0.8)
    {
        LoadParameters(parameters!);
    }

    /// <summary>Was beim Vorbereiten nicht geladen werden konnte (fehlende Dateien …); null, wenn alles da ist.</summary>
    public string? LoadProblem { get; private set; }

    /// <summary>Tempo des Projekts (für Zonen im Projekttempo).</summary>
    internal double Tempo { get; private set; } = 120.0;

    /// <summary>Zeitdehner für Zonen mit gleicher Länge; null, wenn keine Zone sie braucht.</summary>
    internal SamplerStretcherPool? Stretchers { get; private set; }

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute) => Tempo = Math.Clamp(double.IsFinite(beatsPerMinute) ? beatsPerMinute : 120.0, 20.0, 400.0);

    /// <summary>Lautstärke.</summary>
    public double Volume { get; set; }

    /// <summary>Anzahl Zonen.</summary>
    public int ZoneCount => _zones.Count;

    /// <summary>Einstellungen der Seite Klang (überblendet, wenn das Pad morpht).</summary>
    internal SamplerToneSettings Tone => _tone;

    /// <summary>Die Seite Klang wirkt hörbar nichts (Stimmen spielen auf dem kurzen Weg).</summary>
    internal bool IsToneNeutral => _isToneNeutral;

    /// <summary>Gleitzeit im Mono-Betrieb in Sekunden (0 = aus).</summary>
    internal double GlideSeconds => _isMonophonic ? _glideSeconds : 0.0;

    /// <summary>Tonhöhenrad in Halbtönen.</summary>
    internal double BendSemitones(SamplerVoice voice) => (GlobalPitchBend * _tone.PitchBendSemitones) + NotePitch(voice);

    /// <summary>Modulationsrad 0 … 1.</summary>
    internal double ModWheel => ModulationWheelPosition;

    /// <summary>Feste Verstimmung der Seite Klang in Cent (Transponieren und Feinstimmung).</summary>
    internal double StaticPitchCents => (_tone.TransposeSemitones * 100.0) + _tone.FineCents;

    /// <summary>Zufall −1 … +1 für eine neue Note.</summary>
    internal double NextRandom() => _randomSource.NextRandomBipolar();

    /// <summary>Lage des frei laufenden LFO (0 … 1) an einer Stelle im laufenden Block.</summary>
    internal double FreeLfoPhase(int frameOffset) => _freeLfoPhase + (frameOffset * LfoIncrement());

    /// <summary>Weg des LFO je Sample (Durchläufe).</summary>
    internal double LfoIncrement() => (_tone.LfoSync ? Tempo / 60.0 / _tone.LfoSyncBeats : _tone.LfoRateHertz) / _sampleRate;

    /// <summary>Wie oft eine Taste angeschlagen wurde (zum Aufleuchten der Pads; aus jedem Thread lesbar).</summary>
    public int HitCount(int noteNumber) => (uint)noteNumber < 128u ? Volatile.Read(ref _noteHits[noteNumber]) : 0;

    internal ReadOnlySpan<SampleZone> MatchedZones => _matchedZones.AsSpan(0, _matchedZoneCount);

    /// <summary>Lädt andere Zonen (nicht im Echtzeit-Thread).</summary>
    public void LoadZones(IReadOnlyList<SampleZone> zones) => _zones = zones;

    /// <summary>
    /// Bereitet Parameter für die Wiedergabe vor: lädt Dateien und baut die Zonen (außerhalb des Audio-Threads, legt
    /// Speicher an). Danach übernimmt <see cref="LoadParameters"/> sie ohne Arbeit.
    /// </summary>
    public static SamplerParameters PrepareForPlaying(SamplerParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        SamplerToneSettings tone = SamplerToneMorph.Resolve(parameters.Tone);
        parameters.Prepared = SamplerZoneBuilder.Build(parameters) with
        {
            Tone = tone,
            IsToneNeutral = tone.IsNeutral,
            Effects = SamplerEffectChain.Create(tone.Effects),
        };
        return parameters;
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _sampleRate = sampleRate;
        _blockCapacity = Math.Max(64, maximumBlockSize);
        SamplerEffectChain.RememberFormat(sampleRate, maximumBlockSize);
        foreach (AudioEffect? effect in _effects)
        {
            effect?.Prepare(sampleRate, _blockCapacity);
        }
    }

    /// <inheritdoc />
    public override void Reset()
    {
        base.Reset();
        foreach (AudioEffect? effect in _effects)
        {
            effect?.RequestReset();
        }
    }

    /// <summary>Übernimmt vorbereitete Parameter (im Audio-Thread).</summary>
    public void LoadParameters(SamplerParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        SamplerPrepared prepared = parameters.Prepared ?? PrepareForPlaying(parameters.Clone()).Prepared!;
        _zones = prepared.Zones;
        LoadProblem = prepared.Problem;
        Stretchers = prepared.Stretchers ?? Stretchers;
        Volume = parameters.Volume;
        _isMonophonic = parameters.IsMonophonic;
        _glideSeconds = parameters.GlideMilliseconds * 0.001;
        _tone = prepared.Tone ?? parameters.Tone;
        _isToneNeutral = prepared.Tone is null ? _tone.IsNeutral : prepared.IsToneNeutral;
        for (int slot = 0; slot < _effects.Length; slot++)
        {
            PadEffectSettings? wanted = slot < _tone.Effects.Count ? _tone.Effects[slot] : null;
            _effects[slot] = AdoptEffect(_effects[slot], wanted, prepared.Effects?.Effects[slot], prepared.Effects);
        }
    }

    // Gleiche Effektart: Werte umstellen (Hall klingt weiter); sonst den vorbereiteten Effekt übernehmen.
    private AudioEffect? AdoptEffect(AudioEffect? current, PadEffectSettings? wanted, AudioEffect? preparedEffect, SamplerEffectChain? chain)
    {
        if (wanted is null)
        {
            return null;
        }

        if (current is not null && current.KindIdentifier == wanted.Kind)
        {
            PadsEffectSet.Apply(current, wanted);
            return current;
        }

        if (preparedEffect is not null && chain is not null && (Math.Abs(chain.SampleRate - _sampleRate) > 0.5 || chain.BlockSize < _blockCapacity))
        {
            preparedEffect.Prepare(_sampleRate, _blockCapacity);
            PadsEffectSet.Apply(preparedEffect, wanted);
        }

        return preparedEffect;
    }

    /// <inheritdoc />
    // Mono mit Glide bindet überlappende Noten (die Tonhöhe gleitet, die Zone spielt weiter); ohne Glide setzt jede Note neu an.
    protected override PolyphonicPlayMode PlayMode => !_isMonophonic ? PolyphonicPlayMode.Poly
        : _glideSeconds > 0.0 ? PolyphonicPlayMode.Legato : PolyphonicPlayMode.Mono;

    /// <inheritdoc />
    protected override void OnNoteStarting(int noteNumber, float velocity, bool isAnyKeyHeld)
    {
        int midiVelocity = Math.Clamp((int)Math.Round(velocity * 127.0), 1, 127);
        if ((uint)noteNumber < 128u)
        {
            _noteOnVelocities[noteNumber] = midiVelocity;
            Volatile.Write(ref _noteHits[noteNumber], _noteHits[noteNumber] + 1);
        }

        MatchZones(SampleTrigger.Attack, noteNumber, midiVelocity);

        _sequenceCounter++;

        // Gruppen: z. B. die geschlossene Hi-Hat würgt die offene ab.
        for (int matchIndex = 0; matchIndex < _matchedZoneCount; matchIndex++)
        {
            int groupNumber = _matchedZones[matchIndex].GroupNumber;
            if (groupNumber == 0)
            {
                continue;
            }

            foreach (SamplerVoice voice in Voices)
            {
                if (voice.IsActive)
                {
                    voice.ChokeLayersOffBy(groupNumber);
                }
            }
        }
    }

    private bool HasReleaseZones()
    {
        IReadOnlyList<SampleZone> zones = _zones;
        for (int zoneIndex = 0; zoneIndex < zones.Count; zoneIndex++)
        {
            if (zones[zoneIndex].Trigger == SampleTrigger.Release)
            {
                return true;
            }
        }

        return false;
    }

    private void MatchZones(SampleTrigger trigger, int noteNumber, int midiVelocity)
    {
        double randomValue = (_randomSource.NextRandomBipolar() + 1.0) * 0.5;
        _matchedZoneCount = 0;
        IReadOnlyList<SampleZone> zones = _zones;
        for (int zoneIndex = 0; zoneIndex < zones.Count && _matchedZoneCount < MaximumLayersPerNote; zoneIndex++)
        {
            SampleZone zone = zones[zoneIndex];
            if (zone.Trigger == trigger && zone.Matches(noteNumber, midiVelocity, _sequenceCounter, randomValue))
            {
                _matchedZones[_matchedZoneCount++] = zone;
            }
        }
    }

    /// <inheritdoc />
    protected override void OnNoteReleasing(int noteNumber, float releaseVelocity)
    {
        if ((uint)noteNumber >= 128u || !HasReleaseZones())
        {
            return;
        }

        int midiVelocity = Math.Max(1, _noteOnVelocities[noteNumber]);
        MatchZones(SampleTrigger.Release, noteNumber, midiVelocity);
        if (_matchedZoneCount == 0)
        {
            return;
        }

        // Die Loslass-Zonen klingen in der Stimme der Taste weiter; ist sie schon verklungen, in einer freien Stimme.
        SamplerVoice? target = null;
        foreach (SamplerVoice voice in Voices)
        {
            if (voice.NoteNumber == noteNumber && voice.IsActive && voice.IsKeyHeld)
            {
                target = voice;
                break;
            }
        }

        if (target is null)
        {
            foreach (SamplerVoice voice in Voices)
            {
                if (!voice.IsActive)
                {
                    target = voice;
                    target.NoteNumber = noteNumber;
                    target.IsKeyHeld = false;
                    break;
                }
            }
        }

        target?.AddReleaseLayers(MatchedZones, noteNumber, midiVelocity / 127f);
    }

    /// <inheritdoc />
    protected override void ProcessOutput(Span<float> leftChannel, Span<float> rightChannel)
    {
        float volume = (float)Volume;
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            leftChannel[frameIndex] *= volume;
            rightChannel[frameIndex] *= volume;
        }

        // Effekte der Seite Klang hintereinander (das Tempo für Delay-Sync aus dem Projekt).
        EffectTiming timing = new(_sampleRate, _sampleRate * 60.0 / Tempo, _renderedFrames, IsPlaying: false);
        foreach (AudioEffect? effect in _effects)
        {
            effect?.Process(leftChannel, rightChannel, timing);
        }

        _renderedFrames += leftChannel.Length;
        _freeLfoPhase += leftChannel.Length * LfoIncrement();
        _freeLfoPhase -= Math.Floor(_freeLfoPhase);
    }
}

/// <summary>Eine Stimme des Samplers mit bis zu <see cref="Sampler.MaximumLayersPerNote"/> gleichzeitig klingenden Zonen.</summary>
public sealed class SamplerVoice : PolyphonicVoice
{
    private const double SilenceLevel = 1e-5;
    private const double ChokeSeconds = 0.006;

    // Die Seite Klang rechnet in kleinen Stücken: Hüllkurven, LFO und Modulation je Stück, das Signal je Sample.
    private const int ChunkSize = 32;

    private readonly Layer[] _layers = [.. Enumerable.Range(0, Sampler.MaximumLayersPerNote * 2).Select(_ => new Layer())];
    private readonly float[] _chunkLeft = new float[ChunkSize];
    private readonly float[] _chunkRight = new float[ChunkSize];
    private readonly BiquadFilter _toneLeftFilter = new();
    private readonly BiquadFilter _toneRightFilter = new();
    private double _sampleRate = 48_000.0;
    private int _layerCount;
    private bool _isReleasing;

    // Zustand der Seite Klang je Note.
    private double _velocity;
    private double _random;
    private int _startNote = -1;
    private double _glideSemitones;
    private double _glideTarget;
    private double _glideStep;
    private double _filterEnvelope;
    private int _filterStage;
    private double _modEnvelope;
    private bool _isModDecaying;
    private double _lfoPhase;
    private double _lfoHold;
    private double _lastCutoff = -1.0;
    private double _lastQuality = -1.0;
    private SamplerFilterMode _lastFilterMode;
    private double _lastLeftGain = double.NaN;
    private double _lastRightGain;

    internal Sampler? Owner { get; set; }

    /// <inheritdoc />
    public override bool IsActive
    {
        get
        {
            for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
            {
                if (_layers[layerIndex].IsActive)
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
        if (Owner is null)
        {
            return;
        }

        ReadOnlySpan<SampleZone> matchedZones = Owner.MatchedZones;
        _layerCount = matchedZones.Length;
        for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
        {
            _layers[layerIndex].Start(matchedZones[layerIndex], noteNumber, velocity, _sampleRate, Owner);
        }

        _isReleasing = false;
        StartTone(noteNumber, velocity, Owner);
    }

    /// <summary>
    /// Gebundene Note im Mono-Betrieb: mit Glide gleitet die Tonhöhe zur neuen Note – spielt dieselbe Zone weiter, ohne
    /// neu anzusetzen, sonst setzt die neue Zone von der alten Tonhöhe aus an.
    /// </summary>
    public override void ChangeNote(int noteNumber, float velocity)
    {
        if (Owner is not { GlideSeconds: > 0.0 } owner || _startNote < 0)
        {
            Start(noteNumber, velocity, isStolen: true);
            return;
        }

        double soundingPitch = _startNote + _glideSemitones;
        if (HasSameZones(owner.MatchedZones))
        {
            _glideTarget = noteNumber - _startNote;
        }
        else
        {
            Start(noteNumber, velocity, isStolen: true);
            _glideSemitones = soundingPitch - noteNumber;
            _glideTarget = 0.0;
        }

        _glideStep = Math.Abs(_glideTarget - _glideSemitones) / Math.Max(1.0, owner.GlideSeconds * _sampleRate);
    }

    /// <summary>Startet Zonen, die beim Loslassen erklingen, zusätzlich in dieser Stimme.</summary>
    internal void AddReleaseLayers(ReadOnlySpan<SampleZone> zones, int noteNumber, float velocity)
    {
        // Verklungene Ebenen zuerst freigeben, damit Platz bleibt.
        int keptCount = 0;
        for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
        {
            if (_layers[layerIndex].IsActive)
            {
                (_layers[keptCount], _layers[layerIndex]) = (_layers[layerIndex], _layers[keptCount]);
                keptCount++;
            }
        }

        _layerCount = keptCount;
        for (int zoneIndex = 0; zoneIndex < zones.Length && _layerCount < _layers.Length; zoneIndex++)
        {
            _layers[_layerCount++].Start(zones[zoneIndex], noteNumber, velocity, _sampleRate, Owner);
        }
    }

    /// <inheritdoc />
    public override void Release()
    {
        _isReleasing = true;
        _filterStage = 3;
        for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
        {
            _layers[layerIndex].Release();
        }
    }

    /// <inheritdoc />
    public override void Silence()
    {
        for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
        {
            _layers[layerIndex].Stop();
        }

        _layerCount = 0;
        _isReleasing = false;
    }

    /// <inheritdoc />
    public override void RenderAdding(Span<float> leftChannel, Span<float> rightChannel)
    {
        bool isHeld = IsKeyHeld || IsSustainedByPedal;
        Sampler? owner = Owner;
        if (owner is null || (owner.IsToneNeutral && owner.BendSemitones(this) == 0.0 && _glideSemitones == 0.0 && _glideTarget == 0.0))
        {
            // Kurzer Weg: nichts auf der Seite Klang wirkt.
            for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
            {
                if (_layers[layerIndex].IsActive)
                {
                    _layers[layerIndex].RenderAdding(leftChannel, rightChannel, isHeld, 1.0);
                }
            }

            return;
        }

        SamplerToneSettings tone = owner.Tone;
        int frameCount = leftChannel.Length;
        for (int offset = 0; offset < frameCount; offset += ChunkSize)
        {
            int count = Math.Min(ChunkSize, frameCount - offset);
            Span<float> chunkLeft = _chunkLeft.AsSpan(0, count);
            Span<float> chunkRight = _chunkRight.AsSpan(0, count);
            chunkLeft.Clear();
            chunkRight.Clear();

            // Modulation am Anfang des Stücks, dann alle Quellen um das Stück weiter.
            double lfo = LfoValue(tone, owner, offset);
            double pitch = owner.BendSemitones(this) + _glideSemitones + (24.0 * Modulation(tone, SamplerModTarget.Pitch, lfo, owner));
            double cutoffOctaves = (tone.FilterEnvelopeOctaves * _filterEnvelope) + (tone.FilterKeyTracking * (NoteNumber - 60) / 12.0)
                + (6.0 * Modulation(tone, SamplerModTarget.Cutoff, lfo, owner));
            double resonance = Math.Clamp(tone.Resonance + Modulation(tone, SamplerModTarget.Resonance, lfo, owner), 0.0, 1.0);
            double drive = Math.Clamp(tone.Drive + Modulation(tone, SamplerModTarget.Drive, lfo, owner), 0.0, 1.0);
            double level = tone.LevelDecibels + (24.0 * Modulation(tone, SamplerModTarget.Level, lfo, owner));
            double pan = Math.Clamp(tone.Pan + Modulation(tone, SamplerModTarget.Pan, lfo, owner), -1.0, 1.0);
            AdvanceTone(tone, owner, count);

            double pitchFactor = pitch == 0.0 ? 1.0 : Math.Pow(2.0, pitch / 12.0);
            for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
            {
                if (_layers[layerIndex].IsActive)
                {
                    _layers[layerIndex].RenderAdding(chunkLeft, chunkRight, isHeld, pitchFactor);
                }
            }

            if (tone.FilterMode != SamplerFilterMode.Off)
            {
                ConfigureFilter(tone.FilterMode, tone.CutoffHz * Math.Pow(2.0, cutoffOctaves), 0.707 + (resonance * 7.3));
                for (int frame = 0; frame < count; frame++)
                {
                    chunkLeft[frame] = (float)_toneLeftFilter.Process(chunkLeft[frame]);
                    chunkRight[frame] = (float)_toneRightFilter.Process(chunkRight[frame]);
                }
            }

            if (drive > 0.0)
            {
                // Weiche Sättigung, auf gleiche Lautheit bei kleinen Pegeln normiert.
                double amount = 1.0 + (drive * 8.0);
                double normalize = 1.0 / Math.Tanh(amount * 0.5) * 0.5;
                for (int frame = 0; frame < count; frame++)
                {
                    chunkLeft[frame] = (float)(Math.Tanh(chunkLeft[frame] * amount) * normalize);
                    chunkRight[frame] = (float)(Math.Tanh(chunkRight[frame] * amount) * normalize);
                }
            }

            double gain = AudioMath.DecibelsToGain(level);
            double angle = (pan + 1.0) * Math.PI / 4.0;
            double leftGain = gain * Math.Cos(angle) * Math.Sqrt(2.0);
            double rightGain = gain * Math.Sin(angle) * Math.Sqrt(2.0);
            if (double.IsNaN(_lastLeftGain))
            {
                _lastLeftGain = leftGain;
                _lastRightGain = rightGain;
            }

            // Pegel und Panorama über das Stück gleiten lassen (kein Knistern bei Modulation).
            double leftStep = (leftGain - _lastLeftGain) / count;
            double rightStep = (rightGain - _lastRightGain) / count;
            for (int frame = 0; frame < count; frame++)
            {
                _lastLeftGain += leftStep;
                _lastRightGain += rightStep;
                leftChannel[offset + frame] += (float)(chunkLeft[frame] * _lastLeftGain);
                rightChannel[offset + frame] += (float)(chunkRight[frame] * _lastRightGain);
            }

            if (!IsActive)
            {
                return;
            }
        }
    }

    // Zustand der Seite Klang für eine neue Note.
    private void StartTone(int noteNumber, float velocity, Sampler owner)
    {
        _velocity = Math.Clamp(velocity, 0f, 1f);
        _random = owner.NextRandom();
        _startNote = noteNumber;
        _glideSemitones = 0.0;
        _glideTarget = 0.0;
        _glideStep = 0.0;
        _filterEnvelope = 0.0;
        _filterStage = 0;
        _modEnvelope = 0.0;
        _isModDecaying = false;
        if (owner.Tone.LfoRetrigger)
        {
            _lfoPhase = 0.0;
        }

        _lfoHold = owner.NextRandom();
        _lastLeftGain = double.NaN;
        _lastCutoff = -1.0;
        _toneLeftFilter.Reset();
        _toneRightFilter.Reset();
    }

    private bool HasSameZones(ReadOnlySpan<SampleZone> zones)
    {
        int active = 0;
        for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
        {
            if (_layers[layerIndex].IsActive)
            {
                active++;
            }
        }

        if (active != zones.Length || active == 0)
        {
            return false;
        }

        for (int zoneIndex = 0; zoneIndex < zones.Length; zoneIndex++)
        {
            bool isFound = false;
            for (int layerIndex = 0; layerIndex < _layerCount && !isFound; layerIndex++)
            {
                isFound = _layers[layerIndex].IsActive && ReferenceEquals(_layers[layerIndex].Zone, zones[zoneIndex]);
            }

            if (!isFound)
            {
                return false;
            }
        }

        return true;
    }

    // Summe der Modulation auf ein Ziel (−1 … +1 je Platz, ohne Allokation).
    private double Modulation(SamplerToneSettings tone, SamplerModTarget target, double lfo, Sampler owner)
    {
        double sum = 0.0;
        List<SamplerModSlot> slots = tone.Slots;
        for (int index = 0; index < slots.Count; index++)
        {
            SamplerModSlot slot = slots[index];
            if (slot.Target != target || slot.Source == SamplerModSource.None)
            {
                continue;
            }

            double value = slot.Source switch
            {
                SamplerModSource.Velocity => _velocity,
                SamplerModSource.Random => _random,
                SamplerModSource.Envelope => _modEnvelope,
                SamplerModSource.Lfo => lfo,
                SamplerModSource.ModWheel => owner.ModWheel,
                _ => 0.0,
            };
            sum += value * slot.Amount;
        }

        return sum;
    }

    private double LfoValue(SamplerToneSettings tone, Sampler owner, int frameOffset)
    {
        double phase = tone.LfoRetrigger ? _lfoPhase : owner.FreeLfoPhase(frameOffset);
        phase -= Math.Floor(phase);
        return tone.LfoShape switch
        {
            SamplerLfoShape.Triangle => phase < 0.5 ? (4.0 * phase) - 1.0 : 3.0 - (4.0 * phase),
            SamplerLfoShape.SawUp => (2.0 * phase) - 1.0,
            SamplerLfoShape.SawDown => 1.0 - (2.0 * phase),
            SamplerLfoShape.Square => phase < 0.5 ? 1.0 : -1.0,
            SamplerLfoShape.SampleAndHold => _lfoHold,
            _ => Math.Sin(phase * 2.0 * Math.PI),
        };
    }

    // Hüllkurven, LFO und Glide um ein Stück weiter.
    private void AdvanceTone(SamplerToneSettings tone, Sampler owner, int count)
    {
        double rate = _sampleRate;
        if (tone.LfoRetrigger)
        {
            double previous = _lfoPhase;
            _lfoPhase += count * owner.LfoIncrement();
            if (Math.Floor(_lfoPhase) != Math.Floor(previous))
            {
                _lfoHold = owner.NextRandom();
            }
        }

        if (_glideSemitones != _glideTarget)
        {
            double step = _glideStep * count;
            _glideSemitones = Math.Abs(_glideTarget - _glideSemitones) <= step ? _glideTarget : _glideSemitones + Math.CopySign(step, _glideTarget - _glideSemitones);
        }

        // Mod-Hüllkurve: Anstieg linear, Abklingen exponentiell.
        if (!_isModDecaying)
        {
            _modEnvelope += count / Math.Max(1.0, tone.ModAttackMilliseconds * 0.001 * rate);
            if (_modEnvelope >= 1.0)
            {
                _modEnvelope = 1.0;
                _isModDecaying = true;
            }
        }
        else
        {
            _modEnvelope *= Math.Exp(-6.9 * count / Math.Max(1.0, tone.ModDecayMilliseconds * 0.001 * rate));
        }

        // Filter-Hüllkurve: 0 Anstieg, 1 Abfall, 2 Halten, 3 Ausklang.
        switch (_filterStage)
        {
            case 0:
                _filterEnvelope += count / Math.Max(1.0, tone.FilterAttackMilliseconds * 0.001 * rate);
                if (_filterEnvelope >= 1.0)
                {
                    _filterEnvelope = 1.0;
                    _filterStage = 1;
                }

                break;
            case 1:
                _filterEnvelope = tone.FilterSustain + ((_filterEnvelope - tone.FilterSustain) * Math.Exp(-6.9 * count / Math.Max(1.0, tone.FilterDecayMilliseconds * 0.001 * rate)));
                if (Math.Abs(_filterEnvelope - tone.FilterSustain) < 1e-4)
                {
                    _filterEnvelope = tone.FilterSustain;
                    _filterStage = 2;
                }

                break;
            case 3:
                _filterEnvelope *= Math.Exp(-6.9 * count / Math.Max(1.0, tone.FilterReleaseMilliseconds * 0.001 * rate));
                break;
        }
    }

    private void ConfigureFilter(SamplerFilterMode mode, double cutoff, double quality)
    {
        double clamped = Math.Clamp(cutoff, 20.0, _sampleRate * 0.45);
        if (mode == _lastFilterMode && _lastCutoff > 0.0 && Math.Abs(clamped / _lastCutoff - 1.0) < 0.004 && Math.Abs(quality - _lastQuality) < 0.01)
        {
            return;
        }

        BiquadFilterType type = mode switch
        {
            SamplerFilterMode.HighPass => BiquadFilterType.HighPass,
            SamplerFilterMode.BandPass => BiquadFilterType.BandPass,
            _ => BiquadFilterType.LowPass,
        };
        _toneLeftFilter.Configure(type, clamped, quality, _sampleRate);
        _toneRightFilter.Configure(type, clamped, quality, _sampleRate);
        _lastFilterMode = mode;
        _lastCutoff = clamped;
        _lastQuality = quality;
    }

    internal void ChokeLayersOffBy(int groupNumber)
    {
        for (int layerIndex = 0; layerIndex < _layerCount; layerIndex++)
        {
            if (_layers[layerIndex].IsActive && _layers[layerIndex].Zone?.OffByGroupNumber == groupNumber)
            {
                _layers[layerIndex].Choke(_sampleRate);
            }
        }
    }

    /// <summary>Eine klingende Zone: Lesekopf, Hüllkurve, Filter.</summary>
    private sealed class Layer
    {
        private readonly BiquadFilter _leftFilter = new();
        private readonly BiquadFilter _rightFilter = new();
        private EnvelopeStage _stage;
        private double _position;
        private double _increment;
        private double _envelope;
        private double _stageSamplesRemaining;
        private double _attackStep;
        private double _decayMultiplier;
        private double _releaseMultiplier;
        private double _leftGain;
        private double _rightGain;
        private bool _hasFilter;
        private double _engineSampleRate = 48_000.0;
        private SamplerStretcher? _stretcher;
        private SamplerStretcherPool? _stretcherPool;

        private enum EnvelopeStage
        {
            Delay,
            Attack,
            Hold,
            Decay,
            Sustain,
            Release,
        }

        public bool IsActive { get; private set; }

        public SampleZone? Zone { get; private set; }

        public void Start(SampleZone zone, int noteNumber, float velocity, double sampleRate, Sampler? owner)
        {
            ReturnStretcher();
            Zone = zone;
            _engineSampleRate = sampleRate;
            double pitchCents = ((noteNumber - zone.RootKey) * zone.KeyTrackingCents) + zone.TuneCents + (owner?.StaticPitchCents ?? 0.0);
            double pitchRatio = Math.Pow(2.0, pitchCents / 1_200.0);
            _increment = pitchRatio * zone.Sample.SampleRate / sampleRate;
            _position = zone.StartIndex;
            if (zone.PitchMode != SamplerPitchMode.Repitch && owner?.Stretchers is { } pool)
            {
                double speed = zone.SpeedFactor;
                if (zone.PitchMode == SamplerPitchMode.ProjectTempo && zone.OriginalTempoBeatsPerMinute > 0.0)
                {
                    speed *= owner.Tempo / zone.OriginalTempoBeatsPerMinute;
                }

                // Ohne Änderung bleibt es beim einfachen Lesen (genau gleich, weniger Rechenzeit).
                if ((Math.Abs(pitchRatio - 1.0) > 1e-6 || Math.Abs(speed - 1.0) > 1e-6) && pool.Borrow() is { } stretcher)
                {
                    _stretcher = stretcher;
                    _stretcherPool = pool;
                    stretcher.Begin(zone, sampleRate, pitchRatio, speed);
                }
            }


            int midiVelocity = Math.Clamp((int)Math.Round(velocity * 127.0), 1, 127);
            double zoneGain = AudioMath.DecibelsToGain(zone.VolumeDecibels) * zone.VelocityGain(midiVelocity, velocity);
            double pan = zone.Pan;
            bool isStereo = zone.Sample.RightSamples is not null;
            _leftGain = zoneGain * (isStereo ? Math.Min(1.0, 1.0 - pan) : Math.Cos((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0));
            _rightGain = zoneGain * (isStereo ? Math.Min(1.0, 1.0 + pan) : Math.Sin((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0));

            _hasFilter = zone.FilterCutoffHz > 0.0 && (zone.FilterCutoffHz < sampleRate * 0.45 || zone.FilterType != SampleFilterType.LowPass);
            if (_hasFilter)
            {
                BiquadFilterType filterType = zone.FilterType switch
                {
                    SampleFilterType.HighPass => BiquadFilterType.HighPass,
                    SampleFilterType.BandPass => BiquadFilterType.BandPass,
                    _ => BiquadFilterType.LowPass,
                };
                double cutoff = Math.Min(zone.FilterCutoffHz, sampleRate * 0.45);
                _leftFilter.Configure(filterType, cutoff, zone.FilterQuality, sampleRate);
                _rightFilter.Configure(filterType, cutoff, zone.FilterQuality, sampleRate);
                _leftFilter.Reset();
                _rightFilter.Reset();
            }

            _envelope = 0.0;
            _attackStep = 1.0 / Math.Max(1.0, zone.AttackSeconds * sampleRate);
            _decayMultiplier = Math.Exp(-6.9 / Math.Max(1.0, zone.DecaySeconds * sampleRate));
            _releaseMultiplier = Math.Exp(-6.9 / Math.Max(1.0, zone.ReleaseSeconds * sampleRate));
            _stage = EnvelopeStage.Delay;
            _stageSamplesRemaining = zone.DelaySeconds * sampleRate;
            IsActive = true;
        }

        public void Release()
        {
            if (Zone is null || Zone.LoopMode == SampleLoopMode.OneShot || Zone.Trigger == SampleTrigger.Release)
            {
                return;
            }

            _stage = EnvelopeStage.Release;
        }

        /// <summary>Verstummt sofort und gibt den Zeitdehner zurück.</summary>
        public void Stop()
        {
            IsActive = false;
            ReturnStretcher();
        }

        public void Choke(double sampleRate)
        {
            _releaseMultiplier = Math.Exp(-6.9 / (ChokeSeconds * sampleRate));
            _stage = EnvelopeStage.Release;
        }

        public void RenderAdding(Span<float> leftChannel, Span<float> rightChannel, bool isKeyHeld, double pitchFactor)
        {
            SampleZone? zone = Zone;
            if (zone is null)
            {
                Stop();
                return;
            }

            float[] leftSamples = zone.Sample.Samples;
            float[]? rightSamples = zone.Sample.RightSamples;
            bool isLooping = zone.LoopMode == SampleLoopMode.Continuous || (zone.LoopMode == SampleLoopMode.Sustain && isKeyHeld && _stage != EnvelopeStage.Release);
            double loopLength = zone.LoopEndIndex - zone.LoopStartIndex;
            double crossfadeLength = zone.LoopCrossfadeLength;
            double crossfadeStart = zone.LoopEndIndex - crossfadeLength;
            double fadeInLength = zone.FadeInLength;
            double fadeOutLength = zone.FadeOutLength;

            if (_stretcher is { } stretcher)
            {
                RenderStretched(stretcher, zone, leftChannel, rightChannel, isLooping);
                return;
            }

            for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
            {
                double envelopeValue = NextEnvelopeValue(zone);
                if (!IsActive)
                {
                    ReturnStretcher();
                    return;
                }

                if (isLooping)
                {
                    if (_position >= zone.LoopEndIndex)
                    {
                        _position -= loopLength * Math.Floor((_position - zone.LoopStartIndex) / loopLength);
                    }
                }
                else if (_position >= zone.EndIndex - 1)
                {
                    Stop();
                    return;
                }

                double leftValue = Interpolate(leftSamples, _position, zone, isLooping);
                double rightValue = rightSamples is null ? leftValue : Interpolate(rightSamples, _position, zone, isLooping);
                if (isLooping && crossfadeLength > 0.0 && _position >= crossfadeStart)
                {
                    // Gleiche Leistung: das Ende der Schleife blendet in das Material vor ihrem Anfang über, an das der
                    // Sprung nahtlos anschließt.
                    double fadePosition = (_position - crossfadeStart) / crossfadeLength;
                    double fadeOut = Math.Cos(fadePosition * Math.PI * 0.5);
                    double fadeIn = Math.Sin(fadePosition * Math.PI * 0.5);
                    double earlierPosition = _position - loopLength;
                    leftValue = (leftValue * fadeOut) + (Interpolate(leftSamples, earlierPosition, zone, isLooping: false) * fadeIn);
                    rightValue = rightSamples is null ? leftValue : (rightValue * fadeOut) + (Interpolate(rightSamples, earlierPosition, zone, isLooping: false) * fadeIn);
                }

                double edgeGain = 1.0;
                if (fadeInLength > 0.0 && _position - zone.StartIndex < fadeInLength)
                {
                    edgeGain = Math.Max(0.0, (_position - zone.StartIndex) / fadeInLength);
                }

                if (!isLooping && fadeOutLength > 0.0 && zone.EndIndex - _position < fadeOutLength)
                {
                    edgeGain *= Math.Max(0.0, (zone.EndIndex - _position) / fadeOutLength);
                }

                leftValue *= edgeGain;
                rightValue *= edgeGain;
                if (_hasFilter)
                {
                    leftValue = _leftFilter.Process(leftValue);
                    rightValue = _rightFilter.Process(rightValue);
                }

                leftChannel[frameIndex] += (float)(leftValue * envelopeValue * _leftGain);
                rightChannel[frameIndex] += (float)(rightValue * envelopeValue * _rightGain);
                _position += _increment * pitchFactor;
            }
        }

        // Gleiche Länge: der Zeitdehner liefert das Signal (Schleife, Überblendung und Blenden eingerechnet).
        private void RenderStretched(SamplerStretcher stretcher, SampleZone zone, Span<float> leftChannel, Span<float> rightChannel, bool isLooping)
        {
            for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
            {
                double envelopeValue = NextEnvelopeValue(zone);
                if (!IsActive || !stretcher.Next(isLooping, out double leftValue, out double rightValue))
                {
                    Stop();
                    return;
                }

                if (_hasFilter)
                {
                    leftValue = _leftFilter.Process(leftValue);
                    rightValue = _rightFilter.Process(rightValue);
                }

                leftChannel[frameIndex] += (float)(leftValue * envelopeValue * _leftGain);
                rightChannel[frameIndex] += (float)(rightValue * envelopeValue * _rightGain);
            }
        }

        private void ReturnStretcher()
        {
            if (_stretcher is { } stretcher)
            {
                _stretcherPool?.Return(stretcher);
                _stretcher = null;
                _stretcherPool = null;
            }
        }

        private static double Interpolate(float[] samples, double position, SampleZone zone, bool isLooping)
        {
            long baseIndex = (long)position;
            double fraction = position - baseIndex;
            double previousSample = SampleAt(samples, baseIndex - 1, zone, isLooping);
            double currentSample = SampleAt(samples, baseIndex, zone, isLooping);
            double nextSample = SampleAt(samples, baseIndex + 1, zone, isLooping);
            double afterNextSample = SampleAt(samples, baseIndex + 2, zone, isLooping);
            double linearCoefficient = 0.5 * (nextSample - previousSample);
            double quadraticCoefficient = previousSample - (2.5 * currentSample) + (2.0 * nextSample) - (0.5 * afterNextSample);
            double cubicCoefficient = (0.5 * (afterNextSample - previousSample)) + (1.5 * (currentSample - nextSample));
            return (((((cubicCoefficient * fraction) + quadraticCoefficient) * fraction) + linearCoefficient) * fraction) + currentSample;
        }

        private static double SampleAt(float[] samples, long sampleIndex, SampleZone zone, bool isLooping)
        {
            if (isLooping && sampleIndex >= zone.LoopEndIndex)
            {
                sampleIndex -= zone.LoopEndIndex - zone.LoopStartIndex;
            }

            return sampleIndex >= zone.StartIndex && sampleIndex < zone.EndIndex && sampleIndex < samples.Length ? samples[sampleIndex] : 0.0;
        }

        private double NextEnvelopeValue(SampleZone zone)
        {
            switch (_stage)
            {
                case EnvelopeStage.Delay:
                    if (--_stageSamplesRemaining <= 0)
                    {
                        _stage = EnvelopeStage.Attack;
                    }

                    return 0.0;
                case EnvelopeStage.Attack:
                    _envelope += _attackStep;
                    if (_envelope >= 1.0)
                    {
                        _envelope = 1.0;
                        _stage = EnvelopeStage.Hold;
                        _stageSamplesRemaining = zone.HoldSeconds * _engineSampleRate;
                    }

                    return _envelope;
                case EnvelopeStage.Hold:
                    if (--_stageSamplesRemaining <= 0)
                    {
                        _stage = EnvelopeStage.Decay;
                    }

                    return _envelope;
                case EnvelopeStage.Decay:
                    _envelope = zone.SustainLevel + ((_envelope - zone.SustainLevel) * _decayMultiplier);
                    if (Math.Abs(_envelope - zone.SustainLevel) < 1e-4)
                    {
                        _envelope = zone.SustainLevel;
                        _stage = EnvelopeStage.Sustain;
                    }

                    return _envelope;
                case EnvelopeStage.Sustain:
                    if (_envelope < SilenceLevel)
                    {
                        IsActive = false;
                    }

                    return _envelope;
                default:
                    _envelope *= _releaseMultiplier;
                    if (_envelope < SilenceLevel)
                    {
                        IsActive = false;
                    }

                    return _envelope;
            }
        }
    }
}
