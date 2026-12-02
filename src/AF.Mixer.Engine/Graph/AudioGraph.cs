namespace AF.Mixer.Engine.Graph;

/// <summary>
/// Baut den Verarbeitungsgraphen auf (Knoten und Verbindungen) und übersetzt ihn in einen
/// <see cref="CompiledAudioGraph"/>, den der Scheduler ohne weitere Berechnungen abarbeiten kann.
/// Wird außerhalb des Echtzeit-Threads benutzt.
/// </summary>
public sealed class AudioGraph
{
    private readonly List<AudioNode> _nodes = [];
    private readonly List<(AudioNode Source, AudioNode Destination)> _connections = [];
    private readonly List<(AudioNode Source, AudioNode Destination)> _dependencies = [];

    /// <summary>Alle Knoten in Einfügereihenfolge.</summary>
    public IReadOnlyList<AudioNode> Nodes => _nodes;

    /// <summary>Fügt einen Knoten hinzu und gibt ihn zurück.</summary>
    public TNode AddNode<TNode>(TNode node)
        where TNode : AudioNode
    {
        if (!_nodes.Contains(node))
        {
            _nodes.Add(node);
        }

        return node;
    }

    /// <summary>Verbindet den Ausgang von <paramref name="sourceNode"/> mit dem Eingang von <paramref name="destinationNode"/>.</summary>
    public void Connect(AudioNode sourceNode, AudioNode destinationNode)
    {
        AddNode(sourceNode);
        AddNode(destinationNode);
        if (!_connections.Contains((sourceNode, destinationNode)))
        {
            _connections.Add((sourceNode, destinationNode));
        }
    }

    /// <summary>
    /// Reihenfolge ohne Signal: <paramref name="destinationNode"/> wird erst nach <paramref name="sourceNode"/>
    /// gerechnet, ohne dessen Ausgang zu summieren (Sidechain liest den Puffer der Quelle direkt).
    /// </summary>
    public void AddDependency(AudioNode sourceNode, AudioNode destinationNode)
    {
        AddNode(sourceNode);
        AddNode(destinationNode);
        if (!_dependencies.Contains((sourceNode, destinationNode)) && !_connections.Contains((sourceNode, destinationNode)))
        {
            _dependencies.Add((sourceNode, destinationNode));
        }
    }

    /// <summary>True, wenn eine Verbindung oder Abhängigkeit von <paramref name="destinationNode"/> zurück zu <paramref name="sourceNode"/> führt.</summary>
    public bool WouldCreateCycle(AudioNode sourceNode, AudioNode destinationNode)
    {
        HashSet<AudioNode> visited = [];
        Stack<AudioNode> pending = new([destinationNode]);
        while (pending.Count > 0)
        {
            AudioNode current = pending.Pop();
            if (ReferenceEquals(current, sourceNode))
            {
                return true;
            }

            if (!visited.Add(current))
            {
                continue;
            }

            foreach ((AudioNode edgeSource, AudioNode edgeDestination) in _connections.Concat(_dependencies))
            {
                if (ReferenceEquals(edgeSource, current))
                {
                    pending.Push(edgeDestination);
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Sortiert die Knoten topologisch (Kahn-Algorithmus) und erzeugt die Abhängigkeitstabellen.
    /// </summary>
    /// <param name="outputNode">Knoten, dessen Ausgang an das Audiogerät geht.</param>
    /// <exception cref="InvalidOperationException">Wenn der Graph einen Zyklus (Rückkopplung) enthält.</exception>
    public CompiledAudioGraph Compile(AudioNode outputNode)
    {
        int nodeCount = _nodes.Count;
        Dictionary<AudioNode, int> nodeIndexByNode = new(nodeCount);
        for (int nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
        {
            nodeIndexByNode[_nodes[nodeIndex]] = nodeIndex;
        }

        List<int>[] successorLists = new List<int>[nodeCount];
        List<int>[] predecessorLists = new List<int>[nodeCount];
        for (int nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
        {
            successorLists[nodeIndex] = [];
            predecessorLists[nodeIndex] = [];
        }

        List<int>[] summedPredecessorLists = new List<int>[nodeCount];
        for (int nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
        {
            summedPredecessorLists[nodeIndex] = [];
        }

        foreach ((AudioNode sourceNode, AudioNode destinationNode) in _connections)
        {
            int sourceIndex = nodeIndexByNode[sourceNode];
            int destinationIndex = nodeIndexByNode[destinationNode];
            successorLists[sourceIndex].Add(destinationIndex);
            predecessorLists[destinationIndex].Add(sourceIndex);
            summedPredecessorLists[destinationIndex].Add(sourceIndex);
        }

        foreach ((AudioNode sourceNode, AudioNode destinationNode) in _dependencies)
        {
            int sourceIndex = nodeIndexByNode[sourceNode];
            int destinationIndex = nodeIndexByNode[destinationNode];
            successorLists[sourceIndex].Add(destinationIndex);
            predecessorLists[destinationIndex].Add(sourceIndex);
        }

        int[] remainingInputCounts = [.. predecessorLists.Select(predecessors => predecessors.Count)];
        Queue<int> readyNodeIndices = new(Enumerable.Range(0, nodeCount).Where(nodeIndex => remainingInputCounts[nodeIndex] == 0));
        List<int> sortedNodeIndices = new(nodeCount);
        while (readyNodeIndices.Count > 0)
        {
            int nodeIndex = readyNodeIndices.Dequeue();
            sortedNodeIndices.Add(nodeIndex);
            foreach (int successorIndex in successorLists[nodeIndex])
            {
                remainingInputCounts[successorIndex]--;
                if (remainingInputCounts[successorIndex] == 0)
                {
                    readyNodeIndices.Enqueue(successorIndex);
                }
            }
        }

        if (sortedNodeIndices.Count != nodeCount)
        {
            throw new InvalidOperationException("The audio graph contains a feedback loop. Use a delay-based send to create feedback.");
        }

        // Neu nummerieren: Position in topologischer Reihenfolge.
        int[] sortedPositionByOriginalIndex = new int[nodeCount];
        for (int sortedPosition = 0; sortedPosition < nodeCount; sortedPosition++)
        {
            sortedPositionByOriginalIndex[sortedNodeIndices[sortedPosition]] = sortedPosition;
        }

        AudioNode[] sortedNodes = [.. sortedNodeIndices.Select(originalIndex => _nodes[originalIndex])];
        int[][] sortedPredecessors = [.. sortedNodeIndices.Select(originalIndex => predecessorLists[originalIndex].Select(predecessor => sortedPositionByOriginalIndex[predecessor]).ToArray())];
        int[][] sortedSuccessors = [.. sortedNodeIndices.Select(originalIndex => successorLists[originalIndex].Select(successor => sortedPositionByOriginalIndex[successor]).ToArray())];
        int[][] sortedSummedPredecessors = [.. sortedNodeIndices.Select(originalIndex => summedPredecessorLists[originalIndex].Select(predecessor => sortedPositionByOriginalIndex[predecessor]).ToArray())];

        if (!nodeIndexByNode.TryGetValue(outputNode, out int outputOriginalIndex))
        {
            throw new InvalidOperationException("The output node is not part of the graph.");
        }

        return new CompiledAudioGraph(sortedNodes, sortedPredecessors, sortedSuccessors, sortedSummedPredecessors, sortedPositionByOriginalIndex[outputOriginalIndex]);
    }
}

/// <summary>
/// Unveränderliche, topologisch sortierte Form des Graphen. Die Engine tauscht sie atomar aus,
/// wenn sich das Projekt ändert.
/// </summary>
public sealed class CompiledAudioGraph
{
    internal CompiledAudioGraph(AudioNode[] nodes, int[][] predecessorIndices, int[][] successorIndices, int[][] summedPredecessorIndices, int outputNodeIndex)
    {
        SummedPredecessorIndices = summedPredecessorIndices;
        Nodes = nodes;
        PredecessorIndices = predecessorIndices;
        SuccessorIndices = successorIndices;
        OutputNodeIndex = outputNodeIndex;
        InitialPendingInputCounts = [.. predecessorIndices.Select(predecessors => predecessors.Length)];
        RootNodeIndices = [.. Enumerable.Range(0, nodes.Length).Where(nodeIndex => predecessorIndices[nodeIndex].Length == 0)];
    }

    /// <summary>Knoten in topologischer Reihenfolge.</summary>
    public IReadOnlyList<AudioNode> Nodes { get; }

    /// <summary>Für jeden Knoten die Indizes seiner Vorgänger.</summary>
    internal int[][] PredecessorIndices { get; }

    /// <summary>Für jeden Knoten die Indizes seiner Nachfolger.</summary>
    internal int[][] SuccessorIndices { get; }

    // Vorgänger, deren Ausgang summiert wird (ohne reine Abhängigkeiten).
    internal int[][] SummedPredecessorIndices { get; }

    /// <summary>Anzahl offener Eingänge je Knoten zu Blockbeginn.</summary>
    internal int[] InitialPendingInputCounts { get; }

    /// <summary>Knoten ohne Eingänge – mit ihnen beginnt jeder Block.</summary>
    internal int[] RootNodeIndices { get; }

    /// <summary>Index des Ausgangsknotens.</summary>
    public int OutputNodeIndex { get; }

    /// <summary>Der Ausgangsknoten.</summary>
    public AudioNode OutputNode => Nodes[OutputNodeIndex];
}
