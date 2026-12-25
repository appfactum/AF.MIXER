namespace AF.Mixer.ViewModels.Rondo;

/// <summary>Ausrichtung eines Textes um seine Stelle.</summary>
public enum RondoTextAlignment
{
    /// <summary>Beginnt an der Stelle.</summary>
    Start,

    /// <summary>Mittig.</summary>
    Center,

    /// <summary>Endet an der Stelle.</summary>
    End,
}

/// <summary>
/// Zeichenfläche der Bühne, ohne WPF: Die Zeichner lassen sich so ohne Fenster prüfen. Farben sind ARGB, alle Maße
/// geräteunabhängige Pixel.
/// </summary>
public interface IRondoCanvas
{
    /// <summary>Linie mit runden Enden.</summary>
    void Line(double fromLeft, double fromTop, double toLeft, double toTop, uint color, double width);

    /// <summary>Gefüllter Kreis.</summary>
    void Disc(double centerLeft, double centerTop, double radius, uint color);

    /// <summary>Kreislinie.</summary>
    void Circle(double centerLeft, double centerTop, double radius, uint color, double width);

    /// <summary>Linienzug oder Fläche.</summary>
    void Path(ReadOnlySpan<(double Left, double Top)> points, bool isClosed, uint lineColor, double lineWidth, uint fillColor);

    /// <summary>Weicher Schein, außen durchsichtig.</summary>
    void Glow(double centerLeft, double centerTop, double radius, uint color);

    /// <summary>Gefülltes Rechteck mit runden Ecken.</summary>
    void Box(double left, double top, double width, double height, double cornerRadius, uint color);

    /// <summary>Gestrichelter Umriss mit runden Ecken.</summary>
    void DashedBox(double left, double top, double width, double height, double cornerRadius, uint color);

    /// <summary>Text; <paramref name="top"/> ist seine senkrechte Mitte.</summary>
    void Text(string text, double left, double top, double size, uint color, RondoTextAlignment alignment, bool isBold);
}
