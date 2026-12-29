using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Industrial: Maschinenhalle. Zahnräder rücken im Takt, die Presse schlägt mit dem Bass zu, jeder Schlag schmiedet einen
/// Block auf dem Förderband. Kolben zeigen das Spektrum, Lampen die Stimmen.
/// </summary>
public sealed class IndustrialStyle : VisualStyle
{
    private const float PressX = 960f;
    private const float BeltTop = 872f;
    private const float BlockHeight = 92f;
    private const float ColumnsPerSecond = 330f;
    private const float AheadSeconds = 3.2f;

    private static readonly SKColor Warning = new(0xF2, 0xB7, 0x05);

    /// <inheritdoc />
    public override string Identifier => "industrial";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#0d0f10", "#3b3a37", "#ff6a13", "#f2b705", "#b4472a", "#6d8790", "#ffdf9e");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        drawHall(painter, scene);
        drawGears(painter, scene);
        drawPistons(painter, scene);
        drawGauges(painter, scene);
        drawBelt(painter, scene);
        drawPress(painter, scene);
        drawSteam(painter, scene);
    }

    private static SKColor steel(VisualScene scene, float brightness) => Mix(Mix(scene.Colors.Middle, scene.Colors.Of(3), 0.3f), brightness < 0f ? SKColors.Black : SKColors.White, Math.Abs(brightness));

    private static void drawHall(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, Height, Mix(colors.Middle, colors.Dark, 0.7f), Mix(colors.Middle, colors.Dark, 0.35f), colors.Dark);

        // Genietete Wandplatten mit Rost.
        for (int plate = 0; plate < 24; plate++)
        {
            float left = plate % 8 * 240f;
            float top = plate / 8 * 270f;
            painter.Rectangle(left + 2f, top + 2f, 236f, 266f, Fade(Noise(plate) > 0.5f ? colors.Of(2) : SKColors.Black, 0.05f + (0.14f * Noise(plate, 2))));
            painter.Rectangle(left, top, 3f, 270f, Fade(SKColors.Black, 0.5f));
            painter.Rectangle(left, top, 240f, 3f, Fade(SKColors.Black, 0.5f));
            for (int rivet = 0; rivet < 8; rivet++)
            {
                painter.Disc(left + 16f + (rivet % 4 * 69f), top + (rivet < 4 ? 16f : 254f), 5f, Fade(SKColors.White, 0.12f));
            }
        }

        painter.IsAdditive = true;
        painter.Glow(PressX, BeltTop, 700f, colors.Of(0), 0.2f + (0.25f * scene.Kick));
        painter.IsAdditive = false;
    }

    // Die Räder rücken je Achtel um einen Zahn weiter und stehen dazwischen still.
    private static void drawGears(VisualPainter painter, VisualScene scene)
    {
        double eighth = scene.Beat * 2.0;
        double ticks = Math.Floor(eighth) + EaseOut((float)((eighth - Math.Floor(eighth)) * 2.6));
        drawGear(painter, scene, 262f, 306f, 210f, 24, ticks, 0f, scene.Sound.Bass, steel(scene, -0.25f));
        drawGear(painter, scene, 548f, 193f, 105f, 12, -ticks, 0.13f, scene.Sound.Middle, Mix(scene.Colors.Of(2), SKColors.Black, 0.25f));
        drawGear(painter, scene, 1_648f, 290f, 192f, 22, -ticks, 0f, scene.Sound.Bass, steel(scene, -0.25f));
        drawGear(painter, scene, 1_398f, 178f, 88f, 10, ticks, 0.2f, scene.Sound.High, Mix(scene.Colors.Of(2), SKColors.Black, 0.25f));
    }

    private static void drawGear(VisualPainter painter, VisualScene scene, float centerX, float centerY, float radius, int toothCount, double ticks, float offset, float energy, SKColor color)
    {
        SKCanvas canvas = painter.Canvas;
        canvas.Save();
        canvas.Translate(centerX, centerY);
        painter.Disc(10f, 16f, radius + 14f, Fade(SKColors.Black, 0.4f));
        canvas.RotateRadians((float)((ticks % toothCount * Math.Tau / toothCount) + offset));
        painter.Shape(
            path =>
            {
                for (int tooth = 0; tooth < toothCount; tooth++)
                {
                    float start = tooth / (float)toothCount * MathF.Tau;
                    float width = MathF.Tau / toothCount;
                    if (tooth == 0)
                    {
                        path.MoveTo(at(radius, start));
                    }

                    path.LineTo(at(radius + 26f, start + (width * 0.12f)));
                    path.LineTo(at(radius + 26f, start + (width * 0.42f)));
                    path.LineTo(at(radius, start + (width * 0.54f)));
                    path.LineTo(at(radius, start + width));
                }

                path.Close();
            },
            color);
        painter.Circle(0f, 0f, radius - 12f, Fade(SKColors.White, 0.13f), 5f);
        painter.Disc(0f, 0f, radius * 0.78f, Mix(color, SKColors.Black, 0.35f));
        for (int spoke = 0; spoke < 5; spoke++)
        {
            canvas.RotateDegrees(72f);
            painter.Rectangle(-radius * 0.1f, 0f, radius * 0.2f, radius * 0.82f, color);
        }

        painter.Disc(0f, 0f, radius * 0.32f, color);
        painter.Circle(0f, 0f, radius * 0.32f, Fade(SKColors.Black, 0.4f), 4f);
        painter.Disc(0f, 0f, radius * 0.17f, Mix(scene.Colors.Dark, scene.Colors.Of(0), 0.2f + (0.8f * energy)));
        canvas.Restore();
        painter.IsAdditive = true;
        painter.Glow(centerX, centerY, radius * 0.75f, scene.Colors.Of(0), energy * 0.55f);
        painter.IsAdditive = false;

        static SKPoint at(float distance, float angle) => new(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance);
    }

    private static void drawPistons(VisualPainter painter, VisualScene scene)
    {
        const float Foot = 832f;
        VisualColors colors = scene.Colors;
        for (int piston = 0; piston < 12; piston++)
        {
            bool isLeft = piston < 6;
            float left = isLeft ? 48f + (piston * 104f) : 1_252f + ((piston - 6) * 104f);
            int band = isLeft ? piston * 5 : 34 + ((piston - 6) * 5);
            float energy = scene.Sound.Bands[band];
            float lift = 150f * energy;
            painter.Tube(left + 24f, Foot - 96f - lift, 26f, 100f + lift, 3f, steel(scene, -0.4f), steel(scene, 0.6f), steel(scene, -0.3f));
            painter.Tube(left + 6f, Foot - 122f - lift, 62f, 34f, 6f, steel(scene, -0.5f), steel(scene, 0.3f), steel(scene, -0.5f));
            painter.Tube(left, Foot - 60f, 74f, 100f, 6f, Mix(colors.Of(2), SKColors.Black, 0.6f), colors.Of(2), Mix(colors.Of(2), SKColors.Black, 0.55f));
            painter.Rectangle(left, Foot - 34f, 74f, 8f, Fade(SKColors.Black, 0.35f));

            // Kontrolllampe je Stimme.
            float lamp = scene.Song.PartCount == 0 ? energy : scene.Song.PartPulse(piston % scene.Song.PartCount, scene.Time, 0.3);
            painter.Disc(left + 37f, Foot - 6f, 12f, Mix(colors.Dark, colors.Of(1), 0.2f + (0.8f * lamp)));
            painter.IsAdditive = true;
            painter.Glow(left + 37f, Foot - 6f, 54f, colors.Of(1), lamp * 0.8f);
            painter.IsAdditive = false;
        }
    }

    private static void drawGauges(VisualPainter painter, VisualScene scene)
    {
        for (int gauge = 0; gauge < 3; gauge++)
        {
            (float centerX, float centerY) = gauge switch { 0 => (690f, 460f), 1 => (1_230f, 400f), _ => (1_230f, 548f) };
            float value = gauge switch { 0 => scene.Sound.Bass, 1 => scene.Sound.Middle, _ => scene.Sound.High };
            painter.Disc(centerX, centerY, 66f, steel(scene, -0.5f));
            painter.Disc(centerX, centerY, 56f, new SKColor(0xE8, 0xE2, 0xD0));
            painter.EllipseLine(centerX, centerY, 44f, 44f, scene.Colors.Of(0), 7f, 330f, 60f);
            for (int mark = 0; mark <= 8; mark++)
            {
                (float markSine, float markCosine) = MathF.SinCos(2.62f + (mark * 0.4975f));
                painter.Line(centerX + (markCosine * 38f), centerY + (markSine * 38f), centerX + (markCosine * 48f), centerY + (markSine * 48f), SKColors.Black, 3f);
            }

            (float sine, float cosine) = MathF.SinCos(2.62f + (3.98f * Math.Clamp(value, 0f, 1f)));
            painter.Line(centerX - (cosine * 12f), centerY - (sine * 12f), centerX + (cosine * 42f), centerY + (sine * 42f), new SKColor(0xB3, 0x1B, 0x12), 5f);
            painter.Disc(centerX, centerY, 8f, SKColors.Black);
        }
    }

    // Jeder Block erreicht die Presse genau auf ihrem Schlag; davor ist er kalt, danach glüht er.
    private static void drawBelt(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        painter.Rectangle(0f, BeltTop, Width, 34f, new SKColor(0x1B, 0x1B, 0x1C));
        float shift = Wrap(scene.Time * ColumnsPerSecond, 60.0);
        for (int cleat = 0; cleat < 34; cleat++)
        {
            painter.Rectangle((cleat * 60f) - shift, BeltTop, 8f, 34f, steel(scene, -0.35f));
        }

        for (int roller = 0; roller < 17; roller++)
        {
            float center = 30f + (roller * 116f);
            painter.Disc(center, BeltTop + 66f, 32f, steel(scene, -0.45f));
            painter.Disc(center, BeltTop + 66f, 22f, steel(scene, -0.1f));
            (float sine, float cosine) = MathF.SinCos((float)(scene.Time * ColumnsPerSecond / 32.0 % Math.Tau));
            painter.Line(center - (cosine * 20f), BeltTop + 66f - (sine * 20f), center + (cosine * 20f), BeltTop + 66f + (sine * 20f), steel(scene, -0.55f), 6f);
        }

        painter.Rectangle(0f, BeltTop + 100f, Width, Height, Mix(colors.Dark, SKColors.Black, 0.3f));
        for (int stripe = -1; stripe < 26; stripe++)
        {
            float left = stripe * 80f;
            painter.Polygon([new SKPoint(left, BeltTop + 146f), new SKPoint(left + 40f, BeltTop + 146f), new SKPoint(left + 80f, BeltTop + 104f), new SKPoint(left + 40f, BeltTop + 104f)], Mix(Warning, colors.Of(1), 0.5f));
        }

        foreach (double time in strikesBetween(scene, scene.Time - AheadSeconds, scene.Time + AheadSeconds))
        {
            float age = (float)(scene.Time - time);
            float center = PressX - (age * ColumnsPerSecond);
            float width = 46f;
            float heat = age < 0f ? 0f : Math.Clamp(1.15f - (age / 3.4f), 0.15f, 1f);
            float height = age < 0f ? BlockHeight : BlockHeight * 0.55f;
            SKColor cold = Mix(steel(scene, 0.12f), colors.Of((int)(time * 7.0)), 0.25f);
            SKColor hot = Mix(colors.Of(0), colors.Of(4), heat * 0.8f);
            if (heat > 0f)
            {
                painter.IsAdditive = true;
                painter.Glow(center, BeltTop - 24f, 150f, colors.Of(0), heat * 0.75f);
                painter.IsAdditive = false;
                width = 58f;
            }

            SKColor body = Mix(cold, hot, heat);
            painter.Tube(center - (width / 2f), BeltTop - height, width, height, 5f, Mix(body, SKColors.Black, 0.35f), body, Mix(body, SKColors.White, 0.25f), Mix(body, SKColors.Black, 0.3f));
        }
    }

    // Schläge der Presse: die Bassschläge des Songs, ohne Schlagzeug die Viertel.
    private static List<double> strikesBetween(VisualScene scene, double start, double end)
    {
        List<double> times = [];
        if (scene.Song.Kicks.Length > 0)
        {
            foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Kicks, start, end))
            {
                times.Add(hit.Time);
            }

            return times;
        }

        double last = scene.Song.BeatAt(end);
        for (double beat = Math.Ceiling(scene.Song.BeatAt(start)); beat <= last; beat++)
        {
            times.Add(scene.Song.TimeAt(beat));
        }

        return times;
    }

    private static void drawPress(VisualPainter painter, VisualScene scene)
    {
        VisualColors colors = scene.Colors;
        float strike = 0f;
        foreach (double time in strikesBetween(scene, scene.Time - 0.5, scene.Time + 0.09))
        {
            float age = (float)(scene.Time - time);
            strike = Math.Max(strike, age < 0f ? 1f + (age / 0.09f) : 1f - EaseOut(age / 0.3f));
        }

        float bottom = Between(610f, BeltTop - (BlockHeight * 0.55f), strike);

        // Führungssäulen, Querhaupt, Kolben und Stempel.
        for (int side = -1; side <= 1; side += 2)
        {
            painter.Tube(PressX + (side * 176f) - 22f, 0f, 44f, BeltTop + 100f, 3f, steel(scene, -0.55f), steel(scene, 0.15f), steel(scene, -0.55f));
        }

        painter.Tube(PressX - 48f, 180f, 96f, bottom - 260f, 3f, steel(scene, -0.4f), steel(scene, 0.75f), steel(scene, 0.1f), steel(scene, -0.45f));
        painter.RoundRectangle(PressX - 230f, 60f, 460f, 170f, 12f, Mix(colors.Of(1), SKColors.Black, 0.25f));
        for (int stripe = 0; stripe < 6; stripe++)
        {
            float left = PressX - 214f + (stripe * 74f);
            painter.Polygon([new SKPoint(left, 212f), new SKPoint(left + 34f, 212f), new SKPoint(left + 58f, 176f), new SKPoint(left + 24f, 176f)], SKColors.Black);
        }

        painter.Rectangle(PressX - 206f, 84f, 412f, 70f, new SKColor(0x12, 0x10, 0x0E));
        for (int light = 0; light < 12; light++)
        {
            float energy = scene.Sound.Bands[light * 5];
            painter.RoundRectangle(PressX - 196f + (light * 33f), 94f, 26f, 50f, 4f, Mix(new SKColor(0x2A, 0x16, 0x0A), colors.Of(0), Math.Min(1f, energy * 1.2f)));
        }

        painter.Tube(PressX - 200f, bottom - 120f, 400f, 58f, 8f, steel(scene, -0.5f), steel(scene, 0.2f), steel(scene, -0.5f));
        painter.Tube(PressX - 78f, bottom - 66f, 156f, 66f, 5f, steel(scene, -0.55f), steel(scene, 0.4f), steel(scene, -0.5f));
        drawSparks(painter, scene);
    }

    private static void drawSparks(VisualPainter painter, VisualScene scene)
    {
        const float SparkSeconds = 0.75f;
        painter.IsAdditive = true;
        foreach (double time in strikesBetween(scene, scene.Time - SparkSeconds, scene.Time + 1e-4))
        {
            int seed = (int)(time * 1_000.0);
            float age = (float)(scene.Time - time);
            float fading = 1f - (age / SparkSeconds);
            painter.Glow(PressX, BeltTop - 40f, 430f, scene.Colors.Of(0), fading * fading * 0.8f);
            for (int spark = 0; spark < 34; spark++)
            {
                float side = spark % 2 == 0 ? 1f : -1f;
                float speedX = side * (180f + (Noise(seed, spark) * 980f));
                float speedY = -120f - (Noise(seed, spark + 50) * 620f);
                float sparkX = PressX + (side * 60f) + (speedX * age);
                float sparkY = Math.Min(BeltTop + 90f, BeltTop - 40f + (speedY * age) + (1_300f * age * age));
                painter.Line(sparkX - (speedX * 0.035f), sparkY - ((speedY + (2_600f * age)) * 0.035f), sparkX, sparkY, Fade(Mix(scene.Colors.Of(1), SKColors.White, fading * 0.7f), fading), 4f);
            }
        }

        painter.IsAdditive = false;
    }

    // Die Snare lässt Dampf aus den Rohren an beiden Seiten.
    private static void drawSteam(VisualPainter painter, VisualScene scene)
    {
        const float SteamSeconds = 1.5f;
        SKColor steam = new(0xD6, 0xDB, 0xDC);
        for (int side = -1; side <= 1; side += 2)
        {
            float outlet = PressX + (side * 330f);
            painter.Tube(outlet - 26f, 0f, 52f, 150f, 3f, steel(scene, -0.5f), steel(scene, 0.1f), steel(scene, -0.5f));
            painter.Tube(outlet - 36f, 138f, 72f, 26f, 6f, steel(scene, -0.4f), steel(scene, 0.3f), steel(scene, -0.4f));
            foreach (VisualHit hit in VisualSong.HitsBetween(scene.Song.Snares, scene.Time - SteamSeconds, scene.Time + 1e-4))
            {
                float age = (float)(scene.Time - hit.Time) / SteamSeconds;
                int seed = (int)(hit.Time * 1_000.0) + side;
                for (int puff = 0; puff < 12; puff++)
                {
                    float delayed = Math.Clamp((age * 1.25f) - (puff * 0.02f), 0f, 1f);
                    float reach = EaseOut(delayed);
                    painter.Glow(
                        outlet + ((Noise(seed, puff) - 0.5f) * 300f * reach), 168f + (reach * (150f + (Noise(seed, puff + 20) * 260f))),
                        40f + (150f * reach), steam, 0.3f * (1f - delayed) * Math.Min(1f, delayed * 12f));
                }
            }
        }
    }
}
