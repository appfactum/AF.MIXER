using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Lage eines Gegenstands im Raum: rechnet seine Punkte (Breite, Höhe, Tiefe) ins Bild um.</summary>
internal readonly struct TiltedSpace
{
    private const float FocalLength = 1_560f;
    private const float Distance = 7f;

    private readonly SKPoint _center;
    private readonly float _pivotDepth;
    private readonly float _scale;
    private readonly float _yawSine;
    private readonly float _yawCosine;
    private readonly float _pitchSine;
    private readonly float _pitchCosine;

    /// <summary>Legt die Lage fest.</summary>
    /// <param name="center">Ort der Mitte im Bild.</param>
    /// <param name="yaw">Drehung um die Hochachse im Bogenmaß.</param>
    /// <param name="pitch">Neigung im Bogenmaß.</param>
    /// <param name="scale">Größe (1 = üblich).</param>
    /// <param name="pivotDepth">Tiefe, um die sich der Gegenstand dreht.</param>
    public TiltedSpace(SKPoint center, double yaw, double pitch, float scale, float pivotDepth)
    {
        _center = center;
        _pivotDepth = pivotDepth;
        _scale = scale;
        (_yawSine, _yawCosine) = ((float)Math.Sin(yaw), (float)Math.Cos(yaw));
        (_pitchSine, _pitchCosine) = ((float)Math.Sin(pitch), (float)Math.Cos(pitch));
    }

    /// <summary>Ort eines Punkts im Bild; positive Höhe zeigt nach oben, positive Tiefe zum Betrachter.</summary>
    public SKPoint Project(float across, float up, float depth = 0f)
    {
        float fromPivot = depth - _pivotDepth;
        float turnedAcross = (across * _yawCosine) + (fromPivot * _yawSine);
        float turnedDepth = (fromPivot * _yawCosine) - (across * _yawSine);
        float turnedUp = (up * _pitchCosine) - (turnedDepth * _pitchSine);
        float nearness = (up * _pitchSine) + (turnedDepth * _pitchCosine);
        float zoom = FocalLength * _scale / (Distance - nearness);
        return new SKPoint(_center.X + (turnedAcross * zoom), _center.Y - (turnedUp * zoom));
    }
}

/// <summary>Baut die Mittellinie gebogener Leuchtröhren aus Linien, Ringen und Rahmen im Raum.</summary>
internal sealed class TubeBuilder(TiltedSpace space, SKPathBuilder path)
{
    /// <summary>Gerades Stück.</summary>
    public void Line(float startAcross, float startUp, float endAcross, float endUp, float startDepth = 0f, float endDepth = 0f)
    {
        path.MoveTo(space.Project(startAcross, startUp, startDepth));
        path.LineTo(space.Project(endAcross, endUp, endDepth));
    }

    /// <summary>Linienzug durch Punkte (Breite, Höhe) in einer Tiefe.</summary>
    public void Bend(float depth, params ReadOnlySpan<(float Across, float Up)> points)
    {
        path.MoveTo(space.Project(points[0].Across, points[0].Up, depth));
        foreach ((float across, float up) in points[1..])
        {
            path.LineTo(space.Project(across, up, depth));
        }
    }

    /// <summary>Ring oder Teil davon; ein offener Ring zeigt die Enden der Röhre.</summary>
    /// <param name="across">Mitte.</param>
    /// <param name="up">Mitte.</param>
    /// <param name="radius">Radius.</param>
    /// <param name="depth">Tiefe.</param>
    /// <param name="start">Beginn in Umdrehungen (0 = rechts, 0,25 = oben).</param>
    /// <param name="share">Anteil des ganzen Rings.</param>
    public void Ring(float across, float up, float radius, float depth = 0f, float start = 0f, float share = 1f)
    {
        int stepCount = radius < 0.15f ? 20 : 64;
        for (int step = 0; step <= stepCount; step++)
        {
            (float sine, float cosine) = MathF.SinCos((start + (share * step / stepCount)) * MathF.Tau);
            extend(across + (cosine * radius), up + (sine * radius), depth, isFirst: step == 0);
        }

        if (share >= 1f)
        {
            path.Close();
        }
    }

    /// <summary>Rechteck mit runden Ecken; eine Lücke unten zeigt die Enden der Röhre.</summary>
    public void Frame(float left, float top, float right, float bottom, float corner, float depth = 0f, float halfGap = 0f)
    {
        const int CornerSteps = 8;
        float middle = (left + right) / 2f;
        bool isFirst = halfGap <= 0f;
        if (!isFirst)
        {
            extend(middle + halfGap, bottom, depth, isFirst: true);
        }

        for (int quarter = 0; quarter < 4; quarter++)
        {
            float cornerAcross = quarter is 0 or 1 ? right - corner : left + corner;
            float cornerUp = quarter is 0 or 3 ? bottom + corner : top - corner;
            for (int step = 0; step <= CornerSteps; step++)
            {
                (float sine, float cosine) = MathF.SinCos((quarter - 1f + (step / (float)CornerSteps)) * MathF.PI / 2f);
                extend(cornerAcross + (cosine * corner), cornerUp + (sine * corner), depth, isFirst);
                isFirst = false;
            }
        }

        if (halfGap > 0f)
        {
            extend(middle - halfGap, bottom, depth, isFirst: false);
        }
        else
        {
            path.Close();
        }
    }

    private void extend(float across, float up, float depth, bool isFirst)
    {
        SKPoint place = space.Project(across, up, depth);
        if (isFirst)
        {
            path.MoveTo(place);
        }
        else
        {
            path.LineTo(place);
        }
    }
}

/// <summary>
/// Leuchtröhren eines Bildes: erst gesammelt, dann gemeinsam gezeichnet. Der Schein aller Röhren entsteht in einem Zug
/// aus einem weichgezeichneten Abbild, statt für jede einzeln.
/// </summary>
internal sealed class NeonTubes(TiltedSpace space = default) : IDisposable
{
    private readonly List<Tube> _tubes = [];
    private readonly SKPathBuilder _path = new();

    /// <summary>Nimmt Röhren einer Farbe auf.</summary>
    /// <param name="color">Farbe.</param>
    /// <param name="power">Helligkeit (1 = voll, mehr überstrahlt).</param>
    /// <param name="thickness">Dicke der Röhre.</param>
    /// <param name="build">Formen.</param>
    public void Add(SKColor color, float power, float thickness, Action<TubeBuilder> build)
    {
        AddPath(color, power, thickness, path => build(new TubeBuilder(space, path)));
    }

    /// <summary>Nimmt Röhren entlang eines fertig ins Bild gerechneten Pfads auf.</summary>
    public void AddPath(SKColor color, float power, float thickness, Action<SKPathBuilder> build)
    {
        build(_path);
        _tubes.Add(new Tube(_path.Detach(), color, power, thickness));
    }

    /// <summary>
    /// Dämpfung für blasse Farben (1 = keine): Ihr Schein addiert sich viel schneller zu reinem Weiß als der satter Farben.
    /// </summary>
    public static float CalmFor(SKColor color)
    {
        float whiteness = Math.Min(color.Red, Math.Min(color.Green, color.Blue)) / 255f;
        return 1f / (1f + (4f * MathF.Max(0f, whiteness - 0.05f)));
    }

    /// <summary>Zeichnet die gesammelten Röhren und vergisst sie.</summary>
    public void Draw(VisualPainter painter, SKRect area)
    {
        painter.IsAdditive = true;
        painter.Blurred(20f, area, () => drawHalo(painter, 3.8f, 0.36f));
        painter.Blurred(6f, area, () => drawHalo(painter, 1.8f, 0.56f));
        painter.IsAdditive = false;
        foreach (Tube tube in _tubes)
        {
            float shine = MathF.Min(1f, tube.Power);

            // Rot verträgt am wenigsten Weiß, sonst wird es rosa.
            float whiteness = tube.Color.Red > 180 && tube.Color.Green < 110 ? 0.10f : 0.22f;
            painter.Stroke(tube.Path, VisualPainter.Mix(SKColors.Black, tube.Color, 0.35f + (0.65f * shine)), tube.Thickness);
            painter.Stroke(tube.Path, VisualPainter.Mix(tube.Color, SKColors.White, whiteness * MathF.Min(1.6f, tube.Power)), tube.Thickness * 0.66f);

            // Glanzlicht auf dem Glas, etwas nach links oben gerückt.
            painter.Canvas.Save();
            painter.Canvas.Translate(-tube.Thickness * 0.10f, -tube.Thickness * 0.15f);
            painter.Stroke(tube.Path, VisualPainter.Fade(SKColors.White, 0.25f + (0.55f * tube.Power)), tube.Thickness * 0.24f);
            painter.Canvas.Restore();
        }

        clear();
    }

    /// <summary>Zeichnet die gesammelten Röhren nur als verschwommenes Spiegelbild und vergisst sie.</summary>
    /// <param name="painter">Zeichner.</param>
    /// <param name="area">Bereich.</param>
    /// <param name="softness">Weite des Verlaufs.</param>
    /// <param name="opacity">Deckkraft.</param>
    public void DrawReflection(VisualPainter painter, SKRect area, float softness, float opacity)
    {
        painter.IsAdditive = true;
        painter.Blurred(softness, area, () => drawHalo(painter, 1.7f, opacity));
        painter.IsAdditive = false;
        clear();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        clear();
        _path.Dispose();
    }

    private void drawHalo(VisualPainter painter, float widening, float strength)
    {
        foreach (Tube tube in _tubes)
        {
            painter.Stroke(tube.Path, VisualPainter.Fade(tube.Color, strength * tube.Power * CalmFor(tube.Color)), tube.Thickness * widening);
        }
    }

    private void clear()
    {
        foreach (Tube tube in _tubes)
        {
            tube.Path.Dispose();
        }

        _tubes.Clear();
    }

    private readonly record struct Tube(SKPath Path, SKColor Color, float Power, float Thickness);
}
