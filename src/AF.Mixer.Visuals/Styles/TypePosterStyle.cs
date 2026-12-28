using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Schriftplakat: Der Songtitel ist das Bild. Riesige Buchstaben dehnen sich mit den Frequenzen, alle zwei Takte wechseln
/// Farben und Muster.
/// </summary>
public sealed class TypePosterStyle : VisualStyle
{
    private const float Margin = 60f;
    private const float LineGap = 28f;
    private const float LetterGap = 14f;
    private const float LetterSize = 200f;
    private const int MaximumLines = 3;

    private static readonly Lazy<SKTypeface> PosterFont = new(loadPosterFont);
    private static readonly Dictionary<string, Letter> Letters = [];

    /// <inheritdoc />
    public override string Identifier => "poster";

    /// <inheritdoc />
    public override bool IsLight => true;

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#111111", "#f4efe6", "#ff4b1f", "#1f4bff", "#ffc800", "#00a878", "#ff7bbf");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        int section = (int)(scene.Beat / 8.0);
        (SKColor ground, SKColor ink) = (section % 6) switch
        {
            0 => (colors.Of(0), colors.Middle),
            1 => (colors.Of(2), colors.Dark),
            2 => (colors.Of(1), colors.Middle),
            3 => (colors.Middle, colors.Dark),
            4 => (colors.Of(4), colors.Dark),
            _ => (colors.Of(3), colors.Middle),
        };
        SKColor accent = colors.Of(section + 3) == ground ? colors.Of(2) : colors.Of(section + 3);
        painter.Rectangle(0f, 0f, Width, Height, ground);
        drawPattern(painter, scene, section % 4, accent);
        drawTitle(painter, scene, ink);
        int position = (int)(scene.Beat % 16.0);
        for (int step = 0; step < 16; step++)
        {
            painter.Rectangle(Margin + (step * 18f), Height - 42f, 12f, step <= position ? 22f : 5f, ink);
        }
    }

    /// <summary>Verteilt den Titel auf höchstens drei Zeilen; überzählige Wörter rücken an die kürzeste Nachbarschaft.</summary>
    internal static List<string> Lines(string title)
    {
        List<string> lines = [.. title.ToUpper(CultureInfo.CurrentCulture).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];
        while (lines.Count > MaximumLines)
        {
            int shortest = 0;
            for (int index = 1; index < lines.Count - 1; index++)
            {
                if (lines[index].Length + lines[index + 1].Length < lines[shortest].Length + lines[shortest + 1].Length)
                {
                    shortest = index;
                }
            }

            lines[shortest] = lines[shortest] + " " + lines[shortest + 1];
            lines.RemoveAt(shortest + 1);
        }

        return lines.Count == 0 ? ["AF.MIXER"] : lines;
    }

    private static void drawPattern(VisualPainter painter, VisualScene scene, int pattern, SKColor color)
    {
        SoundFrame sound = scene.Sound;
        switch (pattern)
        {
            case 0:
                painter.Disc(1_330f, 540f, 300f + (190f * scene.Kick) + (60f * sound.Bass), color);
                break;
            case 1:
                float shift = (float)(scene.Beat % 4.0 / 4.0) * 68f;
                for (int stripe = -1; stripe < 16; stripe++)
                {
                    painter.Rectangle(0f, (stripe * 68f) + shift, Width, 18f + (34f * sound.Bands[Math.Max(0, stripe) * 3]), color);
                }

                break;
            case 2:
                SKCanvas canvas = painter.Canvas;
                canvas.Save();
                canvas.Translate(560f, 560f);
                for (int ray = 0; ray < 20; ray++)
                {
                    canvas.RotateDegrees(360f / 20f);
                    painter.Rectangle(0f, -26f, 640f + (500f * sound.Bands[ray * 2]), 38f, color);
                }

                canvas.Restore();
                break;
            default:
                for (int row = 0; row < 7; row++)
                {
                    for (int column = 0; column < 12; column++)
                    {
                        painter.Disc(80f + (column * 160f), 60f + (row * 160f), 12f + (58f * sound.Bands[((column * 4) + (row * 3)) % 60]) + (12f * scene.Kick), color);
                    }
                }

                break;
        }
    }

    private static void drawTitle(VisualPainter painter, VisualScene scene, SKColor ink)
    {
        List<string> lines = Lines(scene.Title);
        Span<float> lineShares = stackalloc float[MaximumLines];
        float shareSum = 0f;
        int beatLine = (int)scene.Beat % lines.Count;
        for (int line = 0; line < lines.Count; line++)
        {
            lineShares[line] = 1f + (0.55f * scene.Sound.Bands[6 + (line * 14)]) + (line == beatLine ? 0.35f * scene.Kick : 0f);
            shareSum += lineShares[line];
        }

        float available = Height - (2f * Margin) - (LineGap * (lines.Count - 1));
        float top = Margin;
        for (int line = 0; line < lines.Count; line++)
        {
            float height = available * lineShares[line] / shareSum;
            drawLine(painter, scene, lines[line], line, top, height, ink);
            top += height + LineGap;
        }
    }

    // Jeder Buchstabe füllt die Zeilenhöhe; seine Breite folgt seinem Frequenzband, die Zeile bleibt gleich breit.
    private static void drawLine(VisualPainter painter, VisualScene scene, string text, int line, float top, float height, SKColor ink)
    {
        List<Letter> letters = [];
        TextElementEnumerator characters = StringInfo.GetTextElementEnumerator(text);
        while (characters.MoveNext())
        {
            letters.Add(letter(characters.GetTextElement()));
        }

        float[] widths = new float[letters.Count];
        float total = 0f;
        for (int index = 0; index < letters.Count; index++)
        {
            float energy = scene.Sound.Bands[Math.Clamp(4 + (line * 13) + (index * 4 % 48), 0, SoundFrame.BandCount - 1)];
            widths[index] = letters[index].Bounds.Width * (0.7f + (energy * 1.1f));
            total += widths[index];
        }

        float gap = letters.Count > 20 ? 4f : LetterGap;
        float scale = (Width - (2f * Margin) - (gap * (letters.Count - 1))) / Math.Max(1f, total);
        float left = Margin;
        SKCanvas canvas = painter.Canvas;
        for (int index = 0; index < letters.Count; index++)
        {
            float width = widths[index] * scale;
            SKRect bounds = letters[index].Bounds;
            if (letters[index].Shape is SKPath shape)
            {
                canvas.Save();
                canvas.Translate(left, top);

                // Flache Zeichen (Punkt, Bindestrich) behalten ihre Lage in der Zeile, statt sie ganz zu füllen.
                float verticalScale = height / Math.Max(letters[index].LineHeight, bounds.Bottom - letters[index].LineTop);
                canvas.Scale(width / Math.Max(1f, bounds.Width), verticalScale);
                canvas.Translate(-bounds.Left, -letters[index].LineTop);
                painter.Shape(shape, ink);
                canvas.Restore();
            }

            left += width + gap;
        }
    }

    private static Letter letter(string character)
    {
        lock (Letters)
        {
            if (Letters.TryGetValue(character, out Letter? known))
            {
                return known;
            }

            // Zeichen, die die Plakatschrift nicht hat (andere Alphabete), kommen aus einer Schrift des Systems.
            SKTypeface typeface = PosterFont.Value;
            if (!hasGlyphs(typeface, character) && SKFontManager.Default.MatchCharacter(null, SKFontStyle.Bold, null, char.ConvertToUtf32(character, 0)) is { } other)
            {
                typeface = other;
            }

            using SKFont font = new(typeface, LetterSize);
            SKPath shape = font.GetTextPath(character, new SKPoint(0f, 0f));
            SKRect capital = capitalBounds(typeface);
            SKRect bounds = shape.TightBounds;
            bool isVisible = !shape.IsEmpty && bounds.Width > 0.5f;
            float lineTop = isVisible ? Math.Min(bounds.Top, capital.Top) : capital.Top;
            Letter created = new(isVisible ? shape : null, isVisible ? bounds : new SKRect(0f, capital.Top, LetterSize * 0.18f, 0f), lineTop, Math.Max(bounds.Bottom, 0f) - lineTop);
            Letters[character] = created;
            return created;
        }
    }

    private static bool hasGlyphs(SKTypeface typeface, string character)
    {
        using SKFont font = new(typeface, LetterSize);
        return font.ContainsGlyphs(character);
    }

    private static SKRect capitalBounds(SKTypeface typeface)
    {
        using SKFont font = new(typeface, LetterSize);
        using SKPath shape = font.GetTextPath("H", new SKPoint(0f, 0f));
        return shape.IsEmpty ? new SKRect(0f, -LetterSize * 0.75f, LetterSize * 0.5f, 0f) : shape.TightBounds;
    }

    private static SKTypeface loadPosterFont()
    {
        using Stream? stream = typeof(TypePosterStyle).Assembly.GetManifestResourceStream("AF.Mixer.Visuals.Fonts.Anton.ttf");
        return (stream is null ? null : SKTypeface.FromStream(stream)) ?? SKTypeface.Default;
    }

    private sealed record Letter(SKPath? Shape, SKRect Bounds, float LineTop, float LineHeight);
}
