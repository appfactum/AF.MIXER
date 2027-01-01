using System.Windows;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Gleich breite und gleich hohe Kästen nebeneinander auf dem Raster der Instrument-Fenster. Geht die Breite nicht auf,
/// wird der Abstand dazwischen einen Rasterschritt größer: Außen schließen die Kästen bündig ab.
/// </summary>
public sealed class GridColumns : WpfPanel
{
    private const double Gap = EditorLayoutViewModel.GridSize;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        bool isUnbounded = double.IsInfinity(availableSize.Width);
        double columnWidth = isUnbounded ? double.PositiveInfinity : columnWidthFor(availableSize.Width);
        double widest = 0.0;
        double highest = 0.0;
        foreach (UIElement child in Children)
        {
            child.Measure(new Size(columnWidth, double.PositiveInfinity));
            widest = Math.Max(widest, child.DesiredSize.Width);
            highest = Math.Max(highest, child.DesiredSize.Height);
        }

        double width = isUnbounded ? (Children.Count * (widest + Gap)) - Gap : availableSize.Width;
        return new Size(Math.Max(0.0, width), EditorLayoutViewModel.SnapUp(highest));
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        double columnWidth = columnWidthFor(finalSize.Width);
        double stride = Children.Count > 1 ? (finalSize.Width - columnWidth) / (Children.Count - 1) : 0.0;
        for (int childIndex = 0; childIndex < Children.Count; childIndex++)
        {
            Children[childIndex].Arrange(new Rect(EditorLayoutViewModel.Snap(childIndex * stride), 0.0, columnWidth, finalSize.Height));
        }

        return finalSize;
    }

    private double columnWidthFor(double width)
    {
        int count = Math.Max(1, Children.Count);
        return Math.Max(0.0, EditorLayoutViewModel.SnapDown((width - ((count - 1) * Gap)) / count));
    }
}
