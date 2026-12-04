using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor von AF Poly (Etappe P5).</summary>
public sealed class PolyEditorTests
{
    [Fact]
    public void Levels_ShowMacrosPagesAndExpertControls()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        InstrumentEditorViewModel window = OpenWindow(main, track);
        PolyEditorViewModel editor = window.PolyEditor!;
        Assert.True(window.ShowsPolyEditor);
        Assert.False(window.ShowsParameterList);
        Assert.True(editor.IsBeginner);
        Assert.False(editor.ShowsPages);
        Assert.Equal(["brightness", "warmth", "motion", "width", "length", "space"], editor.BeginnerMacros.Select(macro => macro.Identifier));

        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.True(editor.ShowsSoundPage);
        Assert.True(editor.ShowsModelRow);
        Assert.Contains("Poly|Sound", window.LayoutScope, StringComparison.Ordinal);
        MonoSectionViewModel filter = Section(editor, "Mono_Filter");
        Assert.DoesNotContain(filter.VisibleControls, control => control.Label == "Poly_FilterType");
        Assert.Contains(filter.VisibleControls, control => control.Label == "Mono_Cutoff");

        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Contains(filter.VisibleControls, control => control.Label == "Poly_FilterType");
        editor.IsEffectsPage = true;
        Assert.True(editor.ShowsEffectsPage);
        Assert.False(editor.ShowsModelRow);
        Assert.Contains("Poly|Effects", window.LayoutScope, StringComparison.Ordinal);
    }

    [Fact]
    public void Knobs_ChangeTheSound_AndUndoRestoresIt()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        MonoKnobViewModel cutoff = Knob(Section(editor, "Mono_Filter"), "Mono_Cutoff");
        cutoff.Position = 0.5;
        double changed = editor.Sound.FilterCutoffHz;
        Assert.Equal(changed, PolySerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.FilterCutoffHz, 3);
        Assert.Equal(changed, ((PolyParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).FilterCutoffHz, 3);
        Assert.True(editor.IsEdited);

        main.UndoCommand.Execute(null);
        Assert.True(Math.Abs(editor.Sound.FilterCutoffHz - changed) > 1.0);

        cutoff.Position = 0.2;
        editor.RevertToPresetCommand.Execute(null);
        Assert.False(editor.IsEdited);
    }

    [Fact]
    public void ModelChips_SetTheSchoolOfTheShownLayer()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        Assert.Equal(["P-5", "JP-8", "OB-X", "JU-60"], editor.Models.Select(model => model.Name));
        Assert.True(editor.Models[0].IsSelected);
        Assert.False(string.IsNullOrEmpty(editor.Models[3].ToolTip));

        editor.Models.First(model => model.Model == PolyModel.Obx).SelectCommand.Execute(null);
        Assert.Equal(PolyModel.Obx, editor.Sound.Model);
        Assert.Equal(PolyFilterType.Sem, editor.Sound.FilterType);
        Assert.True(editor.Models.First(model => model.Model == PolyModel.Obx).IsSelected);

        // Beim JU-60 bleiben Oszillator 2 und die Modulation zwischen den Oszillatoren stehen, aber gesperrt (außer beim Experten).
        main.Complexity.SetAll(ComplexityLevel.Standard);
        editor.Models.First(model => model.Model == PolyModel.Ju60).SelectCommand.Execute(null);
        MonoSectionViewModel second = Section(editor, "Mono_Oscillator2");
        Assert.True(second.IsVisible);
        Assert.False(second.IsActive);
        Assert.Equal("Poly_ReasonOneOscillator", second.InactiveReason);
        Assert.All(second.VisibleControls, control => Assert.True(control.IsLocked, control.Label));
        Assert.Equal("Poly_ReasonOneOscillator", second.VisibleControls[0].InactiveReason);
        Assert.True(Section(editor, "Poly_BetweenOscillators").IsVisible);
        Assert.False(Section(editor, "Poly_BetweenOscillators").IsActive);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.True(Section(editor, "Mono_Oscillator2").IsActive);
        Assert.All(Section(editor, "Mono_Oscillator2").VisibleControls.Where(control => control.Label != "Mono_PulseWidth"), control => Assert.True(control.IsActive, control.Label));
    }

    [Fact]
    public void LayerB_CanBeAddedEditedAndRemoved()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        Assert.True(editor.IsLayerBEmpty);
        Assert.True(editor.IsLayerA);
        editor.IsLayerBShown = true;
        Assert.True(editor.IsLayerA, "an empty layer B cannot be shown");

        editor.AddLayerBCommand.Execute(null);
        Assert.False(editor.IsLayerBEmpty);
        Assert.True(editor.IsLayerBShown);
        Assert.Equal(PolyLayerMode.Dual, editor.Sound.LayerMode);

        // Regler bearbeiten jetzt Ebene B; Ebene A bleibt.
        double cutoffA = editor.Sound.FilterCutoffHz;
        Knob(Section(editor, "Mono_Filter"), "Mono_Cutoff").Position = 0.9;
        Assert.Equal(cutoffA, editor.Sound.FilterCutoffHz, 6);
        Assert.True(editor.Sound.LayerB!.FilterCutoffHz > cutoffA);
        editor.Models.First(model => model.Model == PolyModel.Ju60).SelectCommand.Execute(null);
        Assert.Equal(PolyModel.Ju60, editor.Sound.LayerB!.Model);
        Assert.Equal(PolyModel.P5, editor.Sound.Model);

        // Split auf der Klänge-Seite.
        MonoChoiceViewModel mode = (MonoChoiceViewModel)SoundSection(editor, "Poly_Layers").AllControls.First(control => control.Label == "Poly_LayerMode");
        mode.Select((int)PolyLayerMode.Split);
        Assert.Equal(PolyLayerMode.Split, editor.Sound.LayerMode);
        Assert.Contains(SoundSection(editor, "Poly_Layers").VisibleControls, control => control.Label == "Poly_SplitNote");

        editor.RemoveLayerBCommand.Execute(null);
        Assert.Null(editor.Sound.LayerB);
        Assert.True(editor.IsLayerA);
        Assert.Equal(PolyLayerMode.Off, editor.Sound.LayerMode);
    }

    [Fact]
    public void MatrixSlotsAndPadTargets_WriteTheMatrix()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        Assert.Equal(PolyParameters.MatrixSlotCount, editor.Slots.Count);
        PolySlotViewModel slot = editor.Slots[15];
        slot.Source.Select((int)PolyModSource.Lfo1);
        slot.Destination.Select((int)PolyModDestination.Cutoff);
        Assert.True(slot.IsActive);
        Assert.Equal(0.5, editor.Sound.Matrix[15].Amount, 6);
        slot.Amount.Position = 0.25;
        Assert.Equal(-0.5, editor.Sound.Matrix[15].Amount, 6);

        // Pad X → Resonanz legt einen Platz mit Pad-Quelle an.
        MonoPadAssignmentViewModel padX = editor.PadAssignments.First(assignment => assignment.Axis == PadAxis.X && assignment.AssignmentIndex % 3 == 2);
        padX.Destination.Select((int)PolyModDestination.Resonance);
        Assert.Contains(editor.Sound.Matrix, candidate => candidate.Source == PolyModSource.PadX && candidate.Destination == PolyModDestination.Resonance && candidate.Amount == 1.0);
        Assert.Equal(3, editor.PadAxisGroups.Count);
    }

    [Fact]
    public void VoiceDisplay_ShowsTheSoundingVoices()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        Assert.Equal(16, editor.VisibleVoices.Count);
        editor.RefreshLive();
        Assert.All(editor.VisibleVoices, voice => Assert.False(voice.IsSounding));
        Assert.Equal("Poly_VoicesSounding", editor.VoicesText);

        MonoChoiceViewModel count = (MonoChoiceViewModel)SoundSection(editor, "Poly_VoiceSettings").AllControls.First(control => control.Label == "Poly_VoiceCount");
        count.Select(2);
        Assert.Equal(32, editor.Sound.VoiceCount);
        Assert.Equal(32, editor.VisibleVoices.Count);
    }

    [Fact]
    public void OwnSounds_AreSavedInPresetsPoly()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-presets-" + Guid.NewGuid().ToString("N"));
        using MainViewModel main = CreateMainViewModel();
        main.PolyPresetLibrary.FolderPath = folder;
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        Knob(Section(editor, "Poly_Voices"), "Poly_Vintage").Position = 0.9;
        editor.Presets.SaveName = "Mein Poly";
        editor.Presets.SaveCategory = "Pad";
        editor.Presets.SaveCommand.Execute(null);
        Assert.Contains(main.PolyPresetLibrary.Presets, preset => preset.Name == "Mein Poly");
        Assert.True(Directory.EnumerateFiles(folder, "*.afpreset").Any());
        Assert.True(MainViewModel.PolyPresetFolderFor("Work").EndsWith(Path.Combine("Presets", "Poly"), StringComparison.Ordinal));
        TestFiles.DeleteDirectory(folder);
    }

    [Fact]
    public void EveryTextOfTheEditor_HasEnglishAndGermanText()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        List<string> needed = ["Edit_PolySound", "Poly_VoicesSounding", "Poly_AddLayerB", "Poly_RemoveLayerB", "Poly_LayerBEmptyHint", "Poly_LayerA", "Poly_LayerB", "Poly_Model",
            "Help_Poly_Pages", "Help_Poly_Models", "Help_Poly_LayerSwitch", "Help_Poly_VoiceDisplay", "Help_Poly_BeginnerMacros", "Help_Poly_Matrix", "Help_Poly_PadTargets",
            "Help_Poly_MorphCorners", "Help_MonoMacro_warmth"];
        foreach (MonoSectionViewModel section in editor.SynthSections.Concat(editor.ModulationSections).Concat(editor.EffectSections).Concat(editor.SoundSections))
        {
            needed.Add(section.Title);
            needed.Add(section.HelpKey);
            foreach (MonoControlViewModel control in section.AllControls.SelectMany(control => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : (MonoControlViewModel[])[control]))
            {
                needed.Add(control.Label);
                needed.Add(control.HelpKey);
                if (control is MonoChoiceViewModel choice)
                {
                    needed.AddRange(choice.OptionNames.Where(name => name.Contains('_', StringComparison.Ordinal)));
                }
            }

            editor.Models.First(model => model.Model == PolyModel.Ju60).SelectCommand.Execute(null);
        }

        needed.AddRange(["Mono_InactiveNote", "Mono_LockedName", "Mono_ReasonNotApplicable", "Mono_LockedTitle", "Mono_LockedClickHint"]);
        foreach (SoundModuleViewModel module in editor.SignalPath.Modules)
        {
            needed.Add(module.ShortTitle);
            needed.Add(module.Description);
        }

        foreach (ModulationTabViewModel tab in editor.ModulationStrip.Tabs)
        {
            needed.Add(tab.Title);
            needed.Add(tab.HelpKey);
        }

        needed.AddRange(["Poly_MatrixFull", "Mono_MatrixUsed", "Poly_DragSourceHint", "Mono_ReasonNotMorph", "Mono_FixMorph", "Poly_Slope12", "Poly_Slope24", "Poly_MovedBy",
            "Poly_MovedByNothing", "Poly_AddModulation", "Poly_AddTarget", "Poly_TargetsOf", "Poly_DragOntoKnob", "Poly_NoModulationTargets", "Poly_PageSound",
            "Help_Poly_SignalPath", "Help_Poly_Detail", "Help_Poly_ModulationStrip", "Help_Poly_MovedBy", "Help_Poly_AddModulation", "Help_Poly_DragSource", "Wave_ModMore",
            "Wave_ModLess", "Wave_ModInvert", "Wave_ModRemove", "Mono_ModulationNote", "Poly_SignalPathTitle", "Poly_ModulationTitle", "Poly_AddLayerBShort", "Poly_Layer",
            "Mono_MatrixClear", "Mono_PadPlays", "Help_Mono_PadPlays", "Help_Poly_Matrix", "Help_Poly_PadTargets", "Help_Poly_MorphCorners", "Help_Poly_Pages"]);
        needed.AddRange(LockTexts);
        foreach (PolySlotViewModel slot in editor.Slots.Take(1))
        {
            needed.AddRange(slot.Source.OptionNames);
            needed.AddRange(slot.Destination.OptionNames);
            needed.Add(slot.Source.HelpKey);
        }

        string folder = RepositoryFolder();
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            foreach (string key in needed.Distinct())
            {
                Assert.True(keys.Contains(key), $"{file}: {key}");
            }
        }
    }

    // Gründe und Lösungen aller Bedingungen von AF Poly.
    private static readonly string[] LockTexts =
    [
        "Poly_ReasonOneOscillator", "Poly_ReasonPulseOff", "Poly_FixPulseOn", "Poly_ReasonSemOnly", "Poly_FixSemFilter", "Poly_ReasonUnisonOne", "Poly_FixUnisonTwo",
        "Poly_ReasonGlideOff", "Poly_FixGlideOn", "Poly_ReasonLfoNotPerVoice", "Poly_FixLfoPerVoice", "Poly_ReasonMpeOff", "Poly_FixMpeOn", "Poly_ReasonPadHolds", "Poly_FixPadSpring",
        "Poly_ReasonChorusOff", "Poly_FixChorusOn", "Poly_ReasonDelayOff", "Poly_FixDelayOn", "Poly_ReasonReverbOff", "Poly_FixReverbOn", "Poly_ReasonNoLayerB", "Poly_FixAddLayerB",
        "Poly_ReasonNotSplit", "Poly_FixSplit", "Poly_ReasonLayersOff", "Poly_FixDual",
    ];

    [Fact]
    public void InactiveControls_StayInPlace_AreLocked_AndOfferTheFix()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Standard);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        MonoSectionViewModel second = Section(editor, "Mono_Oscillator2");
        Knob(second, "Poly_Pulse").Position = 0.0;
        MonoKnobViewModel width = Knob(second, "Mono_PulseWidth");
        Assert.Contains(width, second.VisibleControls);
        Assert.False(width.IsActive);
        Assert.True(width.IsLocked);
        Assert.Equal("Poly_ReasonPulseOff", width.InactiveReason);
        Assert.Equal("Mono_InactiveNote", width.InactiveNote);
        Assert.Equal("Mono_LockedName", width.LockedName);
        Assert.True(width.HasFix);
        Assert.Equal("Poly_FixPulseOn", width.FixText);

        // Gesperrt: Änderungen kommen nicht an.
        double before = editor.Sound.Oscillators[1].PulseWidth;
        width.Position = 0.9;
        Assert.Equal(before, editor.Sound.Oscillators[1].PulseWidth, 6);

        // Erklärung aufklappen, Lösung anwenden: Puls auf 50 %, der Regler wirkt wieder, die Erklärung schließt.
        width.IsExplanationOpen = true;
        Assert.True(width.IsExplanationOpen);
        width.FixCommand.Execute(null);
        Assert.Equal(0.5, editor.Sound.Oscillators[1].Pulse, 6);
        Assert.True(width.IsActive);
        Assert.False(width.IsExplanationOpen);
        Assert.Equal(string.Empty, width.InactiveNote);
        width.IsExplanationOpen = true;
        Assert.False(width.IsExplanationOpen, "an active control has nothing to explain");

        main.UndoCommand.Execute(null);
        Assert.Equal(0.0, editor.Sound.Oscillators[1].Pulse, 6);
        Assert.True(width.IsLocked);
    }

    [Fact]
    public void EveryLevel_HasAFixedSetOfControls_WhateverTheSound()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        foreach (ComplexityLevel level in (ComplexityLevel[])[ComplexityLevel.Standard, ComplexityLevel.Expert])
        {
            main.Complexity.SetAll(level);
            string expected = Shape(editor);
            List<Action> changes =
            [
                .. editor.Models.Select(model => (Action)(() => model.SelectCommand.Execute(null))),
                () => Toggle(editor, "Wave_Lfo1", "Wave_LfoSync").IsChecked = true,
                () => Knob(Section(editor, "Poly_Voices"), "Wave_Unison").Position = 0.5,
                () => Knob(Section(editor, "Poly_Voices"), "Mono_GlideTime").Position = 0.3,
                () => Knob(Section(editor, "Mono_Oscillator1"), "Poly_Pulse").Position = 0.0,
                () => Toggle(editor, "Wave_FxDelay", "Wave_FxOn").IsChecked = !editor.Sound.Effects.Delay.IsEnabled,
                () => Toggle(editor, "Wave_FxReverb", "Wave_FxOn").IsChecked = !editor.Sound.Effects.Reverb.IsEnabled,
                () => editor.EffectSections[0].AllControls.OfType<MonoChoiceViewModel>().First().Select((int)PolyChorusMode.Off),
                () => Toggle(editor, "Wave_Mpe", "Wave_Mpe").IsChecked = true,
                () => editor.AddLayerBCommand.Execute(null),
                () => ((MonoChoiceViewModel)SoundSection(editor, "Poly_Layers").AllControls[0]).Select((int)PolyLayerMode.Split),
                () => editor.RemoveLayerBCommand.Execute(null),
            ];
            foreach (Action change in changes)
            {
                change();
                Assert.Equal(expected, Shape(editor));
            }
        }
    }

    [Fact]
    public void SharedSlot_ShowsRateOrDivision_AndEffectsLockWhileOff()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = PolyTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Standard);
        PolyEditorViewModel editor = OpenWindow(main, track).PolyEditor!;
        MonoSectionViewModel lfo = Section(editor, "Wave_Lfo1");
        MonoSharedSlotViewModel slot = Assert.Single(lfo.VisibleControls.OfType<MonoSharedSlotViewModel>());
        int count = lfo.VisibleControls.Count;
        Assert.Equal("Wave_LfoRate", slot.Current.Label);
        Toggle(editor, "Wave_Lfo1", "Wave_LfoSync").IsChecked = true;
        Assert.Equal("Wave_LfoDivision", slot.Current.Label);
        Assert.Equal("Wave_LfoDivision", slot.Label);
        Assert.Equal(count, lfo.VisibleControls.Count);

        // Delay aus: alle Regler außer dem Schalter gesperrt, auch der geteilte Platz Zeit/Takt.
        MonoSectionViewModel delay = editor.EffectSections.First(section => section.LayoutKey == "Wave_FxDelay");
        MonoToggleViewModel on = (MonoToggleViewModel)delay.AllControls[0];
        on.IsChecked = false;
        Assert.True(on.IsActive);
        Assert.All(delay.VisibleControls.Skip(1), control => Assert.True(control.IsLocked, control.Label));
        MonoSharedSlotViewModel time = delay.AllControls.OfType<MonoSharedSlotViewModel>().Single();
        Assert.True(time.Current.IsLocked);
        Assert.Equal("Poly_ReasonDelayOff", time.Current.InactiveReason);
        double before = editor.Sound.Effects.Delay.TimeMilliseconds;
        ((MonoKnobViewModel)time.Primary).Position = 0.9;
        Assert.Equal(before, editor.Sound.Effects.Delay.TimeMilliseconds, 6);
        time.Current.FixCommand.Execute(null);
        Assert.True(editor.Sound.Effects.Delay.IsEnabled);
        Assert.True(time.Current.IsActive);

        // Ebene B fehlt: der Modus nennt die Lösung „Ebene B anlegen“.
        MonoControlViewModel mode = SoundSection(editor, "Poly_Layers").AllControls[0];
        Assert.Equal("Poly_FixAddLayerB", mode.FixText);
        mode.FixCommand.Execute(null);
        Assert.NotNull(editor.Sound.LayerB);
        Assert.Equal(PolyLayerMode.Dual, editor.Sound.LayerMode);
    }

    // Stufe, Zahl und Art der Bedienelemente aller Kästen, ihre Sichtbarkeit – ohne Werte.
    private static string Shape(PolyEditorViewModel editor)
        => string.Join("|", editor.SynthSections.Concat(editor.ModulationSections).Concat(editor.EffectSections).Concat(editor.SoundSections)
            .Select(section => section.LayoutKey + ":" + section.IsVisible + ":" + string.Join(",", section.VisibleControls.Select(control => control.GetType().Name))));

    private static MonoToggleViewModel Toggle(PolyEditorViewModel editor, string sectionKey, string label)
        => (MonoToggleViewModel)editor.SynthSections.Concat(editor.ModulationSections).Concat(editor.EffectSections)
            .First(section => section.LayoutKey == sectionKey).AllControls.First(control => control.Label == label);

    private static string RepositoryFolder()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.resx")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        if (folder is null)
        {
            string sibling = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "afmixer"));
            folder = File.Exists(Path.Combine(sibling, "src", "AF.Mixer.App", "Resources", "Strings.resx")) ? sibling : null;
        }

        return folder ?? throw new InvalidOperationException("Repository nicht gefunden.");
    }

    private static MonoSectionViewModel Section(PolyEditorViewModel editor, string titleKey)
        => editor.SynthSections.Concat(editor.ModulationSections).First(section => section.LayoutKey == titleKey);

    private static MonoSectionViewModel SoundSection(PolyEditorViewModel editor, string titleKey)
        => editor.SoundSections.First(section => section.LayoutKey == titleKey);

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label)
        => (MonoKnobViewModel)section.AllControls.First(control => control.Label == label);

    private static TrackViewModel PolyTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Poly, PolyPresets.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static InstrumentEditorViewModel OpenWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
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
