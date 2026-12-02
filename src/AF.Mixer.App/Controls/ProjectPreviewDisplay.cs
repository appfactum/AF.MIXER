using System.Collections;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Projects;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Mini-Übersicht eines gespeicherten Stands in der Zeitreise: eine Zeile je Spur, die Clips als Balken in der
/// Spurfarbe über die ganze Songlänge (nur Anzeige).
/// </summary>
public sealed class ProjectPreviewDisplay : FrameworkElement
{
    /// <summary>Spuren (<see cref="PreviewLane"/>).</summary>
    public static readonly DependencyProperty LanesProperty = DependencyProperty.Register(
        nameof(Lanes), typeof(IEnumerable), typeof(ProjectPreviewDisplay), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double MaximumLaneHeight = 14.0;

    /// <summary>Spuren.</summary>
    public IEnumerable? Lanes
    {
        get => (IEnumerable?)GetValue(LanesProperty);
        set => SetValue(LanesProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        Rect bounds = new(RenderSize);
        Brush background = TryFindResource("Brush.Surface.Lane") as Brush ?? Brushes.Transparent;
        drawingContext.DrawRoundedRectangle(background, null, bounds, 3, 3);
        PreviewLane[] lanes = Lanes?.OfType<PreviewLane>().ToArray() ?? [];
        if (lanes.Length == 0 || ActualWidth <= 8 || ActualHeight <= 8)
        {
            return;
        }

        double inner = ActualWidth - 8;
        double laneHeight = Math.Min(MaximumLaneHeight, (ActualHeight - 8) / lanes.Length);
        double top = 4 + Math.Max(0, (ActualHeight - 8 - (laneHeight * lanes.Length)) / 2);
        Pen? separator = TryFindResource("Brush.Lane.Line") is Brush lineBrush ? new Pen(lineBrush, 1) : null;
        separator?.Freeze();
        for (int index = 0; index < lanes.Length; index++)
        {
            double laneTop = top + (index * laneHeight);
            if (index > 0 && separator is not null)
            {
                drawingContext.DrawLine(separator, new Point(4, Math.Round(laneTop) + 0.5), new Point(4 + inner, Math.Round(laneTop) + 0.5));
            }

            Brush clipBrush = TryFindResource(DesignTokenKeys.BrushKeyForToken(lanes[index].ColorToken)) as Brush ?? Brushes.Gray;
            double barHeight = Math.Max(2, laneHeight - 3);
            foreach ((double start, double length) in lanes[index].Clips)
            {
                Rect clip = new(4 + (start * inner), laneTop + 1.5, Math.Max(2, length * inner - 1), barHeight);
                drawingContext.DrawRoundedRectangle(clipBrush, null, clip, 2, 2);
            }
        }
    }
}
