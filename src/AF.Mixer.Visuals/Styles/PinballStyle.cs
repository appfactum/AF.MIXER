using System.Numerics;
using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Flipper: Ein Flippertisch aus Neonröhren in einer dunklen Spielhalle. Die Kugel spielt die Melodie
/// (<see cref="PinballGame"/>): Auf jedem Ton trifft sie einen Bumper, eine Schleuder oder eine Zielscheibe. Die übrigen
/// Spuren lassen die Lampen im Spielfeld leuchten, der Bass rüttelt am Tisch, auf der Leuchttafel stehen Titel und Punkte.
/// </summary>
public sealed class PinballStyle : VisualStyle
{
    private const float BoardDepth = PinballGame.Length + 0.9f;

    private static readonly SKRect Everything = new(0f, 0f, Width, Height);

    /// <inheritdoc />
    public override string Identifier => "pinball";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#05030f", "#2a0f4a", "#ff2f7e", "#1fd8ff", "#ffc02e", "#a24bff", "#45ff8f");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        PinballGame game = PinballGame.For(scene.Song);
        Vector2 ball = game.BallAt(scene.Time);

        // Der Blick folgt der Kugel ein wenig; der Bass stößt den Tisch an.
        float nudge = 0.06f * scene.Kick;
        RoadCamera camera = new(
            new Vector3((0.10f * Sine(scene.Time * 0.37)) + nudge, 7.0f, -3.5f),
            new Vector3(0f, 0.2f - nudge, 7.3f),
            0.006f * Sine(scene.Time * 0.5),
            new SKPoint(960f, 576f),
            1_130f);

        drawHall(painter, scene, camera);
        drawField(painter, scene, camera);
        drawLamps(painter, scene, camera);
        drawBoard(painter, scene, camera, game);
        using NeonTubes tubes = new();
        addWalls(tubes, scene, camera);
        addTargets(tubes, scene, camera, game);
        addFlippers(tubes, scene, camera, game);
        tubes.Draw(painter, Everything);
        drawHits(painter, scene, camera, game);
        drawBall(painter, scene, camera, game, ball);
    }

    private static Vector3 on(Vector2 place, float height = 0f) => new(place.X, height, place.Y);

    // Dunkle Halle: Nachbarautomaten als Umrisse, Lichtflecken, ein Teppich mit Lichtschein.
    private static void drawHall(VisualPainter painter, VisualScene scene, RoadCamera camera)
    {
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, Mix(colors.Dark, colors.Middle, 0.35f), Mix(colors.Dark, colors.Middle, 0.65f), colors.Dark, colors.Dark);
        painter.IsAdditive = true;
        for (int side = -1; side <= 1; side += 2)
        {
            painter.Glow(960f + (side * 880f), 300f, 620f, colors.Of(side < 0 ? 3 : 1), 0.24f + (0.28f * scene.Sound.Bass));
            painter.Glow(960f + (side * 760f), 760f, 520f, colors.Of(0), 0.10f + (0.22f * scene.Kick));
            for (int cabinet = 4; cabinet >= 0; cabinet--)
            {
                float across = side * (11.5f + (cabinet * 5.2f));
                float depth = 15f + (cabinet * 3.5f);
                float loudness = scene.Sound.Bands[6 + (cabinet * 10)];
                SKColor color = colors.Of(cabinet + (side > 0 ? 2 : 0));
                float light = (0.30f + (0.60f * loudness)) * (1f - (cabinet * 0.10f));
                Vector3[] screen = [new(across - 1.5f, 2.6f, depth), new(across + 1.5f, 2.6f, depth), new(across + 1.5f, 5.4f, depth), new(across - 1.5f, 5.4f, depth)];
                painter.Shape(path => camera.Face(path, screen), Fade(color, 0.28f * light));
                for (int layer = 0; layer < 3; layer++)
                {
                    painter.Outline(path =>
                    {
                        frame(path, across, depth, 2.1f, -3f, 7.6f);
                        frame(path, across, depth, 1.5f, 2.6f, 5.4f);
                        for (int bar = 0; bar < 7; bar++)
                        {
                            float place = across - 1.2f + (bar * 0.4f);
                            camera.Line(path, new Vector3(place, 2.8f, depth), new Vector3(place, 2.9f + (2.2f * scene.Sound.Bands[(cabinet * 9) + bar]), depth));
                        }
                    }, Fade(color, light * (layer == 2 ? 0.9f : 0.12f)), layer == 2 ? 3f : 16f - (layer * 7f));
                }
            }
        }

        painter.IsAdditive = false;

        void frame(SKPathBuilder path, float across, float depth, float half, float bottom, float top)
        {
            camera.Line(path, new Vector3(across - half, bottom, depth), new Vector3(across - half, top, depth));
            camera.Line(path, new Vector3(across - half, top, depth), new Vector3(across + half, top, depth));
            camera.Line(path, new Vector3(across + half, top, depth), new Vector3(across + half, bottom, depth));
            camera.Line(path, new Vector3(across - half, bottom, depth), new Vector3(across + half, bottom, depth));
        }
    }

    // Spielfeld: dunkler Lack mit Strahlen und Ringen, die mit dem Klang aufleuchten.
    private static void drawField(VisualPainter painter, VisualScene scene, RoadCamera camera)
    {
        const int RayCount = 24;
        VisualColors colors = scene.Colors;
        painter.Shape(path => outline(path, camera, 0.35f, -0.25f), Mix(colors.Dark, SKColors.Black, 0.5f));
        painter.Shape(path => outline(path, camera, 0f, 0f), camera.Project(new Vector3(0f, 0f, PinballGame.Length)), camera.Project(new Vector3(0f, 0f, 0f)), Mix(colors.Dark, colors.Middle, 0.55f), Mix(colors.Dark, colors.Middle, 1.0f), Mix(colors.Dark, colors.Middle, 0.35f));
        painter.Canvas.Save();
        using (SKPathBuilder builder = new())
        {
            outline(builder, camera, 0f, 0f);
            using SKPath field = builder.Detach();
            painter.Canvas.ClipPath(field, SKClipOperation.Intersect, true);
        }

        painter.IsAdditive = true;
        Vector2 center = new(0f, 9.3f);
        for (int ray = 0; ray < RayCount; ray++)
        {
            float loudness = scene.Sound.Bands[(ray < RayCount / 2 ? ray : RayCount - 1 - ray) * 4];
            (float sine, float cosine) = MathF.SinCos((ray + 0.5f) * MathF.Tau / RayCount);
            (float nextSine, float nextCosine) = MathF.SinCos((ray + 1f) * MathF.Tau / RayCount);
            Vector3[] wedge = [on(center), on(center + (new Vector2(sine, cosine) * 13f)), on(center + (new Vector2(nextSine, nextCosine) * 13f))];
            painter.Shape(path => camera.Face(path, wedge), Fade(colors.Of(ray % 2 == 0 ? 3 : 0), 0.05f + (0.28f * loudness)));
        }

        for (int ring = 1; ring < 5; ring++)
        {
            float loudness = scene.Sound.Bands[ring * 7];
            float radius = (ring * 1.9f) + (0.25f * scene.Kick);
            painter.Outline(path => circle(path, camera, center, radius, 0f), Fade(colors.Of(ring), 0.12f + (0.35f * loudness)), 3f);
        }

        // Spiegelung der Leuchttafel im Lack.
        SKPoint top = camera.Project(new Vector3(0f, 0f, PinballGame.Length));
        painter.Glow(top.X, top.Y + 30f, 420f, colors.Of(0), 0.20f + (0.20f * scene.Kick));
        painter.IsAdditive = false;
        painter.Canvas.Restore();
    }

    // Lampen im Spielfeld: je Spur ein Bogen, tiefe Töne links, hohe rechts.
    private static void drawLamps(VisualPainter painter, VisualScene scene, RoadCamera camera)
    {
        const int LampCount = 11;
        const int LongestRow = 6;
        const double GlowSeconds = 0.35;
        int rowCount = Math.Clamp(scene.Song.PartCount, 1, LongestRow);
        Span<float> lights = stackalloc float[LampCount * LongestRow];
        foreach (VisualNote note in scene.Song.NotesAround(scene.Time, GlowSeconds, 1e-4))
        {
            double since = scene.Time - note.Time;
            if (since < 0.0 || scene.Time > note.End + GlowSeconds)
            {
                continue;
            }

            float ringing = scene.Time < note.End ? 0.45f + (0.55f * (float)Math.Exp(-since / 0.15)) : 0.45f * (float)(1.0 - ((scene.Time - note.End) / GlowSeconds));
            int lamp = (note.Part % rowCount * LampCount) + (int)MathF.Round(scene.Song.PitchShare(note.Pitch) * (LampCount - 1));
            lights[lamp] = MathF.Max(lights[lamp], ringing * (0.5f + (0.5f * note.Velocity)));
        }

        for (int row = 0; row < rowCount; row++)
        {
            SKColor color = scene.Colors.Of(row);
            for (int lamp = 0; lamp < LampCount; lamp++)
            {
                float share = (lamp / (LampCount - 1f) * 2f) - 1f;
                Vector2 place = new(share * (1.5f + (row * 0.45f)), 3.4f + (row * 0.72f) + (1.3f * (1f - (share * share))));
                float light = lights[(row * LampCount) + lamp];
                Vector3 spot = on(place);
                SKPoint point = camera.Project(spot);
                float size = 0.15f * camera.ScaleAt(spot);
                painter.Ellipse(point.X, point.Y, size * 1.18f, size * 0.85f, Fade(SKColors.Black, 0.45f));
                painter.Ellipse(point.X, point.Y, size, size * 0.72f, Mix(Mix(scene.Colors.Dark, color, 0.40f), Mix(color, SKColors.White, 0.5f), light));
                if (light > 0.02f)
                {
                    painter.IsAdditive = true;
                    painter.Glow(point.X, point.Y, size * 4.5f, color, 0.8f * light);
                    painter.IsAdditive = false;
                }
            }
        }
    }

    // Leuchttafel: Songtitel in Neonschrift, darunter der Punktestand aus Leuchtpunkten und das Spektrum.
    private static void drawBoard(VisualPainter painter, VisualScene scene, RoadCamera camera, PinballGame game)
    {
        const float Half = 6.1f;
        const float Bottom = 0.9f;
        const float Top = 6.5f;
        const float Lean = 0.9f;
        const int BarCount = 40;
        VisualColors colors = scene.Colors;
        Vector3[] board = [new(-Half, Bottom, BoardDepth), new(-Half, Top, BoardDepth + Lean), new(Half, Top, BoardDepth + Lean), new(Half, Bottom, BoardDepth)];
        painter.Shape(path => camera.Face(path, board), Mix(colors.Dark, SKColors.Black, 0.45f));
        painter.IsAdditive = true;
        for (int bar = 0; bar < BarCount; bar++)
        {
            float side = ((bar + 0.5f) / BarCount * 2f) - 1f;
            float loudness = scene.Sound.Bands[(int)(MathF.Abs(side) * 56f)];
            SKPoint low = camera.Project(at(side * (Half - 0.3f), 0.05f));
            SKPoint high = camera.Project(at(side * (Half - 0.3f), 0.07f + (0.80f * loudness)));
            painter.Line(low, high, Fade(colors.Of(3), 0.55f), Fade(colors.Of(0), 0.12f), 13f);
        }

        painter.IsAdditive = false;
        string title = string.IsNullOrWhiteSpace(scene.Title) ? "AF.MIXER" : scene.Title.Trim().ToUpperInvariant();
        drawText(painter, camera, title, VisualFonts.Of("neon"), 0.40f, 1.55f, (Half * 2f) - 1.1f, colors.Of(1), 0.9f + (0.3f * scene.Kick), at);

        // Punkte: 10 je Note, 100 je Treffer der Kugel.
        long score = (scene.Song.NotesStarting(0.0, scene.Time + 1e-4).Length * 10L) + (game.CountUntil(scene.Time) * 100L);
        drawText(painter, camera, score.ToString("N0", CultureInfo.GetCultureInfo("de-DE")).PadLeft(7, '0'), VisualFonts.Of("pixel"), 0.12f, 0.95f, Half, colors.Of(2), 0.95f, at);
        for (int layer = 0; layer < 4; layer++)
        {
            painter.IsAdditive = layer < 3;
            painter.Outline(path =>
            {
                for (int corner = 0; corner < 4; corner++)
                {
                    camera.Line(path, board[corner], board[(corner + 1) % 4]);
                }
            }, layer < 3 ? Fade(colors.Of(0), 0.14f + (0.10f * scene.Kick)) : Mix(colors.Of(0), SKColors.White, 0.35f), layer < 3 ? 30f - (layer * 8f) : 5f);
        }

        // Glühbirnen am Rand laufen im Takt.
        int chase = (int)(Math.Floor(scene.Beat * 2.0) % 3);
        painter.IsAdditive = true;
        for (int bulb = 0; bulb < 25; bulb++)
        {
            float side = (bulb / 24f * 2f) - 1f;
            bool isLit = bulb % 3 == chase;
            SKPoint point = camera.Project(at(side * (Half - 0.25f), 0.955f));
            painter.Glow(point.X, point.Y, isLit ? 24f : 9f, colors.Of(2), isLit ? 0.95f : 0.4f);
        }

        painter.IsAdditive = false;

        static Vector3 at(float across, float share) => new(across, Bottom + ((Top - Bottom) * share), BoardDepth + (Lean * share));
    }

    private static void drawText(
        VisualPainter painter, RoadCamera camera, string text, SKTypeface typeface, float baseline, float largestHeight, float largestWidth, SKColor color, float power, Func<float, float, Vector3> at)
    {
        const float LetterSize = 100f;
        const float CapitalHeight = 72f;
        using SKPathBuilder builder = new();
        float width = 0f;
        TextElementEnumerator characters = StringInfo.GetTextElementEnumerator(text);
        while (characters.MoveNext())
        {
            string character = characters.GetTextElement();
            using SKFont font = new(VisualFonts.For(character, typeface), LetterSize);
            using SKPath letter = font.GetTextPath(character, new SKPoint(width, 0f));
            builder.AddPath(letter);
            width += font.MeasureText(character);
        }

        if (width <= 0f)
        {
            return;
        }

        float scale = MathF.Min(largestHeight / CapitalHeight, largestWidth / width);
        Vector3 origin = at(-width * scale / 2f, baseline);
        Vector3 across = at(1f, baseline) - at(0f, baseline);
        Vector3 upward = Vector3.Normalize(at(0f, 1f) - at(0f, 0f));
        using SKPath flat = builder.Detach();
        using SKPath shape = new();
        flat.Transform(camera.PlaneMatrix(origin, across * scale, upward * -scale), shape);
        SKRect area = shape.Bounds;
        area.Inflate(60f, 60f);
        painter.IsAdditive = true;
        painter.Blurred(18f, area, () => painter.Shape(shape, Fade(color, 0.9f * power)));
        painter.Blurred(5f, area, () => painter.Shape(shape, Fade(color, 0.8f * power)));
        painter.IsAdditive = false;
        painter.Shape(shape, Mix(color, SKColors.White, 0.6f));
    }

    // Umriss des Tischs: gerade Seiten, oben ein Bogen.
    private static void outline(SKPathBuilder path, RoadCamera camera, float margin, float height)
    {
        Vector3[] places = [.. border(margin, height)];
        camera.Face(path, places);
    }

    private static IEnumerable<Vector3> border(float margin, float height)
    {
        const int StepCount = 22;
        const float Arch = 3.2f;
        float half = PinballGame.HalfWidth + margin;
        yield return new Vector3(half, height, -0.4f - margin);
        for (int step = 0; step <= StepCount; step++)
        {
            (float sine, float cosine) = MathF.SinCos(step * MathF.PI / StepCount);

            // Eckiger als eine Ellipse, damit oben Platz zum Spielen bleibt.
            float across = MathF.Sign(cosine) * MathF.Sqrt(MathF.Abs(cosine));
            yield return new Vector3(across * half, height, PinballGame.Length - Arch + margin + (MathF.Sqrt(MathF.Max(0f, sine)) * Arch));
        }

        yield return new Vector3(-half, height, -0.4f - margin);
    }

    private static void addWalls(NeonTubes tubes, VisualScene scene, RoadCamera camera)
    {
        VisualColors colors = scene.Colors;
        float pulse = 0.75f + (0.4f * scene.Kick);
        Vector3[] upper = [.. border(0.12f, 0.75f)];
        Vector3[] lower = [.. border(0f, 0f)];
        tubes.AddPath(colors.Of(1), pulse, 9f, path => open(path, upper));
        tubes.AddPath(colors.Of(3), pulse * 0.7f, 5f, path => open(path, lower));

        // Ein- und Auslaufbahnen links und rechts der Flipperfinger.
        for (int side = -1; side <= 1; side += 2)
        {
            int own = side;
            tubes.AddPath(colors.Of(4), 0.75f, 6f, path => camera.Curve(path, [new(own * 4.05f, 0.35f, 5.1f), new(own * 4.05f, 0.35f, 3.3f), new(own * 3.5f, 0.35f, 2.75f), new(own * 2.35f, 0.35f, 2.2f)]));

            // Rampe aus Draht: steigt an der Seite hoch und läuft oben im Bogen zurück.
            for (int rail = 0; rail < 2; rail++)
            {
                float shift = rail * 0.42f;
                tubes.AddPath(colors.Of(own < 0 ? 0 : 2), 0.55f + (0.35f * scene.Snare), 4f, path => camera.Curve(path,
                [
                    new(own * (4.45f - shift), 0.9f, 11.2f), new(own * (4.45f - shift), 1.5f, 12.8f), new(own * (3.9f - shift), 1.9f, 14.3f), new(own * (2.6f - (shift * 0.4f)), 2.1f, 15.1f - shift), new(own * 1.2f, 2.1f, 15.2f - shift),
                ]));
            }
        }

        // Obere Gassen: leuchten mit der Hi-Hat reihum.
        int lane = (int)(Math.Floor(scene.Beat * 2.0) % 4);
        for (int post = 0; post < 4; post++)
        {
            float across = (post - 1.5f) * 0.95f;
            tubes.AddPath(colors.Of(2), post == lane ? 1.1f + (0.3f * scene.Hat) : 0.4f, 7f, path => camera.Line(path, new Vector3(across, 0.3f, 14.7f), new Vector3(across, 0.3f, 15.5f)));
        }

        void open(SKPathBuilder path, Vector3[] places)
        {
            for (int place = 0; place < places.Length - 1; place++)
            {
                camera.Line(path, places[place], places[place + 1]);
            }
        }
    }

    private static void addTargets(NeonTubes tubes, VisualScene scene, RoadCamera camera, PinballGame game)
    {
        for (int index = 0; index < PinballGame.LeftFlipper; index++)
        {
            PinballTarget target = PinballGame.Targets[index];
            float flash = (float)Math.Exp(-game.SecondsSinceHit(index, scene.Time) / 0.16);
            SKColor color = scene.Colors.Of(index);
            switch (target.Kind)
            {
                case PinballTargetKind.Bumper:
                    addBumper(tubes, scene, camera, target, color, flash);
                    break;
                case PinballTargetKind.Plate:
                    float side = MathF.Sign(target.Place.X);
                    float back = side * 0.22f * flash;
                    tubes.AddPath(color, 0.65f + (1.1f * flash), 8f, path =>
                    {
                        for (int plate = -1; plate <= 1; plate++)
                        {
                            float along = target.Place.Y + (plate * 0.62f);
                            Vector3 corner = new(target.Place.X + (side * 0.25f) + back, 0.08f, along - 0.24f);
                            camera.Line(path, corner, corner + new Vector3(0f, 0.75f, 0f));
                            camera.Line(path, corner + new Vector3(0f, 0.75f, 0f), corner + new Vector3(0f, 0.75f, 0.48f));
                            camera.Line(path, corner + new Vector3(0f, 0.75f, 0.48f), corner + new Vector3(0f, 0f, 0.48f));
                        }
                    });
                    break;
                default:
                    addSlingshot(tubes, scene, camera, target, color, Math.Max(flash, 0.55f * scene.Snare));
                    break;
            }
        }
    }

    // Bumper: Sockel, Ring, der beim Treffer nach unten schlägt, und ein Hut mit Stern.
    private static void addBumper(NeonTubes tubes, VisualScene scene, RoadCamera camera, PinballTarget target, SKColor color, float flash)
    {
        float radius = target.Radius - PinballGame.BallRadius;
        float ringHeight = 0.75f - (0.45f * flash);
        float power = 0.65f + (0.25f * scene.Kick) + (1.0f * flash);
        tubes.AddPath(color, power * 0.7f, 5f, path => circle(path, camera, target.Place, radius * 0.72f, 0.02f));
        tubes.AddPath(Mix(color, SKColors.White, 0.5f * flash), power, 9f, path => circle(path, camera, target.Place, radius * (1f + (0.12f * flash)), ringHeight));
        tubes.AddPath(color, power, 7f, path =>
        {
            circle(path, camera, target.Place, radius * 0.86f, 1.15f);
            for (int post = 0; post < 6; post++)
            {
                (float sine, float cosine) = MathF.SinCos(post * MathF.Tau / 6f);
                Vector2 edge = target.Place + (new Vector2(sine, cosine) * radius * 0.72f);
                camera.Line(path, on(edge, 0.02f), on(target.Place + ((edge - target.Place) * 1.19f), 1.15f));
            }
        });
        tubes.AddPath(scene.Colors.Of(2), 0.55f + (1.2f * flash), 5f, path =>
        {
            const int PointCount = 10;
            float turn = (float)(scene.Beat * 0.25 % Math.Tau);
            for (int corner = 0; corner < PointCount; corner++)
            {
                camera.Line(path, star(corner), star(corner + 1));
            }

            Vector3 star(int corner)
            {
                (float sine, float cosine) = MathF.SinCos(turn + (corner * MathF.Tau / PointCount));
                return on(target.Place + (new Vector2(sine, cosine) * radius * (corner % 2 == 0 ? 0.66f : 0.30f)), 1.15f);
            }
        });
    }

    private static void addSlingshot(NeonTubes tubes, VisualScene scene, RoadCamera camera, PinballTarget target, SKColor color, float flash)
    {
        float side = MathF.Sign(target.Place.X);
        Vector3 top = new(side * 3.15f, 0.45f, 5.1f);
        Vector3 outer = new(side * 3.15f, 0.45f, 3.55f);
        Vector3 inner = new(side * 2.05f, 0.45f, 2.95f);

        // Das Gummi wölbt sich beim Schlag nach innen.
        Vector3 bulge = new(side * (2.60f - (0.38f * flash)), 0.45f, 4.03f + (0.12f * flash));
        tubes.AddPath(color, 0.7f + (1.1f * flash), 8f, path =>
        {
            camera.Curve(path, [top, bulge, inner]);
            camera.Line(path, inner, outer);
            camera.Line(path, outer, top);
        });
        tubes.AddPath(scene.Colors.Of(2), 0.4f + (1.1f * flash), 4f, path => circle(path, camera, new Vector2(side * 2.86f, 3.85f), 0.22f, 0.45f));
    }

    private static void addFlippers(NeonTubes tubes, VisualScene scene, RoadCamera camera, PinballGame game)
    {
        const float FingerLength = 1.75f;
        for (int side = -1; side <= 1; side += 2)
        {
            int index = PinballGame.LeftFlipper + (side < 0 ? 0 : 1);
            double since = game.SecondsSinceHit(index, scene.Time);
            double wait = game.SecondsToHit(index, scene.Time);

            // Er schnellt auf den Treffer hoch und fällt danach zurück.
            float raised = wait < 0.05 ? (float)(1.0 - (wait / 0.05)) * 0.6f : since < 0.05 ? 0.6f + (0.4f * (float)(since / 0.05)) : since < 1.0 ? 1f - EaseOut((float)((since - 0.14) / 0.16)) : 0f;
            float angle = Between(-0.50f, 0.46f, raised);
            Vector2 pivot = new(side * 2.2f, 2.0f);
            Vector2 direction = new(-side * MathF.Cos(angle), MathF.Sin(angle));
            Vector2 normal = new(-direction.Y, direction.X);
            Vector2 tip = pivot + (direction * FingerLength);
            SKColor color = scene.Colors.Of(side < 0 ? 0 : 1);
            tubes.AddPath(color, 0.9f + (0.8f * raised), 10f, path =>
            {
                camera.Line(path, on(pivot + (normal * 0.26f), 0.35f), on(tip + (normal * 0.13f), 0.35f));
                camera.Line(path, on(pivot - (normal * 0.26f), 0.35f), on(tip - (normal * 0.13f), 0.35f));
                circle(path, camera, pivot, 0.26f, 0.35f);
                circle(path, camera, tip, 0.13f, 0.35f);
            });
        }
    }

    // Treffer: Lichtring auf dem Spielfeld und Funken vom Ort der Berührung.
    private static void drawHits(VisualPainter painter, VisualScene scene, RoadCamera camera, PinballGame game)
    {
        const double HitSeconds = 0.5;
        const int SparkCount = 12;
        ReadOnlySpan<PinballHit> hits = game.Hits;
        painter.IsAdditive = true;
        for (int hit = game.CountUntil(scene.Time) - 1; hit >= 0 && scene.Time - hits[hit].Time < HitSeconds; hit--)
        {
            PinballHit own = hits[hit];
            float age = (float)((scene.Time - own.Time) / HitSeconds);
            float rest = (1f - age) * (1f - age);
            SKColor color = scene.Colors.Of(own.Target);
            Vector3 place = on(own.Place, 0.3f);
            SKPoint center = camera.Project(place);
            float scale = camera.ScaleAt(place);
            painter.Glow(center.X, center.Y, scale * (1.1f + (1.9f * age)), color, 0.85f * rest);
            painter.Outline(path => circle(path, camera, own.Place, 0.3f + (2.6f * EaseOut(age)), 0.02f), Fade(Mix(color, SKColors.White, 0.3f), 0.8f * rest), 7f * (1f - age));
            painter.Outline(path =>
            {
                for (int spark = 0; spark < SparkCount; spark++)
                {
                    float angle = Noise(own.Target + (hit * 31), spark) * MathF.Tau;
                    float speed = 1.4f + (3.2f * Noise(hit, 40 + spark));
                    Vector3 direction = new(MathF.Sin(angle) * speed, 1.5f + (2.5f * Noise(hit, 80 + spark)), MathF.Cos(angle) * speed);
                    float later = age + 0.08f;
                    camera.Line(path, place + (direction * age) - new Vector3(0f, 3.2f * age * age, 0f), place + (direction * later) - new Vector3(0f, 3.2f * later * later, 0f));
                }
            }, Fade(Mix(color, SKColors.White, 0.5f), rest), 3.5f);
        }

        painter.IsAdditive = false;
    }

    // Kugel aus Chrom mit Lichtspur.
    private static void drawBall(VisualPainter painter, VisualScene scene, RoadCamera camera, PinballGame game, Vector2 ball)
    {
        const int TrailCount = 22;
        const double TrailSeconds = 0.26;
        painter.IsAdditive = true;
        SKPoint before = camera.Project(on(ball, PinballGame.BallRadius));
        for (int part = 1; part <= TrailCount; part++)
        {
            SKPoint point = camera.Project(on(game.BallAt(scene.Time - (TrailSeconds * part / TrailCount)), PinballGame.BallRadius));
            float rest = 1f - (part / (float)(TrailCount + 1));
            painter.Line(before.X, before.Y, point.X, point.Y, Fade(scene.Colors.Of(1), 0.20f * rest), 46f * rest);
            painter.Line(before.X, before.Y, point.X, point.Y, Fade(Mix(scene.Colors.Of(1), SKColors.White, 0.6f), 0.55f * rest), 16f * rest);
            before = point;
        }

        Vector3 place = on(ball, PinballGame.BallRadius);
        SKPoint center = camera.Project(place);
        float radius = PinballGame.BallRadius * camera.ScaleAt(place);
        painter.Glow(center.X, center.Y, radius * 4f, Mix(scene.Colors.Of(1), SKColors.White, 0.5f), 0.55f);
        painter.IsAdditive = false;
        painter.Ellipse(center.X + (radius * 0.2f), center.Y + (radius * 0.95f), radius * 1.05f, radius * 0.4f, Fade(SKColors.Black, 0.5f));
        painter.Sphere(center.X, center.Y, radius, SKColors.White, new SKColor(0xDD, 0xE6, 0xF2), Mix(new SKColor(0x70, 0x78, 0x90), scene.Colors.Of(1), 0.3f), Mix(scene.Colors.Of(0), SKColors.Black, 0.55f));
        painter.Ellipse(center.X - (radius * 0.32f), center.Y - (radius * 0.4f), radius * 0.28f, radius * 0.18f, SKColors.White, -25f);
    }

    private static void circle(SKPathBuilder path, RoadCamera camera, Vector2 center, float radius, float height)
    {
        int stepCount = radius < 0.4f ? 14 : 36;
        for (int step = 0; step < stepCount; step++)
        {
            (float sine, float cosine) = MathF.SinCos(step * MathF.Tau / stepCount);
            SKPoint point = camera.Project(on(center + (new Vector2(sine, cosine) * radius), height));
            if (step == 0)
            {
                path.MoveTo(point);
            }
            else
            {
                path.LineTo(point);
            }
        }

        path.Close();
    }
}
