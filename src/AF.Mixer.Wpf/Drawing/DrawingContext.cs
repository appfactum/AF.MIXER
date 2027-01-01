using Avalonia;
using Avalonia.Media;
using AvaloniaContext = Avalonia.Media.DrawingContext;

namespace System.Windows.Media;

/// <summary>
/// Zeichenfläche mit den Methoden von WPF (<c>Push…</c>/<c>Pop</c>) über der Zeichenfläche von Avalonia.
/// Je Thread gibt es eine wiederverwendete Instanz, das Zeichnen belegt dadurch keinen zusätzlichen Speicher.
/// </summary>
public sealed class DrawingContext : IDisposable
{
    [ThreadStatic]
    private static DrawingContext? t_shared;

    private readonly Stack<AvaloniaContext.PushedState> _pushedStates = new();
    private AvaloniaContext _target = null!;
    private Visual? _owner;
    private bool _isRented;

    /// <summary>Zeichenfläche von Avalonia, auf die gerade gezeichnet wird.</summary>
    public AvaloniaContext Target => _target;

    /// <summary>Liefert die wiederverwendete Zeichenfläche für <paramref name="target"/>.</summary>
    /// <param name="target">Zeichenfläche von Avalonia.</param>
    /// <param name="owner">Element, das sich zeichnet; es wird neu gezeichnet, wenn sich ein verwendetes Bild ändert.</param>
    public static DrawingContext Rent(AvaloniaContext target, Visual? owner = null)
    {
        DrawingContext context = t_shared is { _isRented: false } shared ? shared : new DrawingContext();
        t_shared ??= context;
        context._target = target;
        context._owner = owner;
        context._isRented = true;
        return context;
    }

    /// <summary>Hebt alle offenen Zustände auf und gibt die Zeichenfläche zurück.</summary>
    public void Dispose()
    {
        while (_pushedStates.Count > 0)
        {
            Pop();
        }

        _isRented = false;
        _target = null!;
        _owner = null;
    }

    /// <summary>Zeichnet ein Rechteck.</summary>
    public void DrawRectangle(IBrush? brush, IPen? pen, Rect rectangle) => _target.DrawRectangle(brush, pen, rectangle);

    /// <summary>Zeichnet ein Rechteck mit runden Ecken.</summary>
    public void DrawRoundedRectangle(IBrush? brush, IPen? pen, Rect rectangle, double radiusX, double radiusY)
        => _target.DrawRectangle(brush, pen, rectangle, radiusX, radiusY);

    /// <summary>Zeichnet eine Linie.</summary>
    public void DrawLine(IPen? pen, Point start, Point end)
    {
        if (pen is not null)
        {
            _target.DrawLine(pen, start, end);
        }
    }

    /// <summary>Zeichnet eine Ellipse um ihren Mittelpunkt.</summary>
    public void DrawEllipse(IBrush? brush, IPen? pen, Point center, double radiusX, double radiusY)
        => _target.DrawEllipse(brush, pen, center, radiusX, radiusY);

    /// <summary>Zeichnet eine Form.</summary>
    public void DrawGeometry(IBrush? brush, IPen? pen, Geometry? geometry)
    {
        if (geometry is not null)
        {
            _target.DrawGeometry(brush, pen, geometry);
        }
    }

    /// <summary>Zeichnet einen Text.</summary>
    public void DrawText(Avalonia.Media.FormattedText text, Point origin) => _target.DrawText(text, origin);

    /// <summary>Zeichnet ein Bild.</summary>
    public void DrawImage(IImage? image, Rect rectangle)
    {
        if (image is not null)
        {
            if (image is Imaging.WriteableBitmap changing && _owner is not null)
            {
                changing.ShownBy(_owner);
            }

            _target.DrawImage(image, rectangle);
        }
    }

    /// <summary>Zeichnet alles Folgende durchscheinend, bis <see cref="Pop"/>.</summary>
    public void PushOpacity(double opacity) => _pushedStates.Push(_target.PushOpacity(opacity));

    /// <summary>Beschneidet alles Folgende auf eine Form, bis <see cref="Pop"/>.</summary>
    public void PushClip(Geometry clipGeometry)
        => _pushedStates.Push(clipGeometry is RectangleGeometry { RadiusX: 0.0, RadiusY: 0.0, Transform: null } rectangle
            ? _target.PushClip(rectangle.Rect)
            : clipGeometry is RectangleGeometry { Transform: null } rounded
                ? _target.PushClip(new RoundedRect(rounded.Rect, rounded.RadiusX, rounded.RadiusY))
                : _target.PushGeometryClip(clipGeometry));

    /// <summary>Verschiebt, dreht oder vergrößert alles Folgende, bis <see cref="Pop"/>.</summary>
    public void PushTransform(ITransform transform) => _pushedStates.Push(_target.PushTransform(transform.Value));

    /// <summary>Nimmt den letzten Zustand zurück.</summary>
    public void Pop() => _pushedStates.Pop().Dispose();
}
