using System.Numerics;
using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Achterbahn: Eine Fahrt vorn im ersten Wagen durch die Nacht, auf einer Bahn aus Neonröhren. Die Strecke ist der Song
/// (<see cref="CoasterTrack"/>). Jeder Bassschlag ist ein Tor, jede Note ein Licht über den Schienen, das der Wagen genau
/// auf ihrem Ton erreicht. Unten liegt ein Rummelplatz, am Horizont zeigt die Stadt das Spektrum.
/// </summary>
public sealed class CoasterStyle : VisualStyle
{
    private const double ViewSeconds = 6.5;
    private const double NoteSeconds = 2.8;
    private const double NoseSeconds = 0.10;
    private const float Gauge = 1.05f;
    private const float FocalLength = 980f;

    private static readonly SKRect Everything = new(0f, 0f, Width, Height);

    /// <inheritdoc />
    public override string Identifier => "coaster";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#040312", "#25104f", "#ff2b8f", "#14dcf4", "#ffb52e", "#9a45ff", "#3dff9a");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        CoasterTrack track = CoasterTrack.For(scene.Song);
        double time = track.WithinTrack(scene.Time);
        CoasterPoint rider = track.At(time);
        CoasterPoint ahead = track.At(time + 0.55);
        CoasterPoint soon = track.At(time + 0.18);

        // Der Blick geht der Strecke etwas voraus; der Bass rüttelt leicht am Wagen.
        Vector3 eye = rider.At(0.02f * Sine(scene.Time * 31.0) * scene.Sound.Bass, 1.75f + (0.05f * scene.Kick));
        Vector3 upward = Vector3.Normalize(rider.Up + soon.Up);
        Vector3 gaze = Vector3.Normalize(ahead.At(0f, 1.2f) - eye);
        RoadCamera camera = new(eye, Vector3.Normalize((gaze * 2f) + soon.Forward), upward, new SKPoint(960f, 500f), FocalLength + (50f * scene.Kick));

        drawSky(painter, scene, camera, eye);
        drawGround(painter, scene, camera, eye);

        // Alle Röhren teilen sich einen Schein: Weichzeichnen ist das Teuerste am Bild.
        using NeonTubes tubes = new();
        addFair(tubes, scene, track, camera, time);
        drawSigns(painter, tubes, scene, track, camera, time);
        addGates(tubes, scene, track, camera, time);
        tubes.Draw(painter, Everything);
        drawTrack(painter, scene, track, camera, time);
        drawNotes(painter, scene, track, camera, time);
        drawAirstream(painter, scene, track, camera, time);
        drawCar(painter, scene, rider);
    }

    // Himmel mit Sternen, Lichtdom und eine Stadt rundum, deren Türme das Spektrum zeigen. Kippt mit dem Wagen.
    private static void drawSky(VisualPainter painter, VisualScene scene, RoadCamera camera, Vector3 eye)
    {
        const int StarCount = 260;
        const int TowerCount = 180;
        const int HorizonSteps = 48;
        VisualColors colors = scene.Colors;
        painter.Rectangle(0f, 0f, Width, Height, Mix(colors.Dark, colors.Middle, 0.28f));
        painter.IsAdditive = true;
        painter.Blurred(70f, Everything, () =>
        {
            painter.Outline(horizon, Fade(colors.Of(3), 0.30f + (0.25f * scene.Sound.Bass)), 210f);
            painter.Outline(horizon, Fade(colors.Of(0), 0.42f + (0.35f * scene.Kick)), 70f);
        });
        for (int star = 0; star < StarCount; star++)
        {
            float up = 0.04f + (0.96f * Noise(star, 2));
            (float sine, float cosine) = MathF.SinCos(Noise(star, 1) * MathF.Tau);
            float level = MathF.Sqrt(1f - (up * up));
            Vector3 place = eye + (new Vector3(sine * level, up, cosine * level) * 900f);
            if (camera.DepthOf(place) < 50f)
            {
                continue;
            }

            SKPoint point = camera.Project(place);
            painter.Disc(point.X, point.Y, 1.1f + (2.1f * Noise(star, 3)), Fade(Mix(SKColors.White, colors.Of(star), 0.3f), 0.35f + (0.55f * Noise(star, 4))));
        }

        for (int color = 0; color < 3; color++)
        {
            int own = color;
            painter.Outline(path =>
            {
                for (int tower = own; tower < TowerCount; tower += 3)
                {
                    float loudness = scene.Sound.Bands[(int)(Noise(tower, 11) * 58f)];
                    float height = 14f + (44f * Noise(tower, 12)) + (120f * loudness * loudness);
                    (float sine, float cosine) = MathF.SinCos(tower * MathF.Tau / TowerCount);
                    Vector3 foot = new(eye.X + (sine * 620f), -10f, eye.Z + (cosine * 620f));
                    camera.Line(path, foot, foot + new Vector3(0f, height, 0f));
                }
            }, Fade(colors.Of(color switch { 0 => 1, 1 => 3, _ => 0 }), 0.42f), 11f);
        }

        painter.IsAdditive = false;

        void horizon(SKPathBuilder path)
        {
            for (int step = 0; step < HorizonSteps; step++)
            {
                camera.Line(path, around(step), around(step + 1));
            }
        }

        Vector3 around(int step)
        {
            (float sine, float cosine) = MathF.SinCos(step * MathF.Tau / HorizonSteps);
            return new Vector3(eye.X + (sine * 3_000f), 0f, eye.Z + (cosine * 3_000f));
        }
    }

    // Boden: Raster aus dünnen Linien und bunte Lichter, an denen man das Tempo sieht.
    private static void drawGround(VisualPainter painter, VisualScene scene, RoadCamera camera, Vector3 eye)
    {
        const float Mesh = 14f;
        const int Reach = 15;
        VisualColors colors = scene.Colors;
        Vector3[] floor = [new(eye.X - 2_500f, 0f, eye.Z - 2_500f), new(eye.X - 2_500f, 0f, eye.Z + 2_500f), new(eye.X + 2_500f, 0f, eye.Z + 2_500f), new(eye.X + 2_500f, 0f, eye.Z - 2_500f)];
        painter.Shape(path => camera.Face(path, floor), Fade(colors.Dark, 0.80f));
        int column = (int)MathF.Floor(eye.X / Mesh);
        int row = (int)MathF.Floor(eye.Z / Mesh);
        painter.IsAdditive = true;
        for (int zone = 0; zone < 2; zone++)
        {
            float extent = Mesh * (zone == 0 ? Reach : 7);
            int lines = zone == 0 ? Reach : 7;
            painter.Outline(path =>
            {
                for (int line = -lines; line <= lines; line++)
                {
                    float across = (column + line) * Mesh;
                    float along = (row + line) * Mesh;
                    camera.Line(path, new Vector3(across, 0f, eye.Z - extent), new Vector3(across, 0f, eye.Z + extent));
                    camera.Line(path, new Vector3(eye.X - extent, 0f, along), new Vector3(eye.X + extent, 0f, along));
                }
            }, Fade(colors.Of(3), 0.15f + (0.14f * scene.Kick)), zone == 0 ? 1.6f : 2.6f);
        }

        for (int across = -Reach; across <= Reach; across++)
        {
            for (int along = -Reach; along <= Reach; along++)
            {
                int seed = ((column + across) * 7_919) + ((row + along) * 104_729);
                if (Noise(seed, 1) > 0.55f)
                {
                    continue;
                }

                Vector3 lamp = new((column + across + Noise(seed, 2)) * Mesh, 0.5f, (row + along + Noise(seed, 3)) * Mesh);
                float depth = camera.DepthOf(lamp);
                if (depth < 2f)
                {
                    continue;
                }

                SKPoint spot = camera.Project(lamp);
                float haze = Math.Clamp(1.1f - (depth / (Mesh * Reach)), 0f, 1f);
                float loudness = scene.Sound.Bands[(int)(Noise(seed, 4) * 58f)];
                painter.Glow(spot.X, spot.Y, Math.Clamp(1_700f / depth, 6f, 130f), colors.Of((int)(Noise(seed, 5) * 5f)), haze * (0.22f + (0.75f * loudness)));
            }
        }

        painter.IsAdditive = false;
    }

    // Rummelplatz neben der Strecke: Riesenräder, Zelte und Freifalltürme.
    private static void addFair(NeonTubes tubes, VisualScene scene, CoasterTrack track, RoadCamera camera, double time)
    {
        const double Spacing = 1.25;
        const int LookAhead = 7;
        long first = (long)Math.Floor(time / Spacing);
        for (long number = first + LookAhead; number >= first; number--)
        {
            int seed = (int)(number % 1_000_003);
            double own = number * Spacing;
            CoasterPoint near = track.At(own);
            Vector3 level = Vector3.Normalize(near.Forward with { Y = 0.001f });
            Vector3 side = Vector3.Cross(Vector3.UnitY, level) * (number % 2 == 0 ? 1f : -1f);
            int kind = (int)(Noise(seed, 1) * 3f);
            float radius = kind == 0 ? 15f + (5f * Noise(seed, 2)) : 8f;
            Vector3 foot = (near.Place + (side * (radius + 17f + (16f * Noise(seed, 3))))) with { Y = 0f };
            float depth = camera.DepthOf(foot);

            // Was der Bahn an anderer Stelle im Weg stünde, wird nicht gebaut.
            if (depth < -radius || track.DistanceTo(foot, own - 9.0, own + 9.0) < radius + 7f)
            {
                continue;
            }

            float haze = Math.Clamp(1.25f - (depth / 210f), 0f, 1f);
            float thickness = Math.Clamp(230f / MathF.Max(6f, depth), 1.2f, 9f);
            switch (kind)
            {
                case 0:
                    addWheel(tubes, scene, camera, foot, Vector3.Normalize(side + (level * 0.9f)), radius, haze, thickness, seed);
                    break;
                case 1:
                    addTent(tubes, scene, camera, foot, haze, thickness, seed);
                    break;
                default:
                    addTower(tubes, scene, camera, foot, haze, thickness, seed);
                    break;
            }
        }
    }

    private static void addWheel(NeonTubes tubes, VisualScene scene, RoadCamera camera, Vector3 foot, Vector3 across, float radius, float haze, float thickness, int seed)
    {
        const int SpokeCount = 12;
        Vector3 hub = foot + new Vector3(0f, radius + 4f, 0f);
        float turn = (float)(scene.Beat * 0.10 % Math.Tau) * (seed % 2 == 0 ? 1f : -1f);
        SKColor color = scene.Colors.Of(seed % 5);
        SKColor second = scene.Colors.Of((seed % 5) + 1);
        tubes.AddPath(color, haze * (0.7f + (0.4f * scene.Kick)), thickness, path =>
        {
            ring(path, radius);
            ring(path, radius * 0.86f);
            ring(path, radius * 0.16f);
        });
        tubes.AddPath(second, haze * 0.55f, thickness * 0.6f, path =>
        {
            for (int spoke = 0; spoke < SpokeCount; spoke++)
            {
                camera.Line(path, at(spoke, radius * 0.16f), at(spoke, radius));
            }

            Vector3 stand = Vector3.Cross(across, Vector3.UnitY) * 1.5f;
            camera.Line(path, hub + stand, foot + (across * radius * 0.5f) + stand);
            camera.Line(path, hub + stand, foot - (across * radius * 0.5f) + stand);
        });

        // Gondeln leuchten mit ihrem Frequenzbereich.
        for (int cabin = 0; cabin < SpokeCount; cabin++)
        {
            float loudness = scene.Sound.Bands[2 + (cabin * 4)];
            Vector3 place = at(cabin, radius) - new Vector3(0f, 1.2f, 0f);
            if (camera.DepthOf(place) > 1f)
            {
                SKPoint spot = camera.Project(place);
                float size = 0.9f * camera.ScaleAt(place);
                tubes.AddPath(scene.Colors.Of(cabin), haze * (0.35f + (0.9f * loudness)), size, path =>
                {
                    path.MoveTo(spot);
                    path.LineTo(spot.X, spot.Y + 0.1f);
                });
            }
        }

        void ring(SKPathBuilder path, float size)
        {
            const int StepCount = 40;
            for (int step = 0; step < StepCount; step++)
            {
                camera.Line(path, on(step * MathF.Tau / StepCount, size), on((step + 1) * MathF.Tau / StepCount, size));
            }
        }

        Vector3 at(int spoke, float size) => on(turn + (spoke * MathF.Tau / SpokeCount), size);

        Vector3 on(float angle, float size)
        {
            (float sine, float cosine) = MathF.SinCos(angle);
            return hub + (across * cosine * size) + new Vector3(0f, sine * size, 0f);
        }
    }

    private static void addTent(NeonTubes tubes, VisualScene scene, RoadCamera camera, Vector3 foot, float haze, float thickness, int seed)
    {
        const int PoleCount = 10;
        const float Radius = 7.5f;
        Vector3 top = foot + new Vector3(0f, 10.5f + (1.2f * scene.Kick), 0f);
        for (int half = 0; half < 2; half++)
        {
            int own = half;
            tubes.AddPath(scene.Colors.Of((seed % 5) + (half * 2)), haze * (0.65f + (0.5f * scene.Snare)), thickness * 0.8f, path =>
            {
                for (int pole = own; pole < PoleCount; pole += 2)
                {
                    Vector3 eaves = around(pole, Radius, 4.6f);
                    camera.Line(path, top, eaves);
                    camera.Line(path, eaves, around(pole, Radius * 0.92f, 0f));
                    camera.Line(path, eaves, around(pole + 0.5f, Radius, 3.7f));
                    camera.Line(path, around(pole + 0.5f, Radius, 3.7f), around(pole + 1, Radius, 4.6f));
                }
            });
        }

        Vector3 around(float pole, float size, float height)
        {
            (float sine, float cosine) = MathF.SinCos(pole * MathF.Tau / PoleCount);
            return foot + new Vector3(sine * size, height, cosine * size);
        }
    }

    // Freifallturm: Der Ring fährt mit dem Bass hoch.
    private static void addTower(NeonTubes tubes, VisualScene scene, RoadCamera camera, Vector3 foot, float haze, float thickness, int seed)
    {
        const float Half = 1.1f;
        float height = 30f + (14f * Noise(seed, 6));
        SKColor color = scene.Colors.Of(seed % 5);
        tubes.AddPath(color, haze * 0.7f, thickness * 0.8f, path =>
        {
            for (int corner = 0; corner < 4; corner++)
            {
                camera.Line(path, foot + edge(corner, 0f), foot + edge(corner, height));
            }

            for (int floor = 0; floor < 9; floor++)
            {
                camera.Line(path, foot + edge(floor % 4, height * floor / 9f), foot + edge((floor + 1) % 4, height * (floor + 1) / 9f));
            }
        });
        float lift = height * (0.12f + (0.78f * Math.Clamp(scene.Sound.Bass, 0f, 1f)));
        tubes.AddPath(scene.Colors.Of((seed % 5) + 2), haze * 1.1f, thickness * 1.5f, path =>
        {
            for (int corner = 0; corner < 4; corner++)
            {
                camera.Line(path, foot + (edge(corner, 0f) * 2.6f) + new Vector3(0f, lift, 0f), foot + (edge(corner + 1, 0f) * 2.6f) + new Vector3(0f, lift, 0f));
            }
        });

        static Vector3 edge(int corner, float up) => new((corner % 4) is 0 or 3 ? -Half : Half, up, (corner % 4) is 0 or 1 ? -Half : Half);
    }

    // Der Songtitel als Leuchtschild über der Bahn.
    private static void drawSigns(VisualPainter painter, NeonTubes tubes, VisualScene scene, CoasterTrack track, RoadCamera camera, double time)
    {
        foreach (double sign in track.Signs)
        {
            if (sign > time && sign < time + ViewSeconds + 1.5)
            {
                drawSign(painter, tubes, scene, camera, track.At(sign), (float)(sign - time));
            }
        }
    }

    private static void drawSign(VisualPainter painter, NeonTubes tubes, VisualScene scene, RoadCamera camera, CoasterPoint place, float wait)
    {
        const float LetterSize = 100f;
        const float LargestHeight = 6.5f;
        const float LargestWidth = 40f;
        string title = string.IsNullOrWhiteSpace(scene.Title) ? "AF.MIXER" : scene.Title.Trim().ToUpperInvariant();
        using SKPathBuilder builder = new();
        float width = 0f;
        TextElementEnumerator characters = StringInfo.GetTextElementEnumerator(title);
        while (characters.MoveNext())
        {
            string character = characters.GetTextElement();
            using SKFont font = new(VisualFonts.For(character, VisualFonts.Of("neon")), LetterSize);
            using SKPath letter = font.GetTextPath(character, new SKPoint(width, 0f));
            builder.AddPath(letter);
            width += font.MeasureText(character);
        }

        if (width <= 0f)
        {
            return;
        }

        // Das Schild steht senkrecht quer zur Fahrt, seine Unterkante hoch genug für die Durchfahrt.
        float scale = MathF.Min(LargestHeight / 74f, LargestWidth / width);
        float half = width * scale / 2f;
        float height = 74f * scale;
        Vector3 level = Vector3.Normalize(place.Forward with { Y = 0f });
        Vector3 across = Vector3.Cross(Vector3.UnitY, level);
        Vector3 middle = place.Place + new Vector3(0f, 6.6f, 0f);
        Vector3 left = middle - (across * half);
        if (camera.DepthOf(left) < 1f || camera.DepthOf(middle + (across * half)) < 1f)
        {
            return;
        }

        using SKPath flat = builder.Detach();
        using SKPath text = new();
        flat.Transform(camera.PlaneMatrix(left, across * scale, new Vector3(0f, -scale, 0f)), text);
        float light = Math.Clamp(1.25f - (wait / ((float)ViewSeconds + 1.5f)), 0f, 1f);
        float flicker = wait > 6.4f && Noise((int)(scene.Time * 14.0), 5) < 0.4f ? 0.3f : 1f;
        float power = light * flicker * (0.85f + (0.35f * scene.Kick));
        float zoom = camera.ScaleAt(middle);
        SKColor color = scene.Colors.Of(0);
        float softness = MathF.Max(3f, zoom * 0.5f);
        SKRect area = text.Bounds;
        area.Inflate(softness * 3f, softness * 3f);
        if (!area.IntersectsWith(Everything))
        {
            return;
        }

        area.Intersect(Everything);
        painter.IsAdditive = true;
        painter.Blurred(softness, area, () => painter.Shape(text, Fade(color, 0.85f * power)));
        painter.Blurred(MathF.Max(1.5f, zoom * 0.12f), area, () => painter.Shape(text, Fade(color, 0.85f * power)));
        painter.IsAdditive = false;
        painter.Shape(text, Fade(Mix(color, SKColors.White, 0.62f), Math.Min(1f, power)));

        // Rahmen auf zwei Masten.
        tubes.AddPath(scene.Colors.Of(1), power, Math.Clamp(zoom * 0.17f, 1.5f, 14f), path =>
        {
            float wide = half + 1.6f;
            Vector3 lowLeft = middle - (across * wide) - new Vector3(0f, 1.3f, 0f);
            Vector3 lowRight = middle + (across * wide) - new Vector3(0f, 1.3f, 0f);
            Vector3 up = new(0f, height + 2.6f, 0f);
            camera.Line(path, lowLeft, lowLeft + up);
            camera.Line(path, lowLeft + up, lowRight + up);
            camera.Line(path, lowRight + up, lowRight);
            camera.Line(path, lowRight, lowLeft);
            camera.Line(path, lowLeft, lowLeft with { Y = 0f });
            camera.Line(path, lowRight, lowRight with { Y = 0f });
        });
    }

    // Schienen, Schwellen und Stützen. Die Schienen sind flache Bänder im Raum: nah dick, fern dünn, ohne Stufen.
    private static void drawTrack(VisualPainter painter, VisualScene scene, CoasterTrack track, RoadCamera camera, double time)
    {
        const int PartCount = 120;
        CoasterPoint[] points = new CoasterPoint[PartCount + 1];
        for (int part = 0; part <= PartCount; part++)
        {
            float share = part / (float)PartCount;
            points[part] = track.At(time - 0.06 + (ViewSeconds * share * (0.35f + (0.65f * share))));
        }

        VisualColors colors = scene.Colors;
        float pulse = 0.75f + (0.35f * scene.Sound.Bass) + (0.3f * scene.Kick);

        // Stützen bis zum Boden, alle halbe Sekunde eine.
        painter.IsAdditive = true;
        painter.Outline(path =>
        {
            for (long support = (long)Math.Floor(time * 2.0) + 1; support < (time + ViewSeconds) * 2.0; support++)
            {
                CoasterPoint point = track.At(support / 2.0);
                if (point.Up.Y > 0.5f)
                {
                    Vector3 head = point.At(0f, -0.7f);
                    camera.Line(path, head, new Vector3(head.X, 0f, head.Z) + (point.Right * 2.4f));
                    camera.Line(path, head, new Vector3(head.X, 0f, head.Z) - (point.Right * 2.4f));
                }
            }
        }, Fade(colors.Of(3), 0.42f), 3f);
        painter.IsAdditive = false;

        // Schwellen: acht je Schlag wären zu dicht, vier geben ein ruhiges Gleis im Takt.
        double beat = scene.Song.BeatAt(time);
        for (int band = 0; band < 3; band++)
        {
            double from = beat + (band switch { 0 => 0.0, 1 => 1.0, _ => 4.0 });
            double until = beat + (band switch { 0 => 1.0, 1 => 4.0, _ => 13.0 });
            painter.Outline(path =>
            {
                for (long tie = (long)Math.Ceiling(from * 4.0); tie < until * 4.0; tie++)
                {
                    CoasterPoint point = track.At(scene.Song.TimeAt(tie / 4.0));
                    camera.Line(path, point.At(-Gauge, 0f), point.At(0f, -0.55f));
                    camera.Line(path, point.At(Gauge, 0f), point.At(0f, -0.55f));
                    camera.Line(path, point.At(-Gauge, 0f), point.At(Gauge, 0f));
                }
            }, Fade(Mix(colors.Of(3), SKColors.White, 0.15f), band switch { 0 => 0.75f, 1 => 0.6f, _ => 0.42f }), band switch { 0 => 9f, 1 => 4f, _ => 1.8f });
        }

        (float Across, float Height, float Half, int Color, float Strength)[] rails = [(0f, -0.55f, 0.13f, 3, 0.55f), (-Gauge, 0f, 0.075f, 0, 1f), (Gauge, 0f, 0.075f, 1, 1f)];
        painter.IsAdditive = true;
        painter.Blurred(20f, Everything, () => drawRails(3.6f, 0.42f));
        painter.Blurred(6f, Everything, () => drawRails(1.9f, 0.70f));
        painter.IsAdditive = false;
        foreach ((float across, float height, float half, int colorIndex, float strength) in rails)
        {
            SKColor color = colors.Of(colorIndex);
            painter.Shape(path => rail(path, across, height, half), Mix(SKColors.Black, color, Math.Min(1f, 0.55f + (0.45f * pulse * strength))));
            painter.Shape(path => rail(path, across, height, half * 0.42f), Mix(color, SKColors.White, 0.75f * strength));
        }

        void drawRails(float widening, float opacity)
        {
            foreach ((float across, float height, float half, int colorIndex, float strength) in rails)
            {
                painter.Shape(path => rail(path, across, height, half * widening), Fade(colors.Of(colorIndex), opacity * pulse * strength));
            }
        }

        void rail(SKPathBuilder path, float across, float height, float reach)
        {
            Span<Vector3> corners = stackalloc Vector3[4];
            for (int part = 0; part < PartCount; part++)
            {
                corners[0] = points[part].At(across - reach, height);
                corners[1] = points[part].At(across + reach, height);
                corners[2] = points[part + 1].At(across + reach, height);
                corners[3] = points[part + 1].At(across - reach, height);
                camera.Face(path, corners);
            }
        }
    }

    // Tore: Jeder Bassschlag wird genau auf dem Schlag durchfahren.
    private static void addGates(NeonTubes tubes, VisualScene scene, CoasterTrack track, RoadCamera camera, double time)
    {
        VisualSong song = scene.Song;
        double until = time + ViewSeconds;
        if (song.Kicks.Length > 0)
        {
            ReadOnlySpan<VisualHit> kicks = VisualSong.HitsBetween(song.Kicks, time, until);
            for (int kick = kicks.Length - 1; kick >= 0; kick--)
            {
                addGate(kicks[kick].Time, kicks[kick].Velocity);
            }

            return;
        }

        // Songs nur aus Aufnahmen: ein Tor je Schlag des Takts.
        for (double beat = Math.Floor(song.BeatAt(until)); beat >= song.BeatAt(time); beat--)
        {
            addGate(song.TimeAt(beat), 0.8f);
        }

        void addGate(double own, float velocity)
        {
            const int StepCount = 56;
            const float Radius = 3.7f;
            float wait = (float)(own - time);
            CoasterPoint point = track.At(own + NoseSeconds);
            float depth = MathF.Max(1.5f, camera.DepthOf(point.At(0f, 1.6f)));
            float light = Math.Clamp(1.15f - (wait / (float)ViewSeconds), 0f, 1f) * (0.45f + (0.55f * velocity));
            int color = (int)((long)Math.Round(song.BeatAt(own)) % 5);
            tubes.AddPath(scene.Colors.Of(color), light, Math.Clamp(150f / depth, 1.6f, 22f), path =>
            {
                for (int step = 0; step < StepCount; step++)
                {
                    camera.Line(path, around(step), around(step + 1));
                }
            });

            // Offener Ring: Unten bleibt das Gleis frei.
            Vector3 around(int step)
            {
                (float sine, float cosine) = MathF.SinCos(((step * 2f / StepCount) - 1f) * MathF.PI * 0.80f);
                return point.At(sine * Radius, 1.5f + (cosine * Radius));
            }
        }
    }

    // Noten schweben als Lichter über den Schienen: tiefe links, hohe rechts, lange als Streifen.
    private static void drawNotes(VisualPainter painter, VisualScene scene, CoasterTrack track, RoadCamera camera, double time)
    {
        const double FlashSeconds = 0.30;
        ReadOnlySpan<VisualNote> notes = scene.Song.NotesStarting(time, time + NoteSeconds);

        // Viele Noten zugleich leuchten einzeln schwächer, sonst verschwimmt alles zu Weiß.
        float share = 1f / MathF.Sqrt(MathF.Max(1f, notes.Length / 14f));
        for (int index = notes.Length - 1; index >= 0; index--)
        {
            VisualNote note = notes[index];
            float wait = (float)(note.Time - time);
            float across = acrossOf(scene, note);
            CoasterPoint point = track.At(note.Time + NoseSeconds);
            Vector3 place = point.At(across, 0.55f);
            if (camera.DepthOf(place) < 0.8f)
            {
                continue;
            }

            float light = Math.Clamp(1.1f - (wait / (float)NoteSeconds), 0f, 1f) * (0.5f + (0.5f * note.Velocity));
            float scale = MathF.Min(260f, camera.ScaleAt(place));
            SKColor color = scene.Colors.Of(note.Part);
            SKPoint spot = camera.Project(place);
            double tail = Math.Min(note.Length, 0.6);
            painter.Outline(path =>
            {
                const int StepCount = 4;
                for (int step = 0; step < StepCount; step++)
                {
                    camera.Line(path, track.At(note.Time + NoseSeconds + (tail * step / StepCount)).At(across, 0.55f), track.At(note.Time + NoseSeconds + (tail * (step + 1) / StepCount)).At(across, 0.55f));
                }
            }, Fade(color, 0.50f * light), 0.12f * scale);
            painter.IsAdditive = true;
            painter.Glow(spot.X, spot.Y, 0.75f * scale, color, 0.65f * light * light * share);
            painter.IsAdditive = false;
            painter.Disc(spot.X, spot.Y, 0.15f * scale, Fade(color, light));
            painter.Disc(spot.X, spot.Y, 0.095f * scale, Fade(Mix(color, SKColors.White, 0.75f), light));
        }

        // Treffer: Das Licht zerstäubt links und rechts am Bug.
        painter.IsAdditive = true;
        foreach (VisualNote note in scene.Song.NotesStarting(time - FlashSeconds, time + 1e-4))
        {
            float age = (float)((time - note.Time) / FlashSeconds);
            float across = acrossOf(scene, note);
            float left = 960f + (across * 330f);
            float rest = (1f - age) * (1f - age) * (0.4f + (0.6f * note.Velocity));
            painter.Glow(left, 905f, 150f + (260f * age), scene.Colors.Of(note.Part), 0.45f * rest * share);
            painter.Outline(path =>
            {
                for (int spark = 0; spark < 9; spark++)
                {
                    float angle = (Noise(note.Seed, spark) * MathF.PI * 1.1f) - (MathF.PI * 0.05f);
                    (float sine, float cosine) = MathF.SinCos(angle);
                    float inner = 40f + (420f * age * (0.5f + Noise(note.Seed, spark + 20)));
                    path.MoveTo(left + (cosine * inner), 900f - (sine * inner));
                    path.LineTo(left + (cosine * (inner + 34f)), 900f - (sine * (inner + 34f)));
                }
            }, Fade(Mix(scene.Colors.Of(note.Part), SKColors.White, 0.4f), rest), 4f);
        }

        painter.IsAdditive = false;
    }

    private static float acrossOf(VisualScene scene, VisualNote note) => ((scene.Song.PitchShare(note.Pitch) * 2f) - 1f) * 1.7f;

    // Fahrtwind: Striche rund um den Wagen, im Sturz lang und hell, am Kettenaufzug kaum zu sehen.
    private static void drawAirstream(VisualPainter painter, VisualScene scene, CoasterTrack track, RoadCamera camera, double time)
    {
        const double Range = 1.6;
        float speed = Vector3.Distance(track.At(time + 0.05).Place, track.At(time - 0.05).Place) / 0.1f;
        float rush = Math.Clamp((speed - 13f) / 17f, 0f, 1f);
        if (rush <= 0.02f)
        {
            return;
        }

        painter.IsAdditive = true;
        for (int streak = 0; streak < 70; streak++)
        {
            // Jeder Strich steht fest neben der Strecke und wird überholt.
            double cell = Math.Ceiling((time - (Range * Noise(streak, 1))) / Range);
            double own = (cell + Noise(streak, 1)) * Range;
            int seed = (int)(cell % 100_003 * 97) + streak;
            (float sine, float cosine) = MathF.SinCos(Noise(seed, 2) * MathF.Tau);
            float away = 4.6f + (7f * Noise(seed, 3));
            float loudness = scene.Sound.Bands[streak * 7 % 58];
            Vector3 start = track.At(own).At(sine * away, 1.5f + (cosine * away));
            Vector3 end = track.At(own + 0.03 + (0.08 * rush)).At(sine * away, 1.5f + (cosine * away));
            float haze = (float)Math.Clamp((Range - (own - time)) / Range, 0.0, 1.0);
            painter.Outline(path => camera.Line(path, start, end), Fade(Mix(scene.Colors.Of(streak), SKColors.White, 0.35f), haze * rush * (0.12f + (0.55f * loudness))), 2.6f);
        }

        painter.IsAdditive = false;
    }

    // Bug des Wagens mit Haltebügel; im Armaturenbrett tanzt das Spektrum.
    private static void drawCar(VisualPainter painter, VisualScene scene, CoasterPoint rider)
    {
        const int LampCount = 28;
        float shake = (3f * scene.Kick) + (1.5f * Sine(scene.Time * 37.0) * scene.Sound.Bass);
        float tilt = 5f * rider.Right.Y;
        VisualColors colors = scene.Colors;
        painter.Canvas.Save();
        painter.Canvas.Translate(0f, shake);
        painter.Canvas.RotateDegrees(-tilt, 960f, 1_200f);
        painter.Shape(hood, new SKPoint(0f, 890f), new SKPoint(0f, 1_110f), Mix(colors.Dark, colors.Middle, 0.55f), Mix(colors.Dark, SKColors.Black, 0.5f));
        painter.IsAdditive = true;
        for (int lamp = 0; lamp < LampCount; lamp++)
        {
            float side = (lamp - ((LampCount - 1) / 2f)) / (LampCount / 2f);
            float loudness = scene.Sound.Bands[(int)(MathF.Abs(side) * 56f)];
            float left = 960f + (side * 390f);
            float bottom = 1_062f + (26f * side * side);
            painter.Line(left, bottom, left, bottom - 5f - (64f * loudness), Fade(colors.Of(MathF.Abs(side) < 0.34f ? 0 : MathF.Abs(side) < 0.67f ? 2 : 1), 0.85f), 13f);
        }

        painter.IsAdditive = false;
        using NeonTubes tubes = new();
        tubes.AddPath(colors.Of(1), 0.85f + (0.3f * scene.Kick), 9f, hoodEdge);
        tubes.AddPath(colors.Of(0), 0.75f + (0.3f * scene.Snare), 6f, path =>
        {
            path.MoveTo(505f, 1_100f);
            path.CubicTo(560f, 960f, 700f, 946f, 960f, 946f);
            path.CubicTo(1_220f, 946f, 1_360f, 960f, 1_415f, 1_100f);
        });
        tubes.Draw(painter, new SKRect(150f, 780f, 1_770f, 1_120f));
        painter.Canvas.Restore();

        static void hood(SKPathBuilder path)
        {
            hoodEdge(path);
            path.LineTo(1_640f, 1_200f);
            path.LineTo(280f, 1_200f);
            path.Close();
        }

        static void hoodEdge(SKPathBuilder path)
        {
            path.MoveTo(330f, 1_120f);
            path.CubicTo(400f, 985f, 560f, 905f, 760f, 898f);
            path.CubicTo(880f, 892f, 1_040f, 892f, 1_160f, 898f);
            path.CubicTo(1_360f, 905f, 1_520f, 985f, 1_590f, 1_120f);
        }
    }
}
