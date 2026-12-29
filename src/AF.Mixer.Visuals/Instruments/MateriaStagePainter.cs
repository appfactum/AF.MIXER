using System.Numerics;
using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Instruments.Materia;
using SkiaSharp;

namespace AF.Mixer.Visuals.Instruments;

/// <summary>
/// Zeichnet die Bühne von AF Materia: beide Körper in ihrem Material, verformt nach den Teiltönen, die gerade wirklich
/// klingen (stark verlangsamt), dazwischen die Kopplung mit der wandernden Energie, darüber der Schlägel oder Bogen und
/// darunter die Teiltöne mit ihrer Stärke. Zeichnet in ein eigenes Pixelbild ohne WPF; je Bild entsteht kaum Speicher.
/// </summary>
public sealed class MateriaStagePainter : IDisposable
{
    /// <summary>Breite der Zeichenfläche in Entwurfseinheiten.</summary>
    public const float DesignWidth = 1_562f;

    /// <summary>Höhe der Zeichenfläche in Entwurfseinheiten.</summary>
    public const float DesignHeight = 354f;

    private const int MovingPartials = 12;
    private const float CenterA = 425f;
    private const float CenterB = 1_137f;
    private const float CenterHeight = 158f;
    private const float QuietLevel = 0.004f;
    private const int MaximumColumns = 60;
    private const int MaximumRows = 28;

    private static readonly SKColor s_colorA = new(0xF0, 0xA5, 0x3A);
    private static readonly SKColor s_colorB = new(0x3F, 0xC9, 0xC0);
    private static readonly SKColor s_colorLink = new(0xC1, 0xAE, 0xFB);
    private static readonly SKColor s_ground = new(0x0E, 0x0F, 0x13);

    // Gummi, Holz, Stein, Glas, Stahl.
    private static readonly (float Red, float Green, float Blue)[] s_materials = [(70, 64, 78), (176, 112, 58), (134, 137, 146), (150, 216, 228), (214, 224, 236)];

    private readonly float[] _levelsA = new float[MateriaSynthesizer.StagePartials];
    private readonly float[] _levelsB = new float[MateriaSynthesizer.StagePartials];
    private readonly float[] _swings = new float[MovingPartials];
    private readonly GridPoint[] _grid = new GridPoint[(MaximumColumns + 1) * (MaximumRows + 1)];
    private readonly Face[] _faces = new Face[MaximumColumns * MaximumRows];
    private readonly SKPoint[] _corners = new SKPoint[MaximumColumns * MaximumRows * 6];
    private readonly SKColor[] _cornerColors = new SKColor[MaximumColumns * MaximumRows * 6];
    private readonly SKPoint[] _wires = new SKPoint[MaximumColumns * MaximumRows * 4];
    private readonly SKPaint _paint = new() { IsAntialias = true };
    private SKBitmap? _bitmap;
    private SKCanvas? _canvas;
    private double _seconds = 1.0;
    private double _hitSeconds = -9.0;
    private int _hitCount;
    private float _hitStrength;
    private float _friction;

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
    /// Übersetzt eine Stelle auf der Bühne (Anteile 0 … 1 von Breite und Höhe des Bilds) in den getroffenen Körper und den
    /// Anschlagpunkt auf ihm.
    /// </summary>
    public (bool IsBodyB, double Position) Locate(double horizontalShare, MateriaShape shapeA, MateriaShape shapeB)
    {
        float scale = scaleOf(Width, Height);
        double design = ((horizontalShare * Width) - ((Width - (DesignWidth * scale)) / 2.0)) / scale;
        bool isBodyB = design > (CenterA + CenterB) / 2.0;
        MateriaShape shape = isBodyB ? shapeB : shapeA;
        return (isBodyB, Math.Clamp(((design - (isBodyB ? CenterB : CenterA)) / lengthOf(shape)) + 0.5, 0.0, 1.0));
    }

    /// <summary>Zeichnet das nächste Bild.</summary>
    /// <param name="sound">Klang (Formen, Material, Kopplung, Anschlagpunkt).</param>
    /// <param name="amplitudesA">Stärke der Teiltöne von Körper A (aus dem Instrument).</param>
    /// <param name="amplitudesB">Stärke der Teiltöne von Körper B.</param>
    /// <param name="state">Schläge und Reibung.</param>
    /// <param name="elapsedSeconds">Zeit seit dem letzten Bild.</param>
    public void Draw(MateriaParameters sound, ReadOnlySpan<float> amplitudesA, ReadOnlySpan<float> amplitudesB, MateriaStageState state, double elapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(sound);
        if (_canvas is null)
        {
            return;
        }

        double elapsed = Math.Clamp(elapsedSeconds, 0.0, 0.1);
        if (state.HitCount != _hitCount)
        {
            _hitCount = state.HitCount;
            _hitSeconds = _seconds;
            _hitStrength = state.Velocity;
        }

        float loudness = follow(_levelsA, amplitudesA) + follow(_levelsB, amplitudesB);
        _friction += (state.Friction - _friction) * 0.3f;
        IsMoving = loudness > QuietLevel || _friction > 0.01f || _seconds - _hitSeconds < 1.0;
        if (IsMoving)
        {
            _seconds += elapsed;
        }

        SKCanvas canvas = _canvas;
        float scale = scaleOf(Width, Height);
        canvas.ResetMatrix();
        canvas.Clear(s_ground);
        canvas.Translate((Width - (DesignWidth * scale)) / 2f, (Height - (DesignHeight * scale)) / 2f);
        canvas.Scale(scale);
        MateriaBodySettings bodyA = sound.Bodies[0];
        MateriaBodySettings bodyB = sound.Bodies[1];
        if (bodyB.IsEnabled)
        {
            drawLink(canvas, sound);
        }

        drawBody(canvas, bodyA, CenterA, _levelsA, s_colorA, 1f);
        drawBody(canvas, bodyB, CenterB, _levelsB, s_colorB, bodyB.IsEnabled ? 1f : 0.16f);
        drawExciter(canvas, sound);
        drawPartials(canvas, 90f, _levelsA, s_colorA, bodyA, 1f);
        drawPartials(canvas, 802f, _levelsB, s_colorB, bodyB, bodyB.IsEnabled ? 1f : 0.25f);
        canvas.Flush();
    }

    /// <summary>Gibt das Bild frei.</summary>
    public void Dispose()
    {
        _canvas?.Dispose();
        _bitmap?.Dispose();
        _paint.Dispose();
        _canvas = null;
        _bitmap = null;
    }

    private static float scaleOf(int width, int height) => Math.Max(0.01f, Math.Min(width / DesignWidth, height / DesignHeight));

    // Breite eines Körpers auf der Bühne (für Anschlagpunkt und Schlägel).
    private static float lengthOf(MateriaShape shape) => shape switch
    {
        MateriaShape.StretchedString => 560f,
        MateriaShape.Bar or MateriaShape.Tube => 520f,
        MateriaShape.Plate or MateriaShape.Skin => 430f,
        MateriaShape.Alien => 290f,
        _ => 200f,
    };

    // Schnell hinauf, weich hinunter; liefert die Summe.
    private static float follow(float[] levels, ReadOnlySpan<float> amplitudes)
    {
        float sum = 0f;
        for (int partial = 0; partial < levels.Length; partial++)
        {
            float target = partial < amplitudes.Length ? Math.Min(1.3f, amplitudes[partial] * 2.4f) : 0f;
            target = float.IsFinite(target) ? target : 0f;
            levels[partial] += (target - levels[partial]) * (target > levels[partial] ? 0.7f : 0.35f);
            sum += levels[partial];
        }

        return sum;
    }

    private static (float Red, float Green, float Blue) materialColor(double material)
    {
        float place = (float)Math.Clamp(material, 0.0, 1.0) * (s_materials.Length - 1);
        int lower = Math.Min((int)place, s_materials.Length - 2);
        float share = place - lower;
        (float red, float green, float blue) = s_materials[lower];
        (float nextRed, float nextGreen, float nextBlue) = s_materials[lower + 1];
        return (red + ((nextRed - red) * share), green + ((nextGreen - green) * share), blue + ((nextBlue - blue) * share));
    }

    private static SKColor withAlpha(SKColor color, float alpha) => color.WithAlpha((byte)Math.Clamp(alpha * 255f, 0f, 255f));

    private static SKColor shade((float Red, float Green, float Blue) color, float factor, float alpha = 1f)
        => new((byte)Math.Clamp(color.Red * factor, 0f, 255f), (byte)Math.Clamp(color.Green * factor, 0f, 255f), (byte)Math.Clamp(color.Blue * factor, 0f, 255f), (byte)Math.Clamp(alpha * 255f, 0f, 255f));

    private void fill(SKCanvas canvas, SKRect area, SKShader shader)
    {
        using (shader)
        {
            _paint.Shader = shader;
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = SKColors.White;
            canvas.DrawRect(area, _paint);
            _paint.Shader = null;
        }
    }

    // Zeichnet einen fertig gebauten Pfad mit dem aktuellen Stift.
    private void stroke(SKCanvas canvas, SKPathBuilder builder)
    {
        using SKPath path = builder.Detach();
        canvas.DrawPath(path, _paint);
    }

    private void drawBody(SKCanvas canvas, MateriaBodySettings body, float centerX, float[] levels, SKColor glow, float opacity)
    {
        float power = 0f;
        for (int partial = 0; partial < MovingPartials; partial++)
        {
            _swings[partial] = levels[partial] * MathF.Sin((float)((_seconds * (6.0 + (3.7 * partial))) + partial)) / (1f + (partial * 0.3f));
            power += levels[partial];
        }

        power = Math.Min(1f, power * 0.45f);

        // Lichthof und Schatten auf dem Boden.
        fill(canvas, new SKRect(centerX - 350f, 0f, centerX + 350f, DesignHeight), SKShader.CreateRadialGradient(new SKPoint(centerX, CenterHeight), 330f,
            [withAlpha(glow, (0.10f + (0.22f * power)) * opacity), withAlpha(glow, 0f)], SKShaderTileMode.Clamp));
        canvas.Save();
        canvas.Translate(centerX, CenterHeight + 112f);
        canvas.Scale(1.1f, 0.12f);
        fill(canvas, new SKRect(-260f, -260f, 260f, 260f), SKShader.CreateRadialGradient(SKPoint.Empty, 260f,
            [new SKColor(0, 0, 0, (byte)(140 * opacity)), new SKColor(0, 0, 0, 0)], SKShaderTileMode.Clamp));
        canvas.Restore();
        bool isGhost = opacity < 1f;
        if (isGhost)
        {
            _paint.Color = SKColors.White.WithAlpha((byte)(opacity * 255f));
            canvas.SaveLayer(_paint);
        }

        if (body.Shape == MateriaShape.StretchedString)
        {
            drawString(canvas, centerX, levels, glow, materialColor(body.Material), power);
        }
        else
        {
            drawMesh(canvas, body, centerX, glow);
        }

        if (isGhost)
        {
            canvas.Restore();
        }
    }

    private void drawString(SKCanvas canvas, float centerX, float[] levels, SKColor glow, (float Red, float Green, float Blue) material, float power)
    {
        const int Segments = 140;
        const float Length = 560f;
        float left = centerX - (Length / 2f);
        using (SKPathBuilder neck = new())
        {
            neck.MoveTo(left - 16f, CenterHeight + 56f);
            neck.LineTo(left + Length + 16f, CenterHeight + 56f);
            neck.LineTo(left + Length + 2f, CenterHeight + 84f);
            neck.LineTo(left - 2f, CenterHeight + 84f);
            neck.Close();
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = new SKColor(0x2C, 0x1E, 0x15);
            stroke(canvas, neck);
        }

        foreach (float post in (ReadOnlySpan<float>)[left, left + Length])
        {
            fill(canvas, new SKRect(post - 6f, CenterHeight - 20f, post + 6f, CenterHeight + 64f), SKShader.CreateLinearGradient(new SKPoint(post - 7f, 0f), new SKPoint(post + 7f, 0f),
                [new SKColor(0x5D, 0x60, 0x6C), new SKColor(0xD5, 0xD8, 0xE2), new SKColor(0x3B, 0x3D, 0x47)], [0f, 0.35f, 1f], SKShaderTileMode.Clamp));
        }

        // Hüllkurve der Schwingung: so weit schlägt die Saite aus.
        using SKPathBuilder envelope = new();
        for (int side = 0; side < 2; side++)
        {
            for (int index = 0; index <= 90; index++)
            {
                float place = side == 0 ? index / 90f : 1f - (index / 90f);
                float height = 0f;
                for (int partial = 0; partial < MovingPartials; partial++)
                {
                    height += levels[partial] * MathF.Abs(MathF.Sin((partial + 1) * MathF.PI * place)) / (1f + (partial * 0.3f));
                }

                SKPoint point = new(left + (Length * place), CenterHeight + ((side == 0 ? -1f : 1f) * Math.Min(74f, height * 38f)));
                if (side == 0 && index == 0)
                {
                    envelope.MoveTo(point);
                }
                else
                {
                    envelope.LineTo(point);
                }
            }
        }

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = withAlpha(glow, 0.14f + (0.16f * power));
        stroke(canvas, envelope);
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeCap = SKStrokeCap.Round;
        _paint.StrokeJoin = SKStrokeJoin.Round;
        void line(double lag, float width, SKColor color, float lift)
        {
            using SKPathBuilder path = new();
            for (int index = 0; index <= Segments; index++)
            {
                float place = index / (float)Segments;
                double height = 0.0;
                for (int partial = 0; partial < MovingPartials; partial++)
                {
                    height += levels[partial] * Math.Sin(((_seconds - lag) * (6.0 + (3.7 * partial))) + partial) / (1.0 + (partial * 0.3)) * Math.Sin((partial + 1) * Math.PI * place);
                }

                SKPoint point = new(left + (Length * place), CenterHeight - (float)Math.Clamp(height * 38.0, -74.0, 74.0) - lift);
                if (index == 0)
                {
                    path.MoveTo(point);
                }
                else
                {
                    path.LineTo(point);
                }
            }

            _paint.StrokeWidth = width;
            _paint.Color = color;
            stroke(canvas, path);
        }

        for (int trail = 5; trail > 0; trail--)
        {
            line(trail * 0.022, 2f, withAlpha(glow, (0.10f + (0.05f * (5 - trail))) * Math.Min(1f, power * 6f)), 0f);
        }

        line(0.0, 18f, withAlpha(glow, 0.08f + (0.16f * power)), 0f);
        line(0.0, 6f, shade(material, 0.75f), 0f);
        line(0.0, 1.8f, new SKColor(255, 255, 255, 217), 1.4f);
    }

    // Oberfläche eines Körpers: Ort und Richtung nach außen an der Stelle (u, v).
    private static void surfaceAt(MateriaShape shape, float u, float v, out Vector3 place, out Vector3 outward)
    {
        (float sine, float cosine) = MathF.SinCos(u * MathF.Tau);
        switch (shape)
        {
            case MateriaShape.Plate:
                place = new Vector3((u - 0.5f) * 430f, 0f, (v - 0.5f) * 300f);
                outward = Vector3.UnitY;
                return;
            case MateriaShape.Bar:
                place = new Vector3((u - 0.5f) * 520f, 0f, (v - 0.5f) * 90f);
                outward = Vector3.UnitY;
                return;
            case MateriaShape.Skin:
                place = new Vector3(cosine * v * 215f, 0f, sine * v * 215f);
                outward = Vector3.UnitY;
                return;
            case MateriaShape.Tube:
            {
                (float ringSine, float ringCosine) = MathF.SinCos(v * MathF.Tau);
                outward = new Vector3(0f, ringSine, ringCosine);
                place = new Vector3((u - 0.5f) * 520f, ringSine * 46f, ringCosine * 46f);
                return;
            }

            case MateriaShape.Alien:
            {
                (float latitudeSine, float latitudeCosine) = MathF.SinCos((v - 0.5f) * MathF.PI);
                float radius = 100f + (16f * MathF.Sin((u * MathF.Tau * 3f) + (v * 7f)));
                outward = new Vector3(cosine * latitudeCosine, latitudeSine, sine * latitudeCosine);
                place = new Vector3(outward.X * radius * 1.5f, outward.Y * radius * 0.9f, outward.Z * radius);
                return;
            }

            default:
            {
                bool isGlass = shape == MateriaShape.Glass;
                float radius = isGlass ? 30f + (92f * MathF.Pow(v, 0.55f))
                    : v < 0.14f ? 46f * MathF.Sqrt(Math.Max(0f, 1f - ((1f - (v / 0.14f)) * (1f - (v / 0.14f)))))
                    : 46f + (26f * (v - 0.14f)) + (74f * MathF.Pow(v, 5f));
                outward = new Vector3(cosine, 0f, sine);
                place = new Vector3(cosine * radius, isGlass ? -82f + (170f * v) : 88f - (170f * v), sine * radius);
                return;
            }
        }
    }

    // Schwingungsform eines Teiltons an der Stelle (u, v), passend zur Form.
    private static float modeAt(MateriaShape shape, int partial, float u, float v) => shape switch
    {
        MateriaShape.Plate => MathF.Sin(MathF.PI * (1 + (partial % 4)) * u) * MathF.Sin(MathF.PI * (1 + (partial / 3)) * v),
        MateriaShape.Skin => MathF.Cos((partial % 4) * MathF.Tau * u) * MathF.Pow(v, partial % 4) * MathF.Cos(MathF.PI * ((partial / 4) + 0.5f) * v),
        MateriaShape.Glass or MateriaShape.Bell => MathF.Cos((partial + 2) * MathF.Tau * u) * MathF.Pow(v, 1.4f),
        MateriaShape.Alien => MathF.Sin(((partial + 1) * MathF.Tau * u) + partial) * MathF.Sin(MathF.PI * v * (1 + (partial % 3))),
        _ => MathF.Sin((partial + 1) * MathF.PI * u),
    };

    private void drawMesh(SKCanvas canvas, MateriaBodySettings body, float centerX, SKColor glow)
    {
        MateriaShape shape = body.Shape;
        bool isRound = shape is MateriaShape.Glass or MateriaShape.Bell;
        bool isFlat = shape is MateriaShape.Plate or MateriaShape.Skin or MateriaShape.Bar;
        float turn = 0.42f + (0.22f * MathF.Sin((float)(_seconds * 0.3)));
        float tilt = isRound ? 0.30f : shape == MateriaShape.Alien ? 0.4f : 0.52f;
        (float turnSine, float turnCosine) = MathF.SinCos(turn);
        (float tiltSine, float tiltCosine) = MathF.SinCos(tilt);
        int columns = shape == MateriaShape.Bar ? 60 : 44;
        int rows = shape switch { MateriaShape.Bar => 6, MateriaShape.Plate => 24, _ => 18 };
        float swingScale = isFlat ? 40f : isRound ? 10f : 17f;
        float middle = isRound ? 6f : shape == MateriaShape.Skin ? -12f : 0f;
        (float Red, float Green, float Blue) material = materialColor(body.Material);

        GridPoint project(Vector3 place, float height)
        {
            float turnedX = (place.X * turnCosine) - (place.Z * turnSine);
            float turnedZ = (place.X * turnSine) + (place.Z * turnCosine);
            float depth = (turnedZ * tiltCosine) - (place.Y * tiltSine);
            float upright = (place.Y * tiltCosine) + (turnedZ * tiltSine);
            float perspective = 1_000f / (1_000f + depth);
            return new GridPoint(new Vector3(turnedX, upright, depth), new SKPoint(centerX + (turnedX * perspective), CenterHeight + middle - (upright * perspective)), height);
        }

        for (int row = 0; row <= rows; row++)
        {
            for (int column = 0; column <= columns; column++)
            {
                float u = column / (float)columns;
                float v = row / (float)rows;
                surfaceAt(shape, u, v, out Vector3 place, out Vector3 outward);
                float height = 0f;
                for (int partial = 0; partial < MovingPartials; partial++)
                {
                    if (MathF.Abs(_swings[partial]) > 1e-4f)
                    {
                        height += _swings[partial] * modeAt(shape, partial, u, v);
                    }
                }

                _grid[(row * (columns + 1)) + column] = project(place + (outward * Math.Clamp(height, -1.5f, 1.5f) * swingScale), height);
            }
        }

        if (isFlat)
        {
            drawEdge(canvas, shape, material, columns, rows, tiltCosine);
        }

        int faceCount = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int corner = (row * (columns + 1)) + column;
                _faces[faceCount++] = new Face((_grid[corner].Turned.Z + _grid[corner + columns + 2].Turned.Z) * -0.5f, corner);
            }
        }

        _faces.AsSpan(0, faceCount).Sort(static (first, second) => first.Nearness.CompareTo(second.Nearness));
        float clear = isRound ? Math.Max(0.30f, 0.94f - (Math.Max(0f, 1f - (MathF.Abs((float)body.Material - 0.75f) * 5f)) * 0.58f)) : 1f;
        float gloss = 0.15f + (1.1f * (float)body.Material);
        float focus = 14f + (40f * (float)body.Material);
        int written = 0;
        int wireCount = 0;
        for (int index = 0; index < faceCount; index++)
        {
            int corner = _faces[index].Corner;
            ref readonly GridPoint first = ref _grid[corner];
            ref readonly GridPoint second = ref _grid[corner + 1];
            ref readonly GridPoint third = ref _grid[corner + columns + 2];
            ref readonly GridPoint fourth = ref _grid[corner + columns + 1];
            Vector3 normal = Vector3.Cross(third.Turned - first.Turned, fourth.Turned - second.Turned);
            float length = normal.Length();
            normal = length > 1e-6f ? normal / length : -Vector3.UnitZ;
            if (normal.Z > 0f)
            {
                normal = -normal;
            }

            float heat = Math.Min(1f, MathF.Abs(first.Height + second.Height + third.Height + fourth.Height) * 0.21f);
            float lamp = Math.Max(0f, (normal.X * -0.42f) + (normal.Y * 0.66f) - (normal.Z * 0.62f));
            float shine = MathF.Pow(Math.Max(0f, (normal.X * -0.22f) + (normal.Y * 0.36f) - (normal.Z * 0.90f)), focus) * gloss * 190f;
            float body0 = (0.20f + (0.72f * lamp)) * (1f - (0.45f * heat));
            SKColor color = new(
                (byte)Math.Clamp((material.Red * body0) + shine + (glow.Red * heat * 0.95f), 0f, 255f),
                (byte)Math.Clamp((material.Green * body0) + shine + (glow.Green * heat * 0.95f), 0f, 255f),
                (byte)Math.Clamp((material.Blue * body0) + shine + (glow.Blue * heat * 0.95f), 0f, 255f),
                (byte)(clear * 255f));
            foreach (SKPoint point in (ReadOnlySpan<SKPoint>)[first.Screen, second.Screen, third.Screen, first.Screen, third.Screen, fourth.Screen])
            {
                _corners[written] = point;
                _cornerColors[written++] = color;
            }

            _wires[wireCount++] = first.Screen;
            _wires[wireCount++] = second.Screen;
            _wires[wireCount++] = second.Screen;
            _wires[wireCount++] = third.Screen;
        }

        using SKVertices vertices = SKVertices.CreateCopy(SKVertexMode.Triangles, _corners.AsSpan(0, written).ToArray(), _cornerColors.AsSpan(0, written).ToArray());
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = SKColors.White;
        canvas.DrawVertices(vertices, SKBlendMode.Dst, _paint);

        // Feines Netz: macht die Bewegung der Oberfläche sichtbar und glättet die Kanten.
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 0.8f;
        _paint.Color = shade(material, 1.05f, isRound ? 0.20f : 0.13f);
        canvas.DrawPoints(SKPointMode.Lines, _wires.AsSpan(0, wireCount).ToArray(), _paint);
        drawOutline(canvas, material, columns, rows, shape);
    }

    // Kante flacher Körper (Dicke von Platte und Stab, Kessel der Trommel): folgt der schwingenden Oberfläche. Die
    // hinteren Kanten verdeckt danach die Oberfläche selbst.
    private void drawEdge(SKCanvas canvas, MateriaShape shape, (float Red, float Green, float Blue) material, int columns, int rows, float tiltCosine)
    {
        float deep = tiltCosine * shape switch { MateriaShape.Skin => 46f, MateriaShape.Bar => 24f, _ => 9f };
        _paint.Style = SKPaintStyle.StrokeAndFill;
        _paint.StrokeWidth = 1f;
        if (shape != MateriaShape.Skin)
        {
            _paint.Color = shade(material, 0.42f);
            strip(0, 1, columns);
            strip(rows * (columns + 1), 1, columns);
            _paint.Color = shade(material, 0.30f);
            strip(0, columns + 1, rows);
            strip(columns, columns + 1, rows);
            return;
        }

        for (int column = 0; column < columns; column++)
        {
            _paint.Color = shade(material, 0.24f + (0.26f * Math.Max(0f, MathF.Sin((column * MathF.Tau / columns) - 0.6f))));
            strip((rows * (columns + 1)) + column, 1, 1);
        }

        void strip(int first, int stride, int steps)
        {
            using SKPathBuilder side = new();
            side.MoveTo(_grid[first].Screen);
            for (int index = 1; index <= steps; index++)
            {
                side.LineTo(_grid[first + (index * stride)].Screen);
            }

            for (int index = steps; index >= 0; index--)
            {
                SKPoint point = _grid[first + (index * stride)].Screen;
                side.LineTo(point.X, point.Y + deep);
            }

            side.Close();
            stroke(canvas, side);
        }
    }

    // Glatter Rand entlang der äußeren Gitterlinien.
    private void drawOutline(SKCanvas canvas, (float Red, float Green, float Blue) material, int columns, int rows, MateriaShape shape)
    {
        if (shape == MateriaShape.Alien)
        {
            return;
        }

        _paint.StrokeWidth = 1.6f;
        _paint.Color = shade(material, 0.95f, 0.7f);
        using SKPathBuilder path = new();
        void border(int row)
        {
            for (int column = 0; column <= columns; column++)
            {
                SKPoint point = _grid[(row * (columns + 1)) + column].Screen;
                if (column == 0)
                {
                    path.MoveTo(point);
                }
                else
                {
                    path.LineTo(point);
                }
            }
        }

        if (shape != MateriaShape.Tube)
        {
            border(rows);
            if (shape is MateriaShape.Plate or MateriaShape.Bar)
            {
                border(0);
            }
        }

        if (shape is MateriaShape.Plate or MateriaShape.Bar or MateriaShape.Tube)
        {
            foreach (int column in (ReadOnlySpan<int>)[0, columns])
            {
                for (int row = 0; row <= rows; row++)
                {
                    SKPoint point = _grid[(row * (columns + 1)) + column].Screen;
                    if (row == 0)
                    {
                        path.MoveTo(point);
                    }
                    else
                    {
                        path.LineTo(point);
                    }
                }
            }
        }

        stroke(canvas, path);
    }

    // Kopplung zwischen den Körpern: gestrichelt nebeneinander, Pfeil in Reihe, Feder bei Wechselwirkung; Lichtpunkte
    // tragen die Energie.
    private void drawLink(SKCanvas canvas, MateriaParameters sound)
    {
        const float Left = 726f;
        const float Right = 836f;
        float strength = (float)sound.CouplingAmount;
        float sum = 0f;
        for (int partial = 0; partial < MovingPartials; partial++)
        {
            sum += _levelsA[partial] + _levelsB[partial];
        }

        float flow = Math.Min(1f, sum * 0.25f);
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1.5f + (2.5f * strength);
        _paint.Color = withAlpha(s_colorLink, 0.25f + (0.6f * strength));
        using SKPathBuilder path = new();
        switch (sound.Coupling)
        {
            case MateriaCoupling.Interaction:
                for (int index = 0; index <= 80; index++)
                {
                    float height = index is > 8 and < 72 ? MathF.Sin(index * 0.98f) * (11f + (5f * flow * MathF.Sin((float)(_seconds * 9.0)))) : 0f;
                    SKPoint point = new(Left + ((Right - Left) * index / 80f), CenterHeight + height);
                    if (index == 0)
                    {
                        path.MoveTo(point);
                    }
                    else
                    {
                        path.LineTo(point);
                    }
                }

                break;
            case MateriaCoupling.Series:
                path.MoveTo(Left, CenterHeight);
                path.LineTo(Right, CenterHeight);
                path.MoveTo(Right - 12f, CenterHeight - 8f);
                path.LineTo(Right, CenterHeight);
                path.LineTo(Right - 12f, CenterHeight + 8f);
                break;
            default:
                for (float start = Left; start < Right; start += 11f)
                {
                    path.MoveTo(start, CenterHeight);
                    path.LineTo(start + 4f, CenterHeight);
                }

                break;
        }

        stroke(canvas, path);
        if (sound.Coupling == MateriaCoupling.Parallel)
        {
            return;
        }

        _paint.Style = SKPaintStyle.Fill;
        for (int index = 0; index < 4; index++)
        {
            float place = (float)(((_seconds * 0.9) + (index / 4.0)) % 1.0);
            place = sound.Coupling == MateriaCoupling.Interaction && index % 2 == 1 ? 1f - place : place;
            _paint.Color = withAlpha(SKColors.White, flow * Math.Min(1f, 0.3f + strength) * MathF.Sin(MathF.PI * place));
            canvas.DrawCircle(Left + ((Right - Left) * place), CenterHeight, 3.2f, _paint);
        }
    }

    // Schlägel über dem Anschlagpunkt; bei Reibung ein Bogen, der hin und her zieht.
    private void drawExciter(SKCanvas canvas, MateriaParameters sound)
    {
        MateriaBodySettings body = sound.Bodies[0];
        bool isTall = body.Shape is MateriaShape.Glass or MateriaShape.Bell or MateriaShape.Alien;
        float horizontal = CenterA + (((float)body.Position - 0.5f) * lengthOf(body.Shape) * 0.96f);
        float surface = isTall ? 78f : 146f;
        _paint.StrokeCap = SKStrokeCap.Round;
        if (sound.Friction.Level > 0.0 || _friction > 0.02f)
        {
            float travel = 60f * MathF.Sin((float)(_seconds * (1.2 + (2.0 * sound.Friction.Speed))));
            float alpha = 0.30f + (0.6f * Math.Min(1f, _friction * 1.4f));
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 5f;
            _paint.Color = shade((150f, 98f, 58f), 1f, alpha);
            canvas.DrawLine(horizontal - 70f + (travel * 0.35f), surface - 62f + travel, horizontal + 70f + (travel * 0.35f), surface + 18f - travel, _paint);
            _paint.StrokeWidth = 2f;
            _paint.Color = withAlpha(new SKColor(0xF1, 0xEE, 0xE8), alpha);
            canvas.DrawLine(horizontal - 66f + (travel * 0.35f), surface - 50f + travel, horizontal + 66f + (travel * 0.35f), surface + 26f - travel, _paint);
        }

        if (sound.Strike.Level <= 0.0)
        {
            return;
        }

        double since = _seconds - _hitSeconds;
        float near = (float)Math.Exp(-since * 6.0);
        float height = surface - (70f * (1f - near));
        float visible = 0.35f + (0.65f * near);
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 3f;
        _paint.Color = new SKColor(0x8B, 0x8D, 0x99, (byte)(visible * 255f));
        canvas.DrawLine(horizontal, height, horizontal + 34f, height - 62f, _paint);
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = new SKColor(0xF1, 0xEE, 0xE8, (byte)(visible * 255f));
        canvas.DrawCircle(horizontal, height, 12f - (6f * (float)sound.Strike.Hardness), _paint);
        if (since < 0.5 && _hitStrength > 0f)
        {
            float age = (float)since;
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 2f;
            _paint.Color = withAlpha(SKColors.White, (0.5f - age) * (0.5f + (0.7f * _hitStrength)));
            canvas.DrawOval(horizontal, surface + 12f, 20f + (age * 260f), 8f + (age * 90f), _paint);
        }
    }

    // Teiltöne unter dem Körper: Lage = Tonhöhe, Höhe = Stärke.
    private void drawPartials(SKCanvas canvas, float left, float[] levels, SKColor color, MateriaBodySettings body, float opacity)
    {
        const float Bottom = 334f;
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = new SKColor(0x2A, 0x2D, 0x36, (byte)(opacity * 255f));
        canvas.DrawRect(left, Bottom, 670f, 1f, _paint);
        MateriaShapeData shape = MateriaShapeData.For(body.Shape);
        int count = Math.Min(body.Partials, levels.Length);
        double lowest = Math.Log(shape.RatioAt(0, body.Detune));
        double range = Math.Max(0.5, Math.Log(shape.RatioAt(levels.Length - 1, body.Detune)) - lowest);
        for (int partial = 0; partial < count; partial++)
        {
            float horizontal = left + 12f + (float)(640.0 * Math.Clamp((Math.Log(shape.RatioAt(partial, body.Detune)) - lowest) / range, 0.0, 1.0));
            float height = 4f + (44f * Math.Min(1f, MathF.Sqrt(levels[partial])));
            _paint.Color = withAlpha(color, (0.42f + (0.58f * Math.Min(1f, levels[partial] * 2.5f))) * opacity);
            canvas.DrawRect(horizontal - 2f, Bottom - height, 4f, height, _paint);
        }
    }

    private readonly record struct GridPoint(Vector3 Turned, SKPoint Screen, float Height);

    private readonly record struct Face(float Nearness, int Corner);
}
