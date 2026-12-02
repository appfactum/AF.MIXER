using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Automation;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

public sealed class MixingTests
{
    private const double SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void AutomationCurve_InterpolatesLinearHoldAndCurve()
    {
        AutomationCurve curve = new(
        [
            new AutomationPoint { Beat = 4, Value = 10, Shape = AutomationCurveShape.Hold },
            new AutomationPoint { Beat = 0, Value = 0 },
            new AutomationPoint { Beat = 8, Value = 20, Shape = AutomationCurveShape.Curve, Tension = 0.5 },
            new AutomationPoint { Beat = 12, Value = 0 },
        ]);

        Assert.Equal(0.0, curve.ValueAt(-1), 9);
        Assert.Equal(5.0, curve.ValueAt(2), 9);
        Assert.Equal(10.0, curve.ValueAt(7.9), 9);
        Assert.True(curve.ValueAt(10) > 10.0, "Positive Spannung: langsamer Beginn → Wert bleibt länger oben.");
        Assert.Equal(0.0, curve.ValueAt(20), 9);
        Assert.True(double.IsNaN(new AutomationCurve([]).ValueAt(1)));
    }

    [Fact]
    public void Modulator_ShapesFollowThePhase()
    {
        ModulatorState square = new(new ModulatorDefinition { Shape = ModulatorShape.Square, PeriodBeats = 4 }, 1.0);
        ModulatorState saw = new(new ModulatorDefinition { Shape = ModulatorShape.Saw, PeriodBeats = 4 }, 1.0);
        ModulatorState random = new(new ModulatorDefinition { Shape = ModulatorShape.Random, PeriodBeats = 1 }, 1.0);

        Assert.Equal(1.0, square.ValueAt(1, 0), 9);
        Assert.Equal(-1.0, square.ValueAt(3, 0), 9);
        Assert.Equal(0.0, saw.ValueAt(2, 0), 9);
        Assert.Equal(random.ValueAt(5.1, 0), random.ValueAt(5.9, 0), 12);
        Assert.InRange(random.ValueAt(7.5, 0), -1.0, 1.0);
    }

    [Fact]
    public void Modulator_MovesTheTargetAroundTheFaderValue()
    {
        ProjectDocument project = CreateProject(trackCount: 1);
        ModulatorDefinition lfo = new() { Shape = ModulatorShape.Square, PeriodBeats = 2 };
        lfo.Targets.Add(new ModulatorTarget { TargetKey = RoutingKeys.Pan, Depth = 0.5 });
        project.Tracks[0].Modulators.Add(lfo);
        using PlaybackEngine playbackEngine = CreateEngine(project);

        ParameterAutomation panAutomation = playbackEngine.FindAutomation(RoutingKeys.Track(project.Tracks[0].Identifier), RoutingKeys.Pan)!;
        Assert.NotNull(playbackEngine.Tracks[0].ChannelStrip.PanAutomation);
        Assert.Equal(0.5, panAutomation.Resolve(0.0, 0.5, 0), 9);
        Assert.Equal(-0.5, panAutomation.Resolve(0.0, 1.5, 0), 9);
    }

    [Fact]
    public void ParameterAutomation_UsesTheFaderWhileOverridden()
    {
        ParameterAutomation automation = new(RoutingKeys.Master, RoutingKeys.Volume, -60, 12, -3)
        {
            Curve = new AutomationCurve([new AutomationPoint { Beat = 0, Value = -20 }]),
            TrimOffset = 2,
        };

        Assert.Equal(-18.0, automation.Resolve(0, 0), 9);
        automation.IsOverridden = true;
        Assert.Equal(-3.0, automation.Resolve(0, 0), 9);
    }

    [Fact]
    public void VolumeAutomation_SilencesTheTrackWhilePlaying()
    {
        ProjectDocument project = CreateProject(trackCount: 1);
        using PlaybackEngine audibleEngine = CreateEngine(project);
        audibleEngine.Play();
        float audiblePeak = RenderSeconds(audibleEngine, 0.4);

        ProjectDocument automatedProject = CreateProject(trackCount: 1);
        automatedProject.Tracks[0].AutomationLanes.Add(new AutomationLaneDefinition
        {
            TargetKey = RoutingKeys.Volume,
            Points = [new AutomationPoint { Beat = 0, Value = ChannelStripNode.AutomationMinimumDecibels }],
        });
        using PlaybackEngine automatedEngine = CreateEngine(automatedProject);
        automatedEngine.Play();
        RenderSeconds(automatedEngine, 0.05);
        float automatedPeak = RenderSeconds(automatedEngine, 0.35);

        Assert.True(audiblePeak > 0.01f);
        Assert.True(automatedPeak < 1e-4f, $"Peak {automatedPeak}");
        Assert.NotNull(automatedEngine.FindAutomation(RoutingKeys.Track(automatedProject.Tracks[0].Identifier), RoutingKeys.Volume));
    }

    [Fact]
    public void GroupBus_CarriesItsTracksToTheMaster()
    {
        ProjectDocument project = CreateProject(trackCount: 1);
        GroupBusDefinition drumBus = new() { Name = "Drum-Bus", IsMuted = true };
        project.GroupBuses.Add(drumBus);
        project.Tracks[0].OutputBusIdentifier = drumBus.Identifier;
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.Play();
        float mutedPeak = RenderSeconds(playbackEngine, 0.3);

        playbackEngine.GroupBuses[0].ChannelStrip.IsMuted = false;
        RenderSeconds(playbackEngine, 0.05);
        float openPeak = RenderSeconds(playbackEngine, 0.3);

        Assert.True(ReferenceEquals(playbackEngine.GroupBuses[0], playbackEngine.Tracks[0].OutputTarget));
        Assert.True(mutedPeak < 1e-4f, $"Peak {mutedPeak}");
        Assert.True(openPeak > 0.01f);
    }

    [Fact]
    public void GroupBus_LoopIsReportedAndRoutedToTheMaster()
    {
        ProjectDocument project = CreateProject(trackCount: 1);
        GroupBusDefinition firstBus = new() { Name = "A" };
        GroupBusDefinition secondBus = new() { Name = "B", OutputBusIdentifier = firstBus.Identifier };
        firstBus.OutputBusIdentifier = secondBus.Identifier;
        project.GroupBuses.AddRange([firstBus, secondBus]);

        using PlaybackEngine playbackEngine = CreateEngine(project);

        Assert.NotEmpty(playbackEngine.RoutingProblems);
        Assert.Contains(playbackEngine.GroupBuses, bus => bus.OutputTarget is null);
    }

    [Fact]
    public void Sidechain_LetsAnotherTrackControlTheCompressor()
    {
        ProjectDocument project = CreateProject(trackCount: 2);
        project.Tracks[1].Clips.Clear();
        EffectDefinition compressor = new()
        {
            Kind = CompressorEffect.Kind,
            Parameters = new Dictionary<string, double> { ["threshold"] = -50.0, ["ratio"] = 10.0 },
            SidechainSourceIdentifier = project.Tracks[0].Identifier,
        };
        project.Tracks[1].Effects.Add(compressor);
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.Play();
        RenderSeconds(playbackEngine, 0.3);

        CompressorEffect runningCompressor = (CompressorEffect)playbackEngine.Tracks[1].Effects.InstanceFor(compressor)!;
        Assert.NotNull(runningCompressor.SidechainSignal);
        Assert.True(runningCompressor.GainReductionDecibels > 3.0, $"GR {runningCompressor.GainReductionDecibels}");
        Assert.Equal(0f, playbackEngine.Tracks[1].ChannelStrip.Meter.MaximumPeakSinceReset);
    }

    [Fact]
    public void LatencyCompensation_DelaysTheFasterPaths()
    {
        ProjectDocument project = CreateProject(trackCount: 2);
        project.Tracks[0].Effects.Add(new EffectDefinition { Kind = LimiterEffect.Kind });
        using PlaybackEngine playbackEngine = CreateEngine(project);

        int limiterLatency = playbackEngine.Tracks[0].ChannelStrip.LatencySamples;
        Assert.True(limiterLatency > 0);
        Assert.Equal(limiterLatency, playbackEngine.LatencyReport.CompensatedSamples);
        Assert.Equal(0, playbackEngine.Tracks[0].OutputDelay.DelaySamples);
        Assert.Equal(limiterLatency, playbackEngine.Tracks[1].OutputDelay.DelaySamples);
        Assert.Equal(limiterLatency, playbackEngine.Tracks[1].Sends[0].DelaySamples);
        Assert.True(playbackEngine.LatencyReport.LongestPathName.Contains(project.Tracks[0].Name, StringComparison.Ordinal));

        project.Tracks[0].Effects[0].IsBypassed = true;
        playbackEngine.Tracks[0].Effects.Synchronize();
        playbackEngine.RefreshEffectBindings();
        Assert.False(playbackEngine.LatencyReport.IsCompensating);
    }

    [Fact]
    public void Graph_DependencyOrdersWithoutSumming()
    {
        AudioGraph graph = new();
        ChannelStripNode first = graph.AddNode(new ChannelStripNode("first"));
        ChannelStripNode second = graph.AddNode(new ChannelStripNode("second"));
        graph.AddDependency(first, second);
        graph.Connect(second, first);

        Assert.True(graph.WouldCreateCycle(first, second));
        Assert.Throws<InvalidOperationException>(() => graph.Compile(first));
    }

    [Fact]
    public void RoutingKeys_RoundTrip()
    {
        Guid effectIdentifier = Guid.NewGuid();
        Assert.True(RoutingKeys.TryParseEffectParameter(RoutingKeys.EffectParameter(effectIdentifier, "threshold"), out Guid parsedIdentifier, out string parameter));
        Assert.Equal(effectIdentifier, parsedIdentifier);
        Assert.Equal("threshold", parameter);
        Assert.True(RoutingKeys.TryParseSend(RoutingKeys.Send(1), out int busIndex));
        Assert.Equal(1, busIndex);
        Assert.False(RoutingKeys.TryParseSend(RoutingKeys.Volume, out _));
    }

    private static PlaybackEngine CreateEngine(ProjectDocument project)
    {
        PlaybackEngine playbackEngine = new(project, workerThreadCount: 0);
        playbackEngine.Prepare(SampleRate, BlockSize);
        return playbackEngine;
    }

    private static float RenderSeconds(PlaybackEngine playbackEngine, double seconds)
    {
        float[] interleavedBlock = new float[BlockSize * 2];
        int blockCount = (int)Math.Ceiling(seconds * SampleRate / BlockSize);
        float peakLevel = 0f;
        for (int blockIndex = 0; blockIndex < blockCount; blockIndex++)
        {
            playbackEngine.RenderInterleaved(interleavedBlock);
            foreach (float sampleValue in interleavedBlock)
            {
                peakLevel = MathF.Max(peakLevel, MathF.Abs(sampleValue));
            }
        }

        return peakLevel;
    }

    private static ProjectDocument CreateProject(int trackCount)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        for (int trackIndex = 0; trackIndex < trackCount; trackIndex++)
        {
            TrackDefinition track = new() { Name = $"Spur {trackIndex + 1}", PresetIdentifier = "classic-lead" };
            track.Clips.Add(new MidiClipDefinition
            {
                StartBeat = 0.0,
                LengthBeats = 8.0,
                Notes = [new NoteDefinition { StartBeat = 0.0, LengthBeats = 4.0, NoteNumber = 57, Velocity = 0.8 }],
            });
            project.Tracks.Add(track);
        }

        return project;
    }
}
