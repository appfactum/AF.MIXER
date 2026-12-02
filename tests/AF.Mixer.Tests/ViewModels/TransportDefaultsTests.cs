using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Standardwerte des Transports und Start der Wiedergabe mit Schleife.</summary>
public sealed class TransportDefaultsTests
{
    [Fact]
    public void CountInAndPreRoll_DefaultToOneBar()
    {
        AppSettings settings = new();
        Assert.Equal(1, settings.CountInBars);
        Assert.Equal(1, settings.PreRollBars);
    }

    [Fact]
    public void Play_StartsAtTheLoopStart_WhenThePositionIsOutsideTheLoop()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        PlaybackEngine engine = main.PlaybackEngineForPreview!;
        float[] block = new float[2 * 256];
        main.Arrangement.SetLoopRangeCommand.Execute(new LoopRange(8.0, 16.0));
        Assert.True(main.IsLoopEnabled);

        // Position vor der Schleife: Start springt an ihren Anfang.
        engine.SeekToBeat(0.0);
        engine.RenderInterleaved(block);
        main.PlayCommand.Execute(null);
        engine.RenderInterleaved(block);
        Assert.InRange(engine.PositionBeats, 8.0, 8.5);
        main.TogglePlaybackCommand.Execute(null);
        engine.RenderInterleaved(block);
        Assert.False(engine.IsPlaying);

        // Position hinter der Schleife: ebenfalls an den Anfang (auch über die Leertaste).
        engine.SeekToBeat(40.0);
        engine.RenderInterleaved(block);
        main.TogglePlaybackCommand.Execute(null);
        engine.RenderInterleaved(block);
        Assert.InRange(engine.PositionBeats, 8.0, 8.5);
        main.TogglePlaybackCommand.Execute(null);
        engine.RenderInterleaved(block);

        // Position in der Schleife: es geht dort weiter.
        engine.SeekToBeat(12.0);
        engine.RenderInterleaved(block);
        main.PlayCommand.Execute(null);
        engine.RenderInterleaved(block);
        Assert.InRange(engine.PositionBeats, 12.0, 12.5);
        main.TogglePlaybackCommand.Execute(null);
        engine.RenderInterleaved(block);

        // Schleife aus: Start bleibt an der Position.
        main.IsLoopEnabled = false;
        engine.SeekToBeat(40.0);
        engine.RenderInterleaved(block);
        main.PlayCommand.Execute(null);
        engine.RenderInterleaved(block);
        Assert.InRange(engine.PositionBeats, 40.0, 40.5);
    }
}
