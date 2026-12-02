using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

public sealed class NamingAndSectionsTests
{
    private static (MainViewModel Main, AudioRecoveryTests.ImmediateDialogService Dialogs) Create()
    {
        AudioRecoveryTests.ImmediateDialogService dialogs = new();
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogs,
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        return (main, dialogs);
    }

    [Fact]
    public void Track_RenameInlineAndColor_WithUndo()
    {
        (MainViewModel main, _) = Create();
        using (main)
        {
            TrackViewModel track = main.Tracks[0];
            string originalName = track.Name;
            string originalColor = track.Runtime.Definition.ColorToken;
            List<string> changed = [];
            track.PropertyChanged += (_, args) => changed.Add(args.PropertyName ?? string.Empty);

            track.BeginRenameCommand.Execute(null);
            Assert.True(track.IsEditingName);
            Assert.Equal(originalName, track.EditName);
            track.EditName = "  Lead Vocals ";
            track.CommitRenameCommand.Execute(null);
            Assert.False(track.IsEditingName);
            Assert.Equal("Lead Vocals", track.Name);
            Assert.Contains(nameof(TrackViewModel.Name), changed);

            track.BeginRenameCommand.Execute(null);
            track.EditName = "Ignored";
            track.CancelRenameCommand.Execute(null);
            Assert.Equal("Lead Vocals", track.Name);

            string newColor = originalColor == "track-red" ? "track-teal" : "track-red";
            main.SetTrackColor(track, newColor);
            Assert.Equal(DesignTokenKeys.BrushKeyForToken(newColor), track.ColorResourceKey);
            Assert.Contains(track.HeaderMenu, entry => entry.Title == "Track_Rename");
            Assert.Contains(track.HeaderMenu, entry => entry.Title == "Menu_Color");

            main.UndoCommand.Execute(null);
            Assert.Equal(originalColor, track.Runtime.Definition.ColorToken);
            main.UndoCommand.Execute(null);
            Assert.Equal(originalName, track.Name);
            main.RedoCommand.Execute(null);
            Assert.Equal("Lead Vocals", track.Name);
        }
    }

    [Fact]
    public void Scene_GetsAColour_ThatCanBeUndone()
    {
        (MainViewModel main, _) = Create();
        using (main)
        {
            main.ClipLauncher.SetSceneColor(1, "track-violet");
            Assert.Equal("track-violet", main.Project.Scenes[1].ColorToken);
            Assert.True(main.ClipLauncher.Scenes[1].HasColor);
            Assert.Contains(main.ClipLauncher.Scenes[1].ContextMenu, entry => entry.Title == "Menu_Color");
            main.ClipLauncher.DuplicateScene(1);
            Assert.Equal("track-violet", main.Project.Scenes[2].ColorToken);
            main.UndoCommand.Execute(null);
            main.UndoCommand.Execute(null);
            Assert.Equal(string.Empty, main.Project.Scenes[1].ColorToken);
            Assert.False(main.ClipLauncher.Scenes[1].HasColor);
        }
    }

    [Fact]
    public void Sections_InsertRenameRetypeResizeDelete_WithUndo()
    {
        (MainViewModel main, AudioRecoveryTests.ImmediateDialogService dialogs) = Create();
        using (main)
        {
            main.Project.Sections.Clear();
            int beatsPerBar = main.Project.TimeSignatureNumerator;
            IReadOnlyList<MenuEntryViewModel> emptyMenu = main.BuildSectionMenu(5.0);
            Assert.Contains(emptyMenu, entry => entry.Title == "Section_Add");

            main.AddSection("verse", 0, 8 * beatsPerBar);
            Assert.Single(main.Arrangement.Sections);
            Assert.Equal("track-blue", main.Project.Sections[0].ColorToken);
            Assert.Contains(main.BuildSectionMenu(2.0), entry => entry.Title == "Section_Delete");
            main.BuildSectionMenu(2.0).First(entry => entry.Title == "Section_Loop").Command!.Execute(null);
            Assert.True(main.IsLoopEnabled);
            Assert.Equal(0.0, main.LoopStartBeat, 6);
            Assert.Equal(8.0 * beatsPerBar, main.LoopEndBeat, 6);

            dialogs.PromptResult = "Strophe A";
            main.Arrangement.RenameSectionCommand.Execute(2.0);
            Assert.Equal("Strophe A", main.Project.Sections[0].CustomName);
            Assert.Equal("Strophe A", main.Arrangement.Sections[0].DisplayName);

            // Ein Refrain mitten hinein teilt die Strophe.
            main.AddSection("chorus", 4 * beatsPerBar, 2 * beatsPerBar);
            Assert.Equal(3, main.Project.Sections.Count);
            Assert.Equal(["verse", "chorus", "verse"], main.Project.Sections.Select(section => section.KindKey));
            Assert.Equal(4.0 * beatsPerBar, main.Project.Sections[0].LengthBeats, 6);
            Assert.Equal(6.0 * beatsPerBar, main.Project.Sections[2].StartBeat, 6);

            IReadOnlyList<MenuEntryViewModel> menu = main.BuildSectionMenu((4 * beatsPerBar) + 1);
            MenuEntryViewModel kinds = menu.Single(entry => entry.Title == "Section_Kind");
            kinds.Children.Single(entry => entry.Title == "Section_bridge").Command!.Execute(null);
            Assert.Equal("bridge", main.Project.Sections[1].KindKey);
            Assert.Equal("track-violet", main.Project.Sections[1].ColorToken);

            menu = main.BuildSectionMenu((4 * beatsPerBar) + 1);
            menu.Single(entry => entry.Title == "Section_Delete").Command!.Execute(null);
            Assert.Equal(2, main.Project.Sections.Count);
            Assert.Equal(2, main.Arrangement.Sections.Count);

            main.UndoCommand.Execute(null);
            Assert.Equal(3, main.Project.Sections.Count);
            main.UndoCommand.Execute(null);
            main.UndoCommand.Execute(null);
            main.UndoCommand.Execute(null);
            Assert.Single(main.Project.Sections);
            Assert.Equal(string.Empty, main.Project.Sections[0].CustomName);
        }
    }
}
