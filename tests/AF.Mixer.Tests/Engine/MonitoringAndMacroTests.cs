using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

public sealed class MonitoringAndMacroTests
{
    private const double SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void Macros_EveryInstrumentKindHasValidDefinitions()
    {
        foreach (InstrumentKind kind in Enum.GetValues<InstrumentKind>())
        {
            IReadOnlyList<EffectParameterInfo> macros = InstrumentMacros.For(kind);
            Assert.Equal(macros.Count, macros.Select(macro => macro.Identifier).Distinct().Count());
            foreach (EffectParameterInfo macro in macros)
            {
                Assert.True(macro.Maximum > macro.Minimum, macro.Identifier);
                Assert.InRange(macro.DefaultValue, macro.Minimum, macro.Maximum);
                Assert.False(string.IsNullOrWhiteSpace(macro.Name.English));
                Assert.False(string.IsNullOrWhiteSpace(macro.Name.German));
            }
        }
    }

    [Fact]
    public void Macros_AreAppliedToPresetParameters()
    {
        TrackDefinition trackDefinition = new() { InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "classic-lead" };
        trackDefinition.InstrumentMacros["cutoff"] = 333.0;

        MonoSynthParameters parameters = (MonoSynthParameters)InstrumentFactory.CreateParameters(trackDefinition);

        Assert.Equal(333.0, parameters.FilterCutoffHz, 6);
        Assert.Equal(333.0, InstrumentMacros.CurrentValue(trackDefinition, "cutoff"), 6);
    }

    [Fact]
    public void Macros_WithoutStoredValue_ShowThePresetValue()
    {
        TrackDefinition trackDefinition = new() { InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "classic-lead" };
        MonoSynthParameters presetParameters = (MonoSynthParameters)InstrumentFactory.CreatePresetParameters(trackDefinition);

        Assert.Equal(presetParameters.FilterCutoffHz, InstrumentMacros.CurrentValue(trackDefinition, "cutoff"), 6);
    }

    [Fact]
    public void Macros_ChangeTheSoundLive()
    {
        ProjectDocument project = CreateProject();
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.SendLiveNote(playbackEngine.Tracks[0], isNoteOn: true, 57, 0.9);
        float normalPeak = RenderSeconds(playbackEngine, 0.3);

        project.Tracks[0].InstrumentMacros["volume"] = -36.0;
        playbackEngine.RefreshInstrumentMacros(playbackEngine.Tracks[0]);
        RenderSeconds(playbackEngine, 0.1);
        float quietPeak = RenderSeconds(playbackEngine, 0.2);

        Assert.True(quietPeak < normalPeak * 0.25f, $"{quietPeak} vs {normalPeak}");
    }

    [Fact]
    public void Preview_IsAudibleButNotMeasuredOnMaster()
    {
        ProjectDocument project = CreateProject();
        project.Tracks[0].Clips.Clear();
        using PlaybackEngine playbackEngine = CreateEngine(project);

        TrackDefinition sound = new() { InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "classic-lead" };
        Assert.Null(playbackEngine.StartPreview(sound, [new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 60, Velocity = 0.9 }]));
        float peakLevel = RenderSeconds(playbackEngine, 0.3);

        Assert.True(peakLevel > 0.01f);
        Assert.True(playbackEngine.Preview.IsActive);
        Assert.Equal(-70.0, playbackEngine.Master.Loudness.MomentaryLufs, 3);
    }

    [Fact]
    public void TestTone_EndsAfterItsDuration()
    {
        ProjectDocument project = CreateProject();
        project.Tracks[0].Clips.Clear();
        using PlaybackEngine playbackEngine = CreateEngine(project);

        playbackEngine.StartTestTone(440.0, 0.2);
        Assert.True(RenderSeconds(playbackEngine, 0.1) > 0.1f);
        RenderSeconds(playbackEngine, 0.2);

        Assert.False(playbackEngine.Preview.IsActive);
        Assert.True(RenderSeconds(playbackEngine, 0.1) < 1e-6f);
    }

    [Fact]
    public void MonitorTrim_ScalesTheOutput()
    {
        ProjectDocument project = CreateProject();
        using PlaybackEngine firstEngine = CreateEngine(project);
        firstEngine.Play();
        float normalPeak = RenderSeconds(firstEngine, 0.3);

        using PlaybackEngine secondEngine = CreateEngine(CreateProject());
        secondEngine.MonitorTrimDecibels = -6.0206;
        secondEngine.Play();
        float trimmedPeak = RenderSeconds(secondEngine, 0.3);

        Assert.InRange(trimmedPeak / normalPeak, 0.45f, 0.55f);
    }

    [Fact]
    public void Performance_ReportsLoadAndThreads()
    {
        using PlaybackEngine playbackEngine = CreateEngine(CreateProject());
        playbackEngine.Play();
        RenderSeconds(playbackEngine, 0.5);

        Assert.True(playbackEngine.Performance.AverageLoad > 0.0);
        Assert.Equal(1, playbackEngine.AudioThreadCount);
        long[] busyTicks = new long[1];
        playbackEngine.CopyThreadBusyTicks(busyTicks);
        Assert.True(busyTicks[0] > 0);
    }

    [Fact]
    public void OfflineEngines_DoNotCompeteWithTheLiveEngineForRealtimePriority()
    {
        ProjectDocument project = DemoProjectFactory.CreateStageOneDemo();
        using PlaybackEngine live = new(project, workerThreadCount: 2);
        using PlaybackEngine offline = PlaybackEngine.CreateOffline(DemoProjectFactory.CreateStageOneDemo(), workerThreadCount: 2);
        Assert.True(live.UsesRealtimeThreads);
        Assert.False(offline.UsesRealtimeThreads);

        // Beide rechnen mit ihren Workern dasselbe Ergebnis.
        live.Prepare(SampleRate, BlockSize);
        offline.Prepare(SampleRate, BlockSize);
        live.Play();
        offline.Play();
        float[] liveBlock = new float[BlockSize * 2];
        float[] offlineBlock = new float[BlockSize * 2];
        for (int index = 0; index < 100; index++)
        {
            live.RenderInterleaved(liveBlock);
            offline.RenderInterleaved(offlineBlock);
        }

        Assert.Contains(liveBlock, sample => sample != 0f);
        Assert.Equal(liveBlock, offlineBlock);
    }

    [Fact]
    public void PerformanceMonitor_MeasuresLateWakeUps()
    {
        PerformanceMonitor monitor = new();
        long second = System.Diagnostics.Stopwatch.Frequency;
        const double Block = 0.01;

        // Pünktlich: alle 10 ms ein Block von 10 ms.
        monitor.ReportCallbackStart(second, Block);
        monitor.ReportCallbackStart(second + (second / 100), Block);
        Assert.Equal(0, monitor.LateCallbackCount);
        Assert.InRange(monitor.HighestLatenessSeconds, 0.0, 0.0001);

        // 8 ms zu spät: mehr als ein halber Block.
        monitor.ReportCallbackStart(second + (second / 100) + (second * 18 / 1000), Block);
        Assert.Equal(1, monitor.LateCallbackCount);
        Assert.InRange(monitor.HighestLatenessSeconds, 0.0079, 0.0081);
        Assert.InRange(monitor.TakePeakLatenessSeconds(), 0.0079, 0.0081);
        Assert.Equal(0.0, monitor.TakePeakLatenessSeconds());

        // Eine lange Pause (Ausgabe angehalten) zählt nicht.
        monitor.ReportCallbackStart(second * 10, Block);
        Assert.Equal(1, monitor.LateCallbackCount);

        monitor.Report(0.008, Block);
        Assert.InRange(monitor.HighestLoad, 0.79, 0.81);
        monitor.ResetStatistics();
        Assert.Equal(0, monitor.LateCallbackCount);
        Assert.Equal(0.0, monitor.HighestLoad);
        Assert.Equal(0.0, monitor.HighestLatenessSeconds);
    }

    [Fact]
    public void PerformanceMonitor_CountsOverloads()
    {
        PerformanceMonitor monitor = new();
        monitor.Report(0.002, 0.005);
        monitor.Report(0.006, 0.005);

        Assert.Equal(1, monitor.OverloadCount);
        Assert.True(monitor.TakePeakLoad() >= 1.2);
        Assert.Equal(0.0, monitor.PeakLoad);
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

    private static ProjectDocument CreateProject()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        TrackDefinition track = new() { Name = "Test", PresetIdentifier = "classic-lead" };
        track.Clips.Add(new MidiClipDefinition
        {
            StartBeat = 0.0,
            LengthBeats = 8.0,
            Notes = [new NoteDefinition { StartBeat = 0.0, LengthBeats = 4.0, NoteNumber = 57, Velocity = 0.8 }],
        });
        project.Tracks.Add(track);
        return project;
    }
}
