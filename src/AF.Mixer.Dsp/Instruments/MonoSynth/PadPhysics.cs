namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>Form der Erhebung im Physik-Modus des Pads.</summary>
public enum PadBumpShape
{
    /// <summary>Rund (weicher Glockenhügel).</summary>
    Round,

    /// <summary>Kegel: gleichmäßige Steigung bis zur Spitze.</summary>
    Cone,

    /// <summary>Schale: flach in der Mitte, steiler zum Rand.</summary>
    Bowl,

    /// <summary>Plateau: flache Kuppe mit steilen Flanken.</summary>
    Plateau,
}

/// <summary>Was am Rand des Pads geschieht.</summary>
public enum PadWallMode
{
    /// <summary>Die Kugel prallt von den Wänden ab.</summary>
    Bounce,

    /// <summary>Keine Wände: die Kugel kommt auf der Gegenseite wieder herein (wie bei alten Automatenspielen).</summary>
    Wrap,
}

/// <summary>
/// Physik-Modus des Pads nach dem Vorbild von Korg Kaoss Physics: Eine Kugel rollt über eine Fläche mit einer
/// Erhebung (Hügel) oder Senke (Mulde), wird durch Reibung langsamer und prallt von den Wänden ab. Ihre Lage steuert X
/// und Y des Pads. Anstoßen durch Schnippen mit der Maus oder bei jeder neuen Note.
/// </summary>
public sealed class PadPhysicsSettings
{
    /// <summary>Physik-Modus eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Höhe der Erhebung −1 … +1 (negativ = Mulde, zieht die Kugel an; positiv = Hügel, stößt sie ab).</summary>
    public double BumpHeight { get; set; } = -0.5;

    /// <summary>Lage der Erhebung waagerecht 0 … 1.</summary>
    public double BumpX { get; set; } = 0.5;

    /// <summary>Lage der Erhebung senkrecht 0 … 1.</summary>
    public double BumpY { get; set; } = 0.5;

    /// <summary>Radius der Erhebung 0,1 … 1,5 (in Pad-Breiten).</summary>
    public double BumpRadius { get; set; } = 0.7;

    /// <summary>Form der Flanken.</summary>
    public PadBumpShape BumpShape { get; set; } = PadBumpShape.Round;

    /// <summary>Reibung 0 … 1 (0 = rollt ewig, 1 = bleibt fast sofort liegen).</summary>
    public double Friction { get; set; } = 0.25;

    /// <summary>Ränder.</summary>
    public PadWallMode Walls { get; set; } = PadWallMode.Bounce;

    /// <summary>Sprungkraft der Wände 0 … 1 (1 = verlustlos).</summary>
    public double Bounciness { get; set; } = 0.75;

    /// <summary>Jede neue Note stößt die Kugel an.</summary>
    public bool IsLaunchedOnNote { get; set; }

    /// <summary>Stärke des Anstoßes 0 … 1.</summary>
    public double LaunchSpeed { get; set; } = 0.5;

    /// <summary>Richtung des Anstoßes in Grad (0 = nach rechts, 90 = nach oben).</summary>
    public double LaunchAngleDegrees { get; set; } = 60.0;

    /// <summary>Zufällige Streuung der Richtung 0 … 1 (1 = beliebige Richtung).</summary>
    public double LaunchSpread { get; set; }

    /// <summary>Kopie.</summary>
    public PadPhysicsSettings Clone() => (PadPhysicsSettings)MemberwiseClone();

    /// <summary>Begrenzt alle Werte.</summary>
    public PadPhysicsSettings Normalize()
    {
        BumpHeight = Clamp(BumpHeight, -1.0, 1.0, -0.5);
        BumpX = Clamp(BumpX, 0.0, 1.0, 0.5);
        BumpY = Clamp(BumpY, 0.0, 1.0, 0.5);
        BumpRadius = Clamp(BumpRadius, 0.1, 1.5, 0.7);
        Friction = Clamp(Friction, 0.0, 1.0, 0.25);
        Bounciness = Clamp(Bounciness, 0.0, 1.0, 0.75);
        LaunchSpeed = Clamp(LaunchSpeed, 0.0, 1.0, 0.5);
        LaunchAngleDegrees = Clamp(LaunchAngleDegrees, 0.0, 360.0, 60.0);
        LaunchSpread = Clamp(LaunchSpread, 0.0, 1.0, 0.0);
        if (!Enum.IsDefined(BumpShape))
        {
            BumpShape = PadBumpShape.Round;
        }

        if (!Enum.IsDefined(Walls))
        {
            Walls = PadWallMode.Bounce;
        }

        return this;
    }

    private static double Clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
}

/// <summary>
/// Die rollende Kugel des Physik-Modus. Reine Rechnung ohne Oberfläche: die Ansicht ruft <see cref="Step"/> einmal pro
/// Bild auf, beim Ziehen <see cref="Hold"/>. Gleiche Eingaben ergeben dieselbe Bahn (fester Zufalls-Startwert).
/// </summary>
public sealed class PadPhysicsBall
{
    private const double MaximumStepSeconds = 0.002;
    private const double MaximumSpeed = 6.0;
    private const double SlopeForce = 9.0;
    private const double FrictionRate = 5.0;
    private const double RestSpeed = 0.002;
    private const double HoldSmoothing = 0.35;
    private uint _randomState;

    /// <summary>Erzeugt die Kugel in der Mitte.</summary>
    public PadPhysicsBall(uint seed = 0x9E37_79B9u)
    {
        _randomState = seed == 0 ? 1u : seed;
    }

    /// <summary>Lage waagerecht 0 … 1.</summary>
    public double X { get; private set; } = 0.5;

    /// <summary>Lage senkrecht 0 … 1.</summary>
    public double Y { get; private set; } = 0.5;

    /// <summary>Geschwindigkeit waagerecht (Pad-Breiten je Sekunde).</summary>
    public double VelocityX { get; private set; }

    /// <summary>Geschwindigkeit senkrecht.</summary>
    public double VelocityY { get; private set; }

    /// <summary>Wird gerade mit der Maus gehalten.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>Die Kugel bewegt sich (oder liegt nicht in Ruhe auf einer Flanke).</summary>
    public bool IsMoving { get; private set; }

    /// <summary>Abstand von der Mitte 0 … 1 (1 = Ecke).</summary>
    public double Distance => Math.Min(1.0, Math.Sqrt(((X - 0.5) * (X - 0.5)) + ((Y - 0.5) * (Y - 0.5))) / Math.Sqrt(0.5));

    /// <summary>Winkel um die Mitte 0 … 1 (0 = rechts, gegen den Uhrzeigersinn).</summary>
    public double Angle
    {
        get
        {
            double angle = Math.Atan2(Y - 0.5, X - 0.5) / (2.0 * Math.PI);
            return angle < 0.0 ? angle + 1.0 : angle;
        }
    }

    /// <summary>Setzt die Kugel ohne Bewegung (z. B. auf die gespeicherte Pad-Lage).</summary>
    public void Place(double x, double y)
    {
        X = Math.Clamp(x, 0.0, 1.0);
        Y = Math.Clamp(y, 0.0, 1.0);
        VelocityX = 0.0;
        VelocityY = 0.0;
        IsMoving = true;
    }

    /// <summary>Weckt eine ruhende Kugel (die Fläche wurde verändert).</summary>
    public void Wake() => IsMoving = true;

    /// <summary>Die Maus hält die Kugel: sie folgt dem Zeiger, die Geschwindigkeit wird für das Schnippen gemerkt.</summary>
    public void Hold(double x, double y, double seconds)
    {
        x = Math.Clamp(x, 0.0, 1.0);
        y = Math.Clamp(y, 0.0, 1.0);
        if (IsHeld && seconds > 1e-4)
        {
            double velocityX = (x - X) / seconds;
            double velocityY = (y - Y) / seconds;
            VelocityX += (velocityX - VelocityX) * HoldSmoothing;
            VelocityY += (velocityY - VelocityY) * HoldSmoothing;
        }
        else if (!IsHeld)
        {
            VelocityX = 0.0;
            VelocityY = 0.0;
        }

        X = x;
        Y = y;
        IsHeld = true;
        IsMoving = true;
    }

    /// <summary>Losgelassen: die Kugel rollt mit der Geschwindigkeit der letzten Bewegung weiter (Schnippen).</summary>
    public void Release()
    {
        IsHeld = false;
        LimitSpeed();
        IsMoving = true;
    }

    /// <summary>Stößt die Kugel in die eingestellte Richtung an (neue Note).</summary>
    public void Launch(PadPhysicsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        double spread = (NextUnit() - 0.5) * settings.LaunchSpread * 2.0 * Math.PI;
        double angle = (settings.LaunchAngleDegrees * Math.PI / 180.0) + spread;
        double speed = 0.3 + (settings.LaunchSpeed * 3.7);
        VelocityX = Math.Cos(angle) * speed;
        VelocityY = Math.Sin(angle) * speed;
        IsMoving = true;
    }

    /// <summary>Rechnet die Bewegung über <paramref name="seconds"/> weiter; liefert, ob sich die Lage geändert hat.</summary>
    public bool Step(PadPhysicsSettings settings, double seconds)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (IsHeld || !IsMoving || !(seconds > 0.0))
        {
            return false;
        }

        double startX = X;
        double startY = Y;
        double remaining = Math.Min(seconds, 0.1);
        double damping = settings.Friction * FrictionRate;
        while (remaining > 1e-9)
        {
            double step = Math.Min(MaximumStepSeconds, remaining);
            remaining -= step;
            (double forceX, double forceY) = Force(settings, X, Y);
            VelocityX += forceX * step;
            VelocityY += forceY * step;
            double decay = Math.Exp(-damping * step);
            VelocityX *= decay;
            VelocityY *= decay;
            LimitSpeed();
            X += VelocityX * step;
            Y += VelocityY * step;
            ApplyWalls(settings);
        }

        // In Ruhe: langsam und kaum noch von der Stelle (Boden einer Mulde, an eine Wand gedrückt).
        double speed = Math.Sqrt((VelocityX * VelocityX) + (VelocityY * VelocityY));
        double moved = Math.Sqrt(((X - startX) * (X - startX)) + ((Y - startY) * (Y - startY)));
        if (speed < RestSpeed && moved < RestSpeed * Math.Min(seconds, 0.1))
        {
            VelocityX = 0.0;
            VelocityY = 0.0;
            IsMoving = false;
        }

        return Math.Abs(X - startX) > 1e-9 || Math.Abs(Y - startY) > 1e-9;
    }

    /// <summary>Höhe der Fläche an einer Stelle (−1 … +1), für die Anzeige.</summary>
    public static double HeightAt(PadPhysicsSettings settings, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(settings);
        double distance = Math.Sqrt(((x - settings.BumpX) * (x - settings.BumpX)) + ((y - settings.BumpY) * (y - settings.BumpY))) / settings.BumpRadius;
        return settings.BumpHeight * Profile(settings.BumpShape, distance).Height;
    }

    // Hangabtrieb: −Steigung der Fläche (Hügel schiebt weg, Mulde zieht an).
    private static (double X, double Y) Force(PadPhysicsSettings settings, double x, double y)
    {
        double deltaX = x - settings.BumpX;
        double deltaY = y - settings.BumpY;
        double length = Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
        if (length < 1e-6 || settings.BumpHeight == 0.0)
        {
            return (0.0, 0.0);
        }

        double slope = settings.BumpHeight * Profile(settings.BumpShape, length / settings.BumpRadius).Slope / settings.BumpRadius;
        double magnitude = -slope * SlopeForce;
        return (magnitude * deltaX / length, magnitude * deltaY / length);
    }

    // Höhe (1 in der Mitte, 0 am Rand) und Ableitung nach dem Abstand (in Radien).
    private static (double Height, double Slope) Profile(PadBumpShape shape, double distance)
    {
        if (distance >= 1.0)
        {
            return (0.0, 0.0);
        }

        switch (shape)
        {
            case PadBumpShape.Cone:
                return (1.0 - distance, -1.0);
            case PadBumpShape.Bowl:
                return (1.0 - (distance * distance), -2.0 * distance);
            case PadBumpShape.Plateau:
                if (distance < 0.6)
                {
                    return (1.0, 0.0);
                }

                double edge = (distance - 0.6) / 0.4;
                return (0.5 * (1.0 + Math.Cos(Math.PI * edge)), -0.5 * Math.PI * Math.Sin(Math.PI * edge) / 0.4);
            default:
                return (0.5 * (1.0 + Math.Cos(Math.PI * distance)), -0.5 * Math.PI * Math.Sin(Math.PI * distance));
        }
    }

    private void ApplyWalls(PadPhysicsSettings settings)
    {
        if (settings.Walls == PadWallMode.Wrap)
        {
            X -= Math.Floor(X);
            Y -= Math.Floor(Y);
            return;
        }

        double bounce = settings.Bounciness;
        if (X < 0.0)
        {
            X = Math.Min(1.0, -X * bounce);
            VelocityX = Math.Abs(VelocityX) * bounce;
        }
        else if (X > 1.0)
        {
            X = Math.Max(0.0, 1.0 - ((X - 1.0) * bounce));
            VelocityX = -Math.Abs(VelocityX) * bounce;
        }

        if (Y < 0.0)
        {
            Y = Math.Min(1.0, -Y * bounce);
            VelocityY = Math.Abs(VelocityY) * bounce;
        }
        else if (Y > 1.0)
        {
            Y = Math.Max(0.0, 1.0 - ((Y - 1.0) * bounce));
            VelocityY = -Math.Abs(VelocityY) * bounce;
        }
    }

    private void LimitSpeed()
    {
        double speed = Math.Sqrt((VelocityX * VelocityX) + (VelocityY * VelocityY));
        if (speed > MaximumSpeed)
        {
            VelocityX *= MaximumSpeed / speed;
            VelocityY *= MaximumSpeed / speed;
        }
    }

    private double NextUnit()
    {
        _randomState ^= _randomState << 13;
        _randomState ^= _randomState >> 17;
        _randomState ^= _randomState << 5;
        return _randomState / 4_294_967_296.0;
    }
}
