using System.Windows;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Kleines Linien-Symbol für einen Effekt (Effektmenü und zusammengeklappte Karte der Geräte-Kette): zeigt mit wenigen Strichen, was der
/// Effekt tut – Kennlinie, Welle, Echos. Gezeichnet in einem Raster von 24 × 24 und auf die Größe des Elements skaliert.
/// Jedes Symbol hat einen ruhigen Teil (<see cref="Stroke"/>) und einen hervorgehobenen (<see cref="Accent"/>).
/// </summary>
public sealed class EffectGlyph : FrameworkElement
{
    private const double GridSize = 24;

    /// <summary>Kennung des Effekts (z. B. „compressor“, „reverb“, „midifx“, „arp“, „modulator“).</summary>
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(string), typeof(EffectGlyph), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der ruhigen Striche.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(EffectGlyph), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der hervorgehobenen Striche (Akzentfarbe).</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(EffectGlyph), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Dictionary<string, (Geometry Quiet, Geometry Accent)> Cache = new(StringComparer.OrdinalIgnoreCase);

    // Ruhiger Teil | hervorgehobener Teil, als Pfad im 24er-Raster.
    private static readonly Dictionary<string, (string Quiet, string Accent)> Shapes = new(StringComparer.OrdinalIgnoreCase)
    {
        // MIDI: gestapelte Noten (Akkord), eine davon versetzt.
        ["midifx"] = ("M4 17.5H13 M7 12H16", "M11 6.5H20"),
        // Humanizer: Raster, die Noten sitzen leicht daneben.
        ["humanizer"] = ("M6 4V20 M12 4V20 M18 4V20", Dot(7.6, 8) + Dot(10.6, 12.5) + Dot(19.4, 16.5)),
        // Groove: Zählzeiten, die zweite Note schwingt nach hinten.
        ["groove"] = ("M4 20H20 M4 20V17 M12 20V17 M20 20V17", "M4.5 10C7 4.5 12.5 4.5 15 10" + Dot(4.5, 12.5) + Dot(15, 12.5)),
        // Arpeggiator: Treppe nach oben.
        ["arp"] = ("M4 19H8V15H12V11H16V7", "M16 7H20" + Dot(20, 7)),
        // Modulator: Schwingung um die Mittellinie.
        ["modulator"] = ("M3 12H21", "M3 12C6 3 9 3 12 12S18 21 21 12"),
        ["eq"] = ("M3 15C6 15 7 8 10 8S14 16 17 16 19 13 21 13", Dot(10, 8) + Dot(17, 16)),
        // Kompressor: von oben und unten zusammengedrückt.
        ["compressor"] = ("M4 12H20", "M12 3V9 M9 6.3L12 9.3L15 6.3 M12 21V15 M9 17.7L12 14.7L15 17.7"),
        // Limiter: der Pegel stößt an die Decke.
        ["limiter"] = ("M12 20.5V9.5 M8 13.5L12 9.5L16 13.5", "M4 5H20"),
        // Gate: still, dann geht das Tor auf und wieder zu.
        ["gate"] = ("M2.5 18.5H7 M17 18.5H21.5", "M7 18.5V6H17V18.5"),
        // Multiband: Tiefen, Mitten und Höhen als Berge, die sich überschneiden.
        ["multiband"] = ("M2.5 19.5C2.5 9 9.5 9 9.5 19.5 M14.5 19.5C14.5 9 21.5 9 21.5 19.5", "M7.5 19.5C7.5 0.5 16.5 0.5 16.5 19.5"),
        // De-Esser: ein S, das leiser wird.
        ["deesser"] = ("M13 7.8C12.3 5.2 5 4.8 5 8.7C5 12.8 13.5 11 13.5 15.4C13.5 19.4 5 19.2 4.3 16", "M18.5 6V17.5 M16 15L18.5 17.5L21 15"),
        // Sättigung: eine Röhre mit glühendem Draht.
        ["saturation"] = ("M7 19.5V9A5 5 0 0 1 17 9V19.5 M4.5 19.5H19.5", "M10.3 16V10.2A1.7 1.7 0 0 1 13.7 10.2V16"),
        ["filter"] = ("M3 20H21", "M3 9H11C15 9 16 11 18 19"),
        // Overdrive: weich abgeflachte Welle.
        ["overdrive"] = ("M3 12H21", "M3 12C5 6 5.5 6 7 6H9C10.5 6 11 6 12 12S13.5 18 15 18H17C18.5 18 19 18 21 12"),
        // Distortion: der Blitz im Signalweg.
        ["distortion"] = ("M2.5 12H5 M19 12H21.5", "M13.5 3L6.5 13.3H11.3L10.3 21L17.5 10.5H12.6Z"),
        // Verstärker: Gehäuse mit Bedienleiste, die beiden Lautsprecher hervorgehoben.
        ["amp"] = ("M2.5 5H21.5V19.5H2.5Z M2.5 9H21.5", Dot(7.6, 14.2, 2.7) + Dot(16.4, 14.2, 2.7)),
        // Vocoder: ein Mikrofon spricht durch die Bänder.
        ["vocoder"] = ("M3 10.5V13.5 M6 7.5V16.5 M18 7.5V16.5 M21 10.5V13.5", "M9.8 6.2A2.2 2.2 0 0 1 14.2 6.2V11.8A2.2 2.2 0 0 1 9.8 11.8Z M12 14V20 M9 20H15"),
        // Wah: das Pedal, die Trittfläche hervorgehoben.
        ["wah"] = ("M4.5 20H19.5 M12 20V14.5", "M3.2 14.8L19.6 6.8L20.8 9.6L4.4 17.6Z"),
        // Pump: Auf jedem Schlag fällt die Lautstärke und kommt zurück.
        ["pump"] = ("M3 21H21", "M3.5 5V17.5C6 8 8.5 5.5 12 5.5V17.5C14.5 8 17 5.5 20.5 5.5"),
        ["reverb"] = ("M11 6.5A7.5 7.5 0 0 1 11 17.5 M15 3.5A12 12 0 0 1 15 20.5", Dot(4.5, 12) + "M7.5 9.5A4 4 0 0 1 7.5 14.5"),
        // Faltungshall: Blick in einen echten Raum.
        ["convolution"] = ("M3 4H21V20H3Z M3 4L8.5 9 M21 4L15.5 9 M3 20L8.5 15 M21 20L15.5 15", "M8.5 9H15.5V15H8.5Z"),
        ["delay"] = ("M10 9V19 M14.5 12.5V19 M19 15.5V19", "M5 5V19"),
        ["chorus"] = ("M3 9.5C6 3.5 9 3.5 12 9.5S18 15.5 21 9.5", "M3 14.5C6 8.5 9 8.5 12 14.5S18 20.5 21 14.5"),
        ["phaser"] = ("M3 4.5H21", "M3 8C5 8 5 19 7 19S9 8 12 8 15 19 17 19 19 8 21 8"),
        ["tremolo"] = ("M4 9.5V14.5 M12 9.5V14.5 M20 9.5V14.5", "M8 5V19 M16 5V19"),
        // Stimmgerät: eine schwingende Stimmgabel.
        ["tuner"] = ("M4 5V10 M20 5V10", "M8 3V9.5A4 4 0 0 0 16 9.5V3 M12 13.5V21"),
        ["buildup"] = ("M3 20H21", "M3 19C11 19 17 14 20.5 5 M16.5 5H20.5V9"),
        // Plugin: ein Stecker.
        ["plugin"] = ("M9.3 9V3.5 M14.7 9V3.5 M12 17V21", "M6.5 9H17.5V11.5A5.5 5.5 0 0 1 6.5 11.5Z"),
        // Ausgangs-Analyse: Spektrum-Balken über einer Grundlinie.
        ["analyzer"] = ("M3 20H21", "M6 20V13 M10 20V7 M14 20V10 M18 20V15"),
        // Instrument: Klaviatur – Rahmen und weiße Tasten ruhig, die schwarzen Tasten hervorgehoben.
        ["keyboard"] = ("M3.5 6H20.5V18H3.5Z M9.2 13V18 M14.8 13V18", "M7.7 6V13H10.7V6 M13.3 6V13H16.3V6"),
    };

    static EffectGlyph()
    {
        IsHitTestVisibleProperty.OverrideMetadata(typeof(EffectGlyph), new FrameworkPropertyMetadata(false));
    }

    /// <summary>Kennung des Effekts.</summary>
    public string? Kind
    {
        get => (string?)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <summary>Farbe der ruhigen Striche.</summary>
    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Farbe der hervorgehobenen Striche.</summary>
    public Brush? Accent
    {
        get => (Brush?)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(
        double.IsInfinity(availableSize.Width) ? GridSize : availableSize.Width,
        double.IsInfinity(availableSize.Height) ? GridSize : availableSize.Height);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var side = Math.Min(ActualWidth, ActualHeight);
        if (side <= 0)
        {
            return;
        }

        var (quiet, accent) = Resolve(Kind);
        var scale = side / GridSize;
        drawingContext.PushTransform(new TranslateTransform((ActualWidth - side) / 2, (ActualHeight - side) / 2));
        drawingContext.PushTransform(new ScaleTransform(scale, scale));

        // Strichstärke bleibt am Bildschirm gleich (1,5 px), egal wie groß das Symbol ist.
        var thickness = 1.5 / scale;
        if (Stroke is { } stroke)
        {
            drawingContext.DrawGeometry(null, MakePen(stroke, thickness), quiet);
        }

        if (Accent is { } accentBrush)
        {
            drawingContext.DrawGeometry(null, MakePen(accentBrush, thickness), accent);
        }

        drawingContext.Pop();
        drawingContext.Pop();
    }

    private static Pen MakePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        if (brush.IsFrozen)
        {
            pen.Freeze();
        }

        return pen;
    }

    private static (Geometry Quiet, Geometry Accent) Resolve(string? kind)
    {
        var key = kind is not null && Shapes.ContainsKey(kind) ? kind : string.Empty;
        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        // Unbekannter Effekt: eine Leitung mit Punkt.
        var (quietPath, accentPath) = key.Length == 0 ? ("M4 12H9 M15 12H20", Dot(12, 12, 2.5)) : Shapes[key];
        var quiet = Geometry.Parse(quietPath);
        var accent = Geometry.Parse(accentPath);
        quiet.Freeze();
        accent.Freeze();
        return Cache[key] = (quiet, accent);
    }

    // Kleiner Kreis als Pfad (wird nur umrandet; bei diesem Radius wirkt er wie ein Punkt).
    private static string Dot(double x, double y, double radius = 1.2) => FormattableString.Invariant(
        $" M{x - radius} {y}A{radius} {radius} 0 1 0 {x + radius} {y}A{radius} {radius} 0 1 0 {x - radius} {y}Z");
}
