namespace AF.Mixer.ViewModels.Settings;

/// <summary>Lage und Größe eines Kastens in einem frei angeordneten Reiter eines Instrument-Fensters (in Pixeln).</summary>
public sealed class EditorLayoutItem
{
    /// <summary>Kennung des Kastens im Reiter.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Linker Rand.</summary>
    public double X { get; set; }

    /// <summary>Oberer Rand.</summary>
    public double Y { get; set; }

    /// <summary>Breite.</summary>
    public double Width { get; set; }

    /// <summary>Höhe.</summary>
    public double Height { get; set; }
}
