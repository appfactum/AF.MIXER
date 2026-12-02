using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zeichnet das Bild eines Moduls (<see cref="ModuleVisualViewModel"/>): eine Linie mit Fläche und Griff (Wellenform,
/// Frequenzgang, Hüllkurve, LFO-Form) oder Balken (Pegel, Stimmen). Klein in der Signalweg-Leiste, groß im
/// Detailfeld mit Raster. Neu gezeichnet wird, sobald sich <see cref="Version"/> ändert.
/// </summary>
public sealed class ModuleVisualView : FrameworkElement
{
    /// <summary>Bild.</summary>
    public static readonly DependencyProperty VisualProperty = DependencyProperty.Register(
        nameof(Visual), typeof(ModuleVisualViewModel), typeof(ModuleVisualView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Zähler der Neuberechnungen (an <c>Visual.Version</c> binden).</summary>
    public static readonly DependencyProperty VersionProperty = DependencyProperty.Register(
        nameof(Version), typeof(int), typeof(ModuleVisualView), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe von Linie und Balken.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(ModuleVisualView), new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Fläche (wird durchscheinend gezeichnet).</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(ModuleVisualView), new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Griffs.</summary>
    public static readonly DependencyProperty MarkerBrushProperty = DependencyProperty.Register(
        nameof(MarkerBrush), typeof(Brush), typeof(ModuleVisualView), new FrameworkPropertyMetadata(Brushes.RoyalBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Rings um den Griff (Fläche dahinter, damit er sich abhebt).</summary>
    public static readonly DependencyProperty RingBrushProperty = DependencyProperty.Register(
        nameof(RingBrush), typeof(Brush), typeof(ModuleVisualView), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe von Raster und Mittellinie.</summary>
    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(ModuleVisualView), new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Raster zeigen (Detailfeld).</summary>
    public static readonly DependencyProperty ShowsGridProperty = DependencyProperty.Register(
        nameof(ShowsGrid), typeof(bool), typeof(ModuleVisualView), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Strichstärke.</summary>
    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(ModuleVisualView), new FrameworkPropertyMetadata(1.5, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Bild.</summary>
    public ModuleVisualViewModel? Visual
    {
        get => (ModuleVisualViewModel?)GetValue(VisualProperty);
        set => SetValue(VisualProperty, value);
    }

    /// <summary>Zähler der Neuberechnungen.</summary>
    public int Version
    {
        get => (int)GetValue(VersionProperty);
        set => SetValue(VersionProperty, value);
    }

    /// <summary>Farbe von Linie und Balken.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Farbe der Fläche.</summary>
    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Farbe des Griffs.</summary>
    public Brush MarkerBrush
    {
        get => (Brush)GetValue(MarkerBrushProperty);
        set => SetValue(MarkerBrushProperty, value);
    }

    /// <summary>Farbe des Rings um den Griff.</summary>
    public Brush RingBrush
    {
        get => (Brush)GetValue(RingBrushProperty);
        set => SetValue(RingBrushProperty, value);
    }

    /// <summary>Farbe von Raster und Mittellinie.</summary>
    public Brush GridBrush
    {
        get => (Brush)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    /// <summary>Raster zeigen.</summary>
    public bool ShowsGrid
    {
        get => (bool)GetValue(ShowsGridProperty);
        set => SetValue(ShowsGridProperty, value);
    }

    /// <summary>Strichstärke.</summary>
    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        ModuleVisualViewModel? visual = Visual;
        if (visual is null || width < 4.0 || height < 4.0)
        {
            return;
        }

        // Unsichtbare Fläche, damit Klicks und Tooltips auch zwischen den Linien ankommen.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));
        double inset = Math.Max(2.0, StrokeThickness);
        Rect area = new(inset, inset, width - (2.0 * inset), height - (2.0 * inset));
        Pen gridPen = new(GridBrush, 1.0);
        gridPen.Freeze();
        if (ShowsGrid)
        {
            for (int column = 1; column < 4; column++)
            {
                double x = Math.Round(area.Left + (area.Width * column / 4.0)) + 0.5;
                drawingContext.DrawLine(gridPen, new Point(x, area.Top), new Point(x, area.Bottom));
            }

            for (int row = 1; row < 3; row++)
            {
                double y = Math.Round(area.Top + (area.Height * row / 3.0)) + 0.5;
                drawingContext.DrawLine(gridPen, new Point(area.Left, y), new Point(area.Right, y));
            }
        }

        switch (visual.Kind)
        {
            case ModuleVisualKind.Line:
                DrawLine(drawingContext, visual, area, gridPen);
                break;
            case ModuleVisualKind.Bars:
                DrawBars(drawingContext, visual, area);
                break;
            case ModuleVisualKind.Stems:
                DrawStems(drawingContext, visual, area);
                break;
            default:
                break;
        }
    }

    private static Point ToScreen(VisualPoint point, Rect area)
        => new(area.Left + (Math.Clamp(point.X, 0.0, 1.0) * area.Width), area.Bottom - (Math.Clamp(point.Y, 0.0, 1.0) * area.Height));

    private void DrawLine(DrawingContext drawingContext, ModuleVisualViewModel visual, Rect area, Pen gridPen)
    {
        IReadOnlyList<VisualPoint> points = visual.Points;
        if (visual.HasCenterLine)
        {
            double middle = Math.Round(area.Top + (area.Height / 2.0)) + 0.5;
            drawingContext.DrawLine(gridPen, new Point(area.Left, middle), new Point(area.Right, middle));
        }

        if (points.Count < 2)
        {
            return;
        }

        if (visual.FillsArea)
        {
            StreamGeometry surface = new();
            using (StreamGeometryContext context = surface.Open())
            {
                context.BeginFigure(new Point(ToScreen(points[0], area).X, area.Bottom), true, true);
                foreach (VisualPoint point in points)
                {
                    context.LineTo(ToScreen(point, area), false, false);
                }

                context.LineTo(new Point(ToScreen(points[^1], area).X, area.Bottom), false, false);
            }

            surface.Freeze();
            Brush fill = Fill.CloneCurrentValue();
            fill.Opacity = 0.18;
            fill.Freeze();
            drawingContext.DrawGeometry(fill, null, surface);
        }

        StreamGeometry line = new();
        using (StreamGeometryContext context = line.Open())
        {
            context.BeginFigure(ToScreen(points[0], area), false, false);
            for (int index = 1; index < points.Count; index++)
            {
                context.LineTo(ToScreen(points[index], area), true, true);
            }
        }

        line.Freeze();
        Pen pen = new(Stroke, StrokeThickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        drawingContext.DrawGeometry(null, pen, line);

        if (visual.HasMarker)
        {
            double radius = area.Height > 80.0 ? 7.0 : 3.5;
            Pen ring = new(RingBrush, area.Height > 80.0 ? 2.0 : 1.0);
            ring.Freeze();
            drawingContext.DrawEllipse(MarkerBrush, ring, ToScreen(visual.Marker, area), radius, radius);
        }
    }

    private void DrawBars(DrawingContext drawingContext, ModuleVisualViewModel visual, Rect area)
    {
        IReadOnlyList<double> bars = visual.Bars;
        if (bars.Count == 0)
        {
            return;
        }

        double slot = area.Width / bars.Count;
        double barWidth = Math.Max(2.0, Math.Min(slot * 0.55, 18.0));
        Brush track = GridBrush;
        for (int index = 0; index < bars.Count; index++)
        {
            double left = area.Left + (slot * index) + ((slot - barWidth) / 2.0);
            drawingContext.DrawRoundedRectangle(track, null, new Rect(left, area.Top, barWidth, area.Height), 1.5, 1.5);
            double barHeight = Math.Max(1.0, bars[index] * area.Height);
            drawingContext.DrawRoundedRectangle(index == visual.HighlightedBar ? MarkerBrush : Stroke, null, new Rect(left, area.Bottom - barHeight, barWidth, barHeight), 1.5, 1.5);
        }
    }

    // Striche mit Kopf: jede Welle eines Stapels an ihrem Platz, die mittlere (am Griff) hervorgehoben.
    private void DrawStems(DrawingContext drawingContext, ModuleVisualViewModel visual, Rect area)
    {
        double thickness = Math.Max(1.2, StrokeThickness);
        double head = thickness * 1.3;
        Pen pen = new(Stroke, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        Pen markerPen = new(MarkerBrush, thickness + 0.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        markerPen.Freeze();
        double baseline = area.Bottom - 1.0;
        foreach (VisualPoint stem in visual.Points)
        {
            bool isMarked = visual.HasMarker && stem == visual.Marker;
            double x = area.Left + (Math.Clamp(stem.X, 0.0, 1.0) * area.Width);
            double top = baseline - (Math.Clamp(stem.Y, 0.0, 1.0) * (area.Height - head - 2.0));
            drawingContext.DrawLine(isMarked ? markerPen : pen, new Point(x, baseline), new Point(x, top));
            if (head >= 2.0)
            {
                drawingContext.DrawEllipse(isMarked ? MarkerBrush : Stroke, null, new Point(x, top), head, head);
            }
        }
    }
}
