using System.Numerics;
using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// U-Bahn-Wagen aus Neon-Umrissen: Kasten, Fenster und Fahrgäste. Unter den Fenstern steht der Songtitel als buntes
/// Graffiti; es entsteht einmal je Titel und Farbfolge und fährt danach als fertiges Bild mit.
/// </summary>
internal static class SubwayCar
{
    /// <summary>Länge des Wagens in Metern.</summary>
    public const float Length = 16f;

    /// <summary>Höhe des Dachs über dem Bahnsteig in Metern.</summary>
    public const float RoofHeight = 3.35f;

    /// <summary>Anzahl der Fenster.</summary>
    public const int WindowCount = 10;

    /// <summary>Breite eines Fensters in Metern.</summary>
    public const float WindowWidth = 1.08f;

    private const float WindowTop = 0.45f;
    private const float WindowHeight = 0.84f;
    private const float LetteringTop = 1.40f;
    private const float Bottom = RoofHeight - 0.03f;
    private const float PixelsPerMeter = 128f;

    private static readonly TitlePictures s_letterings = new(9, createLettering);

    /// <summary>Linke Kante eines Fensters in Metern ab Wagenanfang.</summary>
    public static float WindowLeft(int window) => 0.66f + (window * 1.52f);

    /// <summary>Dunkle Seitenwand: verdeckt, was hinter dem Wagen liegt.</summary>
    public static void AddBody(SKPathBuilder path, RoadCamera camera, float left, float nearest)
    {
        float start = MathF.Max(left, nearest);
        float end = left + Length;
        camera.Face(path, [new(start, 0f, 0f), new(start, RoofHeight, 0f), new(end, RoofHeight, 0f), new(end, 0f, 0f)]);
    }

    /// <summary>Nimmt alle Röhren des Wagens auf.</summary>
    /// <param name="tubes">Ziel.</param>
    /// <param name="scene">Bildinhalt.</param>
    /// <param name="camera">Kamera.</param>
    /// <param name="left">Anfang des Wagens entlang des Bahnsteigs.</param>
    /// <param name="nearest">Was links davon liegt, ist nicht im Bild.</param>
    /// <param name="number">Nummer des Wagens, bestimmt Farben und Fahrgäste.</param>
    /// <param name="color">Farbe der Spur.</param>
    /// <param name="lights">Helligkeit der Fenster.</param>
    /// <param name="isMirrored">True: Spiegelbild im Bahnsteig, ohne feine Linien.</param>
    public static void Add(NeonTubes tubes, VisualScene scene, RoadCamera camera, float left, float nearest, int number, SKColor color, ReadOnlySpan<float> lights, bool isMirrored)
    {
        float direction = isMirrored ? -1f : 1f;
        SKMatrix place = camera.PlaneMatrix(new Vector3(left, RoofHeight * direction, 0f), Vector3.UnitX, new Vector3(0f, -direction, 0f));
        addBody(tubes, scene, camera, left, nearest, color, direction);
        for (int window = 0; window < WindowCount; window++)
        {
            float windowLeft = WindowLeft(window);
            if (left + windowLeft < nearest)
            {
                continue;
            }

            addWindow(tubes, scene, camera, place, left, window, (number * 131) + window, color, lights[window], isMirrored);
        }

    }

    /// <summary>Zeichnet den Schriftzug auf die Seitenwand.</summary>
    /// <param name="painter">Zeichner.</param>
    /// <param name="scene">Bildinhalt.</param>
    /// <param name="camera">Kamera.</param>
    /// <param name="left">Anfang des Wagens entlang des Bahnsteigs.</param>
    /// <param name="nearest">Was links davon liegt, ist nicht im Bild.</param>
    /// <param name="number">Nummer des Wagens, bestimmt die Farbfolge.</param>
    /// <param name="isMirrored">True: Spiegelbild im Bahnsteig.</param>
    public static void DrawLettering(VisualPainter painter, VisualScene scene, RoadCamera camera, float left, float nearest, int number, bool isMirrored)
    {
        const float Unit = 1f / PixelsPerMeter;
        const int TurnCount = 3;
        float direction = isMirrored ? -1f : 1f;
        SKImage picture = s_letterings.For(scene.Title, turned(scene.Colors, number % TurnCount));
        SKRect area = new(0f, 0f, picture.Width, picture.Height);

        // Was hinter der Kamera liegt, lässt sich nicht abbilden: Dieser Teil des Bildes entfällt.
        float hidden = Math.Clamp(nearest - left, 0f, Length) * PixelsPerMeter;
        painter.Canvas.Save();
        painter.Canvas.Concat(camera.PlaneMatrix(new Vector3(left, RoofHeight * direction, 0f), new Vector3(Unit, 0f, 0f), new Vector3(0f, -Unit * direction, 0f)));
        painter.Canvas.ClipRect(new SKRect(hidden, 0f, area.Right, area.Bottom));
        painter.Picture(picture, area);
        painter.Canvas.Restore();
    }

    private static VisualColors turned(VisualColors colors, int turn) => colors with { Colors = [.. Enumerable.Range(turn, 5).Select(colors.Of)] };

    private static void addBody(NeonTubes tubes, VisualScene scene, RoadCamera camera, float left, float nearest, SKColor color, float direction)
    {
        const int PartCount = 4;
        const float Bevel = 0.28f;

        // In Abschnitten, damit die Röhren zur Ferne hin dünner werden.
        for (int part = 0; part < PartCount; part++)
        {
            float start = MathF.Max(nearest, left + (Length * part / PartCount));
            float end = left + (Length * (part + 1) / PartCount);
            if (end <= nearest)
            {
                continue;
            }

            bool isFirst = part == 0 && left > nearest;
            bool isLast = part == PartCount - 1;
            float scale = camera.ScaleAt(new Vector3((start + end) / 2f, 1.5f, 0f));
            tubes.AddPath(color, 0.85f + (0.35f * scene.Kick), Math.Clamp(0.045f * scale, 1.2f, 14f), path =>
            {
                camera.Line(path, at(start + (isFirst ? Bevel : 0f), RoofHeight), at(end - (isLast ? Bevel : 0f), RoofHeight));
                camera.Line(path, at(start, 0.04f), at(end, 0.04f));
                if (isFirst)
                {
                    camera.Line(path, at(start + Bevel, RoofHeight), at(start, RoofHeight - Bevel));
                    camera.Line(path, at(start, RoofHeight - Bevel), at(start, 0.04f));
                }

                if (isLast)
                {
                    camera.Line(path, at(end - Bevel, RoofHeight), at(end, RoofHeight - Bevel));
                    camera.Line(path, at(end, RoofHeight - Bevel), at(end, 0.04f));
                }
            });
            tubes.AddPath(scene.Colors.Of(1), 0.45f, Math.Clamp(0.022f * scale, 1f, 7f), path => camera.Line(path, at(start + (isFirst ? 0.1f : 0f), RoofHeight - 0.24f), at(end - (isLast ? 0.1f : 0f), RoofHeight - 0.24f)));
        }

        Vector3 at(float across, float height) => new(across, height * direction, 0f);
    }

    private static void addWindow(NeonTubes tubes, VisualScene scene, RoadCamera camera, SKMatrix place, float left, int window, int seed, SKColor color, float light, bool isMirrored)
    {
        float windowLeft = WindowLeft(window);
        float scale = camera.ScaleAt(new Vector3(left + windowLeft, 2.5f, 0f));
        SKRect glass = new(windowLeft, WindowTop, windowLeft + WindowWidth, WindowTop + WindowHeight);
        tubes.AddPath(Mix(color, SKColors.White, 0.35f * light), 0.30f + (1.15f * light), Math.Clamp((0.028f + (0.020f * light)) * scale, 1f, 13f), path =>
        {
            using SKPathBuilder flat = new();
            flat.AddRoundRect(new SKRoundRect(glass, 0.13f, 0.13f));
            using SKPath frame = flat.Detach();
            addMoved(path, frame, place);
        });
        if (window is 0 or WindowCount - 1)
        {
            // Schiebetür: Rahmen bis zum Boden und der Spalt zwischen den Flügeln.
            tubes.AddPath(color, 0.75f, Math.Clamp(0.030f * scale, 1f, 10f), path =>
            {
                using SKPathBuilder flat = new();
                flat.MoveTo(windowLeft - 0.17f, Bottom);
                flat.LineTo(windowLeft - 0.17f, 0.30f);
                flat.LineTo(windowLeft + WindowWidth + 0.17f, 0.30f);
                flat.LineTo(windowLeft + WindowWidth + 0.17f, Bottom);
                flat.MoveTo(windowLeft + (WindowWidth / 2f), WindowTop + WindowHeight + 0.10f);
                flat.LineTo(windowLeft + (WindowWidth / 2f), Bottom);
                using SKPath door = flat.Detach();
                addMoved(path, door, place);
            });
        }

        if (isMirrored || Noise(seed, 1) > 0.66f)
        {
            return;
        }

        // Fahrgast: Kopf, Schultern und mancher mit Kopfhörern oder Mütze; er nickt auf dem Schlag.
        float nod = MathF.Abs((float)Math.Sin((scene.Beat + (0.5 * Math.Round(Noise(seed, 2)))) * Math.PI));
        float middle = windowLeft + (WindowWidth * (0.34f + (0.32f * Noise(seed, 3))));
        float head = WindowTop + 0.34f - (0.07f * nod * (0.4f + (0.6f * scene.Sound.Level)));
        float tilt = 0.025f * nod;
        const float Floor = WindowTop + WindowHeight - 0.03f;
        float thickness = Math.Clamp(0.017f * scale, 0.9f, 6f);
        tubes.AddPath(Mix(color, SKColors.White, 0.55f), 0.45f + (0.55f * light), thickness, path =>
        {
            using SKPathBuilder flat = new();
            flat.AddOval(new SKRect(middle + tilt - 0.115f, head - 0.145f, middle + tilt + 0.115f, head + 0.145f));
            flat.MoveTo(middle - 0.27f, Floor);
            flat.CubicTo(middle - 0.27f, head + 0.20f, middle - 0.16f, head + 0.20f, middle, head + 0.20f);
            flat.CubicTo(middle + 0.16f, head + 0.20f, middle + 0.27f, head + 0.20f, middle + 0.27f, Floor);
            using SKPath figure = flat.Detach();
            addMoved(path, figure, place);
        });
        float kind = Noise(seed, 5);
        if (kind is > 0.5f and < 0.72f)
        {
            return;
        }

        tubes.AddPath(scene.Colors.Of(seed), 0.9f, thickness * 1.3f, path =>
        {
            using SKPathBuilder flat = new();
            if (kind <= 0.5f)
            {
                flat.AddArc(new SKRect(middle + tilt - 0.16f, head - 0.20f, middle + tilt + 0.16f, head + 0.16f), 180f, 180f);
                flat.AddRoundRect(new SKRoundRect(new SKRect(middle + tilt - 0.185f, head - 0.05f, middle + tilt - 0.125f, head + 0.09f), 0.03f, 0.03f));
                flat.AddRoundRect(new SKRoundRect(new SKRect(middle + tilt + 0.125f, head - 0.05f, middle + tilt + 0.185f, head + 0.09f), 0.03f, 0.03f));
            }
            else
            {
                flat.AddArc(new SKRect(middle + tilt - 0.125f, head - 0.17f, middle + tilt + 0.125f, head + 0.05f), 180f, 180f);
                flat.MoveTo(middle + tilt - 0.125f, head - 0.06f);
                flat.LineTo(middle + tilt + 0.25f, head - 0.06f);
            }

            using SKPath extra = flat.Detach();
            addMoved(path, extra, place);
        });
    }

    private static void addMoved(SKPathBuilder path, SKPath flat, SKMatrix place)
    {
        using SKPath moved = new();
        flat.Transform(place, moved);
        path.AddPath(moved);
    }

    private static SKImage createLettering(string title, VisualColors colors)
    {
        const float Margin = 2.1f * PixelsPerMeter;
        const float Top = LetteringTop * PixelsPerMeter;
        float width = Length * PixelsPerMeter;
        float bottom = Bottom * PixelsPerMeter;
        using SKSurface surface = SKSurface.Create(new SKImageInfo((int)width, (int)(RoofHeight * PixelsPerMeter), SKColorType.Bgra8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        using GraffitiLettering lettering = new(title, maximumLines: 1);

        // Kurze Titel stehen mehrmals da, jedes Mal in anderen Farben.
        float room = width - (2f * Margin);
        int count = Math.Clamp((int)(room / ((bottom - Top) * lettering.Ratio * 0.88f)), 1, 3);
        for (int piece = 0; piece < count; piece++)
        {
            float left = Margin + (room * piece / count);
            lettering.Draw(surface.Canvas, new SKRect(left + 12f, Top, left + (room / count) - 12f, bottom), turned(colors, piece * 2));
        }

        return surface.Snapshot();
    }
}
