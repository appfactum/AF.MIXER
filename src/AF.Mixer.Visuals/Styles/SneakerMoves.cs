namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Tanzschritte zweier Turnschuhe im Stil des Breakdance. Jede Figur dauert zwei Takte; Schritte sitzen auf dem Schlag
/// und werden dann gehalten. Alles folgt allein aus der Position im Song.
/// </summary>
internal static class SneakerMoves
{
    /// <summary>Länge einer Figur in Schlägen.</summary>
    public const double MoveBeats = 8.0;

    private const double BlendBeats = 0.7;

    // Reihenfolge: Schritte im Stehen, am Boden, in der Luft im Wechsel.
    private static readonly Func<double, float, Pair>[] s_moves = [toprock, sixStep, headspin, heelToe, kickStep, windmill, moonwalk, freezes, jumps, sixStep, flare, freezes];

    // Schlüsselbilder des Toprock: Schritt nach vorn über Kreuz, zurück, Kick zur Seite.
    private static readonly Pair[] s_toprock =
    [
        new(new(-0.62f, 0f, 0f, -52f, 0f, 0f), new(0.62f, 0f, 0f, 52f, 0f, 0f)),
        new(new(-0.50f, -0.15f, 0f, -62f, 0f, 0f), new(-0.10f, 0.45f, 0f, 14f, 18f, 0f)),
        new(new(-1.05f, 0.15f, 0.62f, -72f, 34f, 12f), new(0.42f, 0f, 0f, 58f, 0f, 0f)),
        new(new(0.10f, 0.45f, 0f, -14f, 18f, 0f), new(0.50f, -0.15f, 0f, 62f, 0f, 0f)),
        new(new(-0.42f, 0f, 0f, -58f, 0f, 0f), new(1.05f, 0.15f, 0.62f, 72f, 34f, -12f)),
    ];

    // Posen, die einrasten: ein Fuß am Boden, der andere hoch in der Luft.
    private static readonly Pair[] s_freezes =
    [
        new(new(-0.55f, 0.1f, 0f, -70f, -48f, 0f), new(0.72f, 0f, 0.84f, 78f, 10f, -128f)),
        new(new(-0.95f, 0f, 0.70f, -84f, 0f, 62f), new(0.88f, 0f, 0.80f, 84f, 0f, -150f)),
        new(new(-0.72f, 0f, 0.84f, -78f, 10f, 128f), new(0.55f, 0.1f, 0f, 70f, -48f, 0f)),
        new(new(-0.46f, 0f, 0.86f, -88f, 0f, 176f), new(0.52f, 0f, 0.92f, 88f, 0f, -168f)),
    ];

    /// <summary>Lage beider Schuhe.</summary>
    /// <param name="beat">Position in Schlägen.</param>
    /// <param name="energy">Lautstärke der letzten Zeit 0 … 1; leise Musik tanzt klein.</param>
    public static Pair At(double beat, float energy)
    {
        double position = Math.Max(0.0, beat);
        long section = (long)Math.Floor(position / MoveBeats);
        double inside = position - (section * MoveBeats);
        float size = 0.45f + (0.55f * energy);
        Pair pose = moveOf(section)(inside, size);
        if (section > 0 && inside < BlendBeats)
        {
            // Wie oft sich die vorige Figur gedreht hat, zählt am Wechsel selbst; so springt während der Überblendung nichts.
            Func<double, float, Pair> previous = moveOf(section - 1);
            Pair before = previous(MoveBeats + inside, size);
            Pair end = previous(MoveBeats, size);
            Pair start = moveOf(section)(0.0, size);
            before = new Pair(settled(before.Left, end.Left, start.Left), settled(before.Right, end.Right, start.Right));
            pose = Pair.Blend(before, pose, smooth((float)(inside / BlendBeats)));
        }

        return pose;
    }

    private static Func<double, float, Pair> moveOf(long section) => s_moves[(int)(section % s_moves.Length)];

    // Nach vielen Drehungen den kürzesten Weg in die nächste Figur nehmen, statt alle zurückzudrehen.
    private static SneakerPose settled(SneakerPose pose, SneakerPose end, SneakerPose start) => pose with
    {
        Yaw = pose.Yaw - surplusTurns(end.Yaw, start.Yaw),
        Pitch = pose.Pitch - surplusTurns(end.Pitch, start.Pitch),
        Roll = pose.Roll - surplusTurns(end.Roll, start.Roll),
    };

    private static float surplusTurns(float angle, float target) => 360f * MathF.Round((angle - target) / 360f);

    private static float smooth(float share)
    {
        float clamped = Math.Clamp(share, 0f, 1f);
        return clamped * clamped * (3f - (2f * clamped));
    }

    // Läuft durch Schlüsselbilder: schnell in die nächste Haltung, dann stehen. Wer den Ort wechselt, hebt dabei ab.
    private static Pair through(ReadOnlySpan<Pair> keys, double beat, double stepBeats, float moveShare, float hop)
    {
        double step = beat / stepBeats;
        int index = (int)Math.Floor(step);
        float share = smooth((float)((step - index) / moveShare));
        Pair from = keys[(index + keys.Length - 1) % keys.Length];
        Pair to = keys[index % keys.Length];
        return new Pair(stride(from.Left, to.Left), stride(from.Right, to.Right));

        SneakerPose stride(SneakerPose start, SneakerPose end)
        {
            float distance = Math.Min(1f, Math.Abs(end.Across - start.Across) + Math.Abs(end.Near - start.Near));
            SneakerPose pose = SneakerPose.Blend(start, end, share);
            return pose with { Lift = pose.Lift + (hop * distance * MathF.Sin(share * MathF.PI)) };
        }
    }

    private static Pair toprock(double beat, float size)
    {
        // Der erste Eintrag ist die Grundstellung; getanzt werden die vier danach.
        Pair pose = through(s_toprock.AsSpan(1), beat, 1.0, 0.55f, 0.28f * size);
        return Pair.Blend(s_toprock[0], pose, 0.55f + (0.45f * size));
    }

    // Six-Step: Beide Füße laufen auf einem Kreis, einer setzt auf, während der andere steht.
    private static Pair sixStep(double beat, float size)
    {
        return new Pair(foot(0.0, -1f), foot(0.5, 1f));

        SneakerPose foot(double offset, float side)
        {
            double step = (beat * 1.5) + offset;
            double whole = Math.Floor(step);
            float share = smooth((float)((step - whole) * 1.6));
            double angle = ((whole + share) / 6.0 * Math.Tau) + (side * 0.85);
            (float sine, float cosine) = ((float)Math.Sin(angle), (float)Math.Cos(angle));
            float lift = MathF.Sin(share * MathF.PI);
            return new SneakerPose(
                sine * 1.05f, (cosine * 0.62f) + 0.1f, 0.26f * lift * size, (float)(angle * 180.0 / Math.PI) + (side * 14f), (-26f * lift) + (12f * (1f - lift) * MathF.Max(0f, cosine)), 0f);
        }
    }

    // Headspin: Sohlen nach oben, die Beine öffnen und schließen sich.
    private static Pair headspin(double beat, float size)
    {
        double turn = (beat * 0.42) + (Math.Sin(beat * Math.PI * 0.5) * 0.05);
        float opening = 0.58f + (0.42f * size * (0.5f - (0.5f * (float)Math.Cos(beat * Math.PI * 0.5))));
        float bounce = 0.10f * MathF.Abs((float)Math.Sin(beat * Math.PI));
        return new Pair(foot(0.5), foot(0.0));

        SneakerPose foot(double offset)
        {
            double angle = (turn + offset) * Math.Tau;
            (float sine, float cosine) = ((float)Math.Sin(angle), (float)Math.Cos(angle));

            // Kopfüber kehrt die Rolle rechts und links um; die Spitzen zeigen nach außen.
            return new SneakerPose(sine * opening, cosine * opening * 0.7f, 0.92f + bounce, (float)(-angle * 180.0 / Math.PI), 16f, 180f);
        }
    }

    // Heel-Toe: Fersen und Spitzen drehen auf den Achteln gegeneinander, die Füße wandern dabei auf und zu.
    private static Pair heelToe(double beat, float size)
    {
        double step = beat * 2.0;
        int index = (int)Math.Floor(step);
        float share = smooth((float)(step - index) * 2.2f);
        float twist = between(twistAt(index - 1), twistAt(index), share);
        float spread = 0.55f + (0.42f * between(spreadAt(index - 1), spreadAt(index), share) * size);
        float lift = MathF.Sin(share * MathF.PI);
        float shift = 0.28f * (float)Math.Sin(beat * Math.PI * 0.25);
        return new Pair(
            new SneakerPose(shift - spread, 0.05f, 0f, -44f * twist, (index % 2 == 0 ? 15f : -20f) * lift * size, 0f),
            new SneakerPose(shift + spread, 0.05f, 0f, 44f * twist, (index % 2 == 0 ? -20f : 15f) * lift * size, 0f));

        static float twistAt(int index) => index % 2 == 0 ? 1.35f : -0.75f;

        static float spreadAt(int index) => (((index % 8) + 8) % 8) switch { 0 => 0f, 1 => 0.35f, 2 => 0.7f, 3 => 1f, 4 => 1f, 5 => 0.7f, 6 => 0.35f, _ => 0f };

        static float between(float first, float second, float share) => first + ((second - first) * share);
    }

    // Kick: Ein Fuß fliegt nach vorn und hoch, der andere federt auf der Spitze.
    private static Pair kickStep(double beat, float size)
    {
        double half = beat * 0.5;
        bool isRight = (long)Math.Floor(beat) % 2 == 0;
        float inBeat = (float)(beat - Math.Floor(beat));
        float kick = MathF.Sin(MathF.Min(1f, inBeat * 1.15f) * MathF.PI);
        float sway = 0.18f * (float)Math.Sin(half * Math.Tau);
        SneakerPose left = standing(-1f, isRight ? 0f : kick);
        SneakerPose right = standing(1f, isRight ? kick : 0f);
        return new Pair(left, right);

        SneakerPose standing(float side, float own)
        {
            float bounce = 0.10f * (1f - own) * kick * size;
            return new SneakerPose(
                (side * (0.50f + (0.42f * own * size))) + sway, 0.35f * own, (1.05f * own * size) + bounce, side * (48f - (14f * own)), (58f * own * size) - (16f * (1f - own) * kick), -side * 16f * own);
        }
    }

    // Windmühle: Die Beine kreisen gespreizt durch die Luft, die Sohlen zeigen nach außen.
    private static Pair windmill(double beat, float size) => circling(beat * 0.5, 0.36, 1.12f, 0.70f * (0.6f + (0.4f * size)), 0.98f);

    // Flare: wie die Windmühle, aber weit und flach.
    private static Pair flare(double beat, float size) => circling(-beat * 0.5, 0.29, 1.42f, 0.46f * (0.6f + (0.4f * size)), 0.80f);

    private static Pair circling(double turns, double spread, float reach, float rise, float center)
    {
        // Schwung: in der unteren Hälfte schneller.
        double turn = turns + (0.05 * Math.Sin(turns * Math.Tau));
        return new Pair(foot(turn + spread), foot(turn));

        SneakerPose foot(double position)
        {
            double angle = position * Math.Tau;
            (float sine, float cosine) = ((float)Math.Sin(angle), (float)Math.Cos(angle));
            float outward = (float)(angle * 180.0 / Math.PI);
            return new SneakerPose(sine * reach, 0.25f * cosine, MathF.Max(0.02f, center - 0.35f - (cosine * rise)), 74f, 0f, -outward);
        }
    }

    // Moonwalk: Ein Fuß gleitet flach zurück, der andere steht auf der Spitze; auf dem Schlag wird gewechselt.
    private static Pair moonwalk(double beat, float size)
    {
        double drift = beat / MoveBeats;

        // Zur Halbzeit eine Kehrtwende über die Fußspitzen.
        float direction = 1f - (2f * smooth((float)(beat - 3.4)));
        float center = 0.75f * (float)Math.Cos(drift * Math.Tau);
        long whole = (long)Math.Floor(beat);
        float share = (float)(beat - whole);
        float slide = smooth(share * 1.25f);
        bool isLeftSliding = whole % 2 == 0;
        return new Pair(foot(isLeftSliding, -0.30f), foot(!isLeftSliding, 0.30f));

        SneakerPose foot(bool isSliding, float near)
        {
            const float Stride = 0.52f;
            float along = isSliding ? Stride - (2f * Stride * slide) : -Stride + (2f * Stride * slide);
            float heel = isSliding ? 0f : -40f * size * smooth(share * 5f) * (1f - smooth((share - 0.35f) / 0.65f));
            return new SneakerPose(center + (along * direction) + (near * 1.1f * (1f - MathF.Abs(direction))), near, 0f, 82f * direction, heel, 0f);
        }
    }

    private static Pair freezes(double beat, float size)
    {
        Pair pose = through(s_freezes, beat, 2.0, 0.24f, 0.2f);
        float shiver = 1.6f * (float)Math.Sin(beat * Math.Tau * 2.0) * size;
        return new Pair(pose.Left with { Roll = pose.Left.Roll + shiver }, pose.Right with { Roll = pose.Right.Roll - shiver });
    }

    // Sprünge: In der Luft schlagen die Fersen zusammen oder die Beine grätschen.
    private static Pair jumps(double beat, float size)
    {
        double jump = beat / 2.0;
        long whole = (long)Math.Floor(jump);
        float share = (float)(jump - whole);
        float flight = MathF.Sin(Math.Clamp((share - 0.08f) / 0.62f, 0f, 1f) * MathF.PI);
        bool isSplit = whole % 2 == 0;
        float height = 0.74f * flight * size;
        return new Pair(foot(-1f), foot(1f));

        SneakerPose foot(float side) => isSplit
            ? new SneakerPose(side * (0.56f + (0.62f * flight * size)), 0f, height, side * (40f + (45f * flight)), 26f * flight, -side * 34f * flight)
            : new SneakerPose(side * (0.56f + (0.10f * flight)), 0f, height * 1.1f, side * (40f + (44f * flight)), -34f * flight, side * 58f * flight);
    }

    /// <summary>Beide Schuhe.</summary>
    internal readonly record struct Pair(SneakerPose Left, SneakerPose Right)
    {
        /// <summary>Haltung zwischen zwei anderen.</summary>
        public static Pair Blend(Pair first, Pair second, float share) => new(SneakerPose.Blend(first.Left, second.Left, share), SneakerPose.Blend(first.Right, second.Right, share));
    }
}
