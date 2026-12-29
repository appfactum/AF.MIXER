using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Klanggarten: Jede Note pflanzt eine Blume. Die Tonhöhe bestimmt ihre Höhe, die Spur Form und Farbe.</summary>
public sealed class SoundGardenStyle : VisualStyle
{
    private const double LifeSeconds = 8.0;
    private const int MaximumFlowers = 70;

    private static readonly SKColor StemGreen = new(0x5F, 0xA5, 0x52);
    private static readonly SKColor LeafGreen = new(0x6C, 0xB8, 0x5A);

    /// <inheritdoc />
    public override string Identifier => "garden";

    /// <inheritdoc />
    public override bool IsLight => true;

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#274a3a", "#ffd9a8", "#3d7de0", "#ffd23f", "#ff7a3c", "#e8407a", "#9a55d6");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        drawLandscape(painter, scene);
        ReadOnlySpan<VisualNote> notes = scene.Song.NotesStarting(scene.Time - LifeSeconds, scene.Time);

        // Sehr dichte Songs: nur ein Teil der Noten blüht, immer derselbe.
        float share = Math.Min(1f, MaximumFlowers / (float)Math.Max(1, notes.Length));
        foreach (VisualNote note in notes)
        {
            if (Noise(note.Seed, 77) <= share)
            {
                drawFlower(painter, scene, note);
            }
        }

        drawGrass(painter, scene);
        drawButterflies(painter, scene);
    }

    private static void drawLandscape(VisualPainter painter, VisualScene scene)
    {
        const float SunX = 1_480f;
        const float SunY = 270f;
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, Mix(colors.Middle, new SKColor(0x8F, 0xD3, 0xF0), 0.75f), Mix(colors.Middle, SKColors.White, 0.45f), colors.Middle);
        for (int ring = 3; ring > 0; ring--)
        {
            painter.Disc(SunX, SunY, 105f + (ring * 46f * (1f + (scene.Sound.Bass * 0.7f))), Fade(colors.Of(1), 0.16f));
        }

        painter.Disc(SunX, SunY, 105f + (12f * scene.Kick), Mix(colors.Of(1), SKColors.White, 0.25f));
        drawHill(0.62f, 720f, 70f, 0.0);
        drawHill(0.68f, 800f, 55f, 2.0);

        void drawHill(float lightness, float top, float swell, double phase) => painter.Shape(
            path =>
            {
                path.MoveTo(0f, Height);
                for (float column = 0f; column <= Width; column += 40f)
                {
                    path.LineTo(column, top + (Sine((column * 0.0032) + phase) * swell) + (Sine((column * 0.009) + phase) * 18f));
                }

                path.LineTo(Width, Height);
                path.Close();
            },
            Mix(colors.Dark, colors.Middle, lightness));
    }

    private static void drawFlower(VisualPainter painter, VisualScene scene, VisualNote note)
    {
        VisualColors colors = scene.Colors;
        int seed = note.Seed;
        float age = (float)(scene.Time - note.Time);
        float growth = EaseOut(age / 0.55f);
        float wilting = Math.Clamp((age - 5.5f) / 2.5f, 0f, 1f);
        float opacity = 1f - wilting;
        float pitch = scene.Song.PitchShare(note.Pitch);
        float rootX = 80f + (((Noise(seed, 1) * 0.75f) + (pitch * 0.25f)) * 1_760f);
        float rootY = 900f + (Noise(seed, 5) * 130f);
        float height = (120f + (pitch * 480f)) * growth * (1f - (wilting * 0.45f));
        float sway = (Sine((scene.Time * 1.3) + (seed % 100)) * 16f * (height / 300f)) + (wilting * 60f);
        float blossomX = rootX + sway;
        float blossomY = rootY - height;
        painter.Outline(
            path =>
            {
                path.MoveTo(rootX, rootY);
                path.QuadTo(rootX, rootY - (height * 0.6f), blossomX, blossomY);
            },
            Fade(Mix(colors.Dark, StemGreen, 0.55f), opacity), 7f);
        SKColor leaf = Fade(Mix(colors.Dark, LeafGreen, 0.7f), opacity);
        painter.Ellipse(rootX - (20f * growth), rootY - (height * 0.35f), 24f * growth, 9f * growth, leaf, 34f);
        painter.Ellipse(rootX + (20f * growth), rootY - (height * 0.35f), 24f * growth, 9f * growth, leaf, -34f);

        float size = (24f + (30f * note.Velocity) + (Math.Min((float)note.Length, 2f) * 22f)) * EaseOut((age - 0.25f) / 0.4f)
            * (1f + (0.22f * MathF.Exp(-age / 0.25f)) + (scene.Kick * 0.06f));
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.Translate(blossomX, blossomY);
        canvas.RotateRadians((Noise(seed, 8) * MathF.Tau) + (float)(scene.Time * 0.12 % Math.Tau));
        drawPetals(painter, note.Part % 4, size, colors.Of(note.Part), opacity);
        painter.Disc(0f, 0f, size * 0.3f, Fade(Mix(colors.Of(1), SKColors.White, 0.15f), opacity));
        painter.Disc(0f, 0f, size * 0.14f, Fade(Mix(colors.Of(1), colors.Dark, 0.5f), opacity));
        canvas.Restore();
    }

    private static void drawPetals(VisualPainter painter, int kind, float size, SKColor color, float opacity)
    {
        SKCanvas canvas = painter.Canvas;
        SKColor base1 = Fade(color, opacity);
        SKColor base2 = Fade(Mix(color, SKColors.White, 0.18f), opacity);
        switch (kind)
        {
            case 0:
                for (int petal = 0; petal < 8; petal++)
                {
                    canvas.RotateDegrees(45f);
                    painter.Ellipse(size * 0.68f, 0f, size * 0.52f, size * 0.25f, petal % 2 == 0 ? base2 : base1);
                }

                break;
            case 1:
                for (int ring = 2; ring >= 0; ring--)
                {
                    SKColor ringColor = Fade(Mix(color, SKColors.White, 0.12f * ring), opacity);
                    for (int petal = 0; petal < 6; petal++)
                    {
                        canvas.RotateDegrees(60f);
                        painter.Disc(size * 0.24f * (ring + 1), 0f, size * 0.3f, ringColor);
                    }
                }

                break;
            case 2:
                for (int petal = 0; petal < 14; petal++)
                {
                    canvas.RotateDegrees(360f / 14f);
                    painter.Polygon([new SKPoint(0f, -size * 0.1f), new SKPoint(size * 1.15f, 0f), new SKPoint(0f, size * 0.1f)], petal % 2 == 0 ? base1 : base2);
                }

                break;
            default:
                for (int petal = 0; petal < 5; petal++)
                {
                    canvas.RotateDegrees(72f);
                    painter.Disc(size * 0.55f, 0f, size * 0.46f, petal % 2 == 0 ? base1 : base2);
                }

                break;
        }
    }

    private static void drawGrass(VisualPainter painter, VisualScene scene) => painter.Shape(
        path =>
        {
            for (int blade = 0; blade < 150; blade++)
            {
                float left = blade * 13f;
                float height = 40f + (Noise(blade) * 60f) + (scene.Sound.Bands[blade % 50] * 60f);
                float bend = Sine((scene.Time * 1.6) + (blade * 0.35)) * 12f;
                path.MoveTo(left, Height);
                path.QuadTo(left + 4f, Height - (height * 0.6f), left + bend + 6f, Height - height);
                path.LineTo(left + 16f, Height);
                path.Close();
            }
        },
        scene.Colors.Dark);

    private static void drawButterflies(VisualPainter painter, VisualScene scene)
    {
        SKCanvas canvas = painter.Canvas;
        for (int butterfly = 0; butterfly < 5; butterfly++)
        {
            float wing = (MathF.Abs(Sine((scene.Time * 11.0) + butterfly)) * 0.85f) + 0.15f;
            SKColor color = scene.Colors.Of(butterfly + 2);
            canvas.Save();
            canvas.Translate(Wrap((butterfly * 430.0) + (scene.Time * 70.0 * (1.0 + (butterfly * 0.1))), 2_100.0) - 90f, 330f + (butterfly * 62f) + (Sine((scene.Time * 1.7) + (butterfly * 2)) * 90f));
            canvas.RotateDegrees(-11f);
            for (int side = -1; side <= 1; side += 2)
            {
                painter.Ellipse(side * 17f * wing, -6f, 17f * wing, 20f, color, side * 23f);
                painter.Ellipse(side * 12f * wing, 14f, 11f * wing, 13f, color, side * -23f);
            }

            painter.Rectangle(-2.5f, -16f, 5f, 36f, scene.Colors.Dark);
            canvas.Restore();
        }
    }
}
