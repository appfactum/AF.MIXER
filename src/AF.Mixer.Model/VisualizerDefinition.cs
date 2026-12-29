namespace AF.Mixer.Model;

/// <summary>Einstellungen des Visualizers; gehören zum Song und werden mit dem Projekt gespeichert.</summary>
public sealed class VisualizerDefinition
{
    /// <summary>Kennung des Stils („keys“, „city“ …); unbekannte zeigen den ersten Stil.</summary>
    public string StyleIdentifier { get; set; } = "keys";

    /// <summary>Kennung der Farbwelt; leer = Farben des Stils.</summary>
    public string PaletteIdentifier { get; set; } = string.Empty;

    /// <summary>Stärke der Ausschläge (0,4 … 1,6; 1 = normal).</summary>
    public double Strength { get; set; } = 1.0;

    /// <summary>Texteinblendung.</summary>
    public VisualizerTextDefinition Text { get; set; } = new();
}

/// <summary>Texteinblendung im Visualizer: Titel, Interpret, Album und eine freie Zeile.</summary>
public sealed class VisualizerTextDefinition
{
    /// <summary>True: Der Text wird eingeblendet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Titel; null = Name des Songs, leer = keiner.</summary>
    public string? Title { get; set; }

    /// <summary>Interpret.</summary>
    public string Artist { get; set; } = string.Empty;

    /// <summary>Album.</summary>
    public string Album { get; set; } = string.Empty;

    /// <summary>Freie Zeile, z. B. eine Adresse im Netz.</summary>
    public string Extra { get; set; } = string.Empty;

    /// <summary>Kennung der Animation („rise“, „wipe“, „type“, „beat“, „fly“, „neon“).</summary>
    public string Animation { get; set; } = "rise";

    /// <summary>Kennung der Schrift („modern“, „poster“, „elegant“, „neon“, „pixel“, „hand“).</summary>
    public string Font { get; set; } = "modern";

    /// <summary>Kennung der Lage („bottom“, „center“, „top“).</summary>
    public string Place { get; set; } = "bottom";

    /// <summary>Wann der Text zu sehen ist („start“, „startEnd“, „always“).</summary>
    public string Moment { get; set; } = "start";

    /// <summary>Farbe des Titels: 0 … 4 = Farben der Farbwelt, sonst Weiß.</summary>
    public int ColorIndex { get; set; } = -1;

    /// <summary>True: dunkle Fläche hinter dem Text.</summary>
    public bool HasPanel { get; set; }
}
