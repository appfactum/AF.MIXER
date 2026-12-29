namespace AF.Mixer.Dsp.Instruments.Materia;

/// <summary>
/// Reibung an einem Körper. Bogen und Atem sind eine Kennlinie „Kraft über Geschwindigkeitsunterschied“: Schwingt der
/// Körper mit, haftet der Bogen, sonst rutscht er – daraus entsteht der Dauerton von selbst. Die Kraft wird aus dem
/// Verlust des am leichtesten schwingenden Teiltons berechnet, darum spricht jede Form in jeder Tonlage an.
/// </summary>
internal sealed class MateriaFriction
{
    // Kennlinie dv · e^(0,5 − a · dv²) · √(2a) mit a = 1,5: größte Kraft 1; Steigung am Arbeitspunkt und im Haften.
    private const float CurveWidth = 1.5f;
    private const float CurveScale = 1.7320508f;
    private const float SlidingSlope = 1.27f;
    private const float StickingSlope = 2.86f;
    private const float StableGain = 0.45f;

    private MateriaFrictionKind _kind;
    private float _scale;
    private float _gain;
    private float _speed;
    private float _grain;
    private float _noiseLevel;
    private float _noiseSmoothing = 1f;
    private float _noise;
    private float _roughness;
    private float _sparkChance;
    private float _sparkLevel;
    private float _sparkDecay;
    private float _spark;
    private uint _random = 1u;

    /// <summary>Beginnt einen Anschlag mit festem Zufall.</summary>
    public void Restart(uint seed)
    {
        _random = seed | 1u;
        _noise = 0f;
        _roughness = 0f;
        _spark = 0f;
    }

    /// <summary>Stellt die Reibung für einen Abschnitt ein.</summary>
    /// <param name="body">Der geriebene Körper (fertig gestimmt).</param>
    /// <param name="kind">Art.</param>
    /// <param name="level">Pegel mal Hüllkurve.</param>
    /// <param name="pressure">Druck 0 … 1.</param>
    /// <param name="speed">Tempo 0 … 1.</param>
    /// <param name="grain">Körnung 0 … 1.</param>
    /// <param name="onset">1 beim Ansetzen, fällt danach auf 0 (hilft beim Anspringen).</param>
    /// <param name="frequency">Grundfrequenz des Körpers in Hz.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    public void Configure(MateriaBody body, MateriaFrictionKind kind, float level, float pressure, float speed, float grain, float onset, float frequency, float sampleRate)
    {
        _kind = kind;
        _grain = grain;
        float noiseForce = 0.55f * level * MathF.Sqrt(2f * body.FrictionLoss) / body.FrictionInput;
        switch (kind)
        {
            case MateriaFrictionKind.Bow:
            case MateriaFrictionKind.Breath:
            {
                bool isBow = kind == MateriaFrictionKind.Bow;
                float drive = isBow ? 5f * MathF.Pow(28f, pressure) : 2f + (8f * pressure);
                drive *= 1f + (4f * onset);
                _scale = MathF.Max(1e-5f, 0.36f * level * body.FrictionRead);
                _speed = 0.8f + (0.45f * speed);
                _gain = MathF.Min(drive / (SlidingSlope * body.FrictionMobility), StableGain / (StickingSlope * MathF.Max(1e-4f, body.FrictionStiffness)));
                _noiseLevel = noiseForce * (isBow ? 0.05f + (0.5f * grain) : 0.25f + (0.9f * grain));
                _noiseSmoothing = isBow ? 0.6f : smoothing(frequency * 6f, sampleRate);
                break;
            }

            case MateriaFrictionKind.Noise:
                _noiseLevel = noiseForce;
                _noiseSmoothing = smoothing(frequency * (1f + (40f * pressure * pressure)), sampleRate);
                break;
            default:
            {
                float rate = 3f * MathF.Pow(130f, speed);
                float ringSeconds = 1f / (body.FrictionLoss * sampleRate);
                _sparkChance = rate / sampleRate;
                _sparkLevel = 0.36f * level / MathF.Sqrt(1f + (0.5f * rate * ringSeconds));
                _sparkDecay = 0.93f - (0.75f * pressure);
                break;
            }
        }
    }

    /// <summary>Kraft für das nächste Sample.</summary>
    public float Next(float bodySpeed)
    {
        switch (_kind)
        {
            case MateriaFrictionKind.Bow:
            case MateriaFrictionKind.Breath:
            {
                // Raue Stellen auf dem Haar: langsames, begrenztes Rauschen auf Kraft und Tempo.
                float random = nextRandom();
                _roughness += (random - _roughness) * 0.02f;
                _noise += (random - _noise) * _noiseSmoothing;
                float difference = (_speed * (1f + (_grain * 2f * _roughness))) - (bodySpeed / _scale);
                float force = difference * CurveScale * MathF.Exp(0.5f - (CurveWidth * MathF.Min(40f, difference * difference)));
                return (_scale * _gain * force) + (_noise * _noiseLevel);
            }

            case MateriaFrictionKind.Noise:
                _noise += (nextRandom() - _noise) * _noiseSmoothing;
                _roughness += ((nextRandom() * 2f) - _roughness) * 0.004f;
                return _noise * _noiseLevel * (1f + (_grain * 6f * _roughness));
            default:
            {
                float chance = (nextRandom() + 1f) * 0.5f;
                if (chance < _sparkChance)
                {
                    // Der Rest derselben Zufallszahl bestimmt die Stärke.
                    float strength = chance / _sparkChance;
                    _spark += _sparkLevel * (1f - (_grain * strength)) * (nextRandom() > 0f ? 1f : -1f) * (1f - _sparkDecay);
                }

                float current = _spark;
                _spark = (_spark * _sparkDecay) + 1e-20f;
                return current;
            }
        }
    }

    private static float smoothing(float hertz, float sampleRate) => 1f - MathF.Exp(-MathF.Tau * MathF.Min(hertz, sampleRate * 0.45f) / sampleRate);

    private float nextRandom()
    {
        uint state = _random;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _random = state;
        return (state * (2f / uint.MaxValue)) - 1f;
    }
}

/// <summary>Der Schlag samt Abprall: erzeugt die kurzen Stöße in der Form des gewählten Schlägels.</summary>
internal sealed class MateriaStrike
{
    private const float StrikeArea = 0.5f;
    private const float WeakestBounce = 0.04f;

    // Dauer des Stoßes in Millisekunden bei Härte 0 und 1 je Schlägel.
    private static readonly (double Soft, double Hard)[] s_durations = [(6.0, 1.2), (3.0, 0.35), (9.0, 2.2), (2.5, 0.28), (0.9, 0.06)];

    private MateriaStrikeKind _kind;
    private float _position;
    private float _duration;
    private float _peak;
    private float _noiseDecay;
    private float _noise;
    private int _samplesToBounce = -1;
    private float _bounceStrength;
    private float _bounceSpacing;
    private float _bounceInterval;
    private float _bounceDecay;
    private MateriaStrikeKind _bounceKind;
    private float _bounceHardness;
    private float _bounceNoise;
    private float _bounceFrequency;
    private float _bounceRate;
    private uint _random = 1u;

    /// <summary>Es kommt noch Kraft: ein Stoß läuft oder der Schlägel ist in der Luft.</summary>
    public bool IsActive => _position < _duration || _samplesToBounce >= 0 || _noise > 1e-5f;

    /// <summary>Zählt jeden Aufschlag (für die Bühne).</summary>
    public int HitCount { get; private set; }

    /// <summary>Beginnt einen Anschlag mit festem Zufall.</summary>
    public void Restart(uint seed)
    {
        _random = seed | 1u;
        Stop();
    }

    /// <summary>Bricht Stoß und Abprall ab.</summary>
    public void Stop()
    {
        _position = 0f;
        _duration = 0f;
        _noise = 0f;
        _samplesToBounce = -1;
    }

    /// <summary>Schlägt an.</summary>
    /// <param name="settings">Schlag.</param>
    /// <param name="strength">Stärke (Pegel und Anschlag).</param>
    /// <param name="hardness">Härte 0 … 1.</param>
    /// <param name="noise">Geräusch 0 … 1.</param>
    /// <param name="frequency">Grundfrequenz in Hz.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="bounceSeconds">Abstand beim Abprall im Takt; 0 = frei fallend.</param>
    public void Hit(MateriaStrikeSettings settings, float strength, float hardness, float noise, float frequency, float sampleRate, double bounceSeconds)
    {
        start(settings.Kind, strength, hardness, noise, frequency, sampleRate);
        if (settings.Bounce > 0.0 && strength > 0f)
        {
            _bounceStrength = strength * (float)(0.35 + (0.55 * settings.Bounce));
            bool isFree = bounceSeconds <= 0.0;
            _bounceSpacing = isFree ? (float)(0.55 + (0.33 * settings.Bounce)) : 1f;
            double firstSeconds = isFree ? 0.07 + (0.16 * settings.Bounce) : bounceSeconds;
            _samplesToBounce = Math.Max(1, (int)(firstSeconds * sampleRate));
            _bounceInterval = _samplesToBounce;
            _bounceDecay = (float)(0.45 + (0.45 * settings.Bounce));
            _bounceKind = settings.Kind;
            (_bounceHardness, _bounceNoise, _bounceFrequency, _bounceRate) = (hardness, noise, frequency, sampleRate);
        }
        else
        {
            _samplesToBounce = -1;
        }
    }

    /// <summary>Kraft für das nächste Sample.</summary>
    public float Next()
    {
        if (_samplesToBounce >= 0 && _samplesToBounce-- == 0)
        {
            start(_bounceKind, _bounceStrength, _bounceHardness, _bounceNoise, _bounceFrequency, _bounceRate);
            _bounceStrength *= _bounceDecay;
            _bounceInterval *= _bounceSpacing;
            _samplesToBounce = _bounceStrength < WeakestBounce || _bounceInterval < _bounceRate * 0.008f ? -1 : (int)_bounceInterval;
        }

        float force = 0f;
        if (_position < _duration)
        {
            float share = _position / _duration;

            // Plektrum: Spannung wächst und reißt ab; sonst ein weicher Buckel.
            force = _kind == MateriaStrikeKind.Pick ? _peak * share : _peak * (0.5f - (0.5f * MathF.Cos(MathF.Tau * share)));
            _position += 1f;
        }

        if (_noise > 1e-5f)
        {
            force += _noise * nextRandom();
            _noise *= _noiseDecay;
        }

        return force;
    }

    /// <summary>Dauer des Stoßes in Samples.</summary>
    internal static float DurationOf(MateriaStrikeKind kind, float hardness, float frequency, float sampleRate)
    {
        (double soft, double hard) = s_durations[(int)kind];
        double milliseconds = soft * Math.Pow(hard / soft, Math.Clamp(hardness, 0f, 1f)) * Math.Sqrt(261.6 / Math.Max(20.0, frequency));

        // Länger als eine Schwingung würde der Stoß den Grundton wieder abbremsen.
        return (float)Math.Max(1.5, Math.Min(milliseconds * 0.001, 0.75 / Math.Max(20.0, frequency)) * sampleRate);
    }

    private void start(MateriaStrikeKind kind, float strength, float hardness, float noise, float frequency, float sampleRate)
    {
        _kind = kind;
        _position = 0f;
        _duration = DurationOf(kind, hardness, frequency, sampleRate);
        _peak = 2f * StrikeArea * strength / _duration;
        float noiseSamples = (_duration * 1.5f) + (0.0015f * sampleRate);
        float noisePeak = 0.9f * StrikeArea * strength * noise * noise / MathF.Sqrt(noiseSamples);
        _noiseDecay = MathF.Exp(-1f / noiseSamples);
        _noise = MathF.Max(_noise, noisePeak);
        HitCount++;
    }

    private float nextRandom()
    {
        uint state = _random;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _random = state;
        return (state * (2f / uint.MaxValue)) - 1f;
    }
}
