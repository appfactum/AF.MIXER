using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor der AF Organ (Etappen O4/O5): Stufen, Zugriegel, Leslie, Pad, Morph, eigene Klänge.</summary>
public sealed class OrganEditorTests
{
    [Fact]
    public void Editor_IsShownOnAllLevels_WithPagesFromStandard()
    {
        using MainViewModel main = CreateMainViewModel(null);
        InstrumentEditorViewModel window = OpenWindow(main, Track(main));
        Assert.True(window.ShowsOrganEditor);
        Assert.False(window.ShowsParameterList);
        Assert.False(window.ShowsGenericContent);
        OrganEditorViewModel editor = window.OrganEditor!;

        main.Complexity.SetAll(ComplexityLevel.Beginner);
        Assert.False(editor.ShowsPages);
        Assert.False(editor.ShowsLowerManuals);
        Assert.True(editor.ShowsPad);

        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.True(editor.ShowsSoundPage);
        Assert.True(editor.ShowsLowerManuals);
        Assert.DoesNotContain(Section(editor, "Organ_Preamp").VisibleControls, control => control.LabelKey == "Organ_Leakage");
        Assert.DoesNotContain(Section(editor, "Organ_Leslie").VisibleControls, control => control.LabelKey == "Organ_HornFast");
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Contains(Section(editor, "Organ_Preamp").VisibleControls, control => control.LabelKey == "Organ_Leakage");
        Assert.Contains(Section(editor, "Organ_Leslie").VisibleControls, control => control.LabelKey == "Organ_HornFast");
    }

    [Fact]
    public void UpperDrawbars_AreCardMacros_LowerDrawbarsAreSound_BothUndoable()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        OrganEditorViewModel editor = OpenWindow(main, track).OrganEditor!;

        editor.UpperManual.SetDrawbar(8, 6);
        Assert.Equal(6.0, track.Runtime.Definition.InstrumentMacros["drawbar9"]);
        Assert.True(editor.UpperManual.Readout.EndsWith("006", StringComparison.Ordinal));
        main.UndoCommand.Execute(null);
        Assert.False(track.Runtime.Definition.InstrumentMacros.ContainsKey("drawbar9"));

        editor.LowerManual.SetDrawbar(0, 5);
        Assert.Equal(5.0, OrganSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.LowerDrawbars[0]);
        Assert.True(editor.IsEdited);
        main.UndoCommand.Execute(null);
        Assert.Equal(string.Empty, track.Runtime.Definition.InstrumentData);
    }

    [Fact]
    public void RegistrationB_KeepsA_AndSwitchesBack()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        OrganEditorViewModel editor = OpenWindow(main, track).OrganEditor!;
        string registrationA = editor.UpperManual.Readout;
        editor.UpperManual.SetDrawbar(8, 5);
        string editedA = editor.UpperManual.Readout;

        editor.UpperManual.ToggleRegistrationCommand.Execute(null);
        Assert.True(editor.UpperManual.IsB);
        Assert.False(track.Runtime.Definition.InstrumentMacros.ContainsKey("drawbar9"));
        editor.UpperManual.SetDrawbar(0, 0);
        editor.UpperManual.ToggleRegistrationCommand.Execute(null);
        Assert.False(editor.UpperManual.IsB);
        Assert.Equal(editedA, editor.UpperManual.Readout);
        Assert.NotEqual(registrationA, editedA);
    }

    [Fact]
    public void LeslieSwitch_UsesTheCardMacro_IncludingTheBrake()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        OrganEditorViewModel editor = OpenWindow(main, track).OrganEditor!;

        editor.Leslie.FastCommand.Execute(null);
        Assert.True(editor.Leslie.IsFast);
        Assert.Equal(400.0, editor.Leslie.HornTargetRpm);
        editor.Leslie.BrakeCommand.Execute(null);
        Assert.True(editor.Leslie.IsBraked);
        Assert.Equal(RotarySpeed.Stopped, ((TonewheelOrganParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).RotarySpeed);
        editor.Leslie.OffCommand.Execute(null);
        Assert.False(((TonewheelOrganParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).IsRotarySpeakerEnabled);
    }

    [Fact]
    public void Pad_FactoryMapping_ShowsMovedDrawbars_AndChordModePlaysTriads()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        OrganEditorViewModel editor = OpenWindow(main, track).OrganEditor!;
        SoundPadViewModel pad = editor.Pad;
        Assert.Equal("X  Organ_OrganPadTarget_LeslieTempo", pad.XLabel);

        pad.NudgeZ(20);
        Assert.Equal(100.0, track.Runtime.Definition.InstrumentMacros["padZ"], 6);
        Assert.True(editor.UpperManual.Drawbars[8].IsMovedByPad);
        Assert.Equal(8.0, editor.UpperManual.Drawbars[8].EffectiveValue, 6);

        editor.Pad.PlayMode.Select((int)PadPlayMode.Chord);
        Assert.True(pad.IsChordMode);
        pad.Press(0.0, 0.0);
        Assert.Equal([60, 64, 67], pad.HeldNotes);
        pad.MoveTo(1.5 / PadScales.ZoneCount(PadScale.Major), 0.0);
        Assert.Equal([62, 65, 69], pad.HeldNotes);
        pad.Release();
        Assert.Empty(pad.HeldNotes);
    }

    [Fact]
    public void PadTargets_AndMorphCorners_AreStoredInTheSound()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        OrganEditorViewModel editor = OpenWindow(main, track).OrganEditor!;

        Assert.Equal(["X", "Y", "Z"], editor.PadAxisGroups.Select(group => group.AxisName));
        Assert.All(editor.PadAxisGroups, group => Assert.Equal(3, group.Assignments.Count));
        Assert.Same(editor.PadAssignments[4], editor.PadAxisGroups[1].Assignments[1]);
        editor.PadAssignments[1].Destination.Select((int)OrganPadTarget.SpringReverb);
        Assert.Equal(OrganPadTarget.SpringReverb, editor.Sound.PadAssignments[1].Target);
        Assert.Equal(1.0, editor.Sound.PadAssignments[1].Amount);

        editor.MorphCorners[0].StoreCommand.Execute(null);
        editor.UpperManual.SetDrawbar(8, 8);
        for (int corner = 1; corner < 4; corner++)
        {
            editor.MorphCorners[corner].StoreCommand.Execute(null);
        }

        ((MonoChoiceViewModel)editor.PadSettings.AllControls[0]).Select((int)PadMode.Morph);
        Assert.True(editor.IsMorphActive);
        Assert.True(editor.MorphCorners[3].IsSet);
        Assert.True(editor.MorphCorners[3].Description.EndsWith('8'));
        Assert.Equal(PadMode.Morph, OrganSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.PadMode);
    }

    [Fact]
    public void ModelSwitch_ShowsComboControls()
    {
        using MainViewModel main = CreateMainViewModel(null);
        OrganEditorViewModel editor = OpenWindow(main, Track(main)).OrganEditor!;
        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.False(Section(editor, "Organ_LowerManual").IsLocked);

        editor.Model.Select((int)OrganModel.Farfisa);
        Assert.True(editor.IsFarfisa);
        Assert.False(editor.ShowsLowerManuals);
        Assert.True(Section(editor, "Organ_LowerManual").IsLocked);
        Assert.Equal(4, editor.ComboControls.Count);
        editor.FarfisaTabs[0].IsChecked = true;
        Assert.True(editor.Sound.FarfisaVoices[0]);

        editor.Model.Select((int)OrganModel.Vox);
        Assert.Equal(["Organ_ComboVibrato", "Organ_ComboVibratoFast"], editor.ComboControls.Select(control => control.LabelKey));
        editor.VoxManual.SetDrawbar(5, 8);
        Assert.Equal(8.0, editor.Sound.VoxDrawbars[5]);
    }

    [Fact]
    public void SaveAsOwnSound_BakesInTheCardMacros_ButKeepsThePadAPosition()
    {
        using TemporaryFolder folder = new();
        using MainViewModel main = CreateMainViewModel(folder.Path);
        TrackViewModel track = Track(main);
        OrganEditorViewModel editor = OpenWindow(main, track).OrganEditor!;
        track.Runtime.Definition.InstrumentMacros["drawbar9"] = 7.0;
        track.Runtime.Definition.InstrumentMacros["padZ"] = 50.0;

        editor.Presets.SaveName = "Meine Jazz-Orgel";
        editor.Presets.SaveCategory = "Jazz";
        editor.Presets.SaveCommand.Execute(null);

        UserPreset saved = main.OrganPresetLibrary.Presets.Single();
        TonewheelOrganParameters sound = OrganSerializer.TryDecode(saved.Data)!;
        Assert.Equal(7.0, sound.Drawbars[8]);
        Assert.Equal(0.5, sound.PadZ, 6);
        Assert.Equal(saved.Identifier, track.Runtime.Definition.PresetIdentifier);
        Assert.Empty(track.Runtime.Definition.InstrumentMacros);
        Assert.True(File.Exists(System.IO.Path.Combine(folder.Path, saved.Identifier["user:".Length..] + ".json")) || Directory.GetFiles(folder.Path).Length == 1);
    }

    private static MonoSectionViewModel Section(OrganEditorViewModel editor, string titleKey)
        => editor.AllSections.Single(section => section.LayoutKey == titleKey);

    private static InstrumentEditorViewModel OpenWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static TrackViewModel Track(MainViewModel main) => main.Tracks.First(track => track.InstrumentKind == InstrumentKind.Organ);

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
        main.MonoPresetLibrary.FolderPath = empty;
        main.OrganPresetLibrary.FolderPath = presetFolder ?? empty;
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
