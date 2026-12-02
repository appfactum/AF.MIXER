using System.Globalization;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>
/// Ziehen einer Quelle auf einen Regler, in allen sieben Editoren: Vorschau (Startstärke, schon verbunden), was als Ziel
/// gilt, Zähler der Felder und Öffnen beim Verweilen.
/// </summary>
public sealed class ModulationDropTests
{
    [Theory]
    [InlineData(InstrumentKind.Poly)]
    [InlineData(InstrumentKind.Wavetable)]
    [InlineData(InstrumentKind.MonoSynth)]
    [InlineData(InstrumentKind.FmSynth)]
    [InlineData(InstrumentKind.Pads)]
    [InlineData(InstrumentKind.Keys)]
    [InlineData(InstrumentKind.Organ)]
    public void Preview_TellsWhatDroppingDoes_AndTheTargetIsLinkedAfterwards(InstrumentKind kind)
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        object editor = OpenEditor(main, kind);
        SignalPathViewModel path = Get<SignalPathViewModel>(editor, "SignalPath");
        IModulationDragSource source = SourceOf(editor);

        int dropped = 0;
        foreach (SoundModuleViewModel module in path.Modules)
        {
            IModulationDropTarget? target = ModulationDrop.TargetsIn([.. module.Section.VisibleControls, .. module.HeadControls, module.Display, module.HeadDisplay])
                .FirstOrDefault(candidate => candidate.PreviewModulation(source) is { CanDrop: true });
            if (target is null || dropped == 2)
            {
                continue;
            }

            int before = module.CountDropTargets(source);
            ModulationDropPreview preview = target.PreviewModulation(source)!;
            double amountBefore = target is MonoKnobViewModel knob ? knob.ModulationAmount : 0.0;
            Assert.InRange(preview.Amount, -1.0, 1.0);
            Assert.NotEqual(0.0, preview.Amount);
            Assert.Equal("Mod_DropPreview", preview.Text);

            target.AcceptModulation(source);
            dropped++;

            ModulationDropPreview? after = target.PreviewModulation(source);
            Assert.NotNull(after);
            Assert.True(after!.IsLinked, kind + " · " + module.Id);
            Assert.False(after.CanDrop);
            Assert.Equal("Mod_DropLinked", after.Text);
            Assert.Equal(before - 1, module.CountDropTargets(source));
            if (target is MonoKnobViewModel moved)
            {
                // Die Vorschau zeigt genau die Stärke, die das Ablegen anlegt.
                Assert.Equal(Math.Clamp(amountBefore + preview.Travel, -1.0, 1.0), moved.ModulationAmount, 6);
            }
        }

        Assert.True(dropped > 0, kind + ": kein Ziel gefunden");
    }

    [Fact]
    public void LockedKnobsAndUnsuitableSources_AreNoTargets()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel poly = (PolyEditorViewModel)OpenEditor(main, InstrumentKind.Poly);
        MonoSectionViewModel second = poly.SynthSections.First(section => section.LayoutKey == "Mono_Oscillator2");
        ((MonoKnobViewModel)second.AllControls.First(control => control.LabelKey == "Poly_Pulse")).Position = 0.0;
        MonoKnobViewModel width = (MonoKnobViewModel)second.AllControls.First(control => control.LabelKey == "Mono_PulseWidth");
        IModulationDragSource lfo1 = SourceOf(poly);
        Assert.Null(width.PreviewModulation(lfo1));

        // Nicht modulierbar (Hüllkurven-Zeiten), fremde Objekte, unbekannte Quellen: keine Ziele.
        MonoKnobViewModel attack = (MonoKnobViewModel)poly.SignalPath.Modules.First(module => module.Id == "filterEnvelope").PrimaryControls[0];
        Assert.Null(attack.PreviewModulation(lfo1));
        MonoKnobViewModel cutoff = (MonoKnobViewModel)poly.SignalPath.Modules.First(module => module.Id == "filter").PrimaryControls[0];
        Assert.Null(cutoff.PreviewModulation("kein Modulator"));
        Assert.Null(cutoff.PreviewModulation(new ForeignSource()));
        Assert.Equal(0, poly.SignalPath.Modules.First(module => module.Id == "filterEnvelope").CountDropTargets(lfo1));

        // AF Keys und AF Organ nehmen nur Pad-Achsen.
        KeysEditorViewModel keys = (KeysEditorViewModel)OpenEditor(main, InstrumentKind.Keys);
        MonoKnobViewModel lid = keys.SignalPath.Modules.SelectMany(module => module.Section.VisibleControls).OfType<MonoKnobViewModel>().First(knob => knob.IsModulatable && knob.CanAcceptModulation);
        Assert.Null(lid.PreviewModulation(lfo1));
        Assert.NotNull(lid.PreviewModulation(keys.PadAxisGroups[0].Source!));
    }

    [Fact]
    public void AfPads_PadWithoutSound_TakesNothing()
    {
        using MainViewModel main = CreateMainViewModel();
        PadsEditorViewModel pads = (PadsEditorViewModel)OpenEditor(main, InstrumentKind.Pads);
        IModulationDragSource source = SourceOf(pads);
        MonoKnobViewModel target = pads.SignalPath.Modules.SelectMany(module => module.Section.VisibleControls).OfType<MonoKnobViewModel>()
            .First(knob => knob.PreviewModulation(source) is { CanDrop: true });
        Assert.Equal(PadsEditorViewModel.DefaultAmount((PadModulationSource)ModulationDrop.SourceIdOf(source), (PadModulationTarget)target.ModulationDestination),
            target.PreviewModulation(source)!.Amount, 6);

        int empty = Enumerable.Range(0, pads.Pads.Count).FirstOrDefault(index => { pads.SelectedPadIndex = index; return !pads.SelectedPad.HasSound; }, -1);
        Assert.True(empty >= 0);
        pads.SelectedPadIndex = empty;
        Assert.Null(target.PreviewModulation(source));
    }

    [Fact]
    public void ModuleTiles_CountTheirTargets_AndOpenWhenAskedTo()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        PolyEditorViewModel poly = (PolyEditorViewModel)OpenEditor(main, InstrumentKind.Poly);
        poly.Change("test.clear", sound =>
        {
            foreach (PolyModulationSlot slot in sound.Matrix)
            {
                slot.Source = PolyModSource.None;
                slot.Destination = PolyModDestination.None;
            }
        });
        IModulationDragSource lfo1 = SourceOf(poly);
        SoundModuleViewModel filter = poly.SignalPath.Modules.First(module => module.Id == "filter");
        SoundModuleViewModel osc1 = poly.SignalPath.Modules.First(module => module.Id == "osc1");
        int expected = filter.Section.VisibleControls.OfType<MonoKnobViewModel>().Count(knob => knob.CanAcceptModulation);
        Assert.True(expected >= 2);
        Assert.Equal(expected, filter.CountDropTargets(lfo1));
        Assert.Equal(expected == 1 ? "Mod_DropTargetsOne" : "Mod_DropTargetsMany", filter.DropTargetsText(expected));
        Assert.Equal("Mod_DropTargetsOne", filter.DropTargetsText(1));

        Assert.True(filter.IsDropGroupOpen);
        Assert.False(osc1.IsDropGroupOpen);
        osc1.OpenDropGroup();
        Assert.True(ReferenceEquals(osc1, poly.SignalPath.SelectedModule));
        Assert.True(osc1.IsDropGroupOpen);
        Assert.False(filter.IsDropGroupOpen);

        // AF Wave: Gruppen im Detailfeld öffnen sich genauso.
        using MainViewModel waveMain = CreateMainViewModel();
        waveMain.Complexity.SetAll(ComplexityLevel.Expert);
        WaveEditorViewModel wave = (WaveEditorViewModel)OpenEditor(waveMain, InstrumentKind.Wavetable);
        SoundModuleViewModel withGroups = wave.SignalPath.Modules.First(module => module.ShowsGroups);
        ModuleGroupViewModel last = withGroups.Groups[^1];
        IModulationDragSource waveSource = SourceOf(wave);
        Assert.Equal(ModulationDrop.CountOpen(ModulationDrop.TargetsIn(last.Controls), waveSource), last.CountDropTargets(waveSource));
        Assert.False(last.IsDropGroupOpen);
        last.OpenDropGroup();
        Assert.True(last.IsDropGroupOpen);
        Assert.True(ReferenceEquals(last, withGroups.SelectedGroup));

        // AF Organ: Zugriegel-Gruppen und Leslie zählen mit.
        OrganEditorViewModel organ = (OrganEditorViewModel)OpenEditor(main, InstrumentKind.Organ);
        organ.Change("test.clear", sound =>
        {
            foreach (OrganPadAssignment assignment in sound.PadAssignments)
            {
                assignment.Target = OrganPadTarget.None;
            }
        });
        ModulationSourceChipViewModel padX = organ.PadAxisGroups[0].Source!;
        SoundModuleViewModel upper = organ.SignalPath.Modules.First(module => module.Id == "upper");
        SoundModuleViewModel leslie = organ.SignalPath.Modules.First(module => module.Id == "leslie");
        Assert.True(upper.CountDropTargets(padX) >= 4);
        int leslieTargets = leslie.CountDropTargets(padX);
        organ.Leslie.AcceptModulation(padX);
        Assert.Equal(leslieTargets - 1, leslie.CountDropTargets(padX));
    }

    [Fact]
    public void Amounts_AreShownWithSign()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("+50 %", ModulationDrop.SignedPercent(0.5));
            Assert.Equal("+2 %", ModulationDrop.SignedPercent(0.02));
            Assert.Equal("−25 %", ModulationDrop.SignedPercent(-0.25));
            Assert.Equal("+12,5 %", ModulationDrop.SignedPercent(0.125));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private sealed class ForeignSource : IModulationDragSource
    {
        public string Name => "Fremd";

        public string ColorKey => "Brush.Modulation";
    }

    private static T Get<T>(object editor, string property) => (T)editor.GetType().GetProperty(property)!.GetValue(editor)!;

    private static IModulationDragSource SourceOf(object editor)
    {
        ModulationStripViewModel strip = Get<ModulationStripViewModel>(editor, "ModulationStrip");
        if (strip.Tabs.Select(tab => tab.Content).OfType<ModulatorViewModel>().FirstOrDefault() is { } modulator)
        {
            return modulator;
        }

        IReadOnlyList<OrganPadAxisGroup> axes = Get<IReadOnlyList<OrganPadAxisGroup>>(editor, "PadAxisGroups");
        return axes[0].Source!;
    }

    private static object OpenEditor(MainViewModel main, InstrumentKind kind)
    {
        string? preset = kind switch
        {
            InstrumentKind.Poly => PolyPresets.DefaultIdentifier,
            InstrumentKind.Wavetable => "wave.wide-saw",
            InstrumentKind.Pads => PadsKits.DefaultIdentifier,
            _ => null,
        };
        TrackViewModel track;
        if (preset is null)
        {
            track = main.Tracks.First(candidate => candidate.InstrumentKind == kind);
        }
        else
        {
            track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
            track.ApplySoundAsync(new TrackSoundState(kind, preset, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        }

        main.OpenInstrumentEditor(track);
        InstrumentEditorViewModel host = main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
        return (object?)host.PolyEditor ?? (object?)host.WaveEditor ?? (object?)host.MonoEditor ?? (object?)host.FmEditor
            ?? (object?)host.PadsEditor ?? (object?)host.KeysEditor ?? host.OrganEditor!;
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
