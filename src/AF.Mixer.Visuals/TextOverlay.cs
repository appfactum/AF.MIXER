using AF.Mixer.Model;
using SkiaSharp;

namespace AF.Mixer.Visuals;

/// <summary>
/// Texteinblendung über dem Bild: bis zu vier Zeilen mit einer Animation je Buchstabe. Unveränderlich; wie die Stile
/// hängt jedes Bild nur von der Zeit ab.
/// </summary>
public sealed record TextOverlay
{
    /// <summary>So lange steht der Text am Anfang und am Ende des Songs.</summary>
    public const double ShownSeconds = 8.0;

    /// <summary>Alle Animationen.</summary>
    public static readonly IReadOnlyList<string> Animations = ["rise", "wipe", "type", "beat", "fly", "neon"];

    /// <summary>Alle Schriften.</summary>
    public static readonly IReadOnlyList<string> Fonts = ["modern", "poster", "elegant", "neon", "pixel", "hand"];

    /// <summary>Alle Lagen.</summary>
    public static readonly IReadOnlyList<string> Places = ["bottom", "center", "top"];

    /// <summary>Alle Zeitpunkte.</summary>
    public static readonly IReadOnlyList<string> Moments = ["start", "startEnd", "always"];

    private const double StartSeconds = 0.8;
    private const double FadeOutSeconds = 0.8;
    private const double LineDelaySeconds = 0.35;
    private const double TypeSeconds = 0.075;
    private const float LineSpacing = 1.22f;
    private const float Margin = 112f;

    /// <summary>Titel.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Interpret.</summary>
    public string Artist { get; init; } = string.Empty;

    /// <summary>Album.</summary>
    public string Album { get; init; } = string.Empty;

    /// <summary>Freie Zeile.</summary>
    public string Extra { get; init; } = string.Empty;

    /// <summary>Kennung der Animation.</summary>
    public string Animation { get; init; } = Animations[0];

    /// <summary>Kennung der Schrift.</summary>
    public string Font { get; init; } = Fonts[0];

    /// <summary>Kennung der Lage.</summary>
    public string Place { get; init; } = Places[0];

    /// <summary>Kennung des Zeitpunkts.</summary>
    public string Moment { get; init; } = Moments[0];

    /// <summary>Farbe des Titels: 0 … 4 = Farben der Farbwelt, sonst Weiß.</summary>
    public int ColorIndex { get; init; } = -1;

    /// <summary>True: dunkle Fläche hinter dem Text.</summary>
    public bool HasPanel { get; init; }

    /// <summary>Liest die Einstellungen eines Songs; null, wenn nichts eingeblendet wird.</summary>
    public static TextOverlay? From(VisualizerTextDefinition definition, string songName)
    {
        ArgumentNullException.ThrowIfNull(definition);
        TextOverlay overlay = new()
        {
            Title = (definition.Title ?? songName ?? string.Empty).Trim(),
            Artist = (definition.Artist ?? string.Empty).Trim(),
            Album = (definition.Album ?? string.Empty).Trim(),
            Extra = (definition.Extra ?? string.Empty).Trim(),
            Animation = definition.Animation,
            Font = definition.Font,
            Place = definition.Place,
            Moment = definition.Moment,
            ColorIndex = definition.ColorIndex,
            HasPanel = definition.HasPanel,
        };
        return definition.IsEnabled && overlay.Title.Length + overlay.Artist.Length + overlay.Album.Length + overlay.Extra.Length > 0 ? overlay : null;
    }

    /// <summary>Zeichnet den Text, wenn er zur Zeit der Szene zu sehen ist.</summary>
    internal void Draw(VisualPainter painter, VisualScene scene)
    {
        if (window(scene) is not (double age, double remaining))
        {
            return;
        }

        bool isCentered = Place == "center";
        float scale = Font switch { "pixel" => 0.55f, "neon" => 0.8f, "hand" => 1.15f, _ => 1f };
        float titleSize = (isCentered ? 170f : 92f) * scale;
        List<Line> lines = [];
        SKTypeface typeface = VisualFonts.Of(Font);
        add(Title, titleSize);
        add(Artist, (titleSize * 0.44f) + 8f);
        add(Album, (titleSize * 0.32f) + 8f);
        add(Extra, (titleSize * 0.27f) + 8f);
        float height = lines.Sum(line => line.Size * LineSpacing);
        float top = Place switch { "center" => (VisualStyle.Height - height) / 2f, "top" => 70f, _ => VisualStyle.Height - 80f - height };
        SKColor accent = ColorIndex is >= 0 and < 5 ? scene.Colors.Of(ColorIndex) : SKColors.White;
        float opacity = (float)Math.Clamp(remaining / FadeOutSeconds, 0.0, 1.0);
        if (HasPanel)
        {
            float width = (lines.Max(line => line.Width) + 90f) * VisualPainter.EaseOut((float)(age / 0.6));
            float left = isCentered ? (VisualStyle.Width - width) / 2f : Margin - 42f;
            painter.Rectangle(left, top - 26f, width, height + 44f, new SKColor(8, 8, 14, (byte)(158f * opacity)));
            painter.Rectangle(left, top + height + 10f, width, 8f, VisualPainter.Fade(accent, opacity));
        }

        for (int index = 0; index < lines.Count; index++)
        {
            Line line = lines[index];
            SKColor color = Animation == "neon" || Font == "neon" || index > 0 ? SKColors.White : accent;
            drawLine(painter, scene, line, index, index == lines.Count - 1, isCentered ? (VisualStyle.Width - line.Width) / 2f : Margin, top + (line.Size * 0.92f), color, accent, opacity, age);
            top += line.Size * LineSpacing;
        }

        foreach (Line line in lines)
        {
            line.Dispose();
        }

        void add(string text, float size)
        {
            if (text.Length > 0)
            {
                lines.Add(new Line(text, typeface, size));
            }
        }
    }

    // Seit wann der Text zu sehen ist und wie lange noch; null = gerade nicht.
    private (double Age, double Remaining)? window(VisualScene scene)
    {
        if (scene.OverlayPreviewTime is double preview)
        {
            return preview >= 0.0 && preview <= ShownSeconds ? (preview, ShownSeconds - preview) : null;
        }

        double time = scene.Time - scene.OverlayStart;
        double duration = (scene.OverlayEnd ?? scene.Song.Duration) - scene.OverlayStart;
        if (Moment == "always")
        {
            return time >= StartSeconds ? (time - StartSeconds, double.MaxValue) : null;
        }

        if (time >= StartSeconds && time <= StartSeconds + ShownSeconds)
        {
            return (time - StartSeconds, StartSeconds + ShownSeconds - time);
        }

        double closing = duration - ShownSeconds;
        return Moment == "startEnd" && closing > StartSeconds + ShownSeconds && time >= closing && time <= duration ? (time - closing, duration - time) : null;
    }

    private void drawLine(VisualPainter painter, VisualScene scene, Line line, int lineIndex, bool isLast, float left, float baseline, SKColor color, SKColor accent, float opacity, double age)
    {
        bool isGlowing = Animation == "neon" || Font == "neon";
        double lineAge = age - (lineIndex * LineDelaySeconds);
        SKCanvas canvas = painter.Canvas;
        using SKPaint paint = new() { IsAntialias = true };
        using SKPaint shadow = new() { IsAntialias = true };

        // Der Schein ist breiter als der Schatten und trägt die gewählte Farbe.
        using SKMaskFilter blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, isGlowing ? 13f : 6f);
        shadow.MaskFilter = blur;
        SKColor shadowColor = isGlowing ? accent : new SKColor(0, 0, 0, 190);
        canvas.Save();
        canvas.Translate(left, baseline);
        canvas.Scale(line.Scale);
        if (Animation == "wipe")
        {
            float share = VisualPainter.EaseOut((float)(lineAge / 0.8));
            canvas.Save();
            canvas.ClipRect(new SKRect(-30f, -line.Size * 1.3f, -30f + ((line.FullWidth + 60f) * share), line.Size * 0.6f));
            foreach (Letter letter in line.Letters)
            {
                drawLetter(letter, 1f);
            }

            canvas.Restore();
            if (share is > 0f and < 1f)
            {
                painter.Rectangle(((line.FullWidth + 20f) * share) - 10f, -line.Size * 0.85f, 10f, line.Size * 1.05f, VisualPainter.Fade(accent, opacity));
            }
        }
        else
        {
            for (int index = 0; index < line.Letters.Length; index++)
            {
                animateLetter(line.Letters[index], index);
            }
        }

        if (Animation == "type" && lineAge > 0.0)
        {
            drawCursor();
        }

        canvas.Restore();

        void animateLetter(Letter letter, int index)
        {
            double letterAge = lineAge - (index * 0.05);
            if (Animation == "type")
            {
                if (lineAge > index * TypeSeconds)
                {
                    drawLetter(letter, 1f);
                }

                return;
            }

            if (letterAge <= 0.0)
            {
                return;
            }

            float centerX = letter.Left + (letter.Width / 2f);
            canvas.Save();
            float visibility = 1f;
            switch (Animation)
            {
                case "beat":
                    float beat = beatPulse(scene, age, index * 0.028);
                    canvas.Translate(centerX, -beat * line.Size * (lineIndex > 0 ? 0.12f : 0.34f));
                    canvas.RotateRadians(lineIndex > 0 ? 0f : beat * 0.12f * (index % 2 == 0 ? -1f : 1f));
                    canvas.Translate(-centerX, 0f);
                    visibility = VisualPainter.EaseOut((float)(letterAge / 0.4));
                    break;
                case "fly":
                    float remaining = 1f - VisualPainter.EaseOut((float)(letterAge / 0.95));
                    canvas.Translate(centerX + ((VisualPainter.Noise(index, lineIndex) - 0.5f) * 1_500f * remaining), (VisualPainter.Noise(index, lineIndex + 5) - 0.5f) * 1_000f * remaining);
                    canvas.RotateRadians((VisualPainter.Noise(index, 3) - 0.5f) * 7f * remaining);
                    canvas.Scale(1f + (remaining * 2f));
                    canvas.Translate(-centerX, 0f);
                    visibility = (float)Math.Min(1.0, letterAge / 0.4);
                    break;
                case "neon":
                    // Erst flackert die Röhre an, später setzt sie selten kurz aus.
                    visibility = letterAge < 0.9
                        ? (VisualPainter.Noise((int)(letterAge * 22.0), index + (lineIndex * 9)) > 0.45f ? 1f : 0.12f)
                        : (VisualPainter.Noise((int)(age * 9.0), index + (lineIndex * 40)) > 0.988f ? 0.35f : 1f);
                    break;
                default:
                    canvas.Translate(0f, (1f - VisualPainter.EaseOut((float)(letterAge / 0.55))) * line.Size * 0.9f);
                    visibility = (float)Math.Min(1.0, letterAge / 0.3);
                    break;
            }

            drawLetter(letter, visibility);
            canvas.Restore();
        }

        void drawLetter(Letter letter, float visibility)
        {
            float strength = visibility * opacity;
            shadow.Color = shadowColor.WithAlpha((byte)(shadowColor.Alpha * strength));
            canvas.DrawText(letter.Text, letter.Left, 0f, SKTextAlign.Left, letter.Font, shadow);
            if (isGlowing)
            {
                canvas.DrawText(letter.Text, letter.Left, 0f, SKTextAlign.Left, letter.Font, shadow);
            }

            paint.Color = VisualPainter.Fade(color, strength);
            canvas.DrawText(letter.Text, letter.Left, 0f, SKTextAlign.Left, letter.Font, paint);
        }

        // Die Schreibmarke bleibt am Ende der letzten Zeile stehen und blinkt.
        void drawCursor()
        {
            double typingSeconds = line.Letters.Length * TypeSeconds;
            bool isTyping = lineAge < typingSeconds;
            if ((isTyping || isLast) && (isTyping || lineAge * 2.4 % 1.0 < 0.6))
            {
                int typed = Math.Min(line.Letters.Length, (int)(lineAge / TypeSeconds) + 1);
                float end = typed == 0 ? 0f : line.Letters[typed - 1].Left + line.Letters[typed - 1].Width;
                painter.Rectangle(end + 8f, -line.Size * 0.78f, (line.Size * 0.08f) + 3f, line.Size * 0.92f, VisualPainter.Fade(accent, opacity));
            }
        }
    }

    // Bassschläge des Songs; ohne Schlagzeug-Noten und in der Vorführung ein gleichmäßiger Puls.
    private static float beatPulse(VisualScene scene, double age, double delay)
    {
        const double DecaySeconds = 0.16;
        if (scene.OverlayPreviewTime is not null)
        {
            double sinceBeat = (age - delay) % 0.5;
            return sinceBeat < 0.0 ? 0f : (float)Math.Exp(-sinceBeat / DecaySeconds);
        }

        double time = Math.Max(0.0, scene.Time - delay);
        if (scene.Song.Kicks.Length > 0)
        {
            return VisualSong.Pulse(scene.Song.Kicks, time, DecaySeconds);
        }

        double beat = Math.Floor(scene.Song.BeatAt(time));
        return (float)Math.Exp(-(time - scene.Song.TimeAt(beat)) / DecaySeconds);
    }

    /// <summary>Ein Buchstabe (mit allen angehängten Zeichen) an seinem Platz.</summary>
    private readonly record struct Letter(string Text, float Left, float Width, SKFont Font);

    /// <summary>Eine Zeile, zerlegt in Buchstaben.</summary>
    private sealed class Line : IDisposable
    {
        private readonly Dictionary<IntPtr, SKFont> _fonts = [];

        public Line(string text, SKTypeface typeface, float size)
        {
            Size = size;
            List<Letter> letters = [];
            TextElementEnumerator elements = StringInfo.GetTextElementEnumerator(text);
            float left = 0f;
            while (elements.MoveNext())
            {
                string element = elements.GetTextElement();
                SKTypeface used = VisualFonts.For(element, typeface);
                if (!_fonts.TryGetValue(used.Handle, out SKFont? font))
                {
                    font = new SKFont(used, size) { Edging = SKFontEdging.Antialias, Subpixel = true };
                    _fonts.Add(used.Handle, font);
                }

                float width = font.MeasureText(element);
                letters.Add(new Letter(element, left, width, font));
                left += width;
            }

            Letters = [.. letters];
            FullWidth = left;
            Scale = Math.Min(1f, (VisualStyle.Width - (Margin * 2f)) / Math.Max(1f, left));
        }

        public Letter[] Letters { get; }

        public float Size { get; }

        public float FullWidth { get; }

        /// <summary>Verkleinerung, damit auch ein langer Text ins Bild passt.</summary>
        public float Scale { get; }

        public float Width => FullWidth * Scale;

        public void Dispose()
        {
            foreach (SKFont font in _fonts.Values)
            {
                font.Dispose();
            }
        }
    }
}
