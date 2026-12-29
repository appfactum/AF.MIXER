using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles.Graphs;

/// <summary>
/// Klangkurve: eine geschlossene Kurve aus überlagerten Schwingungen. Der Bass bestimmt ihre Größe, die Mitten legen
/// Schleifen hinein, die Höhen feine Wellen.
/// </summary>
public sealed class SoundCurveStyle : GraphStyle
{
    private const int CurveCount = 8;
    private const int PointCount = 541;

    /// <inheritdoc />
    public override string Identifier => "curve";

    /// <inheritdoc />
    protected override float FloorY => 835f;

    /// <inheritdoc />
    protected override void DrawFigure(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        Span<SKPoint> curve = stackalloc SKPoint[PointCount];
        for (int index = CurveCount - 1; index >= 0; index--)
        {
            double delay = index * 0.05;
            double time = scene.Time - delay;
            ReadOnlySpan<float> bands = index == 0 ? scene.Sound.Bands : scene.History.At(scene.History.Clock - delay);
            float bass = LevelAt(bands, 3f);
            float lowMiddle = LevelAt(bands, 14f);
            float highMiddle = LevelAt(bands, 28f);
            float high = LevelAt(bands, 46f);
            for (int point = 0; point < PointCount; point++)
            {
                double angle = point / (double)(PointCount - 1) * Math.Tau;
                float across = (Sine((angle * 2.0) + (time * 0.31)) * (0.55f + (0.35f * bass))) + (Sine((angle * 5.0) - (time * 0.5)) * 0.42f * lowMiddle) + (Sine((angle * 11.0) + time) * 0.2f * high);
                float upward = (Sine((angle * 3.0) + (time * 0.23)) * (0.55f + (0.3f * bass))) + (Sine((angle * 7.0) + (time * 0.4) + 1.6) * 0.34f * highMiddle) + (Sine((angle * 13.0) + 1.6) * 0.14f * high);
                curve[point] = new SKPoint(960f + (across * 560f), 425f + (MathF.Tanh(upward * 0.95f) * 400f));
            }

            SKColor color = Shade(scene, index / (float)(CurveCount - 1));
            if (index == 0)
            {
                GlowingLine(painter, curve, color, 3.4f);
            }
            else
            {
                painter.Polyline(curve, Fade(color, 0.6f * (1f - (index / (float)CurveCount))), 2f);
            }
        }
    }
}
