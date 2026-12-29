using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Kirchenfenster: eine Fensterrose aus Buntglas. Jede Stimme hat einen Ring, jede Note lässt ihre Scheibe aufleuchten und
/// wirft farbiges Licht in den Raum. Die Seitenfenster folgen Schlagzeug und Spektrum.
/// </summary>
public sealed class StainedGlassStyle : VisualStyle
{
    private const float CenterX = 960f;
    private const float CenterY = 505f;
    private const int RingCount = 4;
    private const int PitchClasses = 12;

    private static readonly SKColor Lead = new(0x05, 0x04, 0x08);
    private static readonly SKColor Stone = new(0xA7, 0x9F, 0x95);

    /// <inheritdoc />
    public override string Identifier => "glass";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#0c0a12", "#2a2433", "#c1121f", "#1d4ed8", "#f4a300", "#138a5e", "#7e22ce");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, Mix(colors.Middle, colors.Dark, 0.2f), colors.Middle, colors.Dark);
        for (int row = 0; row < 14; row++)
        {
            for (int stone = -1; stone < 16; stone++)
            {
                painter.Rectangle((stone * 135f) + (row % 2 * 67f) + 3f, (row * 80f) + 3f, 129f, 74f, Fade(Noise(stone, row) > 0.5f ? SKColors.White : SKColors.Black, 0.05f * Noise(stone, row + 9)));
            }
        }

        Span<float> lights = stackalloc float[RingCount * PitchClasses];
        lights.Clear();
        measureLights(scene, lights);
        painter.IsAdditive = true;
        painter.Glow(CenterX, CenterY, 860f, Mix(colors.Of(2), SKColors.White, 0.3f), 0.25f + (0.35f * scene.Sound.Level));
        painter.IsAdditive = false;
        painter.Disc(CenterX, CenterY, 492f, Mix(colors.Middle, Stone, 0.42f));
        painter.Disc(CenterX, CenterY, 474f, Lead);
        drawSideWindow(painter, scene, -1, scene.Kick);
        drawSideWindow(painter, scene, 1, scene.Snare);
        drawRose(painter, scene, lights);
        drawLight(painter, scene, lights);
    }

    // Eine Scheibe leuchtet, solange ein Ton ihrer Stimme und Tonstufe klingt.
    private static void measureLights(VisualScene scene, Span<float> lights)
    {
        foreach (VisualNote note in scene.Song.NotesAround(scene.Time, 3.0, 1e-4))
        {
            double age = scene.Time - note.Time;
            if (age < 0.0)
            {
                continue;
            }

            double fading = Math.Exp(-(age - (Math.Min(note.Length, 1.0) * 0.5)) / 0.5);
            float light = (float)Math.Min(1.0, Math.Max(scene.Time < note.End ? 0.85 : 0.0, fading)) * (0.55f + (0.45f * note.Velocity));
            int pane = (note.Part % RingCount * PitchClasses) + (note.Pitch % PitchClasses);
            lights[pane] = Math.Max(lights[pane], light);
        }
    }

    private static SKColor glass(VisualScene scene, SKColor color, float light) => Mix(Mix(color, scene.Colors.Dark, 0.3f), Mix(color, SKColors.White, 0.5f), light);

    private static void drawRose(VisualPainter painter, VisualScene scene, ReadOnlySpan<float> lights)
    {
        VisualColors colors = scene.Colors;
        for (int pane = 0; pane < 48; pane++)
        {
            float start = pane / 48f * MathF.Tau;
            drawPane(painter, 420f, 468f, start, start + (MathF.Tau / 48f), isPointed: false, glass(scene, colors.Of(pane), scene.Sound.Bands[(pane < 24 ? pane : 47 - pane) * 2] * 0.95f));
        }

        for (int pane = 0; pane < 12; pane++)
        {
            float start = ((pane - 0.5f) / 12f * MathF.Tau) - (MathF.PI / 2f);
            float light = lights[pane];
            drawPane(painter, 300f, 418f, start, start + (MathF.Tau / 12f), isPointed: true, glass(scene, colors.Of(pane % 3), 0.12f + (0.88f * light)));
            drawStud(359f, start + (MathF.PI / 12f), 25f, light);
        }

        for (int pane = 0; pane < 24; pane++)
        {
            float start = ((pane - 0.5f) / 24f * MathF.Tau) - (MathF.PI / 2f);
            int ring = pane % 2 == 1 ? 2 : 1;
            drawPane(painter, 212f, 298f, start, start + (MathF.Tau / 24f), isPointed: false, glass(scene, colors.Of(ring * 2), 0.12f + (0.88f * lights[(ring * PitchClasses) + (pane / 2)])));
        }

        for (int pane = 0; pane < 12; pane++)
        {
            float start = ((pane - 0.5f) / 12f * MathF.Tau) - (MathF.PI / 2f);
            float light = lights[(3 * PitchClasses) + pane];
            drawPane(painter, 96f, 210f, start, start + (MathF.Tau / 12f), isPointed: true, glass(scene, colors.Of(6 + (pane % 3)), 0.12f + (0.88f * light)));
            drawStud(159f, start + (MathF.PI / 12f), 15f, light);
        }

        for (int pane = 0; pane < 8; pane++)
        {
            (float sine, float cosine) = MathF.SinCos((pane / 8f * MathF.Tau) + (MathF.PI / 8f));
            painter.Disc(CenterX + (cosine * 57f), CenterY + (sine * 57f), 30f, Lead);
            painter.Disc(CenterX + (cosine * 57f), CenterY + (sine * 57f), 24f, Mix(colors.Of(1), SKColors.White, scene.Snare * 0.8f));
        }

        painter.Disc(CenterX, CenterY, 40f, Lead);
        painter.Disc(CenterX, CenterY, 33f + (7f * scene.Kick), Mix(colors.Of(0), new SKColor(0xFF, 0xF2, 0xC0), 0.25f + (0.7f * scene.Kick)));

        void drawStud(float distance, float angle, float radius, float light)
        {
            (float sine, float cosine) = MathF.SinCos(angle);
            painter.Disc(CenterX + (cosine * distance), CenterY + (sine * distance), radius, Lead);
            painter.Disc(CenterX + (cosine * distance), CenterY + (sine * distance), radius - 5f, Mix(colors.Of(2), SKColors.White, light * 0.8f));
        }
    }

    // Scheibe zwischen zwei Radien und Winkeln, außen rund oder als Blatt gewölbt; außen herum eine Bleirute.
    private static void drawPane(VisualPainter painter, float inner, float outer, float start, float end, bool isPointed, SKColor color)
    {
        painter.Shape(build, color);
        painter.Outline(build, Lead, 7f);

        void build(SKPathBuilder path)
        {
            float shoulder = isPointed ? inner + ((outer - inner) * 0.62f) : outer;
            path.MoveTo(at(inner, start));
            path.LineTo(at(shoulder, start));
            if (isPointed)
            {
                path.QuadTo(at(outer * 0.99f, start), at(outer, (start + end) / 2f));
                path.QuadTo(at(outer * 0.99f, end), at(shoulder, end));
            }
            else
            {
                path.LineTo(at(outer, (start + end) / 2f));
                path.LineTo(at(outer, end));
            }

            path.LineTo(at(inner, end));
            path.LineTo(at(inner, (start + end) / 2f));
            path.Close();
        }

        static SKPoint at(float radius, float angle) => new(CenterX + (MathF.Cos(angle) * radius), CenterY + (MathF.Sin(angle) * radius));
    }

    private static void drawSideWindow(VisualPainter painter, VisualScene scene, int side, float beat)
    {
        const float HalfWidth = 150f;
        const float Top = 250f;
        const float Bottom = 900f;
        const int RowCount = 10;
        VisualColors colors = scene.Colors;
        float center = CenterX + (side * 735f);
        painter.IsAdditive = true;
        painter.Glow(center, 560f, 520f, colors.Of(side < 0 ? 1 : 0), 0.22f + (0.4f * beat));
        painter.IsAdditive = false;
        painter.Shape(path => arch(path, -20f), Mix(colors.Middle, Stone, 0.42f));
        painter.Shape(path => arch(path, 0f), Lead);
        SKCanvas canvas = painter.Canvas;
        using SKPathBuilder clipBuilder = new();
        arch(clipBuilder, 6f);
        using SKPath clip = clipBuilder.Detach();
        canvas.Save();
        canvas.ClipPath(clip, SKClipOperation.Intersect, antialias: true);
        for (int row = 0; row < RowCount; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                int band = Math.Clamp(((9 - row) * 6) + column, 0, SoundFrame.BandCount - 1);
                float light = Math.Clamp((scene.Sound.Bands[band] * 0.9f) + (beat * 0.25f * (row % 2)), 0f, 1f);
                float left = center - HalfWidth + (column * HalfWidth / 2f);
                float top = Bottom - ((RowCount - row) * 89f);
                SKColor corner = colors.Of(row + column + 3);
                painter.Rectangle(left + 3f, top + 3f, (HalfWidth / 2f) - 6f, 83f, Mix(Mix(corner, colors.Dark, 0.45f), corner, light));
                ReadOnlySpan<SKPoint> diamond =
                [
                    new(left + (HalfWidth / 4f), top + 3f), new(left + (HalfWidth / 2f) - 3f, top + 44f), new(left + (HalfWidth / 4f), top + 86f), new(left + 3f, top + 44f),
                    new(left + (HalfWidth / 4f), top + 3f),
                ];
                painter.Polygon(diamond, glass(scene, colors.Of(row + column + (side > 0 ? 2 : 0)), light));
                painter.Polyline(diamond, Lead, 3f);
            }
        }

        canvas.Restore();

        void arch(SKPathBuilder path, float inset)
        {
            path.MoveTo(center - HalfWidth + inset, Bottom - inset);
            path.LineTo(center - HalfWidth + inset, Top);
            path.QuadTo(center - HalfWidth + inset, Top - 150f, center, Top - 235f + inset);
            path.QuadTo(center + HalfWidth - inset, Top - 150f, center + HalfWidth - inset, Top);
            path.LineTo(center + HalfWidth - inset, Bottom - inset);
            path.Close();
        }
    }

    private static void drawLight(VisualPainter painter, VisualScene scene, ReadOnlySpan<float> lights)
    {
        ReadOnlySpan<float> distances = [360f, 250f, 250f, 150f];
        painter.IsAdditive = true;
        for (int pane = 0; pane < lights.Length; pane++)
        {
            float light = lights[pane];
            if (light < 0.03f)
            {
                continue;
            }

            int ring = pane / PitchClasses;
            (float sine, float cosine) = MathF.SinCos((pane % PitchClasses / 12f * MathF.Tau) - (MathF.PI / 2f));
            float sourceX = CenterX + (cosine * distances[ring]);
            float sourceY = CenterY + (sine * distances[ring]);
            float floorX = sourceX + ((sourceX - CenterX) * 1.5f);
            SKColor color = scene.Colors.Of(ring * 2);
            painter.Glow(sourceX, sourceY, (150f * light) + 30f, color, 0.75f * light);
            painter.Polygon(
                [new SKPoint(sourceX - 22f, sourceY), new SKPoint(sourceX + 22f, sourceY), new SKPoint(floorX + 150f, Height + 80f), new SKPoint(floorX - 150f, Height + 80f)],
                new SKPoint(sourceX, sourceY), new SKPoint(floorX, Height + 80f), Fade(color, 0.3f * light), Fade(color, 0f));
        }

        SKColor dust = new(0xFF, 0xF3, 0xCF);
        for (int speck = 0; speck < 70; speck++)
        {
            painter.Glow((Noise(speck) * Width) + (Sine((scene.Time * 0.3) + speck) * 60f), Wrap((Noise(speck, 2) * Height) - (scene.Time * 13.0), Height), 4f + (Noise(speck, 3) * 5f), dust, (0.35f * scene.Sound.Level) + 0.12f);
        }

        painter.IsAdditive = false;
    }
}
