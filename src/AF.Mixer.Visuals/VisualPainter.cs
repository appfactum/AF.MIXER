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

    /// <summary>True, wenn die Grafikkarte zeichnet.</summary>
    public bool IsOnGraphicsCard { get; init; }

    /// <summary>True: Farben addieren sich wie Licht.</summary>
    public bool IsAdditive
    {
        get => _paint.BlendMode == SKBlendMode.Plus;
        set => _paint.BlendMode = value ? SKBlendMode.Plus : SKBlendMode.SrcOver;
    }

    /// <summary>True: Farben dunkeln sich ab wie Tinte auf Papier.</summary>
    public bool IsMultiplying
    {
        get => _paint.BlendMode == SKBlendMode.Multiply;
        set => _paint.BlendMode = value ? SKBlendMode.Multiply : SKBlendMode.SrcOver;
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
            IsAdditive = false;
            scene.Overlay?.Draw(this, scene);
            if (scene.Darkness > 0f)
            {
                Rectangle(0f, 0f, VisualStyle.Width, VisualStyle.Height, Fade(SKColors.Black, scene.Darkness));
            }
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

    /// <summary>Pfad als Linie mit runden Enden.</summary>
    public void Stroke(SKPath shape, SKColor color, float thickness)
        => roundStroke(() => stroke(color, thickness, () => Canvas.DrawPath(shape, _paint)));

    /// <summary>
    /// Zeichnet weichgezeichnet (Leuchten ganzer Zeichnungen). Alles entsteht erst auf einer eigenen Ebene und kommt
    /// dann in der eingestellten Mischung ins Bild.
    /// </summary>
    /// <param name="radius">Weite des Verlaufs.</param>
    /// <param name="area">Bereich, der gebraucht wird.</param>
    /// <param name="draw">Zeichnung.</param>
    public void Blurred(float radius, SKRect area, Action draw)
    {
        ArgumentNullException.ThrowIfNull(draw);
        using SKImageFilter filter = SKImageFilter.CreateBlur(radius, radius);
        using SKPaint layer = new() { ImageFilter = filter, BlendMode = _paint.BlendMode };
        Canvas.SaveLayer(area, layer);
        draw();
        Canvas.Restore();
    }

    /// <summary>Bild, eingepasst in ein Rechteck.</summary>
    public void Picture(SKBitmap picture, SKRect area)
    {
        _paint.Color = SKColors.White;
        _paint.IsAntialias = false;
        Canvas.DrawBitmap(picture, area, Smooth, _paint);
        _paint.IsAntialias = true;
    }

    /// <summary>Fertiges Bild, eingepasst in ein Rechteck und in der eingestellten Mischung.</summary>
    public void Picture(SKImage picture, SKRect area, float opacity = 1f)
    {
        _paint.Color = Fade(SKColors.White, opacity);
        _paint.IsAntialias = false;
        Canvas.DrawImage(picture, area, Smooth, _paint);
        _paint.IsAntialias = true;
    }

    /// <summary>Rechteck mit einer fertigen Füllung (gemischte Bilder).</summary>
    public void Fill(SKShader shader, SKRect area) => fillWith(shader, () => Canvas.DrawRect(area, _paint));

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

    /// <summary>Gefüllte Form aus Linien und Bögen.</summary>
    public void Shape(Action<SKPathBuilder> build, SKColor color)
    {
        using SKPath shape = shapeOf(build);
        Shape(shape, color);
    }

    /// <summary>Form mit Verlauf zwischen zwei Punkten.</summary>
    public void Shape(Action<SKPathBuilder> build, SKPoint start, SKPoint end, params ReadOnlySpan<SKColor> colors)
    {
        using SKPath shape = shapeOf(build);
        using SKShader shader = SKShader.CreateLinearGradient(start, end, colors.ToArray(), SKShaderTileMode.Clamp);
        fillWith(shader, () => Canvas.DrawPath(shape, _paint));
    }

    /// <summary>Fertige Form mit Verlauf zwischen zwei Punkten, auf Wunsch mit einem Rand verbreitert.</summary>
    public void Shape(SKPath shape, SKPoint start, SKPoint end, float border, params ReadOnlySpan<SKColor> colors)
    {
        using SKShader shader = SKShader.CreateLinearGradient(start, end, colors.ToArray(), SKShaderTileMode.Clamp);
        _paint.StrokeWidth = border;
        _paint.Style = border > 0f ? SKPaintStyle.StrokeAndFill : SKPaintStyle.Fill;
        fillWith(shader, () => Canvas.DrawPath(shape, _paint));
        _paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>Linienzug aus Geraden und Bögen mit runden Enden.</summary>
    public void Outline(Action<SKPathBuilder> build, SKColor color, float thickness)
    {
        using SKPath shape = shapeOf(build);
        roundStroke(() => stroke(color, thickness, () => Canvas.DrawPath(shape, _paint)));
    }

    /// <summary>Linienzug durch Punkte.</summary>
    public void Polyline(ReadOnlySpan<SKPoint> points, SKColor color, float thickness)
    {
        using SKPath shape = openPath(points);
        roundStroke(() => stroke(color, thickness, () => Canvas.DrawPath(shape, _paint)));
    }

    /// <summary>Linienzug, dessen Farbe von links nach rechts wechselt.</summary>
    public void Polyline(ReadOnlySpan<SKPoint> points, ReadOnlySpan<SKColor> colors, float opacity, float thickness)
    {
        using SKPath shape = openPath(points);
        using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(points[0].X, 0f), new SKPoint(points[^1].X, 0f), colors.ToArray(), SKShaderTileMode.Clamp);
        _paint.Shader = shader;
        roundStroke(() => stroke(Fade(SKColors.Black, opacity), thickness, () => Canvas.DrawPath(shape, _paint)));
        _paint.Shader = null;
    }

    /// <summary>
    /// Mehrere weiche Kurven auf einmal, mit Farbverlauf von links nach rechts. Die Punkte liegen Kurve an Kurve; sie
    /// laufen von rechts nach links und werden als Bögen verbunden.
    /// </summary>
    /// <param name="points">Punkte aller Kurven.</param>
    /// <param name="pointCount">Punkte je Kurve.</param>
    /// <param name="firstCurve">Erste gezeichnete Kurve.</param>
    /// <param name="endCurve">Ende (ausschließlich).</param>
    /// <param name="step">Abstand zur nächsten gezeichneten Kurve.</param>
    /// <param name="colors">Farben von links nach rechts.</param>
    /// <param name="opacity">Deckkraft.</param>
    /// <param name="thickness">Strichstärke.</param>
    public void Curves(ReadOnlySpan<SKPoint> points, int pointCount, int firstCurve, int endCurve, int step, ReadOnlySpan<SKColor> colors, float opacity, float thickness)
    {
        for (int curve = firstCurve; curve < endCurve; curve += step)
        {
            ReadOnlySpan<SKPoint> own = points.Slice(curve * pointCount, pointCount);
            _path.MoveTo(own[0]);
            for (int point = 1; point < pointCount - 1; point++)
            {
                _path.QuadTo(own[point], new SKPoint((own[point].X + own[point + 1].X) / 2f, (own[point].Y + own[point + 1].Y) / 2f));
            }
        }

        using SKPath shape = _path.Detach();
        using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(points[pointCount - 1].X, 0f), new SKPoint(points[0].X, 0f), colors.ToArray(), SKShaderTileMode.Clamp);
        _paint.Shader = shader;
        stroke(Fade(SKColors.Black, opacity), thickness, () => Canvas.DrawPath(shape, _paint));
        _paint.Shader = null;
    }

    /// <summary>Gefüllte Ellipse, auf Wunsch gedreht.</summary>
    public void Ellipse(float centerX, float centerY, float radiusX, float radiusY, SKColor color, float degrees = 0f)
        => rotated(centerX, centerY, degrees, () =>
        {
            _paint.Color = color;
            Canvas.DrawOval(centerX, centerY, Math.Max(0f, radiusX), Math.Max(0f, radiusY), _paint);
        });

    /// <summary>Bogen einer Ellipse als Linie (0° = rechts, im Uhrzeigersinn; 360° = ganze Ellipse).</summary>
    public void EllipseLine(float centerX, float centerY, float radiusX, float radiusY, SKColor color, float thickness, float startDegrees = 0f, float sweepDegrees = 360f, float degrees = 0f)
        => rotated(centerX, centerY, degrees, () => stroke(color, thickness, () =>
        {
            SKRect bounds = new(centerX - radiusX, centerY - radiusY, centerX + radiusX, centerY + radiusY);
            if (sweepDegrees >= 360f)
            {
                Canvas.DrawOval(bounds, _paint);
            }
            else
            {
                Canvas.DrawArc(bounds, startDegrees, sweepDegrees, false, _paint);
            }
        }));

    /// <summary>Kugel mit Licht von links oben.</summary>
    public void Sphere(float centerX, float centerY, float radius, params ReadOnlySpan<SKColor> colors)
    {
        if (radius <= 0f)
        {
            return;
        }

        using SKShader shader = SKShader.CreateTwoPointConicalGradient(
            new SKPoint(centerX - (radius * 0.35f), centerY - (radius * 0.4f)), radius * 0.06f, new SKPoint(centerX, centerY), radius, colors.ToArray(), null, SKShaderTileMode.Clamp);
        fillWith(shader, () => Canvas.DrawCircle(centerX, centerY, radius, _paint));
    }

    /// <summary>Rechteck mit rundem Verlauf um einen Mittelpunkt (Lichtkegel, dunkle Bildränder).</summary>
    public void Radial(float centerX, float centerY, float innerRadius, float outerRadius, SKColor inner, SKColor outer)
    {
        using SKShader shader = SKShader.CreateTwoPointConicalGradient(
            new SKPoint(centerX, centerY), innerRadius, new SKPoint(centerX, centerY), outerRadius, [inner, outer], null, SKShaderTileMode.Clamp);
        fillWith(shader, () => Canvas.DrawRect(0f, 0f, VisualStyle.Width, VisualStyle.Height, _paint));
    }

    /// <summary>Rechteck mit runden Ecken.</summary>
    public void RoundRectangle(float left, float top, float width, float height, float corner, SKColor color)
    {
        _paint.Color = color;
        Canvas.DrawRoundRect(left, top, width, height, corner, corner, _paint);
    }

    /// <summary>Rechteck mit runden Ecken und waagerechtem Verlauf (Rohre, Metall).</summary>
    public void Tube(float left, float top, float width, float height, float corner, params ReadOnlySpan<SKColor> colors)
    {
        using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(left, 0f), new SKPoint(left + width, 0f), colors.ToArray(), SKShaderTileMode.Clamp);
        fillWith(shader, () => Canvas.DrawRoundRect(left, top, width, height, corner, corner, _paint));
    }

    /// <summary>Scheibe, deren Farben rundherum laufen (die erste steht rechts, die letzte schließt an sie an).</summary>
    public void SweepDisc(float centerX, float centerY, float radius, params ReadOnlySpan<SKColor> colors)
    {
        using SKShader shader = SKShader.CreateSweepGradient(new SKPoint(centerX, centerY), colors.ToArray());
        fillWith(shader, () => Canvas.DrawCircle(centerX, centerY, radius, _paint));
    }

    /// <summary>Text in der Plakatschrift, waagerecht um einen Punkt zentriert und höchstens so breit wie angegeben.</summary>
    public void Text(string text, float centerX, float baseline, float size, float maximumWidth, SKColor color)
    {
        using SKFont font = new(VisualFonts.Poster, size) { Edging = SKFontEdging.Antialias, Subpixel = true };
        float width = font.MeasureText(text);
        float share = width > maximumWidth ? maximumWidth / width : 1f;
        Canvas.Save();
        Canvas.Translate(centerX, baseline);
        Canvas.Scale(share, 1f);
        _paint.Color = color;
        Canvas.DrawText(text, 0f, 0f, SKTextAlign.Center, font, _paint);
        Canvas.Restore();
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

    private void roundStroke(Action draw)
    {
        _paint.StrokeCap = SKStrokeCap.Round;
        _paint.StrokeJoin = SKStrokeJoin.Round;
        draw();
        _paint.StrokeCap = SKStrokeCap.Butt;
        _paint.StrokeJoin = SKStrokeJoin.Miter;
    }

    private void rotated(float centerX, float centerY, float degrees, Action draw)
    {
        if (degrees == 0f)
        {
            draw();
            return;
        }

        Canvas.Save();
        Canvas.RotateDegrees(degrees, centerX, centerY);
        draw();
        Canvas.Restore();
    }

    private SKPath shapeOf(Action<SKPathBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        build(_path);
        return _path.Detach();
    }

    private SKPath path(ReadOnlySpan<SKPoint> corners)
    {
        addLines(corners);
        _path.Close();

        // Gibt die Form heraus und leert den Baukasten für die nächste.
        return _path.Detach();
    }

    private SKPath openPath(ReadOnlySpan<SKPoint> points)
    {
        addLines(points);
        return _path.Detach();
    }

    private void addLines(ReadOnlySpan<SKPoint> points)
    {
        _path.MoveTo(points[0]);
        for (int point = 1; point < points.Length; point++)
        {
            _path.LineTo(points[point]);
        }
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
