using System.Windows;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Kleines Linien-Symbol für einen Effekt (zusammengeklappte Karte der Geräte-Kette): zeigt mit wenigen Strichen, was der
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

    // Achsen eines kleinen Diagramms (Dynamik-Effekte).
    private const string Axes = "M4 4V20H20";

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
        ["compressor"] = (Axes, "M4 20L12 12L20 9"),
        ["limiter"] = (Axes, "M4 20L13 11H20"),
        ["gate"] = (Axes, "M4 20H10V13L20 5"),
        ["multiband"] = ("M9 4V20 M15 4V20", "M3.5 14H6.5 M10.5 9H13.5 M17.5 12H20.5"),
        ["deesser"] = ("M3 12C5 6 7 6 9 12S13 18 15 12", "M16 8.5L17.5 15.5L19 8.5L20.5 15.5"),
        ["saturation"] = ("M3 12H21", "M3 12C5 6 5.5 6 7 6H9C10.5 6 11 6 12 12S13.5 18 15 18H17C18.5 18 19 18 21 12"),
        ["filter"] = ("M3 20H21", "M3 9H11C15 9 16 11 18 19"),
        // Overdrive: weich abgerundete Kuppen; Distortion: abgeschnittene, eckige Kuppen.
        ["overdrive"] = ("M3 12H21", "M3 12C4.5 5.5 7.5 5.5 9 12S13.5 18.5 15 12 19.5 5.5 21 12"),
        ["distortion"] = ("M3 12H21", "M3 12L4.5 6H9.5L11 12L12.5 18H17.5L19 12L21 6"),
        // Verstärker: Gehäuse mit Lautsprecher, die Membran hervorgehoben.
        ["amp"] = ("M4 5H20V19H4Z M4 8H20", "M12 11.5A3.5 3.5 0 1 1 11.99 11.5" + Dot(12, 15)),
        // Wah: Pedal mit Resonanzspitze darüber.
        ["wah"] = ("M4 19L19 15", "M3 11C8 11 9 4 11 4S14 11 21 11"),
        ["pump"] = ("M3 20H21", "M3 18C4 9 6 6 9 6 M9 18C10 9 12 6 15 6 M15 18C16 9 18 6 21 6"),
        ["reverb"] = ("M11 6.5A7.5 7.5 0 0 1 11 17.5 M15 3.5A12 12 0 0 1 15 20.5", Dot(4.5, 12) + "M7.5 9.5A4 4 0 0 1 7.5 14.5"),
        ["convolution"] = ("M4 20V9.5L12 4L20 9.5V20Z", "M10 16.5A3 3 0 0 1 14 16.5 M8 13.5A6 6 0 0 1 16 13.5"),
        ["delay"] = ("M10 9V19 M14.5 12.5V19 M19 15.5V19", "M5 5V19"),
        ["chorus"] = ("M3 9.5C6 3.5 9 3.5 12 9.5S18 15.5 21 9.5", "M3 14.5C6 8.5 9 8.5 12 14.5S18 20.5 21 14.5"),
        ["phaser"] = ("M3 4.5H21", "M3 8C5 8 5 19 7 19S9 8 12 8 15 19 17 19 19 8 21 8"),
        ["tremolo"] = ("M4 9.5V14.5 M12 9.5V14.5 M20 9.5V14.5", "M8 5V19 M16 5V19"),
        ["tuner"] = ("M4 18A8 8 0 0 1 20 18 M12 6V8", "M12 18L15.5 9" + Dot(12, 18)),
        ["buildup"] = ("M3 20H21", "M3 19C11 19 17 14 20.5 5 M16.5 5H20.5V9"),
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
