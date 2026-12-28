using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Neon-Klaviatur, der allgemeine Stil: Noten fliegen als Neonpunkte aus der Tiefe heran und bringen genau ihre Taste zum
/// Leuchten, solange sie klingen. Die Farbe zeigt die Spur, der Lichtschweif die Länge.
/// </summary>
public sealed class NeonKeysStyle : VisualStyle
{
    private const float HorizonX = 960f;
    private const float HorizonY = 215f;
    private const float KeysTop = 792f;
    private const float KeysBottom = 1_048f;
    private const float BlackKeysBottom = KeysTop + 158f;
    private const float FlightSeconds = 3.4f;
    private const float ReleaseSeconds = 0.16f;
    private const int TrailSteps = 10;

    /// <inheritdoc />
    public override string Identifier => "keys";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#04040e", "#170c3a", "#2f7bff", "#a855ff", "#ffb52e", "#1ff0d8", "#ff3d9a");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        Keyboard keyboard = Keyboard.For(scene.Song);
        drawSpace(painter, scene);
        drawLanes(painter, scene, keyboard);
        ReadOnlySpan<VisualNote> notes = scene.Song.NotesAround(scene.Time, 1.0, FlightSeconds);
        PressedKey[] pressed = pressedKeys(notes, scene.Time);
        drawNotes(painter, scene, keyboard, notes);
        drawKeys(painter, scene, keyboard, pressed);
        drawKeyLight(painter, scene, keyboard, pressed);
    }

    // Weltraum mit Sternenflug und dem Tor aus dem Spektrum, aus dem die Noten kommen.
    private static void drawSpace(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        SoundFrame sound = scene.Sound;
        painter.Gradient(0f, 0f, Width, Height, colors.Dark, colors.Middle, VisualPainter.Mix(colors.Dark, colors.Middle, 0.4f), colors.Dark);
        painter.IsAdditive = true;
        painter.Glow(HorizonX, HorizonY, 900f, colors.Of(1), 0.34f + (0.2f * sound.Bass));
        painter.Glow(HorizonX, HorizonY, 430f + (190f * scene.Kick), colors.Of(4), 0.42f + (0.35f * scene.Kick));
        const int StarCount = 190;
        float streak = 0.035f + (0.05f * sound.Bass);
        for (int star = 0; star < StarCount; star++)
        {
            double travelled = VisualPainter.Noise(star, 5) + (scene.Time * 0.13 * (1f + VisualPainter.Noise(star, 6)));
            float distance = 1f - (float)(travelled - Math.Floor(travelled));
            (float sine, float cosine) = MathF.SinCos(VisualPainter.Noise(star) * MathF.Tau);
            float radius = (50f + (VisualPainter.Noise(star, 2) * 330f)) * 70f / (distance + 0.03f) / 60f;
            float starX = HorizonX + (cosine * radius);
            float starY = HorizonY + (sine * radius);
            if (starX is < 0f or > Width || starY is < 0f or > KeysTop)
            {
                continue;
            }

            SKColor color = star % 4 == 0 ? colors.Of(star) : new SKColor(0xCF, 0xD6, 0xFF);
            painter.Line(starX - ((starX - HorizonX) * streak), starY - ((starY - HorizonY) * streak), starX, starY, VisualPainter.Fade(color, (1f - distance) * 0.8f), 1f + ((1f - distance) * 3f));
        }

        const int RayCount = 96;
        float gateRadius = 92f + (14f * scene.Kick);
        for (int ray = 0; ray < RayCount; ray++)
        {
            int band = (int)((ray < RayCount / 2 ? ray : RayCount - 1 - ray) * 1.3f);
            float energy = sound.Bands[band];
            (float sine, float cosine) = MathF.SinCos((ray / (float)RayCount * MathF.Tau) - (MathF.PI / 2f));
            float outer = gateRadius + 6f + (74f * energy);
            painter.Line(
                HorizonX + (cosine * gateRadius), HorizonY + (sine * gateRadius), HorizonX + (cosine * outer), HorizonY + (sine * outer),
                VisualPainter.Fade(colors.Of(ray * 5 / RayCount), 0.45f + (0.55f * energy)), 4f);
        }

        painter.IsAdditive = false;
        painter.Disc(HorizonX, HorizonY, 86f + (14f * scene.Kick), colors.Dark);
        painter.IsAdditive = true;
        painter.Glow(HorizonX, HorizonY, 120f, colors.Of(4), 0.5f + (0.5f * scene.Kick));
        painter.Circle(HorizonX, HorizonY, 88f + (14f * scene.Kick), VisualPainter.Fade(SKColors.White, 0.35f + (0.6f * scene.Kick)), 3f);
        painter.IsAdditive = false;
    }

    // Bahnen zu den Tasten und Linien im Takt, die mit den Noten heranrollen.
    private static void drawLanes(VisualPainter painter, VisualScene scene, Keyboard keyboard)
    {
        VisualColors colors = scene.Colors;
        painter.IsAdditive = true;
        foreach (Key key in keyboard.Keys)
        {
            if (key.IsBlack)
            {
                continue;
            }

            bool isOctave = key.Pitch % 12 == 0;
            FlightPoint far = flightPoint(key.Left, 1f, hasArc: false);
            FlightPoint near = flightPoint(key.Left, 0f, hasArc: false);
            SKColor color = isOctave ? colors.Of(3) : colors.Of(0);
            painter.Line(far.Point, near.Point, VisualPainter.Fade(color, 0f), VisualPainter.Fade(color, isOctave ? 0.5f : 0.17f), isOctave ? 3f : 1.5f);
        }

        for (int beat = (int)Math.Ceiling(scene.Beat); ; beat++)
        {
            float depth = (float)(scene.Song.TimeAt(beat) - scene.Time) / FlightSeconds;
            if (depth > 1f)
            {
                break;
            }

            bool isBar = beat % 4 == 0;
            FlightPoint left = flightPoint(0f, depth, hasArc: false);
            FlightPoint right = flightPoint(1f, depth, hasArc: false);
            SKColor color = VisualPainter.Fade(isBar ? colors.Of(4) : colors.Of(0), (1f - depth) * (isBar ? 0.6f : 0.26f));
            painter.Line(left.Point.X, left.Point.Y, right.Point.X, left.Point.Y, color, isBar ? (4f * (1f - depth)) + 1f : 1.5f);
        }

        painter.IsAdditive = false;
    }

    // Lichtschweif nach Notenlänge, vorn der Neonpunkt. Ferne Noten zuerst, nahe darüber.
    private static void drawNotes(VisualPainter painter, VisualScene scene, Keyboard keyboard, ReadOnlySpan<VisualNote> notes)
    {
        Span<SKPoint> outline = stackalloc SKPoint[(TrailSteps + 1) * 2];
        painter.IsAdditive = true;
        for (int index = notes.Length - 1; index >= 0; index--)
        {
            VisualNote note = notes[index];
            float headDepth = (float)(note.Time - scene.Time) / FlightSeconds;
            float tailDepth = (float)(soundingEnd(note) - scene.Time) / FlightSeconds;
            if (tailDepth < 0f)
            {
                continue;
            }

            Key key = keyboard[note.Pitch];
            SKColor color = scene.Colors.Of(note.Part);
            float opacity = Math.Clamp((1f - headDepth) * 5f, 0f, 1f);
            drawTrail(painter, key, color, opacity, Math.Max(0f, headDepth), Math.Min(1f, tailDepth), outline);
            if (headDepth <= 0f)
            {
                continue;
            }

            FlightPoint head = flightPoint(key.Center, headDepth, hasArc: true);
            float radius = 3f + (38f * head.Scale);
            float light = opacity * Math.Clamp(0.18f + (head.Scale * 1.9f), 0f, 1f);
            for (int echo = 1; echo < 7; echo++)
            {
                FlightPoint behind = flightPoint(key.Center, headDepth + (echo * 0.012f), hasArc: true);
                painter.Glow(behind.Point.X, behind.Point.Y, (3f + (38f * behind.Scale)) * (2f - (echo * 0.2f)), color, light * 0.25f * (1f - (echo / 7f)));
            }

            painter.Glow(head.Point.X, flightPoint(key.Center, headDepth, hasArc: false).Point.Y, radius * 2.6f, color, light * 0.28f);
            painter.Glow(head.Point.X, head.Point.Y, radius * 3.2f, color, light * 0.9f);
            painter.Glow(head.Point.X, head.Point.Y, radius * 1.4f, VisualPainter.Mix(color, SKColors.White, 0.3f), light * 0.8f);
        }

        painter.IsAdditive = false;
        for (int index = notes.Length - 1; index >= 0; index--)
        {
            VisualNote note = notes[index];
            float headDepth = (float)(note.Time - scene.Time) / FlightSeconds;
            if (headDepth <= 0f)
            {
                continue;
            }

            FlightPoint head = flightPoint(keyboard[note.Pitch].Center, headDepth, hasArc: true);
            float radius = 3f + (38f * head.Scale);
            float opacity = Math.Clamp((1f - headDepth) * 5f, 0f, 1f);
            painter.Disc(head.Point.X, head.Point.Y, radius * 0.5f, VisualPainter.Fade(VisualPainter.Mix(scene.Colors.Of(note.Part), SKColors.White, 0.25f), opacity));
            painter.Disc(head.Point.X, head.Point.Y, radius * 0.3f, VisualPainter.Fade(SKColors.White, opacity));
        }
    }

    private static void drawTrail(VisualPainter painter, Key key, SKColor color, float opacity, float headDepth, float tailDepth, Span<SKPoint> outline)
    {
        float fullWidth = (key.Right - key.Left) * (key.IsBlack ? 0.8f : 0.42f) * 830f;
        float headScale = 0f;
        for (int step = 0; step <= TrailSteps; step++)
        {
            float progress = step / (float)TrailSteps;
            FlightPoint point = flightPoint(key.Center, headDepth + ((tailDepth - headDepth) * progress), hasArc: true);
            float halfWidth = fullWidth * point.Scale * (1f - (progress * 0.75f));
            outline[step] = new SKPoint(point.Point.X - halfWidth, point.Point.Y);
            outline[^(step + 1)] = new SKPoint(point.Point.X + halfWidth, point.Point.Y);
            headScale = step == 0 ? point.Scale : headScale;
        }

        float light = 0.8f * opacity * Math.Clamp(0.25f + (headScale * 2f), 0f, 1f);
        painter.Polygon(outline, outline[0], outline[TrailSteps], VisualPainter.Fade(color, light), VisualPainter.Fade(color, 0f));
    }

    private static void drawKeys(VisualPainter painter, VisualScene scene, Keyboard keyboard, PressedKey[] pressed)
    {
        VisualColors colors = scene.Colors;
        painter.Polygon(
            [new SKPoint(keyX(0f, KeysTop) - 34f, KeysTop - 14f), new SKPoint(keyX(1f, KeysTop) + 34f, KeysTop - 14f), new SKPoint(Width + 60f, Height), new SKPoint(-60f, Height)],
            VisualPainter.Mix(colors.Dark, colors.Middle, 0.5f));
        Span<SKPoint> corners = stackalloc SKPoint[4];
        foreach (Key key in keyboard.Keys)
        {
            if (key.IsBlack)
            {
                continue;
            }

            (float light, SKColor color) = lightOf(pressed, key.Pitch, colors);
            float sink = light * 7f;
            quad(corners, key.Left + 0.0009f, key.Right - 0.0009f, KeysTop + sink, KeysBottom + sink);
            painter.Polygon(
                corners, new SKPoint(0f, KeysTop), new SKPoint(0f, KeysBottom),
                VisualPainter.Mix(new SKColor(0x6A, 0x6E, 0x96), VisualPainter.Mix(color, SKColors.White, 0.55f), light),
                VisualPainter.Mix(new SKColor(0xAE, 0xB2, 0xD2), VisualPainter.Mix(color, SKColors.White, 0.15f), light),
                VisualPainter.Mix(new SKColor(0xD3, 0xD6, 0xEE), color, light));
            quad(corners, key.Left + 0.0009f, key.Right - 0.0009f, KeysBottom + sink, KeysBottom + 20f);
            painter.Polygon(corners, VisualPainter.Mix(new SKColor(0x78, 0x7C, 0xA6), VisualPainter.Mix(color, colors.Dark, 0.35f), light));
        }

        foreach (Key key in keyboard.Keys)
        {
            if (!key.IsBlack)
            {
                continue;
            }

            (float light, SKColor color) = lightOf(pressed, key.Pitch, colors);
            quad(corners, key.Left + 0.0015f, key.Right + 0.003f, KeysTop, BlackKeysBottom + 16f);
            painter.Polygon(corners, new SKColor(5, 5, 20, 115));
            quad(corners, key.Left, key.Right, KeysTop, BlackKeysBottom + 12f);
            painter.Polygon(corners, VisualPainter.Mix(new SKColor(0x05, 0x05, 0x0F), VisualPainter.Mix(color, colors.Dark, 0.45f), light));
            quad(corners, key.Left + 0.0016f, key.Right - 0.0016f, KeysTop, BlackKeysBottom - 4f + (light * 8f));
            painter.Polygon(
                corners, new SKPoint(0f, KeysTop), new SKPoint(0f, BlackKeysBottom),
                VisualPainter.Mix(new SKColor(0x15, 0x16, 0x2B), VisualPainter.Mix(color, SKColors.White, 0.5f), light),
                VisualPainter.Mix(new SKColor(0x2F, 0x31, 0x54), color, light));
        }
    }

    // Leuchtleiste, Lichtstrahl, Welle und Funken der gespielten Tasten.
    private static void drawKeyLight(VisualPainter painter, VisualScene scene, Keyboard keyboard, PressedKey[] pressed)
    {
        const float BeamHeight = 330f;
        const float SparkSeconds = 0.75f;
        VisualColors colors = scene.Colors;
        float barLeft = keyX(0f, KeysTop) - 34f;
        float barWidth = keyX(1f, KeysTop) + 34f - barLeft;
        painter.Rectangle(barLeft, KeysTop - 14f, barWidth, 14f, VisualPainter.Mix(colors.Dark, colors.Of(1), 0.35f));
        painter.IsAdditive = true;
        painter.Rectangle(barLeft, KeysTop - 9f, barWidth, 4f, VisualPainter.Fade(colors.Of(4), 0.35f + (0.65f * scene.Snare)));
        for (int pitch = keyboard.Lowest; pitch <= keyboard.Highest; pitch++)
        {
            PressedKey press = pressed[pitch];
            if (press.Light <= 0.03f)
            {
                continue;
            }

            Key key = keyboard[pitch];
            SKColor color = colors.Of(press.Note.Part);
            SKColor bright = VisualPainter.Mix(color, SKColors.White, 0.4f);
            float center = keyX(key.Center, KeysTop);
            float halfWidth = (key.Right - key.Left) * 830f;
            painter.Polygon(
                [
                    new SKPoint(center - halfWidth, KeysTop), new SKPoint(center + halfWidth, KeysTop),
                    new SKPoint(center + (halfWidth * 2.1f), KeysTop - BeamHeight), new SKPoint(center - (halfWidth * 2.1f), KeysTop - BeamHeight),
                ],
                new SKPoint(0f, KeysTop), new SKPoint(0f, KeysTop - BeamHeight), VisualPainter.Fade(color, 0.62f * press.Light), VisualPainter.Fade(color, 0f));
            float glowY = KeysTop + (key.IsBlack ? 90f : 190f);
            painter.Glow(keyX(key.Center, glowY), glowY, 60f + (30f * press.Light), color, 0.4f * press.Light);
            painter.Glow(center, KeysTop - 4f, 70f + (60f * press.Light), bright, 0.9f * press.Light);
            float age = (float)(scene.Time - press.Note.Time);
            if (age >= SparkSeconds)
            {
                continue;
            }

            float progress = age / SparkSeconds;
            float spread = VisualPainter.EaseOut(progress);
            painter.Arch(center, KeysTop - 4f, 24f + (150f * spread), 7f + (34f * spread), VisualPainter.Fade(bright, (1f - progress) * 0.9f), (5f * (1f - progress)) + 1f);
            int seed = (pitch * 7_919) + (int)Math.Round(press.Note.Time * 1_000.0);
            for (int spark = 0; spark < 12; spark++)
            {
                (float sine, float cosine) = MathF.SinCos(-MathF.PI * (0.12f + (0.76f * VisualPainter.Noise(seed, spark))));
                float speed = 190f + (330f * VisualPainter.Noise(seed, spark + 20));
                painter.Glow(center + (cosine * speed * age), KeysTop + (sine * speed * age) + (330f * age * age), 13f * (1f - progress), bright, 1f - progress);
            }
        }

        painter.IsAdditive = false;
    }

    // Eine Taste leuchtet, solange ihre Note klingt; spielen mehrere Spuren sie, gewinnt das hellste Licht.
    private static PressedKey[] pressedKeys(ReadOnlySpan<VisualNote> notes, double time)
    {
        PressedKey[] pressed = new PressedKey[128];
        foreach (VisualNote note in notes)
        {
            if (time < note.Time || note.Pitch is < 0 or > 127)
            {
                continue;
            }

            double end = soundingEnd(note);
            float light = time < end
                ? 0.72f + (0.28f * (float)Math.Exp(-(time - note.Time) / ReleaseSeconds))
                : 0.72f * (float)Math.Exp(-(time - end) / ReleaseSeconds);
            if (light > pressed[note.Pitch].Light)
            {
                pressed[note.Pitch] = new PressedKey(light, note);
            }
        }

        return pressed;
    }

    // Etwas vor dem Ende loslassen: Zwei gleiche Noten hintereinander sind so als zwei Anschläge zu sehen.
    private static double soundingEnd(VisualNote note) => note.Time + Math.Max(0.12, note.Length * 0.94);

    private static (float Light, SKColor Color) lightOf(PressedKey[] pressed, int pitch, VisualColors colors)
        => pressed[pitch].Light > 0f ? (pressed[pitch].Light, colors.Of(pressed[pitch].Note.Part)) : (0f, SKColors.White);

    // Waagerechte Stelle auf der Klaviatur (0 … 1) in einer Bildzeile; nach vorn wird sie breiter.
    private static float keyX(float position, float row)
    {
        float depth = (row - KeysTop) / (KeysBottom - KeysTop);
        float left = 130f + ((24f - 130f) * depth);
        float right = 1_790f + ((1_896f - 1_790f) * depth);
        return left + ((right - left) * position);
    }

    // Punkt auf dem Flug zur Taste: Tiefe 0 = an der Taste, 1 = im Tor; auf Wunsch in leichtem Bogen.
    private static FlightPoint flightPoint(float position, float depth, bool hasArc)
    {
        float scale = 1f / (1f + (Math.Max(0f, depth) * 9f));
        float pointX = HorizonX + ((keyX(position, KeysTop) - HorizonX) * scale);
        float pointY = HorizonY + ((KeysTop - HorizonY) * scale);
        if (hasArc)
        {
            pointY -= MathF.Sin(Math.Clamp(depth, 0f, 1f) * MathF.PI) * 200f * scale;
        }

        return new FlightPoint(new SKPoint(pointX, pointY), scale);
    }

    private static void quad(Span<SKPoint> corners, float left, float right, float top, float bottom)
    {
        corners[0] = new SKPoint(keyX(left, top), top);
        corners[1] = new SKPoint(keyX(right, top), top);
        corners[2] = new SKPoint(keyX(right, bottom), bottom);
        corners[3] = new SKPoint(keyX(left, bottom), bottom);
    }

    private readonly record struct FlightPoint(SKPoint Point, float Scale);

    private readonly record struct PressedKey(float Light, VisualNote Note);

    private readonly record struct Key(int Pitch, float Left, float Right, bool IsBlack)
    {
        public float Center => (Left + Right) / 2f;
    }

    /// <summary>Tasten eines Songs: sein Tonumfang, auf ganze Oktaven gerundet, mindestens drei.</summary>
    private sealed class Keyboard
    {
        private const float BlackKeyHalfWidth = 0.29f;

        private static readonly ConditionalWeakTable<VisualSong, Keyboard> Known = [];

        private Keyboard(VisualSong song)
        {
            Lowest = Math.Clamp(song.LowestPitch / 12 * 12, 0, 84);
            int highestOctave = (int)Math.Ceiling((song.HighestPitch + 1) / 12.0) * 12;
            if (highestOctave - Lowest < 36)
            {
                // Schmaler Umfang: Platz auf beiden Seiten, damit die Klaviatur nach einer aussieht.
                Lowest = Math.Max(0, Lowest - 12);
                highestOctave = Math.Max(highestOctave, Lowest + 36);
            }

            Highest = Math.Min(127, highestOctave);
            Highest = isBlack(Highest) ? Highest - 1 : Highest;
            int whiteCount = 0;
            for (int pitch = Lowest; pitch <= Highest; pitch++)
            {
                whiteCount += isBlack(pitch) ? 0 : 1;
            }

            Keys = new Key[Highest - Lowest + 1];
            int whiteIndex = 0;
            for (int pitch = Lowest; pitch <= Highest; pitch++)
            {
                float edge = whiteIndex / (float)whiteCount;
                if (isBlack(pitch))
                {
                    Keys[pitch - Lowest] = new Key(pitch, edge - (BlackKeyHalfWidth / whiteCount), edge + (BlackKeyHalfWidth / whiteCount), true);
                    continue;
                }

                whiteIndex++;
                Keys[pitch - Lowest] = new Key(pitch, edge, whiteIndex / (float)whiteCount, false);
            }
        }

        public int Lowest { get; }

        public int Highest { get; }

        public Key[] Keys { get; }

        public Key this[int pitch] => Keys[Math.Clamp(pitch, Lowest, Highest) - Lowest];

        public static Keyboard For(VisualSong song) => Known.GetValue(song, key => new Keyboard(key));

        private static bool isBlack(int pitch) => (pitch % 12) is 1 or 3 or 6 or 8 or 10;
    }
}
