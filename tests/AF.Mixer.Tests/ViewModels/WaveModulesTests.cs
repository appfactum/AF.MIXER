using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Kompakte Oberfläche von AF Wave (Variante B): Signalweg, Detailfeld mit Gruppen, Sperren und Modulationsleiste.</summary>
public sealed class WaveModulesTests
{
    private static readonly string[] ModuleIds = ["oscA", "oscB", "oscC", "subNoise", "filter1", "filter2", "amp", "voices", "output"];
    private static readonly string[] StandardTabIds = ["envelopes", "lfo1", "lfo2", "steps", "macros", "performance", "pad", "padmode", "morph"];
    private static readonly string[] ExpertTabIds = ["envelopes", "lfo1", "lfo2", "lfo3", "lfo4", "steps", "macros", "performance", "matrix", "pad", "padmode", "morph"];

    [Fact]
    public void SignalPath_HasNineModules_WithTwoPrimaryControlsAndAPicture()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        WaveEditorViewModel editor = OpenEditor(main);
        SignalPathViewModel path = editor.SignalPath;
        Assert.Equal(ModuleIds, path.Modules.Select(module => module.Id));
        Assert.Equal("oscA", path.SelectedModule?.Id);
        Assert.All(path.Modules, module =>
        {
            Assert.Equal(2, module.PrimaryControls.Count);
            Assert.All(module.PrimaryControls, control =>
            {
                Assert.Contains(control, module.Section.AllControls);
                Assert.Equal(MonoControlLevel.Standard, control.Level);
            });
            Assert.False(string.IsNullOrEmpty(module.ShortTitle));
            Assert.False(string.IsNullOrEmpty(module.Description));
        });

        // Oszillatoren zeigen ihr eigenes Bild (3D-Stapel) und haben Ein/Aus im Kopf; Filter dazu Typ und Verschaltung.
        for (int index = 0; index < 3; index++)
        {
            Assert.Same(editor.Oscillators[index], path.Modules[index].Display!);
            Assert.Same(editor.Oscillators[index].EnabledToggle, Assert.Single(path.Modules[index].HeadControls));
        }

        SoundModuleViewModel filter = path.Modules.First(module => module.Id == "filter1");
        Assert.Equal(["Wave_ModuleOn", "Wave_FilterType", "Wave_Routing"], filter.HeadControls.Select(control => control.LabelKey));
        Assert.True(path.Modules.First(module => module.Id == "amp").HasDragSource);
        Assert.Equal("Brush.Track.Amber", path.Modules.First(module => module.Id == "amp").DragSource!.ColorKey);

        // Bild folgt dem Klang.
        editor.Change("test.filter", sound =>
        {
            sound.Filters[0].IsEnabled = true;
            sound.Filters[0].Type = WaveFilterType.Ladder24;
        });
        Assert.True(filter.Visual.HasMarker);
        int version = filter.Visual.Version;
        ((MonoKnobViewModel)filter.PrimaryControls[0]).Position = 0.3;
        Assert.True(filter.Visual.Version > version);
        Assert.Equal(PolyModuleVisuals.PositionOf(editor.Sound.Filters[0].CutoffHz), filter.Visual.Marker.X, 6);
        Assert.Equal(128, path.Modules[0].Visual.Points.Count);
        Assert.Equal(2, path.Modules.First(module => module.Id == "subNoise").Visual.Bars.Count);
        editor.RefreshLive();
    }

    [Fact]
    public void OscillatorDetail_ShowsSixKnobsInStandard_AndFourFixedGroupsInExpert()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        WaveEditorViewModel editor = OpenEditor(main);
        SoundModuleViewModel oscillator = editor.SignalPath.Modules[0];
        Assert.False(oscillator.ShowsGroups);
        Assert.Equal(["Wave_Position", "Wave_Level", "Wave_Warp1", "Wave_Warp1Amount", "Wave_Unison", "Wave_Detune"], oscillator.DetailControls.Select(control => control.LabelKey));
        Assert.False(editor.Oscillators[0].CanOpenEditor);

        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.True(oscillator.ShowsGroups);
        Assert.Equal(["Wave_GroupWave", "Wave_GroupWarp", "Wave_GroupUnison", "Wave_GroupPitch"], oscillator.Groups.Select(group => group.Title));
        Assert.Equal(25, oscillator.Section.VisibleControls.Count);
        Assert.Equal(oscillator.Section.VisibleControls.Count, oscillator.Groups.Sum(group => group.Controls.Count));
        Assert.All(oscillator.Groups, group => Assert.InRange(group.Controls.Count, 1, SoundModuleViewModel.MaxDetailControls));
        Assert.True(oscillator.Groups[0].IsSelected);

        oscillator.Groups[1].SelectCommand.Execute(null);
        Assert.Same(oscillator.Groups[1], oscillator.SelectedGroup!);
        Assert.Equal(["Wave_Warp1", "Wave_Warp1Amount", "Wave_WarpSource", "Wave_Warp2", "Wave_Warp2Amount", "Wave_Warp2Source"], oscillator.DetailControls.Select(control => control.LabelKey));
        Assert.Single(oscillator.Groups.Where(group => group.IsSelected));

        // Ein Punkt am Reiter zeigt, dass in der Gruppe etwas moduliert wird – in der Farbe der Quelle.
        ClearMatrix(editor);
        Assert.False(oscillator.Groups[1].IsModulated);
        editor.Change("test.warp", sound => sound.Oscillators[0].Warps[0].Type = WaveWarpType.BendPlus);
        Knob(editor.Oscillators[0].Section, "Wave_Warp1Amount").AcceptModulation(Lfo(editor, 1));
        Assert.True(oscillator.Groups[1].IsModulated);
        Assert.Equal("Brush.Track.Violet", oscillator.Groups[1].ModulationColorKey);
        Assert.False(oscillator.Groups[2].IsModulated);

        // Der Knopf öffnet den Wellen-Editor für diesen Oszillator.
        Assert.True(editor.Oscillators[1].CanOpenEditor);
        editor.Oscillators[1].OpenEditorCommand.Execute(null);
        Assert.True(editor.ShowsTablesPage);
        Assert.Equal(1, editor.Tables.SelectedOscillator);
    }

    [Fact]
    public void InactiveControls_StayLocked_WithReasonAndOneClickFix()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        WaveEditorViewModel editor = OpenEditor(main);
        editor.Change("test.setup", sound =>
        {
            sound.Oscillators[0].UnisonVoices = 1;
            sound.Oscillators[0].Warps[1].Type = WaveWarpType.None;
            sound.Oscillators[0].PhaseMode = WavePhaseMode.Free;
            sound.Oscillators[2].IsEnabled = false;
            sound.Filters[1].IsEnabled = false;
        });

        // Unison auf 1: Verstimmung bleibt stehen, gesperrt, mit Grund und Lösung.
        MonoKnobViewModel detune = Knob(editor.Oscillators[0].Section, "Wave_Detune");
        Assert.Contains(detune, editor.Oscillators[0].Section.VisibleControls);
        Assert.True(detune.IsLocked);
        Assert.Equal("Poly_ReasonUnisonOne", detune.InactiveReason);
        Assert.Equal("Poly_FixUnisonTwo", detune.FixText);
        detune.FixCommand.Execute(null);
        Assert.Equal(2, editor.Sound.Oscillators[0].UnisonVoices);
        Assert.False(detune.IsLocked);

        // Warp 2 aus: Stärke und Modulator gesperrt; der Modulator wirkt nur bei FM, Ring und AM.
        MonoControlViewModel modulator = editor.Oscillators[0].Section.AllControls.First(control => control.LabelKey == "Wave_Warp2Source");
        Assert.True(modulator.IsLocked);
        Assert.Equal("Wave_ReasonWarpNoModulator", modulator.InactiveReason);
        modulator.FixCommand.Execute(null);
        Assert.Equal(WaveWarpType.Fm, editor.Sound.Oscillators[0].Warps[1].Type);
        Assert.False(modulator.IsLocked);
        Assert.False(Knob(editor.Oscillators[0].Section, "Wave_Warp2Amount").IsLocked);

        // Freie Phase: Startphase gesperrt; Zufall nur im Modus „zufällig“.
        Assert.Equal("Wave_ReasonPhaseFree", Knob(editor.Oscillators[0].Section, "Wave_Phase").InactiveReason);
        Assert.Equal("Wave_ReasonPhaseNotRandom", Knob(editor.Oscillators[0].Section, "Wave_PhaseRandomness").InactiveReason);

        // Oktave und Verhältnis teilen sich einen Platz.
        MonoSharedSlotViewModel octave = editor.Oscillators[0].Section.AllControls.OfType<MonoSharedSlotViewModel>().Single();
        Assert.Equal("Wave_Octave", octave.Current.LabelKey);
        editor.Change("test.ratio", sound => sound.Oscillators[0].IsRatioMode = true);
        Assert.Equal("Wave_Ratio", octave.Current.LabelKey);
        Assert.Equal("Wave_ReasonRatioMode", Knob(editor.Oscillators[0].Section, "Wave_Semitones").InactiveReason);

        // Oszillator C aus: das Modul trägt das Schloss, Ein/Aus im Kopf bleibt bedienbar.
        SoundModuleViewModel oscillatorC = editor.SignalPath.Modules[2];
        Assert.True(oscillatorC.IsLocked);
        Assert.Equal("Wave_ReasonOscillatorOff", oscillatorC.InactiveReason);
        Assert.False(oscillatorC.HeadControls[0].IsLocked);
        Assert.True(oscillatorC.PrimaryControls[0].IsLocked);
        ((MonoToggleViewModel)oscillatorC.HeadControls[0]).IsChecked = true;
        Assert.False(oscillatorC.IsLocked);

        // Filter 2 aus: alle Regler gedimmt an ihrem Platz, Typ und Verschaltung gesperrt, Lösung im Kasten.
        SoundModuleViewModel filter2 = editor.SignalPath.Modules.First(module => module.Id == "filter2");
        Assert.True(filter2.IsLocked);
        Assert.Equal("Wave_ReasonFilter2Off", filter2.InactiveReason);
        Assert.Equal(9, filter2.Section.VisibleControls.Count);
        Assert.All(filter2.Section.VisibleControls, control => Assert.True(control.IsLocked));
        Assert.False(filter2.HeadControls[0].IsLocked);
        Assert.True(filter2.HeadControls[1].IsLocked);
        Assert.Equal("Wave_ReasonRoutingNeedsBoth", filter2.HeadControls[2].InactiveReason);
        Assert.Equal("Wave_FixFilter2On", filter2.Section.FixText);
        filter2.Section.FixCommand.Execute(null);
        Assert.True(editor.Sound.Filters[1].IsEnabled);
        Assert.False(filter2.IsLocked);

        // Übergang gibt es nur bei Multimode, Formant und Kamm.
        editor.Change("test.type", sound => sound.Filters[1].Type = WaveFilterType.Ladder24);
        MonoKnobViewModel morph = Knob(filter2.Section, "Wave_FilterMorph");
        Assert.Equal("Wave_ReasonNoMorph", morph.InactiveReason);
        morph.FixCommand.Execute(null);
        Assert.Equal(WaveFilterType.Multimode, editor.Sound.Filters[1].Type);
    }

    [Fact]
    public void ModulationStrip_HasElevenTabsInExpert_AndHidesMatrixAndExtraLfosInStandard()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        WaveEditorViewModel editor = OpenEditor(main);
        ModulationStripViewModel strip = editor.ModulationStrip;
        Assert.Equal(ExpertTabIds, strip.Tabs.Select(tab => tab.Id));
        Assert.Equal(ExpertTabIds, strip.VisibleTabs.Select(tab => tab.Id));
        Assert.Equal("lfo1", strip.SelectedTab?.Id);

        // Farben der Quellengruppen bleiben.
        Assert.Equal("Brush.Track.Amber", Tab(editor, "envelopes").ColorKey);
        Assert.Equal("Brush.Track.Violet", Tab(editor, "lfo3").ColorKey);
        Assert.Equal("Brush.Track.Teal", Tab(editor, "steps").ColorKey);
        Assert.Equal("Brush.Track.Green", Tab(editor, "macros").ColorKey);
        Assert.Equal("Brush.Track.Orange", Tab(editor, "performance").ColorKey);
        Assert.Equal("Brush.Track.Blue", Tab(editor, "pad").ColorKey);

        // Hüllkurven 2–4 in einem Reiter; LFOs mit Zeichenfläche, Schritte mit Balken; acht Makros der Karte.
        ModulatorSetViewModel envelopes = (ModulatorSetViewModel)Tab(editor, "envelopes").Content;
        Assert.Equal(3, envelopes.VisibleItems.Count);
        Assert.True(envelopes.ShowsChoice);
        envelopes.Items[2].SelectCommand!.Execute(null);
        Assert.Equal((int)WaveModSource.Envelope4, envelopes.Selected.SourceId);
        Assert.True(Lfo(editor, 1).HasShapeEditor);
        Assert.True(Lfo(editor, 1).HasTemplates);
        Assert.True(((ModulatorViewModel)Tab(editor, "steps").Content).HasBarEditor);
        ModulationGroupViewModel macros = (ModulationGroupViewModel)Tab(editor, "macros").Content;
        Assert.Equal(Enumerable.Range(1, 8).Select(number => "macro" + number.ToString(CultureInfo.InvariantCulture)), macros.Macros.Select(macro => macro.Identifier));
        Assert.Equal(8, macros.Sources.Count);
        Assert.All(macros.Sources, chip => Assert.Equal("Brush.Track.Green", chip.ColorKey));
        Assert.Equal(WaveParameters.MatrixSize, ((ModulationMatrixViewModel)Tab(editor, "matrix").Content).Slots.Count);

        // Standard: ohne Matrix, LFO 3/4 und Hüllkurven 3/4; ein gezeigter Experten-Reiter weicht dem ersten.
        strip.Select("matrix");
        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.Equal(StandardTabIds, strip.VisibleTabs.Select(tab => tab.Id));
        Assert.Equal("envelopes", strip.SelectedTab?.Id);
        Assert.Single(envelopes.VisibleItems);
        Assert.False(envelopes.ShowsChoice);
        Assert.Equal((int)WaveModSource.Envelope2, envelopes.Selected.SourceId);
    }

    [Fact]
    public void AddModulation_UsesTheMatrixInExpert_AndStandardSuggestsDragging()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        WaveEditorViewModel editor = OpenEditor(main);
        ClearMatrix(editor);
        SoundModuleViewModel oscillator = editor.SignalPath.Modules[0];
        Assert.False(oscillator.ShowsAddModulation);
        Assert.True(oscillator.ShowsDragHint);
        Assert.False(oscillator.AddModulationCommand.CanExecute(null));

        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.True(oscillator.ShowsAddModulation);
        Assert.False(oscillator.ShowsDragHint);
        oscillator.AddModulationCommand.Execute(null);
        Assert.Equal("matrix", editor.ModulationStrip.SelectedTab?.Id);
        int slot = editor.HighlightedSlot;
        Assert.Equal(WaveModDestination.PositionA, editor.Sound.Matrix[slot].Destination);
        Assert.True(editor.Modulation.Slots[slot].IsHighlighted);

        // Eine Quelle ergänzen: die Verbindung erscheint unter „Bewegt von“ in der Farbe der Quelle.
        editor.Modulation.Slots[slot].Source.Select((int)WaveModSource.Envelope2);
        ModulationLinkViewModel link = Assert.Single(oscillator.Modulations);
        Assert.Equal("Brush.Track.Amber", link.ColorKey);
        Assert.True(oscillator.IsModulated);
        Knob(editor.Oscillators[0].Section, "Wave_Position").Refresh();
        Assert.Equal("Brush.Track.Amber", Knob(editor.Oscillators[0].Section, "Wave_Position").ModulationColorKey);
        Assert.True(Knob(editor.Oscillators[0].Section, "Wave_Position").IsModulationHighlighted);

        // Ein Modulator der Leiste ist selbst eine Quelle zum Ziehen.
        SoundModuleViewModel filter = editor.SignalPath.Modules.First(module => module.Id == "filter1");
        editor.Change("test.filter", sound => sound.Filters[0].IsEnabled = true);
        Knob(filter.Section, "Wave_Cutoff").AcceptModulation(((ModulatorSetViewModel)Tab(editor, "envelopes").Content).Items[0]);
        Assert.Contains(editor.Sound.Matrix, candidate => candidate.Source == WaveModSource.Envelope2 && candidate.Destination == WaveModDestination.Filter1Cutoff);
        Assert.Equal("Brush.Track.Amber", Assert.Single(filter.Modulations).ColorKey);
    }

    [Fact]
    public void EffectsPage_HasTheSourceRow_AndSharesDelayTimeWithItsDivision()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        WaveEditorViewModel editor = OpenEditor(main);
        Assert.False(editor.ShowsSourceRow);
        editor.IsEffectsPage = true;
        Assert.True(editor.ShowsSourceRow);
        Assert.Equal(20, editor.EffectSources.Count);

        MonoSectionViewModel delay = editor.EffectSections.Single(section => section.LayoutKey == "Wave_FxDelay");
        MonoSharedSlotViewModel time = delay.AllControls.OfType<MonoSharedSlotViewModel>().Single();
        editor.Change("test.delay", sound =>
        {
            sound.Effects.Delay.IsEnabled = true;
            sound.Effects.Delay.IsTempoSynced = false;
        });
        Assert.Equal("Wave_DelayTime", time.Current.LabelKey);
        editor.Change("test.sync", sound => sound.Effects.Delay.IsTempoSynced = true);
        Assert.Equal("Wave_DelayDivision", time.Current.LabelKey);

        // Eine Quelle auf den Mix ziehen.
        MonoKnobViewModel mix = (MonoKnobViewModel)delay.AllControls.First(control => control.LabelKey == "Wave_FxMix");
        ModulationSourceChipViewModel wheel = editor.EffectSources.First(chip => chip.SourceId == (int)WaveModSource.ModWheel);
        mix.AcceptModulation(wheel);
        Assert.Contains(editor.Sound.Matrix, slot => slot.Source == WaveModSource.ModWheel && slot.Destination == WaveModDestination.FxDelay);
        Assert.Equal("Brush.Track.Orange", mix.ModulationColorKey);
        Assert.True(wheel.IsUsed);
    }

    [Fact]
    public void LfoRate_AndDivision_ShareOnePlace()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        WaveEditorViewModel editor = OpenEditor(main);
        MonoSectionViewModel lfo = editor.Modulation.Lfos[0].Section;
        MonoSharedSlotViewModel rate = lfo.AllControls.OfType<MonoSharedSlotViewModel>().Single();
        editor.Change("test.sync", sound => sound.Lfos[0].IsTempoSynced = false);
        Assert.Equal("Wave_LfoRate", rate.Current.LabelKey);
        Assert.True(((MonoKnobViewModel)rate.Primary).IsModulatable);
        editor.Change("test.sync", sound => sound.Lfos[0].IsTempoSynced = true);
        Assert.Equal("Wave_LfoDivision", rate.Current.LabelKey);

        MonoControlViewModel retrigger = lfo.AllControls.First(control => control.LabelKey == "Wave_LfoRetrigger");
        editor.Change("test.voice", sound => sound.Lfos[0].IsPerVoice = false);
        Assert.Equal("Poly_ReasonLfoNotPerVoice", retrigger.InactiveReason);
        retrigger.FixCommand.Execute(null);
        Assert.True(editor.Sound.Lfos[0].IsPerVoice);
    }

    [Fact]
    public void FilterPicture_FollowsTypeAndResonance()
    {
        WaveFilterSettings filter = new() { IsEnabled = true, Type = WaveFilterType.Ladder24, CutoffHz = 1_000.0, Resonance = 0.0 };
        Assert.InRange(WaveModuleVisuals.FilterDecibels(filter, 250.0), -0.5, 0.1);
        Assert.InRange(WaveModuleVisuals.FilterDecibels(filter, 4_000.0), -49.0, -47.0);
        filter.Type = WaveFilterType.Ladder12;
        Assert.InRange(WaveModuleVisuals.FilterDecibels(filter, 4_000.0), -25.0, -23.0);
        filter.Resonance = 1.0;
        Assert.True(WaveModuleVisuals.FilterDecibels(filter, 1_000.0) > 10.0);

        // Multimode stufenlos: Hochpass dämpft die Tiefen.
        filter.Type = WaveFilterType.Multimode;
        filter.Resonance = 0.0;
        filter.Morph = 2.0;
        Assert.True(WaveModuleVisuals.FilterDecibels(filter, 100.0) < -30.0);

        // Aus: flach und ohne Griff.
        filter.IsEnabled = false;
        ModuleVisualData off = WaveModuleVisuals.Filter(filter);
        Assert.Null(off.Marker);
        Assert.Single(off.Points.Select(point => Math.Round(point.Y, 6)).Distinct());
    }

    [Fact]
    public void Window_OpensAsLargeAsPoly()
    {
        using MainViewModel main = CreateMainViewModel();
        WaveEditorViewModel editor = OpenEditor(main);
        main.Complexity.SetAll(ComplexityLevel.Standard);
        InstrumentEditorViewModel window = main.InstrumentEditors.Single(candidate => ReferenceEquals(candidate.WaveEditor, editor));
        Assert.Contains("Wave|Sound", window.LayoutScope, StringComparison.Ordinal);
        TrackDefinition definition = window.Track.Runtime.Definition;
        Assert.Equal(InstrumentEditorWindowState.PolyDefaultWidth, definition.InstrumentEditor.Width);
        Assert.Equal(InstrumentEditorWindowState.PolyDefaultHeight, definition.InstrumentEditor.Height);
    }

    [Fact]
    public void PadAxisChips_CreatePadSlots_ThatShowInTheirColumn_AtMostThreePerAxis()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        WaveEditorViewModel editor = OpenEditor(main);
        ClearMatrix(editor);
        PadModulationTabViewModel pad = (PadModulationTabViewModel)Tab(editor, "pad").Content;
        ModulationSourceChipViewModel padX = pad.AxisGroups[0].Source!;
        Assert.Equal("Brush.Track.Blue", padX.ColorKey);
        Assert.Equal((int)WaveModSource.PadX, padX.SourceId);

        SoundModuleViewModel filter = editor.SignalPath.Modules.First(module => module.Id == "filter1");
        editor.Change("test.filter", sound => sound.Filters[0].IsEnabled = true);
        MonoKnobViewModel[] knobs = [.. filter.Section.AllControls.OfType<MonoKnobViewModel>().Where(knob => knob.CanAcceptModulation).Take(4)];
        Assert.Equal(4, knobs.Length);
        knobs[0].AcceptModulation(padX);
        Assert.Single(editor.Sound.Matrix.Where(slot => slot.Source == WaveModSource.PadX && slot.IsActive));
        Assert.False(pad.AxisGroups[0].Assignments[0].IsEmpty);
        Assert.True(padX.IsUsed);
        knobs[1].AcceptModulation(padX);
        knobs[2].AcceptModulation(padX);
        knobs[3].AcceptModulation(padX);
        Assert.Equal(3, editor.Sound.Matrix.Count(slot => slot.Source == WaveModSource.PadX && slot.IsActive));
        Assert.All(pad.AxisGroups[0].Assignments, assignment => Assert.False(assignment.IsEmpty));
    }

    private static ModulationTabViewModel Tab(WaveEditorViewModel editor, string id) => editor.ModulationStrip.Tabs.First(tab => tab.Id == id);

    private static ModulatorViewModel Lfo(WaveEditorViewModel editor, int number) => (ModulatorViewModel)Tab(editor, "lfo" + number.ToString(CultureInfo.InvariantCulture)).Content;

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label)
        => (MonoKnobViewModel)section.AllControls.First(control => control.LabelKey == label);

    private static void ClearMatrix(WaveEditorViewModel editor)
    {
        foreach (WaveMatrixSlotViewModel slot in editor.Modulation.Slots)
        {
            slot.RemoveCommand.Execute(null);
        }

        Assert.All(editor.Sound.Matrix, slot => Assert.False(WaveModulationViewModel.IsUsed(slot)));
    }

    private static WaveEditorViewModel OpenEditor(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Wavetable, "wave.wide-saw", string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).WaveEditor!;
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
