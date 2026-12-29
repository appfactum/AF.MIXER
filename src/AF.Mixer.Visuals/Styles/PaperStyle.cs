using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Papiertheater: ausgeschnittene Papierschichten mit Schatten. Hügel atmen im Klang, Häuser und Bäume hüpfen im Takt.</summary>
public sealed class PaperStyle : VisualStyle
{
    private const int LayerCount = 6;
    private const float SunX = 1_380f;
    private const float SunY = 340f;

    /// <inheritdoc />
    public override string Identifier => "paper";

    /// <inheritdoc />
    public override bool IsLight => true;

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#27476e", "#fbe3c0", "#f25f5c", "#f7a13d", "#70c1b3", "#247ba0", "#ffe066");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Rectangle(0f, 0f, Width, Height, colors.Middle);
        drawSun(painter, scene);
        drawClouds(painter, scene);
        ReadOnlySpan<SKColor> papers =
        [
            Mix(colors.Of(2), colors.Middle, 0.55f), colors.Of(2), Mix(colors.Of(1), colors.Of(0), 0.3f), colors.Of(0), colors.Of(3), colors.Dark,
        ];
        for (int layer = 0; layer < LayerCount; layer++)
        {
            if (layer is > 0 and < LayerCount - 1)
            {
                drawProps(painter, scene, layer, papers[layer]);
            }

            drawHill(painter, scene, layer, papers[layer]);
        }

        drawPaperPlanes(painter, scene);
    }

    private static void drawSun(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        for (int ring = 5; ring > 0; ring--)
        {
            float radius = 90f + (ring * 62f * (1f + (0.35f * scene.Sound.Bass))) + (12f * scene.Kick);
            painter.Disc(SunX, SunY + 6f, radius + 4f, new SKColor(20, 20, 45, 22));
            painter.Disc(SunX, SunY + 3f, radius + 2f, new SKColor(20, 20, 45, 22));
            painter.Disc(SunX, SunY, radius, Mix(ring % 2 == 1 ? colors.Of(4) : colors.Of(1), colors.Middle, 0.18f + (ring * 0.13f)));
        }

        painter.Disc(SunX, SunY, 92f + (14f * scene.Kick), colors.Of(0));
    }

    private static void drawClouds(VisualPainter painter, VisualScene scene)
    {
        for (int cloud = 0; cloud < 5; cloud++)
        {
            float left = Wrap((cloud * 460.0) + (scene.Time * (16.0 + (cloud * 5.0))), 2_360.0) - 220f;
            float top = 130f + (Noise(cloud, 3) * 230f);
            float size = 0.75f + (Noise(cloud) * 0.7f);
            drawCloud(left, top + 9f, new SKColor(20, 20, 45, 26));
            drawCloud(left, top + 4f, new SKColor(20, 20, 45, 34));
            drawCloud(left, top, new SKColor(0xFF, 0xFA, 0xF0));

            void drawCloud(float centerX, float centerY, SKColor color) => painter.Shape(
                path =>
                {
                    path.AddCircle(centerX - (62f * size), centerY, 40f * size);
                    path.AddCircle(centerX, centerY - (24f * size), 60f * size);
                    path.AddCircle(centerX + (68f * size), centerY, 44f * size);
                    path.AddRect(new SKRect(centerX - (64f * size), centerY, centerX + (70f * size), centerY + (42f * size)));
                },
                color);
        }
    }

    private static float hillTop(VisualScene scene, int layer, float column)
    {
        double scroll = scene.Time * (8.0 + (layer * 13.0));
        float energy = (0.9f - (layer * 0.1f)) * (scene.Sound.Bands[8 + (layer * 8)] + scene.Sound.Bands[12 + (layer * 8)]) * 62f;
        float swell = 66f + (layer * 7f);
        return 560f + (layer * 92f)
            - (Sine(((column + scroll) * 0.0034 * (1.0 + (layer * 0.12))) + (layer * 2.1)) * swell)
            - (Sine(((column + scroll) * 0.0081) + layer) * swell * 0.35f)
            - (energy * (0.6f + (0.4f * Sine((column * 0.004) + layer))));
    }

    private static void drawHill(VisualPainter painter, VisualScene scene, int layer, SKColor color)
    {
        const int PointCount = 85;
        Span<SKPoint> outline = stackalloc SKPoint[PointCount + 2];
        for (int point = 0; point < PointCount; point++)
        {
            float column = (point * 24f) - 40f;
            outline[point + 1] = new SKPoint(column, hillTop(scene, layer, column));
        }

        outline[0] = new SKPoint(-40f, Height + 60f);
        outline[^1] = new SKPoint(outline[^2].X, Height + 60f);

        // Weicher Schatten auf die Schicht dahinter: breite, fast durchsichtige Striche entlang der Kante.
        ReadOnlySpan<SKPoint> ridge = outline[1..^1];
        painter.Polyline(ridge, new SKColor(20, 20, 45, 16), 58f);
        painter.Polyline(ridge, new SKColor(20, 20, 45, 20), 38f);
        painter.Polyline(ridge, new SKColor(20, 20, 45, 26), 20f);
        painter.Polygon(outline, color);
        painter.Polyline(ridge, Fade(SKColors.White, 0.35f), 3f);
    }

    private static void drawProps(VisualPainter painter, VisualScene scene, int layer, SKColor paper)
    {
        const int PropCount = 9;
        float spacing = 250f + (layer * 30f);
        double scroll = scene.Time * (8.0 + (layer * 13.0));
        float size = 0.55f + (layer * 0.17f);
        for (int prop = 0; prop < PropCount; prop++)
        {
            float center = Wrap((prop * spacing) - scroll, spacing * PropCount) - 120f;
            if (center > Width + 120f)
            {
                continue;
            }

            int kind = (layer * 17) + prop;
            float foot = hillTop(scene, layer, center) - ((kind % 2 == 1 ? scene.Kick : scene.Snare) * 26f);
            if ((kind + layer) % 3 != 0)
            {
                drawTree(painter, scene, center, foot, size, kind, paper);
            }
            else
            {
                drawHouse(painter, scene, center, foot, size, kind);
            }
        }
    }

    private static void drawTree(VisualPainter painter, VisualScene scene, float center, float foot, float size, int kind, SKColor paper)
    {
        VisualColors colors = scene.Colors;
        SKColor crown = (kind % 3) switch { 0 => colors.Of(2), 1 => colors.Of(4), _ => Mix(colors.Of(2), colors.Dark, 0.35f) };
        painter.Rectangle(center - (6f * size), foot - (46f * size), 12f * size, 90f * size, Mix(paper, colors.Dark, 0.35f));
        drawCrown(4f, 7f, new SKColor(20, 20, 45, 60));
        drawCrown(0f, 0f, crown);

        void drawCrown(float shiftX, float shiftY, SKColor color)
        {
            if (kind % 2 == 1)
            {
                painter.Disc(center + shiftX, foot - (88f * size) + shiftY, 48f * size, color);
                return;
            }

            for (int tier = 0; tier < 3; tier++)
            {
                float halfWidth = (52f - (tier * 11f)) * size;
                float bottom = foot - ((34f + (tier * 36f)) * size) + shiftY;
                painter.Polygon([new SKPoint(center - halfWidth + shiftX, bottom), new SKPoint(center + shiftX, bottom - (70f * size)), new SKPoint(center + halfWidth + shiftX, bottom)], color);
            }
        }
    }

    private static void drawHouse(VisualPainter painter, VisualScene scene, float center, float foot, float size, int kind)
    {
        VisualColors colors = scene.Colors;
        painter.Rectangle(center - (40f * size), foot - (68f * size), 92f * size, 120f * size, new SKColor(20, 20, 45, 60));
        painter.Rectangle(center - (44f * size), foot - (74f * size), 88f * size, 120f * size, new SKColor(0xFF, 0xF4, 0xDF));
        painter.Polygon([new SKPoint(center - (58f * size), foot - (70f * size)), new SKPoint(center, foot - (130f * size)), new SKPoint(center + (58f * size), foot - (70f * size))], colors.Of((kind + 1) % 4));

        // In jedem Haus wohnt eine Spur: Spielt sie, brennt Licht.
        bool isLit = scene.Song.PartCount > 0 && scene.Song.PartPulse(kind % scene.Song.PartCount, scene.Time, 0.35) > 0.35f;
        SKColor window = isLit ? colors.Of(4) : Mix(colors.Dark, colors.Middle, 0.25f);
        painter.Rectangle(center - (28f * size), foot - (54f * size), 20f * size, 22f * size, window);
        painter.Rectangle(center + (8f * size), foot - (54f * size), 20f * size, 22f * size, window);
    }

    private static void drawPaperPlanes(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        for (int plane = 0; plane < 3; plane++)
        {
            float nose = Wrap((scene.Time * 95.0) + (plane * 170.0), 2_300.0) - 190f;
            float row = 330f + (plane * 56f) + (Sine((scene.Time * 1.4) + plane) * 36f);
            float wing = Sine((scene.Time * 7.0) + plane) * 24f;
            painter.Polygon([new SKPoint(nose + 48f, row + 12f), new SKPoint(nose - 34f, row - 2f), new SKPoint(nose - 12f, row + 15f)], new SKColor(20, 20, 45, 50));
            painter.Polygon([new SKPoint(nose + 48f, row), new SKPoint(nose - 34f, row - 14f), new SKPoint(nose - 12f, row + 3f)], plane % 2 == 1 ? SKColors.White : colors.Of(4));
            painter.Polygon([new SKPoint(nose + 16f, row - 4f), new SKPoint(nose - 26f, row - 44f - wing), new SKPoint(nose - 18f, row)], Mix(colors.Of(4), colors.Dark, plane % 2 == 1 ? 0.25f : 0.12f));
        }
    }
}
