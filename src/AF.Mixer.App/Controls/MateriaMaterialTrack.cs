using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Der stufenlose Weg von Gummi über Holz, Stein und Glas bis Stahl: ein Farbverlauf mit Griff. Ziehen, Mausrad und
/// Pfeiltasten ändern den Wert, Doppelklick setzt zurück.
/// </summary>
public sealed class MateriaMaterialTrack : FrameworkElement
{
    /// <summary>Material 0 … 1.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(MateriaMaterialTrack),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Farbe des Griffs.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(MateriaMaterialTrack), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Rands um den Griff (Hintergrund der Karte).</summary>
    public static readonly DependencyProperty OutlineProperty = DependencyProperty.Register(
        nameof(Outline), typeof(Brush), typeof(MateriaMaterialTrack), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double DefaultValue = 0.75;
    private const double HandleWidth = 6.0;
    private const double TrackHeight = 12.0;
    private static readonly Brush s_track = createTrack();

    /// <summary>Erzeugt den Regler.</summary>
    public MateriaMaterialTrack()
    {
        Focusable = true;
        Cursor = Cursors.Hand;
    }

    /// <summary>Material 0 … 1.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Farbe des Griffs.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    /// <summary>Farbe des Rands um den Griff.</summary>
    public Brush Outline
    {
        get => (Brush)GetValue(OutlineProperty);
        set => SetValue(OutlineProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        double top = (ActualHeight - TrackHeight) / 2.0;
        drawingContext.DrawRoundedRectangle(s_track, null, new Rect(0.0, top, ActualWidth, TrackHeight), 6.0, 6.0);
        double center = Math.Clamp(Value, 0.0, 1.0) * ActualWidth;
        Rect handle = new(Math.Clamp(center - (HandleWidth / 2.0), 0.0, Math.Max(0.0, ActualWidth - HandleWidth)), top - 4.0, HandleWidth, TrackHeight + 8.0);
        drawingContext.DrawRoundedRectangle(Outline, null, Rect.Inflate(handle, 2.0, 2.0), 4.0, 4.0);
        drawingContext.DrawRoundedRectangle(Accent, null, handle, 3.0, 3.0);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (e.ClickCount == 2)
        {
            Value = DefaultValue;
        }
        else
        {
            CaptureMouse();
            moveTo(e.GetPosition(this).X);
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured)
        {
            moveTo(e.GetPosition(this).X);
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
        Value = Math.Clamp(Value + (Math.Sign(e.Delta) * 0.02), 0.0, 1.0);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double step = e.Key switch
        {
            Key.Left or Key.Down => -0.01,
            Key.Right or Key.Up => 0.01,
            Key.PageDown => -0.1,
            Key.PageUp => 0.1,
            _ => 0.0,
        };
        if (step != 0.0)
        {
            Value = Math.Clamp(Value + step, 0.0, 1.0);
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    private void moveTo(double horizontal) => Value = Math.Clamp(horizontal / Math.Max(1.0, ActualWidth), 0.0, 1.0);

    private static LinearGradientBrush createTrack()
    {
        LinearGradientBrush brush = new(
        [
            new GradientStop(Color.FromRgb(0x46, 0x40, 0x4E), 0.0),
            new GradientStop(Color.FromRgb(0xB0, 0x70, 0x3A), 0.25),
            new GradientStop(Color.FromRgb(0x86, 0x89, 0x92), 0.5),
            new GradientStop(Color.FromRgb(0x96, 0xD8, 0xE4), 0.75),
            new GradientStop(Color.FromRgb(0xEE, 0xF2, 0xF8), 1.0),
        ], new Point(0.0, 0.0), new Point(1.0, 0.0));
        brush.Freeze();
        return brush;
    }
}
