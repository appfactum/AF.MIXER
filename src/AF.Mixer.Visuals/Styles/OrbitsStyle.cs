using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Umlaufbahnen: ein Sonnensystem als Sequenzer. Jede Spur kreist in ein, zwei oder vier Takten einmal; ihre Noten liegen
/// als Lichter auf der Bahn und leuchten auf, wenn der Planet sie erreicht.
/// </summary>
public sealed class OrbitsStyle : VisualStyle
{
    private const float CenterX = 960f;
    private const float CenterY = 540f;
    private const float Tilt = 0.5f;
    private const int MaximumPlanets = 7;

    /// <inheritdoc />
    public override string Identifier => "orbits";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#070614", "#1f1147", "#ff8c42", "#4cc9f0", "#f72585", "#b8f35b", "#ffd166");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        painter.Radial(CenterX, 520f, 60f, 1_200f, Mix(colors.Middle, colors.Of(4), 0.12f), colors.Dark);
        for (int star = 0; star < 220; star++)
        {
            float twinkle = MathF.Abs(Sine((scene.Time * (0.4 + Noise(star, 3))) + star));
            float size = 1f + (Noise(star, 4) * 2.2f);
            painter.Rectangle(Noise(star) * Width, Noise(star, 2) * Height, size, size, Fade(SKColors.White, 0.25f + (0.6f * twinkle * (0.5f + scene.Sound.High))));
        }

        painter.IsAdditive = true;
        painter.Glow(CenterX, CenterY, 430f + (210f * scene.Kick), colors.Of(4), 0.65f);
        painter.Glow(CenterX, CenterY, 760f, colors.Of(0), 0.22f + (0.2f * scene.Sound.Bass));
        painter.IsAdditive = false;

        // Erst alles hinter der Sonne, dann die Sonne, dann alles davor.
        int planetCount = Math.Clamp(scene.Song.PartCount, 1, MaximumPlanets);
        for (int planet = 0; planet < planetCount; planet++)
        {
            float radius = orbitRadius(planet, planetCount);
            painter.EllipseLine(CenterX, CenterY, radius, radius * Tilt, Fade(colors.Of(planet), 0.4f), 3f);
        }

        for (int planet = 0; planet < planetCount; planet++)
        {
            drawOrbit(painter, scene, planet, planetCount, isFront: false);
        }

        drawSun(painter, scene);
        for (int planet = 0; planet < planetCount; planet++)
        {
            drawOrbit(painter, scene, planet, planetCount, isFront: true);
        }
    }

    private static float orbitRadius(int planet, int planetCount) => 270f + (planet * (planetCount <= 4 ? 175f : 560f / (planetCount - 1)));

    private static void drawOrbit(VisualPainter painter, VisualScene scene, int planet, int planetCount, bool isFront)
    {
        VisualSong song = scene.Song;
        SKColor color = scene.Colors.Of(planet);
        float radius = orbitRadius(planet, planetCount);
        double cycleBeats = planet switch { 0 => 4.0, 1 => 16.0, _ => 8.0 };
        double cycleStart = Math.Floor(scene.Beat / cycleBeats) * cycleBeats;
        foreach (VisualNote note in song.NotesStarting(song.TimeAt(cycleStart) - 0.002, song.TimeAt(cycleStart + cycleBeats) - 0.002))
        {
            if (note.Part != planet)
            {
                continue;
            }

            float angle = (float)((song.BeatAt(note.Time + 1e-6) - cycleStart) / cycleBeats * Math.Tau) - (MathF.PI / 2f);
            if (MathF.Sin(angle) > 0f != isFront)
            {
                continue;
            }

            SKPoint place = onOrbit(angle, radius + ((song.PitchShare(note.Pitch) - 0.5f) * 46f));
            double age = scene.Time - note.Time;
            float light = age >= 0.0 ? (float)Math.Exp(-age / 0.5) : 0f;
            painter.IsAdditive = true;
            painter.Glow(place.X, place.Y, 24f + (90f * light), color, 0.55f + light);
            painter.IsAdditive = false;
            painter.Disc(place.X, place.Y, 6f + (9f * light), age >= 0.0 ? SKColors.White : color);
            if (light > 0.05f)
            {
                float ring = (90f * (1f - light)) + 14f;
                painter.EllipseLine(place.X, place.Y, ring, ring * 0.6f, Fade(color, light), 4f);
            }
        }

        float planetAngle = (float)((scene.Beat - cycleStart) / cycleBeats * Math.Tau) - (MathF.PI / 2f);
        if (MathF.Sin(planetAngle) > 0f == isFront)
        {
            drawPlanet(painter, scene, planet, radius, planetAngle, color);
        }
    }

    private static void drawPlanet(VisualPainter painter, VisualScene scene, int planet, float radius, float angle, SKColor color)
    {
        SKPoint place = onOrbit(angle, radius);
        float size = (38f + (planet * 11f % 40f)) * (1f + (0.3f * scene.Song.PartPulse(planet, scene.Time, 0.2))) * (1f + (0.22f * MathF.Sin(angle)));
        painter.IsAdditive = true;
        for (int trail = 1; trail < 26; trail++)
        {
            SKPoint behind = onOrbit(angle - (trail * 0.028f), radius);
            painter.Glow(behind.X, behind.Y, size * (1.5f - (trail * 0.045f)), color, 0.2f * (1f - (trail / 26f)));
        }

        painter.IsAdditive = false;
        bool hasRing = planet == 2;
        SKColor ringColor = Fade(scene.Colors.Of(4), 0.8f);
        if (hasRing)
        {
            painter.EllipseLine(place.X, place.Y, size * 1.9f, size * 0.55f, ringColor, 7f, 180f, 180f, -17f);
        }

        painter.Sphere(place.X, place.Y, size, Mix(color, SKColors.White, 0.6f), color, Mix(color, scene.Colors.Dark, 0.75f));
        if (hasRing)
        {
            painter.EllipseLine(place.X, place.Y, size * 1.9f, size * 0.55f, ringColor, 7f, 0f, 180f, -17f);
        }
    }

    private static void drawSun(VisualPainter painter, VisualScene scene)
    {
        const int RayCount = 64;
        float size = 112f + (44f * scene.Sound.Bass) + (26f * scene.Kick);
        painter.IsAdditive = true;
        for (int ray = 0; ray < RayCount; ray++)
        {
            (float sine, float cosine) = MathF.SinCos((float)(((ray / (double)RayCount * Math.Tau) + (scene.Time * 0.1)) % Math.Tau));
            float outer = size + 10f + (95f * scene.Sound.Bands[ray < 32 ? ray * 2 : (63 - ray) * 2]);
            painter.Line(CenterX + (cosine * size), CenterY + (sine * size), CenterX + (cosine * outer), CenterY + (sine * outer), Fade(scene.Colors.Of(ray % 2 == 1 ? 4 : 0), 0.8f), 7f);
        }

        painter.IsAdditive = false;
        painter.Sphere(CenterX, CenterY, size, SKColors.White, scene.Colors.Of(4), scene.Colors.Of(0));
    }

    private static SKPoint onOrbit(float angle, float radius) => new(CenterX + (MathF.Cos(angle) * radius), CenterY + (MathF.Sin(angle) * radius * Tilt));
}
