using System.Numerics;
using System.Runtime.CompilerServices;

namespace AF.Mixer.Dsp.Instruments.Materia;

/// <summary>Stellung eines Körpers für den nächsten Abschnitt (Klang samt Modulation).</summary>
internal struct MateriaBodyState
{
    /// <summary>Grundfrequenz in Hz.</summary>
    public float Frequency;

    /// <summary>Ausklang des Grundtons in Sekunden.</summary>
    public float DecaySeconds;

    /// <summary>Verstimmung 0 … 1.</summary>
    public float Detune;

    /// <summary>Material 0 … 1.</summary>
    public float Material;

    /// <summary>Dämpfung 0 … 1.</summary>
    public float Damping;

    /// <summary>Anschlagpunkt.</summary>
    public float Position;

    /// <summary>Abnahme links.</summary>
    public float PickupLeft;

    /// <summary>Abnahme rechts.</summary>
    public float PickupRight;

    /// <summary>Berührungspunkt der Kopplung.</summary>
    public float Contact;
}

/// <summary>
/// Ein schwingender Körper: bis zu 96 Teiltöne, jeder ein gedämpfter Resonator als Drehung in der komplexen Ebene. Die
/// Drehung bleibt auch bei bewegter Tonhöhe stabil. Alle Teiltöne laufen gemeinsam durch Vektorbefehle; verklungene am
/// oberen Ende werden übersprungen. Echtzeit-tauglich, ohne Allokation.
/// </summary>
internal sealed class MateriaBody
{
    // Hält verklingende Werte aus dem Bereich, in dem der Prozessor sehr langsam rechnet.
    private const float Floor = 1e-20f;
    private const float SilentEnergy = 1e-12f;

    private readonly float[] _real = new float[MateriaShapeData.Capacity];
    private readonly float[] _imaginary = new float[MateriaShapeData.Capacity];
    private readonly float[] _cosines = new float[MateriaShapeData.Capacity];
    private readonly float[] _sines = new float[MateriaShapeData.Capacity];
    private readonly float[] _inputs = new float[MateriaShapeData.Capacity];
    private readonly float[] _leftWeights = new float[MateriaShapeData.Capacity];
    private readonly float[] _rightWeights = new float[MateriaShapeData.Capacity];
    private readonly float[] _contactInputs = new float[MateriaShapeData.Capacity];
    private readonly float[] _contactReads = new float[MateriaShapeData.Capacity];
    private readonly float[] _speedReads = new float[MateriaShapeData.Capacity];
    private readonly float[] _inverseRatios = new float[MateriaShapeData.Capacity];
    private MateriaShapeData _shape = MateriaShapeData.For(MateriaShape.StretchedString);
    private MateriaBodyState _state;
    private float _sampleRate = 48_000f;
    private int _partials = 1;
    private int _length;
    private int _activeLength;
    private bool _hasSoftFriction;

    /// <summary>Auslenkung am Berührungspunkt nach dem letzten Sample.</summary>
    public float ContactValue;

    /// <summary>Geschwindigkeit an der Anregungsstelle nach dem letzten Sample.</summary>
    public float SpeedValue;

    /// <summary>Schwingungsenergie nach dem letzten Abschnitt.</summary>
    public float Energy { get; private set; }

    /// <summary>Summe der Wirkung am Berührungspunkt auf sich selbst (begrenzt die Federstärke).</summary>
    public float ContactStiffness { get; private set; }

    /// <summary>Verstärkung des am leichtesten schwingenden Teiltons für die Reibung.</summary>
    public float FrictionMobility { get; private set; } = 1f;

    /// <summary>Eingang dieses Teiltons (Betrag).</summary>
    public float FrictionInput { get; private set; } = 1f;

    /// <summary>Gewicht, mit dem dieser Teilton an der Reibstelle gelesen wird.</summary>
    public float FrictionRead { get; private set; } = 1f;

    /// <summary>Verlust dieses Teiltons je Sample.</summary>
    public float FrictionLoss { get; private set; } = 1e-4f;

    /// <summary>Unmittelbare Wirkung einer Kraft auf die Geschwindigkeit an der Reibstelle.</summary>
    public float FrictionStiffness { get; private set; } = 1f;

    /// <summary>Zahl der gerechneten Teiltöne (Anzeige und Tests).</summary>
    public int ActiveLength => _activeLength;

    /// <summary>Bereitet auf eine Abtastrate vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = (float)sampleRate;
        Silence();
        _state = default;
    }

    /// <summary>Bringt den Körper sofort zur Ruhe.</summary>
    public void Silence()
    {
        Array.Clear(_real);
        Array.Clear(_imaginary);
        ContactValue = 0f;
        SpeedValue = 0f;
        Energy = 0f;
        _activeLength = 0;
    }

    /// <summary>Weckt alle Teiltöne für eine neue Anregung.</summary>
    public void Wake() => _activeLength = _length;

    /// <summary>Stellt Form und Zahl der Teiltöne ein; liefert true, wenn sich etwas geändert hat.</summary>
    public bool Configure(MateriaShape shape, int partials, bool hasSoftFriction)
    {
        MateriaShapeData data = MateriaShapeData.For(shape);
        if (ReferenceEquals(data, _shape) && partials == _partials && hasSoftFriction == _hasSoftFriction && _length > 0)
        {
            return false;
        }

        _shape = data;
        _partials = Math.Clamp(partials, 1, MateriaBodySettings.MaximumPartials);
        _hasSoftFriction = hasSoftFriction;
        _length = Math.Min(MateriaShapeData.Capacity, (_partials + Vector<float>.Count - 1) / Vector<float>.Count * Vector<float>.Count);
        Array.Clear(_real, _length, _real.Length - _length);
        Array.Clear(_imaginary, _length, _imaginary.Length - _length);
        _activeLength = Math.Min(_activeLength, _length);
        _state = default;
        return true;
    }

    /// <summary>Übernimmt die Stellung für den nächsten Abschnitt; rechnet nur, was sich geändert hat.</summary>
    public void Tune(in MateriaBodyState state)
    {
        bool changesSound = differs(state.Frequency, _state.Frequency, 1e-5f) || differs(state.DecaySeconds, _state.DecaySeconds, 1e-3f)
            || differs(state.Detune, _state.Detune, 1e-4f) || differs(state.Material, _state.Material, 1e-4f) || differs(state.Damping, _state.Damping, 1e-4f);
        bool changesPlaces = changesSound || differs(state.Position, _state.Position, 1e-4f) || differs(state.PickupLeft, _state.PickupLeft, 1e-4f)
            || differs(state.PickupRight, _state.PickupRight, 1e-4f) || differs(state.Contact, _state.Contact, 1e-4f);
        if (changesSound)
        {
            tuneSound(state);
        }

        if (changesPlaces)
        {
            tunePlaces(state);
            _state = state;
        }
    }

    /// <summary>Rechnet ein Sample: Kraft an der Anregungsstelle und am Berührungspunkt hinein, Stereosignal heraus.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Step(float force, float contactForce, ref float left, ref float right)
    {
        ref float real = ref _real[0];
        ref float imaginary = ref _imaginary[0];
        ref float cosines = ref _cosines[0];
        ref float sines = ref _sines[0];
        ref float inputs = ref _inputs[0];
        ref float contactInputs = ref _contactInputs[0];
        ref float leftWeights = ref _leftWeights[0];
        ref float rightWeights = ref _rightWeights[0];
        ref float contactReads = ref _contactReads[0];
        ref float speedReads = ref _speedReads[0];
        Vector<float> forces = new(force);
        Vector<float> contactForces = new(contactForce);
        Vector<float> floor = new(Floor);
        Vector<float> leftSum = Vector<float>.Zero;
        Vector<float> rightSum = Vector<float>.Zero;
        Vector<float> contactSum = Vector<float>.Zero;
        Vector<float> speedSum = Vector<float>.Zero;
        int length = _activeLength;
        for (int start = 0; start < length; start += Vector<float>.Count)
        {
            nuint offset = (nuint)start;
            Vector<float> speed = Vector.LoadUnsafe(ref real, offset) + (forces * Vector.LoadUnsafe(ref inputs, offset))
                + (contactForces * Vector.LoadUnsafe(ref contactInputs, offset)) + floor;
            Vector<float> place = Vector.LoadUnsafe(ref imaginary, offset);
            Vector<float> cosine = Vector.LoadUnsafe(ref cosines, offset);
            Vector<float> sine = Vector.LoadUnsafe(ref sines, offset);
            Vector<float> nextSpeed = (speed * cosine) - (place * sine);
            Vector<float> nextPlace = (speed * sine) + (place * cosine);
            nextSpeed.StoreUnsafe(ref real, offset);
            nextPlace.StoreUnsafe(ref imaginary, offset);
            leftSum += nextPlace * Vector.LoadUnsafe(ref leftWeights, offset);
            rightSum += nextPlace * Vector.LoadUnsafe(ref rightWeights, offset);
            contactSum += nextPlace * Vector.LoadUnsafe(ref contactReads, offset);
            speedSum += nextSpeed * Vector.LoadUnsafe(ref speedReads, offset);
        }

        left = Vector.Sum(leftSum);
        right = Vector.Sum(rightSum);
        ContactValue = Vector.Sum(contactSum);
        SpeedValue = Vector.Sum(speedSum);
    }

    /// <summary>
    /// Misst die Energie nach einem Abschnitt und lässt verklungene Teiltöne am oberen Ende ruhen, solange nichts mehr
    /// anregt.
    /// </summary>
    public void Measure(bool isExcited)
    {
        Vector<float> total = Vector<float>.Zero;
        int lastSounding = 0;
        for (int start = 0; start < _activeLength; start += Vector<float>.Count)
        {
            Vector<float> real = new(_real, start);
            Vector<float> imaginary = new(_imaginary, start);
            Vector<float> energy = (real * real) + (imaginary * imaginary);
            total += energy;
            if (Vector.GreaterThanAny(energy, new Vector<float>(SilentEnergy)))
            {
                lastSounding = start + Vector<float>.Count;
            }
        }

        Energy = Vector.Sum(total);
        if (!isExcited)
        {
            _activeLength = lastSounding;
        }
    }

    /// <summary>Kopiert die Stärke der ersten Teiltöne (für die Bühne).</summary>
    public void CopyAmplitudes(Span<float> target)
    {
        for (int partial = 0; partial < target.Length; partial++)
        {
            target[partial] = partial < _activeLength
                ? MathF.Sqrt((_real[partial] * _real[partial]) + (_imaginary[partial] * _imaginary[partial]))
                : 0f;
        }
    }

    private static bool differs(float value, float previous, float tolerance) => MathF.Abs(value - previous) > tolerance * MathF.Max(1e-3f, MathF.Abs(previous));

    // Drehwinkel und Dämpfung je Teilton: T60 fällt mit der Frequenz so, wie es das Material vorgibt.
    private void tuneSound(in MateriaBodyState state)
    {
        (double loss, double slope) = MateriaMaterials.LossOf(state.Material, state.Damping);
        float logFundamental = MathF.Log(MathF.Max(1f, state.Frequency) / 1_000f);
        float fundamentalLoss = (float)(loss * Math.Exp(slope * logFundamental));
        float baseDecay = -6.9078f / (MathF.Max(0.005f, state.DecaySeconds) * _sampleRate * (1f + fundamentalLoss));
        Vector<float> highest = new(_sampleRate * 0.43f);
        Vector<float> angleScale = new(MathF.Tau / _sampleRate);
        Vector<float> frequency = new(state.Frequency);
        Vector<float> detune = new(state.Detune);
        Vector<float> losses = new(fundamentalLoss);
        Vector<float> slopes = new((float)slope);
        Vector<float> decays = new(baseDecay);
        for (int start = 0; start < _length; start += Vector<float>.Count)
        {
            Vector<float> logRatio = new Vector<float>(_shape.LogRatios, start) + (detune * new Vector<float>(_shape.LogDetunes, start));
            Vector<float> hertz = frequency * Vector.Exp(logRatio);
            Vector<float> radius = Vector.Exp(decays * (Vector<float>.One + (losses * Vector.Exp(slopes * logRatio))));
            radius = Vector.ConditionalSelect(Vector.LessThan(hertz, highest), radius, Vector<float>.Zero);
            (Vector<float> sine, Vector<float> cosine) = Vector.SinCos(hertz * angleScale);
            (radius * cosine).CopyTo(_cosines, start);
            (radius * sine).CopyTo(_sines, start);
            Vector.Exp(-logRatio).CopyTo(_inverseRatios, start);
        }

        // Aufgefüllte Teiltöne hinter der eingestellten Zahl bleiben still.
        for (int partial = _partials; partial < _length; partial++)
        {
            _cosines[partial] = 0f;
            _sines[partial] = 0f;
        }
    }

    // Schwingungsformen an Anregung, Abnahme und Berührungspunkt.
    private void tunePlaces(in MateriaBodyState state)
    {
        Vector<float> position = new(MateriaShapeData.InsetPosition(state.Position));
        Vector<float> leftPlace = new(MateriaShapeData.InsetPosition(state.PickupLeft));
        Vector<float> rightPlace = new(MateriaShapeData.InsetPosition(state.PickupRight));
        Vector<float> contactPlace = new(MateriaShapeData.InsetPosition(state.Contact));
        for (int start = 0; start < _length; start += Vector<float>.Count)
        {
            Vector<float> order = new(_shape.Orders, start);
            Vector<float> phase = new(_shape.Phases, start);
            Vector<float> weight = new(_shape.Weights, start);
            Vector<float> inverse = new(_inverseRatios, start);

            // Teiltöne oberhalb des Hörbereichs haben Radius null: auch aus den Summen nehmen.
            Vector<float> isAudible = Vector.ConditionalSelect(
                Vector.GreaterThan(Vector.Abs(new Vector<float>(_cosines, start)) + Vector.Abs(new Vector<float>(_sines, start)), Vector<float>.Zero),
                Vector<float>.One, Vector<float>.Zero);
            weight *= isAudible;
            Vector<float> input = weight * Vector.Sin((order * position) + phase);
            Vector<float> contact = weight * Vector.Sin((order * contactPlace) + phase);
            Vector<float> roll = weight * Vector.SquareRoot(Vector.SquareRoot(inverse));
            input.CopyTo(_inputs, start);
            contact.CopyTo(_contactInputs, start);
            (contact * inverse).CopyTo(_contactReads, start);
            (roll * Vector.Sin((order * leftPlace) + phase)).CopyTo(_leftWeights, start);
            (roll * Vector.Sin((order * rightPlace) + phase)).CopyTo(_rightWeights, start);
            (input * (_hasSoftFriction ? inverse * inverse : inverse)).CopyTo(_speedReads, start);
        }

        // Der Bogen springt sonst leicht auf einen Nebenton (Oktave, Duodezime): Der Hauptton hat Vorrang.
        float sideRead = _shape.SidePartialRead;
        for (int partial = 0; partial < _partials; partial++)
        {
            _speedReads[partial] *= partial == _shape.LeadPartial ? 1f : sideRead;
        }

        float contactStiffness = 0f;
        float frictionStiffness = 0f;
        float bestMobility = 1e-6f;
        for (int partial = 0; partial < _partials; partial++)
        {
            // Hohe Teiltöne drehen je Sample weit: dort wirkt dieselbe Feder stärker (Grenze der Stabilität: Tangens).
            float turn = 1f + (2f * MathF.Tan(0.5f * MathF.Atan2(_sines[partial], _cosines[partial])));
            contactStiffness += _contactInputs[partial] * _contactReads[partial] * turn;
            float own = _inputs[partial] * _speedReads[partial];
            frictionStiffness += own;
            if (partial < 8 && own > 0f)
            {
                float radius = MathF.Sqrt((_cosines[partial] * _cosines[partial]) + (_sines[partial] * _sines[partial]));
                float lossPerSample = MathF.Max(1e-6f, 1f - radius);
                float mobility = own / (2f * lossPerSample);
                if (mobility > bestMobility)
                {
                    bestMobility = mobility;
                    FrictionInput = MathF.Abs(_inputs[partial]);
                    FrictionRead = MathF.Abs(_speedReads[partial]);
                    FrictionLoss = lossPerSample;
                }
            }
        }

        ContactStiffness = contactStiffness;
        FrictionStiffness = frictionStiffness;
        FrictionMobility = bestMobility;
    }
}
