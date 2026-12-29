using System.Numerics;

namespace AF.Mixer.Dsp.Instruments.Materia;

/// <summary>
/// Feste Daten einer Form: je Teilton das Frequenzverhältnis (als Logarithmus, mit einem zweiten Anteil für die
/// Verstimmung) und seine Schwingungsform entlang des Körpers, <c>Gewicht · sin(π · Ordnung · Ort + Phase)</c>. Alle
/// Reihen sind auf die Vektorbreite aufgefüllt.
/// </summary>
public sealed class MateriaShapeData
{
    /// <summary>Länge der Reihen (Vielfaches der Vektorbreite).</summary>
    internal static readonly int Capacity = (MateriaBodySettings.MaximumPartials + Vector<float>.Count - 1) / Vector<float>.Count * Vector<float>.Count;

    private static readonly double[] s_skinRatios =
    [
        1.0, 1.593, 2.135, 2.295, 2.653, 2.917, 3.155, 3.500, 3.598, 3.647, 4.058, 4.131, 4.230, 4.601, 4.610, 4.832,
        4.903, 5.084, 5.131, 5.412, 5.540, 5.553, 5.650, 5.976, 6.019, 6.152, 6.163, 6.208, 6.482, 6.528, 6.669, 6.746,
    ];

    private static readonly int[] s_skinOrders = [1, 2, 3, 3, 4, 4, 5, 5, 5, 6, 6, 7, 6, 7, 6, 8, 7, 7, 9, 8, 7, 8, 10, 8, 9, 8, 9, 11, 9, 10, 9, 10];

    // Glocke: Summton, Prime, Terz, Quinte, Oktave und die höheren Teiltöne, bezogen auf den Schlagton.
    private static readonly double[] s_bellRatios = [0.5, 1.0, 1.183, 1.506, 2.0, 2.514, 2.662, 3.011, 4.166, 5.433, 6.796, 8.215, 9.68, 11.18, 12.7, 14.3];

    private static readonly double[] s_glassRatios = [1.0, 2.32, 4.25, 6.63, 9.38, 12.5];

    private static readonly MateriaShapeData[] s_all = [.. Enum.GetValues<MateriaShape>().Select(shape => new MateriaShapeData(shape))];

    private MateriaShapeData(MateriaShape shape)
    {
        Shape = shape;
        LeadPartial = shape == MateriaShape.Bell ? 1 : 0;
        SidePartialRead = shape is MateriaShape.StretchedString or MateriaShape.Tube ? 0.55f : 0.4f;
        (int Row, int Column, double Ratio)[] plates = [.. (from row in Enumerable.Range(1, 18)
            from column in Enumerable.Range(1, 18)
            let ratio = ((row * row) + (column * column * 0.73)) / 1.73
            orderby ratio
            select (row, column, ratio)).Take(Capacity)];
        for (int partial = 0; partial < Capacity; partial++)
        {
            double number = partial + 1.0;
            double ratio;
            double order = number;
            double phase = 0.0;
            double weight = 1.0;
            switch (shape)
            {
                case MateriaShape.Bar:
                    // Gestimmter Klangstab: 1 : 4 : 10, darüber wie ein freier Stab.
                    ratio = partial switch { 0 => 1.0, 1 => 3.98, 2 => 9.55, _ => Math.Pow((2.0 * partial) + 3.0, 2.0) / 9.0673 };
                    break;
                case MateriaShape.Skin:
                    ratio = partial < s_skinRatios.Length ? s_skinRatios[partial] : s_skinRatios[^1] + ((partial - s_skinRatios.Length + 1) * 0.105);
                    order = partial < s_skinOrders.Length ? s_skinOrders[partial] : 6 + (partial % 9);
                    weight = Math.Pow(ratio, -0.45);
                    break;
                case MateriaShape.Plate:
                    ratio = plates[partial].Ratio;
                    order = plates[partial].Row;
                    weight = Math.Sin(Math.PI * plates[partial].Column * 0.41);
                    break;
                case MateriaShape.Tube:
                    ratio = ((2.0 * partial) + 1.0) * (1.0 + (0.0004 * partial * partial));
                    order = partial + 0.5;
                    phase = Math.PI / 2.0;
                    break;
                case MateriaShape.Glass:
                    ratio = partial < s_glassRatios.Length ? s_glassRatios[partial] : s_glassRatios[^1] + ((partial - s_glassRatios.Length + 1) * 3.4);
                    order = 1.0 + (partial * 0.5);
                    break;
                case MateriaShape.Bell:
                    ratio = partial < s_bellRatios.Length ? s_bellRatios[partial] : s_bellRatios[^1] + ((partial - s_bellRatios.Length + 1) * 1.7);
                    order = 1.0 + (partial * 0.5);
                    weight = partial == 0 ? 0.7 : 1.0;
                    break;
                case MateriaShape.Alien:
                    ratio = Math.Pow(number, 0.72) * (1.0 + (0.05 * Math.Sin(partial * 2.4)));
                    break;
                default:
                    ratio = number * Math.Sqrt(1.0 + (0.00012 * number * number));
                    break;
            }

            LogRatios[partial] = (float)Math.Log(ratio);
            LogDetunes[partial] = shape == MateriaShape.Alien ? (float)Math.Log(number) : partial == 0 ? 0f : (float)(0.07 * scatter(partial, (int)shape));
            Orders[partial] = (float)(Math.PI * order);
            Phases[partial] = (float)phase;
            Weights[partial] = (float)weight;
        }
    }

    /// <summary>Form.</summary>
    public MateriaShape Shape { get; }

    /// <summary>Teilton, der die Tonhöhe trägt.</summary>
    internal int LeadPartial { get; }

    /// <summary>Wie stark der Bogen die übrigen Teiltöne spürt (1 = so stark wie den Hauptton).</summary>
    internal float SidePartialRead { get; }

    /// <summary>Logarithmus des Frequenzverhältnisses je Teilton.</summary>
    internal float[] LogRatios { get; } = new float[Capacity];

    /// <summary>Änderung dieses Logarithmus bei voller Verstimmung.</summary>
    internal float[] LogDetunes { get; } = new float[Capacity];

    /// <summary>π · Ordnung der Schwingungsform.</summary>
    internal float[] Orders { get; } = new float[Capacity];

    /// <summary>Phase der Schwingungsform.</summary>
    internal float[] Phases { get; } = new float[Capacity];

    /// <summary>Gewicht der Schwingungsform.</summary>
    internal float[] Weights { get; } = new float[Capacity];

    /// <summary>Daten einer Form.</summary>
    public static MateriaShapeData For(MateriaShape shape) => s_all[Math.Clamp((int)shape, 0, s_all.Length - 1)];

    /// <summary>Frequenzverhältnis eines Teiltons zum Grundton bei einer Verstimmung 0 … 1.</summary>
    public double RatioAt(int partial, double detune) => Math.Exp(LogRatios[partial] + (detune * LogDetunes[partial]));

    /// <summary>Ausschlag der Schwingungsform eines Teiltons an einem Ort 0 … 1 (−1 … +1).</summary>
    public double ModeAt(int partial, double position)
        => Weights[partial] * Math.Sin((Orders[partial] * InsetPosition(position)) + Phases[partial]);

    /// <summary>Hält Anschlag und Abnahme knapp vom Rand fern (dort klingt nichts).</summary>
    internal static float InsetPosition(double position) => (float)(0.02 + (0.96 * Math.Clamp(position, 0.0, 1.0)));

    // Fester, unregelmäßiger Wert −1 … +1 je Teilton und Form.
    private static double scatter(int partial, int shape)
    {
        double value = Math.Sin((partial * 12.9898) + (shape * 4.1414)) * 43_758.5453;
        return (2.0 * (value - Math.Floor(value))) - 1.0;
    }
}

/// <summary>Das Material: wie viel schneller hohe Teiltöne verklingen als tiefe.</summary>
public static class MateriaMaterials
{
    // Stützstellen Gummi, Holz, Stein, Glas, Stahl: Verlust bei 1 kHz und Anstieg mit der Frequenz.
    private static readonly double[] s_losses = [14.0, 4.2, 1.5, 0.45, 0.14];
    private static readonly double[] s_slopes = [1.35, 1.2, 1.05, 0.95, 0.85];

    /// <summary>Zahl der benannten Materialien.</summary>
    public const int Count = 5;

    /// <summary>Nächstes benanntes Material (0 Gummi … 4 Stahl).</summary>
    public static int NearestIndex(double material) => (int)Math.Round(Math.Clamp(material, 0.0, 1.0) * (Count - 1));

    /// <summary>Verlust bei 1 kHz und Anstieg für ein Material 0 … 1 mit Dämpfung 0 … 1 (0,5 = unverändert).</summary>
    public static (double Loss, double Slope) LossOf(double material, double damping)
    {
        double place = Math.Clamp(material, 0.0, 1.0) * (Count - 1);
        int lower = Math.Min((int)place, Count - 2);
        double share = place - lower;
        double loss = s_losses[lower] * Math.Pow(s_losses[lower + 1] / s_losses[lower], share);
        return (loss * Math.Pow(8.0, (2.0 * Math.Clamp(damping, 0.0, 1.0)) - 1.0), s_slopes[lower] + ((s_slopes[lower + 1] - s_slopes[lower]) * share));
    }

    /// <summary>Ausklingzeit eines Teiltons, wenn der Grundton <paramref name="decaySeconds"/> ausklingt.</summary>
    public static double DecayAt(double decaySeconds, double loss, double slope, double fundamentalHertz, double hertz)
        => decaySeconds * (1.0 + (loss * Math.Pow(fundamentalHertz / 1_000.0, slope))) / (1.0 + (loss * Math.Pow(hertz / 1_000.0, slope)));
}
