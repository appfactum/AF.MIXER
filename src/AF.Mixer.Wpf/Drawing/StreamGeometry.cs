using Avalonia;
using Avalonia.Media;

namespace System.Windows.Media;

/// <summary>Form aus Linien und Bögen mit der Schreibweise von WPF.</summary>
public sealed class StreamGeometry : Avalonia.Media.StreamGeometry
{
    /// <summary>Füllregel für sich überschneidende Linien.</summary>
    public FillRule FillRule { get; set; } = FillRule.EvenOdd;

    /// <summary>Öffnet die Form zum Beschreiben.</summary>
    public new StreamGeometryContext Open() => new(base.Open(), FillRule);
}

/// <summary>Beschreibt eine <see cref="StreamGeometry"/>; schließt jede Figur selbst ab, wie in WPF.</summary>
public sealed class StreamGeometryContext : IDisposable
{
    private readonly Avalonia.Media.StreamGeometryContext _target;
    private bool _hasOpenFigure;
    private bool _isFigureClosed;

    /// <summary>Erzeugt die Beschreibung über der Form von Avalonia.</summary>
    internal StreamGeometryContext(Avalonia.Media.StreamGeometryContext target, FillRule fillRule)
    {
        _target = target;
        _target.SetFillRule(fillRule);
    }

    /// <summary>Beginnt eine Figur.</summary>
    public void BeginFigure(Point startPoint, bool isFilled, bool isClosed)
    {
        endFigure();
        _target.BeginFigure(startPoint, isFilled);
        _hasOpenFigure = true;
        _isFigureClosed = isClosed;
    }

    /// <summary>Linie zu einem Punkt.</summary>
    public void LineTo(Point point, bool isStroked, bool isSmoothJoin) => _target.LineTo(point, isStroked);

    /// <summary>Linien durch mehrere Punkte.</summary>
    public void PolyLineTo(IList<Point> points, bool isStroked, bool isSmoothJoin)
    {
        for (int pointIndex = 0; pointIndex < points.Count; pointIndex++)
        {
            _target.LineTo(points[pointIndex], isStroked);
        }
    }

    /// <summary>Bogen zu einem Punkt.</summary>
    public void ArcTo(Point point, Size size, double rotationAngle, bool isLargeArc, SweepDirection sweepDirection, bool isStroked, bool isSmoothJoin)
        => _target.ArcTo(point, size, rotationAngle, isLargeArc, sweepDirection, isStroked);

    /// <summary>Kubische Kurve.</summary>
    public void BezierTo(Point firstControlPoint, Point secondControlPoint, Point endPoint, bool isStroked, bool isSmoothJoin)
        => _target.CubicBezierTo(firstControlPoint, secondControlPoint, endPoint, isStroked);

    /// <summary>Quadratische Kurve.</summary>
    public void QuadraticBezierTo(Point controlPoint, Point endPoint, bool isStroked, bool isSmoothJoin)
        => _target.QuadraticBezierTo(controlPoint, endPoint, isStroked);

    /// <summary>Schließt die letzte Figur und die Form ab.</summary>
    public void Dispose()
    {
        endFigure();
        _target.Dispose();
    }

    private void endFigure()
    {
        if (_hasOpenFigure)
        {
            _target.EndFigure(_isFigureClosed);
            _hasOpenFigure = false;
        }
    }
}
