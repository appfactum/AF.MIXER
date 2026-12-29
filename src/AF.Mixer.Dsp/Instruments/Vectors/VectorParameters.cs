using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>Woher eine Klangquelle von AF Vector ihren Klang nimmt.</summary>
public enum VectorSourceKind
{
    /// <summary>Welle: Wavetable aus AF Wave oder eine eigene.</summary>
    Wave,

    /// <summary>FM: zwei Operatoren mit festem Verhältnis.</summary>
    Fm,

    /// <summary>Rauschen: von dunkel bis Luft.</summary>
    Noise,

    /// <summary>Aufnahme: eigene Datei, tonal oder als Textur.</summary>
    Recording,
}

/// <summary>Wie sich benachbarte Orte der Karte verbinden.</summary>
public enum VectorBlend
{
    /// <summary>Überblenden: Die Quellen werden bei gleicher Lautstärke gemischt.</summary>
    Mix,

    /// <summary>Verschmelzen: Aus den Obertönen entsteht eine eigene Klangfarbe dazwischen.</summary>
    Merge,

    /// <summary>Modulieren: Nahe Quellen formen einander wie bei FM.</summary>
    Modulate,
}

/// <summary>Form des Wegs über die Karte.</summary>
public enum VectorPathShape
{
    /// <summary>Kein Weg: Die Note bleibt an ihrem Ort.</summary>
    Still,

    /// <summary>Kreis.</summary>
    Circle,

    /// <summary>Acht.</summary>
    Eight,

    /// <summary>Spirale von innen nach außen.</summary>
    Spiral,

    /// <summary>Fünfzackiger Stern.</summary>
    Star,

    /// <summary>Zickzack von links nach rechts.</summary>
    Zigzag,

    /// <summary>Eigener, gezeichneter Weg.</summary>
    Custom,
}

/// <summary>Was am Ende des Wegs geschieht.</summary>
public enum VectorPathEnd
{
    /// <summary>Weiter zum Schleifenpunkt.</summary>
    Loop,

    /// <summary>Denselben Weg zurück.</summary>
    PingPong,

    /// <summary>Am letzten Punkt stehen bleiben.</summary>
    Stay,
}

/// <summary>Worauf sich der Weg bezieht.</summary>
public enum VectorPathScope
{
    /// <summary>Jede Note startet ihre eigene Reise.</summary>
    Note,

    /// <summary>Alle Noten sind am selben Ort.</summary>
    Shared,

    /// <summary>Der Weg folgt der Position im Song.</summary>
    Song,
}

/// <summary>Raster der Zeit auf dem Weg.</summary>
public enum VectorTimeGrid
{
    /// <summary>Fließend.</summary>
    Off,

    /// <summary>Halbe.</summary>
    Half,

    /// <summary>Viertel.</summary>
    Quarter,

    /// <summary>Achtel.</summary>
    Eighth,

    /// <summary>Achteltriolen.</summary>
    EighthTriplet,

    /// <summary>Sechzehntel.</summary>
    Sixteenth,

    /// <summary>Zweiunddreißigstel.</summary>
    ThirtySecond,
}

/// <summary>Form der kleinen Bahn um den Punkt auf dem Weg.</summary>
public enum VectorOrbitShape
{
    /// <summary>Kreis oder Ellipse.</summary>
    Circle,

    /// <summary>Pendel: hin und her.</summary>
    Pendulum,

    /// <summary>Blume mit drei Blättern.</summary>
    Flower,

    /// <summary>Zittern: unregelmäßig um den Punkt.</summary>
    Jitter,
}

/// <summary>Laufrichtung einer Wellenfolge.</summary>
public enum VectorSequenceMode
{
    /// <summary>Aus.</summary>
    Off,

    /// <summary>Vorwärts.</summary>
    Forward,

    /// <summary>Hin und her.</summary>
    PingPong,

    /// <summary>Zufällige Reihenfolge.</summary>
    Random,
}

/// <summary>Was die Schritte einer Wellenfolge wählen.</summary>
public enum VectorSequenceContent
{
    /// <summary>Position in der Wavetable der Quelle.</summary>
    Positions,

    /// <summary>Eine andere Wavetable derselben Familie.</summary>
    Tables,
}

/// <summary>Wellenfolge einer Quelle: wechselt im Takt ihre Welle.</summary>
public sealed class VectorSequenceSettings
{
    /// <summary>Höchste Zahl der Schritte.</summary>
    public const int MaximumSteps = 16;

    /// <summary>Laufrichtung (Aus = keine Folge).</summary>
    public VectorSequenceMode Mode { get; set; }

    /// <summary>Was die Schritte wählen.</summary>
    public VectorSequenceContent Content { get; set; }

    /// <summary>Länge eines Schritts.</summary>
    public WaveSyncDivision Division { get; set; } = WaveSyncDivision.Eighth;

    /// <summary>Zahl der Schritte 2 … 16.</summary>
    public int Length { get; set; } = 8;

    /// <summary>Werte der Schritte 0 … 1 (immer 16).</summary>
    public double[] Values { get; set; } = CreateValues();

    /// <summary>Übergang 0 (hart) … 1 (über den ganzen Schritt).</summary>
    public double Crossfade { get; set; } = 0.3;

    /// <summary>Chance 0 … 1, dass ein Schritt wechselt; sonst bleibt die vorige Welle.</summary>
    public double Chance { get; set; } = 1.0;

    /// <summary>Swing 0 … 1: jeder zweite Schritt kommt später.</summary>
    public double Swing { get; set; }

    /// <summary>Grundwerte der Schritte.</summary>
    public static double[] CreateValues() => [0.0, 0.5, 0.25, 0.75, 0.12, 0.62, 0.37, 1.0, 0.0, 0.5, 0.25, 0.75, 0.12, 0.62, 0.37, 1.0];

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public VectorSequenceSettings Clone()
    {
        VectorSequenceSettings copy = (VectorSequenceSettings)MemberwiseClone();
        copy.Values = (double[])Values.Clone();
        return copy;
    }

    internal void Normalize()
    {
        Mode = Enum.IsDefined(Mode) ? Mode : VectorSequenceMode.Off;
        Content = Enum.IsDefined(Content) ? Content : VectorSequenceContent.Positions;
        Division = Enum.IsDefined(Division) ? Division : WaveSyncDivision.Eighth;
        Length = Math.Clamp(Length, 2, MaximumSteps);
        double[] values = Values ?? [];
        double[] defaults = CreateValues();
        Values = [.. Enumerable.Range(0, MaximumSteps).Select(index => VectorParameters.Clamp(index < values.Length ? values[index] : defaults[index], 0.0, 1.0, 0.0))];
        Crossfade = VectorParameters.Clamp(Crossfade, 0.0, 1.0, 0.3);
        Chance = VectorParameters.Clamp(Chance, 0.0, 1.0, 1.0);
        Swing = VectorParameters.Clamp(Swing, 0.0, 1.0, 0.0);
    }
}

/// <summary>Eine Klangquelle: ein Ort auf der Karte mit eigenem Klang.</summary>
public sealed class VectorSourceSettings
{
    /// <summary>Quelle ist auf der Karte.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Art.</summary>
    public VectorSourceKind Kind { get; set; }

    /// <summary>Lage links … rechts 0 … 1.</summary>
    public double X { get; set; } = 0.5;

    /// <summary>Lage oben … unten 0 … 1.</summary>
    public double Y { get; set; } = 0.5;

    /// <summary>Wavetable (Kennung aus AF Wave); bei FM die Tabelle des Verhältnisses.</summary>
    public string TableIdentifier { get; set; } = WavetableFactoryTables.DefaultIdentifier;

    /// <summary>Eigene Wavetable (im Klang gespeichert) oder null.</summary>
    public WaveCustomTable? CustomTable { get; set; }

    /// <summary>Position 0 … 1: Welle in der Tabelle, FM-Stärke, Farbe des Rauschens oder Startpunkt der Aufnahme.</summary>
    public double Position { get; set; }

    /// <summary>Pegel 0 … 1.</summary>
    public double Level { get; set; } = 1.0;

    /// <summary>Reichweite 0 … 1: wie weit die Quelle auf der Karte zu hören ist.</summary>
    public double Reach { get; set; } = 0.5;

    /// <summary>Tonhöhe in Halbtönen −36 … +36.</summary>
    public double PitchSemitones { get; set; }

    /// <summary>Feinstimmung in Cent −100 … +100.</summary>
    public double FineCents { get; set; }

    /// <summary>Phase 0 … 1: ändert, wie sich die Quelle beim Überblenden mit anderen mischt.</summary>
    public double Phase { get; set; }

    /// <summary>Filterversatz an diesem Ort −1 … +1 (±4 Oktaven).</summary>
    public double FilterOffset { get; set; }

    /// <summary>Hallanteil an diesem Ort 0 … 1.</summary>
    public double Space { get; set; }

    /// <summary>Panorama an diesem Ort −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Wie stark der Anschlag den Pegel dieser Quelle steuert 0 … 1.</summary>
    public double VelocityToLevel { get; set; }

    /// <summary>Datei der Aufnahme.</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Taste, auf der die Aufnahme in ihrer eigenen Tonhöhe klingt.</summary>
    public int RootNote { get; set; } = 60;

    /// <summary>Die Aufnahme folgt der gespielten Tonhöhe (sonst Textur mit fester Tonhöhe).</summary>
    public bool IsTonal { get; set; } = true;

    /// <summary>Wellenfolge.</summary>
    public VectorSequenceSettings Sequence { get; set; } = new();

    /// <summary>Quelle mit eigener Welle und Tonhöhe (kann verschmelzen).</summary>
    [JsonIgnore]
    public bool IsSpectral => Kind is VectorSourceKind.Wave or VectorSourceKind.Fm;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public VectorSourceSettings Clone()
    {
        VectorSourceSettings copy = (VectorSourceSettings)MemberwiseClone();
        copy.Sequence = Sequence.Clone();
        copy.CustomTable = CustomTable?.Clone();
        return copy;
    }

    internal void Normalize()
    {
        Kind = Enum.IsDefined(Kind) ? Kind : VectorSourceKind.Wave;
        X = VectorParameters.Clamp(X, 0.0, 1.0, 0.5);
        Y = VectorParameters.Clamp(Y, 0.0, 1.0, 0.5);
        TableIdentifier = string.IsNullOrEmpty(TableIdentifier) ? WavetableFactoryTables.DefaultIdentifier : TableIdentifier;
        FilePath ??= string.Empty;
        Position = VectorParameters.Clamp(Position, 0.0, 1.0, 0.0);
        Level = VectorParameters.Clamp(Level, 0.0, 1.0, 1.0);
        Reach = VectorParameters.Clamp(Reach, 0.0, 1.0, 0.5);
        PitchSemitones = VectorParameters.Clamp(PitchSemitones, -36.0, 36.0, 0.0);
        FineCents = VectorParameters.Clamp(FineCents, -100.0, 100.0, 0.0);
        Phase = VectorParameters.Clamp(Phase, 0.0, 1.0, 0.0);
        FilterOffset = VectorParameters.Clamp(FilterOffset, -1.0, 1.0, 0.0);
        Space = VectorParameters.Clamp(Space, 0.0, 1.0, 0.0);
        Pan = VectorParameters.Clamp(Pan, -1.0, 1.0, 0.0);
        VelocityToLevel = VectorParameters.Clamp(VelocityToLevel, 0.0, 1.0, 0.0);
        RootNote = Math.Clamp(RootNote, 0, 127);
        (Sequence ??= new VectorSequenceSettings()).Normalize();
    }
}

/// <summary>Ein Punkt eines gezeichneten Wegs.</summary>
/// <param name="X">Links … rechts 0 … 1.</param>
/// <param name="Y">Oben … unten 0 … 1.</param>
public readonly record struct VectorPoint(double X, double Y);

/// <summary>Der Weg: die große Bewegung über die Karte.</summary>
public sealed class VectorPathSettings
{
    /// <summary>Höchste Zahl der Punkte eines eigenen Wegs.</summary>
    public const int MaximumPoints = 32;

    /// <summary>Form.</summary>
    public VectorPathShape Shape { get; set; } = VectorPathShape.Eight;

    /// <summary>Punkte des eigenen Wegs.</summary>
    public VectorPoint[] Points { get; set; } = [];

    /// <summary>Dauer eines Durchgangs in Sekunden.</summary>
    public double DurationSeconds { get; set; } = 6.0;

    /// <summary>Dauer im Takt des Songs.</summary>
    public bool IsTempoSynced { get; set; }

    /// <summary>Dauer in Takten (4/4) bei Temposynchronisation: ¼ … 16.</summary>
    public double DurationBars { get; set; } = 2.0;

    /// <summary>Was am Ende geschieht.</summary>
    public VectorPathEnd End { get; set; }

    /// <summary>Punkt, ab dem die Schleife läuft (0 = Anfang).</summary>
    public int LoopStart { get; set; }

    /// <summary>Glätte 0 (eckig) … 1 (rund).</summary>
    public double Smoothness { get; set; } = 1.0;

    /// <summary>Streuung 0 … 1: Noten starten an verschiedenen Stellen des Wegs.</summary>
    public double Spread { get; set; }

    /// <summary>Raster der Zeit.</summary>
    public VectorTimeGrid TimeGrid { get; set; }

    /// <summary>Der Ort rastet auf die nächste Quelle.</summary>
    public bool SnapsToSources { get; set; }

    /// <summary>Bezug.</summary>
    public VectorPathScope Scope { get; set; }

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public VectorPathSettings Clone()
    {
        VectorPathSettings copy = (VectorPathSettings)MemberwiseClone();
        copy.Points = (VectorPoint[])Points.Clone();
        return copy;
    }

    internal void Normalize()
    {
        Shape = Enum.IsDefined(Shape) ? Shape : VectorPathShape.Eight;
        Points = [.. (Points ?? []).Take(MaximumPoints).Select(point => new VectorPoint(VectorParameters.Clamp(point.X, 0.0, 1.0, 0.5), VectorParameters.Clamp(point.Y, 0.0, 1.0, 0.5)))];
        DurationSeconds = VectorParameters.Clamp(DurationSeconds, 0.1, 60.0, 6.0);
        DurationBars = VectorParameters.Clamp(DurationBars, 0.25, 16.0, 2.0);
        End = Enum.IsDefined(End) ? End : VectorPathEnd.Loop;
        LoopStart = Math.Clamp(LoopStart, 0, MaximumPoints - 1);
        Smoothness = VectorParameters.Clamp(Smoothness, 0.0, 1.0, 1.0);
        Spread = VectorParameters.Clamp(Spread, 0.0, 1.0, 0.0);
        TimeGrid = Enum.IsDefined(TimeGrid) ? TimeGrid : VectorTimeGrid.Off;
        Scope = Enum.IsDefined(Scope) ? Scope : VectorPathScope.Note;
    }
}

/// <summary>Der Umlauf: eine kleine Bahn um den Punkt auf dem Weg.</summary>
public sealed class VectorOrbitSettings
{
    /// <summary>Form.</summary>
    public VectorOrbitShape Shape { get; set; }

    /// <summary>Größe 0 … 1 (0 = aus).</summary>
    public double Size { get; set; }

    /// <summary>Umläufe je Sekunde 0,02 … 20.</summary>
    public double RateHz { get; set; } = 0.5;

    /// <summary>Höhe gegenüber der Breite 0 … 1 (0,5 = rund).</summary>
    public double Oval { get; set; } = 0.5;

    /// <summary>Drehung 0 … 1 (1 = ganze Drehung).</summary>
    public double Rotation { get; set; }

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public VectorOrbitSettings Clone() => (VectorOrbitSettings)MemberwiseClone();

    internal void Normalize()
    {
        Shape = Enum.IsDefined(Shape) ? Shape : VectorOrbitShape.Circle;
        Size = VectorParameters.Clamp(Size, 0.0, 1.0, 0.0);
        RateHz = VectorParameters.Clamp(RateHz, 0.02, 20.0, 0.5);
        Oval = VectorParameters.Clamp(Oval, 0.0, 1.0, 0.5);
        Rotation = VectorParameters.Clamp(Rotation, 0.0, 1.0, 0.0);
    }
}

/// <summary>
/// Alle Klangparameter von AF Vector, dem Synthesizer mit der Klangkarte: Bis zu acht Quellen liegen als Orte auf einer
/// Karte, jede Note wandert auf einem Weg hindurch. Dahinter Filter, Verstärker und Effekte.
/// </summary>
public sealed partial class VectorParameters
{
    /// <summary>Plätze für Quellen.</summary>
    public const int SourceCount = 8;

    /// <summary>Höchste Unisono-Zahl.</summary>
    public const int MaximumUnison = 4;

    /// <summary>Wählbare Stimmenzahlen.</summary>
    public static IReadOnlyList<int> VoiceCounts { get; } = [8, 16, 32];

    /// <summary>Name eines eigenen Klangs (leer bei Werksklängen).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Klangs.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Die acht Plätze für Quellen. Ein neuer Klang beginnt mit vier Quellen in den Ecken.</summary>
    public VectorSourceSettings[] Sources { get; set; } = CreateSources();

    /// <summary>Verbindung benachbarter Orte.</summary>
    public VectorBlend Blend { get; set; } = VectorBlend.Merge;

    /// <summary>Schärfe 0 … 1: wie hart die Orte getrennt sind.</summary>
    public double Sharpness { get; set; } = 0.4;

    /// <summary>Tiefe 0 … 1: wie weit der Weg ausgreift (0 = alles bleibt in der Mitte).</summary>
    public double Depth { get; set; } = 1.0;

    /// <summary>Mitte links … rechts 0 … 1.</summary>
    public double CenterX { get; set; } = 0.5;

    /// <summary>Mitte oben … unten 0 … 1.</summary>
    public double CenterY { get; set; } = 0.5;

    /// <summary>Tonhöhe verschiebt den Ort waagerecht −1 … +1.</summary>
    public double KeyToX { get; set; }

    /// <summary>Anschlag verschiebt den Ort senkrecht −1 … +1 (positiv: harte Töne weiter oben).</summary>
    public double VelocityToY { get; set; }

    /// <summary>Weg.</summary>
    public VectorPathSettings Path { get; set; } = new();

    /// <summary>Umlauf.</summary>
    public VectorOrbitSettings Orbit { get; set; } = new();

    /// <summary>Stereobreite 0 … 1.</summary>
    public double Width { get; set; } = 0.5;

    /// <summary>Filter hinter der Karte.</summary>
    public WaveFilterSettings Filter { get; set; } = new() { IsEnabled = false, CutoffHz = 12_000.0, Type = WaveFilterType.Multimode };

    /// <summary>Lautstärkehüllkurve.</summary>
    public EnvelopeSettings AmplitudeEnvelope { get; set; } = new() { AttackMilliseconds = 5.0, DecayMilliseconds = 1_000.0, SustainLevel = 1.0, ReleaseMilliseconds = 300.0 };

    /// <summary>Freie Hüllkurven 1 und 2 (Quellen der Matrix).</summary>
    public EnvelopeSettings[] ModulationEnvelopes { get; set; } = CreateModulationEnvelopes();

    /// <summary>Anschlag auf die Lautstärke 0 … 1.</summary>
    public double VelocityToAmplitude { get; set; } = 0.6;

    /// <summary>Stimmenzahl (8, 16 oder 32).</summary>
    public int VoiceCount { get; set; } = 16;

    /// <summary>Unisono 1 … 4: Stimmen je Taste.</summary>
    public int Unison { get; set; } = 1;

    /// <summary>Verstimmung der Unisono-Stimmen in Cent 0 … 50.</summary>
    public double UnisonCents { get; set; } = 9.0;

    /// <summary>Verteilen 0 … 1: Unisono-Stimmen reisen an verschiedenen Orten.</summary>
    public double Scatter { get; set; } = 0.4;

    /// <summary>Spielweise: polyfon, mono oder legato.</summary>
    public PolyphonicPlayMode PlayMode { get; set; } = PolyphonicPlayMode.Poly;

    /// <summary>Glide-Zeit in ms (0 = aus).</summary>
    public double GlideMilliseconds { get; set; }

    /// <summary>Nur gebunden gespielte Noten gleiten.</summary>
    public bool IsGlideLegatoOnly { get; set; }

    /// <summary>Drift 0 … 1: Tonhöhe und Ort jeder Note schwanken leicht.</summary>
    public double Drift { get; set; } = 0.12;

    /// <summary>Tonhöhenrad in Halbtönen 0 … 24.</summary>
    public double PitchBendRange { get; set; } = 2.0;

    /// <summary>Lautstärke 0 … 1.</summary>
    public double Volume { get; set; } = 0.7;

    /// <summary>Pegelabgleich in dB −36 … +24: gleicht Werksklänge untereinander an.</summary>
    public double OutputTrimDecibels { get; set; }

    // ---- Schnellregler (Instrument-Karte, Automation) ----

    /// <summary>Tempo −1 … +1: Weg und Umlauf ¼ … 4 mal so schnell.</summary>
    public double SpeedOffset { get; set; }

    /// <summary>Helligkeit −1 … +1: verschiebt die Grenzfrequenz.</summary>
    public double BrightnessOffset { get; set; }

    /// <summary>Raum −1 … +1: mehr oder weniger Hall und Delay.</summary>
    public double SpaceOffset { get; set; }

    /// <summary>Spielfertige Daten, von <see cref="VectorSynthesizer.PrepareForPlaying"/> eingetragen (nicht gespeichert).</summary>
    [JsonIgnore]
    internal VectorRuntime? Runtime { get; set; }

    /// <summary>Vier Quellen in den Ecken, vier freie Plätze.</summary>
    public static VectorSourceSettings[] CreateSources() =>
    [
        new VectorSourceSettings { X = 0.14, Y = 0.2, TableIdentifier = "analog.basic", Position = 0.66 },
        new VectorSourceSettings { X = 0.86, Y = 0.2, TableIdentifier = "additive.glass", Position = 0.5 },
        new VectorSourceSettings { X = 0.14, Y = 0.8, TableIdentifier = "vocal.choir", Position = 0.1 },
        new VectorSourceSettings { X = 0.86, Y = 0.8, Kind = VectorSourceKind.Fm, TableIdentifier = "fm.bell", Position = 0.5 },
        .. Enumerable.Range(4, SourceCount - 4).Select(CreateFreeSource),
    ];

    /// <summary>Ein freier Platz mit brauchbaren Grundwerten.</summary>
    public static VectorSourceSettings CreateFreeSource(int index) => new()
    {
        IsEnabled = false,
        X = 0.3 + (0.4 * ((index - 4) % 2)),
        Y = index < 6 ? 0.35 : 0.65,
        TableIdentifier = index switch { 4 => "additive.flutes", 5 => "digital.ppg-3", 6 => "vocal.aeiou-female", _ => "analog.pwm" },
        Position = 0.4,
    };

    /// <summary>Freie Hüllkurven mit Grundwerten.</summary>
    public static EnvelopeSettings[] CreateModulationEnvelopes() =>
    [
        new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 400.0, SustainLevel = 0.0, ReleaseMilliseconds = 300.0 },
        new EnvelopeSettings { AttackMilliseconds = 800.0, DecayMilliseconds = 1_000.0, SustainLevel = 1.0, ReleaseMilliseconds = 600.0 },
    ];

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public VectorParameters Clone()
    {
        VectorParameters copy = (VectorParameters)MemberwiseClone();
        copy.Runtime = null;
        copy.Sources = [.. Sources.Select(source => source.Clone())];
        copy.Path = Path.Clone();
        copy.Orbit = Orbit.Clone();
        copy.Filter = Filter.Clone();
        copy.AmplitudeEnvelope = AmplitudeEnvelope.Clone();
        copy.ModulationEnvelopes = [.. ModulationEnvelopes.Select(envelope => envelope.Clone())];
        cloneModulation(copy);
        return copy;
    }

    /// <summary>Begrenzt alle Werte auf gültige Bereiche und liefert sich selbst.</summary>
    public VectorParameters Normalize()
    {
        Name ??= string.Empty;
        Category ??= string.Empty;
        VectorSourceSettings[] defaults = CreateSources();
        Sources = WaveParameters.Resize(Sources, SourceCount, index => defaults[index]);
        foreach (VectorSourceSettings source in Sources)
        {
            source.Normalize();
        }

        if (!Sources.Any(source => source.IsEnabled))
        {
            Sources[0].IsEnabled = true;
        }

        Blend = Enum.IsDefined(Blend) ? Blend : VectorBlend.Merge;
        Sharpness = Clamp(Sharpness, 0.0, 1.0, 0.4);
        Depth = Clamp(Depth, 0.0, 1.0, 1.0);
        CenterX = Clamp(CenterX, 0.0, 1.0, 0.5);
        CenterY = Clamp(CenterY, 0.0, 1.0, 0.5);
        KeyToX = Clamp(KeyToX, -1.0, 1.0, 0.0);
        VelocityToY = Clamp(VelocityToY, -1.0, 1.0, 0.0);
        (Path ??= new VectorPathSettings()).Normalize();
        (Orbit ??= new VectorOrbitSettings()).Normalize();
        Width = Clamp(Width, 0.0, 1.0, 0.5);
        (Filter ??= new WaveFilterSettings()).Normalize();
        AmplitudeEnvelope = NormalizeEnvelope(AmplitudeEnvelope);
        EnvelopeSettings[] envelopeDefaults = CreateModulationEnvelopes();
        ModulationEnvelopes = [.. WaveParameters.Resize(ModulationEnvelopes, envelopeDefaults.Length, index => envelopeDefaults[index]).Select(NormalizeEnvelope)];
        VelocityToAmplitude = Clamp(VelocityToAmplitude, 0.0, 1.0, 0.6);
        VoiceCount = VoiceCounts.MinBy(count => Math.Abs(count - VoiceCount));
        Unison = Math.Clamp(Unison, 1, MaximumUnison);
        UnisonCents = Clamp(UnisonCents, 0.0, 50.0, 9.0);
        Scatter = Clamp(Scatter, 0.0, 1.0, 0.4);
        PlayMode = Enum.IsDefined(PlayMode) ? PlayMode : PolyphonicPlayMode.Poly;
        GlideMilliseconds = Clamp(GlideMilliseconds, 0.0, 5_000.0, 0.0);
        Drift = Clamp(Drift, 0.0, 1.0, 0.12);
        PitchBendRange = Clamp(PitchBendRange, 0.0, 24.0, 2.0);
        Volume = Clamp(Volume, 0.0, 1.0, 0.7);
        OutputTrimDecibels = Clamp(OutputTrimDecibels, -36.0, 24.0, 0.0);
        SpeedOffset = Clamp(SpeedOffset, -1.0, 1.0, 0.0);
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
