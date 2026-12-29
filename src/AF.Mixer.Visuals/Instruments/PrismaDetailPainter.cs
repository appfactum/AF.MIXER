using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Instruments.Prisma;
using SkiaSharp;

namespace AF.Mixer.Visuals.Instruments;

/// <summary>Bilder des Detailfelds von AF Prisma.</summary>
public enum PrismaDetailPicture
{
    /// <summary>Spektrum einer Quelle als Gebirge über der Zeit.</summary>
    Source,

    /// <summary>Welcher Teilton von A zu welchem von B wird.</summary>
    Morph,

    /// <summary>Teiltöne vor und nach der Brechung.</summary>
    Refraction,

    /// <summary>Einsatz und Dauer jedes Teiltons.</summary>
    Fade,

    /// <summary>Teiltöne im Raum.</summary>
    Fan,
}

/// <summary>Zeichnet die Bilder im Detailfeld von AF Prisma in ein eigenes Pixelbild ohne WPF.</summary>
public static class PrismaDetailPainter
{
    private const float DesignWidth = 290f;
    private const float DesignHeight = 148f;
    private const int PartialCount = 24;
    private const double RootOctaves = 7.781_36;
    private static readonly SKColor s_accent = new(0xF0, 0xA5, 0x3A);
    private static readonly SKColor s_text = new(0xAA, 0xA5, 0x9C);

    /// <summary>Zeichnet ein Bild.</summary>
    /// <param name="picture">Welches Bild.</param>
    /// <param name="sound">Klang.</param>
    /// <param name="spectra">Spektren von A und B (null = live oder nicht gefunden).</param>
    /// <param name="selectedSource">Gewählte Quelle.</param>
    /// <param name="beforeText">Beschriftung „vorher“.</param>
    /// <param name="afterText">Beschriftung „nachher“.</param>
    /// <param name="width">Breite in Pixeln.</param>
    /// <param name="height">Höhe in Pixeln.</param>
    /// <returns>Pixel (BGRA, vormultipliziert), Zeile für Zeile.</returns>
    public static uint[] Draw(PrismaDetailPicture picture, PrismaParameters sound, IReadOnlyList<PrismaSpectrum?> spectra, int selectedSource, string beforeText, string afterText, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(spectra);
        using SKBitmap bitmap = new(new SKImageInfo(Math.Clamp(width, 1, 2_048), Math.Clamp(height, 1, 2_048), SKColorType.Bgra8888, SKAlphaType.Premul));
        using SKCanvas canvas = new(bitmap);
        using SKPaint paint = new() { IsAntialias = true };
        using SKFont font = new(VisualFonts.Of("modern"), 11.5f) { Edging = SKFontEdging.Antialias, Subpixel = true };
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(bitmap.Width / DesignWidth, bitmap.Height / DesignHeight);
        void text(string value, float left, float bottom)
        {
            paint.Style = SKPaintStyle.Fill;
            paint.Color = s_text;
            canvas.DrawText(value, left, bottom, SKTextAlign.Left, font, paint);
        }

        switch (picture)
        {
            case PrismaDetailPicture.Source:
                drawRidges(canvas, paint, spectra[selectedSource], selectedSource);
                break;
            case PrismaDetailPicture.Morph:
                drawPairs(canvas, paint, [.. Enumerable.Range(0, PartialCount).Select(partial =>
                    (PrismaPreview.OctavesOf(sound.Sources[0], spectra[0], partial), PrismaPreview.OctavesOf(sound.Sources[1], spectra[1], partial)))]);
                float level = 28f + (92f * (float)(sound.IsMorphSplit ? sound.MorphPitch : sound.Morph));
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = 2f;
                paint.Color = s_accent;
                canvas.DrawLine(6f, level, 284f, level, paint);
                text("A", 4f, 12f);
                text("B", 4f, 145f);
                break;
            case PrismaDetailPicture.Refraction:
                drawPairs(canvas, paint, PrismaPreview.Refracted(sound, spectra, PartialCount));
                text(beforeText, 4f, 12f);
                text(afterText, 4f, 145f);
                break;
            case PrismaDetailPicture.Fade:
                drawFade(canvas, paint, sound);
                break;
            default:
                drawFan(canvas, paint, sound);
                text("L", 6f, 143f);
                text("R", 276f, 143f);
                break;
        }

        canvas.Flush();
        return MemoryMarshal.Cast<byte, uint>(bitmap.GetPixelSpan()).ToArray();
    }

    private static SKColor colorOf(double octaves) => PrismaStagePainter.ColorOf(RootOctaves + octaves);

    private static float placeOf(double octaves) => 8f + (Math.Clamp((float)((octaves + 1.2) / 6.4), 0f, 1f) * 272f);

    // Linien von oben nach unten: je Teilton eine, in seiner Farbe.
    private static void drawPairs(SKCanvas canvas, SKPaint paint, (double From, double To)[] partials)
    {
        for (int partial = partials.Length - 1; partial >= 0; partial--)
        {
            (double from, double to) = partials[partial];
            float top = placeOf(from);
            float bottom = placeOf(to);
            using SKPathBuilder builder = new();
            builder.MoveTo(top, 28f);
            builder.CubicTo(top, 74f, bottom, 74f, bottom, 120f);
            using SKPath path = builder.Detach();
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1.5f;
            paint.Color = colorOf(to).WithAlpha((byte)(230 - (partial * 6)));
            canvas.DrawPath(path, paint);
            paint.Style = SKPaintStyle.Fill;
            paint.Color = colorOf(from);
            canvas.DrawRect(top - 1f, 14f, 2f, 14f, paint);
            paint.Color = colorOf(to);
            canvas.DrawRect(bottom - 1f, 120f, 2f, 14f, paint);
        }
    }

    // Zehn Zeitpunkte hintereinander, der jüngste vorn.
    private static void drawRidges(SKCanvas canvas, SKPaint paint, PrismaSpectrum? spectrum, int source)
    {
        const int Rows = 10;
        SKColor color = new(0xFF00_0000u | PrismaPreview.SourceColors[source]);
        double loudest = 1e-6;
        double levelAt(int partial, int row) => spectrum is null
            ? 0.12 / (partial + 1.0) * (1.0 + (0.5 * Math.Sin(partial + (row * 0.9))))
            : spectrum.LevelAt(partial, (int)(row / (double)Rows * spectrum.FrameCount));
        for (int partial = 0; partial < PartialCount; partial++)
        {
            for (int row = 0; row < Rows; row++)
            {
                loudest = Math.Max(loudest, levelAt(partial, row));
            }
        }

        for (int row = Rows - 1; row >= 0; row--)
        {
            float bottom = 136f - (row * 9f);
            float left = 10f + (row * 8f);
            float wide = 186f - (row * 2f);
            using SKPathBuilder builder = new();
            builder.MoveTo(left, bottom);
            for (int partial = 0; partial < PartialCount; partial++)
            {
                float peak = left + 5f + ((float)partial / PartialCount * wide);
                float high = (float)Math.Pow(levelAt(partial, row) / loudest, 0.5) * 46f;
                builder.LineTo(peak - 3f, bottom);
                builder.LineTo(peak, bottom - high);
                builder.LineTo(peak + 3f, bottom);
            }

            builder.LineTo(left + wide + 8f, bottom);
            using SKPath path = builder.Detach();
            paint.Style = SKPaintStyle.Fill;
            paint.Color = new SKColor(14, 15, 18, 190);
            canvas.DrawPath(path, paint);
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = row == 0 ? 2f : 1f;
            paint.Color = color.WithAlpha((byte)(242 - (row * 20)));
            canvas.DrawPath(path, paint);
        }
    }

    private static void drawFade(SKCanvas canvas, SKPaint paint, PrismaParameters sound)
    {
        const double ShownSeconds = 4.0;
        double damping = Math.Clamp(sound.Damping + sound.DampingOffset, 0.0, 1.0);
        for (int partial = 0; partial < PartialCount - 2; partial++)
        {
            double octaves = Math.Log2(partial + 1);
            double falls = 1.0 / Math.Max(0.01, damping * damping * 1.6 * (partial + 1) * 0.35);
            float late = 10f + (float)(Math.Min(ShownSeconds, octaves * sound.Rise * sound.Rise * 0.9) / ShownSeconds * 262.0);
            float right = Math.Min(280f, late + (float)(Math.Min(ShownSeconds, falls) / ShownSeconds * 262.0));
            float top = 138f - (partial * 6f);
            SKColor color = colorOf(octaves);
            using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(late, 0f), new SKPoint(Math.Max(late + 4f, right), 0f),
                [color.WithAlpha(0), color.WithAlpha(240), color.WithAlpha((byte)(falls >= ShownSeconds ? 170 : 0))], [0f, 0.06f, 1f], SKShaderTileMode.Clamp);
            paint.Style = SKPaintStyle.Fill;
            paint.Color = SKColors.White;
            paint.Shader = shader;
            canvas.DrawRect(late, top, Math.Max(4f, right - late), 3.4f, paint);
            paint.Shader = null;
        }
    }

    private static void drawFan(SKCanvas canvas, SKPaint paint, PrismaParameters sound)
    {
        const int Shown = 40;
        double spread = Math.Clamp(sound.Spread + sound.SpreadOffset, 0.0, 1.0) * sound.Width;
        for (int partial = 0; partial < Shown; partial++)
        {
            double octaves = Math.Log2(partial + 1);
            double place = sound.Fan switch
            {
                PrismaFanPattern.LowToHigh => Math.Min(1.0, (octaves / 2.8) - 1.0),
                PrismaFanPattern.Alternating => (partial % 2 == 0 ? -1.0 : 1.0) * Math.Min(1.0, partial / 5.0),
                _ => (((partial * 0.618_034) + 0.5) % 1.0 * 2.0) - 1.0,
            };
            place = Math.Clamp((place + (Math.Sin(partial * 1.7) * sound.Wander)) * (220.0 * (partial + 1) < sound.BassCenterHz ? 0.0 : spread), -1.0, 1.0);
            float left = 145f + ((float)place * 128f);
            float top = 132f - ((float)(octaves / Math.Log2(Shown)) * 118f);
            SKColor color = colorOf(octaves);
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1f;
            paint.Color = color.WithAlpha(76);
            canvas.DrawLine(145f, 142f, left, top, paint);
            paint.Style = SKPaintStyle.Fill;
            paint.Color = color;
            canvas.DrawCircle(left, top, 2.8f, paint);
        }
    }
}
