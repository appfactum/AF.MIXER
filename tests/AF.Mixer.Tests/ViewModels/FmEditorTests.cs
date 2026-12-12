using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>FM-Editor: eigener Klang je Spur, Rückgängig, Zurücksetzen, Algorithmus, Operator-Details, Solo.</summary>
public sealed class FmEditorTests
{
    [Fact]
    public void FmTrack_GetsTheFmEditorOnAllLevels_OtherInstrumentsTheParameterList()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        main.AddTrack(InstrumentKind.DrumMachine);
        main.OpenInstrumentEditor(Track(main, InstrumentKind.FmSynth));
        main.OpenInstrumentEditor(Track(main, InstrumentKind.DrumMachine));

        InstrumentEditorViewModel fm = main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, Track(main, InstrumentKind.FmSynth)));
        InstrumentEditorViewModel drums = main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, Track(main, InstrumentKind.DrumMachine)));
        Assert.True(fm.HasFmEditor);
        Assert.True(fm.ShowsFmEditor);
        Assert.False(fm.ShowsParameterList);
        Assert.False(fm.IsBuiltIn);
        Assert.False(drums.HasFmEditor);
        Assert.True(drums.IsBuiltIn);
        Assert.Equal(11, fm.FmEditor!.SignalPath.Modules.Count);
        Assert.Equal(8, fm.FmEditor.OperatorDisplays.Count);
        Assert.Equal(64, fm.FmEditor.AlgorithmDisplay.MatrixCells.Count);
    }

    [Fact]
    public void EditingAnOperator_StoresAnOwnPatchAndCanBeUndone()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main, InstrumentKind.FmSynth);
        string presetIdentifier = track.Runtime.Definition.PresetIdentifier;
        FmEditorViewModel editor = OpenFmEditor(main, track);
        MonoKnobViewModel level = OperatorKnob(editor, 2, "Fm_OpLevel");
        double levelBefore = level.Value;

        Set(level, levelBefore > 50 ? 20 : 80);
        Set(level, levelBefore > 50 ? 10 : 90);

        string data = track.Runtime.Definition.InstrumentData;
        Assert.True(data.StartsWith(FmPatchSerializer.Prefix, StringComparison.Ordinal));
        Assert.Equal(levelBefore > 50 ? 10 : 90, FmPatchSerializer.TryDecode(data)!.Operator(2).OutputLevel);
        Assert.Equal(presetIdentifier, track.Runtime.Definition.PresetIdentifier);
        Assert.True(editor.IsEdited);

        // Zwei schnelle Bewegungen desselben Reglers = ein Schritt.
        main.UndoCommand.Execute(null);
        Assert.Equal(levelBefore, level.Value);
        main.RedoCommand.Execute(null);
        Assert.Equal(levelBefore > 50 ? 10 : 90, level.Value);
    }

    [Fact]
    public void DraggingAnEnvelopePoint_IsOneUndoStepAndKeepsTheWindowSizeForFm()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main, InstrumentKind.FmSynth);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        Assert.Equal(InstrumentEditorWindowState.FmCompactDefaultWidth, track.Runtime.Definition.InstrumentEditor.Width);
        FmEnvelopeStageViewModel stage = editor.OperatorDisplays[0].EnvelopeStages[1];
        double rateBefore = stage.Rate;
        double levelBefore = stage.Level;

        stage.SetRateAndLevel(40, 60);
        stage.SetRateAndLevel(41, 61);
        stage.SetRateAndLevel(42, 62);

        Assert.Equal(42.0, stage.Rate);
        Assert.Equal(62.0, stage.Level);
        Assert.True(editor.OperatorDisplays[0].EnvelopeText.StartsWith("R ", StringComparison.Ordinal));
        main.UndoCommand.Execute(null);
        Assert.Equal(rateBefore, stage.Rate);
        Assert.Equal(levelBefore, stage.Level);
    }

    [Fact]
    public void HeaderReset_IsUsableAfterEditingAnFmSound()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main, InstrumentKind.FmSynth);
        main.OpenInstrumentEditor(track);
        InstrumentEditorViewModel window = main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
        Assert.False(window.ResetCommand.CanExecute(null));

        Set(OperatorKnob(window.FmEditor!, 1, "Fm_OpDetune"), 3);
        Assert.True(window.ResetCommand.CanExecute(null));

        window.ResetCommand.Execute(null);
        Assert.Equal(string.Empty, track.Runtime.Definition.InstrumentData);
        Assert.False(window.ResetCommand.CanExecute(null));
        main.UndoCommand.Execute(null);
        Assert.Equal(3.0, OperatorKnob(window.FmEditor!, 1, "Fm_OpDetune").Value);
    }

    [Fact]
    public void RevertToPreset_DropsTheOwnPatch()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main, InstrumentKind.FmSynth);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        MonoKnobViewModel detune = OperatorKnob(editor, 1, "Fm_OpDetune");
        Set(detune, 3);
        Assert.True(editor.RevertToPresetCommand.CanExecute(null));

        editor.RevertToPresetCommand.Execute(null);

        Assert.Equal(string.Empty, track.Runtime.Definition.InstrumentData);
        Assert.False(editor.IsEdited);
        Assert.Equal(0.0, detune.Value);
        main.UndoCommand.Execute(null);
        Assert.Equal(3.0, detune.Value);
    }

    [Fact]
    public void Algorithms_StepThroughTemplatesAndTheMatrixShowsTheRouting()
    {
        using MainViewModel main = CreateMainViewModel();
        FmEditorViewModel editor = OpenFmEditor(main, Track(main, InstrumentKind.FmSynth));
        FmAlgorithmDisplayViewModel algorithm = editor.AlgorithmDisplay;
        FmAlgorithm? before = FmAlgorithms.Matching(editor.Patch);
        Assert.NotNull(before);

        algorithm.NextCommand.Execute(null);
        FmAlgorithm after = FmAlgorithms.Matching(editor.Patch)!;
        Assert.Equal(FmAlgorithms.All.ToList().IndexOf(before!) + 1, FmAlgorithms.All.ToList().IndexOf(after));
        Assert.Equal(after.Name.ForCulture(editor.Culture), algorithm.Name);

        FmMatrixCellViewModel cell = algorithm.MatrixCells.Single(matrixCell => matrixCell.Modulator == 8 && matrixCell.Target == 1);
        cell.ToggleCommand.Execute(null);
        Assert.Equal(1.0, editor.Patch.ModulationDepth(8, 1));
        Assert.Equal("FmEditor_FreeRouting", algorithm.Name);
        Assert.Equal("Fm_Free", algorithm.ShortName);
        cell.Nudge(-4);
        Assert.Equal(0.8, editor.Patch.ModulationDepth(8, 1), 6);
        Assert.Contains(algorithm.DiagramEdges, edge => edge.Modulator == 8 && edge.Target == 1);
        Assert.Equal(2, algorithm.Menu.Count);

        // Klick im Diagramm wählt das Feld des Operators.
        algorithm.SelectOperatorCommand.Execute(3);
        Assert.Equal("op3", editor.SignalPath.SelectedModule?.Id);
        Assert.Contains(algorithm.DiagramNodes, node => node.Number == 3 && node.IsSelected);
    }

    [Fact]
    public void DiagramLayout_PutsCarriersAtTheBottomAndModulatorsAboveTheirTargets()
    {
        FmPatch patch = new();
        FmAlgorithms.Dx7(5).ApplyTo(patch);
        IReadOnlyList<FmDiagramNode> nodes = FmDiagramLayout.Nodes(patch, 1);
        FmDiagramNode op1 = nodes[0];
        FmDiagramNode op2 = nodes[1];
        FmDiagramNode op3 = nodes[2];

        Assert.Equal(1.0, op1.Y);
        Assert.True(op2.Y < op1.Y);
        Assert.Equal(op1.X, op2.X, 6);
        Assert.True(op3.X > op1.X);
        Assert.True(op1.IsSelected);
        Assert.All(nodes, node => Assert.InRange(node.X, 0.0, 1.0));

        FmAlgorithms.Find("fm8.stack")!.ApplyTo(patch);
        IReadOnlyList<FmDiagramNode> stack = FmDiagramLayout.Nodes(patch, 1);
        Assert.Equal(0.0, stack[7].Y, 6);
        Assert.Equal(1.0, stack[0].Y, 6);
    }

    [Fact]
    public void OperatorDetails_EditWaveformModeFrequencyAndEnvelope()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        FmEditorViewModel editor = OpenFmEditor(main, Track(main, InstrumentKind.FmSynth));
        IReadOnlyList<MonoControlViewModel> head = Module(editor, 3).HeadControls;
        Assert.Equal(["Fm_OpOn", "Fm_OpWave", "Fm_OpMode"], head.Select(control => control.LabelKey));

        Select((MonoChoiceViewModel)head[1], (int)FmWaveform.SpectralResonant);
        Set(OperatorKnob(editor, 3, "Fm_OpResonance"), 5);
        editor.Change("test.input", sound => sound.SetModulationDepth(4, 3, 1.0));
        Select((MonoChoiceViewModel)Module(editor, 3).HeadControls[2], (int)FmOperatorMode.WaveFolder);
        MonoKnobViewModel modeAmount = OperatorKnob(editor, 3, "Fm_OpModeAmount");
        Assert.Equal("FmModeAmount_WaveFolder", modeAmount.Label);
        Set(modeAmount, 0.7);
        ((MonoToggleViewModel)OperatorSection(editor, 3).AllControls.First(control => control.LabelKey == "Fm_OpFixed")).IsChecked = true;
        MonoSharedSlotViewModel ratioSlot = (MonoSharedSlotViewModel)OperatorSection(editor, 3).AllControls[1];
        Assert.Equal("Fm_OpFrequency", ratioSlot.Current.LabelKey);
        Set((MonoKnobViewModel)ratioSlot.Current, 3.0);
        editor.OperatorDisplays[2].EnvelopeStages[1].Rate = 40;
        editor.OperatorDisplays[2].EnvelopeStages[2].Level = 55;
        Set(OperatorKnob(editor, 3, "Fm_OpPan"), -0.3);

        FmOperatorSettings settings = editor.Patch.Operator(3);
        Assert.Equal(FmWaveform.SpectralResonant, settings.Waveform);
        Assert.Equal(5, settings.Resonance);
        Assert.Equal(FmOperatorMode.WaveFolder, settings.Mode);
        Assert.Equal(0.7, settings.ModeAmount, 6);
        Assert.True(settings.IsFixedFrequency);
        Assert.Equal(1000.0, settings.FixedFrequencyHz, 6);
        Assert.Equal("1.00 kHz", ((MonoKnobViewModel)ratioSlot.Current).ValueText);
        Assert.Equal(40, settings.Rates[1]);
        Assert.Equal(55, settings.Levels[2]);
        Assert.Equal("L 30", OperatorKnob(editor, 3, "Fm_OpPan").ValueText);
        Assert.Equal("C3", OperatorKnob(editor, 3, "Fm_OpBreakPoint").ValueText);
        Assert.True(editor.OperatorDisplays[2].EnvelopeSignature.StartsWith("M0,40", StringComparison.Ordinal));
    }

    [Fact]
    public void Solo_IsOnlyHeardAndNotStored()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main, InstrumentKind.FmSynth);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        string dataBefore = track.Runtime.Definition.InstrumentData;

        editor.OperatorDisplays[0].ToggleSoloCommand.Execute(null);
        Assert.True(editor.OperatorDisplays[0].IsSoloed);
        Assert.Equal(dataBefore, track.Runtime.Definition.InstrumentData);

        main.CloseInstrumentEditor(main.InstrumentEditors[0]);
        Assert.Null(editor.SoloOperator);
    }

    [Fact]
    public void ChoosingAnotherPreset_ReloadsTheEditor()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main, InstrumentKind.FmSynth);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        InstrumentEditorViewModel window = main.InstrumentEditors[0];

        string presetBefore = track.Runtime.Definition.PresetIdentifier;
        window.NextPresetCommand.Execute(null);
        for (int attempt = 0; attempt < 300 && track.Runtime.Definition.PresetIdentifier == presetBefore; attempt++)
        {
            Thread.Sleep(10);
        }

        Thread.Sleep(50);

        FmPatch expected = FmPresets.FindPatch(track.Runtime.Definition.PresetIdentifier)!.CreateParameters();
        Assert.Equal(expected.Name, editor.Patch.Name);
    }

    private static SoundModuleViewModel Module(FmEditorViewModel editor, int number) => editor.SignalPath.Modules.First(module => module.Id == "op" + number.ToString(CultureInfo.InvariantCulture));

    private static MonoSectionViewModel OperatorSection(FmEditorViewModel editor, int number) => Module(editor, number).Section;

    private static MonoKnobViewModel OperatorKnob(FmEditorViewModel editor, int number, string label)
        => (MonoKnobViewModel)OperatorSection(editor, number).AllControls
            .SelectMany(control => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : (MonoControlViewModel[])[control])
            .First(control => control.LabelKey == label);

    private static void Set(MonoKnobViewModel knob, double value) => knob.Position = knob.Scale.ToPosition(value);

    private static void Select(MonoChoiceViewModel choice, int option) => choice.Select(option);

    private static FmEditorViewModel OpenFmEditor(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).FmEditor!;
    }

    private static TrackViewModel Track(MainViewModel main, InstrumentKind kind) => main.Tracks.First(track => track.InstrumentKind == kind);

    private static MainViewModel CreateMainViewModel() => new(
        new AudioRecoveryTests.KeyEchoLocalization(),
        new AudioRecoveryTests.FakeThemeService(),
        new AudioRecoveryTests.FakeAudioOutputService(),
        new AudioRecoveryTests.FakeFileDialogService(),
        new AudioRecoveryTests.ImmediateDialogService(),
        new AudioRecoveryTests.FakeMidiInputService(),
        new InMemorySettingsStore());
}
