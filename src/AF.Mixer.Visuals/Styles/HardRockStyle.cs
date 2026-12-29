using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Hardrock: Feuer und Blitz. Flammenwände folgen dem Spektrum, die Snare schlägt als Blitz ein, davor eine verchromte
/// Gitarre mit Schwingen, die mit dem Bass wuchtet.
/// </summary>
public sealed class HardRockStyle : VisualStyle
{
    private const float EmblemX = 960f;
    private const float EmblemY = 575f;

    private static readonly SKColor Chrome = new(0xC9, 0xD0, 0xDA);

    /// <inheritdoc />
    public override string Identifier => "hardrock";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#070304", "#3b0808", "#ff3b0a", "#ffb01f", "#ffe9a8", "#8fd3ff", "#c30f1b");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        drawSky(painter, scene);
        drawLightning(painter, scene);
        drawFlames(painter, scene, isFront: false);
        drawEmblem(painter, scene);
        drawFlames(painter, scene, isFront: true);
        drawEmbers(painter, scene);
    }

    private static void drawSky(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, colors.Dark, colors.Middle, Mix(colors.Middle, colors.Of(0), 0.3f));
        for (int cloud = 0; cloud < 13; cloud++)
        {
            float center = Wrap((Noise(cloud) * 2_500f) + (scene.Time * (12.0 + (cloud % 5 * 6.0))), 2_500.0) - 290f;
            painter.Glow(center, 40f + (Noise(cloud, 2) * 340f), 230f + (Noise(cloud, 3) * 180f), cloud % 3 == 0 ? Mix(colors.Of(4), colors.Dark, 0.55f) : colors.Dark, 0.55f);
        }

        painter.IsAdditive = true;
        painter.Glow(EmblemX, EmblemY, 760f + (200f * scene.Kick), colors.Of(0), 0.3f + (0.35f * scene.Kick));
        painter.IsAdditive = false;
    }

    private static void drawLightning(VisualPainter painter, VisualScene scene)
    {
        const float FadeSeconds = 0.45f;
        const double CalmSeconds = 0.34;
        const int PointCount = 17;
        Span<SKPoint> bolt = stackalloc SKPoint[PointCount];
        Span<SKPoint> branch = stackalloc SKPoint[6];
        double previous = double.MinValue;
        painter.IsAdditive = true;
        foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Snares, scene.Time - FadeSeconds - CalmSeconds, scene.Time + 1e-4))
        {
            // Bei Wirbeln blitzt nur der erste Schlag: Schnelle Blitzfolgen können fotosensitiven Menschen schaden.
            bool isRoll = hit.Time - previous < CalmSeconds;
            previous = hit.Time;
            if (isRoll || scene.Time - hit.Time > FadeSeconds)
            {
                continue;
            }

            float age = (float)(scene.Time - hit.Time);
            float light = MathF.Pow(1f - (age / FadeSeconds), 1.6f);
            int seed = (int)(hit.Time * 1_000.0);
            for (int strike = 0; strike < 2; strike++)
            {
                // Einer links, einer rechts der Gitarre.
                int boltSeed = seed + (strike * 97);
                float top = strike == 0 ? 180f + (Noise(boltSeed) * 380f) : 1_360f + (Noise(boltSeed) * 380f);
                float foot = top + ((Noise(boltSeed, 2) - 0.5f) * 420f);
                for (int point = 0; point < PointCount; point++)
                {
                    float share = point / (float)(PointCount - 1);
                    bolt[point] = new SKPoint(Between(top, foot, share) + ((Noise(boltSeed, point + 10) - 0.5f) * 130f), -20f + (share * 960f));
                }

                drawBolt(bolt, light, 1f);
                for (int fork = 0; fork < 3; fork++)
                {
                    int root = 3 + (fork * 4);
                    float side = Noise(boltSeed, fork + 60) > 0.5f ? 1f : -1f;
                    branch[0] = bolt[root];
                    for (int point = 1; point < branch.Length; point++)
                    {
                        branch[point] = new SKPoint(branch[point - 1].X + (side * (20f + (Noise(boltSeed, (fork * 9) + point + 70) * 55f))), branch[point - 1].Y + 20f + (Noise(boltSeed, (fork * 9) + point + 90) * 42f));
                    }

                    drawBolt(branch, light * 0.8f, 0.5f);
                }

                painter.Glow(top, 0f, 620f, scene.Colors.Of(3), light * 0.6f);
            }
        }

        painter.IsAdditive = false;

        void drawBolt(ReadOnlySpan<SKPoint> points, float light, float size)
        {
            painter.Polyline(points, Fade(scene.Colors.Of(3), light * 0.22f), 44f * size);
            painter.Polyline(points, Fade(scene.Colors.Of(3), light * 0.55f), 17f * size);
            painter.Polyline(points, Fade(SKColors.White, light), 6.5f * size);
        }
    }

    // Drei Lagen züngelnder Flammen: hinten hoch und rot, vorn niedrig und gelb. Außen brennen sie höher als hinter der Gitarre.
    private static void drawFlames(VisualPainter painter, VisualScene scene, bool isFront)
    {
        VisualColors colors = scene.Colors;
        painter.IsAdditive = true;
        if (isFront)
        {
            drawLayer(26, 260f, 0.2f, 88f, colors.Of(1), 0.6f, 700);
            drawLayer(34, 130f, 0.1f, 62f, colors.Of(2), 0.5f, 900);
        }
        else
        {
            for (int glow = 0; glow < 7; glow++)
            {
                painter.Glow(glow * 320f, Height, 420f + (180f * scene.Sound.Bass), colors.Of(0), 0.4f);
            }

            drawLayer(20, 560f, 0.62f, 128f, colors.Of(0), 0.62f, 300);
            drawLayer(24, 400f, 0.4f, 104f, Mix(colors.Of(0), colors.Of(1), 0.45f), 0.6f, 500);
        }

        painter.IsAdditive = false;

        void drawLayer(int tongueCount, float height, float valley, float halfWidth, SKColor color, float opacity, int salt)
        {
            for (int tongue = 0; tongue < tongueCount; tongue++)
            {
                int seed = salt + tongue;
                float share = tongue / (float)(tongueCount - 1);
                float side = Math.Abs(share - 0.5f) * 2f;
                float energy = scene.Sound.Bands[(int)(side * 50f)];
                double phase = (scene.Time * (5.5 + (Noise(seed) * 4.0))) + (seed * 1.7);
                float flicker = 0.78f + (0.22f * Sine(phase)) + (0.1f * Sine(phase * 2.3));
                float reach = ((height * (1f - valley + (valley * side)) * (0.3f + (0.95f * energy))) + (90f * scene.Kick)) * flicker;
                float center = (share * Width) + ((Noise(seed, 2) - 0.5f) * 60f);
                float lean = (Sine((phase * 0.7) + 1.0) * 42f) + ((Noise(seed, 3) - 0.5f) * 50f);
                float bulge = halfWidth * (1f + (0.18f * Sine(phase * 0.9)));
                float foot = Height + 30f;
                float tip = foot - 60f - reach;
                painter.Shape(
                    path =>
                    {
                        path.MoveTo(center - bulge, foot);
                        path.CubicTo(center - (bulge * 1.25f), foot - (reach * 0.38f), center - (bulge * 0.1f) - lean, foot - (reach * 0.62f), center + lean, tip);
                        path.CubicTo(center + (bulge * 0.35f) - (lean * 0.4f), foot - (reach * 0.66f), center + (bulge * 1.3f), foot - (reach * 0.4f), center + bulge, foot);
                        path.Close();
                    },
                    new SKPoint(0f, foot), new SKPoint(0f, tip), Fade(color, opacity), Fade(color, opacity * 0.8f), Fade(Mix(color, colors.Of(0), 0.6f), opacity * 0.15f));
            }
        }
    }

    // Eigener Entwurf: ein Korpus aus zwei Klingen, dazu Schwingen aus Stahlfedern.
    private static void drawEmblem(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        SKCanvas canvas = painter.Canvas;
        float size = 0.93f + (0.07f * scene.Kick) + (0.03f * scene.Sound.Bass);
        canvas.Save();
        canvas.Translate(EmblemX, EmblemY);
        canvas.Scale(size);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int feather = 6; feather >= 0; feather--)
            {
                float energy = scene.Sound.Bands[4 + (feather * 7)];
                float angle = -0.72f + (feather * 0.17f) - (0.1f * energy);
                float length = 610f - (feather * 62f) + (50f * energy);
                (float sine, float cosine) = MathF.SinCos(angle);
                SKPoint root = new(side * 60f, -30f + (feather * 23f));
                SKPoint tip = new(side * (60f + (cosine * length)), root.Y + (sine * length));
                SKPoint belly = new(side * (60f + (cosine * length * 0.55f) - (sine * 34f)), root.Y + (sine * length * 0.55f) + (cosine * 48f));
                ReadOnlySpan<SKPoint> blade = [root, tip, belly, new SKPoint(root.X, root.Y + 34f)];
                painter.Polygon(blade, root, tip, Mix(Chrome, SKColors.Black, 0.72f), Mix(Chrome, colors.Of(0), 0.35f), Mix(Chrome, SKColors.White, 0.4f + (0.5f * energy)));
                painter.Polyline([root, tip, belly], Fade(SKColors.Black, 0.6f), 3f);
            }
        }

        // Zwei Klingen als Korpus.
        for (int side = -1; side <= 1; side += 2)
        {
            ReadOnlySpan<SKPoint> body = [new(0f, -20f), new(side * 74f, 26f), new(side * 196f, 372f), new(side * 118f, 330f), new(0f, 150f)];
            painter.Polygon(body, new SKPoint(side * 196f, 0f), new SKPoint(0f, 60f), Mix(colors.Of(4), SKColors.Black, 0.55f), colors.Of(4), Mix(colors.Of(0), SKColors.White, 0.35f));
            painter.Polyline([body[0], body[1], body[2], body[3], body[4]], Mix(Chrome, SKColors.White, 0.35f), 7f);
        }

        // Hals, Kopfplatte, Tonabnehmer und Saiten.
        painter.Tube(-21f, -400f, 42f, 420f, 4f, SKColors.Black, new SKColor(0x3A, 0x2A, 0x26), SKColors.Black);
        for (int fret = 0; fret < 13; fret++)
        {
            painter.Rectangle(-21f, -20f - (380f * (1f - MathF.Pow(2f, -(13 - fret) / 9f)) / 0.632f), 42f, 3f, Chrome);
        }

        painter.Polygon([new SKPoint(-27f, -396f), new SKPoint(-54f, -470f), new SKPoint(0f, -556f), new SKPoint(54f, -470f), new SKPoint(27f, -396f)], new SKPoint(-54f, -470f), new SKPoint(54f, -470f), Mix(Chrome, SKColors.Black, 0.55f), Mix(Chrome, SKColors.White, 0.5f), Mix(Chrome, SKColors.Black, 0.6f));
        for (int pickup = 0; pickup < 2; pickup++)
        {
            painter.RoundRectangle(-42f, 22f + (pickup * 62f), 84f, 34f, 5f, SKColors.Black);
            painter.RoundRectangle(-38f, 26f + (pickup * 62f), 76f, 26f, 4f, Mix(Chrome, colors.Of(1), 0.3f * scene.Sound.Middle));
        }

        for (int index = 0; index < 6; index++)
        {
            float column = -15f + (index * 6f);
            float swing = Sine((scene.Time * 90.0) + index) * 5f * scene.Sound.Middle;
            painter.Polyline([new SKPoint(column, -430f), new SKPoint(column + swing, -140f), new SKPoint(column, 140f)], Fade(SKColors.White, 0.8f), 2f);
        }

        canvas.Restore();
        painter.IsAdditive = true;
        foreach (VisualNote note in scene.Song.LeadNotesStarting(scene.Time - 0.9, scene.Time + 1e-4))
        {
            // Funken springen am Bund der Melodienote aus dem Hals.
            float age = (float)(scene.Time - note.Time);
            float row = EmblemY + ((-30f - (scene.Song.PitchShare(note.Pitch) * 350f)) * size);
            painter.Glow(EmblemX, row, 170f, colors.Of(1), Math.Max(0f, 1f - (age * 2.4f)));
            for (int spark = 0; spark < 22; spark++)
            {
                (float sine, float cosine) = MathF.SinCos(Noise(note.Seed, spark) * MathF.Tau);
                float speed = 190f + (Noise(note.Seed, spark + 40) * 560f);
                float sparkX = EmblemX + (cosine * speed * age);
                float sparkY = row + (sine * speed * age * 0.7f) + (620f * age * age);
                painter.Line(sparkX - (cosine * 20f), sparkY - (sine * 14f) - (age * 26f), sparkX, sparkY, Fade(Mix(colors.Of(1), SKColors.White, 0.5f), 1f - (age / 0.9f)), 4f);
            }
        }

        painter.IsAdditive = false;
    }

    private static void drawEmbers(VisualPainter painter, VisualScene scene)
    {
        painter.IsAdditive = true;
        for (int ember = 0; ember < 110; ember++)
        {
            float rise = Wrap((scene.Time * (0.1 + (Noise(ember, 2) * 0.17))) + Noise(ember, 3), 1.0);
            float column = (Noise(ember) * Width) + (Sine((scene.Time * 1.4) + ember) * 60f * rise);
            float flicker = 0.55f + (0.45f * Sine((scene.Time * 13.0) + (ember * 2.1)));
            painter.Glow(column, Height - (rise * 1_150f), 8f + (Noise(ember, 4) * 11f), scene.Colors.Of(ember % 2), (1f - rise) * flicker * (0.55f + (0.6f * scene.Sound.Level)));
        }

        painter.IsAdditive = false;
    }
}
