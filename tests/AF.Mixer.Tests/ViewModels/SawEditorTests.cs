using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Editor von AF Saw: Stufen, Signalweg, Regler, Gate-Schritte, Matrix und Pad, eigene Klänge, Texte.</summary>
public sealed class SawEditorTests
{
    [Fact]
    public void Levels_ShowMacrosPagesAndExpertControls()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = SawTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        InstrumentEditorViewModel window = OpenWindow(main, track);
        SawEditorViewModel editor = window.SawEditor!;
        Assert.True(window.ShowsSawEditor);
        Assert.False(window.ShowsParameterList);
        Assert.False(window.IsBuiltIn);
        Assert.True(editor.IsBeginner);
        Assert.False(editor.ShowsPages);
        Assert.Equal(["detune", "width", "brightness", "attack", "rhythm", "space"], editor.BeginnerMacros.Select(macro => macro.Identifier));

        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.True(editor.ShowsSoundPage);
        Assert.Contains("Saw|Sound", window.LayoutScope, StringComparison.Ordinal);
        MonoSectionViewModel stack = Section(editor, "Saw_StackA");
        // Wie im Entwurf: zehn Plätze je Feld (zwei Reihen zu fünf) – auf jeder Stufe und in jedem Modul höchstens so viele.
        Assert.Equal(10, stack.VisibleControls.Count);
        Assert.Equal(10, Section(editor, "Saw_Gate").VisibleControls.Count);

        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.All(editor.SynthSections, section => Assert.InRange(section.VisibleControls.Count, 1, 10));
        editor.IsEffectsPage = true;
        Assert.True(editor.ShowsEffectsPage);
        Assert.Contains("Saw|Effects", window.LayoutScope, StringComparison.Ordinal);
        Assert.Equal(["Wave_FxChorus", "Wave_FxDelay", "Wave_FxReverb", "Saw_MonoBass"], editor.EffectSections.Select(section => section.LayoutKey));
    }

    [Fact]
    public void SignalPath_HasTheTenModulesOfTheDesign_AndTheModulationStripItsTabs()
    {
        using MainViewModel main = CreateMainViewModel();
        SawEditorViewModel editor = OpenWindow(main, SawTrack(main)).SawEditor!;
        Assert.Equal(["stackA", "stackB", "sub", "filter", "filterEnvelope", "ampEnvelope", "gate", "pump", "voices", "output"], editor.SignalPath.Modules.Select(module => module.Id));
        Assert.Equal("stackA", editor.SignalPath.SelectedModule!.Id);
        Assert.All(editor.SignalPath.Modules, module => Assert.Equal(2, module.PrimaryControls.Count));
        Assert.Equal(["lfo1", "lfo2", "modenv", "macros", "performance", "matrix", "pad", "padmode", "morph"], editor.ModulationStrip.Tabs.Select(tab => tab.Id));

        // Stapel als Fächer: ein Strich je Welle, die mittlere markiert; die Verstimmung zieht sie auseinander.
        SoundModuleViewModel stack = editor.SignalPath.Modules[0];
        Assert.Equal(ModuleVisualKind.Stems, stack.Visual.Kind);
        Assert.Equal(7, stack.Visual.Points.Count);
        Assert.True(stack.Visual.HasMarker);
        double narrow = stack.Visual.Points[^1].X - stack.Visual.Points[0].X;
        Knob(Section(editor, "Saw_StackA"), "Saw_Detune").Position = 1.0;
        Assert.True(stack.Visual.Points[^1].X - stack.Visual.Points[0].X > narrow);
        Knob(Section(editor, "Saw_StackA"), "Saw_StackVoices").Position = 0.0;
        Assert.Single(stack.Visual.Points);
    }

    [Fact]
    public void Knobs_ChangeTheSound_AndUndoRestoresIt()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = SawTrack(main);
        SawEditorViewModel editor = OpenWindow(main, track).SawEditor!;
        Assert.False(editor.IsEdited);
        double before = editor.Sound.FilterCutoffHz;
        MonoKnobViewModel cutoff = Knob(Section(editor, "Mono_Filter"), "Mono_Cutoff");
        cutoff.Position = 0.5;
        double changed = editor.Sound.FilterCutoffHz;
        Assert.NotEqual(before, changed);
        Assert.Equal(changed, SawSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.FilterCutoffHz, 3);
        Assert.Equal(changed, ((SawParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).FilterCutoffHz, 3);
        Assert.True(editor.IsEdited);

        main.UndoCommand.Execute(null);
        Assert.Equal(before, editor.Sound.FilterCutoffHz, 3);

        cutoff.Position = 0.2;
        editor.RevertToPresetCommand.Execute(null);
        Assert.False(editor.IsEdited);
    }

    [Fact]
    public void EditingAFactorySound_KeepsItsLoudness()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = SawTrack(main);
        double trim = InstrumentLevelCalibration.TrimDecibels(track.Runtime.Definition);
        Assert.NotEqual(0.0, trim);
        SawEditorViewModel editor = OpenWindow(main, track).SawEditor!;
        Knob(Section(editor, "Mono_Filter"), "Mono_Resonance").Position = 0.3;

        // Der Abgleich des Werksklangs steckt jetzt im eigenen Klang; die Spur selbst gleicht nichts mehr ab.
        Assert.Equal(trim, editor.Sound.OutputTrimDecibels, 6);
        Assert.Equal(0.0, InstrumentLevelCalibration.TrimDecibels(track.Runtime.Definition));
    }

    [Fact]
    public void GateSteps_AreEditedInTheDetailField_AndPatternsFillThem()
    {
        using MainViewModel main = CreateMainViewModel();
        SawEditorViewModel editor = OpenWindow(main, SawTrack(main)).SawEditor!;
        MonoSectionViewModel gate = Section(editor, "Saw_Gate");
        Assert.False(editor.Sound.Gate.IsEnabled);
        Assert.Equal("Saw_GatePattern_Off", gate.AllControls.OfType<MonoChoiceViewModel>().First(control => control.Label == "Saw_GatePattern").ValueText);
        MonoControlViewModel depth = gate.AllControls.First(control => control.Label == "Saw_GateDepth");
        Assert.True(depth.IsLocked);

        // Ein Klick auf einen Schritt schaltet das Gate ein.
        int versions = editor.GateSteps.Version;
        editor.GateSteps.SetStep(1, 1.0);
        Assert.True(editor.Sound.Gate.IsEnabled);
        Assert.Equal(1.0, editor.Sound.Gate.Steps[1]);
        Assert.True(editor.GateSteps.Version > versions);
        Assert.False(depth.IsLocked);
        editor.GateSteps.SetStep(1, 0.02);
        Assert.Equal(0.0, editor.GateSteps.Steps[1]);
        editor.GateSteps.SetStep(2, 0.437);
        Assert.Equal(0.44, editor.GateSteps.Steps[2], 6);
        editor.GateSteps.SetStep(99, 1.0);

        MonoChoiceViewModel pattern = (MonoChoiceViewModel)gate.AllControls.First(control => control.Label == "Saw_GatePattern");
        Assert.Equal("Saw_GatePattern_Custom", pattern.ValueText);

        // „Aus“ lässt das Gate ruhen, die Schritte bleiben; „Eigenes“ schaltet es mit ihnen wieder ein.
        pattern.Select(0);
        Assert.False(editor.Sound.Gate.IsEnabled);
        Assert.Equal(0.44, editor.Sound.Gate.Steps[2], 6);
        Assert.True(depth.IsLocked);
        pattern.Select(1);
        Assert.True(editor.Sound.Gate.IsEnabled);
        pattern.Select(Array.FindIndex(SawEditorViewModel.GatePatterns, entry => entry.NameKey == "Saw_GatePattern_Offbeat"));
        Assert.Equal([0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0], editor.Sound.Gate.Steps.Select(step => (int)step));
        Assert.Equal("Saw_GatePattern_Offbeat", pattern.ValueText);
        Assert.All(SawEditorViewModel.GatePatterns.Skip(2), entry => Assert.Equal(SawGateSettings.MaximumSteps, entry.Steps.Length));

        // Das Bild des Felds zeigt die Schritte als Balken.
        SoundModuleViewModel module = editor.SignalPath.Modules.First(candidate => candidate.Id == "gate");
        Assert.Equal(ModuleVisualKind.Bars, module.Visual.Kind);
        Assert.Equal(16, module.Visual.Bars.Count);

        main.UndoCommand.Execute(null);
        Assert.Equal("Saw_GatePattern_Custom", pattern.ValueText);
    }

    [Fact]
    public void MatrixSlotsAndPadTargets_WriteTheMatrix()
    {
        using MainViewModel main = CreateMainViewModel();
        SawEditorViewModel editor = OpenWindow(main, SawTrack(main)).SawEditor!;
        Assert.Equal(SawParameters.MatrixSlotCount, editor.Slots.Count);
        SawSlotViewModel slot = editor.Slots[15];
        slot.Source.Select((int)SawModSource.Lfo1);
        slot.Destination.Select((int)SawModDestination.StackADetune);
        Assert.True(slot.IsActive);
        Assert.Equal(0.5, editor.Sound.Matrix[15].Amount, 6);
        slot.Amount.Position = 0.25;
        Assert.Equal(-0.5, editor.Sound.Matrix[15].Amount, 6);

        // Der Regler „Verstimmung“ zeigt die Verbindung; das Feld „Stapel A“ bekommt den Punkt.
        MonoKnobViewModel detune = Knob(Section(editor, "Saw_StackA"), "Saw_Detune");
        Assert.True(detune.IsModulatable);
        Assert.True(detune.HasModulation);
        Assert.True(editor.SignalPath.Modules[0].IsModulated);

        MonoPadAssignmentViewModel padZ = editor.PadAssignments.First(assignment => assignment.Axis == PadAxis.Z && assignment.AssignmentIndex % 3 == 0);
        padZ.Destination.Select((int)SawModDestination.PumpDepth);
        Assert.Contains(editor.Sound.Matrix, candidate => candidate.Source == SawModSource.PadZ && candidate.Destination == SawModDestination.PumpDepth && candidate.Amount == 1.0);
        Assert.Equal(3, editor.PadAxisGroups.Count);
    }

    [Fact]
    public void VoiceDisplay_AndQuality_FollowTheSound()
    {
        using MainViewModel main = CreateMainViewModel();
        SawEditorViewModel editor = OpenWindow(main, SawTrack(main)).SawEditor!;
        Assert.Equal(16, editor.VisibleVoices.Count);
        editor.RefreshLive();
        Assert.All(editor.VisibleVoices, voice => Assert.False(voice.IsSounding));
        Assert.Equal("Poly_VoicesSounding", editor.VoicesText);
        Assert.Equal(-1, editor.GateSteps.CurrentStep);

        MonoChoiceViewModel count = (MonoChoiceViewModel)editor.SoundSections[0].AllControls.First(control => control.Label == "Poly_VoiceCount");
        count.Select(0);
        Assert.Equal(8, editor.Sound.VoiceCount);
        Assert.Equal(8, editor.VisibleVoices.Count);

        Assert.True(editor.IsQualityHigh);
        editor.IsQualityEco = true;
        Assert.Equal(SawQuality.Eco, editor.Sound.Quality);
        Assert.False(editor.IsQualityHigh);
    }

    [Fact]
    public void OwnSounds_AreSavedInPresetsSaw()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-presets-" + Guid.NewGuid().ToString("N"));
        using MainViewModel main = CreateMainViewModel();
        main.SawPresetLibrary.FolderPath = folder;
        SawEditorViewModel editor = OpenWindow(main, SawTrack(main)).SawEditor!;
        Knob(Section(editor, "Poly_Voices"), "Saw_Drift").Position = 0.9;
        editor.Presets.SaveName = "Mein Saw";
        editor.Presets.SaveCategory = "Lead";
        editor.Presets.SaveCommand.Execute(null);
        Assert.Contains(main.SawPresetLibrary.Presets, preset => preset.Name == "Mein Saw");
        Assert.True(Directory.EnumerateFiles(folder, "*.afpreset").Any());
        Assert.True(MainViewModel.SawPresetFolderFor("Work").EndsWith(Path.Combine("Presets", "Saw"), StringComparison.Ordinal));
        TestFiles.DeleteDirectory(folder);
    }

    [Fact]
    public void InactiveControls_StayInPlace_AreLocked_AndOfferTheFix()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        SawEditorViewModel editor = OpenWindow(main, SawTrack(main)).SawEditor!;
        string before = Shape(editor);

        // Zehnter Platz des Stapels: die Phase – bei der Pulswelle ihre Breite.
        MonoSharedSlotViewModel slot = Section(editor, "Saw_StackA").AllControls.OfType<MonoSharedSlotViewModel>().Single();
        Assert.Equal("Saw_Phase", slot.Current.Label);
        ((MonoChoiceViewModel)Section(editor, "Saw_StackA").AllControls.First(control => control.Label == "Saw_Waveform")).Select((int)SawWaveform.Pulse);
        Assert.Equal("Mono_PulseWidth", slot.Current.Label);

        // Tonlage: ganze Oktaven und der Rest in Halbtönen.
        Knob(Section(editor, "Saw_StackB"), "Saw_Pitch").Position = (19.0 + 24.0) / 48.0;
        Assert.Equal((1, 7), (editor.Sound.Stacks[1].Octave, editor.Sound.Stacks[1].Semitones));

        MonoControlViewModel pumpDepth = Section(editor, "Saw_Pump").AllControls.First(control => control.Label == "Saw_PumpDepth");
        Assert.True(pumpDepth.IsLocked);
        pumpDepth.FixCommand.Execute(null);
        Assert.True(editor.Sound.Pump.IsEnabled);

        MonoControlViewModel monoBass = editor.EffectSections.First(section => section.LayoutKey == "Saw_MonoBass").AllControls.First(control => control.Label == "Saw_MonoBassFrequency");
        Assert.True(monoBass.IsLocked);
        monoBass.FixCommand.Execute(null);
        Assert.Equal(120.0, editor.Sound.Effects.MonoBassHz);

        // Welche Regler zu sehen sind, hängt nur von der Stufe ab – nie vom Klang.
        Assert.Equal(before, Shape(editor));
    }

    [Fact]
    public void EveryTextOfTheEditor_HasEnglishAndGermanText()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        SawEditorViewModel editor = OpenWindow(main, SawTrack(main)).SawEditor!;
        List<string> needed = ["Edit_SawSound", "Poly_VoicesSounding", "Saw_Quality", "Saw_SawQuality_Eco", "Saw_SawQuality_High", "Saw_GateStepsEditor",
            "Help_Saw_Pages", "Help_Saw_VoiceDisplay", "Help_Saw_BeginnerMacros", "Help_Saw_SignalPath", "Help_Saw_Detail", "Help_Saw_ModulationStrip", "Help_Saw_GateStepsEditor",
            "Help_Saw_Quality", "Help_Poly_Matrix", "Saw_ReasonGateOff", "Saw_FixGateOn", "Saw_ReasonPumpOff", "Saw_FixPumpOn", "Saw_ReasonNoiseOff", "Saw_FixNoiseOn",
            "Saw_ReasonNotPulse", "Saw_FixPulse", "Saw_ReasonMonoBassOff", "Saw_FixMonoBassOn", "Saw_DescStack", "Saw_DescFilter", "Saw_DescVoices", "Poly_TargetsOf"];
        needed.AddRange(SawEditorViewModel.GatePatterns.Select(pattern => pattern.NameKey));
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
        }

        foreach (SoundModuleViewModel module in editor.SignalPath.Modules)
        {
            needed.Add(module.ShortTitle);
            needed.Add(module.HelpKey);
            if (module.Description.Contains('_', StringComparison.Ordinal) && !module.Description.Contains(' ', StringComparison.Ordinal))
            {
                needed.Add(module.Description);
            }
        }

        foreach (ModulationTabViewModel tab in editor.ModulationStrip.Tabs)
        {
            needed.Add(tab.Title);
            needed.Add(tab.HelpKey);
        }

        needed.AddRange(editor.Slots[0].Source.OptionNames);
        needed.AddRange(editor.Slots[0].Destination.OptionNames);
        foreach (string macro in (string[])["detune", "width", "brightness", "attack", "rhythm", "space"])
        {
            needed.Add("Help_MonoMacro_" + macro);
        }

        string folder = RepositoryFolder();
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            string[] missing = [.. needed.Where(key => !string.IsNullOrEmpty(key)).Distinct().Where(key => !keys.Contains(key))];
            Assert.True(missing.Length == 0, $"{file}: {string.Join(", ", missing)}");
        }
    }

    private static string Shape(SawEditorViewModel editor)
        => string.Join("|", editor.SynthSections.Concat(editor.ModulationSections).Concat(editor.EffectSections).Concat(editor.SoundSections)
            .Select(section => section.LayoutKey + ":" + section.IsVisible + ":" + string.Join(",", section.VisibleControls.Select(control => control.GetType().Name))));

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

    private static MonoSectionViewModel Section(SawEditorViewModel editor, string titleKey)
        => editor.SynthSections.Concat(editor.ModulationSections).First(section => section.LayoutKey == titleKey);

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label)
        => (MonoKnobViewModel)section.AllControls.First(control => control.Label == label);

    private static TrackViewModel SawTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Supersaw, SawPresets.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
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
        main.SawPresetLibrary.FolderPath = empty;
        return main;
    }

    [Fact]
    public void EffectsPage_ShowsEveryEffectAsADevice_WithSwitchPictureAndTheRemainingControls()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Expert);
        SawEditorViewModel editor = OpenWindow(main, SawTrack(main)).SawEditor!;

        foreach (MonoSectionViewModel device in editor.EffectSections)
        {
            // Jedes Gerät hat ein Bild und einen Schalter im Kopf; der Schalter steht nicht noch einmal bei den Reglern.
            Assert.True(device.HasDisplay, device.LayoutKey);
            Assert.NotEmpty(device.DisplayScene.Shapes);
            Assert.Empty(device.DisplayScene.Handles);
            Assert.False(string.IsNullOrWhiteSpace(device.DisplayScene.Description));
            Assert.NotNull(device.Power);
            Assert.DoesNotContain(device.Power, device.DeviceControls);
            Assert.Equal(device.VisibleControls.Count - 1, device.DeviceControls.Count);

            // Zwei Reihen reichen: höchstens 272 px je Reihe (Regler 66, Schalter 74, Auswahl 102, geteilter Platz 96).
            int width = device.DeviceControls.Sum(control => control switch
            {
                MonoChoiceViewModel => 102,
                MonoToggleViewModel => 74,
                MonoSharedSlotViewModel => 96,
                _ => 66,
            });
            Assert.True(width <= 2 * 272 - 66, device.LayoutKey + ": " + width);
        }

        // Synth-Kästen bleiben Kästen ohne Bild.
        Assert.All(editor.SynthSections, section => Assert.False(section.HasDisplay));
    }

    [Fact]
    public void EffectDevices_FollowTheSwitchAndTheControls()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        SawEditorViewModel editor = OpenWindow(main, SawTrack(main)).SawEditor!;
        MonoSectionViewModel reverb = editor.EffectSections.First(section => section.LayoutKey == "Wave_FxReverb");
        MonoSectionViewModel chorus = editor.EffectSections.First(section => section.LayoutKey == "Wave_FxChorus");
        List<string> changed = [];
        reverb.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);

        reverb.Power!.IsChecked = false;
        Assert.False(reverb.IsOn);
        Assert.False(editor.Sound.Effects.Reverb.IsEnabled);
        reverb.Power.IsChecked = true;
        Assert.True(reverb.IsOn);
        Assert.Contains(nameof(MonoSectionViewModel.IsOn), changed);

        // Das Bild folgt dem Regler.
        string before = reverb.DisplayScene.Description;
        changed.Clear();
        MonoKnobViewModel decay = reverb.AllControls.OfType<MonoKnobViewModel>().First(control => control.Label == "Wave_ReverbDecay");
        decay.Position = decay.Position > 0.5 ? 0.1 : 0.95;
        Assert.Contains(nameof(MonoSectionViewModel.DisplayScene), changed);
        Assert.NotEqual(before, reverb.DisplayScene.Description);

        // Chorus: „Aus“ ist ein Modus – der Schalter im Kopf schaltet ihn und merkt sich nichts Falsches.
        chorus.AllControls.OfType<MonoChoiceViewModel>().First().Select((int)AF.Mixer.Dsp.Instruments.Poly.PolyChorusMode.Two);
        Assert.True(chorus.IsOn);
        chorus.Power!.IsChecked = false;
        Assert.Equal(AF.Mixer.Dsp.Instruments.Poly.PolyChorusMode.Off, editor.Sound.Effects.Chorus.Mode);
        chorus.Power.IsChecked = true;
        Assert.Equal(AF.Mixer.Dsp.Instruments.Poly.PolyChorusMode.One, editor.Sound.Effects.Chorus.Mode);
        Assert.NotEmpty(chorus.DisplayScene.Shapes);
    }

    [Fact]
    public void InstrumentEffectPictures_AreTheOnesOfTheEffectChain()
    {
        System.Globalization.CultureInfo culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        AF.Mixer.ViewModels.Devices.DisplayScene synced = InstrumentEffectDisplays.Delay(0.75, 375.0, 0.4, true, 6_000.0, 0.3, 120.0, culture);
        AF.Mixer.ViewModels.Devices.DisplayScene free = InstrumentEffectDisplays.Delay(null, 375.0, 0.4, false, 6_000.0, 0.3, 120.0, culture);
        AF.Mixer.ViewModels.Devices.DisplayScene odd = InstrumentEffectDisplays.Delay(8.0, 375.0, 0.4, false, 6_000.0, 0.3, 120.0, culture);
        Assert.NotEmpty(synced.Shapes);
        Assert.NotEmpty(free.Shapes);
        Assert.NotEmpty(odd.Shapes);
        Assert.NotEqual(synced.Description, free.Description);

        Assert.NotEmpty(InstrumentEffectDisplays.Drive(0.5, 1, 0.0, 1.0, culture).Shapes);
        Assert.NotEmpty(InstrumentEffectDisplays.Chorus(0.6, 2.0, 9.0, 0.0, 0.5, culture).Shapes);
        Assert.NotEmpty(InstrumentEffectDisplays.Reverb(0.6, 2.4, 0.4, 20.0, 180.0, 0.25, culture).Shapes);

        AF.Mixer.ViewModels.Devices.DisplayScene low = InstrumentEffectDisplays.MonoBass(80.0, culture);
        AF.Mixer.ViewModels.Devices.DisplayScene high = InstrumentEffectDisplays.MonoBass(300.0, culture);
        Assert.Contains(low.Labels, label => label.Text == "Mono");
        Assert.Contains(low.Labels, label => label.Text == "80 Hz");
        Assert.NotEqual(low.Description, high.Description);
    }
}
