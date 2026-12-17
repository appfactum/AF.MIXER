using System.Text;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Ausführungsplan eines Patches, außerhalb des Audio-Threads übersetzt und dann als Ganzes ausgetauscht. Der Graph
/// (Kabel und Normalverbindungen) wird mit Tarjan in stark zusammenhängende Komponenten zerlegt: Module ohne
/// Rückkopplung laufen in topologischer Reihenfolge blockweise, Rückkopplungsschleifen Sample für Sample mit einem
/// Sample Verzögerung am schließenden Kabel.
/// </summary>
public sealed class RackPlan
{
    private static readonly double[] ZeroBuffer = new double[RackModuleProcessor.BlockSize];

    private readonly RackPlanStep[] _steps;
    private readonly RackModuleProcessor[] _processors;

    private RackPlan(string structureKey, RackModuleProcessor[] processors, RackPlanStep[] steps, Dictionary<int, RackModuleProcessor> processorsById)
    {
        StructureKey = structureKey;
        Processors = processors;
        _processors = processors;
        _steps = steps;
        ProcessorsById = processorsById;
        foreach (RackModuleProcessor processor in processors)
        {
            Midi ??= processor as RackMidiProcessor;
            Output ??= processor as RackOutputProcessor;
        }
    }

    /// <summary>Kennung des Aufbaus (Module und Kabel, ohne Reglerwerte).</summary>
    public string StructureKey { get; }

    /// <summary>Alle Module in Ausführungsreihenfolge.</summary>
    public IReadOnlyList<RackModuleProcessor> Processors { get; }

    /// <summary>Module nach Kennung.</summary>
    public IReadOnlyDictionary<int, RackModuleProcessor> ProcessorsById { get; }

    /// <summary>Das MIDI-Modul.</summary>
    public RackMidiProcessor? Midi { get; }

    /// <summary>Das Ausgangsmodul.</summary>
    public RackOutputProcessor? Output { get; }

    /// <summary>Zahl der Rückkopplungsschleifen (für Tests und die Hilfe).</summary>
    public int FeedbackLoopCount => _steps.Count(step => step.Members.Length > 1 || step.DelayLinks.Length > 0);

    /// <summary>Kennung des Aufbaus eines Patches: Module (Kennung, Typ) und Kabel – gleiche Kennung = gleicher Plan.</summary>
    public static string ComputeStructureKey(RackPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        StringBuilder builder = new();
        foreach (RackModuleState module in patch.Modules.OrderBy(module => module.Id))
        {
            builder.Append(module.Id.ToString(CultureInfo.InvariantCulture)).Append(':').Append(module.Type).Append(';');
        }

        builder.Append('|');
        foreach (RackCable cable in patch.Cables.OrderBy(cable => cable.ToModule).ThenBy(cable => cable.ToPort, StringComparer.Ordinal))
        {
            builder.Append(cable.FromModule.ToString(CultureInfo.InvariantCulture)).Append('.').Append(cable.FromPort).Append('>')
                .Append(cable.ToModule.ToString(CultureInfo.InvariantCulture)).Append('.').Append(cable.ToPort).Append(';');
        }

        return builder.ToString();
    }

    /// <summary>
    /// Übersetzt einen Patch. <paramref name="processorFor"/> liefert je Modul die Klangerzeugung (wiederverwendet oder
    /// neu); unbekannte Module liefern null und bleiben stumm.
    /// </summary>
    public static RackPlan Compile(RackPatch patch, Func<RackModuleState, RackModuleProcessor?> processorFor)
    {
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(processorFor);

        List<RackModuleProcessor> nodes = [];
        Dictionary<int, RackModuleProcessor> byId = [];
        Dictionary<string, RackModuleProcessor> firstOfType = new(StringComparer.Ordinal);
        foreach (RackModuleState module in patch.Modules)
        {
            if (processorFor(module) is { } processor)
            {
                processor.ModuleId = module.Id;
                nodes.Add(processor);
                byId[module.Id] = processor;
                firstOfType.TryAdd(module.Type, processor);
            }
        }

        Dictionary<(int Module, string Port), RackCable> cablesByInput = [];
        foreach (RackCable cable in patch.Cables)
        {
            cablesByInput.TryAdd((cable.ToModule, cable.ToPort), cable);
        }

        // Eingänge auflösen: Kabel, sonst Normalverbindung, sonst feste Spannung. Kanten des Graphen merken.
        int nodeCount = nodes.Count;
        Dictionary<RackModuleProcessor, int> nodeIndex = [];
        for (int index = 0; index < nodeCount; index++)
        {
            nodeIndex[nodes[index]] = index;
        }

        double[][][] inputBuffers = new double[nodeCount][][];
        int[][] inputSources = new int[nodeCount][];
        bool[][] inputIsCable = new bool[nodeCount][];
        ulong[] patchedMasks = new ulong[nodeCount];
        Dictionary<double, double[]> constantBuffers = [];
        for (int index = 0; index < nodeCount; index++)
        {
            RackModuleProcessor processor = nodes[index];
            IReadOnlyList<RackPortDescriptor> inputs = processor.Descriptor.Inputs;
            inputBuffers[index] = new double[inputs.Count][];
            inputSources[index] = new int[inputs.Count];
            inputIsCable[index] = new bool[inputs.Count];
            for (int inputIndex = 0; inputIndex < inputs.Count; inputIndex++)
            {
                RackPortDescriptor port = inputs[inputIndex];
                inputSources[index][inputIndex] = -1;
                if (cablesByInput.TryGetValue((processor.ModuleId, port.Name), out RackCable? cable)
                    && byId.TryGetValue(cable.FromModule, out RackModuleProcessor? source)
                    && source.Descriptor.FindOutput(cable.FromPort) is int outputIndex and >= 0)
                {
                    inputBuffers[index][inputIndex] = source.Outputs[outputIndex];
                    inputSources[index][inputIndex] = nodeIndex[source];
                    inputIsCable[index][inputIndex] = true;
                    patchedMasks[index] |= 1UL << inputIndex;
                    continue;
                }

                if (cablesByInput.ContainsKey((processor.ModuleId, port.Name)))
                {
                    // Kabel von einem unbekannten Modul: gesteckt, aber stumm.
                    inputBuffers[index][inputIndex] = ZeroBuffer;
                    patchedMasks[index] |= 1UL << inputIndex;
                    continue;
                }

                RackNormal? normal = port.Normal;
                if (normal?.ModuleType is { } normalType && normal.Port is { } normalPort
                    && firstOfType.TryGetValue(normalType, out RackModuleProcessor? normalSource)
                    && normalSource != processor
                    && normalSource.Descriptor.FindOutput(normalPort) is int normalOutput and >= 0)
                {
                    inputBuffers[index][inputIndex] = normalSource.Outputs[normalOutput];
                    inputSources[index][inputIndex] = nodeIndex[normalSource];
                    continue;
                }

                double volts = normal is { ModuleType: null } ? normal.Volts : 0.0;
                inputBuffers[index][inputIndex] = volts == 0.0 ? ZeroBuffer : constantBuffer(constantBuffers, volts);
            }
        }

        // Stark zusammenhängende Komponenten (Tarjan) – in umgekehrt topologischer Reihenfolge geliefert.
        List<int>[] successors = new List<int>[nodeCount];
        for (int index = 0; index < nodeCount; index++)
        {
            successors[index] = [];
        }

        for (int target = 0; target < nodeCount; target++)
        {
            foreach (int source in inputSources[target])
            {
                if (source >= 0 && !successors[source].Contains(target))
                {
                    successors[source].Add(target);
                }
            }
        }

        List<List<int>> components = TarjanComponents(nodeCount, successors);
        components.Reverse();

        List<RackPlanStep> steps = [];
        List<RackModuleProcessor> ordered = [];
        foreach (List<int> component in components)
        {
            // Innerhalb einer Schleife gilt die Reihenfolge der Module im Patch; Kabel von hinten nach vorn (oder auf sich
            // selbst) werden um ein Sample verzögert.
            component.Sort();
            Dictionary<int, int> positionInComponent = [];
            for (int position = 0; position < component.Count; position++)
            {
                positionInComponent[component[position]] = position;
            }

            List<RackDelayLink> delayLinks = [];
            RackModuleProcessor[] members = new RackModuleProcessor[component.Count];
            RackInputs[] memberInputs = new RackInputs[component.Count];
            for (int position = 0; position < component.Count; position++)
            {
                int node = component[position];
                double[][] buffers = inputBuffers[node];
                for (int inputIndex = 0; inputIndex < buffers.Length; inputIndex++)
                {
                    int source = inputSources[node][inputIndex];
                    if (source >= 0 && positionInComponent.TryGetValue(source, out int sourcePosition) && sourcePosition >= position)
                    {
                        double[] delayed = new double[RackModuleProcessor.BlockSize];
                        delayLinks.Add(new RackDelayLink(buffers[inputIndex], delayed));
                        buffers[inputIndex] = delayed;
                    }
                }

                members[position] = nodes[node];
                memberInputs[position] = new RackInputs(buffers, patchedMasks[node]);
                ordered.Add(nodes[node]);
            }

            steps.Add(new RackPlanStep(members, memberInputs, [.. delayLinks]));
        }

        return new RackPlan(ComputeStructureKey(patch), [.. ordered], [.. steps], byId);
    }

    /// <summary>Rechnet einen Block (höchstens <see cref="RackModuleProcessor.BlockSize"/> interne Samples).</summary>
    public void Process(int count)
    {
        foreach (RackModuleProcessor processor in _processors)
        {
            processor.BeginBlock();
        }

        foreach (RackPlanStep step in _steps)
        {
            long startTicks = Stopwatch.GetTimestamp();
            RackModuleProcessor[] members = step.Members;
            RackInputs[] inputs = step.Inputs;
            if (members.Length == 1 && step.DelayLinks.Length == 0)
            {
                members[0].Process(in inputs[0], 0, count);
            }
            else
            {
                RackDelayLink[] links = step.DelayLinks;
                for (int sampleIndex = 0; sampleIndex < count; sampleIndex++)
                {
                    foreach (RackDelayLink link in links)
                    {
                        link.Target[sampleIndex] = sampleIndex == 0 ? link.Carry : link.Source[sampleIndex - 1];
                    }

                    for (int memberIndex = 0; memberIndex < members.Length; memberIndex++)
                    {
                        members[memberIndex].Process(in inputs[memberIndex], sampleIndex, sampleIndex + 1);
                    }
                }

                foreach (RackDelayLink link in links)
                {
                    double carry = link.Source[count - 1];
                    link.Carry = double.IsFinite(carry) ? carry : 0.0;
                }
            }

            double ticksPerMember = (Stopwatch.GetTimestamp() - startTicks) / (double)members.Length;
            foreach (RackModuleProcessor member in members)
            {
                member.FinishBlock(count);
                member.AverageTicksPerBlock += (ticksPerMember - member.AverageTicksPerBlock) * 0.02;
            }
        }
    }

    /// <summary>Löscht die Zustände aller Module und Verzögerungen.</summary>
    public void Reset()
    {
        foreach (RackPlanStep step in _steps)
        {
            foreach (RackDelayLink link in step.DelayLinks)
            {
                link.Carry = 0.0;
                Array.Clear(link.Target);
            }
        }

        foreach (RackModuleProcessor processor in _processors)
        {
            processor.Reset();
        }
    }

    // Tarjan, rekursiv (höchstens 64 Module).
    private static List<List<int>> TarjanComponents(int nodeCount, List<int>[] successors)
    {
        int[] indices = new int[nodeCount];
        int[] lowLinks = new int[nodeCount];
        bool[] onStack = new bool[nodeCount];
        Array.Fill(indices, -1);
        Stack<int> stack = new();
        List<List<int>> components = [];
        int nextIndex = 0;

        void visit(int node)
        {
            indices[node] = nextIndex;
            lowLinks[node] = nextIndex;
            nextIndex++;
            stack.Push(node);
            onStack[node] = true;
            foreach (int successor in successors[node])
            {
                if (indices[successor] < 0)
                {
                    visit(successor);
                    lowLinks[node] = Math.Min(lowLinks[node], lowLinks[successor]);
                }
                else if (onStack[successor])
                {
                    lowLinks[node] = Math.Min(lowLinks[node], indices[successor]);
                }
            }

            if (lowLinks[node] == indices[node])
            {
                List<int> component = [];
                int member;
                do
                {
                    member = stack.Pop();
                    onStack[member] = false;
                    component.Add(member);
                }
                while (member != node);
                components.Add(component);
            }
        }

        for (int node = 0; node < nodeCount; node++)
        {
            if (indices[node] < 0)
            {
                visit(node);
            }
        }

        return components;
    }

    // Puffer mit einer festen Spannung (je Spannung einmal je Plan).
    private static double[] constantBuffer(Dictionary<double, double[]> buffers, double volts)
    {
        if (!buffers.TryGetValue(volts, out double[]? buffer))
        {
            buffer = new double[RackModuleProcessor.BlockSize];
            Array.Fill(buffer, volts);
            buffers[volts] = buffer;
        }

        return buffer;
    }

    // Ein Schritt: ein Modul oder eine Rückkopplungsschleife.
    private sealed record RackPlanStep(RackModuleProcessor[] Members, RackInputs[] Inputs, RackDelayLink[] DelayLinks);

    // Verzögertes Kabel einer Schleife: Ziel[s] = Quelle[s − 1].
    private sealed class RackDelayLink(double[] source, double[] target)
    {
        public double[] Source { get; } = source;

        public double[] Target { get; } = target;

        public double Carry { get; set; }
    }
}
