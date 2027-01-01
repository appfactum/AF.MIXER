using Avalonia;
using Avalonia.Media;

namespace System.Windows.Media;

/// <summary>Erzeugt Farbverläufe mit den Angaben, die WPF im Konstruktor annimmt.</summary>
public static class Gradients
{
    /// <summary>Gerader Verlauf; Punkte als Anteile der Fläche.</summary>
    public static LinearGradientBrush Linear(Color start, Color end, Point startPoint, Point endPoint) => linear(start, end, startPoint, endPoint, RelativeUnit.Relative);

    /// <summary>Gerader Verlauf mit mehreren Farben; Punkte als Anteile der Fläche.</summary>
    public static LinearGradientBrush Linear(GradientStops stops, Point startPoint, Point endPoint) => new()
    {
        StartPoint = new RelativePoint(startPoint, RelativeUnit.Relative),
        EndPoint = new RelativePoint(endPoint, RelativeUnit.Relative),
        GradientStops = stops,
    };

    /// <summary>Gerader Verlauf; Punkte in Einheiten der Zeichnung.</summary>
    public static LinearGradientBrush LinearAbsolute(Color start, Color end, Point startPoint, Point endPoint) => linear(start, end, startPoint, endPoint, RelativeUnit.Absolute);

    /// <summary>Gerader Verlauf in einem Winkel (0 = nach rechts, 90 = nach unten).</summary>
    public static LinearGradientBrush Linear(Color start, Color end, double angle)
    {
        double radians = angle * Math.PI / 180.0;
        return Linear(start, end, default, new Point(Math.Cos(radians), Math.Sin(radians)));
    }

    /// <summary>Kreisförmiger Verlauf; Angaben als Anteile der Fläche.</summary>
    public static RadialGradientBrush Radial(Color inner, Color outer, Point? center = null, double radiusX = 0.5, double radiusY = 0.5)
    {
        RelativePoint middle = new(center ?? new Point(0.5, 0.5), RelativeUnit.Relative);
        return new RadialGradientBrush
        {
            Center = middle,
            GradientOrigin = middle,
            RadiusX = new RelativeScalar(radiusX, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(radiusY, RelativeUnit.Relative),
            GradientStops = { new GradientStop(inner, 0.0), new GradientStop(outer, 1.0) },
        };
    }

    private static LinearGradientBrush linear(Color start, Color end, Point startPoint, Point endPoint, RelativeUnit unit) => new()
    {
        StartPoint = new RelativePoint(startPoint, unit),
        EndPoint = new RelativePoint(endPoint, unit),
        GradientStops = { new GradientStop(start, 0.0), new GradientStop(end, 1.0) },
    };
}
