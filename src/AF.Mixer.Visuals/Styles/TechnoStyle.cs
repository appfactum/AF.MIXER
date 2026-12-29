using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Techno: Laserhalle. Eine Leuchtwand wechselt alle vier Takte ihr Muster, Laserfächer rasten im Takt weiter, davor tanzt die
/// Menge. Bewusst ohne vollflächiges Stroboskop.
/// </summary>
public sealed class TechnoStyle : VisualStyle
{
    private const int WallColumns = 40;
    private const int WallRows = 14;
    private const float WallLeft = 330f;
    private const float WallTop = 130f;
    private const float Spacing = 32.3f;

    /// <inheritdoc />
    public override string Identifier => "techno";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#030306", "#10121c", "#b6ff00", "#ff0a78", "#00e5ff", "#7a5cff", "#f4ffe0");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, colors.Dark, colors.Middle, colors.Dark);
        drawTruss(painter, scene);
        drawWall(painter, scene);
        drawLasers(painter, scene);
        drawHaze(painter, scene);
        drawCrowd(painter, scene);
    }

    private static void drawTruss(VisualPainter painter, VisualScene scene)
    {
        SKColor steel = Mix(scene.Colors.Middle, SKColors.White, 0.13f);
        for (int beam = 0; beam < 2; beam++)
        {
            float top = 52f + (beam * 38f);
            painter.Line(0f, top, Width, top, steel, 6f);
        }

        for (int strut = 0; strut < 49; strut++)
        {
            painter.Line(strut * 40f, strut % 2 == 0 ? 52f : 90f, (strut + 1) * 40f, strut % 2 == 0 ? 90f : 52f, steel, 3f);
        }

        // Boxentürme links und rechts, deren Membranen der Bass bewegt.
        for (int side = 0; side < 2; side++)
        {
            float left = side == 0 ? 40f : 1_640f;
            for (int box = 0; box < 4; box++)
            {
                float top = 150f + (box * 172f);
                painter.RoundRectangle(left, top, 240f, 164f, 8f, Mix(scene.Colors.Dark, SKColors.White, 0.06f));
                for (int cone = 0; cone < 2; cone++)
                {
                    float center = left + 66f + (cone * 108f);
                    float push = 1f + (0.16f * scene.Sound.Bass) + (0.12f * scene.Kick);
                    painter.Disc(center, top + 82f, 48f, scene.Colors.Dark);
                    painter.Circle(center, top + 82f, 46f, Fade(scene.Colors.Of(side), 0.2f + (0.8f * scene.Kick)), 3f);
                    painter.Disc(center, top + 82f, 34f * push, Mix(scene.Colors.Dark, SKColors.White, 0.11f));
                    painter.Disc(center, top + 82f, 13f * push, Mix(scene.Colors.Dark, SKColors.White, 0.22f));
                }
            }
        }
    }

    private static void drawWall(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        painter.Rectangle(WallLeft - 24f, WallTop - 24f, (WallColumns * Spacing) + 16f, (WallRows * Spacing) + 16f, new SKColor(0x02, 0x02, 0x04));
        int bar = (int)(scene.Beat / 4.0);
        int pattern = bar / 4 % 4;
        SKColor first = colors.Of(bar / 4);
        SKColor second = colors.Of((bar / 4) + 1);
        SKColor off = Mix(new SKColor(0x02, 0x02, 0x04), first, 0.09f);
        int step = (int)(scene.Beat * 4.0);
        for (int column = 0; column < WallColumns; column++)
        {
            float energy = scene.Sound.Bands[Math.Min(SoundFrame.BandCount - 1, (int)(Math.Abs(column - 19.5f) * 2.9f))];
            for (int row = 0; row < WallRows; row++)
            {
                (float light, float blend) = pattern switch
                {
                    0 => spectrum(row, energy),
                    1 => rings(scene, column, row),
                    2 => diagonals(step, column, row, energy),
                    _ => checkers(scene, step, column, row, energy),
                };
                SKColor color = light < 0.04f ? off : Mix(off, Mix(first, second, blend), Math.Min(1f, light));
                painter.Disc(WallLeft + (column * Spacing), WallTop + (row * Spacing), 10f + (3f * Math.Min(1f, light)), color);
                if (light > 0.8f)
                {
                    painter.Disc(WallLeft + (column * Spacing), WallTop + (row * Spacing), 5f, Mix(color, SKColors.White, 0.75f));
                }
            }
        }

        painter.IsAdditive = true;
        painter.Glow(960f, 340f, 900f, first, 0.12f + (0.2f * scene.Sound.Level) + (0.14f * scene.Kick));
        painter.IsAdditive = false;
    }

    private static (float Light, float Blend) spectrum(int row, float energy)
    {
        float distance = Math.Abs(row - 6.5f) / 7f;
        return (distance < energy ? 0.5f + (0.5f * (1f - distance)) : 0f, distance);
    }

    // Jeder Bassschlag schickt einen Ring aus der Mitte los.
    private static (float Light, float Blend) rings(VisualScene scene, int column, int row)
    {
        float distance = MathF.Sqrt(((column - 19.5f) * (column - 19.5f)) + ((row - 6.5f) * (row - 6.5f) * 2f));
        float light = 0f;
        foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Kicks, scene.Time - 0.9, scene.Time + 1e-4))
        {
            float age = (float)(scene.Time - hit.Time);
            light = Math.Max(light, (1f - (Math.Abs(distance - (age * 27f)) / 2.2f)) * (1f - (age * 0.85f)));
        }

        return (Math.Max(light, distance < 2f + (scene.Kick * 2f) ? 0.6f + (0.4f * scene.Kick) : 0f), distance / 22f);
    }

    private static (float Light, float Blend) diagonals(int step, int column, int row, float energy)
    {
        int place = (((column < 20 ? column : 39 - column) + row - step) % 8 + 8) % 8;
        return (place < 2 ? 0.55f + (0.45f * energy) : place == 2 ? 0.2f : 0f, row / 13f);
    }

    private static (float Light, float Blend) checkers(VisualScene scene, int step, int column, int row, float energy)
    {
        int tileColumn = column / 4;
        int tileRow = row / 4;
        bool isOn = Noise((tileColumn * 31) + tileRow, step / 2) > 0.62f;
        return (isOn ? 0.45f + (0.55f * Math.Max(energy, scene.Hat)) : 0f, Noise(tileColumn, tileRow));
    }

    private static void drawLasers(VisualPainter painter, VisualScene scene)
    {
        const int BeamCount = 9;
        VisualColors colors = scene.Colors;

        // Die Fächer rasten je Achtel weiter und gleiten nur kurz dazwischen.
        double eighth = scene.Beat * 2.0;
        double stepped = Math.Floor(eighth) + EaseOut((float)((eighth - Math.Floor(eighth)) * 3.0));
        painter.IsAdditive = true;
        for (int source = 0; source < 4; source++)
        {
            float originX = source switch { 0 => 250f, 1 => 700f, 2 => 1_220f, _ => 1_670f };
            const float OriginY = 96f;
            float direction = (MathF.PI / 2f) + (Sine((stepped * 0.55) + (source * 1.9)) * 0.55f);
            float spread = 0.5f + (0.38f * Sine((stepped * 0.31) + source));
            SKColor color = colors.Of(source % 2 == 0 ? 0 : 1 + ((int)(scene.Beat / 16.0) % 2));
            float strength = 0.16f + (0.42f * scene.Sound.Level) + (0.3f * scene.Hat);
            for (int beam = 0; beam < BeamCount; beam++)
            {
                (float sine, float cosine) = MathF.SinCos(direction + (((beam / (float)(BeamCount - 1)) - 0.5f) * spread * 2f));
                SKPoint start = new(originX, OriginY);
                SKPoint end = new(originX + (cosine * 1_500f), OriginY + (sine * 1_500f));
                painter.Line(start, end, Fade(color, strength * 0.4f), Fade(color, 0f), 11f);
                painter.Line(start, end, Fade(Mix(color, SKColors.White, 0.45f), strength), Fade(color, 0.05f), 2.5f);
            }

            painter.Glow(originX, OriginY, 70f + (60f * scene.Hat), color, 0.8f);
        }

        // Melodie: ein heller Strahl je Ton aus der Mitte, hohe Töne steil nach oben rechts.
        foreach (VisualNote note in scene.Song.LeadNotesStarting(scene.Time - 0.7, scene.Time + 1e-4))
        {
            float fading = 1f - ((float)(scene.Time - note.Time) / 0.7f);
            float target = 120f + (scene.Song.PitchShare(note.Pitch) * 1_680f);
            SKPoint start = new(960f, 640f);
            SKPoint end = new(target, 0f);
            painter.Line(start, end, Fade(colors.Of(2), fading * 0.5f), Fade(colors.Of(2), fading * 0.2f), 16f);
            painter.Line(start, end, Fade(SKColors.White, fading), Fade(colors.Of(2), fading * 0.6f), 4f);
            painter.Glow(960f, 640f, 190f, colors.Of(2), fading * 0.7f);
        }

        painter.IsAdditive = false;
    }

    private static void drawHaze(VisualPainter painter, VisualScene scene)
    {
        painter.IsAdditive = true;
        for (int cloud = 0; cloud < 7; cloud++)
        {
            float center = Wrap((cloud * 380.0) + (scene.Time * (18.0 + (cloud * 5.0))), 2_700.0) - 390f;
            painter.Glow(center, 700f + (Sine((scene.Time * 0.3) + cloud) * 60f), 420f, scene.Colors.Of(cloud), 0.07f + (0.11f * scene.Sound.Bass));
        }

        painter.IsAdditive = false;
    }

    private static void drawCrowd(VisualPainter painter, VisualScene scene)
    {
        float bounce = MathF.Abs(Sine(scene.Beat * Math.PI));
        for (int rank = 0; rank < 3; rank++)
        {
            float size = 0.72f + (rank * 0.24f);
            float spacing = 92f * size;
            float foot = 900f + (rank * 78f);
            SKColor body = Mix(scene.Colors.Dark, scene.Colors.Of(3), 0.2f - (rank * 0.09f));
            SKColor rim = Fade(scene.Colors.Of(rank), 0.25f + (0.5f * scene.Kick));
            int personCount = (int)(Width / spacing) + 2;
            for (int person = 0; person < personCount; person++)
            {
                int seed = (rank * 200) + person;
                float center = (person * spacing) + ((Noise(seed) - 0.5f) * 40f) - 20f;
                float head = foot - (20f * Noise(seed, 2)) - (bounce * (14f + (22f * Noise(seed, 3))) * (0.4f + scene.Sound.Bass));
                painter.Arch(center, head - (24f * size), 25f * size, 27f * size, rim, 4f);
                painter.Disc(center, head - (24f * size), 23f * size, body);
                painter.RoundRectangle(center - (38f * size), head + (4f * size), 76f * size, 260f, 26f * size, body);
                if (Noise(seed, 4) > 0.55f)
                {
                    float wave = Sine((scene.Beat * Math.PI) + (seed * 0.7)) * 24f * size;
                    float hand = head - ((95f + (45f * Noise(seed, 5))) * size) - (bounce * 24f);
                    painter.Polyline([new SKPoint(center + (30f * size), head + (26f * size)), new SKPoint(center + (46f * size), head - (38f * size)), new SKPoint(center + (38f * size) + wave, hand)], body, 15f * size);
                    painter.Disc(center + (38f * size) + wave, hand, 11f * size, body);
                }
            }
        }
    }
}
