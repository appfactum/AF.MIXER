using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Rock: Verstärkerwand mit glühenden Röhren und pumpenden Lautsprechern, davor ein Gitarrenhals. Jede Note leuchtet auf
/// ihrer Saite und ihrem Bund und bringt die Saite zum Schwingen.
/// </summary>
public sealed class RockStyle : VisualStyle
{
    private const float NeckTop = 752f;
    private const float NeckHeight = 262f;
    private const float NutX = 96f;
    private const int FretCount = 17;

    // Leere Saiten der Gitarre von tief nach hoch: E A D G H E.
    private static readonly int[] OpenStrings = [40, 45, 50, 55, 59, 64];

    private static readonly SKColor Cream = new(0xF1, 0xE3, 0xC4);

    /// <inheritdoc />
    public override string Identifier => "rock";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#120b08", "#3a1c12", "#ff9a2e", "#e63323", "#ffd98a", "#2fb5a8", "#fff3dc");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, colors.Dark, colors.Middle, colors.Dark);
        for (int stack = 0; stack < 4; stack++)
        {
            drawStack(painter, scene, stack);
        }

        drawSpotlights(painter, scene);
        drawNeck(painter, scene);
    }

    private static void drawStack(VisualPainter painter, VisualScene scene, int stack)
    {
        const float StackWidth = 436f;
        VisualColors colors = scene.Colors;
        float left = 40f + (stack * 468f);
        SKColor leather = Mix(colors.Dark, SKColors.Black, 0.35f);

        // Verstärker mit Reglern, Kontrolllampe und Röhren hinter dem Gitter.
        painter.RoundRectangle(left, 52f, StackWidth, 168f, 16f, leather);
        painter.Rectangle(left + 20f, 70f, StackWidth - 40f, 62f, Mix(colors.Middle, SKColors.Black, 0.55f));
        painter.IsAdditive = true;
        for (int tube = 0; tube < 6; tube++)
        {
            float heat = 0.35f + (0.65f * scene.Sound.Bands[Math.Min(63, (stack * 14) + (tube * 2))]);
            float center = left + 58f + (tube * 64f);
            painter.Glow(center, 102f, 62f, colors.Of(0), heat * 0.85f);
            painter.RoundRectangle(center - 11f, 78f, 22f, 48f, 10f, Fade(colors.Of(0), 0.3f * heat));
            painter.Line(center, 88f, center, 118f, Mix(colors.Of(0), SKColors.White, heat * 0.7f), 4f);
        }

        painter.IsAdditive = false;
        painter.Rectangle(left + 20f, 146f, StackWidth - 40f, 56f, Mix(Cream, colors.Of(2), 0.4f));
        for (int knob = 0; knob < 7; knob++)
        {
            float center = left + 54f + (knob * 46f);
            float turn = (2.4f + (4.5f * scene.Sound.Bands[knob * 8])) % MathF.Tau;
            painter.Disc(center, 174f, 17f, leather);
            painter.Line(center, 174f, center + (MathF.Cos(turn) * 14f), 174f + (MathF.Sin(turn) * 14f), Cream, 4f);
        }

        float lamp = scene.Song.PartCount == 0 ? scene.Sound.Level : scene.Song.PartPulse(stack % scene.Song.PartCount, scene.Time, 0.3);
        painter.Disc(left + StackWidth - 48f, 174f, 11f, Mix(colors.Of(1), SKColors.White, lamp * 0.6f));
        painter.IsAdditive = true;
        painter.Glow(left + StackWidth - 48f, 174f, 50f, colors.Of(1), 0.3f + (0.7f * lamp));
        painter.IsAdditive = false;

        // Box mit vier Lautsprechern: außen Bass, innen Mitten.
        painter.RoundRectangle(left, 232f, StackWidth, 506f, 16f, leather);
        painter.RoundRectangle(left + 20f, 252f, StackWidth - 40f, 466f, 8f, Mix(colors.Middle, colors.Dark, 0.35f));
        for (int speaker = 0; speaker < 4; speaker++)
        {
            float centerX = left + 118f + (speaker % 2 * 200f);
            float centerY = 370f + (speaker / 2 * 230f);
            float energy = stack is 0 or 3 ? (scene.Sound.Bass * 0.6f) + (scene.Kick * 0.6f) : (scene.Sound.Middle * 0.7f) + (scene.Snare * 0.5f);
            float push = 1f + (0.2f * Math.Min(1.2f, energy));
            painter.Disc(centerX, centerY, 95f, leather);
            painter.Sphere(centerX, centerY, 86f, Mix(colors.Dark, SKColors.White, 0.2f), Mix(colors.Dark, SKColors.White, 0.06f), leather);
            painter.Circle(centerX, centerY, 66f * push, Fade(colors.Of(0), 0.15f + (0.5f * energy)), 4f);
            painter.Circle(centerX, centerY, 46f * push, Fade(SKColors.White, 0.12f), 3f);
            painter.Sphere(centerX, centerY, 28f * push, Mix(Cream, colors.Of(0), 0.2f), Mix(colors.Middle, Cream, 0.3f), colors.Dark);
        }

        // Bespannung: feines Gewebe über den Lautsprechern.
        SKColor cloth = Fade(Mix(colors.Of(0), Cream, 0.4f), 0.16f);
        for (int thread = 0; thread < 34; thread++)
        {
            painter.Rectangle(left + 22f + (thread * 11.8f), 252f, 3f, 466f, cloth);
        }

        for (int thread = 0; thread < 39; thread++)
        {
            painter.Rectangle(left + 20f, 254f + (thread * 12f), StackWidth - 40f, 3f, cloth);
        }
    }

    private static void drawSpotlights(VisualPainter painter, VisualScene scene)
    {
        painter.IsAdditive = true;
        for (int spot = 0; spot < 5; spot++)
        {
            float origin = 160f + (spot * 400f);
            float target = origin + (Sine((scene.Beat * 0.39) + (spot * 1.7)) * 420f);
            float strength = 0.14f + (0.16f * scene.Sound.Level) + (0.24f * (spot % 2 == 0 ? scene.Kick : scene.Snare));
            SKColor color = scene.Colors.Of(spot % 4);
            painter.Polygon(
                [new SKPoint(origin - 14f, -20f), new SKPoint(origin + 14f, -20f), new SKPoint(target + 190f, 820f), new SKPoint(target - 190f, 820f)],
                new SKPoint(origin, -20f), new SKPoint(target, 820f), Fade(color, strength * 1.6f), Fade(color, 0f));
            painter.Glow(origin, 0f, 130f, Mix(color, SKColors.White, 0.4f), 0.5f + strength);
        }

        painter.IsAdditive = false;
    }

    private static float fretX(int fret) => NutX + ((1f - MathF.Pow(2f, -fret / 12f)) * 2_920f);

    private static float stringY(int index) => NeckTop + NeckHeight - 26f - (index * ((NeckHeight - 52f) / 5f));

    // Tonhöhe auf Saite und Bund; außerhalb des Griffbretts wird um Oktaven verschoben.
    private static (int StringIndex, int Fret) locate(int pitch)
    {
        while (pitch < OpenStrings[0])
        {
            pitch += 12;
        }

        while (pitch > OpenStrings[^1] + FretCount - 1)
        {
            pitch -= 12;
        }

        // Lage um den fünften Bund: die höchste Saite, auf der die Note mindestens im dritten Bund liegt.
        for (int index = OpenStrings.Length - 1; index > 0; index--)
        {
            if (pitch - OpenStrings[index] >= 3)
            {
                return (index, pitch - OpenStrings[index]);
            }
        }

        return (0, pitch - OpenStrings[0]);
    }

    private static void drawNeck(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, NeckTop - 60f, Width, 60f, Fade(SKColors.Black, 0f), Fade(SKColors.Black, 0.65f));
        painter.Rectangle(0f, NeckTop + NeckHeight, Width, Height, Mix(colors.Dark, SKColors.Black, 0.5f));
        SKColor wood = Mix(new SKColor(0x4A, 0x26, 0x14), colors.Middle, 0.3f);
        painter.Gradient(0f, NeckTop, Width, NeckHeight, Mix(wood, SKColors.White, 0.14f), wood, Mix(wood, SKColors.Black, 0.45f));
        for (int grain = 0; grain < 60; grain++)
        {
            painter.Rectangle(Noise(grain) * Width, NeckTop + (Noise(grain, 2) * NeckHeight), 120f + (Noise(grain, 3) * 400f), 2f, Fade(SKColors.Black, 0.13f));
        }

        for (int fret = 1; fret <= FretCount; fret++)
        {
            float place = fretX(fret);
            float middle = (place + fretX(fret - 1)) / 2f;
            if (fret is 3 or 5 or 7 or 9 or 15 or 17)
            {
                painter.Disc(middle, NeckTop + (NeckHeight / 2f), 15f, Fade(Cream, 0.85f));
            }
            else if (fret == 12)
            {
                painter.Disc(middle, NeckTop + 68f, 15f, Fade(Cream, 0.85f));
                painter.Disc(middle, NeckTop + NeckHeight - 68f, 15f, Fade(Cream, 0.85f));
            }

            painter.Tube(place - 5f, NeckTop, 10f, NeckHeight, 3f, new SKColor(0x6B, 0x66, 0x60), SKColors.White, new SKColor(0x7A, 0x75, 0x6E));
        }

        painter.Rectangle(NutX - 18f, NeckTop, 20f, NeckHeight, Cream);
        Span<float> swings = stackalloc float[6];
        Span<int> frets = stackalloc int[6];
        swings.Clear();
        frets.Clear();
        ReadOnlySpan<VisualNote> notes = scene.Song.NotesStarting(scene.Time - 1.6, scene.Time + 1e-4);
        foreach (VisualNote note in notes)
        {
            (int index, int fret) = locate(note.Pitch);
            float swing = (float)Math.Exp(-(scene.Time - note.Time) / 0.45) * (0.5f + (0.5f * note.Velocity));
            if (swing >= swings[index] * 0.8f)
            {
                swings[index] = Math.Max(swing, swings[index]);
                frets[index] = fret;
            }
        }

        for (int index = 0; index < 6; index++)
        {
            drawString(painter, scene, index, swings[index], frets[index]);
        }

        foreach (VisualNote note in notes)
        {
            drawTouch(painter, scene, note);
        }
    }

    private static void drawString(VisualPainter painter, VisualScene scene, int index, float swing, int fret)
    {
        const int PointCount = 61;
        float row = stringY(index);
        float thickness = 7.5f - (index * 0.95f);
        float start = fretX(fret);
        Span<SKPoint> points = stackalloc SKPoint[PointCount];
        for (int point = 0; point < PointCount; point++)
        {
            float share = point / (float)(PointCount - 1);
            float bulge = MathF.Sin(share * MathF.PI) * swing * 15f;
            points[point] = new SKPoint(start + (share * (2_000f - start)), row + (bulge * Sine((scene.Time * (96.0 + (index * 14.0))) + (share * 9f))));
        }

        painter.Rectangle(0f, row + 7f, Width, thickness, Fade(SKColors.Black, 0.35f));
        painter.Line(0f, row, start, row, new SKColor(0xC9, 0xC2, 0xB6), thickness);
        painter.Polyline(points, Mix(new SKColor(0xD9, 0xD2, 0xC6), scene.Colors.Of(2), swing), thickness);
        if (swing > 0.05f)
        {
            painter.IsAdditive = true;
            painter.Polyline(points, Fade(scene.Colors.Of(0), swing * 0.35f), thickness + 16f);
            painter.IsAdditive = false;
        }
    }

    private static void drawTouch(VisualPainter painter, VisualScene scene, VisualNote note)
    {
        float age = (float)(scene.Time - note.Time);
        float light = scene.Time < note.End ? Math.Max(0.55f, MathF.Exp(-age / 0.5f)) : MathF.Exp(-(float)(scene.Time - note.End) / 0.16f) * 0.55f;
        if (light < 0.03f)
        {
            return;
        }

        (int index, int fret) = locate(note.Pitch);
        float column = fret == 0 ? NutX - 8f : fretX(fret) - 30f;
        float row = stringY(index);
        SKColor color = scene.Colors.Of(note.Part);
        painter.IsAdditive = true;
        painter.Glow(column, row, 70f + (120f * light), color, light);
        painter.IsAdditive = false;
        painter.Disc(column, row, 21f, Fade(color, light));
        painter.Disc(column, row, 11f, Fade(SKColors.White, light));
        if (age < 0.4f)
        {
            painter.Circle(column, row, 24f + (age * 170f), Fade(color, 1f - (age / 0.4f)), 5f);
        }
    }
}
