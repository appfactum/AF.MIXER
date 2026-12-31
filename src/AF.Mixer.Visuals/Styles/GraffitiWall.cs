using System.Collections.Concurrent;
using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Unbewegter Teil des Stils „Breakdance“: Ziegelwand mit dem Songtitel als Graffiti und davor der nasse Asphalt. Entsteht
/// einmal je Titel und Farbwelt; danach kostet er nur noch das Kopieren eines Bildes.
/// </summary>
internal static class GraffitiWall
{
    /// <summary>Unterkante der Wand im Bild.</summary>
    public const float Foot = 620f;

    private const int MaximumPictures = 4;
    private const int PixelWidth = (int)VisualStyle.Width;
    private const int PixelHeight = (int)VisualStyle.Height;

    private static readonly SKSamplingOptions Sharp = new(SKFilterMode.Linear);

    private static readonly ConcurrentDictionary<Key, Lazy<SKImage>> s_pictures = new();

    /// <summary>Das Bild zu Titel und Farben; mehrere Zeichen-Threads teilen es sich.</summary>
    public static SKImage For(string title, VisualColors colors)
    {
        Key key = new(title, colors.Dark, colors.Middle, colors.Of(0), colors.Of(1), colors.Of(2), colors.Of(3), colors.Of(4));
        if (s_pictures.TryGetValue(key, out Lazy<SKImage>? known))
        {
            return known.Value;
        }

        // Ein anderer Thread kann ein altes Bild gerade noch zeichnen: Freigegeben wird es erst von der Speicherbereinigung.
        if (s_pictures.Count >= MaximumPictures)
        {
            s_pictures.Clear();
        }

        return s_pictures.GetOrAdd(key, _ => new Lazy<SKImage>(() => create(title, colors))).Value;
    }

    private static SKImage create(string title, VisualColors colors)
    {
        SKImageInfo format = new(PixelWidth, PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        using SKSurface surface = SKSurface.Create(format);
        SKCanvas canvas = surface.Canvas;
        canvas.Clear(SKColors.Black);
        using (SKSurface wall = SKSurface.Create(new SKImageInfo(PixelWidth, (int)Foot, SKColorType.Bgra8888, SKAlphaType.Premul)))
        {
            drawBricks(wall.Canvas, colors);
            drawTags(wall.Canvas, colors);
            using (GraffitiLettering lettering = new(title))
            {
                lettering.Draw(wall.Canvas, new SKRect(120f, 26f, 1_800f, 560f), colors);
            }

            drawRelief(wall.Canvas);
            drawLight(wall.Canvas);
            using SKImage picture = wall.Snapshot();
            canvas.DrawImage(picture, 0f, 0f, Sharp);
            drawAsphalt(canvas, picture, colors);
        }

        using SKImage finished = surface.Snapshot();
        using SKBitmap grained = SKBitmap.FromImage(finished);
        addGrain(grained);
        grained.SetImmutable();
        return SKImage.FromBitmap(grained);
    }

    private static void drawBricks(SKCanvas canvas, VisualColors colors)
    {
        const float BrickWidth = 96f;
        const float BrickHeight = 34f;
        const float Joint = 5f;
        using SKPaint paint = new() { IsAntialias = true };

        // In einer Farbwelt ohne Farbe bleibt auch der Ziegel grau.
        SKColor tint = colors.Middle;
        bool isGray = tint.Red == tint.Green && tint.Green == tint.Blue;
        SKColor stone = VisualPainter.Mix(tint, isGray ? new SKColor(0x68, 0x68, 0x68) : new SKColor(0x8A, 0x5A, 0x52), 0.45f);
        canvas.Clear(VisualPainter.Mix(stone, SKColors.Black, 0.62f));
        for (int row = 0; row * BrickHeight < Foot; row++)
        {
            for (int column = -1; column * BrickWidth < VisualStyle.Width; column++)
            {
                float tone = VisualPainter.Noise((row * 97) + column, 3);
                float left = (column * BrickWidth) + (row % 2 == 0 ? 0f : BrickWidth / 2f);
                float top = row * BrickHeight;
                paint.Color = VisualPainter.Mix(stone, tone > 0.9f ? colors.Dark : SKColors.Black, 0.08f + (0.34f * tone));
                canvas.DrawRoundRect(left, top, BrickWidth - Joint, BrickHeight - Joint, 3f, 3f, paint);
                paint.Color = VisualPainter.Fade(SKColors.White, 0.07f);
                canvas.DrawRect(left + 2f, top, BrickWidth - Joint - 4f, 2f, paint);
            }
        }
    }

    // Die Fugen drücken durch die Farbe, sonst klebte der Schriftzug wie ein Aufkleber auf der Wand.
    private static void drawRelief(SKCanvas canvas)
    {
        const float BrickWidth = 96f;
        const float BrickHeight = 34f;
        using SKPaint paint = new() { IsAntialias = false };
        for (int row = 0; row * BrickHeight < Foot; row++)
        {
            float top = (row * BrickHeight) + BrickHeight - 5f;
            paint.Color = VisualPainter.Fade(SKColors.Black, 0.22f);
            canvas.DrawRect(0f, top, VisualStyle.Width, 4f, paint);
            paint.Color = VisualPainter.Fade(SKColors.White, 0.06f);
            canvas.DrawRect(0f, top + 4f, VisualStyle.Width, 2f, paint);
            for (int column = 0; column * BrickWidth < VisualStyle.Width + BrickWidth; column++)
            {
                float left = (column * BrickWidth) + (row % 2 == 0 ? 0f : BrickWidth / 2f) - 5f;
                paint.Color = VisualPainter.Fade(SKColors.Black, 0.20f);
                canvas.DrawRect(left, row * BrickHeight, 4f, BrickHeight - 5f, paint);
                float tone = VisualPainter.Noise((row * 97) + column, 8);
                paint.Color = VisualPainter.Fade(SKColors.Black, 0.12f * tone);
                canvas.DrawRect(left + 4f, row * BrickHeight, BrickWidth - 5f, BrickHeight - 5f, paint);
            }
        }
    }

    // Kleine Namenszüge am Rand.
    private static void drawTags(SKCanvas canvas, VisualColors colors)
    {
        using SKPaint paint = new() { IsAntialias = true };
        using SKFont font = new(VisualFonts.Graffiti, 62f);
        tag("AF.Mixer", 44f, 586f, -7f, VisualPainter.Fade(colors.Of(2), 0.8f));
        tag("B-Boy", 1_718f, 590f, -10f, VisualPainter.Fade(colors.Of(0), 0.75f));

        void tag(string text, float left, float baseline, float degrees, SKColor color)
        {
            canvas.Save();
            canvas.Translate(left, baseline);
            canvas.RotateDegrees(degrees);
            paint.Color = color;
            canvas.DrawText(text, 0f, 0f, SKTextAlign.Left, font, paint);
            canvas.Restore();
        }
    }

    private static void drawLight(SKCanvas canvas)
    {
        using SKShader vignette = SKShader.CreateRadialGradient(
            new SKPoint(960f, 270f), 1_180f, [VisualPainter.Fade(SKColors.Black, 0f), VisualPainter.Fade(SKColors.Black, 0.10f), VisualPainter.Fade(SKColors.Black, 0.72f)], [0f, 0.55f, 1f], SKShaderTileMode.Clamp);
        using SKPaint paint = new() { Shader = vignette };
        canvas.DrawRect(0f, 0f, VisualStyle.Width, Foot, paint);
        using SKShader ground = SKShader.CreateLinearGradient(
            new SKPoint(0f, Foot - 90f), new SKPoint(0f, Foot), [VisualPainter.Fade(SKColors.Black, 0f), VisualPainter.Fade(SKColors.Black, 0.75f)], SKShaderTileMode.Clamp);
        paint.Shader = ground;
        canvas.DrawRect(0f, Foot - 90f, VisualStyle.Width, 90f, paint);
    }

    // Dunkler, nasser Asphalt: Die Wand spiegelt sich verschwommen darin.
    private static void drawAsphalt(SKCanvas canvas, SKImage wall, VisualColors colors)
    {
        SKRect street = new(0f, Foot, VisualStyle.Width, VisualStyle.Height);
        SKColor tar = VisualPainter.Mix(colors.Dark, new SKColor(0x26, 0x26, 0x28), 0.6f);
        using SKPaint paint = new() { IsAntialias = true };
        using (SKShader ground = SKShader.CreateLinearGradient(
            new SKPoint(0f, Foot), new SKPoint(0f, VisualStyle.Height), [VisualPainter.Mix(tar, SKColors.Black, 0.55f), tar, VisualPainter.Mix(tar, SKColors.Black, 0.35f)], SKShaderTileMode.Clamp))
        {
            paint.Shader = ground;
            canvas.DrawRect(street, paint);
            paint.Shader = null;
        }

        using SKImageFilter blur = SKImageFilter.CreateBlur(16f, 26f);
        using SKPaint mirror = new() { ImageFilter = blur, BlendMode = SKBlendMode.Plus, Color = VisualPainter.Fade(SKColors.White, 0.34f) };
        canvas.Save();
        canvas.ClipRect(street);
        canvas.Translate(0f, Foot * 1.72f);
        canvas.Scale(1f, -0.72f);
        canvas.DrawImage(wall, 0f, 0f, Sharp, mirror);
        canvas.Restore();

        // Bordstein und Schatten am Fuß der Wand.
        paint.Color = VisualPainter.Mix(tar, SKColors.White, 0.16f);
        canvas.DrawRect(0f, Foot, VisualStyle.Width, 9f, paint);
        paint.Color = VisualPainter.Fade(SKColors.Black, 0.7f);
        canvas.DrawRect(0f, Foot + 9f, VisualStyle.Width, 7f, paint);
    }

    // Körnung: feiner Putz auf der Wand, nach vorn gröber werdende Splitter im Asphalt.
    private static unsafe void addGrain(SKBitmap picture)
    {
        const float SplinterShare = 0.988f;
        float[] grains = new float[picture.Width];
        uint state = 0x9E3779B9u;
        float grainSize = 1f;
        float rowsLeft = 0f;
        byte* pixels = (byte*)picture.GetPixels();
        for (int row = 0; row < picture.Height; row++)
        {
            bool isStreet = row >= Foot;
            float nearness = isStreet ? (row - Foot) / (VisualStyle.Height - Foot) : 0f;
            rowsLeft--;
            if (rowsLeft < 0f)
            {
                grainSize = isStreet ? 1.2f + (1.1f * nearness) : 1.6f;
                rowsLeft += grainSize;
                for (int grain = 0; grain < grains.Length; grain++)
                {
                    state ^= state << 13;
                    state ^= state >> 17;
                    state ^= state << 5;
                    grains[grain] = state * (1f / 4_294_967_296f);
                }
            }

            byte* pixel = pixels + (row * picture.RowBytes);
            for (int column = 0; column < picture.Width; column++, pixel += 4)
            {
                float grain = grains[(int)(column / grainSize)];
                bool isSplinter = isStreet && grain > SplinterShare;
                float factor = isStreet ? (isSplinter ? 1.9f : 0.72f + (0.5f * grain)) : 0.91f + (0.18f * grain);
                float lift = isSplinter ? 10f : 0f;
                pixel[0] = (byte)Math.Min(255f, (pixel[0] * factor) + lift);
                pixel[1] = (byte)Math.Min(255f, (pixel[1] * factor) + lift);
                pixel[2] = (byte)Math.Min(255f, (pixel[2] * factor) + lift);
            }
        }
    }

    private readonly record struct Key(string Title, SKColor Dark, SKColor Middle, SKColor First, SKColor Second, SKColor Third, SKColor Fourth, SKColor Fifth);
}
