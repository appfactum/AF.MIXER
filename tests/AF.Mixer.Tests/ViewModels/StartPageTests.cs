using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Help;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Projects;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Start;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Etappe 17, A5: Startseite mit Einstieg nach Ziel, Zuletzt geöffnet und Beispielen.</summary>
public sealed class StartPageTests
{
    [Fact]
    public void Goals_EachConnectTemplateViewLearningPathAndHelpArticle()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        Assert.Equal(Enum.GetValues<StartGoal>().Length, StartGoals.All.Count);
        Assert.Equal(StartGoals.All.Count, StartGoals.All.Select(definition => definition.Goal).Distinct().Count());
        HashSet<string> paths = [.. main.Coach.PathChoices.Select(choice => choice.Identifier)];
        foreach (StartGoalDefinition definition in StartGoals.All)
        {
            Assert.Contains(definition.CoachPathId, paths);
            Assert.NotNull(HelpArticles.Find(definition.HelpArticleId));
            Assert.False(string.IsNullOrEmpty(definition.Glyph));
        }

        Assert.Equal(WorkspaceView.Mixer, StartGoals.For(StartGoal.MixMaster).View);
        Assert.Equal(ProjectPurpose.Recording, StartGoals.For(StartGoal.Record).Purpose);

        main.StartPage.Open();
        Assert.True(main.StartPage.IsOpen);
        Assert.Equal(6, main.StartPage.Goals.Count);
        Assert.Equal(StartGoal.Empty, main.StartPage.Goals[^1].Goal);
        Assert.All(main.StartPage.Goals, goal => Assert.True(goal.LearningPathText.StartsWith("Start_LearningPathFormat", StringComparison.Ordinal), goal.Title));
        Assert.NotEmpty(main.StartPage.Examples);
    }

    [Fact]
    public void Templates_MatchTheGoals()
    {
        System.Globalization.CultureInfo german = System.Globalization.CultureInfo.GetCultureInfo("de");
        ProjectDocument beat = ProjectTemplates.Create(ProjectPurpose.Beats, "Beat", german);
        Assert.Equal(InstrumentKind.Pads, beat.Tracks[0].InstrumentKind);
        Assert.Equal(90.0, beat.TempoBeatsPerMinute);

        ProjectDocument electronic = ProjectTemplates.Create(ProjectPurpose.Electronic, "Track", german);
        Assert.Equal([InstrumentKind.DrumMachine, InstrumentKind.Poly, InstrumentKind.MonoSynth, InstrumentKind.FmSynth], electronic.Tracks.Select(track => track.InstrumentKind));

        ProjectDocument recording = ProjectTemplates.Create(ProjectPurpose.Recording, "Aufnahme", german);
        Assert.Equal(["Gesang", "Gitarre"], recording.Tracks.Select(track => track.Name));
        Assert.All(recording.Tracks, track => Assert.Equal(InstrumentKind.Audio, track.InstrumentKind));
        Assert.True(recording.Tracks[0].IsRecordArmed);
        Assert.False(recording.Tracks[1].IsRecordArmed);
        Assert.Equal([0, 1], recording.Tracks.Select(track => track.AudioInputChannel));
        Assert.Equal(3, recording.Sections.Count);

        ProjectDocument mixing = ProjectTemplates.Create(ProjectPurpose.Mixing, "Mix", german);
        Assert.Empty(mixing.Tracks);
        Assert.Empty(mixing.Sections);
    }

    [Fact]
    public async Task BeatGoal_CreatesProjectInOwnFolder_OpensPadsAndLearningPath_AndIsRemembered()
    {
        string root = NewRoot();
        try
        {
            InMemorySettingsStore settings = new();
            using MainViewModel main = CreateMain(settings, new FakeFileDialogService(), new FakeAudioOutputService());
            main.SettingsPage.ProjectsFolder = root;
            main.StartPage.Open();
            main.StartPage.WithLearningPath = true;
            await main.StartPage.ChooseAsync(StartGoal.Beat);

            Assert.False(main.StartPage.IsOpen);
            Assert.Equal("Start_Goal_BeatName", main.Project.Name);
            Assert.Equal(Path.Combine(root, "Start_Goal_BeatName"), main.Project.WorkingDirectory);
            string projectFile = ProjectFolders.ProjectFilePath(main.Project);
            Assert.True(File.Exists(projectFile));
            Assert.True(Directory.Exists(Path.Combine(main.Project.WorkingDirectory, ProjectFolders.AudioFolderName)));
            Assert.Equal(WorkspaceView.Arrangement, main.ActiveView);
            Assert.True(main.SelectedTrack?.IsDrumTrack == true);
            Assert.Equal("first-song", main.Coach.ActivePath?.Identifier);

            // Gemerkt in „Zuletzt geöffnet“ (gespeicherte Einstellungen).
            RecentProjectEntry recent = Assert.Single(settings.Load().RecentProjects);
            Assert.True(RecentProjectList.SamePath(projectFile, recent.FilePath));
            Assert.Equal("Start_Goal_BeatName", recent.Name);

            // Ein zweiter Beat bekommt einen eigenen Ordner mit Nummer; ohne Lernpfad bleibt der Coach beim alten Pfad.
            main.Coach.ChoosePathCommand.Execute(null);
            main.StartPage.Open();
            main.StartPage.WithLearningPath = false;
            await main.StartPage.ChooseAsync(StartGoal.Beat);
            Assert.Equal("Start_Goal_BeatName 2", main.Project.Name);
            Assert.Null(main.Coach.ActivePath);
            Assert.Equal(2, settings.Load().RecentProjects.Count);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    /// <summary>Ziel „Leeres Projekt“: sofort ein Projekt ohne Spuren im eigenen Ordner, gespeichert und gemerkt.</summary>
    [Fact]
    public async Task EmptyProject_StartsWithoutTracks_InOwnFolder()
    {
        string root = NewRoot();
        try
        {
            InMemorySettingsStore settings = new();
            using MainViewModel main = CreateMain(settings, new FakeFileDialogService(), new FakeAudioOutputService());
            main.SettingsPage.ProjectsFolder = root;
            main.StartPage.Open();
            await main.StartPage.ChooseAsync(StartGoal.Empty);

            Assert.False(main.StartPage.IsOpen);
            Assert.Empty(main.Tracks);
            Assert.Equal("Start_Goal_EmptyName", main.Project.Name);
            Assert.Equal(120.0, main.Project.TempoBeatsPerMinute, 9);
            Assert.Empty(main.Project.Sections);
            Assert.True(File.Exists(ProjectFolders.ProjectFilePath(main.Project)));
            Assert.Equal(WorkspaceView.Arrangement, main.ActiveView);
            Assert.Single(settings.Load().RecentProjects);

            // Ein zweites leeres Projekt bekommt einen eigenen Ordner mit Nummer.
            main.StartPage.Open();
            await main.StartPage.ChooseAsync(StartGoal.Empty);
            Assert.Equal("Start_Goal_EmptyName 2", main.Project.Name);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task RecordGoal_ArmsVocals_TurnsOnClick_AndUsesOneInputWhenThereIsOnlyOne()
    {
        string root = NewRoot();
        try
        {
            using MainViewModel main = CreateMain(new InMemorySettingsStore(), new FakeFileDialogService(), new FakeAudioOutputService());
            main.SettingsPage.ProjectsFolder = root;
            await main.StartPage.ChooseAsync(StartGoal.Record);
            Assert.True(main.IsMetronomeEnabled);
            Assert.Equal(WorkspaceView.Arrangement, main.ActiveView);
            Assert.True(main.SelectedTrack?.IsRecordArmed == true);
            Assert.True(main.SelectedTrack?.IsAudioTrack == true);
            Assert.Equal([0, 1], main.Project.Tracks.Select(track => track.AudioInputChannel));
            Assert.Equal("Start_RecordReady", main.StatusText);

            using MainViewModel single = CreateMain(new InMemorySettingsStore(), new FakeFileDialogService(), new FakeAudioOutputService { InputChannelNames = ["Mic"] });
            single.SettingsPage.ProjectsFolder = root;
            await single.StartPage.ChooseAsync(StartGoal.Record);
            Assert.Equal([0, 0], single.Project.Tracks.Select(track => track.AudioInputChannel));
            Assert.Equal("Start_Goal_RecordName 2", single.Project.Name);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task MixGoal_LoadsEachFileAsAnUnwarpedAudioTrackInOneStep_AndOpensTheMixer()
    {
        string root = NewRoot();
        string stems = Path.Combine(root, "Stems");
        Directory.CreateDirectory(stems);
        try
        {
            string drums = WriteTone(Path.Combine(stems, "Drums.wav"), 2.0);
            string bass = WriteTone(Path.Combine(stems, "Bass.wav"), 3.0);
            string broken = Path.Combine(stems, "Defekt.wav");
            File.WriteAllText(broken, "keine Audiodaten");
            FakeFileDialogService files = new() { AudioFilesToOpen = [drums, bass, broken] };
            using MainViewModel main = CreateMain(new InMemorySettingsStore(), files, new FakeAudioOutputService());
            main.SettingsPage.ProjectsFolder = root;

            await main.StartPage.ChooseAsync(StartGoal.MixMaster);
            Assert.Equal(WorkspaceView.Mixer, main.ActiveView);
            Assert.Equal(["Drums", "Bass"], main.Project.Tracks.Select(track => track.Name));
            double tempo = main.Project.TempoBeatsPerMinute;
            Assert.Equal(120.0, tempo);
            foreach ((TrackDefinition track, double seconds) in main.Project.Tracks.Zip([2.0, 3.0]))
            {
                Assert.Equal(InstrumentKind.Audio, track.InstrumentKind);
                MidiClipDefinition clip = Assert.Single(track.Clips);
                Assert.Equal(0.0, clip.StartBeat);
                Assert.Equal(seconds * tempo / 60.0, clip.LengthBeats, 3);
                Assert.False(clip.Audio!.IsWarped);
            }

            Assert.Equal("Start_MixSomeFailed", main.StatusText);
            Assert.True(main.UndoHistory.CanUndo);
            main.UndoCommand.Execute(null);
            Assert.Empty(main.Project.Tracks);
            main.RedoCommand.Execute(null);
            Assert.Equal(2, main.Project.Tracks.Count);

            // Ohne Auswahl bleibt das Projekt leer und die Statuszeile erklärt den Weg.
            files.AudioFilesToOpen = [];
            await main.StartPage.ChooseAsync(StartGoal.MixMaster);
            Assert.Empty(main.Project.Tracks);
            Assert.Equal("Start_MixNoFiles", main.StatusText);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public void OldPlayground_IsGone_FromStartPageAndMenu()
    {
        // Der bisherige Spielplatz (Jam-Set im Clip-Launcher) ist entfernt; es gibt nur noch die Ansicht Spielplatz.
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        Assert.Equal<string[]>(["view.playground"], [.. main.CommandDefinitions.Where(definition => definition.Identifier.Contains("playground", StringComparison.OrdinalIgnoreCase)).Select(definition => definition.Identifier)]);
        Assert.Equal(6, StartGoals.All.Count);
        Assert.False(main.IsClipLauncherVisible);
    }

    [Fact]
    public void ProjectMenu_OffersUpToTenRecentProjects()
    {
        string root = NewRoot();
        Directory.CreateDirectory(Path.Combine(root, "A"));
        Directory.CreateDirectory(Path.Combine(root, "B"));
        try
        {
            InMemorySettingsStore settings = new();
            using MainViewModel main = CreateMain(settings, new FakeFileDialogService(), new FakeAudioOutputService());
            MenuEntryViewModel Recent()
            {
                MenuEntryViewModel projectMenu = main.MainMenu.First(entry => entry.Title == "Menu_Project");
                projectMenu.RefreshDynamicChildren();
                MenuEntryViewModel recent = projectMenu.Children.Single(entry => entry.Title == "Menu_Recent");
                recent.RefreshDynamicChildren();
                return recent;
            }

            // Leer: ein ausgegrauter Hinweis.
            MenuEntryViewModel empty = Assert.Single(Recent().Children);
            Assert.Equal("Menu_RecentEmpty", empty.Title);
            Assert.False(empty.Command!.CanExecute(null));

            string existing = Path.Combine(root, "A", "Song_1.afmix");
            File.WriteAllText(existing, "x");
            main.RememberRecentProject(Path.Combine(root, "B", "Song_1.afmix"), "Song_1");
            for (int index = 0; index < 11; index++)
            {
                main.RememberRecentProject(Path.Combine(root, $"Lied {index}.afmix"), $"Lied {index}");
            }

            main.RememberRecentProject(Path.Combine(root, "B", "Song_1.afmix"), "Song_1");
            main.RememberRecentProject(existing, "Song_1");

            List<MenuEntryViewModel> children = [.. Recent().Children];
            Assert.Equal(RecentProjectList.MaximumCount + 2, children.Count); // zehn Projekte, Trennlinie, „Liste leeren“
            Assert.Equal("_1  Song__1 – A", children[0].Title); // neuestes zuerst; gleichnamige mit Ordner; Unterstrich bleibt sichtbar
            Assert.Equal("_2  Song__1 – B", children[1].Title);
            Assert.Equal("_3  Lied 10", children[2].Title);
            Assert.Equal("1_0  Lied 3", children[9].Title);
            Assert.True(children[0].Command!.CanExecute(null));
            Assert.False(children[1].Command!.CanExecute(null)); // Datei fehlt: ausgegraut
            Assert.Equal("Menu_RecentClear", children[^1].Title);

            children[^1].Command!.Execute(null);
            Assert.Equal("Menu_RecentEmpty", Assert.Single(Recent().Children).Title);
        }
        finally
        {
            TestFiles.DeleteDirectory(root);
        }
    }

    [Fact]
    public void RecentList_KeepsTenNewestWithoutDuplicates_AndSurvivesSaving()
    {
        List<RecentProjectEntry> entries = [];
        DateTime start = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);
        for (int index = 0; index < 12; index++)
        {
            RecentProjectList.Remember(entries, Path.Combine(Path.GetTempPath(), $"Song {index}.afmix"), $"Song {index}", start.AddMinutes(index));
        }

        Assert.Equal(RecentProjectList.MaximumCount, entries.Count);
        Assert.Equal("Song 11", entries[0].Name);
        Assert.Equal("Song 2", entries[^1].Name);

        RecentProjectList.Remember(entries, Path.Combine(Path.GetTempPath(), "SONG 5.afmix"), "Song 5 neu", start.AddHours(1));
        Assert.Equal(RecentProjectList.MaximumCount, entries.Count);
        Assert.Equal("Song 5 neu", entries[0].Name);
        Assert.Single(entries.Where(entry => entry.Name.StartsWith("Song 5", StringComparison.Ordinal)));
        Assert.True(RecentProjectList.Forget(entries, Path.Combine(Path.GetTempPath(), "Song 5.afmix")));
        Assert.False(RecentProjectList.Forget(entries, Path.Combine(Path.GetTempPath(), "Song 5.afmix")));

        AppSettings settings = new() { RecentProjects = [.. entries, entries[0], new RecentProjectEntry()] };
        AppSettings loaded = AppSettings.FromJson(settings.ToJson());
        Assert.Equal(entries.Count, loaded.RecentProjects.Count);
        Assert.Equal(entries[0].LastOpenedUtc, loaded.RecentProjects[0].LastOpenedUtc);
        Assert.True(loaded.ShowStartPage);
        Assert.False(loaded.OpenLastProjectOnStart);
    }

    [Fact]
    public void RecentProjects_ShowDates_GreyOutMissingFiles_AndOfferTheNewestForContinuing()
    {
        string root = NewRoot();
        Directory.CreateDirectory(root);
        try
        {
            string existing = Path.Combine(root, "Da.afmix");
            File.WriteAllText(existing, "{}");
            string missing = Path.Combine(root, "Weg.afmix");
            DateTime now = new(2026, 11, 20, 15, 30, 0, DateTimeKind.Utc);
            InMemorySettingsStore store = new(new AppSettings
            {
                IsFirstRunCompleted = true,
                RecentProjects =
                [
                    new RecentProjectEntry { FilePath = missing, Name = "Weg", LastOpenedUtc = now.AddHours(-1) },
                    new RecentProjectEntry { FilePath = existing, Name = "Da", LastOpenedUtc = now.AddDays(-1) },
                    new RecentProjectEntry { FilePath = Path.Combine(root, "Alt.afmix"), Name = "Alt", LastOpenedUtc = now.AddDays(-9) },
                ],
            });
            using MainViewModel main = CreateMain(store, new FakeFileDialogService(), new FakeAudioOutputService());
            main.StartPage.Clock = new FixedClock(new DateTimeOffset(now));
            main.Complexity.SetAll(ComplexityLevel.Beginner);
            main.StartPage.Open();

            Assert.Equal(["Weg", "Da", "Alt"], main.StartPage.RecentProjects.Select(item => item.Name));
            RecentProjectItemViewModel gone = main.StartPage.RecentProjects[0];
            Assert.True(gone.IsMissing);
            Assert.Equal("Start_RecentMissing", gone.StateText);
            Assert.False(gone.OpenCommand.CanExecute(null));
            Assert.Equal("Start_DateToday", gone.DateText);
            Assert.Equal("Start_DateYesterday", main.StartPage.RecentProjects[1].StateText);
            Assert.Equal(now.AddDays(-9).ToString("d", System.Globalization.CultureInfo.GetCultureInfo("en")), main.StartPage.RecentProjects[2].DateText);

            // Einstieg: „Weiterarbeiten“ mit dem neuesten vorhandenen Projekt, Lernpfad vorgewählt.
            Assert.Equal("Da", main.StartPage.ContinueProject?.Name);
            Assert.True(main.StartPage.IsContinueVisible);
            Assert.True(main.StartPage.WithLearningPath);
            main.Complexity.SetAll(ComplexityLevel.Standard);
            Assert.False(main.StartPage.IsContinueVisible);

            // Entfernen und Leeren wirken auf die gespeicherte Liste.
            gone.RemoveCommand.Execute(null);
            Assert.Equal(["Da", "Alt"], store.Load().RecentProjects.Select(entry => entry.Name));
            main.StartPage.ClearRecentCommand.Execute(null);
            Assert.Empty(store.Load().RecentProjects);
            Assert.False(main.StartPage.HasRecentProjects);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task Startup_ShowsFirstRunFirst_ThenTheStartPage_OrOpensTheLastProject()
    {
        using (MainViewModel firstStart = CreateMain(new InMemorySettingsStore(new AppSettings()), new FakeFileDialogService(), new FakeAudioOutputService()))
        {
            firstStart.OpenStartupScreens();
            Assert.True(firstStart.FirstRun.IsOpen);
            Assert.False(firstStart.StartPage.IsOpen);
        }

        using (MainViewModel normal = CreateMain(new InMemorySettingsStore(), new FakeFileDialogService(), new FakeAudioOutputService()))
        {
            normal.OpenStartupScreens();
            Assert.True(normal.StartPage.IsOpen);
            Assert.False(normal.FirstRun.IsOpen);
            normal.StartPage.CloseCommand.Execute(null);
            normal.StartPage.ShowOnStartup = false;
            normal.OpenStartupScreens();
            Assert.False(normal.StartPage.IsOpen);
        }

        string root = NewRoot();
        Directory.CreateDirectory(root);
        try
        {
            string projectFile = Path.Combine(root, "Letztes" + ProjectSerializer.FileExtension);
            await ProjectSerializer.SaveAsync(new ProjectDocument { Name = "Letztes" }, projectFile);
            InMemorySettingsStore store = new(new AppSettings
            {
                IsFirstRunCompleted = true,
                OpenLastProjectOnStart = true,
                RecentProjects = [new RecentProjectEntry { FilePath = Path.Combine(root, "Fehlt.afmix"), Name = "Fehlt" }, new RecentProjectEntry { FilePath = projectFile, Name = "Letztes" }],
            });
            using MainViewModel expert = CreateMain(store, new FakeFileDialogService(), new FakeAudioOutputService());
            expert.OpenStartupScreens();
            for (int attempt = 0; attempt < 200 && expert.Project.Name != "Letztes"; attempt++)
            {
                await Task.Delay(10);
            }

            Assert.Equal("Letztes", expert.Project.Name);
            Assert.False(expert.StartPage.IsOpen);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task OpenFromStartPage_ClosesItAndRemembersTheProject_MissingEntriesDisappear()
    {
        string root = NewRoot();
        Directory.CreateDirectory(root);
        try
        {
            string projectFile = Path.Combine(root, "Offen" + ProjectSerializer.FileExtension);
            await ProjectSerializer.SaveAsync(new ProjectDocument { Name = "Offen" }, projectFile);
            InMemorySettingsStore store = new();
            FakeFileDialogService files = new() { ProjectToOpen = projectFile };
            using MainViewModel main = CreateMain(store, files, new FakeAudioOutputService());
            main.StartPage.Open();
            await main.StartPage.OpenFileCommand.ExecuteAsync(null);
            Assert.False(main.StartPage.IsOpen);
            Assert.Equal("Offen", main.Project.Name);
            Assert.Equal("Offen", Assert.Single(store.Load().RecentProjects).Name);

            TestFiles.DeleteFile(projectFile);
            Assert.False(await main.OpenRecentProjectAsync(projectFile));
            Assert.Empty(store.Load().RecentProjects);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public void ProjectMenu_HasNewCustomAndRecent()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        AppCommandDefinition definition = Assert.Single(main.CommandDefinitions.Where(candidate => candidate.Identifier == "project.newCustom"));
        Assert.Equal(ShortcutKey.ControlShift("N").ToStorageText(), Assert.Single(definition.Shortcuts).ToStorageText());
        main.NewCustomProjectCommand.Execute(null);
        Assert.True(main.ProjectSettings.IsOpen);
        Assert.True(main.ProjectSettings.IsNewProject);
        Assert.Equal("projects", HelpArticles.ForHelpKey("Help_StartPageRecent")?.Id);
    }

    private static MainViewModel CreateMain(InMemorySettingsStore settings, FakeFileDialogService files, FakeAudioOutputService audio)
        => new(new KeyEchoLocalization(), new FakeThemeService(), audio, files, new ImmediateDialogService(), new FakeMidiInputService(), settings);

    private static string NewRoot() => Path.Combine(Path.GetTempPath(), "afmixer-no-presets-start-" + Guid.NewGuid().ToString("N"));

    private static string WriteTone(string path, double seconds)
    {
        const int SampleRate = 44_100;
        float[] samples = new float[(int)(SampleRate * seconds)];
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = (float)(0.3 * Math.Sin(2 * Math.PI * 220.0 * index / SampleRate));
        }

        using WaveFileWriter writer = new(path, SampleRate, 1);
        writer.WriteInterleavedSamples(samples);
        return path;
    }

    private static void DeleteRoot(string root)
    {
        for (int attempt = 0; attempt < 10 && Directory.Exists(root); attempt++)
        {
            try
            {
                TestFiles.DeleteDirectory(root);
            }
            catch (IOException) when (attempt < 9)
            {
                Thread.Sleep(100);
            }
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }
}
