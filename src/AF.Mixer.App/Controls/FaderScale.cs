using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// dB-Skala neben einem senkrechten Fader: Striche und Zahlen (+6, 0, −6 … −60) genau auf Höhe der Fader-Kappe.
/// Die Kappe läuft um ihre halbe Höhe eingerückt (<see cref="ThumbLength"/>), deshalb auch die Skala.
/// </summary>
public sealed class FaderScale : WpfElement
{
    /// <summary>Kleinster Wert des Faders.</summary>
    public static readonly StyledProperty<double> MinimumProperty = DependencyProperty.Register<FaderScale, double>(
        nameof(Minimum), new FrameworkPropertyMetadata(-60.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Größter Wert des Faders.</summary>
    public static readonly StyledProperty<double> MaximumProperty = DependencyProperty.Register<FaderScale, double>(
        nameof(Maximum), new FrameworkPropertyMetadata(6.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Höhe der Fader-Kappe (Einrückung oben und unten).</summary>
    public static readonly StyledProperty<double> ThumbLengthProperty = DependencyProperty.Register<FaderScale, double>(
        nameof(ThumbLength), new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Zahlen und Striche.</summary>
    public static readonly StyledProperty<Brush> ForegroundProperty = DependencyProperty.Register<FaderScale, Brush>(
        nameof(Foreground), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der 0-dB-Marke.</summary>
    public static readonly StyledProperty<Brush> UnityBrushProperty = DependencyProperty.Register<FaderScale, Brush>(
        nameof(UnityBrush), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Schriftgröße der Zahlen.</summary>
    public static readonly StyledProperty<double> FontSizeProperty = DependencyProperty.Register<FaderScale, double>(
        nameof(FontSize), new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    private static readonly double[] Marks = [6, 0, -6, -12, -18, -24, -36, -48, -60];

    /// <summary>Kleinster Wert.</summary>
    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    /// <summary>Größter Wert.</summary>
    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    /// <summary>Höhe der Fader-Kappe.</summary>
    public double ThumbLength
    {
        get => (double)GetValue(ThumbLengthProperty);
        set => SetValue(ThumbLengthProperty, value);
    }

    /// <summary>Farbe.</summary>
    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Farbe der 0-dB-Marke.</summary>
    public Brush UnityBrush
    {
        get => (Brush)GetValue(UnityBrushProperty);
        set => SetValue(UnityBrushProperty, value);
    }

    /// <summary>Schriftgröße.</summary>
    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(FontSize * 2.4, 0);

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double range = Maximum - Minimum;
        double travel = ActualHeight - ThumbLength;
        if (range <= 0 || travel <= 0)
        {
            return;
        }

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Typeface typeface = new(FontFamily.Default, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        Pen tickPen = new(Foreground, 1.0);
        Pen unityPen = new(UnityBrush, 1.5);
        double lastLabelY = double.NegativeInfinity;
        foreach (double mark in Marks)
        {
            if (mark < Minimum || mark > Maximum)
            {
                continue;
            }

            double y = Math.Round((ThumbLength / 2.0) + ((Maximum - mark) / range * travel)) + 0.5;
            bool isUnity = mark == 0;
            drawingContext.DrawLine(isUnity ? unityPen : tickPen, new Point(ActualWidth - (isUnity ? 7 : 4), y), new Point(ActualWidth, y));

            // Zahlen nicht übereinander (kurzer Fader): nur wenn genug Abstand.
            if (y - lastLabelY < FontSize + 1)
            {
                continue;
            }

            string label = mark > 0 ? "+" + mark.ToString(CultureInfo.CurrentCulture) : mark < 0 ? "−" + (-mark).ToString(CultureInfo.CurrentCulture) : "0";
            FormattedText text = new(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, FontSize, isUnity ? UnityBrush : Foreground, pixelsPerDip);
            drawingContext.DrawText(text, new Point(ActualWidth - 9 - text.Width, y - (text.Height / 2.0)));
            lastLabelY = y;
        }
    }
}
