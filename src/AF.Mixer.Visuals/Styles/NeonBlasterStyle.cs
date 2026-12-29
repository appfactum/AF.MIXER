using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Neon-Blaster: ein Ghettoblaster der 80er, nur aus gebogenen Leuchtröhren, schwebt im Raum und pulsiert mit dem Bass.
/// Die Musik liegt um ihn in der Luft: Schallringe, Schleier und Funken gehen von den Boxen aus, jede Note springt als
/// kleine Neonform heraus. Die Skala zeigt das Spektrum, die Kassette läuft, die Pegel schlagen aus.
/// </summary>
public sealed class NeonBlasterStyle : VisualStyle
{
    private const float HalfWidth = 2.40f;
    private const float HalfHeight = 1.28f;
    private const float Back = -1f;
    private const float SpeakerAcross = 1.44f;
    private const float SpeakerUp = -0.40f;
    private const double WaveSeconds = 1.1;
    private const double ShapeSeconds = 2.4;

    private static readonly SKRect s_glowArea = new(380f, 0f, Width, Height);

    /// <inheritdoc />
    public override string Identifier => "blaster";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#030305", "#10101c", "#fff000", "#00ff3c", "#ff0a2a", "#fff000", "#00ff3c");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        VisualColors colors = scene.Colors;
        SoundFrame sound = scene.Sound;
        TiltedSpace space = new(
            new SKPoint(945f, 610f + (12f * Sine(scene.Time * 1.1))),
            -0.50 + (0.10 * Math.Sin(scene.Time * 0.55)),
            -0.10 + (0.04 * Math.Sin(scene.Time * 0.8)),
            1f + (0.05f * scene.Kick) + (0.015f * sound.Bass),
            0.5f);
        SKPoint leftSpeaker = space.Project(-SpeakerAcross, SpeakerUp);
        SKPoint rightSpeaker = space.Project(SpeakerAcross, SpeakerUp);

        painter.Gradient(0f, 0f, Width, Height, colors.Dark, Mix(colors.Dark, colors.Middle, 0.8f), colors.Dark);
        painter.IsAdditive = true;
        painter.Glow(330f, 520f, 820f + (200f * scene.Kick), colors.Of(1), 0.10f + (0.16f * sound.Bass));
        painter.Glow(1_600f, 480f, 820f + (200f * scene.Kick), colors.Of(2), 0.12f + (0.20f * sound.Bass));
        painter.Glow(960f, 1_080f, 900f, colors.Of(0), 0.07f + (0.12f * sound.Middle));
        drawRings(painter, scene, leftSpeaker, 0);
        drawRings(painter, scene, rightSpeaker, 1);
        drawWaves(painter, scene, leftSpeaker, colors.Of(1));
        drawWaves(painter, scene, rightSpeaker, colors.Of(2));
        for (int veil = 0; veil < 4; veil++)
        {
            drawVeil(painter, scene, leftSpeaker, veil, isRight: false);
            drawVeil(painter, scene, rightSpeaker, veil, isRight: true);
        }

        drawShapes(painter, scene, isFront: false);
        drawSparks(painter, scene, leftSpeaker, rightSpeaker, isFront: false);
        drawBlaster(painter, scene, space);
        painter.IsAdditive = true;
        foreach (SKPoint speaker in (ReadOnlySpan<SKPoint>)[leftSpeaker, rightSpeaker])
        {
            painter.Glow(speaker.X, speaker.Y, 330f + (150f * scene.Kick), colors.Of(1), (0.06f + (0.22f * scene.Kick)) * NeonTubes.CalmFor(colors.Of(1)));
            painter.Glow(speaker.X, speaker.Y, 130f + (60f * scene.Kick), colors.Of(2), (0.15f + (0.50f * scene.Kick)) * NeonTubes.CalmFor(colors.Of(2)));
        }

        drawShapes(painter, scene, isFront: true);
        drawSparks(painter, scene, leftSpeaker, rightSpeaker, isFront: true);
        painter.IsAdditive = false;
    }

    private static void drawBlaster(VisualPainter painter, VisualScene scene, TiltedSpace space)
    {
        SoundFrame sound = scene.Sound;
        Powers powers = new(
            0.62f + (0.5f * sound.Bass * sound.Bass) + (0.55f * scene.Kick),
            0.55f + (0.9f * sound.Middle * sound.Middle) + (0.2f * scene.Snare),
            0.55f + (0.9f * sound.High * sound.High) + (0.4f * scene.Snare));
        using NeonTubes tubes = new(space);
        addBack(tubes, scene, powers);
        tubes.Draw(painter, s_glowArea);

        // Dunkles Glas: Die Vorderseite verdeckt, was hinter ihr leuchtet.
        painter.Shape(path => new TubeBuilder(space, path).Frame(-HalfWidth, HalfHeight, HalfWidth, -HalfHeight, 0.2f), Fade(Mix(scene.Colors.Dark, SKColors.Black, 0.4f), 0.92f));
        addSpeaker(tubes, scene, powers, -SpeakerAcross);
        addSpeaker(tubes, scene, powers, SpeakerAcross);
        addTweeters(tubes, scene.Colors, powers, -2.24f);
        addTweeters(tubes, scene.Colors, powers, 1.18f);
        addScale(tubes, scene, powers);
        addCassette(tubes, scene, powers);
        addControls(tubes, scene, powers);
        tubes.Add(scene.Colors.Of(2), powers.Body, 11f, tube => tube.Frame(-HalfWidth, HalfHeight, HalfWidth, -HalfHeight, 0.2f, halfGap: 0.05f));
        tubes.Add(scene.Colors.Of(0), 0.55f + (0.4f * scene.Kick), 4f, tube => tube.Frame(-HalfWidth + 0.09f, HalfHeight - 0.09f, HalfWidth - 0.09f, -HalfHeight + 0.09f, 0.14f));
        tubes.Draw(painter, s_glowArea);
    }

    // Rückwand, Kanten, Lüftung, Griff, Antenne und Füße.
    private static void addBack(NeonTubes tubes, VisualScene scene, Powers powers)
    {
        const float HandleTop = HalfHeight + 0.60f;
        SKColor yellow = scene.Colors.Of(0);
        SKColor green = scene.Colors.Of(1);
        SKColor red = scene.Colors.Of(2);
        tubes.Add(red, powers.Body * 0.55f, 6f, tube =>
        {
            tube.Frame(-HalfWidth, HalfHeight, HalfWidth, -HalfHeight, 0.2f, Back);
            foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                tube.Line(side * HalfWidth, HalfHeight - 0.2f, side * HalfWidth, HalfHeight - 0.2f, 0f, Back);
                tube.Line(side * HalfWidth, 0.2f - HalfHeight, side * HalfWidth, 0.2f - HalfHeight, 0f, Back);
                tube.Line(side * (HalfWidth - 0.2f), HalfHeight, side * (HalfWidth - 0.2f), HalfHeight, 0f, Back);
                tube.Bend(-0.1f, ((side * 1.9f) - 0.16f, -HalfHeight), ((side * 1.9f) - 0.16f, -HalfHeight - 0.07f), ((side * 1.9f) + 0.16f, -HalfHeight - 0.07f), ((side * 1.9f) + 0.16f, -HalfHeight));
            }
        });
        tubes.Add(green, powers.Middle * 0.7f, 5f, tube =>
        {
            for (int slot = 1; slot <= 3; slot++)
            {
                tube.Line(HalfWidth, 0.9f, HalfWidth, -0.9f, slot * -0.25f, slot * -0.25f);
                tube.Line(-HalfWidth, 0.9f, -HalfWidth, -0.9f, slot * -0.25f, slot * -0.25f);
            }
        });
        tubes.Add(yellow, powers.High * 0.8f, 5f, tube =>
        {
            for (int button = 0; button < 5; button++)
            {
                float left = -0.95f + (button * 0.30f);
                tube.Bend(-0.35f, (left, HalfHeight), (left, HalfHeight + 0.09f), (left + 0.22f, HalfHeight + 0.09f), (left + 0.22f, HalfHeight));
            }
        });
        tubes.Add(yellow, powers.High, 6f, tube =>
        {
            tube.Line(1.75f, HalfHeight, 2.55f, HalfHeight + 1.02f, -0.85f, -0.85f);
            tube.Ring(2.57f, HalfHeight + 1.05f, 0.035f, -0.85f);
        });
        tubes.Add(red, powers.Body, 9f, tube =>
        {
            foreach (float depth in (ReadOnlySpan<float>)[-0.36f, -0.62f])
            {
                tube.Bend(depth, (-1.95f, HalfHeight), (-1.95f, HandleTop - 0.08f), (-1.87f, HandleTop), (1.87f, HandleTop), (1.95f, HandleTop - 0.08f), (1.95f, HalfHeight));
            }
        });
        tubes.Add(yellow, 0.7f + (0.6f * scene.Kick), 7f, tube => tube.Line(-1.72f, HandleTop - 0.16f, 1.72f, HandleTop - 0.16f, -0.36f, -0.36f));
    }

    // Trichter mit Tiefe; die Membran kommt beim Schlag nach vorn.
    private static void addSpeaker(NeonTubes tubes, VisualScene scene, Powers powers, float across)
    {
        const int ConeRings = 9;
        SKColor yellow = scene.Colors.Of(0);
        SKColor green = scene.Colors.Of(1);
        SKColor red = scene.Colors.Of(2);
        float bass = scene.Sound.Bass * scene.Sound.Bass;
        float kick = scene.Kick;
        float push = (0.16f * kick) + (0.05f * scene.Sound.Bass);
        tubes.Add(green, 0.40f + bass + (0.3f * kick), 2.6f, tube =>
        {
            for (int ring = 0; ring < ConeRings; ring++)
            {
                float inward = ring / (ConeRings - 1f);
                tube.Ring(across, SpeakerUp, 0.590f - (0.335f * inward), -0.03f - (0.38f * inward * MathF.Sqrt(inward)) + (push * inward));
            }
        });
        tubes.Add(green, 0.6f + (0.7f * bass) + (0.5f * kick), 7f, tube => tube.Ring(across, SpeakerUp, 0.665f, 0f, 0.27f, 0.96f));
        tubes.Add(yellow, 0.75f + (0.4f * bass) + (0.6f * kick), 10f, tube => tube.Ring(across, SpeakerUp, 0.775f, 0f, 0.77f, 0.97f));
        tubes.Add(red, 0.8f + (0.8f * bass) + (0.9f * kick), 8f, tube => tube.Ring(across, SpeakerUp, 0.205f, push - 0.36f));
        tubes.Add(red, 0.5f + kick, 3f, tube => tube.Ring(across, SpeakerUp, 0.11f, push - 0.28f));
        tubes.Add(red, powers.Middle * 0.8f, 4f, tube =>
        {
            for (int corner = 0; corner < 4; corner++)
            {
                float side = corner % 2 == 0 ? -1f : 1f;
                float vertical = corner < 2 ? -1f : 1f;
                float cornerAcross = across + (side * 0.80f);
                float cornerUp = SpeakerUp + (vertical * 0.74f);
                tube.Bend(0f, (cornerAcross, cornerUp - (vertical * 0.27f)), (cornerAcross, cornerUp), (cornerAcross - (side * 0.27f), cornerUp));
                tube.Ring(cornerAcross - (side * 0.085f), cornerUp - (vertical * 0.085f), 0.035f);
            }
        });
    }

    private static void addTweeters(NeonTubes tubes, VisualColors colors, Powers powers, float left)
    {
        const float Up = 0.80f;
        tubes.Add(colors.Of(0), powers.Middle, 5f, tube => tube.Frame(left, 1.10f, left + 1.06f, 0.50f, 0.08f));
        tubes.Add(colors.Of(1), powers.High, 5f, tube =>
        {
            tube.Ring(left + 0.28f, Up, 0.205f);
            tube.Ring(left + 0.78f, Up, 0.205f);
        });
        tubes.Add(colors.Of(2), powers.High, 4f, tube =>
        {
            foreach (float across in (ReadOnlySpan<float>)[left + 0.28f, left + 0.78f])
            {
                tube.Ring(across, Up, 0.125f);
                tube.Ring(across, Up, 0.04f);
            }
        });
    }

    // Skala: das Spektrum als Säulen aus kurzen Röhren, unten grün, dann gelb, oben rot.
    private static void addScale(NeonTubes tubes, VisualScene scene, Powers powers)
    {
        const int ColumnCount = 30;
        const int StepCount = 8;
        float[] bands = scene.Sound.Bands;
        tubes.Add(scene.Colors.Of(1), powers.Middle, 6f, tube => tube.Frame(-1.08f, 1.10f, 1.08f, 0.62f, 0.06f));
        for (int zone = 0; zone < 3; zone++)
        {
            (int first, int end) = zone switch { 0 => (0, 4), 1 => (4, 6), _ => (6, StepCount) };
            tubes.Add(zoneColor(scene.Colors, zone), 1.15f, 5.5f, tube =>
            {
                for (int column = 0; column < ColumnCount; column++)
                {
                    float level = bands[column * 2] * bands[column * 2];
                    int lit = Math.Min(end, 1 + (int)(level * (StepCount - 0.01f)));
                    float left = -0.98f + (column * 0.0676f);
                    for (int step = first; step < lit; step++)
                    {
                        float up = 0.675f + (step * 0.050f);
                        tube.Line(left, up, left + 0.036f, up);
                    }
                }
            });
        }
    }

    private static void addCassette(NeonTubes tubes, VisualScene scene, Powers powers)
    {
        const float ReelUp = -0.07f;
        double turn = scene.Time * -2.6 % Math.Tau;
        tubes.Add(scene.Colors.Of(2), powers.Body, 7f, tube => tube.Frame(-0.58f, 0.25f, 0.58f, -0.50f, 0.07f));
        tubes.Add(scene.Colors.Of(0), powers.Middle, 5f, tube =>
        {
            tube.Frame(-0.47f, 0.15f, 0.47f, -0.40f, 0.05f);
            tube.Bend(0f, (-0.30f, -0.40f), (-0.24f, -0.27f), (0.24f, -0.27f), (0.30f, -0.40f));
        });
        tubes.Add(scene.Colors.Of(1), powers.Middle, 4f, tube =>
        {
            tube.Frame(-0.34f, 0.06f, 0.34f, -0.20f, 0.11f);
            foreach (float across in (ReadOnlySpan<float>)[-0.21f, 0.21f])
            {
                tube.Ring(across, ReelUp, 0.085f);
                for (int spoke = 0; spoke < 3; spoke++)
                {
                    (float sine, float cosine) = MathF.SinCos((float)turn + (spoke * MathF.PI / 3f));
                    tube.Line(across - (cosine * 0.055f), ReelUp - (sine * 0.055f), across + (cosine * 0.055f), ReelUp + (sine * 0.055f));
                }
            }
        });
    }

    // Drehregler, Pegelanzeige und Tasten.
    private static void addControls(NeonTubes tubes, VisualScene scene, Powers powers)
    {
        const int KnobCount = 7;
        const int MeterSteps = 18;
        const int KeyCount = 5;
        const float KnobUp = 0.40f;
        SoundFrame sound = scene.Sound;
        tubes.Add(scene.Colors.Of(0), powers.High, 4.5f, tube =>
        {
            for (int knob = 0; knob < KnobCount; knob++)
            {
                tube.Ring(-0.54f + (knob * 0.18f), KnobUp, 0.062f);
            }
        });
        tubes.Add(scene.Colors.Of(2), 1f, 4f, tube =>
        {
            for (int knob = 0; knob < KnobCount; knob++)
            {
                float across = -0.54f + (knob * 0.18f);
                (float sine, float cosine) = MathF.SinCos(2.4f - (3.4f * sound.Bands[(knob * 8) + 3]));
                tube.Line(across, KnobUp, across + (cosine * 0.055f), KnobUp + (sine * 0.055f));
            }
        });

        int litAbove = (int)(MeterSteps * Math.Clamp((0.75f * sound.Level) + (0.35f * scene.Kick), 0f, 1f));
        int litBelow = (int)(MeterSteps * Math.Clamp((0.70f * sound.Level) + (0.30f * scene.Snare), 0f, 1f));
        for (int zone = 0; zone < 3; zone++)
        {
            (int first, int end) = zone switch { 0 => (0, 11), 1 => (11, 15), _ => (15, MeterSteps) };
            tubes.Add(zoneColor(scene.Colors, zone), 1.1f, 7f, tube =>
            {
                addMeter(tube, -0.60f, first, Math.Min(end, litAbove));
                addMeter(tube, -0.70f, first, Math.Min(end, litBelow));
            });
        }

        int pressed = (int)(scene.Beat * 2.0 % KeyCount);
        for (int key = 0; key < KeyCount; key++)
        {
            float left = -0.57f + (key * 0.234f);
            SKColor color = scene.Colors.Of(key == 0 ? 2 : key % 2);
            tubes.Add(color, key == pressed ? 1.4f : 0.6f, 5f, tube => tube.Frame(left, -0.80f, left + 0.20f, -1.04f, 0.03f));
        }

        static void addMeter(TubeBuilder tube, float up, int first, int end)
        {
            for (int step = first; step < end; step++)
            {
                float left = -0.55f + (step * 0.0635f);
                tube.Line(left, up, left + 0.025f, up);
            }
        }
    }

    private static SKColor zoneColor(VisualColors colors, int zone) => colors.Of(zone switch { 0 => 1, 1 => 0, _ => 2 });

    // Laufende Schallringe: Der Radius sagt, wie lange der Klang her ist, die Helligkeit, wie laut er war.
    private static void drawRings(VisualPainter painter, VisualScene scene, SKPoint speaker, int colorShift)
    {
        const int RingCount = 26;
        const int PointCount = 96;
        const double RingsPerSecond = 13.0;
        Span<SKPoint> points = stackalloc SKPoint[PointCount + 1];
        double clock = scene.Time * RingsPerSecond;
        long newest = (long)Math.Floor(clock);
        for (int ring = 0; ring < RingCount; ring++)
        {
            double age = (ring + clock - newest) / RingsPerSecond;
            long number = newest - ring;
            int kind = (int)(((number % 3) + 3) % 3);
            float progress = (float)(age * RingsPerSecond / RingCount);
            float loudness = SoundTrail.Heard(scene, age, 3 + (kind * 11));
            float light = loudness * loudness * (1f - progress);
            if (light < 0.02f)
            {
                continue;
            }

            for (int point = 0; point <= PointCount; point++)
            {
                float turn = point % PointCount / (float)PointCount;
                float mirrored = MathF.Abs((turn * 2f) - 1f);
                float radius = 215f + (1_050f * progress) + (60f * progress * SoundTrail.Heard(scene, age, 4 + (int)(mirrored * 50f)));
                (float sine, float cosine) = MathF.SinCos(turn * MathF.Tau);
                points[point] = new SKPoint(speaker.X + (cosine * radius * 0.93f), speaker.Y + (sine * radius) - (cosine * radius * 0.10f));
            }

            SKColor color = scene.Colors.Of((kind + colorShift) % 3);
            if (light > 0.2f)
            {
                painter.Polyline(points, Fade(color, light * 0.07f), 18f);
            }

            painter.Polyline(points, Fade(color, light * 0.42f), 1.3f + (2.2f * loudness * loudness));
        }
    }

    // Druckwellen: Jeder Bassschlag läuft als heller Ring hinaus.
    private static void drawWaves(VisualPainter painter, VisualScene scene, SKPoint speaker, SKColor color)
    {
        foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Kicks, scene.Time - WaveSeconds, scene.Time + 1e-4))
        {
            float progress = (float)((scene.Time - hit.Time) / WaveSeconds);
            float light = (1f - progress) * (1f - progress) * hit.Velocity;
            float radius = 260f + (1_500f * EaseOut(progress));
            painter.EllipseLine(speaker.X, speaker.Y, radius * 0.93f, radius, Fade(color, light * 0.10f), 8f + (50f * (1f - progress)));
            painter.EllipseLine(speaker.X, speaker.Y, radius * 0.93f, radius, Fade(color, light * 0.14f), 6f + (24f * (1f - progress)));
            painter.EllipseLine(speaker.X, speaker.Y, radius * 0.93f, radius, Fade(color, light), 4f);
        }
    }

    // Schleier aus feinen Linien, die der Klang von der Box zum Bildrand durchläuft.
    private static void drawVeil(VisualPainter painter, VisualScene scene, SKPoint speaker, int veil, bool isRight)
    {
        const int PointCount = 50;
        const int LineCount = 13;
        const int BundleCount = 3;
        Span<float> amplitudes = stackalloc float[PointCount];
        float opacity = 0.06f + (0.94f * SoundTrail.Measure(scene, 3 + (veil * 13), 1.5, amplitudes));
        float endX = isRight ? 1_990f : -70f;
        float endY = 90f + (veil * 290f);
        SKPoint[] points = System.Buffers.ArrayPool<SKPoint>.Shared.Rent(PointCount * LineCount);
        for (int point = 0; point < PointCount; point++)
        {
            float way = point / (PointCount - 1f);
            float open = MathF.Min(1f, way * 2.4f);
            float amplitude = amplitudes[point];
            float placeX = Between(speaker.X, endX, way);
            float middle = Between(speaker.Y, endY, EaseOut(way));
            double phase = (way * (5.5 + veil)) - (scene.Time * (2.6 + (veil * 0.5))) + (veil * 2.1) + (isRight ? 1.4 : 0.0);
            float twist = (24f + (190f * amplitude)) * Sine((phase * 0.6) + 1.0);

            // Curves erwartet die Punkte von rechts nach links.
            int column = isRight ? PointCount - 1 - point : point;
            for (int line = 0; line < LineCount; line++)
            {
                float share = line / (LineCount - 1f);
                float swing = Sine(phase + (share * 1.4)) * (16f + (230f * amplitude));
                float ripple = Sine((way * 22.0) - (scene.Time * 9.0) + (share * 3.0)) * 30f * amplitude;
                points[(line * PointCount) + column] = new SKPoint(placeX, middle + ((swing + ripple + ((share - 0.5f) * twist)) * open));
            }
        }

        int firstColor = veil + (isRight ? 1 : 0);
        SKColor near = scene.Colors.Of(firstColor % 3);
        SKColor far = scene.Colors.Of((firstColor + 1) % 3);
        SKColor bright = Mix(near, SKColors.White, 0.3f);
        ReadOnlySpan<SKColor> course = isRight ? [bright, near, far, Fade(far, 0f)] : [Fade(far, 0f), far, near, bright];
        for (int bundle = 0; bundle < BundleCount; bundle++)
        {
            painter.Curves(points, PointCount, bundle, LineCount, BundleCount, course, opacity * (bundle == 0 ? 0.95f : 0.60f), bundle == 0 ? 2.8f : 1.7f);
        }

        for (int layer = 1; layer <= 4; layer++)
        {
            painter.Curves(points, PointCount, LineCount / 2, (LineCount / 2) + 1, 1, course, opacity * 0.05f, layer * 16f);
        }

        System.Buffers.ArrayPool<SKPoint>.Shared.Return(points);
    }

    // Noten springen als Neonformen der 80er heraus: Kreis, Dreieck, Quadrat oder Zickzack.
    private static void drawShapes(VisualPainter painter, VisualScene scene, bool isFront)
    {
        const int ZigzagPoints = 6;
        Span<SKPoint> points = stackalloc SKPoint[ZigzagPoints];
        foreach (VisualNote note in scene.Song.NotesStarting(scene.Time - ShapeSeconds, scene.Time + 1e-4))
        {
            int seed = note.Seed;
            if (Noise(seed, 9) > 0.72f != isFront)
            {
                continue;
            }

            float age = (float)(scene.Time - note.Time);
            float rest = 1f - (age / (float)ShapeSeconds);
            float flash = MathF.Exp(-age / 0.25f);
            float reach = (420f + (620f * Noise(seed, 2))) * EaseOut(1f - rest);
            (float sine, float cosine) = MathF.SinCos(Noise(seed, 1) * MathF.Tau);
            float placeX = 960f + (cosine * (260f + reach) * 1.15f);
            float placeY = 640f + (sine * (150f + (reach * 0.8f))) - (40f * age);
            float size = (16f + (26f * Noise(seed, 3))) * (1f + (0.8f * flash)) * (isFront ? 1.5f : 1f);
            float spin = (Noise(seed, 4) * 6f) + (age * (Noise(seed, 5) - 0.5f) * 4f);
            SKColor color = scene.Colors.Of(note.Part);
            SKColor body = Fade(Mix(color, SKColors.White, 0.12f), rest * 1.3f);
            painter.Glow(placeX, placeY, size * 4f, color, rest * (0.25f + ((isFront ? 0.15f : 0.6f) * flash)) * NeonTubes.CalmFor(color));
            int kind = (int)(Noise(seed, 6) * 4f);
            if (kind == 0)
            {
                painter.Circle(placeX, placeY, size * 0.8f, body, 4f);
                continue;
            }

            int pointCount = kind == 3 ? ZigzagPoints : kind + 3;
            for (int point = 0; point < pointCount; point++)
            {
                (float across, float up) = kind == 3
                    ? ((point - 2.5f) * 0.55f, ((point % 2) - 0.5f) * 0.7f)
                    : (MathF.Cos(point * MathF.Tau / (pointCount - 1)), MathF.Sin(point * MathF.Tau / (pointCount - 1)));
                (float spinSine, float spinCosine) = MathF.SinCos(spin);
                points[point] = new SKPoint(placeX + (((across * spinCosine) - (up * spinSine)) * size), placeY + (((across * spinSine) + (up * spinCosine)) * size));
            }

            painter.Polyline(points[..pointCount], body, 4f);
        }
    }

    // Funken, die aus den Boxen geblasen werden; jeder leuchtet mit seinem Frequenzbereich.
    private static void drawSparks(VisualPainter painter, VisualScene scene, SKPoint leftSpeaker, SKPoint rightSpeaker, bool isFront)
    {
        int first = isFront ? 5_000 : 0;
        int end = first + (isFront ? 70 : 420);
        for (int spark = first; spark < end; spark++)
        {
            double life = (scene.Time / (2.6 + (3.5 * Noise(spark, 4)))) + Noise(spark, 5);
            float progress = (float)(life - Math.Floor(life));
            int round = (int)((long)Math.Floor(life) & 0xFFFF);
            SKPoint speaker = spark % 2 == 0 ? leftSpeaker : rightSpeaker;
            (float sine, float cosine) = MathF.SinCos(Noise(spark, 100 + round) * MathF.Tau);
            float radius = 200f + (1_250f * progress * (0.5f + (0.5f * Noise(spark, 7))));
            float placeX = speaker.X + (cosine * radius);
            float placeY = speaker.Y + (sine * radius * 0.9f) + (25f * Sine(scene.Time + spark));
            float loudness = SoundTrail.Heard(scene, progress * 0.9, spark * 7 % 60);
            float visible = MathF.Min(1f, 6f * progress) * MathF.Min(1f, 3f * (1f - progress));
            float size = 1.3f + (3.4f * Noise(spark, 3) * (0.5f + progress)) + (3f * loudness);
            SKColor color = scene.Colors.Of(spark % 3);
            if (!isFront)
            {
                painter.Disc(placeX, placeY, size, Fade(Mix(color, SKColors.White, 0.08f), visible * (0.12f + (0.88f * loudness * loudness))));
                continue;
            }

            if (loudness > 0.4f)
            {
                painter.Glow(placeX, placeY, 30f + (60f * Noise(spark, 3)), color, visible * 0.3f * loudness);
            }

            painter.Disc(placeX, placeY, size, Fade(color, visible * loudness));
        }
    }

    /// <summary>Helligkeit der Röhren nach Klangbereich.</summary>
    /// <param name="Body">Umrisse: Bass.</param>
    /// <param name="Middle">Rahmen: Mitten.</param>
    /// <param name="High">Kleinteile: Höhen.</param>
    private readonly record struct Powers(float Body, float Middle, float High);
}
