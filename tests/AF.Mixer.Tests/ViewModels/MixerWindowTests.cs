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

        // Aus dem Hauptfenster holt „Effekte“ das Mixer-Fenster nach vorn: Dort steht die Kette.
        int requestCount = 0;
        main.MixerWindowActivationRequested += (_, _) => requestCount++;
        main.IsMixerWindowActive = false;
        main.ShowTrackDevicesCommand.Execute(main.Tracks[^1]);
        Assert.Equal(1, requestCount);
        Assert.Equal(WorkspaceView.Automation, main.ActiveView);
        Assert.Same(main.Devices.TargetFor(main.Tracks[^1])!, main.Devices.SelectedTarget!);
    }

    /// <summary>Ausgelagert steht unter dem Arrangement nur der Editor des gewählten Clips; ohne Clip ist der Bereich weg.</summary>
    [Fact]
    public void Detached_DetailAreaFollowsTheClipSelection()
    {
        using MainViewModel main = createMainViewModel();
        main.Arrangement.SelectClip(null);
        main.ShowDockTabCommand.Execute(DockTab.DeviceChain);

        main.DetachMixer();
        Assert.False(main.AreDockMixerTabsVisible);
        Assert.False(main.IsDockAutomationTabVisible);
        Assert.False(main.IsDetailAreaVisible);

        // Ein Klick auf einen Clip blendet seinen Editor ein und meldet es dem Fenster.
        List<string?> changedProperties = [];
        main.PropertyChanged += (_, changeArguments) => changedProperties.Add(changeArguments.PropertyName);
        ClipViewModel clip = firstNoteClip(main);
        main.Arrangement.SelectClip(clip);
        Assert.True(main.IsDockVisible);
        Assert.True(main.IsDockPianoRollActive);
        Assert.Same(clip, main.PianoRoll.Clip!);
        Assert.Contains(nameof(MainViewModel.IsDetailAreaVisible), changedProperties);

        // „Entf“ gilt weiter dem Clip, solange niemand in den Editor klickt.
        Assert.True(main.IsArrangementEditTarget);

        main.Arrangement.SelectClip(null);
        Assert.False(main.IsDetailAreaVisible);

        // Angedockt kehrt der vorherige Reiter zurück.
        main.DockMixer(showsMixer: false);
        Assert.True(main.AreDockMixerTabsVisible);
        Assert.True(main.IsDetailAreaVisible);
        Assert.Equal(DockTab.DeviceChain, main.ActiveDockTab);
    }

    /// <summary>Unter dem Mixer im eigenen Fenster stehen Geräte-Kette und Automation zur Wahl.</summary>
    [Fact]
    public void Window_SwitchesBetweenDeviceChainAndAutomation()
    {
        using MainViewModel main = createMainViewModel();
        main.DetachMixer();
        Assert.True(main.IsMixerDeviceChainShown);
        Assert.False(main.IsMixerWindowAutomationShown);

        main.MixerWindowTab = DockTab.Automation;
        Assert.False(main.IsMixerDeviceChainShown);
        Assert.True(main.IsMixerWindowAutomationShown);
        Assert.True(main.IsAutomationVisible);
        Assert.False(main.AreDeviceDisplaysVisible);

        // Andere Reiter gibt es dort nicht; angedockt zeigt der Mixer im Hauptfenster wieder die Geräte-Kette.
        main.MixerWindowTab = DockTab.PianoRoll;
        Assert.Equal(DockTab.Automation, main.MixerWindowTab);
        main.DockMixer(showsMixer: true);
        Assert.True(main.IsMixerDeviceChainShown);
        Assert.False(main.IsMixerWindowAutomationShown);
    }

    /// <summary>Befehle für Geräte-Kette und Automation wählen den Reiter im Mixer-Fenster und holen es nach vorn.</summary>
    [Fact]
    public void Commands_ShowTheTabInTheWindow()
    {
        using MainViewModel main = createMainViewModel();
        main.DetachMixer();
        main.Arrangement.SelectClip(null);
        int requestCount = 0;
        main.MixerWindowActivationRequested += (_, _) => requestCount++;

        main.ShowDockTabCommand.Execute(DockTab.Automation);
        Assert.Equal(DockTab.Automation, main.MixerWindowTab);
        Assert.True(main.ShowDevicesCommand.CanExecute(null));
        main.ShowDevicesCommand.Execute(null);
        Assert.Equal(DockTab.DeviceChain, main.MixerWindowTab);
        Assert.Equal(2, requestCount);
        Assert.False(main.IsDetailAreaVisible);
    }

    /// <summary>Die Automation unter dem Mixer folgt dem angeklickten Kanal, auch dem Master.</summary>
    [Fact]
    public void Automation_FollowsTheSelectedMixerChannel()
    {
        using MainViewModel main = createMainViewModel();
        main.DetachMixer();
        main.MixerWindowTab = DockTab.Automation;

        Assert.True(main.SelectMixerChannel(main.Devices!.MasterTarget));
        Assert.Equal(main.Devices.MasterTarget.ChannelKey, main.AutomationView.SelectedRow!.Channel.Key);
        main.SelectTrack(main.Tracks[0]);
        Assert.Equal(main.Tracks[0].ChannelKey, main.AutomationView.SelectedRow!.Channel.Key);
    }

    /// <summary>Mit gewähltem Clip zeigt der Bereich unter dem Arrangement beim Auslagern gleich dessen Editor.</summary>
    [Fact]
    public void Detach_WithSelectedClip_ShowsTheEditor()
    {
        using MainViewModel main = createMainViewModel();
        main.ShowDockTabCommand.Execute(DockTab.Mixer);
        ClipViewModel clip = firstNoteClip(main);
        main.Arrangement.SelectClip(clip);

        main.DetachMixer();
        Assert.True(main.IsDockVisible);
        Assert.Equal(DockTab.PianoRoll, main.ActiveDockTab);
        Assert.Same(clip, main.PianoRoll.Clip!);
        Assert.True(main.IsArrangementEditTarget);
    }

    /// <summary>Einstieg: Der einfache Mix weicht, solange der Mixer ausgelagert ist; ein Stufenwechsel ändert daran nichts.</summary>
    [Fact]
    public void Beginner_SimpleMixIsHiddenWhileDetached()
    {
        using MainViewModel main = createMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        main.Arrangement.SelectClip(null);
        Assert.True(main.IsSimpleMixVisible);

        main.DetachMixer();
        Assert.False(main.IsDetailAreaVisible);
        main.Arrangement.SelectClip(firstNoteClip(main));
        Assert.True(main.IsDockVisible);

        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.Equal(DockTab.PianoRoll, main.ActiveDockTab);
        main.Complexity.SetAll(ComplexityLevel.Beginner);

        main.DockMixer(showsMixer: false);
        Assert.True(main.IsSimpleMixVisible);
        Assert.False(main.IsDockVisible);
        Assert.Equal(DockTab.Mixer, main.ActiveDockTab);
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

    private static ClipViewModel firstNoteClip(MainViewModel main) => main.Tracks.SelectMany(track => track.Clips).First(candidate => !candidate.IsAudio);

    private static MainViewModel createMainViewModel()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        return main;
    }
}
