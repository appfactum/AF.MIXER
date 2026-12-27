using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Kompakte Oberfläche von AF Mono (Variante B): Signalweg, Gruppen in Mixer und Filter, Sperren und Modulationsleiste.</summary>
public sealed class MonoModulesTests
{
    private static readonly string[] ModuleIds = ["osc1", "osc2", "osc3", "mixer", "filter", "filterEnv", "amp", "play", "vocoder", "output"];
    private static readonly string[] TabIds = ["lfo1", "lfo2", "modmix", "performance", "matrix", "voice", "pad", "padmode", "morph"];

    [Fact]
    public void SignalPath_HasTenModules_WithTwoPrimaryControlsAndAPicture()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        MonoEditorViewModel editor = OpenEditor(main);
        Assert.True(editor.ShowsSoundPage);
        SignalPathViewModel path = editor.SignalPath;
        Assert.Equal(ModuleIds, path.Modules.Select(module => module.Id));
        Assert.Equal("osc1", path.SelectedModule?.Id);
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
            Assert.NotEqual(ModuleVisualKind.None, module.Visual.Kind);
        });

        // Charakter und Steilheit im Kopf des Filters; Quellen zum Ziehen in der Farbe ihrer Gruppe.
        SoundModuleViewModel filter = Module(editor, "filter");
        Assert.Equal(["Mono_FilterCharacter", "Mono_FilterSlope"], filter.HeadControls.Select(control => control.LabelKey));
        Assert.DoesNotContain(filter.Section.AllControls, control => control.LabelKey == "Mono_FilterCharacter");
        Assert.Equal((int)MonoModulationSource.Oscillator3, ((ModulationSourceChipViewModel)Module(editor, "osc3").DragSource!).SourceId);
        Assert.Equal("Brush.Track.Teal", Module(editor, "osc3").DragSource!.ColorKey);
        Assert.Equal("Brush.Track.Teal", Module(editor, "mixer").DragSource!.ColorKey);
        Assert.Equal("Brush.Track.Amber", Module(editor, "filterEnv").DragSource!.ColorKey);
        Assert.Equal("Brush.Track.Amber", Module(editor, "amp").DragSource!.ColorKey);
        Assert.False(Module(editor, "play").HasDragSource);

        // Bilder folgen dem Klang.
        Assert.Equal(5, Module(editor, "mixer").Visual.Bars.Count);
        Assert.True(filter.Visual.HasMarker);
        int version = filter.Visual.Version;
        ((MonoKnobViewModel)filter.PrimaryControls[0]).Position = 0.3;
        Assert.True(filter.Visual.Version > version);
        Assert.Equal(PolyModuleVisuals.PositionOf(editor.Sound.FilterCutoffHz), filter.Visual.Marker.X, 6);

        InstrumentEditorViewModel window = main.InstrumentEditors.Single(candidate => ReferenceEquals(candidate.MonoEditor, editor));
        Assert.Contains("Mono|Sound", window.LayoutScope, StringComparison.Ordinal);
        editor.IsPresetsPage = true;
        Assert.Contains("Mono|Presets", window.LayoutScope, StringComparison.Ordinal);
    }

    [Fact]
    public void MixerAndFilter_ShowFixedGroupsOnlyInExpert()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        MonoEditorViewModel editor = OpenEditor(main);
        SoundModuleViewModel mixer = Module(editor, "mixer");
        SoundModuleViewModel filter = Module(editor, "filter");
        Assert.False(mixer.ShowsGroups);
        Assert.Equal(10, mixer.DetailControls.Count);
        Assert.False(filter.ShowsGroups);
        Assert.Equal(
            ["Mono_Cutoff", "Mono_Resonance", "Mono_FilterDrive", "Mono_EnvelopeAmount", "Mono_KeyTracking", "Mono_HighPassCutoff", "Mono_HighPassResonance", "Mono_MultimodeMorph"],
            filter.DetailControls.Select(control => control.LabelKey));

        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.True(mixer.ShowsGroups);
        Assert.Equal(["Mono_GroupSources", "Mono_GroupColoring"], mixer.Groups.Select(group => group.Title));
        Assert.Equal(["Mono_Osc1Level", "Mono_Osc2Level", "Mono_Osc3Level", "Mono_SubLevel", "Mono_SubMode", "Mono_NoiseLevel", "Mono_NoiseColor"],
            mixer.DetailControls.Select(control => control.LabelKey));
        mixer.SelectGroup(mixer.Groups[1]);
        Assert.Equal(["Mono_Ring", "Mono_Feedback", "Mono_MixerDrive", "Mono_Bleed"], mixer.DetailControls.Select(control => control.LabelKey));

        Assert.True(filter.ShowsGroups);
        Assert.Equal(["Mono_GroupLowPass", "Mono_GroupCharacter"], filter.Groups.Select(group => group.Title));
        Assert.Equal(6, filter.DetailControls.Count);
        filter.SelectGroup(filter.Groups[1]);
        Assert.Equal(["Mono_HighPassCutoff", "Mono_HighPassResonance", "Mono_MultimodeMorph", "Mono_DualMode", "Mono_Spacing"], filter.DetailControls.Select(control => control.LabelKey));
        Assert.All(editor.SignalPath.Modules, module => Assert.True(module.DetailControls.Count <= SoundModuleViewModel.MaxDetailControls));
    }

    [Fact]
    public void InactiveControls_StayLocked_WithReasonAndOneClickFix()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        MonoEditorViewModel editor = OpenEditor(main);
        editor.Change("test.setup", sound =>
        {
            sound.SubOscillatorLevel = 0.0;
            sound.NoiseLevel = 0.0;
            sound.FilterCharacter = FilterCharacter.Curtis;
            sound.DualFilterMode = DualFilterMode.Off;
            sound.Oscillators[0].Shape = 2.0;
            sound.GlideMode = GlideMode.Off;
            sound.PadReleaseBehavior = PadReleaseBehavior.Hold;
        });
        MonoSectionViewModel mixer = Module(editor, "mixer").Section;
        MonoSectionViewModel filter = Module(editor, "filter").Section;

        // Sub und Rauschen auf 0 %: Art und Farbe bleiben stehen, gesperrt, mit Grund und Lösung.
        MonoControlViewModel subMode = Control(mixer, "Mono_SubMode");
        Assert.Contains(subMode, mixer.VisibleControls);
        Assert.True(subMode.IsLocked);
        Assert.Equal("Mono_ReasonSubSilent", subMode.InactiveReason);
        Assert.Equal("Mono_FixSubLevel", subMode.FixText);
        subMode.FixCommand.Execute(null);
        Assert.Equal(0.5, editor.Sound.SubOscillatorLevel, 6);
        Assert.False(subMode.IsLocked);
        MonoControlViewModel noiseColor = Control(mixer, "Mono_NoiseColor");
        Assert.Equal("Mono_ReasonNoiseSilent", noiseColor.InactiveReason);
        noiseColor.FixCommand.Execute(null);
        Assert.Equal(0.3, editor.Sound.NoiseLevel, 6);

        // Steilheit und Dual nur beim Ladder, Hochpass nur beim MS, Übergang nur bei Multimode, Abstand nur mit Dual.
        MonoControlViewModel slope = editor.FilterHead[1];
        Assert.True(slope.IsLocked);
        Assert.Equal("Mono_ReasonNotLadder", slope.InactiveReason);
        Assert.Equal("Mono_ReasonNotLadder", Control(filter, "Mono_DualMode").InactiveReason);
        Assert.Equal("Mono_ReasonNotMs", Control(filter, "Mono_HighPassCutoff").InactiveReason);
        Assert.Equal("Mono_ReasonNotMs", Control(filter, "Mono_HighPassResonance").InactiveReason);
        MonoControlViewModel morph = Control(filter, "Mono_MultimodeMorph");
        Assert.Equal("Mono_ReasonNotMultimode", morph.InactiveReason);
        morph.FixCommand.Execute(null);
        Assert.Equal(FilterCharacter.Multimode, editor.Sound.FilterCharacter);
        Assert.False(morph.IsLocked);
        slope.FixCommand.Execute(null);
        Assert.Equal(FilterCharacter.Ladder, editor.Sound.FilterCharacter);
        Assert.False(slope.IsLocked);
        MonoControlViewModel spacing = Control(filter, "Mono_Spacing");
        Assert.Equal("Mono_ReasonDualOff", spacing.InactiveReason);
        Assert.Equal("Mono_FixDual", spacing.FixText);
        spacing.FixCommand.Execute(null);
        Assert.Equal(DualFilterMode.ParallelStereo, editor.Sound.DualFilterMode);
        Assert.False(spacing.IsLocked);

        // Pulsbreite nur mit Rechteck- oder Pulsanteil in der Form.
        MonoControlViewModel pulseWidth = Control(Module(editor, "osc1").Section, "Mono_PulseWidth");
        Assert.True(pulseWidth.IsLocked);
        Assert.Equal("Mono_ReasonNoPulse", pulseWidth.InactiveReason);
        pulseWidth.FixCommand.Execute(null);
        Assert.Equal(3.0, editor.Sound.Oscillators[0].Shape);
        Assert.False(pulseWidth.IsLocked);

        // Glide aus: Zeit gesperrt (Lösung „immer“); Kurve und „gleitet“ brauchen dazu eine Zeit über 0.
        MonoSectionViewModel play = Module(editor, "play").Section;
        MonoControlViewModel glideTime = Control(play, "Mono_GlideTime");
        Assert.Equal("Mono_ReasonGlideModeOff", glideTime.InactiveReason);
        glideTime.FixCommand.Execute(null);
        Assert.Equal(GlideMode.Always, editor.Sound.GlideMode);
        editor.Change("test.glide", sound => sound.GlideMilliseconds = 0.0);
        MonoControlViewModel curve = Control(play, "Mono_GlideCurve");
        Assert.Equal("Mono_ReasonGlideOff", curve.InactiveReason);
        Assert.Equal("Mono_ReasonGlideOff", Control(Module(editor, "osc2").Section, "Mono_Glides").InactiveReason);
        curve.FixCommand.Execute(null);
        Assert.Equal(80.0, editor.Sound.GlideMilliseconds, 6);
        Assert.False(curve.IsLocked);

        // Pad hält: Federn gesperrt.
        MonoControlViewModel spring = Control(editor.Modulation.Sections.Single(section => section.LayoutKey == "Mono_PadSettings"), "Mono_PadSpring");
        Assert.Equal("Poly_ReasonPadHolds", spring.InactiveReason);
        spring.FixCommand.Execute(null);
        Assert.Equal(PadReleaseBehavior.SpringToCenter, editor.Sound.PadReleaseBehavior);
    }

    [Fact]
    public void SilentOscillator_IsNotLocked_ButSaysMuted()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        MonoEditorViewModel editor = OpenEditor(main);
        editor.Change("test.levels", sound =>
        {
            sound.Oscillators[0].Level = 0.8;
            sound.Oscillators[2].Level = 0.0;
            sound.Oscillators[2].Shape = 3.0;
        });
        SoundModuleViewModel oscillator3 = Module(editor, "osc3");
        Assert.False(oscillator3.IsLocked);
        Assert.True(oscillator3.HasStatus);
        Assert.Equal("Mono_Muted", oscillator3.StatusText);
        Assert.All(oscillator3.Section.VisibleControls, control => Assert.False(control.IsLocked));
        Assert.False(Module(editor, "osc1").HasStatus);

        editor.Change("test.level", sound => sound.Oscillators[2].Level = 0.4);
        Assert.False(oscillator3.HasStatus);
    }

    [Fact]
    public void ModulationStrip_HasItsTabs_BusesInStandardAndTheMatrixInExpert()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        MonoEditorViewModel editor = OpenEditor(main);
        ModulationStripViewModel strip = editor.ModulationStrip;
        Assert.Equal(TabIds, strip.Tabs.Select(tab => tab.Id));
        Assert.Equal(TabIds, strip.VisibleTabs.Select(tab => tab.Id));
        Assert.Equal("lfo1", strip.SelectedTab?.Id);

        // Farben der Quellengruppen.
        Assert.Equal("Brush.Track.Violet", Tab(editor, "lfo1").ColorKey);
        Assert.Equal("Brush.Track.Violet", Tab(editor, "lfo2").ColorKey);
        Assert.Equal("Brush.Track.Teal", Tab(editor, "modmix").ColorKey);
        Assert.Equal("Brush.Track.Orange", Tab(editor, "performance").ColorKey);
        Assert.Equal("Brush.Track.Blue", Tab(editor, "pad").ColorKey);

        // Mod-Mix · Rad: eigener Reiter mit Osz 3 und Rauschen als weitere Quellen; Spielhilfen mit sieben Quellen.
        ModulatorViewModel modMix = (ModulatorViewModel)Tab(editor, "modmix").Content;
        Assert.Equal((int)MonoModulationSource.ModMix, modMix.SourceId);
        Assert.Equal([(int)MonoModulationSource.Oscillator3, (int)MonoModulationSource.Noise], modMix.ExtraSources.Select(chip => chip.SourceId));
        Assert.All(modMix.ExtraSources, chip => Assert.Equal("Brush.Track.Teal", chip.ColorKey));
        Assert.Equal(["Mono_ModMixNoise", "Mono_WheelPitch", "Mono_WheelFilter"], modMix.Section.VisibleControls.Select(control => control.LabelKey));
        ModulationGroupViewModel performance = (ModulationGroupViewModel)Tab(editor, "performance").Content;
        Assert.Equal(7, performance.Sources.Count);
        Assert.All(performance.Sources, chip => Assert.Equal("Brush.Track.Orange", chip.ColorKey));

        // Standard: „Busse“ mit den zwei Bussen; Experte: „Matrix“ mit allen zehn Plätzen.
        ModulationTabViewModel matrixTab = Tab(editor, "matrix");
        ModulationMatrixViewModel matrix = (ModulationMatrixViewModel)matrixTab.Content;
        Assert.Equal("Mono_TabBuses", matrixTab.Title);
        Assert.Equal(2, matrix.VisibleSlots.Count);
        Assert.Equal(MonoSynthParameters.ModulationSlotCount, matrix.Slots.Count);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Equal("Mono_TabMatrix", matrixTab.Title);
        Assert.Equal("Help_Mono_TabMatrix", matrixTab.HelpKey);
        Assert.Equal(10, matrix.VisibleSlots.Count);
        Assert.Same(editor.Modulation.AllSlots[0], matrix.VisibleSlots[0]);

        // Pad-Ziele und Morph-Ecken (außerhalb von Morph gesperrt, Lösung schaltet um).
        PadModulationTabViewModel pad = (PadModulationTabViewModel)Tab(editor, "pad").Content;
        Assert.Equal(3, pad.AxisGroups.Count);
        MorphCornersTabViewModel morph = (MorphCornersTabViewModel)Tab(editor, "morph").Content;
        editor.Change("test.assign", sound => sound.PadMode = PadMode.Assign);
        Assert.True(morph.IsLocked);
        morph.FixCommand.Execute(null);
        Assert.Equal(PadMode.Morph, editor.Sound.PadMode);
        Assert.Equal(4, morph.Corners.Count);
    }

    [Fact]
    public void AddModulation_UsesTheBusesInStandard_AndAllTenSlotsInExpert()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        MonoEditorViewModel editor = OpenEditor(main);
        ClearSlots(editor);
        SoundModuleViewModel filter = Module(editor, "filter");
        Assert.True(filter.ShowsAddModulation);
        Assert.False(filter.ShowsDragHint);

        filter.AddModulationCommand.Execute(null);
        Assert.Equal("matrix", editor.ModulationStrip.SelectedTab?.Id);
        Assert.Equal(0, editor.HighlightedSlot);
        Assert.Equal(MonoModulationDestination.Cutoff, editor.Sound.ModulationSlots[0].Destination);
        Assert.True(editor.Modulation.AllSlots[0].IsHighlighted);
        Assert.True(editor.Modulation.AllSlots[0].IsBus);

        // Eine Quelle ergänzen: die Verbindung erscheint unter „Bewegt von“ in der Farbe der Quelle.
        editor.Modulation.AllSlots[0].Source.Select((int)MonoModulationSource.FilterEnvelope);
        ModulationLinkViewModel link = Assert.Single(filter.Modulations);
        Assert.Equal("Brush.Track.Amber", link.ColorKey);
        MonoKnobViewModel cutoff = Knob(filter.Section, "Mono_Cutoff");
        cutoff.Refresh();
        Assert.Equal("Brush.Track.Amber", cutoff.ModulationColorKey);
        Assert.Equal("Brush.Track.Amber", editor.Modulation.AllSlots[0].ColorKey);

        // Der zweite Bus, dann ist im Standard-Modus Schluss.
        filter.AddModulationCommand.Execute(null);
        Assert.Equal(1, editor.HighlightedSlot);
        filter.AddModulationCommand.Execute(null);
        Assert.Equal(1, editor.HighlightedSlot);
        Assert.False(MonoModulationEditorViewModel.IsUsed(editor.Sound.ModulationSlots[2]));

        // Experte: die acht weiteren Plätze.
        main.Complexity.SetAll(ComplexityLevel.Expert);
        filter.AddModulationCommand.Execute(null);
        Assert.Equal(2, editor.HighlightedSlot);
        Assert.False(editor.Modulation.AllSlots[2].IsBus);
    }

    [Fact]
    public void Dragging_ASource_OntoAKnob_CreatesTheLink_AndPadTargetsShowAsMovedBy()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        MonoEditorViewModel editor = OpenEditor(main);
        ClearSlots(editor);
        SoundModuleViewModel filter = Module(editor, "filter");
        MonoKnobViewModel cutoff = Knob(filter.Section, "Mono_Cutoff");

        // LFO 1 der Leiste ist selbst eine Quelle zum Ziehen.
        ModulatorViewModel lfo1 = (ModulatorViewModel)Tab(editor, "lfo1").Content;
        cutoff.AcceptModulation(lfo1);
        MonoModulationSlot slot = editor.Sound.ModulationSlots[0];
        Assert.Equal((MonoModulationSource.Lfo1, MonoModulationDestination.Cutoff, 0.5), (slot.Source, slot.Destination, slot.Amount));
        Assert.Equal("Brush.Track.Violet", cutoff.ModulationColorKey);
        Assert.True(cutoff.IsModulationHighlighted);
        Assert.Equal("Brush.Track.Violet", Assert.Single(lfo1.Targets).ColorKey);
        Assert.True(Tab(editor, "lfo1").IsUsed);

        // Zum zweiten Mal dieselbe Verbindung: kein neuer Platz. Tonhöhe beginnt mit einem Achtel.
        cutoff.AcceptModulation(lfo1);
        Assert.False(MonoModulationEditorViewModel.IsUsed(editor.Sound.ModulationSlots[1]));
        MonoKnobViewModel semitone = Knob(Module(editor, "osc2").Section, "Mono_Semitone");
        semitone.AcceptModulation(((ModulatorViewModel)Tab(editor, "modmix").Content).ExtraSources[0]);
        Assert.Equal((MonoModulationSource.Oscillator3, MonoModulationDestination.Oscillator2Pitch, 0.125),
            (editor.Sound.ModulationSlots[1].Source, editor.Sound.ModulationSlots[1].Destination, editor.Sound.ModulationSlots[1].Amount));

        // Ein Pad-Ziel auf die Resonanz erscheint unter „Bewegt von“ (blau); × entfernt es.
        editor.Modulation.PadAssignments[3].Destination.Select((int)MonoModulationDestination.Resonance);
        ModulationLinkViewModel padLink = filter.Modulations.Single(candidate => candidate.IsPadSource);
        Assert.Equal("Brush.Track.Blue", padLink.ColorKey);
        Assert.Equal("Mono_MonoModulationDestination_Resonance", padLink.DestinationName);
        padLink.SelectCommand.Execute(null);
        Assert.Equal("pad", editor.ModulationStrip.SelectedTab?.Id);
        Assert.True(Knob(filter.Section, "Mono_Resonance").IsModulationHighlighted);
        padLink.RemoveCommand.Execute(null);
        Assert.Equal(MonoModulationDestination.None, editor.Sound.PadAssignments[3].Destination);
        Assert.DoesNotContain(filter.Modulations, candidate => candidate.IsPadSource);
    }

    [Fact]
    public void LfoRate_AndDivision_ShareOnePlace_AndTheRateIsModulatable()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        MonoEditorViewModel editor = OpenEditor(main);
        MonoSectionViewModel lfo = editor.Modulation.Sections.Single(section => section.LayoutKey == "Mono_Lfo1");
        MonoSharedSlotViewModel rate = lfo.AllControls.OfType<MonoSharedSlotViewModel>().Single();
        editor.Change("test.sync", sound => sound.Lfo1.IsTempoSynced = false);
        Assert.Equal("Mono_LfoRate", rate.Current.LabelKey);
        Assert.True(((MonoKnobViewModel)rate.Primary).IsModulatable);
        editor.Change("test.sync", sound => sound.Lfo1.IsTempoSynced = true);
        Assert.Equal("Mono_LfoDivision", rate.Current.LabelKey);
    }

    [Fact]
    public void FilterPicture_FollowsCharacterSlopeAndHighPass()
    {
        MonoSynthParameters sound = new() { FilterCutoffHz = 1_000.0, FilterResonance = 0.0, FilterCharacter = FilterCharacter.Ladder, FilterSlope = LadderFilterSlope.FourPole };
        double steep = MonoModuleVisuals.FilterDecibels(sound, 4_000.0);
        sound.FilterSlope = LadderFilterSlope.TwoPole;
        double gentle = MonoModuleVisuals.FilterDecibels(sound, 4_000.0);
        Assert.True(steep < gentle - 10.0, $"24 dB {steep:0.0} vs 12 dB {gentle:0.0}");

        // MS: der Hochpass davor nimmt die Tiefen.
        sound.FilterCharacter = FilterCharacter.Ms;
        sound.HighPassCutoffHz = 400.0;
        Assert.True(MonoModuleVisuals.FilterDecibels(sound, 50.0) < -20.0);

        // Multimode auf Hochpass: Tiefen weg, Höhen bleiben.
        sound.FilterCharacter = FilterCharacter.Multimode;
        sound.MultimodeMorph = 2.0;
        Assert.True(MonoModuleVisuals.FilterDecibels(sound, 100.0) < -20.0);
        Assert.True(MonoModuleVisuals.FilterDecibels(sound, 10_000.0) > -3.0);

        // Resonanz hebt den Cutoff an.
        sound.FilterCharacter = FilterCharacter.Ladder;
        double flat = MonoModuleVisuals.FilterDecibels(sound, 1_000.0);
        sound.FilterResonance = 0.9;
        Assert.True(MonoModuleVisuals.FilterDecibels(sound, 1_000.0) > flat + 8.0);
    }

    [Fact]
    public void PadAxisChips_CreatePadTargets_OnTheirAxis_AndMorphLocksXAndY()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        MonoEditorViewModel editor = OpenEditor(main);
        ClearSlots(editor);
        PadModulationTabViewModel pad = (PadModulationTabViewModel)Tab(editor, "pad").Content;
        Assert.Equal(["X", "Y", "Z"], pad.AxisGroups.Select(group => group.AxisName));
        Assert.All(pad.AxisGroups, group => Assert.Equal("Brush.Track.Blue", group.Source!.ColorKey));
        ModulationSourceChipViewModel padY = pad.AxisGroups[1].Source!;

        // Pad Y auf die Resonanz: ein Pad-Ziel der Y-Achse (kein Platz in den Bussen), Tonhöhe mit einem Achtel.
        SoundModuleViewModel filter = Module(editor, "filter");
        Knob(filter.Section, "Mono_Resonance").AcceptModulation(padY);
        Assert.Equal((MonoModulationDestination.Resonance, 0.5), (editor.Sound.PadAssignments[3].Destination, editor.Sound.PadAssignments[3].Amount));
        Assert.All(editor.Sound.ModulationSlots, slot => Assert.False(MonoModulationEditorViewModel.IsUsed(slot)));
        Assert.True(padY.IsUsed);
        Assert.False(pad.AxisGroups[1].Assignments[0].IsEmpty);
        Assert.Contains(filter.Modulations, link => link.IsPadSource);
        Knob(filter.Section, "Mono_Resonance").AcceptModulation(padY);
        Assert.Equal(MonoModulationDestination.None, editor.Sound.PadAssignments[4].Destination);
        Knob(Module(editor, "osc2").Section, "Mono_Semitone").AcceptModulation(padY);
        Assert.Equal((MonoModulationDestination.Oscillator2Pitch, 0.125), (editor.Sound.PadAssignments[4].Destination, editor.Sound.PadAssignments[4].Amount));
        Knob(filter.Section, "Mono_Cutoff").AcceptModulation(padY);
        Knob(filter.Section, "Mono_FilterDrive").AcceptModulation(padY);
        Assert.NotEqual(MonoModulationDestination.FilterDrive, editor.Sound.PadAssignments[5].Destination);
        main.UndoCommand.Execute(null);
        Assert.Equal(MonoModulationDestination.None, editor.Sound.PadAssignments[5].Destination);

        // Morph mit vier Ecken: die Ziele von X und Y sind gesperrt (sie wirken dann nicht), Z bleibt.
        foreach (MonoMorphCornerViewModel corner in editor.Modulation.Corners)
        {
            corner.StoreCommand.Execute(null);
        }

        editor.Change("test.morph", sound => sound.PadMode = PadMode.Morph);
        Assert.Equal("Pad_ReasonMorphXY", editor.Modulation.PadAssignments[3].Destination.InactiveReason);
        Assert.True(editor.Modulation.PadAssignments[0].Amount.IsLocked);
        Assert.False(editor.Modulation.PadAssignments[6].Destination.IsLocked);
        editor.Modulation.PadAssignments[3].Destination.FixCommand.Execute(null);
        Assert.Equal(PadMode.Assign, editor.Sound.PadMode);
    }

    private static SoundModuleViewModel Module(MonoEditorViewModel editor, string id) => editor.SignalPath.Modules.First(module => module.Id == id);

    private static ModulationTabViewModel Tab(MonoEditorViewModel editor, string id) => editor.ModulationStrip.Tabs.First(tab => tab.Id == id);

    private static MonoControlViewModel Control(MonoSectionViewModel section, string label) => section.AllControls.First(control => control.LabelKey == label);

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label) => (MonoKnobViewModel)Control(section, label);

    private static void ClearSlots(MonoEditorViewModel editor)
    {
        foreach (MonoSlotViewModel slot in editor.Modulation.AllSlots)
        {
            slot.RemoveCommand.Execute(null);
        }

        Assert.All(editor.Sound.ModulationSlots, slot => Assert.False(MonoModulationEditorViewModel.IsUsed(slot)));
        editor.Change("test.pad", sound =>
        {
            foreach (PadAssignment assignment in sound.PadAssignments)
            {
                assignment.Destination = MonoModulationDestination.None;
            }
        });
    }

    private static MonoEditorViewModel OpenEditor(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).MonoEditor!;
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
        return main;
    }
}
