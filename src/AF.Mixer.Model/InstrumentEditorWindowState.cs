namespace AF.Mixer.Model;

/// <summary>Wo die eigene Oberfläche eines Instrument-Plugins erscheint.</summary>
public enum PluginEditorPlacement
{
    /// <summary>Eigenes Fenster, rechts am Instrument-Fenster angedockt (bewegt sich mit).</summary>
    Docked,

    /// <summary>Eigenes, frei verschiebbares Fenster.</summary>
    Separate,

    /// <summary>Im Instrument-Fenster eingebettet.</summary>
    Embedded,
}

/// <summary>
/// Zustand des Instrument-Fensters einer Spur. Wird mit dem Projekt gespeichert, damit offene Fenster
/// beim Laden an derselben Stelle wieder erscheinen. Lage und Größe in geräteunabhängigen Pixeln.
/// </summary>
public sealed class InstrumentEditorWindowState
{
    /// <summary>Standardbreite.</summary>
    public const double DefaultWidth = 880.0;

    /// <summary>Standardhöhe.</summary>
    public const double DefaultHeight = 560.0;

    /// <summary>Frühere Standardbreite des FM-Editors (acht Operator-Streifen); erkennt Fenster, die nie in der Größe verändert wurden.</summary>
    public const double FmDefaultWidth = 1240.0;

    /// <summary>Frühere Standardhöhe des FM-Editors.</summary>
    public const double FmDefaultHeight = 820.0;

    /// <summary>Standardbreite der kompakten Oberfläche des FM-Synth (elf Felder, Seite mindestens 1320 px breit).</summary>
    public const double FmCompactDefaultWidth = 1380.0;

    /// <summary>Standardhöhe der kompakten Oberfläche des FM-Synth.</summary>
    public const double FmCompactDefaultHeight = 860.0;

    /// <summary>Standardbreite des AF-Mono-Editors (Signalweg und Pad).</summary>
    public const double MonoDefaultWidth = 1320.0;

    /// <summary>Standardhöhe des AF-Mono-Editors.</summary>
    public const double MonoDefaultHeight = 860.0;

    /// <summary>Standardbreite der kompakten Oberfläche von AF Poly und AF Wave (Signalweg, Detailfeld, Pad und Modulationsleiste).</summary>
    public const double PolyDefaultWidth = 1280.0;

    /// <summary>Standardhöhe der kompakten Oberfläche von AF Poly und AF Wave.</summary>
    public const double PolyDefaultHeight = 860.0;

    /// <summary>Standardbreite für AF.Rack (Browser und eine Reihe zu 104 HP).</summary>
    public const double RackDefaultWidth = 1500.0;

    /// <summary>Standardhöhe für AF.Rack (zwei Reihen, Kopfleiste und Tastatur).</summary>
    public const double RackDefaultHeight = 940.0;

    /// <summary>Standardbreite für AF Schwarm (Welten, Bühne und Regler nebeneinander).</summary>
    public const double SwarmDefaultWidth = 1320.0;

    /// <summary>Standardhöhe für AF Schwarm.</summary>
    public const double SwarmDefaultHeight = 900.0;

    /// <summary>Standardbreite für AF Materia (Signalweg mit neun Karten).</summary>
    public const double MateriaDefaultWidth = 1440.0;

    /// <summary>Standardhöhe für AF Materia (Signalweg, Bühne, Detailfeld und Modulationsleiste).</summary>
    public const double MateriaDefaultHeight = 1040.0;

    /// <summary>Standardbreite für AF Vector (Signalweg mit neun Karten).</summary>
    public const double VectorDefaultWidth = 1480.0;

    /// <summary>Standardhöhe für AF Vector (Signalweg, Klangkarte, Detailfeld und Modulationsleiste).</summary>
    public const double VectorDefaultHeight = 1100.0;

    /// <summary>Standardbreite für AF Nebula (Signalweg mit neun Karten).</summary>
    public const double NebulaDefaultWidth = 1480.0;

    /// <summary>Standardhöhe für AF Nebula (Signalweg, Aufnahme mit Körnern, Detailfeld und Modulationsleiste).</summary>
    public const double NebulaDefaultHeight = 1100.0;

    /// <summary>Standardbreite für AF Prisma (Signalweg mit neun Karten).</summary>
    public const double PrismaDefaultWidth = 1480.0;

    /// <summary>Standardhöhe für AF Prisma (Signalweg, Prisma mit Spektrum, Detailfeld und Modulationsleiste).</summary>
    public const double PrismaDefaultHeight = 1100.0;

    /// <summary>Kleinste Breite.</summary>
    public const double MinimumWidth = 520.0;

    /// <summary>Kleinste Höhe.</summary>
    public const double MinimumHeight = 360.0;

    /// <summary>Fenster ist offen.</summary>
    public bool IsOpen { get; set; }

    /// <summary>Linker Rand; null = noch nie geöffnet (mittig über dem Hauptfenster).</summary>
    public double? Left { get; set; }

    /// <summary>Oberer Rand; null = noch nie geöffnet.</summary>
    public double? Top { get; set; }

    /// <summary>Breite.</summary>
    public double Width { get; set; } = DefaultWidth;

    /// <summary>Höhe.</summary>
    public double Height { get; set; } = DefaultHeight;

    /// <summary>Platz der Plugin-Oberfläche (nur Instrument-Plugins).</summary>
    public PluginEditorPlacement PluginEditorPlacement { get; set; } = PluginEditorPlacement.Docked;

    /// <summary>Übernimmt Lage und Größe (Werte außerhalb des Sinnvollen werden begrenzt).</summary>
    public void Remember(double left, double top, double width, double height)
    {
        if (double.IsFinite(left) && double.IsFinite(top))
        {
            Left = Math.Round(left);
            Top = Math.Round(top);
        }

        if (double.IsFinite(width) && double.IsFinite(height))
        {
            Width = Math.Round(Math.Max(MinimumWidth, width));
            Height = Math.Round(Math.Max(MinimumHeight, height));
        }
    }
}
