using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Schallplatte: Sie dreht sich mit 33 Umdrehungen, das Spektrum schlägt aus der Rille, der Tonarm zeigt die Songposition.</summary>
public sealed class RecordStyle : VisualStyle
{
    private const float CenterX = 860f;
    private const float CenterY = 540f;
    private const float Radius = 400f;

    /// <inheritdoc />
    public override string Identifier => "record";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#141216", "#f2542d", "#ffd449", "#ffffff", "#0e9594", "#f5dfbb", "#562c2c");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Rectangle(0f, 0f, Width, Height, colors.Middle);
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.Translate(CenterX, CenterY);
        canvas.RotateRadians((float)(scene.Time * 0.05 % Math.Tau));
        for (int ray = 0; ray < 12; ray++)
        {
            canvas.RotateDegrees(30f);
            painter.Polygon([new SKPoint(0f, 0f), new SKPoint(1_700f, -215f), new SKPoint(1_700f, 215f)], Fade(colors.Of(0), 0.22f + (0.16f * scene.Kick)));
        }

        canvas.Restore();
        drawSpectrum(painter, scene);
        drawRecord(painter, scene);
        drawToneArm(painter, scene);
        drawNotes(painter, scene);
    }

    private static void drawSpectrum(VisualPainter painter, VisualScene scene)
    {
        const int PointCount = 256;
        Span<SKPoint> outline = stackalloc SKPoint[PointCount];
        ReadOnlySpan<int> colorIndices = [2, 0, 1];
        for (int layer = 2; layer >= 0; layer--)
        {
            for (int point = 0; point < PointCount; point++)
            {
                (float sine, float cosine) = MathF.SinCos((point / (float)PointCount * MathF.Tau) - (MathF.PI / 2f));
                int band = Math.Clamp((int)(Math.Abs((point % 128) - 64) * 0.97f), 0, SoundFrame.BandCount - 1);
                float reach = Radius + 8f + ((26f + (layer * 56f)) * (0.2f + (scene.Sound.Bands[band] * 1.25f))) + (layer * 8f);
                outline[point] = new SKPoint(CenterX + (cosine * reach), CenterY + (sine * reach));
            }

            painter.Polygon(outline, scene.Colors.Of(colorIndices[2 - layer]));
        }
    }

    private static void drawRecord(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.Translate(CenterX, CenterY);
        painter.Disc(0f, 0f, Radius, colors.Dark);
        for (int groove = 0; groove < 46; groove++)
        {
            float energy = scene.History.At(scene.History.Clock - (groove * 0.05))[10];
            painter.Circle(0f, 0f, 182f + (groove * 4.6f), Fade(SKColors.White, 0.05f + (0.2f * energy)), 2f);
        }

        // Zwei Lichtstreifen, die beim Drehen stehen bleiben.
        for (int shine = 0; shine < 2; shine++)
        {
            for (int width = 1; width <= 4; width++)
            {
                float halfAngle = width * 0.075f;
                float middle = 0.93f + (shine * MathF.PI);
                painter.Shape(
                    path =>
                    {
                        path.MoveTo(0f, 0f);
                        for (int step = 0; step <= 8; step++)
                        {
                            (float sine, float cosine) = MathF.SinCos(middle - halfAngle + (halfAngle * step / 4f));
                            path.LineTo(cosine * (Radius - 4f), sine * (Radius - 4f));
                        }

                        path.Close();
                    },
                    Fade(SKColors.White, 0.055f));
            }
        }

        canvas.RotateRadians((float)(scene.Time * Math.Tau * 33.333 / 60.0 % Math.Tau));
        float label = 156f + (8f * scene.Kick);
        painter.Disc(0f, 0f, label, colors.Of(0));
        painter.Shape(
            path =>
            {
                path.MoveTo(-label, 0f);
                path.ArcTo(new SKRect(-label, -label, label, label), 180f, -180f, false);
                path.Close();
            },
            colors.Of(2));
        painter.Circle(0f, 0f, label - 14f, colors.Of(3), 7f);
        painter.Text(scene.Title.Length == 0 ? "AF.MIXER" : scene.Title.ToUpper(CultureInfo.CurrentCulture), 0f, -42f, 46f, 230f, colors.Dark);
        painter.Text("AF.MIXER · STEREO", 0f, 66f, 24f, 190f, colors.Of(3));
        painter.Disc(0f, 0f, 13f, colors.Middle);
        canvas.Restore();
    }

    private static void drawToneArm(VisualPainter painter, VisualScene scene)
    {
        const float PivotX = 1_500f;
        const float PivotY = 170f;
        VisualColors colors = scene.Colors;
        float progress = scene.Song.Duration > 0.0 ? (float)Math.Clamp(scene.Time / scene.Song.Duration, 0.0, 1.0) : 0f;
        float angle = 2.02f + (progress * 0.34f) + (scene.Kick * 0.004f);
        drawArm(8f, 16f, isShadow: true);
        drawArm(0f, 0f, isShadow: false);

        void drawArm(float shiftX, float shiftY, bool isShadow)
        {
            SKColor shadow = new(0, 0, 0, 60);
            (float sine, float cosine) = MathF.SinCos(angle);
            float pivotX = PivotX + shiftX;
            float pivotY = PivotY + shiftY;
            float headX = pivotX + (cosine * 560f);
            float headY = pivotY + (sine * 560f);
            painter.Disc(pivotX, pivotY, 78f, isShadow ? shadow : colors.Dark);
            if (!isShadow)
            {
                painter.Disc(pivotX, pivotY, 46f, colors.Of(3));
            }

            painter.Outline(
                path =>
                {
                    path.MoveTo(pivotX - (cosine * 90f), pivotY - (sine * 90f));
                    path.LineTo(headX, headY);
                },
                isShadow ? shadow : colors.Of(1), 17f);
            SKCanvas canvas = painter.Canvas;
            canvas.Save();
            canvas.Translate(headX, headY);
            canvas.RotateRadians(angle + 0.22f);
            painter.RoundRectangle(-30f, -26f, 112f, 52f, 8f, isShadow ? shadow : colors.Dark);
            if (!isShadow)
            {
                painter.Rectangle(56f, -26f, 12f, 52f, colors.Of(0));
            }

            canvas.Restore();
        }
    }

    // Die Melodie fliegt als Notenzeichen von der Platte weg.
    private static void drawNotes(VisualPainter painter, VisualScene scene)
    {
        const float FlySeconds = 1.7f;
        SKCanvas canvas = painter.Canvas;
        foreach (VisualNote note in scene.Song.LeadNotesStarting(scene.Time - FlySeconds, scene.Time))
        {
            float progress = (float)(scene.Time - note.Time) / FlySeconds;
            (float sine, float cosine) = MathF.SinCos(Noise(note.Seed) * MathF.Tau);
            float distance = Radius + 70f + (progress * 560f);
            SKColor color = Fade(note.Pitch % 2 == 0 ? scene.Colors.Dark : scene.Colors.Of(1), 1f - progress);
            canvas.Save();
            canvas.Translate(CenterX + (cosine * distance), CenterY + (sine * distance));
            canvas.RotateDegrees(Sine((scene.Time * 4.0) + (note.Seed % 7)) * 17f);
            painter.Ellipse(0f, 0f, 26f, 19f, color, -20f);
            painter.Rectangle(18f, -88f, 8f, 88f, color);
            painter.Shape(
                path =>
                {
                    path.MoveTo(26f, -88f);
                    path.QuadTo(66f, -62f, 44f, -24f);
                    path.QuadTo(48f, -52f, 26f, -60f);
                    path.Close();
                },
                color);
            canvas.Restore();
        }
    }
}
