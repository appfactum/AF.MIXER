using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Dsp.Sampling;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Woher eine Wolke ihre Körner nimmt.</summary>
public enum NebulaSourceKind
{
    /// <summary>Werksaufnahme.</summary>
    Factory,

    /// <summary>Eigene Aufnahme, im Klang gespeichert oder aus einer Sample-Bibliothek.</summary>
    Recording,

    /// <summary>Live-Eingang: Mikrofon, andere Spur oder Datei, die gerade läuft.</summary>
    Live,
}

/// <summary>Wonach die Stellen der Aufnahmen geordnet sind.</summary>
public enum NebulaOrder
{
    /// <summary>Zeit: vom Anfang der Aufnahme bis zum Ende.</summary>
    Time,

    /// <summary>Klang: von dunkel nach hell und von glatt nach rau.</summary>
    Timbre,
}

/// <summary>Was am Ende der Aufnahme geschieht.</summary>
public enum NebulaTravel
{
    /// <summary>Wieder von vorn.</summary>
    Loop,

    /// <summary>Hin und her.</summary>
    PingPong,

    /// <summary>Am Ende stehen bleiben.</summary>
    Once,
}

/// <summary>Worauf sich der Lauf durch die Aufnahme bezieht.</summary>
public enum NebulaScope
{
    /// <summary>Jede Note beginnt ihren eigenen Lauf.</summary>
    Note,

    /// <summary>Alle Noten sind an derselben Stelle.</summary>
    Shared,

    /// <summary>Der Lauf folgt der Position im Song.</summary>
    Song,
}

/// <summary>Wann neue Körner beginnen.</summary>
public enum NebulaFlow
{
    /// <summary>Fließend: in unregelmäßigen Abständen, wie Regen.</summary>
    Flowing,

    /// <summary>Regelmäßig: in gleichen Abständen.</summary>
    Regular,

    /// <summary>Im Takt des Songs.</summary>
    Beat,
}

/// <summary>Wie die Körner auf die gespielte Taste gestimmt werden.</summary>
public enum NebulaTuning
{
    /// <summary>Frei: Die Körner klingen, wie die Aufnahme an ihrer Stelle steht.</summary>
    Free,

    /// <summary>Gestimmt: Jedes Korn wird auf die Taste gezogen.</summary>
    Tuned,

    /// <summary>Gleichphasig: Dazu greifen die Wellen aller Körner ineinander.</summary>
    InPhase,
}

/// <summary>Welche Intervalle einzelne Körner springen dürfen.</summary>
public enum NebulaIntervals
{
    /// <summary>Oktave nach oben.</summary>
    Octave,

    /// <summary>Oktave nach unten.</summary>
    OctaveDown,

    /// <summary>Quinte.</summary>
    Fifth,

    /// <summary>Quinte und Oktaven.</summary>
    Both,

    /// <summary>Töne der Tonleiter des Songs.</summary>
    Scale,
}

/// <summary>Eine Wolke: eine Aufnahme und die Körner daraus.</summary>
public sealed class NebulaCloudSettings
{
    /// <summary>Kürzestes Korn in Millisekunden.</summary>
    public const double MinimumSize = 5.0;

    /// <summary>Längstes Korn in Millisekunden.</summary>
    public const double MaximumSize = 1_000.0;

    /// <summary>Kleinste Dichte in Körnern je Sekunde.</summary>
    public const double MinimumDensity = 1.0;

    /// <summary>Größte Dichte in Körnern je Sekunde.</summary>
    public const double MaximumDensity = 250.0;

    /// <summary>Wolke klingt.</summary>
    public bool IsEnabled { get; set; } = true;

    // ---- Aufnahme ----

    /// <summary>Herkunft.</summary>
    public NebulaSourceKind Source { get; set; }

    /// <summary>Kennung der Werksaufnahme.</summary>
    public string FactoryIdentifier { get; set; } = NebulaFactoryRecordings.DefaultIdentifier;

    /// <summary>Kennung der im Klang gespeicherten Aufnahme (leer = Datei).</summary>
    public string AudioIdentifier { get; set; } = string.Empty;

    /// <summary>Ursprüngliche Datei oder Pfad in einer Sample-Bibliothek.</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Name der eigenen Aufnahme.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Pegel 0 … 1.</summary>
    public double Level { get; set; } = 0.8;

    /// <summary>Verstärkung in dB −24 … +24.</summary>
    public double GainDecibels { get; set; }

    /// <summary>Panorama −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Anfang des benutzten Teils 0 … 1.</summary>
    public double Begin { get; set; }

    /// <summary>Ende des benutzten Teils 0 … 1.</summary>
    public double End { get; set; } = 1.0;

    /// <summary>Grundton als MIDI-Note; −1 = selbst erkannt.</summary>
    public double RootNote { get; set; } = -1.0;

    // ---- Ort ----

    /// <summary>Ort 0 … 1: nach Zeit (Anfang … Ende) oder nach Klang (dunkel … hell).</summary>
    public double Position { get; set; } = 0.15;

    /// <summary>Lauf −2 … +2: 1 = so schnell wie die Aufnahme, 0 = steht.</summary>
    public double Scan { get; set; } = 0.12;

    /// <summary>Umkreis 0 … 1: wie weit einzelne Körner vom Ort abweichen.</summary>
    public double Spray { get; set; } = 0.2;

    /// <summary>Rauheit 0 … 1 (nur bei Ordnung nach Klang): glatt … rau.</summary>
    public double Texture { get; set; } = 0.4;

    /// <summary>Je Note 0 … 1: Noten beginnen an verschiedenen Stellen.</summary>
    public double NoteOffset { get; set; } = 0.3;

    /// <summary>Tonhöhe verschiebt den Ort −1 … +1.</summary>
    public double KeyToPosition { get; set; }

    /// <summary>Anschlag verschiebt den Ort −1 … +1.</summary>
    public double VelocityToPosition { get; set; }

    /// <summary>Was am Ende geschieht.</summary>
    public NebulaTravel Travel { get; set; }

    /// <summary>Bezug des Laufs.</summary>
    public NebulaScope Scope { get; set; }

    // ---- Körner ----

    /// <summary>Größe in Millisekunden.</summary>
    public double SizeMilliseconds { get; set; } = 180.0;

    /// <summary>Dichte in Körnern je Sekunde.</summary>
    public double Density { get; set; } = 28.0;

    /// <summary>Wann neue Körner beginnen.</summary>
    public NebulaFlow Flow { get; set; }

    /// <summary>Raster im Takt.</summary>
    public WaveSyncDivision Division { get; set; } = WaveSyncDivision.Sixteenth;

    /// <summary>Unruhe 0 … 1: ungleiche Abstände und Größen.</summary>
    public double Unrest { get; set; } = 0.8;

    /// <summary>Kante 0 (hart) … 1 (weich).</summary>
    public double Softness { get; set; } = 1.0;

    /// <summary>Neigung −1 (früher Höhepunkt, zupft) … +1 (schwillt an).</summary>
    public double Tilt { get; set; }

    /// <summary>Chance 0 … 1, dass ein Korn erklingt.</summary>
    public double Chance { get; set; } = 1.0;

    // ---- Stimmung ----

    /// <summary>Art der Stimmung.</summary>
    public NebulaTuning Tuning { get; set; } = NebulaTuning.Tuned;

    /// <summary>Tonhöhe in Halbtönen −36 … +36.</summary>
    public double PitchSemitones { get; set; }

    /// <summary>Feinstimmung in Cent −100 … +100.</summary>
    public double FineCents { get; set; }

    /// <summary>Tastatur 0 … 1: wie stark die Tonhöhe der Taste folgt.</summary>
    public double KeyTracking { get; set; } = 1.0;

    /// <summary>Nachführen 0 … 1: wie genau Schwankungen der Aufnahme ausgeglichen werden.</summary>
    public double Tracking { get; set; } = 1.0;

    /// <summary>Formant 0 … 1: Klangfarbe bleibt beim Transponieren erhalten (gleichphasig).</summary>
    public double Formant { get; set; }

    /// <summary>Kern 0 … 1: ein weicher Grundton unter den Körnern.</summary>
    public double Core { get; set; }

    // ---- Streuung ----

    /// <summary>Erlaubte Intervalle.</summary>
    public NebulaIntervals Intervals { get; set; }

    /// <summary>Anteil der Körner, die ein Intervall springen, 0 … 1.</summary>
    public double IntervalChance { get; set; }

    /// <summary>Verstimmung in Cent 0 … 100.</summary>
    public double DetuneCents { get; set; } = 3.0;

    /// <summary>Anteil rückwärts gespielter Körner 0 … 1.</summary>
    public double Reverse { get; set; }

    /// <summary>Verteilung im Panorama 0 … 1.</summary>
    public double Spread { get; set; } = 0.6;

    /// <summary>Unterschiede im Pegel 0 … 1.</summary>
    public double LevelScatter { get; set; } = 0.1;

    /// <summary>Unterschiede in der Helligkeit 0 … 1.</summary>
    public double FilterScatter { get; set; }

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public NebulaCloudSettings Clone() => (NebulaCloudSettings)MemberwiseClone();

    internal void Normalize()
    {
        Source = Enum.IsDefined(Source) ? Source : NebulaSourceKind.Factory;
        FactoryIdentifier = string.IsNullOrEmpty(FactoryIdentifier) ? NebulaFactoryRecordings.DefaultIdentifier : FactoryIdentifier;
        AudioIdentifier = EmbeddedAudio.IsIdentifier(AudioIdentifier) ? AudioIdentifier : string.Empty;
        FilePath ??= string.Empty;
        Name ??= string.Empty;
        Level = NebulaParameters.Clamp(Level, 0.0, 1.0, 0.8);
        GainDecibels = NebulaParameters.Clamp(GainDecibels, -24.0, 24.0, 0.0);
        Pan = NebulaParameters.Clamp(Pan, -1.0, 1.0, 0.0);
        Begin = NebulaParameters.Clamp(Begin, 0.0, 0.98, 0.0);
        End = NebulaParameters.Clamp(End, Begin + 0.02, 1.0, 1.0);
        RootNote = RootNote < 0.0 ? -1.0 : NebulaParameters.Clamp(RootNote, 0.0, 127.0, -1.0);
        Position = NebulaParameters.Clamp(Position, 0.0, 1.0, 0.15);
        Scan = NebulaParameters.Clamp(Scan, -2.0, 2.0, 0.12);
        Spray = NebulaParameters.Clamp(Spray, 0.0, 1.0, 0.2);
        Texture = NebulaParameters.Clamp(Texture, 0.0, 1.0, 0.4);
        NoteOffset = NebulaParameters.Clamp(NoteOffset, 0.0, 1.0, 0.3);
        KeyToPosition = NebulaParameters.Clamp(KeyToPosition, -1.0, 1.0, 0.0);
        VelocityToPosition = NebulaParameters.Clamp(VelocityToPosition, -1.0, 1.0, 0.0);
        Travel = Enum.IsDefined(Travel) ? Travel : NebulaTravel.Loop;
        Scope = Enum.IsDefined(Scope) ? Scope : NebulaScope.Note;
        SizeMilliseconds = NebulaParameters.Clamp(SizeMilliseconds, MinimumSize, MaximumSize, 180.0);
        Density = NebulaParameters.Clamp(Density, MinimumDensity, MaximumDensity, 28.0);
        Flow = Enum.IsDefined(Flow) ? Flow : NebulaFlow.Flowing;
        Division = Enum.IsDefined(Division) ? Division : WaveSyncDivision.Sixteenth;
        Unrest = NebulaParameters.Clamp(Unrest, 0.0, 1.0, 0.8);
        Softness = NebulaParameters.Clamp(Softness, 0.0, 1.0, 1.0);
        Tilt = NebulaParameters.Clamp(Tilt, -1.0, 1.0, 0.0);
        Chance = NebulaParameters.Clamp(Chance, 0.0, 1.0, 1.0);
        Tuning = Enum.IsDefined(Tuning) ? Tuning : NebulaTuning.Tuned;
        PitchSemitones = NebulaParameters.Clamp(PitchSemitones, -36.0, 36.0, 0.0);
        FineCents = NebulaParameters.Clamp(FineCents, -100.0, 100.0, 0.0);
        KeyTracking = NebulaParameters.Clamp(KeyTracking, 0.0, 1.0, 1.0);
        Tracking = NebulaParameters.Clamp(Tracking, 0.0, 1.0, 1.0);
        Formant = NebulaParameters.Clamp(Formant, 0.0, 1.0, 0.0);
        Core = NebulaParameters.Clamp(Core, 0.0, 1.0, 0.0);
        Intervals = Enum.IsDefined(Intervals) ? Intervals : NebulaIntervals.Octave;
        IntervalChance = NebulaParameters.Clamp(IntervalChance, 0.0, 1.0, 0.0);
        DetuneCents = NebulaParameters.Clamp(DetuneCents, 0.0, 100.0, 3.0);
        Reverse = NebulaParameters.Clamp(Reverse, 0.0, 1.0, 0.0);
        Spread = NebulaParameters.Clamp(Spread, 0.0, 1.0, 0.6);
        LevelScatter = NebulaParameters.Clamp(LevelScatter, 0.0, 1.0, 0.1);
        FilterScatter = NebulaParameters.Clamp(FilterScatter, 0.0, 1.0, 0.0);
    }
}

/// <summary>
/// Alle Klangparameter von AF Nebula, dem Synthesizer aus Körnern und Wolken: Bis zu vier Wolken zerlegen je eine Aufnahme
/// in kurze Körner und stimmen sie auf die gespielte Taste. Dahinter Filter, Verstärker und Effekte.
/// </summary>
public sealed partial class NebulaParameters
{
    /// <summary>Plätze für Wolken.</summary>
    public const int CloudCount = 4;

    /// <summary>Höchste Unisono-Zahl.</summary>
    public const int MaximumUnison = 4;

    /// <summary>Kleinste Obergrenze der Körner.</summary>
    public const int MinimumGrainLimit = 64;

    /// <summary>Größte Obergrenze der Körner.</summary>
    public const int MaximumGrainLimit = 1_024;

    /// <summary>Wählbare Stimmenzahlen.</summary>
    public static IReadOnlyList<int> VoiceCounts { get; } = [8, 16, 32];

    /// <summary>Name eines eigenen Klangs (leer bei Werksklängen).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Klangs.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Die vier Wolken.</summary>
    public NebulaCloudSettings[] Clouds { get; set; } = CreateClouds();

    /// <summary>Ordnung der Stellen: nach Zeit oder nach Klang.</summary>
    public NebulaOrder Order { get; set; }

    /// <summary>Der Live-Eingang ist eingefroren: Die letzten Sekunden bleiben stehen.</summary>
    public bool IsLiveFrozen { get; set; }

    /// <summary>Höchste Zahl gleichzeitiger Körner aller Stimmen.</summary>
    public int GrainLimit { get; set; } = 512;

    /// <summary>Stereobreite 0 … 1.</summary>
    public double Width { get; set; } = 0.8;

    /// <summary>Filter je Note.</summary>
    public WaveFilterSettings Filter { get; set; } = new() { IsEnabled = false, CutoffHz = 12_000.0, Type = WaveFilterType.Multimode };

    /// <summary>Lautstärkehüllkurve.</summary>
    public EnvelopeSettings AmplitudeEnvelope { get; set; } = new() { AttackMilliseconds = 120.0, DecayMilliseconds = 1_000.0, SustainLevel = 1.0, ReleaseMilliseconds = 700.0 };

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

    /// <summary>Verteilen 0 … 1: Unisono-Stimmen lesen an verschiedenen Orten.</summary>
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

    /// <summary>Ort −1 … +1: verschiebt den Ort aller Wolken.</summary>
    public double PositionOffset { get; set; }

    /// <summary>Lauf −1 … +1: ¼ … 4 mal so schnell.</summary>
    public double ScanOffset { get; set; }

    /// <summary>Umkreis −1 … +1.</summary>
    public double SprayOffset { get; set; }

    /// <summary>Größe −1 … +1: ¼ … 4 mal so lang.</summary>
    public double SizeOffset { get; set; }

    /// <summary>Dichte −1 … +1: ¼ … 4 mal so dicht.</summary>
    public double DensityOffset { get; set; }

    /// <summary>Helligkeit −1 … +1: verschiebt die Grenzfrequenz.</summary>
    public double BrightnessOffset { get; set; }

    /// <summary>Raum −1 … +1: mehr oder weniger Hall und Delay.</summary>
    public double SpaceOffset { get; set; }

    /// <summary>Spielfertige Daten, von <see cref="NebulaSynthesizer.PrepareForPlaying"/> eingetragen (nicht gespeichert).</summary>
    [JsonIgnore]
    internal NebulaRuntime? Runtime { get; set; }

    /// <summary>Mindestens eine eingeschaltete Wolke hört den Live-Eingang.</summary>
    [JsonIgnore]
    public bool UsesLiveInput => Array.Exists(Clouds, cloud => cloud.IsEnabled && cloud.Source == NebulaSourceKind.Live);

    /// <summary>Eine klingende Wolke, drei freie Plätze.</summary>
    public static NebulaCloudSettings[] CreateClouds() => [.. Enumerable.Range(0, CloudCount).Select(CreateCloud)];

    /// <summary>Grundwerte eines Platzes.</summary>
    public static NebulaCloudSettings CreateCloud(int index) => new()
    {
        IsEnabled = index == 0,
        FactoryIdentifier = index switch { 1 => "glass.harp", 2 => "strings.cello", 3 => "nature.rain", _ => NebulaFactoryRecordings.DefaultIdentifier },
        Tuning = index == 3 ? NebulaTuning.Free : NebulaTuning.Tuned,
        KeyTracking = index == 3 ? 0.0 : 1.0,
    };

    /// <summary>Freie Hüllkurven mit Grundwerten.</summary>
    public static EnvelopeSettings[] CreateModulationEnvelopes() =>
    [
        new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 400.0, SustainLevel = 0.0, ReleaseMilliseconds = 300.0 },
        new EnvelopeSettings { AttackMilliseconds = 800.0, DecayMilliseconds = 1_000.0, SustainLevel = 1.0, ReleaseMilliseconds = 600.0 },
    ];

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public NebulaParameters Clone()
    {
        NebulaParameters copy = (NebulaParameters)MemberwiseClone();
        copy.Runtime = null;
        copy.Clouds = [.. Clouds.Select(cloud => cloud.Clone())];
        copy.Filter = Filter.Clone();
        copy.AmplitudeEnvelope = AmplitudeEnvelope.Clone();
        copy.ModulationEnvelopes = [.. ModulationEnvelopes.Select(envelope => envelope.Clone())];
        cloneModulation(copy);
        return copy;
    }

    /// <summary>Begrenzt alle Werte auf gültige Bereiche und liefert sich selbst.</summary>
    public NebulaParameters Normalize()
    {
        Name ??= string.Empty;
        Category ??= string.Empty;
        Clouds = WaveParameters.Resize(Clouds, CloudCount, CreateCloud);
        foreach (NebulaCloudSettings cloud in Clouds)
        {
            cloud.Normalize();
        }

        if (!Clouds.Any(cloud => cloud.IsEnabled))
        {
            Clouds[0].IsEnabled = true;
        }

        Order = Enum.IsDefined(Order) ? Order : NebulaOrder.Time;
        GrainLimit = Math.Clamp(GrainLimit / MinimumGrainLimit * MinimumGrainLimit, MinimumGrainLimit, MaximumGrainLimit);
        Width = Clamp(Width, 0.0, 1.0, 0.8);
        (Filter ??= new WaveFilterSettings()).Normalize();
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
        PositionOffset = Clamp(PositionOffset, -1.0, 1.0, 0.0);
        ScanOffset = Clamp(ScanOffset, -1.0, 1.0, 0.0);
        SprayOffset = Clamp(SprayOffset, -1.0, 1.0, 0.0);
        SizeOffset = Clamp(SizeOffset, -1.0, 1.0, 0.0);
        DensityOffset = Clamp(DensityOffset, -1.0, 1.0, 0.0);
        BrightnessOffset = Clamp(BrightnessOffset, -1.0, 1.0, 0.0);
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
