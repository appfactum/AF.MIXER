using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor von AF.Rack: Module, Kabel, Regler, Rückgängig, Browser, Reihen und Pegelabgleich.</summary>
public sealed class RackEditorTests
{
    [Fact]
    public void Window_ShowsTheRackEditor_WithTheBasicPatch()
    {
        using MainViewModel main = createMainViewModel();
        InstrumentEditorViewModel window = openWindow(main, rackTrack(main));

        Assert.True(window.ShowsRackEditor);
        Assert.False(window.ShowsParameterList);
        RackEditorViewModel editor = window.RackEditor!;
        Assert.Contains(editor.Patch.Modules, module => module.Type == "vco");
        Assert.Equal(5, editor.Patch.Cables.Count);
        Assert.True(editor.IsRackPage);
        Assert.Contains(editor.BrowserGroups, group => group.Items.Any(item => item.Type == "sequencer"));
        Assert.DoesNotContain(editor.BrowserGroups.SelectMany(group => group.Items), item => item.Descriptor.IsFixed);
    }

    [Fact]
    public void FactoryTrim_MovesIntoThePatch_WhenEditing_SoTheLevelStays()
    {
        using MainViewModel main = createMainViewModel();
        TrackViewModel track = rackTrack(main);
        RackEditorViewModel editor = openWindow(main, track).RackEditor!;
        double trim = AF.Mixer.Engine.Playback.InstrumentLevelCalibration.TrimDecibels(track.Runtime.Definition);
        Assert.NotEqual(0.0, trim);

        int filter = editor.Patch.Modules.First(module => module.Type == "ladder").Id;
        editor.SetParameter(filter, "cutoff", 2_000.0);

        Assert.Equal(trim, editor.Patch.OutputTrimDecibels, 6);
        Assert.Equal(0.0, AF.Mixer.Engine.Playback.InstrumentLevelCalibration.TrimDecibels(track.Runtime.Definition));
        Assert.Equal(2_000.0, RackSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.FindModule(filter)!.Parameters["cutoff"]);
    }

    [Fact]
    public void ModulesAndCables_AreEditable_AndUndoable()
    {
        using MainViewModel main = createMainViewModel();
        RackEditorViewModel editor = openWindow(main, rackTrack(main)).RackEditor!;
        int modulesBefore = editor.Patch.Modules.Count;

        int? lfo = editor.AddModuleAtFreeSpot("lfo");
        Assert.NotNull(lfo);
        int vco = editor.Patch.Modules.First(module => module.Type == "vco").Id;
        Assert.True(editor.Connect(lfo!.Value, "sine", vco, "pulseWidth"));
        Assert.Equal("sine", editor.CableAt(vco, "pulseWidth")!.FromPort);

        // Ein zweites Kabel auf denselben Eingang ersetzt das erste.
        Assert.True(editor.Connect(lfo.Value, "pulse", vco, "pulseWidth"));
        Assert.Single(editor.Patch.Cables, cable => cable.ToModule == vco && cable.ToPort == "pulseWidth");
        editor.SetCableColor(vco, "pulseWidth", 4);
        Assert.Equal(4, editor.CableAt(vco, "pulseWidth")!.Color);

        editor.RemoveModule(lfo.Value);
        Assert.Equal(modulesBefore, editor.Patch.Modules.Count);
        Assert.Null(editor.CableAt(vco, "pulseWidth"));

        main.UndoHistory.Undo();
        Assert.Equal(modulesBefore + 1, editor.Patch.Modules.Count);
        Assert.NotNull(editor.CableAt(vco, "pulseWidth"));
    }

    [Fact]
    public void FixedModules_CannotBeRemovedOrAddedTwice_MacroOnlyOnce()
    {
        using MainViewModel main = createMainViewModel();
        RackEditorViewModel editor = openWindow(main, rackTrack(main)).RackEditor!;
        int midi = editor.Patch.Modules.First(module => module.Type == RackModuleCatalog.MidiType).Id;

        editor.RemoveModule(midi);
        Assert.NotNull(editor.Patch.FindModule(midi));
        Assert.Null(editor.AddModuleAtFreeSpot(RackModuleCatalog.OutputType));
        Assert.NotNull(editor.AddModuleAtFreeSpot(RackModuleCatalog.MacroType));
        Assert.Null(editor.AddModuleAtFreeSpot(RackModuleCatalog.MacroType));
    }

    [Fact]
    public void Placing_IntoAnOccupiedSpot_ShiftsTheNeighbours()
    {
        RackPatch patch = RackFactoryPatches.CreateBasicPatch();
        RackModuleState vca = patch.Modules.First(module => module.Type == "vca");
        int vcaPosition = vca.Position;
        RackModuleState newModule = RackModuleCatalog.Find("noise")!.CreateState(patch.NextModuleId(), 0, 0);
        patch.Modules.Add(newModule);

        Assert.True(RackEditorViewModel.TryPlace(patch, newModule, 0, vcaPosition, RackPatch.DefaultRowWidthHp));

        Assert.Equal(vcaPosition, newModule.Position);
        Assert.Equal(vcaPosition + 4, vca.Position);
        foreach (RackModuleState module in patch.Modules)
        {
            Assert.True(RackLayout.IsFree(patch, module.Row, module.Position, RackModuleCatalog.Find(module.Type)!.WidthHp, module.Id), module.Type);
        }

        // Kein Platz: die Reihe ist voll – nichts verschiebt sich.
        RackModuleState huge = RackModuleCatalog.Find("sequencer")!.CreateState(patch.NextModuleId(), 0, 0);
        patch.Modules.Add(huge);
        for (int index = 0; index < 2; index++)
        {
            RackModuleState filler = RackModuleCatalog.Find("sequencer")!.CreateState(patch.NextModuleId(), 1, 0);
            patch.Modules.Add(filler);
            Assert.True(RackEditorViewModel.TryPlace(patch, filler, 0, 70, RackPatch.DefaultRowWidthHp));
        }

        huge.Row = 1;

        int[] before = [.. patch.Modules.Select(module => module.Position)];
        Assert.False(RackEditorViewModel.TryPlace(patch, huge, 0, 0, RackPatch.DefaultRowWidthHp));
        Assert.Equal(before, patch.Modules.Select(module => module.Position));
    }

    [Fact]
    public void Rack_HasThreeRows_AndPlacesNewModulesInsideTheVisibleWidth()
    {
        using MainViewModel main = createMainViewModel();
        RackEditorViewModel editor = openWindow(main, rackTrack(main)).RackEditor!;
        Assert.Equal(RackPatch.RowCount, editor.Patch.Rows);

        // Schmales Fenster: 40 HP sichtbar – neue Module landen in den Reihen darunter, nie rechts außerhalb.
        editor.AvailableWidthHp = 40;
        Assert.Equal(editor.Patch.Modules.Max(module => module.Position + RackModuleCatalog.Find(module.Type)!.WidthHp), editor.RowWidthHp);
        int? lfo = editor.AddModuleAtFreeSpot("lfo");
        Assert.NotNull(lfo);
        RackModuleState placed = editor.Patch.FindModule(lfo!.Value)!;
        Assert.True(placed.Row > 0 && placed.Position + 8 <= 40, $"row {placed.Row}, position {placed.Position}");

        // Alte Patches mit vier Reihen: Module der vierten Reihe rücken an freie Stellen.
        RackPatch old = RackFactoryPatches.CreateBasicPatch();
        old.Modules.Add(RackModuleCatalog.Find("noise")!.CreateState(old.NextModuleId(), 3, 0));
        old.Rows = 4;
        old.Normalize();
        Assert.Equal(3, old.Rows);
        Assert.All(old.Modules, module => Assert.InRange(module.Row, 0, 2));
    }

    [Fact]
    public void Notes_AreSavedTogetherWithTheName_OnTheSoundsPage()
    {
        using MainViewModel main = createMainViewModel();
        RackEditorViewModel editor = openWindow(main, rackTrack(main)).RackEditor!;
        Assert.True(editor.Presets.HasNotes);
        Assert.Equal(editor.Notes, editor.Presets.SaveNotes);
        editor.Presets.SaveName = "Mein Rack";
        editor.Presets.SaveNotes = "Mit dem Modulationsrad spielen.";
        editor.Presets.SaveCommand.Execute(null);

        Assert.Equal("Mit dem Modulationsrad spielen.", editor.Notes);
        Assert.True(editor.HasNotes);
        Assert.Equal("Mein Rack", editor.Patch.Name);
    }

    [Fact]
    public void MacroModule_FollowsTheCardMacros_AndTheRackKnobWins()
    {
        using MainViewModel main = createMainViewModel();
        TrackViewModel track = rackTrack(main);
        RackEditorViewModel editor = openWindow(main, track).RackEditor!;
        int macro = editor.AddModuleAtFreeSpot(RackModuleCatalog.MacroType)!.Value;
        RackModuleState state = editor.Patch.FindModule(macro)!;
        RackParameterDescriptor m1 = RackModuleCatalog.Find(RackModuleCatalog.MacroType)!.Parameters[0];

        track.Runtime.Definition.InstrumentMacros["macro1"] = 80.0;
        Assert.Equal(0.8, editor.ParameterValue(state, m1), 6);

        editor.SetParameter(macro, "m1", 0.25);
        Assert.False(track.Runtime.Definition.InstrumentMacros.ContainsKey("macro1"));
        Assert.Equal(0.25, editor.ParameterValue(editor.Patch.FindModule(macro)!, m1), 6);
    }

    [Fact]
    public void MatrixRows_CanBeSelectedCopiedPastedAndCleared_EachInOneUndoStep()
    {
        using MainViewModel main = createMainViewModel();
        RackEditorViewModel editor = openWindow(main, rackTrack(main)).RackEditor!;
        int matrix = editor.AddModuleAtFreeSpot("matrixSequencer")!.Value;
        editor.SetParameter(matrix, "follow", 1.0);
        Assert.DoesNotContain("view1", editor.Patch.FindModule(matrix)!.Parameters.Keys);

        // Reihe wählen schaltet „Folgen“ aus – ein Schritt.
        editor.SelectViewRow(matrix, 2);
        RackModuleState module = editor.Patch.FindModule(matrix)!;
        Assert.Equal(2.0, module.Parameters["editRow"]);
        Assert.Equal(0.0, module.Parameters["follow"]);
        main.UndoHistory.Undo();
        Assert.Equal(1.0, editor.Patch.FindModule(matrix)!.Parameters["follow"]);
        main.UndoHistory.Redo();

        editor.SetParameter(matrix, "stepA5", 19.0);
        editor.SetParameter(matrix, "gateA6", 0.0);
        editor.CopyRow(matrix, 0);
        Assert.True(RackEditorViewModel.CanPasteRow);
        editor.PasteRow(matrix, 3);
        module = editor.Patch.FindModule(matrix)!;
        Assert.Equal(19.0, module.Parameters["stepD5"]);
        Assert.Equal(0.0, module.Parameters["gateD6"]);
        Assert.Equal(module.Parameters["stepA12"], module.Parameters["stepD12"]);

        editor.ClearRow(matrix, 3);
        module = editor.Patch.FindModule(matrix)!;
        Assert.All(Enumerable.Range(1, 16), step => Assert.Equal(0.0, module.Parameters["gateD" + step]));
        main.UndoHistory.Undo();
        Assert.Equal(19.0, editor.Patch.FindModule(matrix)!.Parameters["stepD5"]);
    }

    private static TrackViewModel rackTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Rack, RackPresets.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static InstrumentEditorViewModel openWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static MainViewModel createMainViewModel()
    {
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        main.RackPresetLibrary.FolderPath = Path.Combine(Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        return main;
    }
}
