using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Kassette: Eine Compact Cassette schwebt räumlich über einem spiegelnden Boden, umkreist von einem Tonband. Die Noten
/// liegen als Lichter auf dem Band und erreichen vorn genau auf ihrem Ton den Tonkopf. Alle acht Takte dreht sie auf die
/// andere Seite. Die Wickel wandern mit der Songposition.
/// </summary>
public sealed class CassetteStyle : VisualStyle
{
    private const float Focus = FloatingPose.Focus;
    private const float FloorY = FloatingPose.FloorY;
    private const float HalfWidth = 390f;
    private const float HalfHeight = 246f;
    private const float HalfDepth = 44f;
    private const float HubX = 164f;
    private const float HubY = -14f;
    private const float FullRoll = 218f;
    private const float EmptyRoll = 74f;
    private const float RingRadius = 660f;
    private const double RingSeconds = 3.0;

    private static readonly SKColor Paper = new(0xF6, 0xEE, 0xDF);
    private static readonly SKColor Tape = new(0x3A, 0x1F, 0x18);

    /// <inheritdoc />
    public override string Identifier => "cassette";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#05030f", "#1b0b3a", "#ff2bd6", "#19e3ff", "#ffb02e", "#8b5cff", "#4dffb8");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        float wallFoot = project(0f, FloorY, 1_300f, isMirrored: false).Y;
        painter.Gradient(0f, 0f, Width, wallFoot, colors.Dark, Mix(colors.Dark, colors.Middle, 0.6f), colors.Middle);
        painter.Rectangle(0f, wallFoot, Width, Height - wallFoot, colors.Dark);
        FloatingPose pose = FloatingPose.At(scene, height: -34f, depth: 90f);

        // Erst alles gespiegelt, darüber der Boden, dann alles noch einmal wirklich.
        drawRoom(painter, scene, pose, isMirrored: true);
        painter.Gradient(0f, wallFoot, Width, Height - wallFoot, Fade(Mix(colors.Dark, colors.Middle, 0.5f), 0.42f), Fade(colors.Dark, 0.6f), Fade(colors.Dark, 0.9f));
        drawFloorShine(painter, scene, wallFoot);
        drawRoom(painter, scene, pose, isMirrored: false);
        drawDust(painter, scene);
    }

    private static SKPoint project(float x, float y, float z, bool isMirrored) => FloatingPose.Project(x, y, z, isMirrored);

    private static void drawRoom(VisualPainter painter, VisualScene scene, FloatingPose pose, bool isMirrored)
    {
        drawNeonWall(painter, scene, isMirrored);
        drawTapeRing(painter, scene, isMirrored, isFront: false);
        drawCassette(painter, scene, pose, isMirrored);
        drawTapeRing(painter, scene, isMirrored, isFront: true);
    }

    // Neonröhren im Halbkreis zeigen das Spektrum, dahinter pulsiert ein großer Leuchtring.
    private static void drawNeonWall(VisualPainter painter, VisualScene scene, bool isMirrored)
    {
        const int TubeCount = 48;
        VisualColors colors = scene.Colors;
        painter.IsAdditive = true;
        SKPoint center = project(0f, -40f, 800f, isMirrored);
        float radius = (520f + (34f * scene.Kick)) * Focus / (Focus + 800f);
        float ringLight = 0.45f + (0.4f * scene.Sound.Bass) + (0.15f * scene.Kick);
        painter.Glow(center.X, center.Y, radius * 1.9f, colors.Of(3), 0.3f + (0.3f * scene.Sound.Level));

        // Der Ring steckt im Boden: Unterhalb ist nur sein Spiegelbild zu sehen.
        float floorRow = project(0f, FloorY, 800f, isMirrored).Y;
        painter.Canvas.Save();
        painter.Canvas.ClipRect(isMirrored ? new SKRect(0f, floorRow, Width, Height) : new SKRect(0f, 0f, Width, floorRow));
        painter.Circle(center.X, center.Y, radius, Fade(colors.Of(0), ringLight * 0.16f), 54f);
        painter.Circle(center.X, center.Y, radius, Fade(colors.Of(0), ringLight * 0.35f), 24f);
        painter.Circle(center.X, center.Y, radius, Fade(Mix(colors.Of(0), SKColors.White, 0.65f), ringLight), 8f);
        painter.Canvas.Restore();
        for (int tube = 0; tube < TubeCount; tube++)
        {
            float side = ((tube + 0.5f) / TubeCount * 2f) - 1f;
            (float sine, float cosine) = MathF.SinCos(side * 1.12f);
            float energy = scene.Sound.Bands[(int)((1f - Math.Abs(side)) * 50f)];
            float x = sine * 1_620f;
            float z = (cosine * 1_500f) - 200f;
            float height = 40f + (430f * energy);
            SKPoint foot = project(x, FloorY, z, isMirrored);
            SKPoint top = project(x, FloorY - height, z, isMirrored);
            float size = Focus / (Focus + z);
            SKColor color = Mix(colors.Of(1), colors.Of(3), Math.Abs(side));
            painter.Line(foot, top, Fade(color, 0.12f + (0.12f * energy)), Fade(color, 0.12f + (0.12f * energy)), 34f * size);
            painter.Line(foot, top, Fade(color, 0.55f), Fade(color, 0.7f), 13f * size);
            painter.Line(foot, top, Fade(SKColors.White, 0.3f), Fade(SKColors.White, 0.45f + (0.5f * energy)), 4.5f * size);
        }

        painter.IsAdditive = false;
    }

    // Das Tonband kreist waagerecht um die Kassette. Der Tonkopf ist vorn in der Mitte: Dort ist ein Licht, wenn sein Ton klingt.
    private static void drawTapeRing(VisualPainter painter, VisualScene scene, bool isMirrored, bool isFront)
    {
        const int StepCount = 40;
        VisualColors colors = scene.Colors;
        Span<SKPoint> upper = stackalloc SKPoint[StepCount + 1];
        Span<SKPoint> lower = stackalloc SKPoint[StepCount + 1];
        Span<SKPoint> band = stackalloc SKPoint[(StepCount + 1) * 2];
        for (int step = 0; step <= StepCount; step++)
        {
            float angle = (((step / (float)StepCount) - 0.5f) * MathF.PI) + (isFront ? 0f : MathF.PI);
            upper[step] = onRing(scene, angle, -26f, isMirrored);
            lower[step] = onRing(scene, angle, 26f, isMirrored);
            band[step] = upper[step];
            band[^(step + 1)] = lower[step];
        }

        painter.Polygon(band, new SKPoint(300f, 0f), new SKPoint(1_620f, 0f), Fade(Tape, 0.9f), Fade(Mix(Tape, colors.Of(3), 0.4f), 0.62f), Fade(Tape, 0.9f));
        painter.IsAdditive = true;
        SKColor edge = Mix(colors.Of(3), colors.Of(0), 0.4f);
        painter.Polyline(upper, Fade(edge, 0.25f), 11f);
        painter.Polyline(lower, Fade(edge, 0.25f), 11f);
        painter.Polyline(upper, Fade(Mix(edge, SKColors.White, 0.4f), 0.8f), 3f);
        painter.Polyline(lower, Fade(Mix(edge, SKColors.White, 0.4f), 0.8f), 3f);
        foreach (VisualNote note in scene.Song.NotesStarting(scene.Time - RingSeconds, scene.Time + RingSeconds))
        {
            double ahead = note.Time - scene.Time;
            float angle = (float)(ahead / RingSeconds * Math.PI);
            if (MathF.Cos(angle) >= 0f != isFront)
            {
                continue;
            }

            float light = ahead > 0.0 ? 0f : (float)Math.Exp(ahead / 0.35);
            float strength = Math.Clamp((MathF.PI - Math.Abs(angle)) * 2f, 0f, 1f) * (ahead > 0.0 ? 0.75f : 0.4f + (0.6f * light));
            float size = Focus / (Focus - (MathF.Cos(angle) * RingRadius));
            SKPoint place = onRing(scene, angle, (0.5f - scene.Song.PitchShare(note.Pitch)) * 40f, isMirrored);
            SKColor color = colors.Of(note.Part);
            painter.Glow(place.X, place.Y, (22f + (62f * light)) * size, color, strength * (1f - (0.5f * light)));
            painter.Disc(place.X, place.Y, (4.5f + (5f * light)) * size, Fade(Mix(color, SKColors.White, 0.55f), strength));
        }

        painter.IsAdditive = false;
    }

    private static SKPoint onRing(VisualScene scene, float angle, float offset, bool isMirrored)
    {
        (float sine, float cosine) = MathF.SinCos(angle);
        float wave = Sine((angle * 3.0) + (scene.Time * 0.9)) * 16f * (1f - MathF.Max(0f, cosine));
        return project(sine * RingRadius * 1.12f, 196f + wave + offset + (sine * 26f), -cosine * RingRadius, isMirrored);
    }

    private static void drawCassette(VisualPainter painter, VisualScene scene, FloatingPose pose, bool isMirrored)
    {
        const int SlabCount = 14;
        VisualColors colors = scene.Colors;
        SKCanvas canvas = painter.Canvas;
        float beat = 0.45f + (0.35f * scene.Sound.Level) + (0.3f * scene.Kick);
        SKPoint middle = project(pose.X, pose.Y, pose.Z + 200f, isMirrored);
        painter.IsAdditive = true;
        painter.Glow(middle.X, middle.Y, 640f, colors.Of(0), 0.18f + (0.3f * scene.Kick));
        painter.IsAdditive = false;

        // Der Körper besteht aus hintereinander liegenden Scheiben; so stimmen die runden Kanten aus jedem Winkel.
        for (int slab = SlabCount; slab >= 0; slab--)
        {
            float depth = Between(-HalfDepth, HalfDepth, slab / (float)SlabCount);
            bool isSeam = slab == SlabCount / 2;
            enter(depth);
            painter.RoundRectangle(-HalfWidth, -HalfHeight, HalfWidth * 2f, HalfHeight * 2f, 24f, isSeam ? SKColors.Black : Mix(colors.Middle, SKColors.White, 0.1f + (0.05f * (slab % 2))));
            if (slab == SlabCount || slab == 0)
            {
                painter.IsAdditive = true;
                SKColor tint = slab == 0 ? colors.Of(1) : colors.Of(0);
                painter.Outline(bodyOutline, Fade(tint, beat * 0.22f), 26f);
                painter.Outline(bodyOutline, Fade(tint, beat * 0.5f), 11f);
                painter.IsAdditive = false;
            }

            canvas.Restore();
        }

        enter(-HalfDepth);
        drawFace(painter, scene, pose);
        canvas.Restore();

        // Der verdickte Rand am Bandfenster steht ein Stück vor.
        for (int slab = 0; slab < 4; slab++)
        {
            enter(-HalfDepth - 4f - (slab * 4f));
            ReadOnlySpan<SKPoint> foot = [new(-262f, HalfHeight - 3f), new(-236f, 142f), new(236f, 142f), new(262f, HalfHeight - 3f)];
            painter.Polygon(foot, new SKPoint(0f, 142f), new SKPoint(0f, HalfHeight), Mix(colors.Middle, SKColors.White, slab == 3 ? 0.2f : 0.3f), Mix(colors.Dark, colors.Middle, 0.7f));
            if (slab == 3)
            {
                drawFoot(painter, scene, foot);
            }

            canvas.Restore();
        }

        enter(-HalfDepth - 1f);
        drawGleam(painter, scene, pose);
        canvas.Restore();

        void enter(float depth)
        {
            canvas.Save();
            canvas.Concat(pose.Plane(depth, isMirrored));
        }
    }

    private static void bodyOutline(SKPathBuilder path) => path.AddRoundRect(new SKRect(-HalfWidth, -HalfHeight, HalfWidth, HalfHeight), 24f, 24f);

    private static void drawFace(VisualPainter painter, VisualScene scene, FloatingPose pose)
    {
        VisualColors colors = scene.Colors;
        painter.Polygon(
            [new SKPoint(-HalfWidth + 7f, -HalfHeight + 7f), new SKPoint(HalfWidth - 7f, -HalfHeight + 7f), new SKPoint(HalfWidth - 7f, HalfHeight - 7f), new SKPoint(-HalfWidth + 7f, HalfHeight - 7f)],
            new SKPoint(-HalfWidth, -HalfHeight), new SKPoint(HalfWidth, HalfHeight), Mix(colors.Middle, SKColors.White, 0.13f), Mix(colors.Middle, colors.Dark, 0.5f), Mix(colors.Middle, SKColors.White, 0.07f));
        foreach ((float screwX, float screwY) in (ReadOnlySpan<(float, float)>)[(-366f, -222f), (366f, -222f), (-366f, 222f), (366f, 222f)])
        {
            painter.Sphere(screwX, screwY, 12f, SKColors.White, new SKColor(0x8D, 0x90, 0xA3), new SKColor(0x2C, 0x2D, 0x3A));
            painter.Line(screwX - 7f, screwY - 4f, screwX + 7f, screwY + 4f, new SKColor(0x18, 0x18, 0x22), 3f);
        }

        // Etikett: oben der Titel auf Papier, darunter Streifen in den Farben der Farbwelt.
        painter.RoundRectangle(-340f, -214f, 680f, 334f, 16f, Paper);
        for (int stripe = 0; stripe < 5; stripe++)
        {
            painter.Rectangle(-340f, -106f + (stripe * 40f), 680f, 41f, colors.Of(stripe switch { 0 => 2, 1 => 0, 2 => 3, 3 => 1, _ => 4 }));
        }

        painter.Rectangle(-250f, -136f, 560f, 3f, Fade(SKColors.Black, 0.35f));
        painter.RoundRectangle(-322f, -198f, 56f, 62f, 8f, Mix(colors.Dark, SKColors.Black, 0.4f));
        painter.Text(pose.IsSideB ? "B" : "A", -294f, -148f, 50f, 44f, Paper);
        painter.Text(scene.Title.Length == 0 ? "AF.MIXER" : scene.Title.ToUpper(CultureInfo.CurrentCulture), 30f, -148f, 50f, 540f, Mix(colors.Dark, SKColors.Black, 0.4f));
        drawWindow(painter, scene, pose);

        // Aussteuerung als Leuchtstreifen am unteren Rand des Etiketts.
        for (int light = 0; light < 34; light++)
        {
            float energy = scene.Sound.Bands[(int)(Math.Abs(light - 16.5f) * 2.4f)];
            float height = 4f + (22f * energy);
            painter.Rectangle(-323f + (light * 19f), 113f - height, 12f, height, Mix(colors.Dark, SKColors.White, 0.15f + (0.85f * energy)));
        }
    }

    private static void drawWindow(VisualPainter painter, VisualScene scene, FloatingPose pose)
    {
        const float WindowHalfWidth = 254f;
        const float WindowHalfHeight = 74f;
        VisualColors colors = scene.Colors;
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        using SKPathBuilder windowBuilder = new();
        windowOutline(windowBuilder);
        using SKPath window = windowBuilder.Detach();
        canvas.ClipPath(window, SKClipOperation.Intersect, antialias: true);
        painter.Rectangle(-WindowHalfWidth, HubY - WindowHalfHeight, WindowHalfWidth * 2f, WindowHalfHeight * 2f, Mix(colors.Dark, SKColors.Black, 0.5f));

        // Die Wickel liegen tiefer im Gehäuse: Beim Drehen verschieben sie sich gegen das Fenster.
        canvas.Translate(pose.ParallaxX * 26f, pose.ParallaxY * 26f);
        (float supply, float takeUp) = rolls(scene);
        drawRoll(painter, scene, -HubX, pose.IsSideB ? takeUp : supply);
        drawRoll(painter, scene, HubX, pose.IsSideB ? supply : takeUp);
        (float supplyAngle, float takeUpAngle) = angles(scene, supply, takeUp);
        float direction = pose.IsSideB ? 1f : -1f;
        drawHub(painter, scene, -HubX, direction * (pose.IsSideB ? takeUpAngle : supplyAngle));
        drawHub(painter, scene, HubX, direction * (pose.IsSideB ? supplyAngle : takeUpAngle));
        canvas.Restore();

        painter.IsAdditive = true;
        SKColor neon = colors.Of(1);
        float strength = 0.5f + (0.5f * scene.Sound.Middle);
        painter.Outline(windowOutline, Fade(neon, strength * 0.3f), 20f);
        painter.IsAdditive = false;
        painter.Outline(windowOutline, Mix(neon, SKColors.White, 0.35f + (0.4f * scene.Snare)), 6f);

        static void windowOutline(SKPathBuilder path) => path.AddRoundRect(
            new SKRect(-WindowHalfWidth, HubY - WindowHalfHeight, WindowHalfWidth, HubY + WindowHalfHeight), WindowHalfHeight, WindowHalfHeight);
    }

    // Halbmesser der Wickel: Die Fläche des Bandes bleibt gleich, sie wandert von links nach rechts.
    private static (float Supply, float TakeUp) rolls(VisualScene scene)
    {
        float progress = (float)Math.Clamp(scene.Time / tapeSeconds(scene), 0.0, 1.0);
        const float Area = (FullRoll * FullRoll) - (EmptyRoll * EmptyRoll);
        return (MathF.Sqrt((FullRoll * FullRoll) - (progress * Area)), MathF.Sqrt((EmptyRoll * EmptyRoll) + (progress * Area)));
    }

    private static double tapeSeconds(VisualScene scene) => scene.Song.Duration > 1.0 ? scene.Song.Duration : 240.0;

    // Das Band läuft überall gleich schnell, ein voller Wickel dreht also langsamer. Das Integral dazu lässt sich angeben.
    private static (float Supply, float TakeUp) angles(VisualScene scene, float supply, float takeUp)
    {
        const double TapeSpeed = 260.0;
        const double Area = (FullRoll * FullRoll) - (EmptyRoll * EmptyRoll);
        double factor = 2.0 * TapeSpeed * tapeSeconds(scene) / Area;
        return ((float)(factor * (FullRoll - supply) % Math.Tau), (float)(factor * (takeUp - EmptyRoll) % Math.Tau));
    }

    private static void drawRoll(VisualPainter painter, VisualScene scene, float centerX, float radius)
    {
        painter.Sphere(centerX, HubY, radius, Mix(Tape, SKColors.White, 0.22f), Tape, Mix(Tape, SKColors.Black, 0.35f));
        for (int winding = 0; winding < 9; winding++)
        {
            float distance = EmptyRoll + ((radius - EmptyRoll) * (winding + 1) / 9f);
            painter.Circle(centerX, HubY, distance, Fade(Mix(Tape, scene.Colors.Of(winding), 0.55f), 0.25f + (0.5f * scene.Sound.Bands[winding * 5])), 2f);
        }
    }

    private static void drawHub(VisualPainter painter, VisualScene scene, float centerX, float angle)
    {
        SKCanvas canvas = painter.Canvas;
        painter.Disc(centerX, HubY, 62f, new SKColor(0xE9, 0xE6, 0xF2));
        painter.Circle(centerX, HubY, 60f, new SKColor(0x9A, 0x96, 0xAE), 4f);
        canvas.Save();
        canvas.Translate(centerX, HubY);
        canvas.RotateRadians(angle);
        painter.Disc(0f, 0f, 41f, Mix(scene.Colors.Dark, SKColors.Black, 0.5f));
        for (int tooth = 0; tooth < 6; tooth++)
        {
            canvas.RotateDegrees(60f);
            painter.RoundRectangle(-6f, -44f, 12f, 21f, 3f, new SKColor(0xE9, 0xE6, 0xF2));
            painter.RoundRectangle(-5f, -57f, 10f, 9f, 4f, tooth == 0 ? scene.Colors.Of(0) : new SKColor(0xB5, 0xB1, 0xC8));
        }

        canvas.Restore();
        painter.IsAdditive = true;
        painter.Glow(centerX, HubY, 52f, scene.Colors.Of(1), 0.35f + (0.6f * scene.Kick));
        painter.IsAdditive = false;
    }

    private static void drawFoot(VisualPainter painter, VisualScene scene, ReadOnlySpan<SKPoint> foot)
    {
        VisualColors colors = scene.Colors;
        painter.IsAdditive = true;
        painter.Polyline(foot, Fade(colors.Of(0), 0.3f + (0.4f * scene.Kick)), 9f);
        painter.IsAdditive = false;
        painter.Polyline(foot, Mix(colors.Of(0), SKColors.White, 0.45f), 3f);
        SKColor hole = Mix(colors.Dark, SKColors.Black, 0.5f);
        painter.Disc(-180f, 206f, 17f, hole);
        painter.Disc(180f, 206f, 17f, hole);
        painter.RoundRectangle(-112f, 192f, 26f, 26f, 5f, hole);
        painter.RoundRectangle(86f, 192f, 26f, 26f, 5f, hole);
        painter.Sphere(0f, 190f, 11f, SKColors.White, new SKColor(0x8D, 0x90, 0xA3), new SKColor(0x2C, 0x2D, 0x3A));
    }

    // Spiegelungen des Raums auf dem Gehäuse: Lichtbahnen, die beim Drehen über die Fläche wandern.
    private static void drawGleam(VisualPainter painter, VisualScene scene, FloatingPose pose)
    {
        VisualColors colors = scene.Colors;
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        using SKPathBuilder clipBuilder = new();
        bodyOutline(clipBuilder);
        using SKPath clip = clipBuilder.Detach();
        canvas.ClipPath(clip, SKClipOperation.Intersect, antialias: true);
        painter.IsAdditive = true;
        float shift = (pose.ParallaxX * 1_500f) + (pose.ParallaxY * 500f);
        drawBeam(shift - 120f, 150f, SKColors.White, 0.2f);
        drawBeam(shift + 60f, 34f, SKColors.White, 0.16f);
        drawBeam(shift + 520f, 210f, colors.Of(1), 0.24f);
        drawBeam(shift - 620f, 210f, colors.Of(0), 0.24f);
        painter.IsAdditive = false;
        canvas.Restore();
        painter.Outline(bodyOutline, Mix(colors.Of(1), SKColors.White, 0.45f), 3.5f);

        void drawBeam(float center, float width, SKColor color, float opacity) => painter.Polygon(
            [new SKPoint(center + 130f, -HalfHeight), new SKPoint(center + 130f + width, -HalfHeight), new SKPoint(center - 130f + width, HalfHeight), new SKPoint(center - 130f, HalfHeight)],
            new SKPoint(0f, -HalfHeight), new SKPoint(0f, HalfHeight), Fade(color, opacity), Fade(color, opacity * 0.35f), Fade(color, opacity * 0.7f));
    }

    private static void drawFloorShine(VisualPainter painter, VisualScene scene, float wallFoot)
    {
        painter.IsAdditive = true;
        painter.Line(new SKPoint(0f, wallFoot), new SKPoint(960f, wallFoot), Fade(scene.Colors.Of(3), 0.1f), Fade(scene.Colors.Of(1), 0.6f), 3f);
        painter.Line(new SKPoint(960f, wallFoot), new SKPoint(Width, wallFoot), Fade(scene.Colors.Of(1), 0.6f), Fade(scene.Colors.Of(3), 0.1f), 3f);
        for (int streak = 0; streak < 26; streak++)
        {
            // Feine, zur Kamera hin breitere Glanzstreifen: der Boden ist poliert, nicht vollkommen glatt.
            float share = streak / 26f;
            float center = 960f + (Sine((streak * 2.4) + (scene.Time * 0.25)) * 620f);
            float half = 90f + (Noise(streak) * 340f);
            float row = wallFoot + 6f + (share * share * (Height - wallFoot));
            painter.Ellipse(center, row, half, 1f + (share * 3f), Fade(scene.Colors.Of(streak), 0.07f + (0.1f * scene.Sound.Level)));
        }

        painter.IsAdditive = false;
    }

    private static void drawDust(VisualPainter painter, VisualScene scene)
    {
        painter.IsAdditive = true;
        for (int speck = 0; speck < 60; speck++)
        {
            float depth = Noise(speck, 4);
            painter.Glow(
                Wrap((Noise(speck) * Width) + (scene.Time * (6.0 + (22.0 * depth))), Width), (Noise(speck, 2) * 900f) + (Sine((scene.Time * 0.5) + speck) * 24f),
                4f + (depth * 9f), scene.Colors.Of(speck), 0.25f + (0.45f * scene.Hat));
        }

        painter.IsAdditive = false;
    }
}
