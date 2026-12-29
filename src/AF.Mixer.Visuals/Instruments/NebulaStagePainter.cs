using System.Globalization;
using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Instruments.Nebula;
using SkiaSharp;

namespace AF.Mixer.Visuals.Instruments;

/// <summary>Was die Bühne außer dem Klang braucht.</summary>
/// <param name="SelectedCloud">Gewählte Wolke; ihre Aufnahme steht in der Zeitansicht.</param>
/// <param name="Recordings">Aufnahmen der vier Wolken (null = keine oder Live-Eingang).</param>
/// <param name="Map">Klangkarte aller Aufnahmen.</param>
/// <param name="Labels">Beschriftungen: dunkel, hell, glatt, rau, jetzt, „vor {0} s“, „Warte auf Ton“.</param>
public sealed record NebulaStageView(int SelectedCloud, IReadOnlyList<NebulaRecording?> Recordings, NebulaStarMap? Map, IReadOnlyList<string> Labels);

/// <summary>
/// Zeichnet die Bühne von AF Nebula. Links die Aufnahme der gewählten Wolke als leuchtender Nebel mit Wellenform, Ort und
/// Umkreis – oder bei Ordnung nach Klang alle Stellen aller Aufnahmen als Sternkarte. Jedes klingende Korn blitzt dort auf,
/// wo es gelesen wird. Rechts der Kornregen: die letzten zwei Sekunden, jedes Korn mit Form, Länge und Tonhöhe.
/// Zeichnet in ein eigenes Pixelbild ohne WPF.
/// </summary>
public sealed class NebulaStagePainter : IDisposable
{
    /// <summary>Breite der Zeichenfläche in Entwurfseinheiten.</summary>
    public const float DesignWidth = 1_562f;

    /// <summary>Höhe der Zeichenfläche in Entwurfseinheiten.</summary>
    public const float DesignHeight = 372f;

    /// <summary>Breite des linken Bilds in Entwurfseinheiten.</summary>
    public const float PictureWidth = 1_116f;

    /// <summary>Seitenverhältnis des linken Bilds.</summary>
    public const double PictureAspect = PictureWidth / DesignHeight;

    /// <summary>Punkte der Wellenform des Live-Eingangs.</summary>
    public const int LivePoints = 558;

    private const float RainLeft = PictureWidth + 14f;
    private const float RainNow = DesignWidth - 16f;
    private const float Middle = DesignHeight * 0.52f;
    private const int HazeWidth = 280;
    private const int HazeHeight = 93;
    private const int NoiseSize = 700;
    private const int SpriteSize = 64;
    private const int GrainCapacity = 2_048;
    private const double RainSeconds = 2.0;
    private const double AfterglowSeconds = 0.12;
    private const double LiveSeconds = 9.6;
    private const int LowestNote = 24;
    private const int HighestNote = 100;

    private static readonly SKColor s_ground = new(0x0A, 0x0B, 0x10);
    private static readonly SKColor s_accent = new(0xF0, 0xA5, 0x3A);
    private static readonly SKColor s_text = new(0xC9, 0xC4, 0xBA);
    private static readonly SKColor[] s_colors = [.. NebulaPreview.CloudColors.Select(color => new SKColor(0xFF00_0000u | color))];

    private readonly NebulaGrainEvent[] _grains = new NebulaGrainEvent[GrainCapacity];
    private readonly SKImage[] _sprites = [.. s_colors.Select(createSprite)];
    private readonly SKBitmap _haze = new(new SKImageInfo(HazeWidth, HazeHeight, SKColorType.Bgra8888, SKAlphaType.Opaque));
    private readonly SKPaint _paint = new() { IsAntialias = true };
    private readonly SKPathEffect _dashes = SKPathEffect.CreateDash([3f, 5f], 0f);
    private readonly SKFont _font = new(VisualFonts.Of("modern"), 13f) { Edging = SKFontEdging.Antialias, Subpixel = true };
    private SKBitmap? _bitmap;
    private SKCanvas? _canvas;
    private SKImage? _hazeImage;
    private SKImage? _sky;
    private object? _hazeKey;
    private int _hazeCloud = -1;
    private object? _skyKey;
    private long _grainEnd;
    private double _clock;
    private bool _hasClock;

    /// <summary>Breite des Bilds in Pixeln.</summary>
    public int Width => _bitmap?.Width ?? 0;

    /// <summary>Höhe des Bilds in Pixeln.</summary>
    public int Height => _bitmap?.Height ?? 0;

    /// <summary>Es bewegt sich noch etwas; sonst muss nicht neu gezeichnet werden.</summary>
    public bool IsMoving { get; private set; } = true;

    /// <summary>Die Pixel (BGRA, vormultipliziert), Zeile für Zeile.</summary>
    public ReadOnlySpan<uint> Pixels => _bitmap is null ? [] : MemoryMarshal.Cast<byte, uint>(_bitmap.GetPixelSpan());

    /// <summary>Adresse des ersten Pixels (0 ohne Bild) – gültig bis zum nächsten <see cref="Resize"/>.</summary>
    public nint PixelAddress => _bitmap?.GetPixels() ?? 0;

    /// <summary>Bytes je Bildzeile.</summary>
    public int RowBytes => _bitmap?.RowBytes ?? 0;

    /// <summary>Setzt die Bildgröße.</summary>
    public void Resize(int width, int height)
    {
        width = Math.Clamp(width, 1, 4_096);
        height = Math.Clamp(height, 1, 2_048);
        if (width == Width && height == Height)
        {
            return;
        }

        _canvas?.Dispose();
        _bitmap?.Dispose();
        _bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        _canvas = new SKCanvas(_bitmap);
        IsMoving = true;
    }

    /// <summary>
    /// Übersetzt eine Stelle auf der Bühne (Anteile 0 … 1 von Breite und Höhe) in einen Ort im linken Bild. Rechts davon ist
    /// X größer als 1.
    /// </summary>
    public static (double X, double Y) Locate(double horizontalShare, double verticalShare, double width, double height)
    {
        double scale = scaleOf(width, height);
        double left = (width - (DesignWidth * scale)) / 2.0;
        double top = (height - (DesignHeight * scale)) / 2.0;
        return (((horizontalShare * width) - left) / (PictureWidth * scale), ((verticalShare * height) - top) / (DesignHeight * scale));
    }

    /// <summary>Zeichnet das nächste Bild.</summary>
    /// <param name="sound">Klang (Ort, Umkreis, Ordnung).</param>
    /// <param name="view">Aufnahmen und Auswahl.</param>
    /// <param name="newGrains">Seit dem letzten Bild begonnene Körner.</param>
    /// <param name="renderedFrames">Gerechnete Samples des Instruments.</param>
    /// <param name="outputRate">Abtastrate des Instruments.</param>
    /// <param name="livePeaks">Spitzen des Live-Eingangs, links das Neueste (leer = nicht gebraucht).</param>
    /// <param name="elapsedSeconds">Zeit seit dem letzten Bild.</param>
    public void Draw(NebulaParameters sound, NebulaStageView view, ReadOnlySpan<NebulaGrainEvent> newGrains, long renderedFrames, double outputRate, ReadOnlySpan<float> livePeaks, double elapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(view);
        if (_canvas is null)
        {
            return;
        }

        double rate = Math.Max(1.0, outputRate);
        followClock(renderedFrames, rate, Math.Clamp(elapsedSeconds, 0.0, 0.1));
        foreach (NebulaGrainEvent grain in newGrains)
        {
            _grains[_grainEnd++ % GrainCapacity] = grain;
        }

        float scale = (float)scaleOf(Width, Height);
        SKCanvas canvas = _canvas;
        canvas.ResetMatrix();
        canvas.Clear(s_ground);
        canvas.Translate((Width - (DesignWidth * scale)) / 2f, (Height - (DesignHeight * scale)) / 2f);
        canvas.Scale(scale);
        canvas.Save();
        canvas.ClipRect(new SKRect(0f, 0f, PictureWidth, DesignHeight));
        if (sound.Order == NebulaOrder.Timbre)
        {
            drawSky(canvas, sound, view);
            drawSkyGrains(canvas, rate);
        }
        else
        {
            drawRecording(canvas, sound, view, livePeaks);
            drawRecordingGrains(canvas, view, rate);
        }

        canvas.Restore();
        bool hasRain = drawRain(canvas, view, rate);
        IsMoving = hasRain || !livePeaks.IsEmpty;
        canvas.Flush();
    }

    /// <summary>Gibt das Bild frei.</summary>
    public void Dispose()
    {
        _canvas?.Dispose();
        _bitmap?.Dispose();
        _hazeImage?.Dispose();
        _sky?.Dispose();
        _haze.Dispose();
        foreach (SKImage sprite in _sprites)
        {
            sprite.Dispose();
        }

        _paint.Dispose();
        _dashes.Dispose();
        _font.Dispose();
        _canvas = null;
        _bitmap = null;
    }

    private static double scaleOf(double width, double height) => Math.Max(0.01, Math.Min(width / DesignWidth, height / DesignHeight));

    private static SKColor withAlpha(SKColor color, float alpha) => color.WithAlpha((byte)Math.Clamp(alpha * 255f, 0f, 255f));

    // Sternchen: weißer Kern, farbiger Hof, außen nichts.
    private static SKImage createSprite(SKColor color)
    {
        using SKSurface surface = SKSurface.Create(new SKImageInfo(SpriteSize, SpriteSize, SKColorType.Bgra8888, SKAlphaType.Premul));
        const float Half = SpriteSize / 2f;
        using SKShader shader = SKShader.CreateRadialGradient(new SKPoint(Half, Half), Half, [SKColors.White, color.WithAlpha(178), color.WithAlpha(0)], [0f, 0.22f, 1f], SKShaderTileMode.Clamp);
        using SKPaint paint = new() { Shader = shader };
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.DrawRect(0f, 0f, SpriteSize, SpriteSize, paint);
        return surface.Snapshot();
    }

    // Das Instrument rechnet blockweise voraus: Eine eigene Uhr läuft gleichmäßig und zieht sanft nach.
    private void followClock(long renderedFrames, double rate, double elapsed)
    {
        _clock += elapsed * rate;
        double difference = renderedFrames - _clock;
        if (!_hasClock || Math.Abs(difference) > rate * 0.5)
        {
            _clock = renderedFrames;
            _hasClock = true;
        }
        else
        {
            _clock += difference * 0.08;
        }
    }

    // Nebel der Aufnahme: hell, wo sie laut ist. Nur neu bei einer anderen Aufnahme.
    private void drawHaze(SKCanvas canvas, NebulaRecording? recording, int cloud)
    {
        object key = (object?)recording ?? this;
        if (_hazeImage is null || !ReferenceEquals(key, _hazeKey) || cloud != _hazeCloud)
        {
            (_hazeKey, _hazeCloud) = (key, cloud);
            fillHaze(recording, cloud);
            _hazeImage?.Dispose();
            _hazeImage = SKImage.FromBitmap(_haze);
        }

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = SKColors.White;
        canvas.DrawImage(_hazeImage, new SKRect(0f, 0f, PictureWidth, DesignHeight), new SKSamplingOptions(SKCubicResampler.Mitchell), _paint);
    }

    private void fillHaze(NebulaRecording? recording, int cloud)
    {
        Random random = new(cloud + 9);
        float[] grid = [.. Enumerable.Range(0, NoiseSize).Select(_ => random.NextSingle())];
        IReadOnlyList<NebulaMoment> moments = recording?.Moments ?? [];
        SKColor color = s_colors[cloud];
        Span<uint> pixels = MemoryMarshal.Cast<byte, uint>(_haze.GetPixelSpan());
        for (int column = 0; column < HazeWidth; column++)
        {
            float loud = 0.25f;
            if (moments.Count > 0)
            {
                float place = (float)column / HazeWidth * (moments.Count - 1);
                int moment = (int)place;
                float next = moments[Math.Min(moments.Count - 1, moment + 1)].Loudness;
                loud = moments[moment].Loudness + ((next - moments[moment].Loudness) * (place - moment));
            }

            float wide = 0.13f + MathF.Min(0.5f, MathF.Max(0f, loud) * 0.6f);
            for (int row = 0; row < HazeHeight; row++)
            {
                float distance = (((float)row / HazeHeight) - 0.52f) / wide;
                float noise = (0.5f * noiseAt(grid, column / 26f, row / 15f)) + (0.3f * noiseAt(grid, column / 11f, row / 7f)) + (0.2f * noiseAt(grid, column / 5f, row / 4f));
                float light = MathF.Exp(-distance * distance) * (0.12f + (0.75f * noise * noise)) * 1.05f;
                pixels[(row * HazeWidth) + column] = (uint)new SKColor((byte)(10f + (color.Red * light)), (byte)(11f + (color.Green * light)), (byte)(16f + (color.Blue * light)));
            }
        }
    }

    private static float noiseAt(float[] grid, float horizontal, float vertical)
    {
        int column = (int)horizontal;
        int row = (int)vertical;
        float right = horizontal - column;
        float down = vertical - row;
        right *= right * (3f - (2f * right));
        down *= down * (3f - (2f * down));
        float at(int stepRight, int stepDown) => grid[(((column + stepRight) * 57) + ((row + stepDown) * 131)) % NoiseSize];
        return (((at(0, 0) * (1f - right)) + (at(1, 0) * right)) * (1f - down)) + (((at(0, 1) * (1f - right)) + (at(1, 1) * right)) * down);
    }

    private void drawRecording(SKCanvas canvas, NebulaParameters sound, NebulaStageView view, ReadOnlySpan<float> livePeaks)
    {
        int selected = view.SelectedCloud;
        NebulaCloudSettings cloud = sound.Clouds[selected];
        NebulaRecording? recording = view.Recordings[selected];
        bool isLive = cloud.Source == NebulaSourceKind.Live;
        drawHaze(canvas, recording, selected);
        SKColor color = s_colors[selected];
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1f;
        _paint.Color = new SKColor((byte)((color.Red / 2) + 110), (byte)((color.Green / 2) + 110), (byte)((color.Blue / 2) + 110), 102);
        using (SKPathBuilder lines = new())
        {
            float highest = 0f;
            for (int column = 0; column < LivePoints; column++)
            {
                float peak = 0f;
                if (isLive)
                {
                    peak = column < livePeaks.Length ? MathF.Sqrt(Math.Clamp(livePeaks[column], 0f, 1f)) : 0f;
                }
                else if (recording is not null)
                {
                    IReadOnlyList<float> waveform = recording.Waveform;
                    int begin = column * waveform.Count / LivePoints;
                    int end = Math.Max(begin + 1, (column + 1) * waveform.Count / LivePoints);
                    for (int point = begin; point < end; point++)
                    {
                        peak = MathF.Max(peak, waveform[point]);
                    }
                }

                highest = MathF.Max(highest, peak);
                float half = 2f + (Math.Min(1f, peak) * 122f);
                lines.MoveTo((column * 2f) + 0.5f, Middle - half);
                lines.LineTo((column * 2f) + 0.5f, Middle + half);
            }

            using SKPath shape = lines.Detach();
            canvas.DrawPath(shape, _paint);
            if (isLive && highest < 0.02f)
            {
                drawText(canvas, view.Labels[6], PictureWidth / 2f, Middle - 24f, SKTextAlign.Center);
            }
        }

        // Unbenutzte Teile abgedunkelt.
        float left = (float)cloud.Begin * PictureWidth;
        float right = (float)cloud.End * PictureWidth;
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = withAlpha(s_ground, 0.72f);
        canvas.DrawRect(0f, 0f, left, DesignHeight, _paint);
        canvas.DrawRect(right, 0f, PictureWidth - right, DesignHeight, _paint);

        // Umkreis und Ort.
        float place = left + ((float)cloud.Position * (right - left));
        float wide = (float)cloud.Spray * (right - left) / 2f;
        _paint.Color = SKColors.White.WithAlpha(14);
        canvas.DrawRect(place - wide, 0f, wide * 2f, DesignHeight, _paint);
        _paint.Style = SKPaintStyle.Stroke;
        _paint.Color = SKColors.White.WithAlpha(102);
        _paint.PathEffect = _dashes;
        canvas.DrawLine(place - wide, 0f, place - wide, DesignHeight, _paint);
        canvas.DrawLine(place + wide, 0f, place + wide, DesignHeight, _paint);
        _paint.PathEffect = null;
        _paint.StrokeWidth = 2f;
        _paint.Color = s_accent;
        canvas.DrawLine(place, 0f, place, DesignHeight, _paint);
        _paint.Style = SKPaintStyle.Fill;
        using (SKPathBuilder marker = new())
        {
            marker.MoveTo(place - 9f, 0f);
            marker.LineTo(place + 9f, 0f);
            marker.LineTo(place + 9f, 14f);
            marker.LineTo(place, 24f);
            marker.LineTo(place - 9f, 14f);
            marker.Close();
            using SKPath shape = marker.Detach();
            canvas.DrawPath(shape, _paint);
        }

        drawSeconds(canvas, isLive ? LiveSeconds : recording?.Seconds ?? 0.0, isLive ? view.Labels : null);
    }

    // Zeitmarken unten, höchstens zehn.
    private void drawSeconds(SKCanvas canvas, double seconds, IReadOnlyList<string>? liveLabels)
    {
        double step = 1.0;
        foreach (double candidate in (ReadOnlySpan<double>)[0.1, 0.25, 0.5, 1.0, 2.0, 5.0, 10.0])
        {
            step = candidate;
            if (seconds / step <= 10.0)
            {
                break;
            }
        }

        if (liveLabels is not null)
        {
            drawText(canvas, liveLabels[4], 14f, DesignHeight - 8f, SKTextAlign.Left);
        }

        for (double time = step; time < seconds - (step * 0.3); time += step)
        {
            float place = (float)(time / seconds) * PictureWidth;
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = s_text;
            canvas.DrawRect(place, DesignHeight - 10f, 1f, 10f, _paint);
            string text = liveLabels is null ? time.ToString("0.##", CultureInfo.CurrentCulture) + " s" : string.Format(CultureInfo.CurrentCulture, liveLabels[5], time);
            drawText(canvas, text, place + 5f, DesignHeight - 5f, SKTextAlign.Left);
        }
    }

    private void drawRecordingGrains(SKCanvas canvas, NebulaStageView view, double rate)
    {
        SKColor color = s_colors[view.SelectedCloud];
        _paint.BlendMode = SKBlendMode.Plus;
        for (long index = Math.Max(0, _grainEnd - GrainCapacity); index < _grainEnd; index++)
        {
            NebulaGrainEvent grain = _grains[index % GrainCapacity];
            if (grain.Cloud != view.SelectedCloud || !isShining(grain, rate, out float progress))
            {
                continue;
            }

            float swell = progress < 1f ? MathF.Sin(MathF.PI * progress) : 0f;
            float begin = grain.Place * PictureWidth;
            float end = begin + (grain.Travel * Math.Min(1f, progress) * PictureWidth);
            float vertical = Middle + ((scatterOf(index) - 0.5f) * 210f);
            drawStar(canvas, end, vertical, 5f + (26f * MathF.Sqrt(Math.Min(1f, grain.Seconds))), view.SelectedCloud, (0.1f + swell) * grain.Level * 1.5f);
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1.5f;
            _paint.Color = withAlpha(color, 0.4f * swell * grain.Level);
            canvas.DrawLine(begin, vertical, end, vertical, _paint);
        }

        _paint.BlendMode = SKBlendMode.SrcOver;
    }

    private void drawSky(SKCanvas canvas, NebulaParameters sound, NebulaStageView view)
    {
        if (_sky is null || !ReferenceEquals(_skyKey, view.Map))
        {
            _skyKey = view.Map;
            _sky?.Dispose();
            _sky = createSky(view.Map?.Stars ?? []);
        }

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = SKColors.White;
        canvas.DrawImage(_sky, new SKRect(0f, 0f, PictureWidth, DesignHeight), new SKSamplingOptions(SKFilterMode.Linear), _paint);
        for (int index = 0; index < NebulaParameters.CloudCount; index++)
        {
            NebulaCloudSettings cloud = sound.Clouds[index];
            if (!cloud.IsEnabled)
            {
                continue;
            }

            bool isSelected = index == view.SelectedCloud;
            SKPoint center = new((float)cloud.Position * PictureWidth, (float)cloud.Texture * DesignHeight);
            SKColor color = s_colors[index];
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1f;
            _paint.PathEffect = _dashes;
            _paint.Color = isSelected ? SKColors.White.WithAlpha(130) : withAlpha(color, 0.45f);
            canvas.DrawOval(center, new SKSize((float)Math.Max(0.02, cloud.Spray * 0.5) * PictureWidth, (float)Math.Max(0.04, cloud.Spray * 0.5) * DesignHeight), _paint);
            _paint.PathEffect = null;
            _paint.StrokeWidth = 2f;
            _paint.Color = isSelected ? s_accent : color;
            canvas.DrawCircle(center, 8f, _paint);
            canvas.DrawLine(center.X - 15f, center.Y, center.X - 4f, center.Y, _paint);
            canvas.DrawLine(center.X + 4f, center.Y, center.X + 15f, center.Y, _paint);
            canvas.DrawLine(center.X, center.Y - 15f, center.X, center.Y - 4f, _paint);
            canvas.DrawLine(center.X, center.Y + 4f, center.X, center.Y + 15f, _paint);
        }

        drawText(canvas, view.Labels[0], 14f, DesignHeight - 10f, SKTextAlign.Left);
        drawText(canvas, view.Labels[1], PictureWidth - 14f, DesignHeight - 10f, SKTextAlign.Right);
        drawText(canvas, view.Labels[2], 14f, 22f, SKTextAlign.Left);
        drawText(canvas, view.Labels[3], 14f, DesignHeight - 30f, SKTextAlign.Left);
    }

    // Sternkarte: Hof und Punkt je Stelle. Entsteht einmal je Auswahl von Aufnahmen.
    private SKImage createSky(IReadOnlyList<NebulaStar> stars)
    {
        using SKSurface surface = SKSurface.Create(new SKImageInfo((int)PictureWidth, (int)DesignHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        SKCanvas canvas = surface.Canvas;
        canvas.Clear(s_ground);
        using SKPaint paint = new() { IsAntialias = true, BlendMode = SKBlendMode.Plus, Color = SKColors.White.WithAlpha((byte)Math.Clamp(5_500 / Math.Max(1, stars.Count), 3, 20)) };
        foreach (NebulaStar star in stars)
        {
            canvas.DrawImage(_sprites[star.Cloud], squareAt(star.X * PictureWidth, star.Y * DesignHeight, 64f), new SKSamplingOptions(SKFilterMode.Linear), paint);
        }

        paint.BlendMode = SKBlendMode.SrcOver;
        foreach (NebulaStar star in stars)
        {
            paint.Color = withAlpha(s_colors[star.Cloud], 0.85f);
            canvas.DrawCircle(star.X * PictureWidth, star.Y * DesignHeight, 1f + (2.2f * MathF.Sqrt(Math.Clamp(star.Loudness, 0f, 1f))), paint);
        }

        return surface.Snapshot();
    }

    private void drawSkyGrains(SKCanvas canvas, double rate)
    {
        Span<SKPoint> last = stackalloc SKPoint[NebulaParameters.CloudCount];
        Span<bool> hasLast = stackalloc bool[NebulaParameters.CloudCount];
        _paint.BlendMode = SKBlendMode.Plus;
        for (long index = Math.Max(0, _grainEnd - GrainCapacity); index < _grainEnd; index++)
        {
            NebulaGrainEvent grain = _grains[index % GrainCapacity];

            // Körner aus der Zeitansicht haben keinen Platz auf der Sternkarte.
            if (!isShining(grain, rate, out float progress) || progress >= 1f || (grain.X <= 0f && grain.Y <= 0f))
            {
                continue;
            }

            SKPoint place = new(grain.X * PictureWidth, grain.Y * DesignHeight);
            drawStar(canvas, place.X, place.Y, 10f + (30f * MathF.Sqrt(Math.Min(1f, grain.Seconds))), grain.Cloud, (0.15f + MathF.Sin(MathF.PI * progress)) * grain.Level * 0.75f);
            if (hasLast[grain.Cloud])
            {
                _paint.Style = SKPaintStyle.Stroke;
                _paint.StrokeWidth = 1f;
                _paint.Color = withAlpha(s_colors[grain.Cloud], 0.2f * grain.Level);
                canvas.DrawLine(last[grain.Cloud], place, _paint);
            }

            last[grain.Cloud] = place;
            hasLast[grain.Cloud] = true;
        }

        _paint.BlendMode = SKBlendMode.SrcOver;
    }

    // Kornregen: die letzten zwei Sekunden, rechts ist jetzt. Liefert, ob noch etwas zu sehen ist.
    private bool drawRain(SKCanvas canvas, NebulaStageView view, double rate)
    {
        const float NowText = DesignHeight - 8f;
        float width = RainNow - RainLeft;
        canvas.Save();
        canvas.ClipRect(new SKRect(PictureWidth + 6f, 0f, DesignWidth, DesignHeight));
        for (int note = LowestNote; note <= HighestNote; note += 12)
        {
            float vertical = rainHeight(note);
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1f;
            _paint.Color = SKColors.White.WithAlpha(15);
            canvas.DrawLine(RainLeft, vertical, RainNow, vertical, _paint);
            drawText(canvas, "C" + ((note / 12) - 1).ToString(CultureInfo.InvariantCulture), RainLeft, vertical - 4f, SKTextAlign.Left, 150);
        }

        bool isAnything = false;
        double pixels = width / (RainSeconds * rate);
        _paint.BlendMode = SKBlendMode.Plus;
        for (long index = Math.Max(0, _grainEnd - GrainCapacity); index < _grainEnd; index++)
        {
            NebulaGrainEvent grain = _grains[index % GrainCapacity];
            double age = _clock - grain.Time;
            double length = Math.Max(1.0, grain.Seconds * rate);
            if (age < 0.0)
            {
                isAnything = true;
                continue;
            }

            if (age - length > RainSeconds * rate || age > 4.0 * RainSeconds * rate)
            {
                continue;
            }

            isAnything = true;
            float begin = RainNow - (float)(age * pixels);
            float full = (float)(length * pixels);
            float end = Math.Min(RainNow, begin + full);
            float vertical = rainHeight(Math.Clamp(grain.Note, LowestNote - 3f, HighestNote + 3f)) + ((scatterOf(index) - 0.5f) * 14f);
            float high = 5f + (11f * grain.Level);
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = withAlpha(s_colors[grain.Cloud], 0.07f + (0.13f * grain.Level));
            canvas.Save();
            canvas.ClipRect(new SKRect(Math.Max(RainLeft + 24f, begin - 1f), vertical - high - 1f, end, vertical + 1f));
            using SKPathBuilder arc = new();
            arc.MoveTo(begin, vertical);
            arc.QuadTo(begin + (full * 0.18f), vertical - high, begin + (full * 0.5f), vertical - high);
            arc.QuadTo(begin + (full * 0.82f), vertical - high, begin + full, vertical);
            using SKPath shape = arc.Detach();
            canvas.DrawPath(shape, _paint);
            canvas.Restore();
        }

        _paint.BlendMode = SKBlendMode.SrcOver;
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = SKColors.White.WithAlpha(90);
        canvas.DrawRect(RainNow, 16f, 1.5f, DesignHeight - 48f, _paint);
        drawText(canvas, view.Labels[4], RainNow, NowText, SKTextAlign.Right);
        drawText(canvas, string.Format(CultureInfo.CurrentCulture, view.Labels[5], RainSeconds), RainLeft, NowText, SKTextAlign.Left);
        canvas.Restore();
        return isAnything;
    }

    private static float rainHeight(float note) => DesignHeight - 42f - ((note - LowestNote) / (HighestNote - LowestNote) * (DesignHeight - 66f));

    // Feste Streuung je Korn, damit es in jedem Bild an derselben Stelle steht.
    private static float scatterOf(long index) => (float)(index * 0.618_033_988_7 % 1.0);

    private bool isShining(in NebulaGrainEvent grain, double rate, out float progress)
    {
        double age = (_clock - grain.Time) / rate;
        progress = (float)(age / Math.Max(0.001, grain.Seconds));
        return age >= 0.0 && age < grain.Seconds + AfterglowSeconds;
    }

    private void drawStar(SKCanvas canvas, float horizontal, float vertical, float radius, int cloud, float light)
    {
        if (light < 0.01f)
        {
            return;
        }

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = withAlpha(SKColors.White, light);
        canvas.DrawImage(_sprites[cloud], squareAt(horizontal, vertical, radius), new SKSamplingOptions(SKFilterMode.Linear), _paint);
    }

    private static SKRect squareAt(float horizontal, float vertical, float radius) => new(horizontal - radius, vertical - radius, horizontal + radius, vertical + radius);

    private void drawText(SKCanvas canvas, string text, float horizontal, float vertical, SKTextAlign align, byte alpha = 255)
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = s_text.WithAlpha(alpha);
        canvas.DrawText(text, horizontal, vertical, align, _font, _paint);
    }
}
