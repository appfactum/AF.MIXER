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
}
