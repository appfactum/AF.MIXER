using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Tiefsee: Jede Spur ist eine Leuchtqualle, die mit ihren Noten schwimmt. Das Schlagzeug wirbelt Plankton und Blasen auf.</summary>
public sealed class DeepSeaStyle : VisualStyle
{
    private const int MaximumJellyfish = 7;

    private static readonly SKColor LightRay = new(0x9F, 0xEF, 0xFF);

    /// <inheritdoc />
    public override string Identifier => "deepsea";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#01111f", "#04415c", "#36f1cd", "#ff5fa2", "#ffc857", "#6aa8ff", "#c77dff");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        drawWater(painter, scene);

        // Ohne Noten (nur Aufnahmen) schwimmen drei Quallen im Bass, in den Mitten und in den Höhen.
        int count = scene.Song.PartCount == 0 ? 3 : Math.Min(MaximumJellyfish, scene.Song.PartCount);
        for (int index = 0; index < count; index++)
        {
            float pulse = scene.Song.PartCount == 0
                ? index switch { 0 => scene.Sound.Bass, 1 => scene.Sound.Middle, _ => scene.Sound.High }
                : scene.Song.PartPulse(index, scene.Time, 0.4);
            drawJellyfish(painter, scene, index, count, pulse);
        }

        drawBubbles(painter, scene);
        painter.Shape(
            path =>
            {
                path.MoveTo(0f, Height);
                for (int column = 0; column <= 80; column++)
                {
                    path.LineTo(column * 24f, Height - 50f - (Sine(column * 0.144) * 26f) - (Noise(column) * 22f));
                }

                path.LineTo(Width, Height);
                path.Close();
            },
            new SKColor(0x00, 0x05, 0x0B));
    }

    private static void drawWater(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, Mix(colors.Middle, new SKColor(0x2A, 0xA3, 0xB8), 0.4f), colors.Middle, colors.Dark, new SKColor(0x00, 0x06, 0x0D));
        painter.IsAdditive = true;
        for (int ray = 0; ray < 7; ray++)
        {
            float left = 160f + (ray * 280f) + (Sine((scene.Time * 0.25) + ray) * 80f);
            painter.Polygon(
                [new SKPoint(left, -10f), new SKPoint(left + 90f, -10f), new SKPoint(left + 300f, 860f), new SKPoint(left - 60f, 860f)],
                new SKPoint(0f, 0f), new SKPoint(0f, 820f), Fade(LightRay, 0.1f + (0.14f * scene.Sound.Level)), Fade(LightRay, 0f));
        }

        for (int plankton = 0; plankton < 170; plankton++)
        {
            float depth = Noise(plankton, 9);
            painter.Glow(
                Wrap((Noise(plankton) * Width) + (scene.Time * 20.0 * (depth + 0.3)) + (Sine((scene.Time * 0.7) + plankton) * 30f), Width),
                Height - Wrap((Noise(plankton, 2) * Height) + (scene.Time * (14.0 + (40.0 * depth))), Height),
                (4f + (depth * 9f)) * (1f + (scene.Hat * 1.4f)), scene.Colors.Of(plankton), 0.3f + (0.6f * scene.Sound.Bands[plankton % SoundFrame.BandCount]));
        }

        painter.IsAdditive = false;
    }

    private static void drawJellyfish(VisualPainter painter, VisualScene scene, int index, int count, float pulse)
    {
        const int TentacleCount = 13;
        const int TentacleSteps = 14;
        double time = scene.Time;
        float size = (100f + (index * 37 % 60)) * (count > 5 ? 0.92f : 1.15f);
        float centerX = 960f + (Sine((time * 0.21) + (index * 2.4)) * 620f) + ((index - ((count - 1) / 2f)) * 90f);
        float centerY = 430f + ((float)Math.Cos((time * 0.27) + (index * 1.9)) * 190f) - (pulse * 46f);
        float squeeze = 1f - (pulse * 0.28f);
        SKColor color = scene.Colors.Of(index);
        painter.IsAdditive = true;
        painter.Glow(centerX, centerY, size * 3.2f, color, 0.3f + (0.55f * pulse));
        Span<SKPoint> tentacle = stackalloc SKPoint[TentacleSteps + 1];
        for (int strand = 0; strand < TentacleCount; strand++)
        {
            float side = (strand - ((TentacleCount - 1) / 2f)) / ((TentacleCount - 1) / 2f);
            float length = size * (2.3f + (Noise(strand, index) * 1.9f));
            for (int step = 0; step <= TentacleSteps; step++)
            {
                float share = step / (float)TentacleSteps;
                tentacle[step] = new SKPoint(
                    centerX + (side * size * 0.8f * squeeze * (1f - (share * 0.35f))) + (Sine((time * 2.3) - (share * 5f) + (strand * 0.6f) + index) * (8f + (44f * share))),
                    centerY + (size * 0.25f) + (share * length));
            }

            bool isThin = strand % 3 == 0;
            painter.Polyline(tentacle, Fade(isThin ? Mix(color, SKColors.White, 0.5f) : color, 0.34f + (0.4f * pulse)), isThin ? 3f : 7f);
        }

        painter.IsAdditive = false;
        painter.Shape(
            path =>
            {
                path.MoveTo(centerX - (size * squeeze), centerY + (size * 0.3f));
                path.CubicTo(centerX - (size * 1.15f * squeeze), centerY - (size * 1.25f / squeeze), centerX + (size * 1.15f * squeeze), centerY - (size * 1.25f / squeeze), centerX + (size * squeeze), centerY + (size * 0.3f));
                for (int fringe = 0; fringe < 6; fringe++)
                {
                    path.QuadTo(
                        centerX + (size * squeeze * (1f - ((fringe + 0.5f) / 3f))), centerY + (size * 0.52f),
                        centerX + (size * squeeze * (1f - ((fringe + 1f) / 3f))), centerY + (size * 0.3f));
                }

                path.Close();
            },
            new SKPoint(centerX, centerY - (size * 0.7f)), new SKPoint(centerX, centerY + (size * 0.5f)),
            Fade(Mix(color, SKColors.White, 0.6f), 0.88f), Fade(color, 0.6f + (0.3f * pulse)), Fade(color, 0.22f));
        SKColor vein = Fade(SKColors.White, 0.35f + (0.4f * pulse));
        painter.Outline(
            path =>
            {
                for (int line = -2; line <= 2; line++)
                {
                    path.MoveTo(centerX + (line * size * 0.1f), centerY - (size * 0.6f / squeeze));
                    path.QuadTo(centerX + (line * size * 0.42f * squeeze), centerY - (size * 0.3f), centerX + (line * size * 0.4f * squeeze), centerY + (size * 0.2f));
                }
            },
            vein, 3f);
    }

    private static void drawBubbles(VisualPainter painter, VisualScene scene)
    {
        const float RiseSeconds = 3.4f;
        SKColor color = new(0xD5, 0xFB, 0xFF);
        foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Snares, scene.Time - RiseSeconds, scene.Time))
        {
            float age = (float)(scene.Time - hit.Time);
            int seed = (int)(hit.Time * 1_000.0);
            for (int bubble = 0; bubble < 9; bubble++)
            {
                painter.Circle(
                    110f + (Noise(seed, 1) * 1_700f) + (Noise(bubble, seed) * 150f) + (Sine((age * 4f) + bubble) * 16f), Height - (age * (230f + (Noise(bubble) * 190f))),
                    5f + (Noise(bubble, 3) * 15f), Fade(color, 0.75f * (1f - (age / RiseSeconds))), 2.5f);
            }
        }
    }
}
