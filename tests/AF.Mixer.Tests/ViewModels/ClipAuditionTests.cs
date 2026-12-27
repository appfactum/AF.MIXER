using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Tests.Dsp;
using AF.Mixer.ViewModels;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Clip in Piano-Roll, Drum-Editor und Audio-Editor abspielen und wiederholen, während der Song steht.</summary>
public sealed class ClipAuditionTests
{
    private const int BlockSize = 256;

    private static (MainViewModel Main, PlaybackEngine Engine) create()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        PlaybackEngine engine = main.PlaybackEngineForPreview!;
        engine.Prepare(48_000, BlockSize);
        return (main, engine);
    }

    // Kurzer Noten-Clip weit hinten im Stück; ein Ton am Anfang, danach Pause.
    private static ClipViewModel openNotes(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => !candidate.IsAudioTrack && !candidate.IsDrumTrack);
        ClipViewModel clip = track.AddClip(new MidiClipDefinition
        {
            StartBeat = 400.0,
            LengthBeats = 2.0,
            Notes = [new NoteDefinition { StartBeat = 0.0, LengthBeats = 0.25, NoteNumber = 60, Velocity = 0.9 }],
        }, "Edit_CreateClip");
        main.OpenClipInEditor(clip);
        return clip;
    }

    private static float render(PlaybackEngine engine, double beats, MainViewModel main)
    {
        double seconds = beats * 60.0 / main.Project.TempoBeatsPerMinute;
        float[] block = new float[BlockSize * 2];
        float peak = 0f;
        for (int blockIndex = 0; blockIndex < (int)(seconds * 48_000 / BlockSize); blockIndex++)
        {
            engine.RenderInterleaved(block);
            peak = Math.Max(peak, block.Max(Math.Abs));
        }

        main.RefreshFromEngine();
        return peak;
    }

    [Fact]
    public async Task Notes_PlayWhileTheSongStands_AndRepeat()
    {
        (MainViewModel main, PlaybackEngine engine) = create();
        using MainViewModel disposable = main;
        openNotes(main);
        await main.ClipAudition.ToggleCommand.ExecuteAsync(null);
        Assert.True(render(engine, 0.5, main) > 0.001f);
        Assert.True(main.ClipAudition.IsPlaying);
        Assert.False(engine.IsPlaying);
        Assert.Equal(0.0, engine.PositionBeats, 6);
        Assert.InRange(engine.ClipAuditionBeat, 0.4, 0.55);
        Assert.True(main.PianoRoll.PlayheadPixelX >= 0.0);

        render(engine, 1.6, main);
        Assert.True(main.ClipAudition.IsPlaying);
        Assert.InRange(engine.ClipAuditionBeat, 0.0, 0.2);

        await main.ClipAudition.ToggleCommand.ExecuteAsync(null);
        render(engine, 0.1, main);
        Assert.False(main.ClipAudition.IsPlaying);
        Assert.Equal(-1.0, engine.ClipAuditionBeat);
    }

    [Fact]
    public async Task WithoutLoop_StopsAtTheEnd()
    {
        (MainViewModel main, PlaybackEngine engine) = create();
        using MainViewModel disposable = main;
        openNotes(main);
        main.ClipAudition.IsLooping = false;
        await main.ClipAudition.ToggleCommand.ExecuteAsync(null);
        render(engine, 1.8, main);
        Assert.True(main.ClipAudition.IsPlaying);
        render(engine, 0.4, main);
        Assert.False(main.ClipAudition.IsPlaying);
    }

    [Fact]
    public async Task StartingTheSong_StopsTheClip_AndTheOtherWayRound()
    {
        (MainViewModel main, PlaybackEngine engine) = create();
        using MainViewModel disposable = main;
        openNotes(main);
        await main.ClipAudition.ToggleCommand.ExecuteAsync(null);
        render(engine, 0.3, main);
        main.PlayCommand.Execute(null);
        render(engine, 0.3, main);
        Assert.True(engine.IsPlaying);
        Assert.False(main.ClipAudition.IsPlaying);

        await main.ClipAudition.ToggleCommand.ExecuteAsync(null);
        double songPosition = engine.PositionBeats;
        render(engine, 0.3, main);
        Assert.False(engine.IsPlaying);
        Assert.True(main.ClipAudition.IsPlaying);
        Assert.Equal(songPosition, engine.PositionBeats, 6);

        main.StopCommand.Execute(null);
        render(engine, 0.1, main);
        Assert.False(main.ClipAudition.IsPlaying);
        Assert.Equal(songPosition, engine.PositionBeats, 6); // Stopp gilt dem Clip, die Songposition bleibt
    }

    [Fact]
    public async Task Edits_AreHeardInTheNextPass_WithoutRestart()
    {
        (MainViewModel main, PlaybackEngine engine) = create();
        using MainViewModel disposable = main;
        ClipViewModel clip = openNotes(main);
        main.PianoRoll.SelectAllCommand.Execute(null);
        await main.ClipAudition.ToggleCommand.ExecuteAsync(null);
        render(engine, 0.5, main);
        main.PianoRoll.DeleteSelectedCommand.Execute(null);
        render(engine, 0.3, main);
        Assert.InRange(engine.ClipAuditionBeat, 0.7, 0.85);
        render(engine, 1.0, main);
        double quietPeak = render(engine, 1.9, main); // ganzer Durchgang ohne Note
        main.UndoCommand.Execute(null);
        double loudPeak = render(engine, 2.1, main);
        Assert.True(main.ClipAudition.IsPlaying);
        Assert.True(loudPeak > quietPeak * 5.0 + 0.001, $"{loudPeak} > {quietPeak}");
        Assert.NotNull(clip);
    }

    [Fact]
    public async Task OpeningAnotherClip_StopsTheFirst()
    {
        (MainViewModel main, PlaybackEngine engine) = create();
        using MainViewModel disposable = main;
        ClipViewModel clip = openNotes(main);
        await main.ClipAudition.ToggleCommand.ExecuteAsync(null);
        render(engine, 0.3, main);
        main.OpenClipInEditor(clip.Track.Clips.First(candidate => !ReferenceEquals(candidate, clip)));
        render(engine, 0.1, main);
        Assert.False(main.ClipAudition.IsPlaying);
        render(engine, 0.1, main);
        Assert.Equal(-1.0, engine.ClipAuditionBeat);
    }

    [Fact]
    public async Task Audio_PlaysWithItsLevel_AndFollowsEdits()
    {
        (MainViewModel main, PlaybackEngine engine) = create();
        using MainViewModel disposable = main;
        string path = Path.Combine(Path.GetTempPath(), "afmixer-audition-" + Guid.NewGuid().ToString("N") + ".wav");
        AfPadsCoreTests.WriteWave(path, AfPadsCoreTests.Sine(220.0, 0.5, 48_000 * 6), stereo: false);
        try
        {
            ClipViewModel clip = main.InsertAudioLoop("Ton", path, main.Project.TempoBeatsPerMinute, 4.0, string.Empty, newTrack: true)!;
            clip.Definition.Audio!.IsWarped = false;
            engine = main.PlaybackEngineForPreview!;
            engine.Prepare(48_000, BlockSize);
            main.OpenClipInEditor(clip);
            Assert.True(main.IsAudioEditorShown);
            await main.ClipAudition.ToggleCommand.ExecuteAsync(null);
            float before = render(engine, 1.0, main);
            Assert.True(before > 0.02f, before.ToString());
            Assert.InRange(main.AudioEditor.PlayheadBeat, 0.9, 1.05);

            // Leiser stellen: ohne Neustart hörbar.
            main.AudioEditor.Clip!.GainDecibels = -20.0;
            await engine.RefreshAudioClipsAsync(clip.Track.Runtime);
            render(engine, 0.3, main);
            float after = render(engine, 0.5, main);
            Assert.InRange(after, before * 0.05f, before * 0.2f);
            Assert.InRange(engine.ClipAuditionBeat, 1.7, 1.9);

            // Nach dem Anhalten ist sofort nichts mehr zu hören.
            main.ClipAudition.Stop();
            render(engine, 0.5, main);
            Assert.True(render(engine, 0.5, main) < 0.001f);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Playground_HasNoClipButtons()
    {
        (MainViewModel main, _) = create();
        using MainViewModel disposable = main;
        Assert.True(main.PianoRoll.HasAudition);
        Assert.False(new PianoRollViewModel().HasAudition);
    }
}
