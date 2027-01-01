using System.Numerics;
using System.Runtime.CompilerServices;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Was die Kugel auf dem Flippertisch trifft.</summary>
internal enum PinballTargetKind
{
    /// <summary>Runder Bumper.</summary>
    Bumper,

    /// <summary>Dreieckige Schleuder über den Flipperfingern.</summary>
    Slingshot,

    /// <summary>Zielscheibe an der Seitenwand.</summary>
    Plate,

    /// <summary>Flipperfinger.</summary>
    Flipper,
}

/// <summary>Ein Ziel auf dem Tisch.</summary>
/// <param name="Kind">Art.</param>
/// <param name="Place">Mitte (X = rechts, Y = den Tisch hinauf).</param>
/// <param name="Radius">Abstand der Kugelmitte beim Treffer; 0 = genau am Ort.</param>
internal readonly record struct PinballTarget(PinballTargetKind Kind, Vector2 Place, float Radius);

/// <summary>Ein Treffer.</summary>
/// <param name="Time">Songzeit.</param>
/// <param name="Target">Nummer des Ziels.</param>
/// <param name="Place">Ort der Kugel.</param>
/// <param name="Pitch">Tonhöhe der Note; −1 ohne Note.</param>
internal readonly record struct PinballHit(double Time, int Target, Vector2 Place, int Pitch);

/// <summary>
/// Kugelweg auf einem Flippertisch, gebaut aus einem Song: Jeder Ton der Melodie ist ein Treffer, hohe Töne liegen oben
/// auf dem Tisch. In Pausen fällt die Kugel auf die Flipperfinger, die sie im Takt zurückschlagen. Zwischen zwei Treffern
/// fliegt sie eine Wurfbahn. Entsteht einmal je Song und ist danach unveränderlich.
/// </summary>
internal sealed class PinballGame
{
    /// <summary>Halbe Breite des Tischs.</summary>
    public const float HalfWidth = 5f;

    /// <summary>Länge des Tischs.</summary>
    public const float Length = 16.5f;

    /// <summary>Radius der Kugel.</summary>
    public const float BallRadius = 0.27f;

    /// <summary>Nummer des linken Flipperfingers; der rechte folgt.</summary>
    public const int LeftFlipper = 12;

    private const double ShortestFlight = 0.11;
    private const double LongestFlight = 1.25;
    private const float Gravity = 24f;
    private const float LowestTarget = 4f;
    private const float HighestTarget = 14f;

    private static readonly ConditionalWeakTable<VisualSong, PinballGame> s_games = new();

    private readonly PinballHit[] _hits;

    private PinballGame(VisualSong song)
    {
        List<(double Time, int Pitch)> tones = tonesOf(song);
        _hits = play(song, tones);
    }

    /// <summary>Alle Ziele des Tischs.</summary>
    public static IReadOnlyList<PinballTarget> Targets { get; } =
    [
        new(PinballTargetKind.Bumper, new Vector2(0f, 13.3f), 0.95f),
        new(PinballTargetKind.Bumper, new Vector2(-2.15f, 11.3f), 1.15f),
        new(PinballTargetKind.Bumper, new Vector2(2.15f, 11.3f), 1.15f),
        new(PinballTargetKind.Bumper, new Vector2(0f, 9.3f), 1.15f),
        new(PinballTargetKind.Bumper, new Vector2(-3.0f, 7.6f), 0.90f),
        new(PinballTargetKind.Bumper, new Vector2(3.0f, 7.6f), 0.90f),
        new(PinballTargetKind.Plate, new Vector2(-4.55f, 9.9f), 0f),
        new(PinballTargetKind.Plate, new Vector2(4.55f, 9.9f), 0f),
        new(PinballTargetKind.Plate, new Vector2(-4.55f, 6.0f), 0f),
        new(PinballTargetKind.Plate, new Vector2(4.55f, 6.0f), 0f),
        new(PinballTargetKind.Slingshot, new Vector2(-2.45f, 4.25f), 0f),
        new(PinballTargetKind.Slingshot, new Vector2(2.45f, 4.25f), 0f),
        new(PinballTargetKind.Flipper, new Vector2(-0.95f, 1.95f), 0f),
        new(PinballTargetKind.Flipper, new Vector2(0.95f, 1.95f), 0f),
    ];

    /// <summary>Alle Treffer nach Zeit.</summary>
    public ReadOnlySpan<PinballHit> Hits => _hits;

    /// <summary>Das Spiel zu einem Song.</summary>
    public static PinballGame For(VisualSong song) => s_games.GetValue(song, static key => new PinballGame(key));

    /// <summary>Anzahl der Treffer bis zu einer Zeit.</summary>
    public int CountUntil(double time)
    {
        int lower = 0;
        int upper = _hits.Length;
        while (lower < upper)
        {
            int middle = (lower + upper) / 2;
            if (_hits[middle].Time <= time + 1e-4)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }

    /// <summary>Ort der Kugel.</summary>
    public Vector2 BallAt(double time)
    {
        int next = CountUntil(time);
        if (next == 0)
        {
            return _hits[0].Place;
        }

        if (next == _hits.Length)
        {
            return _hits[^1].Place;
        }

        PinballHit start = _hits[next - 1];
        PinballHit end = _hits[next];
        return flight(start.Place, end.Place, end.Time - start.Time, (float)((time - start.Time) / (end.Time - start.Time)));
    }

    /// <summary>Wie lange der letzte Treffer eines Ziels her ist; unendlich ohne Treffer in der letzten Sekunde.</summary>
    public double SecondsSinceHit(int target, double time)
    {
        for (int hit = CountUntil(time) - 1; hit >= 0 && time - _hits[hit].Time < 1.0; hit--)
        {
            if (_hits[hit].Target == target)
            {
                return time - _hits[hit].Time;
            }
        }

        return double.PositiveInfinity;
    }

    /// <summary>Wie lange es bis zum nächsten Treffer eines Ziels dauert, höchstens bis zum übernächsten Treffer.</summary>
    public double SecondsToHit(int target, double time)
    {
        int next = CountUntil(time);
        return next < _hits.Length && _hits[next].Target == target ? _hits[next].Time - time : double.PositiveInfinity;
    }

    // Wurfbahn: Der Tisch ist geneigt, die Kugel steigt zwischen zwei Treffern über die gerade Linie und fällt zurück.
    private static Vector2 flight(Vector2 start, Vector2 end, double seconds, float share)
    {
        float room = MathF.Max(0f, Length - 1.2f - MathF.Max(start.Y, end.Y));
        float rise = MathF.Min(0.5f * Gravity * (float)(seconds * seconds), 4f * room) * share * (1f - share);

        // Zurück zum selben Ziel geht es in einer Schleife zur Tischmitte hin.
        float sideways = Vector2.DistanceSquared(start, end) < 0.6f ? (start.X > 0f ? -1.5f : 1.5f) * (float)Math.Min(1.0, seconds * 2.0) * MathF.Sin(share * MathF.PI) : 0f;
        return Vector2.Lerp(start, end, share) + new Vector2(sideways, rise);
    }

    // Die Melodie als einzelne Anschläge; ohne Noten jeder zweite Schlag des Takts.
    private static List<(double Time, int Pitch)> tonesOf(VisualSong song)
    {
        List<(double Time, int Pitch)> tones = [];
        foreach (VisualNote note in song.LeadNotes)
        {
            if (tones.Count == 0 || note.Time - tones[^1].Time > ShortestFlight)
            {
                tones.Add((note.Time, note.Pitch));
            }
        }

        return tones;
    }

    private static PinballHit[] play(VisualSong song, List<(double Time, int Pitch)> tones)
    {
        const double LongestSeconds = 4.0 * 3_600.0;
        double duration = Math.Clamp(song.Duration, 30.0, LongestSeconds) + 4.0;
        List<(double Time, int Pitch)> moments = [(-2.0, -1)];
        foreach ((double time, int pitch) in tones)
        {
            fill(time);
            if (time - moments[^1].Time > ShortestFlight)
            {
                moments.Add((time, pitch));
            }
        }

        fill(duration);
        PinballHit[] hits = new PinballHit[moments.Count];
        int previous = LeftFlipper;
        Vector2 ball = Targets[previous].Place;
        hits[0] = new PinballHit(moments[0].Time, previous, ball, -1);
        for (int moment = 1; moment < hits.Length; moment++)
        {
            double seconds = moments[moment].Time - moments[moment - 1].Time;
            int target = choose(song, moments[moment].Pitch, previous, ball, seconds, moment);
            ball = contact(target, ball, moment);
            hits[moment] = new PinballHit(moments[moment].Time, target, ball, moments[moment].Pitch);
            previous = target;
        }

        return hits;

        // Lange Pausen füllen: auf ganzen Schlägen, im Wechsel Flipperfinger und irgendein Ziel.
        void fill(double until)
        {
            while (until - moments[^1].Time > LongestFlight)
            {
                double beat = song.BeatAt(Math.Max(0.0, moments[^1].Time));
                double next = moments[^1].Time < 0.0 ? moments[^1].Time + 1.0 : song.TimeAt(Math.Floor(beat + 0.01) + 1.0);
                while (next - moments[^1].Time < 0.45)
                {
                    next = song.TimeAt(Math.Floor(song.BeatAt(next) + 0.01) + 1.0);
                }

                if (until - next < 0.2)
                {
                    return;
                }

                moments.Add((next, -1));
            }
        }
    }

    // Das Ziel, das am besten zur Tonhöhe passt und das die Kugel erreicht, ohne durch ein anderes hindurchzufliegen.
    private static int choose(VisualSong song, int pitch, int previous, Vector2 ball, double seconds, int moment)
    {
        float wanted = pitch >= 0
            ? LowestTarget + ((HighestTarget - LowestTarget) * song.PitchShare(pitch))
            : Targets[previous].Kind == PinballTargetKind.Flipper ? 9f + (4f * VisualPainter.Noise(moment, 3)) : 1.9f;
        int best = 0;
        float lowestCost = float.MaxValue;
        for (int target = 0; target < Targets.Count; target++)
        {
            PinballTarget candidate = Targets[target];
            float cost = MathF.Abs(candidate.Place.Y - wanted) + (1.6f * VisualPainter.Noise(moment, 20 + target));
            cost += target == previous ? 3f : 0f;

            // Töne treffen nur dann einen Flipperfinger, wenn die Kugel Zeit hat, hinunterzufallen.
            cost += candidate.Kind == PinballTargetKind.Flipper && pitch >= 0 ? (seconds > 0.45 ? 1f : 8f) : 0f;
            float distance = Vector2.Distance(ball, candidate.Place);
            cost += MathF.Max(0f, distance - (26f * (float)seconds)) * 0.8f;
            cost += blockedShare(ball, contact(target, ball, moment), seconds, previous, target) * 14f;
            if (cost < lowestCost)
            {
                lowestCost = cost;
                best = target;
            }
        }

        return best;
    }

    private static float blockedShare(Vector2 start, Vector2 end, double seconds, int from, int to)
    {
        const int StepCount = 14;
        int blocked = 0;
        for (int step = 1; step < StepCount; step++)
        {
            Vector2 place = flight(start, end, seconds, step / (float)StepCount);
            for (int target = 0; target < Targets.Count; target++)
            {
                if (target != from && target != to && Targets[target].Radius > 0f && Vector2.Distance(place, Targets[target].Place) < Targets[target].Radius - 0.1f)
                {
                    blocked++;
                }
            }
        }

        return blocked / (float)StepCount;
    }

    // Wo die Kugel das Ziel berührt: auf der Seite, von der sie kommt, leicht zur Oberseite hin gestreut.
    private static Vector2 contact(int target, Vector2 ball, int moment)
    {
        PinballTarget own = Targets[target];
        if (own.Radius <= 0f)
        {
            return own.Place + new Vector2(0f, own.Kind == PinballTargetKind.Plate ? 1.2f * (VisualPainter.Noise(moment, 9) - 0.5f) : 0f);
        }

        Vector2 toBall = ball - own.Place;
        float length = toBall.Length();
        Vector2 direction = length > 0.1f ? toBall / length : Vector2.UnitY;
        direction = Vector2.Normalize(direction + new Vector2(0.5f * (VisualPainter.Noise(moment, 10) - 0.5f), 0.45f));
        return own.Place + (direction * own.Radius);
    }
}
