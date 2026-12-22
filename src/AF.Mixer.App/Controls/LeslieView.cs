using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Leslie-Halbmondschalter mit animierten Rotoren: links der Halbmond (linke Hälfte langsam, rechte schnell), rechts
/// Horn und Trommel von oben gesehen. Die Rotoren laufen mit derselben Trägheit wie im Klang hoch und aus – das Horn
/// schnell, die schwere Trommel langsam. Klick auf den Halbmond schaltet, Leertaste wechselt langsam/schnell.
/// </summary>
public sealed class LeslieView : FrameworkElement
{
    /// <summary>Der Schalter.</summary>
    public static readonly DependencyProperty SwitchProperty = DependencyProperty.Register(
        nameof(Switch), typeof(OrganLeslieSwitchViewModel), typeof(LeslieView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSwitchChanged));

    /// <summary>Hintergrund der Flächen.</summary>
    public static readonly DependencyProperty SurfaceProperty = DependencyProperty.Register(
        nameof(Surface), typeof(Brush), typeof(LeslieView), new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Linien und Schrift.</summary>
    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(LeslieView), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Aktive Hälfte und Rotoren.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(LeslieView), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Beschriftung der linken Hälfte.</summary>
    public static readonly DependencyProperty SlowTextProperty = DependencyProperty.Register(
        nameof(SlowText), typeof(string), typeof(LeslieView), new FrameworkPropertyMetadata("SLOW", FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Beschriftung der rechten Hälfte.</summary>
    public static readonly DependencyProperty FastTextProperty = DependencyProperty.Register(
        nameof(FastText), typeof(string), typeof(LeslieView), new FrameworkPropertyMetadata("FAST", FrameworkPropertyMetadataOptions.AffectsRender));

    private const double MoonWidth = 112.0;
    private const double MoonHeight = 58.0;
    private const double RotorRadius = 25.0;
    private const double RampSettleFactor = 3.0;

    private readonly global::AF.Mixer.ViewModels.Film.FilmStopwatch _clock = new();
    private OrganLeslieSwitchViewModel? _subscribed;
    private bool _isAnimating;
    private double _lastSeconds;
    private double _hornRpm;
    private double _drumRpm;
    private double _hornAngle;
    private double _drumAngle = 0.4;

    static LeslieView()
    {
        FocusableProperty.OverrideMetadata(typeof(LeslieView), new FrameworkPropertyMetadata(true));
    }

    /// <summary>Erzeugt das Element.</summary>
    public LeslieView()
    {
        Cursor = Cursors.Hand;
        Loaded += (_, _) =>
        {
            Subscribe(Switch);
            SnapToTarget();
            StartAnimation();
        };
        Unloaded += (_, _) =>
        {
            Subscribe(null);
            StopAnimation();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                StartAnimation();
            }
            else
            {
                StopAnimation();
            }
        };
    }

    /// <summary>Der Schalter.</summary>
    public OrganLeslieSwitchViewModel? Switch
    {
        get => (OrganLeslieSwitchViewModel?)GetValue(SwitchProperty);
        set => SetValue(SwitchProperty, value);
    }

    /// <summary>Hintergrund der Flächen.</summary>
    public Brush Surface
    {
        get => (Brush)GetValue(SurfaceProperty);
        set => SetValue(SurfaceProperty, value);
    }

    /// <summary>Linien und Schrift.</summary>
    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Aktive Hälfte und Rotoren.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    /// <summary>Beschriftung der linken Hälfte.</summary>
    public string SlowText
    {
        get => (string)GetValue(SlowTextProperty);
        set => SetValue(SlowTextProperty, value);
    }

    /// <summary>Beschriftung der rechten Hälfte.</summary>
    public string FastText
    {
        get => (string)GetValue(FastTextProperty);
        set => SetValue(FastTextProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(MoonWidth + 24 + (4 * RotorRadius) + 24, Math.Max(MoonHeight + 22, (2 * RotorRadius) + 24));

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        OrganLeslieSwitchViewModel? leslieSwitch = Switch;
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Pen outline = new(Foreground, 1.2);
        bool isOn = leslieSwitch?.IsOn ?? true;
        bool isFast = leslieSwitch?.IsFast ?? false;
        bool isSlow = leslieSwitch?.IsSlow ?? true;

        // Halbmond: oben rund, unten gerade; die gewählte Hälfte leuchtet.
        Point center = new(MoonWidth / 2, MoonHeight + 4);
        double radius = MoonWidth / 2;
        drawingContext.PushOpacity(isOn ? 1.0 : 0.45);
        drawingContext.DrawGeometry(isSlow ? Accent : Surface, outline, HalfMoon(center, radius, isLeft: true));
        drawingContext.DrawGeometry(isFast ? Accent : Surface, outline, HalfMoon(center, radius, isLeft: false));
        drawingContext.DrawLine(outline, new Point(center.X, center.Y - radius), center);
        DrawCentered(drawingContext, SlowText, new Point(center.X - (radius / 2), center.Y - (radius / 2.6)), isSlow ? Surface : Foreground, pixelsPerDip);
        DrawCentered(drawingContext, FastText, new Point(center.X + (radius / 2), center.Y - (radius / 2.6)), isFast ? Surface : Foreground, pixelsPerDip);
        drawingContext.Pop();

        // Rotoren von oben: Horn (Doppeltrichter) und Trommel (Schallwand).
        double rotorTop = 8;
        Point hornCenter = new(MoonWidth + 24 + RotorRadius, rotorTop + RotorRadius);
        Point drumCenter = new(hornCenter.X + (2 * RotorRadius) + 18, hornCenter.Y);
        drawingContext.DrawEllipse(Surface, outline, hornCenter, RotorRadius, RotorRadius);
        drawingContext.DrawEllipse(Surface, outline, drumCenter, RotorRadius, RotorRadius);
        DrawHorn(drawingContext, hornCenter, _hornAngle);
        DrawDrum(drawingContext, drumCenter, _drumAngle);
        DrawCentered(drawingContext, _hornRpm.ToString("0", CultureInfo.CurrentUICulture), new Point(hornCenter.X, hornCenter.Y + RotorRadius + 9), Foreground, pixelsPerDip, 10);
        DrawCentered(drawingContext, _drumRpm.ToString("0", CultureInfo.CurrentUICulture), new Point(drumCenter.X, drumCenter.Y + RotorRadius + 9), Foreground, pixelsPerDip, 10);

        if (IsKeyboardFocused)
        {
            drawingContext.DrawRoundedRectangle(null, new Pen(Accent, 1.5), new Rect(-2, center.Y - radius - 2, MoonWidth + 4, radius + 4), 3, 3);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        Point position = e.GetPosition(this);
        if (Switch is not { } leslieSwitch || position.X > MoonWidth)
        {
            return;
        }

        (position.X < MoonWidth / 2 ? leslieSwitch.SlowCommand : leslieSwitch.FastCommand).Execute(null);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Switch is { } leslieSwitch && e.Key is Key.Space or Key.Enter)
        {
            leslieSwitch.ToggleSpeedCommand.Execute(null);
            e.Handled = true;
        }
    }

    private static void OnSwitchChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        LeslieView view = (LeslieView)owner;
        if (view.IsLoaded)
        {
            view.Subscribe(e.NewValue as OrganLeslieSwitchViewModel);
        }
    }

    private static StreamGeometry HalfMoon(Point center, double radius, bool isLeft)
    {
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(center, true, true);
            context.LineTo(new Point(center.X + (isLeft ? -radius : radius), center.Y), true, false);
            context.ArcTo(new Point(center.X, center.Y - radius), new Size(radius, radius), 0, false,
                isLeft ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, false);
        }

        geometry.Freeze();
        return geometry;
    }

    private static Point Around(Point center, double radius, double cycles)
        => new(center.X + (radius * Math.Cos(2.0 * Math.PI * cycles)), center.Y + (radius * Math.Sin(2.0 * Math.PI * cycles)));

    private void DrawHorn(DrawingContext drawingContext, Point center, double angle)
    {
        // Zwei Trichter gegenüber; der vordere (offene) ist hervorgehoben.
        Pen spindle = new(Foreground, 2.0);
        drawingContext.DrawLine(spindle, Around(center, RotorRadius - 6, angle), Around(center, RotorRadius - 6, angle + 0.5));
        StreamGeometry mouth = new();
        using (StreamGeometryContext context = mouth.Open())
        {
            context.BeginFigure(Around(center, 4, angle), true, true);
            context.LineTo(Around(center, RotorRadius - 3, angle - 0.045), true, false);
            context.LineTo(Around(center, RotorRadius - 3, angle + 0.045), true, false);
        }

        mouth.Freeze();
        drawingContext.DrawGeometry(Accent, null, mouth);
        drawingContext.DrawEllipse(Foreground, null, center, 3, 3);
    }

    private void DrawDrum(DrawingContext drawingContext, Point center, double angle)
    {
        // Schallwand: halbe Scheibe, die sich dreht.
        StreamGeometry baffle = new();
        using (StreamGeometryContext context = baffle.Open())
        {
            Point start = Around(center, RotorRadius - 4, angle);
            context.BeginFigure(start, true, true);
            context.ArcTo(Around(center, RotorRadius - 4, angle + 0.5), new Size(RotorRadius - 4, RotorRadius - 4), 0, false, SweepDirection.Clockwise, true, false);
        }

        baffle.Freeze();
        drawingContext.PushOpacity(0.75);
        drawingContext.DrawGeometry(Accent, null, baffle);
        drawingContext.Pop();
        drawingContext.DrawEllipse(Foreground, null, center, 3, 3);
    }

    private void DrawCentered(DrawingContext drawingContext, string text, Point center, Brush brush, double pixelsPerDip, double size = 11)
    {
        FormattedText formatted = new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, brush, pixelsPerDip);
        drawingContext.DrawText(formatted, new Point(center.X - (formatted.Width / 2), center.Y - (formatted.Height / 2)));
    }

    private void Subscribe(OrganLeslieSwitchViewModel? leslieSwitch)
    {
        if (_subscribed is not null)
        {
            _subscribed.PropertyChanged -= OnSwitchPropertyChanged;
        }

        _subscribed = leslieSwitch;
        if (leslieSwitch is not null)
        {
            leslieSwitch.PropertyChanged += OnSwitchPropertyChanged;
        }
    }

    private void OnSwitchPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        StartAnimation();
        InvalidateVisual();
    }

    private void SnapToTarget()
    {
        _hornRpm = Switch?.HornTargetRpm ?? 0.0;
        _drumRpm = Switch?.DrumTargetRpm ?? 0.0;
    }

    private void StartAnimation()
    {
        if (_isAnimating || !IsVisible)
        {
            return;
        }

        _isAnimating = true;
        _clock.Restart();
        _lastSeconds = 0.0;
        CompositionTarget.Rendering += OnRendering;
    }

    private void StopAnimation()
    {
        if (_isAnimating)
        {
            _isAnimating = false;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    // Drehzahl folgt dem Ziel mit derselben Trägheit wie der Klang (95 % nach der Rampenzeit).
    private static double Approach(double current, double target, double upSeconds, double downSeconds, double deltaSeconds)
    {
        double ramp = Math.Max(0.05, target > current ? upSeconds : downSeconds);
        return current + ((target - current) * (1.0 - Math.Exp(-RampSettleFactor * deltaSeconds / ramp)));
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double delta = Math.Clamp(now - _lastSeconds, 0.0, 0.1);
        _lastSeconds = now;
        if (Switch is { } leslieSwitch)
        {
            _hornRpm = Approach(_hornRpm, leslieSwitch.HornTargetRpm, leslieSwitch.HornRampUpSeconds, leslieSwitch.HornRampDownSeconds, delta);
            _drumRpm = Approach(_drumRpm, leslieSwitch.DrumTargetRpm, leslieSwitch.DrumRampUpSeconds, leslieSwitch.DrumRampDownSeconds, delta);
        }

        // Darstellung gebremst (ein Achtel), damit das Auge die Bewegung verfolgen kann.
        _hornAngle = (_hornAngle + (_hornRpm / 60.0 * delta / 8.0)) % 1.0;
        _drumAngle = (_drumAngle + (_drumRpm / 60.0 * delta / 8.0)) % 1.0;
        InvalidateVisual();

        // Stehen beide Rotoren und sollen stehen bleiben, ruht die Animation bis zum nächsten Schalten.
        if (_hornRpm < 0.05 && _drumRpm < 0.05 && (Switch?.HornTargetRpm ?? 0.0) <= 0.0 && (Switch?.DrumTargetRpm ?? 0.0) <= 0.0)
        {
            StopAnimation();
        }
    }
}
