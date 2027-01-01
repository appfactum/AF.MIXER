using System.Windows;
using System.Windows.Controls;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Legt Karten in Spalten (UI-Richtlinien: Einstellungen in zwei Spalten): jede Karte kommt in die gerade kürzeste
/// Spalte, die Zahl der Spalten richtet sich nach der Breite (mindestens <see cref="MinimumColumnWidth"/> je Spalte).
/// </summary>
public sealed class MasonryPanel : Panel
{
    /// <summary>Kleinste Breite einer Spalte.</summary>
    public static readonly DependencyProperty MinimumColumnWidthProperty = DependencyProperty.Register(
        nameof(MinimumColumnWidth), typeof(double), typeof(MasonryPanel), new FrameworkPropertyMetadata(420.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Höchstzahl der Spalten.</summary>
    public static readonly DependencyProperty MaximumColumnsProperty = DependencyProperty.Register(
        nameof(MaximumColumns), typeof(int), typeof(MasonryPanel), new FrameworkPropertyMetadata(2, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Abstand zwischen Karten (waagerecht und senkrecht).</summary>
    public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(
        nameof(Spacing), typeof(double), typeof(MasonryPanel), new FrameworkPropertyMetadata(16.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Die Spaltenbreite ist immer ein Vielfaches davon (Raster der Instrument-Fenster); 0 = beliebig.</summary>
    public static readonly DependencyProperty WidthStepProperty = DependencyProperty.Register(
        nameof(WidthStep), typeof(double), typeof(MasonryPanel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private readonly List<(int Column, double Top)> _placements = [];
    private int _measuredColumns = 1;

    /// <summary>Kleinste Breite einer Spalte.</summary>
    public double MinimumColumnWidth
    {
        get => (double)GetValue(MinimumColumnWidthProperty);
        set => SetValue(MinimumColumnWidthProperty, value);
    }

    /// <summary>Höchstzahl der Spalten.</summary>
    public int MaximumColumns
    {
        get => (int)GetValue(MaximumColumnsProperty);
        set => SetValue(MaximumColumnsProperty, value);
    }

    /// <summary>Schrittweite der Spaltenbreite.</summary>
    public double WidthStep
    {
        get => (double)GetValue(WidthStepProperty);
        set => SetValue(WidthStepProperty, value);
    }

    /// <summary>Abstand.</summary>
    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? MinimumColumnWidth * MaximumColumns : availableSize.Width;
        int columns = ColumnCount(width);
        _measuredColumns = columns;
        double columnWidth = ColumnWidth(width, columns);
        double[] heights = new double[columns];
        _placements.Clear();
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(columnWidth, double.PositiveInfinity));
            if (child.Visibility == Visibility.Collapsed)
            {
                _placements.Add((0, 0));
                continue;
            }

            int column = Array.IndexOf(heights, heights.Min());
            _placements.Add((column, heights[column]));
            heights[column] += child.DesiredSize.Height + Spacing;
        }

        return new Size(width, Math.Max(0, heights.Max() - Spacing));
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        // Spalten wie beim Messen (die Platzierung hängt daran); die Breite folgt dem endgültigen Platz.
        double columnWidth = ColumnWidth(finalSize.Width, _measuredColumns);
        for (int index = 0; index < InternalChildren.Count && index < _placements.Count; index++)
        {
            UIElement child = InternalChildren[index];
            (int column, double top) = _placements[index];
            child.Arrange(new Rect(column * (columnWidth + Spacing), top, columnWidth, child.DesiredSize.Height));
        }

        return finalSize;
    }

    private int ColumnCount(double width) => Math.Clamp((int)((width + Spacing) / (MinimumColumnWidth + Spacing)), 1, Math.Max(1, MaximumColumns));

    private double ColumnWidth(double width, int columns)
    {
        double columnWidth = Math.Max(0, (width - ((columns - 1) * Spacing)) / columns);
        return WidthStep > 0.0 ? Math.Floor((columnWidth + 0.01) / WidthStep) * WidthStep : columnWidth;
    }
}
