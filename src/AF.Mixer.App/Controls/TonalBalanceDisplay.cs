using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Assist;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Klangbalance im Master-Assistenten: Pegel je Oktave über die Frequenz (30 Hz – 16 kHz, ±15 dB) für Mix (grau), Ziel
/// (Akzent, gestrichelt) und mit Vorschlag (grün). Rosa Rauschen wäre die Nulllinie (nur Anzeige).
/// </summary>
public sealed class TonalBalanceDisplay : FrameworkElement
{
    /// <summary>Kurve des Mixes (32 Werte in dB).</summary>
    public static readonly DependencyProperty MixCurveProperty = Register(nameof(MixCurve));

    /// <summary>Kurve des Ziels.</summary>
    public static readonly DependencyProperty TargetCurveProperty = Register(nameof(TargetCurve));

    /// <summary>Kurve mit Vorschlag.</summary>
    public static readonly DependencyProperty ResultCurveProperty = Register(nameof(ResultCurve));

    private static readonly double[] Dashes = [3.0, 2.0];
    private static readonly double[] GridDecibels = [-12.0, -6.0, 0.0, 6.0, 12.0];
    private static readonly (double Hertz, string Text)[] GridFrequencies = [(100.0, "100"), (1_000.0, "1k"), (10_000.0, "10k")];

    private const double RangeDecibels = 15.0;
    private const double LeftMargin = 30.0;
    private const double BottomMargin = 16.0;

    /// <summary>Kurve des Mixes.</summary>
    public IReadOnlyList<double>? MixCurve
    {
        get => (IReadOnlyList<double>?)GetValue(MixCurveProperty);
        set => SetValue(MixCurveProperty, value);
    }

    /// <summary>Kurve des Ziels.</summary>
    public IReadOnlyList<double>? TargetCurve
    {
        get => (IReadOnlyList<double>?)GetValue(TargetCurveProperty);
        set => SetValue(TargetCurveProperty, value);
    }

    /// <summary>Kurve mit Vorschlag.</summary>
    public IReadOnlyList<double>? ResultCurve
    {
        get => (IReadOnlyList<double>?)GetValue(ResultCurveProperty);
        set => SetValue(ResultCurveProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        Brush background = TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Transparent;
        drawingContext.DrawRoundedRectangle(background, null, new Rect(RenderSize), 3, 3);
        double width = ActualWidth - LeftMargin - 8;
        double height = ActualHeight - BottomMargin - 8;
        if (width <= 10 || height <= 10)
        {
            return;
        }

        Brush textBrush = TryFindResource("Brush.Text.Secondary") as Brush ?? Brushes.Gray;
        Pen gridPen = new(TryFindResource("Brush.Lane.Line") as Brush ?? Brushes.LightGray, 1);
        gridPen.Freeze();
        Typeface typeface = new("Segoe UI");
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double Y(double decibels) => 4 + (height / 2) - (Math.Clamp(decibels, -RangeDecibels, RangeDecibels) / RangeDecibels * (height / 2));
        double X(double hertz) => LeftMargin + (Math.Log(hertz / 30.0) / Math.Log(16_000.0 / 30.0) * width);
        foreach (double decibels in GridDecibels)
        {
            double y = Math.Round(Y(decibels)) + 0.5;
            drawingContext.DrawLine(gridPen, new Point(LeftMargin, y), new Point(LeftMargin + width, y));
            FormattedText label = new(decibels.ToString("+0;−0;0", CultureInfo.CurrentCulture), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 10, textBrush, pixelsPerDip);
            drawingContext.DrawText(label, new Point(LeftMargin - label.Width - 4, y - (label.Height / 2)));
        }

        foreach ((double hertz, string text) in GridFrequencies)
        {
            double x = Math.Round(X(hertz)) + 0.5;
            drawingContext.DrawLine(gridPen, new Point(x, 4), new Point(x, 4 + height));
            FormattedText label = new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 10, textBrush, pixelsPerDip);
            drawingContext.DrawText(label, new Point(x - (label.Width / 2), 4 + height + 2));
        }

        DrawCurve(drawingContext, MixCurve, TryFindResource("Brush.Text.Secondary") as Brush ?? Brushes.Gray, 1.5, isDashed: false, X, Y);
        DrawCurve(drawingContext, TargetCurve, TryFindResource("Brush.Accent") as Brush ?? Brushes.SteelBlue, 2.0, isDashed: true, X, Y);
        DrawCurve(drawingContext, ResultCurve, TryFindResource("Brush.Status.Ok") as Brush ?? Brushes.SeaGreen, 2.0, isDashed: false, X, Y);
    }

    private static DependencyProperty Register(string name) => DependencyProperty.Register(
        name, typeof(IReadOnlyList<double>), typeof(TonalBalanceDisplay), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static void DrawCurve(DrawingContext drawingContext, IReadOnlyList<double>? curve, Brush brush, double thickness, bool isDashed, Func<double, double> x, Func<double, double> y)
    {
        if (curve is null || curve.Count != TonalBalance.BandCount)
        {
            return;
        }

        Pen pen = new(brush, thickness) { LineJoin = PenLineJoin.Round };
        if (isDashed)
        {
            pen.DashStyle = new DashStyle(Dashes, 0);
        }

        pen.Freeze();
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            for (int band = 0; band < curve.Count; band++)
            {
                Point point = new(x(TonalBalance.BandCenters[band]), y(curve[band]));
                if (band == 0)
                {
                    context.BeginFigure(point, isFilled: false, isClosed: false);
                }
                else
                {
                    context.LineTo(point, isStroked: true, isSmoothJoin: true);
                }
            }
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }
}
