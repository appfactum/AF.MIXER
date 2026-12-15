using System.Windows;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Wellenform einer Audiodatei im Reiter „Sequenz“ eines Audio-Körpers, mit dem Ausschnitt, den der Loop spielt
/// (reicht er über das Dateiende, läuft er am Anfang weiter).
/// </summary>
public sealed class PlaygroundAudioWaveform : FrameworkElement
{
    /// <summary>Min/Max-Paare der Datei (−1 … 1).</summary>
    public static readonly DependencyProperty PeaksProperty = DependencyProperty.Register(
        nameof(Peaks), typeof(IReadOnlyList<float>), typeof(PlaygroundAudioWaveform), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Beginn des Ausschnitts (Anteil der Datei).</summary>
    public static readonly DependencyProperty RegionStartProperty = DependencyProperty.Register(
        nameof(RegionStart), typeof(double), typeof(PlaygroundAudioWaveform), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Länge des Ausschnitts (Anteil der Datei).</summary>
    public static readonly DependencyProperty RegionLengthProperty = DependencyProperty.Register(
        nameof(RegionLength), typeof(double), typeof(PlaygroundAudioWaveform), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Wellenform.</summary>
    public static readonly DependencyProperty WaveBrushProperty = DependencyProperty.Register(
        nameof(WaveBrush), typeof(Brush), typeof(PlaygroundAudioWaveform), new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe des Ausschnitts.</summary>
    public static readonly DependencyProperty RegionBrushProperty = DependencyProperty.Register(
        nameof(RegionBrush), typeof(Brush), typeof(PlaygroundAudioWaveform), new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Hintergrund.</summary>
    public static readonly DependencyProperty BackgroundBrushProperty = DependencyProperty.Register(
        nameof(BackgroundBrush), typeof(Brush), typeof(PlaygroundAudioWaveform), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double RegionOpacity = 0.18;
    private const double OutsideOpacity = 0.45;

    /// <summary>Min/Max-Paare der Datei.</summary>
    public IReadOnlyList<float>? Peaks
    {
        get => (IReadOnlyList<float>?)GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    /// <summary>Beginn des Ausschnitts.</summary>
    public double RegionStart
    {
        get => (double)GetValue(RegionStartProperty);
        set => SetValue(RegionStartProperty, value);
    }

    /// <summary>Länge des Ausschnitts.</summary>
    public double RegionLength
    {
        get => (double)GetValue(RegionLengthProperty);
        set => SetValue(RegionLengthProperty, value);
    }

    /// <summary>Farbe der Wellenform.</summary>
    public Brush WaveBrush
    {
        get => (Brush)GetValue(WaveBrushProperty);
        set => SetValue(WaveBrushProperty, value);
    }

    /// <summary>Farbe des Ausschnitts.</summary>
    public Brush RegionBrush
    {
        get => (Brush)GetValue(RegionBrushProperty);
        set => SetValue(RegionBrushProperty, value);
    }

    /// <summary>Hintergrund.</summary>
    public Brush BackgroundBrush
    {
        get => (Brush)GetValue(BackgroundBrushProperty);
        set => SetValue(BackgroundBrushProperty, value);
    }

    /// <summary>Zeichnet Hintergrund, Ausschnitt und Wellenform.</summary>
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 2 || height <= 2)
        {
            return;
        }

        drawingContext.DrawRoundedRectangle(BackgroundBrush, null, new Rect(0, 0, width, height), 6, 6);

        // Ausschnitt des Loops; über das Ende hinaus geht es am Anfang weiter.
        double start = Math.Clamp(RegionStart, 0.0, 1.0);
        double length = Math.Max(0.0, RegionLength);
        drawingContext.PushOpacity(RegionOpacity);
        double firstEnd = Math.Min(1.0, start + length);
        drawingContext.DrawRectangle(RegionBrush, null, new Rect(start * width, 0, (firstEnd - start) * width, height));
        if (start + length > 1.0)
        {
            drawingContext.DrawRectangle(RegionBrush, null, new Rect(0, 0, Math.Min(1.0, start + length - 1.0) * width, height));
        }

        drawingContext.Pop();
        Pen edge = new(RegionBrush, 2.0);
        edge.Freeze();
        drawingContext.DrawLine(edge, new Point(start * width, 0), new Point(start * width, height));

        if (Peaks is not { Count: >= 4 } peaks)
        {
            return;
        }

        int count = peaks.Count / 2;
        double middle = height / 2.0;
        double half = (height / 2.0) - 2.0;
        StreamGeometry geometry = new();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(new Point(0, middle - (peaks[1] * half)), true, true);
            for (int peakIndex = 1; peakIndex < count; peakIndex++)
            {
                context.LineTo(new Point(width * peakIndex / (count - 1.0), middle - (peaks[(peakIndex * 2) + 1] * half)), true, false);
            }

            for (int peakIndex = count - 1; peakIndex >= 0; peakIndex--)
            {
                context.LineTo(new Point(width * peakIndex / (count - 1.0), middle - (peaks[peakIndex * 2] * half)), true, false);
            }
        }

        geometry.Freeze();
        drawingContext.PushOpacity(length >= 1.0 ? 1.0 : OutsideOpacity);
        drawingContext.DrawGeometry(WaveBrush, null, geometry);
        drawingContext.Pop();
    }
}
