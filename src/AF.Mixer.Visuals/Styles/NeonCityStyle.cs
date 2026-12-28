using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Neonstadt: Häuser sind Frequenzbänder, die Sonne pumpt mit dem Bass, die Straße läuft im Takt.</summary>
public sealed class NeonCityStyle : VisualStyle
{
    private const float HorizonY = 690f;
    private const float SunY = 470f;
    private const float CenterX = Width / 2f;

    /// <inheritdoc />
    public override string Identifier => "city";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#0b0524", "#3a0a55", "#ff3d9a", "#ffb03a", "#27e0ff", "#8f5bff", "#ff6b4a");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        drawSky(painter, scene);
        drawHouses(painter, scene, isFront: false);
        drawHouses(painter, scene, isFront: true);
        drawRoad(painter, scene);
        drawCar(painter, scene);
    }

    private static void drawSky(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, colors.Dark, colors.Middle, VisualPainter.Mix(colors.Of(0), colors.Middle, 0.35f), colors.Dark);
        for (int star = 0; star < 120; star++)
        {
            float twinkle = MathF.Abs(MathF.Sin((float)(scene.Time * (0.4f + VisualPainter.Noise(star, 3))) + star));
            float size = 1f + (VisualPainter.Noise(star, 4) * 2.2f);
            painter.Rectangle(
                VisualPainter.Noise(star) * Width, VisualPainter.Noise(star, 2) * 420f, size, size,
                VisualPainter.Fade(SKColors.White, 0.25f + (0.6f * twinkle * (0.5f + scene.Sound.High))));
        }

        float radius = 250f + (60f * scene.Sound.Bass) + (34f * scene.Kick);
        painter.IsAdditive = true;
        painter.Glow(CenterX, SunY, radius * 2.3f, colors.Of(0), 0.5f + (0.3f * scene.Kick));
        painter.IsAdditive = false;
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        using (SKRoundRect sun = new(new SKRect(CenterX - radius, SunY - radius, CenterX + radius, SunY + radius), radius))
        {
            canvas.ClipRoundRect(sun, SKClipOperation.Intersect, antialias: true);
        }

        painter.Gradient(0f, SunY - radius, Width, 2f * radius, colors.Of(1), colors.Of(0));
        SKColor stripe = VisualPainter.Mix(colors.Middle, colors.Of(0), 0.35f);
        float shift = (float)(scene.Beat * 9.0 % 36.0);
        for (int stripeIndex = 0; stripeIndex < 8; stripeIndex++)
        {
            painter.Rectangle(0f, SunY + (stripeIndex * 36f) + shift, Width, 4f + (stripeIndex * 3f), stripe);
        }

        canvas.Restore();
    }

    private static void drawHouses(VisualPainter painter, VisualScene scene, bool isFront)
    {
        const float WindowRow = 22f;
        VisualColors colors = scene.Colors;
        int layer = isFront ? 1 : 0;
        int houseCount = isFront ? 32 : 44;
        int windowColumns = isFront ? 4 : 3;
        float houseWidth = Width / houseCount;
        float windowWidth = (houseWidth - 12f) / windowColumns;
        SKColor wall = isFront ? colors.Dark : VisualPainter.Mix(colors.Dark, colors.Middle, 0.75f);
        int windowSeed = (int)(scene.Beat / 2.0);
        for (int house = 0; house < houseCount; house++)
        {
            // In der Mitte stehen die Bässe und die höchsten Häuser, außen die Höhen.
            float centered = 1f - (MathF.Abs(house - ((houseCount - 1) / 2f)) / (houseCount / 2f));
            int band = Math.Clamp((int)((1f - centered) * (isFront ? 26f : 44f)) + (isFront ? 0 : 12), 0, SoundFrame.BandCount - 1);
            float energy = scene.Sound.Bands[band];
            float height = (isFront ? 70f : 130f) + (VisualPainter.Noise(house, layer) * 110f) + (centered * 90f) + (energy * (isFront ? 250f : 300f));
            float left = house * houseWidth;
            float top = HorizonY - height;
            painter.Rectangle(left, top, houseWidth - 3f, height, wall);
            SKColor light = colors.Of(house + (layer * 2));
            if (isFront)
            {
                painter.Rectangle(left, top, houseWidth - 3f, 4f, VisualPainter.Fade(light, 0.9f));
            }

            for (int row = 0; row * WindowRow < height - 24f; row++)
            {
                bool isLit = row * WindowRow / height > 1f - energy - 0.12f;
                SKColor window = isLit ? VisualPainter.Fade(light, 0.95f) : VisualPainter.Fade(colors.Of(1), 0.22f);
                for (int column = 0; column < windowColumns; column++)
                {
                    if (VisualPainter.Noise((house * 31) + (row * 7) + column + (layer * 5_000), windowSeed / 8) >= 0.45f)
                    {
                        painter.Rectangle(left + 5f + (column * windowWidth), top + 14f + (row * WindowRow), windowWidth - 4f, 11f, window);
                    }
                }
            }
        }
    }

    private static void drawRoad(VisualPainter painter, VisualScene scene)
    {
        const int LineCount = 14;
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, HorizonY, Width, Height - HorizonY, VisualPainter.Mix(colors.Dark, colors.Of(3), 0.25f), colors.Dark);
        painter.IsAdditive = true;
        for (int lane = -22; lane <= 22; lane++)
        {
            painter.Line(CenterX + (lane * 42f), HorizonY, CenterX + (lane * 330f), Height, VisualPainter.Fade(colors.Of(2), 0.55f), 2.5f);
        }

        float beatShare = (float)(scene.Beat - Math.Floor(scene.Beat));
        for (int line = 0; line < LineCount; line++)
        {
            float nearness = (line + beatShare) / LineCount;
            float row = HorizonY + ((Height - HorizonY) * nearness * nearness * nearness);
            painter.Line(0f, row, Width, row, VisualPainter.Fade(colors.Of(2), 0.2f + (nearness * 0.8f)), 1f + (nearness * 5f));
        }

        painter.Glow(CenterX, HorizonY, 900f, colors.Of(0), 0.35f + (0.4f * scene.Kick));
        painter.IsAdditive = false;
    }

    private static void drawCar(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        float center = CenterX + (MathF.Sin((float)(scene.Beat * Math.Tau / 32.0)) * 170f);
        float top = 968f - (scene.Kick * 8f);
        painter.Polygon(
            [
                new SKPoint(center - 150f, top + 56f), new SKPoint(center - 160f, top), new SKPoint(center - 100f, top - 14f), new SKPoint(center - 72f, top - 62f),
                new SKPoint(center + 72f, top - 62f), new SKPoint(center + 100f, top - 14f), new SKPoint(center + 160f, top), new SKPoint(center + 150f, top + 56f),
            ],
            new SKColor(0x07, 0x03, 0x0F));
        painter.Rectangle(center - 142f, top + 4f, 284f, 9f, colors.Of(0));
        painter.Rectangle(center - 62f, top - 52f, 124f, 32f, VisualPainter.Mix(colors.Middle, colors.Of(2), 0.4f));
        painter.IsAdditive = true;
        float brakeLight = 60f + (80f * scene.Snare);
        painter.Glow(center - 125f, top + 10f, brakeLight, colors.Of(4), 0.9f);
        painter.Glow(center + 125f, top + 10f, brakeLight, colors.Of(4), 0.9f);
        painter.IsAdditive = false;
    }
}
