using System.Numerics;
using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Programme der Fernsehwand. Alle zeichnen in ein Bild von 400 × 300 Punkten; die Fernseher rechnen es auf ihre Größe um.
/// </summary>
internal static class TelevisionPrograms
{
    /// <summary>Breite eines Programms.</summary>
    public const float PictureWidth = 400f;

    /// <summary>Höhe eines Programms.</summary>
    public const float PictureHeight = 300f;

    /// <summary>Anzahl der Programme.</summary>
    public const int Count = 7;

    /// <summary>Zeichnet ein Programm.</summary>
    /// <param name="painter">Zeichner.</param>
    /// <param name="scene">Bildinhalt.</param>
    /// <param name="program">Nummer des Programms.</param>
    /// <param name="part">Spur, zu der der Fernseher gehört.</param>
    public static void Draw(VisualPainter painter, VisualScene scene, int program, int part)
    {
        switch (program)
        {
            case 0 or 3:
                drawNotes(painter, scene, part);
                break;
            case 1:
                drawScope(painter, scene, part);
                break;
            case 2:
                drawTunnel(painter, scene, part);
                break;
            case 4:
                drawBars(painter, scene, part);
                break;
            case 5:
                DrawSunset(painter, scene, new SKRect(0f, 0f, PictureWidth, PictureHeight));
                break;
            default:
                drawBurst(painter, scene, part);
                break;
        }
    }

    /// <summary>Sonnenuntergang der 80er über einem laufenden Gitter; die Sonne pumpt mit dem Bass.</summary>
    public static void DrawSunset(VisualPainter painter, VisualScene scene, SKRect area)
    {
        VisualColors colors = scene.Colors;
        float unit = area.Height / 300f;
        float horizon = area.Top + (area.Height * 0.62f);
        float radius = (82f + (14f * scene.Kick)) * unit;
        SKPoint sun = new(area.MidX, horizon - (34f * unit));
        painter.Gradient(area.Left, area.Top, area.Width, horizon - area.Top, Mix(colors.Dark, colors.Of(3), 0.25f), Mix(colors.Of(3), colors.Of(0), 0.45f), colors.Of(0));
        painter.Shape(path => path.AddCircle(sun.X, sun.Y, radius), new SKPoint(0f, sun.Y - radius), new SKPoint(0f, sun.Y + radius), colors.Of(2), colors.Of(2), colors.Of(0));

        // Schlitze in der Sonne wandern langsam nach unten.
        SKColor slit = Mix(colors.Of(3), colors.Of(0), 0.75f);
        float shift = (float)(scene.Beat * 0.25 % 1.0);
        for (int stripe = 0; stripe < 6; stripe++)
        {
            float place = (stripe + shift) / 6f;
            painter.Rectangle(area.Left, sun.Y + (radius * place), area.Width, (1f + (9f * place)) * unit, Fade(slit, 0.9f));
        }

        painter.Rectangle(area.Left, horizon, area.Width, area.Bottom - horizon, Mix(colors.Dark, colors.Of(3), 0.18f));
        SKColor wire = Mix(colors.Of(1), SKColors.White, 0.25f);
        for (int ray = -9; ray <= 9; ray++)
        {
            painter.Line(area.MidX + (ray * 16f * unit), horizon, area.MidX + (ray * 78f * unit), area.Bottom, Fade(wire, 0.75f), 1.8f * unit);
        }

        float travel = (float)(scene.Beat % 1.0);
        for (int row = 0; row < 8; row++)
        {
            float nearness = (row + travel) / 8f;
            float top = horizon + ((area.Bottom - horizon) * nearness * nearness);
            painter.Line(area.Left, top, area.Right, top, Fade(wire, 0.2f + (0.7f * nearness)), (1f + (1.6f * nearness)) * unit);
        }

        painter.Line(area.Left, horizon, area.Right, horizon, Mix(colors.Of(1), SKColors.White, 0.5f), 3f * unit);
    }

    /// <summary>Ringe, die auf jedem Schlag aus der Mitte kommen.</summary>
    public static void DrawRings(VisualPainter painter, VisualScene scene, SKPoint center, float reach, int cornerCount, int firstColor)
    {
        const int RingCount = 9;
        float travel = (float)(scene.Beat % 1.0);
        long beat = (long)Math.Floor(scene.Beat);
        for (int ring = RingCount - 1; ring >= 0; ring--)
        {
            float share = (ring + travel) / RingCount;
            float radius = reach * share * share * 1.25f;
            int color = (int)((((ring - beat) % 5) + 5) % 5) + firstColor;
            float turn = (float)(scene.Beat * 0.06) + (ring * 0.12f);
            float thickness = reach * (0.006f + (0.035f * share)) * (1f + (0.5f * scene.Kick));
            painter.Outline(path =>
            {
                for (int corner = 0; corner <= cornerCount; corner++)
                {
                    (float sine, float cosine) = MathF.SinCos(turn + (corner * MathF.Tau / cornerCount));
                    if (corner == 0)
                    {
                        path.MoveTo(center.X + (cosine * radius), center.Y + (sine * radius));
                    }
                    else
                    {
                        path.LineTo(center.X + (cosine * radius), center.Y + (sine * radius));
                    }
                }

                path.Close();
            }, Fade(scene.Colors.Of(color), MathF.Min(1f, share * 4f)), thickness);
        }
    }

    /// <summary>Wellenform als leuchtende Linie.</summary>
    public static void DrawWave(VisualPainter painter, VisualScene scene, SKRect area, SKColor color, float thickness)
    {
        Span<SKPoint> points = stackalloc SKPoint[SoundFrame.WaveCount];
        for (int point = 0; point < points.Length; point++)
        {
            float share = point / (points.Length - 1f);

            // An den Rändern ruhig, in der Mitte volle Auslenkung.
            float swing = scene.Sound.Wave[point] * MathF.Min(1f, 5f * MathF.Min(share, 1f - share));
            points[point] = new SKPoint(area.Left + (area.Width * share), area.MidY + (area.Height * 0.48f * swing));
        }

        painter.Polyline(points, Fade(color, 0.16f), thickness * 5f);
        painter.Polyline(points, Fade(color, 0.35f), thickness * 2.4f);
        painter.Polyline(points, Mix(color, SKColors.White, 0.55f), thickness);
    }

    // Notenrolle der Spur: Die Noten laufen von rechts auf die Abspiellinie zu und blitzen dort auf.
    private static void drawNotes(VisualPainter painter, VisualScene scene, int part)
    {
        const float PlayLine = 120f;
        const float PixelsPerSecond = 112f;
        const int RowCount = 24;
        SKColor color = scene.Colors.Of(part);
        painter.Gradient(0f, 0f, PictureWidth, PictureHeight, Mix(scene.Colors.Dark, color, 0.30f), Mix(scene.Colors.Dark, color, 0.10f));
        for (int row = 0; row < 12; row++)
        {
            painter.Rectangle(0f, row * 25f, PictureWidth, 1f, Fade(color, 0.16f));
        }

        for (double beat = Math.Ceiling(scene.Beat - 1.5); beat < scene.Beat + 6.0; beat++)
        {
            float left = PlayLine + ((float)(scene.Song.TimeAt(Math.Max(0.0, beat)) - scene.Time) * PixelsPerSecond);
            painter.Rectangle(left, 0f, 1.5f, PictureHeight, Fade(color, 0.22f));
        }

        float flash = 0f;
        foreach (VisualNote note in scene.Song.NotesAround(scene.Time, 1.2, 2.7))
        {
            if (note.Part != part)
            {
                continue;
            }

            float left = PlayLine + ((float)(note.Time - scene.Time) * PixelsPerSecond);
            float width = MathF.Max(7f, ((float)note.Length * PixelsPerSecond) - 3f);
            float top = PictureHeight - 20f - (note.Pitch % RowCount * 11.3f);
            bool isSounding = scene.Time >= note.Time && scene.Time < note.End;
            SKColor body = isSounding ? Mix(color, SKColors.White, 0.75f) : scene.Time >= note.End ? Mix(color, scene.Colors.Dark, 0.5f) : color;
            if (isSounding)
            {
                flash = 1f;
                painter.Glow(PlayLine, top, 62f, color, 0.9f * (float)Math.Exp(-(scene.Time - note.Time) / 0.35));
            }

            painter.RoundRectangle(left, top - 6f, width, 12f, 5f, body);
        }

        painter.Rectangle(PlayLine - 1.5f, 0f, 3f, PictureHeight, Mix(color, SKColors.White, 0.35f + (0.5f * flash)));
    }

    private static void drawScope(VisualPainter painter, VisualScene scene, int part)
    {
        SKColor color = scene.Colors.Of(part + 1);
        painter.Rectangle(0f, 0f, PictureWidth, PictureHeight, Mix(scene.Colors.Dark, color, 0.14f));
        for (int line = 1; line < 8; line++)
        {
            painter.Rectangle(line * 50f, 0f, 1.2f, PictureHeight, Fade(color, 0.22f));
            painter.Rectangle(0f, line * 37.5f, PictureWidth, 1.2f, Fade(color, 0.22f));
        }

        DrawWave(painter, scene, new SKRect(0f, 30f, PictureWidth, PictureHeight - 30f), color, 5f);
    }

    private static void drawTunnel(VisualPainter painter, VisualScene scene, int part)
    {
        painter.Rectangle(0f, 0f, PictureWidth, PictureHeight, Mix(scene.Colors.Dark, scene.Colors.Of(part), 0.16f));
        DrawRings(painter, scene, new SKPoint(200f, 150f), 250f, 3 + (part % 4), part);
    }

    private static void drawBars(VisualPainter painter, VisualScene scene, int part)
    {
        const int BarCount = 14;
        const int StepCount = 13;
        painter.Rectangle(0f, 0f, PictureWidth, PictureHeight, Mix(scene.Colors.Dark, scene.Colors.Of(part), 0.10f));
        for (int bar = 0; bar < BarCount; bar++)
        {
            int litCount = (int)MathF.Round(scene.Sound.Bands[bar * 4] * StepCount);
            for (int step = 0; step < StepCount; step++)
            {
                SKColor color = scene.Colors.Of(step < 7 ? 4 : step < 10 ? 2 : 0);
                painter.Rectangle(13f + (bar * 27f), 272f - (step * 21f), 22f, 15f, step < litCount ? color : Fade(color, 0.10f));
            }
        }
    }

    // Strahlenkranz, der sich dreht und auf der Snare aufreißt.
    private static void drawBurst(VisualPainter painter, VisualScene scene, int part)
    {
        const int RayCount = 16;
        SKColor first = scene.Colors.Of(part);
        SKColor second = scene.Colors.Of(part + 2);
        painter.Rectangle(0f, 0f, PictureWidth, PictureHeight, Mix(scene.Colors.Dark, second, 0.55f));
        float turn = (float)(scene.Beat * 0.10 % Math.Tau);
        SKPoint center = new(200f, 150f);
        painter.Shape(path =>
        {
            for (int ray = 0; ray < RayCount; ray++)
            {
                float angle = turn + (ray * MathF.Tau / RayCount);
                path.MoveTo(center);
                path.LineTo(center.X + (MathF.Cos(angle) * 300f), center.Y + (MathF.Sin(angle) * 300f));
                path.LineTo(center.X + (MathF.Cos(angle + (MathF.PI / RayCount)) * 300f), center.Y + (MathF.Sin(angle + (MathF.PI / RayCount)) * 300f));
                path.Close();
            }
        }, first);
        float pulse = scene.Song.PartCount > 0 ? scene.Song.PartPulse(part, scene.Time, 0.18) : scene.Sound.Level;
        painter.Disc(center.X, center.Y, 52f + (46f * pulse) + (16f * scene.Snare), Mix(second, SKColors.White, 0.2f));
        painter.Disc(center.X, center.Y, 34f + (40f * pulse), scene.Colors.Dark);
        painter.Disc(center.X, center.Y, 16f + (34f * pulse), Mix(first, SKColors.White, 0.6f * pulse));
    }
}
