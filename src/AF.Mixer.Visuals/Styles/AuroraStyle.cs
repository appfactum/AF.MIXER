using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Nordlicht: leuchtende Vorhänge aus dem Spektrum über Bergen und einem See; die Melodie fällt als Sternschnuppen.</summary>
public sealed class AuroraStyle : VisualStyle
{
    private const float ShoreY = 760f;
    private const int StripCount = 120;

    /// <inheritdoc />
    public override string Identifier => "aurora";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#030a1c", "#0c2447", "#3dffa2", "#22d3ee", "#a855f7", "#ff5fb0", "#d9ff6b");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, ShoreY, colors.Dark, colors.Middle, Mix(colors.Middle, colors.Of(1), 0.28f));
        for (int star = 0; star < 200; star++)
        {
            float twinkle = MathF.Abs(Sine((scene.Time * (0.4 + Noise(star, 3))) + star));
            float size = 1f + (Noise(star, 4) * 2.2f);
            painter.Rectangle(Noise(star) * Width, Noise(star, 2) * 640f, size, size, Fade(SKColors.White, 0.25f + (0.6f * twinkle * (0.5f + scene.Sound.High))));
        }

        drawCurtains(painter, scene, isReflection: false);
        drawShootingStars(painter, scene);
        drawMountains(painter, scene);
        drawLake(painter, scene);
    }

    private static void drawCurtains(VisualPainter painter, VisualScene scene, bool isReflection)
    {
        // Die Spiegelung kommt mit halb so vielen, doppelt breiten Streifen aus.
        int stripCount = isReflection ? StripCount / 2 : StripCount;
        float stripWidth = isReflection ? 52f : 26f;
        painter.IsAdditive = true;
        for (int curtain = 0; curtain < 4; curtain++)
        {
            SKColor color = scene.Colors.Of(curtain);
            SKColor top = Mix(color, scene.Colors.Of((curtain + 2) % 4), 0.75f);
            for (int strip = 0; strip < stripCount; strip++)
            {
                double place = strip / (double)stripCount;
                int band = (8 + (curtain * 9) + (int)(26.0 * (0.5 + (0.5 * Math.Sin((place * 9.0) + (curtain * 1.7) + (scene.Time * 0.3)))))) % SoundFrame.BandCount;
                float energy = scene.Sound.Bands[band];
                float foot = 430f + (curtain * 46f) + (Sine((place * 5.2) + (scene.Time * 0.32) + (curtain * 1.4)) * 125f) + (Sine((place * 13.0) - (scene.Time * 0.5) + curtain) * 30f);
                float height = (210f + (470f * energy)) * (0.75f + (0.25f * Sine((strip * 1.9) + (scene.Time * 2.0))));
                float opacity = (0.05f + (0.2f * energy * energy)) * (0.6f + (0.4f * Sine((place * Math.PI) + curtain)));
                float left = (float)(place * Width) + (Sine((scene.Time * 0.35) + (place * 7.0) + (curtain * 2)) * 70f);
                float first = mirrored(foot - height);
                float last = mirrored(foot + 26f);
                painter.Polygon(
                    [new SKPoint(left, first), new SKPoint(left + stripWidth, first), new SKPoint(left + stripWidth, last), new SKPoint(left, last)],
                    new SKPoint(0f, first), new SKPoint(0f, last), Fade(top, 0f), Fade(top, opacity * 0.8f), Fade(color, opacity * 1.5f), Fade(color, 0f));
            }
        }

        painter.IsAdditive = false;

        float mirrored(float row) => isReflection ? ShoreY + ((ShoreY - row) * 0.42f) : row;
    }

    private static void drawShootingStars(VisualPainter painter, VisualScene scene)
    {
        const float FallSeconds = 1.1f;
        painter.IsAdditive = true;
        foreach (VisualNote note in scene.Song.LeadNotesStarting(scene.Time - FallSeconds, scene.Time))
        {
            float progress = EaseOut((float)(scene.Time - note.Time) / FallSeconds);
            float headX = 220f + (Noise(note.Seed) * 1_500f) + (progress * 330f);
            float headY = 60f + ((1f - scene.Song.PitchShare(note.Pitch)) * 260f) + (progress * 120f);
            float tail = 1f - (progress * 0.6f);
            painter.Line(new SKPoint(headX - (190f * tail), headY - (69f * tail)), new SKPoint(headX, headY), Fade(SKColors.White, 0f), Fade(SKColors.White, 1f - progress), 4.5f);
            painter.Glow(headX, headY, 34f, scene.Colors.Of(note.Pitch), 1f - progress);
        }

        painter.IsAdditive = false;
    }

    private static void drawMountains(VisualPainter painter, VisualScene scene)
    {
        const int PointCount = 121;
        VisualColors colors = scene.Colors;
        Span<SKPoint> ridge = stackalloc SKPoint[PointCount + 2];
        for (int range = 0; range < 2; range++)
        {
            float foot = range == 0 ? 620f : 710f;
            float swell = range == 0 ? 210f : 150f;
            double frequency = range == 0 ? 0.0031 : 0.0047;
            for (int point = 0; point < PointCount; point++)
            {
                float column = point * 16f;
                ridge[point + 1] = new SKPoint(column, foot - (MathF.Abs(Sine((column * frequency) + (range * 1.3))) * swell) - (MathF.Abs(Sine((column * frequency * 2.7) + range)) * swell * 0.4f));
            }

            ridge[0] = new SKPoint(0f, ShoreY);
            ridge[^1] = new SKPoint(Width, ShoreY);
            painter.Polygon(ridge, Mix(colors.Dark, colors.Middle, range == 0 ? 0.68f : 0.28f));
            if (range == 0)
            {
                painter.Polyline(ridge[1..^1], Fade(colors.Of(0), 0.35f + (0.4f * scene.Sound.Level)), 3f);
            }
        }

        painter.Shape(
            path =>
            {
                for (int tree = 0; tree < 74; tree++)
                {
                    float center = (tree * 27f) + (Noise(tree) * 20f);
                    if (center is > 560f and < 1_330f)
                    {
                        continue;
                    }

                    float height = 60f + (Noise(tree, 4) * 95f);
                    for (int layer = 0; layer < 3; layer++)
                    {
                        path.MoveTo(center - 26f + (layer * 6f), ShoreY - (height * layer * 0.27f));
                        path.LineTo(center, ShoreY - (height * (0.5f + (layer * 0.25f))));
                        path.LineTo(center + 26f - (layer * 6f), ShoreY - (height * layer * 0.27f));
                        path.Close();
                    }
                }
            },
            new SKColor(0x01, 0x05, 0x0D));
    }

    private static void drawLake(VisualPainter painter, VisualScene scene)
    {
        const int PointCount = 33;
        VisualColors colors = scene.Colors;
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.ClipRect(new SKRect(0f, ShoreY, Width, Height));
        painter.Gradient(0f, ShoreY, Width, Height - ShoreY, Mix(colors.Middle, colors.Of(1), 0.2f), colors.Dark);
        drawCurtains(painter, scene, isReflection: true);
        Span<SKPoint> wave = stackalloc SKPoint[PointCount];
        for (int line = 0; line < 26; line++)
        {
            float row = ShoreY + 8f + (line * line * 0.48f) + (line * 2f);
            float swing = scene.Sound.Wave[line * 3] * 26f * (1f + scene.Sound.Bass);
            for (int point = 0; point < PointCount; point++)
            {
                float column = point * 60f;
                wave[point] = new SKPoint(column, row + (Sine((column * 0.02) + (scene.Time * 2.4) + line) * (2f + (line * 0.22f))) + (swing * Sine((column * 0.006) + line) * 0.4f));
            }

            painter.Polyline(wave, Fade(line % 2 == 1 ? colors.Dark : colors.Of(0), 0.32f), 1.5f + (line * 0.24f));
        }

        canvas.Restore();
    }
}
