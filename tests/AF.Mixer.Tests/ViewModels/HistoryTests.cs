using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Projects;
using AF.Mixer.ViewModels.Settings;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Etappe 17, A1: Verlauf als Zeitleiste und Projekt-Zeitreise.</summary>
public sealed class HistoryTests
{
    private static readonly int[] OnlyFirst = [1];
    private static readonly int[] AllFive = [1, 2, 3, 4, 5];
    private static readonly string[] OlderSteps = ["Edit_Add1", "Edit_Add2", "Edit_Add3"];
    private static readonly string[] RedoOrder = ["Edit_Add10", "Edit_Add20", "Edit_Add30"];

    [Fact]
    public void UndoHistory_KeepsTimesAndJumpsAnyNumberOfStepsInOneGo()
    {
        FixedClock clock = new(new DateTimeOffset(2026, 11, 19, 14, 0, 0, TimeSpan.Zero));
        UndoHistory history = new() { Clock = clock };
        List<int> values = [];
        for (int step = 1; step <= 5; step++)
        {
            int value = step;
            values.Add(value);
            history.Record(new DelegateEdit(() => values.Remove(value), () => values.Add(value), "Edit_Step" + step));
            clock.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(new DateTime(2026, 11, 19, 14, 0, 0), history.UndoSteps[0].Time);
        Assert.Equal(new DateTime(2026, 11, 19, 14, 4, 0), history.UndoSteps[^1].Time);
        int changes = 0;
        history.HistoryChanged += (_, _) => changes++;

        Assert.Equal(4, history.JumpTo(1));
        Assert.True(values.SequenceEqual(OnlyFirst));
        Assert.Equal(1, history.UndoCount);
        Assert.Equal(4, history.RedoCount);
        Assert.Equal("Edit_Step2", history.RedoSteps[0].Edit.DescriptionKey);
        Assert.Equal(1, changes);

        Assert.Equal(4, history.JumpTo(5));
        Assert.True(values.SequenceEqual(AllFive));
        Assert.Equal(5, history.JumpTo(0));
        Assert.Empty(values);
        Assert.Equal(0, history.JumpTo(-3));
    }

    [Fact]
    public void UndoHistory_MergedStepTakesTheTimeOfTheLastChange()
    {
        FixedClock clock = new(new DateTimeOffset(2026, 11, 19, 9, 0, 0, TimeSpan.Zero));
        UndoHistory history = new() { Clock = clock };
        double value = 0;
        history.Record(new AF.Mixer.ViewModels.Devices.ValueEdit<double>(this, "fader", 0, 1, v => value = v, "Edit_Volume"));
        clock.Advance(TimeSpan.FromSeconds(30));
        history.Record(new AF.Mixer.ViewModels.Devices.ValueEdit<double>(this, "fader", 1, 2, v => value = v, "Edit_Volume"));

        HistoryStep step = Assert.Single(history.UndoSteps);
        Assert.Equal(new DateTime(2026, 11, 19, 9, 0, 30), step.Time);
        history.Undo();
        Assert.Equal(0, value);
    }

    [Fact]
    public void FreezeLiveUndo_KeepsTheLastStepsSeparateAndCollapsesOlderOnes()
    {
        UndoHistory history = new();
        int state = 0;
        for (int step = 1; step <= 5; step++)
        {
            int amount = step;
            state += amount;
            history.Record(new DelegateEdit(() => state -= amount, () => state += amount, "Edit_Add" + amount));
        }

        // 0 → 1 → 3 → 6 → 10 → 15; die letzten zwei bleiben einzeln, die drei älteren werden zu einem Schritt.
        history.FreezeLiveUndo(state, 0, () => state, (before, after, key) => new IntStateEdit(before, after, value => state = value, key), maximumSeparateSteps: 2);

        Assert.Equal(15, state);
        Assert.Equal(3, history.UndoCount);
        Assert.Equal(0, history.TrailingLiveUndoCount);
        HistoryStep collapsed = history.UndoSteps[0];
        Assert.True(collapsed.IsCollapsed);
        Assert.True(collapsed.InnerDescriptionKeys.SequenceEqual(OlderSteps));
        Assert.Equal("Edit_Add5", history.UndoSteps[2].Edit.DescriptionKey);

        history.Undo();
        Assert.Equal(10, state);
        history.Undo();
        Assert.Equal(6, state);
        history.Undo();
        Assert.Equal(0, state);
        history.JumpTo(3);
        Assert.Equal(15, state);
    }

    [Fact]
    public void FreezeLiveRedo_MeasuresTheStepsAndKeepsTheirOrder()
    {
        UndoHistory history = new();
        int state = 0;
        for (int step = 1; step <= 3; step++)
        {
            int amount = step * 10;
            state += amount;
            history.Record(new DelegateEdit(() => state -= amount, () => state += amount, "Edit_Add" + amount));
        }

        history.JumpTo(0);
        Assert.Equal(0, state);
        history.FreezeLiveRedo(state, () => state, (before, after, key) => new IntStateEdit(before, after, value => state = value, key), maximumSeparateSteps: 2);

        Assert.Equal(0, state);
        Assert.Equal(0, history.LeadingLiveRedoCount);
        Assert.True(history.RedoSteps.Select(step => step.Edit.DescriptionKey).SequenceEqual(RedoOrder));
        history.Redo();
        Assert.Equal(10, state);
        history.Redo();
        Assert.Equal(30, state);
        history.Redo();
        Assert.Equal(60, state);
    }

    [Fact]
    public void StructureChanges_AreUndoableAndEarlierStepsSurviveTheRebuild()
    {
        using MainViewModel main = CreateMain(out _);
        int tracksBefore = main.Tracks.Count;
        TrackViewModel first = main.Tracks[0];
        string originalName = first.Name;
        string originalColor = main.Project.Tracks[0].ColorToken;
        string newColor = originalColor == "track-red" ? "track-blue" : "track-red";
        main.RenameTrack(first, "Lead vocal");
        main.SetTrackColor(main.Tracks[0], newColor);

        main.AddTrack(InstrumentKind.MonoSynth);
        Assert.Equal(tracksBefore + 1, main.Tracks.Count);
        Assert.Equal("Edit_AddTrack", main.UndoHistory.NextUndoDescriptionKey);
        Assert.Equal(3, main.UndoHistory.UndoCount);

        main.UndoCommand.Execute(null);
        Assert.Equal(tracksBefore, main.Tracks.Count);
        Assert.Equal("Lead vocal", main.Tracks[0].Name);
        Assert.Equal(newColor, main.Project.Tracks[0].ColorToken);
        main.UndoCommand.Execute(null);
        Assert.Equal(originalColor, main.Project.Tracks[0].ColorToken);
        main.UndoCommand.Execute(null);
        Assert.Equal(originalName, main.Tracks[0].Name);

        main.RedoCommand.Execute(null);
        main.RedoCommand.Execute(null);
        main.RedoCommand.Execute(null);
        Assert.Equal(tracksBefore + 1, main.Tracks.Count);
        Assert.Equal("Lead vocal", main.Tracks[0].Name);
        Assert.Equal(newColor, main.Project.Tracks[0].ColorToken);
    }

    [Fact]
    public void Jump_TwentyStepsBackAndForth_GivesTheSameProject()
    {
        using MainViewModel main = CreateMain(out _);
        string start = ProjectSerializer.ToJson(main.Project);
        for (int round = 0; round < 5; round++)
        {
            main.RenameTrack(main.Tracks[0], "Name " + round);
            string currentColor = main.Project.Tracks[0].ColorToken;
            main.SetTrackColor(main.Tracks[0], TrackColorPalette.Tokens.First(token => token != currentColor));
            main.AddTrack(round % 2 == 0 ? InstrumentKind.MonoSynth : InstrumentKind.Keys);
            main.CreateGroupBus([main.Tracks[^1]]);
        }

        Assert.Equal(20, main.UndoHistory.UndoCount);
        string end = ProjectSerializer.ToJson(main.Project);
        int tracksAtEnd = main.Tracks.Count;

        main.JumpInHistory(0);
        Assert.Equal(0, main.UndoHistory.UndoCount);
        Assert.Equal(20, main.UndoHistory.RedoCount);
        Assert.Equal(start, ProjectSerializer.ToJson(main.Project));

        main.JumpInHistory(20);
        Assert.Equal(tracksAtEnd, main.Tracks.Count);
        Assert.Equal(end, ProjectSerializer.ToJson(main.Project));

        main.JumpInHistory(10);
        Assert.Equal(10, main.UndoHistory.UndoCount);
        main.History.RefreshSteps();
        Assert.Equal(21, main.History.Steps.Count);
        Assert.True(main.History.Steps[10].IsCurrent);
        Assert.True(main.History.Steps[11].IsRedoable);
        Assert.True(main.History.HasRedoHint);
    }

    [Fact]
    public void Panel_ShowsOpenedRowStepsAndJumpsOnClick()
    {
        using MainViewModel main = CreateMain(out _);
        main.IsHistoryOpen = true;
        Assert.True(main.IsHistoryPanelVisible);
        Assert.False(main.IsBrowserPanelVisible);
        Assert.True(main.History.HasNoSteps);
        Assert.True(main.History.Steps[0].IsBase);

        main.RenameTrack(main.Tracks[0], "Bass");
        main.AddTrack(InstrumentKind.MonoSynth);
        main.History.RefreshIfDirty();
        Assert.Equal(3, main.History.Steps.Count);
        Assert.Equal("Edit_AddTrack", main.History.Steps[2].Title);
        Assert.True(main.History.Steps[2].IsStateStep);
        Assert.True(main.History.Steps[2].IsCurrent);

        main.History.JumpCommand.Execute(main.History.Steps[0]);
        Assert.Equal(0, main.UndoHistory.UndoCount);
        Assert.True(main.StatusText.StartsWith("History_JumpedBack", StringComparison.Ordinal));
        main.ToggleHistoryCommand.Execute(null);
        Assert.False(main.IsHistoryPanelVisible);
    }

    [Fact]
    public void Retention_KeepsRecentPinnedHourlyAndDaily()
    {
        DateTime now = new(2026, 11, 19, 12, 0, 0);
        List<(DateTime Time, bool IsPinned)> snapshots = [];
        for (int minutes = 0; minutes < 6 * 60; minutes += 10)
        {
            snapshots.Add((now.AddMinutes(-minutes), false));
        }

        for (int days = 2; days <= 40; days++)
        {
            snapshots.Add((now.AddDays(-days), false));
            snapshots.Add((now.AddDays(-days).AddHours(-1), false));
        }

        snapshots.Add((now.AddDays(-90), true));
        HashSet<int> deleted = [.. ProjectSnapshots.SelectForDeletion(snapshots, now, keepRecent: 5)];
        List<(DateTime Time, bool IsPinned)> kept = [.. snapshots.Where((_, index) => !deleted.Contains(index))];

        // Die 5 neuesten, je Stunde einer in den letzten sechs Stunden, je Tag einer vom 2. bis 30. Tag, der markierte.
        Assert.Contains(kept, snapshot => snapshot.Time == now.AddDays(-90));
        Assert.Equal(5, kept.Count(snapshot => snapshot.Time > now.AddMinutes(-41)));
        Assert.Equal(29, kept.Count(snapshot => snapshot.Time < now.AddDays(-1.5) && !snapshot.IsPinned));
        Assert.DoesNotContain(kept, snapshot => snapshot.Time < now.AddDays(-31) && !snapshot.IsPinned);
        IEnumerable<IGrouping<int, (DateTime Time, bool IsPinned)>> hours = kept.Where(snapshot => snapshot.Time > now.AddHours(-6) && snapshot.Time <= now.AddMinutes(-50)).GroupBy(snapshot => snapshot.Time.Hour);
        Assert.All(hours, hour => Assert.Single(hour));
    }

    [Fact]
    public void SnapshotStore_NamesListsPinsAndKeepsTheOldFile()
    {
        string folder = NewTempFolder();
        try
        {
            Directory.CreateDirectory(folder);
            string projectFile = Path.Combine(folder, "Song.afmix");
            File.WriteAllText(projectFile, ProjectSerializer.ToJson(new ProjectDocument { Name = "Song" }));
            File.SetLastWriteTime(projectFile, new DateTime(2026, 11, 18, 20, 15, 0));

            // Eine Datei aus einer älteren Version: vor dem ersten Überschreiben wird sie als „Datei, wie sie war“ gesichert.
            ProjectSnapshotInfo? opened = ProjectSnapshots.KeepCurrentFile(projectFile);
            Assert.NotNull(opened);
            Assert.Equal(ProjectSnapshotKind.Opened, opened!.Kind);
            Assert.Null(ProjectSnapshots.KeepCurrentFile(projectFile));

            ProjectSnapshots.Create(projectFile, ProjectSnapshotKind.Autosave, new DateTime(2026, 11, 19, 10, 0, 5));
            ProjectSnapshots.Create(projectFile, ProjectSnapshotKind.Save, new DateTime(2026, 11, 19, 10, 30, 0));
            File.WriteAllText(Path.Combine(ProjectSnapshots.FolderFor(projectFile), "Song 2026-11-01 090000.afmix"), "{}");
            IReadOnlyList<ProjectSnapshotInfo> snapshots = ProjectSnapshots.List(projectFile);
            Assert.Equal(4, snapshots.Count);
            Assert.Equal(ProjectSnapshotKind.Save, snapshots[0].Kind);
            Assert.Equal(ProjectSnapshotKind.Autosave, snapshots[1].Kind);
            Assert.Equal("Song 2026-11-19 100005 auto.afmix", snapshots[1].FileName);
            Assert.Equal(new DateTime(2026, 11, 1, 9, 0, 0), snapshots[3].Time);

            ProjectSnapshots.SetLabel(snapshots[3], "Before the mix");
            Assert.True(ProjectSnapshots.List(projectFile)[3].IsPinned);

            // Um 11 Uhr: 10:30 bleibt (neuester), 10:00 fällt weg (dieselbe Stunde), gestern 20:15 bleibt (eigene Stunde), der markierte bleibt.
            Assert.Equal(1, ProjectSnapshots.Thin(projectFile, new DateTime(2026, 11, 19, 11, 0, 0), keepRecent: 1));
            Assert.Equal(3, ProjectSnapshots.List(projectFile).Count);
            ProjectSnapshots.SetLabel(ProjectSnapshots.List(projectFile)[2], string.Empty);
            Assert.Equal(2, ProjectSnapshots.Thin(projectFile, new DateTime(2026, 12, 30, 11, 0, 0), keepRecent: 1));
            Assert.Single(ProjectSnapshots.List(projectFile));
            ProjectSnapshotInfo first = ProjectSnapshots.Create(projectFile, ProjectSnapshotKind.Save, new DateTime(2026, 12, 30, 12, 0, 0))!;
            ProjectSnapshotInfo second = ProjectSnapshots.Create(projectFile, ProjectSnapshotKind.Save, new DateTime(2026, 12, 30, 12, 0, 0))!;
            Assert.NotEqual(first.FilePath, second.FilePath);
            Assert.Equal(ProjectSnapshotKind.Save, ProjectSnapshots.TryParseFileName(second.FileName, "Song")!.Value.Kind);
            Assert.Null(ProjectSnapshots.TryParseFileName("Other 2026-11-19 100005.afmix", "Song"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Comparison_CountsTracksClipsTempoAndMix()
    {
        ProjectDocument earlier = new() { TempoBeatsPerMinute = 118 };
        TrackDefinition drums = new() { Name = "Drums" };
        drums.Clips.Add(new MidiClipDefinition { StartBeat = 0, LengthBeats = 4, Notes = [new NoteDefinition { NoteNumber = 36, LengthBeats = 0.5 }] });
        drums.Clips.Add(new MidiClipDefinition { StartBeat = 4, LengthBeats = 4 });
        earlier.Tracks.Add(drums);
        earlier.Tracks.Add(new TrackDefinition { Name = "Bass" });
        ProjectDocument current = ProjectSerializer.FromJson(ProjectSerializer.ToJson(earlier));
        current.TempoBeatsPerMinute = 120;
        current.Tracks.RemoveAt(1);
        current.Tracks[0].Clips[1].StartBeat = 8;
        current.Tracks[0].VolumeDecibels = -3;
        current.Tracks[0].Name = "Beat";

        ProjectDifference difference = ProjectComparison.Compare(earlier, current);
        Assert.Equal(1, difference.TrackDelta);
        Assert.Equal(1, difference.ChangedClips);
        Assert.Equal(1, difference.MixChanges);
        Assert.Equal(1, difference.RenamedTracks);
        Assert.True(difference.IsTempoChanged);
        Assert.True(ProjectComparison.Compare(current, current).IsIdentical);
        PreviewLane lane = ProjectComparison.Lanes(earlier, 8)[0];
        Assert.Equal((0.5, 0.5), lane.Clips[1]);
    }

    [Fact]
    public async Task Saving_CreatesVersionsAndRestoreIsUndoable()
    {
        string folder = NewTempFolder();
        try
        {
            using MainViewModel main = CreateMain(out ImmediateDialogService dialogs);
            main.LoadProject(new ProjectDocument { Name = "Song", WorkingDirectory = folder, Tracks = [new TrackDefinition { Name = "Piano", InstrumentKind = InstrumentKind.Keys }] }, projectFilePath: null);
            Assert.Null(main.SnapshotProjectFilePath);
            await main.SaveProjectCommand.ExecuteAsync(null);
            Assert.NotNull(main.SnapshotProjectFilePath);

            main.AddTrack(InstrumentKind.MonoSynth);
            main.RenameTrack(main.Tracks[0], "Grand");
            await main.SaveProjectCommand.ExecuteAsync(null);

            main.IsHistoryOpen = true;
            main.History.SetPageCommand.Execute(HistoryPanelPage.Snapshots);
            Assert.Equal(2, main.History.Snapshots.Count);
            Assert.True(main.History.Snapshots[0].IsFirstOfDay);
            Assert.Equal("History_Today", main.History.Snapshots[0].DayHeader);

            main.History.SelectedSnapshot = main.History.Snapshots[1];
            await main.History.PreviewTask;
            Assert.NotNull(main.History.Preview);
            Assert.Equal("Snapshot_DiffPrefix", main.History.Preview!.DifferenceText);
            Assert.Equal(-1, ProjectComparison.Compare(main.History.Preview.Document, main.Project).TrackDelta);
            Assert.Single(main.History.Preview.Lanes);

            dialogs.ConfirmResult = true;
            main.History.RestoreCommand.Execute(null);
            Assert.Single(main.Tracks);
            Assert.Equal("Piano", main.Tracks[0].Name);
            Assert.Equal("Song", main.Project.Name);
            Assert.Contains(ProjectSnapshots.List(main.SnapshotProjectFilePath!), snapshot => snapshot.Kind == ProjectSnapshotKind.Restore);

            main.UndoCommand.Execute(null);
            Assert.Equal(2, main.Tracks.Count);
            Assert.Equal("Grand", main.Tracks[0].Name);

            main.History.SelectedSnapshot = main.History.Snapshots.Last();
            await main.History.PreviewTask;
            main.History.OpenCopyCommand.Execute(null);
            Assert.True(main.Project.Name.StartsWith("Snapshot_CopyName", StringComparison.Ordinal));
            Assert.Equal(folder, main.Project.WorkingDirectory);
            Assert.True(main.HasUnsavedChanges);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void Defaults_AutosaveEveryTwoMinutesAndKeepTwentyVersions()
    {
        AppSettings settings = new();
        Assert.Equal(2, settings.AutosaveIntervalMinutes);
        Assert.Equal(20, settings.BackupCount);
        using MainViewModel main = CreateMain(out _);
        Assert.False(string.IsNullOrEmpty(main.ShortcutTextFor(main.ToggleHistoryCommand)));
    }

    private static string NewTempFolder() => Path.Combine(Path.GetTempPath(), "afmixer-no-presets-history-" + Guid.NewGuid().ToString("N"));

    private static MainViewModel CreateMain(out ImmediateDialogService dialogs)
    {
        dialogs = new ImmediateDialogService();
        return new MainViewModel(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), dialogs, new FakeMidiInputService(), new InMemorySettingsStore());
    }

    private sealed class IntStateEdit(int before, int after, Action<int> apply, string descriptionKey) : IStateEdit
    {
        public string DescriptionKey { get; } = descriptionKey;

        public void Undo() => apply(before);

        public void Redo() => apply(after);
    }

    private sealed class FixedClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now += duration;
    }
}
