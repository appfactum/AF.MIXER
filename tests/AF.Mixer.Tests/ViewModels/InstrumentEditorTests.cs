using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

public sealed class InstrumentEditorTests
{
    [Fact]
    public void OpenInstrumentEditor_OpensOneWindowPerTrackAndRemembersIt()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = FirstTrackOf(main, InstrumentKind.FmSynth);
        InstrumentEditorViewModel? activated = null;
        main.InstrumentEditorActivationRequested += (_, editor) => activated = editor;

        main.OpenInstrumentEditor(track);
        main.OpenInstrumentEditor(track);

        InstrumentEditorViewModel editor = Assert.Single(main.InstrumentEditors);
        Assert.Same(track, editor.Track);
        Assert.True(ReferenceEquals(editor, activated));
        Assert.True(track.Runtime.Definition.InstrumentEditor.IsOpen);
        Assert.Contains(" – ", editor.Title, StringComparison.Ordinal);

        main.CloseInstrumentEditor(editor);
        Assert.Empty(main.InstrumentEditors);
        Assert.False(track.Runtime.Definition.InstrumentEditor.IsOpen);
    }

    [Fact]
    public void OpenWindowCommand_OnTheCardAndTheShortcutOpenTheWindow()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel organ = FirstTrackOf(main, InstrumentKind.Organ);
        InstrumentCardViewModel card = main.Devices!.TargetFor(organ)!.InstrumentCard!;

        Assert.NotNull(card.OpenWindowCommand);
        card.OpenWindowCommand!.Execute(null);
        Assert.Same(organ, Assert.Single(main.InstrumentEditors).Track);

        TrackViewModel bass = FirstTrackOf(main, InstrumentKind.FmSynth);
        main.SelectTrack(bass);
        Assert.True(main.OpenInstrumentEditorCommand.CanExecute(null));
        main.OpenInstrumentEditorCommand.Execute(null);
        Assert.Equal(2, main.InstrumentEditors.Count);

        KeyboardShortcutBinding binding = Assert.Single(main.KeyboardShortcuts.Where(shortcut => ReferenceEquals(shortcut.Command, main.OpenInstrumentEditorCommand)));
        Assert.Equal(ShortcutKey.ControlShift("E"), binding.Shortcut);
    }

    [Fact]
    public void RebuildingTheProject_ReopensTheWindowsThatWereOpen()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = FirstTrackOf(main, InstrumentKind.Organ);
        Guid trackIdentifier = track.Runtime.Definition.Identifier;
        main.OpenInstrumentEditor(track);
        main.InstrumentEditors[0].RememberBounds(120, 80, 300, 200);

        main.LoadProject(main.Project, null);

        InstrumentEditorViewModel reopened = Assert.Single(main.InstrumentEditors);
        Assert.Equal(trackIdentifier, reopened.TrackIdentifier);
        Assert.False(ReferenceEquals(track, reopened.Track));
        Assert.Equal(120, reopened.WindowState.Left);
        Assert.Equal(InstrumentEditorWindowState.MinimumWidth, reopened.WindowState.Width);
        Assert.Equal(InstrumentEditorWindowState.MinimumHeight, reopened.WindowState.Height);
    }

    [Fact]
    public void WindowState_IsSavedWithTheProject()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackDefinition definition = FirstTrackOf(main, InstrumentKind.Organ).Runtime.Definition;
        definition.InstrumentEditor.IsOpen = true;
        definition.InstrumentEditor.Remember(40, 50, 900, 600);
        definition.InstrumentEditor.PluginEditorPlacement = PluginEditorPlacement.Separate;

        ProjectDocument loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(main.Project));
        InstrumentEditorWindowState state = loaded.Tracks.First(track => track.Identifier == definition.Identifier).InstrumentEditor;

        Assert.True(state.IsOpen);
        Assert.Equal(40, state.Left);
        Assert.Equal(50, state.Top);
        Assert.Equal(900, state.Width);
        Assert.Equal(PluginEditorPlacement.Separate, state.PluginEditorPlacement);
        Assert.Null(new InstrumentEditorWindowState().Left);
    }

    [Fact]
    public async Task NextPreset_StepsThroughTheFactoryPresetsAndWraps()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = FirstTrackOf(main, InstrumentKind.Organ);
        main.OpenInstrumentEditor(track);
        InstrumentEditorViewModel editor = main.InstrumentEditors[0];
        IReadOnlyList<InstrumentPresetInfo> presets = InstrumentCatalog.PresetsFor(InstrumentKind.Organ);
        Assert.True(editor.HasPresets);
        int startIndex = presets.ToList().FindIndex(preset => preset.Identifier == track.Runtime.Definition.PresetIdentifier);
        Assert.True(startIndex >= 0);
        Assert.NotEmpty(editor.PresetPositionText);

        editor.NextPresetCommand.Execute(null);
        await WaitUntilAsync(() => track.Runtime.Definition.PresetIdentifier != presets[startIndex].Identifier);
        Assert.Equal(presets[(startIndex + 1) % presets.Count].Identifier, track.Runtime.Definition.PresetIdentifier);

        editor.PreviousPresetCommand.Execute(null);
        editor.PreviousPresetCommand.Execute(null);
        string expected = presets[((startIndex - 1) % presets.Count + presets.Count) % presets.Count].Identifier;
        await WaitUntilAsync(() => track.Runtime.Definition.PresetIdentifier == expected);
        Assert.Equal(expected, track.Runtime.Definition.PresetIdentifier);
    }

    [Fact]
    public void CompareWithPreset_KeepsTheChangesAndEndsOnTheNextEdit()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = FirstTrackOf(main, InstrumentKind.FmSynth);
        InstrumentCardViewModel card = main.Devices!.TargetFor(track)!.InstrumentCard!;
        Assert.False(card.CanCompareWithPreset);
        card.IsComparingWithPreset = true;
        Assert.False(card.IsComparingWithPreset);

        InstrumentMacroViewModel macro = card.AllKnobMacros.First();
        macro.KnobPosition = macro.KnobPosition > 0.5 ? 0.1 : 0.9;
        Assert.True(card.CanCompareWithPreset);
        card.IsComparingWithPreset = true;
        Assert.True(card.IsComparingWithPreset);
        Assert.True(macro.IsModified);

        macro.KnobPosition = 0.5;
        Assert.False(card.IsComparingWithPreset);

        card.IsComparingWithPreset = true;
        main.UndoCommand.Execute(null);
        Assert.False(card.IsComparingWithPreset);
    }

    [Fact]
    public void ChoiceMacros_OfferTheirOptionsAsButtons()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel organ = FirstTrackOf(main, InstrumentKind.Organ);
        InstrumentCardViewModel card = main.Devices!.TargetFor(organ)!.InstrumentCard!;
        Assert.True(card.HasChoiceMacros);
        Assert.DoesNotContain(card.AllKnobMacros, macro => macro.IsChoice);
        InstrumentMacroViewModel rotary = card.ChoiceMacros.First(macro => macro.Identifier == "rotary");

        IReadOnlyList<InstrumentChoiceOptionViewModel> options = rotary.ChoiceOptions;
        Assert.Equal(4, options.Count);
        Assert.Single(options.Where(option => option.IsSelected));

        options[2].SelectCommand.Execute(null);
        Assert.Equal(2.0, rotary.Value);
        Assert.True(rotary.ChoiceOptions[2].IsSelected);
        main.UndoCommand.Execute(null);
        Assert.NotEqual(2.0, rotary.Value);
    }

    [Fact]
    public void ActivatingTheWindow_SelectsItsTrack()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel organ = FirstTrackOf(main, InstrumentKind.Organ);
        main.SelectTrack(main.Tracks[0]);
        main.OpenInstrumentEditor(organ);

        main.OnInstrumentEditorActivated(main.InstrumentEditors[0]);

        Assert.True(ReferenceEquals(organ, main.SelectedTrack));
    }

    [Fact]
    public void TrackHeaderMenu_OffersTheInstrumentWindow()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel organ = FirstTrackOf(main, InstrumentKind.Organ);
        Assert.Contains(organ.HeaderMenu, entry => entry.Title == "Menu_InstrumentEditor");
    }

    [Fact]
    public void FmSoundMenu_GroupsPresetsByBank()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = FirstTrackOf(main, InstrumentKind.FmSynth);
        List<string> titles = [.. track.SoundMenu.Select(entry => entry.Title)];

        Assert.Contains(titles, title => title.EndsWith(FmPresetCategories.Keys, StringComparison.Ordinal));
        Assert.Contains(titles, title => title.EndsWith(FmPresetCategories.Expressive, StringComparison.Ordinal));
        MenuEntryViewModel rom = track.SoundMenu.First(entry => entry.Title.EndsWith("Sound_Dx7RomBanks", StringComparison.Ordinal));
        Assert.Equal(8, rom.Children.Count);
        Assert.Equal("ROM 1A", rom.Children[0].Title.TrimStart('●', ' '));
        Assert.Equal("ROM 4B", rom.Children[^1].Title.TrimStart('●', ' '));
        Assert.True(track.SoundMenu.Count < 20);
    }

    [Fact]
    public void WindowState_RememberIgnoresInvalidValues()
    {
        InstrumentEditorWindowState state = new();
        state.Remember(double.NaN, 10, 2_000, 1_000);
        Assert.Null(state.Left);
        Assert.Equal(2_000, state.Width);
        state.Remember(10.4, 20.6, double.PositiveInfinity, 400);
        Assert.Equal(10, state.Left);
        Assert.Equal(21, state.Top);
        Assert.Equal(2_000, state.Width);
    }

    private static TrackViewModel FirstTrackOf(MainViewModel main, InstrumentKind kind) => main.Tracks.First(track => track.InstrumentKind == kind);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 200 && !condition(); attempt++)
        {
            await Task.Delay(10);
        }
    }

    private static MainViewModel CreateMainViewModel() => new(
        new AudioRecoveryTests.KeyEchoLocalization(),
        new AudioRecoveryTests.FakeThemeService(),
        new AudioRecoveryTests.FakeAudioOutputService(),
        new AudioRecoveryTests.FakeFileDialogService(),
        new AudioRecoveryTests.ImmediateDialogService(),
        new AudioRecoveryTests.FakeMidiInputService(),
        new InMemorySettingsStore());
}
