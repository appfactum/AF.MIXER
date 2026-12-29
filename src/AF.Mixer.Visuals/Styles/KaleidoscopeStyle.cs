using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Kaleidoskop: zwölf gespiegelte Segmente aus Glasscherben; jede Scherbe folgt einem Frequenzband.</summary>
public sealed class KaleidoscopeStyle : VisualStyle
{
    private const int WedgeCount = 12;
    private const int ShardCount = 31;
    private const float Radius = 1_160f;
    private const float CenterX = Width / 2f;
    private const float CenterY = Height / 2f;

    /// <inheritdoc />
    public override string Identifier => "kaleidoscope";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#1a0b2e", "#5a1846", "#ff2e63", "#ffd23f", "#08d9d6", "#7b2ff7", "#ff8c42");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Rectangle(0f, 0f, Width, Height, colors.Dark);
        float rotation = (float)((scene.Time * 0.09 % Math.Tau) + (Math.Sin(scene.Time * 0.13) * 0.4));
        const float WedgeAngle = MathF.Tau / WedgeCount;
        SKCanvas canvas = painter.Canvas;
        using SKPathBuilder wedgeBuilder = new();
        wedgeBuilder.MoveTo(0f, 0f);
        wedgeBuilder.LineTo(Radius, -1.5f);
        wedgeBuilder.LineTo((Radius * MathF.Cos(WedgeAngle)) - 1f, (Radius * MathF.Sin(WedgeAngle)) + 1f);
        wedgeBuilder.Close();
        using SKPath wedge = wedgeBuilder.Detach();
        for (int segment = 0; segment < WedgeCount; segment++)
        {
            canvas.Save();
            canvas.Translate(CenterX, CenterY);

            // Je zwei Segmente teilen sich eine Achse und sind einander gespiegelt.
            canvas.RotateRadians(rotation + (segment / 2 * 2 * WedgeAngle));
            if (segment % 2 == 1)
            {
                canvas.Scale(1f, -1f);
            }

            canvas.ClipPath(wedge, SKClipOperation.Intersect, antialias: true);
            drawShards(painter, scene, WedgeAngle);
            canvas.Restore();
        }

        drawCenter(painter, scene, -rotation * 2f);
        painter.Radial(CenterX, CenterY, 560f, 1_150f, Fade(colors.Dark, 0f), Fade(colors.Dark, 0.85f));
    }

    private static void drawShards(VisualPainter painter, VisualScene scene, float wedgeAngle)
    {
        SKCanvas canvas = painter.Canvas;
        Span<SKPoint> corners = stackalloc SKPoint[7];
        for (int shard = ShardCount - 1; shard >= 0; shard--)
        {
            float energy = scene.Sound.Bands[shard * 2 % SoundFrame.BandCount];
            float distance = (shard / 30f * 1_080f) + (60f * Sine((scene.Time * 0.5) + (shard * 1.7)));
            (float sine, float cosine) = MathF.SinCos(wedgeAngle * (0.5f + (0.5f * Sine((shard * 2.4) + (scene.Time * 0.23)))));
            float size = (70f + (shard * 7f)) * (0.55f + (0.95f * energy) + (0.2f * scene.Kick));
            SKColor color = scene.Colors.Of(shard);
            canvas.Save();
            canvas.Translate(distance * cosine, distance * sine);
            canvas.RotateRadians((float)(((shard * 1.3) + (scene.Time * (shard % 2 == 1 ? 0.35 : -0.28))) % Math.Tau));
            int cornerCount = 3 + (shard % 4);
            for (int corner = 0; corner < cornerCount; corner++)
            {
                (float cornerSine, float cornerCosine) = MathF.SinCos(corner / (float)cornerCount * MathF.Tau);
                float reach = size * (corner % 2 == 1 ? 0.72f : 1.15f);
                corners[corner] = new SKPoint(cornerCosine * reach, cornerSine * reach);
            }

            painter.Polygon(corners[..cornerCount], Fade(shard % 4 == 3 ? Mix(color, SKColors.White, 0.6f) : color, 0.55f + (0.42f * energy)));
            corners[cornerCount] = corners[0];
            painter.Polyline(corners[..(cornerCount + 1)], Fade(SKColors.White, 0.3f + (0.5f * energy)), 3f);
            painter.Disc(0f, 0f, size * 0.22f, Fade(scene.Colors.Dark, 0.35f));
            canvas.Restore();
        }
    }

    private static void drawCenter(VisualPainter painter, VisualScene scene, float rotation)
    {
        const int PointCount = 24;
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.Translate(CenterX, CenterY);
        canvas.RotateRadians(rotation);
        Span<SKPoint> star = stackalloc SKPoint[PointCount];
        for (int layer = 4; layer > 0; layer--)
        {
            for (int point = 0; point < PointCount; point++)
            {
                (float sine, float cosine) = MathF.SinCos((point / (float)PointCount * MathF.Tau) + (layer * 0.2f));
                float reach = ((26f * layer) + (34f * scene.Sound.Bass) + (26f * scene.Kick)) * (point % 2 == 1 ? 1.35f : 0.8f);
                star[point] = new SKPoint(cosine * reach, sine * reach);
            }

            painter.Polygon(star, scene.Colors.Of(layer));
        }

        canvas.Restore();
        painter.IsAdditive = true;
        painter.Glow(CenterX, CenterY, 420f + (260f * scene.Kick), SKColors.White, 0.22f + (0.35f * scene.Kick));
        painter.IsAdditive = false;
    }
}
