namespace AF.Mixer.Dsp.Instruments.Drums;

/// <summary>Die Instrumente der Drum-Machine.</summary>
public enum DrumSoundKind
{
    /// <summary>Bassdrum.</summary>
    Kick,

    /// <summary>Snare.</summary>
    Snare,

    /// <summary>Händeklatschen.</summary>
    Clap,

    /// <summary>Rimshot / Side-Stick.</summary>
    Rimshot,

    /// <summary>Geschlossene Hi-Hat.</summary>
    ClosedHiHat,

    /// <summary>Offene Hi-Hat.</summary>
    OpenHiHat,

    /// <summary>Tiefe Tom.</summary>
    LowTom,

    /// <summary>Mittlere Tom.</summary>
    MidTom,

    /// <summary>Hohe Tom.</summary>
    HighTom,

    /// <summary>Kuhglocke.</summary>
    Cowbell,

    /// <summary>Becken.</summary>
    Cymbal,
}

/// <summary>Klangfarbe des Kits: Schaltungsprinzip der Klangerzeugung.</summary>
public enum DrumCircuitStyle
{
    /// <summary>Weich, rund, lange Bassdrum (Prinzip der klassischen analogen Rhythmusmaschinen mit Resonanzkreisen).</summary>
    ClassicAnalog,

    /// <summary>Druckvoll mit Klick-Anschlag und starkem Tonhöhenabfall (Prinzip der späteren Analog-/Hybrid-Maschinen).</summary>
    Punchy,
}

/// <summary>Einstellungen eines Instruments im Kit.</summary>
public sealed class DrumSoundSettings
{
    /// <summary>Lautstärke 0 bis 1,5.</summary>
    public double Level { get; set; } = 1.0;

    /// <summary>Stimmung in Halbtönen.</summary>
    public double TuneSemitones { get; set; }

    /// <summary>Ausklingzeit als Faktor (1 = Standard).</summary>
    public double DecayFactor { get; set; } = 1.0;

    /// <summary>Klangfarbe 0 bis 1 (z. B. Snare: Ton ↔ Rauschen, Kick: Klick).</summary>
    public double Tone { get; set; } = 0.5;

    /// <summary>Panorama −1 bis +1.</summary>
    public double Pan { get; set; }
}

/// <summary>Ein Drum-Kit: Schaltungsprinzip und Einstellungen pro Instrument.</summary>
public sealed class DrumKitParameters
{
    /// <summary>Schaltungsprinzip.</summary>
    public DrumCircuitStyle CircuitStyle { get; set; } = DrumCircuitStyle.ClassicAnalog;

    /// <summary>Gesamtlautstärke.</summary>
    public double OutputGain { get; set; } = 0.38;

    /// <summary>Einstellungen je Instrument.</summary>
    public Dictionary<DrumSoundKind, DrumSoundSettings> Sounds { get; set; } = Enum.GetValues<DrumSoundKind>().ToDictionary(kind => kind, _ => new DrumSoundSettings());
}

/// <summary>
/// Drum-Machine mit vollständig synthetisch erzeugten Klängen nach dem Vorbild analoger Rhythmusmaschinen:
/// Bassdrum aus gedämpftem Sinus mit Tonhöhenabfall, Snare aus zwei Resonanzen plus Rauschen,
/// Clap aus mehreren Rauschstößen, Hi-Hats und Becken aus sechs Rechteckoszillatoren (metallischer Klang)
/// mit Bandpass, Kuhglocke aus zwei Rechtecken. Die offene Hi-Hat wird von der geschlossenen abgewürgt.
/// Belegung nach General MIDI, damit Pattern aus anderen Programmen passen.
/// </summary>
public sealed class DrumMachine : IInstrument
{
    private readonly DrumSound[] _sounds;
    private readonly NoteExpressionTable _expression = new();
    private DrumKitParameters _parameters;

    /// <summary>Erzeugt die Drum-Machine mit einem Kit.</summary>
    public DrumMachine(DrumKitParameters parameters)
    {
        _parameters = parameters;
        _sounds =
        [
            new KickSound(),
            new SnareSound(),
            new ClapSound(),
            new RimshotSound(),
            new MetallicSound(DrumSoundKind.ClosedHiHat),
            new MetallicSound(DrumSoundKind.OpenHiHat),
            new TomSound(DrumSoundKind.LowTom, 82.0),
            new TomSound(DrumSoundKind.MidTom, 123.0),
            new TomSound(DrumSoundKind.HighTom, 165.0),
            new CowbellSound(),
            new MetallicSound(DrumSoundKind.Cymbal),
        ];
        ApplyParameters();
    }

    /// <summary>Kit-Einstellungen.</summary>
    public DrumKitParameters Parameters => _parameters;

    /// <summary>Instrument für eine General-MIDI-Note; null, wenn die Note nicht belegt ist.</summary>
    public static DrumSoundKind? SoundForNote(int noteNumber) => noteNumber switch
    {
        35 or 36 => DrumSoundKind.Kick,
        37 => DrumSoundKind.Rimshot,
        38 or 40 => DrumSoundKind.Snare,
        39 => DrumSoundKind.Clap,
        42 or 44 => DrumSoundKind.ClosedHiHat,
        46 => DrumSoundKind.OpenHiHat,
        41 or 43 => DrumSoundKind.LowTom,
        45 or 47 => DrumSoundKind.MidTom,
        48 or 50 => DrumSoundKind.HighTom,
        56 => DrumSoundKind.Cowbell,
        49 or 51 or 57 or 59 => DrumSoundKind.Cymbal,
        _ => null,
    };

    /// <summary>Lädt ein anderes Kit (nicht im Echtzeit-Thread).</summary>
    public void LoadParameters(DrumKitParameters parameters)
    {
        _parameters = parameters;
        ApplyParameters();
    }

    /// <inheritdoc />
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        foreach (DrumSound sound in _sounds)
        {
            sound.Prepare(sampleRate);
        }
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
        if (midiEvent.EventType == MidiEventType.AllNotesOff)
        {
            foreach (DrumSound sound in _sounds)
            {
                sound.Choke();
            }

            _expression.Reset();
            return;
        }

        if (_expression.Handle(midiEvent))
        {
            if (SoundForNote(midiEvent.NoteNumber) is DrumSoundKind expressedKind && _sounds[(int)expressedKind] is { IsActive: true } sounding && sounding.NoteNumber == midiEvent.NoteNumber)
            {
                sounding.SetExpression(_expression, isImmediate: false);
            }

            return;
        }

        if (midiEvent.EventType != MidiEventType.NoteOn || midiEvent.Velocity <= 0f
            || SoundForNote(midiEvent.NoteNumber) is not DrumSoundKind soundKind)
        {
            return;
        }

        DrumSound triggeredSound = _sounds[(int)soundKind];
        if (soundKind == DrumSoundKind.ClosedHiHat)
        {
            _sounds[(int)DrumSoundKind.OpenHiHat].Choke();
        }

        triggeredSound.NoteNumber = midiEvent.NoteNumber;
        triggeredSound.SetExpression(_expression, isImmediate: true);

        // Pedal-Hi-Hat (44) ist kürzer als die geschlossene Hi-Hat (42).
        triggeredSound.Trigger(midiEvent.Velocity, midiEvent.NoteNumber == 44 ? 0.6 : 1.0, midiEvent.Pan);
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        Span<float> leftOutput = leftChannel[..frameCount];
        Span<float> rightOutput = rightChannel[..frameCount];
        leftOutput.Clear();
        rightOutput.Clear();
        foreach (DrumSound sound in _sounds)
        {
            if (sound.IsActive)
            {
                sound.RenderAdding(leftOutput, rightOutput, _parameters.OutputGain);
            }
        }
    }

    /// <inheritdoc />
    public void Reset()
    {
        foreach (DrumSound sound in _sounds)
        {
            sound.Choke();
        }

        _expression.Reset();
    }

    private void ApplyParameters()
    {
        foreach (DrumSound sound in _sounds)
        {
            sound.Settings = _parameters.Sounds.TryGetValue(sound.Kind, out DrumSoundSettings? settings) ? settings : new DrumSoundSettings();
            sound.CircuitStyle = _parameters.CircuitStyle;
        }
    }

    /// <summary>Gemeinsame Grundlage aller Drum-Klänge.</summary>
    private abstract class DrumSound
    {
        private const double SilenceLevel = 1e-4;

        protected DrumSound(DrumSoundKind kind)
        {
            Kind = kind;
        }

        public DrumSoundKind Kind { get; }

        public DrumSoundSettings Settings { get; set; } = new();

        public DrumCircuitStyle CircuitStyle { get; set; }

        public bool IsActive { get; protected set; }

        protected double SampleRate { get; private set; } = 48_000.0;

        protected double Velocity { get; private set; } = 1.0;

        protected double LengthFactor { get; private set; } = 1.0;

        // Stereoposition des letzten Schlags (Drum-Editor), zusätzlich zum Panorama des Sounds.
        private double _notePan;

        // Ausdruck der Note (MIDI 2.0): Tonhöhe als Verhältnis, Lautstärke, Panorama; die Pegel gleiten je Block.
        private double _pitchRatio = 1.0;
        private double _expressionVolume = 1.0;
        private double _expressionPan;
        private bool _hasGains;
        private double _leftGain;
        private double _rightGain;

        /// <summary>Note des letzten Schlags.</summary>
        public int NoteNumber { get; set; } = -1;

        protected AnalogDrift Noise { get; } = new(0xD2D2);

        protected double TuneFactor => Math.Pow(2.0, Settings.TuneSemitones / 12.0) * _pitchRatio;

        public virtual void Prepare(double sampleRate) => SampleRate = sampleRate;

        /// <summary>Übernimmt Tonhöhe, Lautstärke und Panorama der Note; beim Anschlag sofort, sonst gleitend.</summary>
        public void SetExpression(NoteExpressionTable expression, bool isImmediate)
        {
            double pitchRatio = expression.PitchRatio(NoteNumber);
            bool hasNewPitch = pitchRatio != _pitchRatio;
            _pitchRatio = pitchRatio;
            _expressionVolume = expression.Volume(NoteNumber);
            _expressionPan = expression.Pan(NoteNumber);
            _hasGains &= !isImmediate;
            if (hasNewPitch && !isImmediate)
            {
                ApplyPitch();
            }
        }

        public void Trigger(double velocity, double lengthFactor, double notePan = 0.0)
        {
            Velocity = Math.Clamp(velocity, 0.05, 1.0);
            LengthFactor = lengthFactor;
            _notePan = double.IsFinite(notePan) ? Math.Clamp(notePan, -1.0, 1.0) : 0.0;
            IsActive = true;
            OnTrigger();
        }

        public virtual void Choke() => IsActive = false;

        public void RenderAdding(Span<float> leftChannel, Span<float> rightChannel, double outputGain)
        {
            double velocityGain = 0.25 + (0.75 * Velocity * Velocity);
            double soundGain = Settings.Level * velocityGain * outputGain * _expressionVolume;
            double pan = Math.Clamp(Settings.Pan + _notePan + _expressionPan, -1.0, 1.0);
            double endLeftGain = soundGain * Math.Cos((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0);
            double endRightGain = soundGain * Math.Sin((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0);

            // Ein neuer Schlag beginnt mit seinem Pegel, ein klingender gleitet zum neuen.
            double leftGain = _hasGains ? _leftGain : endLeftGain;
            double rightGain = _hasGains ? _rightGain : endRightGain;
            double leftStep = (endLeftGain - leftGain) / Math.Max(1, leftChannel.Length);
            double rightStep = (endRightGain - rightGain) / Math.Max(1, leftChannel.Length);
            _leftGain = endLeftGain;
            _rightGain = endRightGain;
            _hasGains = true;
            double blockPeak = 0.0;
            for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
            {
                double sampleValue = NextSample();
                blockPeak = Math.Max(blockPeak, Math.Abs(sampleValue));
                leftChannel[frameIndex] += (float)(sampleValue * leftGain);
                rightChannel[frameIndex] += (float)(sampleValue * rightGain);
                leftGain += leftStep;
                rightGain += rightStep;
            }

            if (blockPeak < SilenceLevel && IsSilentFromNowOn())
            {
                IsActive = false;
            }
        }

        protected double DecayMultiplier(double timeConstantSeconds)
            => Math.Exp(-1.0 / (Math.Max(0.0005, timeConstantSeconds * Settings.DecayFactor * LengthFactor) * SampleRate));

        protected abstract void OnTrigger();

        /// <summary>Setzt alle Frequenzen, die an der Stimmung hängen (beim Anschlag und bei Tonhöhe je Note).</summary>
        protected abstract void ApplyPitch();

        protected abstract double NextSample();

        protected abstract bool IsSilentFromNowOn();
    }

    private sealed class KickSound : DrumSound
    {
        private double _phase;
        private double _amplitude;
        private double _amplitudeDecay;
        private double _pitchEnvelope;
        private double _pitchDecay;
        private double _clickLevel;
        private double _clickDecay;
        private double _baseFrequency;
        private double _pitchSweepRatio;
        private readonly BiquadFilter _clickFilter = new();

        public KickSound()
            : base(DrumSoundKind.Kick)
        {
        }

        protected override void OnTrigger()
        {
            bool isPunchy = CircuitStyle == DrumCircuitStyle.Punchy;
            ApplyPitch();
            _pitchSweepRatio = isPunchy ? 3.6 : 1.6;
            _pitchEnvelope = 1.0;
            _pitchDecay = DecayMultiplier(isPunchy ? 0.028 : 0.018);
            _amplitude = 1.0;
            _amplitudeDecay = DecayMultiplier(isPunchy ? 0.32 : 0.55);
            _clickLevel = Settings.Tone * (isPunchy ? 0.9 : 0.4);
            _clickDecay = Math.Exp(-1.0 / (0.0025 * SampleRate));
            _clickFilter.Configure(BiquadFilterType.BandPass, isPunchy ? 3_500.0 : 1_800.0, 0.8, SampleRate);
            _phase = 0.0;
        }

        protected override void ApplyPitch() => _baseFrequency = (CircuitStyle == DrumCircuitStyle.Punchy ? 54.0 : 49.0) * TuneFactor;

        protected override double NextSample()
        {
            double frequency = _baseFrequency * (1.0 + ((_pitchSweepRatio - 1.0) * _pitchEnvelope));
            _phase += frequency / SampleRate;
            double body = SineTable.Lookup(_phase) * _amplitude;
            double click = _clickFilter.Process(Noise.NextRandomBipolar() * _clickLevel) + (_clickLevel * _pitchEnvelope * 0.3);
            _pitchEnvelope *= _pitchDecay;
            _amplitude *= _amplitudeDecay;
            _clickLevel *= _clickDecay;

            // Leichte Sättigung wie bei überfahrenen analogen Schaltungen.
            return Math.Tanh((body + click) * 1.4) * 0.95;
        }

        protected override bool IsSilentFromNowOn() => _amplitude < 1e-4;
    }

    private sealed class SnareSound : DrumSound
    {
        private double _firstPhase;
        private double _secondPhase;
        private double _toneAmplitude;
        private double _toneDecay;
        private double _noiseAmplitude;
        private double _noiseDecay;
        private double _firstFrequency;
        private double _secondFrequency;
        private readonly BiquadFilter _noiseHighPass = new();
        private readonly BiquadFilter _noiseLowPass = new();

        public SnareSound()
            : base(DrumSoundKind.Snare)
        {
        }

        protected override void OnTrigger()
        {
            bool isPunchy = CircuitStyle == DrumCircuitStyle.Punchy;
            ApplyPitch();
            _toneAmplitude = 1.0 - (Settings.Tone * 0.6);
            _toneDecay = DecayMultiplier(isPunchy ? 0.07 : 0.05);
            _noiseAmplitude = 0.4 + (Settings.Tone * 0.6);
            _noiseDecay = DecayMultiplier(isPunchy ? 0.16 : 0.12);
            _noiseHighPass.Configure(BiquadFilterType.HighPass, isPunchy ? 1_200.0 : 1_800.0, 0.7, SampleRate);
            _noiseLowPass.Configure(BiquadFilterType.LowPass, isPunchy ? 9_000.0 : 7_000.0, 0.7, SampleRate);
            _firstPhase = 0.0;
            _secondPhase = 0.0;
        }

        protected override void ApplyPitch()
        {
            bool isPunchy = CircuitStyle == DrumCircuitStyle.Punchy;
            double tuning = TuneFactor;
            _firstFrequency = (isPunchy ? 185.0 : 238.0) * tuning;
            _secondFrequency = (isPunchy ? 330.0 : 476.0) * tuning;
        }

        protected override double NextSample()
        {
            _firstPhase += _firstFrequency / SampleRate;
            _secondPhase += _secondFrequency / SampleRate;
            double tone = ((SineTable.Lookup(_firstPhase) * 0.65) + (SineTable.Lookup(_secondPhase) * 0.35)) * _toneAmplitude;
            double noise = _noiseLowPass.Process(_noiseHighPass.Process(Noise.NextRandomBipolar())) * _noiseAmplitude * 1.6;
            _toneAmplitude *= _toneDecay;
            _noiseAmplitude *= _noiseDecay;
            return Math.Tanh((tone + noise) * 1.2) * 0.85;
        }

        protected override bool IsSilentFromNowOn() => _toneAmplitude < 1e-4 && _noiseAmplitude < 1e-4;
    }

    private sealed class ClapSound : DrumSound
    {
        private const int BurstCount = 4;
        private const double BurstSpacingSeconds = 0.0105;
        private readonly BiquadFilter _bandPass = new();
        private int _elapsedSamples;
        private double _burstEnvelope;
        private double _burstDecay;
        private double _tailEnvelope;
        private double _tailDecay;
        private int _burstSpacingSamples;

        public ClapSound()
            : base(DrumSoundKind.Clap)
        {
        }

        protected override void OnTrigger()
        {
            ApplyPitch();
            _elapsedSamples = 0;
            _burstSpacingSamples = (int)(BurstSpacingSeconds * SampleRate);
            _burstEnvelope = 1.0;
            _burstDecay = Math.Exp(-1.0 / (0.0035 * SampleRate));
            _tailEnvelope = 0.0;
            _tailDecay = DecayMultiplier(0.14);
        }

        protected override void ApplyPitch() => _bandPass.Configure(BiquadFilterType.BandPass, 1_150.0 * TuneFactor, 1.4, SampleRate);

        protected override double NextSample()
        {
            int burstIndex = _elapsedSamples / Math.Max(1, _burstSpacingSamples);
            if (_elapsedSamples % Math.Max(1, _burstSpacingSamples) == 0 && burstIndex < BurstCount)
            {
                _burstEnvelope = 1.0;
                if (burstIndex == BurstCount - 1)
                {
                    _tailEnvelope = 0.8;
                }
            }

            _elapsedSamples++;
            double envelope = (burstIndex < BurstCount ? _burstEnvelope : 0.0) + _tailEnvelope;
            _burstEnvelope *= _burstDecay;
            _tailEnvelope *= _tailDecay;
            return _bandPass.Process(Noise.NextRandomBipolar()) * envelope * 2.4;
        }

        protected override bool IsSilentFromNowOn() => _elapsedSamples > _burstSpacingSamples * BurstCount && _tailEnvelope < 1e-4;
    }

    private sealed class RimshotSound : DrumSound
    {
        private readonly BiquadFilter _highPass = new();
        private double _firstPhase;
        private double _secondPhase;
        private double _amplitude;
        private double _decay;
        private double _tuning = 1.0;

        public RimshotSound()
            : base(DrumSoundKind.Rimshot)
        {
        }

        protected override void OnTrigger()
        {
            _highPass.Configure(BiquadFilterType.HighPass, 400.0, 0.7, SampleRate);
            _firstPhase = 0.0;
            _secondPhase = 0.0;
            _amplitude = 1.0;
            _decay = DecayMultiplier(0.009);
            ApplyPitch();
        }

        protected override void ApplyPitch() => _tuning = TuneFactor;

        protected override double NextSample()
        {
            _firstPhase += 455.0 * _tuning / SampleRate;
            _secondPhase += 1_667.0 * _tuning / SampleRate;
            double click = (SineTable.Lookup(_firstPhase) + (SineTable.Lookup(_secondPhase) * 0.8)) * _amplitude;
            _amplitude *= _decay;
            return _highPass.Process(Math.Tanh(click * 2.0)) * 0.8;
        }

        protected override bool IsSilentFromNowOn() => _amplitude < 1e-4;
    }

    private sealed class TomSound : DrumSound
    {
        private readonly double _nominalFrequency;
        private double _phase;
        private double _tunedFrequency;
        private double _amplitude;
        private double _amplitudeDecay;
        private double _pitchEnvelope;
        private double _pitchDecay;
        private double _noiseAmplitude;
        private double _noiseDecay;
        private readonly BiquadFilter _noiseFilter = new();

        public TomSound(DrumSoundKind kind, double nominalFrequency)
            : base(kind)
        {
            _nominalFrequency = nominalFrequency;
        }

        protected override void OnTrigger()
        {
            bool isPunchy = CircuitStyle == DrumCircuitStyle.Punchy;
            _phase = 0.0;
            _amplitude = 1.0;
            _amplitudeDecay = DecayMultiplier(isPunchy ? 0.22 : 0.3);
            _pitchEnvelope = 1.0;
            _pitchDecay = DecayMultiplier(isPunchy ? 0.05 : 0.08);
            _noiseAmplitude = 0.15 + (Settings.Tone * 0.3);
            _noiseDecay = DecayMultiplier(0.04);
            _noiseFilter.Configure(BiquadFilterType.BandPass, _nominalFrequency * 6.0, 0.8, SampleRate);
            ApplyPitch();
        }

        protected override void ApplyPitch() => _tunedFrequency = _nominalFrequency * TuneFactor;

        protected override double NextSample()
        {
            bool isPunchy = CircuitStyle == DrumCircuitStyle.Punchy;
            double frequency = _tunedFrequency * (1.0 + ((isPunchy ? 0.6 : 0.3) * _pitchEnvelope));
            _phase += frequency / SampleRate;
            double body = SineTable.Lookup(_phase) * _amplitude;
            double noise = _noiseFilter.Process(Noise.NextRandomBipolar()) * _noiseAmplitude;
            _amplitude *= _amplitudeDecay;
            _pitchEnvelope *= _pitchDecay;
            _noiseAmplitude *= _noiseDecay;
            return Math.Tanh((body + noise) * 1.2) * 0.85;
        }

        protected override bool IsSilentFromNowOn() => _amplitude < 1e-4;
    }

    private sealed class CowbellSound : DrumSound
    {
        private readonly PolyBlepOscillator _lowerOscillator = new() { Waveform = Waveform.Pulse, PulseWidth = 0.5 };
        private readonly PolyBlepOscillator _upperOscillator = new() { Waveform = Waveform.Pulse, PulseWidth = 0.5 };
        private readonly BiquadFilter _bandPass = new();
        private double _fastEnvelope;
        private double _slowEnvelope;
        private double _fastDecay;
        private double _slowDecay;

        public CowbellSound()
            : base(DrumSoundKind.Cowbell)
        {
        }

        protected override void OnTrigger()
        {
            ApplyPitch();
            _fastEnvelope = 0.7;
            _slowEnvelope = 0.3;
            _fastDecay = DecayMultiplier(0.012);
            _slowDecay = DecayMultiplier(0.12);
        }

        protected override void ApplyPitch()
        {
            double tuning = TuneFactor;
            _lowerOscillator.SetFrequency(540.0 * tuning, SampleRate);
            _upperOscillator.SetFrequency(800.0 * tuning, SampleRate);
            _bandPass.Configure(BiquadFilterType.BandPass, 2_640.0 * tuning, 1.2, SampleRate);
        }

        protected override double NextSample()
        {
            double squares = _lowerOscillator.NextSample() + _upperOscillator.NextSample();
            double sampleValue = _bandPass.Process(squares) * (_fastEnvelope + _slowEnvelope) * 1.4;
            _fastEnvelope *= _fastDecay;
            _slowEnvelope *= _slowDecay;
            return sampleValue;
        }

        protected override bool IsSilentFromNowOn() => _slowEnvelope < 1e-4;
    }

    /// <summary>Hi-Hats und Becken: sechs Rechtecke in unharmonischen Abständen, Bandpass und Hochpass.</summary>
    private sealed class MetallicSound : DrumSound
    {
        private static readonly double[] OscillatorFrequencies = [205.3, 304.4, 369.6, 522.7, 540.0, 800.0];

        private readonly PolyBlepOscillator[] _oscillators = [.. OscillatorFrequencies.Select(_ => new PolyBlepOscillator { Waveform = Waveform.Pulse, PulseWidth = 0.5 })];
        private readonly BiquadFilter _bandPass = new();
        private readonly BiquadFilter _highPass = new();
        private double _envelope;
        private double _decay;
        private double _noiseMix;

        public MetallicSound(DrumSoundKind kind)
            : base(kind)
        {
        }

        public override void Choke()
        {
            // Schnell, aber nicht hart abwürgen (kein Knacksen).
            _decay = Math.Exp(-1.0 / (0.004 * SampleRate));
        }

        protected override void OnTrigger()
        {
            bool isCymbal = Kind == DrumSoundKind.Cymbal;
            bool isPunchy = CircuitStyle == DrumCircuitStyle.Punchy;
            ApplyPitch();
            _highPass.Configure(BiquadFilterType.HighPass, isCymbal ? 4_500.0 : 7_000.0, 0.7, SampleRate);
            double timeConstant = Kind switch
            {
                DrumSoundKind.ClosedHiHat => 0.035,
                DrumSoundKind.OpenHiHat => 0.28,
                _ => 1.1,
            };
            _envelope = 1.0;
            _decay = DecayMultiplier(timeConstant);
            _noiseMix = (isPunchy ? 0.45 : 0.15) + (Settings.Tone * 0.3);
        }

        protected override void ApplyPitch()
        {
            bool isCymbal = Kind == DrumSoundKind.Cymbal;
            bool isPunchy = CircuitStyle == DrumCircuitStyle.Punchy;
            double tuning = TuneFactor;
            double frequencyScale = tuning * (isCymbal ? 1.15 : 1.0);
            for (int oscillatorIndex = 0; oscillatorIndex < _oscillators.Length; oscillatorIndex++)
            {
                _oscillators[oscillatorIndex].SetFrequency(OscillatorFrequencies[oscillatorIndex] * frequencyScale * (isPunchy ? 1.6 : 1.0), SampleRate);
            }

            _bandPass.Configure(BiquadFilterType.BandPass, (isCymbal ? 7_000.0 : 10_000.0) * tuning, isCymbal ? 0.6 : 1.0, SampleRate);
        }

        protected override double NextSample()
        {
            double squares = 0.0;
            foreach (PolyBlepOscillator oscillator in _oscillators)
            {
                squares += oscillator.NextSample();
            }

            double metallic = (squares / _oscillators.Length * (1.0 - _noiseMix)) + (Noise.NextRandomBipolar() * _noiseMix);
            double sampleValue = _highPass.Process(_bandPass.Process(metallic)) * _envelope * 2.6;
            _envelope *= _decay;
            return sampleValue;
        }

        protected override bool IsSilentFromNowOn() => _envelope < 1e-4;
    }
}
