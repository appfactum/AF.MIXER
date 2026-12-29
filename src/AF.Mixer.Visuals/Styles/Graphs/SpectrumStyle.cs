using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles.Graphs;

/// <summary>Spektrum: eine Säule je Frequenzbereich, darüber Spitzenwerte, die kurz stehen bleiben und langsam fallen.</summary>
public sealed class SpectrumStyle : GraphStyle
{
    private const int ColumnCount = 48;
    private const float ColumnWidth = 22f;
    private const float Spacing = 33.9f;
    private const float FullHeight = 560f;
    private const int PeakSteps = 45;
    private const int PeakHoldSteps = 12;
    private const float PeakFallPerStep = 0.02f;

    /// <inheritdoc />
    public override string Identifier => "spectrum";

    /// <inheritdoc />
    protected override float FloorY => 760f;

    /// <inheritdoc />
    protected override float FloorVeil => 0.45f;

    /// <inheritdoc />
    protected override void DrawFigure(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        Span<float> peaks = stackalloc float[ColumnCount];
        measurePeaks(scene, peaks);
        for (int column = 0; column < ColumnCount; column++)
        {
            float left = 150f + (column * Spacing);
            float height = 8f + (FullHeight * LevelAt(scene.Sound.Bands, column * 1.3f));
            SKColor color = Shade(scene, column / (float)(ColumnCount - 1));
            painter.Polygon(
                [new SKPoint(left, FloorY), new SKPoint(left, FloorY - height), new SKPoint(left + ColumnWidth, FloorY - height), new SKPoint(left + ColumnWidth, FloorY)],
                new SKPoint(0f, FloorY), new SKPoint(0f, FloorY - FullHeight), Fade(color, 0.9f), Mix(color, SKColors.White, 0.45f));
            painter.Rectangle(left, FloorY - height, 5f, height, Fade(SKColors.White, 0.22f));
            painter.Rectangle(left, FloorY - 19f - (FullHeight * peaks[column]), ColumnWidth, 4f, Mix(color, SKColors.White, 0.7f));
        }

        painter.Rectangle(110f, FloorY - 1.5f, 1_700f, 3f, Fade(SKColors.White, 0.35f));
    }

    // Der Spitzenwert folgt allein aus dem Verlauf: das Höchste, was seitdem nicht schon heruntergefallen wäre.
    private static void measurePeaks(VisualScene scene, Span<float> peaks)
    {
        peaks.Clear();
        for (int step = 0; step < PeakSteps; step++)
        {
            ReadOnlySpan<float> bands = scene.History.At(scene.History.Clock - (step * SoundHistory.StepSeconds));
            float fallen = Math.Max(0, step - PeakHoldSteps) * PeakFallPerStep;
            for (int column = 0; column < peaks.Length; column++)
            {
                peaks[column] = Math.Max(peaks[column], LevelAt(bands, column * 1.3f) - fallen);
            }
        }

        for (int column = 0; column < peaks.Length; column++)
        {
            peaks[column] = Math.Max(peaks[column], LevelAt(scene.Sound.Bands, column * 1.3f));
        }
    }
}
