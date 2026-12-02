using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Drehregler (z. B. Panorama, Synth-Parameter). Aussehen vollständig über die Vorlage im Stil festgelegt;
/// die Vorlage dreht ihren Zeiger über <see cref="RotationAngle"/> (−135° bis +135°).
/// Bedienung: senkrecht ziehen, Umschalttaste = fein, Doppelklick = Standardwert, Mausrad und Pfeiltasten in Schritten.
/// </summary>
public class RotaryKnob : RangeBase
{
    /// <summary>Wert, auf den ein Doppelklick zurücksetzt.</summary>
    public static readonly DependencyProperty DefaultValueProperty = DependencyProperty.Register(
        nameof(DefaultValue), typeof(double), typeof(RotaryKnob), new PropertyMetadata(0.0));

    /// <summary>Pixel Mausweg für den gesamten Wertebereich.</summary>
    public static readonly DependencyProperty DragDistancePixelsProperty = DependencyProperty.Register(
        nameof(DragDistancePixels), typeof(double), typeof(RotaryKnob), new PropertyMetadata(180.0));

    private static readonly DependencyPropertyKey RotationAnglePropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(RotationAngle), typeof(double), typeof(RotaryKnob), new PropertyMetadata(-135.0));

    /// <summary>Drehwinkel des Zeigers in Grad, aus dem Wert berechnet.</summary>
    public static readonly DependencyProperty RotationAngleProperty = RotationAnglePropertyKey.DependencyProperty;

    /// <summary>Wertebogen ab der Mitte statt ab dem Minimum (Panorama, ± Werte).</summary>
    public static readonly DependencyProperty IsBipolarProperty = DependencyProperty.Register(
        nameof(IsBipolar), typeof(bool), typeof(RotaryKnob), new PropertyMetadata(false, (knob, _) => ((RotaryKnob)knob).UpdateRotationAngle()));

    /// <summary>Stärke des Rings (Rand), auf dem der Wertebogen liegt.</summary>
    public static readonly DependencyProperty RingThicknessProperty = DependencyProperty.Register(
        nameof(RingThickness), typeof(double), typeof(RotaryKnob), new PropertyMetadata(3.0, (knob, _) => ((RotaryKnob)knob).UpdateRotationAngle()));

    private static readonly DependencyPropertyKey ValueArcPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(ValueArc), typeof(Geometry), typeof(RotaryKnob), new PropertyMetadata(Geometry.Empty));

    /// <summary>Bogen des aktuellen Werts auf dem Ring (die Vorlage zeichnet ihn in der Akzentfarbe).</summary>
    public static readonly DependencyProperty ValueArcProperty = ValueArcPropertyKey.DependencyProperty;

    private static readonly DependencyPropertyKey TrackArcPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(TrackArc), typeof(Geometry), typeof(RotaryKnob), new PropertyMetadata(Geometry.Empty));

    /// <summary>Ganzer Stellweg (270°) als Bogen: die Spur, auf der der Wertebogen liegt.</summary>
    public static readonly DependencyProperty TrackArcProperty = TrackArcPropertyKey.DependencyProperty;

    private static readonly DependencyPropertyKey IsCompactPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsCompact), typeof(bool), typeof(RotaryKnob), new PropertyMetadata(false));

    /// <summary>Kleiner Regler (unter 26 px): die Vorlage lässt dort den hellen Innenring der Fase weg, er wäre nur noch ein Fleck.</summary>
    public static readonly DependencyProperty IsCompactProperty = IsCompactPropertyKey.DependencyProperty;

    private const double FineDragFactor = 0.2;
    private const double SweepAngleDegrees = 270.0;
    private const double CompactSizePixels = 26.0;

    private Point _dragStartPosition;
    private double _dragStartValue;

    static RotaryKnob()
    {
        FocusableProperty.OverrideMetadata(typeof(RotaryKnob), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Wert, auf den ein Doppelklick zurücksetzt.</summary>
    public double DefaultValue
    {
        get => (double)GetValue(DefaultValueProperty);
        set => SetValue(DefaultValueProperty, value);
    }

    /// <summary>Pixel Mausweg für den gesamten Wertebereich.</summary>
    public double DragDistancePixels
    {
        get => (double)GetValue(DragDistancePixelsProperty);
        set => SetValue(DragDistancePixelsProperty, value);
    }

    /// <summary>Drehwinkel des Zeigers in Grad.</summary>
    public double RotationAngle => (double)GetValue(RotationAngleProperty);

    /// <summary>Wertebogen ab der Mitte (Panorama).</summary>
    public bool IsBipolar
    {
        get => (bool)GetValue(IsBipolarProperty);
        set => SetValue(IsBipolarProperty, value);
    }

    /// <summary>Stärke des Rings.</summary>
    public double RingThickness
    {
        get => (double)GetValue(RingThicknessProperty);
        set => SetValue(RingThicknessProperty, value);
    }

    /// <summary>Bogen des aktuellen Werts.</summary>
    public Geometry ValueArc => (Geometry)GetValue(ValueArcProperty);

    /// <summary>Bogen des ganzen Stellwegs.</summary>
    public Geometry TrackArc => (Geometry)GetValue(TrackArcProperty);

    /// <summary>Kleiner Regler (unter 26 px).</summary>
    public bool IsCompact => (bool)GetValue(IsCompactProperty);

    /// <inheritdoc />
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        SetValue(IsCompactPropertyKey, Math.Min(ActualWidth, ActualHeight) < CompactSizePixels);
        UpdateRotationAngle();
    }

    /// <inheritdoc />
    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        UpdateRotationAngle();
    }

    /// <inheritdoc />
    protected override void OnMinimumChanged(double oldMinimum, double newMinimum)
    {
        base.OnMinimumChanged(oldMinimum, newMinimum);
        UpdateRotationAngle();
    }

    /// <inheritdoc />
    protected override void OnMaximumChanged(double oldMaximum, double newMaximum)
    {
        base.OnMaximumChanged(oldMaximum, newMaximum);
        UpdateRotationAngle();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs eventArguments)
    {
        base.OnMouseLeftButtonDown(eventArguments);
        Focus();
        if (eventArguments.ClickCount == 2)
        {
            Value = DefaultValue;
            eventArguments.Handled = true;
            return;
        }

        _dragStartPosition = eventArguments.GetPosition(this);
        _dragStartValue = Value;
        CaptureMouse();
        eventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs eventArguments)
    {
        base.OnMouseMove(eventArguments);
        if (!IsMouseCaptured)
        {
            return;
        }

        double verticalDistance = _dragStartPosition.Y - eventArguments.GetPosition(this).Y;
        double sensitivity = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? FineDragFactor : 1.0;
        double valueRange = Maximum - Minimum;
        Value = Math.Clamp(_dragStartValue + (verticalDistance / DragDistancePixels * valueRange * sensitivity), Minimum, Maximum);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs eventArguments)
    {
        base.OnMouseLeftButtonUp(eventArguments);
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs eventArguments)
    {
        base.OnMouseWheel(eventArguments);
        Value = Math.Clamp(Value + (Math.Sign(eventArguments.Delta) * SmallChange), Minimum, Maximum);
        eventArguments.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs eventArguments)
    {
        base.OnKeyDown(eventArguments);
        double stepDirection = eventArguments.Key switch
        {
            Key.Up or Key.Right => 1.0,
            Key.Down or Key.Left => -1.0,
            _ => 0.0,
        };

        if (stepDirection != 0.0)
        {
            Value = Math.Clamp(Value + (stepDirection * SmallChange), Minimum, Maximum);
            eventArguments.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() => new RotaryKnobAutomationPeer(this);

    private void UpdateRotationAngle()
    {
        double valueRange = Maximum - Minimum;
        double normalizedValue = valueRange <= 0.0 ? 0.0 : (Value - Minimum) / valueRange;
        double angle = (normalizedValue * SweepAngleDegrees) - (SweepAngleDegrees / 2.0);
        SetValue(RotationAnglePropertyKey, angle);
        double startAngle = IsBipolar ? 0.0 : -SweepAngleDegrees / 2.0;
        SetValue(ValueArcPropertyKey, Arc(Math.Min(startAngle, angle), Math.Max(startAngle, angle)));
        SetValue(TrackArcPropertyKey, Arc(-SweepAngleDegrees / 2.0, SweepAngleDegrees / 2.0));
    }

    // Bogen auf dem Ring (Mitte der Ringstärke); 0° = oben, im Uhrzeigersinn.
    private Geometry Arc(double fromDegrees, double toDegrees)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= RingThickness || toDegrees - fromDegrees < 0.5)
        {
            return Geometry.Empty;
        }

        double radius = (size - RingThickness) / 2.0;
        Point center = new(ActualWidth / 2.0, ActualHeight / 2.0);
        Point PointAt(double degrees)
        {
            double radians = degrees * Math.PI / 180.0;
            return new Point(center.X + (radius * Math.Sin(radians)), center.Y - (radius * Math.Cos(radians)));
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(PointAt(fromDegrees), isFilled: false, isClosed: false);
            context.ArcTo(PointAt(toDegrees), new Size(radius, radius), 0.0, toDegrees - fromDegrees > 180.0, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
        }

        geometry.Freeze();
        return geometry;
    }

    /// <summary>Meldet den Regler Screenreadern als Schieberegler mit Wert.</summary>
    private sealed class RotaryKnobAutomationPeer(RotaryKnob owner) : RangeBaseAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(RotaryKnob);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
    }
}
