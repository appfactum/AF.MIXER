using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Instruments.Vectors;
using SkiaSharp;

namespace AF.Mixer.Visuals.Instruments;

/// <summary>Was der Editor auf der Karte zusätzlich zeigt.</summary>
/// <param name="SelectedSource">Gewählte Quelle mit Reichweite, sonst −1.</param>
/// <param name="ShowsPoints">Punkte des Wegs zeigen (Karte „Weg“ gewählt).</param>
/// <param name="Draft">Weg, der gerade gezeichnet wird; null = keiner.</param>
/// <param name="Names">Namen der acht Quellen.</param>
public sealed record VectorStageView(int SelectedSource, bool ShowsPoints, IReadOnlyList<VectorPoint>? Draft, IReadOnlyList<string> Names);

/// <summary>
/// Zeichnet die Bühne von AF Vector: links die Karte mit den Quellen in ihren Farben, dem Weg und allen klingenden Noten,
/// die mit einem Schweif darüberwandern; rechts die Obertöne der letzten Note als Landschaft, vorn der Klang von jetzt.
/// Zeichnet in ein eigenes Pixelbild ohne WPF.
/// </summary>
public sealed class VectorStagePainter : IDisposable
{
    /// <summary>Breite der Zeichenfläche in Entwurfseinheiten.</summary>
    public const float DesignWidth = 1_562f;

    /// <summary>Höhe der Zeichenfläche in Entwurfseinheiten.</summary>
    public const float DesignHeight = 372f;

    /// <summary>Breite der Karte in Entwurfseinheiten.</summary>
    public const float MapWidth = 1_116f;

    private const float LandLeft = MapWidth + 8f;
    private const int FieldWidth = 186;
    private const int FieldHeight = 62;
    private const int RingPoints = 96;
    private const int TrailLength = 24;
    private const int Ridges = 26;
    private const double RidgeSeconds = 0.09;
    private const double TrailSeconds = 0.035;
    private const float QuietLevel = 0.004f;

    private static readonly SKColor s_ground = new(0x0A, 0x0B, 0x10);
    private static readonly SKColor s_text = new(0xF1, 0xEE, 0xE8);
    private static readonly SKColor[] s_colors = [.. VectorPreview.SourceColors.Select(color => new SKColor(0xFF00_0000u | color))];

    private readonly SKBitmap _field = new(new SKImageInfo(FieldWidth, FieldHeight, SKColorType.Bgra8888, SKAlphaType.Opaque));
    private readonly float[][] _rings = [.. Enumerable.Range(0, VectorParameters.SourceCount).Select(_ => new float[RingPoints])];
    private readonly (string Table, object? Custom, VectorSourceKind Kind, double Position)[] _ringKeys = new (string, object?, VectorSourceKind, double)[VectorParameters.SourceCount];
    private readonly float[] _weights = new float[VectorParameters.SourceCount];
    private readonly float[] _shares = new float[VectorParameters.SourceCount];
    private readonly Trail[] _trails = [.. Enumerable.Range(0, VectorSynthesizer.MaximumVoices).Select(_ => new Trail())];
    private readonly Ridge[] _ridges = [.. Enumerable.Range(0, Ridges).Select(_ => new Ridge())];
    private readonly SKPaint _paint = new() { IsAntialias = true };
    private readonly SKPathEffect _dots = SKPathEffect.CreateDash([2f, 6f], 0f);
    private readonly SKPathEffect _dashes = SKPathEffect.CreateDash([3f, 5f], 0f);
    private readonly SKFont _font = new(VisualFonts.Of("modern"), 13f) { Edging = SKFontEdging.Antialias, Subpixel = true };
    private SKBitmap? _bitmap;
    private SKCanvas? _canvas;
    private int _fieldKey;
    private int _newestRidge;
    private int _ridgeCount;
    private double _ridgeClock;
    private double _trailClock;
    private double _seconds;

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
    /// Übersetzt eine Stelle auf der Bühne (Anteile 0 … 1 von Breite und Höhe) in einen Ort auf der Karte. Rechts der Karte
    /// ist X größer als 1.
    /// </summary>
    public static VectorPoint Locate(double horizontalShare, double verticalShare, double width, double height)
    {
        double scale = scaleOf(width, height);
        double left = (width - (DesignWidth * scale)) / 2.0;
        double top = (height - (DesignHeight * scale)) / 2.0;
        return new VectorPoint(((horizontalShare * width) - left) / (MapWidth * scale), ((verticalShare * height) - top) / (DesignHeight * scale));
    }

    /// <summary>Zeichnet das nächste Bild.</summary>
    /// <param name="sound">Klang (Quellen, Weg, Schärfe).</param>
    /// <param name="travellers">Klingende Noten.</param>
    /// <param name="weights">Anteile der Quellen an der letzten Note.</param>
    /// <param name="harmonics">Obertöne der letzten Note.</param>
    /// <param name="view">Zusätze des Editors.</param>
    /// <param name="elapsedSeconds">Zeit seit dem letzten Bild.</param>
    public void Draw(VectorParameters sound, ReadOnlySpan<VectorTraveller> travellers, ReadOnlySpan<float> weights, ReadOnlySpan<float> harmonics, VectorStageView view, double elapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(view);
        if (_canvas is null)
        {
            return;
        }

        double elapsed = Math.Clamp(elapsedSeconds, 0.0, 0.1);
        bool isSounding = followTravellers(sound, travellers, elapsed);
        followHarmonics(weights, harmonics, isSounding, elapsed);
        IsMoving = isSounding || _trails.Any(trail => trail.Level > QuietLevel) || _shares.Any(share => share > 0.01f);
        if (IsMoving)
        {
            _seconds += elapsed;
        }

        float scale = (float)scaleOf(Width, Height);
        SKCanvas canvas = _canvas;
        canvas.ResetMatrix();
        canvas.Clear(s_ground);
        canvas.Translate((Width - (DesignWidth * scale)) / 2f, (Height - (DesignHeight * scale)) / 2f);
        canvas.Scale(scale);
        canvas.Save();
        canvas.ClipRect(new SKRect(0f, 0f, MapWidth, DesignHeight));
        drawField(canvas, sound);
        drawPath(canvas, sound, view);
        drawSources(canvas, sound, view);
        drawTravellers(canvas);
        canvas.Restore();
        drawHarmonics(canvas);
        canvas.Flush();
    }

    /// <summary>Gibt das Bild frei.</summary>
    public void Dispose()
    {
        _canvas?.Dispose();
        _bitmap?.Dispose();
        _field.Dispose();
        _paint.Dispose();
        _dots.Dispose();
        _dashes.Dispose();
        _font.Dispose();
        _canvas = null;
        _bitmap = null;
    }

    private static double scaleOf(double width, double height) => Math.Max(0.01, Math.Min(width / DesignWidth, height / DesignHeight));

    private static SKColor withAlpha(SKColor color, float alpha) => color.WithAlpha((byte)Math.Clamp(alpha * 255f, 0f, 255f));

    private static SKPoint onMap(double x, double y) => new((float)x * MapWidth, (float)y * DesignHeight);

    // Mischfarbe nach Anteilen.
    private static SKColor blend(ReadOnlySpan<float> weights, float share = 1f, float lift = 0f)
    {
        float red = 0f;
        float green = 0f;
        float blue = 0f;
        for (int index = 0; index < weights.Length; index++)
        {
            red += weights[index] * s_colors[index].Red;
            green += weights[index] * s_colors[index].Green;
            blue += weights[index] * s_colors[index].Blue;
        }

        return new SKColor((byte)Math.Clamp((red * share) + lift, 0f, 255f), (byte)Math.Clamp((green * share) + lift, 0f, 255f), (byte)Math.Clamp((blue * share) + lift, 0f, 255f));
    }

    private bool followTravellers(VectorParameters sound, ReadOnlySpan<VectorTraveller> travellers, double elapsed)
    {
        _trailClock += elapsed;
        int steps = Math.Min(3, (int)(_trailClock / TrailSeconds));
        _trailClock = steps >= 3 ? 0.0 : _trailClock - (steps * TrailSeconds);
        foreach (Trail trail in _trails)
        {
            trail.IsAlive = false;
        }

        bool isSounding = false;
        foreach (VectorTraveller traveller in travellers)
        {
            Trail? trail = null;
            foreach (Trail candidate in _trails)
            {
                if (candidate.Identity == traveller.Identity)
                {
                    trail = candidate;
                    break;
                }

                if (!candidate.IsAlive && (trail is null || candidate.Level < trail.Level))
                {
                    trail = candidate;
                }
            }

            if (trail is null)
            {
                continue;
            }

            if (trail.Identity != traveller.Identity)
            {
                trail.Restart(traveller);
            }

            trail.Move(traveller, steps);
            VectorMap.Weights(sound.Sources, traveller.X, traveller.Y, sound.Sharpness, _weights);
            trail.Color = blend(_weights, 0.6f, 100f);
            isSounding |= traveller.Level > QuietLevel;
        }

        foreach (Trail trail in _trails)
        {
            if (!trail.IsAlive)
            {
                trail.Level *= 0.7f;
            }
        }

        return isSounding;
    }

    private void followHarmonics(ReadOnlySpan<float> weights, ReadOnlySpan<float> harmonics, bool isSounding, double elapsed)
    {
        for (int index = 0; index < _shares.Length; index++)
        {
            float target = isSounding && index < weights.Length ? weights[index] : 0f;
            _shares[index] += (target - _shares[index]) * 0.3f;
        }

        _ridgeClock += elapsed;
        if (!isSounding || (_ridgeClock < RidgeSeconds && _ridgeCount > 0))
        {
            return;
        }

        _ridgeClock = 0.0;
        _newestRidge = (_newestRidge + Ridges - 1) % Ridges;
        _ridgeCount = Math.Min(Ridges, _ridgeCount + 1);
        Ridge ridge = _ridges[_newestRidge];
        ridge.Color = blend(weights[..Math.Min(weights.Length, s_colors.Length)], 1f, 12f);
        for (int harmonic = 0; harmonic < ridge.Levels.Length; harmonic++)
        {
            float level = harmonic < harmonics.Length ? harmonics[harmonic] : 0f;
            ridge.Levels[harmonic] = float.IsFinite(level) ? MathF.Pow(Math.Clamp(level, 0f, 1f), 0.7f) : 0f;
        }
    }

    // Farbnebel: jeder Punkt in der Mischfarbe der Quellen, die dort klingen. Nur neu, wenn sich die Karte ändert.
    private void drawField(SKCanvas canvas, VectorParameters sound)
    {
        HashCode hash = default;
        hash.Add(sound.Sharpness);
        foreach (VectorSourceSettings source in sound.Sources)
        {
            hash.Add(source.IsEnabled);
            hash.Add(source.X);
            hash.Add(source.Y);
            hash.Add(source.Reach);
        }

        int key = hash.ToHashCode() | 1;
        if (key != _fieldKey)
        {
            _fieldKey = key;
            Span<uint> pixels = MemoryMarshal.Cast<byte, uint>(_field.GetPixelSpan());
            for (int row = 0; row < FieldHeight; row++)
            {
                for (int column = 0; column < FieldWidth; column++)
                {
                    VectorMap.Weights(sound.Sources, (column + 0.5) / FieldWidth, (row + 0.5) / FieldHeight, sound.Sharpness, _weights);
                    float nearest = 0f;
                    foreach (float weight in _weights)
                    {
                        nearest = MathF.Max(nearest, weight);
                    }

                    pixels[(row * FieldWidth) + column] = (uint)blend(_weights, 0.1f + (0.3f * nearest * nearest), 11f);
                }
            }
        }

        _paint.Color = SKColors.White;
        _paint.Style = SKPaintStyle.Fill;
        using (SKImage image = SKImage.FromPixels(_field.PeekPixels()))
        {
            canvas.DrawImage(image, new SKRect(0f, 0f, MapWidth, DesignHeight), new SKSamplingOptions(SKCubicResampler.Mitchell), _paint);
        }

        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1f;
        _paint.Color = SKColors.White.WithAlpha(11);
        for (int column = 1; column < 12; column++)
        {
            canvas.DrawLine(column * MapWidth / 12f, 0f, column * MapWidth / 12f, DesignHeight, _paint);
        }

        for (int row = 1; row < 4; row++)
        {
            canvas.DrawLine(0f, row * DesignHeight / 4f, MapWidth, row * DesignHeight / 4f, _paint);
        }
    }

    private void drawPath(SKCanvas canvas, VectorParameters sound, VectorStageView view)
    {
        VectorPathSettings path = sound.Path;
        VectorPoint[] points = VectorMap.PointsOf(path);
        VectorPoint place(VectorPoint point) => new(Math.Clamp(sound.CenterX + ((point.X - 0.5) * sound.Depth), 0.0, 1.0), Math.Clamp(sound.CenterY + ((point.Y - 0.5) * sound.Depth), 0.0, 1.0));
        using SKPathBuilder line = new();
        bool isDraft = view.Draft is { Count: > 0 };
        if (isDraft)
        {
            for (int index = 0; index < view.Draft!.Count; index++)
            {
                SKPoint point = onMap(view.Draft[index].X, view.Draft[index].Y);
                if (index == 0)
                {
                    line.MoveTo(point);
                }
                else
                {
                    line.LineTo(point);
                }
            }
        }
        else if (points.Length > 1)
        {
            const int Steps = 260;
            int segments = VectorMap.SegmentCount(points.Length, path.End);
            for (int index = 0; index <= Steps; index++)
            {
                VectorPoint along = place(VectorMap.Along(points, segments * Math.Min(0.9999, (double)index / Steps), path.End, 0, path.Smoothness));
                SKPoint point = onMap(along.X, along.Y);
                if (index == 0)
                {
                    line.MoveTo(point);
                }
                else
                {
                    line.LineTo(point);
                }
            }
        }

        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeCap = SKStrokeCap.Round;
        _paint.StrokeJoin = SKStrokeJoin.Round;
        _paint.StrokeWidth = 2f;
        _paint.PathEffect = isDraft ? null : _dots;
        _paint.Color = SKColors.White.WithAlpha(128);
        using (SKPath shape = line.Detach())
        {
            canvas.DrawPath(shape, _paint);
        }

        _paint.PathEffect = null;
        _paint.Style = SKPaintStyle.Fill;
        if ((view.ShowsPoints && !isDraft) || points.Length == 1)
        {
            for (int index = 0; index < points.Length; index++)
            {
                VectorPoint shown = place(points[index]);
                SKPoint center = onMap(shown.X, shown.Y);
                _paint.Color = index == 0 ? s_colors[0] : s_text;
                float size = path.Shape == VectorPathShape.Custom ? 5f : 3.5f;
                canvas.DrawRect(center.X - size, center.Y - size, size * 2f, size * 2f, _paint);
            }
        }
    }

    private void drawSources(SKCanvas canvas, VectorParameters sound, VectorStageView view)
    {
        for (int index = 0; index < sound.Sources.Length; index++)
        {
            VectorSourceSettings source = sound.Sources[index];
            if (!source.IsEnabled)
            {
                continue;
            }

            refreshRing(index, source);
            bool isSelected = index == view.SelectedSource;
            float share = Math.Min(1f, _shares[index] * 1.3f);
            SKColor color = s_colors[index];
            SKPoint center = onMap(source.X, source.Y);
            float glow = 34f + (40f * share);
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = SKColors.White;
            using (SKShader shader = SKShader.CreateRadialGradient(center, glow, [withAlpha(color, 0.35f + (0.45f * share)), withAlpha(color, 0f)], SKShaderTileMode.Clamp))
            {
                _paint.Shader = shader;
                canvas.DrawCircle(center, glow, _paint);
                _paint.Shader = null;
            }

            _paint.Color = withAlpha(s_ground, 0.82f);
            canvas.DrawCircle(center, 15f, _paint);
            _paint.Style = SKPaintStyle.Stroke;
            if (isSelected)
            {
                _paint.StrokeWidth = 1f;
                _paint.Color = withAlpha(color, 0.45f);
                _paint.PathEffect = _dashes;
                canvas.DrawCircle(center, 34f + (90f * (float)source.Reach), _paint);
                _paint.PathEffect = null;
            }

            using SKPathBuilder ring = new();
            float turn = (float)(_seconds * 0.15);
            for (int point = 0; point < RingPoints; point++)
            {
                (float sine, float cosine) = MathF.SinCos((point * MathF.Tau / RingPoints) + turn);
                float radius = 19f + (_rings[index][point] * (3f + (5f * share)));
                SKPoint at = new(center.X + (radius * cosine), center.Y + (radius * sine));
                if (point == 0)
                {
                    ring.MoveTo(at);
                }
                else
                {
                    ring.LineTo(at);
                }
            }

            ring.Close();
            _paint.Color = color;
            _paint.StrokeWidth = isSelected ? 3f : 2f;
            using (SKPath shape = ring.Detach())
            {
                canvas.DrawPath(shape, _paint);
            }

            if (index < view.Names.Count)
            {
                float baseline = center.Y > DesignHeight - 62f ? center.Y - 34f : center.Y + 44f;
                float middle = Math.Clamp(center.X, 60f, MapWidth - 60f);
                _paint.StrokeWidth = 4f;
                _paint.Color = withAlpha(s_ground, 0.75f);
                canvas.DrawText(view.Names[index], middle, baseline, SKTextAlign.Center, _font, _paint);
                _paint.Style = SKPaintStyle.Fill;
                _paint.Color = s_text;
                canvas.DrawText(view.Names[index], middle, baseline, SKTextAlign.Center, _font, _paint);
            }
        }
    }

    private void refreshRing(int index, VectorSourceSettings source)
    {
        (string, object?, VectorSourceKind, double) key = (source.Kind == VectorSourceKind.Recording ? source.FilePath : source.TableIdentifier, source.CustomTable?.Identifier, source.Kind, Math.Round(source.Position, 2));
        if (_ringKeys[index] != key)
        {
            _ringKeys[index] = key;
            VectorPreview.WaveOf(source, _rings[index]);
        }
    }

    private void drawTravellers(SKCanvas canvas)
    {
        foreach (Trail trail in _trails)
        {
            if (trail.Level <= QuietLevel)
            {
                continue;
            }

            float loud = Math.Min(1f, 0.25f + (trail.Level * 1.1f)) * Math.Min(1f, trail.Level * 12f);
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeCap = SKStrokeCap.Round;
            SKPoint from = onMap(trail.X, trail.Y);
            for (int step = 0; step < trail.Count; step++)
            {
                VectorPoint past = trail.At(step);
                SKPoint to = onMap(past.X, past.Y);
                float age = (step + 1f) / (TrailLength + 2f);
                _paint.Color = withAlpha(trail.Color, 0.7f * loud * (1f - age));
                _paint.StrokeWidth = 5f * (1f - (age * 0.9f));
                canvas.DrawLine(from, to, _paint);
                from = to;
            }

            SKPoint center = onMap(trail.X, trail.Y);
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = SKColors.White;
            using SKShader glow = SKShader.CreateRadialGradient(center, 24f, [withAlpha(SKColors.White, 0.95f * loud), withAlpha(trail.Color, 0.8f * loud), withAlpha(trail.Color, 0f)], [0f, 0.25f, 1f], SKShaderTileMode.Clamp);
            _paint.Shader = glow;
            canvas.DrawCircle(center, 24f, _paint);
            _paint.Shader = null;
        }
    }

    // Landschaft: hinten der Klang von vorhin, vorn der von jetzt; von links nach rechts Grundton bis 40. Teilton.
    private void drawHarmonics(SKCanvas canvas)
    {
        float width = DesignWidth - LandLeft;
        float middle = LandLeft + (width / 2f);
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = SKColors.White.WithAlpha(20);
        canvas.DrawRect(MapWidth + 3f, 0f, 1f, DesignHeight, _paint);
        for (int age = _ridgeCount - 1; age >= 0; age--)
        {
            Ridge ridge = _ridges[(_newestRidge + age) % Ridges];
            float far = age / (float)Ridges;
            float baseline = 350f - (240f * MathF.Pow(far, 0.8f));
            float wide = (width - 36f) * (1f - (0.38f * far));
            float left = middle - (wide / 2f);
            float half = wide / ridge.Levels.Length / 2f;
            using SKPathBuilder line = new();
            line.MoveTo(left, baseline);
            for (int harmonic = 0; harmonic < ridge.Levels.Length; harmonic++)
            {
                float center = left + (((harmonic * 2f) + 1f) * half);
                float top = baseline - (ridge.Levels[harmonic] * 118f * (1f - (0.5f * far)));
                line.LineTo(center - half, baseline);
                line.QuadTo(center - (half * 0.3f), top, center, top);
                line.QuadTo(center + (half * 0.3f), top, center + half, baseline);
            }

            using SKPath shape = line.Detach();
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = withAlpha(s_ground, 0.72f);
            canvas.DrawPath(shape, _paint);
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = age == 0 ? 2.2f : 1.2f;
            _paint.Color = withAlpha(ridge.Color, 0.95f - (0.8f * far));
            canvas.DrawPath(shape, _paint);
        }
    }

    /// <summary>Schweif einer Note.</summary>
    private sealed class Trail
    {
        private readonly VectorPoint[] _places = new VectorPoint[TrailLength];
        private int _newest;

        /// <summary>Kennung der Note.</summary>
        public long Identity { get; private set; } = -1;

        /// <summary>Links … rechts.</summary>
        public float X { get; private set; }

        /// <summary>Oben … unten.</summary>
        public float Y { get; private set; }

        /// <summary>Hörbarkeit.</summary>
        public float Level { get; set; }

        /// <summary>Zahl der gemerkten Orte.</summary>
        public int Count { get; private set; }

        /// <summary>Die Note klingt noch.</summary>
        public bool IsAlive { get; set; }

        /// <summary>Farbe des Orts.</summary>
        public SKColor Color { get; set; }

        /// <summary>Beginnt mit einer neuen Note.</summary>
        public void Restart(VectorTraveller traveller)
        {
            Identity = traveller.Identity;
            Count = 0;
            (X, Y) = (traveller.X, traveller.Y);
        }

        /// <summary>Geht einen Schritt weiter.</summary>
        public void Move(VectorTraveller traveller, int steps)
        {
            IsAlive = true;
            for (int step = 0; step < steps; step++)
            {
                _newest = (_newest + TrailLength - 1) % TrailLength;
                _places[_newest] = new VectorPoint(X, Y);
                Count = Math.Min(TrailLength, Count + 1);
            }

            (X, Y) = (traveller.X, traveller.Y);
            Level += (traveller.Level - Level) * (traveller.Level > Level ? 0.6f : 0.35f);
        }

        /// <summary>Ort vor einigen Schritten (0 = der letzte).</summary>
        public VectorPoint At(int step) => _places[(_newest + step) % TrailLength];
    }

    /// <summary>Eine Linie der Landschaft.</summary>
    private sealed class Ridge
    {
        /// <summary>Höhen der Obertöne.</summary>
        public float[] Levels { get; } = new float[VectorSynthesizer.StageHarmonics];

        /// <summary>Farbe.</summary>
        public SKColor Color { get; set; }
    }
}
