using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Schritte des Gates von AF Saw als Balken zum Bedienen: Klick schaltet einen Schritt an oder aus, Ziehen nach oben und
/// unten stellt seinen Pegel, Ziehen zur Seite malt über mehrere Schritte. Der laufende Schritt ist hervorgehoben,
/// ungenutzte Schritte sind blass. Tastatur: Pfeile links/rechts wählen, oben/unten ändern den Pegel, Leertaste schaltet.
/// </summary>
public sealed class GateStepsEditor : FrameworkElement
{
    private const double DragThreshold = 3.0;
    private const double LabelHeight = 14.0;

    /// <summary>Die Schritte.</summary>
    public static readonly DependencyProperty GateProperty = DependencyProperty.Register(
        nameof(Gate), typeof(SawGateStepsViewModel), typeof(GateStepsEditor), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Zähler der Änderungen (löst das Neuzeichnen aus).</summary>
    public static readonly DependencyProperty VersionProperty = DependencyProperty.Register(
        nameof(Version), typeof(int), typeof(GateStepsEditor), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Laufender Schritt (löst das Neuzeichnen aus).</summary>
    public static readonly DependencyProperty CurrentStepProperty = DependencyProperty.Register(
        nameof(CurrentStep), typeof(int), typeof(GateStepsEditor), new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Balken.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(GateStepsEditor), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des laufenden Schritts.</summary>
    public static readonly DependencyProperty MarkerBrushProperty = DependencyProperty.Register(
        nameof(MarkerBrush), typeof(Brush), typeof(GateStepsEditor), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der leeren Schächte und der Beschriftung.</summary>
    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(GateStepsEditor), new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Zählzeiten unter den Balken.</summary>
    public static readonly DependencyProperty LabelBrushProperty = DependencyProperty.Register(
        nameof(LabelBrush), typeof(Brush), typeof(GateStepsEditor), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _isPressed;
    private bool _isDragging;
    private Point _pressPoint;
    private int _pressStep = -1;
    private int _focusedStep;

    static GateStepsEditor()
    {
        FocusableProperty.OverrideMetadata(typeof(GateStepsEditor), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Die Schritte.</summary>
    public SawGateStepsViewModel? Gate
    {
        get => (SawGateStepsViewModel?)GetValue(GateProperty);
        set => SetValue(GateProperty, value);
    }

    /// <summary>Zähler der Änderungen.</summary>
    public int Version
    {
        get => (int)GetValue(VersionProperty);
        set => SetValue(VersionProperty, value);
    }

    /// <summary>Laufender Schritt.</summary>
    public int CurrentStep
    {
        get => (int)GetValue(CurrentStepProperty);
        set => SetValue(CurrentStepProperty, value);
    }

    /// <summary>Farbe der Balken.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Farbe des laufenden Schritts.</summary>
    public Brush MarkerBrush
    {
        get => (Brush)GetValue(MarkerBrushProperty);
        set => SetValue(MarkerBrushProperty, value);
    }

    /// <summary>Farbe der leeren Schächte.</summary>
    public Brush GridBrush
    {
        get => (Brush)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    /// <summary>Farbe der Zählzeiten.</summary>
    public Brush LabelBrush
    {
        get => (Brush)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    private Rect BarArea => new(4.0, 6.0, Math.Max(1.0, ActualWidth - 8.0), Math.Max(1.0, ActualHeight - 12.0 - LabelHeight));

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (Gate is not { } gate || ActualWidth < 40.0 || ActualHeight < 30.0)
        {
            return;
        }

        IReadOnlyList<double> steps = gate.Steps;
        Rect area = BarArea;
        double slot = area.Width / steps.Count;
        double barWidth = Math.Max(2.0, slot - 3.0);
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Typeface typeface = new("Segoe UI");
        for (int index = 0; index < steps.Count; index++)
        {
            bool isUsed = index < gate.StepCount;
            double left = area.Left + (slot * index) + ((slot - barWidth) / 2.0);
            drawingContext.PushOpacity(isUsed ? (gate.IsEnabled ? 1.0 : 0.55) : 0.25);
            drawingContext.DrawRoundedRectangle(GridBrush, null, new Rect(left, area.Top, barWidth, area.Height), 2.0, 2.0);
            double level = Math.Clamp(steps[index], 0.0, 1.0);
            if (level > 0.0)
            {
                double height = Math.Max(2.0, level * area.Height);
                Brush fill = index == CurrentStep && isUsed ? MarkerBrush : Stroke;
                drawingContext.DrawRoundedRectangle(fill, null, new Rect(left, area.Bottom - height, barWidth, height), 2.0, 2.0);
            }

            drawingContext.Pop();
            if (index % 4 == 0)
            {
                FormattedText label = new(((index / 4) + 1).ToString(CultureInfo.CurrentCulture), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 9.5, LabelBrush, pixelsPerDip);
                drawingContext.DrawText(label, new Point(left + 1.0, area.Bottom + 3.0));
            }
        }

        if (IsKeyboardFocused)
        {
            double left = area.Left + (slot * _focusedStep) + ((slot - barWidth) / 2.0);
            Pen focus = new(MarkerBrush, 1.0);
            focus.Freeze();
            drawingContext.DrawRoundedRectangle(null, focus, new Rect(left - 1.5, area.Top - 1.5, barWidth + 3.0, area.Height + 3.0), 3.0, 3.0);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        if (Gate is null)
        {
            return;
        }

        Focus();
        _pressPoint = e.GetPosition(this);
        _pressStep = StepAt(_pressPoint.X);
        _focusedStep = Math.Max(0, _pressStep);
        _isPressed = _pressStep >= 0;
        _isDragging = false;
        if (_isPressed)
        {
            CaptureMouse();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (!_isPressed || Gate is not { } gate)
        {
            return;
        }

        Point position = e.GetPosition(this);
        if (!_isDragging && Math.Abs(position.X - _pressPoint.X) < DragThreshold && Math.Abs(position.Y - _pressPoint.Y) < DragThreshold)
        {
            return;
        }

        // Ziehen: die Höhe der Maus ist der Pegel des Schritts unter ihr (auch über mehrere Schritte hinweg).
        _isDragging = true;
        int step = StepAt(position.X);
        if (step >= 0)
        {
            _focusedStep = step;
            Rect area = BarArea;
            gate.SetStep(step, (area.Bottom - position.Y) / area.Height);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        if (!_isPressed)
        {
            return;
        }

        _isPressed = false;
        ReleaseMouseCapture();
        if (!_isDragging && Gate is { } gate && _pressStep >= 0)
        {
            // Klick: an oder aus.
            gate.SetStep(_pressStep, gate.Steps[_pressStep] > 0.0 ? 0.0 : 1.0);
        }

        _isDragging = false;
        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (Gate is not { } gate)
        {
            return;
        }

        int count = gate.Steps.Count;
        switch (e.Key)
        {
            case Key.Left:
                _focusedStep = Math.Max(0, _focusedStep - 1);
                break;
            case Key.Right:
                _focusedStep = Math.Min(count - 1, _focusedStep + 1);
                break;
            case Key.Up:
                gate.SetStep(_focusedStep, gate.Steps[_focusedStep] + 0.1);
                break;
            case Key.Down:
                gate.SetStep(_focusedStep, gate.Steps[_focusedStep] - 0.1);
                break;
            case Key.Space:
            case Key.Enter:
                gate.SetStep(_focusedStep, gate.Steps[_focusedStep] > 0.0 ? 0.0 : 1.0);
                break;
            default:
                return;
        }

        e.Handled = true;
        InvalidateVisual();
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

    private int StepAt(double x)
    {
        if (Gate is not { } gate)
        {
            return -1;
        }

        Rect area = BarArea;
        int step = (int)Math.Floor((x - area.Left) / (area.Width / gate.Steps.Count));
        return Math.Clamp(step, 0, gate.Steps.Count - 1);
    }
}
