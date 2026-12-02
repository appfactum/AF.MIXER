using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Hüllkurve eines FM-Operators zum Ziehen: vier Raten und vier Pegel wie beim DX7. Jeder Punkt lässt sich ziehen:
/// senkrecht = Pegel, waagerecht = Rate (weiter rechts = langsamer). Umschalttaste = fein, Doppelklick = Rate 99.
/// Die Zeitachse ist gestaucht (Wurzel), damit kurze und lange Stufen gleichzeitig lesbar sind.
/// </summary>
public sealed class FmEnvelopeEditor : FrameworkElement
{
    /// <summary>Die vier Stufen (Rate und Pegel, schreibbar).</summary>
    public static readonly DependencyProperty StagesProperty = DependencyProperty.Register(
        nameof(Stages), typeof(IReadOnlyList<FmEnvelopeStageViewModel>), typeof(FmEnvelopeEditor),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Kennung des Zustands (z. B. der Vorschau-Pfad): ändert er sich, wird neu gezeichnet.</summary>
    public static readonly DependencyProperty SignatureProperty = DependencyProperty.Register(
        nameof(Signature), typeof(string), typeof(FmEnvelopeEditor),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Linie.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(FmEnvelopeEditor), new FrameworkPropertyMetadata(Brushes.RoyalBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fläche unter der Linie.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(FmEnvelopeEditor), new FrameworkPropertyMetadata(Brushes.AliceBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Füllung der Griffe.</summary>
    public static readonly DependencyProperty HandleFillProperty = DependencyProperty.Register(
        nameof(HandleFill), typeof(Brush), typeof(FmEnvelopeEditor), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hilfslinien und Beschriftung.</summary>
    public static readonly DependencyProperty GuideBrushProperty = DependencyProperty.Register(
        nameof(GuideBrush), typeof(Brush), typeof(FmEnvelopeEditor), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double HoldSeconds = 0.6;
    private const double PaddingX = 10.0;
    private const double PaddingY = 12.0;
    private const double HandleRadius = 5.5;

    // Gezogener Punkt (1–3 = Stufen 1–3, 5 = Stufe 4 nach dem Loslassen) und gemerkter Zeitmaßstab.
    private int _dragPointIndex = -1;
    private double _dragTimeScale = 1.0;

    /// <summary>Die vier Stufen.</summary>
    public IReadOnlyList<FmEnvelopeStageViewModel>? Stages
    {
        get => (IReadOnlyList<FmEnvelopeStageViewModel>?)GetValue(StagesProperty);
        set => SetValue(StagesProperty, value);
    }

    /// <summary>Kennung des Zustands.</summary>
    public string Signature
    {
        get => (string)GetValue(SignatureProperty);
        set => SetValue(SignatureProperty, value);
    }

    /// <summary>Linie.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Fläche.</summary>
    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Griffe.</summary>
    public Brush HandleFill
    {
        get => (Brush)GetValue(HandleFillProperty);
        set => SetValue(HandleFillProperty, value);
    }

    /// <summary>Hilfslinien.</summary>
    public Brush GuideBrush
    {
        get => (Brush)GetValue(GuideBrushProperty);
        set => SetValue(GuideBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        List<Point>? points = ScreenPoints(out _);
        if (points is null)
        {
            return;
        }

        Pen guidePen = new(GuideBrush, 1) { DashStyle = DashStyles.Dash };
        guidePen.Freeze();
        double releaseX = points[4].X;
        drawingContext.DrawLine(guidePen, new Point(releaseX, PaddingY / 2), new Point(releaseX, ActualHeight - (PaddingY / 2)));
        Typeface typeface = new("Segoe UI");
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText releaseLabel = new(LocalizedReleaseLabel(), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 10.5, GuideBrush, pixelsPerDip);
        drawingContext.DrawText(releaseLabel, new Point(releaseX + 4, 2));

        StreamGeometry area = new();
        using (StreamGeometryContext context = area.Open())
        {
            double bottom = ActualHeight - PaddingY;
            context.BeginFigure(new Point(points[0].X, bottom), isFilled: true, isClosed: true);
            foreach (Point point in points)
            {
                context.LineTo(point, isStroked: true, isSmoothJoin: true);
            }

            context.LineTo(new Point(points[^1].X, bottom), isStroked: false, isSmoothJoin: false);
        }

        area.Freeze();
        Pen linePen = new(Stroke, 2);
        linePen.Freeze();
        drawingContext.PushOpacity(0.35);
        drawingContext.DrawGeometry(Fill, null, area);
        drawingContext.Pop();
        drawingContext.DrawGeometry(null, linePen, area);

        int[] handleIndices = [1, 2, 3, 5];
        foreach (int handleIndex in handleIndices)
        {
            double radius = handleIndex == _dragPointIndex ? HandleRadius + 1.5 : HandleRadius;
            drawingContext.DrawEllipse(HandleFill, linePen, points[handleIndex], radius, radius);
            FormattedText number = new((handleIndex == 5 ? 4 : handleIndex).ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, typeface, 10, GuideBrush, pixelsPerDip);
            drawingContext.DrawText(number, new Point(points[handleIndex].X - (number.Width / 2), Math.Max(0, points[handleIndex].Y - 20)));
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        List<Point>? points = ScreenPoints(out double timeScale);
        if (points is null || Stages is not { Count: 4 } stages)
        {
            return;
        }

        Point position = e.GetPosition(this);
        int nearest = -1;
        double nearestDistance = 14.0;
        foreach (int handleIndex in new[] { 1, 2, 3, 5 })
        {
            double distance = (points[handleIndex] - position).Length;
            if (distance < nearestDistance)
            {
                nearest = handleIndex;
                nearestDistance = distance;
            }
        }

        if (nearest < 0)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            stages[StageIndexOf(nearest)].Rate = 99;
            e.Handled = true;
            return;
        }

        _dragPointIndex = nearest;
        _dragTimeScale = timeScale;
        CaptureMouse();
        e.Handled = true;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragPointIndex < 0 || Stages is not { Count: 4 } stages)
        {
            return;
        }

        List<Point>? points = ScreenPoints(out _);
        if (points is null)
        {
            return;
        }

        Point position = e.GetPosition(this);
        int stageIndex = StageIndexOf(_dragPointIndex);
        bool isFine = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

        // Pegel aus der Höhe.
        double usableHeight = Math.Max(1, ActualHeight - (2 * PaddingY));
        double level = Math.Clamp((ActualHeight - PaddingY - position.Y) / usableHeight * 99.0, 0.0, 99.0);
        FmEnvelopeStageViewModel stage = stages[stageIndex];
        double newLevel = isFine ? stage.Level + Math.Sign(Math.Round(level) - stage.Level) : Math.Round(level);

        // Rate aus dem Abstand zum vorigen Punkt (gleicher Zeitmaßstab wie beim Anfassen).
        Point previous = points[_dragPointIndex - 1];
        double usableWidth = Math.Max(1, ActualWidth - (2 * PaddingX));
        double previousSeconds = Math.Pow((previous.X - PaddingX) / usableWidth * _dragTimeScale, 2.0);
        double newSeconds = Math.Pow((Math.Max(previous.X, position.X) - PaddingX) / usableWidth * _dragTimeScale, 2.0);
        double stageSeconds = Math.Max(0.0005, newSeconds - previousSeconds);
        double fromLevel = _dragPointIndex == 5 ? stages[2].Level : _dragPointIndex == 1 ? stages[3].Level : stages[stageIndex - 1].Level;
        double distance = Math.Max(1.0, Math.Abs(newLevel - fromLevel)) / 99.0;
        double rate = Math.Round(Math.Clamp(-8.0 * Math.Log2(stageSeconds / (distance * 40.0)), 0.0, 99.0));
        double newRate = isFine ? stage.Rate + Math.Sign(rate - stage.Rate) : rate;
        if (newRate != stage.Rate || newLevel != stage.Level)
        {
            stage.SetRateAndLevel(newRate, newLevel);
        }

        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragPointIndex >= 0)
        {
            _dragPointIndex = -1;
            ReleaseMouseCapture();
            InvalidateVisual();
        }
    }

    private static int StageIndexOf(int pointIndex) => pointIndex == 5 ? 3 : pointIndex - 1;

    private static string LocalizedReleaseLabel()
        => AF.Mixer.App.Services.LocalizationService.Instance["FmEditor_KeyReleased"];

    // Punkte: Start (L4), Ende der Stufen 1–3, Ende des Haltens, Ende von Stufe 4 – in Bildschirmkoordinaten.
    private List<Point>? ScreenPoints(out double timeScale)
    {
        timeScale = 1.0;
        if (Stages is not { Count: 4 } stages || ActualWidth < 40 || ActualHeight < 30)
        {
            return null;
        }

        int[] rates = [.. stages.Select(stage => (int)stage.Rate)];
        int[] levels = [.. stages.Select(stage => (int)stage.Level)];
        IReadOnlyList<(double Seconds, int Level)> points = FmEnvelopeShape.Points(rates, levels, HoldSeconds);
        timeScale = _dragPointIndex >= 0 ? _dragTimeScale : Math.Sqrt(Math.Max(0.01, points[^1].Seconds)) * 1.08;
        double usableWidth = Math.Max(1, ActualWidth - (2 * PaddingX));
        double usableHeight = Math.Max(1, ActualHeight - (2 * PaddingY));
        double scale = timeScale;
        return [.. points.Select(point => new Point(
            PaddingX + Math.Min(usableWidth, Math.Sqrt(point.Seconds) / scale * usableWidth),
            ActualHeight - PaddingY - (point.Level / 99.0 * usableHeight)))];
    }
}
