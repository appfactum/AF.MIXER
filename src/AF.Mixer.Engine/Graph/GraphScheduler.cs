namespace AF.Mixer.Engine.Graph;

/// <summary>
/// Arbeitet einen <see cref="CompiledAudioGraph"/> pro Block auf mehreren Kernen ab.
/// Jeder Knoten zählt seine offenen Eingänge herunter; sobald alle Vorgänger fertig sind, kommt er in eine
/// sperrfreie Warteschlange, aus der der Audio-Thread und eigene Worker-Threads (nicht der .NET-ThreadPool)
/// Arbeit holen. Unabhängige Spuren laufen so parallel, Busse und Master warten genau so lange wie nötig.
/// </summary>
public sealed class GraphScheduler : IDisposable
{
    private const int SpinIterationsBeforeYield = 64;

    private readonly Thread[] _workerThreads;
    private readonly ManualResetEventSlim _blockStartedSignal = new(false);
    private readonly long[] _threadBusyTicks;
    private int[] _pendingInputCounts = [];
    private BoundedMessageQueue<int> _readyQueue = new(16);
    private CompiledAudioGraph? _currentGraph;
    private ProcessContext _currentContext;
    private int _completedNodeCount;
    private int _activeWorkerCount;
    private int _blockGeneration;
    private volatile bool _isShuttingDown;
    private readonly bool _isRealtime;

    /// <summary>Startet den Scheduler.</summary>
    /// <param name="workerThreadCount">Zusätzliche Worker neben dem Audio-Thread; 0 = alles im Audio-Thread.</param>
    /// <param name="isRealtime">
    /// True: Die Worker rechnen für die Audioausgabe und laufen mit Echtzeit-Vorrang (unter Windows als „Pro Audio“
    /// angemeldet). False (Export, Einfrieren, Vorausberechnung): normale Priorität – solche Arbeit im Hintergrund darf
    /// der laufenden Wiedergabe keine Rechenzeit streitig machen.
    /// </param>
    public GraphScheduler(int workerThreadCount, bool isRealtime = true)
    {
        _isRealtime = isRealtime;
        ArgumentOutOfRangeException.ThrowIfNegative(workerThreadCount);
        _workerThreads = new Thread[workerThreadCount];
        _threadBusyTicks = new long[workerThreadCount + 1];
        for (int workerIndex = 0; workerIndex < workerThreadCount; workerIndex++)
        {
            int threadSlot = workerIndex + 1;
            Thread workerThread = new(() => RunWorker(threadSlot))
            {
                IsBackground = true,
                Name = $"AF.MIXER audio worker {workerIndex + 1}",
                Priority = isRealtime ? ThreadPriority.Highest : ThreadPriority.Normal,
            };
            _workerThreads[workerIndex] = workerThread;
            workerThread.Start();
        }
    }

    /// <summary>Empfohlene Workerzahl: alle Kerne bis auf einen, höchstens 15.</summary>
    public static int RecommendedWorkerThreadCount => Math.Clamp(Environment.ProcessorCount - 1, 0, 15);

    /// <summary>True: Die Worker laufen mit Echtzeit-Vorrang für die Audioausgabe (nicht bei Export und Einfrieren).</summary>
    public bool IsRealtime => _isRealtime;

    /// <summary>Anzahl der Worker-Threads.</summary>
    public int WorkerThreadCount => _workerThreads.Length;

    /// <summary>Anzahl der Audio-Threads (Haupt-Audio-Thread plus Worker) für die Last-Anzeige je Kern.</summary>
    public int AudioThreadCount => _threadBusyTicks.Length;

    /// <summary>
    /// Summierte Rechenzeit (Stopwatch-Ticks) je Audio-Thread seit dem Start; Index 0 ist der Audio-Thread des
    /// Treibers. Die Anzeige bildet Differenzen über ihr Messintervall.
    /// </summary>
    public void CopyThreadBusyTicks(Span<long> destination)
    {
        int count = Math.Min(destination.Length, _threadBusyTicks.Length);
        for (int threadIndex = 0; threadIndex < count; threadIndex++)
        {
            destination[threadIndex] = Interlocked.Read(ref _threadBusyTicks[threadIndex]);
        }
    }

    /// <summary>
    /// Bereitet den Scheduler auf einen Graphen vor (Arbeitsspeicher anlegen). Nicht im Echtzeit-Thread aufrufen.
    /// </summary>
    public void PrepareFor(CompiledAudioGraph graph)
    {
        if (_pendingInputCounts.Length < graph.Nodes.Count)
        {
            _pendingInputCounts = new int[graph.Nodes.Count];
            _readyQueue = new BoundedMessageQueue<int>(graph.Nodes.Count * 2);
        }
    }

    /// <summary>Verarbeitet einen Block des Graphen. Kehrt zurück, wenn alle Knoten fertig sind.</summary>
    public void ProcessBlock(CompiledAudioGraph graph, in ProcessContext context)
    {
        int nodeCount = graph.Nodes.Count;
        if (_pendingInputCounts.Length < nodeCount)
        {
            throw new InvalidOperationException("PrepareFor must be called before a new graph is processed.");
        }

        _currentGraph = graph;
        _currentContext = context;
        Array.Copy(graph.InitialPendingInputCounts, _pendingInputCounts, nodeCount);
        Volatile.Write(ref _completedNodeCount, 0);
        foreach (int rootNodeIndex in graph.RootNodeIndices)
        {
            _readyQueue.TryEnqueue(rootNodeIndex);
        }

        if (_workerThreads.Length > 0 && nodeCount > 1)
        {
            Volatile.Write(ref _activeWorkerCount, _workerThreads.Length);
            Interlocked.Increment(ref _blockGeneration);
            _blockStartedSignal.Set();
            ProcessUntilBlockComplete(nodeCount, 0);

            SpinWait completionWait = default;
            while (Volatile.Read(ref _activeWorkerCount) > 0)
            {
                completionWait.SpinOnce(sleep1Threshold: -1);
            }

            _blockStartedSignal.Reset();
        }
        else
        {
            ProcessUntilBlockComplete(nodeCount, 0);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _isShuttingDown = true;
        Interlocked.Increment(ref _blockGeneration);
        _blockStartedSignal.Set();
        foreach (Thread workerThread in _workerThreads)
        {
            workerThread.Join(TimeSpan.FromSeconds(1));
        }

        _blockStartedSignal.Dispose();
    }

    private void RunWorker(int threadSlot)
    {
        nint realtimeHandle = _isRealtime ? RealtimeThreadPriority.Enter() : 0;
        try
        {
            RunWorkerLoop(threadSlot);
        }
        finally
        {
            RealtimeThreadPriority.Leave(realtimeHandle);
        }
    }

    private void RunWorkerLoop(int threadSlot)
    {
        int lastProcessedGeneration = 0;
        while (!_isShuttingDown)
        {
            int observedGeneration = Volatile.Read(ref _blockGeneration);
            if (observedGeneration == lastProcessedGeneration)
            {
                // Kurz aktiv warten (der nächste Block folgt meist nach wenigen Millisekunden), dann schlafen.
                SpinWait idleWait = default;
                while (Volatile.Read(ref _blockGeneration) == lastProcessedGeneration && idleWait.Count < SpinIterationsBeforeYield)
                {
                    idleWait.SpinOnce(sleep1Threshold: -1);
                }

                if (Volatile.Read(ref _blockGeneration) == lastProcessedGeneration)
                {
                    _blockStartedSignal.Wait();
                    if (Volatile.Read(ref _blockGeneration) == lastProcessedGeneration)
                    {
                        Thread.Yield();
                    }
                }

                continue;
            }

            lastProcessedGeneration = observedGeneration;
            if (_isShuttingDown)
            {
                break;
            }

            CompiledAudioGraph? graph = _currentGraph;
            if (graph is not null)
            {
                ProcessUntilBlockComplete(graph.Nodes.Count, threadSlot);
            }

            Interlocked.Decrement(ref _activeWorkerCount);
        }
    }

    private void ProcessUntilBlockComplete(int nodeCount, int threadSlot)
    {
        long busyTicks = 0;
        SpinWait emptyQueueWait = default;
        while (Volatile.Read(ref _completedNodeCount) < nodeCount)
        {
            if (_readyQueue.TryDequeue(out int nodeIndex))
            {
                busyTicks += ExecuteNode(nodeIndex);
                emptyQueueWait.Reset();
            }
            else
            {
                emptyQueueWait.SpinOnce(sleep1Threshold: -1);
            }
        }

        Interlocked.Add(ref _threadBusyTicks[threadSlot], busyTicks);
    }

    private long ExecuteNode(int nodeIndex)
    {
        CompiledAudioGraph graph = _currentGraph!;
        AudioNode node = graph.Nodes[nodeIndex];
        int frameCount = _currentContext.FrameCount;
        long startTimestamp = Stopwatch.GetTimestamp();

        int[] predecessorIndices = graph.PredecessorIndices[nodeIndex];
        if (predecessorIndices.Length > 0)
        {
            node.InputBuffer.Clear(frameCount);
            foreach (int predecessorIndex in graph.SummedPredecessorIndices[nodeIndex])
            {
                node.InputBuffer.AddFrom(graph.Nodes[predecessorIndex].OutputBuffer, frameCount);
            }
        }

        node.Process(in _currentContext);
        long elapsedTicks = Stopwatch.GetTimestamp() - startTimestamp;
        node.NoteProcessingTicks(elapsedTicks);

        foreach (int successorIndex in graph.SuccessorIndices[nodeIndex])
        {
            if (Interlocked.Decrement(ref _pendingInputCounts[successorIndex]) == 0)
            {
                _readyQueue.TryEnqueue(successorIndex);
            }
        }

        Interlocked.Increment(ref _completedNodeCount);
        return elapsedTicks;
    }
}
