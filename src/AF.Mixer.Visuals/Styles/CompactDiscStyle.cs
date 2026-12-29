using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// CD: Eine schillernde Scheibe schwebt über Wasser, durch das Tore aus Licht heranziehen. Die Noten liegen als Spuren auf
/// der CD und leuchten auf, wenn der Laser sie genau auf ihrem Ton abtastet. Alle acht Takte dreht sie sich: eine Seite
/// zeigt den Regenbogen, die andere den Titel.
/// </summary>
public sealed class CompactDiscStyle : VisualStyle
{
    private const float FloorY = FloatingPose.FloorY;
    private const float Focus = FloatingPose.Focus;
    private const float Radius = 296f;
    private const float DataOuter = 284f;
    private const float DataInner = 122f;
    private const float HoleRadius = 38f;
    private const float HalfDepth = 5f;

    // Eine Umdrehung der Notenspuren; bis zu drei Viertel davon liegen vor dem Laser.
    private const double TurnSeconds = 4.8;
    private const double AheadSeconds = TurnSeconds * 0.72;
    private const double BehindSeconds = TurnSeconds * 0.24;

    private static readonly SKColor Silver = new(0xC8, 0xD2, 0xE2);

    /// <inheritdoc />
    public override string Identifier => "disc";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#010a17", "#06385a", "#27e6ff", "#4d7dff", "#ff5ad0", "#ffd95c", "#4dffb0");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        float shore = FloatingPose.Project(0f, FloorY, 3_400f, isMirrored: false).Y;
        painter.Gradient(0f, 0f, Width, shore, colors.Dark, Mix(colors.Dark, colors.Middle, 0.7f), Mix(colors.Middle, colors.Of(0), 0.35f));
        painter.Gradient(0f, shore, Width, Height - shore, Mix(colors.Middle, colors.Of(0), 0.2f), Mix(colors.Dark, colors.Middle, 0.5f), colors.Dark);
        FloatingPose pose = FloatingPose.At(scene, height: -52f, depth: 60f);

        // Erst alles gespiegelt, darüber das Wasser, dann alles noch einmal wirklich.
        drawGates(painter, scene, isMirrored: true);
        drawDisc(painter, scene, pose, isMirrored: true);
        painter.Gradient(0f, shore, Width, Height - shore, Fade(colors.Middle, 0.25f), Fade(Mix(colors.Dark, colors.Middle, 0.4f), 0.55f), Fade(colors.Dark, 0.82f));
        drawWater(painter, scene, shore);
        painter.IsAdditive = true;
        painter.Glow(960f, shore, 900f, colors.Of(0), 0.18f + (0.17f * scene.Sound.Level));
        painter.IsAdditive = false;
        drawGates(painter, scene, isMirrored: false);
        drawFans(painter, scene, pose);
        drawBubbles(painter, scene, isFront: false);
        drawLaser(painter, scene, pose);
        drawDisc(painter, scene, pose, isMirrored: false);
        drawBubbles(painter, scene, isFront: true);
    }

    // Tore aus Licht ziehen heran. Jedes trägt das Spektrum des Augenblicks, in dem es hinten erschienen ist.
    private static void drawGates(VisualPainter painter, VisualScene scene, bool isMirrored)
    {
        const int GateCount = 17;
        const int PointCount = 65;
        const float FarDepth = 3_300f;
        const float NearDepth = -700f;
        const float GateRadius = 880f;
        const float CenterY = -30f;
        const double GateBeats = 1.0;
        VisualColors colors = scene.Colors;
        double newest = Math.Floor(scene.Beat / GateBeats);
        float phase = (float)((scene.Beat / GateBeats) - newest);
        float foot = MathF.Asin((FloorY - CenterY) / GateRadius);
        Span<SKPoint> arch = stackalloc SKPoint[PointCount];
        painter.IsAdditive = true;
        for (int gate = GateCount - 1; gate >= 0; gate--)
        {
            // Gate 0 ist das jüngste, ganz hinten; die vorderen verblassen, bevor sie die Kamera erreichen.
            float age = (gate + phase) / GateCount;
            float depth = Between(FarDepth, NearDepth, age);
            double born = scene.Song.TimeAt(Math.Max(0.0, newest - gate) * GateBeats);
            ReadOnlySpan<float> bands = scene.History.At(scene.History.Clock - Math.Max(0.0, scene.Time - born));
            float light = Math.Min(1f, age * 5f) * Math.Min(1f, (1f - age) * 3.2f);
            for (int point = 0; point < PointCount; point++)
            {
                float share = point / (float)(PointCount - 1);
                float angle = foot + (share * (-MathF.PI - (foot * 2f)));
                float reach = GateRadius + (120f * smoothed(bands, Math.Abs(share - 0.5f) * 100f) * MathF.Sin(share * MathF.PI));
                (float sine, float cosine) = MathF.SinCos(angle);

                // Oben ein Bogen, unten gerade Pfosten bis ins Wasser.
                float across = sine > 0f ? MathF.CopySign(reach, cosine) : cosine * reach;
                arch[point] = FloatingPose.Project(across, Math.Min(FloorY, CenterY + (sine * reach)), depth, isMirrored);
            }

            float size = Focus / (Focus + depth);
            SKColor color = colors.Of((int)((long)newest - gate + 1_000) % 5);
            bool isStrong = ((long)newest - gate) % 4 == 0;
            float strength = light * (isStrong ? 1f : 0.55f) * (0.6f + (0.4f * scene.Sound.Level));
            painter.Polyline(arch, Fade(color, strength * 0.2f), 34f * size);
            painter.Polyline(arch, Fade(Mix(color, SKColors.White, 0.35f), strength * 0.85f), (isStrong ? 8f : 4f) * size);
        }

        painter.IsAdditive = false;
    }

    // Mittel über benachbarte Bänder: Die Bögen sollen schwingen, nicht zacken.
    private static float smoothed(ReadOnlySpan<float> bands, float place)
    {
        int band = Math.Clamp((int)place, 2, SoundFrame.BandCount - 4);
        float share = Math.Clamp(place - band, 0f, 1f);
        return Between(bands[band - 2] + bands[band - 1] + bands[band] + bands[band + 1] + bands[band + 2], bands[band - 1] + bands[band] + bands[band + 1] + bands[band + 2] + bands[band + 3], share) / 5f;
    }

    // Jeder Bassschlag wirft einen Ring ins Wasser, dazu feine Wellen.
    private static void drawWater(VisualPainter painter, VisualScene scene, float shore)
    {
        const float RippleSeconds = 2.2f;
        const int PointCount = 61;
        VisualColors colors = scene.Colors;
        Span<SKPoint> ripple = stackalloc SKPoint[PointCount];
        painter.IsAdditive = true;
        foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Kicks, scene.Time - RippleSeconds, scene.Time + 1e-4))
        {
            float age = (float)(scene.Time - hit.Time) / RippleSeconds;
            for (int ring = 0; ring < 2; ring++)
            {
                float reach = 90f + (690f * EaseOut(age)) - (ring * 60f);
                for (int point = 0; point < PointCount; point++)
                {
                    (float sine, float cosine) = MathF.SinCos(point / (float)(PointCount - 1) * MathF.Tau);
                    ripple[point] = FloatingPose.Project(cosine * reach, FloorY, Math.Max(-900f, 60f + (sine * reach)), isMirrored: false);
                }

                painter.Polyline(ripple, Fade(colors.Of(ring), (1f - age) * (ring == 0 ? 0.55f : 0.3f)), 6f * (1f - (age * 0.6f)));
            }
        }

        for (int wave = 0; wave < 34; wave++)
        {
            float share = wave / 34f;
            float row = shore + 4f + (share * share * (Height - shore));
            float center = Wrap((Noise(wave) * 2_400.0) + (scene.Time * (20.0 + (60.0 * share))), 2_400.0) - 240f;
            painter.Ellipse(center, row + (Sine((scene.Time * 1.7) + wave) * 3f), 60f + (Noise(wave, 2) * 260f), 1f + (share * 3f), Fade(Mix(colors.Of(0), SKColors.White, 0.4f), 0.06f + (0.12f * scene.Sound.Level)));
        }

        painter.IsAdditive = false;
    }

    // Die CD wirft ihren Regenbogen in den Raum; die Fächer wandern mit ihrer Neigung.
    private static void drawFans(VisualPainter painter, VisualScene scene, FloatingPose pose)
    {
        const int BeamCount = 20;
        const float Reach = 1_500f;
        SKPoint center = FloatingPose.Project(pose.X, pose.Y, pose.Z, isMirrored: false);

        // Steht die Scheibe beim Wenden auf der Kante, wirft sie kein Licht.
        float facing = Math.Clamp((1f - Math.Abs(pose.ParallaxX)) * 2.2f, 0f, 1f);
        painter.IsAdditive = true;
        for (int beam = 0; beam < BeamCount; beam++)
        {
            float energy = scene.Sound.Bands[beam * 3];
            float angle = (beam % 2 == 0 ? 0f : MathF.PI) - 0.5f + (pose.ParallaxX * 1.6f) + ((beam / 2) - 4.5f) * 0.085f;
            (float sine, float cosine) = MathF.SinCos(angle);
            SKPoint end = new(center.X + (cosine * Reach), center.Y + (sine * Reach));
            SKPoint start = new(center.X + (cosine * 210f), center.Y + (sine * 210f));
            const float Half = 96f;
            const float StartHalf = 13f;
            SKColor color = scene.Colors.Of(beam / 2);
            painter.Polygon(
                [
                    new SKPoint(start.X - (sine * StartHalf), start.Y + (cosine * StartHalf)), new SKPoint(end.X - (sine * Half), end.Y + (cosine * Half)),
                    new SKPoint(end.X + (sine * Half), end.Y - (cosine * Half)), new SKPoint(start.X + (sine * StartHalf), start.Y - (cosine * StartHalf)),
                ],
                start, end, Fade(color, facing * (0.05f + (0.3f * energy))), Fade(color, facing * (0.02f + (0.09f * energy))), Fade(color, 0f));
        }

        painter.IsAdditive = false;
    }

    // Der Abtaststrahl steigt aus dem Wasser zum unteren Rand der CD.
    private static void drawLaser(VisualPainter painter, VisualScene scene, FloatingPose pose)
    {
        SKPoint source = FloatingPose.Project(0f, FloorY, pose.Z - 20f, isMirrored: false);
        SKPoint rim = pose.Plane(0f, isMirrored: false).MapPoint(new SKPoint(0f, DataOuter));
        SKColor color = scene.Colors.Of(2);
        float strength = 0.6f + (0.4f * scene.Kick);
        painter.IsAdditive = true;
        painter.Glow(source.X, source.Y, 150f, color, strength);
        painter.Line(source, rim, Fade(color, strength * 0.35f), Fade(color, strength * 0.35f), 24f);
        painter.Line(source, rim, Fade(SKColors.White, strength), Fade(Mix(color, SKColors.White, 0.5f), strength), 5f);
        painter.IsAdditive = false;
    }

    private static void drawDisc(VisualPainter painter, VisualScene scene, FloatingPose pose, bool isMirrored)
    {
        const int SlabCount = 4;
        VisualColors colors = scene.Colors;
        SKCanvas canvas = painter.Canvas;
        SKPoint middle = FloatingPose.Project(pose.X, pose.Y, pose.Z + 60f, isMirrored);
        painter.IsAdditive = true;
        painter.Glow(middle.X, middle.Y, 560f, colors.Of(0), 0.14f + (0.28f * scene.Kick));
        painter.IsAdditive = false;

        // Der Rand aus klarem Kunststoff: ein paar Scheiben hintereinander.
        for (int slab = SlabCount; slab > 0; slab--)
        {
            enter(Between(-HalfDepth, HalfDepth, slab / (float)SlabCount));
            painter.Circle(0f, 0f, Radius - 3f, Fade(Mix(colors.Of(0), SKColors.White, 0.4f), 0.75f), 6f);
            painter.Circle(0f, 0f, HoleRadius + 2f, Fade(Silver, 0.8f), 4f);
            canvas.Restore();
        }

        enter(-HalfDepth);
        canvas.Save();
        using SKPathBuilder holeBuilder = new();
        holeBuilder.AddCircle(0f, 0f, HoleRadius);
        using SKPath hole = holeBuilder.Detach();
        canvas.ClipPath(hole, SKClipOperation.Difference, antialias: true);
        painter.Disc(0f, 0f, Radius, Fade(Mix(colors.Middle, SKColors.White, 0.45f), 0.55f));
        if (pose.IsSideB)
        {
            drawLabel(painter, scene);
        }
        else
        {
            drawRainbow(painter, scene, pose);
        }

        drawHub(painter, scene);
        drawTracks(painter, scene, pose.IsSideB);
        drawGleam(painter, pose);
        canvas.Restore();

        painter.IsAdditive = true;
        painter.Circle(0f, 0f, Radius - 2f, Fade(colors.Of(0), 0.25f + (0.4f * scene.Kick)), 16f);
        painter.IsAdditive = false;
        painter.Circle(0f, 0f, Radius - 2f, Fade(SKColors.White, 0.85f), 3f);
        painter.Circle(0f, 0f, HoleRadius + 1f, Fade(SKColors.White, 0.8f), 3f);
        canvas.Restore();

        void enter(float depth)
        {
            canvas.Save();
            canvas.Concat(pose.Plane(depth, isMirrored));
        }
    }

    // Beugung an den Rillen: Vier Lichtkeile laufen durch alle Farben. Sie hängen am Licht und nicht an der Scheibe und
    // wandern deshalb, wenn sie sich neigt; von innen nach außen verschieben sich die Farben.
    private static void drawRainbow(VisualPainter painter, VisualScene scene, FloatingPose pose)
    {
        const int RingCount = 14;
        const int StopCount = 73;
        Span<SKColor> sweep = stackalloc SKColor[StopCount];
        ReadOnlySpan<float> wedges = [-0.75f + (pose.ParallaxX * 2.6f), 0.95f - (pose.ParallaxX * 1.7f) + pose.ParallaxY];
        ReadOnlySpan<float> widths = [0.62f, 0.4f];
        for (int ring = 0; ring < RingCount; ring++)
        {
            float share = ring / (float)(RingCount - 1);
            float energy = scene.Sound.Bands[(int)((1f - share) * 44f)];
            for (int stop = 0; stop < StopCount; stop++)
            {
                float angle = stop / (float)(StopCount - 1) * MathF.Tau;
                float shade = 0.62f + (0.24f * MathF.Cos((angle * 2f) - (pose.ParallaxX * 4f)));
                SKColor color = Mix(scene.Colors.Dark, Silver, shade);
                float brightest = 0f;
                for (int wedge = 0; wedge < 2; wedge++)
                {
                    // Gegenüber liegt immer das Spiegelbild des Keils.
                    float offset = MathF.IEEERemainder(angle - wedges[wedge] - (share * 0.22f), MathF.PI) / widths[wedge];
                    float light = MathF.Exp(-offset * offset);
                    float hue = (offset * 2.1f) + (share * 1.6f) + 15f;
                    SKColor rainbow = Mix(scene.Colors.Of((int)hue), scene.Colors.Of((int)hue + 1), hue - MathF.Floor(hue));
                    color = Mix(color, rainbow, Math.Min(1f, light * 1.5f));
                    brightest = Math.Max(brightest, light);
                }

                sweep[stop] = Mix(color, SKColors.White, brightest * brightest * brightest * (0.1f + (0.35f * energy)));
            }

            sweep[^1] = sweep[0];
            painter.SweepDisc(0f, 0f, Between(DataOuter, DataInner + 8f, share), sweep);
        }

        // Feine Rillen.
        for (int groove = 0; groove < 20; groove++)
        {
            painter.Circle(0f, 0f, DataInner + (groove * 8.2f), Fade(SKColors.Black, 0.09f), 1.2f);
        }
    }

    private static void drawLabel(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        SKColor ink = Mix(colors.Dark, SKColors.Black, 0.3f);
        SKCanvas canvas = painter.Canvas;
        painter.Disc(0f, 0f, DataOuter + 4f, new SKColor(0xF2, 0xF6, 0xFB));
        canvas.Save();
        using SKPathBuilder printBuilder = new();
        printBuilder.AddCircle(0f, 0f, DataOuter + 4f);
        using SKPath print = printBuilder.Detach();
        canvas.ClipPath(print, SKClipOperation.Intersect, antialias: true);
        for (int band = 0; band < 5; band++)
        {
            // Schwungvolle Bögen in den Farben der Farbwelt.
            painter.Circle(-190f, 330f, 300f - (band * 34f), colors.Of(band), 35f);
        }

        canvas.Restore();
        painter.Text(scene.Title.Length == 0 ? "AF.MIXER" : scene.Title.ToUpper(CultureInfo.CurrentCulture), 0f, -150f, 58f, 285f, ink);
        painter.Rectangle(-100f, -138f, 200f, 4f, colors.Of(2));
        painter.Text("AF.MIXER", 180f, 8f, 25f, 90f, ink);
        painter.Text("STEREO", 180f, 34f, 19f, 90f, Fade(ink, 0.65f));
        painter.Text("44.1 KHZ · 16 BIT", 96f, 172f, 21f, 170f, Fade(ink, 0.8f));
    }

    private static void drawHub(VisualPainter painter, VisualScene scene)
    {
        SKColor clear = Mix(scene.Colors.Middle, SKColors.White, 0.35f);
        painter.Disc(0f, 0f, DataInner, Mix(scene.Colors.Dark, Silver, 0.75f));
        painter.Disc(0f, 0f, DataInner - 8f, Mix(scene.Colors.Dark, clear, 0.6f));
        painter.Circle(0f, 0f, 84f, Fade(SKColors.White, 0.4f), 3f);
        painter.Circle(0f, 0f, 74f, Fade(SKColors.White, 0.22f), 9f);
        painter.IsAdditive = true;
        painter.Glow(0f, 0f, 116f, scene.Colors.Of(0), 0.15f + (0.5f * scene.Kick));
        painter.IsAdditive = false;
    }

    // Noten als Bögen: Der Winkel ist die Zeit bis zum Ton, der Abstand von der Mitte die Tonhöhe. Unten liest der Laser.
    private static void drawTracks(VisualPainter painter, VisualScene scene, bool isSideB)
    {
        VisualColors colors = scene.Colors;
        SKColor laser = colors.Of(2);
        SKColor edge = Mix(colors.Dark, SKColors.Black, 0.4f);
        float direction = isSideB ? -1f : 1f;

        // Auf der bedruckten Seite laufen die Spuren nur am Rand, damit der Titel lesbar bleibt.
        float inner = isSideB ? 232f : DataInner + 14f;
        float thickness = isSideB ? 4f : 5f;
        foreach (VisualNote note in scene.Song.NotesAround(scene.Time, BehindSeconds, AheadSeconds))
        {
            double start = Math.Max(-BehindSeconds, note.Time - scene.Time);
            double end = Math.Min(AheadSeconds, note.End - scene.Time);
            if (end <= start)
            {
                continue;
            }

            float radius = Between(inner, DataOuter - 8f, scene.Song.PitchShare(note.Pitch));
            float first = (float)(start / TurnSeconds * 360.0);
            float sweep = Math.Max(2.2f, (float)((end - start) / TurnSeconds * 360.0) - 1.2f);
            float startDegrees = direction > 0f ? 90f + first : 90f - first - sweep;
            bool isSounding = scene.Time >= note.Time && scene.Time < note.End;
            float afterglow = scene.Time < note.Time ? 0f : isSounding ? 1f : (float)Math.Exp(-(scene.Time - note.End) / 0.25);
            float visible = (float)Math.Clamp(Math.Min((end + BehindSeconds) * 2.5, (AheadSeconds - start) * 1.2), 0.0, 1.0);
            SKColor color = colors.Of(note.Part);
            painter.EllipseLine(0f, 0f, radius, radius, Fade(edge, (isSideB ? 0.75f : 0.3f) * visible), thickness + 4f, startDegrees, sweep);
            painter.EllipseLine(0f, 0f, radius, radius, Fade(Mix(color, SKColors.White, 0.25f + (0.65f * afterglow)), visible), thickness, startDegrees, sweep);
            if (afterglow > 0.05f)
            {
                painter.IsAdditive = true;
                painter.EllipseLine(0f, 0f, radius, radius, Fade(color, 0.3f * afterglow * visible), 16f, startDegrees, sweep);
                if (isSounding)
                {
                    painter.Glow(0f, radius, 34f + (26f * note.Velocity), color, 0.5f);
                    painter.Disc(0f, radius, 6f, Fade(SKColors.White, 0.8f));
                }

                painter.IsAdditive = false;
            }
        }

        painter.IsAdditive = true;
        painter.Line(0f, DataInner, 0f, Radius, Fade(laser, 0.3f), 15f);
        painter.Line(0f, DataInner, 0f, Radius, Fade(Mix(laser, SKColors.White, 0.6f), 0.95f), 4f);
        painter.IsAdditive = false;
    }

    // Scharfe Lichtreflexe, die beim Neigen um die Mitte wandern.
    private static void drawGleam(VisualPainter painter, FloatingPose pose)
    {
        painter.IsAdditive = true;
        float angle = -1.15f + (pose.ParallaxX * 3.4f);
        for (int side = 0; side < 2; side++)
        {
            for (int width = 1; width <= 3; width++)
            {
                (float firstSine, float firstCosine) = MathF.SinCos(angle + (side * MathF.PI) - (width * 0.045f));
                (float secondSine, float secondCosine) = MathF.SinCos(angle + (side * MathF.PI) + (width * 0.045f));
                painter.Polygon(
                    [
                        new SKPoint(firstCosine * HoleRadius, firstSine * HoleRadius), new SKPoint(firstCosine * Radius, firstSine * Radius),
                        new SKPoint(secondCosine * Radius, secondSine * Radius), new SKPoint(secondCosine * HoleRadius, secondSine * HoleRadius),
                    ],
                    Fade(SKColors.White, 0.13f));
            }
        }

        painter.IsAdditive = false;
    }

    // Glasperlen steigen auf; mit der Hi-Hat blitzen sie.
    private static void drawBubbles(VisualPainter painter, VisualScene scene, bool isFront)
    {
        VisualColors colors = scene.Colors;
        for (int bubble = isFront ? 1 : 0; bubble < 26; bubble += 2)
        {
            float size = (isFront ? 9f : 5f) + (Noise(bubble, 3) * (isFront ? 24f : 14f));
            float left = (Noise(bubble) * Width) + (Sine((scene.Time * 0.6) + bubble) * 34f);
            float top = 800f - Wrap((Noise(bubble, 2) * 900.0) + (scene.Time * (22.0 + (size * 1.6))), 900.0);
            if (isFront && Math.Abs(left - 960f) < 380f)
            {
                continue;
            }

            SKColor color = colors.Of(bubble);
            painter.Disc(left, top, size, Fade(color, 0.16f));
            painter.Circle(left, top, size - 1f, Fade(Mix(color, SKColors.White, 0.5f), 0.7f), 2f);
            painter.Disc(left - (size * 0.35f), top - (size * 0.35f), size * 0.2f, Fade(SKColors.White, 0.6f + (0.4f * scene.Hat)));
        }
    }
}
