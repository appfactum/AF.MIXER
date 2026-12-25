using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Rondo;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zeichenfläche von AF Rondo auf WPF. Pinsel, Stifte und Texte werden eingefroren und wiederverwendet, damit ein Bild
/// kaum Speicher anfordert.
/// </summary>
internal sealed class RondoDrawingCanvas(Visual owner) : IRondoCanvas
{
    private const int MaximumCacheSize = 3_000;

    private static readonly Typeface s_normalTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface s_boldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly Dictionary<uint, SolidColorBrush> _brushes = [];
    private readonly Dictionary<(uint Color, int WidthSteps, bool IsDashed), Pen> _pens = [];
    private readonly Dictionary<uint, RadialGradientBrush> _glows = [];
    private readonly Dictionary<(string Text, int SizeSteps, uint Color, bool IsBold), FormattedText> _texts = [];
    private DrawingContext? _context;

    /// <summary>Beginnt ein Bild.</summary>
    internal void Begin(DrawingContext context) => _context = context;

    /// <summary>Beendet das Bild; zu groß gewordene Zwischenspeicher werden geleert.</summary>
    internal void End()
    {
        _context = null;
        if (_brushes.Count > MaximumCacheSize)
        {
            _brushes.Clear();
        }

        if (_pens.Count > MaximumCacheSize)
        {
            _pens.Clear();
        }

        if (_glows.Count > MaximumCacheSize)
        {
            _glows.Clear();
        }

        if (_texts.Count > 400)
        {
            _texts.Clear();
        }
    }

    /// <summary>Texte neu anlegen (anderer Bildschirm, andere Auflösung).</summary>
    internal void ForgetTexts() => _texts.Clear();

    /// <inheritdoc />
    public void Line(double fromLeft, double fromTop, double toLeft, double toTop, uint color, double width)
        => _context!.DrawLine(penFor(color, width, isDashed: false), new Point(fromLeft, fromTop), new Point(toLeft, toTop));

    /// <inheritdoc />
    public void Disc(double centerLeft, double centerTop, double radius, uint color)
        => _context!.DrawEllipse(brushFor(color), null, new Point(centerLeft, centerTop), radius, radius);

    /// <inheritdoc />
    public void Circle(double centerLeft, double centerTop, double radius, uint color, double width)
        => _context!.DrawEllipse(null, penFor(color, width, isDashed: false), new Point(centerLeft, centerTop), radius, radius);

    /// <inheritdoc />
    public void Path(ReadOnlySpan<(double Left, double Top)> points, bool isClosed, uint lineColor, double lineWidth, uint fillColor)
    {
        if (points.Length < 2)
        {
            return;
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext geometryContext = geometry.Open())
        {
            geometryContext.BeginFigure(new Point(points[0].Left, points[0].Top), fillColor != 0, isClosed);
            for (int pointIndex = 1; pointIndex < points.Length; pointIndex++)
            {
                geometryContext.LineTo(new Point(points[pointIndex].Left, points[pointIndex].Top), true, true);
            }
        }

        geometry.Freeze();
        _context!.DrawGeometry(fillColor == 0 ? null : brushFor(fillColor), penFor(lineColor, lineWidth, isDashed: false), geometry);
    }

    /// <inheritdoc />
    public void Glow(double centerLeft, double centerTop, double radius, uint color)
    {
        uint quantized = quantize(color);
        if (!_glows.TryGetValue(quantized, out RadialGradientBrush? brush))
        {
            Color inner = toColor(quantized);
            brush = new RadialGradientBrush(inner, Color.FromArgb(0, inner.R, inner.G, inner.B));
            brush.Freeze();
            _glows[quantized] = brush;
        }

        _context!.DrawEllipse(brush, null, new Point(centerLeft, centerTop), radius, radius);
    }

    /// <inheritdoc />
    public void Box(double left, double top, double width, double height, double cornerRadius, uint color)
        => _context!.DrawRoundedRectangle(brushFor(color), null, new Rect(left, top, Math.Max(0.0, width), Math.Max(0.0, height)), cornerRadius, cornerRadius);

    /// <inheritdoc />
    public void DashedBox(double left, double top, double width, double height, double cornerRadius, uint color)
        => _context!.DrawRoundedRectangle(null, penFor(color, 1.0, isDashed: true), new Rect(left, top, Math.Max(0.0, width), Math.Max(0.0, height)), cornerRadius, cornerRadius);

    /// <inheritdoc />
    public void Text(string text, double left, double top, double size, uint color, RondoTextAlignment alignment, bool isBold)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        (string, int, uint, bool) key = (text, (int)Math.Round(size * 2.0), quantize(color), isBold);
        if (!_texts.TryGetValue(key, out FormattedText? formatted))
        {
            formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, isBold ? s_boldTypeface : s_normalTypeface, Math.Max(1.0, size), brushFor(color), VisualTreeHelper.GetDpi(owner).PixelsPerDip);
            _texts[key] = formatted;
        }

        double shift = alignment switch
        {
            RondoTextAlignment.Center => formatted.Width / 2.0,
            RondoTextAlignment.End => formatted.Width,
            _ => 0.0,
        };
        _context!.DrawText(formatted, new Point(left - shift, top - (formatted.Height / 2.0)));
    }

    private SolidColorBrush brushFor(uint color)
    {
        uint quantized = quantize(color);
        if (!_brushes.TryGetValue(quantized, out SolidColorBrush? brush))
        {
            brush = new SolidColorBrush(toColor(quantized));
            brush.Freeze();
            _brushes[quantized] = brush;
        }

        return brush;
    }

    private Pen penFor(uint color, double width, bool isDashed)
    {
        (uint, int, bool) key = (quantize(color), (int)Math.Round(width * 4.0), isDashed);
        if (!_pens.TryGetValue(key, out Pen? pen))
        {
            pen = new Pen(brushFor(color), Math.Max(0.25, key.Item2 / 4.0)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            if (isDashed)
            {
                pen.DashStyle = new DashStyle([3.0, 2.5], 0.0);
                pen.DashCap = PenLineCap.Flat;
            }

            pen.Freeze();
            _pens[key] = pen;
        }

        return pen;
    }

    // Verlaufende Helligkeiten auf Stufen runden: So bleibt die Zahl verschiedener Pinsel klein.
    private static uint quantize(uint color) => (color & 0xFC000000) | 0x03000000 | (color & 0xF8F8F8) | 0x040404;

    private static Color toColor(uint color) => Color.FromArgb((byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color);
}
