namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Vorlage für die Verschaltung der Operatoren: welche Verbindungen (Tiefe 1), welche Träger, wo die Rückkopplung sitzt.
/// Eine Vorlage ist nur der Startpunkt – danach lässt sich jede Verbindung frei ändern.
/// </summary>
/// <param name="Identifier">Kennung („dx7.5“, „fm8.pairs“).</param>
/// <param name="Name">Name in beiden Sprachen.</param>
/// <param name="Connections">Verbindungen (Modulator, Ziel), Operatoren 1–8.</param>
/// <param name="Carriers">Hörbare Operatoren.</param>
/// <param name="FeedbackSource">Rückgeführter Operator.</param>
/// <param name="FeedbackTarget">Operator, in den die Rückkopplung geht.</param>
/// <param name="OperatorCount">6 für DX7-Vorlagen, 8 für die erweiterten.</param>
public sealed record FmAlgorithm(
    string Identifier,
    LocalizedName Name,
    IReadOnlyList<(int Modulator, int Target)> Connections,
    IReadOnlyList<int> Carriers,
    int FeedbackSource,
    int FeedbackTarget,
    int OperatorCount)
{
    /// <summary>Überträgt die Vorlage auf einen Klang (Operator-Werte bleiben, nur die Verschaltung ändert sich).</summary>
    public void ApplyTo(FmPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        Array.Clear(patch.ModulationDepths);
        foreach ((int modulator, int target) in Connections)
        {
            patch.SetModulationDepth(modulator, target, 1.0);
        }

        for (int operatorNumber = 1; operatorNumber <= FmPatch.OperatorCount; operatorNumber++)
        {
            FmOperatorSettings op = patch.Operator(operatorNumber);
            op.IsCarrier = Carriers.Contains(operatorNumber);
            if (OperatorCount == FmPatch.OperatorCount)
            {
                op.IsEnabled = true;
            }
        }

        patch.FeedbackSource = FeedbackSource;
        patch.FeedbackTarget = FeedbackTarget;
        patch.AlgorithmIdentifier = Identifier;
    }

    /// <summary>True, wenn der Klang genau dieser Vorlage entspricht (Tiefe 1 je Verbindung).</summary>
    public bool Matches(FmPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        for (int modulator = 1; modulator <= FmPatch.OperatorCount; modulator++)
        {
            for (int target = 1; target <= FmPatch.OperatorCount; target++)
            {
                double expected = Connections.Contains((modulator, target)) ? 1.0 : 0.0;
                if (Math.Abs(patch.ModulationDepth(modulator, target) - expected) > 1e-9)
                {
                    return false;
                }
            }
        }

        return patch.FeedbackSource == FeedbackSource && patch.FeedbackTarget == FeedbackTarget
            && Enumerable.Range(1, OperatorCount).All(operatorNumber => patch.Operator(operatorNumber).IsCarrier == Carriers.Contains(operatorNumber));
    }
}

/// <summary>
/// Alle Vorlagen: die 32 Algorithmen des DX7 und eigene Vorlagen für acht Operatoren
/// (keine Nachbildung der Algorithmen anderer Hersteller).
/// </summary>
public static class FmAlgorithms
{
    private static readonly FmAlgorithm[] Dx7Algorithms = [.. Enumerable.Range(1, 32).Select(CreateDx7)];

    private static readonly FmAlgorithm[] EightOperatorAlgorithms =
    [
        Define("fm8.stack", "Eight-stack", "Achter-Stapel", "8>7 7>6 6>5 5>4 4>3 3>2 2>1", "1", "8>8"),
        Define("fm8.two-stacks", "Two stacks of four", "Zwei Viererstapel", "4>3 3>2 2>1 8>7 7>6 6>5", "1 5", "8>8"),
        Define("fm8.pairs", "Four pairs", "Vier Paare", "2>1 4>3 6>5 8>7", "1 3 5 7", "8>8"),
        Define("fm8.three-stacks", "Three stacks", "Drei Stapel", "3>2 2>1 6>5 5>4 8>7", "1 4 7", "8>8"),
        Define("fm8.pair-and-six", "Pair and six-stack", "Paar und Sechserstapel", "2>1 8>7 7>6 6>5 5>4 4>3", "1 3", "8>8"),
        Define("fm8.fan", "Three into one, three into one", "Drei auf eins, drei auf eins", "2>1 3>1 4>1 6>5 7>5 8>5", "1 5", "8>8"),
        Define("fm8.tree", "Tree", "Baum", "8>4 7>4 6>3 5>3 4>2 3>2 2>1", "1", "8>8"),
        Define("fm8.shared-stack", "Two carriers, shared stack", "Zwei Träger, gemeinsamer Stapel", "8>7 7>6 6>5 5>1 5>2 4>3 3>2", "1 2", "8>8"),
        Define("fm8.bell", "Bell with three modulators", "Glocke mit drei Modulatoren", "2>1 4>3 6>5 7>5 8>5", "1 3 5", "7>7"),
        Define("fm8.cross", "Stack with cross", "Stapel mit Kreuz", "8>7 7>6 7>5 6>4 5>4 4>3 2>1", "1 3", "8>8"),
        Define("fm8.one-to-seven", "One modulator, seven carriers", "Ein Modulator, sieben Träger", "8>1 8>2 8>3 8>4 8>5 8>6 8>7", "1 2 3 4 5 6 7", "8>8"),
        Define("fm8.additive", "Eight carriers (additive)", "Acht Träger (additiv)", string.Empty, "1 2 3 4 5 6 7 8", "8>8"),
    ];

    /// <summary>Alle Vorlagen: DX7 1–32, dann die Achter-Vorlagen.</summary>
    public static IReadOnlyList<FmAlgorithm> All { get; } = [.. Dx7Algorithms, .. EightOperatorAlgorithms];

    /// <summary>Die erweiterten Vorlagen für acht Operatoren.</summary>
    public static IReadOnlyList<FmAlgorithm> EightOperator => EightOperatorAlgorithms;

    /// <summary>DX7-Algorithmus 1 bis 32.</summary>
    public static FmAlgorithm Dx7(int algorithmNumber) => Dx7Algorithms[Math.Clamp(algorithmNumber, 1, 32) - 1];

    /// <summary>Vorlage über ihre Kennung; null, wenn unbekannt.</summary>
    public static FmAlgorithm? Find(string identifier) => All.FirstOrDefault(algorithm => algorithm.Identifier == identifier);

    /// <summary>Erste Vorlage, der der Klang genau entspricht; null bei freier Verschaltung.</summary>
    public static FmAlgorithm? Matching(FmPatch patch) => All.FirstOrDefault(algorithm => algorithm.Matches(patch));

    private static FmAlgorithm CreateDx7(int algorithmNumber)
    {
        Dx7Algorithm source = Fm.Dx7Algorithms.Get(algorithmNumber);
        List<(int Modulator, int Target)> connections = [];
        List<int> carriers = [];
        for (int target = 1; target <= 6; target++)
        {
            for (int modulator = target + 1; modulator <= 6; modulator++)
            {
                if (source.Modulates(modulator, target))
                {
                    connections.Add((modulator, target));
                }
            }

            if (source.IsCarrier(target))
            {
                carriers.Add(target);
            }
        }

        string number = algorithmNumber.ToString(CultureInfo.InvariantCulture);
        return new FmAlgorithm("dx7." + number, new LocalizedName("DX7 algorithm " + number, "DX7-Algorithmus " + number),
            connections, carriers, source.FeedbackSourceOperator, source.FeedbackTargetOperator, 6);
    }

    private static FmAlgorithm Define(string identifier, string english, string german, string connections, string carriers, string feedback)
    {
        List<(int Modulator, int Target)> parsedConnections = [.. connections
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(connection => (connection[0] - '0', connection[2] - '0'))];
        List<int> parsedCarriers = [.. carriers.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(carrier => carrier[0] - '0')];
        return new FmAlgorithm(identifier, new LocalizedName(english, german), parsedConnections, parsedCarriers, feedback[0] - '0', feedback[2] - '0', 8);
    }
}
