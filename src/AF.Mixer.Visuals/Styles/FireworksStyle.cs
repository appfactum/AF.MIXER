using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Feuerwerk: Snare, erster Schlag und Melodie zünden Raketen, die genau auf dem Ton aufgehen und sich im Wasser spiegeln.</summary>
public sealed class FireworksStyle : VisualStyle
{
    private const float ShoreY = 820f;
    private const float RocketSeconds = 0.8f;
    private const float AirDrag = 2.1f;

    /// <inheritdoc />
    public override string Identifier => "fireworks";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#04060f", "#14193d", "#ffd700", "#ff3864", "#2de2e6", "#9d4edd", "#7cff6b");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, ShoreY, colors.Dark, colors.Middle);
        for (int star = 0; star < 130; star++)
        {
            float twinkle = MathF.Abs(Sine((scene.Time * (0.4 + Noise(star, 3))) + star));
            float size = 1f + (Noise(star, 4) * 2.2f);
            painter.Rectangle(Noise(star) * Width, Noise(star, 2) * 560f, size, size, Fade(SKColors.White, 0.25f + (0.5f * twinkle)));
        }

        List<Burst> bursts = collectBursts(scene);
        drawBursts(painter, scene, bursts, isReflection: false);
        float flash = 0f;
        foreach (Burst burst in bursts)
        {
            flash = scene.Time >= burst.Time ? Math.Max(flash, (float)Math.Exp(-(scene.Time - burst.Time) / 0.25) * burst.Size) : flash;
        }

        drawCity(painter, scene, flash);
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.ClipRect(new SKRect(0f, ShoreY, Width, Height));
        painter.Gradient(0f, ShoreY, Width, Height - ShoreY, Mix(colors.Middle, colors.Dark, 0.2f), colors.Dark);
        drawBursts(painter, scene, bursts, isReflection: true);
        drawRipples(painter, scene);
        canvas.Restore();
    }

    private static List<Burst> collectBursts(VisualScene scene)
    {
        List<Burst> bursts = [];
        foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Snares, scene.Time - 2.6, scene.Time + RocketSeconds))
        {
            addLarge(hit.Time, 0);
        }

        foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Kicks, scene.Time - 2.6, scene.Time + RocketSeconds))
        {
            // Von den Bassschlägen zündet nur der erste im Takt.
            if (Math.Abs(scene.Song.BeatAt(hit.Time + 1e-6) % 4.0) < 0.1)
            {
                addLarge(hit.Time, 500);
            }
        }

        foreach (VisualNote note in scene.Song.LeadNotesStarting(scene.Time - 1.7, scene.Time + RocketSeconds))
        {
            float pitch = scene.Song.PitchShare(note.Pitch);
            bursts.Add(new Burst(note.Time, 220f + (pitch * 1_500f) + (Noise(note.Seed) * 120f) - 60f, 590f - (pitch * 380f), 0.62f, note.Seed, scene.Colors.Of(note.Pitch * 2), 3));
        }

        return bursts;

        void addLarge(double time, int salt)
        {
            int seed = (int)(time * 1_000.0) + salt;
            bursts.Add(new Burst(time, 260f + (Noise(seed) * 1_400f), 150f + (Noise(seed, 2) * 210f), 1.25f, seed, scene.Colors.Of((int)(Noise(seed, 3) * 5f)), (int)(Noise(seed, 4) * 3f)));
        }
    }

    private static void drawBursts(VisualPainter painter, VisualScene scene, List<Burst> bursts, bool isReflection)
    {
        float brightness = isReflection ? 0.45f : 1f;
        painter.IsAdditive = true;
        foreach (Burst burst in bursts)
        {
            float age = (float)(scene.Time - burst.Time);
            if (age < 0f)
            {
                drawRocket(painter, burst, age, brightness, isReflection);
                continue;
            }

            float life = burst.IsLarge ? 2.6f : 1.7f;
            if (age > life)
            {
                continue;
            }

            float fading = MathF.Pow(1f - (age / life), 0.7f);
            if (age < 0.5f)
            {
                painter.Glow(burst.CenterX, mirrored(burst.CenterY, isReflection), 620f * burst.Size, burst.Color, brightness * 0.75f * (1f - (age * 2f)));
            }

            int sparkCount = burst.IsLarge ? 120 : 52;
            float reach = (1f - MathF.Exp(-age * AirDrag)) / AirDrag;
            float earlier = Math.Max(0f, age - 0.2f);
            float earlierReach = (1f - MathF.Exp(-earlier * AirDrag)) / AirDrag;
            for (int spark = 0; spark < sparkCount; spark++)
            {
                (float sine, float cosine) = MathF.SinCos((spark / (float)sparkCount * MathF.Tau) + Noise(burst.Seed));

                // Ring, Doppelring oder gefüllte Kugel.
                float share = burst.Kind switch { 1 => 1f, 2 => spark % 2 == 1 ? 1f : 0.55f, _ => MathF.Sqrt(Noise(spark, burst.Seed)) * 1.05f };
                float speed = 760f * burst.Size * share;
                float sparkX = burst.CenterX + (cosine * speed * reach);
                float sparkY = burst.CenterY + (sine * speed * reach) + (95f * age * age);
                SKColor color = burst.Kind == 2 && spark % 2 == 1 ? scene.Colors.Of(burst.Seed + 2) : burst.Color;
                painter.Line(
                    burst.CenterX + (cosine * speed * earlierReach), mirrored(burst.CenterY + (sine * speed * earlierReach) + (95f * earlier * earlier), isReflection),
                    sparkX, mirrored(sparkY, isReflection),
                    Fade(Mix(color, SKColors.White, 0.35f * Math.Max(0f, 1f - age)), brightness * fading), isReflection ? 2.5f : (4f * burst.Size) + 1.5f);
                if (!isReflection)
                {
                    float sparkle = 0.55f + (0.45f * Sine((age * 30f) + (spark * 3)));
                    painter.Glow(sparkX, sparkY, 24f * burst.Size * Math.Min(1f, age * 5f), color, fading * sparkle * Math.Min(1f, (age * 4f) + 0.1f));
                }
            }
        }

        painter.IsAdditive = false;
    }

    private static void drawRocket(VisualPainter painter, Burst burst, float age, float brightness, bool isReflection)
    {
        float progress = EaseOut(1f + (age / RocketSeconds));
        float row = Between(ShoreY, burst.CenterY, progress);
        float column = burst.CenterX + ((1f - progress) * 60f * (Noise(burst.Seed, 5) - 0.5f));
        SKColor color = Mix(burst.Color, SKColors.White, 0.6f);
        for (int trail = 0; trail < 9; trail++)
        {
            painter.Glow(column, mirrored(row + (trail * 11f), isReflection), 12f - trail, color, brightness * (0.8f - (trail * 0.08f)));
        }
    }

    private static void drawCity(VisualPainter painter, VisualScene scene, float flash)
    {
        painter.Shape(
            path =>
            {
                path.MoveTo(0f, ShoreY);
                for (int house = 0; house < 60; house++)
                {
                    float height = 34f + (Noise(house, 2) * 96f) + (house % 11 == 4 ? 90f : 0f);
                    path.LineTo(house * 33f, ShoreY - height);
                    path.LineTo((house + 1) * 33f, ShoreY - height);
                }

                path.LineTo(Width + 60f, ShoreY);
                path.Close();
            },
            Mix(new SKColor(0x02, 0x03, 0x0A), scene.Colors.Middle, 0.25f + (flash * 0.4f)));
        for (int window = 0; window < 240; window++)
        {
            if (Noise(window, 8) >= 0.5f)
            {
                painter.Rectangle(Noise(window) * Width, ShoreY - 8f - (Noise(window, 3) * 52f), 5f, 6f, Fade(scene.Colors.Of(0), 0.35f + (0.5f * scene.Sound.Bands[window % SoundFrame.BandCount])));
            }
        }
    }

    private static void drawRipples(VisualPainter painter, VisualScene scene)
    {
        const int PointCount = 41;
        Span<SKPoint> ripple = stackalloc SKPoint[PointCount];
        for (int line = 0; line < 34; line++)
        {
            for (int point = 0; point < PointCount; point++)
            {
                float column = point * 48f;
                ripple[point] = new SKPoint(column, ShoreY + 4f + (line * line * 0.22f) + (Sine((column * 0.025) + (scene.Time * 2.5) + (line * 2)) * (1f + (line * 0.16f))));
            }

            painter.Polyline(ripple, Fade(scene.Colors.Dark, 0.6f), 1f + (line * 0.17f));
        }
    }

    private static float mirrored(float row, bool isReflection) => isReflection ? ShoreY + ((ShoreY - row) * 0.36f) : row;

    private readonly record struct Burst(double Time, float CenterX, float CenterY, float Size, int Seed, SKColor Color, int Kind)
    {
        public bool IsLarge => Size > 1f;
    }
}
