using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Materia;

/// <summary>Womit ein Körper von AF Materia angeschlagen wird.</summary>
public enum MateriaStrikeKind
{
    /// <summary>Finger: weich und rund.</summary>
    Finger,

    /// <summary>Plektrum: spannt den Körper und lässt ihn schlagartig los.</summary>
    Pick,

    /// <summary>Filz: langer, dunkler Stoß.</summary>
    Felt,

    /// <summary>Holz: kurzer, klarer Stoß.</summary>
    Wood,

    /// <summary>Metall: sehr kurzer, heller Stoß.</summary>
    Metal,
}

/// <summary>Anhaltende Anregung eines Körpers.</summary>
public enum MateriaFrictionKind
{
    /// <summary>Bogen: haftet und rutscht abwechselnd, der Körper bestimmt den Takt.</summary>
    Bow,

    /// <summary>Atem: weiche Selbstschwingung mit Luftgeräusch.</summary>
    Breath,

    /// <summary>Rauschen: bringt alle Teiltöne gleichmäßig zum Klingen.</summary>
    Noise,

    /// <summary>Funken: viele kleine Stöße in unregelmäßiger Folge.</summary>
    Sparks,
}

/// <summary>Form eines Körpers: bestimmt die Lage seiner Teiltöne.</summary>
public enum MateriaShape
{
    /// <summary>Saite: harmonische Teiltöne.</summary>
    StretchedString,

    /// <summary>Stab: gestimmte Klangstäbe (Marimba, Vibrafon, Kalimba).</summary>
    Bar,

    /// <summary>Fell: Trommel mit Tonhöhe.</summary>
    Skin,

    /// <summary>Platte: dichtes Metall, Blech, Gong.</summary>
    Plate,

    /// <summary>Röhre: ungerade Teiltöne, hohl.</summary>
    Tube,

    /// <summary>Glas: wenige, weit auseinanderliegende Teiltöne.</summary>
    Glass,

    /// <summary>Glocke: mehrere Schlagtöne zugleich.</summary>
    Bell,

    /// <summary>Fremdkörper: erfundene Teiltonfolgen, die es in der Wirklichkeit nicht gibt.</summary>
    Alien,
}

/// <summary>Wie die beiden Körper zusammenhängen.</summary>
public enum MateriaCoupling
{
    /// <summary>Nebeneinander: beide werden angeregt und gemischt.</summary>
    Parallel,

    /// <summary>Reihe: A wird angeregt und treibt B.</summary>
    Series,

    /// <summary>Wechselwirkung: eine Feder verbindet beide, die Energie wandert hin und her.</summary>
    Interaction,
}

/// <summary>Der Schlag: ein kurzer Stoß beim Anschlagen der Taste.</summary>
public sealed class MateriaStrikeSettings
{
    /// <summary>Art des Schlägels.</summary>
    public MateriaStrikeKind Kind { get; set; } = MateriaStrikeKind.Wood;

    /// <summary>Pegel 0 … 1.</summary>
    public double Level { get; set; } = 0.8;

    /// <summary>Härte 0 … 1: kürzerer und hellerer Stoß.</summary>
    public double Hardness { get; set; } = 0.5;

    /// <summary>Geräuschanteil des Aufschlags 0 … 1.</summary>
    public double Noise { get; set; } = 0.2;

    /// <summary>Abprall 0 … 1: der Schlägel springt nach (0 = aus).</summary>
    public double Bounce { get; set; }

    /// <summary>Abprall im Takt des Songs statt immer schneller werdend.</summary>
    public bool IsBounceSynced { get; set; }

    /// <summary>Abstand der Schläge beim Abprall im Takt.</summary>
    public WaveSyncDivision BounceDivision { get; set; } = WaveSyncDivision.Sixteenth;

    /// <summary>Wie stark der Anschlag die Härte steuert 0 … 1.</summary>
    public double VelocityToHardness { get; set; } = 0.5;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public MateriaStrikeSettings Clone() => (MateriaStrikeSettings)MemberwiseClone();

    internal void Normalize()
    {
        Kind = Enum.IsDefined(Kind) ? Kind : MateriaStrikeKind.Wood;
        Level = MateriaParameters.Clamp(Level, 0.0, 1.0, 0.8);
        Hardness = MateriaParameters.Clamp(Hardness, 0.0, 1.0, 0.5);
        Noise = MateriaParameters.Clamp(Noise, 0.0, 1.0, 0.2);
        Bounce = MateriaParameters.Clamp(Bounce, 0.0, 1.0, 0.0);
        BounceDivision = Enum.IsDefined(BounceDivision) ? BounceDivision : WaveSyncDivision.Sixteenth;
        VelocityToHardness = MateriaParameters.Clamp(VelocityToHardness, 0.0, 1.0, 0.5);
    }
}

/// <summary>Die Reibung: hält den Körper in Schwingung, solange die Taste gedrückt ist.</summary>
public sealed class MateriaFrictionSettings
{
    /// <summary>Art.</summary>
    public MateriaFrictionKind Kind { get; set; } = MateriaFrictionKind.Bow;

    /// <summary>Pegel 0 … 1 (0 = aus).</summary>
    public double Level { get; set; }

    /// <summary>Druck 0 … 1: von pfeifend zu kratzend.</summary>
    public double Pressure { get; set; } = 0.45;

    /// <summary>Tempo 0 … 1: Geschwindigkeit des Bogens, Dichte der Funken.</summary>
    public double Speed { get; set; } = 0.5;

    /// <summary>Körnung 0 … 1: Unregelmäßigkeit der Oberfläche.</summary>
    public double Grain { get; set; } = 0.15;

    /// <summary>Hüllkurve der Reibung.</summary>
    public EnvelopeSettings Envelope { get; set; } = new() { AttackMilliseconds = 180.0, DecayMilliseconds = 400.0, SustainLevel = 1.0, ReleaseMilliseconds = 250.0 };

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public MateriaFrictionSettings Clone()
    {
        MateriaFrictionSettings copy = (MateriaFrictionSettings)MemberwiseClone();
        copy.Envelope = Envelope.Clone();
        return copy;
    }

    internal void Normalize()
    {
        Kind = Enum.IsDefined(Kind) ? Kind : MateriaFrictionKind.Bow;
        Level = MateriaParameters.Clamp(Level, 0.0, 1.0, 0.0);
        Pressure = MateriaParameters.Clamp(Pressure, 0.0, 1.0, 0.45);
        Speed = MateriaParameters.Clamp(Speed, 0.0, 1.0, 0.5);
        Grain = MateriaParameters.Clamp(Grain, 0.0, 1.0, 0.15);
        Envelope = MateriaParameters.NormalizeEnvelope(Envelope);
    }
}

/// <summary>Ein klingender Körper: Form, Material und wie er abgenommen wird.</summary>
public sealed class MateriaBodySettings
{
    /// <summary>Höchste Zahl der Teiltöne je Körper.</summary>
    public const int MaximumPartials = 96;

    /// <summary>Körper klingt mit (Körper A ist immer an).</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Form.</summary>
    public MateriaShape Shape { get; set; } = MateriaShape.StretchedString;

    /// <summary>Material 0 … 1: Gummi, Holz, Stein, Glas, Stahl (stufenlos).</summary>
    public double Material { get; set; } = 0.75;

    /// <summary>Ausklang des Grundtons in Sekunden (bis −60 dB).</summary>
    public double DecaySeconds { get; set; } = 3.0;

    /// <summary>Tonhöhe gegenüber der Taste in Halbtönen −36 … +36.</summary>
    public double PitchSemitones { get; set; }

    /// <summary>Zahl der Teiltöne 1 … 96.</summary>
    public int Partials { get; set; } = 48;

    /// <summary>Verstimmung der Teiltöne 0 … 1; beim Fremdkörper der Weg durch die Teiltonfolgen.</summary>
    public double Detune { get; set; }

    /// <summary>Anschlagpunkt 0 (Rand) … 1 (gegenüberliegender Rand).</summary>
    public double Position { get; set; } = 0.22;

    /// <summary>Dämpfung hoher Teiltöne 0 … 1 (0,5 = wie das Material).</summary>
    public double Damping { get; set; } = 0.5;

    /// <summary>Abnahme links 0 … 1.</summary>
    public double PickupLeft { get; set; } = 0.36;

    /// <summary>Abnahme rechts 0 … 1.</summary>
    public double PickupRight { get; set; } = 0.62;

    /// <summary>Spannung 0 … 1: harte Schläge ziehen die Tonhöhe kurz nach oben.</summary>
    public double Tension { get; set; }

    /// <summary>Rasseln 0 … 1: der Körper schlägt gegen einen Steg.</summary>
    public double Rattle { get; set; }

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public MateriaBodySettings Clone() => (MateriaBodySettings)MemberwiseClone();

    internal void Normalize()
    {
        Shape = Enum.IsDefined(Shape) ? Shape : MateriaShape.StretchedString;
        Material = MateriaParameters.Clamp(Material, 0.0, 1.0, 0.75);
        DecaySeconds = MateriaParameters.Clamp(DecaySeconds, 0.03, 30.0, 3.0);
        PitchSemitones = MateriaParameters.Clamp(PitchSemitones, -36.0, 36.0, 0.0);
        Partials = Math.Clamp(Partials, 1, MaximumPartials);
        Detune = MateriaParameters.Clamp(Detune, 0.0, 1.0, 0.0);
        Position = MateriaParameters.Clamp(Position, 0.0, 1.0, 0.22);
        Damping = MateriaParameters.Clamp(Damping, 0.0, 1.0, 0.5);
        PickupLeft = MateriaParameters.Clamp(PickupLeft, 0.0, 1.0, 0.36);
        PickupRight = MateriaParameters.Clamp(PickupRight, 0.0, 1.0, 0.62);
        Tension = MateriaParameters.Clamp(Tension, 0.0, 1.0, 0.0);
        Rattle = MateriaParameters.Clamp(Rattle, 0.0, 1.0, 0.0);
    }
}

/// <summary>
/// Alle Klangparameter von AF Materia, dem Synthesizer mit berechneten Körpern: Schlag und Reibung regen zwei gekoppelte
/// Körper an, dahinter Filter, Verstärker und Effekte.
/// </summary>
public sealed partial class MateriaParameters
{
    /// <summary>Anzahl der Körper.</summary>
    public const int BodyCount = 2;

    /// <summary>Höchste Unisono-Zahl.</summary>
    public const int MaximumUnison = 4;

    /// <summary>Wählbare Stimmenzahlen.</summary>
    public static IReadOnlyList<int> VoiceCounts { get; } = [8, 16, 32];

    /// <summary>Name eines eigenen Klangs (leer bei Werksklängen).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Klangs.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Schlag.</summary>
    public MateriaStrikeSettings Strike { get; set; } = new();

    /// <summary>Reibung.</summary>
    public MateriaFrictionSettings Friction { get; set; } = new();

    /// <summary>Körper A und B. Ein neuer Klang beginnt mit Körper A allein.</summary>
    public MateriaBodySettings[] Bodies { get; set; } = [new MateriaBodySettings(), CreateSecondBody()];

    /// <summary>Art der Kopplung.</summary>
    public MateriaCoupling Coupling { get; set; } = MateriaCoupling.Series;

    /// <summary>Stärke der Kopplung 0 … 1.</summary>
    public double CouplingAmount { get; set; } = 0.4;

    /// <summary>Mischung der Körper −1 (nur A) … +1 (nur B).</summary>
    public double Balance { get; set; }

    /// <summary>Berührungspunkt auf Körper A 0 … 1.</summary>
    public double ContactA { get; set; } = 0.29;

    /// <summary>Berührungspunkt auf Körper B 0 … 1.</summary>
    public double ContactB { get; set; } = 0.29;

    /// <summary>Mitschwingende Saiten 0 … 1: 24 leise Saiten, von denen nur die zum Gespielten passenden klingen.</summary>
    public double Sympathetic { get; set; }

    /// <summary>Stereobreite 0 … 1: von einer gemeinsamen Abnahme bis zu den eingestellten Punkten.</summary>
    public double Width { get; set; } = 0.8;

    /// <summary>Filter hinter den Körpern.</summary>
    public WaveFilterSettings Filter { get; set; } = new() { IsEnabled = false, CutoffHz = 12_000.0, Type = WaveFilterType.Ladder12 };

    /// <summary>Lautstärkehüllkurve.</summary>
    public EnvelopeSettings AmplitudeEnvelope { get; set; } = new() { AttackMilliseconds = 0.5, DecayMilliseconds = 1_000.0, SustainLevel = 1.0, ReleaseMilliseconds = 500.0 };

    /// <summary>Freie Hüllkurven 1 und 2 (Quellen der Matrix).</summary>
    public EnvelopeSettings[] ModulationEnvelopes { get; set; } = CreateModulationEnvelopes();

    /// <summary>Anschlag auf die Lautstärke 0 … 1.</summary>
    public double VelocityToAmplitude { get; set; } = 0.7;

    /// <summary>Stimmenzahl (8, 16 oder 32).</summary>
    public int VoiceCount { get; set; } = 16;

    /// <summary>Unisono 1 … 4: Stimmen je Taste.</summary>
    public int Unison { get; set; } = 1;

    /// <summary>Verstimmung der Unisono-Stimmen in Cent 0 … 50.</summary>
    public double UnisonCents { get; set; } = 9.0;

    /// <summary>Spielweise: polyfon, mono oder legato.</summary>
    public PolyphonicPlayMode PlayMode { get; set; } = PolyphonicPlayMode.Poly;

    /// <summary>Glide-Zeit in ms (0 = aus).</summary>
    public double GlideMilliseconds { get; set; }

    /// <summary>Nur gebunden gespielte Noten gleiten.</summary>
    public bool IsGlideLegatoOnly { get; set; }

    /// <summary>Streuung 0 … 1: jeder Anschlag trifft etwas anders.</summary>
    public double Humanize { get; set; } = 0.2;

    /// <summary>Tonhöhenrad in Halbtönen 0 … 24.</summary>
    public double PitchBendRange { get; set; } = 2.0;

    /// <summary>Lautstärke 0 … 1.</summary>
    public double Volume { get; set; } = 0.7;

    /// <summary>Pegelabgleich in dB −36 … +24: gleicht Werksklänge untereinander an.</summary>
    public double OutputTrimDecibels { get; set; }

    // ---- Schnellregler (Instrument-Karte, Automation) ----

    /// <summary>Länge −1 … +1: Faktor ¼ … 4 für den Ausklang beider Körper.</summary>
    public double LengthOffset { get; set; }

    /// <summary>Helligkeit −1 … +1: verschiebt Dämpfung und Grenzfrequenz.</summary>
    public double BrightnessOffset { get; set; }

    /// <summary>Raum −1 … +1: mehr oder weniger Hall und Delay.</summary>
    public double SpaceOffset { get; set; }

    /// <summary>Aktive Plätze der Matrix, von <see cref="MateriaSynthesizer.PrepareForPlaying"/> eingetragen (nicht gespeichert).</summary>
    [JsonIgnore]
    internal int[]? ActiveSlots { get; set; }

    /// <summary>Gehaltene Tasten warten auf Reibung, auch wenn der Körper schon verklungen ist.</summary>
    [JsonIgnore]
    internal bool HoldsForFriction { get; set; }

    /// <summary>Körper B, wie ihn ein neuer Klang mitbringt: eine ausgeschaltete Holzplatte.</summary>
    public static MateriaBodySettings CreateSecondBody()
        => new() { IsEnabled = false, Shape = MateriaShape.Plate, Material = 0.3, DecaySeconds = 1.0, Position = 0.3, PickupLeft = 0.3, PickupRight = 0.7 };

    /// <summary>Freie Hüllkurven mit Grundwerten.</summary>
    public static EnvelopeSettings[] CreateModulationEnvelopes() =>
    [
        new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 400.0, SustainLevel = 0.0, ReleaseMilliseconds = 300.0 },
        new EnvelopeSettings { AttackMilliseconds = 800.0, DecayMilliseconds = 1_000.0, SustainLevel = 1.0, ReleaseMilliseconds = 600.0 },
    ];

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public MateriaParameters Clone()
    {
        MateriaParameters copy = (MateriaParameters)MemberwiseClone();
        copy.Strike = Strike.Clone();
        copy.Friction = Friction.Clone();
        copy.Bodies = [.. Bodies.Select(body => body.Clone())];
        copy.Filter = Filter.Clone();
        copy.AmplitudeEnvelope = AmplitudeEnvelope.Clone();
        copy.ModulationEnvelopes = [.. ModulationEnvelopes.Select(envelope => envelope.Clone())];
        cloneModulation(copy);
        return copy;
    }

    /// <summary>Begrenzt alle Werte auf gültige Bereiche und liefert sich selbst.</summary>
    public MateriaParameters Normalize()
    {
        Name ??= string.Empty;
        Category ??= string.Empty;
        (Strike ??= new MateriaStrikeSettings()).Normalize();
        (Friction ??= new MateriaFrictionSettings()).Normalize();
        Bodies = WaveParameters.Resize(Bodies, BodyCount, index => index == 0 ? new MateriaBodySettings() : CreateSecondBody());
        foreach (MateriaBodySettings body in Bodies)
        {
            body.Normalize();
        }

        Bodies[0].IsEnabled = true;
        Coupling = Enum.IsDefined(Coupling) ? Coupling : MateriaCoupling.Series;
        CouplingAmount = Clamp(CouplingAmount, 0.0, 1.0, 0.4);
        Balance = Clamp(Balance, -1.0, 1.0, 0.0);
        ContactA = Clamp(ContactA, 0.0, 1.0, 0.29);
        ContactB = Clamp(ContactB, 0.0, 1.0, 0.29);
        Sympathetic = Clamp(Sympathetic, 0.0, 1.0, 0.0);
        Width = Clamp(Width, 0.0, 1.0, 0.8);
        (Filter ??= new WaveFilterSettings()).Normalize();
        AmplitudeEnvelope = NormalizeEnvelope(AmplitudeEnvelope);
        EnvelopeSettings[] envelopeDefaults = CreateModulationEnvelopes();
        ModulationEnvelopes = [.. WaveParameters.Resize(ModulationEnvelopes, envelopeDefaults.Length, index => envelopeDefaults[index]).Select(NormalizeEnvelope)];
        VelocityToAmplitude = Clamp(VelocityToAmplitude, 0.0, 1.0, 0.7);
        VoiceCount = VoiceCounts.MinBy(count => Math.Abs(count - VoiceCount));
        Unison = Math.Clamp(Unison, 1, MaximumUnison);
        UnisonCents = Clamp(UnisonCents, 0.0, 50.0, 9.0);
        PlayMode = Enum.IsDefined(PlayMode) ? PlayMode : PolyphonicPlayMode.Poly;
        GlideMilliseconds = Clamp(GlideMilliseconds, 0.0, 5_000.0, 0.0);
        Humanize = Clamp(Humanize, 0.0, 1.0, 0.2);
        PitchBendRange = Clamp(PitchBendRange, 0.0, 24.0, 2.0);
        Volume = Clamp(Volume, 0.0, 1.0, 0.7);
        OutputTrimDecibels = Clamp(OutputTrimDecibels, -36.0, 24.0, 0.0);
        LengthOffset = Clamp(LengthOffset, -1.0, 1.0, 0.0);
        BrightnessOffset = Clamp(BrightnessOffset, -1.0, 1.0, 0.0);
        SpaceOffset = Clamp(SpaceOffset, -1.0, 1.0, 0.0);
        normalizeModulation();
        return this;
    }

    /// <summary>Begrenzt einen Wert; nicht endliche Werte werden zum Ersatzwert.</summary>
    internal static double Clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;

    /// <summary>Begrenzt eine Hüllkurve (fehlt sie, gelten Grundwerte).</summary>
    internal static EnvelopeSettings NormalizeEnvelope(EnvelopeSettings? envelope)
    {
        EnvelopeSettings settings = envelope ?? new EnvelopeSettings();
        settings.AttackMilliseconds = Clamp(settings.AttackMilliseconds, 0.5, 20_000.0, 1.0);
        settings.DecayMilliseconds = Clamp(settings.DecayMilliseconds, 1.0, 60_000.0, 400.0);
        settings.SustainLevel = Clamp(settings.SustainLevel, 0.0, 1.0, 1.0);
        settings.ReleaseMilliseconds = Clamp(settings.ReleaseMilliseconds, 1.0, 60_000.0, 300.0);
        settings.DelayMilliseconds = Clamp(settings.DelayMilliseconds, 0.0, 5_000.0, 0.0);
        settings.HoldMilliseconds = Clamp(settings.HoldMilliseconds, 0.0, 5_000.0, 0.0);
        settings.Curve = Clamp(settings.Curve, 0.0, 1.0, 1.0);
        settings.DecayCurve = settings.DecayCurve is { } decayCurve ? Clamp(decayCurve, 0.0, 1.0, settings.Curve) : null;
        settings.KeyTimeScaling = Clamp(settings.KeyTimeScaling, 0.0, 1.0, 0.0);
        return settings;
    }
}
