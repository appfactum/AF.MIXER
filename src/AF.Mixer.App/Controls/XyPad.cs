using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// X/Y-Pad von AF Mono, AF Organ, AF Keys und AF Wave: Ziehen steuert X und Y, das Mausrad die dritte Achse Z (als Ring um
/// den Punkt), Pfeiltasten verschieben fein. Eine kurze, verblassende Spur zeigt die Bewegung. Beim Loslassen federt der
/// Punkt – je nach Klang – zur Mitte oder zum Startpunkt zurück. Im Morph-Modus stehen die Namen der vier Klang-Ecken in den
/// Ecken. Im Physik-Modus wird der Punkt zur rollenden Kugel: Höhenlinien zeigen Hügel oder Mulde, Schnippen stößt sie an.
/// </summary>
public sealed class XyPad : FrameworkElement
{
    /// <summary>Modell des Pads.</summary>
    public static readonly DependencyProperty PadProperty = DependencyProperty.Register(
        nameof(Pad), typeof(SoundPadViewModel), typeof(XyPad), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>X 0 … 1 (zum Neuzeichnen gebunden).</summary>
    public static readonly DependencyProperty XProperty = DependencyProperty.Register(
        nameof(X), typeof(double), typeof(XyPad), new FrameworkPropertyMetadata(0.5, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Y 0 … 1.</summary>
    public static readonly DependencyProperty YProperty = DependencyProperty.Register(
        nameof(Y), typeof(double), typeof(XyPad), new FrameworkPropertyMetadata(0.5, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Z 0 … 1.</summary>
    public static readonly DependencyProperty ZProperty = DependencyProperty.Register(
        nameof(Z), typeof(double), typeof(XyPad), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Namen der Ecken (links unten, rechts unten, links oben, rechts oben); leer = keine Beschriftung.</summary>
    public static readonly DependencyProperty CornerNamesProperty = DependencyProperty.Register(
        nameof(CornerNames), typeof(IReadOnlyList<string>), typeof(XyPad), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Ecken beschriften (Morph-Modus).</summary>
    public static readonly DependencyProperty ShowsCornersProperty = DependencyProperty.Register(
        nameof(ShowsCorners), typeof(bool), typeof(XyPad), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Beschriftung der X-Achse (unten rechts).</summary>
    public static readonly DependencyProperty XLabelProperty = DependencyProperty.Register(
        nameof(XLabel), typeof(string), typeof(XyPad), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Beschriftung der Y-Achse (oben links).</summary>
    public static readonly DependencyProperty YLabelProperty = DependencyProperty.Register(
        nameof(YLabel), typeof(string), typeof(XyPad), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hinweis in der Mitte, solange die Maus nicht über dem Pad ist.</summary>
    public static readonly DependencyProperty HintTextProperty = DependencyProperty.Register(
        nameof(HintText), typeof(string), typeof(XyPad), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Tonleiter-Felder (true = Grundton); leer = normales Raster.</summary>
    public static readonly DependencyProperty ScaleZonesProperty = DependencyProperty.Register(
        nameof(ScaleZones), typeof(IReadOnlyList<bool>), typeof(XyPad), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Punkt zeigen (ohne HOLD nur beim Drücken).</summary>
    public static readonly DependencyProperty ShowsPointProperty = DependencyProperty.Register(
        nameof(ShowsPoint), typeof(bool), typeof(XyPad), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hügel oder Mulde des Physik-Modus (Höhe 0 = nichts zeichnen).</summary>
    public static readonly DependencyProperty SurfaceProperty = DependencyProperty.Register(
        nameof(Surface), typeof(PadSurface), typeof(XyPad), new FrameworkPropertyMetadata(default(PadSurface), FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Physik-Modus: das Pad rechnet die rollende Kugel in jedem Bild weiter.</summary>
    public static readonly DependencyProperty IsPhysicsProperty = DependencyProperty.Register(
        nameof(IsPhysics), typeof(bool), typeof(XyPad), new FrameworkPropertyMetadata(false, OnIsPhysicsChanged));

    /// <summary>Fläche.</summary>
    public static readonly DependencyProperty BackgroundProperty = DependencyProperty.Register(
        nameof(Background), typeof(Brush), typeof(XyPad), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Punkt, Ring und Spur.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(XyPad), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Raster und Beschriftung.</summary>
    public static readonly DependencyProperty GuideBrushProperty = DependencyProperty.Register(
        nameof(GuideBrush), typeof(Brush), typeof(XyPad), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double Inset = 10.0;
    private const double DotRadius = 7.0;
    private const double TrailSeconds = 0.7;
    private const double TrailWidth = 5.0;
    private const double MinimumTrailStep = 0.004;
    private const double KeyStep = 0.02;

    // Spur in Pad-Werten (0 … 1, schon auf die Fläche begrenzt), damit sie nie über den Rand hinaus zeichnet.
    private readonly List<(Point Value, double Time)> _trail = [];
    private readonly global::AF.Mixer.ViewModels.Film.FilmStopwatch _clock = global::AF.Mixer.ViewModels.Film.FilmStopwatch.StartNew();
    private bool _isDragging;
    private bool _isAnimating;
    private Point _springFrom;
    private Point _springTo;
    private double _springStart;
    private double _springSeconds;
    private bool _isRendering;
    private double _lastFrameTime = double.NaN;

    /// <summary>Erzeugt das Pad.</summary>
    public XyPad()
    {
        Focusable = true;
        FocusVisualStyle = null;
        Cursor = Cursors.Cross;
        Unloaded += (_, _) => StopRendering();
        Loaded += (_, _) =>
        {
            if (IsPhysics)
            {
                StartRendering();
            }
        };
    }

    /// <summary>Modell.</summary>
    public SoundPadViewModel? Pad
    {
        get => (SoundPadViewModel?)GetValue(PadProperty);
        set => SetValue(PadProperty, value);
    }

    /// <summary>X.</summary>
    public double X
    {
        get => (double)GetValue(XProperty);
        set => SetValue(XProperty, value);
    }

    /// <summary>Y.</summary>
    public double Y
    {
        get => (double)GetValue(YProperty);
        set => SetValue(YProperty, value);
    }

    /// <summary>Z.</summary>
    public double Z
    {
        get => (double)GetValue(ZProperty);
        set => SetValue(ZProperty, value);
    }

    /// <summary>Namen der Ecken.</summary>
    public IReadOnlyList<string>? CornerNames
    {
        get => (IReadOnlyList<string>?)GetValue(CornerNamesProperty);
        set => SetValue(CornerNamesProperty, value);
    }

    /// <summary>Ecken beschriften.</summary>
    public bool ShowsCorners
    {
        get => (bool)GetValue(ShowsCornersProperty);
        set => SetValue(ShowsCornersProperty, value);
    }

    /// <summary>Beschriftung der X-Achse.</summary>
    public string XLabel
    {
        get => (string)GetValue(XLabelProperty);
        set => SetValue(XLabelProperty, value);
    }

    /// <summary>Beschriftung der Y-Achse.</summary>
    public string YLabel
    {
        get => (string)GetValue(YLabelProperty);
        set => SetValue(YLabelProperty, value);
    }

    /// <summary>Hinweis in der Mitte.</summary>
    public string HintText
    {
        get => (string)GetValue(HintTextProperty);
        set => SetValue(HintTextProperty, value);
    }

    /// <summary>Tonleiter-Felder.</summary>
    public IReadOnlyList<bool>? ScaleZones
    {
        get => (IReadOnlyList<bool>?)GetValue(ScaleZonesProperty);
        set => SetValue(ScaleZonesProperty, value);
    }

    /// <summary>Punkt zeigen.</summary>
    public bool ShowsPoint
    {
        get => (bool)GetValue(ShowsPointProperty);
        set => SetValue(ShowsPointProperty, value);
    }

    /// <summary>Hügel oder Mulde.</summary>
    public PadSurface Surface
    {
        get => (PadSurface)GetValue(SurfaceProperty);
        set => SetValue(SurfaceProperty, value);
    }

    /// <summary>Physik-Modus.</summary>
    public bool IsPhysics
    {
        get => (bool)GetValue(IsPhysicsProperty);
        set => SetValue(IsPhysicsProperty, value);
    }

    /// <summary>Fläche.</summary>
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Punkt und Spur.</summary>
    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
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
        drawingContext.DrawRoundedRectangle(Background, null, bounds, 4, 4);
        Rect area = Area();
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        // Alles Folgende bleibt innerhalb der abgerundeten Fläche.
        drawingContext.PushClip(new RectangleGeometry(bounds, 8, 8));

        // Raster: Achtel, Mitte gestrichelt. Im Tonleiter-Modus senkrecht ein Feld je Ton, Grundtöne getönt.
        Pen gridPen = new(GuideBrush, 1) { DashStyle = DashStyles.Solid };
        Pen centerPen = new(GuideBrush, 1) { DashStyle = DashStyles.Dash };
        drawingContext.PushOpacity(0.35);
        for (int line = 1; line < 8; line++)
        {
            double y = area.Top + (area.Height * line / 8.0);
            drawingContext.DrawLine(line == 4 ? centerPen : gridPen, new Point(area.Left, y), new Point(area.Right, y));
        }

        if (ScaleZones is { Count: > 0 } zones)
        {
            double zoneWidth = area.Width / zones.Count;
            for (int zone = 0; zone < zones.Count; zone++)
            {
                double left = area.Left + (zone * zoneWidth);
                if (zones[zone])
                {
                    drawingContext.PushOpacity(0.45);
                    drawingContext.DrawRectangle(Accent, null, new Rect(left, area.Top, zoneWidth, area.Height));
                    drawingContext.Pop();
                }

                if (zone > 0)
                {
                    drawingContext.DrawLine(gridPen, new Point(left, area.Top), new Point(left, area.Bottom));
                }
            }
        }
        else
        {
            for (int line = 1; line < 8; line++)
            {
                double x = area.Left + (area.Width * line / 8.0);
                drawingContext.DrawLine(line == 4 ? centerPen : gridPen, new Point(x, area.Top), new Point(x, area.Bottom));
            }
        }

        drawingContext.Pop();
        DrawSurface(drawingContext, area);

        if (!ShowsCorners)
        {
            DrawText(drawingContext, YLabel, new Point(area.Left + 4, area.Top + 4), HorizontalAlignment.Left, VerticalAlignment.Top);
            DrawText(drawingContext, XLabel, new Point(area.Right - 4, area.Bottom - 4), HorizontalAlignment.Right, VerticalAlignment.Bottom);
        }

        if (!IsMouseOver && !_isDragging && !string.IsNullOrEmpty(HintText))
        {
            DrawText(drawingContext, HintText, new Point(area.Left + (area.Width / 2), area.Top + (area.Height / 2) - 8), HorizontalAlignment.Center, VerticalAlignment.Top);
        }

        if (ShowsCorners && CornerNames is { Count: 4 } names)
        {
            DrawText(drawingContext, names[0], new Point(area.Left + 4, area.Bottom - 4), HorizontalAlignment.Left, VerticalAlignment.Bottom);
            DrawText(drawingContext, names[1], new Point(area.Right - 4, area.Bottom - 4), HorizontalAlignment.Right, VerticalAlignment.Bottom);
            DrawText(drawingContext, names[2], new Point(area.Left + 4, area.Top + 4), HorizontalAlignment.Left, VerticalAlignment.Top);
            DrawText(drawingContext, names[3], new Point(area.Right - 4, area.Top + 4), HorizontalAlignment.Right, VerticalAlignment.Top);
        }

        DrawTrail(drawingContext);
        if (!ShowsPoint)
        {
            drawingContext.Pop();
            return;
        }

        Point dot = ToPoint(X, Y);
        double z = Math.Clamp(Z, 0.0, 1.0);

        // Feine Hilfslinien vom Punkt zu den Achsen.
        Pen guidePen = new(Accent, 1.0) { DashStyle = DashStyles.Dot };
        drawingContext.PushOpacity(_isDragging ? 0.55 : 0.3);
        drawingContext.DrawLine(guidePen, new Point(dot.X, area.Bottom), new Point(dot.X, dot.Y + DotRadius));
        drawingContext.DrawLine(guidePen, new Point(area.Left, dot.Y), new Point(dot.X - DotRadius, dot.Y));
        drawingContext.Pop();

        // Lichthof beim Ziehen, Ring für Z, dann der Punkt.
        if (_isDragging)
        {
            drawingContext.PushOpacity(0.18);
            drawingContext.DrawEllipse(Accent, null, dot, DotRadius * 2.6, DotRadius * 2.6);
            drawingContext.Pop();
            drawingContext.PushOpacity(0.3);
            drawingContext.DrawEllipse(Accent, null, dot, DotRadius * 1.7, DotRadius * 1.7);
            drawingContext.Pop();
        }

        double ringRadius = DotRadius + 4.0 + (z * 26.0);
        drawingContext.PushOpacity(0.3 + (0.45 * z));
        drawingContext.DrawEllipse(null, new Pen(Accent, 1.5 + (1.5 * z)), dot, ringRadius, ringRadius);
        drawingContext.Pop();
        drawingContext.DrawEllipse(Accent, new Pen(Background, 2.0), dot, DotRadius, DotRadius);
        drawingContext.Pop();

        if (IsKeyboardFocused)
        {
            drawingContext.DrawRoundedRectangle(null, new Pen(Accent, 1.5), new Rect(1, 1, Math.Max(0, ActualWidth - 2), Math.Max(0, ActualHeight - 2)), 4, 4);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Pad is not { } pad)
        {
            return;
        }

        Focus();
        StopSpring();
        _isDragging = true;
        CaptureMouse();
        (double x, double y) = ToValues(e.GetPosition(this));
        pad.Press(x, y);
        AddTrail(x, y);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_isDragging || Pad is not { } pad)
        {
            return;
        }

        (double x, double y) = ToValues(e.GetPosition(this));
        pad.Drag(x, y);
        AddTrail(x, y);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_isDragging)
        {
            return;
        }

        _isDragging = false;
        ReleaseMouseCapture();
        (double X, double Y)? target = Pad?.Release();
        if (target is { } springTarget)
        {
            StartSpring(springTarget.X, springTarget.Y);
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_isDragging)
        {
            _isDragging = false;
            Pad?.ReleaseHeldNote();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        Pad?.NudgeZ(Math.Sign(e.Delta));
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Pad is not { } pad)
        {
            return;
        }

        double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? KeyStep / 4.0 : KeyStep;
        switch (e.Key)
        {
            case Key.Left:
                pad.MoveTo(pad.X - step, pad.Y);
                break;
            case Key.Right:
                pad.MoveTo(pad.X + step, pad.Y);
                break;
            case Key.Up:
                pad.MoveTo(pad.X, pad.Y + step);
                break;
            case Key.Down:
                pad.MoveTo(pad.X, pad.Y - step);
                break;
            case Key.PageUp:
                pad.NudgeZ(1);
                break;
            case Key.PageDown:
                pad.NudgeZ(-1);
                break;
            default:
                return;
        }

        e.Handled = true;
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

    private Rect Area() => new(Inset, Inset, Math.Max(0, ActualWidth - (2 * Inset)), Math.Max(0, ActualHeight - (2 * Inset)));

    private Point ToPoint(double x, double y)
    {
        Rect area = Area();
        return new Point(area.Left + (Math.Clamp(x, 0.0, 1.0) * area.Width), area.Bottom - (Math.Clamp(y, 0.0, 1.0) * area.Height));
    }

    private (double X, double Y) ToValues(Point point)
    {
        Rect area = Area();
        double x = area.Width > 0 ? (point.X - area.Left) / area.Width : 0.5;
        double y = area.Height > 0 ? (area.Bottom - point.Y) / area.Height : 0.5;
        return (Math.Clamp(x, 0.0, 1.0), Math.Clamp(y, 0.0, 1.0));
    }

    private void DrawText(DrawingContext drawingContext, string? text, Point anchor, HorizontalAlignment horizontal, VerticalAlignment vertical)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        FormattedText formatted = new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, GuideBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = Math.Max(20, (ActualWidth / 2) - 12),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        double left = horizontal switch
        {
            HorizontalAlignment.Right => anchor.X - formatted.Width,
            HorizontalAlignment.Center => anchor.X - (formatted.Width / 2),
            _ => anchor.X,
        };
        double top = vertical == VerticalAlignment.Bottom ? anchor.Y - formatted.Height : anchor.Y;
        drawingContext.DrawText(formatted, new Point(left, top));
    }

    private void AddTrail(double x, double y)
    {
        double now = _clock.Elapsed.TotalSeconds;
        Point value = new(x, y);
        if (_trail.Count == 0 || (_trail[^1].Value - value).Length >= MinimumTrailStep)
        {
            _trail.Add((value, now));
        }

        _trail.RemoveAll(entry => now - entry.Time > TrailSeconds);
        StartRendering();
    }

    // Geglättete Spur (Kurven durch die Mittelpunkte), zum Ende hin schmaler und blasser, mit weichem Schein darunter.
    private void DrawTrail(DrawingContext drawingContext)
    {
        if (_trail.Count < 2)
        {
            return;
        }

        double now = _clock.Elapsed.TotalSeconds;
        Point[] points = [.. _trail.Select(entry => ToPoint(entry.Value.X, entry.Value.Y))];
        for (int pass = 0; pass < 2; pass++)
        {
            bool isGlow = pass == 0;
            for (int index = 1; index < points.Length; index++)
            {
                double freshness = Math.Clamp(1.0 - ((now - _trail[index].Time) / TrailSeconds), 0.0, 1.0);
                if (freshness <= 0.0)
                {
                    continue;
                }

                Point start = index == 1 ? points[0] : Midpoint(points[index - 2], points[index - 1]);
                Point control = points[index - 1];
                Point end = Midpoint(points[index - 1], points[index]);
                StreamGeometry segment = new();
                using (StreamGeometryContext context = segment.Open())
                {
                    context.BeginFigure(start, false, false);
                    context.QuadraticBezierTo(control, end, true, true);
                }

                segment.Freeze();
                double eased = freshness * freshness;
                double width = isGlow ? TrailWidth * 3.0 * (0.4 + (0.6 * freshness)) : TrailWidth * (0.2 + (0.8 * freshness));
                Pen pen = new(Accent, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                drawingContext.PushOpacity(isGlow ? 0.12 * eased : 0.85 * eased);
                drawingContext.DrawGeometry(null, pen, segment);
                drawingContext.Pop();
            }
        }
    }

    // Höhenlinien der Erhebung: durchgezogen beim Hügel, gestrichelt bei der Mulde, dazu ein weicher Schein.
    private void DrawSurface(DrawingContext drawingContext, Rect area)
    {
        PadSurface surface = Surface;
        if (Math.Abs(surface.Height) < 0.01)
        {
            return;
        }

        Point center = ToPoint(surface.X, surface.Y);
        double radiusX = surface.Radius * area.Width;
        double radiusY = surface.Radius * area.Height;
        double strength = Math.Abs(surface.Height);
        if (Accent is SolidColorBrush accent)
        {
            Color color = accent.Color;
            RadialGradientBrush glow = new(Color.FromArgb((byte)(70 * strength), color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B));
            if (surface.Height < 0.0)
            {
                // Mulde: innen dunkel, der Schein liegt am Rand.
                glow.GradientStops[0].Offset = 0.55;
                glow.GradientStops.Insert(0, new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 0.0));
                glow.GradientStops[1].Color = Color.FromArgb((byte)(45 * strength), color.R, color.G, color.B);
            }

            glow.Freeze();
            drawingContext.DrawEllipse(glow, null, center, radiusX, radiusY);
        }

        Pen contour = new(Accent, 1.0) { DashStyle = surface.Height < 0.0 ? DashStyles.Dash : DashStyles.Solid };
        contour.Freeze();
        for (int ring = 1; ring <= 3; ring++)
        {
            double fraction = ring / 3.0;
            drawingContext.PushOpacity((0.12 + (0.3 * strength)) * (surface.Height > 0.0 ? 1.15 - fraction : 0.3 + (fraction * 0.7)));
            drawingContext.DrawEllipse(null, contour, center, radiusX * fraction, radiusY * fraction);
            drawingContext.Pop();
        }
    }

    private static void OnIsPhysicsChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        if (owner is XyPad pad && (bool)e.NewValue && pad.IsLoaded)
        {
            pad.StartRendering();
        }
    }

    private static Point Midpoint(Point first, Point second) => new((first.X + second.X) / 2, (first.Y + second.Y) / 2);

    private void StartSpring(double targetX, double targetY)
    {
        _springFrom = new Point(X, Y);
        _springTo = new Point(targetX, targetY);
        _springStart = _clock.Elapsed.TotalSeconds;
        _springSeconds = Math.Max(0.02, (Pad?.SpringMilliseconds ?? 300.0) / 1_000.0);
        _isAnimating = true;
        StartRendering();
    }

    private void StopSpring() => _isAnimating = false;

    private void StartRendering()
    {
        if (!_isRendering)
        {
            _isRendering = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void StopRendering()
    {
        if (_isRendering)
        {
            _isRendering = false;
            _lastFrameTime = double.NaN;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    // Pro Bild: Spur verblassen lassen und das Zurückfedern weiterführen (weich auslaufend).
    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double frameSeconds = double.IsNaN(_lastFrameTime) ? 0.0 : Math.Clamp(now - _lastFrameTime, 0.0, 0.1);
        _lastFrameTime = now;
        bool isRolling = false;
        if (IsPhysics && Pad is { } physicsPad)
        {
            // Physik: die Kugel rollt weiter; ihre Bahn bekommt dieselbe Spur wie eine Handbewegung.
            isRolling = physicsPad.StepPhysics(frameSeconds);
            if (isRolling && !_isDragging)
            {
                AddTrail(physicsPad.X, physicsPad.Y);
            }
        }

        if (_isAnimating && Pad is { } pad)
        {
            double progress = Math.Clamp((now - _springStart) / _springSeconds, 0.0, 1.0);
            double eased = 1.0 - Math.Pow(1.0 - progress, 3.0);
            double x = _springFrom.X + ((_springTo.X - _springFrom.X) * eased);
            double y = _springFrom.Y + ((_springTo.Y - _springFrom.Y) * eased);
            pad.MoveTo(x, y);
            if (progress >= 1.0)
            {
                _isAnimating = false;
            }
        }

        bool hadTrail = _trail.Count > 0;
        _trail.RemoveAll(entry => now - entry.Time > TrailSeconds);
        if (_isAnimating || _isDragging || hadTrail || isRolling)
        {
            InvalidateVisual();
        }

        if (!_isAnimating && !_isDragging && _trail.Count == 0 && !IsPhysics)
        {
            StopRendering();
        }
    }
}
