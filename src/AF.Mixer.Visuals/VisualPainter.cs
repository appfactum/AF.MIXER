using SkiaSharp;

namespace AF.Mixer.Visuals;

/// <summary>
/// Zeichenhilfen der Stile über einer Skia-Fläche: Leuchten, Verläufe, Formen. Pinsel, Pfad und Leucht-Bilder werden
/// wiederverwendet. Gehört genau einem Zeichen-Thread.
/// </summary>
public sealed class VisualPainter : IDisposable
{
    private const int GlowSize = 128;
    private const int MaximumGlowImages = 256;

    private static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear);

    private readonly SKPaint _paint = new() { IsAntialias = true };
    private readonly SKPathBuilder _path = new();
    private readonly Dictionary<uint, SKImage> _glowImages = [];
    private SKCanvas? _canvas;

    /// <summary>Fläche; nur während eines Bildes gesetzt.</summary>
    public SKCanvas Canvas => _canvas ?? throw new InvalidOperationException("Painter has no canvas.");

    /// <summary>True: Farben addieren sich wie Licht.</summary>
    public bool IsAdditive
    {
        get;
        set
        {
            field = value;
            _paint.BlendMode = value ? SKBlendMode.Plus : SKBlendMode.SrcOver;
        }
    }

    /// <summary>Zeichnet ein Bild des Stils, eingepasst in die Fläche.</summary>
    public void Render(SKCanvas canvas, int pixelWidth, int pixelHeight, VisualStyle style, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(scene);
        _canvas = canvas;
        IsAdditive = false;
        canvas.Save();
        try
        {
            canvas.Scale(pixelWidth / VisualStyle.Width, pixelHeight / VisualStyle.Height);
            canvas.ClipRect(new SKRect(0f, 0f, VisualStyle.Width, VisualStyle.Height));
            style.Draw(this, scene);
        }
        finally
        {
            canvas.Restore();
            _canvas = null;
        }
    }

    /// <summary>Mischt zwei Farben (0 = erste, 1 = zweite).</summary>
    public static SKColor Mix(SKColor first, SKColor second, float share)
    {
        float amount = Math.Clamp(share, 0f, 1f);
        return new SKColor(
            (byte)MathF.Round(first.Red + ((second.Red - first.Red) * amount)),
            (byte)MathF.Round(first.Green + ((second.Green - first.Green) * amount)),
            (byte)MathF.Round(first.Blue + ((second.Blue - first.Blue) * amount)));
    }

    /// <summary>Farbe mit Deckkraft 0 … 1.</summary>
    public static SKColor Fade(SKColor color, float opacity) => color.WithAlpha((byte)MathF.Round(Math.Clamp(opacity, 0f, 1f) * 255f));

    /// <summary>
    /// Feste Zufallszahl 0 … 1 zu zwei Nummern: überall und bei jedem Bild dieselbe (Sterne, Fenster, Funken).
    /// </summary>
    public static float Noise(int first, int second = 0)
    {
        uint hash = ((uint)first * 0x9E3779B1u) ^ ((uint)second * 0x85EBCA77u);
        hash ^= hash >> 15;
        hash *= 0x2C1B3C6Du;
        hash ^= hash >> 12;
        hash *= 0x297A2D39u;
        hash ^= hash >> 15;
        return hash * (1f / 4_294_967_296f);
    }

    /// <summary>Kurve, die schnell beginnt und sanft endet (0 … 1).</summary>
    public static float EaseOut(float progress)
    {
        float rest = 1f - Math.Clamp(progress, 0f, 1f);
        return 1f - (rest * rest * rest);
    }

    /// <summary>Weicher Lichtfleck.</summary>
    public void Glow(float centerX, float centerY, float radius, SKColor color, float opacity)
    {
        if (opacity <= 0.004f || radius <= 0.5f)
        {
            return;
        }

        _paint.Color = SKColors.White.WithAlpha((byte)MathF.Round(Math.Clamp(opacity, 0f, 1f) * 255f));
        _paint.IsAntialias = false;
        Canvas.DrawImage(glowImage(color), new SKRect(centerX - radius, centerY - radius, centerX + radius, centerY + radius), Smooth, _paint);
        _paint.IsAntialias = true;
    }

    /// <summary>Gefülltes Rechteck.</summary>
    public void Rectangle(float left, float top, float width, float height, SKColor color)
    {
        _paint.Color = color;
        Canvas.DrawRect(left, top, width, height, _paint);
    }

    /// <summary>Rechteck mit senkrechtem Verlauf.</summary>
    public void Gradient(float left, float top, float width, float height, params ReadOnlySpan<SKColor> colors)
    {
        using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(0f, top), new SKPoint(0f, top + height), colors.ToArray(), SKShaderTileMode.Clamp);
        fillWith(shader, () => Canvas.DrawRect(left, top, width, height, _paint));
    }

    /// <summary>Gefüllter Kreis.</summary>
    public void Disc(float centerX, float centerY, float radius, SKColor color)
    {
        if (radius > 0f)
        {
            _paint.Color = color;
            Canvas.DrawCircle(centerX, centerY, radius, _paint);
        }
    }

    /// <summary>Kreislinie.</summary>
    public void Circle(float centerX, float centerY, float radius, SKColor color, float thickness)
        => stroke(color, thickness, () => Canvas.DrawCircle(centerX, centerY, radius, _paint));

    /// <summary>Linie.</summary>
    public void Line(float startX, float startY, float endX, float endY, SKColor color, float thickness)
    {
        _paint.Color = color;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = thickness;
        Canvas.DrawLine(startX, startY, endX, endY, _paint);
        _paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>Linie, deren Farbe vom Anfang zum Ende übergeht.</summary>
    public void Line(SKPoint start, SKPoint end, SKColor startColor, SKColor endColor, float thickness)
    {
        using SKShader shader = SKShader.CreateLinearGradient(start, end, [startColor, endColor], SKShaderTileMode.Clamp);
        _paint.Color = SKColors.Black;
        _paint.Shader = shader;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = thickness;
        Canvas.DrawLine(start, end, _paint);
        _paint.Style = SKPaintStyle.Fill;
        _paint.Shader = null;
    }

    /// <summary>Oberer Halbkreis einer Ellipse als Linie (Welle auf einer Fläche).</summary>
    public void Arch(float centerX, float centerY, float radiusX, float radiusY, SKColor color, float thickness)
        => stroke(color, thickness, () => Canvas.DrawArc(new SKRect(centerX - radiusX, centerY - radiusY, centerX + radiusX, centerY + radiusY), 180f, 180f, false, _paint));

    /// <summary>Gefülltes Vieleck.</summary>
    public void Polygon(ReadOnlySpan<SKPoint> corners, SKColor color)
    {
        using SKPath shape = path(corners);
        _paint.Color = color;
        Canvas.DrawPath(shape, _paint);
    }

    /// <summary>Vieleck mit Verlauf zwischen zwei Punkten.</summary>
    public void Polygon(ReadOnlySpan<SKPoint> corners, SKPoint start, SKPoint end, params ReadOnlySpan<SKColor> colors)
    {
        using SKShader shader = SKShader.CreateLinearGradient(start, end, colors.ToArray(), SKShaderTileMode.Clamp);
        using SKPath shape = path(corners);
        fillWith(shader, () => Canvas.DrawPath(shape, _paint));
    }

    /// <summary>Gefüllter Pfad (Buchstaben).</summary>
    public void Shape(SKPath shape, SKColor color)
    {
        _paint.Color = color;
        Canvas.DrawPath(shape, _paint);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (SKImage image in _glowImages.Values)
        {
            image.Dispose();
        }

        _glowImages.Clear();
        _path.Dispose();
        _paint.Dispose();
    }

    private void fillWith(SKShader shader, Action draw)
    {
        _paint.Color = SKColors.Black;
        _paint.Shader = shader;
        draw();
        _paint.Shader = null;
    }

    private void stroke(SKColor color, float thickness, Action draw)
    {
        _paint.Color = color;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = thickness;
        draw();
        _paint.Style = SKPaintStyle.Fill;
    }

    private SKPath path(ReadOnlySpan<SKPoint> corners)
    {
        _path.MoveTo(corners[0]);
        for (int corner = 1; corner < corners.Length; corner++)
        {
            _path.LineTo(corners[corner]);
        }

        _path.Close();

        // Gibt die Form heraus und leert den Baukasten für die nächste.
        return _path.Detach();
    }

    // Fertiges Bild je Farbe: viel schneller, als für jeden Lichtpunkt einen Verlauf zu rechnen.
    private SKImage glowImage(SKColor color)
    {
        uint key = (uint)color;
        if (_glowImages.TryGetValue(key, out SKImage? known))
        {
            return known;
        }

        if (_glowImages.Count >= MaximumGlowImages)
        {
            foreach (SKImage image in _glowImages.Values)
            {
                image.Dispose();
            }

            _glowImages.Clear();
        }

        using SKSurface surface = SKSurface.Create(new SKImageInfo(GlowSize, GlowSize, SKColorType.Bgra8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        using SKShader shader = SKShader.CreateRadialGradient(
            new SKPoint(GlowSize / 2f, GlowSize / 2f),
            GlowSize / 2f,
            [color, Fade(color, 0.55f), Fade(color, 0.14f), Fade(color, 0f)],
            [0f, 0.25f, 0.6f, 1f],
            SKShaderTileMode.Clamp);
        using SKPaint paint = new() { Shader = shader };
        surface.Canvas.DrawRect(0f, 0f, GlowSize, GlowSize, paint);
        SKImage created = surface.Snapshot();
        _glowImages[key] = created;
        return created;
    }
}
