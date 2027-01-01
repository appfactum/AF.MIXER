using System.Numerics;
using System.Runtime.CompilerServices;

namespace AF.Mixer.Visuals.Styles;

/// <summary>Stelle der Achterbahn, an der der Wagen zu einer Songzeit ist.</summary>
/// <param name="Place">Ort in Metern (Y = Höhe über dem Boden).</param>
/// <param name="Forward">Fahrtrichtung.</param>
/// <param name="Up">Richtung nach oben aus Sicht des Fahrgasts.</param>
internal readonly record struct CoasterPoint(Vector3 Place, Vector3 Forward, Vector3 Up)
{
    /// <summary>Richtung nach rechts.</summary>
    public Vector3 Right => Vector3.Normalize(Vector3.Cross(Up, Forward));

    /// <summary>Ort neben der Schiene.</summary>
    public Vector3 At(float across, float height) => Place + (Right * across) + (Up * height);
}

/// <summary>
/// Strecke einer Achterbahn, gebaut aus einem Song: Die Höhe folgt dem groben Verlauf der Melodie. Vor jeder Stelle, an
/// der die Musik deutlich voller wird, zieht die Kette den Wagen hoch, und auf ihrem ersten Schlag stürzt er hinab.
/// Dazwischen liegen Loopings und Schrauben auf Taktanfängen. Entsteht einmal je Song und ist danach unveränderlich.
/// </summary>
internal sealed class CoasterTrack
{
    private const double StepSeconds = 1.0 / 30.0;
    private const double LeadIn = 4.0;
    private const double LeadOut = 14.0;
    private const double LongestSeconds = 4.0 * 3_600.0;
    private const float BaseHeight = 15f;
    private const float ValleyHeight = 8f;
    private const float CrestHeight = 47f;
    private const double LoopSeconds = 2.7;
    private const double RollSeconds = 2.0;
    private const int BeatsPerBar = 4;

    private static readonly ConditionalWeakTable<VisualSong, CoasterTrack> s_tracks = new();

    private readonly CoasterPoint[] _points;

    private CoasterTrack(VisualSong song)
    {
        double duration = Math.Clamp(song.Duration, 60.0, LongestSeconds);
        _points = new CoasterPoint[(int)((duration + LeadIn + LeadOut) / StepSeconds)];
        Drops = SongPeaks.For(song);
        Climbs = [.. Drops.Select((drop, index) => (climbStart(song, drop, index == 0 ? 0.0 : Drops[index - 1] + 7.0), drop))];
        Figures = findFigures(song, duration);
        build(melodyHeights(song));
        Signs = [.. signTimes()];
    }

    /// <summary>Zeitpunkte, an denen ein Sturz beginnt.</summary>
    public double[] Drops { get; }

    /// <summary>Aufzüge: Beginn und Ende.</summary>
    public (double Start, double End)[] Climbs { get; }

    /// <summary>Loopings und Schrauben: Beginn und Art.</summary>
    public (double Start, bool IsLoop)[] Figures { get; }

    /// <summary>Zeitpunkte, zu denen der Wagen unter dem Schild mit dem Songtitel hindurchfährt.</summary>
    public double[] Signs { get; }

    /// <summary>Die Strecke zu einem Song.</summary>
    public static CoasterTrack For(VisualSong song) => s_tracks.GetValue(song, static key => new CoasterTrack(key));

    /// <summary>Stelle zu einer Songzeit; vor dem Anfang und hinter dem Ende steht der Wagen.</summary>
    public CoasterPoint At(double time)
    {
        double position = Math.Clamp((time + LeadIn) / StepSeconds, 0.0, _points.Length - 1.001);
        int first = (int)position;
        float share = (float)(position - first);
        CoasterPoint start = _points[first];
        CoasterPoint end = _points[first + 1];
        return new CoasterPoint(Vector3.Lerp(start.Place, end.Place, share), Vector3.Normalize(Vector3.Lerp(start.Forward, end.Forward, share)), Vector3.Normalize(Vector3.Lerp(start.Up, end.Up, share)));
    }

    /// <summary>Holt eine Uhrzeit weit hinter dem Songende in die Strecke zurück.</summary>
    public double WithinTrack(double time)
    {
        double length = (_points.Length * StepSeconds) - LeadIn - 9.0;
        return time < length ? time : time - (Math.Floor(time / length) * length);
    }

    /// <summary>Abstand eines Orts von der Strecke in einem Zeitraum, von oben gesehen.</summary>
    public float DistanceTo(Vector3 place, double start, double end)
    {
        const double Step = 0.15;
        float nearest = float.MaxValue;
        for (double time = start; time < end; time += Step)
        {
            Vector3 offset = At(time).Place - place;
            nearest = MathF.Min(nearest, (offset.X * offset.X) + (offset.Z * offset.Z));
        }

        return MathF.Sqrt(nearest);
    }

    // Die Kette zieht vier Takte lang, aber nie weniger als fünf und nie mehr als neun Sekunden.
    private static double climbStart(VisualSong song, double drop, double earliest)
    {
        double fourBars = drop - song.TimeAt(Math.Max(0.0, song.BeatAt(drop) - (4 * BeatsPerBar)));
        return Math.Max(earliest, drop - Math.Clamp(fourBars, 5.0, 9.0));
    }

    // Alle vier Takte ein Looping oder eine Schraube im Wechsel, wo weder Aufzug noch Sturz im Weg sind.
    private (double Start, bool IsLoop)[] findFigures(VisualSong song, double duration)
    {
        List<(double Start, bool IsLoop)> figures = [];
        bool isLoop = true;
        for (int bar = 4; ; bar += 4)
        {
            double start = song.TimeAt(bar * BeatsPerBar);
            if (start > duration - 5.0)
            {
                return [.. figures];
            }

            bool isFree = Array.TrueForAll(Climbs, climb => start + LoopSeconds + 0.8 < climb.Start || start > climb.End + 5.5);
            if (isFree && (figures.Count == 0 || start - figures[^1].Start > 7.0))
            {
                figures.Add((start, isLoop));
                isLoop = !isLoop;
            }
        }
    }

    // Nach jedem Sturz und kurz nach dem Start steht das Schild über der Bahn.
    private IEnumerable<double> signTimes()
    {
        const double Opening = 5.5;
        if (Drops.Length == 0 || Drops[0] > Opening + 9.0)
        {
            yield return Opening;
        }

        foreach (double drop in Drops)
        {
            yield return drop + 3.9;
        }
    }

    // Grober Verlauf der Melodie: Höhe über dem Durchschnitt −1 … 1, über gut eine Sekunde geglättet.
    private float[] melodyHeights(VisualSong song)
    {
        const double HoldSeconds = 1.3;
        float[] heights = new float[_points.Length];
        ReadOnlySpan<VisualNote> melody = song.LeadNotes;
        if (melody.Length == 0)
        {
            for (int point = 0; point < heights.Length; point++)
            {
                heights[point] = 0.8f * (float)Math.Sin((point * StepSeconds) * 0.45);
            }

            return heights;
        }

        double sum = 0.0;
        double squares = 0.0;
        foreach (VisualNote note in melody)
        {
            sum += note.Pitch;
            squares += note.Pitch * (double)note.Pitch;
        }

        double average = sum / melody.Length;
        double spread = Math.Max(3.0, Math.Sqrt(Math.Max(0.0, (squares / melody.Length) - (average * average))));
        int next = 0;
        float current = 0f;
        double lastTime = double.MinValue;
        for (int point = 0; point < heights.Length; point++)
        {
            double time = (point * StepSeconds) - LeadIn;
            while (next < melody.Length && melody[next].Time <= time)
            {
                current = (float)Math.Clamp((melody[next].Pitch - average) / (spread * 1.6), -1.0, 1.0);
                lastTime = melody[next].Time;
                next++;
            }

            // In langen Pausen kehrt die Bahn zur Mitte zurück.
            heights[point] = time - lastTime > HoldSeconds * 3.0 ? 0f : current;
        }

        // Vorwärts und rückwärts geglättet, damit der Verlauf nicht nachhinkt.
        float pull = (float)(StepSeconds / HoldSeconds);
        for (int point = 1; point < heights.Length; point++)
        {
            heights[point] = heights[point - 1] + ((heights[point] - heights[point - 1]) * pull);
        }

        for (int point = heights.Length - 2; point >= 0; point--)
        {
            heights[point] = heights[point + 1] + ((heights[point] - heights[point + 1]) * pull);
        }

        return heights;
    }

    // Fährt die Strecke einmal ab: Tempo aus der Höhe, Neigung und Richtung mit begrenzter Drehung.
    private void build(float[] melody)
    {
        const float Step = (float)StepSeconds;
        const float Steepest = 1.08f;
        Vector3 place = new(0f, BaseHeight, 0f);
        float heading = 0f;
        float turnRate = 0f;
        float pitch = 0f;
        float roll = 0f;
        float speed = 18f;
        int figure = 0;
        int climb = 0;
        for (int point = 0; point < _points.Length; point++)
        {
            double time = (point * StepSeconds) - LeadIn;
            while (figure < Figures.Length && time > Figures[figure].Start + LoopSeconds + 1.0)
            {
                figure++;
            }

            while (climb < Climbs.Length && time > Climbs[climb].End + 7.0)
            {
                climb++;
            }

            // Wie frei die Bahn gerade der Melodie folgen darf: vor und nach einer Figur läuft sie gerade.
            float freedom = 1f;
            float looping = 0f;
            float twist = 0f;
            float shift = 0f;
            if (figure < Figures.Length)
            {
                (double start, bool isLoop) = Figures[figure];
                double length = isLoop ? LoopSeconds : RollSeconds;
                double inside = (time - start) / length;
                freedom = 1f - (smooth((float)((time - start + 1.0) / 0.8)) * (1f - smooth((float)((time - start - length) / 0.8))));
                if (inside is > 0.0 and < 1.0)
                {
                    float turn = smooth((float)inside) * MathF.Tau;
                    looping = isLoop ? turn : 0f;
                    twist = isLoop ? 0f : turn;

                    // Seitlicher Versatz, damit der Looping sich nicht selbst schneidet.
                    shift = isLoop ? 5f * (float)(6.0 * inside * (1.0 - inside) / length) : 0f;
                }
            }

            float target = BaseHeight + (6.5f * melody[point]);
            bool isStraight = false;
            if (climb < Climbs.Length && time > Climbs[climb].Start)
            {
                (double start, double end) = Climbs[climb];
                isStraight = time < end + 3.0;
                if (time < end - 0.25)
                {
                    float share = (float)((time - start) / (end - 0.9 - start));
                    target += (CrestHeight - target) * Math.Clamp(share, 0f, 1f);
                }
                else
                {
                    target = ValleyHeight + ((target - ValleyHeight) * smooth((float)((time - end - 3.2) / 3.5)));
                }
            }

            // Tempo aus der Fallhöhe; im Looping gilt das der Einfahrt.
            if (looping == 0f)
            {
                float wanted = MathF.Sqrt(80f + (17f * MathF.Max(0f, CrestHeight + 3f - place.Y)));
                speed += (wanted - speed) * 0.12f;
            }

            float climbing = speed * MathF.Sin(pitch);
            float error = target - (place.Y + (climbing * 0.35f));
            float slope = Math.Clamp(error * 1.5f / speed, -Steepest * 0.83f, 0.62f) * freedom;
            pitch += (MathF.Asin(slope) - pitch) * 0.13f;

            float bend = isStraight ? 0f : bendAt(time) * freedom;
            turnRate += (bend - turnRate) * 0.035f;
            heading += turnRate * Step;
            roll += ((-turnRate * 1.7f) - roll) * 0.1f;

            (float headingSine, float headingCosine) = MathF.SinCos(heading);
            (float pitchSine, float pitchCosine) = MathF.SinCos(pitch + looping);
            Vector3 level = new(headingSine, 0f, headingCosine);
            Vector3 right = new(headingCosine, 0f, -headingSine);
            Vector3 forward = (level * pitchCosine) + (Vector3.UnitY * pitchSine);
            Vector3 upright = (Vector3.UnitY * pitchCosine) - (level * pitchSine);
            (float rollSine, float rollCosine) = MathF.SinCos(roll + twist);
            _points[point] = new CoasterPoint(place, forward, (upright * rollCosine) - (right * rollSine));
            place += (forward * (speed * Step)) + (right * (shift * Step));
        }
    }

    // Kurven: alle paar Sekunden eine neue Richtung, meist abwechselnd.
    private static float bendAt(double time)
    {
        const double BendSeconds = 4.3;
        int bend = (int)Math.Floor((time + LeadIn) / BendSeconds);
        float strength = 0.12f + (0.30f * VisualPainter.Noise(bend, 71));
        return bend % 2 == 0 ? strength : -strength;
    }

    private static float smooth(float share)
    {
        float clamped = Math.Clamp(share, 0f, 1f);
        return clamped * clamped * (3f - (2f * clamped));
    }
}
