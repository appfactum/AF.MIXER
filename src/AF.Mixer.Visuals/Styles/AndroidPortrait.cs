using System.Runtime.Intrinsics;
using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Der gerenderte Kopf des Stils „Androidin“: je Lichtquelle ein Bild, erst beim Zeichnen nach der Musik gemischt. So
/// bleibt das Licht echt (Spiegelungen, Schatten, Metall), kostet aber nur eine Rechnung je Bildpunkt. Alle Bilder
/// sind gestaucht mit √(x / (x + 0,6)), damit helles Licht nicht abschneidet. Mit Grafikkarte mischt sie ein Shader,
/// ohne sie der Prozessor über Tabellen; beide Wege ergeben dasselbe Bild.
/// </summary>
internal sealed class AndroidPortrait
{
    /// <summary>Linker Rand der Bilder im gedachten Bild; rechts, oben und unten reichen sie bis an den Rand.</summary>
    public const float Left = 576f;

    /// <summary>Segmente des Leuchtrings je Hälfte (oben hoch, unten tief).</summary>
    public const int SegmentCount = 24;

    private const string Program = """
        uniform shader keyLight; uniform shader sideLights; uniform shader spineLights; uniform shader partLights; uniform shader mask; uniform shader ring;
        uniform float keyStrength; uniform float3 leftColor; uniform float3 rightColor; uniform float3 cupColor; uniform float3 lineColor; uniform float3 lowColor;
        uniform float3 middleColor; uniform float3 highColor; uniform float3 innerColor;
        float3 light(float3 code) { float3 square = code * code; return 0.6 * square / max(1.0 - square, 0.004); }
        half4 main(float2 place) {
            float2 cover = mask.eval(place).rg;
            float3 key = light(keyLight.eval(place).rgb); float3 sides = light(sideLights.eval(place).rgb);
            float3 spine = light(spineLights.eval(place).rgb); float3 parts = light(partLights.eval(place).rgb);
            float segment = ring.eval(float2(cover.g * 24.0, 0.5)).r;
            float3 sum = key * keyStrength * float3(1.0, 0.97, 0.94) + sides.r * leftColor + sides.g * rightColor + sides.b * cupColor
                + spine.r * lowColor + spine.g * middleColor + spine.b * highColor
                + parts.r * lineColor + parts.g * innerColor + parts.b * segment * segment * cupColor * 1.6;
            float peak = max(sum.r, max(sum.g, sum.b));
            sum += min(max(peak - 1.0, 0.0) * 0.1, 1.2) * 0.3 * peak;
            sum = clamp(sum * (2.51 * sum + 0.03) / (sum * (2.43 * sum + 0.59) + 0.14), 0.0, 1.0);
            return half4(half3(pow(sum, float3(0.4545)) * cover.r), cover.r);
        }
        """;

    private const int ToneCount = 4_096;
    private const int LevelCount = 4;

    private static readonly float[] s_light = [.. Enumerable.Range(0, 256).Select(code => lightOf(code / 255f))];
    private static readonly byte[] s_tones = [.. Enumerable.Range(0, ToneCount).Select(toneOf)];
    private static readonly Lazy<AndroidPortrait> s_shared = new(() => new AndroidPortrait());

    private readonly SKRuntimeEffect _effect;
    private readonly PictureShaders _exact;
    private readonly PictureShaders _reduced;
    private readonly SKBitmap[][] _levels;

    private AndroidPortrait()
    {
        _effect = SKRuntimeEffect.CreateShader(Program, out string errors) ?? throw new InvalidOperationException(errors);
        SKBitmap[] full = [decode("key.jpg", SKColorType.Bgra8888), pack("left.jpg", "right.jpg", "cup.jpg"), pack("low.jpg", "middle.jpg", "high.jpg"), pack("lines.jpg", "inner.jpg", "ring.jpg"), pack("mask.jpg", "segments.png", null)];
        _levels = new SKBitmap[LevelCount][];
        _levels[0] = full;
        for (int level = 1; level < LevelCount; level++)
        {
            _levels[level] = [.. _levels[level - 1].Select(halve)];
        }

        SKImage[] pictures = [.. full.Select(SKImage.FromBitmap)];

        // In voller Größe und darüber genügt der einfache Zugriff; verkleinert braucht es Zwischenstufen gegen Flimmern.
        _exact = PictureShaders.Of(pictures, new SKSamplingOptions(SKFilterMode.Linear));
        _reduced = PictureShaders.Of(pictures, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Nearest));
    }

    /// <summary>Der Kopf; die Bilder werden beim ersten Gebrauch einmal für alle Zeichen-Threads geladen.</summary>
    public static AndroidPortrait Shared => s_shared.Value;

    /// <summary>Mischt die Lichter und zeichnet den Kopf.</summary>
    /// <param name="painter">Ziel.</param>
    /// <param name="lights">Farbe und Stärke jeder Lichtquelle.</param>
    /// <param name="segments">Helligkeit der Segmente des Leuchtrings, 0 … 1.</param>
    public void Draw(VisualPainter painter, in PortraitLights lights, ReadOnlySpan<float> segments)
    {
        if (!painter.IsOnGraphicsCard)
        {
            drawOnProcessor(painter, lights, segments);
            return;
        }

        using SKBitmap ringPicture = new(new SKImageInfo(SegmentCount, 1, SKColorType.Bgra8888, SKAlphaType.Opaque));
        for (int segment = 0; segment < SegmentCount; segment++)
        {
            byte brightness = (byte)MathF.Round(Math.Clamp(segments[segment], 0f, 1f) * 255f);
            ringPicture.SetPixel(segment, 0, new SKColor(brightness, brightness, brightness));
        }

        using SKShader ring = ringPicture.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Nearest));
        using SKRuntimeEffectUniforms uniforms = new(_effect)
        {
            ["keyStrength"] = lights.Key,
            ["leftColor"] = lights.Left,
            ["rightColor"] = lights.Right,
            ["cupColor"] = lights.Cup,
            ["lineColor"] = lights.Lines,
            ["lowColor"] = lights.Low,
            ["middleColor"] = lights.Middle,
            ["highColor"] = lights.High,
            ["innerColor"] = lights.Inner,
        };
        PictureShaders pictures = painter.Canvas.TotalMatrix.ScaleX > 0.95f ? _exact : _reduced;
        using SKRuntimeEffectChildren children = new(_effect)
        {
            ["keyLight"] = pictures.KeyLight,
            ["sideLights"] = pictures.SideLights,
            ["spineLights"] = pictures.SpineLights,
            ["partLights"] = pictures.PartLights,
            ["mask"] = pictures.Mask,
            ["ring"] = ring,
        };
        using SKShader mixture = _effect.ToShader(uniforms, children);
        painter.Fill(mixture, new SKRect(Left, 0f, VisualStyle.Width, VisualStyle.Height));
    }

    /// <summary>Farbe als Lichtstärke je Grundfarbe (linear), mal einem Faktor.</summary>
    public static float[] LightOf(SKColor color, float strength)
        => [linear(color.Red) * strength, linear(color.Green) * strength, linear(color.Blue) * strength];

    // Tabelle je Lichtquelle: Helligkeit im Bild → Licht in der Farbe der Quelle. Übrig bleiben je Bildpunkt elf Additionen.
    private unsafe void drawOnProcessor(VisualPainter painter, in PortraitLights lights, ReadOnlySpan<float> segments)
    {
        SKCanvas canvas = painter.Canvas;
        float scale = canvas.TotalMatrix.ScaleX;
        int level = 0;
        while (level < LevelCount - 1 && scale * (2 << level) <= 1.001f)
        {
            level++;
        }

        float size = 1 << level;
        SKBitmap[] pictures = _levels[level];
        SKRect clip = canvas.LocalClipBounds;
        int width = pictures[0].Width;
        int top = Math.Clamp((int)MathF.Floor(clip.Top / size) - 1, 0, pictures[0].Height);
        int bottom = Math.Clamp((int)MathF.Ceiling(clip.Bottom / size) + 1, 0, pictures[0].Height);
        if (bottom <= top)
        {
            return;
        }

        const int Codes = 256;
        const int KeyBlue = 0;
        const int KeyGreen = Codes;
        const int KeyRed = 2 * Codes;
        const int FirstLight = 3 * Codes;
        Vector128<float>[] tables = System.Buffers.ArrayPool<Vector128<float>>.Shared.Rent(12 * Codes);
        ReadOnlySpan<float[]> colors = [lights.Cup, lights.Right, lights.Left, lights.High, lights.Middle, lights.Low, lights.Cup, lights.Inner, lights.Lines];
        for (int code = 0; code < Codes; code++)
        {
            float light = s_light[code];
            tables[KeyBlue + code] = Vector128.Create(light * lights.Key * 0.94f, 0f, 0f, 0f);
            tables[KeyGreen + code] = Vector128.Create(0f, light * lights.Key * 0.97f, 0f, 0f);
            tables[KeyRed + code] = Vector128.Create(0f, 0f, light * lights.Key, 0f);
            for (int source = 0; source < colors.Length; source++)
            {
                float[] color = colors[source];
                tables[FirstLight + (source * Codes) + code] = Vector128.Create(color[2], color[1], color[0], 0f) * light;
            }
        }

        Span<float> ringStrengths = stackalloc float[Codes];
        for (int code = 0; code < Codes; code++)
        {
            float strength = segments[Math.Min((int)(code / 255f * SegmentCount), SegmentCount - 1)];
            ringStrengths[code] = strength * strength * 1.6f;
        }

        using SKBitmap mixed = new(new SKImageInfo(width, bottom - top, SKColorType.Bgra8888, SKAlphaType.Premul));
        fixed (Vector128<float>* table = tables)
        fixed (byte* tones = s_tones)
        {
            Vector128<float> half = Vector128.Create(0.6f);
            Vector128<float> toneScale = Vector128.Create(ToneCount - 1f);
            for (int row = top; row < bottom; row++)
            {
                byte* key = pixelsOf(pictures[0], row);
                byte* sides = pixelsOf(pictures[1], row);
                byte* spine = pixelsOf(pictures[2], row);
                byte* parts = pixelsOf(pictures[3], row);
                byte* mask = pixelsOf(pictures[4], row);
                byte* target = pixelsOf(mixed, row - top);
                for (int offset = 0; offset < width * 4; offset += 4)
                {
                    int cover = mask[offset + 2];
                    if (cover == 0)
                    {
                        *(uint*)(target + offset) = 0;
                        continue;
                    }

                    Vector128<float> sum = table[KeyBlue + key[offset]] + table[KeyGreen + key[offset + 1]] + table[KeyRed + key[offset + 2]]
                        + table[FirstLight + sides[offset]] + table[FirstLight + Codes + sides[offset + 1]] + table[FirstLight + (2 * Codes) + sides[offset + 2]]
                        + table[FirstLight + (3 * Codes) + spine[offset]] + table[FirstLight + (4 * Codes) + spine[offset + 1]] + table[FirstLight + (5 * Codes) + spine[offset + 2]]
                        + (table[FirstLight + (6 * Codes) + parts[offset]] * ringStrengths[mask[offset + 1]])
                        + table[FirstLight + (7 * Codes) + parts[offset + 1]] + table[FirstLight + (8 * Codes) + parts[offset + 2]];
                    float peak = MathF.Max(sum.GetElement(0), MathF.Max(sum.GetElement(1), sum.GetElement(2)));
                    if (peak > 1f)
                    {
                        sum += Vector128.Create(MathF.Min((peak - 1f) * 0.1f, 1.2f) * 0.3f * peak);
                    }

                    Vector128<int> tone = Vector128.ConvertToInt32(Vector128.Sqrt(sum / (sum + half)) * toneScale);
                    target[offset] = covered(tones[tone.GetElement(0)], cover);
                    target[offset + 1] = covered(tones[tone.GetElement(1)], cover);
                    target[offset + 2] = covered(tones[tone.GetElement(2)], cover);
                    target[offset + 3] = (byte)cover;
                }
            }
        }

        System.Buffers.ArrayPool<Vector128<float>>.Shared.Return(tables);
        painter.Picture(mixed, new SKRect(Left, top * size, Left + (width * size), bottom * size));
    }

    private static unsafe byte* pixelsOf(SKBitmap picture, int row) => (byte*)picture.GetPixels() + ((long)row * picture.RowBytes);

    private static byte covered(byte value, int cover) => (byte)(((value * cover) + 127) / 255);

    private static float lightOf(float code) => 0.6f * code * code / MathF.Max(1f - (code * code), 0.004f);

    // Filmkurve: helles Licht läuft weich ins Weiß.
    private static byte toneOf(int index)
    {
        float light = lightOf(index / (ToneCount - 1f));
        float tone = Math.Clamp(light * ((2.51f * light) + 0.03f) / ((light * ((2.43f * light) + 0.59f)) + 0.14f), 0f, 1f);
        return (byte)MathF.Round(MathF.Pow(tone, 0.4545f) * 255f);
    }

    // Halbe Größe durch Mitteln von je vier Bildpunkten.
    private static unsafe SKBitmap halve(SKBitmap picture)
    {
        SKBitmap smaller = new(new SKImageInfo(picture.Width / 2, picture.Height / 2, SKColorType.Bgra8888, SKAlphaType.Opaque));
        for (int row = 0; row < smaller.Height; row++)
        {
            byte* upper = pixelsOf(picture, row * 2);
            byte* lower = pixelsOf(picture, (row * 2) + 1);
            byte* target = pixelsOf(smaller, row);
            for (int offset = 0; offset < smaller.Width * 4; offset++)
            {
                int source = (offset / 4 * 8) + (offset % 4);
                target[offset] = (byte)((upper[source] + upper[source + 4] + lower[source] + lower[source + 4] + 2) / 4);
            }
        }

        smaller.SetImmutable();
        return smaller;
    }

    private static float linear(byte value) => MathF.Pow(value / 255f, 2.2f);

    // Drei Graustufenbilder werden Rot, Grün und Blau eines Bildes: ein Drittel der Zugriffe beim Mischen.
    private static SKBitmap pack(string red, string? green, string? blue)
    {
        using SKBitmap first = decode(red, SKColorType.Gray8);
        using SKBitmap? second = green is null ? null : decode(green, SKColorType.Gray8);
        using SKBitmap? third = blue is null ? null : decode(blue, SKColorType.Gray8);
        SKBitmap packed = new(new SKImageInfo(first.Width, first.Height, SKColorType.Bgra8888, SKAlphaType.Opaque));
        Span<byte> target = packed.GetPixelSpan();
        ReadOnlySpan<byte> reds = first.GetPixelSpan();
        ReadOnlySpan<byte> greens = second is null ? default : second.GetPixelSpan();
        ReadOnlySpan<byte> blues = third is null ? default : third.GetPixelSpan();
        for (int row = 0; row < first.Height; row++)
        {
            int source = row * first.RowBytes;
            int destination = row * packed.RowBytes;
            for (int column = 0; column < first.Width; column++, source++, destination += 4)
            {
                target[destination] = blues.IsEmpty ? (byte)0 : blues[source];
                target[destination + 1] = greens.IsEmpty ? (byte)0 : greens[source];
                target[destination + 2] = reds[source];
                target[destination + 3] = byte.MaxValue;
            }
        }

        packed.SetImmutable();
        return packed;
    }

    private static SKBitmap decode(string name, SKColorType colorType)
    {
        using Stream stream = typeof(AndroidPortrait).Assembly.GetManifestResourceStream("AF.Mixer.Visuals.Android." + name)
            ?? throw new InvalidOperationException("Missing picture: " + name);
        using SKCodec codec = SKCodec.Create(stream);
        SKBitmap picture = new(new SKImageInfo(codec.Info.Width, codec.Info.Height, colorType, SKAlphaType.Opaque));
        codec.GetPixels(picture.Info, picture.GetPixels());
        picture.SetImmutable();
        return picture;
    }

    /// <summary>Die Bilder als Füllungen, an ihre Stelle im Bild gerückt.</summary>
    private sealed record PictureShaders(SKShader KeyLight, SKShader SideLights, SKShader SpineLights, SKShader PartLights, SKShader Mask)
    {
        /// <summary>Füllungen mit einer Art des Bildzugriffs.</summary>
        public static PictureShaders Of(SKImage[] pictures, SKSamplingOptions sampling)
        {
            SKShader[] shaders = [.. pictures.Select(picture => picture.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, sampling, SKMatrix.CreateTranslation(Left, 0f)))];
            return new PictureShaders(shaders[0], shaders[1], shaders[2], shaders[3], shaders[4]);
        }
    }
}

/// <summary>Stärke und Farbe der Lichtquellen am Kopf (Farben linear, siehe <see cref="AndroidPortrait.LightOf"/>).</summary>
/// <param name="Key">Weißes Hauptlicht.</param>
/// <param name="Left">Streiflicht am Gesicht.</param>
/// <param name="Right">Streiflicht am Hinterkopf.</param>
/// <param name="Cup">Leuchtring und Bügel des Kopfhörers.</param>
/// <param name="Lines">Linien in der Schale.</param>
/// <param name="Low">Untere Wirbel.</param>
/// <param name="Middle">Mittlere Wirbel.</param>
/// <param name="High">Obere Wirbel.</param>
/// <param name="Inner">Glut in der offenen Schläfe.</param>
internal readonly record struct PortraitLights(float Key, float[] Left, float[] Right, float[] Cup, float[] Lines, float[] Low, float[] Middle, float[] High, float[] Inner);
