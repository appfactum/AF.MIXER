using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>Woher eine Quelle ihre Teiltöne nimmt.</summary>
public enum PrismaSourceKind
{
    /// <summary>Werksspektrum, vom Programm berechnet.</summary>
    Factory,

    /// <summary>Eigene Aufnahme, beim Laden zerlegt; im Klang gespeichert oder aus einer Sample-Bibliothek.</summary>
    Recording,

    /// <summary>Von Hand gezeichnete Teiltöne.</summary>
    Drawn,

    /// <summary>Live-Eingang: Mikrofon, andere Spur oder Datei, laufend zerlegt.</summary>
    Live,
}

/// <summary>Was am Ende des Verlaufs geschieht.</summary>
public enum PrismaTravel
{
    /// <summary>Von vorn.</summary>
    Loop,

    /// <summary>Hin und her.</summary>
    PingPong,

    /// <summary>Am Ende stehen bleiben.</summary>
    Once,
}

/// <summary>Worauf der Magnet die Teiltöne zieht.</summary>
public enum PrismaMagnetTarget
{
    /// <summary>Frei: Teiltöne liegen, wie die Quellen sie vorgeben.</summary>
    Free,

    /// <summary>Halbtöne.</summary>
    Semitones,

    /// <summary>Tonleiter des Songs.</summary>
    Scale,

    /// <summary>Die gerade gespielten Töne in allen Oktaven.</summary>
    Chord,
}

/// <summary>Form des Reliefs (Filter aus der Stärke jedes Teiltons).</summary>
public enum PrismaReliefType
{
    /// <summary>Tiefpass.</summary>
    LowPass,

    /// <summary>Band.</summary>
    Band,

    /// <summary>Kamm.</summary>
    Comb,

    /// <summary>Vokal.</summary>
    Vowel,

    /// <summary>Frei gezeichnet.</summary>
    Drawn,
}

/// <summary>Muster, nach dem der Fächer die Teiltöne im Raum verteilt.</summary>
public enum PrismaFanPattern
{
    /// <summary>Gestreut.</summary>
    Scattered,

    /// <summary>Tief links, hoch rechts.</summary>
    LowToHigh,

    /// <summary>Abwechselnd links und rechts.</summary>
    Alternating,
}

/// <summary>Eine Quelle von AF Prisma: ein Spektrum mit seinem Verlauf, dazu Geräusch und Anschlag.</summary>
public sealed class PrismaSourceSettings
{
    /// <summary>Teiltöne, die sich zeichnen lassen.</summary>
    public const int DrawnPartials = 64;

    /// <summary>Herkunft.</summary>
    public PrismaSourceKind Kind { get; set; }

    /// <summary>Kennung des Werksspektrums.</summary>
    public string FactoryIdentifier { get; set; } = PrismaFactorySpectra.DefaultIdentifier;

    /// <summary>Kennung der im Klang gespeicherten Aufnahme (<see cref="EmbeddedAudio"/>); leer = keine.</summary>
    public string AudioIdentifier { get; set; } = string.Empty;

    /// <summary>Datei der Aufnahme oder Pfad in einer Sample-Bibliothek.</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Name der eigenen Aufnahme.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gezeichnete Teiltöne, Höhe 0 … 1 (0 = still, 1 = laut, gleichmäßig in dB).</summary>
    public double[] Drawn { get; set; } = CreateDrawn();

    /// <summary>Grundton als MIDI-Note; −1 = selbst erkannt.</summary>
    public double RootNote { get; set; } = -1.0;

    /// <summary>Beginn des benutzten Teils 0 … 1.</summary>
    public double Begin { get; set; }

    /// <summary>Ende des benutzten Teils 0 … 1.</summary>
    public double End { get; set; } = 1.0;

    /// <summary>Stelle im Verlauf, an der eine Note beginnt, 0 … 1.</summary>
    public double Position { get; set; }

    /// <summary>Lauf −2 … +2: 1 = Tempo der Aufnahme, 0 = steht still.</summary>
    public double Scan { get; set; } = 1.0;

    /// <summary>Was am Ende geschieht.</summary>
    public PrismaTravel Travel { get; set; } = PrismaTravel.PingPong;

    /// <summary>Pegel der Töne 0 … 1.</summary>
    public double Tone { get; set; } = 0.8;

    /// <summary>Pegel des Geräuschs 0 … 1.</summary>
    public double Noise { get; set; } = 0.5;

    /// <summary>Pegel des Anschlags 0 … 1.</summary>
    public double Strike { get; set; } = 0.5;

    /// <summary>Tonhöhe in Halbtönen −36 … +36.</summary>
    public double PitchSemitones { get; set; }

    /// <summary>Feinstimmung in Cent −100 … +100.</summary>
    public double FineCents { get; set; }

    /// <summary>Formant 0 … 1: hält die Klangfarbe über die Tastatur fest.</summary>
    public double Formant { get; set; } = 0.6;

    /// <summary>Gezeichnetes Spektrum für den Anfang: fallende Reihe.</summary>
    public static double[] CreateDrawn() => [.. Enumerable.Range(0, DrawnPartials).Select(index => Math.Round(Math.Max(0.0, 1.0 - (Math.Log2(index + 1) * 0.12)), 3))];

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PrismaSourceSettings Clone()
    {
        PrismaSourceSettings copy = (PrismaSourceSettings)MemberwiseClone();
        copy.Drawn = (double[])Drawn.Clone();
        return copy;
    }

    internal static double[] NormalizeCurve(double[]? values, int count, double fallback)
        => [.. Enumerable.Range(0, count).Select(index => PrismaParameters.Clamp(values is not null && index < values.Length ? values[index] : fallback, 0.0, 1.0, fallback))];

    internal void Normalize()
    {
        Kind = Enum.IsDefined(Kind) ? Kind : PrismaSourceKind.Factory;
        FactoryIdentifier = string.IsNullOrEmpty(FactoryIdentifier) ? PrismaFactorySpectra.DefaultIdentifier : FactoryIdentifier;
        AudioIdentifier = EmbeddedAudio.IsIdentifier(AudioIdentifier) ? AudioIdentifier : string.Empty;
        FilePath ??= string.Empty;
        Name ??= string.Empty;
        Drawn = NormalizeCurve(Drawn, DrawnPartials, 0.0);
        RootNote = RootNote < 0.0 ? -1.0 : PrismaParameters.Clamp(RootNote, 0.0, 127.0, -1.0);
        Begin = PrismaParameters.Clamp(Begin, 0.0, 0.98, 0.0);
        End = PrismaParameters.Clamp(End, Begin + 0.02, 1.0, 1.0);
        Position = PrismaParameters.Clamp(Position, 0.0, 1.0, 0.0);
        Scan = PrismaParameters.Clamp(Scan, -2.0, 2.0, 1.0);
        Travel = Enum.IsDefined(Travel) ? Travel : PrismaTravel.PingPong;
        Tone = PrismaParameters.Clamp(Tone, 0.0, 1.0, 0.8);
        Noise = PrismaParameters.Clamp(Noise, 0.0, 1.0, 0.5);
        Strike = PrismaParameters.Clamp(Strike, 0.0, 1.0, 0.5);
        PitchSemitones = PrismaParameters.Clamp(PitchSemitones, -36.0, 36.0, 0.0);
        FineCents = PrismaParameters.Clamp(FineCents, -100.0, 100.0, 0.0);
        Formant = PrismaParameters.Clamp(Formant, 0.0, 1.0, 0.6);
    }
}

/// <summary>
/// Alle Klangparameter von AF Prisma, dem Synthesizer aus einzelnen Teiltönen: Zwei Quellen werden in ihre Teiltöne
/// zerlegt, ineinander verwandelt, gebrochen, gefiltert, zeitlich geformt und im Raum verteilt.
/// </summary>
public sealed partial class PrismaParameters
{
    /// <summary>Zahl der Quellen.</summary>
    public const int SourceCount = 2;

    /// <summary>Höchste Zahl der Teiltöne je Stimme.</summary>
    public const int MaximumPartials = 512;

    /// <summary>Stützstellen des gezeichneten Reliefs (gleichmäßig über die Oktaven von 40 Hz bis 16 kHz).</summary>
    public const int ReliefPoints = 32;

    /// <summary>Flachste Flanke in dB je Oktave.</summary>
    public const double MinimumSlope = 3.0;

    /// <summary>Steilste Flanke in dB je Oktave.</summary>
    public const double MaximumSlope = 192.0;

    /// <summary>Höchste Unisono-Zahl.</summary>
    public const int MaximumUnison = 4;

    /// <summary>Wählbare Stimmenzahlen.</summary>
    public static IReadOnlyList<int> VoiceCounts { get; } = [8, 16, 32];

    /// <summary>Name eines eigenen Klangs (leer bei Werksklängen).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Klangs.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Quelle A und B.</summary>
    public PrismaSourceSettings[] Sources { get; set; } = CreateSources();

    /// <summary>Der Live-Eingang ist eingefroren.</summary>
    public bool IsLiveFrozen { get; set; }

    // ---- Morph ----

    /// <summary>Morph 0 (A) … 1 (B).</summary>
    public double Morph { get; set; } = 0.5;

    /// <summary>Tonhöhen, Farbe, Bewegung und Geräusch verwandeln sich getrennt.</summary>
    public bool IsMorphSplit { get; set; }

    /// <summary>Anteil von B an den Tonhöhen (nur getrennt).</summary>
    public double MorphPitch { get; set; } = 0.5;

    /// <summary>Anteil von B an der Farbe (nur getrennt).</summary>
    public double MorphColor { get; set; } = 0.5;

    /// <summary>Anteil von B an der Bewegung (nur getrennt).</summary>
    public double MorphMotion { get; set; } = 0.5;

    /// <summary>Anteil von B am Geräusch (nur getrennt).</summary>
    public double MorphNoise { get; set; } = 0.5;

    /// <summary>Tonhöhe auf den Morph −1 … +1.</summary>
    public double KeyToMorph { get; set; }

    /// <summary>Anschlag auf den Morph −1 … +1.</summary>
    public double VelocityToMorph { get; set; }

    // ---- Brechung ----

    /// <summary>Dehnen −1 … +1: Abstände der Teiltöne enger oder weiter.</summary>
    public double Stretch { get; set; }

    /// <summary>Versetzen −1 … +1: alle Obertöne um einen Teil des Grundtons verschoben.</summary>
    public double Shift { get; set; }

    /// <summary>Ziel des Magneten.</summary>
    public PrismaMagnetTarget MagnetTarget { get; set; }

    /// <summary>Magnet 0 … 1: Anteil der Teiltöne, die einrasten, von unten nach oben.</summary>
    public double Magnet { get; set; } = 1.0;

    /// <summary>Gerade und ungerade −1 … +1: −1 nur ungerade, +1 nur gerade Teiltöne (der tiefste bleibt).</summary>
    public double OddEven { get; set; }

    /// <summary>Unruhe 0 … 1: Teiltöne schwanken einzeln in der Tonhöhe.</summary>
    public double Jitter { get; set; }

    /// <summary>Höchste Zahl der Teiltöne je Stimme.</summary>
    public int PartialCount { get; set; } = 256;

    // ---- Relief ----

    /// <summary>Form.</summary>
    public PrismaReliefType Relief { get; set; }

    /// <summary>Frequenz in Hertz.</summary>
    public double CutoffHz { get; set; } = 9_000.0;

    /// <summary>Flanke in dB je Oktave; bei Band, Kamm und Vokal die Schärfe.</summary>
    public double SlopeDecibels { get; set; } = 12.0;

    /// <summary>Betonung 0 … 1.</summary>
    public double Resonance { get; set; } = 0.1;

    /// <summary>Hub der Hüllkurve 1 in Oktaven.</summary>
    public double EnvelopeOctaves { get; set; }

    /// <summary>Hub des Anschlags in Oktaven.</summary>
    public double VelocityOctaves { get; set; }

    /// <summary>Tastaturfolge 0 … 1.</summary>
    public double KeyTracking { get; set; } = 0.3;

    /// <summary>Bass-Schutz 0 … 1: So viel bleibt vom tiefsten Teilton immer übrig.</summary>
    public double BassGuard { get; set; } = 0.5;

    /// <summary>Gezeichnetes Relief, Höhe 0 … 1.</summary>
    public double[] DrawnRelief { get; set; } = [.. Enumerable.Repeat(1.0, ReliefPoints)];

    // ---- Ausklang ----

    /// <summary>Anstieg 0 … 1: Hohe Teiltöne setzen später ein.</summary>
    public double Rise { get; set; } = 0.1;

    /// <summary>Dämpfung 0 … 1: Hohe Teiltöne klingen schneller ab.</summary>
    public double Damping { get; set; }

    /// <summary>Verwischen in ms: Jeder Teilton folgt seinem Verlauf nur langsam.</summary>
    public double BlurMilliseconds { get; set; }

    /// <summary>Neigung −1 … +1: dunkler oder heller über alle Teiltöne.</summary>
    public double Tilt { get; set; }

    /// <summary>Eingefroren: Der Verlauf bleibt stehen, wo er gerade ist.</summary>
    public bool IsFrozen { get; set; }

    // ---- Fächer ----

    /// <summary>Muster.</summary>
    public PrismaFanPattern Fan { get; set; }

    /// <summary>Verteilen 0 … 1.</summary>
    public double Spread { get; set; } = 0.6;

    /// <summary>Wandern 0 … 1.</summary>
    public double Wander { get; set; } = 0.3;

    /// <summary>Tempo des Wanderns in Hertz.</summary>
    public double WanderHertz { get; set; } = 0.4;

    /// <summary>Schwebung 0 … 1: Jeder Teilton atmet in seinem eigenen Tempo, wie mehrere leicht verstimmte Töne.</summary>
    public double Beating { get; set; } = 0.2;

    /// <summary>Unter dieser Frequenz bleiben Teiltöne in der Mitte.</summary>
    public double BassCenterHz { get; set; } = 130.0;

    /// <summary>Stereobreite 0 … 1.</summary>
    public double Width { get; set; } = 0.8;

    /// <summary>Lautstärkehüllkurve.</summary>
    public EnvelopeSettings AmplitudeEnvelope { get; set; } = new() { AttackMilliseconds = 60.0, DecayMilliseconds = 1_000.0, SustainLevel = 1.0, ReleaseMilliseconds = 700.0 };

    /// <summary>Freie Hüllkurven 1 und 2 (Quellen der Matrix).</summary>
    public EnvelopeSettings[] ModulationEnvelopes { get; set; } = CreateModulationEnvelopes();

    /// <summary>Anschlag auf die Lautstärke 0 … 1.</summary>
    public double VelocityToAmplitude { get; set; } = 0.6;

    /// <summary>Stimmenzahl (8, 16 oder 32).</summary>
    public int VoiceCount { get; set; } = 16;

    /// <summary>Unisono 1 … 4: Stimmen je Taste.</summary>
    public int Unison { get; set; } = 1;

    /// <summary>Verstimmung der Unisono-Stimmen in Cent 0 … 50.</summary>
    public double UnisonCents { get; set; } = 8.0;

    /// <summary>Verteilen 0 … 1: Unisono-Stimmen beginnen an verschiedenen Stellen des Verlaufs.</summary>
    public double Scatter { get; set; } = 0.4;

    /// <summary>Spielweise: polyfon, mono oder legato.</summary>
    public PolyphonicPlayMode PlayMode { get; set; } = PolyphonicPlayMode.Poly;

    /// <summary>Glide-Zeit in ms (0 = aus).</summary>
    public double GlideMilliseconds { get; set; }

    /// <summary>Nur gebunden gespielte Noten gleiten.</summary>
    public bool IsGlideLegatoOnly { get; set; }

    /// <summary>Tonhöhenrad in Halbtönen 0 … 24.</summary>
    public double PitchBendRange { get; set; } = 2.0;

    /// <summary>Lautstärke 0 … 1.</summary>
    public double Volume { get; set; } = 0.7;

    /// <summary>Pegelabgleich in dB −36 … +24: gleicht Werksklänge untereinander an.</summary>
    public double OutputTrimDecibels { get; set; }

    // ---- Schnellregler (Instrument-Karte, Automation) ----

    /// <summary>Morph −1 … +1: verschiebt den Weg von A nach B.</summary>
    public double MorphOffset { get; set; }

    /// <summary>Dehnen −1 … +1.</summary>
    public double StretchOffset { get; set; }

    /// <summary>Magnet −1 … +1.</summary>
    public double MagnetOffset { get; set; }

    /// <summary>Helligkeit −1 … +1: verschiebt die Frequenz des Reliefs.</summary>
    public double BrightnessOffset { get; set; }

    /// <summary>Dämpfung −1 … +1.</summary>
    public double DampingOffset { get; set; }

    /// <summary>Fächer −1 … +1.</summary>
    public double SpreadOffset { get; set; }

    /// <summary>Raum −1 … +1: mehr oder weniger Hall und Delay.</summary>
    public double SpaceOffset { get; set; }

    /// <summary>Spielfertige Daten, von <see cref="PrismaSynthesizer.PrepareForPlaying"/> eingetragen (nicht gespeichert).</summary>
    [JsonIgnore]
    internal PrismaRuntime? Runtime { get; set; }

    /// <summary>Mindestens eine Quelle hört den Live-Eingang.</summary>
    [JsonIgnore]
    public bool UsesLiveInput => Array.Exists(Sources, source => source.Kind == PrismaSourceKind.Live);

    /// <summary>Beide Quellen mit Grundwerten.</summary>
    public static PrismaSourceSettings[] CreateSources() => [.. Enumerable.Range(0, SourceCount).Select(CreateSource)];

    /// <summary>Grundwerte einer Quelle: A singt, B ist eine Glocke.</summary>
    public static PrismaSourceSettings CreateSource(int index)
        => index == 1 ? new() { FactoryIdentifier = "struck.bell", Travel = PrismaTravel.Once } : new();

    /// <summary>Freie Hüllkurven mit Grundwerten.</summary>
    public static EnvelopeSettings[] CreateModulationEnvelopes() =>
    [
        new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 400.0, SustainLevel = 0.0, ReleaseMilliseconds = 300.0 },
        new EnvelopeSettings { AttackMilliseconds = 800.0, DecayMilliseconds = 1_000.0, SustainLevel = 1.0, ReleaseMilliseconds = 600.0 },
    ];

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PrismaParameters Clone()
    {
        PrismaParameters copy = (PrismaParameters)MemberwiseClone();
        copy.Runtime = null;
        copy.Sources = [.. Sources.Select(source => source.Clone())];
        copy.DrawnRelief = (double[])DrawnRelief.Clone();
        copy.AmplitudeEnvelope = AmplitudeEnvelope.Clone();
        copy.ModulationEnvelopes = [.. ModulationEnvelopes.Select(envelope => envelope.Clone())];
        cloneModulation(copy);
        return copy;
    }

    /// <summary>Begrenzt alle Werte auf gültige Bereiche und liefert sich selbst.</summary>
    public PrismaParameters Normalize()
    {
        Name ??= string.Empty;
        Category ??= string.Empty;
        Sources = WaveParameters.Resize(Sources, SourceCount, CreateSource);
        foreach (PrismaSourceSettings source in Sources)
        {
            source.Normalize();
        }

        Morph = Clamp(Morph, 0.0, 1.0, 0.5);
        MorphPitch = Clamp(MorphPitch, 0.0, 1.0, 0.5);
        MorphColor = Clamp(MorphColor, 0.0, 1.0, 0.5);
        MorphMotion = Clamp(MorphMotion, 0.0, 1.0, 0.5);
        MorphNoise = Clamp(MorphNoise, 0.0, 1.0, 0.5);
        KeyToMorph = Clamp(KeyToMorph, -1.0, 1.0, 0.0);
        VelocityToMorph = Clamp(VelocityToMorph, -1.0, 1.0, 0.0);
        Stretch = Clamp(Stretch, -1.0, 1.0, 0.0);
        Shift = Clamp(Shift, -1.0, 1.0, 0.0);
        MagnetTarget = Enum.IsDefined(MagnetTarget) ? MagnetTarget : PrismaMagnetTarget.Free;
        Magnet = Clamp(Magnet, 0.0, 1.0, 1.0);
        OddEven = Clamp(OddEven, -1.0, 1.0, 0.0);
        Jitter = Clamp(Jitter, 0.0, 1.0, 0.0);
        PartialCount = Math.Clamp(PartialCount, 1, MaximumPartials);
        Relief = Enum.IsDefined(Relief) ? Relief : PrismaReliefType.LowPass;
        CutoffHz = Clamp(CutoffHz, 20.0, 20_000.0, 9_000.0);
        SlopeDecibels = Clamp(SlopeDecibels, MinimumSlope, MaximumSlope, 12.0);
        Resonance = Clamp(Resonance, 0.0, 1.0, 0.1);
        EnvelopeOctaves = Clamp(EnvelopeOctaves, -8.0, 8.0, 0.0);
        VelocityOctaves = Clamp(VelocityOctaves, -4.0, 4.0, 0.0);
        KeyTracking = Clamp(KeyTracking, 0.0, 1.0, 0.3);
        BassGuard = Clamp(BassGuard, 0.0, 1.0, 0.5);
        DrawnRelief = PrismaSourceSettings.NormalizeCurve(DrawnRelief, ReliefPoints, 1.0);
        Rise = Clamp(Rise, 0.0, 1.0, 0.1);
        Damping = Clamp(Damping, 0.0, 1.0, 0.0);
        BlurMilliseconds = Clamp(BlurMilliseconds, 0.0, 4_000.0, 0.0);
        Tilt = Clamp(Tilt, -1.0, 1.0, 0.0);
        Fan = Enum.IsDefined(Fan) ? Fan : PrismaFanPattern.Scattered;
        Spread = Clamp(Spread, 0.0, 1.0, 0.6);
        Wander = Clamp(Wander, 0.0, 1.0, 0.3);
        WanderHertz = Clamp(WanderHertz, 0.02, 10.0, 0.4);
        Beating = Clamp(Beating, 0.0, 1.0, 0.2);
        BassCenterHz = Clamp(BassCenterHz, 20.0, 1_000.0, 130.0);
        Width = Clamp(Width, 0.0, 1.0, 0.8);
        AmplitudeEnvelope = NormalizeEnvelope(AmplitudeEnvelope);
        EnvelopeSettings[] envelopeDefaults = CreateModulationEnvelopes();
        ModulationEnvelopes = [.. WaveParameters.Resize(ModulationEnvelopes, envelopeDefaults.Length, index => envelopeDefaults[index]).Select(NormalizeEnvelope)];
        VelocityToAmplitude = Clamp(VelocityToAmplitude, 0.0, 1.0, 0.6);
        VoiceCount = VoiceCounts.MinBy(count => Math.Abs(count - VoiceCount));
        Unison = Math.Clamp(Unison, 1, MaximumUnison);
        UnisonCents = Clamp(UnisonCents, 0.0, 50.0, 8.0);
        Scatter = Clamp(Scatter, 0.0, 1.0, 0.4);
        PlayMode = Enum.IsDefined(PlayMode) ? PlayMode : PolyphonicPlayMode.Poly;
        GlideMilliseconds = Clamp(GlideMilliseconds, 0.0, 5_000.0, 0.0);
        PitchBendRange = Clamp(PitchBendRange, 0.0, 24.0, 2.0);
        Volume = Clamp(Volume, 0.0, 1.0, 0.7);
        OutputTrimDecibels = Clamp(OutputTrimDecibels, -36.0, 24.0, 0.0);
        MorphOffset = Clamp(MorphOffset, -1.0, 1.0, 0.0);
        StretchOffset = Clamp(StretchOffset, -1.0, 1.0, 0.0);
        MagnetOffset = Clamp(MagnetOffset, -1.0, 1.0, 0.0);
        BrightnessOffset = Clamp(BrightnessOffset, -1.0, 1.0, 0.0);
        DampingOffset = Clamp(DampingOffset, -1.0, 1.0, 0.0);
        SpreadOffset = Clamp(SpreadOffset, -1.0, 1.0, 0.0);
        SpaceOffset = Clamp(SpaceOffset, -1.0, 1.0, 0.0);
        normalizeModulation();
        return this;
    }

    /// <summary>Begrenzt einen Wert; nicht endliche Werte werden zum Ersatzwert.</summary>
    internal static double Clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;

    /// <summary>Begrenzt eine Hüllkurve (fehlt sie, gelten Grundwerte).</summary>
    internal static EnvelopeSettings NormalizeEnvelope(EnvelopeSettings? envelope) => Materia.MateriaParameters.NormalizeEnvelope(envelope);
}
