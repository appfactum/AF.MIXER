using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>
/// Eine Schicht der AF Keys: Stimmen eines Modells, Dämpfer und Pedale, mitschwingende Saiten, die Signalkette der
/// Familie (Flügel: Deckel und Gehäuse; E-Piano: Klangregler, Preamp, Envelope-Wah, EQ, Vari-Pan; Clavinet:
/// Filterschalter, Preamp, Wah, EQ; Cembalo: Deckel und Resonanzboden) und die Effekte der Schicht (Kompressor,
/// Phaser oder Chorus, Delay). Alle Methoden außer <see cref="Prepare"/> laufen im Audio-Thread ohne Speicheranlage.
/// </summary>
internal sealed class KeysLayerEngine
{
    public const int VoiceCount = 48;
    private const int PendingCapacity = 64;
    private const int SubBlock = 32;

    private readonly KeysVoice[] _voices;
    private readonly KeysResonanceBank _resonance = new();
    private readonly double[] _frequencies = new double[128];
    private readonly double[] _gains = new double[128];
    private readonly bool[] _keyDown = new bool[128];
    private readonly bool[] _sostenutoKeys = new bool[128];
    private readonly int[] _soundingCount = new int[128];
    private readonly PendingNote[] _pending = new PendingNote[PendingCapacity];
    private readonly AnalogDrift _noise = new(0x7E57);
    private readonly BiquadFilter _leftLid = new();
    private readonly BiquadFilter _rightLid = new();
    private readonly BiquadFilter[] _leftCabinet = [new(), new(), new()];
    private readonly BiquadFilter[] _rightCabinet = [new(), new(), new()];
    private readonly BiquadFilter[] _leftBoard = [new(), new(), new(), new()];
    private readonly BiquadFilter[] _rightBoard = [new(), new(), new(), new()];
    private readonly BiquadFilter _leftTone = new();
    private readonly BiquadFilter _rightTone = new();
    private readonly BiquadFilter[] _leftEq = [new(), new(), new()];
    private readonly BiquadFilter[] _rightEq = [new(), new(), new()];
    private readonly BiquadFilter[] _leftClav = [new(), new(), new(), new()];
    private readonly BiquadFilter[] _rightClav = [new(), new(), new(), new()];
    private readonly BiquadFilter _pedalNoiseFilter = new();
    private readonly DcBlocker _leftDc = new();
    private readonly DcBlocker _rightDc = new();
    private readonly CompressorEffect _compressor = new();
    private readonly ChorusEffect _chorus = new();
    private readonly KeysDelay _delay = new();
    private readonly KeysPhaser _phaser = new();
    private float[] _left = new float[512];
    private float[] _right = new float[512];
    private float[] _mono = new float[512];
    private double _sampleRate = 48_000.0;
    private long _startCounter;
    private int _pendingCount;
    private KeysLayerParameters _layer = new();
    private KeysParameters _sound = new();
    private KeysFamily _family;

    // Zustände der Signalkette.
    private double _wahEnvelope;
    private double _wahLow;
    private double _wahBand;
    private double _variPanPhase;
    private double _pedalNoiseAmplitude;
    private double _pedalNoiseDecay;
    private double _pedalThumpAmplitude;
    private double _pedalThumpPhase;
    private double _pedalThumpDecay;
    private double _lastPedal;
    private bool _wasDamperUp;

    // Zuletzt eingestellte Werte (Filter nur bei Änderung neu berechnen).
    private double _configuredLid = double.NaN;
    private KeysModel _configuredBodyModel = (KeysModel)(-1);
    private double _configuredDistance = double.NaN;
    private double _configuredTone = double.NaN;
    private double _configuredEq = double.NaN;
    private int _configuredClav = -1;
    private KeysFamily _configuredFamily = (KeysFamily)(-1);
    private double _configuredCompressor = double.NaN;
    private double _configuredChorus = double.NaN;
    private int _configuredTuning;
    private bool _isTuningDirty = true;

    public KeysLayerEngine(uint seed, NoteExpressionTable expression)
    {
        Expression = expression;
        _voices = new KeysVoice[VoiceCount];
        for (int index = 0; index < VoiceCount; index++)
        {
            _voices[index] = new KeysVoice(seed + (uint)(index * 7919));
        }
    }

    private struct PendingNote
    {
        public int NoteNumber;
        public double Velocity;
        public int SamplesLeft;
        public bool IsReleased;
    }

    /// <summary>Ausdruck einzelner Noten, gemeinsam für beide Schichten.</summary>
    private NoteExpressionTable Expression { get; }

    /// <summary>Pedalstellungen (vom Instrument gesetzt).</summary>
    public double SustainPedal { get; set; }

    /// <summary>Leise-Pedal 0 … 1.</summary>
    public double SoftPedal { get; set; }

    /// <summary>Modulationsrad 0 … 1.</summary>
    public double ModulationWheel { get; set; }

    /// <summary>Songtempo.</summary>
    public double BeatsPerMinute { get; set; } = 120.0;

    /// <summary>Klingende Stimmen (Tests).</summary>
    public int ActiveVoiceCount
    {
        get
        {
            int count = 0;
            foreach (KeysVoice voice in _voices)
            {
                if (voice.IsActive)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Etwas klingt oder wartet noch.</summary>
    public bool IsBusy => _pendingCount > 0 || ActiveVoiceCount > 0;

    public void Prepare(double sampleRate, int maximumBlockSize)
    {
        _sampleRate = sampleRate;
        // Innere Puffer höchstens 1024 Samples: längere Blöcke (Offline-Rendering) werden in Teilen gerechnet.
        int size = Math.Clamp(maximumBlockSize, SubBlock, 1_024);
        _left = new float[size];
        _right = new float[size];
        _mono = new float[size];
        foreach (KeysVoice voice in _voices)
        {
            voice.Prepare(sampleRate);
        }

        _resonance.Prepare(sampleRate);
        _leftDc.Prepare(sampleRate);
        _rightDc.Prepare(sampleRate);
        _noise.Prepare(sampleRate);
        _compressor.Prepare(sampleRate, size);
        _chorus.Prepare(sampleRate, size);
        _delay.Prepare(sampleRate);
        _phaser.Prepare(sampleRate);
        _configuredLid = double.NaN;
        _configuredBodyModel = (KeysModel)(-1);
        _configuredDistance = double.NaN;
        _configuredTone = double.NaN;
        _configuredEq = double.NaN;
        _configuredClav = -1;
        _configuredFamily = (KeysFamily)(-1);
        _configuredCompressor = double.NaN;
        _configuredChorus = double.NaN;
        _isTuningDirty = true;
        Configure();
    }

    /// <summary>Neue Einstellungen (Audio-Thread).</summary>
    public void Load(KeysLayerParameters layer, KeysParameters sound)
    {
        bool modelChanged = layer.Model != _layer.Model;
        int tuning = HashCode.Combine(sound.ConcertPitchHz, sound.StretchTuning, sound.Temperament, sound.TemperamentRoot, layer.Octave, layer.DecayFactor, layer.StereoWidth);
        if (tuning != _configuredTuning || !ReferenceEquals(sound.KeyTuningCents, _sound.KeyTuningCents) || !ReferenceEquals(sound.KeyVolumeDecibels, _sound.KeyVolumeDecibels))
        {
            _configuredTuning = tuning;
            _isTuningDirty = true;
        }

        _layer = layer;
        _sound = sound;
        if (modelChanged)
        {
            // Anderes Instrument: klingende Töne sofort beenden (die Stimmen würden sonst im alten Modell weiterlaufen).
            foreach (KeysVoice voice in _voices)
            {
                voice.Silence();
            }

            _resonance.Reset();
        }

        Configure();
    }

    public void NoteOn(int noteNumber, double velocity, int delaySamples)
    {
        if ((uint)noteNumber >= 128u)
        {
            return;
        }

        _keyDown[noteNumber] = true;
        if (delaySamples <= 0)
        {
            Start(noteNumber, velocity);
            return;
        }

        if (_pendingCount < PendingCapacity)
        {
            _pending[_pendingCount++] = new PendingNote { NoteNumber = noteNumber, Velocity = velocity, SamplesLeft = delaySamples };
        }
        else
        {
            Start(noteNumber, velocity);
        }
    }

    public void NoteOff(int noteNumber)
    {
        if ((uint)noteNumber >= 128u)
        {
            return;
        }

        _keyDown[noteNumber] = false;
        for (int index = 0; index < _pendingCount; index++)
        {
            if (_pending[index].NoteNumber == noteNumber)
            {
                _pending[index].IsReleased = true;
            }
        }

        foreach (KeysVoice voice in _voices)
        {
            if (voice.IsActive && voice.PlayedNote == noteNumber)
            {
                voice.IsKeyHeld = false;
            }
        }
    }

    /// <summary>Ausdruck einer Note hat sich geändert: klingende Stimmen dieser Taste gleiten mit.</summary>
    public void UpdateExpression(int noteNumber)
    {
        double pitchRatio = Expression.PitchRatio(noteNumber);
        float volume = Expression.Volume(noteNumber);
        float pan = Expression.Pan(noteNumber);
        foreach (KeysVoice voice in _voices)
        {
            if (voice.IsActive && voice.PlayedNote == noteNumber && !voice.IsRetiring)
            {
                voice.SetExpression(pitchRatio, volume, pan, isImmediate: false);
            }
        }
    }

    /// <summary>Sostenuto gedrückt: gerade gehaltene Tasten bleiben frei; losgelassen: Halten endet.</summary>
    public void SetSostenuto(bool isDown)
    {
        for (int note = 0; note < 128; note++)
        {
            _sostenutoKeys[note] = isDown && _keyDown[note];
        }

        foreach (KeysVoice voice in _voices)
        {
            voice.IsSostenutoHeld = isDown && voice.IsActive && voice.IsKeyHeld;
        }
    }

    public void AllNotesOff()
    {
        Array.Clear(_keyDown);
        Array.Clear(_sostenutoKeys);
        _pendingCount = 0;
        foreach (KeysVoice voice in _voices)
        {
            voice.IsKeyHeld = false;
            voice.IsSostenutoHeld = false;
        }
    }

    public void Reset()
    {
        AllNotesOff();
        foreach (KeysVoice voice in _voices)
        {
            voice.Silence();
        }

        _resonance.Reset();
        _compressor.RequestReset();
        _chorus.RequestReset();
        if (_delay.IsAllocated)
        {
            _delay.Reset();
        }
        _phaser.Reset();
        _wahEnvelope = 0.0;
        _wahLow = 0.0;
        _wahBand = 0.0;
        _pedalNoiseAmplitude = 0.0;
        _pedalThumpAmplitude = 0.0;
    }

    /// <summary>Rendert die Schicht (überschreibt).</summary>
    public void Render(Span<float> left, Span<float> right, in EffectTiming timing)
    {
        int total = Math.Min(left.Length, right.Length);
        for (int offset = 0; offset < total; offset += _left.Length)
        {
            int length = Math.Min(_left.Length, total - offset);
            RenderBlock(left.Slice(offset, length), right.Slice(offset, length), timing);
        }
    }

    // ---------------------------------------------------------------- Noten

    private void Start(int noteNumber, double velocity)
    {
        if (_isTuningDirty)
        {
            UpdateTuning();
        }

        // Dieselbe Taste noch einmal: der alte Ton blendet weich aus (der Hammer trifft die schwingenden Saiten).
        foreach (KeysVoice voice in _voices)
        {
            if (voice.IsActive && voice.PlayedNote == noteNumber && !voice.IsRetiring)
            {
                voice.Retire();
            }
        }

        KeysVoice target = FindVoice(out bool isStolen);
        KeysLayerParameters layer = _layer;
        int sounding = Math.Clamp(noteNumber + (layer.Octave * 12), 0, 127);
        KeysStrike strike = new()
        {
            Model = layer.Model,
            NoteNumber = sounding,
            FrequencyHz = _frequencies[noteNumber],
            Velocity = velocity,
            NoteGain = _gains[noteNumber],
            Brightness = layer.Brightness,
            DecayFactor = layer.DecayFactor,
            StereoWidth = layer.StereoWidth,
            Stiffness = layer.Stiffness,
            UnisonDetuneCents = layer.UnisonDetuneCents,
            HammerNoise = layer.HammerNoise,
            KeyOffNoise = layer.KeyOffNoise,
            Bark = layer.Bark,
            Bell = layer.Bell,
            Voicing = layer.Voicing,
            SoftPedal = SoftPedal,
            KeyOffResponse = _sound.KeyOffResponse,
            ClavPickup = layer.ClavPickup,
            ClavMute = layer.ClavMute,
            Harpsichord8I = layer.Harpsichord8I,
            Harpsichord8II = layer.Harpsichord8II,
            Harpsichord4 = layer.Harpsichord4,
            HarpsichordLute = layer.HarpsichordLute,
        };
        target.Start(strike, isStolen);
        target.StartOrder = ++_startCounter;

        // Die Stimme merkt sich die gespielte Taste (für Loslassen und Pedale); gestimmt ist sie auf die klingende.
        target.IsKeyHeld = _keyDown[noteNumber];
        target.PlayedNote = noteNumber;
        target.SetExpression(Expression.PitchRatio(noteNumber), Expression.Volume(noteNumber), Expression.Pan(noteNumber), isImmediate: true);
    }

    private KeysVoice FindVoice(out bool isStolen)
    {
        KeysVoice? best = null;
        double bestScore = double.MaxValue;
        foreach (KeysVoice voice in _voices)
        {
            if (!voice.IsActive)
            {
                isStolen = false;
                return voice;
            }

            // Zuerst ausblendende, dann losgelassene leise, zuletzt die älteste gehaltene Stimme.
            double score = voice.IsRetiring ? 0.0 : voice.IsKeyHeld ? 2.0 + (voice.StartOrder * 1e-12) : 1.0 + voice.Loudness;
            if (score < bestScore)
            {
                bestScore = score;
                best = voice;
            }
        }

        isStolen = true;
        return best!;
    }

    // ---------------------------------------------------------------- Einstellungen

    private void UpdateTuning()
    {
        _isTuningDirty = false;
        KeysTuning.Compute(_sound, _layer.Octave, _frequencies, _gains);

        // Die Resonanzsaiten liegen auf den klingenden Tasten (ohne Oktavlage gerechnet).
        Span<double> keyFrequencies = stackalloc double[128];
        Span<double> keyGains = stackalloc double[128];
        KeysTuning.Compute(_sound, 0, keyFrequencies, keyGains);
        _resonance.Tune(keyFrequencies, _layer.DecayFactor, _layer.StereoWidth);
    }

    private void Configure()
    {
        KeysLayerParameters layer = _layer;
        _family = layer.Family;
        if (_isTuningDirty)
        {
            UpdateTuning();
        }

        bool familyChanged = _family != _configuredFamily;
        _configuredFamily = _family;

        // Deckel: zu = Höhen weg (Hochton-Kuhschwanz bis −10 dB) und etwas weniger Präsenz.
        double lid = _family is KeysFamily.Grand or KeysFamily.Upright or KeysFamily.PluckedKeys ? layer.Lid : 1.0;
        double distance = _sound.Distance;
        if (familyChanged || lid != _configuredLid || layer.Model != _configuredBodyModel || distance != _configuredDistance)
        {
            _configuredLid = lid;
            _configuredBodyModel = layer.Model;
            _configuredDistance = distance;
            double gain = -10.0 * (1.0 - lid);
            _leftLid.Configure(BiquadFilterType.HighShelf, 2_200.0, 0.6, _sampleRate, gain);
            _rightLid.Configure(BiquadFilterType.HighShelf, 2_200.0, 0.6, _sampleRate, gain);

            // Gehäuse/Resonanzboden: drei breite Formanten (Klavier: höher und kastiger).
            bool isUpright = _family == KeysFamily.Upright;
            bool isHarpsichord = layer.Model == KeysModel.Harpsichord;
            for (int index = 0; index < 3; index++)
            {
                double formant = index switch
                {
                    0 => isHarpsichord ? 180.0 : isUpright ? 140.0 : 170.0,
                    1 => isHarpsichord ? 420.0 : isUpright ? 330.0 : 230.0,
                    _ => isHarpsichord ? 1_200.0 : isUpright ? 620.0 : 520.0,
                };
                _leftCabinet[index].Configure(BiquadFilterType.BandPass, formant, 1.4, _sampleRate);
                _rightCabinet[index].Configure(BiquadFilterType.BandPass, formant * 1.06, 1.4, _sampleRate);
            }

            // Hörposition. Der Klang der Saiten selbst ist an nah abgenommenen Einzeltönen eines Konzertflügels gemessen
            // (Hörposition 0); die Klangformung im Saal (1) an einer Konzertsaal-Aufnahme: weniger Mulm um 350 Hz, deutlich
            // weniger nasale Mitten um 1,3 kHz, mehr Präsenz um 6 kHz, kaum tiefster Bass. Das Cembalo bleibt neutral.
            double listener = isHarpsichord ? 0.0 : distance;
            for (int index = 0; index < 2; index++)
            {
                BiquadFilter[] board = index == 0 ? _leftBoard : _rightBoard;
                board[0].Configure(BiquadFilterType.Peak, 350.0, 0.8, _sampleRate, -3.9 * listener);
                board[1].Configure(BiquadFilterType.Peak, 1_280.0, 1.0, _sampleRate, -8.0 * listener);
                board[2].Configure(BiquadFilterType.Peak, 5_900.0, 0.8, _sampleRate, 8.0 * listener);
                board[3].Configure(BiquadFilterType.HighPass, 20.0 * Math.Pow(50.0 / 20.0, listener), 0.7, _sampleRate);
            }
        }

        // Klangregler des E-Pianos (Tiefpass des Verstärkers).
        double tone = layer.Brightness;
        if (familyChanged || tone != _configuredTone)
        {
            _configuredTone = tone;
            double cutoff = 1_500.0 * Math.Pow(10.0, tone);
            _leftTone.Configure(BiquadFilterType.LowPass, cutoff, 0.6, _sampleRate);
            _rightTone.Configure(BiquadFilterType.LowPass, cutoff, 0.6, _sampleRate);
        }

        double eq = layer.EqBassDecibels + (layer.EqMidDecibels * 31.0) + (layer.EqMidHz * 0.001) + (layer.EqTrebleDecibels * 977.0);
        if (familyChanged || eq != _configuredEq)
        {
            _configuredEq = eq;
            ConfigureEq(_leftEq, layer);
            ConfigureEq(_rightEq, layer);
        }

        int clav = (layer.ClavBrilliant ? 1 : 0) | (layer.ClavTreble ? 2 : 0) | (layer.ClavMedium ? 4 : 0) | (layer.ClavSoft ? 8 : 0);
        if (familyChanged || clav != _configuredClav)
        {
            _configuredClav = clav;
            ConfigureClav(_leftClav, layer);
            ConfigureClav(_rightClav, layer);
        }

        double compressor = (layer.IsCompressorOn ? 1.0 : 0.0) + layer.CompressorAmount;
        if (compressor != _configuredCompressor)
        {
            _configuredCompressor = compressor;
            double amount = layer.CompressorAmount;
            double threshold = -8.0 - (26.0 * amount);
            double ratio = 2.0 + (6.0 * amount);
            _compressor.SetParameter("threshold", threshold);
            _compressor.SetParameter("ratio", ratio);
            _compressor.SetParameter("attack", 6.0);
            _compressor.SetParameter("release", 160.0);
            _compressor.SetParameter("knee", 6.0);
            _compressor.SetParameter("makeup", Math.Min(18.0, -threshold * (1.0 - (1.0 / ratio)) * 0.5));
            _compressor.IsBypassed = !layer.IsCompressorOn;
        }

        double chorus = layer.ModulationRateHz + (layer.ModulationDepth * 17.0) + (layer.ModulationMix * 313.0) + (int)layer.ModulationEffect * 7_919.0;
        if (chorus != _configuredChorus)
        {
            _configuredChorus = chorus;
            _chorus.SetParameter("rate", layer.ModulationRateHz);
            _chorus.SetParameter("depth", 0.4 + (5.0 * layer.ModulationDepth));
            _chorus.SetParameter("delay", 7.0);
            _chorus.SetParameter("feedback", 0.0);
            _chorus.SetParameter("mix", layer.ModulationMix * 100.0);
            _chorus.IsBypassed = layer.ModulationEffect != KeysModulationEffect.Chorus;
        }

        // Speicher erst bei Bedarf: Delay beim ersten Einschalten, Saiten bei Clavinet und Cembalo.
        if (layer.IsDelayOn && !_delay.IsAllocated)
        {
            _delay.Allocate();
        }

        if (layer.Family == KeysFamily.PluckedKeys && !_voices[0].HasStrings)
        {
            foreach (KeysVoice voice in _voices)
            {
                voice.AllocateStrings();
            }
        }
    }

    private void ConfigureEq(BiquadFilter[] filters, KeysLayerParameters layer)
    {
        filters[0].Configure(BiquadFilterType.LowShelf, 120.0, 0.7, _sampleRate, layer.EqBassDecibels);
        filters[1].Configure(BiquadFilterType.Peak, layer.EqMidHz, 0.8, _sampleRate, layer.EqMidDecibels);
        filters[2].Configure(BiquadFilterType.HighShelf, 5_000.0, 0.7, _sampleRate, layer.EqTrebleDecibels);
    }

    // Filterschalter des Clavinets: Brilliant (Höhen an, Bass weg), Treble, Medium (Resonanzen), Soft (dunkel).
    private void ConfigureClav(BiquadFilter[] filters, KeysLayerParameters layer)
    {
        filters[0].Configure(BiquadFilterType.HighShelf, 3_000.0, 0.7, _sampleRate, layer.ClavBrilliant ? 7.0 : 0.0);
        filters[1].Configure(BiquadFilterType.Peak, 2_400.0, 1.2, _sampleRate, layer.ClavTreble ? 6.0 : 0.0);
        filters[2].Configure(BiquadFilterType.Peak, 850.0, 1.1, _sampleRate, layer.ClavMedium ? 6.0 : 0.0);
        filters[3].Configure(BiquadFilterType.HighShelf, 1_200.0, 0.6, _sampleRate, layer.ClavSoft ? -14.0 : 0.0);
    }

    // ---------------------------------------------------------------- Verarbeitung

    private void RenderBlock(Span<float> output, Span<float> outputRight, in EffectTiming timing)
    {
        int length = output.Length;
        Span<float> left = _left.AsSpan(0, length);
        Span<float> right = _right.AsSpan(0, length);
        left.Clear();
        right.Clear();
        KeysLayerParameters layer = _layer;
        bool isHammered = _family is KeysFamily.Grand or KeysFamily.Upright;

        UpdatePedalNoise();
        for (int offset = 0; offset < length; offset += SubBlock)
        {
            int count = Math.Min(SubBlock, length - offset);
            AdvancePending(count);
            UpdateDampers(isHammered);
            Span<float> subLeft = left.Slice(offset, count);
            Span<float> subRight = right.Slice(offset, count);
            foreach (KeysVoice voice in _voices)
            {
                if (voice.IsActive)
                {
                    voice.RenderAdding(subLeft, subRight);
                }
            }

            RenderPedalNoise(subLeft, subRight);
        }

        if (isHammered)
        {
            // Mitschwingende Saiten: Eingang ist der trockene Klang (Mono), Ausgang kommt dazu.
            Span<float> mono = _mono.AsSpan(0, length);
            for (int frame = 0; frame < length; frame++)
            {
                mono[frame] = 0.5f * (left[frame] + right[frame]);
            }

            UpdateResonance();
            _resonance.Process(mono, left, right);
        }

        switch (_family)
        {
            case KeysFamily.Grand:
            case KeysFamily.Upright:
                ApplyBody(left, right, layer.Cabinet);
                break;
            case KeysFamily.ElectricPiano:
                ApplyElectricChain(left, right, layer, timing, applyTone: true, applyVariPan: true);
                break;
            default:
                if (layer.Model == KeysModel.Clavinet)
                {
                    RemoveDc(left, right);
                    for (int frame = 0; frame < length; frame++)
                    {
                        double l = left[frame];
                        double r = right[frame];
                        for (int stage = 0; stage < 4; stage++)
                        {
                            l = _leftClav[stage].Process(l);
                            r = _rightClav[stage].Process(r);
                        }

                        left[frame] = (float)l;
                        right[frame] = (float)r;
                    }

                    ApplyElectricChain(left, right, layer, timing, applyTone: false, applyVariPan: false);
                }
                else
                {
                    RemoveDc(left, right);
                    ApplyBody(left, right, layer.Cabinet);
                }

                break;
        }

        // Effekte der Schicht.
        _compressor.Process(left, right, timing);
        if (layer.ModulationEffect == KeysModulationEffect.Phaser)
        {
            _phaser.Process(left, right, layer.ModulationRateHz, layer.ModulationDepth, layer.ModulationMix);
        }

        _chorus.Process(left, right, timing);
        if (layer.IsDelayOn)
        {
            double seconds = layer.IsDelaySynced
                ? layer.DelayBeats * 60.0 / Math.Max(20.0, BeatsPerMinute)
                : layer.DelayMilliseconds * 0.001;
            _delay.Process(left, right, seconds, layer.DelayFeedback, layer.DelayMix);
        }

        float level = (float)layer.Level;
        for (int frame = 0; frame < length; frame++)
        {
            output[frame] = left[frame] * level;
            outputRight[frame] = right[frame] * level;
        }

        FlushFilters();
    }

    private void AdvancePending(int count)
    {
        int index = 0;
        while (index < _pendingCount)
        {
            _pending[index].SamplesLeft -= count;
            if (_pending[index].SamplesLeft <= 0)
            {
                PendingNote note = _pending[index];
                _pending[index] = _pending[--_pendingCount];
                Start(note.NoteNumber, note.Velocity);
                if (note.IsReleased)
                {
                    foreach (KeysVoice voice in _voices)
                    {
                        if (voice.IsActive && voice.PlayedNote == note.NoteNumber && voice.IsKeyHeld && !_keyDown[note.NoteNumber])
                        {
                            voice.IsKeyHeld = false;
                        }
                    }
                }

                continue;
            }

            index++;
        }
    }

    // Haltepedal mit Halbpedal: unter ~15 % greifen die Dämpfer voll, ab ~80 % sind sie ganz gehoben.
    private double PedalFreedom => SmoothStep(0.15, 0.8, SustainPedal);

    private static double SmoothStep(double edge0, double edge1, double value)
    {
        double t = Math.Clamp((value - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - (2.0 * t));
    }

    private void UpdateDampers(bool isHammered)
    {
        double freedom = PedalFreedom;
        foreach (KeysVoice voice in _voices)
        {
            if (!voice.IsActive)
            {
                continue;
            }

            bool held = voice.IsKeyHeld || voice.IsSostenutoHeld;
            voice.Damping = held ? 0.0 : 1.0 - freedom;
        }

        _ = isHammered;
    }

    private void UpdateResonance()
    {
        KeysLayerParameters layer = _layer;
        Array.Clear(_soundingCount);
        foreach (KeysVoice voice in _voices)
        {
            if (voice.IsActive && !voice.IsRetiring && (uint)voice.NoteNumber < 128u)
            {
                _soundingCount[voice.NoteNumber]++;
            }
        }

        double pedal = PedalFreedom;
        int octave = layer.Octave * 12;
        for (int keyIndex = 0; keyIndex < KeysParameters.KeyCount; keyIndex++)
        {
            int note = KeysParameters.FirstKey + keyIndex;
            int played = note - octave;
            bool held = (uint)played < 128u && (_keyDown[played] || _sostenutoKeys[played]);
            bool noDamper = note > 90;
            double stringLevel = held ? layer.StringResonance : 0.0;
            double damperLevel = pedal * layer.DamperResonance;
            double duplexLevel = noDamper ? layer.Duplex : 0.0;
            double freedom = Math.Max(held ? 1.0 : 0.0, Math.Max(pedal, noDamper ? 1.0 : 0.0));
            double output = Math.Max(stringLevel, Math.Max(damperLevel, duplexLevel));
            _resonance.SetString(keyIndex, freedom, output * 0.9, _soundingCount[note] > 0);
        }
    }

    private void UpdatePedalNoise()
    {
        double pedal = SustainPedal;
        bool isUp = pedal >= 0.5;
        if (isUp != _wasDamperUp)
        {
            _wasDamperUp = isUp;
            KeysLayerParameters layer = _layer;
            if (layer.Family != KeysFamily.PluckedKeys || layer.Model == KeysModel.Harpsichord)
            {
                double level = layer.PedalNoise * (layer.Family == KeysFamily.ElectricPiano ? 0.5 : 1.0);
                if (isUp)
                {
                    // Dämpfer heben ab: Rauschen der freien Saiten und das Pedal selbst.
                    _pedalNoiseAmplitude = 0.012 * level;
                    _pedalNoiseDecay = Math.Exp(-1.0 / (0.09 * _sampleRate));
                    _pedalNoiseFilter.Configure(BiquadFilterType.BandPass, 520.0, 0.7, _sampleRate);
                    _pedalThumpAmplitude = 0.01 * level;
                }
                else
                {
                    _pedalNoiseAmplitude = 0.006 * level;
                    _pedalNoiseDecay = Math.Exp(-1.0 / (0.04 * _sampleRate));
                    _pedalNoiseFilter.Configure(BiquadFilterType.BandPass, 300.0, 0.8, _sampleRate);
                    _pedalThumpAmplitude = 0.014 * level;
                }

                _pedalThumpPhase = 0.0;
                _pedalThumpDecay = Math.Exp(-1.0 / (0.03 * _sampleRate));
            }
        }

        _lastPedal = pedal;
    }

    private void RenderPedalNoise(Span<float> left, Span<float> right)
    {
        if (_pedalNoiseAmplitude < 1e-7 && _pedalThumpAmplitude < 1e-7)
        {
            return;
        }

        double increment = 62.0 / _sampleRate;
        for (int frame = 0; frame < left.Length; frame++)
        {
            double noise = _pedalNoiseFilter.Process(_noise.NextRandomBipolar() * _pedalNoiseAmplitude);
            _pedalThumpPhase += increment;
            if (_pedalThumpPhase >= 1.0)
            {
                _pedalThumpPhase -= 1.0;
            }

            double thump = SineTable.Lookup(_pedalThumpPhase) * _pedalThumpAmplitude;
            _pedalNoiseAmplitude *= _pedalNoiseDecay;
            _pedalThumpAmplitude *= _pedalThumpDecay;
            float value = (float)(noise + thump);
            left[frame] += value;
            right[frame] += value;
        }

        _pedalNoiseFilter.FlushDenormals();
    }

    private void ApplyBody(Span<float> left, Span<float> right, double cabinet)
    {
        float body = (float)(cabinet * 0.9);
        for (int frame = 0; frame < left.Length; frame++)
        {
            double l = left[frame];
            double r = right[frame];
            double bodyLeft = 0.0;
            double bodyRight = 0.0;
            if (body > 0f)
            {
                for (int index = 0; index < 3; index++)
                {
                    bodyLeft += _leftCabinet[index].Process(l);
                    bodyRight += _rightCabinet[index].Process(r);
                }
            }

            double boardLeft = l + (bodyLeft * body);
            double boardRight = r + (bodyRight * body);
            for (int stage = 0; stage < 4; stage++)
            {
                boardLeft = _leftBoard[stage].Process(boardLeft);
                boardRight = _rightBoard[stage].Process(boardRight);
            }

            left[frame] = (float)_leftLid.Process(boardLeft);
            right[frame] = (float)_rightLid.Process(boardRight);
        }
    }

    private void RemoveDc(Span<float> left, Span<float> right)
    {
        for (int frame = 0; frame < left.Length; frame++)
        {
            left[frame] = (float)_leftDc.Process(left[frame]);
            right[frame] = (float)_rightDc.Process(right[frame]);
        }
    }

    // E-Piano und Clavinet: Klangregler, Preamp (Drive), Envelope-Wah, 3-Band-EQ, Vari-Pan.
    private void ApplyElectricChain(Span<float> left, Span<float> right, KeysLayerParameters layer, in EffectTiming timing, bool applyTone, bool applyVariPan)
    {
        int length = left.Length;
        double drive = 1.0 + (3.0 * layer.Bark);
        double driveNormalization = 1.0 / (1.0 + (1.1 * layer.Bark));
        double wah = layer.Wah;
        double attack = 1.0 - Math.Exp(-1.0 / (0.003 * _sampleRate));
        double release = 1.0 - Math.Exp(-1.0 / (0.12 * _sampleRate));
        double variPanDepth = applyVariPan ? Math.Clamp(layer.VariPanDepth + (ModulationWheel * 0.5), 0.0, 1.0) : 0.0;
        double rateHz = layer.IsVariPanSynced
            ? Math.Max(1.0, BeatsPerMinute) / 60.0 / Math.Max(0.0625, layer.VariPanBeats)
            : layer.VariPanRateHz;
        double increment = rateHz / _sampleRate;
        bool isTremolo = layer.VariPanMode == KeysVariPanMode.Tremolo;
        for (int frame = 0; frame < length; frame++)
        {
            double l = applyTone ? _leftDc.Process(_leftTone.Process(left[frame])) : left[frame];
            double r = applyTone ? _rightDc.Process(_rightTone.Process(right[frame])) : right[frame];

            // Preamp: weiche Sättigung, die mit dem Bark zunimmt.
            l = AudioMath.FastTanh(l * drive) * driveNormalization;
            r = AudioMath.FastTanh(r * drive) * driveNormalization;

            if (wah > 0.0)
            {
                double mono = 0.5 * (l + r);
                double magnitude = Math.Abs(mono);
                _wahEnvelope += (magnitude - _wahEnvelope) * (magnitude > _wahEnvelope ? attack : release);
                double cutoff = Math.Min(3_800.0, 350.0 * Math.Pow(2.0, Math.Min(3.4, _wahEnvelope * 18.0 * wah)));
                double coefficient = 2.0 * Math.Sin(Math.PI * cutoff / _sampleRate);
                double high = mono - _wahLow - (0.28 * _wahBand);
                _wahBand += coefficient * high;
                _wahLow += coefficient * _wahBand;
                // Bandpass (Güte ≈ 3,6) auf etwa +5 dB Spitze normiert, damit das Wah färbt, aber nicht übersteuert.
                double filtered = (_wahBand * 0.5) + (_wahLow * 0.3);
                l = (l * (1.0 - wah)) + (filtered * wah);
                r = (r * (1.0 - wah)) + (filtered * wah);
            }

            for (int band = 0; band < 3; band++)
            {
                l = _leftEq[band].Process(l);
                r = _rightEq[band].Process(r);
            }

            if (variPanDepth > 0.0)
            {
                _variPanPhase += increment;
                if (_variPanPhase >= 1.0)
                {
                    _variPanPhase -= 1.0;
                }

                double wave = VariPanWave(layer.VariPanWave, _variPanPhase);
                if (isTremolo)
                {
                    double gain = 1.0 - (variPanDepth * 0.5 * (1.0 + wave));
                    l *= gain;
                    r *= gain;
                }
                else
                {
                    double pan = variPanDepth * wave;
                    double mono = 0.5 * (l + r);
                    double side = 0.5 * (l - r);
                    double leftGain = Math.Cos((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0);
                    double rightGain = Math.Sin((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0);
                    l = (mono * leftGain) + side;
                    r = (mono * rightGain) - side;
                }
            }

            left[frame] = (float)l;
            right[frame] = (float)r;
        }

        _wahBand = AudioMath.FlushTiny(_wahBand);
        _wahLow = AudioMath.FlushTiny(_wahLow);
        _ = timing;
    }

    private static double VariPanWave(KeysVariPanWave wave, double phase) => wave switch
    {
        KeysVariPanWave.Triangle => phase < 0.5 ? (4.0 * phase) - 1.0 : 3.0 - (4.0 * phase),
        KeysVariPanWave.Ramp => (2.0 * phase) - 1.0,
        KeysVariPanWave.Square => AudioMath.FastTanh(5.0 * SineTable.Lookup(phase)),
        _ => SineTable.Lookup(phase),
    };

    private void FlushFilters()
    {
        _leftLid.FlushDenormals();
        _rightLid.FlushDenormals();
        for (int index = 0; index < 4; index++)
        {
            _leftBoard[index].FlushDenormals();
            _rightBoard[index].FlushDenormals();
        }
        _leftTone.FlushDenormals();
        _rightTone.FlushDenormals();
        for (int index = 0; index < 3; index++)
        {
            _leftCabinet[index].FlushDenormals();
            _rightCabinet[index].FlushDenormals();
            _leftEq[index].FlushDenormals();
            _rightEq[index].FlushDenormals();
        }

        for (int index = 0; index < 4; index++)
        {
            _leftClav[index].FlushDenormals();
            _rightClav[index].FlushDenormals();
        }
    }
}
