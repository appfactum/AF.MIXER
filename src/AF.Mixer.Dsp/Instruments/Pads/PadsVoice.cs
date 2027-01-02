using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>
/// Eine Stimme von AF Pads: spielt eine Ebene eines Pads (vorwärts, rückwärts oder als Schleife) mit kubischer
/// Interpolation, Hüllkurve, Filter (Zustandsvariablen, Zero-Delay-Feedback), Drive, Bitreduktion und Panorama.
/// Ausblenden (Choke, Stimmenklau, Loslassen) läuft als lineare Rampe – ohne Knacken. Die Modulation des Pads wirkt je
/// Schlag (Anschlag, Zufall) oder laufend in Abschnitten von 32 Samples (Mod-Hüllkurve, LFO); ohne laufende Modulation
/// rechnet die Stimme wie bisher in einem Stück. Echtzeit-Thread, ohne Allokation.
/// </summary>
internal sealed class PadsVoice
{
    private readonly MonoEnvelope _envelope = new();
    private readonly EnvelopeSettings _envelopeSettings = new();
    private PadPreparedLayer? _layer;
    private float[] _left = [];
    private float[]? _right;
    private double _position;
    private double _step;
    private int _start;
    private int _end;
    private int _fadeIn;
    private int _fadeOut;
    private bool _isReversed;
    private bool _isLooping;
    private bool _usesEnvelope;
    private bool _isOneShot;
    private bool _endsWhenSilent;
    private bool _hasPeaked;
    private double _leftGain;
    private double _rightGain;
    private double _fadeGain = 1.0;
    private double _fadeStep;
    private bool _isFading;
    private PadFilterType _filterType;
    private double _filterDamping;
    private double _filterInputMix;
    private double _filterBandMix;
    private double _filterLowMix;
    private double _filterA1;
    private double _filterA2;
    private double _filterA3;
    private double _leftState1;
    private double _leftState2;
    private double _rightState1;
    private double _rightState2;
    private double _drive;
    private double _driveNormalization = 1.0;
    private double _quantization;
    private double _endPosition;

    // ---- Modulation des Pads ----
    private const int ControlInterval = 32;
    private static readonly int TargetCount = Enum.GetValues<PadModulationTarget>().Length;
    private readonly double[] _hitOffsets = new double[TargetCount];
    private readonly double[] _envelopeAmounts = new double[TargetCount];
    private readonly double[] _lfoAmounts = new double[TargetCount];
    private readonly double[] _liveOffsets = new double[TargetCount];
    private bool _isModulated;
    private long _elapsed;
    private double _sampleRate = 48_000.0;
    private double _tunedStep;
    private double _expressionVolume = 1.0;
    private double _expressionPan;
    private double _baseStep;
    private double _baseGain;
    private double _basePan;
    private double _baseCutoffHz = 20_000.0;
    private double _baseResonance;
    private double _baseDrive;
    private double _targetLeftGain;
    private double _targetRightGain;
    private double _envelopeAttack;
    private double _envelopeDecay = 0.15;
    private double _envelopePower = 2.8;
    private PadLfoShape _lfoShape;
    private double _lfoRate;
    private double _lfoDelay;
    private double _lfoPhase0;
    private uint _lfoSeed;

    /// <summary>Klingt.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Nummer des Pads.</summary>
    public int PadIndex { get; private set; } = -1;

    /// <summary>Choke-Gruppe des Pads (0 = keine).</summary>
    public int ChokeGroup { get; private set; }

    /// <summary>Reihenfolge des Anschlags.</summary>
    public long StartOrder { get; private set; }

    /// <summary>Abtastposition des Anschlags (setzt das Instrument; Choke-Gruppen schonen gleichzeitige Schläge).</summary>
    public long StartFrame { get; set; }

    /// <summary>Note, die die Stimme gestartet hat.</summary>
    public int NoteNumber { get; private set; } = -1;

    /// <summary>Vorschlag (Flam, Drag) – wird vom eigenen Schlag nicht abgewürgt.</summary>
    public bool IsGrace { get; set; }

    /// <summary>Wird gerade ausgeblendet.</summary>
    public bool IsFading => _isFading;

    /// <summary>Startet eine Ebene.</summary>
    public void Start(PadsParameters kit, PadSettings pad, int padIndex, PadPreparedLayer layer, int noteNumber, float velocity, long startOrder, double sampleRate)
        => Start(kit, pad, padIndex, layer, noteNumber, velocity, startOrder, sampleRate, PadHitModifiers.None);

    /// <summary>Startet eine Ebene mit Parameter-Locks dieses Schlags.</summary>
    public void Start(PadsParameters kit, PadSettings pad, int padIndex, PadPreparedLayer layer, int noteNumber, float velocity, long startOrder, double sampleRate, in PadHitModifiers modifiers)
        => Start(kit, pad, padIndex, layer, noteNumber, velocity, startOrder, sampleRate, modifiers, PadModulationContext.None);

    /// <summary>Startet eine Ebene mit Parameter-Locks und der Modulation des Pads (Zufall und LFO-Phase dieses Schlags).</summary>
    public void Start(PadsParameters kit, PadSettings pad, int padIndex, PadPreparedLayer layer, int noteNumber, float velocity, long startOrder, double sampleRate,
        in PadHitModifiers modifiers, in PadModulationContext context)
    {
        _layer = layer;
        _left = layer.Sample.Left;
        _right = layer.Sample.Right;
        _sampleRate = sampleRate;
        PadIndex = padIndex;
        NoteNumber = noteNumber;
        ChokeGroup = pad.ChokeGroup;
        StartOrder = startOrder;
        IsActive = true;
        _isFading = false;
        _fadeGain = 1.0;
        _isReversed = pad.IsReversed;
        _isLooping = pad.PlayMode == PadPlayMode.Loop;
        _isOneShot = pad.PlayMode == PadPlayMode.OneShot;
        _hasPeaked = false;
        _start = layer.StartIndex;
        _end = layer.EndIndex;
        _fadeIn = layer.FadeInSamples;

        // Modulation des Pads: Anschlag und Zufall je Schlag, Hüllkurve und LFO laufend (Start und Länge beim Anschlag).
        PrepareModulation(pad.Modulation, padIndex, velocity, context);
        double startFraction = modifiers.StartFraction + _hitOffsets[(int)PadModulationTarget.Start];
        double lengthFactor = 1.0 + _hitOffsets[(int)PadModulationTarget.Length];
        double lengthFraction = modifiers.LengthFraction * (pad.EnvelopeMode == PadEnvelopeMode.Off ? Math.Min(1.0, lengthFactor) : 1.0);

        // Parameter-Locks: Start und Länge als Anteil des Ausschnitts (mit kurzen Blenden an den neuen Kanten).
        int edge = (int)(0.001 * layer.Sample.SampleRate);
        bool isCut = false;
        if (startFraction > 0.0)
        {
            int offset = (int)((_end - _start) * Math.Min(0.95, startFraction));
            _start += offset;
            _fadeIn = Math.Max(_fadeIn, edge);
        }

        if (lengthFraction < 1.0)
        {
            _end = Math.Max(_start + 2, _start + (int)((layer.EndIndex - layer.StartIndex) * Math.Max(0.02, lengthFraction)));
            _end = Math.Min(_end, layer.EndIndex);
            isCut = true;
        }

        double length = _end - _start;
        double lengthScale = kit.LengthScale;
        bool usesEnvelope = pad.EnvelopeMode != PadEnvelopeMode.Off || pad.PlayMode != PadPlayMode.OneShot;
        if (!usesEnvelope && lengthScale < 1.0 && !_isLooping)
        {
            // Ohne Hüllkurve kürzt die Länge den Ausschnitt (mit kurzer Blende am Ende).
            length *= lengthScale;
            isCut = true;
        }

        _endPosition = length;
        _fadeIn = Math.Min(_fadeIn, (int)(length / 2));
        _fadeOut = Math.Min((int)(length / 2), Math.Max(layer.FadeOutSamples, isCut ? 5 * edge : 0));
        double semitones = pad.TuneSemitones + (pad.FineCents / 100.0) + layer.PitchSemitones + kit.PitchOffset + modifiers.PitchSemitones
            + _hitOffsets[(int)PadModulationTarget.Pitch];
        _step = Math.Pow(2.0, semitones / 12.0) * layer.Sample.SampleRate / sampleRate;
        _tunedStep = _step;
        _baseStep = _step;
        _expressionVolume = 1.0;
        _expressionPan = 0.0;
        _position = 0.0;

        // Pegel und Panorama.
        double velocityGain = 1.0 - pad.VelocityToLevel + (pad.VelocityToLevel * velocity * velocity);
        double gain = layer.Gain * AudioMath.DecibelsToGain(pad.LevelDecibels + _hitOffsets[(int)PadModulationTarget.Level]) * velocityGain;
        double pan = Math.Clamp(pad.Pan + layer.Pan + _hitOffsets[(int)PadModulationTarget.Pan], -1.0, 1.0);
        _baseGain = gain;
        _basePan = pan;
        (_leftGain, _rightGain) = Gains(gain, pan);
        _targetLeftGain = _leftGain;
        _targetRightGain = _rightGain;

        // Hüllkurve.
        _usesEnvelope = usesEnvelope;
        _envelope.Prepare(sampleRate);
        if (usesEnvelope)
        {
            double timeScale = pad.EnvelopeMode == PadEnvelopeMode.Off ? 1.0 : lengthScale * Math.Clamp(lengthFactor, 0.05, 4.0);
            bool isAhd = pad.EnvelopeMode == PadEnvelopeMode.Ahd;
            _envelopeSettings.AttackMilliseconds = pad.EnvelopeMode == PadEnvelopeMode.Off ? 0.5 : pad.AttackMilliseconds;
            _envelopeSettings.HoldMilliseconds = isAhd ? pad.HoldMilliseconds : 0.0;
            _envelopeSettings.DecayMilliseconds = pad.EnvelopeMode == PadEnvelopeMode.Off ? 1.0 : pad.DecayMilliseconds;
            _envelopeSettings.SustainLevel = isAhd ? 0.0 : pad.EnvelopeMode == PadEnvelopeMode.Off ? 1.0 : pad.SustainLevel;
            _envelopeSettings.ReleaseMilliseconds = pad.ReleaseMilliseconds;
            _envelopeSettings.DelayMilliseconds = 0.0;
            _envelopeSettings.Curve = 0.9;
            _envelopeSettings.IsLooping = false;
            _envelope.Configure(_envelopeSettings, timeScale, releaseFollowsDecay: false);
            _endsWhenSilent = _envelopeSettings.SustainLevel <= 0.0;
            _envelope.Reset();
            _envelope.Trigger();
        }

        // Filter (Helligkeit verschiebt ihn; unter null wird auch ohne Filter ein Tiefpass zugeschaltet).
        double brightness = kit.BrightnessOffset;
        _filterType = pad.FilterType;
        double cutoff = pad.CutoffHz;
        if (_filterType == PadFilterType.Off && (brightness < 0.0 || modifiers.FilterOctaves < 0.0))
        {
            _filterType = PadFilterType.LowPass;
            cutoff = 20_000.0;
        }

        _baseResonance = Math.Clamp(pad.Resonance + _hitOffsets[(int)PadModulationTarget.Resonance], 0.0, 1.0);
        if (_filterType != PadFilterType.Off)
        {
            double octaves = (brightness * 3.0) + (pad.VelocityToFilter * (velocity - 1.0)) + modifiers.FilterOctaves + _hitOffsets[(int)PadModulationTarget.Cutoff];
            _baseCutoffHz = cutoff * Math.Pow(2.0, octaves);
            ConfigureFilter(_baseCutoffHz, _baseResonance);
            _leftState1 = 0.0;
            _leftState2 = 0.0;
            _rightState1 = 0.0;
            _rightState2 = 0.0;
        }

        _baseDrive = Math.Clamp(pad.Drive + _hitOffsets[(int)PadModulationTarget.Drive], 0.0, 1.0);
        SetDrive(_baseDrive);
        _quantization = pad.BitDepth > 0 ? Math.Pow(2.0, pad.BitDepth - 1) : 0.0;

        // Laufende Modulation: Werte beim Anschlag setzen, damit der erste Abschnitt nicht von den Grundwerten her gleitet.
        _elapsed = 0;
        if (_isModulated)
        {
            UpdateModulation(0, 0);
            _leftGain = _targetLeftGain;
            _rightGain = _targetRightGain;
        }
    }

    // Anschlag und Zufall ergeben feste Versätze; Hüllkurve und LFO auf Start und Länge werden beim Anschlag gelesen,
    // auf alle anderen Ziele laufen sie mit (Stärken getrennt nach Quelle).
    private void PrepareModulation(PadModulationSettings? modulation, int padIndex, float velocity, in PadModulationContext context)
    {
        Array.Clear(_hitOffsets);
        Array.Clear(_envelopeAmounts);
        Array.Clear(_lfoAmounts);
        _isModulated = false;
        if (modulation is null || modulation.Slots.Count == 0)
        {
            Array.Clear(_liveOffsets);
            return;
        }

        _envelopeAttack = modulation.EnvelopeAttackMilliseconds * 0.001;
        _envelopeDecay = Math.Max(0.001, modulation.EnvelopeDecayMilliseconds * 0.001);
        _envelopePower = 1.0 + (3.0 * modulation.EnvelopeCurve);
        _lfoShape = modulation.LfoShape;
        _lfoRate = context.LfoRateHertz > 0.0 ? context.LfoRateHertz : modulation.LfoRateHertz;
        _lfoDelay = modulation.LfoDelayMilliseconds * 0.001;
        _lfoPhase0 = modulation.LfoRetrigger ? modulation.LfoPhase : context.FreeLfoPhase + modulation.LfoPhase;
        _lfoSeed = modulation.LfoRetrigger ? (uint)((context.Random + 1.0) * 1_000_003.0) ^ 0x2545F491u : (uint)(padIndex + 1) * 0x9E3779B1u;
        foreach (PadModulationSlot slot in modulation.Slots)
        {
            if (!slot.IsActive)
            {
                continue;
            }

            int target = (int)slot.Target;
            bool readsAtHit = slot.Target is PadModulationTarget.Start or PadModulationTarget.Length;
            switch (slot.Source)
            {
                case PadModulationSource.Velocity:
                    _hitOffsets[target] += slot.Amount * velocity;
                    break;
                case PadModulationSource.Random:
                    _hitOffsets[target] += slot.Amount * context.Random;
                    break;
                case PadModulationSource.Envelope when readsAtHit:
                    _hitOffsets[target] += slot.Amount * EnvelopeValue(0.0);
                    break;
                case PadModulationSource.Lfo when readsAtHit:
                    _hitOffsets[target] += slot.Amount * LfoValue(0.0);
                    break;
                case PadModulationSource.Envelope:
                    _envelopeAmounts[target] += slot.Amount;
                    _isModulated = true;
                    break;
                case PadModulationSource.Lfo:
                    _lfoAmounts[target] += slot.Amount;
                    _isModulated = true;
                    break;
            }
        }

        // Stärken in die Einheiten der Ziele.
        for (int target = 0; target < TargetCount; target++)
        {
            double scale = TargetScale((PadModulationTarget)target);
            _hitOffsets[target] *= scale;
            _envelopeAmounts[target] *= scale;
            _lfoAmounts[target] *= scale;
            _liveOffsets[target] = _hitOffsets[target];
        }
    }

    // Einheit je Ziel bei voller Stärke: Halbtöne, Anteil, Faktor, Oktaven, Anteil, Anteil, dB, Anteil.
    private static double TargetScale(PadModulationTarget target) => target switch
    {
        PadModulationTarget.Pitch => PadModulationSettings.PitchRange,
        PadModulationTarget.Cutoff => PadModulationSettings.CutoffRange,
        PadModulationTarget.Level => PadModulationSettings.LevelRange,
        _ => 1.0,
    };

    // Werte der laufenden Modulation für einen Abschnitt: Tonhöhe und Filter ab seinem Anfang, Pegel und Panorama
    // als Rampe bis zu seinem Ende.
    private void UpdateModulation(long startFrame, long endFrame)
    {
        double startSeconds = startFrame / _sampleRate;
        double endSeconds = endFrame / _sampleRate;
        double envelope = EnvelopeValue(startSeconds);
        double lfo = LfoValue(startSeconds);
        double pitch = (_envelopeAmounts[(int)PadModulationTarget.Pitch] * envelope) + (_lfoAmounts[(int)PadModulationTarget.Pitch] * lfo);
        _step = pitch == 0.0 ? _baseStep : _baseStep * Math.Pow(2.0, pitch / 12.0);
        double cutoff = (_envelopeAmounts[(int)PadModulationTarget.Cutoff] * envelope) + (_lfoAmounts[(int)PadModulationTarget.Cutoff] * lfo);
        double resonance = (_envelopeAmounts[(int)PadModulationTarget.Resonance] * envelope) + (_lfoAmounts[(int)PadModulationTarget.Resonance] * lfo);
        if (_filterType != PadFilterType.Off && (cutoff != 0.0 || resonance != 0.0))
        {
            ConfigureFilter(_baseCutoffHz * Math.Pow(2.0, cutoff), Math.Clamp(_baseResonance + resonance, 0.0, 1.0));
        }

        double drive = (_envelopeAmounts[(int)PadModulationTarget.Drive] * envelope) + (_lfoAmounts[(int)PadModulationTarget.Drive] * lfo);
        if (drive != 0.0)
        {
            SetDrive(Math.Clamp(_baseDrive + drive, 0.0, 1.0));
        }

        double endEnvelope = EnvelopeValue(endSeconds);
        double endLfo = LfoValue(endSeconds);
        double level = (_envelopeAmounts[(int)PadModulationTarget.Level] * endEnvelope) + (_lfoAmounts[(int)PadModulationTarget.Level] * endLfo);
        double pan = (_envelopeAmounts[(int)PadModulationTarget.Pan] * endEnvelope) + (_lfoAmounts[(int)PadModulationTarget.Pan] * endLfo);
        (_targetLeftGain, _targetRightGain) = Gains((level == 0.0 ? _baseGain : _baseGain * AudioMath.DecibelsToGain(level)) * _expressionVolume, Math.Clamp(_basePan + _expressionPan + pan, -1.0, 1.0));

        _liveOffsets[(int)PadModulationTarget.Pitch] = _hitOffsets[(int)PadModulationTarget.Pitch] + pitch;
        _liveOffsets[(int)PadModulationTarget.Cutoff] = _hitOffsets[(int)PadModulationTarget.Cutoff] + cutoff;
        _liveOffsets[(int)PadModulationTarget.Resonance] = _hitOffsets[(int)PadModulationTarget.Resonance] + resonance;
        _liveOffsets[(int)PadModulationTarget.Drive] = _hitOffsets[(int)PadModulationTarget.Drive] + drive;
        _liveOffsets[(int)PadModulationTarget.Level] = _hitOffsets[(int)PadModulationTarget.Level] + level;
        _liveOffsets[(int)PadModulationTarget.Pan] = _hitOffsets[(int)PadModulationTarget.Pan] + pan;
    }

    // Mod-Hüllkurve: linearer Anstieg, dann gekrümmtes Abklingen auf null.
    private double EnvelopeValue(double seconds)
    {
        if (seconds < _envelopeAttack)
        {
            return seconds / _envelopeAttack;
        }

        double progress = (seconds - _envelopeAttack) / _envelopeDecay;
        return progress >= 1.0 ? 0.0 : Math.Pow(1.0 - progress, _envelopePower);
    }

    // LFO −1 … +1 mit Einblenden nach dem Schlag.
    private double LfoValue(double seconds)
    {
        double cycles = _lfoPhase0 + (seconds * _lfoRate);
        double floor = Math.Floor(cycles);
        double phase = cycles - floor;
        double value = _lfoShape switch
        {
            PadLfoShape.Sine => Math.Sin(2.0 * Math.PI * phase),
            PadLfoShape.SawUp => (2.0 * phase) - 1.0,
            PadLfoShape.SawDown => 1.0 - (2.0 * phase),
            PadLfoShape.Square => phase < 0.5 ? 1.0 : -1.0,
            PadLfoShape.SampleAndHold => StepValue((long)floor),
            _ => phase < 0.25 ? 4.0 * phase : phase < 0.75 ? 2.0 - (4.0 * phase) : (4.0 * phase) - 4.0,
        };
        return _lfoDelay > 0.0 && seconds < _lfoDelay ? value * seconds / _lfoDelay : value;
    }

    // Zufallsstufe eines Durchlaufs (fest je Durchlauf und Startwert).
    private double StepValue(long cycle)
    {
        uint hash = unchecked(((uint)cycle * 2_654_435_761u) ^ _lfoSeed);
        hash ^= hash >> 15;
        hash = unchecked(hash * 2_246_822_519u);
        hash ^= hash >> 13;
        return (hash / (double)uint.MaxValue * 2.0) - 1.0;
    }

    private void ConfigureFilter(double cutoffHz, double resonance)
    {
        double clamped = Math.Clamp(cutoffHz, 20.0, _sampleRate * 0.45);
        double g = Math.Tan(Math.PI * clamped / _sampleRate);
        _filterDamping = 2.0 - (1.9 * resonance);
        _filterA1 = 1.0 / (1.0 + (g * (g + _filterDamping)));
        _filterA2 = g * _filterA1;
        _filterA3 = g * _filterA2;

        // Ausgang als Mischung aus Eingang, Band und Tiefpass (ohne Verzweigung je Sample).
        (_filterInputMix, _filterBandMix, _filterLowMix) = _filterType switch
        {
            PadFilterType.LowPass => (0.0, 0.0, 1.0),
            PadFilterType.BandPass => (0.0, _filterDamping, 0.0),
            _ => (1.0, -_filterDamping, -1.0),
        };
    }

    private void SetDrive(double drive)
    {
        _drive = drive;
        _driveNormalization = drive > 0.0 ? 1.0 / Saturate(1.0 + (3.0 * drive)) : 1.0;
    }

    private static (double Left, double Right) Gains(double gain, double pan)
    {
        double angle = (pan + 1.0) * Math.PI / 4.0;
        return (gain * Math.Cos(angle) * Math.Sqrt(2.0), gain * Math.Sin(angle) * Math.Sqrt(2.0));
    }

    /// <summary>Übernimmt Tonhöhe, Lautstärke und Panorama der Note (MIDI 2.0); beim Anschlag sofort, sonst gleitend.</summary>
    public void SetExpression(NoteExpressionTable expression, bool isImmediate)
    {
        _baseStep = _tunedStep * expression.PitchRatio(NoteNumber);
        double volume = expression.Volume(NoteNumber);
        double pan = expression.Pan(NoteNumber);
        bool hasNewGains = volume != _expressionVolume || pan != _expressionPan;
        _expressionVolume = volume;
        _expressionPan = pan;
        if (_isModulated)
        {
            // Der nächste Abschnitt rechnet ohnehin neu.
            UpdateModulation(_elapsed, _elapsed);
        }
        else
        {
            _step = _baseStep;
            if (hasNewGains)
            {
                (_targetLeftGain, _targetRightGain) = Gains(_baseGain * volume, Math.Clamp(_basePan + pan, -1.0, 1.0));
            }
        }

        if (isImmediate && hasNewGains)
        {
            _leftGain = _targetLeftGain;
            _rightGain = _targetRightGain;
        }
    }

    /// <summary>Was die Modulation gerade auf ein Ziel gibt (in seiner Einheit: Halbtöne, Oktaven, dB, Anteil).</summary>
    public double LiveOffset(PadModulationTarget target) => _liveOffsets[(int)target];

    /// <summary>Taste losgelassen (Gate und Schleife klingen aus).</summary>
    public void Release()
    {
        if (_usesEnvelope && !_isOneShot)
        {
            _envelope.ReleaseNote();
        }
    }

    /// <summary>Blendet in einer Zeit aus (Choke, Stimmenklau).</summary>
    public void FadeOut(double milliseconds, double sampleRate)
    {
        if (!IsActive)
        {
            return;
        }

        double samples = Math.Max(1.0, milliseconds * 0.001 * sampleRate);
        double step = _fadeGain / samples;
        if (!_isFading || step > _fadeStep)
        {
            _fadeStep = step;
        }

        _isFading = true;
    }

    /// <summary>Sofort still.</summary>
    public void Silence()
    {
        IsActive = false;
        _isFading = false;
        _layer = null;
        PadIndex = -1;
    }

    /// <summary>Rechnet die Stimme und addiert sie auf die Kanäle.</summary>
    public void RenderAdding(Span<float> leftChannel, Span<float> rightChannel)
    {
        if (!IsActive || _layer is null)
        {
            return;
        }

        int count = Math.Min(leftChannel.Length, rightChannel.Length);
        if (!_isModulated)
        {
            RenderFrames(leftChannel[..count], rightChannel[..count], _targetLeftGain, _targetRightGain);
            return;
        }

        // Laufende Modulation: in Abschnitten von 32 Samples, Pegel und Panorama als Rampe (ohne Knacken).
        int offset = 0;
        while (offset < count && IsActive)
        {
            int length = Math.Min(ControlInterval, count - offset);
            UpdateModulation(_elapsed, _elapsed + length);
            RenderFrames(leftChannel.Slice(offset, length), rightChannel.Slice(offset, length), _targetLeftGain, _targetRightGain);
            _elapsed += length;
            offset += length;
        }
    }

    // Rechnet einen Abschnitt; die Pegel gleiten bis zu den Endwerten.
    private void RenderFrames(Span<float> leftChannel, Span<float> rightChannel, double endLeftGain, double endRightGain)
    {
        float[] leftSamples = _left;
        float[] rightSamples = _right ?? _left;
        bool isStereo = _right is not null;
        ref float leftData = ref MemoryMarshal.GetArrayDataReference(leftSamples);
        ref float rightData = ref MemoryMarshal.GetArrayDataReference(rightSamples);
        int safeHigh = leftSamples.Length - 3;
        int count = Math.Min(leftChannel.Length, rightChannel.Length);
        double length = _endPosition;
        double fadeOutStart = length - _fadeOut;
        bool hasFilter = _filterType != PadFilterType.Off;
        bool hasDrive = _drive > 0.0;
        bool hasBits = _quantization > 0.0;
        double driveGain = 1.0 + (3.0 * _drive);
        double driveNormalization = _driveNormalization;
        double quantization = _quantization;
        double leftGain = _leftGain;
        double rightGain = _rightGain;
        double leftGainStep = (endLeftGain - leftGain) / Math.Max(1, count);
        double rightGainStep = (endRightGain - rightGain) / Math.Max(1, count);
        double step = _step;
        double position = _position;
        double fadeGain = _fadeGain;
        double fadeStep = _fadeStep;
        bool isFading = _isFading;
        double fadeIn = _fadeIn;
        double fadeOut = _fadeOut;
        double a1 = _filterA1;
        double a2 = _filterA2;
        double a3 = _filterA3;
        double inputMix = _filterInputMix;
        double bandMix = _filterBandMix;
        double lowMix = _filterLowMix;
        double left1 = _leftState1;
        double left2 = _leftState2;
        double right1 = _rightState1;
        double right2 = _rightState2;
        bool isActive = true;
        for (int frame = 0; frame < count; frame++)
        {
            if (position >= length)
            {
                if (_isLooping)
                {
                    position -= length;
                }
                else
                {
                    isActive = false;
                    break;
                }
            }

            // Lage im Sample (rückwärts vom Ende her).
            double offset = _isReversed ? length - 1.0 - position : position;
            double exact = _start + (offset > 0.0 ? offset : 0.0);
            int index = (int)exact;
            double fraction = exact - index;
            double leftSample;
            double rightSample;
            if (fraction == 0.0 && (uint)index < (uint)leftSamples.Length)
            {
                // Genau auf einem Sample (gleiche Abtastrate, ungestimmt): ohne Interpolation.
                leftSample = Unsafe.Add(ref leftData, index);
                rightSample = isStereo ? Unsafe.Add(ref rightData, index) : leftSample;
            }
            else if ((uint)(index - 1) < (uint)safeHigh)
            {
                // Mitten im Sample: ohne Randprüfung.
                leftSample = Cubic(ref Unsafe.Add(ref leftData, index - 1), fraction);
                rightSample = isStereo ? Cubic(ref Unsafe.Add(ref rightData, index - 1), fraction) : leftSample;
            }
            else
            {
                leftSample = Interpolate(leftSamples, index, fraction);
                rightSample = isStereo ? Interpolate(rightSamples, index, fraction) : leftSample;
            }

            // Kanten: Blenden am Anfang und Ende des Ausschnitts.
            double gain = 1.0;
            if (position < fadeIn)
            {
                gain = position / fadeIn;
            }

            if (position > fadeOutStart)
            {
                gain *= (length - position) / fadeOut;
            }

            if (_usesEnvelope)
            {
                double level = _envelope.NextSample();
                _hasPeaked |= level >= 0.99;
                if (!_envelope.IsActive || (_endsWhenSilent && _hasPeaked && level <= AudioMath.SilenceThresholdLinear))
                {
                    isActive = false;
                    break;
                }

                gain *= level;
            }

            if (isFading)
            {
                fadeGain -= fadeStep;
                if (fadeGain <= 0.0)
                {
                    isActive = false;
                    break;
                }

                gain *= fadeGain;
            }

            if (hasFilter)
            {
                // Zustandsvariablen-Filter (Zero-Delay-Feedback, Trapez-Integratoren).
                double leftV3 = leftSample - left2;
                double leftBand = (a1 * left1) + (a2 * leftV3);
                double leftLow = left2 + (a2 * left1) + (a3 * leftV3);
                left1 = (2.0 * leftBand) - left1;
                left2 = (2.0 * leftLow) - left2;
                leftSample = (inputMix * leftSample) + (bandMix * leftBand) + (lowMix * leftLow);
                if (isStereo)
                {
                    double rightV3 = rightSample - right2;
                    double rightBand = (a1 * right1) + (a2 * rightV3);
                    double rightLow = right2 + (a2 * right1) + (a3 * rightV3);
                    right1 = (2.0 * rightBand) - right1;
                    right2 = (2.0 * rightLow) - right2;
                    rightSample = (inputMix * rightSample) + (bandMix * rightBand) + (lowMix * rightLow);
                }
                else
                {
                    rightSample = leftSample;
                }
            }

            if (hasDrive)
            {
                leftSample = Saturate(leftSample * driveGain) * driveNormalization;
                rightSample = isStereo ? Saturate(rightSample * driveGain) * driveNormalization : leftSample;
            }

            if (hasBits)
            {
                leftSample = Math.Round(leftSample * quantization) / quantization;
                rightSample = isStereo ? Math.Round(rightSample * quantization) / quantization : leftSample;
            }

            leftChannel[frame] += (float)(leftSample * gain * leftGain);
            rightChannel[frame] += (float)(rightSample * gain * rightGain);
            leftGain += leftGainStep;
            rightGain += rightGainStep;
            position += step;
        }

        _position = position;
        _fadeGain = fadeGain;
        _leftGain = leftGain;
        _rightGain = rightGain;
        _leftState1 = AudioMath.FlushTiny(left1);
        _leftState2 = AudioMath.FlushTiny(left2);
        _rightState1 = AudioMath.FlushTiny(right1);
        _rightState2 = AudioMath.FlushTiny(right2);
        if (!isActive)
        {
            IsActive = false;
            _layer = null;
            PadIndex = -1;
        }
    }

    // Weiche Sättigung (Padé-Näherung von tanh, ab ±3 begrenzt) – billiger als tanh, für Drum-Drive genau genug.
    private static double Saturate(double value)
    {
        double clamped = value > 3.0 ? 3.0 : value < -3.0 ? -3.0 : value;
        double square = clamped * clamped;
        return clamped * (27.0 + square) / (27.0 + (9.0 * square));
    }

    // Catmull-Rom über vier Samples ab „first“ (Index − 1).
    private static double Cubic(ref float first, double fraction)
    {
        double previous = first;
        double current = Unsafe.Add(ref first, 1);
        double next = Unsafe.Add(ref first, 2);
        double afterNext = Unsafe.Add(ref first, 3);
        double linear = 0.5 * (next - previous);
        double quadratic = previous - (2.5 * current) + (2.0 * next) - (0.5 * afterNext);
        double cubic = (0.5 * (afterNext - previous)) + (1.5 * (current - next));
        return (((((cubic * fraction) + quadratic) * fraction) + linear) * fraction) + current;
    }

    // Kubische Hermite-Interpolation (Catmull-Rom) mit Rand-Begrenzung.
    private static double Interpolate(float[] samples, int index, double fraction)
    {
        int last = samples.Length - 1;
        double previous = samples[Math.Clamp(index - 1, 0, last)];
        double current = samples[Math.Clamp(index, 0, last)];
        double next = samples[Math.Clamp(index + 1, 0, last)];
        double afterNext = samples[Math.Clamp(index + 2, 0, last)];
        if (fraction == 0.0)
        {
            return current;
        }

        double linear = 0.5 * (next - previous);
        double quadratic = previous - (2.5 * current) + (2.0 * next) - (0.5 * afterNext);
        double cubic = (0.5 * (afterNext - previous)) + (1.5 * (current - next));
        return (((((cubic * fraction) + quadratic) * fraction) + linear) * fraction) + current;
    }
}

/// <summary>Was die Modulation eines Schlags braucht.</summary>
/// <param name="Random">Zufallswert dieses Schlags −1 … +1.</param>
/// <param name="FreeLfoPhase">Phase des frei laufenden LFO zum Zeitpunkt des Schlags 0 … 1.</param>
/// <param name="LfoRateHertz">Tempo des LFO in Hz (bei Sync aus dem Projekttempo; 0 = aus den Einstellungen).</param>
internal readonly record struct PadModulationContext(double Random, double FreeLfoPhase, double LfoRateHertz)
{
    /// <summary>Ohne Zufall, LFO ab Phase 0.</summary>
    public static PadModulationContext None { get; } = new(0.0, 0.0, 0.0);
}

/// <summary>Parameter-Locks eines Schlags (Drum-Editor): Tonhöhe, Filter, Start und Länge.</summary>
/// <param name="PitchSemitones">Tonhöhe in Halbtönen.</param>
/// <param name="FilterOctaves">Filter in Oktaven.</param>
/// <param name="StartFraction">Start als Anteil des Ausschnitts.</param>
/// <param name="LengthFraction">Länge als Anteil des Ausschnitts (1 = ganz).</param>
internal readonly record struct PadHitModifiers(double PitchSemitones, double FilterOctaves, double StartFraction, double LengthFraction)
{
    /// <summary>Ohne Locks.</summary>
    public static PadHitModifiers None { get; } = new(0.0, 0.0, 0.0, 1.0);
}
