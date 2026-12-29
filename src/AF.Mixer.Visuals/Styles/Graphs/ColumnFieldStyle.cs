using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles.Graphs;

/// <summary>Säulenfeld: das Spektrum der letzten anderthalb Sekunden als räumliches Feld. Vorn steht der Augenblick, nach hinten die Vergangenheit.</summary>
public sealed class ColumnFieldStyle : GraphStyle
{
    private const int RowCount = 22;
    private const int ColumnCount = 28;
    private const float HalfWidth = 27f;
    private const float ColumnSpacing = 92f;
    private const float RowSpacing = 112f;
    private const float Focus = 1_500f;
    private const float EyeY = 215f;
    private const float GroundY = 470f;

    // Ein Vielfaches des Rasters im Klangverlauf: Jede Reihe behält ihre Höhen, während sie nach hinten wandert.
    private const double RowSeconds = SoundHistory.StepSeconds * 2.0;

    /// <inheritdoc />
    public override string Identifier => "columns";

    /// <inheritdoc />
    protected override float FloorY => 330f;

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, colors.Dark, Mix(colors.Dark, colors.Middle, 0.8f), colors.Dark);

        // Der Boden liegt hier waagerecht im Raum: Jede Säule spiegelt sich an ihrem eigenen Fuß.
        drawField(painter, scene, isMirrored: true);
        DrawFigure(painter, scene);
    }

    /// <inheritdoc />
    protected override void DrawFigure(VisualPainter painter, VisualScene scene) => drawField(painter, scene, isMirrored: false);

    private static void drawField(VisualPainter painter, VisualScene scene, bool isMirrored)
    {
        double newest = Math.Floor(scene.History.Clock / RowSeconds);
        float phase = (float)((scene.History.Clock / RowSeconds) - newest);
        for (int row = RowCount - 1; row >= 0; row--)
        {
            ReadOnlySpan<float> bands = scene.History.At((newest - row) * RowSeconds);
            float depth = ((row + phase) * RowSpacing) - 60f;
            float opacity = Math.Clamp((RowCount - row - phase) / 6f, 0f, 1f) * (isMirrored ? 0.2f : 1f);

            // Von außen nach innen, damit die näheren Säulen die Seitenflächen der äußeren verdecken.
            for (int order = 0; order < ColumnCount; order++)
            {
                int column = order % 2 == 0 ? order / 2 : ColumnCount - 1 - (order / 2);
                float place = column - ((ColumnCount - 1) / 2f);
                float energy = LevelAt(bands, Math.Abs(place) * 3.6f);
                float height = 8f + (300f * energy * energy) + (40f * energy);
                SKColor color = Shade(scene, (Math.Abs(place) / 13.5f * 0.65f) + (energy * 0.4f));
                drawColumn(painter, scene, place * ColumnSpacing, depth, isMirrored ? -height : height, color, opacity, hasTop: !isMirrored);
            }
        }
    }

    private static void drawColumn(VisualPainter painter, VisualScene scene, float center, float depth, float height, SKColor color, float opacity, bool hasTop)
    {
        SKColor dark = scene.Colors.Dark;
        float near = depth - HalfWidth;
        float far = depth + HalfWidth;
        float left = center - HalfWidth;
        float right = center + HalfWidth;
        float side = center > 0f ? left : right;
        painter.Polygon([project(side, 0f, near), project(side, 0f, far), project(side, height, far), project(side, height, near)], Fade(Mix(color, dark, 0.55f), opacity));
        painter.Polygon(
            [project(left, 0f, near), project(right, 0f, near), project(right, height, near), project(left, height, near)],
            project(center, 0f, near), project(center, height, near), Fade(Mix(color, dark, 0.75f), opacity), Fade(Mix(color, dark, 0.12f), opacity));
        if (hasTop)
        {
            painter.Polygon([project(left, height, near), project(right, height, near), project(right, height, far), project(left, height, far)], Fade(Mix(color, SKColors.White, 0.35f), opacity));
        }
    }

    private static SKPoint project(float x, float height, float z)
    {
        float scale = Focus / (Focus + z);
        return new SKPoint(960f + (x * scale), EyeY + ((GroundY - height) * scale));
    }
}
