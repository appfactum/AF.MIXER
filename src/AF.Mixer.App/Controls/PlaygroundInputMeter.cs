using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Pegelanzeige des Mikrofon-Loopers: Balken für den Eingang, darauf ein weißer Strich mit Dreieck für die Schwelle.
/// Den Strich zieht man mit der Maus (oder mit den Pfeiltasten): Was darüber geht, wird aufgenommen.
/// </summary>
public sealed class PlaygroundInputMeter : FrameworkElement
{
    /// <summary>Eingangspegel 0 … 1.</summary>
    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
        nameof(Level), typeof(double), typeof(PlaygroundInputMeter), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schwelle 0 … 1 (zweiseitig gebunden).</summary>
    public static readonly DependencyProperty ThresholdProperty = DependencyProperty.Register(
        nameof(Threshold), typeof(double), typeof(PlaygroundInputMeter),
        new FrameworkPropertyMetadata(0.33, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>True bei Übersteuerung: Balken in Warnfarbe.</summary>
    public static readonly DependencyProperty IsClippingProperty = DependencyProperty.Register(
        nameof(IsClipping), typeof(bool), typeof(PlaygroundInputMeter), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Balkens.</summary>
    public static readonly DependencyProperty LevelBrushProperty = DependencyProperty.Register(
        nameof(LevelBrush), typeof(Brush), typeof(PlaygroundInputMeter), new FrameworkPropertyMetadata(Brushes.SeaGreen, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Balkens bei Übersteuerung.</summary>
    public static readonly DependencyProperty ClipBrushProperty = DependencyProperty.Register(
        nameof(ClipBrush), typeof(Brush), typeof(PlaygroundInputMeter), new FrameworkPropertyMetadata(Brushes.IndianRed, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Schwellen-Strichs.</summary>
    public static readonly DependencyProperty ThresholdBrushProperty = DependencyProperty.Register(
        nameof(ThresholdBrush), typeof(Brush), typeof(PlaygroundInputMeter), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hintergrund der Bahn.</summary>
    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(PlaygroundInputMeter), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Rahmen der Bahn.</summary>
    public static readonly DependencyProperty TrackBorderBrushProperty = DependencyProperty.Register(
        nameof(TrackBorderBrush), typeof(Brush), typeof(PlaygroundInputMeter), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    // Maße: Bahnhöhe, Dreieck über der Bahn, Schritt der Pfeiltasten (1 dB bei 60 dB Anzeigebereich).
    private const double TrackHeight = 14.0;
    private const double MarkerHeight = 6.0;
    private const double KeyStep = 1.0 / 60.0;

    /// <summary>Legt Fokus- und Mauszeigerverhalten fest.</summary>
    public PlaygroundInputMeter()
    {
        Focusable = true;
        Cursor = Cursors.SizeWE;
        MinHeight = TrackHeight + (MarkerHeight * 2);
    }

    /// <summary>Eingangspegel 0 … 1.</summary>
    public double Level
    {
        get => (double)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    /// <summary>Schwelle 0 … 1.</summary>
    public double Threshold
    {
        get => (double)GetValue(ThresholdProperty);
        set => SetValue(ThresholdProperty, value);
    }

    /// <summary>True bei Übersteuerung.</summary>
    public bool IsClipping
    {
        get => (bool)GetValue(IsClippingProperty);
        set => SetValue(IsClippingProperty, value);
    }

    /// <summary>Farbe des Balkens.</summary>
    public Brush LevelBrush
    {
        get => (Brush)GetValue(LevelBrushProperty);
        set => SetValue(LevelBrushProperty, value);
    }

    /// <summary>Farbe bei Übersteuerung.</summary>
    public Brush ClipBrush
    {
        get => (Brush)GetValue(ClipBrushProperty);
        set => SetValue(ClipBrushProperty, value);
    }

    /// <summary>Farbe des Schwellen-Strichs.</summary>
    public Brush ThresholdBrush
    {
        get => (Brush)GetValue(ThresholdBrushProperty);
        set => SetValue(ThresholdBrushProperty, value);
    }

    /// <summary>Hintergrund der Bahn.</summary>
    public Brush TrackBrush
    {
        get => (Brush)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>Rahmen der Bahn.</summary>
    public Brush TrackBorderBrush
    {
        get => (Brush)GetValue(TrackBorderBrushProperty);
        set => SetValue(TrackBorderBrushProperty, value);
    }

    /// <summary>Zeichnet Bahn, Pegelbalken und Schwelle.</summary>
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        if (width <= 4)
        {
            return;
        }

        double top = (ActualHeight - TrackHeight) / 2.0;
        Pen border = new(TrackBorderBrush, 1.0);
        border.Freeze();
        drawingContext.DrawRoundedRectangle(TrackBrush, border, new Rect(0.5, top + 0.5, width - 1.0, TrackHeight - 1.0), TrackHeight / 2.0, TrackHeight / 2.0);

        double levelWidth = Math.Clamp(Level, 0.0, 1.0) * (width - 4.0);
        if (levelWidth > 0.5)
        {
            double barHeight = TrackHeight - 4.0;
            drawingContext.DrawRoundedRectangle(IsClipping ? ClipBrush : LevelBrush, null, new Rect(2.0, top + 2.0, levelWidth, barHeight), barHeight / 2.0, barHeight / 2.0);
        }

        // Schwelle: Strich über die Bahn hinaus, Dreieck oben als Griff.
        double x = Math.Clamp(Threshold, 0.0, 1.0) * width;
        drawingContext.DrawRectangle(ThresholdBrush, null, new Rect(x - 1.0, top - MarkerHeight + 1.0, 2.0, TrackHeight + (MarkerHeight * 2) - 2.0));
        StreamGeometry triangle = new();
        using (StreamGeometryContext context = triangle.Open())
        {
            context.BeginFigure(new Point(x - 5.0, top - MarkerHeight), true, true);
            context.LineTo(new Point(x + 5.0, top - MarkerHeight), true, false);
            context.LineTo(new Point(x, top), true, false);
        }

        triangle.Freeze();
        drawingContext.DrawGeometry(ThresholdBrush, null, triangle);
    }

    /// <summary>Klick setzt die Schwelle und beginnt das Ziehen.</summary>
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        CaptureMouse();
        setFromPoint(e.GetPosition(this));
        e.Handled = true;
    }

    /// <summary>Ziehen verschiebt die Schwelle.</summary>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (IsMouseCaptured)
        {
            setFromPoint(e.GetPosition(this));
        }
    }

    /// <summary>Loslassen beendet das Ziehen.</summary>
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
    }

    /// <summary>Pfeiltasten verschieben die Schwelle um 1 dB.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        double step = e.Key switch
        {
            Key.Left or Key.Down => -KeyStep,
            Key.Right or Key.Up => KeyStep,
            _ => 0.0,
        };
        if (step != 0.0)
        {
            Threshold = Math.Clamp(Threshold + step, 0.0, 1.0);
            e.Handled = true;
        }
    }

    // Schwelle aus der Mausposition.
    private void setFromPoint(Point point)
    {
        if (ActualWidth > 0)
        {
            Threshold = Math.Clamp(point.X / ActualWidth, 0.0, 1.0);
        }
    }
}
