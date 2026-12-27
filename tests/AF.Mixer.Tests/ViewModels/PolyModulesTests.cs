using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Kompakte Oberfläche von AF Poly: Signalweg, Detailfeld, Bilder und Modulationsleiste.</summary>
public sealed class PolyModulesTests
{
    private static readonly string[] ModuleIds = ["osc1", "osc2", "between", "mixer", "filter", "filterEnvelope", "ampEnvelope", "voices", "vocoder", "output"];
    private static readonly string[] TabIds = ["lfo1", "lfo2", "macros", "performance", "matrix", "voice", "pad", "padmode", "morph", "layers"];

    [Fact]
    public void SignalPath_HasTenModules_WithTwoPrimaryControlsAndAPicture()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        PolyEditorViewModel editor = OpenEditor(main);
        SignalPathViewModel path = editor.SignalPath;
        Assert.Equal(ModuleIds, path.Modules.Select(module => module.Id));
        Assert.Equal("filter", path.SelectedModule?.Id);
        Assert.All(path.Modules, module =>
        {
            Assert.Equal(2, module.PrimaryControls.Count);
            Assert.All(module.PrimaryControls, control =>
            {
                Assert.Contains(control, module.Section.AllControls);
                Assert.Equal(MonoControlLevel.Standard, control.Level);
            });
            Assert.NotEqual(ModuleVisualKind.None, module.Visual.Kind);
            Assert.False(string.IsNullOrEmpty(module.ShortTitle));
            Assert.False(string.IsNullOrEmpty(module.Description));
        });

        path.Modules[1].SelectCommand.Execute(null);
        Assert.Equal("osc2", path.SelectedModule?.Id);
        Assert.Single(path.Modules.Where(module => module.IsSelected));

        // Bild folgt dem Klang: Cutoff höher → Griff weiter rechts, neu gezeichnet.
        SoundModuleViewModel filter = path.Modules.First(module => module.Id == "filter");
        Assert.True(filter.Visual.HasMarker);
        Assert.Equal(PolyModuleVisuals.PositionOf(editor.Sound.FilterCutoffHz), filter.Visual.Marker.X, 6);
        int version = filter.Visual.Version;
        MonoKnobViewModel cutoff = (MonoKnobViewModel)filter.PrimaryControls[0];
        cutoff.Position = 0.9;
        Assert.True(filter.Visual.Version > version);
        Assert.Equal(PolyModuleVisuals.PositionOf(editor.Sound.FilterCutoffHz), filter.Visual.Marker.X, 6);
        Assert.Equal(4, path.Modules.First(module => module.Id == "mixer").Visual.Bars.Count);
        Assert.Equal(96, path.Modules[0].Visual.Points.Count);

        // Beim JU-60 (Standard) ist Oszillator 2 ein gesperrtes Modul mit Grund.
        editor.Models.First(model => model.Model == PolyModel.Ju60).SelectCommand.Execute(null);
        SoundModuleViewModel second = path.Modules[1];
        Assert.True(second.IsLocked);
        Assert.Equal("Poly_ReasonOneOscillator", second.InactiveReason);
        Assert.Contains("Poly_DescFilter", path.Modules[4].Description, StringComparison.Ordinal);
    }

    [Fact]
    public void FilterPicture_FollowsSlopeResonanceAndHighPass()
    {
        PolyParameters sound = PolyPresets.Default.CreateParameters();
        sound.FilterType = PolyFilterType.Curtis;
        sound.FilterCutoffHz = 1_000.0;
        sound.FilterResonance = 0.0;
        sound.HighPassHz = 10.0;
        Assert.InRange(PolyModuleVisuals.FilterDecibels(sound, 250.0), -0.5, 0.1);
        Assert.InRange(PolyModuleVisuals.FilterDecibels(sound, 4_000.0), -49.0, -47.0);
        sound.FilterType = PolyFilterType.Ota12;
        Assert.InRange(PolyModuleVisuals.FilterDecibels(sound, 4_000.0), -25.0, -23.0);

        sound.FilterResonance = 1.0;
        Assert.True(PolyModuleVisuals.FilterDecibels(sound, 1_000.0) > 10.0);

        sound.FilterResonance = 0.0;
        sound.FilterType = PolyFilterType.Sem;
        sound.FilterMode = 2.0;
        Assert.True(PolyModuleVisuals.FilterDecibels(sound, 100.0) < -30.0, "SEM high-pass cuts the lows");
        sound.FilterType = PolyFilterType.Curtis;
        sound.HighPassHz = 200.0;
        Assert.True(PolyModuleVisuals.FilterDecibels(sound, 50.0) < -20.0);
    }

    [Fact]
    public void DraggingASourceOntoAKnob_AddsOneConnection_ShowsTheRing_AndMovedBy()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel editor = OpenEditor(main);
        ClearMatrix(editor);
        SoundModuleViewModel filter = editor.SignalPath.Modules.First(module => module.Id == "filter");
        MonoKnobViewModel cutoff = (MonoKnobViewModel)filter.PrimaryControls[0];
        MonoKnobViewModel attack = (MonoKnobViewModel)editor.SignalPath.Modules.First(module => module.Id == "filterEnvelope").PrimaryControls[0];
        Assert.True(cutoff.IsModulatable);
        Assert.False(attack.IsModulatable);
        Assert.False(cutoff.HasModulation);

        ModulatorViewModel lfo1 = (ModulatorViewModel)Tab(editor, "lfo1").Content;
        cutoff.AcceptModulation(lfo1);
        cutoff.AcceptModulation(lfo1);
        Assert.Single(editor.Sound.Matrix.Where(slot => slot.Source == PolyModSource.Lfo1 && slot.Destination == PolyModDestination.Cutoff && slot.Amount == 0.5));
        Assert.True(cutoff.HasModulation);
        Assert.Equal(0.5, cutoff.ModulationAmount, 6);
        Assert.Equal("Poly_PolyModSource_Lfo1 +50 %", cutoff.ModulationText);
        ModulationLinkViewModel link = Assert.Single(filter.Modulations);
        Assert.Equal("Poly_PolyModDestination_Cutoff", link.DestinationName);
        Assert.True(filter.IsModulated);
        Assert.Single(lfo1.Targets);
        Assert.True(Tab(editor, "lfo1").IsUsed);
        Assert.NotEmpty(cutoff.ModulationMenu);

        // Hervorhebung folgt dem gewählten Reiter.
        editor.ModulationStrip.Select("lfo1");
        Assert.True(cutoff.IsModulationHighlighted);
        editor.ModulationStrip.Select("lfo2");
        Assert.False(cutoff.IsModulationHighlighted);

        // Hüllkurven sind selbst Quellen: Filter-Hüllkurve auf Resonanz.
        IModulationDragSource envelope = editor.SignalPath.Modules.First(module => module.Id == "filterEnvelope").DragSource!;
        ((MonoKnobViewModel)filter.PrimaryControls[1]).AcceptModulation(envelope);
        Assert.Contains(editor.Sound.Matrix, slot => slot.Source == PolyModSource.FilterEnvelope && slot.Destination == PolyModDestination.Resonance);
        Assert.Equal(2, filter.Modulations.Count);

        // Entfernen und Rückgängig.
        link.RemoveCommand.Execute(null);
        Assert.DoesNotContain(editor.Sound.Matrix, slot => slot.Source == PolyModSource.Lfo1 && slot.IsActive);
        main.UndoCommand.Execute(null);
        Assert.Contains(editor.Sound.Matrix, slot => slot.Source == PolyModSource.Lfo1 && slot.Destination == PolyModDestination.Cutoff);

        // Gesperrte Regler nehmen nichts an.
        MonoSectionViewModel second = editor.SynthSections.First(section => section.LayoutKey == "Mono_Oscillator2");
        ((MonoKnobViewModel)second.AllControls.First(control => control.LabelKey == "Poly_Pulse")).Position = 0.0;
        MonoKnobViewModel width = (MonoKnobViewModel)second.AllControls.First(control => control.LabelKey == "Mono_PulseWidth");
        Assert.False(width.CanAcceptModulation);
    }

    [Fact]
    public void AddModulation_PreparesAFreeSlot_AndShowsItInTheMatrix()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel editor = OpenEditor(main);
        ClearMatrix(editor);
        SoundModuleViewModel filter = editor.SignalPath.Modules.First(module => module.Id == "filter");
        Assert.True(filter.HasNoModulations);
        filter.AddModulationCommand.Execute(null);
        int slot = editor.HighlightedSlot;
        Assert.InRange(slot, 0, PolyParameters.MatrixSlotCount - 1);
        Assert.Equal(PolyModDestination.Cutoff, editor.Sound.Matrix[slot].Destination);
        Assert.Equal(PolyModSource.None, editor.Sound.Matrix[slot].Source);
        Assert.Equal("matrix", editor.ModulationStrip.SelectedTab?.Id);
        Assert.True(editor.Slots[slot].IsHighlighted);
        Assert.False(editor.Slots[slot].IsEmpty);

        // Quelle wählen → die Verbindung wirkt und erscheint unter „Bewegt von“.
        editor.Slots[slot].Source.Select((int)PolyModSource.ModWheel);
        Assert.Single(filter.Modulations);
        ModulationMatrixViewModel matrix = (ModulationMatrixViewModel)Tab(editor, "matrix").Content;
        Assert.Equal(1, matrix.UsedCount);
        Assert.Equal(PolyParameters.MatrixSlotCount, matrix.Slots.Count);

        // Hüllkurven haben keine Ziele.
        SoundModuleViewModel envelope = editor.SignalPath.Modules.First(module => module.Id == "ampEnvelope");
        Assert.False(envelope.HasModulationTargets);
        Assert.False(envelope.AddModulationCommand.CanExecute(null));
        Assert.True(envelope.HasDragSource);
    }

    [Fact]
    public void LayersAndVoices_AreATabOfTheSoundPage()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel editor = OpenEditor(main);
        ModulationTabViewModel tab = Tab(editor, "layers");
        PolyLayersTabViewModel content = (PolyLayersTabViewModel)tab.Content;
        Assert.Same(editor.SoundSections, content.Editor.SoundSections);
        Assert.Equal(["Poly_Layers", "Poly_VoiceSettings"], editor.SoundSections.Select(section => section.LayoutKey));
        Assert.False(tab.IsUsed); // ohne zweiten Klang kein Punkt am Reiter

        tab.SelectCommand.Execute(null);
        Assert.Same(tab, editor.ModulationStrip.SelectedTab);
        Assert.True(editor.IsLayerBEmpty);
        content.Editor.AddLayerBCommand.Execute(null);
        Assert.False(editor.IsLayerBEmpty);
        // Der Reiter bleibt offen, auch wenn sich der Klang ändert.
        Assert.Equal("layers", editor.ModulationStrip.SelectedTab?.Id);
    }

    [Fact]
    public void ModulationStrip_HasItsTabs_AndMorphCornersAreLockedOutsideMorph()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel editor = OpenEditor(main);
        Assert.Equal(TabIds, editor.ModulationStrip.Tabs.Select(tab => tab.Id));
        Assert.Equal("lfo1", editor.ModulationStrip.SelectedTab?.Id);
        editor.ModulationStrip.Tabs[4].SelectCommand.Execute(null);
        Assert.Equal("matrix", editor.ModulationStrip.SelectedTab?.Id);
        Assert.Single(editor.ModulationStrip.Tabs.Where(tab => tab.IsSelected));

        Assert.Equal(6, ((ModulationGroupViewModel)Tab(editor, "macros").Content).Sources.Count);
        Assert.Equal(8, ((ModulationGroupViewModel)Tab(editor, "performance").Content).Sources.Count);
        Assert.Equal(3, ((PadModulationTabViewModel)Tab(editor, "pad").Content).AxisGroups.Count);

        MorphCornersTabViewModel morph = (MorphCornersTabViewModel)Tab(editor, "morph").Content;
        Assert.Equal(4, morph.Corners.Count);
        if (editor.Sound.PadMode != PadMode.Morph)
        {
            Assert.True(morph.IsLocked);
            Assert.Equal("Mono_ReasonNotMorph", morph.InactiveReason);
            morph.FixCommand.Execute(null);
        }

        Assert.Equal(PadMode.Morph, editor.Sound.PadMode);
        Assert.False(morph.IsLocked);
    }

    [Fact]
    public void SoundPage_ShowsTheModelRow_AndTheHintsNameWhatMovesAKnob()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        PolyEditorViewModel editor = OpenEditor(main);
        Assert.Equal(PolyEditorPage.Sound, editor.Page);
        Assert.True(editor.ShowsSoundPage);
        Assert.True(editor.ShowsModelRow);
        editor.IsEffectsPage = true;
        Assert.False(editor.ShowsSoundPage);
        Assert.False(editor.ShowsModelRow);
        editor.IsSoundPage = true;
        Assert.True(editor.ShowsSoundPage);

        // Super-Tipp eines modulierten Reglers: „Bewegt von: …“; leer ohne Modulation.
        ClearMatrix(editor);
        SoundModuleViewModel filter = editor.SignalPath.Modules.First(module => module.Id == "filter");
        MonoKnobViewModel cutoff = (MonoKnobViewModel)filter.PrimaryControls[0];
        Assert.Equal(string.Empty, cutoff.ModulationNote);
        ModulatorViewModel lfo1 = (ModulatorViewModel)Tab(editor, "lfo1").Content;
        Assert.Equal("Poly_TargetsOf", lfo1.TargetsTitle);
        cutoff.AcceptModulation(lfo1);
        Assert.Equal("Mono_ModulationNote", cutoff.ModulationNote);

        // Steuerung einer Verbindung („× Mod-Rad“) wird als Zeichen markiert.
        PolySlotViewModel slot = editor.Slots.First(candidate => !candidate.IsEmpty);
        Assert.False(slot.HasVia);
        slot.Via.Select((int)PolyModSource.ModWheel);
        Assert.True(slot.HasVia);
        Assert.Equal("× Poly_PolyModSource_ModWheel", slot.ViaText);

        // Reiter „Pad“ trägt das Pad (Skala, Physik), damit das Pad-Feld selbst klein bleibt.
        Assert.Same(editor.Pad, ((PadModulationTabViewModel)Tab(editor, "pad").Content).Pad);
    }

    [Fact]
    public void DetailPanel_HoldsEveryModule_InTwoRowsOfFive()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel editor = OpenEditor(main);
        foreach (ComplexityLevel level in (ComplexityLevel[])[ComplexityLevel.Standard, ComplexityLevel.Expert])
        {
            main.Complexity.SetAll(level);
            foreach (SoundModuleViewModel module in editor.SignalPath.Modules)
            {
                Assert.True(module.Section.VisibleControls.Count <= 10, $"{module.Id} ({level}): {module.Section.VisibleControls.Count} controls");
            }
        }
    }

    [Fact]
    public void PadAxisChips_CreatePadSlots_ThatShowInTheirColumn_AtMostThreePerAxis()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel editor = OpenEditor(main);
        ClearMatrix(editor);
        PadModulationTabViewModel pad = (PadModulationTabViewModel)Tab(editor, "pad").Content;
        ModulationSourceChipViewModel padZ = pad.AxisGroups[2].Source!;
        Assert.Equal("Brush.Track.Blue", padZ.ColorKey);
        Assert.Equal((int)PolyModSource.PadZ, padZ.SourceId);

        SoundModuleViewModel filter = editor.SignalPath.Modules.First(module => module.Id == "filter");
        MonoKnobViewModel[] knobs = [.. filter.Section.AllControls.OfType<MonoKnobViewModel>().Where(knob => knob.IsModulatable).Take(4)];
        knobs[0].AcceptModulation(padZ);
        Assert.Single(editor.Sound.Matrix.Where(slot => slot.Source == PolyModSource.PadZ && slot.IsActive));
        Assert.False(pad.AxisGroups[2].Assignments[0].IsEmpty);
        Assert.True(padZ.IsUsed);
        Assert.Contains(filter.Modulations, link => link.IsPadSource);
        foreach (MonoKnobViewModel knob in knobs.Skip(1))
        {
            knob.AcceptModulation(padZ);
        }

        Assert.Equal(3, editor.Sound.Matrix.Count(slot => slot.Source == PolyModSource.PadZ && slot.IsActive));
    }

    private static ModulationTabViewModel Tab(PolyEditorViewModel editor, string id) => editor.ModulationStrip.Tabs.First(tab => tab.Id == id);

    private static void ClearMatrix(PolyEditorViewModel editor)
    {
        foreach (PolySlotViewModel slot in editor.Slots)
        {
            slot.ClearCommand.Execute(null);
        }

        Assert.All(editor.Sound.Matrix, slot => Assert.False(slot.IsActive));
    }

    private static PolyEditorViewModel OpenEditor(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Poly, PolyPresets.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).PolyEditor!;
    }

    private static MainViewModel CreateMainViewModel()
    {
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        string empty = Path.Combine(Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        main.FmPresetLibrary.FolderPath = empty;
        main.MonoPresetLibrary.FolderPath = empty;
        main.WavePresetLibrary.FolderPath = empty;
        main.PolyPresetLibrary.FolderPath = empty;
        return main;
    }
}
