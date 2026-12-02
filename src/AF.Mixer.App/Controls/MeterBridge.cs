using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Pegelfenster neben dem Fader (Design „Atelier“): ein dunkles, eingelassenes Fenster – in beiden Designs dunkel – mit
/// zwei LED-Ketten (links, rechts), kurz gehaltener Spitze und einem Übersteuerungs-Segment oben.
/// Die Pegel kommen als gleichmäßige Stelle 0 … 1 (<see cref="MeterScale"/>) und werden wie am Pult verteilt
/// (<see cref="FaderLaw.MeterPositionFromDisplay"/>): grün bis −12 dBFS, gelb bis 0, darüber rot.
/// Ohne eigene Zahlen: die Skala steht bereits links am Fader – so bleibt das Fenster schmal.
/// </summary>
public sealed class MeterBridge : FrameworkElement
{
    /// <summary>Pegel links, 0 bis 1.</summary>
    public static readonly DependencyProperty LeftProperty = RegisterDouble(nameof(Left), 0.0);

    /// <summary>Pegel rechts, 0 bis 1.</summary>
    public static readonly DependencyProperty RightProperty = RegisterDouble(nameof(Right), 0.0);

    /// <summary>Gehaltene Spitze, 0 bis 1 (0 = keine).</summary>
    public static readonly DependencyProperty PeakProperty = RegisterDouble(nameof(Peak), 0.0);

    /// <summary>Übersteuert: das Segment ganz oben leuchtet rot.</summary>
    public static readonly DependencyProperty IsClippedProperty = DependencyProperty.Register(
        nameof(IsClipped), typeof(bool), typeof(MeterBridge), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Kleine Bauform für die Detailansicht (schmal, ohne Zahlen).</summary>
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(MeterBridge), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Breite Ketten (Summe).</summary>
    public static readonly DependencyProperty IsWideProperty = DependencyProperty.Register(
        nameof(IsWide), typeof(bool), typeof(MeterBridge), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fläche des Fensters.</summary>
    public static readonly DependencyProperty WindowBrushProperty = RegisterBrush(nameof(WindowBrush), Brushes.Black);

    /// <summary>Segment im sicheren Bereich.</summary>
    public static readonly DependencyProperty SafeBrushProperty = RegisterBrush(nameof(SafeBrush), Brushes.LimeGreen);

    /// <summary>Segment im heißen Bereich.</summary>
    public static readonly DependencyProperty HotBrushProperty = RegisterBrush(nameof(HotBrush), Brushes.Gold);

    /// <summary>Segment über 0 dBFS und Übersteuerungs-Segment.</summary>
    public static readonly DependencyProperty ClipBrushProperty = RegisterBrush(nameof(ClipBrush), Brushes.Red);

    /// <summary>Unbeleuchtetes Segment.</summary>
    public static readonly DependencyProperty OffBrushProperty = RegisterBrush(nameof(OffBrush), Brushes.DimGray);

    private const double SegmentLength = 3.0;
    private const double SegmentPitch = 4.0;
    private static readonly Pen EdgePen = CreateEdgePen(Color.FromArgb(0xCC, 0, 0, 0));
    private static readonly Pen LightEdgePen = CreateEdgePen(Color.FromArgb(0x59, 0x3C, 0x32, 0x1E));

    /// <summary>Erzeugt das Pegelfenster; es sieht in beiden Designs die Farben der Displays.</summary>
    public MeterBridge()
    {
        DisplayScope.Apply(this);
        SetResourceReference(WindowBrushProperty, "Brush.Display.Deep");
        SetResourceReference(SafeBrushProperty, "Brush.Meter.Safe");
        SetResourceReference(HotBrushProperty, "Brush.Meter.Hot");
        SetResourceReference(ClipBrushProperty, "Brush.Meter.Clip");
        SetResourceReference(OffBrushProperty, "Brush.Meter.Off");
        IsHitTestVisible = true;
    }

    /// <summary>Pegel links.</summary>
    public double Left { get => (double)GetValue(LeftProperty); set => SetValue(LeftProperty, value); }

    /// <summary>Pegel rechts.</summary>
    public double Right { get => (double)GetValue(RightProperty); set => SetValue(RightProperty, value); }

    /// <summary>Gehaltene Spitze.</summary>
    public double Peak { get => (double)GetValue(PeakProperty); set => SetValue(PeakProperty, value); }

    /// <summary>Übersteuert.</summary>
    public bool IsClipped { get => (bool)GetValue(IsClippedProperty); set => SetValue(IsClippedProperty, value); }

    /// <summary>Kleine Bauform.</summary>
    public bool IsCompact { get => (bool)GetValue(IsCompactProperty); set => SetValue(IsCompactProperty, value); }

    /// <summary>Breite Ketten.</summary>
    public bool IsWide { get => (bool)GetValue(IsWideProperty); set => SetValue(IsWideProperty, value); }

    /// <summary>Fläche des Fensters.</summary>
    public Brush WindowBrush { get => (Brush)GetValue(WindowBrushProperty); set => SetValue(WindowBrushProperty, value); }

    /// <summary>Segment im sicheren Bereich.</summary>
    public Brush SafeBrush { get => (Brush)GetValue(SafeBrushProperty); set => SetValue(SafeBrushProperty, value); }

    /// <summary>Segment im heißen Bereich.</summary>
    public Brush HotBrush { get => (Brush)GetValue(HotBrushProperty); set => SetValue(HotBrushProperty, value); }

    /// <summary>Segment über 0 dBFS.</summary>
    public Brush ClipBrush { get => (Brush)GetValue(ClipBrushProperty); set => SetValue(ClipBrushProperty, value); }

    /// <summary>Unbeleuchtetes Segment.</summary>
    public Brush OffBrush { get => (Brush)GetValue(OffBrushProperty); set => SetValue(OffBrushProperty, value); }

    private double ColumnWidth => IsCompact ? 5.0 : IsWide ? 10.0 : 7.0;

    private double Inset => IsCompact ? 3.0 : 4.0;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double height = double.IsInfinity(availableSize.Height) ? 220.0 : availableSize.Height;
        return new Size((Inset * 2.0) + (ColumnWidth * 2.0) + 2.0, height);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 8.0 || height < 24.0)
        {
            return;
        }

        drawingContext.DrawRoundedRectangle(WindowBrush, null, new Rect(0, 0, width, height), 3, 3);
        drawingContext.DrawRoundedRectangle(null, DisplayScope.IsLight ? LightEdgePen : EdgePen, new Rect(0.5, 0.5, width - 1.0, height - 1.0), 3, 3);

        double inset = Inset;
        double column = ColumnWidth;
        double clipHeight = IsCompact ? 4.0 : 5.0;
        double meterTop = inset + clipHeight + 3.0;
        double meterBottom = height - inset;
        double meterHeight = meterBottom - meterTop;
        int count = Math.Max(1, (int)(meterHeight / SegmentPitch));
        Brush clipOff = DimmedClip();
        double hotStart = FaderLaw.MeterPositionOf(-12.0);
        double clipStart = FaderLaw.MeterPositionOf(0.0);
        double peak = Peak > 0.001 ? FaderLaw.MeterPositionFromDisplay(Peak) : -1.0;
        int peakSegment = peak > 0.0 ? Math.Min(count - 1, (int)(peak * count)) : -1;

        for (int channel = 0; channel < 2; channel++)
        {
            double x = inset + (channel * (column + 2.0));
            double level = FaderLaw.MeterPositionFromDisplay(channel == 0 ? Left : Right);
            drawingContext.DrawRoundedRectangle(IsClipped ? ClipBrush : clipOff, null, new Rect(x, inset, column, clipHeight), 1, 1);
            for (int segment = 0; segment < count; segment++)
            {
                double position = (segment + 0.5) / count;
                bool isLit = position <= level || segment == peakSegment;
                Brush brush = !isLit ? OffBrush : position >= clipStart ? ClipBrush : position >= hotStart ? HotBrush : SafeBrush;
                drawingContext.DrawRoundedRectangle(brush, null, new Rect(x, meterBottom - ((segment + 1) * SegmentPitch) + (SegmentPitch - SegmentLength), column, SegmentLength), 0.8, 0.8);
            }
        }
    }

    private static DependencyProperty RegisterDouble(string name, double fallback) => DependencyProperty.Register(
        name, typeof(double), typeof(MeterBridge), new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty RegisterBrush(string name, Brush fallback) => DependencyProperty.Register(
        name, typeof(Brush), typeof(MeterBridge), new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));

    private static Pen CreateEdgePen(Color color)
    {
        Pen pen = new(new SolidColorBrush(color), 1.0);
        pen.Freeze();
        return pen;
    }

    // Unbeleuchtetes Übersteuerungs-Segment: die Warnfarbe, stark abgedunkelt.
    private Brush DimmedClip()
    {
        if (ClipBrush is SolidColorBrush solid)
        {
            Color color = solid.Color;
            // Dunkles Fenster: die Warnfarbe stark abgedunkelt. Helles Fenster („Papier“): stark aufgehellt.
            SolidColorBrush dimmed = DisplayScope.IsLight
                ? new(Color.FromRgb((byte)(255 - ((255 - color.R) * 0.22)), (byte)(255 - ((255 - color.G) * 0.22)), (byte)(255 - ((255 - color.B) * 0.22))))
                : new(Color.FromRgb((byte)(color.R * 0.26), (byte)(color.G * 0.26), (byte)(color.B * 0.26)));
            dimmed.Freeze();
            return dimmed;
        }

        return OffBrush;
    }
}
