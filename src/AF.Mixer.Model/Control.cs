namespace AF.Mixer.Model;

/// <summary>Quelle einer MIDI-Zuweisung.</summary>
public enum MidiMappingSource
{
    /// <summary>Regler (Control Change) mit Nummer.</summary>
    ControlChange,

    /// <summary>Taste (Note) mit Nummer.</summary>
    Note,

    /// <summary>Tonhöhenrad (14 Bit).</summary>
    PitchBend,
}

/// <summary>Wie ein MIDI-Wert auf das Ziel wirkt.</summary>
public enum MidiMappingMode
{
    /// <summary>Reglerstellung = Wert (springt sofort).</summary>
    Absolute,

    /// <summary>Wie absolut, greift aber erst, wenn der Regler den aktuellen Wert erreicht („Abholen“, kein Sprung).</summary>
    Pickup,

    /// <summary>Endlos-Drehregler: jede Raste verschiebt den Wert ein Stück (Zweierkomplement oder Vorzeichenbit).</summary>
    Relative,

    /// <summary>Taste schaltet um (Stumm, Solo, Ein/Aus); das Loslassen zählt nicht.</summary>
    Toggle,

    /// <summary>Taste löst einen Befehl aus (Start, Stopp, Rückgängig …).</summary>
    Trigger,
}

/// <summary>
/// Eine MIDI-Zuweisung („MIDI-Learn“): ein Regler oder eine Taste eines Controllers steuert einen Wert in AF.MIXER –
/// Lautstärke, Panorama, Send, Effektparameter, Stumm/Solo/Aufnahme einer Spur oder einen Befehl. Gehört zum Projekt.
/// </summary>
public sealed class MidiMappingDefinition
{
    /// <summary>Ziel-Kanal für Befehle.</summary>
    public const string CommandChannel = "command";

    /// <summary>Ziel Stumm.</summary>
    public const string MuteTarget = "mute";

    /// <summary>Ziel Solo.</summary>
    public const string SoloTarget = "solo";

    /// <summary>Ziel Aufnahmebereitschaft.</summary>
    public const string ArmTarget = "arm";

    /// <summary>Gerät (leer = jedes Gerät).</summary>
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>MIDI-Kanal 0 … 15 (−1 = jeder Kanal).</summary>
    public int Channel { get; set; } = -1;

    /// <summary>Art der Quelle.</summary>
    public MidiMappingSource Source { get; set; }

    /// <summary>Regler- bzw. Notennummer 0 … 127.</summary>
    public int Number { get; set; }

    /// <summary>Kanal des Ziels („track:…“, „bus:…“, „return:0“, „master“) oder <see cref="CommandChannel"/>.</summary>
    public string ChannelKey { get; set; } = string.Empty;

    /// <summary>Ziel („volume“, „pan“, „send:0“, „fx:…“, „mute“, „solo“, „arm“) bzw. Kennung des Befehls.</summary>
    public string TargetKey { get; set; } = string.Empty;

    /// <summary>Wirkung.</summary>
    public MidiMappingMode Mode { get; set; }

    /// <summary>True für Zuweisungen auf Befehle.</summary>
    public bool IsCommand => ChannelKey == CommandChannel;

    /// <summary>Kopie.</summary>
    public MidiMappingDefinition Clone() => (MidiMappingDefinition)MemberwiseClone();
}
