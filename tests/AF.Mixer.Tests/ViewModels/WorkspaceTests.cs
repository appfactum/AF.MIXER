using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

public sealed class WorkspaceTests
{
    [Fact]
    public void Settings_FromBeforeTheNewDesign_TakeItsAccentOnce()
    {
        // Datei aus der Zeit vor „Atelier“: Akzent Blau (0), kein Design-Stand.
        AppSettings migrated = AppSettings.FromJson("{\"Accent\":0}");
        Assert.Equal(AccentColor.Amber, migrated.Accent);
        Assert.Equal(AppSettings.CurrentDesignGeneration, migrated.DesignGeneration);

        // Danach gilt wieder die eigene Wahl.
        migrated.Accent = AccentColor.Blue;
        Assert.Equal(AccentColor.Blue, AppSettings.FromJson(migrated.ToJson()).Accent);
        Assert.Equal(AccentColor.Amber, new AppSettings().Accent);
    }

    [Fact]
    public void ComplexityProfile_ReportsIndividualLevels()
    {
        ComplexityProfile profile = new();
        Assert.Equal(ComplexityLevel.Standard, profile.UniformLevel);

        profile.SetLevel(UiArea.Mixer, ComplexityLevel.Expert);
        Assert.Null(profile.UniformLevel);
        Assert.True(profile.IsIndividual);

        profile.SetAll(ComplexityLevel.Beginner);
        Assert.Equal(ComplexityLevel.Beginner, profile.UniformLevel);
        Assert.True(profile.Mixer.IsBeginner);
    }

    [Fact]
    public void Settings_RoundTripThroughJson_AndTolerateBrokenFiles()
    {
        AppSettings settings = new() { Accent = AccentColor.Teal, UiScalePercent = 150, LoudnessTargetLufs = -16 };
        settings.AreaLevels[UiArea.Editor] = ComplexityLevel.Expert;
        settings.FavoriteSounds.Add("Piano/concert-grand");

        AppSettings restored = AppSettings.FromJson(settings.ToJson());

        Assert.Equal(AccentColor.Teal, restored.Accent);
        Assert.Equal(150, restored.UiScalePercent);
        Assert.Equal(ComplexityLevel.Expert, restored.LevelFor(UiArea.Editor));
        Assert.Equal(ComplexityLevel.Standard, restored.LevelFor(UiArea.Mixer));
        Assert.Contains("Piano/concert-grand", restored.FavoriteSounds);
        Assert.Equal(100, AppSettings.FromJson("{ kaputt").UiScalePercent);
        Assert.Equal(AppSettings.MaximumUiScalePercent, AppSettings.FromJson("{\"UiScalePercent\": 999}").UiScalePercent);
    }

    [Fact]
    public void HeaderSwitch_SetsAllAreas_AndIsStoredInSettings()
    {
        InMemorySettingsStore store = new();
        using MainViewModel mainViewModel = CreateMainViewModel(store);

        mainViewModel.HeaderLevelIndex = 2;

        Assert.True(mainViewModel.Complexity.Browser.IsExpert);
        Assert.Equal(ComplexityLevel.Expert, store.Load().LevelFor(UiArea.Hints));
        mainViewModel.Complexity.SetLevel(UiArea.Mixer, ComplexityLevel.Beginner);
        Assert.Equal(-1, mainViewModel.HeaderLevelIndex);
        Assert.True(mainViewModel.IsIndividualLevel);
    }

    [Fact]
    public void Levels_ChangeTheWorkspaceLayoutConsistently()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());

        mainViewModel.Complexity.SetAll(ComplexityLevel.Beginner);
        Assert.False(mainViewModel.IsDockVisible);
        Assert.True(mainViewModel.IsSimpleMixVisible);
        Assert.True(mainViewModel.IsCoachPanelVisible);
        Assert.False(mainViewModel.IsBrowserPanelVisible);
        Assert.True(mainViewModel.Inspector.IsBeginnerLayout);
        Assert.True(mainViewModel.PianoRoll.IsBeginnerLayout);
        Assert.DoesNotContain(PianoRollTool.Scissors, mainViewModel.PianoRoll.AvailableTools);
        Assert.False(mainViewModel.ShowDevicesCommand.CanExecute(null));

        mainViewModel.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.True(mainViewModel.IsDockVisible);
        Assert.True(mainViewModel.IsBrowserPanelVisible);
        Assert.True(mainViewModel.IsInspectorVisible);
        Assert.Equal(232.0, mainViewModel.DockHeight);

        mainViewModel.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.False(mainViewModel.IsInspectorVisible);
        Assert.True(mainViewModel.ShowExpertDetails);
        Assert.Equal(286.0, mainViewModel.DockHeight);
        Assert.Contains(PianoRollTool.Scissors, mainViewModel.PianoRoll.AvailableTools);
    }

    [Fact]
    public void OpeningAClip_UsesTheDockInStandard_AndFullScreenInBeginner()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        ClipViewModel clip = mainViewModel.Tracks.First(track => track.Clips.Count > 0).Clips[0];

        mainViewModel.OpenClipInEditor(clip);
        Assert.Equal(WorkspaceView.Arrangement, mainViewModel.ActiveView);
        Assert.Equal(DockTab.PianoRoll, mainViewModel.ActiveDockTab);
        Assert.True(mainViewModel.IsPianoRollEditTarget);

        mainViewModel.Complexity.SetAll(ComplexityLevel.Beginner);
        mainViewModel.OpenClipInEditor(clip);
        Assert.Equal(WorkspaceView.PianoRoll, mainViewModel.ActiveView);
        Assert.True(mainViewModel.IsNavigationBarVisible);
    }

    [Fact]
    public void EditCommands_FollowTheFocusedArea()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        ClipViewModel clip = mainViewModel.Tracks.First(track => track.Clips.Count > 0).Clips[0];
        mainViewModel.OpenClipInEditor(clip);
        int clipCountBefore = clip.Track.Clips.Count;
        int noteCountBefore = clip.Definition.Notes.Count;

        mainViewModel.PianoRoll.SelectAllCommand.Execute(null);
        mainViewModel.DeleteSelectionCommand.Execute(null);
        Assert.Empty(clip.Definition.Notes);
        Assert.Equal(clipCountBefore, clip.Track.Clips.Count);

        // Rückgängig ersetzt die Clips der Spur durch die gespeicherte Fassung.
        mainViewModel.UndoCommand.Execute(null);
        TrackViewModel track = clip.Track;
        ClipViewModel restoredClip = track.Clips[0];
        Assert.Equal(noteCountBefore, restoredClip.Definition.Notes.Count);

        mainViewModel.NotifyEditFocus(EditFocus.Arrangement);
        Assert.True(mainViewModel.IsArrangementEditTarget);
        mainViewModel.Arrangement.SelectClip(restoredClip);
        mainViewModel.DeleteSelectionCommand.Execute(null);
        Assert.Equal(clipCountBefore - 1, track.Clips.Count);
    }

    [Fact]
    public void Loop_DefaultsToFourBars_AndFollowsTheSelectedClip()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        mainViewModel.IsLoopEnabled = true;
        Assert.Equal(0.0, mainViewModel.LoopStartBeat);
        Assert.Equal(16.0, mainViewModel.LoopEndBeat);
        Assert.True(mainViewModel.Arrangement.IsLoopEnabled);

        ClipViewModel clip = mainViewModel.Tracks.First(track => track.Clips.Count > 0).Clips[0];
        mainViewModel.Arrangement.SelectClip(clip);
        mainViewModel.SetLoopToSelectionCommand.Execute(null);
        Assert.Equal(clip.StartBeat, mainViewModel.LoopStartBeat);
        Assert.Equal(clip.EndBeat, mainViewModel.LoopEndBeat);
    }

    [Fact]
    public void Loop_CanBeDraggedInTheRuler()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        mainViewModel.Arrangement.SetLoopRangeCommand.Execute(new LoopRange(8.0, 24.0));

        Assert.True(mainViewModel.IsLoopEnabled);
        Assert.Equal(8.0, mainViewModel.LoopStartBeat);
        Assert.Equal(24.0, mainViewModel.Arrangement.LoopEndBeat);
    }

    [Fact]
    public void DeviceChain_LivesInTheTrackDetails_AndTheNavigationBarIsAlwaysThere()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        Assert.True(mainViewModel.IsNavigationBarVisible);

        // Keine eigene Ansicht mehr: der Befehl zeigt die Gerätekette unten in den Details der Spur.
        mainViewModel.ShowDeviceChainFullscreenCommand.Execute(null);
        Assert.False(mainViewModel.IsDeviceChainFullActive);
        Assert.True(mainViewModel.IsArrangementActive);
        Assert.True(mainViewModel.IsDockDeviceChainActive);
        Assert.True(mainViewModel.IsDeviceChainVisible);
        Assert.DoesNotContain(mainViewModel.MainMenu.SelectMany(entry => entry.Children), entry => entry.Title == "View_DeviceChainFull");
        Assert.Contains(mainViewModel.MainMenu, entry => entry.Title == "Menu_Devices");

        mainViewModel.ShowSettingsCommand.Execute(null);
        Assert.False(mainViewModel.IsNavigationBarVisible);
    }

    [Fact]
    public void InspectorWidth_IsStoredAndClamped()
    {
        InMemorySettingsStore store = new();
        using MainViewModel mainViewModel = CreateMainViewModel(store);
        Assert.Equal(240.0, mainViewModel.InspectorWidth);
        mainViewModel.InspectorWidth = 330.0;
        Assert.Equal(330.0, mainViewModel.InspectorWidth);
        mainViewModel.InspectorWidth = 2000.0;
        Assert.Equal(520.0, mainViewModel.InspectorWidth);
        mainViewModel.InspectorWidth = 10.0;
        Assert.Equal(200.0, mainViewModel.InspectorWidth);
    }

    [Fact]
    public void BrowserWidth_IsStoredAndClamped()
    {
        InMemorySettingsStore store = new();
        using MainViewModel mainViewModel = CreateMainViewModel(store);
        Assert.Equal(280.0, mainViewModel.BrowserWidth);
        mainViewModel.BrowserWidth = 1_000.0;
        Assert.Equal(560.0, mainViewModel.BrowserWidth);
        Assert.Equal(560.0, store.Load().BrowserWidth);
    }

    [Fact]
    public void RecordArm_RoutesLiveNotesAndSelectsTheRecordTarget()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        TrackViewModel firstTrack = mainViewModel.Tracks[0];
        TrackViewModel secondTrack = mainViewModel.Tracks[1];
        mainViewModel.SelectTrack(firstTrack);
        Assert.Same(firstTrack, mainViewModel.RecordTargetTrack!);

        secondTrack.IsRecordArmed = true;
        Assert.Same(secondTrack, mainViewModel.RecordTargetTrack!);
        Assert.True(mainViewModel.Project.Tracks[1].IsRecordArmed);

        secondTrack.MidiInputDevice = "Keyboard A";
        Assert.True(secondTrack.AcceptsMidiDevice("Keyboard A"));
        Assert.False(secondTrack.AcceptsMidiDevice("Keyboard B"));
        Assert.True(firstTrack.AcceptsMidiDevice("Keyboard B"));
    }

    [Fact]
    public void LoopFavorites_AreStoredAndFilterTheList()
    {
        InMemorySettingsStore store = new();
        using MainViewModel mainViewModel = CreateMainViewModel(store);
        AF.Mixer.ViewModels.Loops.LoopBrowserViewModel loops = mainViewModel.Browser.Loops;
        AF.Mixer.ViewModels.Loops.LoopCategoryChoice favorites = Assert.Single(loops.Categories, choice => choice.IsFavorites);
        Assert.Same(favorites, loops.Categories[1]);
        Assert.True(loops.FilteredLoops.Count > 100);

        AF.Mixer.ViewModels.Loops.LoopItemViewModel loop = loops.FilteredLoops[3];
        List<string?> raised = [];
        loop.PropertyChanged += (_, arguments) => raised.Add(arguments.PropertyName);
        loop.IsFavorite = true;
        Assert.True(loop.IsFavorite);
        Assert.Contains(nameof(loop.IsFavorite), raised);
        Assert.StartsWith("gen:", loop.FavoriteKey, StringComparison.Ordinal);
        Assert.Contains(loop.FavoriteKey, store.Load().FavoriteLoops);

        loops.SelectedCategory = favorites;
        Assert.Same(loop, Assert.Single(loops.FilteredLoops));

        // In der Favoriten-Ansicht abgewählt: der Loop verschwindet sofort aus der Liste.
        int listChanges = 0;
        loops.PropertyChanged += (_, arguments) => listChanges += arguments.PropertyName == nameof(loops.FilteredLoops) ? 1 : 0;
        loop.IsFavorite = false;
        Assert.Empty(loops.FilteredLoops);
        Assert.Equal(1, listChanges);
        Assert.Empty(store.Load().FavoriteLoops);

        // Eigene Loops merken sich über ihren Pfad.
        Assert.StartsWith("file:", loops.CreateFileItem(Path.Combine(Path.GetTempPath(), "nicht-da.wav")).FavoriteKey, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_KeepLoopAndPluginFavorites()
    {
        AppSettings settings = new();
        settings.FavoriteLoops.Add("gen:drums.four-floor");
        settings.FavoritePlugins.Add("clap:x");
        AppSettings restored = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(System.Text.Json.JsonSerializer.Serialize(settings))!;
        Assert.Contains("gen:drums.four-floor", restored.FavoriteLoops);
        Assert.Contains("clap:x", restored.FavoritePlugins);
    }

    [Fact]
    public void Browser_FiltersByCategorySearchAndFavorites()
    {
        InMemorySettingsStore store = new();
        using MainViewModel mainViewModel = CreateMainViewModel(store);
        BrowserViewModel browser = mainViewModel.Browser;
        int allCount = browser.FilteredSounds.Count;
        Assert.True(allCount > 10);

        browser.SelectedCategory = browser.Categories.First(category => category.Kind == InstrumentKind.DrumMachine);
        Assert.All(browser.FilteredSounds, sound => Assert.Equal(InstrumentKind.DrumMachine, sound.Kind));

        browser.SelectedCategory = browser.Categories[0];
        SoundItemViewModel firstSound = browser.FilteredSounds[0];
        firstSound.IsFavorite = true;
        browser.SelectedCategory = browser.Categories.First(category => category.IsFavorites);
        Assert.Single(browser.FilteredSounds);
        Assert.Contains(firstSound.FavoriteKey, store.Load().FavoriteSounds);

        browser.SelectedCategory = browser.Categories[0];
        browser.SearchText = "zzzz-nichts";
        Assert.Empty(browser.FilteredSounds);
    }

    [Fact]
    public async Task Browser_AppliesASoundToATrack()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        TrackViewModel track = mainViewModel.Tracks[0];
        SoundItemViewModel organ = mainViewModel.Browser.FilteredSounds.First(sound => sound.Kind == InstrumentKind.Organ);

        await mainViewModel.Browser.ApplyToTrackAsync(organ, track);

        Assert.Equal(InstrumentKind.Organ, mainViewModel.Project.Tracks[0].InstrumentKind);
        Assert.Equal(organ.Preset.Identifier, mainViewModel.Project.Tracks[0].PresetIdentifier);
    }

    [Fact]
    public void CommandPalette_FindsCommandsBySynonyms()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        CommandPaletteViewModel palette = mainViewModel.CommandPalette;

        palette.QueryText = "bounce";
        Assert.Contains(palette.Results, entry => ReferenceEquals(entry.Command, mainViewModel.ExportAudioCommand));

        palette.QueryText = "schleife";
        Assert.Contains(palette.Results, entry => ReferenceEquals(entry.Command, mainViewModel.ToggleLoopCommand));

        palette.QueryText = "Menu_Settings";
        palette.ExecuteSelectedCommand.Execute(null);
        Assert.Equal(WorkspaceView.Settings, mainViewModel.ActiveView);
        Assert.False(palette.IsOpen);
        Assert.Equal(0, CommandPaletteViewModel.Score("Export", "xyz"));
    }

    [Fact]
    public void ShortcutOverrides_ReplaceTheDefault_AndRemoveItFromThePreviousOwner()
    {
        InMemorySettingsStore store = new();
        using MainViewModel mainViewModel = CreateMainViewModel(store);

        string? previousOwner = mainViewModel.AssignShortcut("transport.metronome", ShortcutKey.Control("M"));

        Assert.Null(previousOwner);
        Assert.Equal("Key_Control+M", mainViewModel.ShortcutTextForIdentifier("transport.metronome"));
        Assert.Equal("Control+M", store.Load().ShortcutOverrides["transport.metronome"]);

        previousOwner = mainViewModel.AssignShortcut("transport.loop", ShortcutKey.Control("M"));
        Assert.Equal("transport.metronome", previousOwner);
        Assert.Equal(string.Empty, mainViewModel.ShortcutTextForIdentifier("transport.metronome"));

        mainViewModel.AssignShortcut("transport.metronome", null);
        Assert.Equal("C", mainViewModel.ShortcutTextForIdentifier("transport.metronome"));

        // Gespeicherte Belegung wirkt beim nächsten Start.
        using MainViewModel restarted = CreateMainViewModel(store);
        Assert.Equal("Key_Control+M", restarted.ShortcutTextForIdentifier("transport.loop"));
    }

    [Fact]
    public void ShortcutKey_ParsesItsStorageForm()
    {
        Assert.True(ShortcutKey.TryParse("Control+Shift+K", out ShortcutKey shortcut));
        Assert.Equal(new ShortcutKey("K", ShortcutModifiers.Control | ShortcutModifiers.Shift), shortcut);
        Assert.Equal("Control+Shift+K", shortcut.ToStorageText());
        Assert.False(ShortcutKey.TryParse("Hyper+K", out _));
        Assert.False(ShortcutKey.TryParse(string.Empty, out _));
    }

    [Fact]
    public void MixSnapshots_RestoreTheMix()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        TrackViewModel track = mainViewModel.Tracks[0];
        track.VolumeDecibels = -3.0;
        mainViewModel.MixCheck.SaveSnapshotCommand.Execute("A");
        track.VolumeDecibels = -20.0;
        track.IsMuted = true;

        mainViewModel.MixCheck.RecallSnapshotCommand.Execute(mainViewModel.MixCheck.Snapshots.Single(snapshot => snapshot.Name == "A"));

        Assert.Equal(-3.0, track.VolumeDecibels, 6);
        Assert.False(track.IsMuted);
        Assert.Single(mainViewModel.Project.MixSnapshots);
        Assert.True(mainViewModel.MixCheck.Snapshots[0].IsActive);
    }

    [Fact]
    public void FirstRun_CreatesTheTemplateAndSetsTheLevel()
    {
        InMemorySettingsStore store = new(new AppSettings());
        using MainViewModel mainViewModel = CreateMainViewModel(store);
        mainViewModel.OpenFirstRunIfNeeded();
        Assert.True(mainViewModel.FirstRun.IsOpen);

        mainViewModel.FirstRun.Purpose = ProjectPurpose.Electronic;
        mainViewModel.FirstRun.Experience = ComplexityLevel.Expert;
        Assert.Equal(mainViewModel.ProjectsFolder, mainViewModel.FirstRun.WorkFolder);
        string workFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-no-presets-wizard-" + Guid.NewGuid().ToString("N"));
        mainViewModel.FirstRun.NextCommand.Execute(null);
        Assert.True(mainViewModel.FirstRun.IsWorkFolderStep);
        mainViewModel.FirstRun.WorkFolder = workFolder;
        for (int step = 1; step < 6; step++)
        {
            // Schritt Klänge: die Pakete der Sample-Bibliothek stehen zum Laden bereit (nichts wird geladen).
            if (mainViewModel.FirstRun.IsSamplesStep)
            {
                Assert.Equal(5, mainViewModel.FirstRun.SampleLibrary.Rows.Count);
            }

            mainViewModel.FirstRun.NextCommand.Execute(null);
        }

        Assert.Equal(workFolder, store.Load().ProjectsFolder);
        Assert.Equal(System.IO.Path.Combine(workFolder, "Presets", "FM"), mainViewModel.FmPresetLibrary.FolderPath);

        Assert.False(mainViewModel.FirstRun.IsOpen);
        Assert.Equal(ComplexityLevel.Expert, mainViewModel.Complexity.UniformLevel);
        Assert.Equal(124.0, mainViewModel.Project.TempoBeatsPerMinute);
        Assert.Contains(mainViewModel.Project.Tracks, track => track.InstrumentKind == InstrumentKind.Poly);
        Assert.True(store.Load().IsFirstRunCompleted);
    }

    [Fact]
    public void InstrumentCard_ChangesMacrosWithUndo()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        TrackViewModel track = mainViewModel.Tracks[0];
        InstrumentCardViewModel card = mainViewModel.Devices!.TargetFor(track)!.InstrumentCard!;
        InstrumentMacroViewModel macro = card.Macros[0];
        double positionBefore = macro.KnobPosition;

        macro.KnobPosition = positionBefore > 0.5 ? 0.1 : 0.9;
        Assert.True(macro.IsModified);
        Assert.True(card.ResetCommand.CanExecute(null));

        mainViewModel.UndoCommand.Execute(null);
        Assert.False(macro.IsModified);
        Assert.Equal(positionBefore, macro.KnobPosition, 6);
    }

    [Fact]
    public void Inspector_WarmthAddsASaturation()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new InMemorySettingsStore());
        TrackViewModel track = mainViewModel.Tracks[0];
        mainViewModel.SelectTrack(track);
        int effectCountBefore = mainViewModel.Project.Tracks[0].Effects.Count;

        mainViewModel.Inspector.WarmthAmount = 0.5;

        Assert.Equal(effectCountBefore + 1, mainViewModel.Project.Tracks[0].Effects.Count);
        Assert.Equal(0.5, mainViewModel.Inspector.WarmthAmount, 3);
        mainViewModel.Inspector.ReverbAmount = 0.4;
        Assert.Equal(0.4, track.Sends[0].Level, 6);
    }

    private static MainViewModel CreateMainViewModel(ISettingsStore settingsStore) => new(
        new AudioRecoveryTests.KeyEchoLocalization(),
        new AudioRecoveryTests.FakeThemeService(),
        new AudioRecoveryTests.FakeAudioOutputService(),
        new AudioRecoveryTests.FakeFileDialogService(),
        new AudioRecoveryTests.ImmediateDialogService(),
        new AudioRecoveryTests.FakeMidiInputService(),
        settingsStore);
}
