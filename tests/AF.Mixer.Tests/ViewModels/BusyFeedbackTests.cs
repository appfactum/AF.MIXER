using AF.Mixer.ViewModels;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>
/// „Bitte warten“ bei Vorgängen, die das Projekt neu aufbauen: Spur löschen, Rückgängig, Projekt laden. Verschachtelte
/// Vorgänge zeigen eine einzige Anzeige mit dem Titel des äußersten.
/// </summary>
public sealed class BusyFeedbackTests
{
    private static (MainViewModel Main, AudioRecoveryTests.ImmediateDialogService Dialogs) create()
    {
        AudioRecoveryTests.ImmediateDialogService dialogs = new() { ConfirmResult = true };
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogs,
            new AudioRecoveryTests.FakeMidiInputService());
        return (main, dialogs);
    }

    [Fact]
    public void StartingTheProgram_ShowsNothing()
    {
        (MainViewModel main, AudioRecoveryTests.ImmediateDialogService dialogs) = create();
        using MainViewModel disposable = main;

        Assert.Empty(dialogs.BusyShown);
    }

    [Fact]
    public void DeletingATrack_ShowsOneIndicatorNamedAfterTheStep_AndClosesIt()
    {
        (MainViewModel main, AudioRecoveryTests.ImmediateDialogService dialogs) = create();
        using MainViewModel disposable = main;
        int trackCount = main.Tracks.Count;

        main.DeleteTrack(main.Tracks[0]);

        Assert.Equal(trackCount - 1, main.Tracks.Count);
        (string title, string detail) = Assert.Single(dialogs.BusyShown);
        Assert.Equal("Edit_DeleteTrack", title);
        Assert.Equal("Busy_RebuildingDetail", detail);
        Assert.Equal(1, dialogs.BusyClosed);
    }

    [Fact]
    public void UndoAndRedo_NameTheStep()
    {
        (MainViewModel main, AudioRecoveryTests.ImmediateDialogService dialogs) = create();
        using MainViewModel disposable = main;
        main.DeleteTrack(main.Tracks[0]);
        dialogs.BusyShown.Clear();

        main.UndoCommand.Execute(null);
        main.RedoCommand.Execute(null);

        Assert.Equal([("Busy_Undo Edit_DeleteTrack", "Busy_RebuildingDetail"), ("Busy_Redo Edit_DeleteTrack", "Busy_RebuildingDetail")], dialogs.BusyShown);
        Assert.Equal(3, dialogs.BusyClosed);
    }

    [Fact]
    public void LoadingAProject_NamesIt()
    {
        (MainViewModel main, AudioRecoveryTests.ImmediateDialogService dialogs) = create();
        using MainViewModel disposable = main;

        main.LoadProject(new AF.Mixer.Model.ProjectDocument { Name = "Sommerlied" }, projectFilePath: null);

        Assert.Equal([("Busy_LoadingProject", "Sommerlied")], dialogs.BusyShown);
        Assert.Equal(1, dialogs.BusyClosed);
    }
}
