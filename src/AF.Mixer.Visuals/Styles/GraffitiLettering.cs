using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Schriftzug im Stil der Graffiti der 80er: dicke, ineinandergeschobene Buchstaben mit Block nach hinten, schwarzer
/// Kontur, Farbverlauf, Blasen, Glanzlichtern und Farbläufern. Grundlage ist eine Sprayer-Handschrift, die verstärkt und
/// Buchstabe für Buchstabe gekippt und versetzt wird.
/// </summary>
internal sealed class GraffitiLettering : IDisposable
{
    private const float LetterSize = 300f;
    private const float Swelling = 13f;
    private const float WordGap = 78f;
    private const float Overlap = 22f;
    private const float BlockDepth = 34f;
    private const int MaximumLines = 3;

    // Ein einzelner Strich oder Punkt soll nicht die ganze Wand füllen.
    private const float MaximumScale = 1.6f;

    private readonly List<Line> _lines = [];

    /// <summary>Formt den Titel; nach drei Zeilen rücken die Wörter enger zusammen.</summary>
    /// <param name="title">Titel.</param>
    /// <param name="maximumLines">So viele Zeilen sind erlaubt.</param>
    public GraffitiLettering(string title, int maximumLines = MaximumLines)
    {
        List<string> words = [.. title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];
        if (words.Count == 0)
        {
            words.Add("AF.MIXER");
        }

        int seed = 1;
        foreach (string text in linesOf(words, maximumLines))
        {
            Line line = shapeLine(text, ref seed);
            if (line.Letters.Count > 0)
            {
                _lines.Add(line);
            }
        }
    }

    /// <summary>Breite geteilt durch Höhe der breitesten Zeile.</summary>
    public float Ratio => _lines.Count == 0 ? 1f : _lines.Max(line => line.Bounds.Width / line.Bounds.Height);

    /// <summary>Sprüht den Schriftzug mittig in einen Bereich.</summary>
    public void Draw(SKCanvas canvas, SKRect area, VisualColors colors)
    {
        // Nebel und Spritzer aller Zeilen liegen hinter allen Buchstaben.
        drawLines(canvas, area, colors, isBackground: true);
        drawLines(canvas, area, colors, isBackground: false);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (Letter letter in _lines.SelectMany(line => line.Letters))
        {
            letter.Shape.Dispose();
        }

        _lines.Clear();
    }

    private void drawLines(SKCanvas canvas, SKRect area, VisualColors colors, bool isBackground)
    {
        const float LineOverlap = 0.10f;
        if (_lines.Count == 0)
        {
            return;
        }

        float lineHeight = area.Height / (_lines.Count - ((_lines.Count - 1) * LineOverlap));
        for (int index = 0; index < _lines.Count; index++)
        {
            Line line = _lines[index];
            float scale = Math.Min(MaximumScale, Math.Min(area.Width / line.Bounds.Width, lineHeight / line.Bounds.Height));
            float centerY = area.Top + (lineHeight * ((index * (1f - LineOverlap)) + 0.5f));

            // Mehrere Zeilen stehen leicht versetzt, wie aus dem Arm gesprüht.
            float slack = Math.Min(70f, (area.Width - (line.Bounds.Width * scale)) / 2f);
            float shift = _lines.Count == 1 ? 0f : (index % 2 == 0 ? -slack : slack);
            canvas.Save();
            canvas.Translate(area.MidX + shift, centerY);
            canvas.RotateDegrees(-2.2f);
            canvas.Scale(scale);
            canvas.Translate(-line.Bounds.MidX, -line.Bounds.MidY);
            drawLine(canvas, line, colors, index, isBackground);
            canvas.Restore();
        }
    }

    // Kurze Titel stehen in einer Zeile. Sonst die Aufteilung, bei der die längste Zeile am kürzesten ist.
    private static List<string> linesOf(List<string> words, int maximumLines)
    {
        const int ShortTitle = 11;
        int length = words.Sum(word => word.Length + 1) - 1;
        int lineCount = Math.Min(Math.Min(maximumLines, words.Count), length <= ShortTitle ? 1 : length <= 26 ? 2 : 3);
        int limit = Math.Max(words.Max(word => word.Length), length / lineCount);
        while (true)
        {
            List<string> lines = [];
            foreach (string word in words)
            {
                if (lines.Count > 0 && lines[^1].Length + 1 + word.Length <= limit)
                {
                    lines[^1] += " " + word;
                }
                else
                {
                    lines.Add(word);
                }
            }

            if (lines.Count <= lineCount)
            {
                return lines;
            }

            limit++;
        }
    }

    private static Line shapeLine(string text, ref int seed)
    {
        using SKPaint swelling = new() { Style = SKPaintStyle.StrokeAndFill, StrokeWidth = Swelling, StrokeJoin = SKStrokeJoin.Round };
        List<Letter> letters = [];
        SKRect bounds = SKRect.Empty;
        float left = 0f;
        TextElementEnumerator characters = StringInfo.GetTextElementEnumerator(text);
        List<string> elements = [];
        while (characters.MoveNext())
        {
            elements.Add(characters.GetTextElement());
        }

        for (int index = 0; index < elements.Count; index++)
        {
            seed++;
            if (string.IsNullOrWhiteSpace(elements[index]))
            {
                left += WordGap;
                continue;
            }

            using SKFont font = new(VisualFonts.For(elements[index], VisualFonts.Graffiti), LetterSize);
            using SKPath thin = font.GetTextPath(elements[index], new SKPoint(0f, 0f));

            // Erst breiter ziehen, dann verstärken: So bleiben die Innenräume der Buchstaben offen und der Titel lesbar.
            thin.Transform(SKMatrix.CreateScale(1.26f, 1f));
            using SKPath? thick = thin.IsEmpty ? null : swelling.GetFillPath(thin);
            using SKPath? clean = thick?.Simplify();
            SKPath? source = clean ?? thick;
            if (source is null || source.IsEmpty)
            {
                continue;
            }

            // Der erste und der letzte Buchstabe fassen den Schriftzug ein: größer und nach außen gekippt.
            bool isFirst = index == 0;
            bool isLast = index == elements.Count - 1;
            float height = (isFirst || (isLast && elements.Count > 2) ? 1.20f : 0.96f) + (0.16f * VisualPainter.Noise(seed));
            float tilt = isFirst ? -7f : isLast ? 7f : (index % 2 == 0 ? 1f : -1f) * (2f + (5f * VisualPainter.Noise(seed, 2)));
            float drop = isFirst ? 26f : (VisualPainter.Noise(seed, 3) - 0.5f) * 46f;
            SKMatrix lean = SKMatrix.CreateRotationDegrees(tilt)
                .PreConcat(SKMatrix.CreateSkew(-0.05f, 0f))
                .PreConcat(SKMatrix.CreateScale(1.06f, height));
            SKPath shape = new();
            source.Transform(lean, shape);
            SKRect own = shape.TightBounds;
            shape.Offset(left - own.Left, drop);
            own = shape.TightBounds;
            letters.Add(new Letter(shape, own, seed));
            left = own.Right - Overlap;
            bounds = letters.Count == 1 ? own : SKRect.Union(bounds, own);
        }

        bounds.Inflate(BlockDepth + 26f, BlockDepth + 26f);
        return new Line(letters, bounds);
    }

    private static void drawLine(SKCanvas canvas, Line line, VisualColors colors, int lineIndex, bool isBackground)
    {
        using SKPaint paint = new() { IsAntialias = true, StrokeJoin = SKStrokeJoin.Round, StrokeCap = SKStrokeCap.Round };
        if (isBackground)
        {
            drawCloud(canvas, paint, line, colors, lineIndex);
            return;
        }

        drawBlock(canvas, paint, line, colors, lineIndex);

        // Jeder Buchstabe schiebt sich über seinen linken Nachbarn.
        foreach (Letter letter in line.Letters)
        {
            drawLetter(canvas, paint, line, letter, colors, lineIndex);
        }

        foreach (Letter letter in line.Letters)
        {
            drawDrip(canvas, paint, letter, colors, lineIndex);
        }
    }

    // Vorgesprühte Wolke, Nebel und Spritzer hinter dem Schriftzug.
    private static void drawCloud(SKCanvas canvas, SKPaint paint, Line line, VisualColors colors, int lineIndex)
    {
        SKRect bounds = line.Bounds;
        SKColor mist = colors.Of(lineIndex + 2);
        using (SKMaskFilter soft = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 34f))
        {
            paint.MaskFilter = soft;
            paint.Style = SKPaintStyle.StrokeAndFill;
            paint.StrokeWidth = 84f;
            paint.Color = VisualPainter.Fade(mist, 0.55f);
            foreach (Letter letter in line.Letters)
            {
                canvas.DrawPath(letter.Shape, paint);
            }

            paint.MaskFilter = null;
        }

        paint.Style = SKPaintStyle.Fill;
        for (int splash = 0; splash < 5; splash++)
        {
            int seed = (lineIndex * 100) + splash;
            SKColor color = colors.Of(splash + lineIndex + 1);
            float centerX = bounds.Left + (bounds.Width * (0.06f + (0.88f * VisualPainter.Noise(seed, 5))));
            float centerY = splash % 2 == 0 ? bounds.Top + 34f : bounds.Bottom - 40f;
            for (int drop = 0; drop < 46; drop++)
            {
                float angle = VisualPainter.Noise(seed, drop + 10) * MathF.Tau;
                float distance = 24f + (190f * VisualPainter.Noise(seed, drop + 60) * VisualPainter.Noise(seed, drop + 110));
                float radius = 1.5f + (11f * MathF.Pow(VisualPainter.Noise(seed, drop + 160), 4f)) + (distance < 50f ? 8f : 0f);
                (float sine, float cosine) = MathF.SinCos(angle);
                paint.Color = VisualPainter.Fade(color, 0.85f);
                canvas.Save();
                canvas.Translate(centerX + (cosine * distance), centerY + (sine * distance * 0.8f));
                canvas.RotateRadians(angle);
                canvas.DrawOval(0f, 0f, radius * (1f + (distance / 70f)), radius, paint);
                canvas.Restore();
            }
        }
    }

    // Leuchtrand außen, dann der Block nach links unten: farbige Felder zwischen schwarzen Konturen.
    private static void drawBlock(SKCanvas canvas, SKPaint paint, Line line, VisualColors colors, int lineIndex)
    {
        const float Step = 2f;
        SKColor rim = VisualPainter.Mix(colors.Of(lineIndex + 2), SKColors.White, 0.25f);
        strokeAll(44f, rim, 0f, BlockDepth);
        strokeAll(26f, SKColors.Black, 0f, BlockDepth);

        SKColor[] fields = [colors.Of(lineIndex + 1), colors.Of(lineIndex + 1), VisualPainter.Mix(colors.Of(lineIndex + 3), SKColors.Black, 0.12f), VisualPainter.Mix(colors.Of(lineIndex + 3), SKColors.Black, 0.12f)];
        using SKShader stripes = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(118f, 34f), fields, [0f, 0.5f, 0.5f, 1f], SKShaderTileMode.Repeat);
        paint.Shader = stripes;
        strokeAll(7f, SKColors.Black, 6f, BlockDepth);
        paint.Shader = null;

        void strokeAll(float thickness, SKColor color, float start, float end)
        {
            paint.Style = SKPaintStyle.StrokeAndFill;
            paint.StrokeWidth = thickness;
            paint.Color = color;
            for (float depth = end; depth >= start; depth -= Step)
            {
                canvas.Save();
                canvas.Translate(-depth * 0.72f, depth);
                foreach (Letter letter in line.Letters)
                {
                    canvas.DrawPath(letter.Shape, paint);
                }

                canvas.Restore();
            }
        }
    }

    private static void drawLetter(SKCanvas canvas, SKPaint paint, Line line, Letter letter, VisualColors colors, int lineIndex)
    {
        SKRect bounds = letter.Bounds;
        paint.Style = SKPaintStyle.StrokeAndFill;
        paint.StrokeWidth = 17f;
        paint.Color = SKColors.Black;
        canvas.DrawPath(letter.Shape, paint);

        SKColor upper = colors.Of(lineIndex);
        SKColor lower = colors.Of(lineIndex + 1);
        using SKShader fade = SKShader.CreateLinearGradient(
            new SKPoint(0f, line.Bounds.Top + 70f),
            new SKPoint(0f, line.Bounds.Bottom - 70f),
            [VisualPainter.Mix(upper, SKColors.Black, 0.18f), upper, VisualPainter.Mix(upper, lower, 0.55f), lower, VisualPainter.Mix(lower, SKColors.White, 0.35f)],
            [0f, 0.3f, 0.52f, 0.72f, 1f],
            SKShaderTileMode.Clamp);
        paint.Style = SKPaintStyle.Fill;
        paint.Shader = fade;
        canvas.DrawPath(letter.Shape, paint);
        paint.Shader = null;

        canvas.Save();
        canvas.ClipPath(letter.Shape, SKClipOperation.Intersect, true);
        drawFilling(canvas, paint, bounds, letter.Seed, colors, lineIndex);
        canvas.Restore();

        // Schatten unten rechts und Glanz oben links: der Rest, der beim Verschieben der Form übersteht.
        drawEdge(canvas, paint, letter.Shape, -9f, -9f, 3f, VisualPainter.Fade(VisualPainter.Mix(upper, SKColors.Black, 0.6f), 0.55f));
        drawEdge(canvas, paint, letter.Shape, 7f, 8f, 9f, VisualPainter.Fade(SKColors.White, 0.92f));

        // Ein Stern dort, wo das Licht die Dose traf.
        if (letter.Seed % 3 == 0)
        {
            drawSparkle(canvas, paint, bounds.Left + (bounds.Width * 0.30f), bounds.Top + 32f, 30f);
        }
    }

    // Farbfelder und Blasen im Buchstaben.
    private static void drawFilling(SKCanvas canvas, SKPaint paint, SKRect bounds, int seed, VisualColors colors, int lineIndex)
    {
        SKColor patch = colors.Of(lineIndex + 4);
        float edge = bounds.Top + (bounds.Height * (0.52f + (0.16f * VisualPainter.Noise(seed, 20))));
        using SKPathBuilder builder = new();
        builder.MoveTo(bounds.Left - 10f, edge + 40f);
        builder.CubicTo(bounds.Left + (bounds.Width * 0.3f), edge - 50f, bounds.Left + (bounds.Width * 0.6f), edge + 70f, bounds.Right + 10f, edge - 20f);
        builder.LineTo(bounds.Right + 10f, edge + 14f);
        builder.CubicTo(bounds.Left + (bounds.Width * 0.6f), edge + 116f, bounds.Left + (bounds.Width * 0.3f), edge + 4f, bounds.Left - 10f, edge + 92f);
        builder.Close();
        using SKPath wave = builder.Detach();
        paint.Color = VisualPainter.Fade(patch, 0.85f);
        canvas.DrawPath(wave, paint);
        for (int bubble = 0; bubble < 13; bubble++)
        {
            float share = VisualPainter.Noise(seed, bubble + 30);
            float centerX = bounds.Left + (bounds.Width * VisualPainter.Noise(seed, bubble + 50));
            float centerY = bounds.Top + (bounds.Height * (0.05f + (0.5f * share)));
            paint.Color = VisualPainter.Fade(SKColors.White, 0.75f - (0.5f * share));
            canvas.DrawCircle(centerX, centerY, 3f + (10f * VisualPainter.Noise(seed, bubble + 70)), paint);
        }
    }

    private static void drawEdge(SKCanvas canvas, SKPaint paint, SKPath shape, float shiftX, float shiftY, float inset, SKColor color)
    {
        using SKPaint border = new() { Style = SKPaintStyle.Stroke, StrokeWidth = inset * 2f, StrokeJoin = SKStrokeJoin.Round };
        using SKPath? rim = border.GetFillPath(shape);
        using SKPath? inner = rim is null ? null : shape.Op(rim, SKPathOp.Difference);
        if (inner is null || inner.IsEmpty)
        {
            return;
        }

        using SKPath moved = new(inner);
        moved.Offset(shiftX, shiftY);
        using SKPath? crescent = inner.Op(moved, SKPathOp.Difference);
        if (crescent is not null)
        {
            paint.Style = SKPaintStyle.Fill;
            paint.Color = color;
            canvas.DrawPath(crescent, paint);
        }
    }

    private static void drawSparkle(SKCanvas canvas, SKPaint paint, float centerX, float centerY, float size)
    {
        using SKPathBuilder builder = new();
        builder.MoveTo(centerX, centerY - size);
        builder.QuadTo(centerX, centerY, centerX + size, centerY);
        builder.QuadTo(centerX, centerY, centerX, centerY + size);
        builder.QuadTo(centerX, centerY, centerX - size, centerY);
        builder.QuadTo(centerX, centerY, centerX, centerY - size);
        builder.Close();
        using SKPath star = builder.Detach();
        paint.Style = SKPaintStyle.Fill;
        paint.Color = SKColors.White;
        canvas.DrawPath(star, paint);
        canvas.DrawCircle(centerX, centerY, size * 0.2f, paint);
    }

    // Zu dick aufgetragen: Unter manchen Buchstaben läuft die Farbe herunter.
    private static void drawDrip(SKCanvas canvas, SKPaint paint, Letter letter, VisualColors colors, int lineIndex)
    {
        if (letter.Seed % 2 != 0)
        {
            return;
        }

        SKColor color = VisualPainter.Mix(colors.Of(lineIndex + 1), SKColors.White, 0.2f);
        for (int drip = 0; drip < 2; drip++)
        {
            float left = letter.Bounds.Left + (letter.Bounds.Width * (0.2f + (0.6f * VisualPainter.Noise(letter.Seed, drip + 90))));
            float start = lowestPoint(letter.Shape, letter.Bounds, left);
            float length = 34f + (84f * VisualPainter.Noise(letter.Seed, drip + 95));
            if (float.IsNaN(start))
            {
                continue;
            }

            float thickness = 9f + (4f * drip);
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = thickness + 9f;
            paint.Color = SKColors.Black;
            canvas.DrawLine(left, start + 4f, left, start + length, paint);
            paint.StrokeWidth = thickness;
            paint.Color = color;
            canvas.DrawLine(left, start - 14f, left, start + length, paint);
            paint.Style = SKPaintStyle.Fill;
            canvas.DrawCircle(left, start + length, thickness * 0.75f, paint);
        }
    }

    private static float lowestPoint(SKPath shape, SKRect bounds, float left)
    {
        for (float top = bounds.Bottom; top > bounds.MidY; top -= 4f)
        {
            if (shape.Contains(left, top))
            {
                return top;
            }
        }

        return float.NaN;
    }

    private sealed record Letter(SKPath Shape, SKRect Bounds, int Seed);

    private sealed record Line(List<Letter> Letters, SKRect Bounds);
}
