using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Strichmännchen: Drei Figuren tanzen auf einer leuchtenden Tanzfläche. Jeder Schritt sitzt auf dem Schlag, alle zwei
/// Takte kommt eine neue Figur, und abwechselnd tanzt jeder für sich oder alle drei gemeinsam. Je lauter die Musik,
/// desto größer die Bewegung.
/// </summary>
public sealed class StickDancersStyle : VisualStyle
{
    private const int DancerCount = 3;
    private const int MoveCount = 10;
    private const double MoveBeats = 8.0;
    private const double BlendBeats = 0.6;

    // Maße einer Figur; der Boden liegt bei 0, nach oben wird es negativ.
    private const float Thigh = 128f;
    private const float Shin = 128f;
    private const float Torso = 172f;
    private const float UpperArm = 98f;
    private const float Forearm = 98f;
    private const float HeadRadius = 60f;
    private const float StandingHip = -236f;
    private const float Limb = 25f;

    private const float Horizon = 640f;
    private const float FloorTop = 712f;

    /// <inheritdoc />
    public override string Identifier => "dancers";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#170b3b", "#5b1a8c", "#ffd23f", "#ff4f8b", "#2de2e6", "#ff8c32", "#8cff66");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        drawBackdrop(painter, scene);
        drawFloor(painter, scene);
        float energy = averageEnergy(scene);
        for (int dancer = 0; dancer < DancerCount; dancer++)
        {
            // Der mittlere steht vorn und wird zuletzt gezeichnet.
            drawDancer(painter, scene, dancer switch { 0 => 0, 1 => 2, _ => 1 }, energy);
        }

        drawConfetti(painter, scene);
    }

    // Lautstärke der letzten Sekunde: Sie steuert die Größe der Schritte und darf deshalb nicht zappeln.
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

    private static void drawBackdrop(VisualPainter painter, VisualScene scene)
    {
        const float BallX = 960f;
        const float BallY = 128f;
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, FloorTop, colors.Dark, colors.Middle, Mix(colors.Middle, colors.Of(1), 0.4f));

        // Strahlen drehen sich langsam um die Mitte und rücken mit jedem Schlag ein Stück.
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.ClipRect(new SKRect(0f, 0f, Width, FloorTop));
        canvas.Translate(BallX, 520f);
        canvas.RotateRadians((float)(((scene.Beat * 0.06) + (stepped(scene.Beat) * 0.1)) % Math.Tau));
        for (int ray = 0; ray < 14; ray++)
        {
            canvas.RotateDegrees(360f / 14f);
            painter.Polygon([new SKPoint(0f, 0f), new SKPoint(1_400f, -150f), new SKPoint(1_400f, 150f)], Fade(colors.Of(ray % 5), 0.13f + (0.09f * scene.Kick)));
        }

        canvas.Restore();

        // Die Töne der Melodie springen als Ringe über die Wand.
        foreach (VisualNote note in scene.Song.LeadNotesStarting(scene.Time - 0.8, scene.Time + 1e-4))
        {
            float age = (float)(scene.Time - note.Time) / 0.8f;
            painter.Circle(180f + (Noise(note.Seed) * 1_560f), 560f - (scene.Song.PitchShare(note.Pitch) * 420f), 24f + (110f * EaseOut(age)), Fade(colors.Of(note.Pitch), 0.8f * (1f - age)), 13f * (1f - age));
        }

        drawMirrorBall(painter, scene, BallX, BallY);
    }

    private static void drawMirrorBall(VisualPainter painter, VisualScene scene, float centerX, float centerY)
    {
        const int RowCount = 9;
        const float Radius = 92f;
        VisualColors colors = scene.Colors;
        double turn = scene.Beat * 0.12;
        painter.IsAdditive = true;
        for (int spot = 0; spot < 46; spot++)
        {
            // Lichtflecken der Kugel wandern über die Wand.
            float left = Wrap((Noise(spot) * 2_200.0) + (turn * 340.0), 2_200.0) - 140f;
            float top = 40f + (Noise(spot, 2) * 620f);
            painter.Ellipse(left, top, 21f + (10f * Noise(spot, 3)), 13f, Fade(colors.Of(spot), 0.16f + (0.3f * scene.Hat)), -18f);
        }

        painter.Glow(centerX, centerY, 330f, SKColors.White, 0.22f + (0.3f * scene.Snare));
        painter.IsAdditive = false;
        painter.Rectangle(centerX - 3f, 0f, 6f, centerY - Radius, new SKColor(0xB8, 0xB4, 0xCC));
        painter.Disc(centerX, centerY, Radius, Mix(colors.Dark, SKColors.White, 0.2f));
        for (int row = 0; row < RowCount; row++)
        {
            float latitude = (((row + 0.5f) / RowCount) - 0.5f) * MathF.PI;
            (float sine, float cosine) = MathF.SinCos(latitude);
            int tileCount = Math.Max(4, (int)(20f * cosine));
            for (int tile = 0; tile < tileCount; tile++)
            {
                float longitude = Wrap((tile / (double)tileCount * Math.Tau) + turn, Math.Tau) - MathF.PI;
                if (Math.Abs(longitude) > 1.45f)
                {
                    continue;
                }

                float width = MathF.Tau * Radius * cosine / tileCount * MathF.Cos(longitude) * 0.86f;
                float light = Noise((row * 40) + tile, (int)(scene.Beat * 2.0));
                painter.Rectangle(
                    centerX + (MathF.Sin(longitude) * Radius * cosine) - (width / 2f), centerY + (sine * Radius) - 13f, width, 26f * cosine * 1.02f,
                    Mix(Mix(colors.Of(tile + row), colors.Dark, 0.35f), SKColors.White, light * light * 0.9f));
            }
        }
    }

    // Quadratische Felder in Fluchtperspektive: Jedes folgt einem Frequenzband, auf dem Schlag leuchten sie im Wechsel.
    private static void drawFloor(VisualPainter painter, VisualScene scene)
    {
        const int ColumnCount = 34;
        const int RowCount = 6;
        VisualColors colors = scene.Colors;
        painter.Rectangle(0f, FloorTop, Width, Height - FloorTop, colors.Dark);
        int beat = (int)scene.Beat;
        for (int row = 0; row < RowCount; row++)
        {
            float top = rowY(row);
            float bottom = rowY(row + 1);
            for (int column = 0; column < ColumnCount; column++)
            {
                if (corner(column + 1, top).X < 0f || corner(column, top).X > Width)
                {
                    continue;
                }

                float energy = scene.Sound.Bands[(int)(Math.Abs(column - 16.5f) * 3f) + (row * 2)];
                float light = ((column + row + beat) % 2 == 0 ? 0.35f + (0.4f * scene.Kick) : 0.08f) + (0.35f * energy);
                SKColor color = Mix(colors.Dark, colors.Of(column + (row * 2) + (beat / 4)), Math.Min(1f, light));
                painter.Polygon([corner(column, top), corner(column + 1, top), corner(column + 1, bottom), corner(column, bottom)], color);
            }

            painter.Rectangle(0f, top - 1.5f, Width, 3f + (row * 0.6f), Fade(colors.Dark, 0.9f));
        }

        for (int line = 0; line <= ColumnCount; line++)
        {
            SKPoint far = corner(line, FloorTop);
            SKPoint near = corner(line, Height);
            painter.Line(far.X, far.Y, near.X, near.Y, Fade(colors.Dark, 0.9f), 4f);
        }

        painter.Gradient(0f, FloorTop, Width, 150f, Fade(colors.Dark, 0.55f), Fade(colors.Dark, 0f));

        static float rowY(int row) => Horizon + ((FloorTop - Horizon) * (Height - Horizon) / (Height - Horizon - ((Height - FloorTop) * row / RowCount)));

        static SKPoint corner(int column, float y) => new(960f + ((column - (ColumnCount / 2f)) * 210f * ((y - Horizon) / (Height - Horizon)) * 1.7f), y);
    }

    private static void drawDancer(VisualPainter painter, VisualScene scene, int dancer, float energy)
    {
        VisualColors colors = scene.Colors;
        bool isFront = dancer == 1;
        float size = isFront ? 1.13f : 0.98f;
        float baseX = 960f + ((dancer - 1) * 560f);
        float baseY = isFront ? 1_000f : 912f;
        SKColor color = colors.Of(dancer);
        SKCanvas canvas = painter.Canvas;

        Pose pose = poseAt(scene, dancer, scene.Beat, energy);
        float height = Math.Clamp(-pose.Jump / 150f, 0f, 1f);
        painter.Ellipse(baseX + (pose.Hip.X * size), baseY + 6f, (150f - (height * 50f)) * size, 24f * size, Fade(SKColors.Black, 0.5f - (0.25f * height)));
        canvas.Save();
        canvas.Translate(baseX, baseY);
        canvas.Scale(size);

        // Zwei verblassende Bilder von eben machen schnelle Schritte sichtbar.
        for (int ghost = 2; ghost > 0; ghost--)
        {
            drawFigure(painter, scene, dancer, poseAt(scene, dancer, scene.Beat - (ghost * 0.14), energy), Fade(color, 0.2f / ghost), isGhost: true);
        }

        drawFigure(painter, scene, dancer, pose, color, isGhost: false);
        canvas.Restore();
    }

    private static Pose poseAt(VisualScene scene, int dancer, double beat, float energy)
    {
        beat = Math.Max(0.0, beat);
        long section = (long)Math.Floor(beat / MoveBeats);
        double sinceStart = beat - (section * MoveBeats);
        Pose pose = moveOf(section, dancer, beat, energy);
        if (section > 0 && sinceStart < BlendBeats)
        {
            float share = (float)(sinceStart / BlendBeats);
            pose = Pose.Blend(moveOf(section - 1, dancer, beat, energy), pose, share * share * (3f - (2f * share)));
        }

        // Jede Figur wippt im Takt und geht mit dem Bassschlag in die Knie.
        float bounce = MathF.Abs(Sine(beat * Math.PI));
        float crouch = (22f * (1f - bounce) * (0.4f + (0.6f * energy))) + (16f * scene.Kick);
        return pose with { Hip = new SKPoint(pose.Hip.X, pose.Hip.Y + crouch), HeadTilt = pose.HeadTilt + (Sine((beat * Math.PI) + dancer) * 0.1f) };
    }

    // Die Tänze wechseln im Paar: zwei Takte jeder für sich, dann zwei Takte alle dasselbe.
    private static Pose moveOf(long section, int dancer, double beat, float energy)
    {
        bool isTogether = section % 2 == 1;
        int kind = isTogether
            ? (int)(section / 2 * 3 % MoveCount)
            : (int)(((section / 2 * 7) + (dancer * 3) + 1) % MoveCount);
        float size = 0.3f + (0.7f * energy);
        float mirror = !isTogether && dancer == 2 ? -1f : 1f;
        return dance(kind, beat, size, mirror);
    }

    /// <summary>Wechselt je Schlag zwischen −1 und 1: schnell hinüber, dann gehalten – so sitzt der Schritt auf dem Schlag.</summary>
    private static float snap(double beat)
    {
        double whole = Math.Floor(beat);
        float side = (long)whole % 2 == 0 ? 1f : -1f;
        return side * ((EaseOut((float)((beat - whole) * 2.2)) * 2f) - 1f);
    }

    private static double stepped(double beat) => Math.Floor(beat) + EaseOut((float)((beat - Math.Floor(beat)) * 2.5));

    private static Pose dance(int kind, double beat, float size, float mirror)
    {
        float side = snap(beat) * mirror;
        float swing = Sine(beat * Math.PI) * mirror;
        float inBeat = (float)(beat - Math.Floor(beat));
        float arc = MathF.Sin(inBeat * MathF.PI);
        bool isEven = (long)Math.Floor(beat) % 2 == 0;
        Pose pose = Pose.Standing;
        switch (kind)
        {
            case 0:
                // Seitschritt: Das Gewicht wandert, die Arme schwingen gegen.
                return pose with
                {
                    Hip = new SKPoint(58f * side * size, StandingHip),
                    Lean = 0.12f * side * size,
                    LeftHand = new SKPoint(-70f - (70f * side * size), 60f - (90f * Math.Max(0f, side) * size)),
                    RightHand = new SKPoint(70f - (70f * side * size), 60f - (90f * Math.Max(0f, -side) * size)),
                    LeftFoot = new SKPoint(-58f + (46f * side * size), side > 0f ? -44f * arc * size : 0f),
                    RightFoot = new SKPoint(58f + (46f * side * size), side < 0f ? -44f * arc * size : 0f),
                };
            case 1:
                // Disco: Der Arm zeigt nach schräg oben, der andere in die Hüfte, im Wechsel.
                return pose with
                {
                    Hip = new SKPoint(-34f * side * size, StandingHip),
                    Lean = -0.16f * side * size,
                    LeftHand = side < 0f ? new SKPoint(-118f, 110f - (250f * size)) : new SKPoint(-46f, 142f),
                    RightHand = side > 0f ? new SKPoint(118f, 110f - (250f * size)) : new SKPoint(46f, 142f),
                    LeftFoot = new SKPoint(-84f, 0f),
                    RightFoot = new SKPoint(84f, 0f),
                    HeadTilt = 0.2f * side * size,
                };
            case 2:
                // Hampelmann: auf jedem Schlag landen, dazwischen in der Luft.
                float spread = isEven ? 1f - inBeat : inBeat;
                return pose with
                {
                    Jump = -92f * arc * size,
                    LeftHand = new SKPoint(-60f - (85f * size), 150f - (300f * spread * size)),
                    RightHand = new SKPoint(60f + (85f * size), 150f - (300f * spread * size)),
                    LeftFoot = new SKPoint(-34f - (92f * spread * size), 0f),
                    RightFoot = new SKPoint(34f + (92f * spread * size), 0f),
                };
            case 3:
                // Laufschritt auf der Stelle, Fäuste pumpen gegengleich.
                return pose with
                {
                    Lean = 0.1f * mirror,
                    Jump = -20f * arc * size,
                    LeftHand = new SKPoint(-50f + (46f * swing), 66f - (92f * swing * size)),
                    RightHand = new SKPoint(50f + (46f * swing), 66f + (92f * swing * size)),
                    LeftFoot = new SKPoint(-36f - (26f * swing), Math.Min(0f, -128f * swing * size)),
                    RightFoot = new SKPoint(36f - (26f * swing), Math.Min(0f, 128f * swing * size)),
                };
            case 4:
                // Welle: Sie läuft durch beide Arme.
                float wave = Sine(beat * Math.PI) * 120f * size;
                float delayed = Sine((beat * Math.PI) - 1.9) * 120f * size;
                return pose with
                {
                    Hip = new SKPoint(26f * Sine(beat * Math.PI * 0.5) * size, StandingHip),
                    LeftHand = new SKPoint(-176f, -6f + wave),
                    RightHand = new SKPoint(176f, -6f + delayed),
                    Lean = 0.1f * Sine((beat * Math.PI) - 0.9) * size,
                    LeftFoot = new SKPoint(-62f, 0f),
                    RightFoot = new SKPoint(62f, 0f),
                };
            case 5:
                // Roboter: Arme rasten je Schlag in rechten Winkeln ein.
                float step = snap(beat * 0.5) * mirror;
                return pose with
                {
                    Lean = 0.07f * side,
                    LeftHand = new SKPoint(-104f, -100f * side * size),
                    RightHand = new SKPoint(104f, 100f * side * size),
                    LeftFoot = new SKPoint(-52f, step > 0f ? -46f * arc * size : 0f),
                    RightFoot = new SKPoint(52f, step < 0f ? -46f * arc * size : 0f),
                    HeadTilt = 0.24f * step,
                };
            case 6:
                // Beinschwung: Das Bein fliegt hoch, die Arme halten das Gleichgewicht.
                return pose with
                {
                    Hip = new SKPoint(-22f * side * size, StandingHip),
                    Lean = -0.14f * side * size,
                    LeftHand = new SKPoint(-152f, -40f * size),
                    RightHand = new SKPoint(152f, -40f * size),
                    LeftFoot = side < 0f ? new SKPoint(-46f - (170f * arc * size), -190f * arc * size) : new SKPoint(-26f, 0f),
                    RightFoot = side > 0f ? new SKPoint(46f + (170f * arc * size), -190f * arc * size) : new SKPoint(26f, 0f),
                };
            case 7:
                // Drehung: zwei Schläge schwingen, zwei Schläge einmal herum.
                double inFour = beat - (Math.Floor(beat / 4.0) * 4.0);
                float turn = (float)Math.Clamp((inFour - 2.0) / 1.7, 0.0, 1.0);
                turn = turn * turn * (3f - (2f * turn));
                float lift = MathF.Sin(turn * MathF.PI);
                return pose with
                {
                    Turn = turn * MathF.Tau * mirror,
                    Hip = new SKPoint(40f * swing * size * (1f - lift), StandingHip),
                    LeftHand = new SKPoint(-60f - (80f * size), 70f - (150f * lift * size) - (50f * swing * size)),
                    RightHand = new SKPoint(60f + (80f * size), 70f - (150f * lift * size) + (50f * swing * size)),
                    LeftFoot = new SKPoint(-54f + (30f * lift), 0f),
                    RightFoot = new SKPoint(54f - (30f * lift), -70f * lift * size),
                };
            case 8:
                // Luftgitarre: Die rechte Hand schlägt Achtel, der Kopf nickt kräftig.
                float strum = Sine(beat * Math.Tau);
                return pose with
                {
                    Hip = new SKPoint(0f, StandingHip + (26f * size)),
                    Lean = (-0.2f + (0.1f * swing)) * mirror * size,
                    LeftHand = new SKPoint(-136f, 18f + (14f * swing)),
                    RightHand = new SKPoint(40f, 120f + (40f * strum * size)),
                    LeftFoot = new SKPoint(-104f, 0f),
                    RightFoot = new SKPoint(104f, isEven ? 0f : -22f * arc),
                    HeadTilt = 0.42f * swing * size,
                    HasGuitar = true,
                };
            default:
                // Hände hoch: Alle winken über dem Kopf und hüpfen.
                return pose with
                {
                    Jump = -54f * arc * size,
                    Lean = 0.1f * side * size,
                    LeftHand = new SKPoint(-74f + (52f * side * size), 40f - (212f * size)),
                    RightHand = new SKPoint(74f + (52f * side * size), 40f - (212f * size)),
                    LeftFoot = new SKPoint(-50f, 0f),
                    RightFoot = new SKPoint(50f, 0f),
                };
        }
    }

    private static void drawFigure(VisualPainter painter, VisualScene scene, int dancer, Pose pose, SKColor color, bool isGhost)
    {
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.Translate(0f, pose.Jump);
        float facing = MathF.Cos(pose.Turn);
        canvas.Scale(Math.Abs(facing) < 0.12f ? 0.12f : facing, 1f);
        SKPoint hip = pose.Hip;
        (float leanSine, float leanCosine) = MathF.SinCos(pose.Lean);
        SKPoint neck = new(hip.X + (leanSine * Torso), hip.Y - (leanCosine * Torso));
        SKPoint shoulder = new(hip.X + (leanSine * Torso * 0.88f), hip.Y - (leanCosine * Torso * 0.88f));
        Limbs limbs = new(
            hip, neck, shoulder,
            reach(hip, pose.LeftFoot, Thigh, Shin, bendsOutward: true, isLeft: true), reach(hip, pose.RightFoot, Thigh, Shin, bendsOutward: true, isLeft: false),
            reach(shoulder, shoulder + pose.LeftHand, UpperArm, Forearm, bendsOutward: false, isLeft: true), reach(shoulder, shoulder + pose.RightHand, UpperArm, Forearm, bendsOutward: false, isLeft: false));
        SKPoint head = new(neck.X + (MathF.Sin(pose.Lean + pose.HeadTilt) * (HeadRadius + 14f)), neck.Y - (MathF.Cos(pose.Lean + pose.HeadTilt) * (HeadRadius + 14f)));
        if (isGhost)
        {
            drawLimbs(painter, limbs, head, color, Limb);
            canvas.Restore();
            return;
        }

        // Dunkler Rand, damit sich die Figur von jedem Hintergrund löst.
        SKColor edge = scene.Colors.Dark;
        drawLimbs(painter, limbs, head, edge, Limb + 16f);
        painter.Disc(head.X, head.Y, HeadRadius + 8f, edge);
        drawLimbs(painter, limbs, head, color, Limb);
        SKColor accent = Mix(color, SKColors.White, 0.75f);
        drawShoe(painter, limbs.Left.End, -1f, accent, edge);
        drawShoe(painter, limbs.Right.End, 1f, accent, edge);
        if (pose.HasGuitar)
        {
            drawGuitar(painter, scene, limbs, dancer);
        }

        painter.Disc(limbs.LeftArm.End.X, limbs.LeftArm.End.Y, 19f, accent);
        painter.Disc(limbs.RightArm.End.X, limbs.RightArm.End.Y, 19f, accent);
        canvas.Save();
        canvas.Translate(head.X, head.Y);
        canvas.RotateRadians(pose.Lean + pose.HeadTilt);
        drawHead(painter, scene, dancer, color, edge, isFacingUs: facing >= 0f);
        canvas.Restore();
        canvas.Restore();
    }

    private static void drawLimbs(VisualPainter painter, Limbs limbs, SKPoint head, SKColor color, float thickness)
    {
        painter.Polyline([limbs.LeftArm.End, limbs.LeftArm.Joint, limbs.Shoulder, limbs.RightArm.Joint, limbs.RightArm.End], color, thickness);
        painter.Polyline([limbs.Left.End, limbs.Left.Joint, limbs.Hip, limbs.Right.Joint, limbs.Right.End], color, thickness);
        painter.Polyline([limbs.Hip, limbs.Neck, head], color, thickness);
    }

    private static void drawShoe(VisualPainter painter, SKPoint ankle, float side, SKColor color, SKColor edge)
    {
        float left = ankle.X + (side * 14f) - 36f;
        painter.RoundRectangle(left - 8f, ankle.Y - 22f, 88f, 44f, 20f, edge);
        painter.RoundRectangle(left, ankle.Y - 14f, 72f, 28f, 13f, color);
    }

    private static void drawGuitar(VisualPainter painter, VisualScene scene, Limbs limbs, int dancer)
    {
        SKPoint body = new(limbs.Hip.X + 34f, limbs.Hip.Y - 38f);
        SKPoint end = new(limbs.LeftArm.End.X - 34f, limbs.LeftArm.End.Y - 12f);
        SKColor wood = scene.Colors.Of(dancer + 3);
        painter.Line(body.X, body.Y, end.X, end.Y, scene.Colors.Dark, 24f);
        painter.Line(body.X, body.Y, end.X, end.Y, Mix(wood, SKColors.White, 0.6f), 11f);
        painter.Disc(body.X, body.Y, 54f, scene.Colors.Dark);
        painter.Disc(body.X + 34f, body.Y + 16f, 62f, scene.Colors.Dark);
        painter.Disc(body.X, body.Y, 46f, wood);
        painter.Disc(body.X + 34f, body.Y + 16f, 54f, wood);
        painter.Disc(body.X + 12f, body.Y + 5f, 19f, scene.Colors.Dark);
    }

    private static void drawHead(VisualPainter painter, VisualScene scene, int dancer, SKColor color, SKColor edge, bool isFacingUs)
    {
        VisualColors colors = scene.Colors;
        SKColor accent = colors.Of(dancer + 2);
        float sway = Sine((scene.Beat * Math.PI) - 0.7) * 30f;
        if (dancer == 2)
        {
            // Der Zopf schwingt dem Kopf hinterher.
            ReadOnlySpan<SKPoint> hair = [new(-40f, -40f), new(-92f - (sway * 0.4f), -44f), new(-112f - sway, 18f), new(-96f - (sway * 1.5f), 66f)];
            painter.Polyline(hair, edge, 42f);
            painter.Polyline(hair, accent, 26f);
        }

        painter.Disc(0f, 0f, HeadRadius, color);
        if (isFacingUs)
        {
            drawFace(painter, scene, dancer, edge);
        }

        switch (dancer)
        {
            case 0:
                // Kopfhörer.
                painter.Arch(0f, -4f, 68f, 70f, edge, 25f);
                painter.Arch(0f, -4f, 68f, 70f, accent, 12f);
                for (int side = -1; side <= 1; side += 2)
                {
                    painter.RoundRectangle((side * 67f) - 20f, -26f, 40f, 62f, 16f, edge);
                    painter.RoundRectangle((side * 67f) - 13f, -19f, 26f, 48f, 11f, accent);
                }

                break;
            case 1:
                // Hut, der bei jedem Bassschlag ein Stück abhebt.
                float hop = -20f * scene.Kick;
                painter.Polygon([new SKPoint(-50f, -40f + hop), new SKPoint(-42f, -124f + hop), new SKPoint(42f, -124f + hop), new SKPoint(50f, -40f + hop)], edge);
                painter.Polygon([new SKPoint(-42f, -44f + hop), new SKPoint(-35f, -116f + hop), new SKPoint(35f, -116f + hop), new SKPoint(42f, -44f + hop)], accent);
                painter.Rectangle(-41f, -66f + hop, 82f, 18f, edge);
                painter.Line(-76f, -42f + hop, 76f, -42f + hop, edge, 26f);
                painter.Line(-74f, -42f + hop, 74f, -42f + hop, accent, 12f);
                break;
            default:
                painter.Disc(-44f, -44f, 17f, edge);
                painter.Disc(-44f, -44f, 11f, colors.Of(dancer + 4));
                break;
        }
    }

    private static void drawFace(VisualPainter painter, VisualScene scene, int dancer, SKColor edge)
    {
        if (dancer == 1)
        {
            // Sonnenbrille.
            painter.RoundRectangle(-46f, -20f, 40f, 27f, 9f, edge);
            painter.RoundRectangle(6f, -20f, 40f, 27f, 9f, edge);
            painter.Line(-10f, -12f, 10f, -12f, edge, 6f);
            painter.Line(-37f, -13f, -26f, -13f, Fade(SKColors.White, 0.8f), 5f);
            painter.Line(15f, -13f, 26f, -13f, Fade(SKColors.White, 0.8f), 5f);
        }
        else
        {
            bool isBlinking = Wrap((scene.Time * 0.37) + (dancer * 0.4), 1.0) < 0.045f;
            for (int side = -1; side <= 1; side += 2)
            {
                painter.Ellipse(side * 22f, -10f, 8f, isBlinking ? 2f : 11f, edge);
            }
        }

        // Der Mund singt die Mitten mit.
        float opening = 4f + (20f * scene.Sound.Middle);
        painter.Shape(
            path =>
            {
                path.MoveTo(-25f, 15f);
                path.QuadTo(0f, 24f, 25f, 15f);
                path.QuadTo(16f, 22f + (opening * 1.6f), 0f, 22f + (opening * 1.6f));
                path.QuadTo(-16f, 22f + (opening * 1.6f), -25f, 15f);
                path.Close();
            },
            edge);
    }

    // Auf dem ersten Schlag jedes neuen Tanzes regnet es Konfetti.
    private static void drawConfetti(VisualPainter painter, VisualScene scene)
    {
        const float FallSeconds = 3.2f;
        double section = Math.Floor(scene.Beat / (MoveBeats * 2.0));
        float age = (float)(scene.Time - scene.Song.TimeAt(section * MoveBeats * 2.0));
        if (section < 1.0 || age > FallSeconds)
        {
            return;
        }

        SKCanvas canvas = painter.Canvas;
        for (int piece = 0; piece < 90; piece++)
        {
            int seed = (int)(section % 1_000.0 * 100.0) + piece;
            float left = (Noise(seed) * Width) + (Sine((age * 3f) + piece) * 40f);
            float top = -80f - (Noise(seed, 2) * 420f) + (age * (330f + (Noise(seed, 3) * 260f)));
            canvas.Save();
            canvas.Translate(left, top);
            canvas.RotateRadians((age * (2f + (Noise(seed, 4) * 5f))) + piece);
            painter.Rectangle(-11f, -6f, 22f, 12f * MathF.Abs(Sine((age * 7f) + piece)), Fade(scene.Colors.Of(piece), Math.Min(1f, (FallSeconds - age) * 2f)));
            canvas.Restore();
        }
    }

    // Arm oder Bein aus zwei Gliedern: Aus Anfang und Ziel folgt, wo Ellbogen oder Knie liegt.
    private static Limb2 reach(SKPoint start, SKPoint target, float first, float second, bool bendsOutward, bool isLeft)
    {
        float distanceX = target.X - start.X;
        float distanceY = target.Y - start.Y;
        float distance = MathF.Max(1f, MathF.Sqrt((distanceX * distanceX) + (distanceY * distanceY)));
        float reachable = Math.Clamp(distance, Math.Abs(first - second) + 1f, first + second - 0.5f);
        float directionX = distanceX / distance;
        float directionY = distanceY / distance;
        float along = ((first * first) - (second * second) + (reachable * reachable)) / (2f * reachable);
        float aside = MathF.Sqrt(MathF.Max(0f, (first * first) - (along * along)));

        // Knie zeigen nach außen, Ellbogen nach außen und unten.
        float side = isLeft ? 1f : -1f;
        float jointX = start.X + (directionX * along) - (directionY * aside * side);
        float jointY = start.Y + (directionY * along) + (directionX * aside * side);
        float mirroredX = start.X + (directionX * along) + (directionY * aside * side);
        float mirroredY = start.Y + (directionY * along) - (directionX * aside * side);
        bool isFirstBetter = bendsOutward ? (isLeft ? jointX <= mirroredX : jointX >= mirroredX) : jointY + ((isLeft ? -jointX : jointX) * 0.6f) >= mirroredY + ((isLeft ? -mirroredX : mirroredX) * 0.6f);
        return new Limb2(isFirstBetter ? new SKPoint(jointX, jointY) : new SKPoint(mirroredX, mirroredY), new SKPoint(start.X + (directionX * reachable), start.Y + (directionY * reachable)));
    }

    /// <summary>Gelenk und Ende eines Arms oder Beins.</summary>
    private readonly record struct Limb2(SKPoint Joint, SKPoint End);

    /// <summary>Alle Gelenke einer Figur.</summary>
    private readonly record struct Limbs(SKPoint Hip, SKPoint Neck, SKPoint Shoulder, Limb2 Left, Limb2 Right, Limb2 LeftArm, Limb2 RightArm);

    /// <summary>Haltung: Hüfte und Füße vom Boden aus, Hände von der Schulter aus.</summary>
    private readonly record struct Pose(SKPoint Hip, float Lean, SKPoint LeftHand, SKPoint RightHand, SKPoint LeftFoot, SKPoint RightFoot, float HeadTilt, float Jump, float Turn, bool HasGuitar)
    {
        public static Pose Standing { get; } = new(new SKPoint(0f, StandingHip), 0f, new SKPoint(-70f, 140f), new SKPoint(70f, 140f), new SKPoint(-46f, 0f), new SKPoint(46f, 0f), 0f, 0f, 0f, false);

        public static Pose Blend(Pose first, Pose second, float share) => new(
            blend(first.Hip, second.Hip, share), Between(first.Lean, second.Lean, share), blend(first.LeftHand, second.LeftHand, share), blend(first.RightHand, second.RightHand, share),
            blend(first.LeftFoot, second.LeftFoot, share), blend(first.RightFoot, second.RightFoot, share), Between(first.HeadTilt, second.HeadTilt, share), Between(first.Jump, second.Jump, share),
            second.Turn, share < 0.5f ? first.HasGuitar : second.HasGuitar);

        private static SKPoint blend(SKPoint first, SKPoint second, float share) => new(Between(first.X, second.X, share), Between(first.Y, second.Y, share));
    }
}
