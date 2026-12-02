using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor des AF Mono (Etappe A5): Stufen, Bearbeiten mit Rückgängig, Pad, Modulation, eigene Klänge.</summary>
public sealed class MonoEditorTests
{
    [Fact]
    public void Editor_IsShownOnAllLevels_BeginnerSeesMacrosAndPad()
    {
        using MainViewModel main = CreateMainViewModel(null);
        InstrumentEditorViewModel window = OpenWindow(main, Track(main));

        Assert.True(window.ShowsMonoEditor);
        Assert.False(window.ShowsParameterList);
        MonoEditorViewModel editor = window.MonoEditor!;

        main.Complexity.SetAll(ComplexityLevel.Beginner);
        Assert.True(editor.IsBeginner);
        Assert.False(editor.ShowsPages);
        Assert.True(window.ShowsMonoEditor);
        Assert.Equal(["cutoff", "resonance", "bite", "length", "glide", "character"], editor.BeginnerMacros.Select(macro => macro.Identifier));
    }

    [Fact]
    public void ExpertControls_AndFilterSpecificControls_FollowLevelAndSound()
    {
        using MainViewModel main = CreateMainViewModel(null);
        MonoEditorViewModel editor = OpenWindow(main, Track(main)).MonoEditor!;
        MonoSectionViewModel filter = Section(editor, "Mono_Filter");
        MonoSectionViewModel amplitude = Section(editor, "Mono_AmplitudeEnvelope");

        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.DoesNotContain(amplitude.VisibleControls, control => control.Label == "Mono_Loop");
        Assert.DoesNotContain(filter.VisibleControls, control => control.Label == "Mono_DualMode");

        // Variante B: was nur beim MS wirkt, bleibt gesperrt an seinem Platz; Charakter und Steilheit stehen im Kopf.
        MonoChoiceViewModel character = (MonoChoiceViewModel)editor.FilterHead[0];
        character.Select((int)FilterCharacter.Ladder);
        MonoControlViewModel highPass = filter.VisibleControls.First(control => control.Label == "Mono_HighPassCutoff");
        Assert.True(highPass.IsLocked);
        Assert.False(editor.FilterHead[1].IsLocked);
        character.Select((int)FilterCharacter.Ms);
        Assert.False(highPass.IsLocked);
        Assert.True(editor.FilterHead[1].IsLocked);

        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Contains(amplitude.VisibleControls, control => control.Label == "Mono_Loop");
        Assert.Equal(10, editor.Modulation.VisibleSlots.Count);
        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.Equal(2, editor.Modulation.VisibleSlots.Count);
    }

    [Fact]
    public void Knob_StoresOwnSound_IsUndoable_AndRevertReturnsToPreset()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        InstrumentEditorViewModel window = OpenWindow(main, track);
        MonoEditorViewModel editor = window.MonoEditor!;
        MonoKnobViewModel cutoff = Knob(Section(editor, "Mono_Filter"), "Mono_Cutoff");
        string preset = track.Runtime.Definition.PresetIdentifier;

        cutoff.Position = cutoff.Scale.ToPosition(500.0);
        Assert.True(track.Runtime.Definition.InstrumentData.StartsWith(MonoSynthSerializer.Prefix, StringComparison.Ordinal));
        Assert.Equal(500.0, MonoSynthSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.FilterCutoffHz, 6);
        Assert.Equal(preset, track.Runtime.Definition.PresetIdentifier);
        Assert.True(editor.IsEdited);
        Assert.True(window.ResetCommand.CanExecute(null));

        main.UndoCommand.Execute(null);
        Assert.Equal(string.Empty, track.Runtime.Definition.InstrumentData);
        main.RedoCommand.Execute(null);
        Assert.Equal(500.0, editor.Sound.FilterCutoffHz, 6);

        editor.RevertToPresetCommand.Execute(null);
        Assert.Equal(string.Empty, track.Runtime.Definition.InstrumentData);
        Assert.False(editor.IsEdited);
    }

    [Fact]
    public void EditingAPreset_KeepsItsLevelCalibration()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        double trim = InstrumentLevelCalibration.TrimDecibels(track.Runtime.Definition);
        double presetGain = (MonoSynthPresets.FindByIdentifier(track.Runtime.Definition.PresetIdentifier) ?? MonoSynthPresets.WarmBass).CreateParameters().OutputGainDecibels;
        MonoEditorViewModel editor = OpenWindow(main, track).MonoEditor!;

        Knob(Section(editor, "Mono_Filter"), "Mono_Resonance").Position = 0.5;
        Assert.Equal(presetGain + trim, editor.Sound.OutputGainDecibels, 1);
        Assert.Equal(0.0, InstrumentLevelCalibration.TrimDecibels(track.Runtime.Definition));
    }

    [Fact]
    public void Pad_MovesCardMacros_SpringsBack_AndPlaysANote()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        MonoEditorViewModel editor = OpenWindow(main, track).MonoEditor!;
        SoundPadViewModel pad = editor.Pad;

        pad.MoveTo(0.2, 0.9);
        Assert.Equal(20.0, track.Runtime.Definition.InstrumentMacros["padX"], 6);
        Assert.Equal(90.0, track.Runtime.Definition.InstrumentMacros["padY"], 6);
        pad.NudgeZ(4);
        Assert.Equal(0.2, pad.Z, 6);

        // Ohne HOLD: Klick springt direkt zum Punkt, beim Loslassen verschwindet der Punkt, Rücklauf nach links unten.
        pad.IsHold = false;
        main.UndoCommand.Execute(null);
        Assert.Equal(PadReleaseBehavior.Hold, editor.Sound.PadReleaseBehavior);
        main.RedoCommand.Execute(null);
        Assert.False(pad.ShowsPoint);
        pad.Press(0.7, 0.3);
        Assert.Equal(0.7, pad.X, 6);
        Assert.Equal(0.3, pad.Y, 6);
        Assert.True(pad.ShowsPoint);
        Assert.Equal((0.0, 0.0), pad.Release());
        Assert.False(pad.ShowsPoint);

        // Mit HOLD bleibt der Punkt stehen.
        pad.IsHold = true;
        pad.Press(0.4, 0.6);
        Assert.Null(pad.Release());
        Assert.True(pad.ShowsPoint);
    }

    [Fact]
    public void PadAssignment_AndModulationSlot_AreStoredInTheSound()
    {
        using MainViewModel main = CreateMainViewModel(null);
        MonoEditorViewModel editor = OpenWindow(main, Track(main)).MonoEditor!;

        MonoPadAssignmentViewModel firstY = editor.Modulation.PadAssignments[3];
        Assert.Equal(PadAxis.Y, firstY.Axis);
        Assert.Equal(["X", "Y", "Z"], editor.Modulation.PadAxisGroups.Select(group => group.AxisName));
        Assert.All(editor.Modulation.PadAxisGroups, group => Assert.Equal(3, group.Assignments.Count));
        Assert.Same(firstY, editor.Modulation.PadAxisGroups[1].Assignments[0]);
        Assert.Same(editor.Modulation.PadAxisGroups, editor.Modulation.PadAxisGroups);
        firstY.Destination.Select((int)MonoModulationDestination.None);
        firstY.Amount.Position = firstY.Amount.Scale.ToPosition(0.0);
        firstY.Destination.Select((int)MonoModulationDestination.Feedback);
        Assert.Equal(1.0, editor.Sound.PadAssignments[3].Amount, 6); // neues Ziel: volle Stärke
        firstY.Destination.Select((int)MonoModulationDestination.Resonance);
        firstY.Amount.Position = firstY.Amount.Scale.ToPosition(0.6);
        Assert.Equal(MonoModulationDestination.Resonance, editor.Sound.PadAssignments[3].Destination);
        Assert.Equal(0.6, editor.Sound.PadAssignments[3].Amount, 6);
        Assert.Contains("Mono_MonoModulationDestination_Resonance", editor.Pad.YText, StringComparison.Ordinal);

        MonoSlotViewModel bus = editor.Modulation.VisibleSlots[0];
        bus.Source.Select((int)MonoModulationSource.Lfo1);
        bus.Destination.Select((int)MonoModulationDestination.Cutoff);
        bus.Via.Select((int)MonoModulationSource.ModWheel);
        bus.Amount.Position = bus.Amount.Scale.ToPosition(0.25);
        MonoModulationSlot slot = editor.Sound.ModulationSlots[0];
        Assert.Equal((MonoModulationSource.Lfo1, MonoModulationSource.ModWheel, MonoModulationDestination.Cutoff, 0.25), (slot.Source, slot.Via, slot.Destination, slot.Amount));
    }

    [Fact]
    public void MorphCorners_StoreTheSound_AndMorphChangesWhatIsHeard()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        MonoEditorViewModel editor = OpenWindow(main, track).MonoEditor!;
        MonoKnobViewModel cutoff = Knob(Section(editor, "Mono_Filter"), "Mono_Cutoff");

        cutoff.Position = cutoff.Scale.ToPosition(100.0);
        editor.Modulation.Corners[0].StoreCommand.Execute(null);
        editor.Modulation.Corners[2].StoreCommand.Execute(null);
        cutoff.Position = cutoff.Scale.ToPosition(10_000.0);
        editor.Modulation.Corners[1].StoreCommand.Execute(null);
        editor.Modulation.Corners[3].StoreCommand.Execute(null);
        Assert.All(editor.Modulation.Corners, corner => Assert.True(corner.IsSet));

        MonoChoiceViewModel mode = (MonoChoiceViewModel)editor.Modulation.Sections.Single(section => section.Title == "Mono_PadSettings")
            .AllControls.First(control => control.Label == "Mono_PadModeChoice");
        mode.Select((int)PadMode.Morph);
        Assert.True(editor.IsMorphActive);

        editor.Pad.MoveTo(0.5, 0.0);
        MonoSynthParameters heard = (MonoSynthParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        Assert.Equal(1_000.0, heard.FilterCutoffHz, 0);

        editor.Modulation.ClearCornersCommand.Execute(null);
        Assert.False(editor.IsMorphActive);
    }

    [Fact]
    public void SaveAsOwnSound_BakesInTheCardMacros_AndAppearsInTheSoundMenu()
    {
        using TemporaryFolder folder = new();
        using MainViewModel main = CreateMainViewModel(folder.Path);
        TrackViewModel track = Track(main);
        MonoEditorViewModel editor = OpenWindow(main, track).MonoEditor!;
        track.Runtime.Definition.InstrumentMacros["cutoff"] = 444.0;

        editor.Presets.SaveName = "Tiefer Bass";
        editor.Presets.SaveCategory = "Bass";
        editor.Presets.SaveCommand.Execute(null);

        UserPreset saved = main.MonoPresetLibrary.Presets.Single();
        Assert.Equal("Tiefer Bass", saved.Name);
        Assert.Equal(444.0, MonoSynthSerializer.TryDecode(saved.Data)!.FilterCutoffHz, 6);
        Assert.Equal(saved.Identifier, track.Runtime.Definition.PresetIdentifier);
        Assert.Empty(track.Runtime.Definition.InstrumentMacros);
        Assert.False(editor.IsEdited);
        Assert.False(editor.Presets.CanImportBank);
        Assert.Contains(editor.Presets.Categories, category => category.Key == "own:Bass");
        Assert.Contains(track.SoundMenu, entry => entry.Title.EndsWith("FmPresets_Own", StringComparison.Ordinal));
        Assert.Equal("Tiefer Bass", InstrumentCatalog.DescribeSound(track.Runtime.Definition, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Browser_ListsFactoryPresets_AndLoadsWithUndo()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        SoundPresetBrowserViewModel browser = OpenWindow(main, track).MonoEditor!.Presets;
        string before = track.Runtime.Definition.PresetIdentifier;
        FmPresetItemViewModel other = browser.Items.First(item => item.Identifier != before);

        other.LoadCommand.Execute(null);
        Assert.Equal(other.Identifier, track.Runtime.Definition.PresetIdentifier);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, track.Runtime.Definition.PresetIdentifier);
    }

    [Fact]
    public void KnobScale_LogarithmicAndStepped()
    {
        MonoKnobScale hertz = new(20.0, 20_000.0, true);
        Assert.Equal(0.5, hertz.ToPosition(Math.Sqrt(20.0 * 20_000.0)), 6);
        Assert.Equal(632.0, hertz.FromPosition(0.5), 0);
        MonoKnobScale octave = new(-3.0, 3.0, Step: 1.0);
        Assert.Equal(1.0, octave.FromPosition(0.62));
        Assert.True(new MonoKnobScale(-1.0, 1.0).IsBipolar);
    }

    [Fact]
    public void PadPanel_HoldRootOctaveScaleAndLabels()
    {
        using MainViewModel main = CreateMainViewModel(null);
        MonoEditorViewModel editor = OpenWindow(main, Track(main)).MonoEditor!;
        SoundPadViewModel pad = editor.Pad;

        pad.IsHold = false;
        Assert.Equal(PadReleaseBehavior.SpringToStart, editor.Sound.PadReleaseBehavior);
        pad.IsHold = true;
        Assert.Equal(PadReleaseBehavior.Hold, editor.Sound.PadReleaseBehavior);

        Assert.False(pad.PlaysNotes);
        pad.PlayMode.Select((int)PadPlayMode.Scale);
        Assert.True(pad.IsScaleMode);
        Assert.Equal(PadScales.ZoneCount(editor.Sound.PadScale), pad.ScaleZones.Count);
        Assert.True(pad.ScaleZones[0]);

        pad.Root.Select(9);
        Assert.Equal(57, editor.Sound.PadNoteNumber);
        pad.OctaveDownCommand.Execute(null);
        Assert.Equal(45, editor.Sound.PadNoteNumber);
        Assert.Equal("A2", pad.NoteText);
        pad.OctaveUpCommand.Execute(null);
        pad.OctaveUpCommand.Execute(null);
        Assert.Equal(69, editor.Sound.PadNoteNumber);

        pad.XAssignment.Destination.Select((int)MonoModulationDestination.Cutoff);
        pad.YAssignment.Destination.Select((int)MonoModulationDestination.Resonance);
        Assert.Contains("Mono_MonoModulationDestination_Resonance", pad.YLabel, StringComparison.Ordinal);
        Assert.Contains("Mono_PadAxisNotes", pad.XLabel, StringComparison.Ordinal);
        pad.PlayMode.Select((int)PadPlayMode.Off);
        Assert.Contains("Mono_MonoModulationDestination_Cutoff", pad.XLabel, StringComparison.Ordinal);
        Assert.Empty(pad.ScaleZones);
    }

    [Fact]
    public void PadScales_MapXToScaleNotesOverTwoOctaves()
    {
        Assert.Equal(11, PadScales.ZoneCount(PadScale.PentatonicMinor));
        Assert.Equal(48, PadScales.NoteAt(PadScale.PentatonicMinor, 48, 0.0));
        Assert.Equal(51, PadScales.NoteAt(PadScale.PentatonicMinor, 48, 1.5 / 11.0));
        Assert.Equal(60, PadScales.NoteAt(PadScale.PentatonicMinor, 48, 5.5 / 11.0));
        Assert.Equal(72, PadScales.NoteAt(PadScale.PentatonicMinor, 48, 1.0));
        Assert.Equal(25, PadScales.ZoneCount(PadScale.Chromatic));
        Assert.Equal(62, PadScales.NoteAt(PadScale.Major, 60, 1.5 / 15.0));
        Assert.True(PadScales.IsRootZone(PadScale.Major, 7));
        Assert.False(PadScales.IsRootZone(PadScale.Major, 8));
    }

    private static MonoSectionViewModel Section(MonoEditorViewModel editor, string titleKey) => editor.SynthSections.Single(section => section.Title == titleKey);

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string labelKey) => (MonoKnobViewModel)section.AllControls.First(control => control.Label == labelKey);

    private static InstrumentEditorViewModel OpenWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static TrackViewModel Track(MainViewModel main) => main.Tracks.First(track => track.InstrumentKind == InstrumentKind.MonoSynth);

    private static MainViewModel CreateMainViewModel(string? presetFolder)
    {
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        string empty = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        main.FmPresetLibrary.FolderPath = empty;
        main.MonoPresetLibrary.FolderPath = presetFolder ?? empty;
        return main;
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-presets-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
