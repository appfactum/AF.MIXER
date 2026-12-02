using System.Windows;
using System.Windows.Media;

namespace AF.Mixer.App.Controls;

/// <summary>
/// Kleines Pad im Reiter „Morph-Ecken“: Raster, die Lage des Pads als blauer Punkt und in jeder Ecke ein violetter Punkt,
/// dessen Größe zeigt, wie viel die Ecke gerade klingt (leere Ecke: nur Rand). Nur Anzeige; die Maus geht durch.
/// </summary>
public sealed class MorphMiniPad : FrameworkElement
{
    /// <summary>Lage waagerecht (0 … 1).</summary>
    public static readonly DependencyProperty PadXProperty = Register(nameof(PadX), 0.0);

    /// <summary>Lage senkrecht (0 … 1, unten = 0).</summary>
    public static readonly DependencyProperty PadYProperty = Register(nameof(PadY), 0.0);

    /// <summary>Anteil links unten (NaN, solange eine Ecke leer ist).</summary>
    public static readonly DependencyProperty Weight0Property = Register(nameof(Weight0), double.NaN);

    /// <summary>Anteil rechts unten.</summary>
    public static readonly DependencyProperty Weight1Property = Register(nameof(Weight1), double.NaN);

    /// <summary>Anteil links oben.</summary>
    public static readonly DependencyProperty Weight2Property = Register(nameof(Weight2), double.NaN);

    /// <summary>Anteil rechts oben.</summary>
    public static readonly DependencyProperty Weight3Property = Register(nameof(Weight3), double.NaN);

    /// <summary>Links unten leer.</summary>
    public static readonly DependencyProperty IsEmpty0Property = RegisterFlag(nameof(IsEmpty0));

    /// <summary>Rechts unten leer.</summary>
    public static readonly DependencyProperty IsEmpty1Property = RegisterFlag(nameof(IsEmpty1));

    /// <summary>Links oben leer.</summary>
    public static readonly DependencyProperty IsEmpty2Property = RegisterFlag(nameof(IsEmpty2));

    /// <summary>Rechts oben leer.</summary>
    public static readonly DependencyProperty IsEmpty3Property = RegisterFlag(nameof(IsEmpty3));

    /// <summary>Fläche.</summary>
    public static readonly DependencyProperty BackgroundProperty = RegisterBrush(nameof(Background), Brushes.Black);

    /// <summary>Rand und Raster.</summary>
    public static readonly DependencyProperty GridBrushProperty = RegisterBrush(nameof(GridBrush), Brushes.DimGray);

    /// <summary>Rand der Fläche.</summary>
    public static readonly DependencyProperty BorderBrushProperty = RegisterBrush(nameof(BorderBrush), Brushes.Gray);

    /// <summary>Punkte der Ecken.</summary>
    public static readonly DependencyProperty CornerBrushProperty = RegisterBrush(nameof(CornerBrush), Brushes.MediumPurple);

    /// <summary>Punkt der Pad-Lage.</summary>
    public static readonly DependencyProperty PositionBrushProperty = RegisterBrush(nameof(PositionBrush), Brushes.RoyalBlue);

    private const double Inset = 10.0;

    /// <summary>Erzeugt das kleine Pad (lässt die Maus durch).</summary>
    public MorphMiniPad()
    {
        IsHitTestVisible = false;
    }

    /// <summary>Lage waagerecht.</summary>
    public double PadX
    {
        get => (double)GetValue(PadXProperty);
        set => SetValue(PadXProperty, value);
    }

    /// <summary>Lage senkrecht.</summary>
    public double PadY
    {
        get => (double)GetValue(PadYProperty);
        set => SetValue(PadYProperty, value);
    }

    /// <summary>Anteil links unten.</summary>
    public double Weight0
    {
        get => (double)GetValue(Weight0Property);
        set => SetValue(Weight0Property, value);
    }

    /// <summary>Anteil rechts unten.</summary>
    public double Weight1
    {
        get => (double)GetValue(Weight1Property);
        set => SetValue(Weight1Property, value);
    }

    /// <summary>Anteil links oben.</summary>
    public double Weight2
    {
        get => (double)GetValue(Weight2Property);
        set => SetValue(Weight2Property, value);
    }

    /// <summary>Anteil rechts oben.</summary>
    public double Weight3
    {
        get => (double)GetValue(Weight3Property);
        set => SetValue(Weight3Property, value);
    }

    /// <summary>Links unten leer.</summary>
    public bool IsEmpty0
    {
        get => (bool)GetValue(IsEmpty0Property);
        set => SetValue(IsEmpty0Property, value);
    }

    /// <summary>Rechts unten leer.</summary>
    public bool IsEmpty1
    {
        get => (bool)GetValue(IsEmpty1Property);
        set => SetValue(IsEmpty1Property, value);
    }

    /// <summary>Links oben leer.</summary>
    public bool IsEmpty2
    {
        get => (bool)GetValue(IsEmpty2Property);
        set => SetValue(IsEmpty2Property, value);
    }

    /// <summary>Rechts oben leer.</summary>
    public bool IsEmpty3
    {
        get => (bool)GetValue(IsEmpty3Property);
        set => SetValue(IsEmpty3Property, value);
    }

    /// <summary>Fläche.</summary>
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>Raster.</summary>
    public Brush GridBrush
    {
        get => (Brush)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    /// <summary>Rand.</summary>
    public Brush BorderBrush
    {
        get => (Brush)GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    /// <summary>Punkte der Ecken.</summary>
    public Brush CornerBrush
    {
        get => (Brush)GetValue(CornerBrushProperty);
        set => SetValue(CornerBrushProperty, value);
    }

    /// <summary>Punkt der Pad-Lage.</summary>
    public Brush PositionBrush
    {
        get => (Brush)GetValue(PositionBrushProperty);
        set => SetValue(PositionBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 2.0 * Inset || height < 2.0 * Inset)
        {
            return;
        }

        Rect area = new(0.5, 0.5, width - 1.0, height - 1.0);
        drawingContext.DrawRoundedRectangle(Background, new Pen(BorderBrush, 1.0), area, 4.0, 4.0);

        // Raster: vier Felder in jeder Richtung.
        Pen grid = new(GridBrush, 1.0);
        for (int line = 1; line < 4; line++)
        {
            double x = Math.Round(width * line / 4.0) + 0.5;
            double y = Math.Round(height * line / 4.0) + 0.5;
            drawingContext.DrawLine(grid, new Point(x, 1.0), new Point(x, height - 1.0));
            drawingContext.DrawLine(grid, new Point(1.0, y), new Point(width - 1.0, y));
        }

        // Ecken: links unten, rechts unten, links oben, rechts oben.
        double[] weights = [Weight0, Weight1, Weight2, Weight3];
        bool[] empty = [IsEmpty0, IsEmpty1, IsEmpty2, IsEmpty3];
        Pen ring = new(CornerBrush, 1.0);
        for (int index = 0; index < 4; index++)
        {
            double weight = double.IsFinite(weights[index]) ? Math.Clamp(weights[index], 0.0, 1.0) : 0.0;
            double radius = (8.0 + (weight * 14.0)) / 2.0;
            Point center = new(index % 2 == 0 ? Inset : width - Inset, index < 2 ? height - Inset : Inset);
            drawingContext.DrawEllipse(empty[index] ? null : CornerBrush, ring, center, radius, radius);
        }

        // Lage des Pads mit hellem Hof.
        Point position = new(Inset + (Math.Clamp(PadX, 0.0, 1.0) * (width - (2.0 * Inset))), height - Inset - (Math.Clamp(PadY, 0.0, 1.0) * (height - (2.0 * Inset))));
        Brush halo = PositionBrush.CloneCurrentValue();
        halo.Opacity = 0.25;
        halo.Freeze();
        drawingContext.DrawEllipse(halo, null, position, 11.0, 11.0);
        drawingContext.DrawEllipse(PositionBrush, null, position, 7.0, 7.0);
    }

    private static DependencyProperty Register(string name, double defaultValue)
        => DependencyProperty.Register(name, typeof(double), typeof(MorphMiniPad), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty RegisterFlag(string name)
        => DependencyProperty.Register(name, typeof(bool), typeof(MorphMiniPad), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty RegisterBrush(string name, Brush defaultValue)
        => DependencyProperty.Register(name, typeof(Brush), typeof(MorphMiniPad), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}
