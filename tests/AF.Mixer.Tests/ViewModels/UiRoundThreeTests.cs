using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Launcher;
using AF.Mixer.ViewModels.Projects;

namespace AF.Mixer.Tests.ViewModels;

public sealed class UiRoundThreeTests
{
    [Fact]
    public void NewProject_OpensTheWizardAndCreatesTheProjectInItsWorkingFolder()
    {
        string root = Path.Combine(Path.GetTempPath(), "afmixer-wizard-" + Guid.NewGuid().ToString("N"));
        try
        {
            using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
            main.NewProjectCommand.Execute(null);
            Assert.True(main.StartPage.IsOpen);
            main.StartPage.CustomProjectCommand.Execute(null);
            Assert.False(main.StartPage.IsOpen);
            ProjectSettingsViewModel wizard = main.ProjectSettings;
            Assert.True(wizard.IsOpen);
            Assert.True(wizard.IsNewProject);
            Assert.True(wizard.IsFolderPartVisible);

            wizard.Name = "Mein Song";
            wizard.WorkingDirectory = Path.Combine(root, "Mein Song");
            wizard.NextCommand.Execute(null);
            Assert.True(wizard.IsMusicPartVisible);

            wizard.TempoText = "500";
            Assert.False(wizard.CanContinue);
            Assert.NotEmpty(wizard.TempoErrorText);
            wizard.TempoText = "96,5";
            wizard.SetTimeSignatureCommand.Execute(304);
            wizard.SetMinorCommand.Execute(null);
            wizard.SetKeyRootCommand.Execute(9);
            wizard.NextCommand.Execute(null);
            Assert.True(wizard.IsTemplatePartVisible);
            wizard.NextCommand.Execute(null);

            Assert.False(wizard.IsOpen);
            ProjectDocument project = main.Project;
            Assert.Equal("Mein Song", project.Name);
            Assert.Equal(96.5, project.TempoBeatsPerMinute);
            Assert.Equal(3, project.TimeSignatureNumerator);
            Assert.True(project.KeyIsMinor);
            Assert.Equal(9, project.KeyRootPitchClass);
            Assert.True(Directory.Exists(Path.Combine(project.WorkingDirectory, ProjectFolders.AudioFolderName)));
            Assert.Equal(Path.Combine(root, "Mein Song", "Mein Song" + ProjectSerializer.FileExtension), ProjectFolders.ProjectFilePath(project));
        }
        finally
        {
            // Hintergrundaufgaben (z. B. Plugin-Suche) können noch kurz in den Ordner schreiben: mehrmals versuchen.
            for (int attempt = 0; attempt < 10 && Directory.Exists(root); attempt++)
            {
                try
                {
                    Directory.Delete(root, recursive: true);
                }
                catch (IOException) when (attempt < 9)
                {
                    Thread.Sleep(100);
                }
            }
        }
    }

    [Fact]
    public void WizardFolder_FollowsTheNameUntilChosen()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        ProjectSettingsViewModel wizard = main.ProjectSettings;
        wizard.OpenForNewProject();
        wizard.Name = "Beat 7";
        Assert.True(wizard.WorkingDirectory.EndsWith("Beat 7", StringComparison.Ordinal));
        wizard.WorkingDirectory = "/tmp/eigener";
        wizard.Name = "Beat 8";
        Assert.Equal("/tmp/eigener", wizard.WorkingDirectory);
        wizard.CancelCommand.Execute(null);
        Assert.False(wizard.IsOpen);
    }

    [Fact]
    public void TempoAndKey_CanBeChangedFromTheHeaderAndUndone()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        double tempo = main.Project.TempoBeatsPerMinute;
        main.ChangeTempo(tempo + 10);
        Assert.Equal(tempo + 10, main.Project.TempoBeatsPerMinute);
        main.ChangeKey(7, isMinor: true);
        Assert.Equal(7, main.Project.KeyRootPitchClass);
        Assert.True(main.PianoRoll.KeyIsMinor);
        Assert.NotEmpty(main.KeyMenu);
        Assert.NotEmpty(main.TempoMenu);
        Assert.NotEmpty(main.TimeSignatureMenu);

        main.UndoCommand.Execute(null);
        Assert.False(main.Project.KeyIsMinor && main.Project.KeyRootPitchClass == 7);
        main.UndoCommand.Execute(null);
        Assert.Equal(tempo, main.Project.TempoBeatsPerMinute);

        main.ChangeTimeSignature(3, 4);
        Assert.Equal("3/4", main.TimeSignatureText);
        Assert.Equal(3, main.Arrangement.BeatsPerBar);
    }

    [Fact]
    public void ProjectSettings_EditTheOpenProject()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.OpenProjectSettingsCommand.Execute(null);
        ProjectSettingsViewModel settings = main.ProjectSettings;
        Assert.False(settings.IsNewProject);
        Assert.True(settings.IsFolderPartVisible && settings.IsMusicPartVisible);
        settings.TempoText = "140";
        settings.WorkingDirectory = string.Empty;
        Assert.False(settings.CanContinue);
        settings.WorkingDirectory = Path.GetTempPath();
        settings.NextCommand.Execute(null);
        Assert.Equal(140, main.Project.TempoBeatsPerMinute);
    }

    [Fact]
    public void Launcher_ScenesCanBeRenamedDuplicatedAndDeletedWithUndo()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        ClipLauncherViewModel launcher = main.ClipLauncher;
        LauncherSlotViewModel slot = launcher.Columns[0].Slots[0];
        launcher.SetSlot(slot, new MidiClipDefinition { Name = "Riff", LengthBeats = 4 }, "Edit_LauncherSetClip");

        launcher.Scenes[0].BeginRenameCommand.Execute(null);
        launcher.Scenes[0].EditName = "Strophe";
        launcher.Scenes[0].CommitRenameCommand.Execute(null);
        Assert.Equal("Strophe", launcher.Scenes[0].Name);

        launcher.DuplicateScene(0);
        Assert.Equal(5, launcher.Scenes.Count);
        Assert.True(launcher.Columns[0].Slots[1].HasClip);

        launcher.DeleteScene(0);
        Assert.Equal(4, launcher.Scenes.Count);
        Assert.True(launcher.Columns[0].Slots[0].HasClip); // die Kopie rückt nach vorn

        main.UndoCommand.Execute(null);
        Assert.Equal(5, launcher.Scenes.Count);
        Assert.Equal("Strophe", launcher.Scenes[0].Name);

        // Bis auf eine Szene löschbar; die Standardszenen kommen nicht wieder.
        while (launcher.Scenes.Count > 1)
        {
            launcher.DeleteScene(launcher.Scenes.Count - 1);
        }

        launcher.DeleteScene(0);
        Assert.Single(launcher.Scenes);
        Assert.NotEmpty(launcher.Scenes[0].ContextMenu);
    }

    [Fact]
    public void Launcher_CapturesNotesFromTheLoopRange()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks.First(item => !item.IsAudioTrack);
        TrackDefinition definition = track.Runtime.Definition;
        definition.Clips.Add(new MidiClipDefinition
        {
            StartBeat = 8,
            LengthBeats = 8,
            Notes = [new NoteDefinition { StartBeat = 1, LengthBeats = 1, NoteNumber = 60 }, new NoteDefinition { StartBeat = 6, LengthBeats = 4, NoteNumber = 64 }],
        });
        ClipLauncherViewModel launcher = main.ClipLauncher;
        LauncherSlotViewModel slot = launcher.Columns[main.Tracks.IndexOf(track)].Slots[2];
        Assert.True(launcher.CaptureRange(slot, 8, 16));
        MidiClipDefinition captured = slot.Definition!.Clip;
        Assert.Equal(8, captured.LengthBeats);
        Assert.Equal(2, captured.Notes.Count);
        Assert.Equal(1, captured.Notes[0].StartBeat);
        Assert.Equal(2, captured.Notes[1].LengthBeats); // am Bereichsende gekürzt
        Assert.False(launcher.CaptureRange(launcher.Columns[main.Tracks.IndexOf(track)].Slots[3], 100, 104));
    }

    [Fact]
    public void ParameterInfo_TogglesAndStepsSnap()
    {
        EffectParameterInfo toggle = new("bypass", new LocalizedName("On", "An"), 0, 1, 0, ParameterUnit.None, StepCount: 1);
        Assert.True(toggle.IsToggle);
        Assert.Equal(1, toggle.Clamp(0.7));
        Assert.Equal(0, toggle.Clamp(0.3));
        EffectParameterInfo stepped = new("mode", new LocalizedName("Mode", "Modus"), 0, 1, 0, ParameterUnit.None, StepCount: 4);
        Assert.False(stepped.IsToggle);
        Assert.Equal(0.5, stepped.Clamp(0.55), 6);
        EffectParameterInfo continuous = new("cut", new LocalizedName("Cut", "Cut"), 0, 1, 0, ParameterUnit.None);
        Assert.Equal(0.55, continuous.Clamp(0.55), 6);
    }

    [Fact]
    public void Tracks_HaveAHeaderMenuWithDeleteAndTheLastTrackCanBeDeleted()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks[0];
        Assert.Contains(track.HeaderMenu, entry => entry.Title == "Track_Delete");
        main.SelectTrack(track);
        Assert.True(main.DeleteSelectedTrackCommand.CanExecute(null));

        // Ein Projekt ganz ohne Spuren muss sich laden und darstellen lassen.
        main.LoadProject(new ProjectDocument(), projectFilePath: null);
        main.RefreshFromEngine();
        Assert.Empty(main.Tracks);
    }

    [Fact]
    public void TrackHeaders_AreResizablePerLevel()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Equal(MainViewModel.DefaultTrackHeaderWidthExpert, main.TrackHeaderWidth);
        Assert.False(main.IsTrackHeaderWide);
        main.TrackHeaderWidth = 340;
        Assert.True(main.IsTrackHeaderWide);
        main.TrackHeaderWidth = 5_000;
        Assert.Equal(MainViewModel.MaximumTrackHeaderWidth, main.TrackHeaderWidth);
        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.Equal(MainViewModel.DefaultTrackHeaderWidthStandard, main.TrackHeaderWidth);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Equal(MainViewModel.MaximumTrackHeaderWidth, main.TrackHeaderWidth);
    }

    [Fact]
    public void ProjectFolders_UseTheWorkingDirectory()
    {
        ProjectDocument project = new() { Name = "A:B", WorkingDirectory = "/data/song" };
        Assert.Equal(Path.Combine("/data/song", "A_B" + ProjectSerializer.FileExtension), ProjectFolders.ProjectFilePath(project));
        Assert.Equal(Path.Combine("/data/song", "Audio"), ProjectFolders.AudioFolder(project, null));
        Assert.Equal(Path.Combine("/data/song", "Export"), ProjectFolders.ExportFolder(project, null));
        Assert.Null(ProjectFolders.AudioFolder(new ProjectDocument(), null));
    }
}
