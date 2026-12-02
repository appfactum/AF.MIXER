using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>
/// Kompakte Oberfläche des FM-Synth (Variante B): elf Felder, Sperren mit Grund und Lösung, Gruppen im Experten-Modus,
/// Regler der Karte statt Klang (Rückkopplung, Helligkeit, Ausklang), Pad-Ziele und Morph, Bewegung beim Spielen.
/// </summary>
public sealed class FmModulesTests
{
    private static readonly string[] ModuleIds = ["algorithm", "op1", "op2", "op3", "op4", "op5", "op6", "op7", "op8", "filter", "output"];

    [Fact]
    public void SignalPath_HasElevenFields_TheOperatorsAreTheMixer_AlgorithmShowsItsTemplate()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        FmEditorViewModel editor = OpenEditor(main);
        ApplyDx7(editor, 5);
        SignalPathViewModel path = editor.SignalPath;
        Assert.Equal(ModuleIds, path.Modules.Select(module => module.Id));
        Assert.Equal("op1", path.SelectedModule?.Id);
        Assert.All(path.Modules, module =>
        {
            Assert.False(string.IsNullOrEmpty(module.ShortTitle));
            Assert.False(string.IsNullOrEmpty(module.Description));
            Assert.True(module.DetailControls.Count <= SoundModuleViewModel.MaxDetailControls, module.Id);
        });

        // Algorithmus: Vorlage und Zahl der Träger statt Regler; Stapel je Träger als Bild.
        SoundModuleViewModel algorithm = Module(editor, "algorithm");
        Assert.True(algorithm.HasTileValue);
        Assert.Equal("DX7 5", algorithm.TileValue);
        Assert.Equal("Fm_CarrierCount", algorithm.TileCaption);
        Assert.Equal(3, algorithm.Visual.Bars.Count);
        Assert.True(algorithm.Display is FmAlgorithmDisplayViewModel);

        // Operatoren: Ratio und Pegel im Feld, Rolle als Etikett.
        SoundModuleViewModel op1 = Module(editor, "op1");
        SoundModuleViewModel op2 = Module(editor, "op2");
        Assert.Equal(["Fm_OpRatio", "Fm_OpLevel"], op1.PrimaryControls.Select(control => control is MonoSharedSlotViewModel shared ? shared.Current.LabelKey : control.LabelKey));
        Assert.Equal("Fm_TagCarrier", op1.StatusText);
        Assert.Equal("Fm_TagModulator", op2.StatusText);
        Assert.Equal("Fm_TagModulator → OP 1", ((FmOperatorDisplayViewModel)op2.Display!).RouteText);
        Assert.Equal(ModuleVisualKind.Line, op1.Visual.Kind);
        Assert.Equal(["Fm_OpOn", "Fm_OpWave"], op1.HeadControls.Select(control => control.LabelKey));
        Assert.Equal(8, op1.DetailControls.Count);
        Assert.False(op1.ShowsGroups);

        // Experte: Modus im Kopf, vier feste Gruppen.
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Equal(["Fm_OpOn", "Fm_OpWave", "Fm_OpMode"], op1.HeadControls.Select(control => control.LabelKey));
        Assert.True(op1.ShowsGroups);
        Assert.Equal(["Fm_GroupFrequency", "Fm_GroupEnvelope", "Fm_GroupScaling", "Fm_GroupSound"], op1.Groups.Select(group => group.Title));
        Assert.All(path.Modules, module => Assert.True(module.DetailControls.Count <= SoundModuleViewModel.MaxDetailControls, module.Id));
        Assert.True(editor.AlgorithmDisplay.ShowsMatrix);
    }

    [Fact]
    public void Operators7And8_AreLockedInADx7Template_TheFixLoadsTwoStacks_AndIsUndoable()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        FmEditorViewModel editor = OpenEditor(main);
        ApplyDx7(editor, 5);
        SoundModuleViewModel op7 = Module(editor, "op7");
        Assert.True(op7.IsLocked);
        Assert.Equal("Fm_ReasonNotWired", op7.InactiveReason);
        Assert.Equal("Fm_FixTwoStacks", op7.Section.FixText);
        Assert.Equal(string.Empty, op7.StatusText);
        Assert.True(Knob(op7.Section, "Fm_OpLevel").IsLocked);
        Assert.True(editor.OperatorDisplays[6].IsLocked);

        op7.Section.FixCommand.Execute(null);
        Assert.False(op7.IsLocked);
        Assert.Equal("fm8.two-stacks", FmAlgorithms.Matching(editor.Patch)?.Identifier);
        Assert.Equal("Fm_TagModulator", op7.StatusText);

        main.UndoCommand.Execute(null);
        Assert.True(op7.IsLocked);
    }

    [Fact]
    public void LockedControls_NameReasonAndFix()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenEditor(main, track);
        ApplyDx7(editor, 5);
        editor.Change("test.setup", sound =>
        {
            sound.Operator(2).Waveform = FmWaveform.Sine;
            sound.Operator(2).Mode = FmOperatorMode.FrequencyModulation;
            sound.FeedbackAmount = 0.0;
            sound.Filter.Type = FmFilterType.Off;
            sound.UnisonVoices = 1;
            sound.PortamentoSeconds = 0.0;
            sound.IsMpeEnabled = false;
            sound.PadReleaseBehavior = PadReleaseBehavior.Hold;
        });

        // Operator aus: alles gesperrt, „An“ im Kopf nicht.
        SoundModuleViewModel op1 = Module(editor, "op1");
        MonoToggleViewModel on = (MonoToggleViewModel)op1.HeadControls[0];
        on.IsChecked = false;
        Assert.True(op1.IsLocked);
        Assert.Equal("Fm_ReasonOperatorOff", op1.InactiveReason);
        Assert.False(on.IsLocked);
        Assert.True(op1.HeadControls[1].IsLocked);
        op1.Section.FixCommand.Execute(null);
        Assert.True(editor.Patch.Operator(1).IsEnabled);

        // Modus: OP 2 hat keinen Eingang (in DX7 5 moduliert ihn niemand).
        SoundModuleViewModel op2 = Module(editor, "op2");
        MonoKnobViewModel modeAmount = Knob(op2.Section, "Fm_OpModeAmount");
        Assert.True(op2.HeadControls[2].IsLocked);
        Assert.Equal("Fm_ReasonNoInput", op2.HeadControls[2].InactiveReason);
        Assert.False(op2.HeadControls[2].HasFix);
        Assert.True(modeAmount.IsLocked);

        // Modus-Stärke bei FM: Lösung „Modus: Filter“ (OP 1 hat einen Eingang).
        MonoKnobViewModel amount1 = Knob(op1.Section, "Fm_OpModeAmount");
        Assert.True(amount1.IsLocked);
        Assert.Equal("Fm_ReasonModeWithoutAmount", amount1.InactiveReason);
        amount1.FixCommand.Execute(null);
        Assert.Equal(FmOperatorMode.Filter, editor.Patch.Operator(1).Mode);
        Assert.Equal("FmModeAmount_Filter", amount1.Label);
        Assert.False(amount1.IsLocked);

        // Skirt und Resonanz nur bei Spektralwellen.
        MonoKnobViewModel skirt = Knob(op2.Section, "Fm_OpSkirt");
        MonoKnobViewModel resonance = Knob(op2.Section, "Fm_OpResonance");
        Assert.True(skirt.IsLocked);
        skirt.FixCommand.Execute(null);
        Assert.Equal(FmWaveform.SpectralAll, editor.Patch.Operator(2).Waveform);
        Assert.False(skirt.IsLocked);
        Assert.True(resonance.IsLocked);
        resonance.FixCommand.Execute(null);
        Assert.Equal(FmWaveform.SpectralResonant, editor.Patch.Operator(2).Waveform);

        // Fest teilt sich den Platz mit Ratio.
        MonoSharedSlotViewModel ratio = (MonoSharedSlotViewModel)op2.Section.AllControls[1];
        Assert.Equal("Fm_OpRatio", ratio.Current.LabelKey);
        ((MonoToggleViewModel)Control(op2.Section, "Fm_OpFixed")).IsChecked = true;
        Assert.Equal("Fm_OpFrequency", ratio.Current.LabelKey);

        // Filter aus: Lösung Tiefpass 24; der Typ im Kopf bleibt bedienbar.
        SoundModuleViewModel filter = Module(editor, "filter");
        Assert.True(filter.IsLocked);
        Assert.False(filter.HeadControls[0].IsLocked);
        filter.Section.FixCommand.Execute(null);
        Assert.Equal(FmFilterType.LowPass24, editor.Patch.Filter.Type);

        // Rückkopplung von/auf bei Stärke 0: Lösung Stärke 3.
        SoundModuleViewModel algorithm = Module(editor, "algorithm");
        MonoControlViewModel from = Control(algorithm.Section, "Fm_FeedbackFrom");
        Assert.True(from.IsLocked);
        from.FixCommand.Execute(null);
        Assert.Equal(3.0, editor.Patch.FeedbackAmount);

        // Ausgang: Unisono, Glide-Legato, MPE-Bereich.
        MonoSectionViewModel output = Module(editor, "output").Section;
        MonoControlViewModel detune = Control(output, "Fm_UnisonDetune");
        MonoControlViewModel legato = Control(output, "Fm_GlideLegato");
        MonoControlViewModel mpeRange = Control(output, "Fm_MpeBendRange");
        Assert.True(detune.IsLocked && legato.IsLocked && mpeRange.IsLocked);
        detune.FixCommand.Execute(null);
        legato.FixCommand.Execute(null);
        mpeRange.FixCommand.Execute(null);
        FmPatch stored = editor.Patch;
        Assert.Equal(2, stored.UnisonVoices);
        Assert.Equal(0.05, stored.PortamentoSeconds);
        Assert.True(stored.IsMpeEnabled);

        // Pad: Federn nur, wenn es nicht hält.
        MonoSectionViewModel pad = editor.PadSection;
        MonoControlViewModel spring = Control(pad, "Mono_PadSpring");
        Assert.True(spring.IsLocked);
        spring.FixCommand.Execute(null);
        Assert.Equal(PadReleaseBehavior.SpringToCenter, editor.Patch.PadReleaseBehavior);

        // Jede Lösung ist ein Rückgängig-Schritt.
        main.UndoCommand.Execute(null);
        Assert.Equal(PadReleaseBehavior.Hold, editor.Patch.PadReleaseBehavior);
    }

    [Fact]
    public void CardFeedback_IsChangedByTheEditor_AndAFixChangesSoundAndCardInOneStep()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenEditor(main, track);
        ApplyDx7(editor, 5);
        editor.Change("test.feedback", sound => sound.FeedbackAmount = 5.0);
        string dataBefore = track.Runtime.Definition.InstrumentData;
        Card(main).ChangeMacro("feedback", 0.0);
        editor.RefreshFromCard();
        MonoSectionViewModel algorithm = Module(editor, "algorithm").Section;
        MonoKnobViewModel amount = Knob(algorithm, "Fm_FeedbackAmount");
        Assert.Equal(0.0, amount.Value);

        // Regler drehen: die Karte ändert sich, der Klang nicht.
        Set(amount, 2.0);
        Assert.Equal(2.0, track.Runtime.Definition.InstrumentMacros["feedback"]);
        Assert.Equal(dataBefore, track.Runtime.Definition.InstrumentData);
        Assert.Equal(2.0, amount.Value);
        Assert.Equal(2.0, ((FmPatch)InstrumentFactory.CreateParameters(track.Runtime.Definition)).FeedbackAmount);

        // Lösung bei Karte 0 und zugleich anderer Vorlage: Klang und Karte zusammen, ein Schritt.
        Set(amount, 0.0);
        MonoControlViewModel from = Control(algorithm, "Fm_FeedbackFrom");
        Assert.True(from.IsLocked);
        editor.AlgorithmDisplay.NextCommand.Execute(null);
        string dataAfterTemplate = track.Runtime.Definition.InstrumentData;
        from.FixCommand.Execute(null);
        Assert.Equal(3.0, track.Runtime.Definition.InstrumentMacros["feedback"]);
        Assert.Equal(dataAfterTemplate, track.Runtime.Definition.InstrumentData);
        Assert.False(from.IsLocked);
        main.UndoCommand.Execute(null);
        Assert.Equal(0.0, track.Runtime.Definition.InstrumentMacros["feedback"]);
    }

    [Fact]
    public void CardBrightnessAndRelease_AreShownInTheLevels_AndTheEditorCountsThemOut()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenEditor(main, track);
        ApplyDx7(editor, 5);
        editor.Change("test.levels", sound =>
        {
            sound.Operator(1).OutputLevel = 90;
            sound.Operator(2).OutputLevel = 60;
            sound.Operator(2).Rates[3] = 50;
        });
        Card(main).ChangeMacro("brightness", 50.0);
        Card(main).ChangeMacro("release", 100.0);
        editor.RefreshFromCard();
        MonoKnobViewModel carrierLevel = Knob(Module(editor, "op1").Section, "Fm_OpLevel");
        MonoKnobViewModel modulatorLevel = Knob(Module(editor, "op2").Section, "Fm_OpLevel");
        MonoKnobViewModel releaseRate = Knob(Module(editor, "op2").Section, "Fm_OpRate4");

        // Die Karte hebt die Modulatoren um 10 und verlängert den Ausklang (Rate −35); Träger bleiben.
        Assert.Equal(90.0, carrierLevel.Value);
        Assert.Equal(70.0, modulatorLevel.Value);
        Assert.Equal(15.0, releaseRate.Value);

        // Was der Regler zeigt, klingt: im Klang steht der Wert ohne die Verschiebung der Karte.
        Set(modulatorLevel, 50.0);
        Set(releaseRate, 20.0);
        Assert.Equal(40, editor.Patch.Operator(2).OutputLevel);
        Assert.Equal(55, editor.Patch.Operator(2).Rates[3]);
        Assert.Equal(50.0, modulatorLevel.Value);
        Assert.Equal(20.0, releaseRate.Value);
        FmPatch played = (FmPatch)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        Assert.Equal(50, played.Operator(2).OutputLevel);
        Assert.Equal(20, played.Operator(2).Rates[3]);

        // Eine andere Änderung lässt die verschobenen Werte im Klang in Ruhe.
        Set(Knob(Module(editor, "op2").Section, "Fm_OpFine"), 10.0);
        Assert.Equal(40, editor.Patch.Operator(2).OutputLevel);

        // Gespeichert wird, was klingt (die Karte steckt dann im Klang).
        FmPatch saved = editor.SoundWithCardMacros("Mein Klang");
        Assert.Equal(50, saved.Operator(2).OutputLevel);
        Assert.Equal(90, saved.Operator(1).OutputLevel);
    }

    [Fact]
    public void PadAxes_AreDraggedOntoKnobs_AsSlotsOfTheMatrix_AndMorphLocksXAndY()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenEditor(main, track);
        ApplyDx7(editor, 5);
        editor.Change("test.clear", sound =>
        {
            sound.ModulationSlots = [.. Enumerable.Range(0, FmPatch.ModulationSlotCount).Select(_ => new FmModulationSlot())];
            sound.PadMode = PadMode.Assign;
        });
        ModulationSourceChipViewModel padY = editor.PadAxisGroups[1].Source!;
        MonoKnobViewModel level2 = Knob(Module(editor, "op2").Section, "Fm_OpLevel");

        level2.AcceptModulation(padY);
        FmModulationSlot slot = editor.Patch.ModulationSlots[0];
        Assert.Equal(FmModulationSource.PadY, slot.Source);
        Assert.Equal(FmModulationDestination.Operator2Level, slot.Destination);
        Assert.Equal(0.5, slot.Amount);
        Assert.Equal("Brush.Track.Blue", level2.ModulationColorKey);
        Assert.Equal(FmModulationDestination.Operator2Level, (FmModulationDestination)editor.PadAssignments[3].Destination.Index);
        Assert.Contains("FmDestination_OperatorLevel", editor.Pad.YLabel, StringComparison.Ordinal);

        // Pad-Ziel im Reiter wählen legt einen Platz an.
        editor.PadAssignments[0].Destination.Select((int)FmModulationDestination.ModulatorLevels);
        Assert.Contains(editor.Patch.ModulationSlots, candidate => candidate.Source == FmModulationSource.PadX && candidate.Destination == FmModulationDestination.ModulatorLevels);

        // Morph: X und Y überblenden die Ecken – ihre Ziele sind gesperrt, Z bleibt.
        MorphCornersTabViewModel morph = (MorphCornersTabViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == "morph").Content;
        Assert.True(morph.IsLocked);
        morph.FixCommand.Execute(null);
        foreach (FmMorphCornerViewModel corner in editor.MorphCorners)
        {
            corner.StoreCommand.Execute(null);
        }

        Assert.True(editor.IsMorphActive);
        Assert.True(editor.PadAssignments[0].Destination.IsLocked);
        Assert.Equal("Fm_ReasonMorphXY", editor.PadAssignments[0].Destination.InactiveReason);
        Assert.False(editor.PadAssignments[6].Destination.IsLocked);
        editor.PadAssignments[0].Destination.FixCommand.Execute(null);
        Assert.Equal(PadMode.Assign, editor.Patch.PadMode);
    }

    [Fact]
    public void AutomatedCardFeedback_MovesThePointOnTheFeedbackKnob()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenEditor(main, track);
        ApplyDx7(editor, 5);
        editor.Change("test.feedback", sound => sound.FeedbackAmount = 2.0);
        FmSynthesizer synthesizer = Synthesizer(track);
        FmPatch resting = (FmPatch)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        synthesizer.LoadPatch(resting);
        MonoKnobViewModel feedback = Knob(Module(editor, "algorithm").Section, "Fm_FeedbackAmount");
        editor.RefreshLiveControls(1_000);
        editor.RefreshLiveControls(2_000);
        Assert.False(feedback.HasLiveMotion);

        FmPatch automated = resting.Clone();
        automated.FeedbackAmount = 6.0;
        synthesizer.LoadPatch(automated);
        editor.RefreshLiveControls(2_100);
        Assert.True(feedback.HasLiveMotion);
        Assert.Equal(feedback.Scale.ToPosition(6.0), feedback.LivePosition, 3);
        Assert.Equal(2.0, feedback.Value, 6);
    }

    [Fact]
    public void EveryTextKey_IsTranslated()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        FmEditorViewModel editor = OpenEditor(main);
        string folder = RepositoryFolder();
        HashSet<string> english = Keys(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.resx"));
        HashSet<string> german = Keys(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.de.resx"));

        List<string> used = [];
        void AddControl(MonoControlViewModel control)
        {
            if (control is MonoSharedSlotViewModel shared)
            {
                AddControl(shared.Primary);
                AddControl(shared.Alternative);
                return;
            }

            used.Add(control.LabelKey);
            used.Add(control.HelpKey);
            if (control is MonoChoiceViewModel choice)
            {
                used.AddRange(choice.OptionNames.Where(name => name.StartsWith("Fm", StringComparison.Ordinal) || name.StartsWith("Mono_", StringComparison.Ordinal)));
            }
        }

        foreach (MonoSectionViewModel section in editor.AllSections)
        {
            used.Add(section.Title);
            used.Add(section.HelpKey);
            foreach (MonoControlViewModel control in section.AllControls)
            {
                AddControl(control);
            }
        }

        foreach (SoundModuleViewModel module in editor.SignalPath.Modules)
        {
            used.Add(module.ShortTitle);
            used.AddRange(module.Groups.SelectMany(group => (string[])[group.Title, group.HelpKey]));
            foreach (MonoControlViewModel control in module.HeadControls)
            {
                AddControl(control);
            }
        }

        foreach (FmMatrixSlotViewModel slot in editor.Slots)
        {
            AddControl(slot.Source);
            AddControl(slot.Via);
            AddControl(slot.Destination);
            AddControl(slot.Amount);
        }

        foreach (MonoPadAssignmentViewModel assignment in editor.PadAssignments)
        {
            AddControl(assignment.Destination);
            AddControl(assignment.Amount);
        }

        used.AddRange(editor.ModulationStrip.Tabs.SelectMany(tab => (string[])[tab.Title, tab.HelpKey]));
        used.AddRange(editor.Envelopes.Items.Select(item => item.Name));
        used.AddRange(Enum.GetNames<FmModulationSource>().Select(name => "FmSource_" + name));
        used.AddRange(Enum.GetNames<FmModulationDestination>().Where(name => !name.StartsWith("Operator", StringComparison.Ordinal)).Select(name => "FmDestination_" + name));
        used.AddRange(Enum.GetNames<FmOperatorMode>().Select(name => "FmModeAmount_" + name));
        used.AddRange(
        [
            "Fm_TagCarrier", "Fm_TagModulator", "Fm_TagUnused", "Fm_Free", "Fm_CarrierCount", "Fm_DescRatio", "Fm_DescCarrier", "Fm_DescModulatorOf", "Fm_DescUnused",
            "Fm_DescCarriers", "Fm_DescFeedback", "Fm_DescFilter", "Fm_DescFilterOff", "Fm_DescOutput", "Fm_SourceOwn", "Fm_MatrixFull", "Fm_MatrixFullStandard",
            "Fm_MacrosHint", "Fm_PitchEnvelopeShort", "Fm_PitchEnvelopeTargets", "Fm_ReasonNotWired", "Fm_FixTwoStacks", "Fm_ReasonOperatorOff", "Fm_FixOperatorOn",
            "Fm_ReasonNoInput", "Fm_ReasonModeWithoutAmount", "Fm_FixModeFilter", "Fm_ReasonNotSpectral", "Fm_FixSpectralAll", "Fm_ReasonNotResonant",
            "Fm_FixSpectralResonant", "Fm_ReasonFilterOff", "Fm_FixFilterLowPass24", "Fm_ReasonFeedbackOff", "Fm_FixFeedbackThree", "Fm_FixUnisonTwo", "Fm_FixGlideOn",
            "Fm_FixMpeOn", "Fm_ReasonMorphXY", "Help_Fm_Beginner", "Help_Fm_SoundName", "Help_Fm_Solo", "Help_Fm_EnvelopeDisplay", "Help_Fm_AlgorithmDisplay",
            "Help_Fm_Pages", "Fm_PageSound", "Fm_PagePresets", "Fm_Solo", "Fm_EnvelopeHint", "Fm_DiagramHint", "Fm_Template", "Fm_Output", "Fm_Feedback",
            "Fm_BeginnerTitle", "Fm_BeginnerHint", "Fm_Wiring", "Fm_WiringHint", "Fm_MinimumWidth",
        ]);
        string[] missing = [.. used.Distinct().Where(key => !english.Contains(key) || !german.Contains(key))];
        Assert.True(missing.Length == 0, string.Join(", ", missing));
    }

    private static HashSet<string> Keys(string path)
        => [.. XDocument.Load(path).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];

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

    // Ein Block im Instrument-Knoten übernimmt das neue Instrument (sonst erst im Audio-Thread).
    private static FmSynthesizer Synthesizer(TrackViewModel track)
    {
        track.Runtime.InstrumentNode.Process(new ProcessContext(48_000, 256, 0, 120, false));
        return (FmSynthesizer)track.Runtime.InstrumentNode.Instrument;
    }

    private static void ApplyDx7(FmEditorViewModel editor, int number) => editor.Change("test.algorithm", sound =>
    {
        FmAlgorithms.Dx7(number).ApplyTo(sound);
        for (int index = 1; index <= FmPatch.OperatorCount; index++)
        {
            sound.Operator(index).IsEnabled = index <= 6;
        }
    });

    private static AF.Mixer.ViewModels.Devices.InstrumentCardViewModel Card(MainViewModel main) => main.InstrumentEditors[0].Card;

    private static SoundModuleViewModel Module(FmEditorViewModel editor, string id) => editor.SignalPath.Modules.First(module => module.Id == id);

    private static MonoControlViewModel Control(MonoSectionViewModel section, string label)
        => section.AllControls.SelectMany(control => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : (MonoControlViewModel[])[control])
            .First(control => control.LabelKey == label);

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label) => (MonoKnobViewModel)Control(section, label);

    private static void Set(MonoKnobViewModel knob, double value) => knob.Position = knob.Scale.ToPosition(value);

    private static TrackViewModel Track(MainViewModel main) => main.Tracks.First(track => track.InstrumentKind == InstrumentKind.FmSynth);

    private static FmEditorViewModel OpenEditor(MainViewModel main, TrackViewModel? track = null)
    {
        track ??= Track(main);
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).FmEditor!;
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
        return main;
    }
}
