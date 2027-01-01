using System.Numerics;
using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Lage eines Schuhs. Winkel in Grad, Längen in Metern der Szene (ein Schuh ist rund 1,2 lang).</summary>
/// <param name="Across">Ort nach rechts.</param>
/// <param name="Near">Ort zum Betrachter hin (0 = Mitte der Tanzfläche).</param>
/// <param name="Lift">Abstand des tiefsten Punkts vom Boden.</param>
/// <param name="Yaw">Drehung um die Hochachse: 0 = Spitze zum Betrachter, 90 = nach rechts.</param>
/// <param name="Pitch">Neigung: positiv = Spitze nach oben, negativ = auf der Spitze.</param>
/// <param name="Roll">Drehung in der Bildebene, zuletzt (180 = Sohle nach oben).</param>
internal readonly record struct SneakerPose(float Across, float Near, float Lift, float Yaw, float Pitch, float Roll)
{
    /// <summary>Lage zwischen zwei anderen.</summary>
    public static SneakerPose Blend(SneakerPose first, SneakerPose second, float share) => new(
        between(first.Across, second.Across, share), between(first.Near, second.Near, share), between(first.Lift, second.Lift, share),
        between(first.Yaw, second.Yaw, share), between(first.Pitch, second.Pitch, share), between(first.Roll, second.Roll, share));

    private static float between(float first, float second, float share) => first + ((second - first) * share);
}

/// <summary>
/// Hoher Turnschuh als räumliches Modell, gezeichnet nur mit Linien: Aus der Lage folgt für jedes Bild neu, welche
/// Kanten und welcher Umriss zu sehen sind. Deshalb stimmt er aus jeder Richtung, auch kopfüber im Headspin.
/// </summary>
internal sealed class NeonSneaker
{
    private const int StationCount = 45;
    private const int RingCount = 28;
    private const int HalfRing = RingCount / 2;
    private const float ShoeLength = 1.22f;

    // Stellen auf dem Querschnitt (von der Mitte der Sohle über die Außenseite nach oben).
    private const int SoleBottom = 2;
    private const int SoleTop = 4;
    private const int UpperRim = 11;

    // Gemeinsam für alle Schuhe: Punkte in Ruhelage. Der linke Schuh ist das Spiegelbild des rechten.
    private static readonly Vector3[] s_model = createModel();

    private readonly Vector3[] _places = new Vector3[StationCount * RingCount];
    private readonly Vector3[] _normals = new Vector3[StationCount * RingCount];
    private readonly float[] _facing = new float[StationCount * RingCount];
    private readonly SKPoint[] _points = new SKPoint[StationCount * RingCount];
    private Matrix4x4 _turn;
    private Vector3 _origin;
    private bool _isLeft;
    private bool _isMirrored;
    private RoadCamera _camera;

    /// <summary>Mitte des Schuhs in der Szene.</summary>
    public Vector3 Center { get; private set; }

    /// <summary>Bereich im Bild.</summary>
    public SKRect Bounds { get; private set; }

    /// <summary>Stellt den Schuh auf und rechnet ihn ins Bild.</summary>
    /// <param name="pose">Lage.</param>
    /// <param name="isLeft">True für den linken Schuh.</param>
    /// <param name="floorDepth">Entfernung der Tanzfläche.</param>
    /// <param name="camera">Kamera.</param>
    /// <param name="eye">Ort der Kamera.</param>
    /// <param name="isMirrored">True: Spiegelbild im Boden.</param>
    public void Place(SneakerPose pose, bool isLeft, float floorDepth, in RoadCamera camera, Vector3 eye, bool isMirrored)
    {
        const float Degree = MathF.PI / 180f;
        _camera = camera;
        _isLeft = isLeft;
        _isMirrored = isMirrored;

        // Das Modell zeigt mit der Spitze nach −Z, also zum Betrachter.
        _turn = Matrix4x4.CreateRotationX(pose.Pitch * Degree) * Matrix4x4.CreateRotationY(-pose.Yaw * Degree) * Matrix4x4.CreateRotationZ(-pose.Roll * Degree);
        float lowest = float.MaxValue;
        for (int vertex = 0; vertex < _places.Length; vertex++)
        {
            _places[vertex] = Vector3.Transform(own(s_model[vertex]), _turn);
            lowest = MathF.Min(lowest, _places[vertex].Y);
        }

        _origin = new Vector3(pose.Across, pose.Lift - lowest, floorDepth - pose.Near);
        float left = float.MaxValue;
        float top = float.MaxValue;
        float right = float.MinValue;
        float bottom = float.MinValue;
        for (int vertex = 0; vertex < _places.Length; vertex++)
        {
            Vector3 place = _places[vertex] + _origin;
            if (isMirrored)
            {
                place.Y = -place.Y;
            }

            _places[vertex] = place;
            SKPoint point = camera.Project(place);
            _points[vertex] = point;
            left = MathF.Min(left, point.X);
            right = MathF.Max(right, point.X);
            top = MathF.Min(top, point.Y);
            bottom = MathF.Max(bottom, point.Y);
        }

        Bounds = new SKRect(left, top, right, bottom);
        Center = Vector3.Transform(new Vector3(0f, 0.3f, 0f), _turn) + _origin;

        // Links und Spiegelbild kehren den Umlaufsinn um, beides zusammen hebt sich auf.
        measureNormals(eye, isLeft != isMirrored ? 1f : -1f);
    }

    /// <summary>Fläche des Schuhs: verdeckt, was hinter ihm liegt.</summary>
    public void AddBody(SKPathBuilder path)
    {
        for (int station = 0; station < StationCount - 1; station++)
        {
            for (int ring = 0; ring < RingCount; ring++)
            {
                int next = (ring + 1) % RingCount;
                int first = indexOf(station, ring);
                int second = indexOf(station + 1, ring);
                int third = indexOf(station + 1, next);
                int fourth = indexOf(station, next);
                if (_facing[first] + _facing[second] + _facing[third] + _facing[fourth] <= 0f)
                {
                    continue;
                }

                path.MoveTo(_points[first]);
                path.LineTo(_points[second]);
                path.LineTo(_points[third]);
                path.LineTo(_points[fourth]);
                path.Close();
            }
        }
    }

    /// <summary>Umriss: die Linie, an der sich die Oberfläche vom Betrachter abwendet.</summary>
    public void AddContour(SKPathBuilder path)
    {
        Span<SKPoint> crossings = stackalloc SKPoint[4];
        for (int station = 0; station < StationCount - 1; station++)
        {
            for (int ring = 0; ring < RingCount; ring++)
            {
                int next = (ring + 1) % RingCount;
                ReadOnlySpan<int> corners = [indexOf(station, ring), indexOf(station + 1, ring), indexOf(station + 1, next), indexOf(station, next)];
                int count = 0;
                for (int corner = 0; corner < 4; corner++)
                {
                    int start = corners[corner];
                    int end = corners[(corner + 1) % 4];
                    if (_facing[start] > 0f != _facing[end] > 0f)
                    {
                        float share = _facing[start] / (_facing[start] - _facing[end]);
                        crossings[count++] = new SKPoint(
                            _points[start].X + ((_points[end].X - _points[start].X) * share), _points[start].Y + ((_points[end].Y - _points[start].Y) * share));
                    }
                }

                for (int crossing = 0; crossing + 1 < count; crossing += 2)
                {
                    path.MoveTo(crossings[crossing]);
                    path.LineTo(crossings[crossing + 1]);
                }
            }
        }
    }

    /// <summary>Kräftige Kanten: Sohle, Schaft, Zehenkappe.</summary>
    public void AddEdges(SKPathBuilder path)
    {
        for (int side = 0; side < 2; side++)
        {
            addAlong(path, 0f, 1f, 30, share => (share, SoleTop), side);
            addAlong(path, 0f, 1f, 30, share => (share, SoleBottom), side);
            addAlong(path, 0.03f, 0.43f, 14, share => (share, UpperRim), side);
            addAlong(path, 0f, 1f, 14, share => (0.79f - (0.05f * share * share), SoleTop + (share * (HalfRing - SoleTop))), side);
        }
    }

    /// <summary>Feine Linien: Schnürung, Fersenkappe, Nähte.</summary>
    public void AddDetails(SKPathBuilder path)
    {
        const int LaceCount = 6;
        for (int side = 0; side < 2; side++)
        {
            // Lochleiste neben der Zunge und Naht hinunter zur Sohle.
            addAlong(path, 0f, 1f, 14, share => (0.40f + (0.31f * share), 10.1f + (0.6f * share)), side);
            addAlong(path, 0f, 1f, 12, share => (0.40f + (0.12f * share) + (0.10f * share * share), 10.1f - (6.1f * share)), side);

            // Polster am Schaft und Schwung an der Seite.
            addAlong(path, 0.05f, 0.40f, 12, share => (share, 8.6f - (0.7f * MathF.Sin((share - 0.05f) / 0.35f * MathF.PI))), side);
            addAlong(path, 0f, 1f, 14, share => (0.24f + (0.34f * share), 4.9f + (2.6f * share * share)), side);

            // Ösen und Luftlöcher.
            for (int eyelet = 0; eyelet < LaceCount; eyelet++)
            {
                addDot(path, 0.44f + (eyelet * 0.045f), 10.0f, side);
            }

            // Fersenkappe.
            addAlong(path, 0f, 1f, 12, share => (0.25f - (0.13f * share), SoleTop + (6.2f * share)), side);
        }

        // Dicke Schnürsenkel im Zickzack über die Zunge.
        for (int lace = 0; lace < LaceCount; lace++)
        {
            float start = 0.435f + (lace * 0.047f);
            int direction = lace % 2;
            addAcross(path, start, start + 0.03f, direction);
        }

        addAcross(path, 0.725f, 0.725f, 0);
    }

    /// <summary>Lose Schnürsenkel und Zunge, die über den Schaft hinausragen.</summary>
    /// <param name="path">Ziel.</param>
    /// <param name="swing">Schwung der Enden −1 … 1.</param>
    public void AddTongue(SKPathBuilder path, float swing)
    {
        // Zunge: steht vorn aus dem Schaft.
        ReadOnlySpan<Vector3> tongue =
        [
            new(-0.12f, 0.72f, -0.02f), new(-0.13f, 0.88f, -0.03f), new(-0.09f, 0.95f, -0.045f), new(0.09f, 0.95f, -0.045f), new(0.13f, 0.88f, -0.03f), new(0.12f, 0.72f, -0.02f),
        ];
        addCurve(path, tongue);
        for (int side = -1; side <= 1; side += 2)
        {
            ReadOnlySpan<Vector3> lace =
            [
                new(side * 0.05f, 0.69f, -0.12f), new(side * 0.17f, 0.75f, -0.19f), new(side * 0.25f, 0.62f + (0.06f * swing), -0.22f), new(side * 0.22f, 0.46f + (0.10f * swing), -0.25f - (0.05f * swing)),
            ];
            addCurve(path, lace);
        }
    }

    private static int indexOf(int station, int ring) => (station * RingCount) + ring;

    // Querschnitt für Querschnitt von der Ferse zur Spitze; X = seitlich, Y = oben, Z = vorn (negativ).
    private static Vector3[] createModel()
    {
        Vector3[] model = new Vector3[StationCount * RingCount];
        Span<Vector2> half = stackalloc Vector2[HalfRing + 1];
        for (int station = 0; station < StationCount; station++)
        {
            // Zu den Enden hin dichter, dort krümmt sich die Form am stärksten.
            float share = 0.5f - (0.5f * MathF.Cos(MathF.PI * station / (StationCount - 1f)));
            float heel = MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow(1f - MathF.Min(1f, share / 0.17f), 2f)));
            float toe = MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow(1f - MathF.Min(1f, (1f - share) / 0.27f), 2f)));
            float roundness = heel * toe;
            float width = (0.175f + (0.055f * bump(share, 0.70f, 0.34f)) - (0.018f * bump(share, 0.40f, 0.18f))) * roundness;

            // Die Spitze steigt leicht an.
            float spring = 0.075f * MathF.Pow(MathF.Max(0f, (share - 0.68f) / 0.32f), 2f);
            float sole = spring + 0.125f;

            // Die Zehenkappe fällt rund zur Sohle ab.
            float height = sole + ((heightAt(share) - sole) * (share < 0.6f ? 1f : MathF.Pow(toe, 0.75f)));
            float upperWidth = MathF.Max(0f, width - (0.022f * roundness));
            float topWidth = upperWidth * (share < 0.45f ? 0.80f : 0.80f - (0.22f * smooth((share - 0.45f) / 0.2f)));
            half[0] = new Vector2(0f, spring);
            half[1] = new Vector2(width * 0.6f, spring);
            half[2] = new Vector2(width * 0.96f, spring + 0.008f);
            half[3] = new Vector2(width, spring + 0.07f);
            half[4] = new Vector2(width * 0.99f, sole);
            for (int step = 5; step <= UpperRim; step++)
            {
                float rise = (step - 4f) / (UpperRim - 4f);
                float bulge = 0.022f * MathF.Sin(rise * MathF.PI) * roundness;
                float across = upperWidth + ((topWidth - upperWidth) * rise * rise) + bulge;
                half[step] = new Vector2(across, sole + ((height - sole) * MathF.Sin(rise * MathF.PI * 0.5f)));
            }

            // Oben gewölbt; im Schaft fast flach.
            float dome = share < 0.42f ? 0.004f : 0.05f * smooth((share - 0.42f) / 0.15f) * roundness;
            half[12] = new Vector2(topWidth * 0.72f, height + (dome * 0.6f));
            half[13] = new Vector2(topWidth * 0.38f, height + (dome * 0.9f));
            half[14] = new Vector2(0f, height + dome);

            // Der Schaft neigt sich oben leicht nach hinten, über der Ferse ist er eingezogen.
            float along = (0.5f - share) * ShoeLength;
            for (int ring = 0; ring < RingCount; ring++)
            {
                Vector2 place = ring <= HalfRing ? half[ring] : half[RingCount - ring] * new Vector2(-1f, 1f);
                float shaft = MathF.Max(0f, place.Y - 0.35f) * (share < 0.5f ? 0.10f : 0f);
                float tuck = 0.055f * bump(place.Y, 0.46f, 0.17f) * smooth(1f - (share / 0.22f));
                model[indexOf(station, ring)] = new Vector3(place.X, place.Y, along + shaft - tuck);
            }
        }

        return model;

        static float heightAt(float share)
        {
            const float Shaft = 0.78f;
            const float Instep = 0.36f;
            const float Toe = 0.29f;
            if (share < 0.42f)
            {
                return Shaft + 0.02f - (0.06f * MathF.Sin(share / 0.42f * MathF.PI));
            }

            float middle = share < 0.73f ? Shaft + 0.02f + ((Instep - Shaft - 0.02f) * MathF.Pow(smooth((share - 0.42f) / 0.31f), 0.85f)) : Instep + ((Toe - Instep) * smooth((share - 0.73f) / 0.12f));
            return middle;
        }

        static float bump(float value, float center, float width)
        {
            float distance = (value - center) / width;
            return MathF.Exp(-distance * distance);
        }

        static float smooth(float value)
        {
            float clamped = Math.Clamp(value, 0f, 1f);
            return clamped * clamped * (3f - (2f * clamped));
        }
    }

    private Vector3 own(Vector3 place) => _isLeft ? place with { X = -place.X } : place;

    private void measureNormals(Vector3 eye, float orientation)
    {
        for (int station = 0; station < StationCount; station++)
        {
            int before = Math.Max(0, station - 1);
            int after = Math.Min(StationCount - 1, station + 1);
            for (int ring = 0; ring < RingCount; ring++)
            {
                int vertex = indexOf(station, ring);
                Vector3 along = _places[indexOf(after, ring)] - _places[indexOf(before, ring)];
                Vector3 around = _places[indexOf(station, (ring + 1) % RingCount)] - _places[indexOf(station, (ring + RingCount - 1) % RingCount)];
                Vector3 normal = Vector3.Cross(around, along) * orientation;
                float length = normal.Length();

                // An Ferse und Spitze läuft der Querschnitt in einer Linie zusammen: Dort zeigt die Fläche nach hinten oder vorn.
                _normals[vertex] = length > 1e-6f ? normal / length : Vector3.Normalize(_places[vertex] - _places[indexOf(station == 0 ? 6 : StationCount - 7, ring)]);
            }
        }

        for (int vertex = 0; vertex < _places.Length; vertex++)
        {
            _facing[vertex] = Vector3.Dot(_normals[vertex], Vector3.Normalize(eye - _places[vertex]));
        }
    }

    // Linie auf der Oberfläche; die abgewandten Teile entfallen.
    private void addAlong(SKPathBuilder path, float start, float end, int stepCount, Func<float, (float Share, float Ring)> placeOf, int side)
    {
        bool isOpen = false;
        for (int step = 0; step <= stepCount; step++)
        {
            (float share, float ring) = placeOf(start + ((end - start) * step / stepCount));
            extend(path, share, side == 0 ? ring : RingCount - ring, ref isOpen);
        }
    }

    private void addDot(SKPathBuilder path, float share, float ring, int side)
    {
        (SKPoint point, float facing) = surfaceAt(share, side == 0 ? ring : RingCount - ring);
        if (facing > 0.12f)
        {
            path.AddCircle(point.X, point.Y, 1.6f);
        }
    }

    private void addAcross(SKPathBuilder path, float start, float end, int direction)
    {
        const int StepCount = 8;
        const float Reach = 3.3f;
        bool isOpen = false;
        for (int step = 0; step <= StepCount; step++)
        {
            float progress = step / (float)StepCount;
            float ring = HalfRing + ((direction == 0 ? 1f : -1f) * Reach * ((2f * progress) - 1f));
            extend(path, start + ((end - start) * progress), ring, ref isOpen);
        }
    }

    private void extend(SKPathBuilder path, float share, float ring, ref bool isOpen)
    {
        (SKPoint point, float facing) = surfaceAt(share, ring);
        if (facing < -0.06f)
        {
            isOpen = false;
        }
        else if (isOpen)
        {
            path.LineTo(point);
        }
        else
        {
            path.MoveTo(point);
            isOpen = true;
        }
    }

    private (SKPoint Point, float Facing) surfaceAt(float share, float ring)
    {
        float station = MathF.Acos(Math.Clamp(1f - (2f * share), -1f, 1f)) / MathF.PI * (StationCount - 1);
        int firstStation = Math.Min((int)station, StationCount - 2);
        float stationShare = station - firstStation;
        int firstRing = (int)MathF.Floor(ring);
        float ringShare = ring - firstRing;
        firstRing %= RingCount;
        int secondRing = (firstRing + 1) % RingCount;
        ReadOnlySpan<(int Vertex, float Weight)> corners =
        [
            (indexOf(firstStation, firstRing), (1f - stationShare) * (1f - ringShare)), (indexOf(firstStation + 1, firstRing), stationShare * (1f - ringShare)),
            (indexOf(firstStation, secondRing), (1f - stationShare) * ringShare), (indexOf(firstStation + 1, secondRing), stationShare * ringShare),
        ];
        float left = 0f;
        float top = 0f;
        float facing = 0f;
        foreach ((int vertex, float weight) in corners)
        {
            left += _points[vertex].X * weight;
            top += _points[vertex].Y * weight;
            facing += _facing[vertex] * weight;
        }

        return (new SKPoint(left, top), facing);
    }

    // Kurve im Raum des Schuhs.
    private void addCurve(SKPathBuilder path, ReadOnlySpan<Vector3> places)
    {
        Span<Vector3> turned = stackalloc Vector3[places.Length];
        for (int place = 0; place < places.Length; place++)
        {
            turned[place] = Vector3.Transform(own(places[place]), _turn) + _origin;
            if (_isMirrored)
            {
                turned[place].Y = -turned[place].Y;
            }
        }

        _camera.Curve(path, turned);
    }
}
