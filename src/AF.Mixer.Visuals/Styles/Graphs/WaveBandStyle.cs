using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles.Graphs;

/// <summary>Wellenband: eine Kurve aus sieben Schwingungen, je eine für einen Frequenzbereich. Die Augenblicke davor laufen als feine Linien nach.</summary>
public sealed class WaveBandStyle : GraphStyle
{
    private const int LineCount = 18;
    private const int PointCount = 193;
    private const int WaveCount = 7;
    private const float MiddleY = 405f;
    private const float MaximumReach = 330f;

    /// <inheritdoc />
    public override string Identifier => "waveband";

    /// <inheritdoc />
    protected override float FloorY => 745f;

    /// <inheritdoc />
    protected override void DrawFigure(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        Span<SKPoint> line = stackalloc SKPoint[PointCount];
        Span<float> levels = stackalloc float[WaveCount];
        for (int index = LineCount - 1; index >= 0; index--)
        {
            float distance = index / (float)(LineCount - 1);
            ReadOnlySpan<float> bands = index == 0 ? scene.Sound.Bands : scene.History.At(scene.History.Clock - (index * 0.045));
            for (int wave = 0; wave < WaveCount; wave++)
            {
                levels[wave] = LevelAt(bands, 2f + (wave * 8f)) * (1.15f - (wave * 0.11f));
            }

            for (int point = 0; point < PointCount; point++)
            {
                float share = point / (float)(PointCount - 1);
                float sum = 0f;
                for (int wave = 0; wave < WaveCount; wave++)
                {
                    float direction = wave % 2 == 0 ? 1f : -1f;
                    sum += levels[wave] * Sine((share * (10f + (wave * 10.6f))) + (scene.Time * (1.1 + (wave * 0.45)) * direction) + (wave * 1.7f));
                }

                // An den Enden läuft das Band aus; laute Stellen biegen sich weich an den Rand, statt aus dem Bild zu laufen.
                float envelope = MathF.Pow(Math.Max(0f, MathF.Sin(share * MathF.PI)), 1.4f);
                float reach = MaximumReach * MathF.Tanh(sum * (0.42f - (distance * 0.1f)));
                line[point] = new SKPoint(60f + (share * 1_800f), MiddleY - (distance * 60f) + (envelope * reach));
            }

            SKColor color = Shade(scene, 0.05f + (distance * 0.85f));
            if (index == 0)
            {
                GlowingLine(painter, line, color, 5f);
            }
            else
            {
                painter.Polyline(line, Fade(color, 0.75f * (1f - (distance * 0.85f))), 2.2f);
            }
        }
    }
}
