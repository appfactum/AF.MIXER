using System.Collections;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.Model;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Übersicht in der Lane eines Gruppenbusses: die Clips aller enthaltenen Spuren als flache Balken (nur Anzeige).
/// Folgt Zoom und Bildlauf des Arrangements.
/// </summary>
public sealed class ClipSummaryLane : FrameworkElement
{
    /// <summary>Clips (MidiClipDefinition).</summary>
    public static readonly DependencyProperty ClipsProperty = DependencyProperty.Register(
        nameof(Clips), typeof(IEnumerable), typeof(ClipSummaryLane), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Farbe der Balken (Farbe des Busses).</summary>
    public static readonly DependencyProperty ClipBrushProperty = DependencyProperty.Register(
        nameof(ClipBrush), typeof(Brush), typeof(ClipSummaryLane), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Pixel je Schlag.</summary>
    public static readonly DependencyProperty PixelsPerBeatProperty = DependencyProperty.Register(
        nameof(PixelsPerBeat), typeof(double), typeof(ClipSummaryLane), new FrameworkPropertyMetadata(24.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Linker Rand in Schlägen.</summary>
    public static readonly DependencyProperty HorizontalOffsetBeatsProperty = DependencyProperty.Register(
        nameof(HorizontalOffsetBeats), typeof(double), typeof(ClipSummaryLane), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Clips.</summary>
    public IEnumerable? Clips
    {
        get => (IEnumerable?)GetValue(ClipsProperty);
        set => SetValue(ClipsProperty, value);
    }

    /// <summary>Farbe der Balken.</summary>
    public Brush ClipBrush
    {
        get => (Brush)GetValue(ClipBrushProperty);
        set => SetValue(ClipBrushProperty, value);
    }

    /// <summary>Pixel je Schlag.</summary>
    public double PixelsPerBeat
    {
        get => (double)GetValue(PixelsPerBeatProperty);
        set => SetValue(PixelsPerBeatProperty, value);
    }

    /// <summary>Linker Rand in Schlägen.</summary>
    public double HorizontalOffsetBeats
    {
        get => (double)GetValue(HorizontalOffsetBeatsProperty);
        set => SetValue(HorizontalOffsetBeatsProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (Clips is null || PixelsPerBeat <= 0)
        {
            return;
        }

        Brush fill = ClipBrush.Clone();
        fill.Opacity = 0.45;
        fill.Freeze();
        double top = Math.Round(ActualHeight * 0.3);
        double height = Math.Max(4, Math.Round(ActualHeight * 0.4));
        foreach (MidiClipDefinition clip in Clips.OfType<MidiClipDefinition>())
        {
            double left = (clip.StartBeat - HorizontalOffsetBeats) * PixelsPerBeat;
            double width = clip.LengthBeats * PixelsPerBeat;
            if (left + width < 0 || left > ActualWidth)
            {
                continue;
            }

            drawingContext.DrawRoundedRectangle(fill, null, new Rect(left, top, Math.Max(2, width - 1), height), 2, 2);
        }
    }
}
