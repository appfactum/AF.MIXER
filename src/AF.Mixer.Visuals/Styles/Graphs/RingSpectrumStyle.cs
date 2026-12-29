using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles.Graphs;

/// <summary>Ringspektrum: das Spektrum als Kranz, unten der Bass und oben die Höhen, innen die Wellenform.</summary>
public sealed class RingSpectrumStyle : GraphStyle
{
    private const int RayCount = 128;
    private const int HalfWave = 48;
    private const float CenterX = 960f;
    private const float CenterY = 445f;

    /// <inheritdoc />
    public override string Identifier => "ring";

    /// <inheritdoc />
    protected override float FloorY => 865f;

    /// <inheritdoc />
    protected override float FloorVeil => 0.3f;

    /// <inheritdoc />
    protected override void DrawFigure(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        float radius = 195f + (16f * scene.Sound.Bass) + (10f * scene.Kick);
        for (int ray = 0; ray < RayCount; ray++)
        {
            float share = (ray + 0.5f) / RayCount;
            float height = 1f - (Math.Abs(share - 0.5f) * 2f);
            float energy = LevelAt(scene.Sound.Bands, height * 58f);
            (float sine, float cosine) = MathF.SinCos((share * MathF.Tau) + (MathF.PI / 2f));
            SKColor color = Shade(scene, height);
            drawRay(radius, radius + 12f + (175f * energy), color, 6.5f);
            drawRay(radius - 14f, radius - 16f - (66f * energy), Fade(color, 0.55f), 4f);

            void drawRay(float from, float to, SKColor rayColor, float thickness)
                => painter.Line(CenterX + (cosine * from), CenterY + (sine * from), CenterX + (cosine * to), CenterY + (sine * to), rayColor, thickness);
        }

        drawWave(painter, scene);
        painter.Circle(CenterX, CenterY, radius - 7f, Fade(SKColors.White, 0.6f), 2f);

        // Drei Bögen kreisen im Takt; ihre Länge zeigt Bass, Mitten und Höhen.
        ReadOnlySpan<float> levels = [scene.Sound.Bass, scene.Sound.Middle, scene.Sound.High];
        for (int arc = 0; arc < levels.Length; arc++)
        {
            float reach = 390f - (arc * 13f);
            float start = (float)((scene.Beat * (arc % 2 == 0 ? 30.0 : -22.0)) % 360.0) + (arc * 120f);
            painter.EllipseLine(CenterX, CenterY, reach, reach, Fade(scene.Colors.Of(arc + 1), 0.6f), 3f, start, 20f + (300f * Math.Clamp(levels[arc], 0f, 1f)));
        }
    }

    // Die halbe Welle steht links und rechts gespiegelt, damit sich der Kreis ohne Sprung schließt.
    private static void drawWave(VisualPainter painter, VisualScene scene)
    {
        Span<SKPoint> line = stackalloc SKPoint[(HalfWave * 2) + 1];
        for (int point = 0; point < line.Length; point++)
        {
            int sample = point <= HalfWave ? point : (HalfWave * 2) - point;
            (float sine, float cosine) = MathF.SinCos((point / (float)(HalfWave * 2) * MathF.Tau) - (MathF.PI / 2f));
            float reach = 96f + (scene.Sound.Wave[sample] * 62f);
            line[point] = new SKPoint(CenterX + (cosine * reach), CenterY + (sine * reach));
        }

        GlowingLine(painter, line, scene.Colors.Of(4), 3f);
    }
}
