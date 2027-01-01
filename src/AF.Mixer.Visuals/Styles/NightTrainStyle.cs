using System.Numerics;
using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Nachtzug: Ein U-Bahn-Zug aus Neon-Umrissen fährt durch eine Station. Jeder Wagen gehört einer Spur, in seinen
/// Fenstern leuchten ihre Noten, unter ihnen steht der Songtitel als Graffiti. Alles spiegelt sich im nassen Bahnsteig, die Neonröhren
/// an der Decke zeigen das Spektrum.
/// </summary>
public sealed class NightTrainStyle : VisualStyle
{
    private const double BeatsPerCar = 8.0;
    private const float Gap = 0.7f;
    private const float Spacing = SubwayCar.Length + Gap;
    private const float RoofHeight = SubwayCar.RoofHeight;
    private const float EyeDistance = 5.0f;
    private const float Ceiling = 4.9f;
    private const float NearestAcross = -4.5f;
    private const float FarthestAcross = 84f;
    private const float PlatformEdge = -0.35f;

    private static readonly SKRect Everything = new(0f, 0f, Width, Height);

    /// <inheritdoc />
    public override string Identifier => "nighttrain";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#05050d", "#1d1b3d", "#ff3b8d", "#ffc92b", "#23d9ff", "#8d4dff", "#4dff88");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        Vector3 eye = new(0f, 1.62f + (0.025f * scene.Kick), -EyeDistance);
        (float sine, float cosine) = MathF.SinCos(0.47f + (0.02f * Sine(scene.Time * 0.21)));
        RoadCamera camera = new(eye, new Vector3(sine, 0.015f, cosine), Vector3.UnitY, new SKPoint(960f, 520f), 1_010f);
        List<Car> cars = visibleCars(scene);

        painter.Rectangle(0f, 0f, Width, Height, scene.Colors.Dark);
        drawStation(painter, scene, camera);
        drawTrain(painter, scene, camera, cars);
        drawPlatform(painter, scene, camera, cars);
        drawSparks(painter, scene, camera, cars);
        drawPillars(painter, scene, camera);
        drawHaze(painter, scene, camera);
    }

    // Die Wagen, die gerade zu sehen sind, von hinten nach vorn. Zu jedem geraden Doppeltakt steht einer mitten im Bild.
    private static List<Car> visibleCars(VisualScene scene)
    {
        double ride = scene.Beat / BeatsPerCar;
        int partCount = Math.Max(1, scene.Song.PartCount);
        List<Car> cars = [];
        for (long number = (long)Math.Floor(ride) + 5; number >= (long)Math.Floor(ride) - 2; number--)
        {
            float left = (float)((number - ride) * Spacing) - 5.5f;
            if (left < FarthestAcross && left + SubwayCar.Length > NearestAcross)
            {
                int part = (int)(((number % partCount) + partCount) % partCount);
                cars.Add(new Car(left, part, (int)(((number % 1_000) + 1_000) % 1_000)));
            }
        }

        return cars;
    }

    // Tunnelwand mit Spektrum hinter dem Zug, Decke mit laufenden Neonröhren.
    private static void drawStation(VisualPainter painter, VisualScene scene, RoadCamera camera)
    {
        const int BarCount = 84;
        VisualColors colors = scene.Colors;
        Vector3[] wall = [new(NearestAcross, -1f, 4f), new(NearestAcross, Ceiling, 4f), new(220f, Ceiling, 4f), new(220f, -1f, 4f)];
        painter.Shape(path => camera.Face(path, wall), Mix(colors.Dark, colors.Middle, 0.65f));
        Vector3[] roof = [new(-7f, Ceiling, 4f), new(-7f, Ceiling, -9f), new(220f, Ceiling, -9f), new(220f, Ceiling, 4f)];
        painter.Shape(path => camera.Face(path, roof), Mix(colors.Dark, colors.Middle, 0.30f));
        painter.IsAdditive = true;
        SKPoint distance = camera.Project(new Vector3(200f, 1.5f, 0f));
        painter.Glow(distance.X, distance.Y, 460f + (160f * scene.Kick), colors.Of(3), 0.45f + (0.35f * scene.Sound.Bass));
        painter.IsAdditive = false;

        // Querträger geben der Decke Tiefe.
        painter.Outline(path =>
        {
            for (int beam = 0; beam < 16; beam++)
            {
                camera.Line(path, new Vector3(-3f + (beam * 5f), Ceiling, 4f), new Vector3(-3f + (beam * 5f), Ceiling, -9f));
            }
        }, Mix(colors.Dark, colors.Middle, 0.8f), 5f);
        using NeonTubes tubes = new();

        // Spektrum aus Neonröhren über dem Dach: in Wellen von tief nach hoch und zurück.
        for (int bar = BarCount - 1; bar >= 0; bar--)
        {
            float across = NearestAcross + 1f + (bar * 0.46f);
            int place = bar % 56;
            float loudness = scene.Sound.Bands[place < 28 ? place * 2 : (55 - place) * 2];
            Vector3 low = new(across, RoofHeight - 0.5f, 0.9f);
            tubes.AddPath(colors.Of(bar / 14), 0.45f + (0.65f * loudness), Math.Clamp(0.07f * camera.ScaleAt(low), 1.2f, 13f), path => camera.Line(path, low, new Vector3(across, RoofHeight - 0.05f + ((Ceiling - RoofHeight - 0.15f) * loudness), 0.9f)));
        }

        for (int lane = 0; lane < 3; lane++)
        {
            float depth = lane switch { 0 => 0.6f, 1 => -2.4f, _ => -5.2f };
            for (int tube = 15; tube >= 0; tube--)
            {
                float start = -4.2f + (tube * 5f);
                float loudness = scene.Sound.Bands[2 + (((tube * 3) + (lane * 11)) % 54)];
                Vector3 middle = new(start + 2f, Ceiling - 0.1f, depth);
                float thickness = Math.Clamp(0.085f * camera.ScaleAt(middle), 1.2f, 16f);
                tubes.AddPath(colors.Of(tube + lane), 0.30f + (1.0f * loudness), thickness, path => camera.Line(path, new Vector3(start, Ceiling - 0.1f, depth), new Vector3(start + 3.9f, Ceiling - 0.1f, depth)));
            }
        }

        tubes.Draw(painter, new SKRect(0f, 0f, Width, 620f));
    }

    private static void drawTrain(VisualPainter painter, VisualScene scene, RoadCamera camera, List<Car> cars)
    {
        foreach (Car car in cars)
        {
            drawGangway(painter, scene, camera, car);
            painter.Shape(path => SubwayCar.AddBody(path, camera, car.Left, NearestAcross), Mix(scene.Colors.Dark, SKColors.Black, 0.35f));
            SubwayCar.DrawLettering(painter, scene, camera, car.Left, NearestAcross, car.Number, isMirrored: false);
        }

        using NeonTubes tubes = new();
        addCars(tubes, scene, camera, cars, isMirrored: false);
        tubes.Draw(painter, Everything);
    }

    private static void addCars(NeonTubes tubes, VisualScene scene, RoadCamera camera, List<Car> cars, bool isMirrored)
    {
        Span<float> lights = stackalloc float[SubwayCar.WindowCount];
        foreach (Car car in cars)
        {
            lights.Clear();
            measureWindows(scene, car.Part, lights);
            SubwayCar.Add(tubes, scene, camera, car.Left, NearestAcross, car.Number, scene.Colors.Of(car.Part), lights, isMirrored);
        }
    }

    // Dunkle Lücke zwischen zwei Wagen mit einem Licht darin.
    private static void drawGangway(VisualPainter painter, VisualScene scene, RoadCamera camera, Car car)
    {
        float left = car.Left + SubwayCar.Length - 0.1f;
        if (left < NearestAcross)
        {
            return;
        }

        Vector3[] opening = [new(left, -0.2f, 0.35f), new(left, RoofHeight - 0.25f, 0.35f), new(left + Gap + 0.3f, RoofHeight - 0.25f, 0.35f), new(left + Gap + 0.3f, -0.2f, 0.35f)];
        painter.Shape(path => camera.Face(path, opening), Mix(scene.Colors.Dark, SKColors.Black, 0.5f));
        SKPoint lamp = camera.Project(new Vector3(left + (Gap * 0.6f), 2.5f, 0.3f));
        painter.IsAdditive = true;
        painter.Glow(lamp.X, lamp.Y, 0.55f * camera.ScaleAt(new Vector3(left, 2.5f, 0.3f)), scene.Colors.Of(0), 0.4f + (0.5f * scene.Kick));
        painter.IsAdditive = false;
    }

    // Fenster leuchten mit den Noten ihrer Spur auf und klingen mit ihnen aus.
    private static void measureWindows(VisualScene scene, int part, Span<float> lights)
    {
        const double FadeSeconds = 0.30;
        if (scene.Song.PartCount == 0)
        {
            // Songs nur aus Aufnahmen: Die Fenster zeigen das Spektrum.
            for (int window = 0; window < lights.Length; window++)
            {
                lights[window] = MathF.Min(1f, 1.3f * scene.Sound.Bands[2 + (window * 5)]);
            }

            return;
        }

        foreach (VisualNote note in scene.Song.NotesAround(scene.Time, FadeSeconds, 1e-4))
        {
            if (note.Part != part || scene.Time < note.Time || scene.Time > note.End + FadeSeconds)
            {
                continue;
            }

            float ringing = scene.Time < note.End
                ? 0.55f + (0.45f * (float)Math.Exp(-(scene.Time - note.Time) / 0.14))
                : 0.55f * (float)(1.0 - ((scene.Time - note.End) / FadeSeconds));
            int window = note.Pitch % lights.Length;
            lights[window] = MathF.Max(lights[window], ringing * (0.55f + (0.45f * note.Velocity)));
        }
    }

    // Nasser Bahnsteig: Spiegelbild des Zugs, Lichtflecken der Fenster und die Kante als Leuchtstreifen.
    private static void drawPlatform(VisualPainter painter, VisualScene scene, RoadCamera camera, List<Car> cars)
    {
        VisualColors colors = scene.Colors;
        Vector3[] floor = [new(-7f, 0f, PlatformEdge), new(220f, 0f, PlatformEdge), new(220f, 0f, -9f), new(-1f, 0f, -9f), new(-7f, 0f, -4f)];
        using SKPathBuilder builder = new();
        camera.Face(builder, floor);
        using SKPath surface = builder.Detach();
        painter.Shape(surface, Mix(colors.Dark, colors.Middle, 0.25f));
        painter.Canvas.Save();
        painter.Canvas.ClipPath(surface, SKClipOperation.Intersect, true);
        SKRect lower = new(0f, 480f, Width, Height);
        painter.IsAdditive = true;
        painter.Blurred(9f, lower, () =>
        {
            painter.IsAdditive = false;
            foreach (Car car in cars)
            {
                SubwayCar.DrawLettering(painter, scene, camera, car.Left, NearestAcross, car.Number, isMirrored: true);
            }
        });
        painter.IsAdditive = false;
        using (NeonTubes mirror = new())
        {
            addCars(mirror, scene, camera, cars, isMirrored: true);
            mirror.DrawReflection(painter, lower, 8f, 0.95f);
        }

        // Nach unten hin verliert sich das Spiegelbild.
        painter.IsAdditive = false;
        painter.Gradient(0f, 560f, Width, Height - 560f, Fade(colors.Dark, 0.22f), Fade(colors.Dark, 0.55f), Fade(colors.Dark, 0.88f));
        painter.IsAdditive = true;
        painter.Blurred(20f, lower, () => drawWindowLight(painter, scene, camera, cars));

        // Fugen der Platten.
        painter.Outline(path =>
        {
            for (int joint = 0; joint < 40; joint++)
            {
                camera.Line(path, new Vector3(-5f + (joint * 1.6f), 0f, PlatformEdge), new Vector3(-5f + (joint * 1.6f), 0f, -9f));
            }

            for (int row = 1; row < 6; row++)
            {
                camera.Line(path, new Vector3(-6f, 0f, -0.2f - (row * 1.35f)), new Vector3(160f, 0f, -0.2f - (row * 1.35f)));
            }
        }, Fade(colors.Of(3), 0.13f), 2f);
        painter.IsAdditive = false;
        painter.Canvas.Restore();

        // Leuchtstreifen an der Kante, er blinkt auf dem Schlag.
        Vector3[] strip = [new(-7f, 0.01f, PlatformEdge), new(220f, 0.01f, PlatformEdge), new(220f, 0.01f, PlatformEdge - 0.16f), new(-7f, 0.01f, PlatformEdge - 0.16f)];
        float power = 0.55f + (0.45f * scene.Kick);
        painter.IsAdditive = true;
        painter.Blurred(14f, lower, () => painter.Shape(path => camera.Face(path, strip), Fade(colors.Of(1), 0.85f * power)));
        painter.IsAdditive = false;
        painter.Shape(path => camera.Face(path, strip), Mix(Mix(colors.Of(1), SKColors.Black, 0.35f), Mix(colors.Of(1), SKColors.White, 0.4f), power));
    }

    // Licht, das aus den Fenstern auf den Bahnsteig fällt.
    private static void drawWindowLight(VisualPainter painter, VisualScene scene, RoadCamera camera, List<Car> cars)
    {
        Span<float> lights = stackalloc float[SubwayCar.WindowCount];
        foreach (Car car in cars)
        {
            lights.Clear();
            measureWindows(scene, car.Part, lights);
            SKColor color = scene.Colors.Of(car.Part);
            for (int window = 0; window < SubwayCar.WindowCount; window++)
            {
                float across = car.Left + SubwayCar.WindowLeft(window) + (SubwayCar.WindowWidth / 2f);
                if (lights[window] < 0.03f || across < NearestAcross)
                {
                    continue;
                }

                Vector3[] patch = [new(across - 0.5f, 0f, -0.7f), new(across + 0.5f, 0f, -0.7f), new(across + 0.9f, 0f, -3.8f), new(across - 0.9f, 0f, -3.8f)];
                SKPoint near = camera.Project(new Vector3(across, 0f, -3.8f));
                SKPoint far = camera.Project(new Vector3(across, 0f, -0.7f));
                painter.Shape(path => camera.Face(path, patch), far, near, Fade(color, 0.40f * lights[window]), Fade(color, 0f));
            }
        }
    }

    // Die Snare schlägt Funken aus der Stromschiene; sie fahren mit dem Zug.
    private static void drawSparks(VisualPainter painter, VisualScene scene, RoadCamera camera, List<Car> cars)
    {
        const double SparkSeconds = 0.5;
        const int SparkCount = 26;
        ReadOnlySpan<VisualHit> snares = VisualSong.HitsBetween(scene.Song.Snares, scene.Time - SparkSeconds, scene.Time + 1e-4);
        painter.IsAdditive = true;
        foreach (VisualHit snare in snares)
        {
            float age = (float)(scene.Time - snare.Time);
            float rest = 1f - (age / (float)SparkSeconds);
            int seed = (int)Math.Round(snare.Time * 100.0);
            foreach (Car car in cars)
            {
                Vector3 wheel = new(car.Left + (seed % 2 == 0 ? 2.4f : SubwayCar.Length - 2.4f), 0.05f, -0.1f);
                if (wheel.X < NearestAcross || wheel.X > 40f)
                {
                    continue;
                }

                SKPoint center = camera.Project(wheel);
                float scale = camera.ScaleAt(wheel);
                painter.Glow(center.X, center.Y, scale * 1.6f, scene.Colors.Of(1), 0.75f * rest * rest * snare.Velocity);
                painter.Outline(path =>
                {
                    for (int spark = 0; spark < SparkCount; spark++)
                    {
                        Vector3 speed = new(1f + (7f * Noise(seed, spark)), 1.2f + (4.6f * Noise(seed, spark + 40)), -0.4f - (2.4f * Noise(seed, spark + 80)));
                        camera.Line(path, at(speed, age), at(speed, age + 0.035f));
                    }
                }, Fade(Mix(scene.Colors.Of(1), SKColors.White, 0.5f), rest * (0.5f + (0.5f * snare.Velocity))), Math.Clamp(scale * 0.022f, 1.2f, 5f));

                Vector3 at(Vector3 speed, float time)
                {
                    float height = wheel.Y + (speed.Y * time) - (6f * time * time);
                    return new Vector3(wheel.X + (speed.X * time), MathF.Abs(height), wheel.Z + (speed.Z * time));
                }
            }
        }

        painter.IsAdditive = false;
    }

    // Säulen auf dem Bahnsteig vor dem Zug, mit Neonbändern und Spiegelbild.
    private static void drawPillars(VisualPainter painter, VisualScene scene, RoadCamera camera)
    {
        const float Half = 0.2f;
        const float Depth = -1.05f;
        using NeonTubes tubes = new();
        for (int pillar = 7; pillar >= 0; pillar--)
        {
            float across = 8.7f + (pillar * 9f);
            Vector3[] front = [new(across - Half, 0f, Depth - Half), new(across - Half, Ceiling, Depth - Half), new(across + Half, Ceiling, Depth - Half), new(across + Half, 0f, Depth - Half)];
            Vector3[] side = [new(across - Half, 0f, Depth - Half), new(across - Half, Ceiling, Depth - Half), new(across - Half, Ceiling, Depth + Half), new(across - Half, 0f, Depth + Half)];
            SKColor body = Mix(scene.Colors.Dark, scene.Colors.Middle, 0.75f);
            painter.Shape(path => camera.Face(path, side), body);
            painter.Shape(path => camera.Face(path, front), Mix(body, SKColors.Black, 0.45f));
            float loudness = scene.Sound.Bands[4 + (pillar * 7)];
            float thickness = Math.Clamp(0.05f * camera.ScaleAt(new Vector3(across, 2f, Depth)), 1.2f, 12f);
            SKColor color = scene.Colors.Of(pillar + 2);
            tubes.AddPath(color, 0.50f + (0.85f * loudness) + (0.25f * scene.Kick), thickness, path =>
            {
                for (int band = 0; band < 3; band++)
                {
                    float height = 1.1f + (band * 0.28f);
                    camera.Line(path, new Vector3(across - Half, height, Depth + Half), new Vector3(across - Half, height, Depth - Half));
                    camera.Line(path, new Vector3(across - Half, height, Depth - Half), new Vector3(across + Half, height, Depth - Half));
                }
            });
            tubes.AddPath(color, 0.35f + (0.3f * loudness), thickness * 0.7f, path =>
            {
                camera.Line(path, new Vector3(across - Half, 0f, Depth - Half), new Vector3(across - Half, Ceiling, Depth - Half));
            });

            // Spiegelbild der Kante auf dem Boden.
            painter.IsAdditive = true;
            painter.Outline(path =>
            {
                camera.Line(path, new Vector3(across - Half, 0f, Depth - Half), new Vector3(across - Half, -Ceiling, Depth - Half));
            }, Fade(color, 0.16f + (0.2f * loudness)), thickness * 2.2f);
            painter.IsAdditive = false;
        }

        tubes.Draw(painter, Everything);
    }

    // Lichtschein der Röhren in der feuchten Luft und dunkle Ränder.
    private static void drawHaze(VisualPainter painter, VisualScene scene, RoadCamera camera)
    {
        painter.IsAdditive = true;
        SKPoint distance = camera.Project(new Vector3(60f, 2f, -1f));
        painter.Glow(distance.X, distance.Y, 520f, scene.Colors.Of(0), 0.16f + (0.22f * scene.Kick));
        painter.Glow(260f, 120f, 560f, scene.Colors.Of(2), 0.08f + (0.10f * scene.Sound.Middle));
        painter.IsAdditive = false;
    }

    /// <summary>Ein Wagen im Bild.</summary>
    /// <param name="Left">Vorderes Ende in Metern entlang des Bahnsteigs.</param>
    /// <param name="Part">Spur, der er gehört.</param>
    /// <param name="Number">Nummer des Wagens.</param>
    private readonly record struct Car(float Left, int Part, int Number);
}
