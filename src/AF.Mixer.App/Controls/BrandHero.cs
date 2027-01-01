using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.ViewModels.Help;

namespace AF.Mixer.App.Controls;

/// <summary>Farben des Markenbilds – als Werte, damit sie auch in einem eigenen Thread (Startbildschirm) gelten.</summary>
/// <param name="Accent">Akzentfarbe.</param>
/// <param name="OnAccent">Schrift und Zeichen auf der Akzentfarbe.</param>
/// <param name="Surface">Grundfläche des Farbschemas.</param>
/// <param name="SurfaceRaised">Hellere Fläche (für den Lichtschein oben links).</param>
/// <param name="Text">Schrift.</param>
/// <param name="TextSecondary">Zurückgenommene Schrift.</param>
/// <param name="AccentText">Akzentfarbe für Schrift (gut lesbar auf der Grundfläche).</param>
/// <param name="Edge">Feine Kante.</param>
public readonly record struct BrandPalette(Color Accent, Color OnAccent, Color Surface, Color SurfaceRaised, Color Text, Color TextSecondary, Color AccentText, Color Edge)
{
    /// <summary>Liest die Farben des aktuellen Farbschemas und der eingestellten Akzentfarbe.</summary>
    /// <param name="source">Element oder Anwendung, deren Ressourcen gelten.</param>
    public static BrandPalette FromResources(Func<string, object?> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        // Flächen des Designs können Verläufe sein: dann zählt ihre erste Farbe.
        Color Read(string key, Color fallback) => source(key) switch
        {
            SolidColorBrush brush => brush.Color,
            GradientBrush { GradientStops.Count: > 0 } gradient => gradient.GradientStops[0].Color,
            _ => fallback,
        };
        Color accent = Read("Brush.Accent", Color.FromRgb(0xF0, 0xA5, 0x3A));
        Color surface = Read("Brush.Surface.Base", Color.FromRgb(0x0B, 0x0C, 0x0F));
        Color text = Read("Brush.Text.Primary", Color.FromRgb(0xF1, 0xEE, 0xE8));
        return new BrandPalette(
            accent,
            Read("Brush.On.Accent", Color.FromRgb(0x1D, 0x14, 0x04)),
            surface,
            Read("Brush.Surface.Raised", surface),
            text,
            Read("Brush.Text.Secondary", text),
            Read("Brush.Accent.Text", accent),
            Read("Brush.Border", surface));
    }
}

/// <summary>
/// Das Markenbild von AF.MIXER: das Zeichen (fünf Balken auf der Akzent-Kachel), der Schriftzug, der Leitspruch – und
/// Bewegung: die Balken schwingen wie ein Pegel, hinter der Kachel pulsiert ein Leuchten, im Hintergrund wandern
/// Wellenlinien. Mit <see cref="ShowsStatus"/> kommen Ladezeile, Version und eine laufende Linie dazu (Startbildschirm).
/// Zeichnet alles selbst und braucht keine Ressourcen der Anwendung – deshalb läuft es auch in einem eigenen Thread.
/// Folgt Farbschema und Akzentfarbe über <see cref="Palette"/>.
/// </summary>
public sealed class BrandHero : WpfElement
{
    private static readonly double[] BarHeights = [0.14, 0.50, 1.0, 0.42, 0.18];
    private static readonly double[] BarPhases = [0.0, 0.25, 0.5, 0.15, 0.4];
    private static readonly Typeface WordmarkTypeface = new(new FontFamily("Space Grotesk, Inter, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface TextTypeface = new(new FontFamily("Inter, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface MonoTypeface = new(new FontFamily("JetBrains Mono, Cascadia Mono, Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private BrandPalette _palette = BrandPalette.FromResources(_ => null);
    private bool _isAnimating;

    /// <summary>Erzeugt das Markenbild.</summary>
    public BrandHero()
    {
        Focusable = false;
        ClipToBounds = true;
        Loaded += (_, _) => UpdateAnimation();
        Unloaded += (_, _) => StopAnimation();
        this.AddIsVisibleChangedHandler((_, _) => UpdateAnimation());
    }

    /// <summary>Farben (Farbschema und Akzent).</summary>
    public BrandPalette Palette
    {
        get => _palette;
        set
        {
            _palette = value;
            InvalidateVisual();
        }
    }

    /// <summary>True: mit Ladezeile, Version und laufender Linie (Startbildschirm).</summary>
    public bool ShowsStatus { get; set; }

    /// <summary>Text der Ladezeile.</summary>
    public string StatusText { get; set; } = string.Empty;

    /// <summary>Version rechts in der Ladezeile.</summary>
    public string VersionText { get; set; } = string.Empty;

    /// <summary>False: ruhiges Bild ohne Bewegung (Einstellung „Bewegung reduzieren“).</summary>
    public bool IsAnimated { get; set; } = true;

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        Paint(drawingContext, ActualWidth, ActualHeight, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }

    /// <summary>Zeichnet das Markenbild in der angegebenen Größe (auch ohne Fenster, für den Startbildschirm).</summary>
    public void Paint(DrawingContext drawingContext, double width, double height, double pixelsPerDip)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (width < 120.0 || height < 80.0)
        {
            return;
        }

        double time = IsAnimated ? _clock.Elapsed.TotalSeconds : 0.0;
        BrandPalette palette = _palette;

        // Grund: Lichtschein oben links, zum Rand hin die Grundfläche.
        RadialGradientBrush ground = Gradients.Radial(palette.SurfaceRaised, palette.Surface, new Point(0.18, 0.2), 1.1, 0.95);
        drawingContext.DrawRectangle(ground, null, new Rect(0, 0, width, height));
        DrawWaves(drawingContext, palette, width, height, time);

        double scale = ShowsStatus ? 1.0 : 0.8;
        double markSize = 92.0 * scale;
        double left = 40.0;
        double top = ShowsStatus ? 44.0 : Math.Max(20.0, (height - markSize) / 2.0);
        DrawMark(drawingContext, palette, new Rect(left, top, markSize, markSize), time);

        // Schriftzug: der Punkt in der Akzentfarbe.
        double textLeft = left + markSize + 24.0;
        double wordmarkSize = 46.0 * scale;
        double x = textLeft;
        double wordmarkTop = top + (markSize / 2.0) - (wordmarkSize * 0.86);
        foreach ((string part, Color color) in new[] { ("AF", palette.Text), (".", palette.Accent), ("MIXER", palette.Text) })
        {
            FormattedText text = new(part, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, WordmarkTypeface, wordmarkSize, new SolidColorBrush(color), pixelsPerDip);
            drawingContext.DrawText(text, new Point(x, wordmarkTop));
            x += text.WidthIncludingTrailingWhitespace + 1.0;
        }

        FormattedText slogan = new(AboutInfo.Slogan, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, TextTypeface, 14.0 * Math.Max(0.93, scale),
            new SolidColorBrush(Blend(palette.Text, palette.TextSecondary, 0.45)), pixelsPerDip);
        drawingContext.DrawText(slogan, new Point(textLeft + 2.0, wordmarkTop + (wordmarkSize * 1.28)));

        if (ShowsStatus)
        {
            DrawStatus(drawingContext, palette, width, height, time, pixelsPerDip);
        }

        // Feine Kante rundum (der Startbildschirm hat keinen Fensterrahmen).
        drawingContext.DrawRectangle(null, new Pen(new SolidColorBrush(palette.Edge), 1.0), new Rect(0.5, 0.5, width - 1.0, height - 1.0));
    }

    private static Color Blend(Color from, Color to, double amount) => Color.FromRgb(
        (byte)(from.R + ((to.R - from.R) * amount)),
        (byte)(from.G + ((to.G - from.G) * amount)),
        (byte)(from.B + ((to.B - from.B) * amount)));

    private static Color WithAlpha(Color color, double opacity) => Color.FromArgb((byte)Math.Clamp(opacity * 255.0, 0.0, 255.0), color.R, color.G, color.B);

    private static void DrawWaves(DrawingContext drawingContext, BrandPalette palette, double width, double height, double time)
    {
        (double Amplitude, double Period, double Opacity, double Speed)[] waves = [(46.0, 260.0, 0.22, 0.35), (30.0, 180.0, 0.14, -0.5), (18.0, 120.0, 0.10, 0.8)];
        double scale = Math.Min(1.0, height / 400.0);
        for (int index = 0; index < waves.Length; index++)
        {
            (double amplitude, double period, double opacity, double speed) = waves[index];
            StreamGeometry geometry = new();
            using (StreamGeometryContext context = geometry.Open())
            {
                for (double x = 0.0; x <= width + 8.0; x += 8.0)
                {
                    double envelope = 0.35 + (0.65 * Math.Pow(Math.Sin(Math.PI * x / width), 2.0));
                    double y = (height * 0.58) + (Math.Sin((x / period * 2.0 * Math.PI) + (index * 1.3) + (time * speed)) * amplitude * envelope * scale);
                    if (x == 0.0)
                    {
                        context.BeginFigure(new Point(x, y), false, false);
                    }
                    else
                    {
                        context.LineTo(new Point(x, y), true, true);
                    }
                }
            }

            drawingContext.DrawGeometry(null, new Pen(new SolidColorBrush(WithAlpha(palette.Accent, opacity)), 1.5), geometry);
        }
    }

    private static void DrawMark(DrawingContext drawingContext, BrandPalette palette, Rect tile, double time)
    {
        // Leuchten hinter der Kachel, langsam pulsierend.
        double glow = 0.35 + (0.25 * (0.5 + (0.5 * Math.Sin(time * 2.0 * Math.PI / 3.2))));
        Rect halo = Rect.Inflate(tile, tile.Width * 0.22, tile.Height * 0.22);
        RadialGradientBrush haloBrush = Gradients.Radial(WithAlpha(palette.Accent, glow), WithAlpha(palette.Accent, 0.0));
        drawingContext.DrawEllipse(haloBrush, null, new Point(halo.X + (halo.Width / 2.0), halo.Y + (halo.Height / 2.0)), halo.Width / 2.0, halo.Height / 2.0);

        LinearGradientBrush face = Gradients.Linear(Blend(palette.Accent, Colors.White, 0.28), Blend(palette.Accent, Colors.Black, 0.12), new Point(0.2, 0.0), new Point(0.8, 1.0));
        double radius = tile.Width * 0.2;
        drawingContext.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0)), null, new Rect(tile.X, tile.Y + 5.0, tile.Width, tile.Height), radius, radius);
        drawingContext.DrawRoundedRectangle(face, null, tile, radius, radius);
        drawingContext.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)), 1.0),
            new Rect(tile.X + 0.5, tile.Y + 0.5, tile.Width - 1.0, tile.Height - 1.0), radius, radius);

        // Fünf Balken, die wie ein Pegel schwingen (in Ruhe: die Form des Zeichens).
        double barWidth = tile.Width * 0.068;
        double gap = tile.Width * 0.088;
        double total = (BarHeights.Length * barWidth) + ((BarHeights.Length - 1) * gap);
        double x = tile.X + ((tile.Width - total) / 2.0);
        SolidColorBrush barBrush = new(palette.OnAccent);
        for (int index = 0; index < BarHeights.Length; index++)
        {
            double swing = time <= 0.0 ? 1.0 : 0.28 + (0.72 * (0.5 - (0.5 * Math.Cos(((time / 1.6) + BarPhases[index]) * 2.0 * Math.PI))));
            double barHeight = Math.Max(barWidth, tile.Height * 0.58 * BarHeights[index] * swing);
            drawingContext.DrawRoundedRectangle(barBrush, null, new Rect(x, tile.Y + ((tile.Height - barHeight) / 2.0), barWidth, barHeight), barWidth / 2.0, barWidth / 2.0);
            x += barWidth + gap;
        }
    }

    private void DrawStatus(DrawingContext drawingContext, BrandPalette palette, double width, double height, double time, double pixelsPerDip)
    {
        const double Margin = 40.0;
        double lineTop = height - 33.0;
        // Drei Punkte, die nacheinander aufleuchten.
        int litDots = IsAnimated ? 1 + ((int)(time / 0.45) % 3) : 3;
        FormattedText status = new(StatusText + new string('.', litDots), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, MonoTypeface, 11.5,
            new SolidColorBrush(palette.AccentText), pixelsPerDip);
        drawingContext.DrawText(status, new Point(Margin, lineTop - 8.0 - status.Height));
        FormattedText version = new(VersionText, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, MonoTypeface, 11.0, new SolidColorBrush(palette.TextSecondary), pixelsPerDip);
        drawingContext.DrawText(version, new Point(width - Margin - version.Width, lineTop - 8.0 - version.Height));

        // Laufende Linie: ein leuchtendes Stück wandert von links nach rechts.
        Rect track = new(Margin, lineTop, width - (Margin * 2.0), 3.0);
        drawingContext.DrawRoundedRectangle(new SolidColorBrush(WithAlpha(palette.TextSecondary, 0.22)), null, track, 1.5, 1.5);
        double segment = track.Width * 0.28;
        double position = IsAnimated ? (time / 1.8 % 1.0) : 0.5;
        double start = track.X - segment + ((track.Width + segment) * position);
        double from = Math.Max(track.X, start);
        double to = Math.Min(track.Right, start + segment);
        if (to > from)
        {
            LinearGradientBrush run = Gradients.Linear(WithAlpha(palette.Accent, 0.25), palette.Accent, 0.0);
            drawingContext.DrawRoundedRectangle(run, null, new Rect(from, track.Y, to - from, track.Height), 1.5, 1.5);
        }
    }

    private void UpdateAnimation()
    {
        if (IsAnimated && IsLoaded && IsVisibleInTree)
        {
            if (!_isAnimating)
            {
                _isAnimating = true;
                CompositionTarget.Rendering += OnRendering;
            }
        }
        else
        {
            StopAnimation();
        }

        InvalidateVisual();
    }

    private void StopAnimation()
    {
        if (_isAnimating)
        {
            _isAnimating = false;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs eventArguments) => InvalidateVisual();
}
