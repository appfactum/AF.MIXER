using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Tests.ViewModels;

public sealed class MenuAndShortcutTests
{
    [Fact]
    public void Shortcuts_AreUniqueAcrossTheApplication()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out _, out _);
        List<ShortcutKey> allShortcuts = [.. mainViewModel.KeyboardShortcuts.Select(binding => binding.Shortcut)];
        List<ShortcutKey> duplicateShortcuts = [.. allShortcuts.GroupBy(shortcut => shortcut).Where(group => group.Count() > 1).Select(group => group.Key)];
        Assert.Empty(duplicateShortcuts);
    }

    [Fact]
    public void Shortcuts_DoNotCollideWithComputerKeyboardPiano()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out _, out _);
        string[] pianoKeys = ["A", "W", "S", "E", "D", "F", "T", "G", "Y", "Z", "H", "U", "J", "K", "O", "L", "OemPlus", "OemMinus", "Add", "Subtract"];
        IEnumerable<ShortcutKey> collidingShortcuts = mainViewModel.KeyboardShortcuts
            .Select(binding => binding.Shortcut)
            .Where(shortcut => shortcut.Modifiers == ShortcutModifiers.None && pianoKeys.Contains(shortcut.KeyName));
        Assert.Empty(collidingShortcuts);
    }

    [Fact]
    public void Menu_ShowsSameShortcutTextAsTooltips()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out _, out _);
        List<MenuEntryViewModel> allEntries = [.. Flatten(mainViewModel.MainMenu)];
        MenuEntryViewModel saveEntry = allEntries.Single(entry => entry.Title == "Menu_Save");
        Assert.Equal("Key_Control+S", saveEntry.ShortcutText);
        Assert.Equal(saveEntry.ShortcutText, mainViewModel.ShortcutTextFor(mainViewModel.SaveProjectCommand));

        // Jeder Menüeintrag mit Befehl, der ein Kürzel hat, zeigt es an.
        foreach (MenuEntryViewModel entry in allEntries.Where(entry => entry.Command is not null))
        {
            string expectedShortcutText = mainViewModel.ShortcutTextFor(entry.Command);
            if (expectedShortcutText.Length > 0)
            {
                Assert.Equal(expectedShortcutText, entry.ShortcutText);
            }
        }
    }

    [Fact]
    public void Tooltips_FindShortcutsOfToolbarCommandsByAlias()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out _, out _);
        Assert.Equal("Key_Control++", mainViewModel.ShortcutTextFor(mainViewModel.Arrangement.ZoomInCommand));
        Assert.Equal("Q", mainViewModel.ShortcutTextFor(mainViewModel.PianoRoll.QuantizeCommand));
        Assert.Equal("Key_Space", mainViewModel.ShortcutTextFor(mainViewModel.TogglePlaybackCommand));
        Assert.Equal("C", mainViewModel.ShortcutTextForIdentifier("transport.metronome"));
        Assert.Equal(string.Empty, mainViewModel.ShortcutTextFor(mainViewModel.PlayCommand));
    }

    [Fact]
    public void Menu_AdaptsToActiveView()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out _, out _);
        Assert.DoesNotContain(mainViewModel.MainMenu, entry => entry.Title == "Menu_Notes");

        // Clip öffnen: im Arbeitsplatz (Standard) erscheint die Piano-Roll im Dock, das Noten-Menü kommt dazu.
        mainViewModel.OpenClipInEditor(mainViewModel.Tracks.First(track => track.Clips.Count > 0).Clips[0]);
        Assert.Equal(WorkspaceView.Arrangement, mainViewModel.ActiveView);
        Assert.Equal(DockTab.PianoRoll, mainViewModel.ActiveDockTab);
        Assert.Contains(mainViewModel.MainMenu, entry => entry.Title == "Menu_Notes");
        Assert.DoesNotContain(mainViewModel.MainMenu, entry => entry.Title == "Menu_Devices");

        mainViewModel.ShowDevicesCommand.Execute(null);
        Assert.Equal(DockTab.DeviceChain, mainViewModel.ActiveDockTab);
        Assert.Contains(mainViewModel.MainMenu, entry => entry.Title == "Menu_Devices");
        Assert.DoesNotContain(mainViewModel.MainMenu, entry => entry.Title == "Menu_Notes");

        // Piano-Roll im Vollbild: Noten-Menü, keine Geräte.
        mainViewModel.ShowEditorCommand.Execute(null);
        Assert.Equal(WorkspaceView.PianoRoll, mainViewModel.ActiveView);
        Assert.Contains(mainViewModel.MainMenu, entry => entry.Title == "Menu_Notes");
        Assert.DoesNotContain(mainViewModel.MainMenu, entry => entry.Title == "Menu_Devices");
        mainViewModel.ShowDockTabCommand.Execute(DockTab.Mixer);

        // Bearbeiten-Menü: im Arrangement Clip-Befehle, im Mixer nicht.
        mainViewModel.ActiveView = WorkspaceView.Arrangement;
        MenuEntryViewModel editMenu = mainViewModel.MainMenu.Single(entry => entry.Title == "Menu_Edit");
        editMenu.RefreshDynamicChildren();
        Assert.Contains(editMenu.Children, entry => entry.Title == "Menu_OpenClip");
        mainViewModel.ActiveView = WorkspaceView.Mixer;
        editMenu = mainViewModel.MainMenu.Single(entry => entry.Title == "Menu_Edit");
        editMenu.RefreshDynamicChildren();
        Assert.DoesNotContain(editMenu.Children, entry => entry.Title == "Menu_OpenClip");
        Assert.False(editMenu.Children[^1].IsSeparator);
    }

    [Fact]
    public void Menu_UndoEntryNamesTheNextStep()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out _, out _);
        mainViewModel.Tracks[0].Sends[0].Level = 0.9;
        MenuEntryViewModel editMenu = mainViewModel.MainMenu.Single(entry => entry.Title == "Menu_Edit");
        editMenu.RefreshDynamicChildren();
        Assert.Equal("Menu_Undo: Edit_SendLevel", editMenu.Children[0].Title);
    }

    [Fact]
    public void Menu_CheckmarksFollowState()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out _, out _);
        MenuEntryViewModel transportMenu = mainViewModel.MainMenu.Single(entry => entry.Title == "Menu_Transport");
        transportMenu.RefreshDynamicChildren();
        MenuEntryViewModel metronomeEntry = transportMenu.Children.Single(entry => entry.Title == "Transport_MetronomeTooltip");
        Assert.False(metronomeEntry.IsChecked);
        metronomeEntry.Command!.Execute(null);
        Assert.True(mainViewModel.IsMetronomeEnabled);
        Assert.True(metronomeEntry.IsChecked);
    }

    [Fact]
    public void ThemeSwitch_HasThreePositions()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out AudioRecoveryTests.FakeThemeService themeService, out _);
        Assert.Equal(1, mainViewModel.ThemeModeIndex);
        List<string> changedProperties = [];
        mainViewModel.PropertyChanged += (_, changeArguments) => changedProperties.Add(changeArguments.PropertyName ?? string.Empty);

        mainViewModel.ThemeModeIndex = 2;
        Assert.Equal(ThemePreference.Dark, themeService.Mode);
        Assert.True(mainViewModel.IsDarkTheme);
        mainViewModel.ThemeModeIndex = 0;
        Assert.Equal(ThemePreference.Light, themeService.Mode);
        Assert.Contains(nameof(MainViewModel.ThemeModeIndex), changedProperties);

        changedProperties.Clear();
        themeService.SimulateWindowsThemeChange();
        Assert.Contains(nameof(MainViewModel.IsDarkTheme), changedProperties);
    }

    [Fact]
    public void HelpAndExit_UseDialogService()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out _, out AudioRecoveryTests.ImmediateDialogService dialogService);
        mainViewModel.ShowKeyboardShortcutsCommand.Execute(null);
        Assert.Contains(dialogService.LastShownShortcuts, entry => entry.Title == "Menu_Save" && entry.ShortcutText == "Key_Control+S");
        Assert.Contains(dialogService.LastShownShortcuts, entry => entry.Title == "Menu_Redo" && entry.ShortcutText.Contains("Key_Shift", StringComparison.Ordinal));
        mainViewModel.ExitCommand.Execute(null);
        Assert.Equal(1, dialogService.ExitRequestCount);
    }

    [Fact]
    public void TrackShortcuts_SelectAndMuteTracks()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(out _, out _);
        mainViewModel.SelectNextTrackCommand.Execute(null);
        TrackViewModel selectedTrack = mainViewModel.SelectedTrack!;
        Assert.Same(mainViewModel.Tracks[1], selectedTrack);
        mainViewModel.ToggleMuteSelectedTrackCommand.Execute(null);
        Assert.True(selectedTrack.IsMuted);
        mainViewModel.SelectPreviousTrackCommand.Execute(null);
        Assert.Same(mainViewModel.Tracks[0], mainViewModel.SelectedTrack!);
    }

    [Theory]
    [InlineData("D1", ShortcutModifiers.Control, "Key_Control+1")]
    [InlineData("OemComma", ShortcutModifiers.Control, "Key_Control+,")]
    [InlineData("Up", ShortcutModifiers.Shift, "Key_Shift+↑")]
    [InlineData("F1", ShortcutModifiers.None, "F1")]
    [InlineData("S", ShortcutModifiers.Control | ShortcutModifiers.Shift, "Key_Control+Key_Shift+S")]
    public void ShortcutKey_FormatsForDisplay(string keyName, ShortcutModifiers modifiers, string expectedText)
        => Assert.Equal(expectedText, new ShortcutKey(keyName, modifiers).ToDisplayText(new AudioRecoveryTests.KeyEchoLocalization()));

    private static MainViewModel CreateMainViewModel(out AudioRecoveryTests.FakeThemeService themeService, out AudioRecoveryTests.ImmediateDialogService dialogService)
    {
        themeService = new AudioRecoveryTests.FakeThemeService();
        dialogService = new AudioRecoveryTests.ImmediateDialogService();
        return new MainViewModel(
            new AudioRecoveryTests.KeyEchoLocalization(),
            themeService,
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogService,
            new AudioRecoveryTests.FakeMidiInputService());
    }

    private static IEnumerable<MenuEntryViewModel> Flatten(IEnumerable<MenuEntryViewModel> entries)
    {
        foreach (MenuEntryViewModel entry in entries)
        {
            yield return entry;
            entry.RefreshDynamicChildren();
            foreach (MenuEntryViewModel child in Flatten([.. entry.Children]))
            {
                yield return child;
            }
        }
    }
}
