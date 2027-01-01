using System.Numerics;
using SkiaSharp;
using static AF.Mixer.Visuals.VisualPainter;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Fernsehwand: Ein Stapel alter Röhrenfernseher, die Gehäuse aus Neon-Umrissen. Jeder kleine gehört einer Spur und
/// schaltet alle zwei Takte um. An den Höhepunkten des Songs und am Ende jeder achttaktigen Runde zeigen alle zusammen
/// ein großes Bild, zum Beispiel den Songtitel. Die Snare stört den Empfang.
/// </summary>
public sealed class TelevisionWallStyle : VisualStyle
{
    private const float FloorTop = 902f;
    private const int BeatsPerBar = 4;

    // Gehäuse: links, oben, Breite, Höhe. Der große Fernseher steht in der Mitte.
    private static readonly Television[] s_televisions =
    [
        new(new SKRect(600f, 340f, 1_320f, 900f), HasPanel: true, HasAntenna: false),
        new(new SKRect(142f, 608f, 590f, 900f), HasPanel: true, HasAntenna: false),
        new(new SKRect(196f, 340f, 590f, 600f), HasPanel: false, HasAntenna: false),
        new(new SKRect(1_330f, 608f, 1_778f, 900f), HasPanel: true, HasAntenna: false),
        new(new SKRect(1_330f, 340f, 1_724f, 600f), HasPanel: false, HasAntenna: false),
        new(new SKRect(604f, 84f, 955f, 332f), HasPanel: false, HasAntenna: true),
        new(new SKRect(965f, 84f, 1_316f, 332f), HasPanel: true, HasAntenna: false),
        new(new SKRect(276f, 112f, 576f, 332f), HasPanel: false, HasAntenna: true),
        new(new SKRect(1_344f, 112f, 1_644f, 332f), HasPanel: false, HasAntenna: true),
    ];

    private static readonly SKRect Everything = new(0f, 0f, Width, Height);

    // Das große Bild liegt über allen Fernsehern.
    private static readonly SKRect Wall = new(142f, 84f, 1_778f, 900f);

    /// <inheritdoc />
    public override string Identifier => "tvwall";

    /// <inheritdoc />
    public override VisualColors OwnColors { get; } = VisualColors.Parse("#06040f", "#1f1440", "#ff2f86", "#1fdcff", "#ffc53a", "#8f45ff", "#46ff96");

    /// <inheritdoc />
    public override void Draw(VisualPainter painter, VisualScene scene)
    {
        ArgumentNullException.ThrowIfNull(painter);
        ArgumentNullException.ThrowIfNull(scene);
        int bigPicture = bigPictureAt(scene);
        using SKPath? title = bigPicture == 0 ? titleShape(scene.Title) : null;
        drawRoom(painter, scene, bigPicture >= 0);

        // Der Bass rückt den Stapel ein Stück auf den Betrachter zu.
        float zoom = 1f + (0.008f * scene.Kick);
        painter.Canvas.Save();
        painter.Canvas.Scale(zoom, zoom, 960f, FloorTop);
        drawReflection(painter, scene, bigPicture, title);
        foreach (Television television in s_televisions)
        {
            painter.RoundRectangle(television.Case.Left, television.Case.Top, television.Case.Width, television.Case.Height, 26f, Mix(scene.Colors.Dark, SKColors.Black, 0.35f));
        }

        for (int index = 0; index < s_televisions.Length; index++)
        {
            drawScreen(painter, scene, index, bigPicture, title);
        }

        using NeonTubes tubes = new();
        addCases(tubes, scene, bigPicture >= 0);
        tubes.Draw(painter, Everything);
        painter.Canvas.Restore();
    }

    // Welches große Bild gerade läuft; −1, wenn jeder Fernseher sein eigenes Programm zeigt.
    private static int bigPictureAt(VisualScene scene)
    {
        const int RoundBars = 8;
        double[] peaks = SongPeaks.For(scene.Song);
        int next = Array.BinarySearch(peaks, scene.Time + 1e-4);
        next = next < 0 ? ~next : next + 1;
        if (next > 0 && scene.Beat - scene.Song.BeatAt(peaks[next - 1]) < 4 * BeatsPerBar)
        {
            return 0;
        }

        // Sonst die letzten zwei Takte jeder achttaktigen Runde.
        long bar = (long)Math.Floor((scene.Beat + 0.001) / BeatsPerBar);
        return bar % RoundBars >= RoundBars - 2 ? (int)(bar / RoundBars % 3) : -1;
    }

    private static void drawRoom(VisualPainter painter, VisualScene scene, bool isTogether)
    {
        VisualColors colors = scene.Colors;
        painter.Gradient(0f, 0f, Width, FloorTop, Mix(colors.Dark, colors.Middle, 0.25f), Mix(colors.Dark, colors.Middle, 0.75f));
        painter.Gradient(0f, FloorTop, Width, Height - FloorTop, Mix(colors.Dark, colors.Middle, 0.45f), colors.Dark);
        painter.IsAdditive = true;
        painter.Glow(960f, 560f, 1_150f, colors.Of(isTogether ? 0 : 3), 0.22f + (0.30f * scene.Kick) + (isTogether ? 0.12f : 0f));
        painter.Glow(180f, 700f, 620f, colors.Of(1), 0.12f + (0.22f * scene.Sound.Middle));
        painter.Glow(1_740f, 700f, 620f, colors.Of(0), 0.12f + (0.22f * scene.Sound.Bass));
        painter.Line(0f, FloorTop, Width, FloorTop, Fade(colors.Of(3), 0.5f), 2f);
        painter.IsAdditive = false;
    }

    // Der glatte Boden spiegelt die untere Reihe.
    private static void drawReflection(VisualPainter painter, VisualScene scene, int bigPicture, SKPath? title)
    {
        SKRect floor = new(0f, FloorTop, Width, Height);
        painter.Canvas.Save();
        painter.Canvas.ClipRect(floor);
        painter.IsAdditive = true;
        painter.Blurred(10f, floor, () =>
        {
            painter.IsAdditive = false;
            painter.Canvas.Translate(0f, 2f * FloorTop);
            painter.Canvas.Scale(1f, -1f);
            foreach (int index in (ReadOnlySpan<int>)[0, 1, 3])
            {
                drawPicture(painter, scene, index, bigPicture, title);
            }
        });
        painter.IsAdditive = false;
        painter.Gradient(0f, FloorTop, Width, Height - FloorTop, Fade(scene.Colors.Dark, 0.45f), Fade(scene.Colors.Dark, 0.92f));
        painter.Canvas.Restore();
    }

    // Ein Bildschirm: Bild, Zeilen, dunkle Ränder und der Glanz auf dem gewölbten Glas.
    private static void drawScreen(VisualPainter painter, VisualScene scene, int index, int bigPicture, SKPath? title)
    {
        const float LineSpacing = 5f;
        SKRect screen = s_televisions[index].Screen;
        drawPicture(painter, scene, index, bigPicture, title);
        painter.Canvas.Save();
        using (SKPath glass = glassOf(screen))
        {
            painter.Canvas.ClipPath(glass, SKClipOperation.Intersect, true);
        }

        painter.Shape(path =>
        {
            for (float top = screen.Top; top < screen.Bottom; top += LineSpacing)
            {
                path.AddRect(new SKRect(screen.Left, top, screen.Right, top + 2f));
            }
        }, Fade(SKColors.Black, 0.26f));

        // Ein heller Balken wandert durch das Bild, wie wenn man einen Röhrenfernseher filmt.
        float roll = Wrap((scene.Time * 0.35) + (index * 0.37), 1.3) - 0.15f;
        float center = screen.Top + (screen.Height * roll);
        painter.Gradient(screen.Left, center - 40f, screen.Width, 80f, Fade(SKColors.White, 0f), Fade(SKColors.White, 0.09f), Fade(SKColors.White, 0f));
        float reach = MathF.Max(screen.Width, screen.Height) * 0.72f;
        painter.Radial(screen.MidX, screen.MidY, reach * 0.55f, reach, Fade(SKColors.Black, 0f), Fade(SKColors.Black, 0.72f));
        painter.Shape(path =>
        {
            path.MoveTo(screen.Left + (screen.Width * 0.06f), screen.Top + (screen.Height * 0.34f));
            path.QuadTo(screen.Left + (screen.Width * 0.07f), screen.Top + (screen.Height * 0.07f), screen.Left + (screen.Width * 0.46f), screen.Top + (screen.Height * 0.055f));
            path.QuadTo(screen.Left + (screen.Width * 0.18f), screen.Top + (screen.Height * 0.13f), screen.Left + (screen.Width * 0.06f), screen.Top + (screen.Height * 0.34f));
            path.Close();
        }, Fade(SKColors.White, 0.16f));
        painter.Canvas.Restore();
    }

    private static void drawPicture(VisualPainter painter, VisualScene scene, int index, int bigPicture, SKPath? title)
    {
        const double SwitchBeats = 0.22;
        SKRect screen = s_televisions[index].Screen;
        painter.Canvas.Save();
        using (SKPath glass = glassOf(screen))
        {
            painter.Canvas.ClipPath(glass, SKClipOperation.Intersect, true);
        }

        // Jeder kleine Fernseher schaltet zu einer anderen Zeit um; dazwischen rauscht es kurz.
        double position = (scene.Beat / (2 * BeatsPerBar)) + (index * 0.25);
        long channel = (long)Math.Floor(position);
        double sinceSwitch = (position - channel) * 2 * BeatsPerBar;
        if (bigPicture < 0 && sinceSwitch < SwitchBeats)
        {
            drawSnow(painter, scene, screen, index);
        }
        else
        {
            drawDisturbed(painter, scene, index, screen, () =>
            {
                if (bigPicture >= 0)
                {
                    drawBigPicture(painter, scene, index, bigPicture, title);
                    return;
                }

                painter.Canvas.Translate(screen.Left, screen.Top);
                painter.Canvas.Scale(screen.Width / TelevisionPrograms.PictureWidth, screen.Height / TelevisionPrograms.PictureHeight);
                int part = index == 0 ? Math.Max(0, scene.Song.LeadPart) : (index - 1) % Math.Max(1, scene.Song.PartCount);
                int program = (int)((channel + (index * 3)) % TelevisionPrograms.Count);

                // Schweigt die Spur gerade, zeigt der Fernseher statt einer leeren Notenrolle etwas anderes.
                program = program is 0 or 3 && !hasNotes(scene, part) ? 1 + (index % 2) : program;
                TelevisionPrograms.Draw(painter, scene, index == 0 && program == 4 ? 5 : program, part);
            });
        }

        painter.Canvas.Restore();
    }

    // Gefragt wird für den ganzen Takt: So wechselt das Programm nur auf der Eins und nicht mitten in einer Phrase.
    private static bool hasNotes(VisualScene scene, int part)
    {
        const double ReachSeconds = 2.4;
        double bar = Math.Floor((scene.Beat + 0.001) / BeatsPerBar) * BeatsPerBar;
        double start = scene.Song.TimeAt(bar);
        foreach (VisualNote note in scene.Song.NotesAround(start, 0.0, ReachSeconds))
        {
            if (note.Part == part && note.End > start)
            {
                return true;
            }
        }

        return false;
    }

    // Bildstörung: Auf der Snare verrutschen bei einigen Fernsehern Streifen des Bildes.
    private static void drawDisturbed(VisualPainter painter, VisualScene scene, int index, SKRect screen, Action draw)
    {
        const int BandCount = 5;
        int seed = (int)Math.Floor(scene.Beat * 2.0) + (index * 53);
        float strength = scene.Snare > 0.12f && Noise(seed, 1) < 0.45f ? scene.Snare : 0f;
        if (strength <= 0f)
        {
            painter.Canvas.Save();
            draw();
            painter.Canvas.Restore();
            return;
        }

        float top = screen.Top;
        for (int band = 0; band < BandCount; band++)
        {
            float bottom = band == BandCount - 1 ? screen.Bottom : MathF.Min(screen.Bottom, top + (screen.Height * (0.08f + (0.26f * Noise(seed, 10 + band)))));
            float shift = (Noise(seed, 20 + band) - 0.5f) * 0.45f * screen.Width * strength;
            painter.Canvas.Save();
            painter.Canvas.ClipRect(new SKRect(screen.Left, top, screen.Right, bottom));
            painter.Canvas.Translate(shift, 0f);
            draw();
            painter.Canvas.Restore();
            if (band % 2 == 1)
            {
                painter.IsAdditive = true;
                painter.Rectangle(screen.Left, top, screen.Width, bottom - top, Fade(scene.Colors.Of(band), 0.30f * strength));
                painter.IsAdditive = false;
            }

            top = bottom;
        }
    }

    private static void drawSnow(VisualPainter painter, VisualScene scene, SKRect screen, int index)
    {
        const int SpeckCount = 420;
        int picture = ((int)(scene.Time * 30.0) * 31) + index;
        painter.Rectangle(screen.Left, screen.Top, screen.Width, screen.Height, new SKColor(0x38, 0x38, 0x42));
        for (int tone = 0; tone < 2; tone++)
        {
            int own = tone;
            painter.Shape(path =>
            {
                for (int speck = own; speck < SpeckCount; speck += 2)
                {
                    float left = screen.Left + (screen.Width * Noise(picture, speck));
                    float top = screen.Top + (screen.Height * Noise(picture, speck + 1_000));
                    path.AddRect(new SKRect(left, top, left + 6f + (26f * Noise(picture, speck + 2_000)), top + 4f));
                }
            }, tone == 0 ? Fade(SKColors.White, 0.75f) : Fade(SKColors.Black, 0.8f));
        }
    }

    // Ein Bild über alle Fernseher: Titel vor der Sonne, Ringe mit Wellenform oder nur der Sonnenuntergang.
    private static void drawBigPicture(VisualPainter painter, VisualScene scene, int index, int bigPicture, SKPath? title)
    {
        VisualColors colors = scene.Colors;
        if (bigPicture == 1)
        {
            painter.Gradient(Wall.Left, Wall.Top, Wall.Width, Wall.Height, Mix(colors.Dark, colors.Of(3), 0.35f), Mix(colors.Dark, colors.Of(0), 0.25f));
            TelevisionPrograms.DrawRings(painter, scene, new SKPoint(Wall.MidX, 560f), 1_000f, 6, 0);
            TelevisionPrograms.DrawWave(painter, scene, new SKRect(Wall.Left, 300f, Wall.Right, 820f), colors.Of(1), 14f);
            return;
        }

        TelevisionPrograms.DrawSunset(painter, scene, Wall);
        if (title is null)
        {
            TelevisionPrograms.DrawWave(painter, scene, new SKRect(Wall.Left, 200f, Wall.Right, 780f), colors.Of(2), 12f);
            return;
        }

        // Der Titel läuft ohne Lücke von Bildschirm zu Bildschirm: Was sonst hinter den Gehäusen läge, rückt zusammen.
        SKRect middle = s_televisions[0].Screen;
        SKRect own = s_televisions[index].Screen;
        float shift = own.Right < middle.Left ? own.Right - middle.Left : own.Left > middle.Right ? own.Left - middle.Right : 0f;

        // Er steht auf jedem Schlag kurz größer da.
        float beat = (float)(scene.Beat - Math.Floor(scene.Beat));
        float zoom = 1f + (0.035f * (1f - EaseOut(beat * 1.6f)));
        painter.Canvas.Save();
        painter.Canvas.Translate(shift, 0f);
        painter.Canvas.Scale(zoom, zoom, middle.MidX, middle.MidY);
        painter.Canvas.Translate(-7f, 9f);
        painter.Stroke(title, Mix(colors.Of(3), SKColors.Black, 0.55f), 40f);
        painter.Canvas.Translate(7f, -9f);
        painter.Stroke(title, Mix(colors.Dark, SKColors.Black, 0.5f), 30f);
        painter.Stroke(title, colors.Of(1), 13f);
        painter.Shape(title, new SKPoint(0f, title.Bounds.Top), new SKPoint(0f, title.Bounds.Bottom), 0f, SKColors.White, Mix(colors.Of(2), SKColors.White, 0.35f), colors.Of(2), colors.Of(0));
        painter.Canvas.Restore();
    }

    // Titel in fetter Plakatschrift. Jede Zeile füllt eine Reihe der Wand: drei Bildschirme nebeneinander.
    private static SKPath titleShape(string title)
    {
        const float LetterSize = 200f;
        const float LongestLine = 9f;
        const float LargestHeight = 186f;
        const float WidestStretch = 1.35f;
        string text = string.IsNullOrWhiteSpace(title) ? "AF.MIXER" : title.Trim().ToUpperInvariant();
        string[] words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string[] lines = [text];
        if (words.Length > 1 && text.Length > LongestLine)
        {
            // Der Umbruch, bei dem beide Zeilen möglichst gleich lang werden.
            int split = Enumerable.Range(1, words.Length - 1).MinBy(count => Math.Max(string.Join(' ', words[..count]).Length, string.Join(' ', words[count..]).Length));
            lines = [string.Join(' ', words[..split]), string.Join(' ', words[split..])];
        }

        SKRect middle = s_televisions[0].Screen;
        float widest = middle.Width + (2f * MathF.Min(s_televisions[1].Screen.Width, s_televisions[2].Screen.Width)) - 76f;
        using SKPathBuilder builder = new();
        for (int line = 0; line < lines.Length; line++)
        {
            using SKPathBuilder row = new();
            float width = 0f;
            TextElementEnumerator characters = StringInfo.GetTextElementEnumerator(lines[line]);
            while (characters.MoveNext())
            {
                string character = characters.GetTextElement();
                using SKFont font = new(VisualFonts.For(character, VisualFonts.Poster), LetterSize);
                using SKPath letter = font.GetTextPath(character, new SKPoint(width, 0f));
                row.AddPath(letter);
                width += font.MeasureText(character) + 9f;
            }

            using SKPath flat = row.Detach();
            SKRect bounds = flat.Bounds;
            if (bounds.Width <= 0f || bounds.Height <= 0f)
            {
                continue;
            }

            // Breit ziehen ist erlaubt, aber nur wenig: Die Schrift soll die Wand füllen, nicht verzerrt wirken.
            // Was auf den großen Fernseher passt, bleibt ganz auf ihm.
            float single = middle.Width - 76f;
            float room = bounds.Width * LargestHeight * 0.75f / bounds.Height <= single ? single : widest;
            float scaleY = MathF.Min(LargestHeight / bounds.Height, room / bounds.Width);
            float scaleX = MathF.Min(scaleY * WidestStretch, room / bounds.Width);
            SKMatrix place = SKMatrix.CreateTranslation(middle.MidX, s_televisions[line == 0 ? 2 : 1].Screen.MidY)
                .PreConcat(SKMatrix.CreateScale(scaleX, scaleY))
                .PreConcat(SKMatrix.CreateTranslation(-bounds.MidX, -bounds.MidY));
            using SKPath placed = new();
            flat.Transform(place, placed);
            builder.AddPath(placed);
        }

        return builder.Detach();
    }

    private static void addCases(NeonTubes tubes, VisualScene scene, bool isTogether)
    {
        for (int index = 0; index < s_televisions.Length; index++)
        {
            Television television = s_televisions[index];
            SKRect box = television.Case;
            SKRect screen = television.Screen;
            int part = index == 0 ? Math.Max(0, scene.Song.LeadPart) : (index - 1) % Math.Max(1, scene.Song.PartCount);
            SKColor color = scene.Colors.Of(index == 0 ? 1 : part);
            float pulse = scene.Song.PartCount > 0 ? scene.Song.PartPulse(part, scene.Time, 0.14) : scene.Sound.Bands[4 + (index * 6)];
            float power = 0.55f + (0.55f * pulse) + (isTogether ? 0.25f * scene.Kick : 0f);
            float thickness = index == 0 ? 8f : 6f;
            tubes.AddPath(color, power, thickness, path =>
            {
                path.AddRoundRect(new SKRoundRect(new SKRect(box.Left + 5f, box.Top + 5f, box.Right - 5f, box.Bottom - 5f), 24f, 24f));
            });
            tubes.AddPath(color, power * 0.7f, thickness * 0.55f, path => addGlass(path, screen));
            if (television.HasPanel)
            {
                addPanel(tubes, scene, box, screen, color, index);
            }

            if (television.HasAntenna)
            {
                float middle = box.MidX + (index == 7 ? -30f : 24f);
                float sway = 5f * Sine(scene.Beat * Math.PI);
                tubes.AddPath(scene.Colors.Of(part + 1), 0.7f, 4f, path =>
                {
                    path.MoveTo(middle - 86f + sway, box.Top - 62f);
                    path.LineTo(middle - 6f, box.Top + 2f);
                    path.LineTo(middle + 62f + sway, box.Top - 68f);
                    path.AddCircle(middle - 88f + sway, box.Top - 64f, 4f);
                    path.AddCircle(middle + 64f + sway, box.Top - 70f, 4f);
                });
            }
        }
    }

    // Bedienfeld rechts neben dem Bild: zwei Drehknöpfe und der Lautsprecher.
    private static void addPanel(NeonTubes tubes, VisualScene scene, SKRect box, SKRect screen, SKColor color, int index)
    {
        float middle = (screen.Right + box.Right - 6f) / 2f;
        float radius = MathF.Min(19f, (box.Right - screen.Right) * 0.28f);
        float turn = (float)(Math.Floor(scene.Beat / (2 * BeatsPerBar)) + index) * 1.1f;
        tubes.AddPath(scene.Colors.Of(2), 0.7f, 3.5f, path =>
        {
            for (int knob = 0; knob < 2; knob++)
            {
                float top = screen.Top + (radius * 1.6f) + (knob * radius * 2.9f);
                float angle = turn * (knob == 0 ? 1f : -0.6f);
                path.AddCircle(middle, top, radius);
                path.MoveTo(middle, top);
                path.LineTo(middle + (MathF.Cos(angle) * radius * 0.85f), top + (MathF.Sin(angle) * radius * 0.85f));
            }
        });
        tubes.AddPath(color, 0.45f + (0.5f * scene.Kick), 3f, path =>
        {
            float start = screen.Top + (radius * 7.4f);
            for (float top = start; top < screen.Bottom - 8f; top += 13f)
            {
                path.MoveTo(middle - radius, top);
                path.LineTo(middle + radius, top);
            }
        });
    }

    private static SKPath glassOf(SKRect screen)
    {
        using SKPathBuilder builder = new();
        addGlass(builder, screen);
        return builder.Detach();
    }

    // Umriss einer Bildröhre: runde Ecken und leicht nach außen gewölbte Seiten.
    private static void addGlass(SKPathBuilder path, SKRect screen)
    {
        float corner = screen.Height * 0.11f;
        float bulge = screen.Height * 0.022f;
        path.MoveTo(screen.Left + corner, screen.Top + bulge);
        path.QuadTo(screen.MidX, screen.Top - bulge, screen.Right - corner, screen.Top + bulge);
        path.QuadTo(screen.Right - bulge, screen.Top + bulge, screen.Right - bulge, screen.Top + corner);
        path.QuadTo(screen.Right + bulge, screen.MidY, screen.Right - bulge, screen.Bottom - corner);
        path.QuadTo(screen.Right - bulge, screen.Bottom - bulge, screen.Right - corner, screen.Bottom - bulge);
        path.QuadTo(screen.MidX, screen.Bottom + bulge, screen.Left + corner, screen.Bottom - bulge);
        path.QuadTo(screen.Left + bulge, screen.Bottom - bulge, screen.Left + bulge, screen.Bottom - corner);
        path.QuadTo(screen.Left - bulge, screen.MidY, screen.Left + bulge, screen.Top + corner);
        path.QuadTo(screen.Left + bulge, screen.Top + bulge, screen.Left + corner, screen.Top + bulge);
        path.Close();
    }

    /// <summary>Ein Fernseher im Stapel.</summary>
    /// <param name="Case">Gehäuse.</param>
    /// <param name="HasPanel">True, wenn rechts ein Bedienfeld sitzt.</param>
    /// <param name="HasAntenna">True für eine Zimmerantenne obendrauf.</param>
    private sealed record Television(SKRect Case, bool HasPanel, bool HasAntenna)
    {
        /// <summary>Fläche des Bildschirms.</summary>
        public SKRect Screen { get; } = new(Case.Left + 22f, Case.Top + 20f, Case.Right - (HasPanel ? 22f + (Case.Width * 0.125f) : 22f), Case.Bottom - 20f);
    }
}
