using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Einfüge-Marke beim Ziehen (Spuren umordnen): eine kräftige Linie in der Akzentfarbe mit weichem Schein und einem
/// Punkt am Anfang – sie zeigt die Stelle, an die das Gezogene fällt. Waagerecht zwischen Zeilen, senkrecht zwischen
/// Kanalzügen. Nimmt keine Maus an.
/// </summary>
public sealed class DropMark : FrameworkElement
{
    /// <summary>Farbe der Marke.</summary>
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush), typeof(Brush), typeof(DropMark), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Rings um den Punkt (Grund, auf dem die Marke liegt).</summary>
    public static readonly DependencyProperty RingBrushProperty = DependencyProperty.Register(
        nameof(RingBrush), typeof(Brush), typeof(DropMark), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Waagerecht (zwischen Zeilen) oder senkrecht (zwischen Kanalzügen).</summary>
    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(
        nameof(Orientation), typeof(Orientation), typeof(DropMark), new FrameworkPropertyMetadata(Orientation.Horizontal, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private const double Thickness = 9.0;

    /// <summary>Erzeugt die Marke.</summary>
    public DropMark()
    {
        IsHitTestVisible = false;
        Focusable = false;
        SnapsToDevicePixels = true;
    }

    /// <summary>Farbe der Marke.</summary>
    public Brush Brush
    {
        get => (Brush)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    /// <summary>Farbe des Rings um den Punkt.</summary>
    public Brush RingBrush
    {
        get => (Brush)GetValue(RingBrushProperty);
        set => SetValue(RingBrushProperty, value);
    }

    /// <summary>Richtung der Marke.</summary>
    public Orientation Orientation
    {
        get => (Orientation)GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
        => Orientation == Orientation.Horizontal
            ? new Size(double.IsInfinity(availableSize.Width) ? 0.0 : availableSize.Width, Thickness)
            : new Size(Thickness, double.IsInfinity(availableSize.Height) ? 0.0 : availableSize.Height);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        bool isHorizontal = Orientation == Orientation.Horizontal;
        double length = isHorizontal ? ActualWidth : ActualHeight;
        if (length < 12.0)
        {
            return;
        }

        const double middle = Thickness / 2.0;
        Rect Along(double start, double end, double thickness) => isHorizontal
            ? new Rect(start, middle - (thickness / 2.0), Math.Max(0.0, end - start), thickness)
            : new Rect(middle - (thickness / 2.0), start, thickness, Math.Max(0.0, end - start));

        // Schein, Linie, Punkt mit Ring.
        drawingContext.PushOpacity(0.28);
        drawingContext.DrawRoundedRectangle(Brush, null, Along(2.0, length - 1.0, 7.0), 3.5, 3.5);
        drawingContext.Pop();
        drawingContext.DrawRoundedRectangle(Brush, null, Along(6.0, length - 2.0, 3.0), 1.5, 1.5);
        Point center = isHorizontal ? new Point(middle, middle) : new Point(middle, middle);
        drawingContext.DrawEllipse(Brush, new Pen(RingBrush, 1.5), center, 3.6, 3.6);
    }
}
