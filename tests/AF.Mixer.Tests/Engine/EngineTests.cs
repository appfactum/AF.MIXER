using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

public sealed class EngineTests
{
    [Fact]
    public void GraphCompiler_SortsNodesTopologically()
    {
        AudioGraph audioGraph = new();
        RecordingNode masterNode = new("Master");
        RecordingNode busNode = new("Bus");
        RecordingNode firstTrackNode = new("Track 1");
        RecordingNode secondTrackNode = new("Track 2");
        audioGraph.Connect(busNode, masterNode);
        audioGraph.Connect(firstTrackNode, busNode);
        audioGraph.Connect(secondTrackNode, masterNode);

        CompiledAudioGraph compiledGraph = audioGraph.Compile(masterNode);
        List<AudioNode> sortedNodes = [.. compiledGraph.Nodes];

        Assert.True(sortedNodes.IndexOf(firstTrackNode) < sortedNodes.IndexOf(busNode));
        Assert.True(sortedNodes.IndexOf(busNode) < sortedNodes.IndexOf(masterNode));
        Assert.True(sortedNodes.IndexOf(secondTrackNode) < sortedNodes.IndexOf(masterNode));
        Assert.Same(masterNode, compiledGraph.OutputNode);
    }

    [Fact]
    public void GraphCompiler_RejectsFeedbackLoops()
    {
        AudioGraph audioGraph = new();
        RecordingNode firstNode = new("A");
        RecordingNode secondNode = new("B");
        audioGraph.Connect(firstNode, secondNode);
        audioGraph.Connect(secondNode, firstNode);

        Assert.Throws<InvalidOperationException>(() => audioGraph.Compile(secondNode));
    }

    [Fact]
    public void ParallelScheduler_ProducesSameAudioAsSingleThread()
    {
        float[] singleThreadAudio = RenderDemoSeconds(workerThreadCount: 0, seconds: 3.0);
        float[] parallelAudio = RenderDemoSeconds(workerThreadCount: 3, seconds: 3.0);

        Assert.Equal(singleThreadAudio.Length, parallelAudio.Length);
        double largestDifference = 0.0;
        for (int sampleIndex = 0; sampleIndex < singleThreadAudio.Length; sampleIndex++)
        {
            largestDifference = Math.Max(largestDifference, Math.Abs(singleThreadAudio[sampleIndex] - parallelAudio[sampleIndex]));
        }

        Assert.True(largestDifference < 1e-6, $"Largest difference was {largestDifference}.");
        Assert.True(singleThreadAudio.Max(MathF.Abs) > 0.01f, "The demo must produce sound.");
    }

    [Fact]
    public void Playback_RespectsLoopRegion()
    {
        using PlaybackEngine playbackEngine = new(DemoProjectFactory.CreateStageOneDemo(), workerThreadCount: 0);
        playbackEngine.Prepare(48_000, 256);
        playbackEngine.SetLoop(isEnabled: true, startBeat: 4.0, endBeat: 8.0);
        playbackEngine.SeekToBeat(4.0);
        playbackEngine.Play();

        float[] interleavedBlock = new float[512];
        double highestBeatSeen = 0.0;
        for (int blockIndex = 0; blockIndex < 2_000; blockIndex++)
        {
            playbackEngine.RenderInterleaved(interleavedBlock);
            highestBeatSeen = Math.Max(highestBeatSeen, playbackEngine.PositionBeats);
            Assert.InRange(playbackEngine.PositionBeats, 4.0 - 1e-9, 8.0);
        }

        Assert.True(highestBeatSeen > 7.5);
    }

    [Fact]
    public void Solo_SilencesAllOtherTracks_AndIsReversible()
    {
        using PlaybackEngine playbackEngine = new(DemoProjectFactory.CreateStageOneDemo(), workerThreadCount: 0);
        TrackRuntime leadTrack = playbackEngine.Tracks.Single(track => track.Definition.Name == "Lead");

        playbackEngine.SetTrackSolo(leadTrack, isSoloed: true);
        Assert.False(leadTrack.ChannelStrip.IsSoloSuppressed);
        Assert.True(playbackEngine.Tracks.Where(track => track != leadTrack).All(track => track.ChannelStrip.IsSoloSuppressed));

        playbackEngine.SetTrackSolo(leadTrack, isSoloed: false);
        Assert.True(playbackEngine.Tracks.All(track => !track.ChannelStrip.IsSoloSuppressed));
    }

    [Fact]
    public void Solo_ProducesOnlyTheSoloedTrackInTheMix()
    {
        ProjectDocument projectDocument = DemoProjectFactory.CreateStageOneDemo();
        foreach (TrackDefinition trackDefinition in projectDocument.Tracks)
        {
            trackDefinition.IsSoloed = trackDefinition.Name == "Sub";
        }

        using PlaybackEngine playbackEngine = new(projectDocument, workerThreadCount: 0);
        playbackEngine.Prepare(48_000, 256);
        playbackEngine.SeekToBeat(16.0);
        playbackEngine.Play();
        float[] interleavedBlock = new float[512];
        for (int blockIndex = 0; blockIndex < 400; blockIndex++)
        {
            playbackEngine.RenderInterleaved(interleavedBlock);
        }

        Assert.True(playbackEngine.Tracks.Single(track => track.Definition.Name == "Sub").ChannelStrip.Meter.LeftPeak > 0.01f);
        Assert.Equal(0f, playbackEngine.Tracks.Single(track => track.Definition.Name == "Lead").ChannelStrip.Meter.LeftPeak);
    }

    [Fact]
    public void NoteEventSequence_EmitsEventsWithSampleAccurateOffsets()
    {
        MidiClipDefinition clip = new()
        {
            StartBeat = 1.0,
            LengthBeats = 4.0,
            Notes = [new NoteDefinition { StartBeat = 0.5, LengthBeats = 1.0, NoteNumber = 60, Velocity = 1.0 }],
        };
        NoteEventSequence eventSequence = new([clip]);
        Assert.Equal(2, eventSequence.EventCount);

        using AF.Mixer.Engine.Nodes.InstrumentNode instrumentNode = new("Test", new AF.Mixer.Dsp.Instruments.MonoSynth.MonoSynthesizer());
        instrumentNode.Prepare(48_000, 512);
        eventSequence.SeekToBeat(0.0);

        // 120 BPM → 24 000 Samples pro Schlag; die Note beginnt bei Schlag 1,5 = Sample 36 000.
        eventSequence.QueueEventsForBlock(35_900, 512, TempoMap.Constant(120), 48_000, instrumentNode);
        instrumentNode.Process(new ProcessContext(48_000, 512, 35_900, 120, true));
        Assert.True(instrumentNode.OutputBuffer.GetChannel(0, 512)[..99].ToArray().All(sampleValue => sampleValue == 0f));
        Assert.True(instrumentNode.OutputBuffer.GetChannel(0, 512)[100..].ToArray().Any(sampleValue => sampleValue != 0f));
    }

    [Fact]
    public void ProjectSerializer_RoundTripsTheDemoProject()
    {
        ProjectDocument originalProject = DemoProjectFactory.CreateStageOneDemo();
        string jsonText = ProjectSerializer.ToJson(originalProject);
        ProjectDocument loadedProject = ProjectSerializer.FromJson(jsonText);

        Assert.Equal(originalProject.Name, loadedProject.Name);
        Assert.Equal(originalProject.Tracks.Count, loadedProject.Tracks.Count);
        Assert.Equal(originalProject.Tracks[0].Clips[0].Notes.Count, loadedProject.Tracks[0].Clips[0].Notes.Count);
        Assert.Equal(originalProject.CalculateLengthInBeats(), loadedProject.CalculateLengthInBeats());
        Assert.Contains("\"instrumentKind\": \"MonoSynth\"", jsonText, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectSerializer_RejectsNewerFileFormats()
    {
        string jsonText = "{ \"fileFormatVersion\": 999, \"name\": \"Future\" }";
        Assert.Throws<InvalidDataException>(() => ProjectSerializer.FromJson(jsonText));
    }

    [Fact]
    public void WaveFileWriter_WritesValidFloatHeader()
    {
        string temporaryFilePath = Path.Combine(Path.GetTempPath(), $"afmixer-test-{Guid.NewGuid():N}.wav");
        try
        {
            using (WaveFileWriter waveFileWriter = new(temporaryFilePath, 44_100, 2))
            {
                waveFileWriter.WriteInterleavedSamples(new float[200]);
            }

            byte[] fileBytes = File.ReadAllBytes(temporaryFilePath);
            Assert.Equal(44 + (200 * 4), fileBytes.Length);
            Assert.Equal(3, BitConverter.ToInt16(fileBytes, 20));
            Assert.Equal(44_100, BitConverter.ToInt32(fileBytes, 24));
            Assert.Equal(800, BitConverter.ToInt32(fileBytes, 40));
        }
        finally
        {
            TestFiles.DeleteFile(temporaryFilePath);
        }
    }

    [Fact]
    public void BoundedMessageQueue_DeliversEveryItemExactlyOnce_UnderConcurrency()
    {
        const int ItemCountPerProducer = 50_000;
        BoundedMessageQueue<int> workQueue = new(1_024);
        int[] deliveryCounts = new int[ItemCountPerProducer * 2];
        int consumedItemCount = 0;

        // Eigene Threads statt Thread-Pool, und wer nichts zu tun hat, gibt den Kern ab: Auf einem Rechner mit wenigen
        // Kernen kämen die Erzeuger sonst nicht zum Zug, während die Verbraucher kreisen.
        Task[] producerTasks =
        [
            Task.Factory.StartNew(() => ProduceItems(workQueue, firstItem: 0, ItemCountPerProducer), TaskCreationOptions.LongRunning),
            Task.Factory.StartNew(() => ProduceItems(workQueue, firstItem: ItemCountPerProducer, ItemCountPerProducer), TaskCreationOptions.LongRunning),
        ];
        Task[] consumerTasks = [.. Enumerable.Range(0, 3).Select(_ => Task.Factory.StartNew(() =>
        {
            while (Volatile.Read(ref consumedItemCount) < deliveryCounts.Length)
            {
                if (workQueue.TryDequeue(out int itemValue))
                {
                    Interlocked.Increment(ref deliveryCounts[itemValue]);
                    Interlocked.Increment(ref consumedItemCount);
                }
                else
                {
                    Thread.Yield();
                }
            }
        }, TaskCreationOptions.LongRunning))];

        Assert.True(Task.WaitAll([.. producerTasks, .. consumerTasks], TimeSpan.FromSeconds(120)));
        Assert.True(deliveryCounts.All(deliveryCount => deliveryCount == 1));
    }

    private static void ProduceItems(BoundedMessageQueue<int> workQueue, int firstItem, int itemCount)
    {
        for (int itemValue = firstItem; itemValue < firstItem + itemCount; itemValue++)
        {
            while (!workQueue.TryEnqueue(itemValue))
            {
                Thread.Yield();
            }
        }
    }

    private static float[] RenderDemoSeconds(int workerThreadCount, double seconds)
    {
        using PlaybackEngine playbackEngine = new(DemoProjectFactory.CreateStageOneDemo(), workerThreadCount);
        playbackEngine.Prepare(48_000, 256);
        playbackEngine.SeekToBeat(14.0);
        playbackEngine.Play();
        float[] renderedAudio = new float[(int)(seconds * 48_000) * 2];
        for (int offset = 0; offset < renderedAudio.Length; offset += 512)
        {
            playbackEngine.RenderInterleaved(renderedAudio.AsSpan(offset, Math.Min(512, renderedAudio.Length - offset)));
        }

        return renderedAudio;
    }

    /// <summary>Testknoten ohne Klang.</summary>
    private sealed class RecordingNode(string name) : AudioNode(name)
    {
        public override void Process(in ProcessContext context) => OutputBuffer.CopyFrom(InputBuffer, context.FrameCount);
    }
}
