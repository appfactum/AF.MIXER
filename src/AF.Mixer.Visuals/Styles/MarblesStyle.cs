using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Murmelbahn: Murmeln fallen und treffen genau auf den Ton ihren Klangstab; der Rhythmus schlägt die Trommeln.</summary>
public sealed class MarblesStyle : VisualStyle
{
    private const float FallSeconds = 1.05f;
    private const float BounceSeconds = 0.95f;
    private const int MaximumFunnels = 5;

    private static readonly SKColor Brass = new(0xE8, 0xC0, 0x7A);

    /// <inheritdoc />
    public override string Identifier => "marbles";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#2b1b17", "#7a4b35", "#e63946", "#ffb703", "#2a9d8f", "#4ea8de", "#f28482");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        drawWall(painter, scene);
        Bars bars = Bars.For(scene.Song);
        drawBars(painter, scene, bars);
        int funnelCount = Math.Clamp(scene.Song.PartCount, 1, MaximumFunnels);
        for (int funnel = 0; funnel < funnelCount; funnel++)
        {
            float center = funnelX(funnel, funnelCount);
            painter.Polygon(
                [new SKPoint(center - 86f, -5f), new SKPoint(center + 86f, -5f), new SKPoint(center + 36f, 92f), new SKPoint(center - 36f, 92f)],
                Mix(scene.Colors.Dark, scene.Colors.Of(funnel), 0.45f));
            painter.Rectangle(center - 42f, 88f, 84f, 17f, Brass);
        }

        drawMarbles(painter, scene, bars, funnelCount);
        drawDrum(painter, scene, 105f, scene.Kick, scene.Song.Kicks, scene.Colors.Of(0));
        drawDrum(painter, scene, 1_815f, scene.Snare, scene.Song.Snares, scene.Colors.Of(3));
    }

    private static float funnelX(int part, int count) => count == 1 ? 960f : 420f + (part % count * (1_080f / (count - 1)));

    private static void drawWall(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, Mix(colors.Middle, colors.Dark, 0.25f), colors.Middle, Mix(colors.Middle, colors.Dark, 0.55f));
        for (int board = 0; board < 9; board++)
        {
            painter.Rectangle((board * 214f) + (Noise(board) * 6f), 0f, 5f, Height, Fade(colors.Dark, 0.12f + (0.06f * Noise(board))));
            for (int grain = 0; grain < 5; grain++)
            {
                painter.EllipseLine((board * 214f) + 107f, Noise(board, grain) * Height, 30f + (grain * 15f), 150f + (grain * 50f), Fade(colors.Dark, 0.09f), 3f);
            }
        }

        painter.Radial(960f, 300f, 60f, 1_150f, new SKColor(0xFF, 0xE9, 0xB8, 100), Fade(colors.Dark, 0.6f));
    }

    private static void drawBars(VisualPainter painter, VisualScene scene, Bars bars)
    {
        VisualColors colors = scene.Colors;
        painter.Shape(
            path =>
            {
                path.MoveTo(170f, 930f);
                path.QuadTo(960f, 805f, 1_750f, 930f);
                path.LineTo(1_780f, 985f);
                path.QuadTo(960f, 860f, 140f, 985f);
                path.Close();
            },
            Mix(colors.Dark, colors.Middle, 0.25f));
        Span<float> lights = stackalloc float[128];
        lights.Clear();
        foreach (VisualNote note in scene.Song.NotesStarting(scene.Time - 1.6, scene.Time + 1e-4))
        {
            lights[note.Pitch & 127] = Math.Max(lights[note.Pitch & 127], (float)Math.Exp(-(scene.Time - note.Time) / 0.38));
        }

        float halfWidth = bars.Spacing * 0.4f;
        float shrink = Math.Min(3.6f, 90f / bars.Pitches.Length);
        for (int index = 0; index < bars.Pitches.Length; index++)
        {
            int pitch = bars.Pitches[index];
            float light = lights[pitch & 127];
            SKPoint top = bars.TopOf(pitch);
            float height = 215f - (index * shrink);
            float left = top.X - halfWidth;
            float sunk = top.Y + (light * 13f);
            SKColor color = Mix(colors.Of(index), SKColors.White, light * 0.65f);
            painter.RoundRectangle(left + 8f, sunk + 14f, halfWidth * 2f, height, 9f, new SKColor(0, 0, 0, 76));
            painter.Tube(left, sunk, halfWidth * 2f, height, 9f, Mix(color, colors.Dark, 0.35f), Mix(color, SKColors.White, 0.4f), color, Mix(color, colors.Dark, 0.45f));
            painter.Disc(top.X, sunk + 24f, 6f, Mix(colors.Dark, SKColors.White, 0.3f));
            painter.Disc(top.X, sunk + height - 24f, 6f, Mix(colors.Dark, SKColors.White, 0.3f));
            if (light > 0.04f)
            {
                painter.IsAdditive = true;
                painter.Glow(top.X, top.Y, 60f + (130f * light), color, light * 0.8f);
                painter.IsAdditive = false;
            }
        }
    }

    private static void drawMarbles(VisualPainter painter, VisualScene scene, Bars bars, int funnelCount)
    {
        foreach (VisualNote note in scene.Song.NotesStarting(scene.Time - BounceSeconds, scene.Time + FallSeconds))
        {
            float age = (float)(scene.Time - note.Time);
            SKPoint target = bars.TopOf(note.Pitch);
            float radius = 13f + (9f * note.Velocity);
            float hitY = target.Y - radius;
            SKColor color = scene.Colors.Of(note.Part);
            if (age < 0f)
            {
                float progress = 1f + (age / FallSeconds);
                float startX = funnelX(note.Part, funnelCount);
                for (int trail = 1; trail < 5; trail++)
                {
                    float earlier = Math.Max(0f, progress - (trail * 0.028f));
                    painter.Disc(Between(startX, target.X, earlier), 100f + ((hitY - 100f) * earlier * earlier), radius * (1f - (trail * 0.15f)), Fade(color, 0.2f));
                }

                drawMarble(painter, scene, Between(startX, target.X, progress), 100f + ((hitY - 100f) * progress * progress), radius, color);
                continue;
            }

            float direction = Noise(note.Seed) > 0.5f ? 1f : -1f;
            drawMarble(painter, scene, target.X + (direction * age * (170f + (Noise(note.Seed, 2) * 260f))), hitY - (age * 760f) + (age * age * 1_050f), radius, color);
            if (age < 0.16f)
            {
                painter.EllipseLine(target.X, target.Y - 2f, 22f + (age * 380f), 7f + (age * 70f), Fade(SKColors.White, 1f - (age / 0.16f)), 4f);
            }
        }
    }

    private static void drawMarble(VisualPainter painter, VisualScene scene, float centerX, float centerY, float radius, SKColor color)
        => painter.Sphere(centerX, centerY, radius, SKColors.White, Mix(color, SKColors.White, 0.3f), color, color, Mix(color, scene.Colors.Dark, 0.65f));

    private static void drawDrum(VisualPainter painter, VisualScene scene, float center, float beat, ReadOnlySpan<VisualHit> hits, SKColor color)
    {
        float top = 800f + (beat * 16f);
        painter.Rectangle(center - 88f, top, 176f, 200f, Mix(color, scene.Colors.Dark, 0.3f));
        for (int cord = 0; cord < 4; cord++)
        {
            painter.Polyline([new SKPoint(center - 88f + (cord * 44f), top + 16f), new SKPoint(center - 66f + (cord * 44f), top + 196f), new SKPoint(center - 44f + (cord * 44f), top + 16f)], Brass, 5f);
        }

        painter.Rectangle(center - 93f, top - 6f, 186f, 18f, Brass);
        painter.Ellipse(center, top, 90f, 25f, new SKColor(0xFF, 0xF6, 0xE2));
        painter.EllipseLine(center, top, 90f * (1f - (beat * 0.55f)), 25f * (1f - (beat * 0.55f)), Fade(color, beat), 9f);
        foreach (VisualHit hit in VisualSong.HitsBetween(hits, scene.Time - 0.4, scene.Time + 0.7))
        {
            float age = (float)(scene.Time - hit.Time);
            float fall = 1f + (age / 0.7f);
            float row = age < 0f ? -40f + ((top + 15f) * fall * fall) : top - 24f - (age * 560f) + (age * age * 1_400f);
            drawMarble(painter, scene, center, row, 26f, Mix(color, SKColors.White, 0.2f));
        }
    }

    /// <summary>Klangstäbe eines Songs: einer je vorkommendem Ton.</summary>
    private sealed class Bars
    {
        private static readonly ConditionalWeakTable<VisualSong, Bars> s_known = [];

        private Bars(VisualSong song)
        {
            SortedSet<int> pitches = [];
            foreach (VisualNote note in song.Notes)
            {
                pitches.Add(note.Pitch);
            }

            // Wenige oder keine Töne: mit einer Tonleiter auffüllen, damit ein Instrument zu sehen ist.
            for (int pitch = 60; pitches.Count < 15; pitch++)
            {
                if ((pitch % 12) is 0 or 2 or 4 or 5 or 7 or 9 or 11)
                {
                    pitches.Add(pitch);
                }
            }

            Pitches = [.. pitches];
            Spacing = 1_500f / Pitches.Length;
        }

        public int[] Pitches { get; }

        public float Spacing { get; }

        public static Bars For(VisualSong song) => s_known.GetValue(song, key => new Bars(key));

        public SKPoint TopOf(int pitch)
        {
            int index = Math.Max(0, Array.BinarySearch(Pitches, pitch));
            return new SKPoint(210f + ((index + 0.5f) * Spacing), 820f - (MathF.Sin(index / (float)(Pitches.Length - 1) * MathF.PI) * 62f));
        }
    }
}
