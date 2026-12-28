using AF.Mixer.Dsp;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;

namespace AF.Mixer.Tests.Engine;

/// <summary>Anspielen von Instrumenten und Loops im Browser: Anzeige „spielt“ und Ende nach drei Durchläufen.</summary>
public sealed class PreviewNodeTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 480;
    private const int LoopFrames = 4_800;

    /// <summary>Der Fehler: Vor dem ersten Audio-Block galt ein gerade gestarteter Klang als beendet.</summary>
    [Fact]
    public void Preview_IsActiveFromTheMomentItStarts()
    {
        using PlaybackEngine engine = CreateEngine();
        engine.StartAudioPreview(CreateLoop(), 0, 3);
        Assert.True(engine.Preview.IsActive);
        engine.StopPreview();
        Assert.False(engine.Preview.IsActive);

        TrackDefinition sound = new() { InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "classic-lead" };
        engine.StartPreview(sound, [new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 60, Velocity = 0.9 }]);
        Assert.True(engine.Preview.IsActive);
        Render(engine, 1);
        Assert.True(engine.Preview.IsActive);
    }

    /// <summary>Stopp vor dem ersten Block: Der Klang darf nicht danach noch beginnen.</summary>
    [Fact]
    public void StopBeforeTheFirstBlock_StaysSilent()
    {
        using PlaybackEngine engine = CreateEngine();
        TrackDefinition sound = new() { InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "classic-lead" };
        engine.StartPreview(sound, [new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 60, Velocity = 0.9 }]);
        engine.StopPreview();

        Assert.False(engine.Preview.IsActive);
        Assert.True(Render(engine, 20) < 1e-6f);
        Assert.False(engine.Preview.IsActive);
    }

    /// <summary>Instrument stoppen und sofort einen Loop starten: Der Loop läuft.</summary>
    [Fact]
    public void LoopStartedRightAfterAnInstrument_KeepsPlaying()
    {
        using PlaybackEngine engine = CreateEngine();
        TrackDefinition sound = new() { InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "classic-lead" };
        engine.StartPreview(sound, [new NoteDefinition { StartBeat = 0, LengthBeats = 4, NoteNumber = 60, Velocity = 0.9 }]);
        Render(engine, 2);
        engine.StopPreview();
        engine.StartAudioPreview(CreateLoop(), 0);
        Render(engine, 200);
        Assert.True(Render(engine, 1) > 0.1f);
    }

    /// <summary>Drei ganze Durchläufe, dann Ruhe; ohne Angabe läuft die Schleife weiter.</summary>
    [Theory]
    [InlineData(3, 0, 3 * LoopFrames)]
    [InlineData(3, LoopFrames / 2, (LoopFrames / 2) + (3 * LoopFrames))]
    [InlineData(0, 0, -1)]
    public void Loop_EndsAfterItsRepetitions(int loopCount, int startFrame, int expectedFrames)
    {
        using PlaybackEngine engine = CreateEngine();
        engine.Preview.StartAudio(CreateLoop(), startFrame, isLooping: true, loopCount);
        int blocks = expectedFrames < 0 ? 100 : expectedFrames / BlockSize;
        for (int blockIndex = 0; blockIndex < blocks; blockIndex++)
        {
            Assert.True(Render(engine, 1) > 0.1f, $"block {blockIndex}");
            Assert.True(engine.Preview.IsActive);
        }

        if (expectedFrames >= 0)
        {
            Assert.True(Render(engine, 1) < 1e-6f);
            Assert.False(engine.Preview.IsActive);
        }
    }

    /// <summary>Die Phrase eines Instruments wiederholt sich im Takt.</summary>
    [Fact]
    public void RepeatPhrase_StartsEachRepetitionOnABar()
    {
        IReadOnlyList<NoteDefinition> phrase = BrowserViewModel.CreatePreviewPhrase(InstrumentKind.DrumMachine, 0, false);
        IReadOnlyList<NoteDefinition> repeated = BrowserViewModel.RepeatPhrase(phrase, BrowserViewModel.PreviewRepetitions);

        Assert.Equal(3, BrowserViewModel.PreviewRepetitions);
        Assert.Equal(phrase.Count * 3, repeated.Count);
        Assert.Equal([0.0, 4.0, 8.0], repeated.Where((_, index) => index % phrase.Count == 0).Select(note => note.StartBeat));
        Assert.Empty(BrowserViewModel.RepeatPhrase([], 3));
    }

    private static PlaybackEngine CreateEngine()
    {
        ProjectDocument project = DemoProjectFactory.CreateStageOneDemo();
        project.Tracks.Clear();
        PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        return engine;
    }

    private static AudioSource CreateLoop()
    {
        float[] samples = new float[LoopFrames];
        Array.Fill(samples, 0.5f);
        return new AudioSource(samples, samples, SampleRate);
    }

    private static float Render(PlaybackEngine engine, int blockCount)
    {
        float[] block = new float[BlockSize * 2];
        float peak = 0f;
        for (int blockIndex = 0; blockIndex < blockCount; blockIndex++)
        {
            engine.RenderInterleaved(block);
            peak = Math.Max(peak, block.Max(Math.Abs));
        }

        return peak;
    }
}
