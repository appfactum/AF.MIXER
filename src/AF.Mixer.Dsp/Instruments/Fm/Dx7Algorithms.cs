namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Die 32 Algorithmen des DX7: welcher Operator welchen moduliert, welche hörbar sind (Träger)
/// und wo die Rückkopplung sitzt. Operatoren sind 1 bis 6; Modulatoren haben immer eine höhere Nummer
/// als ihr Ziel, deshalb werden sie von 6 nach 1 berechnet. Die Rückkopplung kann eine Schleife über
/// mehrere Operatoren bilden (Algorithmen 4 und 6).
/// </summary>
public static class Dx7Algorithms
{
    private static readonly Dx7Algorithm[] AllAlgorithms =
    [
        Define("2>1 4>3 5>4 6>5", "1 3", "6>6"),
        Define("2>1 4>3 5>4 6>5", "1 3", "2>2"),
        Define("2>1 3>2 5>4 6>5", "1 4", "6>6"),
        Define("2>1 3>2 5>4 6>5", "1 4", "4>6"),
        Define("2>1 4>3 6>5", "1 3 5", "6>6"),
        Define("2>1 4>3 6>5", "1 3 5", "5>6"),
        Define("2>1 4>3 5>3 6>5", "1 3", "6>6"),
        Define("2>1 4>3 5>3 6>5", "1 3", "4>4"),
        Define("2>1 4>3 5>3 6>5", "1 3", "2>2"),
        Define("2>1 3>2 5>4 6>4", "1 4", "3>3"),
        Define("2>1 3>2 5>4 6>4", "1 4", "6>6"),
        Define("2>1 4>3 5>3 6>3", "1 3", "2>2"),
        Define("2>1 4>3 5>3 6>3", "1 3", "6>6"),
        Define("2>1 4>3 5>4 6>4", "1 3", "6>6"),
        Define("2>1 4>3 5>4 6>4", "1 3", "2>2"),
        Define("2>1 3>1 4>3 5>1 6>5", "1", "6>6"),
        Define("2>1 3>1 4>3 5>1 6>5", "1", "2>2"),
        Define("2>1 3>1 4>1 5>4 6>5", "1", "3>3"),
        Define("2>1 3>2 6>4 6>5", "1 4 5", "6>6"),
        Define("3>1 3>2 5>4 6>4", "1 2 4", "3>3"),
        Define("3>1 3>2 6>4 6>5", "1 2 4 5", "3>3"),
        Define("2>1 6>3 6>4 6>5", "1 3 4 5", "6>6"),
        Define("3>2 6>4 6>5", "1 2 4 5", "6>6"),
        Define("6>3 6>4 6>5", "1 2 3 4 5", "6>6"),
        Define("6>4 6>5", "1 2 3 4 5", "6>6"),
        Define("3>2 5>4 6>4", "1 2 4", "6>6"),
        Define("3>2 5>4 6>4", "1 2 4", "3>3"),
        Define("2>1 4>3 5>4", "1 3 6", "5>5"),
        Define("4>3 6>5", "1 2 3 5", "6>6"),
        Define("4>3 5>4", "1 2 3 6", "5>5"),
        Define("6>5", "1 2 3 4 5", "6>6"),
        Define(string.Empty, "1 2 3 4 5 6", "6>6"),
    ];

    /// <summary>Algorithmus 1 bis 32.</summary>
    public static Dx7Algorithm Get(int algorithmNumber) => AllAlgorithms[Math.Clamp(algorithmNumber, 1, 32) - 1];

    private static Dx7Algorithm Define(string modulations, string carriers, string feedback)
    {
        bool[,] modulates = new bool[7, 7];
        foreach (string modulation in modulations.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            modulates[modulation[0] - '0', modulation[2] - '0'] = true;
        }

        bool[] isCarrier = new bool[7];
        foreach (string carrier in carriers.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            isCarrier[carrier[0] - '0'] = true;
        }

        return new Dx7Algorithm(modulates, isCarrier, feedback[0] - '0', feedback[2] - '0');
    }
}

/// <summary>Ein Algorithmus: Verschaltung der sechs Operatoren.</summary>
public sealed class Dx7Algorithm
{
    private readonly bool[,] _modulates;
    private readonly bool[] _isCarrier;
    private readonly int[] _modulatorMasks;

    internal Dx7Algorithm(bool[,] modulates, bool[] isCarrier, int feedbackSourceOperator, int feedbackTargetOperator)
    {
        _modulates = modulates;
        _isCarrier = isCarrier;
        FeedbackSourceOperator = feedbackSourceOperator;
        FeedbackTargetOperator = feedbackTargetOperator;
        CarrierCount = isCarrier.Count(isCarrierOperator => isCarrierOperator);
        int[] masks = new int[7];
        for (int target = 1; target <= 6; target++)
        {
            for (int modulator = 1; modulator <= 6; modulator++)
            {
                if (modulator > target && modulates[modulator, target])
                {
                    masks[target] |= 1 << modulator;
                }
            }
        }

        _modulatorMasks = masks;
    }

    /// <summary>
    /// Je Operator die Bitmaske der höheren Operatoren, die ihn modulieren (Bit n = Operator n) – schnell je Sample.
    /// </summary>
    public ReadOnlySpan<int> ModulatorMasks => _modulatorMasks;

    /// <summary>Operator, dessen Ausgang zurückgeführt wird.</summary>
    public int FeedbackSourceOperator { get; }

    /// <summary>Operator, in dessen Phase die Rückkopplung eingeht.</summary>
    public int FeedbackTargetOperator { get; }

    /// <summary>Anzahl hörbarer Operatoren.</summary>
    public int CarrierCount { get; }

    /// <summary>True, wenn <paramref name="modulatorOperator"/> den Operator <paramref name="targetOperator"/> moduliert.</summary>
    public bool Modulates(int modulatorOperator, int targetOperator) => _modulates[modulatorOperator, targetOperator];

    /// <summary>True, wenn der Operator hörbar ist.</summary>
    public bool IsCarrier(int operatorNumber) => _isCarrier[operatorNumber];
}
