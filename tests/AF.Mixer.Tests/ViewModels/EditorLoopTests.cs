using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Schleife und Humanisieren in Piano-Rolle und Drum-Editor (gemeinsamer Editor).</summary>
public sealed class EditorLoopTests
{
    [Fact]
    public void RulerDrag_SetsTheProjectLoopRelativeToTheClip_AndTheToggleSwitchesIt()
    {
        using MainViewModel main = CreateMainViewModel();
        ClipViewModel clip = main.Tracks.First(track => track.Clips.Count > 0).Clips[0];
        main.OpenClipInEditor(clip);
        PianoRollViewModel editor = main.PianoRoll;
        double clipStart = clip.Definition.StartBeat;

        editor.SetLoopRangeCommand.Execute(new LoopRange(4.0, 8.0));

        Assert.True(main.IsLoopEnabled);
        Assert.Equal(clipStart + 4.0, main.LoopStartBeat, 6);
        Assert.Equal(clipStart + 8.0, main.LoopEndBeat, 6);
        Assert.True(editor.IsLoopEnabled);
        Assert.Equal(4.0, editor.LoopStartBeat, 6);
        Assert.Equal(8.0, editor.LoopEndBeat, 6);

        editor.IsLoopEnabled = false;
        Assert.False(main.IsLoopEnabled);
        editor.IsLoopEnabled = true;
        Assert.True(main.IsLoopEnabled);
        Assert.Equal(clipStart + 4.0, main.LoopStartBeat, 6);
    }

    [Fact]
    public void Humanize_IsAvailableAsSoonAsAClipIsOpen()
    {
        using MainViewModel main = CreateMainViewModel();
        Assert.False(main.PianoRoll.HumanizeCommand.CanExecute(null));
        main.OpenClipInEditor(main.Tracks.First(track => track.Clips.Count > 0).Clips[0]);
        Assert.True(main.PianoRoll.HumanizeCommand.CanExecute(null));
        Assert.True(main.DrumEditor.Editor.HumanizeCommand.CanExecute(null));
    }

    private static MainViewModel CreateMainViewModel() => new(
        new AudioRecoveryTests.KeyEchoLocalization(),
        new AudioRecoveryTests.FakeThemeService(),
        new AudioRecoveryTests.FakeAudioOutputService(),
        new AudioRecoveryTests.FakeFileDialogService(),
        new AudioRecoveryTests.ImmediateDialogService(),
        new AudioRecoveryTests.FakeMidiInputService(),
        new InMemorySettingsStore());
}
