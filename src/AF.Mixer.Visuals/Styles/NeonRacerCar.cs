using System.Numerics;
using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Der Wagen des Stils „Neon-Racer“: ein flacher Sportwagen aus Leuchtlinien, von schräg hinten rechts gesehen. Maße in
/// Metern, Mitte zwischen den Rädern auf der Straße, Bug in Fahrtrichtung.
/// </summary>
internal static class NeonRacerCar
{
    /// <summary>Vorderes Ende.</summary>
    public const float Nose = 2.45f;

    private const float RearAxle = -1.38f;
    private const float FrontAxle = 1.42f;
    private const float WheelRadius = 0.40f;
    private const float WheelHeight = 0.39f;

    private static readonly SKColor s_dark = new(5, 4, 12, 246);

    // Linien der rechten Seite; die linke ist gespiegelt.
    private static readonly Vector3[] s_shoulder = [new(0.90f, 0.80f, -2.30f), new(1.03f, 0.91f, -1.75f), new(1.05f, 0.90f, -1.25f), new(0.93f, 0.74f, -0.35f), new(0.94f, 0.70f, 0.55f), new(1.02f, 0.76f, 1.35f), new(0.90f, 0.60f, 2.00f), new(0.52f, 0.44f, 2.42f)];
    private static readonly Vector3[] s_roofEdge = [new(0.66f, 0.74f, 1.05f), new(0.55f, 0.99f, 0.50f), new(0.49f, 1.12f, -0.02f), new(0.46f, 1.12f, -0.50f), new(0.40f, 1.02f, -1.15f), new(0.42f, 0.90f, -1.80f), new(0.50f, 0.82f, -2.28f)];
    private static readonly Vector3[] s_window = [new(0.71f, 0.76f, 0.78f), new(0.60f, 0.96f, 0.38f), new(0.55f, 1.06f, -0.02f), new(0.52f, 1.05f, -0.45f), new(0.62f, 0.86f, -0.92f), new(0.80f, 0.77f, -0.55f), new(0.82f, 0.74f, 0.20f), new(0.71f, 0.76f, 0.78f)];
    private static readonly Vector3[] s_waist = [new(1.03f, 0.62f, -0.88f), new(0.95f, 0.50f, -0.35f), new(0.97f, 0.44f, 0.35f), new(1.02f, 0.50f, 0.92f)];
    private static readonly Vector3[] s_sill = [new(1.04f, 0.20f, -0.90f), new(1.00f, 0.17f, 0f), new(1.03f, 0.20f, 0.94f)];
    private static readonly Vector3[] s_stripe = [new(1.045f, 0.29f, -0.84f), new(1.01f, 0.27f, 0f), new(1.035f, 0.29f, 0.88f)];
    private static readonly Vector3[] s_intake = [new(1.03f, 0.68f, -0.90f), new(0.96f, 0.60f, -0.30f), new(1.00f, 0.42f, -0.62f), new(1.04f, 0.42f, -0.90f), new(1.03f, 0.68f, -0.90f)];
    private static readonly Vector3[] s_lamp = [new(0.96f, 0.76f, -2.30f), new(0.30f, 0.70f, -2.42f), new(0.42f, 0.60f, -2.42f), new(0.95f, 0.62f, -2.33f), new(0.96f, 0.76f, -2.30f)];
    private static readonly Vector3[] s_diffuser = [new(1.00f, 0.50f, -2.28f), new(0.94f, 0.22f, -2.24f), new(0.62f, 0.16f, -2.38f), new(0.50f, 0.36f, -2.42f), new(0f, 0.36f, -2.44f)];
    private static readonly Vector3[] s_fender = [new(1.04f, 0.52f, -2.18f), new(1.05f, 0.24f, -2.05f), new(1.05f, 0.24f, -1.90f)];
    private static readonly Vector3[] s_vent = [new(0.62f, 0.93f, -1.05f), new(0.88f, 0.90f, -1.30f), new(0.80f, 0.90f, -1.55f), new(0.60f, 0.92f, -1.40f), new(0.62f, 0.93f, -1.05f)];
    private static readonly Vector3[] s_body = [new(0.90f, 0.82f, -2.34f), new(1.05f, 0.92f, -1.60f), new(0.94f, 0.72f, 0.40f), new(1.02f, 0.77f, 1.35f), new(0.52f, 0.44f, 2.44f), new(1.05f, 0.18f, -0.90f), new(1.03f, 0.18f, 1.95f), new(0.94f, 0.16f, -2.34f), new(1.05f, 0.24f, -2.05f)];

    /// <summary>Legt den Wagen als Röhren an und füllt seine dunkle Karosserie.</summary>
    /// <param name="painter">Ziel der Karosserie.</param>
    /// <param name="tubes">Ziel der Röhren.</param>
    /// <param name="camera">Kamera.</param>
    /// <param name="scene">Inhalt des Bildes.</param>
    /// <param name="place">Ort auf der Straße.</param>
    /// <param name="wheelTurn">Drehung der Räder im Bogenmaß.</param>
    /// <param name="isMirrored">True: das Spiegelbild auf nasser Straße (nur Linien).</param>
    public static void Add(VisualPainter painter, NeonTubes tubes, RoadCamera camera, VisualScene scene, Vector3 place, float wheelTurn, bool isMirrored)
    {
        VisualColors colors = scene.Colors;
        SoundFrame sound = scene.Sound;
        float dim = isMirrored ? 0.34f : 1f;
        float body = (0.62f + (0.45f * sound.Middle) + (0.25f * scene.Kick)) * dim;
        float detail = (0.45f + (0.7f * sound.High) + (0.2f * scene.Snare)) * dim;
        float lamp = (0.85f + (0.95f * scene.Kick)) * dim;
        SKColor pink = colors.Of(0);
        SKColor cyan = colors.Of(1);
        SKColor orange = colors.Of(2);
        SKColor violet = colors.Of(3);
        Vector3 at(Vector3 point) => new(place.X + point.X, (isMirrored ? -1f : 1f) * (place.Y + point.Y), place.Z + point.Z);
        void curve(SKPathBuilder path, Vector3[] line, float side = 1f, bool isAngular = false)
        {
            Span<Vector3> points = stackalloc Vector3[line.Length];
            for (int point = 0; point < line.Length; point++)
            {
                points[point] = at(line[point] with { X = line[point].X * side });
            }

            if (isAngular)
            {
                camera.Lines(path, points);
            }
            else
            {
                camera.Curve(path, points);
            }
        }

        // Reifen der linken Seite schauen hinten unter dem Wagen hervor.
        tubes.AddPath(violet, detail, 4f, path => addWheel(path, camera, at, -0.98f, RearAxle, WheelRadius, isTread: true));
        if (!isMirrored)
        {
            tubes.Draw(painter, NeonRacerStyle.Everything);
            foreach (float axle in (ReadOnlySpan<float>)[FrontAxle, RearAxle])
            {
                // Reifen: innen und außen je eine Scheibe, dazwischen der Umriss der Karosserie.
                painter.Shape(path => addWheel(path, camera, at, 0.80f, axle, WheelRadius, isTread: false), s_dark);
                painter.Shape(path => addWheel(path, camera, at, 1.05f, axle, WheelRadius, isTread: false), s_dark);
            }

            fill(painter, camera, at, s_body);
            fill(painter, camera, at, s_roofEdge);
        }

        // Räder: orange glühende Felgen, deren Speichen sich drehen.
        foreach (float axle in (ReadOnlySpan<float>)[FrontAxle, RearAxle])
        {
            tubes.AddPath(violet, detail, 4f, path =>
            {
                addWheel(path, camera, at, 1.05f, axle, WheelRadius, isTread: false);
                addWheel(path, camera, at, 0.80f, axle, WheelRadius, isTread: true);
            });
            tubes.AddPath(orange, lamp, 6f, path => addWheel(path, camera, at, 1.06f, axle, WheelRadius * 0.76f, isTread: false));
            tubes.AddPath(orange, 0.7f * lamp, 4f, path =>
            {
                for (int spoke = 0; spoke < 5; spoke++)
                {
                    (float sine, float cosine) = MathF.SinCos(wheelTurn + (spoke * MathF.Tau / 5f));
                    camera.Line(path, at(new Vector3(1.03f, WheelHeight + (sine * 0.07f), axle + (cosine * 0.07f))), at(new Vector3(1.06f, WheelHeight + (sine * 0.29f), axle + (cosine * 0.29f))));
                }
            });
        }

        // Karosserie: Schultern, Dach, Radläufe, Scheiben.
        tubes.AddPath(cyan, body, 7f, path =>
        {
            curve(path, s_shoulder);
            curve(path, s_shoulder, -1f);
            addArch(path, camera, at, RearAxle);
            addArch(path, camera, at, FrontAxle);
            curve(path, s_fender);
            camera.Curve(path, [at(new Vector3(-0.90f, 0.80f, -2.30f)), at(new Vector3(-0.42f, 0.85f, -2.38f)), at(new Vector3(0f, 0.80f, -2.40f)), at(new Vector3(0.42f, 0.85f, -2.38f)), at(new Vector3(0.90f, 0.80f, -2.30f))]);
        });
        tubes.AddPath(pink, body, 6f, path =>
        {
            curve(path, s_roofEdge);
            curve(path, s_roofEdge, -1f);
            curve(path, s_waist);
            curve(path, s_sill);
        });
        tubes.AddPath(violet, detail, 4.5f, path =>
        {
            curve(path, s_window);
            curve(path, s_vent);
            curve(path, s_vent, -1f);
            curve(path, s_intake, isAngular: true);
            camera.Line(path, at(new Vector3(0.49f, 1.12f, -0.02f)), at(new Vector3(-0.49f, 1.12f, -0.02f)));
            camera.Line(path, at(new Vector3(0.46f, 1.12f, -0.50f)), at(new Vector3(-0.46f, 1.12f, -0.50f)));
        });

        // Lamellen der Heckscheibe, eine je Frequenzbereich.
        tubes.AddPath(cyan, detail, 3.5f, path =>
        {
            for (int louver = 0; louver < 6; louver++)
            {
                float back = -0.68f - (louver * 0.20f);
                float height = 1.09f - (louver * 0.042f);
                float half = 0.40f - (louver * 0.008f);
                camera.Line(path, at(new Vector3(-half, height, back)), at(new Vector3(half, height, back)));
            }
        });

        // Heck: Leuchten, Diffusor, Auspuff.
        tubes.AddPath(cyan, 0.8f * body, 5f, path =>
        {
            curve(path, s_diffuser, isAngular: true);
            curve(path, s_diffuser, -1f, isAngular: true);
        });
        tubes.AddPath(violet, detail, 4f, path =>
        {
            for (int fin = -2; fin <= 2; fin++)
            {
                camera.Line(path, at(new Vector3(fin * 0.17f, 0.34f, -2.42f)), at(new Vector3(fin * 0.19f, 0.16f, -2.36f)));
            }

            camera.Line(path, at(new Vector3(-0.62f, 0.16f, -2.38f)), at(new Vector3(0.62f, 0.16f, -2.38f)));
        });
        tubes.AddPath(pink, lamp, 8f, path =>
        {
            curve(path, s_lamp, isAngular: true);
            curve(path, s_lamp, -1f, isAngular: true);
        });
        tubes.AddPath(orange, lamp, 7f, path =>
        {
            foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                camera.Line(path, at(new Vector3(side * 0.88f, 0.69f, -2.34f)), at(new Vector3(side * 0.44f, 0.655f, -2.43f)));
            }
        });
        tubes.AddPath(pink, 0.8f * lamp, 3.5f, path => camera.Line(path, at(new Vector3(-0.30f, 0.70f, -2.42f)), at(new Vector3(0.30f, 0.70f, -2.42f))));
        tubes.AddPath(orange, lamp, 5f, path =>
        {
            foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                addRound(path, camera, at, side * 0.17f, 0.47f, -2.45f, 0.075f);
            }
        });

        // Goldener Streifen an der Flanke: ein Pegel, der nach vorn wächst.
        tubes.AddPath(orange, (0.7f + (0.8f * sound.Bass)) * dim, 7f, path => curve(path, s_stripe));
    }

    /// <summary>Orte der Rücklichter für die Lichtspuren.</summary>
    public static ReadOnlySpan<Vector3> Lamps => s_lampPlaces;

    private static readonly Vector3[] s_lampPlaces = [new(-0.92f, 0.70f, -2.34f), new(-0.45f, 0.66f, -2.42f), new(0.45f, 0.66f, -2.42f), new(0.92f, 0.70f, -2.34f)];

    /// <summary>Zeichnet Lichter der Stadt, die über Schulter und Dach gleiten.</summary>
    public static void DrawReflections(VisualPainter painter, RoadCamera camera, VisualScene scene, Vector3 place)
    {
        const int LightCount = 7;
        for (int light = 0; light < LightCount; light++)
        {
            Vector3[] line = light % 2 == 0 ? s_shoulder : s_roofEdge;
            float side = light % 4 < 2 ? 1f : -1f;
            double run = (scene.Time * 1.7) + (light / (double)LightCount);
            float start = 1f - (float)(run - Math.Floor(run));
            for (int step = 0; step < 6; step++)
            {
                float share = start - (step * 0.03f);
                if (light % 2 == 1)
                {
                    share = 1f - share;
                }

                if (share is <= 0f or >= 0.999f)
                {
                    continue;
                }

                float along = share * (line.Length - 1);
                int part = (int)along;
                Vector3 point = Vector3.Lerp(line[part], line[part + 1], along - part);
                SKPoint spot = camera.Project(place + (point with { X = point.X * side }));
                painter.Glow(spot.X, spot.Y, 26f - (step * 3f), VisualPainter.Mix(scene.Colors.Of(light), SKColors.White, 0.5f), 0.55f * (1f - (step / 6f)));
            }
        }
    }

    private static void addWheel(SKPathBuilder path, RoadCamera camera, Func<Vector3, Vector3> at, float across, float axle, float radius, bool isTread)
    {
        const int StepCount = 32;
        Span<Vector3> ring = stackalloc Vector3[StepCount + 1];
        for (int step = 0; step <= StepCount; step++)
        {
            // Vom inneren Rand des Reifens ist nur die hintere Hälfte zu sehen.
            float angle = isTread ? (MathF.PI * 0.5f) + (step * MathF.PI / StepCount) : step * MathF.Tau / StepCount;
            ring[step] = at(new Vector3(across, WheelHeight + (MathF.Sin(angle) * radius), axle + (MathF.Cos(angle) * radius)));
        }

        camera.Lines(path, ring);
    }

    private static void addArch(SKPathBuilder path, RoadCamera camera, Func<Vector3, Vector3> at, float axle)
    {
        const int StepCount = 24;
        Span<Vector3> arch = stackalloc Vector3[StepCount + 1];
        for (int step = 0; step <= StepCount; step++)
        {
            float angle = (step * MathF.PI * 1.16f / StepCount) - (MathF.PI * 0.08f);
            arch[step] = at(new Vector3(1.055f, WheelHeight + (MathF.Sin(angle) * 0.485f), axle + (MathF.Cos(angle) * 0.485f)));
        }

        camera.Lines(path, arch);
    }

    private static void addRound(SKPathBuilder path, RoadCamera camera, Func<Vector3, Vector3> at, float across, float height, float back, float radius)
    {
        const int StepCount = 16;
        Span<Vector3> ring = stackalloc Vector3[StepCount + 1];
        for (int step = 0; step <= StepCount; step++)
        {
            (float sine, float cosine) = MathF.SinCos(step * MathF.Tau / StepCount);
            ring[step] = at(new Vector3(across + (cosine * radius), height + (sine * radius), back));
        }

        camera.Lines(path, ring);
    }

    // Umriss aller Punkte beider Seiten als dunkle Fläche, damit die Stadt nicht durch den Wagen scheint.
    private static void fill(VisualPainter painter, RoadCamera camera, Func<Vector3, Vector3> at, Vector3[] line)
    {
        SKPoint[] points = new SKPoint[line.Length * 2];
        for (int point = 0; point < line.Length; point++)
        {
            points[point * 2] = camera.Project(at(line[point]));
            points[(point * 2) + 1] = camera.Project(at(line[point] with { X = -line[point].X }));
        }

        Array.Sort(points, (first, second) => first.X != second.X ? first.X.CompareTo(second.X) : first.Y.CompareTo(second.Y));
        SKPoint[] outline = new SKPoint[(points.Length * 2) + 2];
        int count = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            int floor = count + 1;
            for (int point = 0; point < points.Length; point++)
            {
                SKPoint own = points[pass == 0 ? point : points.Length - 1 - point];
                while (count > floor && turn(outline[count - 2], outline[count - 1], own) <= 0f)
                {
                    count--;
                }

                outline[count++] = own;
            }

            count--;
        }

        painter.Polygon(outline.AsSpan(0, count), s_dark);

        static float turn(SKPoint first, SKPoint second, SKPoint third)
            => ((second.X - first.X) * (third.Y - first.Y)) - ((second.Y - first.Y) * (third.X - first.X));
    }
}
