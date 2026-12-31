using System.Numerics;
using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Kamera an einer Straße: rechnet Orte in Metern (X = rechts, Y = oben, Z = voraus) ins Bild um und schneidet ab, was
/// hinter ihr liegt.
/// </summary>
internal readonly struct RoadCamera
{
    private const float NearPlane = 0.35f;

    private readonly Vector3 _place;
    private readonly Vector3 _right;
    private readonly Vector3 _up;
    private readonly Vector3 _forward;
    private readonly SKPoint _center;
    private readonly float _focalLength;

    /// <summary>Stellt die Kamera auf.</summary>
    /// <param name="place">Standort.</param>
    /// <param name="target">Ort in der Bildmitte.</param>
    /// <param name="roll">Schräglage im Bogenmaß.</param>
    /// <param name="center">Bildmitte.</param>
    /// <param name="focalLength">Brennweite in Bildpunkten.</param>
    public RoadCamera(Vector3 place, Vector3 target, float roll, SKPoint center, float focalLength)
    {
        _place = place;
        _forward = Vector3.Normalize(target - place);
        Vector3 level = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, _forward));
        Vector3 upright = Vector3.Cross(_forward, level);
        (float sine, float cosine) = MathF.SinCos(roll);
        _right = (level * cosine) + (upright * sine);
        _up = (upright * cosine) - (level * sine);
        _center = center;
        _focalLength = focalLength;
    }

    /// <summary>Stellt die Kamera frei im Raum auf, auch kopfüber.</summary>
    /// <param name="place">Standort.</param>
    /// <param name="forward">Blickrichtung.</param>
    /// <param name="upward">Richtung, die im Bild oben ist.</param>
    /// <param name="center">Bildmitte.</param>
    /// <param name="focalLength">Brennweite in Bildpunkten.</param>
    public RoadCamera(Vector3 place, Vector3 forward, Vector3 upward, SKPoint center, float focalLength)
    {
        _place = place;
        _forward = Vector3.Normalize(forward);
        _right = Vector3.Normalize(Vector3.Cross(upward, _forward));
        _up = Vector3.Cross(_forward, _right);
        _center = center;
        _focalLength = focalLength;
    }

    /// <summary>Entfernung entlang der Blickrichtung.</summary>
    public float DepthOf(Vector3 place) => Vector3.Dot(place - _place, _forward);

    /// <summary>Bildpunkte je Meter an einem Ort.</summary>
    public float ScaleAt(Vector3 place) => _focalLength / MathF.Max(NearPlane, DepthOf(place));

    /// <summary>Ort im Bild; hinter der Kamera wird er an ihre Bildebene geholt.</summary>
    public SKPoint Project(Vector3 place) => projectSeen(seen(place));

    /// <summary>
    /// Abbildung einer ebenen Zeichnung im Raum ins Bild, mit Fluchtpunkt. Gilt nur, solange die Zeichnung ganz vor der
    /// Kamera liegt.
    /// </summary>
    /// <param name="origin">Ort des Nullpunkts der Zeichnung.</param>
    /// <param name="across">Weg im Raum je Einheit nach rechts.</param>
    /// <param name="down">Weg im Raum je Einheit nach unten.</param>
    public SKMatrix PlaneMatrix(Vector3 origin, Vector3 across, Vector3 down)
    {
        Vector3 start = seen(origin);
        Vector3 right = new(Vector3.Dot(across, _right), Vector3.Dot(across, _up), Vector3.Dot(across, _forward));
        Vector3 below = new(Vector3.Dot(down, _right), Vector3.Dot(down, _up), Vector3.Dot(down, _forward));
        return new SKMatrix(
            (_focalLength * right.X) + (_center.X * right.Z), (_focalLength * below.X) + (_center.X * below.Z), (_focalLength * start.X) + (_center.X * start.Z),
            (_center.Y * right.Z) - (_focalLength * right.Y), (_center.Y * below.Z) - (_focalLength * below.Y), (_center.Y * start.Z) - (_focalLength * start.Y),
            right.Z, below.Z, start.Z);
    }

    /// <summary>Gerade Strecke; der Teil hinter der Kamera entfällt.</summary>
    public void Line(SKPathBuilder path, Vector3 start, Vector3 end)
    {
        Vector3 seenStart = seen(start);
        Vector3 seenEnd = seen(end);
        if (seenStart.Z < NearPlane && seenEnd.Z < NearPlane)
        {
            return;
        }

        if (seenStart.Z < NearPlane)
        {
            seenStart = cut(seenStart, seenEnd);
        }
        else if (seenEnd.Z < NearPlane)
        {
            seenEnd = cut(seenEnd, seenStart);
        }

        path.MoveTo(projectSeen(seenStart));
        path.LineTo(projectSeen(seenEnd));
    }

    /// <summary>Linienzug vor der Kamera.</summary>
    public void Lines(SKPathBuilder path, ReadOnlySpan<Vector3> places)
    {
        for (int place = 0; place < places.Length; place++)
        {
            SKPoint point = Project(places[place]);
            if (place == 0)
            {
                path.MoveTo(point);
            }
            else
            {
                path.LineTo(point);
            }
        }
    }

    /// <summary>Weiche Kurve durch Orte.</summary>
    public void Curve(SKPathBuilder path, ReadOnlySpan<Vector3> places)
    {
        const int StepsPerPart = 8;
        path.MoveTo(Project(places[0]));
        for (int part = 0; part < places.Length - 1; part++)
        {
            Vector3 before = places[Math.Max(0, part - 1)];
            Vector3 after = places[Math.Min(places.Length - 1, part + 2)];
            for (int step = 1; step <= StepsPerPart; step++)
            {
                path.LineTo(Project(along(before, places[part], places[part + 1], after, step / (float)StepsPerPart)));
            }
        }
    }

    /// <summary>Gefüllte Fläche, an der Bildebene beschnitten.</summary>
    public void Face(SKPathBuilder path, ReadOnlySpan<Vector3> corners)
    {
        bool isFirst = true;
        for (int corner = 0; corner < corners.Length; corner++)
        {
            Vector3 own = seen(corners[corner]);
            Vector3 next = seen(corners[(corner + 1) % corners.Length]);
            if (own.Z >= NearPlane)
            {
                extend(path, projectSeen(own), ref isFirst);
            }

            if (own.Z >= NearPlane != next.Z >= NearPlane)
            {
                extend(path, projectSeen(own.Z < NearPlane ? cut(own, next) : cut(next, own)), ref isFirst);
            }
        }

        if (!isFirst)
        {
            path.Close();
        }
    }

    private static void extend(SKPathBuilder path, SKPoint point, ref bool isFirst)
    {
        if (isFirst)
        {
            path.MoveTo(point);
            isFirst = false;
        }
        else
        {
            path.LineTo(point);
        }
    }

    private static Vector3 along(Vector3 before, Vector3 start, Vector3 end, Vector3 after, float share)
    {
        float square = share * share;
        return 0.5f * ((2f * start) + ((end - before) * share) + (((2f * before) - (5f * start) + (4f * end) - after) * square) + (((3f * start) - before - (3f * end) + after) * square * share));
    }

    private static Vector3 cut(Vector3 behind, Vector3 visible) => Vector3.Lerp(behind, visible, (NearPlane - behind.Z) / (visible.Z - behind.Z));

    private Vector3 seen(Vector3 place)
    {
        Vector3 offset = place - _place;
        return new Vector3(Vector3.Dot(offset, _right), Vector3.Dot(offset, _up), Vector3.Dot(offset, _forward));
    }

    private SKPoint projectSeen(Vector3 place)
    {
        float scale = _focalLength / MathF.Max(NearPlane, place.Z);
        return new SKPoint(_center.X + (place.X * scale), _center.Y - (place.Y * scale));
    }
}
