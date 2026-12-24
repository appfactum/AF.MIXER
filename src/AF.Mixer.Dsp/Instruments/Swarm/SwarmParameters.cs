using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Swarm;

/// <summary>Klangquelle einer Schicht von AF Schwarm.</summary>
public enum SwarmSource
{
    /// <summary>Sägezahn-Synthesizer.</summary>
    Synth,

    /// <summary>Streicher.</summary>
    Strings,

    /// <summary>Chor mit langsam wandernden Vokalen.</summary>
    Choir,

    /// <summary>Blech.</summary>
    Brass,

    /// <summary>Orgel.</summary>
    Organ,

    /// <summary>Glas.</summary>
    Glass,

    /// <summary>Rechteck mit wandernder Pulsbreite.</summary>
    Pulse,

    /// <summary>Glocken.</summary>
    Bells,

    /// <summary>Metall (Frequenzmodulation).</summary>
    Metal,

    /// <summary>Synchronisierte Säge (scharf, schreiend).</summary>
    Sync,
}

/// <summary>Flugweise der Stimmen zu ihrem Zielton.</summary>
public enum SwarmFlightWay
{
    /// <summary>Alle Stimmen gleiten fast gemeinsam.</summary>
    Glide,

    /// <summary>Von unten nach oben, eine Stimme nach der anderen.</summary>
    Wave,

    /// <summary>Die Stimmen stieben auseinander und sammeln sich am Ziel.</summary>
    Scatter,
}

/// <summary>Woher die Stimmen kommen, wenn vorher nichts klingt.</summary>
public enum SwarmEntry
{
    /// <summary>Sofort auf dem Akkord.</summary>
    Chord,

    /// <summary>Aus einem dichten Schwarm in der Mitte: der erste Akkord entsteht im Flug.</summary>
    Swarm,
}

/// <summary>Akkordhilfe: macht aus jeder Taste einen Akkord.</summary>
public enum SwarmChordHelper
{
    /// <summary>Aus: es klingt, was gespielt wird.</summary>
    Off,

    /// <summary>Grundton und Quinte.</summary>
    Power,

    /// <summary>Dur.</summary>
    Major,

    /// <summary>Moll.</summary>
    Minor,

    /// <summary>Vorhalt (Quarte statt Terz).</summary>
    Suspended,

    /// <summary>Moll mit kleiner Septime.</summary>
    MinorSeventh,

    /// <summary>Dur mit großer Septime und None.</summary>
    MajorNinth,
}

/// <summary>Eine der drei Schichten (Tief, Mitte, Hoch).</summary>
public sealed class SwarmLayerSettings
{
    /// <summary>Klangquelle.</summary>
    public SwarmSource Source { get; set; }

    /// <summary>Pegel 0 … 1.</summary>
    public double Level { get; set; } = 0.8;

    /// <summary>Oktavlage −1 … +1.</summary>
    public int Octave { get; set; }

    /// <summary>Kopie.</summary>
    public SwarmLayerSettings Clone() => (SwarmLayerSettings)MemberwiseClone();
}

/// <summary>
/// Klang von AF Schwarm: drei Schichten aus zusammen 64 Stimmen, sechs Hauptregler (Spannung, Größe, Licht, Puls, Druck, Stimmen),
/// der Flug von Akkord zu Akkord und der Magnet, der den Schwarm an eine Stelle zieht.
/// </summary>
public sealed class SwarmParameters
{
    /// <summary>Zahl der Schichten.</summary>
    public const int LayerCount = 3;

    /// <summary>Zahl der Schritte im Muster der mittleren Schicht (Sechzehntel eines 4/4-Takts).</summary>
    public const int PatternLength = 16;

    /// <summary>Kürzeste Flugzeit in Schlägen (praktisch sofort).</summary>
    public const double MinimumFlightBeats = 0.0625;

    /// <summary>Längste Flugzeit in Schlägen (vier Takte).</summary>
    public const double MaximumFlightBeats = 16.0;

    /// <summary>Name eines eigenen Klangs.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Schichten: Tief, Mitte, Hoch.</summary>
    public SwarmLayerSettings[] Layers { get; set; } =
    [
        new() { Source = SwarmSource.Synth, Level = 0.8 },
        new() { Source = SwarmSource.Synth, Level = 0.8 },
        new() { Source = SwarmSource.Strings, Level = 0.6 },
    ];

    /// <summary>Spannung 0 … 1: vom reinen Akkord zum Chaos.</summary>
    public double Tension { get; set; }

    /// <summary>Größe 0 … 1: vom engen Kern zum weiten Raum.</summary>
    public double Size { get; set; } = 0.85;

    /// <summary>Licht 0 … 1: von dunkel zu gleißend.</summary>
    public double Light { get; set; } = 0.62;

    /// <summary>Puls 0 … 1: von der Fläche zum Rhythmus im Takt.</summary>
    public double Pulse { get; set; }

    /// <summary>Druck 0 … 1: von sauber zu brachial.</summary>
    public double Drive { get; set; } = 0.2;

    /// <summary>Zahl der klingenden Stimmen: 3 (je Schicht eine) … 64.</summary>
    public int Voices { get; set; } = SwarmSynthesizer.VoiceCount;

    /// <summary>Flugzeit in Schlägen.</summary>
    public double FlightBeats { get; set; } = 2.0;

    /// <summary>Flugweise.</summary>
    public SwarmFlightWay Way { get; set; } = SwarmFlightWay.Glide;

    /// <summary>Beginn nach Stille.</summary>
    public SwarmEntry Entry { get; set; } = SwarmEntry.Chord;

    /// <summary>Akkordhilfe.</summary>
    public SwarmChordHelper ChordHelper { get; set; } = SwarmChordHelper.Off;

    /// <summary>Einschlag bei der Ankunft 0 … 1.</summary>
    public double Impact { get; set; } = 0.5;

    /// <summary>Luftrauschen 0 … 1.</summary>
    public double Air { get; set; } = 0.4;

    /// <summary>Hallanteil 0 … 1.</summary>
    public double Reverb { get; set; } = 0.45;

    /// <summary>Nachhallzeit in Sekunden (0,5 … 15).</summary>
    public double ReverbSeconds { get; set; } = 5.5;

    /// <summary>Echo der hohen Schicht im Takt 0 … 1.</summary>
    public double Echo { get; set; } = 0.35;

    /// <summary>Muster der mittleren Schicht: Bit 0 = erstes Sechzehntel des Takts.</summary>
    public int Pattern { get; set; } = 0b0001_0001_0001_0001;

    /// <summary>Einschwingzeit in ms.</summary>
    public double AttackMilliseconds { get; set; } = 120.0;

    /// <summary>Ausklang in ms (bis −60 dB).</summary>
    public double ReleaseMilliseconds { get; set; } = 2_500.0;

    /// <summary>Kraft des Magneten 0 … 1.</summary>
    public double Pull { get; set; }

    /// <summary>Tonhöhe des Magneten (MIDI-Note 24 … 96).</summary>
    public double PullPitch { get; set; } = 60.0;

    /// <summary>Stereoposition des Magneten −1 … +1.</summary>
    public double PullPan { get; set; }

    /// <summary>Lautstärke 0 … 1.</summary>
    public double Volume { get; set; } = 0.8;

    /// <summary>Pegelabgleich in dB (Werksklänge sind aufeinander abgestimmt).</summary>
    public double OutputTrimDecibels { get; set; }

    /// <summary>Wellentabellen der Schichten, von <see cref="SwarmSynthesizer.PrepareForPlaying"/> eingetragen.</summary>
    [JsonIgnore]
    internal Wavetable[]? PreparedTables { get; set; }

    /// <summary>True, wenn die mittlere Schicht im Schritt (0 … 15) spielt.</summary>
    public bool IsPatternStepOn(int stepIndex) => ((Pattern >> (stepIndex & (PatternLength - 1))) & 1) != 0;

    /// <summary>Unabhängige Kopie.</summary>
    public SwarmParameters Clone()
    {
        SwarmParameters clone = (SwarmParameters)MemberwiseClone();
        clone.Layers = [.. Layers.Select(layer => layer.Clone())];
        clone.PreparedTables = null;
        return clone;
    }

    /// <summary>Begrenzt alle Werte auf gültige Bereiche und liefert sich selbst.</summary>
    public SwarmParameters Normalize()
    {
        SwarmLayerSettings[] defaults = new SwarmParameters().Layers;
        SwarmLayerSettings[] stored = Layers ?? [];
        SwarmLayerSettings[] layers = new SwarmLayerSettings[LayerCount];
        for (int layerIndex = 0; layerIndex < LayerCount; layerIndex++)
        {
            SwarmLayerSettings layer = layerIndex < stored.Length && stored[layerIndex] is { } present ? present : defaults[layerIndex];
            layer.Source = Enum.IsDefined(layer.Source) ? layer.Source : SwarmSource.Synth;
            layer.Level = clamp(layer.Level, 0.0, 1.0, 0.8);
            layer.Octave = Math.Clamp(layer.Octave, -1, 1);
            layers[layerIndex] = layer;
        }

        Layers = layers;
        Name ??= string.Empty;
        Tension = clamp(Tension, 0.0, 1.0, 0.0);
        Size = clamp(Size, 0.0, 1.0, 0.85);
        Light = clamp(Light, 0.0, 1.0, 0.62);
        Pulse = clamp(Pulse, 0.0, 1.0, 0.0);
        Drive = clamp(Drive, 0.0, 1.0, 0.2);
        Voices = Math.Clamp(Voices, LayerCount, SwarmSynthesizer.VoiceCount);
        FlightBeats = clamp(FlightBeats, MinimumFlightBeats, MaximumFlightBeats, 2.0);
        Way = Enum.IsDefined(Way) ? Way : SwarmFlightWay.Glide;
        Entry = Enum.IsDefined(Entry) ? Entry : SwarmEntry.Chord;
        ChordHelper = Enum.IsDefined(ChordHelper) ? ChordHelper : SwarmChordHelper.Off;
        Impact = clamp(Impact, 0.0, 1.0, 0.5);
        Air = clamp(Air, 0.0, 1.0, 0.4);
        Reverb = clamp(Reverb, 0.0, 1.0, 0.45);
        ReverbSeconds = clamp(ReverbSeconds, 0.5, 15.0, 5.5);
        Echo = clamp(Echo, 0.0, 1.0, 0.35);
        Pattern &= 0xFFFF;
        AttackMilliseconds = clamp(AttackMilliseconds, 1.0, 10_000.0, 120.0);
        ReleaseMilliseconds = clamp(ReleaseMilliseconds, 10.0, 20_000.0, 2_500.0);
        Pull = clamp(Pull, 0.0, 1.0, 0.0);
        PullPitch = clamp(PullPitch, 24.0, 96.0, 60.0);
        PullPan = clamp(PullPan, -1.0, 1.0, 0.0);
        Volume = clamp(Volume, 0.0, 1.0, 0.8);
        OutputTrimDecibels = clamp(OutputTrimDecibels, -24.0, 24.0, 0.0);
        return this;
    }

    private static double clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
}
