using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Mixer in eigenem Fenster: Auslagern, Andocken, Ansichtswechsel, Kürzel und gespeicherter Zustand.</summary>
public sealed class MixerWindowTests
{
    /// <summary>Auslagern gibt das Hauptfenster frei; Andocken über den Befehl zeigt dort wieder den Mixer.</summary>
    [Fact]
    public void Toggle_DetachesToArrangementAndDocksBackToMixer()
    {
        using MainViewModel main = createMainViewModel();
        main.ActiveView = WorkspaceView.Mixer;

        main.ToggleMixerWindowCommand.Execute(null);
        Assert.True(main.IsMixerDetached);
        Assert.True(main.IsMixerVisible);
        Assert.True(main.AreDeviceDisplaysVisible);
        Assert.Equal(WorkspaceView.Arrangement, main.ActiveView);

        main.ToggleMixerWindowCommand.Execute(null);
        Assert.False(main.IsMixerDetached);
        Assert.Equal(WorkspaceView.Mixer, main.ActiveView);
    }

    /// <summary>Wird das Fenster geschlossen, bleibt die Ansicht im Hauptfenster.</summary>
    [Fact]
    public void ClosingTheWindow_DocksAndKeepsTheView()
    {
        using MainViewModel main = createMainViewModel();
        main.DetachMixer();
        main.ActiveView = WorkspaceView.Routing;

        main.DockMixer(showsMixer: false);
        Assert.False(main.IsMixerDetached);
        Assert.Equal(WorkspaceView.Routing, main.ActiveView);
    }

    /// <summary>Ausgelagert holt „Mixer“ das Fenster nach vorn, statt die Ansicht zu wechseln.</summary>
    [Fact]
    public void ShowMixer_WhileDetached_RequestsTheWindow()
    {
        using MainViewModel main = createMainViewModel();
        main.DetachMixer();
        main.ActiveView = WorkspaceView.Automation;
        int requestCount = 0;
        main.MixerWindowActivationRequested += (_, _) => requestCount++;

        main.ShowMixerCommand.Execute(null);
        Assert.Equal(1, requestCount);
        Assert.Equal(WorkspaceView.Automation, main.ActiveView);
    }

    /// <summary>In den Einstellungen ausgelagert: „Zurück“ führt nicht in die Sackgasse, sondern ins Arrangement.</summary>
    [Fact]
    public void ClosingSettings_AfterDetaching_LeavesTheSettings()
    {
        using MainViewModel main = createMainViewModel();
        main.ActiveView = WorkspaceView.Mixer;
        main.ShowSettingsCommand.Execute(null);
        main.DetachMixer();

        main.CloseSettingsCommand.Execute(null);
        Assert.Equal(WorkspaceView.Arrangement, main.ActiveView);
    }

    /// <summary>„Effekte“ im Mixer-Fenster zeigt die Kette dort; das Hauptfenster bleibt, wie es ist.</summary>
    [Fact]
    public void ShowTrackDevices_FromTheMixerWindow_KeepsTheMainView()
    {
        using MainViewModel main = createMainViewModel();
        main.DetachMixer();
        main.ActiveView = WorkspaceView.Automation;
        main.IsMixerWindowActive = true;

        main.ShowTrackDevicesCommand.Execute(main.Tracks[0]);
        Assert.Equal(WorkspaceView.Automation, main.ActiveView);
        Assert.Same(main.Devices!.TargetFor(main.Tracks[0])!, main.Devices.SelectedTarget!);

        // Aus dem Hauptfenster bleibt es beim Reiter unter dem Arrangement.
        main.IsMixerWindowActive = false;
        main.ShowTrackDevicesCommand.Execute(main.Tracks[0]);
        Assert.Equal(WorkspaceView.Arrangement, main.ActiveView);
        Assert.Equal(DockTab.DeviceChain, main.ActiveDockTab);
    }

    /// <summary>Im eigenen Fenster steht die Geräte-Kette in jeder Stufe, auch im Einstieg.</summary>
    [Fact]
    public void DeviceChain_IsShownInTheWindowOnEveryLevel()
    {
        using MainViewModel main = createMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        Assert.False(main.IsMixerDeviceChainVisible);

        main.DetachMixer();
        Assert.True(main.IsMixerDeviceChainVisible);
    }

    /// <summary>Die Kürzel des Fensters enthalten Transport und Rückgängig, aber nichts, was Clips oder Noten ändert.</summary>
    [Fact]
    public void Shortcuts_LeaveOutClipAndNoteCommands()
    {
        using MainViewModel main = createMainViewModel();
        HashSet<object> commands = [.. main.MixerWindowShortcuts.Select(binding => (object)binding.Command)];

        Assert.Contains(main.TogglePlaybackCommand, commands);
        Assert.Contains(main.UndoCommand, commands);
        Assert.DoesNotContain(main.DeleteSelectionCommand, commands);
        Assert.DoesNotContain(main.DuplicateSelectionCommand, commands);
        Assert.DoesNotContain(main.ZoomInCommand, commands);
    }

    /// <summary>Zustand und Lage überstehen Speichern und Laden; Zurücksetzen dockt den Mixer an.</summary>
    [Fact]
    public void State_IsStoredAndReset()
    {
        using MainViewModel main = createMainViewModel();
        MixerWindowPlacement placement = new(-1800.0, 40.0, 1500.0, 900.0, IsMaximized: true);
        main.DetachMixer();
        main.RememberMixerWindowPlacement(placement);

        AppSettings reloaded = AppSettings.FromJson(main.AppSettings.ToJson());
        Assert.True(reloaded.IsMixerDetached);
        Assert.Equal(placement, reloaded.MixerWindowPlacement);

        List<string?> changedProperties = [];
        main.PropertyChanged += (_, changeArguments) => changedProperties.Add(changeArguments.PropertyName);
        main.ResetSettings();
        Assert.False(main.IsMixerDetached);
        Assert.Contains(nameof(MainViewModel.IsMixerDetached), changedProperties);
    }

    private static MainViewModel createMainViewModel()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        return main;
    }
}
