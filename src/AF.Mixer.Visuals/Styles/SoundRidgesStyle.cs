using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Klanggebirge: das Spektrum der letzten Sekunden als Gebirge aus Lichtlinien, die in die Ferne ziehen.</summary>
public sealed class SoundRidgesStyle : VisualStyle
{
    private const int LineCount = 52;
    private const int PointCount = 81;
    private const float FarDepth = 0.217f;

    // Ein Vielfaches des Rasters im Klangverlauf: Jede Linie behält so ihre Form, während sie wandert.
    private const double LineSeconds = SoundHistory.StepSeconds * 2.0;

    /// <inheritdoc />
    public override string Identifier => "ridges";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#0a0714", "#2b0f3f", "#00f5d4", "#00bbf9", "#9b5de5", "#f15bb5", "#fee440");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, colors.Dark, colors.Middle, colors.Dark);
        painter.IsAdditive = true;
        painter.Glow(960f, 330f, 640f + (180f * scene.Kick), colors.Of(3), 0.35f);
        painter.Glow(960f, 330f, 300f, colors.Of(4), 0.28f + (0.3f * scene.Sound.Bass));
        painter.IsAdditive = false;
        painter.Disc(960f, 330f, 120f + (16f * scene.Kick), Mix(colors.Of(4), colors.Of(3), 0.25f));
        double newest = Math.Floor(scene.History.Clock / LineSeconds);
        float phase = (float)((scene.History.Clock / LineSeconds) - newest);
        float sway = Sine(scene.Time * 0.22) * 110f;
        for (int line = LineCount; line >= 0; line--)
        {
            float distance = (line + phase) / LineCount;
            if (distance <= 1f)
            {
                drawRidge(painter, scene, scene.History.At((newest - line) * LineSeconds), distance, sway);
            }
        }

        drawLead(painter, scene);
    }

    private static void drawRidge(VisualPainter painter, VisualScene scene, ReadOnlySpan<float> bands, float distance, float sway)
    {
        VisualColors colors = scene.Colors;
        float nearness = ((1f / (1f + (distance * 3.6f))) - FarDepth) / (1f - FarDepth);
        float foot = Between(315f, 1_130f, nearness);
        float halfWidth = Between(620f, 1_500f, nearness);
        float height = Between(150f, 430f, nearness);
        float center = 960f + (sway * distance);
        Span<SKPoint> ridge = stackalloc SKPoint[PointCount + 2];
        Span<SKColor> shades = stackalloc SKColor[17];
        for (int point = 0; point < PointCount; point++)
        {
            float side = (point / 40f) - 1f;
            float place = (MathF.Abs(side) * 56f) + 2f;
            int band = (int)place;
            float energy = Between(bands[band], bands[Math.Min(SoundFrame.BandCount - 1, band + 1)], place - band);

            // Der Gipfel steht in der Mitte (Bass), die Höhen laufen an den Seiten flach aus.
            float outline = MathF.Pow(1f - MathF.Abs(side), 0.55f) * (0.62f + (0.38f * MathF.Cos(side * 3f)));
            ridge[point + 1] = new SKPoint(center + (side * halfWidth), foot - (energy * energy * height * outline) - (energy * height * 0.25f * outline));
            if (point % 5 == 0)
            {
                float shade = Math.Clamp(energy * 0.95f, 0f, 1f) * 3.999f;
                shades[point / 5] = Mix(colors.Of((int)shade), colors.Of((int)shade + 1), shade - (int)shade);
            }
        }

        ridge[0] = new SKPoint(ridge[1].X, foot + 80f);
        ridge[^1] = new SKPoint(ridge[^2].X, foot + 80f);
        painter.Polygon(ridge, Mix(colors.Dark, colors.Middle, distance * 0.8f));
        painter.Polyline(ridge[1..^1], shades, Math.Clamp(1.15f - distance, 0f, 1f), Between(1.4f, 6.5f, nearness));
    }

    private static void drawLead(VisualPainter painter, VisualScene scene)
    {
        const float RiseSeconds = 1.6f;
        foreach (VisualNote note in scene.Song.LeadNotesStarting(scene.Time - RiseSeconds, scene.Time + 1e-4))
        {
            float progress = (float)(scene.Time - note.Time) / RiseSeconds;
            float column = 300f + (scene.Song.PitchShare(note.Pitch) * 1_320f);
            painter.IsAdditive = true;
            painter.Glow(column, 330f - (progress * 250f), 20f + (90f * (1f - progress)), scene.Colors.Of(4), 1f - progress);
            painter.IsAdditive = false;
            painter.Disc(column, 330f - (progress * 250f), 7f * (1f - progress), SKColors.White);
        }
    }
}
