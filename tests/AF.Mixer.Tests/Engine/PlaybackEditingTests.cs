using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

public sealed class PlaybackEditingTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void Playback_StopsAtSongEnd_AndReturnsToStart()
    {
        using PlaybackEngine playbackEngine = CreateEngine(CreateProject(clipLengthBeats: 4.0));
        playbackEngine.Play();

        // 4 Schläge bei 120 BPM = 2 Sekunden; 3 Sekunden rendern.
        RenderSeconds(playbackEngine, 3.0);

        Assert.False(playbackEngine.IsPlaying);
        Assert.Equal(0.0, playbackEngine.PositionBeats, 6);
    }

    [Fact]
    public void Playback_KeepsRunningPastSongEnd_WhenStopAtEndIsDisabled()
    {
        using PlaybackEngine playbackEngine = CreateEngine(CreateProject(clipLengthBeats: 4.0));
        playbackEngine.StopsAtSongEnd = false;
        playbackEngine.Play();

        RenderSeconds(playbackEngine, 3.0);

        Assert.True(playbackEngine.IsPlaying);
        Assert.True(playbackEngine.PositionBeats > 5.0);
    }

    [Fact]
    public void LiveNotes_AreAudibleWhileStopped()
    {
        ProjectDocument project = CreateProject(clipLengthBeats: 4.0);
        project.Tracks[0].Clips[0].Notes.Clear();
        using PlaybackEngine playbackEngine = CreateEngine(project);

        Assert.True(playbackEngine.SendLiveNote(playbackEngine.Tracks[0], isNoteOn: true, 57, 0.9));
        float peakLevel = RenderSeconds(playbackEngine, 0.2);

        Assert.True(peakLevel > 0.01f, $"Peak {peakLevel}");
    }

    [Fact]
    public void RebuiltSequence_IsPlayedWithoutRestartingTheEngine()
    {
        ProjectDocument project = CreateProject(clipLengthBeats: 8.0);
        project.Tracks[0].Clips[0].Notes.Clear();
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.Play();
        Assert.True(RenderSeconds(playbackEngine, 0.3) < 1e-4f);

        project.Tracks[0].Clips[0].Notes.Add(new NoteDefinition { StartBeat = 1.0, LengthBeats = 1.0, NoteNumber = 57, Velocity = 0.9 });
        playbackEngine.RebuildTrackSequence(playbackEngine.Tracks[0]);

        Assert.True(RenderSeconds(playbackEngine, 0.7) > 0.01f);
    }

    [Fact]
    public void Instrument_CanBeReplacedDuringPlayback()
    {
        ProjectDocument project = CreateProject(clipLengthBeats: 8.0);
        project.Tracks[0].Clips[0].Notes.Clear();
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.Play();
        RenderSeconds(playbackEngine, 0.1);

        project.Tracks[0].InstrumentKind = InstrumentKind.Organ;
        project.Tracks[0].PresetIdentifier = "organ.rock";
        InstrumentCreationResult creationResult = playbackEngine.CreatePreparedInstrument(project.Tracks[0]);
        playbackEngine.ReplaceTrackInstrument(playbackEngine.Tracks[0], creationResult.Instrument);
        RenderSeconds(playbackEngine, 0.01);

        Assert.Same(creationResult.Instrument, playbackEngine.Tracks[0].InstrumentNode.Instrument);
        Assert.True(playbackEngine.SendLiveNote(playbackEngine.Tracks[0], true, 60, 0.8));
        Assert.True(RenderSeconds(playbackEngine, 0.3) > 0.01f);
    }

    [Fact]
    public void Showcase_DemoContainsEveryInstrumentAndRendersCleanly()
    {
        ProjectDocument showcase = DemoProjectFactory.CreateInstrumentShowcase();
        using PlaybackEngine playbackEngine = CreateEngine(showcase);
        playbackEngine.Play();

        float peakLevel = RenderSeconds(playbackEngine, 12.0);

        Assert.True(showcase.Tracks.Select(track => track.InstrumentKind).Distinct().Count() >= 6);
        Assert.True(peakLevel is > 0.05f and < 1.0f, $"Peak {peakLevel}");
        Assert.All(playbackEngine.Tracks, track => Assert.Null(track.InstrumentLoadProblem));
    }

    [Fact]
    public void Sampler_WithMissingFile_ReportsProblemInsteadOfFailing()
    {
        TrackDefinition samplerTrack = new() { InstrumentKind = InstrumentKind.Sampler, SoundFilePath = "/does/not/exist.sf2" };

        InstrumentCreationResult creationResult = InstrumentFactory.Create(samplerTrack);

        Assert.NotNull(creationResult.LoadProblem);
    }

    [Fact]
    public void Metronome_ClicksOnBeats()
    {
        ProjectDocument project = CreateProject(clipLengthBeats: 8.0);
        project.Tracks[0].Clips[0].Notes.Clear();
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.Metronome.IsEnabled = true;
        playbackEngine.Play();

        Assert.True(RenderSeconds(playbackEngine, 0.1) > 0.1f);
    }

    [Fact]
    public void EstimatedAudiblePosition_IsCloseToPlaybackPosition()
    {
        using PlaybackEngine playbackEngine = CreateEngine(CreateProject(clipLengthBeats: 16.0));
        playbackEngine.Play();
        RenderSeconds(playbackEngine, 1.0);

        double estimatedBeat = playbackEngine.EstimateAudiblePositionBeats();
        Assert.InRange(estimatedBeat, playbackEngine.PositionBeats - 0.1, playbackEngine.PositionBeats + 0.1);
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

    private static ProjectDocument CreateProject(double clipLengthBeats)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        TrackDefinition track = new() { Name = "Test", PresetIdentifier = "classic-lead" };
        track.Clips.Add(new MidiClipDefinition
        {
            StartBeat = 0.0,
            LengthBeats = clipLengthBeats,
            Notes = [new NoteDefinition { StartBeat = 0.0, LengthBeats = 1.0, NoteNumber = 57, Velocity = 0.8 }],
        });
        project.Tracks.Add(track);
        return project;
    }
}
