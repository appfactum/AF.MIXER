using System.Numerics;

namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>Was eine Stimme zum Anschlagen braucht (Werte der Schicht und der Taste).</summary>
internal struct KeysStrike
{
    public KeysModel Model;
    public int NoteNumber;
    public double FrequencyHz;
    public double Velocity;
    public double NoteGain;
    public double Brightness;
    public double DecayFactor;
    public double StereoWidth;
    public double Stiffness;
    public double UnisonDetuneCents;
    public double HammerNoise;
    public double KeyOffNoise;
    public double Bark;
    public double Bell;
    public double Voicing;
    public double SoftPedal;
    public double KeyOffResponse;
    public KeysClavPickup ClavPickup;
    public double ClavMute;
    public bool Harpsichord8I;
    public bool Harpsichord8II;
    public bool Harpsichord4;
    public bool HarpsichordLute;
}

/// <summary>
/// Eine Stimme der AF Keys mit drei Klangerzeugern je nach Modell:
/// <list type="bullet">
/// <item>Flügel/Klavier: modal – bis zu 64 Teiltöne mit Saitensteifigkeit (fₖ = k·f₀·√(1+B·k²)), Hammerspektrum aus
/// Anschlagspunkt und Filzhärte (hart gespielt = heller), Chorsaiten (1–3 je Ton, leicht verstimmt: Schwebung),
/// zweistufigem Abklingen (Sofort- und Nachklang), Hammer- und Resonanzbodenklopfen, Filzdämpfer und Dämpfergeräusch.</item>
/// <item>E-Piano: Zinke bzw. Zunge (Grundschwingung, Glocken-Mode, Einschwingen) vor einem nichtlinearen Tonabnehmer –
/// elektromagnetisch (Fluss-Ableitung, Tine) bzw. elektrostatisch (Kapazität, Reed); daher Bark und Biss bei hartem Spiel.</item>
/// <item>Clavinet und Cembalo: Wellenleiter-Saiten; beim Clavinet schlägt die Tangente an und hält die Saite, zwei
/// Tonabnehmer greifen an verschiedenen Stellen ab; beim Cembalo zupft der Kiel (Register 8′ I, 8′ II, 4′, Laute).</item>
/// </list>
/// Die Dämpfung (Taste los, Pedal, Halbpedal) setzt die Schicht je Abschnitt über <see cref="Damping"/>.
/// </summary>
internal sealed class KeysVoice
{
    private const int ChunkFrames = 32;
    private const int OscillatorCapacity = 80;
    private const int MaximumPartials = 56;
    private const int UnisonPartials = 8;
    private const float SilenceLevel = 2e-6f;

    // Bis kurz unter die halbe Abtastrate: So kippen hochgestimmte Teiltöne nicht ins Hörbare zurück.
    private const double MaximumIncrement = 0.485;

    private readonly float[] _real = new float[OscillatorCapacity];
    private readonly float[] _imaginary = new float[OscillatorCapacity];
    private readonly float[] _cosine = new float[OscillatorCapacity];
    private readonly float[] _sine = new float[OscillatorCapacity];
    private readonly double[] _increments = new double[OscillatorCapacity];
    private readonly double[] _stringFrequencies = new double[3];
    private readonly float[] _promptAmplitude = new float[OscillatorCapacity];
    private readonly float[] _afterAmplitude = new float[OscillatorCapacity];
    private readonly float[] _promptDecay = new float[OscillatorCapacity];
    private readonly float[] _afterDecay = new float[OscillatorCapacity];
    private readonly Vector<float>[] _laneSums = new Vector<float>[ChunkFrames];
    private readonly KeysString[] _strings = [new(), new(), new()];
    private readonly float[] _stringLevels = new float[3];
    private readonly double[] _stringPluckPositions = new double[3];
    private readonly bool[] _stringIsLute = new bool[3];
    private readonly AnalogDrift _noise;
    private readonly BiquadFilter _knockFilter = new();
    private readonly BiquadFilter _releaseFilter = new();

    private double _sampleRate = 48_000.0;
    private KeysModel _model;
    private int _oscillatorCount;
    private int _stringCount;
    private double _leftGain = 1.0;
    private double _rightGain = 1.0;

    // Ausdruck der Note (MIDI 2.0): Tonhöhe als Verhältnis, Lautstärke mit Panorama je Kanal.
    private double _pitchRatio = 1.0;
    private (double Phase, double Bell, double Attack, double Gain) _untunedElectric;
    private float _expressionLeft = 1f;
    private float _expressionRight = 1f;
    private float _targetExpressionLeft = 1f;
    private float _targetExpressionRight = 1f;

    // Hammer und Mechanik.
    private double _knockAmplitude;

    // Hammerkontakt: Der Ton baut sich weich über die Kontaktzeit des Filzes auf (0 … 1 als Halbkosinus).
    private double _onsetPhase = 1.0;
    private double _onsetStep;

    // Aufblühen: Nach dem schnellen Hammerkontakt kommt der Resonanzboden erst über 10–30 ms in Schwung.
    private double _bloomGap;
    private double _bloomDecay;
    private double _knockDecay;
    private double _thumpPhase;
    private double _thumpIncrement;
    private double _thumpAmplitude;
    private double _thumpDecay;
    private double _releaseNoiseAmplitude;
    private double _releaseNoiseDecay;
    private double _releaseNoiseLevel;
    private bool _hasReleaseNoise;

    // Dämpfer.
    private double _damperSeconds = 0.15;
    private double _appliedDamping;
    private double _lossDamping = -1.0;
    private bool _hasDamper = true;
    private bool _isStolenFade;
    private double _stealFade = 1.0;
    private double _stealFadeStep;
    private double _retireFade = 1.0;
    private double _retireStep;

    // E-Piano.
    private double _phase;
    private double _phaseIncrement;
    private double _bellPhase;
    private double _bellIncrement;
    private double _attackPhase;
    private double _attackIncrement;
    private double _slowAmplitude;
    private double _fastAmplitude;
    private double _slowDecay;
    private double _fastDecay;
    private double _bellAmplitude;
    private double _bellDecay;
    private double _attackAmplitude;
    private double _attackDecay;
    private double _pickupOffset;
    private double _pickupDrive;
    private double _pickupGain;
    private double _previousFlux;

    // Clavinet und Cembalo.
    private int _excitationRemaining;
    private int _excitationLength;
    private double _excitationAmplitude;
    private int _upperPickupSamples;
    private int _lowerPickupSamples;
    private KeysClavPickup _clavPickup;
    private double _clavSustainSeconds;
    private double _clavLowPass;
    private double _releasePluck;
    private double _stringDecaySeconds;
    private double _stringLowPass;
    private double _stringEnvelope;

    public KeysVoice(uint seed)
    {
        _noise = new AnalogDrift(seed);
    }

    /// <summary>Klingende Taste (mit Oktavlage).</summary>
    public int NoteNumber { get; private set; } = -1;

    /// <summary>Gespielte Taste (für Loslassen und Pedale).</summary>
    public int PlayedNote { get; set; } = -1;

    /// <summary>Klingt.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Taste gedrückt.</summary>
    public bool IsKeyHeld { get; set; }

    /// <summary>Vom Sostenuto-Pedal gehalten.</summary>
    public bool IsSostenutoHeld { get; set; }

    /// <summary>Reihenfolge des Anschlags.</summary>
    public long StartOrder { get; set; }

    /// <summary>Wird gerade ausgeblendet (gleiche Taste neu angeschlagen).</summary>
    public bool IsRetiring => _retireStep > 0.0;

    /// <summary>Gewünschte Dämpfung 0 (frei) … 1 (ganz gedämpft); von der Schicht je Abschnitt gesetzt.</summary>
    public double Damping { get; set; }

    /// <summary>Hat einen Dämpfer (oberste Töne des Flügels haben keinen).</summary>
    public bool HasDamper => _hasDamper;

    /// <summary>Lautstärke des Gesamtklangs (für die Wahl der zu stehlenden Stimme).</summary>
    public double Loudness { get; private set; }

    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        foreach (KeysString keysString in _strings)
        {
            keysString.Prepare(sampleRate);
        }

        _noise.Prepare(sampleRate);
    }

    /// <summary>Saitenpuffer anlegen (Clavinet, Cembalo); nicht im Echtzeit-Thread, außer beim ersten Modellwechsel.</summary>
    public void AllocateStrings()
    {
        foreach (KeysString keysString in _strings)
        {
            keysString.Allocate();
        }
    }

    /// <summary>Saitenpuffer vorhanden.</summary>
    public bool HasStrings => _strings[0].IsAllocated;

    /// <summary>Beendet die Stimme sofort.</summary>
    public void Silence()
    {
        IsActive = false;
        IsKeyHeld = false;
        IsSostenutoHeld = false;
        NoteNumber = -1;
        PlayedNote = -1;
        _retireStep = 0.0;
    }

    /// <summary>Langsam ausblenden (dieselbe Taste wurde neu angeschlagen; ~80 ms).</summary>
    public void Retire()
    {
        if (IsActive && _retireStep == 0.0)
        {
            _retireStep = 1.0 / (0.08 * _sampleRate);
        }
    }

    /// <summary>Schlägt einen Ton an.</summary>
    public void Start(in KeysStrike strike, bool isStolen)
    {
        _model = strike.Model;
        _pitchRatio = 1.0;
        _expressionLeft = 1f;
        _expressionRight = 1f;
        _targetExpressionLeft = 1f;
        _targetExpressionRight = 1f;
        NoteNumber = strike.NoteNumber;
        IsKeyHeld = true;
        IsSostenutoHeld = false;
        Damping = 0.0;
        _appliedDamping = 0.0;
        _lossDamping = -1.0;
        _retireFade = 1.0;
        _retireStep = 0.0;
        _isStolenFade = isStolen;
        _stealFade = isStolen ? 0.0 : 1.0;
        _stealFadeStep = 1.0 / (0.004 * _sampleRate);
        _hasReleaseNoise = false;
        _releaseNoiseAmplitude = 0.0;
        _releaseNoiseLevel = strike.KeyOffNoise;
        _oscillatorCount = 0;
        _stringCount = 0;
        _knockAmplitude = 0.0;
        _thumpAmplitude = 0.0;
        _slowAmplitude = 0.0;
        _fastAmplitude = 0.0;
        _bellAmplitude = 0.0;
        _attackAmplitude = 0.0;
        _excitationRemaining = 0;
        _stringEnvelope = 1.0;
        _onsetPhase = 1.0;
        _bloomGap = 0.0;

        int note = strike.NoteNumber;
        double pan = Math.Clamp((note - 64) / 44.0, -1.0, 1.0) * strike.StereoWidth;
        _leftGain = Math.Cos((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0) * strike.NoteGain;
        _rightGain = Math.Sin((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0) * strike.NoteGain;

        switch (KeysLayerParameters.FamilyOf(strike.Model))
        {
            case KeysFamily.Grand:
            case KeysFamily.Upright:
                StartHammered(strike);
                break;
            case KeysFamily.ElectricPiano:
                StartElectric(strike);
                break;
            default:
                if (!HasStrings)
                {
                    // Saitenpuffer fehlen noch (sollte die Schicht vorher anlegen): lieber still als falsch.
                    IsActive = false;
                    return;
                }

                if (strike.Model == KeysModel.Clavinet)
                {
                    StartClavinet(strike);
                }
                else
                {
                    StartHarpsichord(strike);
                }

                break;
        }

        Loudness = strike.Velocity;
        IsActive = true;
    }

    /// <summary>Übernimmt Tonhöhe, Lautstärke und Panorama der Note (MIDI 2.0); beim Anschlag sofort, sonst gleitend.</summary>
    public void SetExpression(double pitchRatio, float volume, float pan, bool isImmediate)
    {
        _targetExpressionLeft = volume * Math.Min(1f, 1f - pan);
        _targetExpressionRight = volume * Math.Min(1f, 1f + pan);
        if (isImmediate)
        {
            _expressionLeft = _targetExpressionLeft;
            _expressionRight = _targetExpressionRight;
        }

        if (pitchRatio == _pitchRatio || !IsActive)
        {
            return;
        }

        // Die Phasen laufen weiter, nur die Schrittweiten ändern sich.
        if (_pitchRatio == 1.0)
        {
            _untunedElectric = (_phaseIncrement, _bellIncrement, _attackIncrement, _pickupGain);
        }

        _pitchRatio = pitchRatio;
        switch (KeysLayerParameters.FamilyOf(_model))
        {
            case KeysFamily.Grand:
            case KeysFamily.Upright:
                for (int index = 0; index < _oscillatorCount; index++)
                {
                    (double sine, double cosine) = Math.SinCos(2.0 * Math.PI * Math.Min(MaximumIncrement, _increments[index] * pitchRatio));
                    _sine[index] = (float)sine;
                    _cosine[index] = (float)cosine;
                }

                break;
            case KeysFamily.ElectricPiano:
                _phaseIncrement = Math.Min(MaximumIncrement, _untunedElectric.Phase * pitchRatio);
                _bellIncrement = Math.Min(MaximumIncrement, _untunedElectric.Bell * pitchRatio);
                _attackIncrement = Math.Min(MaximumIncrement, _untunedElectric.Attack * pitchRatio);
                if (_model != KeysModel.Reed)
                {
                    // Die Spannung des Tonabnehmers wächst mit der Frequenz; der Pegel der Note soll gleich bleiben.
                    _pickupGain = _untunedElectric.Gain / pitchRatio;
                }

                break;
            default:
                for (int index = 0; index < _stringCount; index++)
                {
                    _strings[index].Retune(_stringFrequencies[index] * pitchRatio);
                }

                break;
        }
    }

    /// <summary>Rendert die Stimme und addiert sie (Stereo).</summary>
    public void RenderAdding(Span<float> left, Span<float> right)
    {
        if (!IsActive)
        {
            return;
        }

        int frameCount = Math.Min(left.Length, right.Length);
        Span<float> ownLeft = stackalloc float[ChunkFrames];
        Span<float> ownRight = stackalloc float[ChunkFrames];
        for (int chunkStart = 0; chunkStart < frameCount; chunkStart += ChunkFrames)
        {
            int length = Math.Min(ChunkFrames, frameCount - chunkStart);
            UpdateDamping(length);
            scoped Span<float> chunkLeft = left.Slice(chunkStart, length);
            scoped Span<float> chunkRight = right.Slice(chunkStart, length);

            // Mit eigener Lautstärke oder eigenem Panorama getrennt rechnen und gleitend dazumischen.
            bool hasOwnGain = _expressionLeft != 1f || _expressionRight != 1f || _targetExpressionLeft != 1f || _targetExpressionRight != 1f;
            if (hasOwnGain)
            {
                ownLeft.Clear();
                ownRight.Clear();
                chunkLeft = ownLeft[..length];
                chunkRight = ownRight[..length];
            }

            switch (KeysLayerParameters.FamilyOf(_model))
            {
                case KeysFamily.Grand:
                case KeysFamily.Upright:
                    RenderHammered(chunkLeft, chunkRight);
                    break;
                case KeysFamily.ElectricPiano:
                    RenderElectric(chunkLeft, chunkRight);
                    break;
                default:
                    RenderStrings(chunkLeft, chunkRight);
                    break;
            }

            if (hasOwnGain)
            {
                float leftStep = (_targetExpressionLeft - _expressionLeft) / length;
                float rightStep = (_targetExpressionRight - _expressionRight) / length;
                for (int frame = 0; frame < length; frame++)
                {
                    left[chunkStart + frame] += chunkLeft[frame] * (_expressionLeft + (leftStep * frame));
                    right[chunkStart + frame] += chunkRight[frame] * (_expressionRight + (rightStep * frame));
                }

                _expressionLeft = _targetExpressionLeft;
                _expressionRight = _targetExpressionRight;
            }

            if (!IsActive)
            {
                return;
            }
        }
    }

    // ---------------------------------------------------------------- Dämpfer

    private void UpdateDamping(int length)
    {
        // Die Dämpfer setzen über ~10 ms weich auf bzw. heben ab (Filz, Mechanik).
        double target = _hasDamper ? Math.Clamp(Damping, 0.0, 1.0) : 0.0;
        double previous = _appliedDamping;
        _appliedDamping += (target - _appliedDamping) * Math.Min(1.0, length / (0.01 * _sampleRate));
        if (previous < 0.6 && _appliedDamping >= 0.6 && !_hasReleaseNoise)
        {
            TriggerReleaseNoise();
        }

        if (target < 0.3)
        {
            _hasReleaseNoise = false;
        }

        if (_stringCount > 0 && Math.Abs(_appliedDamping - _lossDamping) > 0.002)
        {
            _lossDamping = _appliedDamping;
            double sustain = _model == KeysModel.Clavinet ? _clavSustainSeconds : _stringDecaySeconds;
            double lowPass = _model == KeysModel.Clavinet ? _clavLowPass : _stringLowPass;
            for (int index = 0; index < _stringCount; index++)
            {
                double stringSustain = _stringIsLute[index] ? Math.Min(sustain, 0.7) : sustain;
                double stringLowPass = _stringIsLute[index] ? 0.48 : lowPass;
                double decay = Math.Exp(Math.Log(stringSustain) + ((Math.Log(_damperSeconds) - Math.Log(stringSustain)) * _appliedDamping));
                _strings[index].SetLoss(stringLowPass + ((0.48 - stringLowPass) * _appliedDamping * 0.6), decay);
            }
        }

        for (int index = 0; index < _stringCount; index++)
        {
            _strings[index].Glide(0.35f);
        }
    }

    private void TriggerReleaseNoise()
    {
        _hasReleaseNoise = true;
        double level = _releaseNoiseLevel * (0.4 + (0.6 * Loudness));
        switch (KeysLayerParameters.FamilyOf(_model))
        {
            case KeysFamily.Grand:
            case KeysFamily.Upright:
                // Filz legt sich auf die Saite, Taste kehrt zurück: dumpfes, kurzes Geräusch.
                _releaseNoiseAmplitude = 0.006 * level;
                _releaseNoiseDecay = Math.Exp(-1.0 / (0.025 * _sampleRate));
                _releaseFilter.Configure(BiquadFilterType.BandPass, 420.0 + (NoteNumber * 4.0), 0.9, _sampleRate);
                _thumpAmplitude += 0.004 * level;
                break;
            case KeysFamily.ElectricPiano:
                _releaseNoiseAmplitude = 0.004 * level;
                _releaseNoiseDecay = Math.Exp(-1.0 / (0.02 * _sampleRate));
                _releaseFilter.Configure(BiquadFilterType.LowPass, 700.0, 0.7, _sampleRate);
                break;
            default:
                if (_model == KeysModel.Clavinet)
                {
                    // Die Tangente springt von der Saite: kleiner Zupfer, dazu der Tastenanschlag nach oben.
                    _releasePluck = 0.25 * level * Loudness;
                    _releaseNoiseAmplitude = 0.005 * level;
                    _releaseFilter.Configure(BiquadFilterType.BandPass, 1_800.0, 0.8, _sampleRate);
                }
                else
                {
                    // Springer fällt zurück: Klick des Kiels und des Dämpfertuchs.
                    _releasePluck = 0.06 * level;
                    _releaseNoiseAmplitude = 0.012 * level;
                    _releaseFilter.Configure(BiquadFilterType.HighPass, 2_500.0, 0.7, _sampleRate);
                }

                _releaseNoiseDecay = Math.Exp(-1.0 / (0.008 * _sampleRate));
                _excitationRemaining = Math.Max(_excitationRemaining, 0);
                break;
        }
    }

    private double NextMechanicalNoise()
    {
        double value = 0.0;
        if (_knockAmplitude > 1e-7)
        {
            value += _knockFilter.Process(_noise.NextRandomBipolar() * _knockAmplitude);
            _knockAmplitude *= _knockDecay;
        }

        if (_thumpAmplitude > 1e-7)
        {
            _thumpPhase += _thumpIncrement;
            if (_thumpPhase >= 1.0)
            {
                _thumpPhase -= 1.0;
            }

            value += SineTable.Lookup(_thumpPhase) * _thumpAmplitude;
            _thumpAmplitude *= _thumpDecay;
        }

        if (_releaseNoiseAmplitude > 1e-7)
        {
            value += _releaseFilter.Process(_noise.NextRandomBipolar() * _releaseNoiseAmplitude);
            _releaseNoiseAmplitude *= _releaseNoiseDecay;
        }

        return value;
    }

    private bool MechanicsAreQuiet => _knockAmplitude <= 1e-7 && _thumpAmplitude <= 1e-7 && _releaseNoiseAmplitude <= 1e-7;

    private double NextFade()
    {
        double fade = _stealFade * _retireFade;
        if (_isStolenFade)
        {
            _stealFade += _stealFadeStep;
            if (_stealFade >= 1.0)
            {
                _stealFade = 1.0;
                _isStolenFade = false;
            }
        }

        if (_retireStep > 0.0)
        {
            _retireFade = Math.Max(0.0, _retireFade - _retireStep);
        }

        return fade;
    }

    private void FinishChunk(double level)
    {
        Loudness = level;
        _knockFilter.FlushDenormals();
        _releaseFilter.FlushDenormals();
        if ((level < SilenceLevel && MechanicsAreQuiet && _excitationRemaining <= 0) || (_retireStep > 0.0 && _retireFade <= 0.0))
        {
            IsActive = false;
            IsKeyHeld = false;
            IsSostenutoHeld = false;
            _retireStep = 0.0;
        }
    }

    // ---------------------------------------------------------------- Flügel und Klavier

    // Saitensteifigkeit je Ton: Minimum um F2, umsponnene Basssaiten etwas steifer, Diskant stark ansteigend.
    private static double Inharmonicity(int note)
    {
        double exponent = note < 41
            ? -3.85 + (0.55 * Math.Pow((41 - note) / 20.0, 2.0))
            : -3.85 + (2.25 * Math.Pow((note - 41) / 67.0, 1.5));
        return Math.Pow(10.0, exponent);
    }

    // Nachhallzeit (T60) des Nachklangs der Grundschwingung in Sekunden.
    private static double AfterSoundSeconds(int note)
    {
        // Gemessen (Steinway B): etwa 39 s bei C2, 27 s bei C3, 18 s bei C4, 12 s bei C5, 8 s bei C6, 5 s bei C7.
        return Math.Clamp(64.0 * Math.Pow(2.0, -(note - 21) / 21.0), 1.5, 70.0);
    }

    private static double Hash(int value)
    {
        uint x = (uint)(value * 747796405 + 2891336453);
        x = ((x >> 16) ^ x) * 0x45d9f3b;
        x = (x >> 16) ^ x;
        return (x & 0xFFFF) / 65535.0;
    }

    private void StartHammered(in KeysStrike strike)
    {
        int note = strike.NoteNumber;
        double f0 = strike.FrequencyHz;
        double velocity = Math.Clamp(strike.Velocity, 0.01, 1.0);
        double softPedal = Math.Clamp(strike.SoftPedal, 0.0, 1.0);
        bool isUpright = strike.Model is KeysModel.Upright or KeysModel.Saloon;
        bool isHistoric = strike.Model == KeysModel.HistoricGrand;

        // Lautheit wächst schneller als die Anschlagstärke; das Leise-Pedal (una corda) nimmt Pegel und Glanz.
        double loudness = Math.Pow(velocity, 1.7) * (1.0 - (0.3 * softPedal));
        double hardness = Math.Clamp(strike.Brightness - (0.25 * softPedal), 0.0, 1.0);
        double inharmonicity = Inharmonicity(note) * strike.Stiffness;

        // Klangfarbe aus gemessenen Obertonreihen eines Konzertflügels (pp/mf, je Tonhöhe): Die Anschlagstärke wählt die
        // Reihe; Härteregler, Leise-Pedal und Modell verschieben nur die Klangfarbe, nicht die Lautheit. Filz ist
        // nichtlinear: leise bleibt er weich und dunkel, im Diskant sind die Töne fast reine Grundtöne.
        double dynamic = KeysHammerSpectra.DynamicPosition(velocity) + ((hardness - 0.5) * 1.6) - (0.4 * softPedal) - (isHistoric ? 0.5 : 0.0);

        // Kontaktzeit: im Bass und leise gespielt bis ~4 ms, im Diskant und Forte unter 1 ms. Solange der Hammer
        // auf der Saite liegt, wächst ihre Auslenkung; der Ton beginnt weich statt mit dem Knack einer Zupfsaite.
        double contactSeconds = (0.0042 - (0.0026 * velocity)) * Math.Pow(2.0, -(note - 60) / 36.0) * (0.8 + (0.4 * (1.0 - hardness)));
        double riseSeconds = Math.Clamp(0.6 * contactSeconds, 0.0003, 0.004);
        _onsetPhase = 0.0;
        _onsetStep = 1.0 / (riseSeconds * _sampleRate);

        // Gemessen an Einzeltönen: Der Ton springt in 2–4 ms auf etwa −6 dB (leise gespielt −10 dB) und wächst dann
        // über 10–30 ms auf seinen vollen Pegel (im Bass langsamer als im Diskant).
        _bloomGap = Math.Clamp(0.45 + (0.25 * (1.0 - velocity)), 0.0, 0.75);
        double bloomSeconds = Math.Clamp(0.007 * Math.Pow(2.0, -(note - 60) / 24.0), 0.003, 0.012);
        _bloomDecay = Math.Exp(-1.0 / (bloomSeconds * _sampleRate));

        int stringCount = note < 30 ? 1 : note < 46 ? 2 : 3;
        if (isHistoric && note >= 46)
        {
            stringCount = 2;
        }

        // Zweistufiges Abklingen, je Teilton an Einzeltönen eines Konzertflügels gemessen: Der Sofortklang trägt bei
        // Chorsaiten ~93 % und fällt rasch (C4 in der ersten Sekunde um gut 20 dB), danach singt der leise Nachklang
        // lange weiter. Einzelsaiten im tiefen Bass klingen gleichmäßiger ab; im Diskant tragen die Obertöne mehr
        // Nachklang.
        double promptShare = stringCount switch
        {
            3 => 0.93,
            2 => 0.88,
            _ => 0.6,
        };

        // Unisono: Chorsaiten leicht gegeneinander verstimmt (je Ton etwas anders, wie bei einem echten Instrument).
        double detune = strike.UnisonDetuneCents * (0.6 + (0.8 * Hash(note)));
        Span<double> stringCents = stackalloc double[3];
        if (stringCount == 2)
        {
            stringCents[0] = -detune * 0.5;
            stringCents[1] = detune * 0.5;
        }
        else if (stringCount == 3)
        {
            stringCents[0] = -detune * 0.5;
            stringCents[1] = detune * (0.15 * ((Hash(note + 31) * 2.0) - 1.0));
            stringCents[2] = detune * 0.5;
        }

        // Bei getretenem Leise-Pedal trifft der Hammer nur zwei der drei Saiten (die dritte klingt nur leise mit).
        Span<double> stringLevels = stackalloc double[3];
        stringLevels.Fill(1.0);
        if (stringCount == 3 && softPedal > 0.0)
        {
            stringLevels[2] = 1.0 - (0.8 * softPedal);
        }

        double decayScale = strike.DecayFactor * (isUpright ? 0.8 : 1.0) * (isHistoric ? 0.75 : 1.0);
        double fundamentalAfter = AfterSoundSeconds(note) * decayScale;

        // Sofortklang des Grundtons (T60): gemessen ~4,5 s bei C3, 2,2 s bei C4, 0,9 s bei C5, 0,6 s bei C6; ganz oben
        // (C7) klingt der kurze Ton wieder gleichmäßiger ab (~2 s).
        double promptFloor = 0.6 + (1.6 * Math.Clamp((note - 84) / 12.0, 0.0, 1.0));
        double fundamentalPrompt = Math.Min(Math.Max(promptFloor, 4.5 * Math.Pow(2.0, -(note - 48) / 11.0)) * decayScale, fundamentalAfter * 0.6);
        double trebleAfterShare = 0.45 * Math.Clamp((note - 66) / 12.0, 0.0, 1.0);
        double maximumFrequency = Math.Min(16_500.0, _sampleRate * 0.45);
        double energy = 0.0;
        for (int partial = 1; partial <= MaximumPartials; partial++)
        {
            double frequency = partial * f0 * Math.Sqrt(1.0 + (inharmonicity * partial * partial));
            if (frequency > maximumFrequency)
            {
                break;
            }

            double amplitude = Math.Pow(10.0, KeysHammerSpectra.LevelDecibels(note, partial, dynamic) / 20.0);

            // Das Klavier hat den kleineren Resonanzboden: noch weniger tiefe Grundtöne.
            if (isUpright)
            {
                double ratio = 110.0 / frequency;
                amplitude /= Math.Sqrt(1.0 + (ratio * ratio * ratio * ratio));
            }

            if (isHistoric && note < 45 && partial <= 2)
            {
                amplitude *= 0.7;
            }

            // Hohe Teiltöne verlieren je Schwingung mehr Energie (Luft, innere Reibung), singen aber noch hörbar mit.
            // Je weiter ein Teilton über dem Grundton liegt, desto kürzer klingen Sofort- und Nachklang (gemessen: C4 bei
            // 1,6 kHz ~11 s Nachklang gegen 18 s beim Grundton).
            double above = Math.Max(0.0, frequency - f0);
            double partialAfter = fundamentalAfter / (1.0 + (8e-4 * above) + (1e-8 * above * above));
            double partialPrompt = Math.Max(0.25, Math.Min(fundamentalPrompt / (1.0 + (8e-4 * above)), partialAfter * 0.6));

            // Der Grundton tiefer Zweichor-Töne klingt gleichmäßiger ab (gemessen bei C2); im Diskant und bei den
            // Obertönen trägt der Nachklang mehr (gemessen: C4-Obertöne ~85 % Sofortklang, C6-Grundton ~80 %).
            double share = partial == 1
                ? (note < 48 ? 0.5 + ((promptShare - 0.5) * Math.Clamp((note - 36) / 12.0, 0.0, 1.0)) : promptShare - (0.3 * trebleAfterShare))
                : Math.Max(0.5, promptShare - 0.08 - trebleAfterShare);
            int strings = partial <= UnisonPartials ? stringCount : 1;

            // Der Resonanzboden verschiebt die Phasen der Teiltöne gegeneinander: Die Wellenform ist dadurch nicht
            // pulsartig spitz (das klänge schnarrend wie eine gezupfte Saite). Je Ton und Teilton fest, damit jede
            // Taste immer gleich klingt; die Chorsaiten eines Teiltons starten gemeinsam.
            double startPhase = partial == 1 ? 0.0 : 2.0 * Math.PI * Hash((note * 131) + partial);
            for (int stringIndex = 0; stringIndex < strings && _oscillatorCount < OscillatorCapacity; stringIndex++)
            {
                double stringShare = strings == 1 ? 1.0 : stringLevels[stringIndex] / strings;
                double cents = strings == 1 ? 0.0 : stringCents[stringIndex];

                // Die Saiten schwingen im Gleichtakt (Sofortklang, schnell, alle gleich) und gegeneinander (Nachklang,
                // langsam). Den Nachklang trägt vor allem eine Saite: So löschen sich die leicht verstimmten Chorsaiten
                // im Nachklang nicht gegenseitig aus, er schwebt nur.
                double afterWeight = strings switch
                {
                    3 => stringIndex == 1 ? 0.7 : 0.15,
                    2 => stringIndex == 0 ? 0.65 : 0.35,
                    _ => 1.0,
                };
                double afterLevel = strings == 1 ? 1.0 : stringLevels[stringIndex] * afterWeight;
                AddPartial(frequency * Math.Pow(2.0, cents / 1_200.0), amplitude * stringShare * share, amplitude * afterLevel * (1.0 - share), partialPrompt, partialAfter, startPhase);
                energy += amplitude * amplitude * stringShare;
            }
        }

        // Gleiche Energie je Ton, darüber die gemessene Verteilung über die Tastatur (oberste zwei Oktaven leiser).
        double balance = note <= 72 ? 0.0 : note <= 84 ? -5.0 * (note - 72) / 12.0 : note <= 96 ? -5.0 - (7.0 * (note - 84) / 12.0) : -12.0 - (4.0 * (note - 96) / 12.0);
        double normalization = loudness * HammeredGain * Math.Pow(10.0, balance / 20.0) / Math.Sqrt(Math.Max(1e-12, energy));
        for (int index = 0; index < _oscillatorCount; index++)
        {
            _promptAmplitude[index] = (float)(_promptAmplitude[index] * normalization);
            _afterAmplitude[index] = (float)(_afterAmplitude[index] * normalization);
        }

        ClearUnusedOscillators();

        // Hammer trifft die Saite (Filzgeräusch) und der Resonanzboden klopft. Dieser dumpfe Anschlag ist das, was
        // man als „angeschlagen“ hört; im Diskant ist er fast so laut wie der kurze Ton selbst.
        double hammerLevel = strike.HammerNoise * loudness;
        double treble = Math.Clamp((note - 40) / 50.0, 0.0, 1.0);
        // Aus der Entfernung klingt der Filz dumpf: Das Geräusch liegt im Grundtonbereich, nicht als heller Knack darüber.
        _knockAmplitude = 0.08 * hammerLevel * (0.4 + hardness) * (0.6 + (0.4 * velocity));
        _knockDecay = Math.Exp(-1.0 / (0.006 * _sampleRate));
        _knockFilter.Configure(BiquadFilterType.BandPass, Math.Min(1_800.0, 350.0 + f0), 0.9, _sampleRate);
        _thumpPhase = 0.0;
        _thumpIncrement = (isUpright ? 150.0 : 110.0) / _sampleRate;
        _thumpAmplitude = 0.12 * hammerLevel * (0.25 + (0.75 * treble));
        _thumpDecay = Math.Exp(-1.0 / (0.025 * _sampleRate));

        // Oberhalb etwa G6 haben Flügel keine Dämpfer; Bassdämpfer brauchen länger.
        _hasDamper = note <= 90;
        double response = Math.Clamp(strike.KeyOffResponse, 0.0, 1.0);
        _damperSeconds = (note < 45 ? 0.55 : note < 70 ? 0.22 : 0.14) * (1.6 - response);
    }

    private void AddPartial(double frequencyHz, double promptAmplitude, double afterAmplitude, double promptSeconds, double afterSeconds, double startPhase = 0.0)
    {
        int index = _oscillatorCount++;
        double increment = 2.0 * Math.PI * frequencyHz / _sampleRate;
        _increments[index] = frequencyHz / _sampleRate;
        _cosine[index] = (float)Math.Cos(increment);
        _sine[index] = (float)Math.Sin(increment);
        _real[index] = (float)Math.Cos(startPhase);
        _imaginary[index] = (float)Math.Sin(startPhase);
        _promptAmplitude[index] = (float)promptAmplitude;
        _afterAmplitude[index] = (float)afterAmplitude;

        // T60 → Faktor je Sample.
        _promptDecay[index] = (float)Math.Exp(-6.9078 / (Math.Max(0.02, promptSeconds) * _sampleRate));
        _afterDecay[index] = (float)Math.Exp(-6.9078 / (Math.Max(0.05, afterSeconds) * _sampleRate));
    }

    private void ClearUnusedOscillators()
    {
        for (int index = _oscillatorCount; index < OscillatorCapacity; index++)
        {
            _cosine[index] = 1f;
            _sine[index] = 0f;
            _real[index] = 1f;
            _imaginary[index] = 0f;
            _promptAmplitude[index] = 0f;
            _afterAmplitude[index] = 0f;
            _promptDecay[index] = 0f;
            _afterDecay[index] = 0f;
        }
    }

    private void RenderHammered(Span<float> left, Span<float> right)
    {
        int lanes = Vector<float>.Count;
        int vectorEnd = (_oscillatorCount + lanes - 1) / lanes * lanes;
        int length = left.Length;

        // Dämpfung: der Filz verkürzt die Nachhallzeit aller Teiltöne.
        double damperFactor = _appliedDamping > 0.0 ? Math.Exp(-6.9078 * _appliedDamping / (_damperSeconds * _sampleRate)) : 1.0;
        Vector<float> damping = new((float)damperFactor);
        Span<Vector<float>> sums = _laneSums.AsSpan(0, length);
        sums.Clear();
        for (int index = 0; index < vectorEnd; index += lanes)
        {
            Vector<float> real = new(_real, index);
            Vector<float> imaginary = new(_imaginary, index);
            Vector<float> cosine = new(_cosine, index);
            Vector<float> sine = new(_sine, index);
            Vector<float> prompt = new(_promptAmplitude, index);
            Vector<float> after = new(_afterAmplitude, index);
            Vector<float> promptDecay = new Vector<float>(_promptDecay, index) * damping;
            Vector<float> afterDecay = new Vector<float>(_afterDecay, index) * damping;
            for (int frame = 0; frame < length; frame++)
            {
                Vector<float> rotated = (real * cosine) - (imaginary * sine);
                imaginary = (real * sine) + (imaginary * cosine);
                real = rotated;
                prompt *= promptDecay;
                after *= afterDecay;
                sums[frame] += (prompt + after) * imaginary;
            }

            // Die Drehung verliert durch Rundung langsam an Betrag: nach jedem Abschnitt auf Länge 1 bringen.
            Vector<float> magnitude = Vector.SquareRoot((real * real) + (imaginary * imaginary));
            (real / magnitude).CopyTo(_real, index);
            (imaginary / magnitude).CopyTo(_imaginary, index);
            prompt.CopyTo(_promptAmplitude, index);
            after.CopyTo(_afterAmplitude, index);
        }

        for (int frame = 0; frame < length; frame++)
        {
            double onset = 1.0;
            if (_onsetPhase < 1.0)
            {
                onset = 0.5 - (0.5 * Math.Cos(Math.PI * _onsetPhase));
                _onsetPhase += _onsetStep;
            }

            if (_bloomGap > 1e-4)
            {
                onset *= 1.0 - _bloomGap;
                _bloomGap *= _bloomDecay;
            }

            double sample = ((Vector.Sum(sums[frame]) * onset) + NextMechanicalNoise()) * NextFade();
            left[frame] += (float)(sample * _leftGain);
            right[frame] += (float)(sample * _rightGain);
        }

        double level = 0.0;
        for (int index = 0; index < _oscillatorCount; index++)
        {
            if (Math.Abs(_promptAmplitude[index]) < 1e-12f)
            {
                _promptAmplitude[index] = 0f;
            }

            level += _promptAmplitude[index] + _afterAmplitude[index];
        }

        FinishChunk(level);
    }

    // ---------------------------------------------------------------- E-Piano

    private void StartElectric(in KeysStrike strike)
    {
        int note = strike.NoteNumber;
        double f0 = strike.FrequencyHz;
        double velocity = Math.Clamp(strike.Velocity, 0.01, 1.0);
        bool isReed = strike.Model == KeysModel.Reed;
        double curve = Math.Pow(velocity, isReed ? 1.0 : 1.9);

        _phaseIncrement = f0 / _sampleRate;
        _phase = 0.0;
        _previousFlux = 0.0;

        // Zinke: Grundschwingung lang, dazu ein kurzer Einschwinganteil; Zunge klingt kürzer.
        double sustain = isReed
            ? Math.Clamp(4.2 * Math.Pow(2.0, -(note - 48) / 15.0), 0.6, 8.0)
            : Math.Clamp(7.0 * Math.Pow(2.0, -(note - 48) / 14.0), 0.9, 15.0);
        sustain *= strike.DecayFactor;
        _slowDecay = Math.Exp(-6.9078 / (sustain * _sampleRate));
        _fastDecay = Math.Exp(-6.9078 / (sustain * (isReed ? 0.06 : 0.12) * _sampleRate));

        // Hohe Töne bellen weniger (kürzere Zinken, geringere Auslenkung) – vermeidet auch Aliasing.
        double trebleLimit = note > 76 ? Math.Max(0.35, 1.0 - ((note - 76) / 40.0)) : 1.0;
        double amplitude = curve * (isReed ? 0.95 + (0.9 * strike.Bark) : 0.4 + (2.4 * strike.Bark)) * trebleLimit;
        _slowAmplitude = amplitude * 0.72;
        _fastAmplitude = amplitude * 0.28;

        // Glocke (Obermode der Zinke bzw. Zunge) und Anschlag-Transiente.
        double bellRatio = isReed ? 6.27 : 7.11;
        _bellIncrement = f0 * bellRatio / _sampleRate;
        _bellPhase = 0.0;
        _bellAmplitude = _bellIncrement < 0.42 ? strike.Bell * curve * (isReed ? 0.12 : 0.32) : 0.0;
        _bellDecay = Math.Exp(-6.9078 / (Math.Clamp(0.5 * Math.Pow(2.0, -(note - 60) / 24.0), 0.08, 0.9) * _sampleRate));
        _attackIncrement = f0 * (isReed ? 2.98 : 4.03) / _sampleRate;
        _attackPhase = 0.25;
        _attackAmplitude = _attackIncrement < 0.42 ? curve * (isReed ? 0.22 : 0.1) * (0.4 + strike.Bark) : 0.0;
        _attackDecay = Math.Exp(-6.9078 / (0.06 * _sampleRate));

        // Tonabnehmer: Voicing = wie weit die Zinke aus der Mitte des Magneten steht (mittig = viele Obertöne).
        if (isReed)
        {
            _pickupDrive = Math.Clamp(0.74 + (0.15 * strike.Voicing) + (0.1 * strike.Bark), 0.1, 0.97);
            _pickupOffset = 0.0;
            _pickupGain = 0.07;
        }
        else
        {
            _pickupOffset = 1.0 - (0.8 * strike.Voicing);
            _previousFlux = 1.0 / (1.0 + (_pickupOffset * _pickupOffset));
            double slope = 2.0 * _pickupOffset / Math.Pow(1.0 + (_pickupOffset * _pickupOffset), 2.0);
            _pickupGain = 0.16 / (Math.Max(0.05, slope) * 2.0 * Math.PI * _phaseIncrement);
        }

        // Neopren-Hammer (Tine) bzw. Filzhammer (Reed).
        double hammerLevel = strike.HammerNoise * curve;
        _knockAmplitude = (isReed ? 0.03 : 0.02) * hammerLevel;
        _knockDecay = Math.Exp(-1.0 / (0.003 * _sampleRate));
        _knockFilter.Configure(BiquadFilterType.BandPass, isReed ? 1_400.0 : 650.0, 0.7, _sampleRate);
        _thumpPhase = 0.0;
        _thumpIncrement = 120.0 / _sampleRate;
        _thumpAmplitude = 0.015 * hammerLevel;
        _thumpDecay = Math.Exp(-1.0 / (0.015 * _sampleRate));

        _hasDamper = true;
        double response = Math.Clamp(strike.KeyOffResponse, 0.0, 1.0);
        _damperSeconds = (isReed ? 0.09 : note < 45 ? 0.3 : 0.14) * (1.6 - response);
    }

    private void RenderElectric(Span<float> left, Span<float> right)
    {
        bool isReed = _model == KeysModel.Reed;
        double damping = _appliedDamping > 0.0 ? Math.Exp(-6.9078 * _appliedDamping / (_damperSeconds * _sampleRate)) : 1.0;
        for (int frame = 0; frame < left.Length; frame++)
        {
            _phase += _phaseIncrement;
            if (_phase >= 1.0)
            {
                _phase -= 1.0;
            }

            _bellPhase += _bellIncrement;
            if (_bellPhase >= 1.0)
            {
                _bellPhase -= 1.0;
            }

            _attackPhase += _attackIncrement;
            if (_attackPhase >= 1.0)
            {
                _attackPhase -= 1.0;
            }

            double displacement = ((_slowAmplitude + _fastAmplitude) * SineTable.Lookup(_phase))
                + (_bellAmplitude * SineTable.Lookup(_bellPhase))
                + (_attackAmplitude * SineTable.Lookup(_attackPhase));
            double output;
            if (isReed)
            {
                // Elektrostatischer Tonabnehmer: Kapazität ~ 1/(d − x) – unsymmetrisch, nasal, bellt bei Kraft.
                double x = Math.Clamp(displacement * _pickupDrive, -0.95, 0.95);
                output = ((1.0 / (1.0 - x)) - 1.0) * _pickupGain;
            }
            else
            {
                // Elektromagnetischer Tonabnehmer: Spannung = Änderung des Flusses φ(x) = 1/(1 + (x − x₀)²).
                double distance = displacement - _pickupOffset;
                double flux = 1.0 / (1.0 + (distance * distance));
                output = (flux - _previousFlux) * _pickupGain;
                _previousFlux = flux;
            }

            double sample = (output + NextMechanicalNoise()) * NextFade();
            left[frame] += (float)(sample * _leftGain);
            right[frame] += (float)(sample * _rightGain);

            _slowAmplitude *= _slowDecay * damping;
            _fastAmplitude *= _fastDecay * damping;
            _bellAmplitude *= _bellDecay * damping;
            _attackAmplitude *= _attackDecay;
        }

        _bellAmplitude = AudioMath.FlushTiny(_bellAmplitude);
        _attackAmplitude = AudioMath.FlushTiny(_attackAmplitude);
        FinishChunk((float)(_slowAmplitude + _fastAmplitude + _bellAmplitude) * 0.05f);
    }

    // ---------------------------------------------------------------- Clavinet und Cembalo

    private void StartClavinet(in KeysStrike strike)
    {
        int note = strike.NoteNumber;
        double velocity = Math.Clamp(strike.Velocity, 0.01, 1.0);
        double mute = Math.Clamp(strike.ClavMute, 0.0, 1.0);
        _clavSustainSeconds = Math.Clamp(5.0 * Math.Pow(2.0, -(note - 36) / 18.0), 0.6, 6.0) * strike.DecayFactor;
        _clavSustainSeconds = Math.Exp(Math.Log(_clavSustainSeconds) + ((Math.Log(0.22) - Math.Log(_clavSustainSeconds)) * mute));
        _clavLowPass = Math.Clamp(0.34 - (0.26 * strike.Brightness) + (0.18 * mute), 0.02, 0.5);
        _strings[0].Clear();
        _strings[0].Tune(strike.FrequencyHz, _clavLowPass, _clavSustainSeconds);
        _stringFrequencies[0] = strike.FrequencyHz;
        _stringLevels[0] = 1f;
        _stringIsLute[0] = false;
        _stringCount = 1;

        // Tangente: harter Schlag = kurzer Impuls = hell.
        _excitationLength = Math.Max(4, (int)((0.0006 + (0.0024 * (1.0 - velocity))) * _sampleRate));
        _excitationRemaining = _excitationLength;
        _excitationAmplitude = Math.Pow(velocity, 1.3) * 0.55;
        _stringPluckPositions[0] = 0.0;

        double period = _strings[0].PeriodSamples;
        _upperPickupSamples = Math.Max(1, (int)Math.Round(period * 0.22));
        _lowerPickupSamples = Math.Max(1, (int)Math.Round(period * 0.075));
        _clavPickup = strike.ClavPickup;
        _releasePluck = 0.0;

        double hammerLevel = strike.HammerNoise * velocity;
        _knockAmplitude = 0.02 * hammerLevel;
        _knockDecay = Math.Exp(-1.0 / (0.003 * _sampleRate));
        _knockFilter.Configure(BiquadFilterType.BandPass, 2_200.0, 0.8, _sampleRate);
        _thumpIncrement = 160.0 / _sampleRate;
        _thumpPhase = 0.0;
        _thumpAmplitude = 0.012 * hammerLevel;
        _thumpDecay = Math.Exp(-1.0 / (0.01 * _sampleRate));
        _hasDamper = true;
        _damperSeconds = 0.05 * (1.6 - Math.Clamp(strike.KeyOffResponse, 0.0, 1.0));
    }

    private void StartHarpsichord(in KeysStrike strike)
    {
        int note = strike.NoteNumber;
        double velocity = 0.85 + (0.15 * Math.Clamp(strike.Velocity, 0.0, 1.0));
        _stringDecaySeconds = Math.Clamp(9.0 * Math.Pow(2.0, -(note - 36) / 20.0), 1.2, 10.0) * strike.DecayFactor;
        _stringLowPass = Math.Clamp(0.36 - (0.32 * strike.Brightness), 0.02, 0.45);
        _stringCount = 0;
        bool secondIsLute = strike.HarpsichordLute;
        if (strike.Harpsichord8I)
        {
            AddHarpsichordString(strike.FrequencyHz, 0.13, 1.0, false);
        }

        if (strike.Harpsichord8II || secondIsLute)
        {
            AddHarpsichordString(strike.FrequencyHz * Math.Pow(2.0, 1.2 / 1_200.0), 0.075, secondIsLute ? 0.8 : 0.85, secondIsLute);
        }

        if (strike.Harpsichord4 && strike.FrequencyHz * 2.0 < _sampleRate * 0.4)
        {
            AddHarpsichordString(strike.FrequencyHz * 2.0 * Math.Pow(2.0, -0.8 / 1_200.0), 0.16, 0.55, false);
        }

        if (_stringCount == 0)
        {
            AddHarpsichordString(strike.FrequencyHz, 0.13, 1.0, false);
        }

        // Kiel zupft: Anregung über eine Periode (Dreiecksform am Zupfpunkt).
        _excitationLength = (int)Math.Round(_strings[0].PeriodSamples);
        _excitationRemaining = _excitationLength;
        _excitationAmplitude = velocity * 0.5 / Math.Sqrt(_stringCount);
        _releasePluck = 0.0;

        _knockAmplitude = 0.015 * strike.HammerNoise;
        _knockDecay = Math.Exp(-1.0 / (0.002 * _sampleRate));
        _knockFilter.Configure(BiquadFilterType.HighPass, 3_000.0, 0.7, _sampleRate);
        _thumpAmplitude = 0.008 * strike.HammerNoise;
        _thumpIncrement = 110.0 / _sampleRate;
        _thumpPhase = 0.0;
        _thumpDecay = Math.Exp(-1.0 / (0.012 * _sampleRate));
        _hasDamper = true;
        _damperSeconds = 0.18 * (1.6 - Math.Clamp(strike.KeyOffResponse, 0.0, 1.0));
    }

    private void AddHarpsichordString(double frequencyHz, double pluckPosition, double level, bool isLute)
    {
        int index = _stringCount++;
        _strings[index].Clear();
        double decay = isLute ? Math.Min(_stringDecaySeconds, 0.7) : _stringDecaySeconds;
        _stringFrequencies[index] = frequencyHz;
        _strings[index].Tune(frequencyHz, isLute ? 0.48 : _stringLowPass, decay);
        _stringLevels[index] = (float)level;
        _stringPluckPositions[index] = pluckPosition;
        _stringIsLute[index] = isLute;
    }

    // Grundpegel der Hammer-Modelle (Energie-Normierung), auf die Messphrase abgeglichen.
    private const double HammeredGain = 0.32;

    // Pegel des Cembalos, auf die Messphrase (−20 LUFS) abgeglichen.
    private const double HarpsichordGain = 2.1;

    private void RenderStrings(Span<float> left, Span<float> right)
    {
        bool isClavinet = _model == KeysModel.Clavinet;
        double level = 0.0;
        for (int frame = 0; frame < left.Length; frame++)
        {
            double output = 0.0;
            for (int index = 0; index < _stringCount; index++)
            {
                float excitation = 0f;
                if (_excitationRemaining > 0)
                {
                    double progress = 1.0 - ((double)_excitationRemaining / _excitationLength);
                    if (isClavinet)
                    {
                        // Halbe Kosinuswelle: Aufprall der Tangente.
                        excitation = (float)(_excitationAmplitude * Math.Sin(Math.PI * progress));
                    }
                    else
                    {
                        double scaled = progress * (_strings[index].PeriodSamples / _strings[0].PeriodSamples);
                        double pluck = _stringPluckPositions[index];
                        double phase = scaled - Math.Floor(scaled);
                        double shape = phase < pluck ? phase / pluck : (1.0 - phase) / (1.0 - pluck);
                        excitation = (float)(_excitationAmplitude * (shape - 0.5) * 0.25);
                    }
                }

                if (_releasePluck != 0.0)
                {
                    excitation -= (float)_releasePluck;
                }

                float value = _strings[index].Process(excitation);
                if (isClavinet)
                {
                    float upper = value - _strings[index].History(_upperPickupSamples);
                    float lower = value - _strings[index].History(_lowerPickupSamples);
                    output += _clavPickup switch
                    {
                        // Pegel je Schaltung auf die Messphrase (−20 LUFS) abgeglichen.
                        KeysClavPickup.Upper => upper * 0.64,
                        KeysClavPickup.Lower => lower * 1.1,
                        KeysClavPickup.Both => (upper * 0.17) + (lower * 0.28),
                        _ => (lower - upper) * 1.08,
                    };
                }
                else
                {
                    output += value * _stringLevels[index] * HarpsichordGain;
                }

                level = Math.Max(level, Math.Abs(value));
            }

            _releasePluck = 0.0;
            if (_excitationRemaining > 0)
            {
                _excitationRemaining--;
            }

            double sample = (output + NextMechanicalNoise()) * NextFade();
            left[frame] += (float)(sample * _leftGain);
            right[frame] += (float)(sample * _rightGain);
        }

        // Pegel über mindestens eine Saitenperiode halten: ein umlaufender Impuls ist zwischendurch kurz still.
        double hold = Math.Pow(0.5, left.Length / Math.Max(1.0, _strings[0].PeriodSamples));
        _stringEnvelope = Math.Max(level, _stringEnvelope * hold);
        FinishChunk(_stringEnvelope * 0.02);
    }
}
