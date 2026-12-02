using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Projects;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

public sealed class WorkFolderTests
{
    private static string NewTempFolder() => Path.Combine(Path.GetTempPath(), "afmixer-no-presets-workfolder-" + Guid.NewGuid().ToString("N"));

    private static void WriteProject(string folder, string oldRoot)
    {
        Directory.CreateDirectory(Path.Combine(folder, "Audio"));
        File.WriteAllText(Path.Combine(folder, "Audio", "take.wav"), "wav");
        ProjectDocument project = new() { Name = "Song", WorkingDirectory = folder };
        TrackDefinition track = new() { Name = "Gesang", InstrumentKind = InstrumentKind.Audio, SoundFilePath = Path.Combine(oldRoot, "Samples", "kit.sf2") };
        track.Clips.Add(new MidiClipDefinition
        {
            LengthBeats = 4,
            Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { Name = "Take 1", FilePath = Path.Combine(folder, "Audio", "take.wav") }] },
        });
        project.Tracks.Add(track);
        File.WriteAllText(Path.Combine(folder, "Song" + ProjectSerializer.FileExtension), ProjectSerializer.ToJson(project));
    }

    [Fact]
    public void Move_TakesEverythingAlong_MergesFolders_RenamesClashes_AndRewritesProjectPaths()
    {
        string oldRoot = NewTempFolder();
        string newRoot = NewTempFolder();
        try
        {
            WriteProject(Path.Combine(oldRoot, "Song"), oldRoot);
            Directory.CreateDirectory(Path.Combine(oldRoot, "Presets", "FM"));
            File.WriteAllText(Path.Combine(oldRoot, "Presets", "FM", "Glocke.afpreset"), "alt");
            Directory.CreateDirectory(Path.Combine(newRoot, "Presets", "FM"));
            File.WriteAllText(Path.Combine(newRoot, "Presets", "FM", "Glocke.afpreset"), "schon da");

            Assert.True(WorkFolderMover.IsNested(oldRoot, Path.Combine(oldRoot, "Unter")));
            Assert.Throws<ArgumentException>(() => WorkFolderMover.Move(oldRoot, Path.Combine(oldRoot, "Unter")));

            WorkFolderMoveResult result = WorkFolderMover.Move(oldRoot, newRoot);

            Assert.Empty(result.FailedPaths);
            Assert.Equal(1, result.RenamedFileCount);
            Assert.Equal(1, result.UpdatedProjectCount);
            Assert.False(Directory.Exists(oldRoot));
            Assert.Equal("schon da", File.ReadAllText(Path.Combine(newRoot, "Presets", "FM", "Glocke.afpreset")));
            Assert.Equal("alt", File.ReadAllText(Path.Combine(newRoot, "Presets", "FM", "Glocke (2).afpreset")));

            ProjectDocument moved = ProjectSerializer.FromJson(File.ReadAllText(Path.Combine(newRoot, "Song", "Song" + ProjectSerializer.FileExtension)));
            Assert.Equal(Path.Combine(newRoot, "Song"), moved.WorkingDirectory);
            Assert.Equal(Path.Combine(newRoot, "Song", "Audio", "take.wav"), moved.Tracks[0].Clips[0].Audio!.Takes[0].FilePath);
            Assert.Equal(Path.Combine(newRoot, "Samples", "kit.sf2"), moved.Tracks[0].SoundFilePath);
            Assert.True(File.Exists(moved.Tracks[0].Clips[0].Audio!.Takes[0].FilePath));
            Assert.Equal("/elsewhere/x.wav", WorkFolderMover.Remap("/elsewhere/x.wav", oldRoot, newRoot));
            Assert.Equal("Audio/x.wav", WorkFolderMover.Remap("Audio/x.wav", oldRoot, newRoot));
        }
        finally
        {
            foreach (string folder in new[] { oldRoot, newRoot }.Where(Directory.Exists))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ChangeWorkFolder_AsksMovesContent_UpdatesOpenProjectAndPresets()
    {
        string oldRoot = NewTempFolder();
        string newRoot = NewTempFolder();
        AudioRecoveryTests.ImmediateDialogService dialogs = new();
        InMemorySettingsStore store = new(new AppSettings { IsFirstRunCompleted = true, ProjectsFolder = oldRoot });
        using MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogs,
            new AudioRecoveryTests.FakeMidiInputService(),
            store);
        try
        {
            Assert.Equal(Path.Combine(oldRoot, "Presets", "FM"), main.FmPresetLibrary.FolderPath);
            string songFolder = Path.Combine(oldRoot, "Song");
            WriteProject(songFolder, oldRoot);
            string projectFile = Path.Combine(songFolder, "Song" + ProjectSerializer.FileExtension);
            main.LoadProject(ProjectSerializer.FromJson(File.ReadAllText(projectFile)), projectFile);

            dialogs.ConfirmResult = false;
            Assert.False(await main.ChangeWorkFolderAsync(newRoot));
            Assert.Equal(oldRoot, main.ProjectsFolder);
            Assert.True(File.Exists(projectFile));

            dialogs.ConfirmResult = true;
            Assert.True(await main.ChangeWorkFolderAsync(newRoot));
            Assert.Equal(WorkFolderMover.Normalize(newRoot), store.Load().ProjectsFolder);
            Assert.Equal(Path.Combine(WorkFolderMover.Normalize(newRoot), "Presets", "FM"), main.FmPresetLibrary.FolderPath);
            Assert.Equal(Path.Combine(WorkFolderMover.Normalize(newRoot), "Song"), main.Project.WorkingDirectory);
            Assert.Equal(Path.Combine(WorkFolderMover.Normalize(newRoot), "Song", "Song" + ProjectSerializer.FileExtension), main.ProjectFilePath);
            Assert.True(File.Exists(main.ProjectFilePath));
            Assert.False(Directory.Exists(oldRoot));
            Assert.False(main.IsMovingWorkFolder);
        }
        finally
        {
            foreach (string folder in new[] { oldRoot, newRoot }.Where(Directory.Exists))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void OpeningAMovedProject_AdoptsItsActualFolder()
    {
        string root = NewTempFolder();
        try
        {
            string original = Path.Combine(root, "Alt", "Song");
            WriteProject(original, root);
            string movedFolder = Path.Combine(root, "Neu", "Song");
            Directory.CreateDirectory(Path.Combine(root, "Neu"));
            Directory.Move(original, movedFolder);
            string projectFile = Path.Combine(movedFolder, "Song" + ProjectSerializer.FileExtension);
            using MainViewModel main = new(
                new AudioRecoveryTests.KeyEchoLocalization(),
                new AudioRecoveryTests.FakeThemeService(),
                new AudioRecoveryTests.FakeAudioOutputService(),
                new AudioRecoveryTests.FakeFileDialogService(),
                new AudioRecoveryTests.ImmediateDialogService(),
                new AudioRecoveryTests.FakeMidiInputService(),
                new InMemorySettingsStore());
            main.LoadProject(ProjectSerializer.FromJson(File.ReadAllText(projectFile)), projectFile);
            Assert.Equal(movedFolder, main.Project.WorkingDirectory);
            Assert.Equal(Path.Combine(movedFolder, "Audio", "take.wav"), main.Project.Tracks[0].Clips[0].Audio!.Takes[0].FilePath);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
