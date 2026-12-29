using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles.Graphs;

/// <summary>Klangkugel: eine Kugel aus Linien. Am Äquator schwingt der Bass, zu den Polen hin die Höhen.</summary>
public sealed class SoundSphereStyle : GraphStyle
{
    private const int LineCount = 42;
    private const int PointCount = 121;
    private const float Focus = 1_600f;
    private const float CenterY = 432f;
    private const float Tilt = 0.42f;

    /// <inheritdoc />
    public override string Identifier => "sphere";

    /// <inheritdoc />
    protected override float FloorY => 860f;

    /// <inheritdoc />
    protected override float FloorVeil => 0.3f;

    /// <inheritdoc />
    protected override void DrawFigure(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);

        // Erst die Rückseite, dann die Vorderseite.
        drawSide(painter, scene, isFront: false);
        drawSide(painter, scene, isFront: true);
    }

    private static void drawSide(VisualPainter painter, VisualScene scene, bool isFront)
    {
        (float tiltSine, float tiltCosine) = MathF.SinCos(Tilt);
        float turn = (float)(scene.Time * 0.35 % Math.Tau);
        float radius = 262f + (14f * scene.Kick);
        Span<SKPoint> visible = stackalloc SKPoint[PointCount];
        for (int line = 0; line < LineCount; line++)
        {
            float latitude = (((line + 0.5f) / LineCount) - 0.5f) * MathF.PI;
            (float latitudeSine, float latitudeCosine) = MathF.SinCos(latitude);
            float energy = smoothedLevel(scene.Sound.Bands, 3f + (Math.Abs(latitudeSine) * 50f));
            SKColor color = Fade(Shade(scene, line / (float)(LineCount - 1)), isFront ? 0.95f : 0.22f);
            float thickness = isFront ? 2.6f : 1.6f;
            int count = 0;
            for (int point = 0; point < PointCount; point++)
            {
                float longitude = point / (float)(PointCount - 1) * MathF.Tau;
                float swell = 0.5f + (0.5f * Sine((longitude * 4f) + (scene.Time * 1.1) + (line * 0.2)));
                float reach = radius + (105f * energy * swell * swell * latitudeCosine) + (22f * energy * Sine((longitude * 9f) - (scene.Time * 1.7) + (line * 0.35)));
                (float sine, float cosine) = MathF.SinCos(longitude + turn);
                float x = reach * latitudeCosine * cosine;
                float y = reach * latitudeSine;
                float z = reach * latitudeCosine * sine;
                float tiltedY = (y * tiltCosine) - (z * tiltSine);
                float tiltedZ = (y * tiltSine) + (z * tiltCosine);
                if (tiltedZ < 0f == isFront)
                {
                    float scale = Focus / (Focus + tiltedZ);
                    visible[count++] = new SKPoint(960f + (x * scale), CenterY + (tiltedY * scale));
                    continue;
                }

                flush(visible);
            }

            flush(visible);

            void flush(ReadOnlySpan<SKPoint> points)
            {
                if (count > 1)
                {
                    painter.Polyline(points[..count], color, thickness);
                }

                count = 0;
            }
        }
    }

    private static float smoothedLevel(ReadOnlySpan<float> bands, float place)
    {
        float sum = 0f;
        for (int neighbour = -2; neighbour <= 2; neighbour++)
        {
            sum += LevelAt(bands, place + neighbour);
        }

        return sum / 5f;
    }
}
