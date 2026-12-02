using System.Windows;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Ring um einen Drehregler, der den Bereich einer Modulation zeigt (AF Wave, AF Poly): ein Bogen vom eingestellten
/// Wert bis Wert + Stärke auf demselben 270°-Weg wie der Regler, in der Farbe der Quelle. Hervorgehoben dicker. Beim
/// Spielen wandert ein Punkt mit hellem Rand dorthin, wo der Regler gerade klingt (Automation und Modulation), mit
/// einer feinen Spur vom eingestellten Wert aus.
/// </summary>
public sealed class ModulationRing : FrameworkElement
{
    /// <summary>Reglerstellung 0 … 1.</summary>
    public static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        nameof(Position), typeof(double), typeof(ModulationRing), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Stärke −1 … +1 (Anteil des Reglerwegs).</summary>
    public static readonly DependencyProperty AmountProperty = DependencyProperty.Register(
        nameof(Amount), typeof(double), typeof(ModulationRing), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(ModulationRing), new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hervorgehoben (die gewählte Quelle moduliert diesen Regler).</summary>
    public static readonly DependencyProperty IsHighlightedProperty = DependencyProperty.Register(
        nameof(IsHighlighted), typeof(bool), typeof(ModulationRing), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Stellung, die gerade klingt (0 … 1); NaN = keine Bewegung.</summary>
    public static readonly DependencyProperty LivePositionProperty = DependencyProperty.Register(
        nameof(LivePosition), typeof(double), typeof(ModulationRing), new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Rand des wandernden Punkts (Fläche dahinter, damit er sich vom Ring abhebt).</summary>
    public static readonly DependencyProperty LiveOutlineProperty = DependencyProperty.Register(
        nameof(LiveOutline), typeof(Brush), typeof(ModulationRing), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double StartAngle = -135.0;
    private const double SweepAngle = 270.0;

    /// <summary>Erzeugt den Ring (lässt Mausereignisse zum Regler durch).</summary>
    public ModulationRing()
    {
        IsHitTestVisible = false;
    }

    /// <summary>Reglerstellung.</summary>
    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    /// <summary>Stärke.</summary>
    public double Amount
    {
        get => (double)GetValue(AmountProperty);
        set => SetValue(AmountProperty, value);
    }

    /// <summary>Farbe.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Hervorgehoben.</summary>
    public bool IsHighlighted
    {
        get => (bool)GetValue(IsHighlightedProperty);
        set => SetValue(IsHighlightedProperty, value);
    }

    /// <summary>Stellung, die gerade klingt; NaN ohne Bewegung.</summary>
    public double LivePosition
    {
        get => (double)GetValue(LivePositionProperty);
        set => SetValue(LivePositionProperty, value);
    }

    /// <summary>Rand des wandernden Punkts.</summary>
    public Brush LiveOutline
    {
        get => (Brush)GetValue(LiveOutlineProperty);
        set => SetValue(LiveOutlineProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double thickness = IsHighlighted ? 4.0 : 2.5;
        double radius = (Math.Min(ActualWidth, ActualHeight) / 2.0) - (thickness / 2.0);
        if (radius <= 2.0)
        {
            return;
        }

        Point center = new(ActualWidth / 2.0, ActualHeight / 2.0);
        double from = Math.Clamp(Position, 0.0, 1.0);
        double to = Math.Clamp(Position + Amount, 0.0, 1.0);
        if (Math.Abs(Amount) >= 0.005 && Math.Abs(to - from) >= 0.002)
        {
            drawingContext.PushOpacity(IsHighlighted ? 1.0 : 0.85);
            DrawArc(drawingContext, center, radius, from, to, thickness);
            drawingContext.Pop();

            // Ende der Modulation als Punkt.
            drawingContext.DrawEllipse(Stroke, null, PointAt(center, radius, to), thickness * 0.9, thickness * 0.9);
        }

        if (!double.IsFinite(LivePosition))
        {
            return;
        }

        // Klingende Stellung: feine Spur vom eingestellten Wert, darauf der Punkt mit hellem Rand.
        double live = Math.Clamp(LivePosition, 0.0, 1.0);
        if (Math.Abs(live - from) >= 0.002)
        {
            drawingContext.PushOpacity(0.55);
            DrawArc(drawingContext, center, radius, from, live, Math.Max(1.5, thickness * 0.6));
            drawingContext.Pop();
        }

        Pen outline = new(LiveOutline, 1.5);
        outline.Freeze();
        drawingContext.DrawEllipse(Stroke, outline, PointAt(center, radius, live), thickness * 1.25, thickness * 1.25);
    }

    private void DrawArc(DrawingContext drawingContext, Point center, double radius, double from, double to, double thickness)
    {
        StreamGeometry arc = new();
        using (StreamGeometryContext context = arc.Open())
        {
            double first = Math.Min(from, to);
            double last = Math.Max(from, to);
            context.BeginFigure(PointAt(center, radius, first), false, false);
            context.ArcTo(PointAt(center, radius, last), new Size(radius, radius), 0.0, (last - first) * SweepAngle > 180.0, SweepDirection.Clockwise, true, false);
        }

        arc.Freeze();
        Pen pen = new(Stroke, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        drawingContext.DrawGeometry(null, pen, arc);
    }

    private static Point PointAt(Point center, double radius, double position)
    {
        double angle = (StartAngle + (position * SweepAngle)) * Math.PI / 180.0;
        return new Point(center.X + (radius * Math.Sin(angle)), center.Y - (radius * Math.Cos(angle)));
    }
}
