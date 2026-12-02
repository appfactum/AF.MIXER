using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Leiste des FM-Editors: Matrix, LFOs, Hüllkurven, Makros der Karte, Filter und Ausgang.</summary>
public sealed class FmModulationEditorTests
{
    [Fact]
    public void DraggingASource_OntoAKnob_FillsTheFirstFreeSlot_AndCanBeUndone()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        ClearMatrix(editor);
        ModulatorViewModel lfo2 = (ModulatorViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == "lfo2").Content;
        Assert.False(lfo2.HasTargets);
        MonoKnobViewModel cutoff = Knob(Module(editor, "filter").Section, "Fm_FilterCutoff");
        Assert.True(cutoff.IsModulatable);

        editor.FilterHead[0].Refresh();
        ((MonoChoiceViewModel)editor.FilterHead[0]).Select((int)FmFilterType.LowPass24);
        cutoff.AcceptModulation(lfo2);

        FmModulationSlot slot = Stored(track).ModulationSlots[0];
        Assert.Equal(FmModulationSource.Lfo2, slot.Source);
        Assert.Equal(FmModulationDestination.FilterCutoff, slot.Destination);
        Assert.Equal(0.3, slot.Amount);
        Assert.True(lfo2.HasTargets);
        Assert.True(cutoff.HasModulation);
        Assert.Equal("Brush.Track.Violet", cutoff.ModulationColorKey);
        Assert.Contains(Module(editor, "filter").Modulations, link => link.SourceName == "FmSource_Lfo2");
        Assert.True(editor.Slots[0].IsActive);

        main.UndoCommand.Execute(null);
        Assert.False(editor.Slots[0].IsUsed);
        Assert.False(cutoff.HasModulation);
    }

    [Fact]
    public void SlotEditing_SetsSourceDestinationAndAmountWithUnits()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        ClearMatrix(editor);
        FmMatrixSlotViewModel slot = editor.Slots[2];

        slot.Source.Select((int)FmModulationSource.Aftertouch);
        slot.Destination.Select((int)FmModulationDestination.FilterCutoff);
        Assert.Equal(0.3, Stored(track).ModulationSlots[2].Amount);
        Assert.Equal("+2.4 FmUnit_Octaves", slot.Amount.ValueText);
        Assert.Equal("Brush.Track.Orange", slot.ColorKey);

        slot.Amount.Position = slot.Amount.Scale.ToPosition(-0.5);
        Assert.Equal("−4.0 FmUnit_Octaves", slot.Amount.ValueText);
        slot.Via.Select((int)FmModulationSource.ModWheel);
        Assert.True(slot.HasVia);

        slot.RemoveCommand.Execute(null);
        Assert.False(slot.IsUsed);
        Assert.Equal(FmModulationSource.None, Stored(track).ModulationSlots[2].Source);
    }

    [Fact]
    public void Standard_ShowsEightSlots_ExpertAllSixteen()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        main.Complexity.SetAll(ComplexityLevel.Standard);
        ModulationMatrixViewModel matrix = (ModulationMatrixViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == "matrix").Content;
        Assert.Equal(FmEditorViewModel.StandardSlotCount, matrix.VisibleSlots.Count);
        Assert.True(editor.ModulationStrip.VisibleTabs.Any(tab => tab.Id == "matrix"));
        Assert.DoesNotContain(editor.ModulationStrip.VisibleTabs, tab => tab.Id == "lfo3");

        // Im Standard-Modus füllt Ziehen nur die ersten acht Plätze.
        ClearMatrix(editor);
        editor.Change("test.fill", sound =>
        {
            for (int index = 0; index < FmEditorViewModel.StandardSlotCount; index++)
            {
                sound.ModulationSlots[index] = new FmModulationSlot { Source = FmModulationSource.Random, Destination = FmModulationDestination.Pan, Amount = 0.1 };
            }
        });
        Knob(Module(editor, "output").Section, "Fm_Volume").AcceptModulation(Chip(editor, "macros", FmModulationSource.Macro1));
        Assert.DoesNotContain(Stored(track).ModulationSlots, slot => slot.Source == FmModulationSource.Macro1);

        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Equal(FmPatch.ModulationSlotCount, matrix.VisibleSlots.Count);
        Assert.Contains(editor.ModulationStrip.VisibleTabs, tab => tab.Id == "lfo3");
        Knob(Module(editor, "output").Section, "Fm_Volume").AcceptModulation(Chip(editor, "macros", FmModulationSource.Macro1));
        Assert.Equal(FmModulationSource.Macro1, Stored(track).ModulationSlots[FmEditorViewModel.StandardSlotCount].Source);
    }

    [Fact]
    public void FilterLfoAndEnvelopes_WriteThePatch()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        ((MonoChoiceViewModel)editor.FilterHead[0]).Select((int)FmFilterType.LowPass24);
        MonoSectionViewModel filter = Module(editor, "filter").Section;
        Set(Knob(filter, "Fm_FilterCutoff"), 632.0);
        Set(Knob(filter, "Fm_FilterEnvelope"), 0.5);

        ModulatorViewModel lfo3 = (ModulatorViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == "lfo3").Content;
        ((MonoToggleViewModel)lfo3.Section.AllControls.First(control => control.LabelKey == "Fm_Lfo2Sync")).IsChecked = true;
        MonoSharedSlotViewModel rate = (MonoSharedSlotViewModel)lfo3.Section.AllControls.First(control => control is MonoSharedSlotViewModel);
        Assert.Equal("Fm_Lfo2Division", rate.Current.LabelKey);
        ((MonoChoiceViewModel)rate.Current).Select(FmLfoSettings.SyncDivisionBeats.Length - 1);

        ModulatorViewModel envelope2 = editor.Envelopes.Items[2];
        editor.Envelopes.Select(envelope2);
        Set(Knob(envelope2.Section, "Fm_EnvAttack"), 0.5);

        FmPatch stored = Stored(track);
        Assert.Equal(FmFilterType.LowPass24, stored.Filter.Type);
        Assert.InRange(stored.Filter.CutoffHz, 630.0, 635.0);
        Assert.Equal("1/32", rate.Current is MonoChoiceViewModel division ? division.ValueText : string.Empty);
        Assert.Equal(FmLfoSettings.SyncDivisionBeats.Length - 1, stored.Lfo3.SyncDivision);
        Assert.Equal(1.25, stored.ModEnvelope2.AttackSeconds);
        Assert.Equal(0.5, stored.Filter.EnvelopeAmount, 6);
        Assert.Equal(ModuleVisualKind.Line, lfo3.Visual.Kind);
        Assert.Equal(ModuleVisualKind.Line, envelope2.Visual.Kind);
        Assert.False(editor.Envelopes.Items[0].IsDraggable);
        Assert.True(editor.IsEdited);
    }

    [Fact]
    public void Macros_AreQuickControlsOfTheTrack_AndReachTheSound()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        Assert.Contains(InstrumentMacros.For(InstrumentKind.FmSynth), info => info.Identifier == "macro4");
        Assert.Equal(["macro1", "macro2", "macro3", "macro4"], editor.MacroControls.Select(macro => macro.Identifier));
        ModulationGroupViewModel macros = (ModulationGroupViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == "macros").Content;
        Assert.Equal(4, macros.Sources.Count);
        Assert.Equal(4, macros.Macros.Count);

        main.InstrumentEditors[0].Card.ChangeMacro("macro1", 75.0);
        Assert.Equal(75.0, track.Runtime.Definition.InstrumentMacros["macro1"]);
        Assert.Equal(0.75, editor.ShownSound.MacroValues[0], 6);
        FmPatch played = (FmPatch)InstrumentMacros.Apply(InstrumentKind.FmSynth, FmPresets.Catalog[0].CreateParameters(), track.Runtime.Definition.InstrumentMacros);
        Assert.Equal(0.75, played.MacroValues[0], 6);

        main.UndoCommand.Execute(null);
        Assert.False(track.Runtime.Definition.InstrumentMacros.ContainsKey("macro1"));
    }

    [Fact]
    public void Pages_SwitchExclusively()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        FmEditorViewModel editor = OpenFmEditor(main, Track(main));
        Assert.True(editor.IsSoundPage);
        Assert.True(editor.ShowsSoundPage);
        Assert.True(editor.ShowsPad);

        editor.IsPresetsPage = true;
        Assert.False(editor.IsSoundPage);
        Assert.Equal(FmEditorPage.Presets, editor.Page);
        Assert.False(editor.ShowsPad);

        main.Complexity.SetAll(ComplexityLevel.Beginner);
        Assert.False(editor.ShowsPages);
        Assert.True(editor.ShowsPad);
        Assert.Equal(["brightness", "feedback", "release", "macro1", "macro2", "macro3", "macro4"], editor.BigMacros.Select(macro => macro.Identifier));
    }

    [Fact]
    public void OutputAndVoices_WritePlaySettings_ExpertInGroups()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        SoundModuleViewModel output = Module(editor, "output");
        Assert.True(output.ShowsGroups);
        Assert.Equal(["Fm_GroupOutput", "Fm_GroupVoices"], output.Groups.Select(group => group.Title));
        MonoSectionViewModel section = output.Section;

        ((MonoChoiceViewModel)Control(section, "Fm_PlayMode")).Select((int)PolyphonicPlayMode.Legato);
        Set(Knob(section, "Fm_Unison"), 4);
        Set(Knob(section, "Fm_Glide"), 0.5);
        ((MonoChoiceViewModel)Control(section, "Fm_VelocityCurve")).Select((int)FmVelocityCurve.Soft);
        Set(Knob(section, "Fm_BendRange"), 12);
        ((MonoToggleViewModel)Control(section, "Fm_Mpe")).IsChecked = true;
        Set(Knob(section, "Fm_Vintage"), 0.3);

        FmPatch stored = Stored(track);
        Assert.Equal(PolyphonicPlayMode.Legato, stored.PlayMode);
        Assert.Equal(4, stored.UnisonVoices);
        Assert.Equal(0.312, stored.PortamentoSeconds);
        Assert.Equal(FmVelocityCurve.Soft, stored.VelocityCurve);
        Assert.Equal(12, stored.PitchBendRange);
        Assert.True(stored.IsMpeEnabled);
        Assert.Equal(0.3, stored.VintageAmount);
        Assert.Equal("+12 FmUnit_Semitones", Knob(section, "Fm_BendRange").ValueText);

        main.UndoCommand.Execute(null);
        Assert.Equal(0.0, Stored(track).VintageAmount);
        Assert.True(Stored(track).IsMpeEnabled);

        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.False(output.ShowsGroups);
        Assert.Equal(8, output.DetailControls.Count);
    }

    [Fact]
    public void KnobScales_RoundTrip()
    {
        Assert.Equal(20.0, FmKnobScales.LogarithmicFromKnob(0.0, 20.0, 20_000.0), 6);
        Assert.Equal(20_000.0, FmKnobScales.LogarithmicFromKnob(1.0, 20.0, 20_000.0), 6);
        Assert.Equal(0.5, FmKnobScales.KnobFromLogarithmic(FmKnobScales.LogarithmicFromKnob(0.5, 20.0, 20_000.0), 20.0, 20_000.0), 6);
        Assert.Equal(20.0, FmKnobScales.SecondsFromKnob(1.0, 20.0));
        Assert.Equal(0.5, FmKnobScales.KnobFromSeconds(1.25, 20.0), 6);
        Assert.Equal("12 ms", FmKnobScales.FormatSeconds(0.012, CultureInfo.InvariantCulture));
        Assert.Equal("1.20 kHz", FmKnobScales.FormatHertz(1_200.0, CultureInfo.InvariantCulture));
        Assert.Equal("0", FmKnobScales.FormatSigned(0.0001, "0", CultureInfo.InvariantCulture));
        Assert.Equal("−3", FmKnobScales.FormatSigned(-3.0, "0", CultureInfo.InvariantCulture));
    }

    private static void ClearMatrix(FmEditorViewModel editor) => editor.Change("test.clear", sound => sound.ModulationSlots = [.. Enumerable.Range(0, FmPatch.ModulationSlotCount).Select(_ => new FmModulationSlot())]);

    private static ModulationSourceChipViewModel Chip(FmEditorViewModel editor, string tabId, FmModulationSource source)
        => ((ModulationGroupViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == tabId).Content).Sources.First(chip => chip.SourceId == (int)source);

    private static SoundModuleViewModel Module(FmEditorViewModel editor, string id) => editor.SignalPath.Modules.First(module => module.Id == id);

    private static MonoControlViewModel Control(MonoSectionViewModel section, string label) => section.AllControls.First(control => control.LabelKey == label);

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label) => (MonoKnobViewModel)Control(section, label);

    private static void Set(MonoKnobViewModel knob, double value) => knob.Position = knob.Scale.ToPosition(value);

    private static FmPatch Stored(TrackViewModel track) => InstrumentCatalog.TryDecodeFmPatch(track.Runtime.Definition.InstrumentData)!;

    private static FmEditorViewModel OpenFmEditor(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).FmEditor!;
    }

    private static TrackViewModel Track(MainViewModel main) => main.Tracks.First(track => track.InstrumentKind == InstrumentKind.FmSynth);

    private static MainViewModel CreateMainViewModel() => new(
        new AudioRecoveryTests.KeyEchoLocalization(),
        new AudioRecoveryTests.FakeThemeService(),
        new AudioRecoveryTests.FakeAudioOutputService(),
        new AudioRecoveryTests.FakeFileDialogService(),
        new AudioRecoveryTests.ImmediateDialogService(),
        new AudioRecoveryTests.FakeMidiInputService(),
        new InMemorySettingsStore());
}
