using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Zeichenfläche eines LFO (AF Wave): zeigt die Form über eine Periode. Bei „Gezeichnet“ setzt ein Klick einen Punkt,
/// Ziehen verschiebt ihn, Rechtsklick entfernt ihn, das Mausrad krümmt den Abschnitt rechts davon. Ein Raster in
/// Achteln hilft beim Platzieren (Umschalttaste: frei).
/// </summary>
public sealed class ShapeEditor : FrameworkElement
{
    /// <summary>Das Modell.</summary>
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(IShapeEditor), typeof(ShapeEditor), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Punkte (zum Neuzeichnen gebunden).</summary>
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
        nameof(Points), typeof(object), typeof(ShapeEditor), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Kennung der Form (zum Neuzeichnen gebunden, z. B. die Form-Auswahl).</summary>
    public static readonly DependencyProperty SignatureProperty = DependencyProperty.Register(
        nameof(Signature), typeof(object), typeof(ShapeEditor), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Linie.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(ShapeEditor), new FrameworkPropertyMetadata(Brushes.MediumPurple, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fläche.</summary>
    public static readonly DependencyProperty BackgroundProperty = DependencyProperty.Register(
        nameof(Background), typeof(Brush), typeof(ShapeEditor), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Raster.</summary>
    public static readonly DependencyProperty GuideBrushProperty = DependencyProperty.Register(
        nameof(GuideBrush), typeof(Brush), typeof(ShapeEditor), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double Inset = 8.0;
    private const double HandleRadius = 4.5;
    private const int CurveSamples = 160;
    private int _dragIndex = -1;

    /// <summary>Das Modell.</summary>
    public IShapeEditor? Editor
    {
        get => (IShapeEditor?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    /// <summary>Punkte.</summary>
    public object? Points
    {
        get => GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    /// <summary>Kennung der Form.</summary>
    public object? Signature
    {
        get => GetValue(SignatureProperty);
        set => SetValue(SignatureProperty, value);
    }

    /// <summary>Linie.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Fläche.</summary>
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Raster.</summary>
    public Brush GuideBrush
    {
        get => (Brush)GetValue(GuideBrushProperty);
        set => SetValue(GuideBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        Rect bounds = new(0, 0, ActualWidth, ActualHeight);
        drawingContext.DrawRoundedRectangle(Background, null, bounds, 3, 3);
        if (Editor is not { } editor || ActualWidth < 4 * Inset || ActualHeight < 4 * Inset)
        {
            return;
        }

        Pen grid = new(GuideBrush, 1.0);
        grid.Freeze();
        drawingContext.PushOpacity(0.25);
        for (int line = 1; line < 8; line++)
        {
            double x = Inset + ((ActualWidth - (2 * Inset)) * line / 8.0);
            drawingContext.DrawLine(grid, new Point(x, Inset), new Point(x, ActualHeight - Inset));
        }

        double middle = ActualHeight / 2.0;
        drawingContext.DrawLine(grid, new Point(Inset, middle), new Point(ActualWidth - Inset, middle));
        drawingContext.Pop();

        StreamGeometry curve = new();
        using (StreamGeometryContext context = curve.Open())
        {
            context.BeginFigure(ToPoint(0.0, editor.ValueAt(0.0)), false, false);
            for (int sample = 1; sample <= CurveSamples; sample++)
            {
                double phase = (double)sample / CurveSamples;
                context.LineTo(ToPoint(phase, editor.ValueAt(Math.Min(phase, 0.9999))), true, false);
            }
        }

        curve.Freeze();
        Pen pen = new(Stroke, 2.0) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        drawingContext.DrawGeometry(null, pen, curve);
        if (!editor.IsEditable)
        {
            return;
        }

        foreach ((double x, double y) in editor.Points)
        {
            drawingContext.DrawEllipse(Background, new Pen(Stroke, 2.0), ToPoint(x, y), HandleRadius, HandleRadius);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Editor is not { IsEditable: true } editor)
        {
            return;
        }

        (double x, double y) = ToValue(e.GetPosition(this));
        _dragIndex = NearestPoint(e.GetPosition(this));
        if (_dragIndex < 0)
        {
            _dragIndex = editor.AddPoint(Snap(x), y);
        }

        CaptureMouse();
        InvalidateVisual();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragIndex < 0 || Editor is not { } editor)
        {
            return;
        }

        (double x, double y) = ToValue(e.GetPosition(this));
        editor.MovePoint(_dragIndex, Snap(x), y);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragIndex >= 0)
        {
            _dragIndex = -1;
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        if (Editor is not { IsEditable: true } editor)
        {
            return;
        }

        int index = NearestPoint(e.GetPosition(this));
        if (index < 0)
        {
            return;
        }

        editor.RemovePoint(index);
        InvalidateVisual();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Editor is not { IsEditable: true } editor)
        {
            return;
        }

        (double x, _) = ToValue(e.GetPosition(this));
        int segment = -1;
        IReadOnlyList<(double X, double Y)> points = editor.Points;
        for (int index = 0; index < points.Count; index++)
        {
            if (points[index].X <= x)
            {
                segment = index;
            }
        }

        editor.BendSegment(segment < 0 ? points.Count - 1 : segment, Math.Sign(e.Delta) * 0.1);
        InvalidateVisual();
        e.Handled = true;
    }

    private static double Snap(double x)
        => Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? x : Math.Round(x * 32.0) / 32.0;

    private int NearestPoint(Point position)
    {
        if (Editor is not { } editor)
        {
            return -1;
        }

        IReadOnlyList<(double X, double Y)> points = editor.Points;
        for (int index = 0; index < points.Count; index++)
        {
            if ((ToPoint(points[index].X, points[index].Y) - position).Length <= HandleRadius + 4.0)
            {
                return index;
            }
        }

        return -1;
    }

    private Point ToPoint(double phase, double value)
    {
        double width = ActualWidth - (2 * Inset);
        double height = ActualHeight - (2 * Inset);
        return new Point(Inset + (phase * width), Inset + ((1.0 - ((Math.Clamp(value, -1.0, 1.0) + 1.0) / 2.0)) * height));
    }

    private (double X, double Y) ToValue(Point point)
    {
        double width = Math.Max(1.0, ActualWidth - (2 * Inset));
        double height = Math.Max(1.0, ActualHeight - (2 * Inset));
        return (Math.Clamp((point.X - Inset) / width, 0.0, 1.0), Math.Clamp(1.0 - (2.0 * (point.Y - Inset) / height), -1.0, 1.0));
    }
}
