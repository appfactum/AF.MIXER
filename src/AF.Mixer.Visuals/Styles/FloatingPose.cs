using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Lage eines flachen Gegenstands, der über spiegelndem Boden schwebt (Kassette, CD): Mittelpunkt und gedrehte Achsen,
/// dazu die Kamera dieses Raums. Ursprung ist die Bildmitte, Einheiten wie Pixel in dieser Tiefe; Y zeigt nach unten, Z in
/// die Tiefe.
/// </summary>
internal readonly struct FloatingPose
{
    /// <summary>Brennweite der Kamera.</summary>
    public const float Focus = 1_900f;

    /// <summary>Höhe des Bodens.</summary>
    public const float FloorY = 322f;

    private const float EyeX = 960f;
    private const float EyeY = 440f;

    private readonly (float X, float Y, float Z) _across;
    private readonly (float X, float Y, float Z) _down;
    private readonly (float X, float Y, float Z) _inward;

    private FloatingPose(float turn, float nod, float lean, float height, float depth, bool isSideB)
    {
        (float turnSine, float turnCosine) = MathF.SinCos(turn);
        (float nodSine, float nodCosine) = MathF.SinCos(nod);
        (float leanSine, float leanCosine) = MathF.SinCos(lean);
        _across = rotate(leanCosine, leanSine, 0f);
        _down = rotate(-leanSine, leanCosine, 0f);
        _inward = rotate(0f, 0f, 1f);
        X = 0f;
        Y = height;
        Z = depth;
        ParallaxX = _inward.X;
        ParallaxY = _inward.Y;
        IsSideB = isSideB;

        (float, float, float) rotate(float x, float y, float z)
        {
            (float noddedY, float noddedZ) = ((y * nodCosine) - (z * nodSine), (y * nodSine) + (z * nodCosine));
            return ((x * turnCosine) + (noddedZ * turnSine), noddedY, (noddedZ * turnCosine) - (x * turnSine));
        }
    }

    /// <summary>Mitte, waagerecht.</summary>
    public float X { get; }

    /// <summary>Mitte, senkrecht.</summary>
    public float Y { get; }

    /// <summary>Mitte, Tiefe.</summary>
    public float Z { get; }

    /// <summary>Wie weit sich Tieferliegendes seitlich verschiebt.</summary>
    public float ParallaxX { get; }

    /// <summary>Wie weit sich Tieferliegendes senkrecht verschiebt.</summary>
    public float ParallaxY { get; }

    /// <summary>Ob die zweite Seite zu sehen ist.</summary>
    public bool IsSideB { get; }

    /// <summary>Bildpunkt eines Punkts im Raum; gespiegelt = sein Spiegelbild im Boden.</summary>
    public static SKPoint Project(float x, float y, float z, bool isMirrored)
    {
        float scale = Focus / (Focus + z);
        return new SKPoint(EyeX + (x * scale), EyeY + ((isMirrored ? (2f * FloorY) - y : y) * scale));
    }

    /// <summary>Schwebt, pendelt und dreht sich alle acht Takte auf die andere Seite; der Bassschlag stößt es nach vorn.</summary>
    public static FloatingPose At(VisualScene scene, float height, float depth)
    {
        const double SideBeats = 32.0;
        const double TurnBeats = 4.0;
        double side = Math.Floor(scene.Beat / SideBeats);
        float turning = (float)Math.Clamp(((scene.Beat - (side * SideBeats)) - (SideBeats - TurnBeats)) / TurnBeats, 0.0, 1.0);
        turning = turning * turning * (3f - (2f * turning));
        float turn = turning * MathF.PI;
        bool isSideB = (long)side % 2 == 1;
        if (turning > 0.5f)
        {
            turn -= MathF.PI;
            isSideB = !isSideB;
        }

        // Beim Wenden ruht das Pendeln kurz, damit immer eine der beiden Seiten vorn liegt.
        float calm = 1f - MathF.Sin(turning * MathF.PI);
        return new FloatingPose(
            turn + ((float)Math.Sin(scene.Time * 0.55) * 0.52f * calm), 0.09f + ((float)Math.Sin(scene.Time * 0.41) * 0.13f), (float)Math.Sin((scene.Time * 0.33) + 1.0) * 0.07f,
            height + ((float)Math.Sin(scene.Time * 0.9) * 14f), depth - (46f * scene.Kick), isSideB);
    }

    /// <summary>Abbildung einer Ebene des Gegenstands (Tiefe entlang ihrer Dicke) auf das Bild.</summary>
    public SKMatrix Plane(float depth, bool isMirrored)
    {
        float originX = X + (_inward.X * depth);
        float originY = Y + (_inward.Y * depth);
        float originZ = Z + (_inward.Z * depth);
        float direction = isMirrored ? -1f : 1f;
        originY = isMirrored ? (2f * FloorY) - originY : originY;
        return new SKMatrix(
            _across.X + (EyeX * _across.Z / Focus), _down.X + (EyeX * _down.Z / Focus), originX + (EyeX * (1f + (originZ / Focus))),
            (_across.Y * direction) + (EyeY * _across.Z / Focus), (_down.Y * direction) + (EyeY * _down.Z / Focus), originY + (EyeY * (1f + (originZ / Focus))),
            _across.Z / Focus, _down.Z / Focus, 1f + (originZ / Focus));
    }
}
