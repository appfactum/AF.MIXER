using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Tinte und Papier: Noten tropfen als Aquarellfarbe auf Papier, laufen ineinander und verblassen.</summary>
public sealed class InkStyle : VisualStyle
{
    private const double DrySeconds = 7.0;
    private const int MaximumBlots = 46;

    /// <inheritdoc />
    public override string Identifier => "ink";

    /// <inheritdoc />
    public override bool IsLight => true;

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#1d2433", "#f7f1e4", "#0e6ba8", "#e4572e", "#f2a900", "#7a3e9d", "#17a398");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Rectangle(0f, 0f, Width, Height, colors.Middle);
        for (int fiber = 0; fiber < 260; fiber++)
        {
            painter.Rectangle(Noise(fiber) * Width, Noise(fiber, 2) * Height, 2f + (Noise(fiber, 3) * 26f), 1.5f, Fade(colors.Dark, 0.03f + (0.03f * Noise(fiber, 7))));
        }

        painter.IsMultiplying = true;
        ReadOnlySpan<VisualNote> notes = scene.Song.NotesStarting(scene.Time - DrySeconds, scene.Time);
        float share = Math.Min(1f, MaximumBlots / (float)Math.Max(1, notes.Length));
        foreach (VisualNote note in notes)
        {
            if (Noise(note.Seed, 78) <= share)
            {
                drawBlot(painter, scene, note);
            }
        }

        painter.IsMultiplying = false;
        drawWave(painter, scene);
        drawSplashes(painter, scene);
    }

    private static void drawBlot(VisualPainter painter, VisualScene scene, VisualNote note)
    {
        const int PointCount = 34;
        int seed = note.Seed;
        float age = (float)(scene.Time - note.Time);
        float pitch = scene.Song.PitchShare(note.Pitch);
        float size = (50f + (125f * note.Velocity * (1.25f - pitch)) + (Math.Min((float)note.Length, 2f) * 55f)) * (0.35f + (0.65f * EaseOut(age / 2.6f)));
        float strength = Math.Clamp(1f - ((age - 2.5f) / 4.5f), 0f, 1f);
        float centerX = 150f + (((pitch * 0.55f) + (Noise(seed, 2) * 0.45f)) * 1_620f);
        float centerY = 140f + (Noise(seed, 3) * 800f);
        float phase = Noise(seed, 4) * 100f;
        SKColor color = scene.Colors.Of(note.Part);
        SKColor wash = Fade(Mix(color, SKColors.White, 0.12f), 0.2f * strength);
        Span<SKPoint> edge = stackalloc SKPoint[PointCount];
        for (int layer = 0; layer < 4; layer++)
        {
            float layerPhase = phase + (layer * 1.4f);
            float layerSize = size * (1f - (layer * 0.17f));
            float layerX = centerX + (Sine((layer * 2) + phase) * size * 0.12f);
            float layerY = centerY + (Sine((layer * 3) + phase + 1.6) * size * 0.12f);
            for (int point = 0; point < PointCount; point++)
            {
                float angle = point / (float)PointCount * MathF.Tau;
                float reach = layerSize * (1f + (0.17f * MathF.Sin((angle * 3f) + layerPhase)) + (0.1f * MathF.Sin((angle * 7f) + (layerPhase * 2.3f))) + (0.06f * MathF.Sin((angle * 13f) + (layerPhase * 5f))));
                edge[point] = new SKPoint(layerX + (MathF.Cos(angle) * reach), layerY + (MathF.Sin(angle) * reach));
            }

            painter.Polygon(edge, wash);
        }

        for (int drop = 0; drop < 7; drop++)
        {
            (float sine, float cosine) = MathF.SinCos(Noise(seed, drop + 20) * MathF.Tau);
            float distance = size * (1.15f + (Noise(seed, drop + 40) * 0.9f)) * EaseOut(age / 0.35f);
            painter.Disc(centerX + (cosine * distance), centerY + (sine * distance), 3f + (Noise(seed, drop) * 11f), Fade(color, 0.6f * strength));
        }
    }

    // Die Wellenform als drei Pinselstriche.
    private static void drawWave(VisualPainter painter, VisualScene scene)
    {
        ReadOnlySpan<float> thickness = [13f, 5f, 2f];
        ReadOnlySpan<float> opacity = [0.9f, 0.5f, 0.4f];
        Span<SKPoint> points = stackalloc SKPoint[SoundFrame.WaveCount];
        for (int stroke = 0; stroke < 3; stroke++)
        {
            for (int point = 0; point < SoundFrame.WaveCount; point++)
            {
                points[point] = new SKPoint(
                    120f + (point * 17.7f),
                    540f + (scene.Sound.Wave[point] * (230f + (stroke * 60f))) + (Sine((point * 0.09) + (scene.Time * 0.8) + stroke) * 34f * (stroke + 0.4f)));
            }

            painter.Polyline(points, Fade(scene.Colors.Dark, opacity[stroke]), thickness[stroke] * (1f + (scene.Sound.Bass * 0.7f)));
        }
    }

    private static void drawSplashes(VisualPainter painter, VisualScene scene)
    {
        const float FadeSeconds = 1.3f;
        foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Kicks, scene.Time - FadeSeconds, scene.Time))
        {
            float age = (float)(scene.Time - hit.Time);
            int seed = (int)(hit.Time * 1_000.0);
            for (int drop = 0; drop < 13; drop++)
            {
                (float sine, float cosine) = MathF.SinCos((drop / 13f * MathF.Tau) + Noise(seed, drop));
                float distance = (20f + (110f * Noise(seed, drop + 9))) * EaseOut(age / 0.2f);
                painter.Disc(
                    200f + (Noise(seed) * 1_520f) + (cosine * distance), 170f + (Noise(seed, 2) * 740f) + (sine * distance),
                    (3f + (15f * Noise(seed, drop + 3))) * EaseOut(age / 0.12f), Fade(scene.Colors.Dark, 1f - (age / FadeSeconds)));
            }
        }
    }
}
