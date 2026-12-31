using System.Numerics;
using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Breakdance: Auf einer Ziegelwand steht der Songtitel als Graffiti der 80er. Von der Wand her laufen bunte Neonlinien
/// über den nassen Asphalt, jede schwingt mit ihrem Frequenzbereich, die Noten fahren als helle Stücke auf ihnen. Vorn
/// tanzen zwei Turnschuhe aus weißem Neon im Takt.
/// </summary>
public sealed class BreakdanceStyle : VisualStyle
{
    private const int LineCount = 13;
    private const double TravelSeconds = 1.5;
    private const float EyeHeight = 1.5f;
    private const float FocalLength = 1_100f;
    private const float Horizon = 430f;
    private const float FloorDepth = 3.55f;
    private const float LineTop = GraffitiWall.Foot + 14f;

    // Entfernung der Wand und des unteren Bildrands: Höhe über dem Boden × Brennweite ÷ Abstand vom Horizont.
    private const float FarDepth = EyeHeight * FocalLength / (LineTop - Horizon);
    private const float NearDepth = EyeHeight * FocalLength / (Height + 40f - Horizon);

    private static readonly Vector3 s_eye = new(0f, EyeHeight, 0f);

    /// <inheritdoc />
    public override string Identifier => "breakdance";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#07060f", "#3a2c44", "#ff2f9e", "#ffd91f", "#1fe0ff", "#5dff3f", "#8f4bff");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        SKRect picture = new(0f, 0f, Width, Height);
        SKImage wall = GraffitiWall.For(scene.Title, scene.Colors);
        painter.Picture(wall, picture);

        // Der Bass lässt Wand und Straße in ihren eigenen Farben aufleuchten.
        float flash = (0.16f * scene.Sound.Bass) + (0.30f * scene.Kick);
        if (flash > 0.01f)
        {
            painter.IsAdditive = true;
            painter.Picture(wall, picture, Math.Min(0.5f, flash));
            painter.IsAdditive = false;
        }

        drawLines(painter, scene);
        drawSneakers(painter, scene);
    }

    // Lautstärke der letzten Sekunde: steuert die Größe der Schritte und darf deshalb nicht zappeln.
    private static float averageEnergy(VisualScene scene)
    {
        const int StepCount = 12;
        float sum = 0f;
        for (int step = 0; step < StepCount; step++)
        {
            foreach (float band in scene.History.At(scene.History.Clock - (step * 0.1)))
            {
                sum += band;
            }
        }

        return Math.Clamp(sum / (StepCount * SoundFrame.BandCount) * 2.6f, 0f, 1f);
    }

    private static void drawLines(VisualPainter painter, VisualScene scene)
    {
        const int PointCount = 56;
        const int ColorCount = 12;
        SKRect street = new(0f, LineTop - 20f, Width, Height);
        Span<float> amplitudes = stackalloc float[40];
        SKPath[] ribbons = new SKPath[LineCount];
        SKColor[][] fades = new SKColor[LineCount][];
        float[] centers = new float[PointCount];
        float[] tops = new float[PointCount];
        float[] scales = new float[PointCount];
        using SKPathBuilder builder = new();
        using NeonTubes notes = new();
        painter.Canvas.Save();
        painter.Canvas.ClipRect(new SKRect(0f, LineTop, Width, Height));
        for (int line = 0; line < LineCount; line++)
        {
            int band = 1 + (line * 4);
            SoundTrail.Measure(scene, band, TravelSeconds, amplitudes);
            SKColor color = scene.Colors.Of(line);
            float home = (line - ((LineCount - 1) / 2f)) * 1.12f;
            for (int point = 0; point < PointCount; point++)
            {
                float top = LineTop + ((Height + 40f - LineTop) * point / (PointCount - 1f));
                float depth = EyeHeight * FocalLength / (top - Horizon);
                float travel = (FarDepth - depth) / (FarDepth - NearDepth);
                float amplitude = strengthAt(amplitudes, travel);
                tops[point] = top;
                scales[point] = FocalLength / depth;
                centers[point] = 960f + (scales[point] * (home + swingOf(scene, line, travel, amplitude)));
            }

            ribbons[line] = ribbon(builder, centers, tops, scales, 0.012f);
            SKColor[] fade = new SKColor[ColorCount];
            for (int stop = 0; stop < ColorCount; stop++)
            {
                float top = LineTop + ((Height + 40f - LineTop) * stop / (ColorCount - 1f));
                float amplitude = strengthAt(amplitudes, (FarDepth - (EyeHeight * FocalLength / (top - Horizon))) / (FarDepth - NearDepth));
                fade[stop] = Fade(color, 0.16f + (1.5f * amplitude));
            }

            fades[line] = fade;
            collectNotes(scene, notes, line, amplitudes);
        }

        SKPoint start = new(0f, LineTop);
        SKPoint end = new(0f, Height + 40f);
        painter.IsAdditive = true;
        painter.Blurred(17f, street, () => drawRibbons(30f, 0.9f));
        painter.Blurred(5f, street, () => drawRibbons(11f, 0.9f));
        drawRibbons(1.5f, 1f);
        painter.IsAdditive = false;
        for (int line = 0; line < LineCount; line++)
        {
            painter.Shape(ribbons[line], start, end, 0f, [.. fades[line].Select(color => Mix(color, SKColors.White, 0.55f).WithAlpha(color.Alpha))]);
        }

        notes.Draw(painter, street);
        painter.Canvas.Restore();
        foreach (SKPath shape in ribbons)
        {
            shape.Dispose();
        }

        void drawRibbons(float thickness, float share)
        {
            for (int line = 0; line < LineCount; line++)
            {
                painter.Shape(ribbons[line], start, end, thickness, [.. fades[line].Select(color => color.WithAlpha((byte)(color.Alpha * share * NeonTubes.CalmFor(color))))]);
            }
        }
    }

    // Die Schwingung entsteht an der Wand und wandert mit dem Klang nach vorn.
    private static float swingOf(VisualScene scene, int line, float travel, float amplitude)
    {
        double phase = ((scene.Time - (travel * TravelSeconds)) * (7.0 + (line % 4 * 1.7))) + (line * 1.3);
        return (0.06f + (0.62f * amplitude)) * Sine(phase) * Math.Min(1f, travel * 5f);
    }

    private static float strengthAt(ReadOnlySpan<float> amplitudes, float travel)
    {
        float place = Math.Clamp(travel, 0f, 1f) * (amplitudes.Length - 1);
        int first = Math.Min((int)place, amplitudes.Length - 2);
        return Between(amplitudes[first], amplitudes[first + 1], place - first);
    }

    private static SKPath ribbon(SKPathBuilder builder, float[] centers, float[] tops, float[] scales, float halfWidth)
    {
        for (int point = 0; point < centers.Length; point++)
        {
            SKPoint left = new(centers[point] - (scales[point] * halfWidth), tops[point]);
            if (point == 0)
            {
                builder.MoveTo(left);
            }
            else
            {
                builder.LineTo(left);
            }
        }

        for (int point = centers.Length - 1; point >= 0; point--)
        {
            builder.LineTo(centers[point] + (scales[point] * halfWidth), tops[point]);
        }

        builder.Close();
        return builder.Detach();
    }

    // Noten fahren als helle Stücke auf der Linie ihrer Tonhöhe, vom Fuß der Wand bis vorn aus dem Bild.
    private static void collectNotes(VisualScene scene, NeonTubes notes, int line, ReadOnlySpan<float> amplitudes)
    {
        const int StepCount = 7;
        Span<SKPoint> points = stackalloc SKPoint[StepCount + 1];
        foreach (VisualNote note in scene.Song.NotesAround(scene.Time, TravelSeconds, 0.0))
        {
            int own = (int)MathF.Round(scene.Song.PitchShare(note.Pitch) * (LineCount - 1));
            float front = (float)((scene.Time - note.Time) / TravelSeconds);
            float back = (float)((scene.Time - Math.Min(note.End, note.Time + 0.35)) / TravelSeconds);
            if (own != line || front <= 0f || back >= 1f)
            {
                continue;
            }

            float home = (line - ((LineCount - 1) / 2f)) * 1.12f;
            front = Math.Min(1f, front);
            back = Math.Max(0f, back);
            float thickness = 0f;
            for (int step = 0; step <= StepCount; step++)
            {
                float travel = Between(back, front, step / (float)StepCount);
                float depth = Between(FarDepth, NearDepth, travel);
                float scale = FocalLength / depth;
                points[step] = new SKPoint(960f + (scale * (home + swingOf(scene, line, travel, strengthAt(amplitudes, travel)))), Horizon + (EyeHeight * scale));
                thickness += scale * 0.040f / (StepCount + 1);
            }

            if (points[0].X is < -200f or > Width + 200f)
            {
                continue;
            }

            SKPoint[] path = points.ToArray();
            notes.AddPath(scene.Colors.Of(line), 0.55f + (0.6f * note.Velocity), thickness, builder =>
            {
                builder.MoveTo(path[0]);
                foreach (SKPoint point in path.AsSpan(1))
                {
                    builder.LineTo(point);
                }
            });
        }
    }

    private static void drawSneakers(VisualPainter painter, VisualScene scene)
    {
        RoadCamera camera = new(s_eye, s_eye + Vector3.UnitZ, 0f, new SKPoint(960f, Horizon), FocalLength);
        SneakerMoves.Pair pose = SneakerMoves.At(scene.Beat, averageEnergy(scene));
        NeonSneaker left = new();
        NeonSneaker right = new();
        float power = 0.95f + (0.45f * scene.Kick);
        float swing = Sine(scene.Beat * Math.PI);
        SKRect street = new(0f, GraffitiWall.Foot, Width, Height);
        using SKPathBuilder builder = new();

        // Spiegelbild auf dem nassen Boden.
        place(isMirrored: true);
        painter.Canvas.Save();
        painter.Canvas.ClipRect(street);
        painter.IsAdditive = true;
        painter.Blurred(9f, street, () =>
        {
            foreach (NeonSneaker sneaker in (ReadOnlySpan<NeonSneaker>)[left, right])
            {
                sneaker.AddContour(builder);
                sneaker.AddEdges(builder);
                using SKPath mirror = builder.Detach();
                painter.Stroke(mirror, Fade(SKColors.White, 0.42f), 11f);
            }
        });
        painter.IsAdditive = false;
        painter.Canvas.Restore();

        place(isMirrored: false);
        drawFloorLight(painter, scene, camera, pose);

        // Der hintere zuerst; was der vordere verdeckt, bleibt ausgespart.
        bool isLeftFarther = left.Center.Z > right.Center.Z;
        NeonSneaker rear = isLeftFarther ? left : right;
        NeonSneaker front = isLeftFarther ? right : left;
        front.AddBody(builder);
        using (SKPath frontBody = builder.Detach())
        {
            painter.Canvas.Save();
            painter.Canvas.ClipPath(frontBody, SKClipOperation.Difference, true);
            drawSneaker(painter, scene, rear, builder, camera, power, swing);
            painter.Canvas.Restore();
        }

        drawSneaker(painter, scene, front, builder, camera, power, -swing);

        void place(bool isMirrored)
        {
            left.Place(pose.Left, isLeft: true, FloorDepth, camera, s_eye, isMirrored);
            right.Place(pose.Right, isLeft: false, FloorDepth, camera, s_eye, isMirrored);
        }
    }

    // Lichtschein unter den Schuhen und ein Ring, der sich mit jedem Bassschlag ausbreitet.
    private static void drawFloorLight(VisualPainter painter, VisualScene scene, in RoadCamera camera, SneakerMoves.Pair pose)
    {
        const double RingSeconds = 0.55;
        painter.IsAdditive = true;
        foreach (SneakerPose shoe in (ReadOnlySpan<SneakerPose>)[pose.Left, pose.Right])
        {
            float closeness = 1f / (1f + (2.4f * shoe.Lift));
            Vector3 below = new(shoe.Across, 0f, FloorDepth - shoe.Near);
            SKPoint spot = camera.Project(below);
            painter.Ellipse(spot.X, spot.Y, 0.62f * camera.ScaleAt(below), 0.19f * camera.ScaleAt(below), Fade(SKColors.White, 0.05f * closeness));
        }

        SKPoint center = camera.Project(new Vector3(0f, 0f, FloorDepth));
        foreach (VisualHit kick in VisualSong.HitsBetween(scene.Song.Kicks, scene.Time - RingSeconds, scene.Time + 1e-4))
        {
            float age = (float)((scene.Time - kick.Time) / RingSeconds);
            float radius = 260f + (900f * EaseOut(age));
            painter.EllipseLine(center.X, center.Y, radius, radius * 0.27f, Fade(scene.Colors.Of(2), 0.5f * (1f - age) * kick.Velocity), 9f * (1f - age));
        }

        painter.IsAdditive = false;
    }

    private static void drawSneaker(VisualPainter painter, VisualScene scene, NeonSneaker sneaker, SKPathBuilder builder, in RoadCamera camera, float power, float swing)
    {
        float scale = camera.ScaleAt(sneaker.Center);
        SKRect area = sneaker.Bounds;
        area.Inflate(110f, 110f);
        using NeonTubes tubes = new();
        sneaker.AddTongue(builder, swing);
        using (SKPath tongue = builder.Detach())
        {
            sneaker.AddBody(builder);
            using SKPath body = builder.Detach();
            tubes.AddPath(SKColors.White, power * 0.8f, 0.013f * scale, path => path.AddPath(tongue));
            tubes.Draw(painter, area);
            painter.Shape(body, Fade(Mix(scene.Colors.Dark, SKColors.Black, 0.4f), 0.52f));
        }

        tubes.AddPath(SKColors.White, power * 0.7f, 0.011f * scale, sneaker.AddDetails);
        tubes.AddPath(SKColors.White, power, 0.019f * scale, sneaker.AddEdges);
        tubes.AddPath(SKColors.White, power, 0.022f * scale, sneaker.AddContour);
        tubes.Draw(painter, area);
    }
}
