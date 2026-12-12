using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Energie-Regler des Spielplatzes (wie im Entwurf): eine breite, runde Säule, von unten in der Akzentfarbe gefüllt, mit
/// hellem Griff. Klicken oder Ziehen setzt den Wert, das Mausrad ändert ihn in Schritten von 5 %.
/// </summary>
public sealed class PlaygroundEnergyBar : FrameworkElement
{
    /// <summary>Wert 0 … 1.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(PlaygroundEnergyBar),
        new FrameworkPropertyMetadata(0.5, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, null, coerceValue));

    /// <summary>Grund der Säule.</summary>
    public static readonly DependencyProperty TrackBrushProperty = register(nameof(TrackBrush), Brushes.DimGray);

    /// <summary>Rand der Säule.</summary>
    public static readonly DependencyProperty BorderBrushProperty = register(nameof(BorderBrush), Brushes.Gray);

    /// <summary>Füllung oben (kräftig).</summary>
    public static readonly DependencyProperty FillBrushProperty = register(nameof(FillBrush), Brushes.DodgerBlue);

    /// <summary>Füllung unten (zart).</summary>
    public static readonly DependencyProperty FillSoftBrushProperty = register(nameof(FillSoftBrush), Brushes.DarkBlue);

    /// <summary>Griff.</summary>
    public static readonly DependencyProperty CapBrushProperty = register(nameof(CapBrush), Brushes.White);

    /// <summary>Erzeugt den Regler.</summary>
    public PlaygroundEnergyBar()
    {
        Cursor = Cursors.SizeNS;
        Focusable = false;
    }

    /// <summary>Wert 0 … 1.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Grund der Säule.</summary>
    public Brush TrackBrush
    {
        get => (Brush)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>Rand der Säule.</summary>
    public Brush BorderBrush
    {
        get => (Brush)GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    /// <summary>Füllung oben.</summary>
    public Brush FillBrush
    {
        get => (Brush)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    /// <summary>Füllung unten.</summary>
    public Brush FillSoftBrush
    {
        get => (Brush)GetValue(FillSoftBrushProperty);
        set => SetValue(FillSoftBrushProperty, value);
    }

    /// <summary>Griff.</summary>
    public Brush CapBrush
    {
        get => (Brush)GetValue(CapBrushProperty);
        set => SetValue(CapBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        double radius = Math.Min(width / 2, 28);
        Rect track = new(0, 0, width, height);
        RectangleGeometry clip = new(track, radius, radius);
        drawingContext.DrawRoundedRectangle(TrackBrush, new Pen(BorderBrush, 1), track, radius, radius);
        drawingContext.PushClip(clip);
        double fillHeight = Value * height;
        if (fillHeight > 0 && FillBrush is SolidColorBrush strong && FillSoftBrush is SolidColorBrush soft)
        {
            LinearGradientBrush fill = new(soft.Color, strong.Color, new Point(0, 1), new Point(0, 0));
            fill.Freeze();
            drawingContext.DrawRectangle(fill, null, new Rect(0, height - fillHeight, width, fillHeight));
        }
        else if (fillHeight > 0)
        {
            drawingContext.DrawRectangle(FillBrush, null, new Rect(0, height - fillHeight, width, fillHeight));
        }

        drawingContext.Pop();
        double capTop = Math.Clamp(height - fillHeight - 8, 2, height - 18);
        drawingContext.DrawRoundedRectangle(CapBrush, null, new Rect(6, capTop, Math.Max(4, width - 12), 16), 8, 8);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        CaptureMouse();
        setFromPoint(e.GetPosition(this));
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured)
        {
            setFromPoint(e.GetPosition(this));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        Value += e.Delta > 0 ? 0.05 : -0.05;
        pushValue();
        e.Handled = true;
    }

    private void setFromPoint(Point point)
    {
        Value = 1.0 - (point.Y / Math.Max(1, ActualHeight));
        pushValue();
    }

    // Bei TwoWay-Bindung sofort ins ViewModel schreiben.
    private void pushValue() => BindingOperations.GetBindingExpression(this, ValueProperty)?.UpdateSource();

    private static object coerceValue(DependencyObject dependencyObject, object baseValue)
        => baseValue is double value ? Math.Clamp(double.IsFinite(value) ? value : 0.0, 0.0, 1.0) : 0.0;

    private static DependencyProperty register(string name, Brush defaultBrush) => DependencyProperty.Register(
        name, typeof(Brush), typeof(PlaygroundEnergyBar), new FrameworkPropertyMetadata(defaultBrush, FrameworkPropertyMetadataOptions.AffectsRender));
}
