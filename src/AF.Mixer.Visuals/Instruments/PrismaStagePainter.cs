using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Instruments.Prisma;
using SkiaSharp;

namespace AF.Mixer.Visuals.Instruments;

/// <summary>Was die Bühne außer dem Klang braucht.</summary>
/// <param name="FirstName">Name von Quelle A.</param>
/// <param name="SecondName">Name von Quelle B.</param>
/// <param name="SpectrumTitle">Überschrift des rechten Bilds.</param>
public sealed record PrismaStageView(string FirstName, string SecondName, string SpectrumTitle);

/// <summary>
/// Zeichnet die Bühne von AF Prisma. Links laufen A und B als Lichtstrahlen in ein Glasprisma, rechts treten die Teiltöne
/// als eigene Strahlen in ihrer Farbe aus; ihr Verlauf der letzten Sekunden wandert nach rechts. Daneben Spektrum und Relief.
/// Zeichnet in ein eigenes Pixelbild ohne WPF.
/// </summary>
public sealed class PrismaStagePainter : IDisposable
{
    /// <summary>Breite der Zeichenfläche in Entwurfseinheiten.</summary>
    public const float DesignWidth = 1_562f;

    /// <summary>Höhe der Zeichenfläche in Entwurfseinheiten.</summary>
    public const float DesignHeight = 372f;

    /// <summary>Breite der Bühne mit dem Prisma.</summary>
    public const float SceneWidth = 1_116f;

    /// <summary>Beginn des Verlaufs; links davon stehen Prisma und Morph.</summary>
    public const float TrailLeft = 300f;

    /// <summary>Oberes Ende des Morph-Wegs.</summary>
    public const float MorphTop = DesignHeight * 0.17f;

    /// <summary>Unteres Ende des Morph-Wegs.</summary>
    public const float MorphBottom = DesignHeight * 0.83f;

    /// <summary>Teiltöne je Stimme, die die Bühne braucht.</summary>
    public const int PartialsPerVoice = 160;

    /// <summary>Stimmen, die die Bühne höchstens zeigt.</summary>
    public const int VoiceLimit = 16;

    private const float SpectrumLeft = SceneWidth + 30f;
    private const float SpectrumRight = DesignWidth - 20f;
    private const float SpectrumTop = 62f;
    private const float SpectrumBottom = DesignHeight - 44f;
    private const float ReliefHeight = 244f;
    private const float PrismCenter = 172f;
    private const float PrismMiddle = DesignHeight * 0.5f;
    private const float PrismExit = 206f;
    private const float TrailSpeed = 200f;
    private const float Visible = 0.045f;
    private const double LowestTrace = 45.0;
    private const double HighestTrace = 13_000.0;
    private const int TrailWidth = (int)(SceneWidth - TrailLeft);
    private const double TrailSeconds = TrailWidth / (double)TrailSpeed;
    private const int HueSteps = 96;
    private const int ColumnCount = (int)(SpectrumRight - SpectrumLeft) + 1;
    private const int RowsPerUnit = 2;
    private const int RowCount = (int)DesignHeight * RowsPerUnit;

    private static readonly SKColor s_ground = new(0x0A, 0x0B, 0x10);
    private static readonly SKColor s_accent = new(0xF0, 0xA5, 0x3A);
    private static readonly SKColor s_text = new(0xC9, 0xC4, 0xBA);
    private static readonly SKColor[] s_sources = [.. PrismaPreview.SourceColors.Select(color => new SKColor(0xFF00_0000u | color))];
    private static readonly SKColor[] s_hues = [.. Enumerable.Range(0, HueSteps).Select(step => SKColor.FromHsl(step * 285f / (HueSteps - 1), 88f, 62f))];

    private readonly Dictionary<long, float[]> _lastHeights = [];
    private readonly float[] _rowShine = new float[RowCount];
    private readonly float[] _rowPitch = new float[RowCount];
    private readonly float[] _columnBar = new float[ColumnCount];
    private readonly float[] _columnPitch = new float[ColumnCount];
    private readonly SKPaint _paint = new() { IsAntialias = true };
    private readonly SKFont _font = new(VisualFonts.Of("modern"), 13f) { Edging = SKFontEdging.Antialias, Subpixel = true };
    private readonly SKFont _titleFont = new(VisualFonts.Of("modern"), 14f) { Edging = SKFontEdging.Antialias, Subpixel = true };
    private readonly SKShader _glass = SKShader.CreateLinearGradient(new SKPoint(PrismCenter - 78f, PrismMiddle - 70f), new SKPoint(PrismCenter + 78f, PrismMiddle + 70f),
        [SKColors.White.WithAlpha(43), new SKColor(180, 200, 255, 13), SKColors.White.WithAlpha(33)], [0f, 0.5f, 1f], SKShaderTileMode.Clamp);

    private SKBitmap _trail = createTrail();
    private SKBitmap _nextTrail = createTrail();
    private SKBitmap? _bitmap;
    private SKCanvas? _canvas;
    private double _advance;
    private double _silentSeconds = TrailSeconds;
    private float _light;

    /// <summary>Breite des Bilds in Pixeln.</summary>
    public int Width => _bitmap?.Width ?? 0;

    /// <summary>Höhe des Bilds in Pixeln.</summary>
    public int Height => _bitmap?.Height ?? 0;

    /// <summary>Es bewegt sich noch etwas; sonst muss nicht neu gezeichnet werden.</summary>
    public bool IsMoving => _silentSeconds < TrailSeconds;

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
    }

    /// <summary>Übersetzt eine Stelle des Steuerelements (Anteile 0 … 1) in Entwurfseinheiten der Bühne.</summary>
    public static (float X, float Y) Locate(double horizontalShare, double verticalShare, double width, double height)
    {
        double scale = scaleOf(width, height);
        return ((float)(((horizontalShare * width) - ((width - (DesignWidth * scale)) / 2.0)) / scale),
            (float)(((verticalShare * height) - ((height - (DesignHeight * scale)) / 2.0)) / scale));
    }

    /// <summary>Morph zu einer Höhe auf der Bühne.</summary>
    public static double MorphAt(float vertical) => Math.Clamp((vertical - MorphTop) / (MorphBottom - MorphTop), 0f, 1f);

    /// <summary>Höhe eines Strahls mit einer Tonhöhe in Oktaven über 1 Hz.</summary>
    public static float HeightOf(double octaves)
        => DesignHeight - 30f - ((float)Math.Clamp((octaves - Math.Log2(LowestTrace)) / Math.Log2(HighestTrace / LowestTrace), 0.0, 1.05) * (DesignHeight - 58f));

    /// <summary>Punkt des gezeichneten Reliefs (Stelle 0 … 1, Höhe 0 … 1); null außerhalb des Bilds.</summary>
    public static (double Place, double Level)? ReliefAt(float horizontal, float vertical)
        => horizontal < SceneWidth + 10f || horizontal > DesignWidth ? null
            : (Math.Clamp((horizontal - SpectrumLeft) / (SpectrumRight - SpectrumLeft), 0f, 1f), Math.Clamp((SpectrumBottom - vertical) / ReliefHeight, 0f, 1f));

    /// <summary>Zeichnet das nächste Bild.</summary>
    /// <param name="sound">Klang (Morph, Relief).</param>
    /// <param name="view">Namen und Überschrift.</param>
    /// <param name="voices">Klingende Stimmen.</param>
    /// <param name="pitches">Tonhöhen der Teiltöne in Oktaven über 1 Hz, je Stimme <see cref="PartialsPerVoice"/>.</param>
    /// <param name="levels">Stärken in derselben Anordnung.</param>
    /// <param name="elapsedSeconds">Zeit seit dem letzten Bild.</param>
    public void Draw(PrismaParameters sound, PrismaStageView view, ReadOnlySpan<PrismaVoiceView> voices, ReadOnlySpan<float> pitches, ReadOnlySpan<float> levels, double elapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(view);
        if (_canvas is not { } canvas)
        {
            return;
        }

        double elapsed = Math.Clamp(elapsedSeconds, 0.0, 0.1);
        _silentSeconds = voices.IsEmpty ? _silentSeconds + elapsed : 0.0;
        moveTrail(voices, pitches, levels, elapsed);
        float scale = (float)scaleOf(Width, Height);
        canvas.ResetMatrix();
        canvas.Clear(s_ground);
        canvas.Translate((Width - (DesignWidth * scale)) / 2f, (Height - (DesignHeight * scale)) / 2f);
        canvas.Scale(scale);
        canvas.Save();
        canvas.ClipRect(new SKRect(0f, 0f, SceneWidth, DesignHeight));
        drawGrid(canvas);
        _paint.BlendMode = SKBlendMode.Plus;
        _paint.Color = SKColors.White;
        canvas.DrawBitmap(_trail, TrailLeft, 0f, new SKSamplingOptions(SKFilterMode.Linear), _paint);
        float loud = drawRays(canvas, voices, pitches, levels);
        _light += (loud - _light) * (float)Math.Min(1.0, elapsed * 8.0);
        float morph = voices.IsEmpty ? (float)Math.Clamp((sound.IsMorphSplit ? sound.MorphColor : sound.Morph) + sound.MorphOffset, 0.0, 1.0) : voices[^1].Morph;
        drawBeams(canvas, morph);
        _paint.BlendMode = SKBlendMode.SrcOver;
        drawPrism(canvas);
        drawMorph(canvas, view, (float)sound.Morph, morph);
        canvas.Restore();
        drawSpectrum(canvas, sound, view, voices, pitches, levels);
        canvas.Flush();
    }

    /// <summary>Gibt das Bild frei.</summary>
    public void Dispose()
    {
        _canvas?.Dispose();
        _bitmap?.Dispose();
        _trail.Dispose();
        _nextTrail.Dispose();
        _glass.Dispose();
        _paint.Dispose();
        _font.Dispose();
        _titleFont.Dispose();
        _canvas = null;
        _bitmap = null;
    }

    /// <summary>Farbe einer Tonhöhe: tief rot, hoch violett.</summary>
    internal static SKColor ColorOf(double octaves) => s_hues[(int)(Math.Clamp((octaves - Math.Log2(LowestTrace)) / Math.Log2(9_000.0 / LowestTrace), 0.0, 1.0) * (HueSteps - 1))];

    private static double scaleOf(double width, double height) => Math.Max(0.01, Math.Min(width / DesignWidth, height / DesignHeight));

    private static SKBitmap createTrail()
    {
        SKBitmap trail = new(new SKImageInfo(TrailWidth, (int)DesignHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        trail.Erase(SKColors.Transparent);
        return trail;
    }

    private static SKColor withAlpha(SKColor color, float alpha) => color.WithAlpha((byte)Math.Clamp(alpha * 255f, 0f, 255f));

    // Leuchtkraft eines Teiltons: gestaucht, damit auch leise Strahlen zu sehen sind.
    private static float shineOf(float level, float voiceLevel) => MathF.Pow(level * voiceLevel * 2.6f, 0.55f);

    // Schiebt den Verlauf weiter und zeichnet das neue Stück am linken Rand.
    private void moveTrail(ReadOnlySpan<PrismaVoiceView> voices, ReadOnlySpan<float> pitches, ReadOnlySpan<float> levels, double elapsed)
    {
        _advance += elapsed * TrailSpeed;
        int step = (int)_advance;
        if (step == 0)
        {
            return;
        }

        _advance -= step;
        using SKCanvas canvas = new(_nextTrail);
        canvas.Clear(SKColors.Transparent);
        _paint.BlendMode = SKBlendMode.Src;
        _paint.Color = SKColors.White;
        canvas.DrawBitmap(_trail, step, 0f, new SKSamplingOptions(SKFilterMode.Nearest), _paint);
        _paint.BlendMode = SKBlendMode.Plus;
        _paint.Style = SKPaintStyle.Stroke;
        for (int voice = 0; voice < voices.Length; voice++)
        {
            PrismaVoiceView shown = voices[voice];
            if (!_lastHeights.TryGetValue(shown.Identity, out float[]? last))
            {
                if (_lastHeights.Count > 64)
                {
                    _lastHeights.Clear();
                }

                last = new float[PartialsPerVoice];
                Array.Fill(last, -1f);
                _lastHeights[shown.Identity] = last;
            }

            int start = voice * PartialsPerVoice;
            for (int partial = 0; partial < Math.Min(shown.PartialCount, PartialsPerVoice); partial++)
            {
                float shine = shineOf(levels[start + partial], shown.Level);
                float height = HeightOf(pitches[start + partial]);
                if (shine > Visible)
                {
                    float from = last[partial] < 0f || Math.Abs(last[partial] - height) > 20f ? height : last[partial];
                    if (Math.Abs(from - height) < 0.6f)
                    {
                        gather(height, shine, pitches[start + partial]);
                        last[partial] = height;
                        continue;
                    }

                    SKColor color = ColorOf(pitches[start + partial]);
                    _paint.Color = withAlpha(color, Math.Min(0.95f, shine * 1.1f));
                    _paint.StrokeWidth = 0.7f + (shine * 1.9f);
                    canvas.DrawLine(step, from, 0f, height, _paint);
                }

                last[partial] = shine > Visible ? height : -1f;
            }
        }

        _paint.Style = SKPaintStyle.Fill;
        for (int row = 0; row < RowCount; row++)
        {
            if (_rowShine[row] is > 0f and float energy)
            {
                float shine = Math.Min(1.3f, MathF.Sqrt(energy));
                float middle = (row + 0.5f) / RowsPerUnit;
                float half = 0.35f + (shine * 0.95f);
                SKColor color = ColorOf(_rowPitch[row]);
                _paint.Color = withAlpha(color, Math.Min(0.95f, shine * 1.1f));
                canvas.DrawRect(0f, middle - half, step, 2f * half, _paint);
                if (shine > 0.25f)
                {
                    _paint.Color = withAlpha(color, shine * 0.15f);
                    canvas.DrawRect(0f, middle - 3.5f, step, 7f, _paint);
                }

                _rowShine[row] = 0f;
            }
        }

        canvas.Flush();
        _paint.BlendMode = SKBlendMode.SrcOver;
        (_trail, _nextTrail) = (_nextTrail, _trail);
    }

    // Teiltöne auf derselben Zeile werden ein Strahl: gleiches Bild, viel weniger zu zeichnen.
    private void gather(float height, float shine, float pitch)
    {
        int row = Math.Clamp((int)(height * RowsPerUnit), 0, RowCount - 1);
        _rowShine[row] += shine * shine;
        _rowPitch[row] = pitch;
    }

    private void drawGrid(SKCanvas canvas)
    {
        _paint.BlendMode = SKBlendMode.SrcOver;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1f;
        for (int octave = 1; octave <= 8; octave++)
        {
            float vertical = MathF.Round(HeightOf(Math.Log2(27.5) + octave)) + 0.5f;
            _paint.Color = SKColors.White.WithAlpha(13);
            _paint.Style = SKPaintStyle.Stroke;
            canvas.DrawLine(TrailLeft, vertical, SceneWidth, vertical, _paint);
            drawText(canvas, "A" + (char)('0' + octave), SceneWidth - 10f, vertical - 4f, SKTextAlign.Right, s_text.WithAlpha(140), _font);
        }
    }

    // Strahlen vom Prisma zum Verlauf; liefert die Lautstärke des Bilds.
    private float drawRays(SKCanvas canvas, ReadOnlySpan<PrismaVoiceView> voices, ReadOnlySpan<float> pitches, ReadOnlySpan<float> levels)
    {
        float loud = 0f;
        for (int voice = 0; voice < voices.Length; voice++)
        {
            int start = voice * PartialsPerVoice;
            for (int partial = 0; partial < Math.Min(voices[voice].PartialCount, PartialsPerVoice); partial++)
            {
                float shine = shineOf(levels[start + partial], voices[voice].Level);
                if (shine > Visible)
                {
                    loud += shine * 0.05f;
                    gather(HeightOf(pitches[start + partial]), shine, pitches[start + partial]);
                }
            }
        }

        _paint.Style = SKPaintStyle.Stroke;
        for (int row = 0; row < RowCount; row++)
        {
            if (_rowShine[row] is not (> 0f and float energy))
            {
                continue;
            }

            float shine = Math.Min(1.3f, MathF.Sqrt(energy));
            float pitch = _rowPitch[row];
            float height = (row + 0.5f) / RowsPerUnit;
            float share = (float)Math.Clamp((pitch - Math.Log2(LowestTrace)) / Math.Log2(9_000.0 / LowestTrace), 0.0, 1.0);
            float from = PrismMiddle + 40f - (share * 74f);
            float exit = PrismExit + ((from - PrismMiddle) * 0.42f) - 4f;
            using SKPathBuilder ray = new();
            ray.MoveTo(exit, from);
            ray.CubicTo(exit + 34f, from + ((height - from) * 0.42f), TrailLeft - 34f, height, TrailLeft, height);
            using SKPath path = ray.Detach();
            SKColor color = ColorOf(pitch);
            _paint.Color = withAlpha(color, Math.Min(1f, shine * 0.85f));
            _paint.StrokeWidth = 0.8f + (shine * 1.8f);
            canvas.DrawPath(path, _paint);
            if (shine > 0.25f)
            {
                _paint.Color = withAlpha(color, shine * 0.12f);
                _paint.StrokeWidth = 7f;
                canvas.DrawPath(path, _paint);
            }

            _rowShine[row] = 0f;
        }

        return Math.Clamp(loud, 0f, 1f);
    }

    // Die beiden einfallenden Strahlen, so breit wie ihr Anteil am Klang.
    private void drawBeams(SKCanvas canvas, float morph)
    {
        _paint.Style = SKPaintStyle.Fill;
        for (int source = 0; source < 2; source++)
        {
            float share = source == 0 ? 1f - morph : morph;
            float wide = 3f + (15f * share);
            float outer = source == 0 ? 92f : DesignHeight - 92f;
            float inner = PrismMiddle + (source == 0 ? -20f : 20f);
            float edge = PrismCenter - 42f + (source == 0 ? 12f : -12f);
            foreach ((float factor, float strength) in (ReadOnlySpan<(float, float)>)[(2.6f, 0.08f), (1.5f, 0.18f), (0.7f, 0.6f)])
            {
                float alpha = strength * (0.25f + (0.75f * share)) * (0.35f + (0.65f * _light));
                float far = wide * factor * 0.8f;
                float near = wide * factor * 0.45f;
                fill(canvas, withAlpha(s_sources[source], alpha), [new(0f, outer - far), new(edge, inner - near), new(edge, inner + near), new(0f, outer + far)]);
                fill(canvas, withAlpha(s_sources[source], alpha * 0.35f), [new(edge, inner - near), new(PrismExit, PrismMiddle + 38f), new(PrismExit - 14f, PrismMiddle - 34f), new(edge, inner + near)]);
            }
        }
    }

    private void fill(SKCanvas canvas, SKColor color, ReadOnlySpan<SKPoint> points)
    {
        using SKPathBuilder builder = new();
        builder.MoveTo(points[0]);
        foreach (SKPoint point in points[1..])
        {
            builder.LineTo(point);
        }

        builder.Close();
        using SKPath path = builder.Detach();
        _paint.Color = color;
        canvas.DrawPath(path, _paint);
    }

    private void drawPrism(SKCanvas canvas)
    {
        using SKPathBuilder builder = new();
        builder.MoveTo(PrismCenter - 6f, PrismMiddle - 82f);
        builder.LineTo(PrismCenter + 74f, PrismMiddle + 66f);
        builder.LineTo(PrismCenter - 86f, PrismMiddle + 66f);
        builder.Close();
        using SKPath body = builder.Detach();
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = SKColors.White;
        _paint.Shader = _glass;
        canvas.DrawPath(body, _paint);
        _paint.Shader = null;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1.5f;
        _paint.StrokeJoin = SKStrokeJoin.Round;
        _paint.Color = new SKColor(232, 238, 255, 153);
        canvas.DrawPath(body, _paint);
        _paint.Color = SKColors.White.WithAlpha(51);
        canvas.DrawLine(PrismCenter - 6f, PrismMiddle - 70f, PrismCenter + 62f, PrismMiddle + 58f, _paint);
    }

    // Weg des Morphs: gefüllter Punkt = eingestellt, Ring = wie es gerade klingt.
    private void drawMorph(SKCanvas canvas, PrismaStageView view, float morph, float sounding)
    {
        const float Left = 26f;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 2f;
        _paint.Color = SKColors.White.WithAlpha(56);
        canvas.DrawLine(Left, MorphTop, Left, MorphBottom, _paint);
        _paint.Color = s_accent;
        canvas.DrawCircle(Left, MorphTop + ((MorphBottom - MorphTop) * sounding), 10f, _paint);
        _paint.Style = SKPaintStyle.Fill;
        canvas.DrawCircle(Left, MorphTop + ((MorphBottom - MorphTop) * morph), 7f, _paint);
        drawText(canvas, "A · " + view.FirstName, 16f, 34f, SKTextAlign.Left, s_sources[0], _titleFont);
        drawText(canvas, "B · " + view.SecondName, 16f, DesignHeight - 22f, SKTextAlign.Left, s_sources[1], _titleFont);
    }

    private void drawSpectrum(SKCanvas canvas, PrismaParameters sound, PrismaStageView view, ReadOnlySpan<PrismaVoiceView> voices, ReadOnlySpan<float> pitches, ReadOnlySpan<float> levels)
    {
        double lowest = Math.Log2(PrismaPreview.LowestHertz);
        double range = Math.Log2(PrismaPreview.HighestHertz) - lowest;
        float place(double octaves) => SpectrumLeft + ((float)((octaves - lowest) / range) * (SpectrumRight - SpectrumLeft));
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1f;
        _paint.Color = SKColors.White.WithAlpha(30);
        canvas.DrawLine(SceneWidth + 6f, 0f, SceneWidth + 6f, DesignHeight, _paint);
        foreach ((double hertz, string name) in (ReadOnlySpan<(double, string)>)[(100.0, "100 Hz"), (300.0, "300 Hz"), (1_000.0, "1 kHz"), (3_000.0, "3 kHz"), (10_000.0, "10 kHz")])
        {
            float line = place(Math.Log2(hertz));
            _paint.Style = SKPaintStyle.Stroke;
            _paint.Color = SKColors.White.WithAlpha(15);
            canvas.DrawLine(line, SpectrumTop, line, SpectrumBottom, _paint);
            drawText(canvas, name, line, SpectrumBottom + 20f, SKTextAlign.Center, s_text.WithAlpha(200), _font);
        }

        drawText(canvas, view.SpectrumTitle, SceneWidth + 22f, 30f, SKTextAlign.Left, new SKColor(0xF1, 0xEE, 0xE8), _titleFont);
        _paint.BlendMode = SKBlendMode.Plus;
        _paint.Style = SKPaintStyle.Fill;
        for (int voice = 0; voice < voices.Length; voice++)
        {
            int start = voice * PartialsPerVoice;
            for (int partial = 0; partial < Math.Min(voices[voice].PartialCount, PartialsPerVoice); partial++)
            {
                float pitch = pitches[start + partial];
                float bar = (1f + (6.02f * MathF.Log2((levels[start + partial] * voices[voice].Level * 2f) + 1e-6f) / (float)PrismaPreview.ReliefRange)) * ReliefHeight;
                float left = place(pitch);
                if (bar < 2f || left < SpectrumLeft || left > SpectrumRight)
                {
                    continue;
                }

                // Mehrere Töne auf derselben Stelle: Der stärkste zählt.
                int column = (int)(left - SpectrumLeft);
                if (bar > _columnBar[column])
                {
                    (_columnBar[column], _columnPitch[column]) = (Math.Min(bar, SpectrumBottom - SpectrumTop), pitch);
                }
            }
        }

        for (int column = 0; column < ColumnCount; column++)
        {
            float bar = _columnBar[column];
            if (bar > 0f)
            {
                float left = SpectrumLeft + column + 0.5f;
                SKColor color = ColorOf(_columnPitch[column]);
                _paint.Color = color.WithAlpha(200);
                canvas.DrawRect(left - 1.2f, SpectrumBottom - bar, 2.4f, bar, _paint);
                _paint.Color = color.WithAlpha(34);
                canvas.DrawRect(left - 4f, SpectrumBottom - bar - 2f, 8f, bar + 2f, _paint);
                _columnBar[column] = 0f;
            }
        }

        _paint.BlendMode = SKBlendMode.SrcOver;
        double shift = voices.IsEmpty ? sound.BrightnessOffset * 4.0 : voices[^1].ReliefOctaves;
        using SKPathBuilder curve = new();
        const int Points = 200;
        for (int point = 0; point <= Points; point++)
        {
            double octaves = lowest + (range * point / Points);
            float height = (1f + (float)(PrismaPreview.ReliefDecibels(sound, Math.Pow(2.0, octaves), shift) / PrismaPreview.ReliefRange)) * ReliefHeight;
            SKPoint at = new(place(octaves), SpectrumBottom - Math.Clamp(height, 0f, SpectrumBottom - SpectrumTop + 8f));
            if (point == 0)
            {
                curve.MoveTo(at);
            }
            else
            {
                curve.LineTo(at);
            }
        }

        using SKPath outline = curve.Snapshot();
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 2f;
        _paint.Color = s_accent;
        canvas.DrawPath(outline, _paint);
        curve.LineTo(SpectrumRight, SpectrumBottom);
        curve.LineTo(SpectrumLeft, SpectrumBottom);
        curve.Close();
        using SKPath area = curve.Detach();
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = s_accent.WithAlpha(18);
        canvas.DrawPath(area, _paint);
    }

    private void drawText(SKCanvas canvas, string text, float horizontal, float vertical, SKTextAlign align, SKColor color, SKFont font)
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = color;
        canvas.DrawText(text, horizontal, vertical, align, font, _paint);
    }
}
