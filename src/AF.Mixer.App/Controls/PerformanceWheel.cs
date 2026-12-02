using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Spielrad wie am MIDI-Keyboard: senkrecht ziehen oder Mausrad dreht es. Als Pitch-Bend-Rad federt es beim Loslassen
/// in die Mitte zurück (<see cref="IsSpringLoaded"/>), als Modulationsrad bleibt es stehen. Doppelklick setzt auf
/// Ruhe, Pfeiltasten verstellen in Schritten. Die Rippen laufen mit der Stellung mit.
/// </summary>
public sealed class PerformanceWheel : FrameworkElement
{
    /// <summary>Stellung zwischen <see cref="Minimum"/> und 1.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(PerformanceWheel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, null, CoerceValue)
        {
            DefaultUpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
        });

    /// <summary>Untere Grenze (−1 beim Pitch-Bend, 0 beim Modulationsrad).</summary>
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(double), typeof(PerformanceWheel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Federt beim Loslassen auf 0 zurück.</summary>
    public static readonly DependencyProperty IsSpringLoadedProperty = DependencyProperty.Register(
        nameof(IsSpringLoaded), typeof(bool), typeof(PerformanceWheel), new FrameworkPropertyMetadata(false));

    /// <summary>Rad.</summary>
    public static readonly DependencyProperty WheelBrushProperty = DependencyProperty.Register(
        nameof(WheelBrush), typeof(Brush), typeof(PerformanceWheel), new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Stellungsmarke und Fokus.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(PerformanceWheel), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double DragRange = 90.0;
    private double _dragStartY;
    private double _dragStartValue;

    static PerformanceWheel()
    {
        FocusableProperty.OverrideMetadata(typeof(PerformanceWheel), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Erzeugt das Rad.</summary>
    public PerformanceWheel()
    {
        Cursor = Cursors.SizeNS;
    }

    /// <summary>Stellung.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Untere Grenze.</summary>
    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    /// <summary>Federt zurück.</summary>
    public bool IsSpringLoaded
    {
        get => (bool)GetValue(IsSpringLoadedProperty);
        set => SetValue(IsSpringLoadedProperty, value);
    }

    /// <summary>Rad.</summary>
    public Brush WheelBrush
    {
        get => (Brush)GetValue(WheelBrushProperty);
        set => SetValue(WheelBrushProperty, value);
    }

    /// <summary>Stellungsmarke und Fokus.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    private double RestValue => Math.Clamp(0.0, Minimum, 1.0);

    // Feste Wunschhöhe: die Höhe gibt das Bedienfeld vor, das Rad füllt sie beim Anordnen (Stretch). Würde es die
    // ganze verfügbare Höhe verlangen, nähme das unten angedockte Keyboard im Instrument-Fenster alles ein.
    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(26, 60);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        Rect slot = new(0, 0, ActualWidth, ActualHeight);
        drawingContext.DrawRoundedRectangle(Brushes.Black, null, slot, 3, 3);
        Rect wheel = new(3, 4, ActualWidth - 6, ActualHeight - 8);
        LinearGradientBrush shading = new(
            [new GradientStop(Color.FromArgb(0xB0, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.5), new GradientStop(Color.FromArgb(0xB0, 0, 0, 0), 1)],
            new Point(0, 0), new Point(0, 1));
        drawingContext.DrawRoundedRectangle(WheelBrush, null, wheel, 3, 3);

        // Rippen: wandern mit der Stellung wie bei einem sich drehenden Rad.
        double span = 1.0 - Minimum;
        double share = span <= 0 ? 0 : (Value - Minimum) / span;
        double offset = share * 60.0;
        Pen rib = new(new SolidColorBrush(Color.FromArgb(0x70, 0, 0, 0)), 1.2);
        for (double y = wheel.Top + ((offset % 7.0) + 7.0) % 7.0; y < wheel.Bottom; y += 7.0)
        {
            drawingContext.DrawLine(rib, new Point(wheel.Left + 2, y), new Point(wheel.Right - 2, y));
        }

        drawingContext.DrawRoundedRectangle(shading, null, wheel, 3, 3);

        // Stellungsmarke: oben = Maximum.
        double markY = wheel.Bottom - (share * wheel.Height);
        drawingContext.DrawRectangle(Accent, null, new Rect(wheel.Left, Math.Clamp(markY - 2, wheel.Top, wheel.Bottom - 4), wheel.Width, 4));
        if (Minimum < 0)
        {
            double restY = wheel.Bottom - ((RestValue - Minimum) / span * wheel.Height);
            drawingContext.DrawLine(new Pen(Brushes.White, 0.8) { DashStyle = DashStyles.Dot }, new Point(0, restY), new Point(ActualWidth, restY));
        }

        if (IsKeyboardFocused)
        {
            drawingContext.DrawRoundedRectangle(null, new Pen(Accent, 1.5), slot, 3, 3);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (e.ClickCount == 2)
        {
            Value = RestValue;
            e.Handled = true;
            return;
        }

        _dragStartY = e.GetPosition(this).Y;
        _dragStartValue = Value;
        CaptureMouse();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured)
        {
            double delta = (_dragStartY - e.GetPosition(this).Y) / DragRange * (1.0 - Minimum);
            Value = _dragStartValue + delta;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (IsSpringLoaded)
        {
            Value = RestValue;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (IsSpringLoaded)
        {
            // Ein federndes Rad bleibt nicht verdreht stehen: dort nur ziehen.
            return;
        }

        Value += (e.Delta > 0 ? 1 : -1) * 0.05 * (1.0 - Minimum);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Up:
                Value += 0.1 * (1.0 - Minimum);
                e.Handled = true;
                break;
            case Key.Down:
                Value -= 0.1 * (1.0 - Minimum);
                e.Handled = true;
                break;
        }
    }

    /// <inheritdoc />
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (IsSpringLoaded && e.Key is Key.Up or Key.Down)
        {
            Value = RestValue;
        }
    }

    /// <inheritdoc />
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        InvalidateVisual();
    }

    private static object CoerceValue(DependencyObject owner, object value)
    {
        PerformanceWheel wheel = (PerformanceWheel)owner;
        return Math.Clamp((double)value, wheel.Minimum, 1.0);
    }
}
