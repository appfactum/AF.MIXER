using System.Numerics;
using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Neon-Racer: Ein futuristischer Wagen aus Neonlinien rast nachts durch die Stadt, und die Musik kommt ihm entgegen.
/// Jede Note liegt als Licht auf der Straße und erreicht den Bug genau auf ihrem Ton, jeder Bassschlag ist ein Tor, durch
/// das er schießt. In den Hochhäusern leuchten so viele Stockwerke, wie ihr Frequenzbereich laut ist.
/// </summary>
public sealed class NeonRacerStyle : VisualStyle
{
    /// <summary>Das ganze Bild.</summary>
    internal static readonly SKRect Everything = new(0f, 0f, Width, Height);

    private const float Speed = 42f;
    private const double LookAheadSeconds = 2.6;
    private const float RoadHalfWidth = 5.6f;
    private const float BlockLength = 17f;
    private const int BlockCount = 12;
    private const float Horizon = BlockLength * BlockCount;

    /// <inheritdoc />
    public override string Identifier => "racer";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#04030d", "#1c0a3c", "#ff1f7d", "#10dcec", "#ff9a24", "#8b3dff", "#2f74ff");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        float sway = (0.35f * Sine(scene.Time * 0.6)) + (0.14f * Sine(scene.Time * 1.7));
        Vector3 car = new(sway, 0.012f * Sine(scene.Time * 23.0) * scene.Sound.Level, 0f);
        RoadCamera camera = new(
            new Vector3(3.05f + (0.25f * Sine(scene.Time * 0.31)), 1.62f + (0.12f * Sine(scene.Time * 0.43)), -5.7f),
            new Vector3(0.55f, 0.86f, 0.6f),
            -0.045f - (0.03f * Sine(scene.Time * 0.6)),
            new SKPoint(960f, 600f + (5f * scene.Kick)),
            1_560f + (45f * scene.Kick));
        double distance = scene.Time * Speed;

        drawSky(painter, scene, camera);
        drawCity(painter, scene, camera, distance);
        drawRoad(painter, scene, camera, distance);
        drawRibbons(painter, scene, camera);
        drawGates(painter, scene, camera, isPassed: false);
        drawNotes(painter, scene, camera, car);
        drawStreaks(painter, scene, camera, distance, isNear: false);

        using NeonTubes tubes = new();
        float wheelTurn = (float)(-distance / 0.4 % Math.Tau);
        NeonRacerCar.Add(painter, tubes, camera, scene, car, wheelTurn, isMirrored: true);
        tubes.Draw(painter, Everything);
        drawUnderglow(painter, scene, camera, car);
        drawImpacts(painter, scene, camera, car, isBehindCar: true);
        NeonRacerCar.Add(painter, tubes, camera, scene, car, wheelTurn, isMirrored: false);
        tubes.Draw(painter, Everything);
        painter.IsAdditive = true;
        NeonRacerCar.DrawReflections(painter, camera, scene, car);
        drawTrails(painter, scene, camera, car);
        painter.IsAdditive = false;
        drawImpacts(painter, scene, camera, car, isBehindCar: false);
        drawGates(painter, scene, camera, isPassed: true);
        drawStreaks(painter, scene, camera, distance, isNear: true);
    }

    // Himmel, Lichtdom über dem Fluchtpunkt und davor eine ferne Skyline, die das Spektrum zeigt.
    private static void drawSky(VisualPainter painter, VisualScene scene, RoadCamera camera)
    {
        const int TowerCount = 56;
        VisualColors colors = scene.Colors;
        SKPoint vanishing = camera.Project(new Vector3(0f, 0f, 3_000f));
        painter.Gradient(0f, 0f, Width, Height, colors.Dark, Mix(colors.Dark, colors.Middle, 0.9f), colors.Dark, colors.Dark);
        painter.IsAdditive = true;
        painter.Glow(vanishing.X, vanishing.Y, 900f + (200f * scene.Kick), colors.Of(0), 0.34f + (0.34f * scene.Sound.Bass));
        painter.Glow(vanishing.X - 500f, vanishing.Y - 260f, 800f, colors.Of(3), 0.22f + (0.20f * scene.Sound.Middle));
        painter.Glow(vanishing.X, vanishing.Y, 330f + (120f * scene.Kick), Mix(colors.Of(2), SKColors.White, 0.3f), 0.40f + (0.4f * scene.Sound.Level));
        for (int tower = 0; tower < TowerCount; tower++)
        {
            float mirrored = MathF.Abs(tower - ((TowerCount - 1) / 2f)) / (TowerCount / 2f);
            float loudness = scene.Sound.Bands[(int)(mirrored * 58f)];
            float across = (tower - (TowerCount / 2f)) * 9f;
            float height = 10f + (30f * Noise(tower, 21)) + (75f * loudness * loudness);
            Vector3 foot = new(across, 0f, Horizon + 40f);
            SKPoint bottom = camera.Project(foot);
            SKPoint top = camera.Project(foot + new Vector3(0f, height, 0f));
            SKColor color = colors.Of(tower % 5);
            painter.Line(top, bottom, Fade(color, 0.75f), Fade(color, 0.12f), 15f);
        }

        painter.IsAdditive = false;
    }

    // Hochhäuser zu beiden Seiten, von hinten nach vorn: dunkle Körper, Neonkanten, Stockwerke als Pegel.
    private static void drawCity(VisualPainter painter, VisualScene scene, RoadCamera camera, double distance)
    {
        long firstBlock = (long)Math.Floor(distance / BlockLength);
        for (int block = BlockCount - 1; block >= -1; block--)
        {
            long number = firstBlock + block;
            float start = (float)((number * BlockLength) - distance);
            for (int side = -1; side <= 1; side += 2)
            {
                drawBuilding(painter, scene, camera, start, side, (int)(number % 100_003 * 2) + (side > 0 ? 1 : 0));
            }
        }
    }

    private static void drawBuilding(VisualPainter painter, VisualScene scene, RoadCamera camera, float start, int side, int seed)
    {
        const float FloorHeight = 1.4f;
        float inner = side * (RoadHalfWidth + 7.5f + (7f * Noise(seed, 1)));
        float outer = inner + (side * (6f + (6f * Noise(seed, 2))));
        float end = start + 7f + (4.5f * Noise(seed, 3));
        float height = 9f + (30f * Noise(seed, 4) * Noise(seed, 5)) + (seed % 7 == 0 ? 16f : 0f);
        float haze = Math.Clamp(1.15f - (start / Horizon), 0f, 1f);
        SKColor color = scene.Colors.Of((int)(Noise(seed, 6) * 5f));
        SKColor second = scene.Colors.Of((int)(Noise(seed, 7) * 5f));
        float loudness = scene.Sound.Bands[(int)(Noise(seed, 8) * 56f)];
        float scale = Math.Clamp(camera.ScaleAt(new Vector3(inner, 3f, start)) / 60f, 0.5f, 3f);
        ReadOnlySpan<Vector3> front = [new(inner, 0f, start), new(inner, height, start), new(outer, height, start), new(outer, 0f, start)];
        ReadOnlySpan<Vector3> flank = [new(inner, 0f, start), new(inner, height, start), new(inner, height, end), new(inner, 0f, end)];
        SKColor wall = Fade(Mix(scene.Colors.Dark, scene.Colors.Middle, 0.25f), 0.94f);
        Vector3[] frontCorners = front.ToArray();
        Vector3[] flankCorners = flank.ToArray();
        painter.Shape(path => camera.Face(path, flankCorners), wall);
        painter.Shape(path => camera.Face(path, frontCorners), wall);

        // Fenster: Die Stockwerke leuchten so hoch hinauf, wie der Frequenzbereich des Hauses laut ist; darüber glimmen sie.
        int floorCount = (int)((height - 1f) / FloorHeight);
        int litCount = (int)(floorCount * (0.20f + (0.80f * loudness)));
        painter.IsAdditive = true;
        for (int zone = 0; zone < 2; zone++)
        {
            (int first, int last) = zone == 0 ? (0, litCount) : (litCount, floorCount);
            float opacity = haze * (zone == 0 ? 0.45f + (0.55f * loudness) : 0.13f);
            painter.Outline(path =>
            {
                for (int floor = first; floor < last; floor++)
                {
                    float up = 1.4f + (floor * FloorHeight);
                    for (int window = 0; window < 5; window++)
                    {
                        if (Noise(seed + window, 20 + floor) > 0.22f)
                        {
                            camera.Line(path, new Vector3(inner, up, Between(start, end, 0.07f + (window * 0.185f))), new Vector3(inner, up, Between(start, end, 0.19f + (window * 0.185f))));
                        }

                        if (window < 4 && Noise(seed + window, 100 + floor) > 0.30f)
                        {
                            camera.Line(path, new Vector3(Between(inner, outer, 0.10f + (window * 0.22f)), up, start), new Vector3(Between(inner, outer, 0.23f + (window * 0.22f)), up, start));
                        }
                    }
                }
            }, Fade(Mix(second, SKColors.White, zone == 0 ? 0.18f : 0f), opacity), 5f * scale);
        }

        // Kanten mit Schein, dazu blass ihr Spiegelbild auf der nassen Straße.
        for (int pass = 0; pass < 4; pass++)
        {
            float opacity = pass switch { 0 => 0.09f, 1 => 0.16f, 2 => 1f, _ => 0.13f };
            float thickness = pass switch { 0 => 15f, 1 => 8f, 2 => 3f, _ => 7f };
            float turned = pass == 3 ? -1f : 1f;
            painter.Outline(path =>
            {
                camera.Line(path, new Vector3(inner, 0f, start), new Vector3(inner, height * turned, start));
                camera.Line(path, new Vector3(inner, height * turned, start), new Vector3(outer, height * turned, start));
                camera.Line(path, new Vector3(outer, height * turned, start), new Vector3(outer, 0f, start));
                camera.Line(path, new Vector3(inner, height * turned, start), new Vector3(inner, height * turned, end));
                camera.Line(path, new Vector3(inner, height * turned, end), new Vector3(inner, 0f, end));
            }, Fade(color, opacity * haze * (0.65f + (0.5f * loudness))), thickness * scale);
        }

        painter.IsAdditive = false;
    }

    private static void drawRoad(VisualPainter painter, VisualScene scene, RoadCamera camera, double distance)
    {
        const float DashSpacing = 9f;
        VisualColors colors = scene.Colors;
        Vector3[] surface = [new(-RoadHalfWidth - 1.5f, 0f, -8f), new(-RoadHalfWidth - 1.5f, 0f, Horizon), new(RoadHalfWidth + 1.5f, 0f, Horizon), new(RoadHalfWidth + 1.5f, 0f, -8f)];
        painter.Shape(path => camera.Face(path, surface), Fade(Mix(colors.Dark, colors.Middle, 0.30f), 0.80f));
        float offset = Wrap(distance, DashSpacing);
        painter.IsAdditive = true;

        // Fahrbahnteiler; nah an der Kamera breiter, deshalb in zwei Abschnitten.
        for (int part = 0; part < 2; part++)
        {
            bool isNear = part == 0;
            painter.Outline(path =>
            {
                for (int dash = isNear ? -1 : 2; dash < (isNear ? 2 : 18); dash++)
                {
                    float start = (dash * DashSpacing) - offset;
                    camera.Line(path, new Vector3(-1.9f, 0f, start), new Vector3(-1.9f, 0f, start + 4.5f));
                    camera.Line(path, new Vector3(1.9f, 0f, start), new Vector3(1.9f, 0f, start + 4.5f));
                }
            }, Fade(Mix(colors.Of(1), SKColors.White, 0.4f), isNear ? 0.65f : 0.5f), isNear ? 9f : 3f);
        }

        float rail = 0.55f + (0.45f * scene.Sound.Bass) + (0.4f * scene.Kick);
        for (int side = -1; side <= 1; side += 2)
        {
            SKColor color = colors.Of(side < 0 ? 0 : 1);
            foreach ((float height, float strength) in (ReadOnlySpan<(float, float)>)[(0f, 0.8f), (0.55f, 1f), (0.95f, 1f)])
            {
                float across = side * (RoadHalfWidth + (height > 0f ? 1.2f : 0f));
                neonLine(painter, camera, new Vector3(across, height, -8f), new Vector3(across, height, 14f), color, rail * strength, 6f);
                neonLine(painter, camera, new Vector3(across, height, 14f), new Vector3(across, height, Horizon), color, rail * strength, 2.5f);
            }
        }

        painter.IsAdditive = false;
    }

    private static void neonLine(VisualPainter painter, RoadCamera camera, Vector3 start, Vector3 end, SKColor color, float power, float thickness)
    {
        for (int layer = 0; layer < 5; layer++)
        {
            painter.Outline(path => camera.Line(path, start, end), Fade(color, (0.035f + (0.025f * layer)) * power), thickness * (7f - (layer * 1.2f)));
        }

        painter.Outline(path => camera.Line(path, start, end), Fade(Mix(color, SKColors.White, 0.25f), power), thickness);
    }

    // Klangbänder neben der Straße: Der Klang läuft vom Horizont auf den Wagen zu und an ihm vorbei.
    private static void drawRibbons(VisualPainter painter, VisualScene scene, RoadCamera camera)
    {
        const int PointCount = 60;
        const int LineCount = 9;
        const double TravelSeconds = 0.7;
        float[] amplitudes = new float[PointCount];
        painter.IsAdditive = true;
        for (int ribbon = 0; ribbon < 4; ribbon++)
        {
            int side = ribbon % 2 == 0 ? -1 : 1;
            float loudest = SoundTrail.Measure(scene, 4 + (ribbon * 13), TravelSeconds, amplitudes);
            SKColor color = scene.Colors.Of(ribbon switch { 0 => 1, 1 => 0, 2 => 2, _ => 3 });
            float height = ribbon < 2 ? 2.2f : 4.6f;
            for (int line = 0; line < LineCount; line++)
            {
                float share = line / (LineCount - 1f);
                painter.Outline(path =>
                {
                    Span<Vector3> points = stackalloc Vector3[PointCount];
                    for (int point = 0; point < PointCount; point++)
                    {
                        // Punkte am Horizont liegen weiter auseinander; dort klingt das Neueste.
                        float way = point / (PointCount - 1f);
                        float ahead = -2.5f + (120f * (1f - way) * (1f - way));
                        float amplitude = amplitudes[point];
                        double phase = (ahead * 0.16) + (scene.Time * 9.0) + (ribbon * 1.9);
                        float swing = Sine(phase + (share * 1.3)) * (0.20f + (1.7f * amplitude));
                        float twist = (share - 0.5f) * (0.5f + (2.6f * amplitude)) * Sine((phase * 0.55) + 0.7);
                        points[point] = new Vector3(side * (RoadHalfWidth + 1.9f + (0.8f * Sine((phase * 0.7) + share))), height + swing + twist, ahead);
                    }

                    camera.Lines(path, points);
                }, Fade(color, (0.08f + (0.75f * loudest)) * (line % 4 == 0 ? 0.9f : 0.5f)), line % 4 == 0 ? 2.8f : 1.6f);
            }
        }

        painter.IsAdditive = false;
    }

    // Tore: Jeder Bassschlag steht als Neonbogen über der Straße und wird genau auf dem Schlag durchfahren.
    private static void drawGates(VisualPainter painter, VisualScene scene, RoadCamera camera, bool isPassed)
    {
        VisualSong song = scene.Song;
        double from = scene.Time - (isPassed ? 0.25 : 0.0);
        double until = isPassed ? scene.Time : scene.Time + LookAheadSeconds;
        painter.IsAdditive = true;
        if (song.Kicks.Length > 0)
        {
            ReadOnlySpan<VisualHit> hits = VisualSong.HitsBetween(song.Kicks, from, until);
            for (int hit = hits.Length - 1; hit >= 0; hit--)
            {
                drawGate(painter, scene, camera, hits[hit].Time, hits[hit].Velocity);
            }
        }
        else
        {
            // Songs nur aus Aufnahmen: ein Tor je Schlag des Takts.
            for (double beat = Math.Floor(song.BeatAt(until)); beat >= song.BeatAt(from); beat--)
            {
                drawGate(painter, scene, camera, song.TimeAt(beat), 0.8f);
            }
        }

        painter.IsAdditive = false;
    }

    private static void drawGate(VisualPainter painter, VisualScene scene, RoadCamera camera, double time, float velocity)
    {
        const int BarCount = 26;
        const float Side = RoadHalfWidth + 0.8f;
        const float Top = 6.2f;
        float ahead = (float)((time - scene.Time) * Speed);
        float light = Math.Clamp(1.2f - (ahead / (Speed * (float)LookAheadSeconds)), 0f, 1f) * velocity;
        SKColor color = scene.Colors.Of((int)((long)Math.Round(scene.Song.BeatAt(time)) % 5));
        float scale = Math.Clamp(camera.ScaleAt(new Vector3(0f, 3f, ahead)) / 90f, 0.4f, 3.2f);
        Vector3[] arch = [new(-Side, 0f, ahead), new(-Side, Top - 1.6f, ahead), new(-Side + 1.6f, Top, ahead), new(Side - 1.6f, Top, ahead), new(Side, Top - 1.6f, ahead), new(Side, 0f, ahead)];
        for (int part = 0; part < arch.Length - 1; part++)
        {
            neonLine(painter, camera, arch[part], arch[part + 1], color, light, 4.5f * scale);
        }

        // Das Spektrum hängt vom Querbalken.
        painter.Outline(path =>
        {
            for (int bar = 0; bar < BarCount; bar++)
            {
                float across = Between(-Side + 1.7f, Side - 1.7f, bar / (BarCount - 1f));
                float loudness = scene.Sound.Bands[(int)(MathF.Abs((bar * 2f / (BarCount - 1f)) - 1f) * 55f)];
                camera.Line(path, new Vector3(across, Top - 0.2f, ahead), new Vector3(across, Top - 0.2f - (1.7f * loudness * loudness), ahead));
            }
        }, Fade(Mix(color, SKColors.White, 0.3f), light * 0.75f), 5f * scale);
    }

    // Noten liegen als Lichter auf der Straße: tiefe links, hohe rechts. Sie erreichen den Bug genau auf ihrem Ton.
    private static void drawNotes(VisualPainter painter, VisualScene scene, RoadCamera camera, Vector3 car)
    {
        ReadOnlySpan<VisualNote> notes = scene.Song.NotesStarting(scene.Time, scene.Time + LookAheadSeconds);
        painter.IsAdditive = true;
        for (int index = notes.Length - 1; index >= 0; index--)
        {
            VisualNote note = notes[index];
            float ahead = car.Z + NeonRacerCar.Nose + (float)((note.Time - scene.Time) * Speed);
            float light = Math.Clamp(1.15f - ((float)(note.Time - scene.Time) / (float)LookAheadSeconds), 0f, 1f) * (0.5f + (0.5f * note.Velocity));
            float across = noteAcross(scene, note);
            float length = Math.Clamp((float)note.Length * Speed * 0.35f, 0.8f, 7f);
            SKColor color = scene.Colors.Of(note.Part);
            float scale = Math.Clamp(camera.ScaleAt(new Vector3(across, 0f, ahead)) / 110f, 0.35f, 2.2f);
            Vector3 tip = new(across, 0.28f, ahead);
            neonLine(painter, camera, tip, tip + new Vector3(0f, 0f, length), color, light, 6.5f * scale);
            neonLine(painter, camera, tip + new Vector3(-0.42f, 0f, 0.55f), tip, color, light, 4.5f * scale);
            neonLine(painter, camera, tip + new Vector3(0.42f, 0f, 0.55f), tip, color, light, 4.5f * scale);
            SKPoint spot = camera.Project(tip);
            painter.Glow(spot.X, spot.Y, 60f * scale, color, 0.8f * light);

            // Spiegelbild auf der Straße.
            painter.Outline(path => camera.Line(path, tip with { Y = -0.28f }, new Vector3(across, -0.28f, ahead + length)), Fade(color, 0.25f * light), 11f * scale);
        }

        painter.IsAdditive = false;
    }

    private static float noteAcross(VisualScene scene, VisualNote note) => ((scene.Song.PitchShare(note.Pitch) * 2f) - 1f) * (RoadHalfWidth - 0.9f);

    // Aufprall: Die Note zerspringt am Bug, ihre Funken fliegen am Wagen vorbei nach hinten.
    private static void drawImpacts(VisualPainter painter, VisualScene scene, RoadCamera camera, Vector3 car, bool isBehindCar)
    {
        const double ImpactSeconds = 0.55;
        const int SparkCount = 14;
        painter.IsAdditive = true;
        foreach (VisualNote note in scene.Song.NotesStarting(scene.Time - ImpactSeconds, scene.Time + 1e-4))
        {
            float age = (float)(scene.Time - note.Time);
            float rest = 1f - (age / (float)ImpactSeconds);
            float across = noteAcross(scene, note);
            SKColor color = scene.Colors.Of(note.Part);
            SKPoint center = camera.Project(new Vector3(across, 0.4f, car.Z + NeonRacerCar.Nose));
            if (isBehindCar)
            {
                painter.Glow(center.X, center.Y, 90f + (260f * EaseOut(age * 5f)), color, 0.75f * MathF.Exp(-age / 0.09f) * note.Velocity);
            }

            painter.Outline(path =>
            {
                for (int spark = 0; spark < SparkCount; spark++)
                {
                    float away = across + (((Noise(note.Seed, spark) * 2f) - 1f) * (0.4f + (5f * age)));
                    float height = MathF.Max(0.03f, 0.3f + (Noise(note.Seed, 30 + spark) * 4.5f * age) - (5f * age * age));
                    float ahead = car.Z + NeonRacerCar.Nose - (age * Speed * (0.12f + (0.30f * Noise(note.Seed, 60 + spark))));

                    // Die Kamera steht rechts: Was links vorbeifliegt, verdeckt der Wagen.
                    if (away < car.X != isBehindCar)
                    {
                        continue;
                    }

                    // Funken weichen dem Wagen seitlich aus.
                    if (MathF.Abs(away - car.X) < 1.2f)
                    {
                        away = car.X + (away >= car.X ? 1.2f : -1.2f);
                    }

                    camera.Line(path, new Vector3(away, height, ahead), new Vector3(away, height, ahead + 0.5f + (0.9f * rest)));
                }
            }, Fade(Mix(color, SKColors.White, 0.35f), rest * rest * (0.4f + (0.6f * note.Velocity))), 1.5f + (2.5f * rest));
        }

        painter.IsAdditive = false;
    }

    // Vorbeirasende Lichter: je lauter ihr Frequenzbereich, desto länger und heller der Strich.
    private static void drawStreaks(VisualPainter painter, VisualScene scene, RoadCamera camera, double distance, bool isNear)
    {
        const float Range = 120f;
        int first = isNear ? 1_000 : 0;
        int end = first + (isNear ? 46 : 170);
        painter.IsAdditive = true;
        for (int streak = first; streak < end; streak++)
        {
            float pace = 1.25f + (0.9f * Noise(streak, 1));
            float ahead = Range - Wrap((distance * pace) + (Range * Noise(streak, 2)), Range + 14f);
            if (ahead < 1f != isNear && isNear)
            {
                continue;
            }

            int side = streak % 2 == 0 ? -1 : 1;
            bool isOnRoad = Noise(streak, 3) < 0.35f;
            float across = side * (isOnRoad ? 1.5f + (4f * Noise(streak, 4)) : RoadHalfWidth + 1.4f + (4f * Noise(streak, 4)));
            float height = isOnRoad ? 0.02f : 0.2f + (9f * Noise(streak, 5) * Noise(streak, 6));
            float loudness = scene.Sound.Bands[streak * 7 % 60];
            float length = 2f + (13f * loudness);
            float haze = Math.Clamp(1.2f - (ahead / Range), 0f, 1f);
            SKColor color = scene.Colors.Of(streak % 5);
            float scale = Math.Clamp(camera.ScaleAt(new Vector3(across, height, MathF.Max(ahead, -4f))) / 130f, 0.5f, 3f);
            Vector3 start = new(across, height, ahead);
            Vector3 far = new(across, height, ahead + length);
            painter.Outline(path => camera.Line(path, start, far), Fade(color, haze * (0.05f + (0.20f * loudness))), 7f * scale);
            painter.Outline(path => camera.Line(path, start, far), Fade(Mix(color, SKColors.White, 0.25f), haze * (0.15f + (0.8f * loudness))), 2f * scale);
        }

        painter.IsAdditive = false;
    }

    // Licht unter dem Wagen, das mit dem Bass aufglüht, und die Scheinwerfer auf der Straße voraus.
    private static void drawUnderglow(VisualPainter painter, VisualScene scene, RoadCamera camera, Vector3 car)
    {
        painter.IsAdditive = true;
        float bass = (0.35f * scene.Sound.Bass) + (0.4f * scene.Kick);
        for (int part = 0; part < 5; part++)
        {
            SKPoint spot = camera.Project(car + new Vector3(0.5f, 0f, -2f + part));
            painter.Glow(spot.X, spot.Y, 300f - (part * 30f), scene.Colors.Of(part % 2 == 0 ? 0 : 3), 0.16f + (0.30f * bass));
        }

        SKPoint ahead = camera.Project(car + new Vector3(0f, 0.3f, 7f));
        painter.Glow(ahead.X, ahead.Y, 330f, Mix(scene.Colors.Of(1), SKColors.White, 0.5f), 0.30f + (0.2f * scene.Sound.Level));
        painter.IsAdditive = false;
    }

    // Lichtspuren der Rückleuchten, bis hinter die Kamera.
    private static void drawTrails(VisualPainter painter, VisualScene scene, RoadCamera camera, Vector3 car)
    {
        foreach (Vector3 lamp in NeonRacerCar.Lamps)
        {
            Vector3 start = car + lamp;
            for (int part = 0; part < 6; part++)
            {
                float fade = (1f - (part / 6f)) * (0.20f + (0.45f * scene.Kick));
                Vector3 from = start - new Vector3(0f, 0f, part * 0.42f);
                Vector3 until = start - new Vector3(0f, 0f, (part + 1) * 0.42f);
                painter.Outline(path => camera.Line(path, from, until), Fade(scene.Colors.Of(part < 2 ? 2 : 0), fade * 0.5f), 7f + part);
            }

            SKPoint spot = camera.Project(start);
            painter.Glow(spot.X, spot.Y, 80f + (110f * scene.Kick), scene.Colors.Of(0), 0.25f + (0.45f * scene.Kick));
        }
    }
}
