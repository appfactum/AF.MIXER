using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Androidin: Sie hört mit geschlossenen Augen zu und bewegt sich nicht – der Klang liegt in der Luft. Vom Kopfhörer aus
/// wandern Schleier aus Licht durch den Raum, je Frequenzbereich einer; Bassschläge werfen Druckwellen, jede Note
/// leuchtet als Lichtpunkt auf und zerstäubt. Dasselbe Licht streift ihr Gesicht.
/// </summary>
public sealed class AndroidStyle : VisualStyle
{
    /// <summary>Mitte des Leuchtrings am Kopfhörer.</summary>
    internal const float CupX = 1_686f;

    /// <summary>Mitte des Leuchtrings am Kopfhörer.</summary>
    internal const float CupY = 714f;

    private const int VeilCount = 6;
    private const int VeilLines = 15;
    private const int VeilPoints = 60;
    private const float TravelSeconds = 1.9f;
    private const double WaveSeconds = 1.5;
    private const double NoteSeconds = 1.9;
    private const int DustCount = 300;

    /// <inheritdoc />
    public override string Identifier => "android";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#04030b", "#1a0c33", "#ff2f8a", "#1fc8ff", "#8f5bff", "#ff8a3c", "#6dffe0");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        SoundFrame sound = scene.Sound;
        painter.Gradient(0f, 0f, Width, Height, colors.Dark, Mix(colors.Dark, colors.Middle, 0.55f), colors.Dark);
        painter.IsAdditive = true;
        painter.Glow(420f, 420f, 900f + (260f * scene.Kick), colors.Of(0), 0.16f + (0.26f * sound.Bass));
        painter.Glow(1_350f, 150f, 950f, colors.Of(2), 0.12f + (0.24f * sound.Middle));
        painter.Glow(1_800f, 760f, 800f, colors.Of(1), 0.12f + (0.22f * sound.High));
        drawRays(painter, scene);
        drawWaves(painter, scene);
        for (int veil = 0; veil < VeilCount; veil++)
        {
            drawVeil(painter, scene, veil, isFront: false);
        }

        drawDust(painter, scene, isFront: false);
        painter.IsAdditive = false;
        drawHead(painter, scene);
        painter.IsAdditive = true;
        painter.Glow(CupX, CupY, 300f + (170f * scene.Kick), colors.Of(1), 0.10f + (0.34f * scene.Kick));
        painter.Ellipse(CupX, CupY, 1_250f, 3f + (5f * scene.Kick), Fade(colors.Of(1), 0.30f * scene.Kick));
        drawVeil(painter, scene, 1, isFront: true);
        drawNotes(painter, scene);
        drawDust(painter, scene, isFront: true);
        painter.IsAdditive = false;
    }

    private static void drawHead(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        SoundFrame sound = scene.Sound;
        Span<float> segments = stackalloc float[AndroidPortrait.SegmentCount];
        for (int segment = 0; segment < segments.Length; segment++)
        {
            int band = segment * (SoundFrame.BandCount - 4) / segments.Length;
            float strength = MathF.Max(sound.Bands[band], sound.Bands[band + 1]);
            segments[segment] = 0.12f + (0.88f * strength * strength);
        }

        float bass = sound.Bass * sound.Bass;
        float middle = sound.Middle * sound.Middle;
        float high = sound.High * sound.High;
        AndroidPortrait.Shared.Draw(painter, new PortraitLights(
            0.20f + (0.13f * sound.Level) + (0.06f * scene.Snare),
            AndroidPortrait.LightOf(colors.Of(0), 0.16f + (0.75f * bass) + (0.45f * scene.Kick)),
            AndroidPortrait.LightOf(colors.Of(1), 0.14f + (1.0f * middle) + (0.25f * scene.Snare)),
            AndroidPortrait.LightOf(colors.Of(1), 0.34f + (0.25f * sound.Level)),
            AndroidPortrait.LightOf(colors.Of(1), 0.04f + (0.40f * high) + (0.18f * scene.Snare)),
            AndroidPortrait.LightOf(colors.Of(0), 0.03f + (0.80f * bass)),
            AndroidPortrait.LightOf(colors.Of(2), 0.03f + (1.1f * middle)),
            AndroidPortrait.LightOf(colors.Of(1), 0.03f + (1.1f * high)),
            AndroidPortrait.LightOf(colors.Of(3), 0.10f + (1.3f * bass) + (0.8f * scene.Kick))), segments);
    }

    // Gegenlicht: Strahlen hinter dem Kopf, jeder ein Frequenzbereich.
    private static void drawRays(VisualPainter painter, VisualScene scene)
    {
        const int RayCount = 40;
        const float CenterX = 1_060f;
        const float CenterY = 430f;
        Span<SKPoint> corners = stackalloc SKPoint[3];
        for (int ray = 0; ray < RayCount; ray++)
        {
            float strength = scene.Sound.Bands[(ray * 23) % 48];
            float angle = (float)((((ray / (double)RayCount) + (scene.Time * 0.006)) % 1.0) * Math.Tau);
            float half = 0.03f + (0.04f * Noise(ray, 5));
            float length = 900f + (900f * strength);
            corners[0] = new SKPoint(CenterX, CenterY);
            corners[1] = new SKPoint(CenterX + (MathF.Cos(angle - half) * length), CenterY + (MathF.Sin(angle - half) * length));
            corners[2] = new SKPoint(CenterX + (MathF.Cos(angle + half) * length), CenterY + (MathF.Sin(angle + half) * length));
            SKColor color = scene.Colors.Of(ray % 3);
            SKPoint end = new(CenterX + (MathF.Cos(angle) * length), CenterY + (MathF.Sin(angle) * length));
            painter.Polygon(corners, corners[0], end, Fade(color, 0.13f * strength * strength), Fade(color, 0.06f * strength * strength), Fade(color, 0f));
        }
    }

    // Druckwellen: Jeder Bassschlag läuft als Ring vom Kopfhörer durch den Raum, verbogen vom Klang jenes Augenblicks.
    private static void drawWaves(VisualPainter painter, VisualScene scene)
    {
        ReadOnlySpan<VisualHit> hits = VisualSong.HitsBetween(scene.Song.Kicks, scene.Time - WaveSeconds, scene.Time + 1e-4);
        if (scene.Song.Kicks.Length > 0)
        {
            foreach (VisualHit hit in hits)
            {
                drawWave(painter, scene, scene.Time - hit.Time, hit.Velocity);
            }

            return;
        }

        // Songs nur aus Aufnahmen: zwei Wellen je Sekunde, so stark wie der Bass bei ihrem Start.
        for (double start = Math.Floor(scene.Time * 2.0) / 2.0; start > scene.Time - WaveSeconds; start -= 0.5)
        {
            double age = scene.Time - start;
            drawWave(painter, scene, age, SoundTrail.Heard(scene, age, 6));
        }
    }

    private static void drawWave(VisualPainter painter, VisualScene scene, double age, float strength)
    {
        const int PointCount = 120;
        float progress = (float)(age / WaveSeconds);
        float fade = (1f - progress) * MathF.Sqrt(1f - progress) * strength;
        if (fade < 0.01f)
        {
            return;
        }

        Span<SKPoint> points = stackalloc SKPoint[PointCount + 1];
        for (int layer = 0; layer < 3; layer++)
        {
            float radius = 190f + (1_750f * EaseOut(progress * 0.8f)) - (layer * 34f);
            for (int point = 0; point <= PointCount; point++)
            {
                float turn = point % PointCount / (float)PointCount;
                float mirrored = MathF.Abs((turn * 2f) - 1f);
                float swell = SoundTrail.Heard(scene, age * 0.5, 4 + (int)(mirrored * 44f));
                (float sine, float cosine) = MathF.SinCos(turn * MathF.Tau);
                float reach = radius + (110f * swell * progress) + (10f * Sine((turn * Math.Tau * 9.0) + (scene.Time * 5.0)));
                points[point] = new SKPoint(CupX + (cosine * reach * 0.94f), CupY + (sine * reach));
            }

            SKColor color = scene.Colors.Of(layer);
            painter.Polyline(points, Fade(color, fade * 0.24f), 30f);
            painter.Polyline(points, Fade(Mix(color, SKColors.White, 0.3f), fade * (1.1f - (layer * 0.25f))), 4.5f - layer);
        }
    }

    // Ein Schleier: viele feine Linien, die der Klang vom Kopfhörer aus durchläuft – was links ankommt, klang vorhin.
    // Die Linien liegen in wenigen Bündeln; jedes Bündel wird auf einmal gezeichnet.
    private static void drawVeil(VisualPainter painter, VisualScene scene, int veil, bool isFront)
    {
        const int BundleCount = 3;
        Span<float> amplitudes = stackalloc float[VeilPoints];
        float loudest = SoundTrail.Measure(scene, 3 + (veil * 9), TravelSeconds, amplitudes);
        float opacity = (0.06f + (0.94f * loudest)) * (isFront ? 0.22f : 1f);
        SKColor near = scene.Colors.Of(veil + 1);
        SKColor far = scene.Colors.Of(veil);
        ReadOnlySpan<SKColor> course = isFront
            ? [Fade(far, 0f), far, near, Fade(near, 0f)]
            : [Fade(far, 0f), far, near, Mix(near, SKColors.White, 0.45f)];
        float startX = isFront ? 2_000f : 1_560f;
        float startY = isFront ? 1_120f : 640f;
        float endY = isFront ? 940f : 60f + (veil * 178f);
        float lift = isFront ? 0.4f : 1f;
        double time = scene.Time;
        double speed = (1.1 + (veil * 0.23)) * 2.4;
        SKPoint[] points = System.Buffers.ArrayPool<SKPoint>.Shared.Rent(VeilPoints * VeilLines);
        for (int point = 0; point < VeilPoints; point++)
        {
            float way = point / (VeilPoints - 1f);
            float open = MathF.Min(1f, way * 2.2f) * lift;
            float amplitude = amplitudes[point];
            float middle = Between(startY, endY, EaseOut(way));
            float placeX = Between(startX, -60f, way);
            double phase = (way * (7.0 + (veil * 1.3))) - (time * speed) + (veil * 2.1);
            float twist = (26f + (200f * amplitude)) * Sine((phase * 0.61) + 1.3);
            for (int line = 0; line < VeilLines; line++)
            {
                float share = line / (VeilLines - 1f);
                float swing = Sine(phase + (share * 1.5)) * (18f + (250f * amplitude));
                float ripple = Sine((way * 24.0) - (time * 9.0) + (share * 3.0) + veil) * 34f * amplitude;
                points[(line * VeilPoints) + point] = new SKPoint(placeX, middle + ((swing + ripple + ((share - 0.5f) * twist)) * open));
            }
        }

        for (int bundle = 0; bundle < BundleCount; bundle++)
        {
            // Außen hell, innen durchscheinend: Der Schleier wirkt wie gefaltete Seide.
            painter.Curves(points, VeilPoints, bundle, VeilLines, BundleCount, course, opacity * (bundle == 0 ? 0.95f : 0.62f), bundle == 0 ? 2.8f : 1.7f);
        }

        painter.Curves(points, VeilPoints, VeilLines / 2, VeilLines / 2 + 1, 1, course, opacity * 0.20f, 52f);
        System.Buffers.ArrayPool<SKPoint>.Shared.Return(points);
    }

    // Noten: Lichtpunkte in der Luft vor ihr, hoch wie der Ton; beim Anschlag hell, dann zerstäuben sie.
    private static void drawNotes(VisualPainter painter, VisualScene scene)
    {
        const int SparkCount = 12;
        foreach (VisualNote note in scene.Song.NotesStarting(scene.Time - NoteSeconds, scene.Time + 1e-4))
        {
            float age = (float)(scene.Time - note.Time);
            float rest = 1f - (age / (float)NoteSeconds);
            float light = MathF.Exp(-age / 0.32f) * (0.45f + (0.55f * note.Velocity));
            float placeX = 60f + (Noise(note.Seed, 1) * 640f);
            float placeY = 950f - (scene.Song.PitchShare(note.Pitch) * 800f) + ((Noise(note.Seed, 2) - 0.5f) * 120f);
            placeX -= 70f * age;
            SKColor color = scene.Colors.Of(note.Part);
            painter.Glow(placeX, placeY, 60f + (190f * light), color, 0.9f * light);
            painter.Disc(placeX, placeY, 3f + (11f * light), Fade(SKColors.White, light * 1.4f));
            painter.Circle(placeX, placeY, 16f + (150f * EaseOut(age / 0.8f)), Fade(color, 0.75f * MathF.Exp(-age / 0.25f)), 2.5f);
            painter.Ellipse(placeX, placeY, 260f * light, 2.2f, Fade(Mix(color, SKColors.White, 0.5f), 0.9f * light));
            for (int spark = 0; spark < SparkCount; spark++)
            {
                float angle = Noise(note.Seed, 10 + spark) * MathF.Tau;
                float reach = (40f + (230f * Noise(note.Seed, 40 + spark))) * EaseOut(age / 1.6f);
                float sparkX = placeX + (MathF.Cos(angle) * reach);
                float sparkY = placeY + (MathF.Sin(angle) * reach) - (30f * age * age);
                float size = (1.5f + (3f * Noise(note.Seed, 70 + spark))) * rest;
                painter.Disc(sparkX, sparkY, size, Fade(Mix(color, SKColors.White, 0.35f), rest * rest * note.Velocity));
            }
        }
    }

    // Staub, den der Klang vom Kopfhörer wegträgt; jedes Korn leuchtet mit seinem Frequenzbereich.
    private static void drawDust(VisualPainter painter, VisualScene scene, bool isFront)
    {
        for (int grain = isFront ? 0 : 1; grain < DustCount; grain += 2)
        {
            float depth = Noise(grain, 3);
            double lifeSeconds = 5.0 + (7.0 * Noise(grain, 4));
            double life = (scene.Time / lifeSeconds) + Noise(grain, 5);
            float progress = (float)(life - Math.Floor(life));
            int round = (int)Math.Floor(life) & 0xFFFF;
            float startY = 1_150f * Noise(grain, 100 + round);
            float placeX = Between(isFront ? 760f : 1_900f, -80f, progress);
            float placeY = startY + (60f * Sine((scene.Time * 0.7) + grain)) - (90f * progress);
            float strength = SoundTrail.Heard(scene, progress * 0.8, (grain * 7) % 60);
            float visible = MathF.Min(1f, 5f * progress) * MathF.Min(1f, 4f * (1f - progress));
            SKColor color = scene.Colors.Of(grain % 5);
            if (depth > 0.93f && !isFront)
            {
                painter.Glow(placeX, placeY, 40f + (50f * depth), color, visible * (0.08f + (0.42f * strength)));
            }
            else
            {
                float size = 1.2f + (3.2f * depth) + (2.5f * strength);
                painter.Disc(placeX, placeY, size, Fade(Mix(color, SKColors.White, 0.4f), visible * (0.12f + (0.88f * strength * strength))));
            }
        }
    }
}
