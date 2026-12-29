using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Pixel-Held: ein Videospiel, das der Song selbst spielt. Ein kleiner Roboter springt die Melodie entlang und sammelt die
/// Noten ein. Gezeichnet in 320 × 180 großen Pixeln.
/// </summary>
public sealed class PixelHeroStyle : VisualStyle
{
    private const float PixelSize = 6f;
    private const int Columns = 320;
    private const int Rows = 180;
    private const float HeroColumn = 96f;
    private const float ColumnsPerSecond = 74f;
    private const float GroundRow = 132f;

    private static readonly string[] HeroBody =
    [
        "....yy....", "....gg....", ".vvvvvvvv.", "vvddddddvv", "vvdcddcdvv", "vvddddddvv", ".gwwwwwwg.", "g.wvwwyw.g", "g.wwwwww.g", "..gggggg..",
    ];

    private static readonly string[][] HeroLegs = [["..g....g..", ".vv....vv."], ["....gg....", "...vvvv..."], [".g......g.", "vv......vv"]];

    // Ziffern in 3 × 5 Pixeln, je Zeile drei Bits.
    private static readonly int[][] Digits =
    [
        [7, 5, 5, 5, 7], [2, 6, 2, 2, 7], [7, 1, 7, 4, 7], [7, 1, 7, 1, 7], [5, 5, 7, 1, 1], [7, 4, 7, 1, 7], [7, 4, 7, 5, 7], [7, 1, 2, 2, 2], [7, 5, 7, 5, 7], [7, 5, 7, 1, 7],
    ];

    /// <inheritdoc />
    public override string Identifier => "pixel";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#1b1440", "#5ec8f2", "#ff4d6d", "#ffd23f", "#4cd964", "#ff9f1c", "#b388ff");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        drawSky(painter, scene);
        drawCity(painter, scene);
        drawGround(painter, scene);
        drawNotes(painter, scene);
        drawHero(painter, scene);
        drawScore(painter, scene);
        for (float line = 0f; line < Height; line += PixelSize)
        {
            painter.Rectangle(0f, line, Width, 2f, new SKColor(10, 5, 40, 26));
        }
    }

    private static void block(VisualPainter painter, double column, double row, double width, double height, SKColor color)
        => painter.Rectangle((float)Math.Round(column) * PixelSize, (float)Math.Round(row) * PixelSize, (float)Math.Round(width) * PixelSize, (float)Math.Round(height) * PixelSize, color);

    private static void drawSky(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        for (int band = 0; band < 5; band++)
        {
            SKColor color = band < 2 ? Mix(colors.Middle, colors.Dark, 0.35f - (band * 0.2f)) : Mix(colors.Middle, SKColors.White, (band - 2) * 0.28f);
            block(painter, 0, band * 30, Columns, 31, color);
        }

        float sun = 15f + (scene.Kick * 4f);
        for (int row = -20; row <= 20; row += 2)
        {
            float half = MathF.Sqrt(Math.Max(0f, (sun * sun) - (row * row)));
            if (half >= 1f)
            {
                block(painter, 262 - (MathF.Round(half / 2f) * 2f), 30 + row, MathF.Round(half / 2f) * 4f, 2, colors.Of(1));
            }
        }

        for (int cloud = 0; cloud < 8; cloud++)
        {
            float left = Wrap((cloud * 61) - (scene.Time * ColumnsPerSecond * 0.16), 420.0) - 50f;
            float top = 16f + (Noise(cloud) * 44f);
            block(painter, left, top + 5f, 34, 8, SKColors.White);
            block(painter, left + 7f, top, 18, 7, SKColors.White);
        }
    }

    private static void drawCity(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        SKColor wall = Mix(colors.Of(4), colors.Dark, 0.28f);
        double cityScroll = scene.Time * ColumnsPerSecond * 0.3;
        for (int index = 0; index < 34; index++)
        {
            int house = (int)Math.Floor(cityScroll / 11.0) + index;
            double left = (house * 11) - cityScroll;
            float energy = scene.Sound.Bands[house * 5 % 48];
            float height = 26f + (Noise(house) * 30f) + (energy * 42f);
            block(painter, left, 146f - height, 10, height, wall);
            for (int row = 4; row < height - 4f; row += 7)
            {
                block(painter, left + 2.0, 146f - height + row, 2, 3, row / height > 1f - energy ? colors.Of(1) : colors.Dark);
                block(painter, left + 6.0, 146f - height + row, 2, 3, row / height > 0.9f - energy ? colors.Of(1) : colors.Dark);
            }
        }

        SKColor bush = Mix(colors.Of(2), colors.Dark, 0.35f);
        double bushScroll = scene.Time * ColumnsPerSecond * 0.6;
        for (int index = 0; index < 30; index++)
        {
            int number = (int)Math.Floor(bushScroll / 14.0) + index;
            float height = 8f + (Noise(number, 3) * 13f) + (scene.Sound.Bands[number % 30] * 6f);
            block(painter, (number * 14) - bushScroll, 148f - height, 15, height, bush);
        }
    }

    // Der Boden ist ein Aussteuerungsanzeiger, darauf die Schläge des Basses.
    private static void drawGround(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        block(painter, 0, 146, Columns, Rows - 146, Mix(colors.Of(4), colors.Dark, 0.72f));
        block(painter, 0, 146, Columns, 4, colors.Of(2));
        block(painter, 0, 150, Columns, 2, Mix(colors.Of(2), colors.Dark, 0.45f));
        double scroll = scene.Time * ColumnsPerSecond;
        SKColor off = Mix(colors.Of(4), colors.Dark, 0.55f);
        for (int index = 0; index < 16; index++)
        {
            int column = (int)Math.Floor(scroll / 22.0) + index;
            float energy = scene.Sound.Bands[column * 3 % 60];
            for (int light = 0; light < 5; light++)
            {
                block(painter, (column * 22) - scroll + 2.0, 173 - (light * 4), 17, 3, light / 5f < energy ? colors.Of(column) : off);
            }
        }

        foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Kicks, scene.Time - 1.8, scene.Time + 3.4))
        {
            bool isNow = Math.Abs(hit.Time - scene.Time) < 0.07;
            block(painter, HeroColumn + ((hit.Time - scene.Time) * ColumnsPerSecond) - 3.0, isNow ? 139 : 141, 7, isNow ? 7 : 5, isNow ? SKColors.White : colors.Of(0));
        }
    }

    private static float noteRow(VisualScene scene, VisualNote note) => 126f - (scene.Song.PitchShare(note.Pitch) * 92f);

    private static void drawNotes(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        foreach (VisualNote note in scene.Song.LeadNotesStarting(scene.Time - 0.6, scene.Time + 3.6))
        {
            double column = HeroColumn + ((note.Time - scene.Time) * ColumnsPerSecond);
            float row = noteRow(scene, note);
            double age = scene.Time - note.Time;
            if (age < 0.0)
            {
                double center = row + Math.Round(Sine((scene.Time * 6.0) + (note.Seed % 11)));
                for (int line = 0; line < 5; line++)
                {
                    block(painter, column - 5.0 + line, center - line - 1.0, 10 - (line * 2), 1, line > 1 ? SKColors.White : colors.Of(1));
                    block(painter, column - 5.0 + line, center + line, 10 - (line * 2), 1, colors.Of(line > 2 ? 3 : 1));
                }

                for (double dot = 10.0; note.Length > 0.35 && dot < (note.Length * ColumnsPerSecond) - 4.0; dot += 8.0)
                {
                    block(painter, column + dot, row - 1f, 3, 3, colors.Of(1));
                }

                continue;
            }

            for (int spark = 0; spark < 8; spark++)
            {
                (double sine, double cosine) = Math.SinCos(spark / 8.0 * Math.Tau);
                block(painter, HeroColumn + (cosine * age * 62.0), row + (sine * age * 62.0) + (age * age * 40.0), 2, 2, spark % 2 == 1 ? colors.Of(1) : SKColors.White);
            }
        }
    }

    // Zwischen zwei Noten springt der Held im Bogen; in Pausen läuft er auf dem Boden.
    private static void drawHero(VisualPainter painter, VisualScene scene)
    {
        const double LongestJump = 1.4;
        ReadOnlySpan<VisualNote> passed = scene.Song.LeadNotesStarting(scene.Time - LongestJump, scene.Time + 1e-4);
        ReadOnlySpan<VisualNote> coming = scene.Song.LeadNotesStarting(scene.Time + 1e-4, scene.Time + LongestJump);
        float row = GroundRow;
        bool isJumping = false;
        if (passed.Length > 0 && coming.Length > 0 && coming[0].Time - passed[^1].Time < LongestJump)
        {
            double gap = coming[0].Time - passed[^1].Time;
            float share = (float)((scene.Time - passed[^1].Time) / Math.Max(1e-3, gap));
            row = Between(noteRow(scene, passed[^1]), noteRow(scene, coming[0]), share) - (MathF.Sin(share * MathF.PI) * MathF.Min(26f, (float)gap * 46f));
            isJumping = true;
        }
        else if (passed.Length > 0 && scene.Time - passed[^1].Time < 0.6)
        {
            float share = (float)((scene.Time - passed[^1].Time) / 0.6);
            row = Between(noteRow(scene, passed[^1]), GroundRow, share * share);
            isJumping = true;
        }
        else if (coming.Length > 0 && coming[0].Time - scene.Time < 0.45)
        {
            float share = (float)((coming[0].Time - scene.Time) / 0.45);
            row = Between(noteRow(scene, coming[0]), GroundRow, share * share);
            isJumping = true;
        }

        VisualColors colors = scene.Colors;
        bool isBlinking = scene.Kick > 0.4f;
        string[] legs = isJumping ? HeroLegs[2] : HeroLegs[(int)(scene.Time * 11.0) % 3];
        for (int line = 0; line < HeroBody.Length + legs.Length; line++)
        {
            string pixels = line < HeroBody.Length ? HeroBody[line] : legs[line - HeroBody.Length];
            for (int column = 0; column < pixels.Length; column++)
            {
                SKColor? color = pixels[column] switch
                {
                    'v' => colors.Of(4),
                    'g' => new SKColor(0x5B, 0x5F, 0x7A),
                    'w' => new SKColor(0xF2, 0xF5, 0xFF),
                    'd' => new SKColor(0x12, 0x0C, 0x2E),
                    'c' => isBlinking ? SKColors.White : new SKColor(0x3D, 0xF5, 0xE0),
                    'y' => isBlinking ? SKColors.White : colors.Of(1),
                    _ => null,
                };
                if (color is SKColor visible)
                {
                    block(painter, HeroColumn - 10f + (column * 2), MathF.Round(row) - 9f + (line * 2), 2, 2, visible);
                }
            }
        }
    }

    // Links oben: gesammelte Noten und der Takt, ohne Wörter und damit in jeder Sprache gleich.
    private static void drawScore(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        for (int line = 0; line < 4; line++)
        {
            block(painter, 8 + line, 11 - line, 8 - (line * 2), 1, line > 1 ? SKColors.White : colors.Of(1));
            block(painter, 8 + line, 12 + line, 8 - (line * 2), 1, colors.Of(1));
        }

        drawNumber(scene.Song.LeadNotesStarting(double.MinValue, scene.Time + 1e-4).Length, 3, 20, 7, SKColors.White);
        block(painter, 9, 22, 1, 10, SKColors.White);
        block(painter, 10, 22, 6, 5, colors.Of(0));
        drawNumber((int)(scene.Beat / 4.0) + 1, 3, 20, 22, colors.Of(1));

        void drawNumber(int number, int digitCount, int left, int top, SKColor color)
        {
            string text = number.ToString(CultureInfo.InvariantCulture).PadLeft(digitCount, '0');
            for (int position = 0; position < text.Length; position++)
            {
                int[] rows = Digits[text[position] - '0'];
                for (int row = 0; row < 5; row++)
                {
                    for (int column = 0; column < 3; column++)
                    {
                        if ((rows[row] & (4 >> column)) != 0)
                        {
                            block(painter, left + (position * 8) + (column * 2) + 1, top + (row * 2) + 1, 2, 2, colors.Dark);
                            block(painter, left + (position * 8) + (column * 2), top + (row * 2), 2, 2, color);
                        }
                    }
                }
            }
        }
    }
}
