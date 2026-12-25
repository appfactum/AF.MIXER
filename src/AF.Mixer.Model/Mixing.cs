namespace AF.Mixer.Model;

/// <summary>Automationsmodus einer Spur (Lesen, Touch, Latch, Schreiben, Trim).</summary>
public enum AutomationMode
{
    /// <summary>Spielt die Kurve ab; Regler folgen ihr.</summary>
    Read,

    /// <summary>Schreibt nur, solange der Regler bewegt wird, dann zurück zur Kurve.</summary>
    Touch,

    /// <summary>Schreibt ab der ersten Bewegung bis zum Stopp den letzten Wert weiter.</summary>
    Latch,

    /// <summary>Überschreibt während der Wiedergabe immer mit dem aktuellen Reglerwert.</summary>
    Write,

    /// <summary>Verschiebt die ganze Kurve relativ (Reglerbewegung = Versatz).</summary>
    Trim,
}

/// <summary>Form des Abschnitts nach einem Punkt.</summary>
public enum AutomationCurveShape
{
    /// <summary>Gerade Linie zum nächsten Punkt.</summary>
    Linear,

    /// <summary>Gebogene Linie (Spannung −1 … +1).</summary>
    Curve,

    /// <summary>Wert halten, Sprung beim nächsten Punkt.</summary>
    Hold,
}

/// <summary>Ein Punkt einer Automationskurve.</summary>
public sealed class AutomationPoint
{
    /// <summary>Position in Schlägen (Song).</summary>
    public double Beat { get; set; }

    /// <summary>Wert in der Einheit des Ziels (dB, Panorama, Parameterwert).</summary>
    public double Value { get; set; }

    /// <summary>Form bis zum nächsten Punkt.</summary>
    public AutomationCurveShape Shape { get; set; }

    /// <summary>Spannung der Kurve (−1 … +1; nur <see cref="AutomationCurveShape.Curve"/>).</summary>
    public double Tension { get; set; }

    /// <summary>Kopie.</summary>
    public AutomationPoint Clone() => new() { Beat = Beat, Value = Value, Shape = Shape, Tension = Tension };
}

/// <summary>
/// Automationsspur eines Kanals. Ziel als Schlüssel relativ zum Kanal: „volume“, „pan“, „send:{Busindex}“,
/// „fx:{Effekt-ID}:{Parameter}“.
/// </summary>
public sealed class AutomationLaneDefinition
{
    /// <summary>Ziel.</summary>
    public string TargetKey { get; set; } = "volume";

    /// <summary>Punkte, nach Position sortiert.</summary>
    public List<AutomationPoint> Points { get; set; } = [];

    /// <summary>Modus.</summary>
    public AutomationMode Mode { get; set; } = AutomationMode.Read;

    /// <summary>In der Automation-Ansicht sichtbar.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>Versatz im Trim-Modus in der Einheit des Ziels.</summary>
    public double TrimOffset { get; set; }

    /// <summary>Tiefe Kopie.</summary>
    public AutomationLaneDefinition Clone() => new()
    {
        TargetKey = TargetKey,
        Points = [.. Points.Select(point => point.Clone())],
        Mode = Mode,
        IsVisible = IsVisible,
        TrimOffset = TrimOffset,
    };
}

/// <summary>Form eines LFO.</summary>
public enum ModulatorShape
{
    /// <summary>Sinus.</summary>
    Sine,

    /// <summary>Dreieck.</summary>
    Triangle,

    /// <summary>Sägezahn (steigend).</summary>
    Saw,

    /// <summary>Rechteck.</summary>
    Square,

    /// <summary>Zufall (Sample &amp; Hold).</summary>
    Random,
}

/// <summary>Modulator (LFO) eines Kanals, der einen Parameter periodisch bewegt.</summary>
public sealed class ModulatorDefinition
{
    /// <summary>Kennung.</summary>
    public Guid Identifier { get; set; } = Guid.NewGuid();

    /// <summary>Ein.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Form.</summary>
    public ModulatorShape Shape { get; set; }

    /// <summary>Tempo synchron (sonst <see cref="RateHertz"/>).</summary>
    public bool IsSynced { get; set; } = true;

    /// <summary>Periode in Schlägen (synchron).</summary>
    public double PeriodBeats { get; set; } = 4.0;

    /// <summary>Frequenz in Hz (frei).</summary>
    public double RateHertz { get; set; } = 1.0;

    /// <summary>Name („LFO 1“).</summary>
    public string Name { get; set; } = "LFO 1";

    /// <summary>Ziele mit eigener Tiefe.</summary>
    public List<ModulatorTarget> Targets { get; set; } = [];

    /// <summary>Kopie.</summary>
    public ModulatorDefinition Clone() => new()
    {
        Identifier = Identifier,
        IsEnabled = IsEnabled,
        Shape = Shape,
        IsSynced = IsSynced,
        PeriodBeats = PeriodBeats,
        RateHertz = RateHertz,
        Name = Name,
        Targets = [.. Targets.Select(target => target.Clone())],
    };
}

/// <summary>Ziel eines Modulators.</summary>
public sealed class ModulatorTarget
{
    /// <summary>Ziel (Schlüssel wie bei der Automation).</summary>
    public string TargetKey { get; set; } = string.Empty;

    /// <summary>Tiefe 0 … 1 (Anteil des Wertebereichs, ± um den Grundwert).</summary>
    public double Depth { get; set; } = 0.25;

    /// <summary>Kopie.</summary>
    public ModulatorTarget Clone() => new() { TargetKey = TargetKey, Depth = Depth };
}

/// <summary>Gruppenbus (Subgruppe): Spuren werden hierhin statt in den Master geleitet.</summary>
public sealed class GroupBusDefinition
{
    /// <summary>Kennung.</summary>
    public Guid Identifier { get; set; } = Guid.NewGuid();

    /// <summary>Name.</summary>
    public string Name { get; set; } = "Bus";

    /// <summary>Farbe.</summary>
    public string ColorToken { get; set; } = "track-grey";

    /// <summary>Lautstärke in dB.</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Panorama.</summary>
    public double Pan { get; set; }

    /// <summary>Stumm.</summary>
    public bool IsMuted { get; set; }

    /// <summary>Effekte.</summary>
    public List<EffectDefinition> Effects { get; set; } = [];

    /// <summary>Ziel: anderer Gruppenbus (Kennung) oder <see cref="Guid.Empty"/> für den Master.</summary>
    public Guid OutputBusIdentifier { get; set; }

    /// <summary>Im Arrangement zugeklappt (die enthaltenen Spuren sind ausgeblendet).</summary>
    public bool IsCollapsedInArrangement { get; set; }

    /// <summary>Automation.</summary>
    public List<AutomationLaneDefinition> AutomationLanes { get; set; } = [];
}

/// <summary>
/// VCA-Gruppe: Ihr Fader verschiebt die Lautstärke aller zugeordneten Spuren um denselben Betrag (in dB), ihr Stumm
/// schaltet sie gemeinsam stumm. Anders als ein Gruppenbus werden die Signale nicht summiert – Sends und eigene
/// Ausgänge der Spuren bleiben, wie sie sind.
/// </summary>
public sealed class VcaGroupDefinition
{
    /// <summary>Kennung.</summary>
    public Guid Identifier { get; set; } = Guid.NewGuid();

    /// <summary>Name.</summary>
    public string Name { get; set; } = "VCA";

    /// <summary>Farbe.</summary>
    public string ColorToken { get; set; } = "track-grey";

    /// <summary>Verschiebung in dB (−∞ bis +12).</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Alle Spuren der Gruppe stumm.</summary>
    public bool IsMuted { get; set; }
}

/// <summary>Lage eines Knotens in der Routing-Ansicht.</summary>
public sealed class RoutingNodePosition
{
    /// <summary>Kennung des Knotens („track:{Guid}“, „bus:{Guid}“, „return:{Index}“, „master“ …).</summary>
    public string NodeKey { get; set; } = string.Empty;

    /// <summary>X in Pixeln.</summary>
    public double X { get; set; }

    /// <summary>Y in Pixeln.</summary>
    public double Y { get; set; }
}

/// <summary>Filter des Sidechain-Signals (z. B. nur die Kick).</summary>
public enum SidechainFilter
{
    /// <summary>Ganzes Signal.</summary>
    None,

    /// <summary>Nur Tiefen (unter 150 Hz, Kick).</summary>
    LowPass,

    /// <summary>Nur Höhen (über 2 kHz, Hi-Hat, Zischlaute).</summary>
    HighPass,
}

/// <summary>Schlüssel der Kanäle und Ziele für Automation, Modulation und die Routing-Ansicht.</summary>
public static class RoutingKeys
{
    /// <summary>Master.</summary>
    public const string Master = "master";

    /// <summary>Metronom.</summary>
    public const string Metronome = "metronome";

    /// <summary>Ziel Lautstärke.</summary>
    public const string Volume = "volume";

    /// <summary>Ziel Panorama.</summary>
    public const string Pan = "pan";

    /// <summary>Kanal einer Spur.</summary>
    public static string Track(Guid trackIdentifier) => $"track:{trackIdentifier:N}";

    /// <summary>Kanal eines Gruppenbusses.</summary>
    public static string GroupBus(Guid busIdentifier) => $"bus:{busIdentifier:N}";

    /// <summary>Kanal eines Return-Busses.</summary>
    public static string ReturnBus(int busIndex) => $"return:{busIndex}";

    /// <summary>Eingang (Audio-Interface, MIDI) in der Routing-Ansicht.</summary>
    public static string Input(string inputName) => $"input:{inputName}";

    /// <summary>Ziel Send zu einem Return-Bus.</summary>
    public static string Send(int busIndex) => $"send:{busIndex}";

    /// <summary>Ziel Effektparameter.</summary>
    public static string EffectParameter(Guid effectIdentifier, string parameterIdentifier) => $"fx:{effectIdentifier:N}:{parameterIdentifier}";

    /// <summary>Ziel Schnellregler des Instruments („inst:cutoff“).</summary>
    public static string InstrumentMacro(string macroIdentifier) => $"inst:{macroIdentifier}";

    /// <summary>Zerlegt ein Instrument-Ziel.</summary>
    public static bool TryParseInstrumentMacro(string targetKey, out string macroIdentifier)
    {
        macroIdentifier = targetKey is not null && targetKey.StartsWith("inst:", StringComparison.Ordinal) ? targetKey[5..] : string.Empty;
        return macroIdentifier.Length > 0;
    }

    /// <summary>Ziel „großer Regler von AF Rondo“ („rondo:Density“); gilt für alle Rondo-Clips der Spur.</summary>
    public static string RondoMacro(RondoMacro macro) => $"rondo:{macro}";

    /// <summary>Zerlegt ein Rondo-Ziel.</summary>
    public static bool TryParseRondoMacro(string targetKey, out RondoMacro macro)
    {
        macro = default;
        return targetKey is not null && targetKey.StartsWith("rondo:", StringComparison.Ordinal) && Enum.TryParse(targetKey.AsSpan(6), out macro) && Enum.IsDefined(macro);
    }

    /// <summary>Zerlegt ein Send-Ziel.</summary>
    public static bool TryParseSend(string targetKey, out int busIndex)
    {
        busIndex = -1;
        return targetKey is not null
            && targetKey.StartsWith("send:", StringComparison.Ordinal)
            && int.TryParse(targetKey.AsSpan(5), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out busIndex);
    }

    /// <summary>Zerlegt ein Effektparameter-Ziel.</summary>
    public static bool TryParseEffectParameter(string targetKey, out Guid effectIdentifier, out string parameterIdentifier)
    {
        effectIdentifier = Guid.Empty;
        parameterIdentifier = string.Empty;
        if (targetKey is null || !targetKey.StartsWith("fx:", StringComparison.Ordinal))
        {
            return false;
        }

        string[] parts = targetKey.Split(':', 3);
        if (parts.Length != 3 || !Guid.TryParseExact(parts[1], "N", out effectIdentifier))
        {
            return false;
        }

        parameterIdentifier = parts[2];
        return parameterIdentifier.Length > 0;
    }
}

/// <summary>
/// Kopfhörer-Mix (Cue) für Musiker beim Aufnehmen: geht auf ein zweites Ausgangspaar (z. B. „Kopfhörer 3/4“), wahlweise
/// als Kopie des Masters oder als eigene Mischung (Anteil je Spur, vor dem Fader), optional mit Metronom nur dort.
/// </summary>
public sealed class CueMixDefinition
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Erster Kanal des Ausgangspaars (0-basiert; 2 = Ausgang 3/4).</summary>
    public int FirstOutputChannel { get; set; } = 2;

    /// <summary>True = wie der Master; false = eigene Mischung.</summary>
    public bool FollowsMaster { get; set; } = true;

    /// <summary>Lautstärke des Kopfhörer-Mix in dB.</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Metronom im Kopfhörer.</summary>
    public bool IncludesMetronome { get; set; } = true;

    /// <summary>Metronom nur im Kopfhörer (nicht im Master).</summary>
    public bool IsMetronomeOnlyInCue { get; set; }
}
