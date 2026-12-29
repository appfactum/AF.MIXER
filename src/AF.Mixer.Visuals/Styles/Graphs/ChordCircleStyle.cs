using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles.Graphs;

/// <summary>
/// Akkordkreis: die zwölf Töne im Quintenkreis, oben das C. Klingende Töne leuchten, ihre Verbindungen spannen die Fläche des
/// Akkords auf. Außen herum läuft das Spektrum.
/// </summary>
public sealed class ChordCircleStyle : GraphStyle
{
    private const int ToneCount = 12;
    private const int TickCount = 180;
    private const float CenterX = 960f;
    private const float CenterY = 432f;
    private const float Radius = 305f;
    private const float AudibleLight = 0.12f;

    /// <inheritdoc />
    public override string Identifier => "chords";

    /// <inheritdoc />
    protected override float FloorY => 855f;

    /// <inheritdoc />
    protected override float FloorVeil => 0.3f;

    /// <inheritdoc />
    protected override void DrawFigure(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        Span<float> lights = stackalloc float[ToneCount];
        lights.Clear();
        measureLights(scene, lights);
        for (int ring = 0; ring < 4; ring++)
        {
            painter.Circle(CenterX, CenterY, Radius - (ring * 76f), Fade(SKColors.White, 0.1f), 1.5f);
        }

        for (int place = 0; place < ToneCount; place++)
        {
            SKPoint inner = at(place, 60f);
            SKPoint outer = at(place, Radius);
            painter.Line(inner.X, inner.Y, outer.X, outer.Y, Fade(SKColors.White, 0.08f), 1.5f);
        }

        drawChord(painter, scene, lights);
        for (int place = 0; place < ToneCount; place++)
        {
            SKPoint center = at(place, Radius);
            float light = lights[place];
            SKColor color = colorOf(scene, place);
            painter.IsAdditive = true;
            painter.Glow(center.X, center.Y, 40f + (75f * light), color, 0.2f + (0.6f * light));
            painter.IsAdditive = false;
            painter.Disc(center.X, center.Y, 10f + (17f * light), Mix(color, SKColors.White, light * 0.6f));
            painter.Circle(center.X, center.Y, 20f + (24f * light), Fade(color, 0.6f), 2f);
        }

        for (int tick = 0; tick < TickCount; tick++)
        {
            float share = (tick + 0.5f) / TickCount;
            float height = 1f - (Math.Abs(share - 0.5f) * 2f);
            float energy = LevelAt(scene.Sound.Bands, height * 58f);
            (float sine, float cosine) = MathF.SinCos((share * MathF.Tau) + (MathF.PI / 2f));
            const float Inner = Radius + 58f;
            float outer = Inner + 4f + (52f * energy);
            painter.Line(CenterX + (cosine * Inner), CenterY + (sine * Inner), CenterX + (cosine * outer), CenterY + (sine * outer), Fade(Shade(scene, height), 0.9f), 4f);
        }
    }

    private static void drawChord(VisualPainter painter, VisualScene scene, ReadOnlySpan<float> lights)
    {
        Span<SKPoint> corners = stackalloc SKPoint[ToneCount];
        int cornerCount = 0;
        float weakest = 1f;
        for (int place = 0; place < ToneCount; place++)
        {
            if (lights[place] > AudibleLight)
            {
                corners[cornerCount++] = at(place, Radius);
                weakest = Math.Min(weakest, lights[place]);
            }
        }

        if (cornerCount > 2)
        {
            painter.Polygon(
                corners[..cornerCount], new SKPoint(CenterX, CenterY - Radius), new SKPoint(CenterX, CenterY + Radius),
                Fade(scene.Colors.Of(0), 0.12f + (0.22f * weakest)), Fade(scene.Colors.Of(1), 0.05f + (0.1f * weakest)));
        }

        for (int first = 0; first < ToneCount; first++)
        {
            for (int second = first + 1; second < ToneCount; second++)
            {
                float light = lights[first] * lights[second];
                if (light > 0.03f)
                {
                    GlowingLine(painter, [at(first, Radius), at(second, Radius)], Mix(colorOf(scene, first), colorOf(scene, second), 0.5f), 1f + (3f * light), Math.Min(1f, light * 1.4f));
                }
            }
        }
    }

    // Platz im Quintenkreis zu jedem Ton: Von Platz zu Platz geht es sieben Halbtöne weiter.
    private static void measureLights(VisualScene scene, Span<float> lights)
    {
        foreach (VisualNote note in scene.Song.NotesAround(scene.Time, 3.0, 1e-4))
        {
            double age = scene.Time - note.Time;
            if (age < 0.0)
            {
                continue;
            }

            float light = (float)(scene.Time < note.End ? Math.Max(0.6, Math.Exp(-age / 0.6)) : 0.6 * Math.Exp(-(scene.Time - note.End) / 0.35));
            int place = note.Pitch % ToneCount * 7 % ToneCount;
            lights[place] = Math.Max(lights[place], light);
        }
    }

    private static SKColor colorOf(VisualScene scene, int place)
    {
        // Hin und zurück durch den Verlauf, damit auch der letzte Ton zum ersten passt.
        float share = place / (float)ToneCount * 2f;
        return Shade(scene, share <= 1f ? share : 2f - share);
    }

    private static SKPoint at(int place, float distance)
    {
        (float sine, float cosine) = MathF.SinCos((place / (float)ToneCount * MathF.Tau) - (MathF.PI / 2f));
        return new SKPoint(CenterX + (cosine * distance), CenterY + (sine * distance));
    }
}
