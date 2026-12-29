using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Ein klingendes Korn: ein kurzer Leser in einer Aufnahme mit eigener Hüllkurve, Lage und Tonhöhe.</summary>
internal struct NebulaGrain
{
    /// <summary>Samples der Auflösung, aus der gelesen wird.</summary>
    public float[] Data;

    /// <summary>Leseort in dieser Auflösung (32 Bit Nachkomma).</summary>
    public long Place;

    /// <summary>Faktor von Aufnahme-Samples auf diese Auflösung.</summary>
    public double LevelScale;

    /// <summary>Verhältnis des Intervalls zur Taste, mit Verstimmung.</summary>
    public double Ratio;

    /// <summary>Phasenversatz gegenüber der Taste in Perioden (gleichphasig).</summary>
    public double PhaseOffset;

    /// <summary>Alter in Samples; negativ, solange das Korn noch nicht begonnen hat.</summary>
    public int Age;

    /// <summary>Länge in Samples.</summary>
    public int Length;

    /// <summary>Länge des Anstiegs in Samples.</summary>
    public int Attack;

    /// <summary>Beginn des Abfalls in Samples.</summary>
    public int Fall;

    /// <summary>Pegel links.</summary>
    public float LeftGain;

    /// <summary>Pegel rechts.</summary>
    public float RightGain;

    /// <summary>Hüllkurve am Ende des letzten Abschnitts.</summary>
    public float Window;

    /// <summary>Anteil des Tiefpasses je Korn (1 = aus).</summary>
    public float Brightness;

    /// <summary>Zustand des Tiefpasses.</summary>
    public Vector128<float> Filter;

    /// <summary>Wolke.</summary>
    public byte Cloud;

    /// <summary>Läuft rückwärts.</summary>
    public bool IsReversed;

    /// <summary>Folgt der Phase der Taste.</summary>
    public bool IsLocked;

    /// <summary>Klangfarbe bleibt erhalten: Das Korn setzt sich aus einzelnen Perioden zusammen.</summary>
    public bool KeepsFormant;

    /// <summary>Tempo innerhalb einer Periode (Formantlage).</summary>
    public double FormantStep;

    /// <summary>Laufende Zeit in der Aufnahme (Samples), wenn die Klangfarbe erhalten bleibt.</summary>
    public double SourceFrame;

    /// <summary>Nummer der laufenden Periode.</summary>
    public long Pulse;

    /// <summary>Mitte der laufenden Periode in der Aufnahme (Samples).</summary>
    public double Mark;

    /// <summary>Mitte der nächsten Periode in der Aufnahme (Samples).</summary>
    public double NextMark;

    /// <summary>Hüllkurve an einer Stelle des Korns.</summary>
    public readonly float WindowAt(int age)
    {
        if (age <= 0 || age >= Length)
        {
            return 0f;
        }

        if (age < Attack)
        {
            return NebulaKernel.Rise((float)age / Attack);
        }

        return age <= Fall ? 1f : NebulaKernel.Rise((float)(Length - age) / (Length - Fall));
    }
}

/// <summary>
/// Liest Aufnahmen an beliebigen Zwischenstellen: acht Stützstellen mit gefenstertem Sinus aus einer Tabelle, beide Kanäle in
/// einem Zug. Das klingt auch bei starkem Transponieren sauber und kostet je Sample nur zwei Multiplikationen breiter Register.
/// </summary>
internal static class NebulaKernel
{
    /// <summary>Stützstellen.</summary>
    public const int Taps = 8;

    private const int PhaseBits = 9;
    private const int Phases = 1 << PhaseBits;
    private const int RisePoints = 512;
    private static readonly float[] s_taps = createTaps();
    private static readonly float[] s_rise = createRise();

    /// <summary>Weicher Anstieg 0 … 1 (halbe Kosinuswelle).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Rise(float share) => s_rise[(int)(Math.Clamp(share, 0f, 1f) * RisePoints)];

    /// <summary>
    /// Liest Samples ab <paramref name="place"/> mit fester Schrittweite und addiert sie mit gleitendem Pegel verschränkt auf
    /// <paramref name="target"/>. Der Aufrufer sorgt dafür, dass alle Stellen in den Daten liegen.
    /// </summary>
    public static long Read(float[] data, long place, long step, Span<float> target, float leftGain, float rightGain, float leftStep, float rightStep)
    {
        ref float samples = ref MemoryMarshal.GetArrayDataReference(data);
        ref float taps = ref MemoryMarshal.GetArrayDataReference(s_taps);
        ref float output = ref MemoryMarshal.GetReference(target);
        int count = target.Length / 2;
        int frame = 0;
        Vector128<float> pairGain = Vector128.Create(leftGain, rightGain, leftGain + leftStep, rightGain + rightStep);
        Vector128<float> pairStep = Vector128.Create(leftStep, rightStep, leftStep, rightStep) * 2f;
        for (; frame + 1 < count; frame += 2)
        {
            // Zwei Samples in einem Zug: spart Laden und Speichern der Summe.
            Vector128<double> first = readFrame(ref samples, ref taps, place).AsDouble();
            Vector128<double> second = readFrame(ref samples, ref taps, place + step).AsDouble();
            ref float slot = ref Unsafe.Add(ref output, frame * 2);
            (Vector128.LoadUnsafe(ref slot) + (Vector128.Create(first.ToScalar(), second.ToScalar()).AsSingle() * pairGain)).StoreUnsafe(ref slot);
            pairGain += pairStep;
            place += 2 * step;
        }

        if (frame < count)
        {
            Vector128<float> value = readFrame(ref samples, ref taps, place) * pairGain;
            Unsafe.Add(ref output, frame * 2) += value[0];
            Unsafe.Add(ref output, (frame * 2) + 1) += value[1];
            place += step;
        }

        return place;
    }

    /// <summary>Wie <see cref="Read"/>, dazu ein sanfter Tiefpass (12 dB) je Korn.</summary>
    public static long ReadFiltered(ref NebulaGrain grain, long step, Span<float> target, float leftGain, float rightGain, float leftStep, float rightStep)
    {
        ref float samples = ref MemoryMarshal.GetArrayDataReference(grain.Data);
        ref float taps = ref MemoryMarshal.GetArrayDataReference(s_taps);
        float share = grain.Brightness;
        Vector128<float> state = grain.Filter;
        long place = grain.Place;
        for (int frame = 0; frame < target.Length; frame += 2)
        {
            Vector128<float> value = readFrame(ref samples, ref taps, place);
            Vector128<float> first = state + ((Vector128.Shuffle(value, Vector128.Create(0, 1, 0, 1)) - state) * Vector128.Create(share, share, 0f, 0f));
            Vector128<float> passed = Vector128.Shuffle(first, Vector128.Create(0, 1, 0, 1));
            state = first + ((passed - first) * Vector128.Create(0f, 0f, share, share));
            target[frame] += state[2] * leftGain;
            target[frame + 1] += state[3] * rightGain;
            leftGain += leftStep;
            rightGain += rightStep;
            place += step;
        }

        grain.Filter = state;
        return place;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<float> readFrame(ref float samples, ref float taps, long place)
    {
        nint first = (nint)(((place >> 32) - (Taps / 2) + 1) * 2);
        nint row = (nint)((uint)place >> (32 - PhaseBits)) * Taps * 2;
        ref float source = ref Unsafe.Add(ref samples, first);
        ref float weights = ref Unsafe.Add(ref taps, row);
        Vector256<float> sum = Vector256.MultiplyAddEstimate(Vector256.LoadUnsafe(ref source, 8), Vector256.LoadUnsafe(ref weights, 8), Vector256.LoadUnsafe(ref source) * Vector256.LoadUnsafe(ref weights));
        Vector128<float> pairs = sum.GetLower() + sum.GetUpper();
        return pairs + Vector128.Shuffle(pairs, Vector128.Create(2, 3, 2, 3));
    }

    private static float[] createTaps()
    {
        float[] table = new float[Phases * Taps * 2];
        double[] row = new double[Taps];
        for (int phase = 0; phase < Phases; phase++)
        {
            double part = (phase + 0.5) / Phases;
            double sum = 0.0;
            for (int tap = 0; tap < Taps; tap++)
            {
                double distance = tap - (Taps / 2) + 1 - part;
                double angle = Math.PI * distance;
                double sinc = Math.Abs(distance) < 1e-9 ? 1.0 : Math.Sin(angle * 0.94) / angle;
                double edge = distance / (Taps / 2.0);
                double window = Math.Abs(edge) >= 1.0 ? 0.0 : bessel(5.2 * Math.Sqrt(1.0 - (edge * edge))) / bessel(5.2);
                row[tap] = sinc * window;
                sum += row[tap];
            }

            for (int tap = 0; tap < Taps; tap++)
            {
                table[(((phase * Taps) + tap) * 2)] = (float)(row[tap] / sum);
                table[(((phase * Taps) + tap) * 2) + 1] = (float)(row[tap] / sum);
            }
        }

        return table;
    }

    private static double bessel(double value)
    {
        double sum = 1.0;
        double term = 1.0;
        for (int order = 1; order < 24; order++)
        {
            term *= value * value / (4.0 * order * order);
            sum += term;
        }

        return sum;
    }

    private static float[] createRise()
    {
        float[] table = new float[RisePoints + 1];
        for (int point = 0; point < table.Length; point++)
        {
            table[point] = (float)(0.5 - (0.5 * Math.Cos(Math.PI * point / RisePoints)));
        }

        return table;
    }
}
