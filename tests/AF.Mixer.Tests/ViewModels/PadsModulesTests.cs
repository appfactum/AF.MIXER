using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>
/// Kompakte Oberfläche von AF Pads (Variante B): acht Felder des gewählten Pads, Sperren mit Grund und Lösung, Gruppen im
/// Experten-Modus, Quellen zum Ziehen und die Matrix je Pad, Bewegung beim Spielen.
/// </summary>
public sealed class PadsModulesTests
{
    private static readonly string[] ModuleIds = ["play", "layers", "pitch", "filter", "character", "envelope", "effects", "output"];

    [Fact]
    public void SignalPath_HasEightFields_WithGroupsOnlyForExperts()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        PadsEditorViewModel editor = OpenEditor(main);
        SignalPathViewModel path = editor.SignalPath;
        Assert.Equal(ModuleIds, path.Modules.Select(module => module.Id));
        Assert.Equal("layers", path.SelectedModule?.Id);
        Assert.All(path.Modules, module =>
        {
            Assert.False(string.IsNullOrEmpty(module.ShortTitle));
            Assert.False(string.IsNullOrEmpty(module.Description));
            Assert.True(module.DetailControls.Count <= SoundModuleViewModel.MaxDetailControls, module.Id);
        });

        // Felder: Werte statt Regler bei Spielen, Ebenen und Effekten; Köpfe der Detailfelder.
        SoundModuleViewModel layers = Module(editor, "layers");
        Assert.True(layers.HasTileValue);
        Assert.Equal("Pads_OneLayer", layers.TileValue);
        Assert.Equal("Pads_PadLayerMode_Velocity", layers.TileCaption);
        Assert.True(layers.Display is PadsLayerDisplayViewModel);
        Assert.Equal(["Pads_LayerMode"], layers.HeadControls.Select(control => control.LabelKey));
        Assert.Equal(9, layers.DetailControls.Count);
        Assert.False(layers.ShowsGroups);
        Assert.Equal(["Pads_FilterType"], Module(editor, "filter").HeadControls.Select(control => control.LabelKey));
        Assert.Equal(["Pads_EnvelopeMode"], Module(editor, "envelope").HeadControls.Select(control => control.LabelKey));
        Assert.Equal(["Pads_Mute", "Pads_Solo"], Module(editor, "output").HeadControls.Select(control => control.LabelKey));
        Assert.Equal(["Pads_Level", "Pads_Pan"], Module(editor, "output").PrimaryControls.Select(control => control.LabelKey));
        Assert.Equal("Pads_PadPlayMode_OneShot", Module(editor, "play").TileValue);
        Assert.Equal(8, Module(editor, "play").DetailControls.Count);

        // Experte: Anschlagsbereiche dazu, elf Regler – darum die Gruppen Ebene und Synth.
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.True(layers.ShowsGroups);
        Assert.Equal(["Pads_GroupLayer", "Pads_GroupSynth"], layers.Groups.Select(group => group.Title));
        Assert.Equal(10, Module(editor, "play").DetailControls.Count);
        Assert.All(path.Modules, module => Assert.True(module.DetailControls.Count <= SoundModuleViewModel.MaxDetailControls, module.Id));
        Assert.Equal(8, editor.VisibleSlots.Count);
        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.Equal(PadsEditorViewModel.StandardSlotCount, editor.VisibleSlots.Count);

        // Das Fenster öffnet in der Größe der übrigen kompakten Editoren.
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.Pads);
        Assert.Equal(InstrumentEditorWindowState.PolyDefaultWidth, track.Runtime.Definition.InstrumentEditor.Width);
    }

    [Fact]
    public void LockedControls_NameTheirReason_AndTheFixIsOneUndoStep()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        PadsEditorViewModel editor = OpenEditor(main);
        editor.SelectedPadIndex = 0; // Kick (Synth-Ebene)

        // Synth-Ebene: Dehnen gesperrt, ohne Lösung.
        MonoSectionViewModel layers = Section(editor, "Pads_SectionLayers");
        MonoControlViewModel stretch = Control(layers, "Pads_Stretch");
        Assert.True(stretch.IsLocked);
        Assert.Equal("Pads_ReasonSynthStretch", stretch.InactiveReason);
        Assert.False(stretch.HasFix);
        Assert.False(Control(layers, "Pads_SynthKind").IsLocked);

        // Anschlagsbereiche nur „Nach Anschlag“.
        editor.HeadControls.OfType<MonoChoiceViewModel>().First(control => control.LabelKey == "Pads_LayerMode").Select((int)PadLayerMode.All);
        MonoControlViewModel low = Control(layers, "Pads_VelocityLow");
        Assert.True(low.IsLocked);
        Assert.Equal("Pads_FixByVelocity", low.FixText);
        low.FixCommand.Execute(null);
        Assert.Equal(PadLayerMode.Velocity, editor.SelectedPad.LayerMode);
        Assert.False(low.IsLocked);

        // Filter aus: der ganze Kasten gesperrt, die Filterart im Kopf bleibt bedienbar.
        MonoSectionViewModel filter = Section(editor, "Pads_SectionFilter");
        Assert.Equal(PadFilterType.Off, editor.SelectedPad.FilterType);
        Assert.True(Module(editor, "filter").IsLocked);
        Assert.True(Control(filter, "Pads_Cutoff").IsLocked);
        Assert.Equal("Pads_ReasonFilterOff", filter.InactiveReason);
        filter.FixCommand.Execute(null);
        Assert.Equal(PadFilterType.LowPass, editor.SelectedPad.FilterType);
        Assert.False(Control(filter, "Pads_Cutoff").IsLocked);
        main.UndoCommand.Execute(null);
        Assert.Equal(PadFilterType.Off, editor.SelectedPad.FilterType);

        // Hüllkurve: aus sperrt Anstieg, Halten und Länge; One-Shot sperrt Ausklingen. Halten ↔ Haltepegel auf einem Platz.
        MonoSectionViewModel envelope = Section(editor, "Pads_SectionEnvelope");
        Assert.Equal(PadEnvelopeMode.Off, editor.SelectedPad.EnvelopeMode);
        MonoControlViewModel attack = Control(envelope, "Pads_Attack");
        Assert.True(attack.IsLocked);
        attack.FixCommand.Execute(null);
        Assert.Equal(PadEnvelopeMode.Ahd, editor.SelectedPad.EnvelopeMode);
        MonoSharedSlotViewModel holdOrSustain = envelope.AllControls.OfType<MonoSharedSlotViewModel>().Single();
        Assert.Equal("Pads_Hold", holdOrSustain.Current.LabelKey);
        editor.HeadControls.OfType<MonoChoiceViewModel>().First(control => control.LabelKey == "Pads_EnvelopeMode").Select((int)PadEnvelopeMode.Adsr);
        Assert.Equal("Pads_Sustain", holdOrSustain.Current.LabelKey);
        MonoControlViewModel release = Control(envelope, "Pads_Release");
        Assert.True(release.IsLocked);
        Assert.Equal("Pads_ReasonOneShotRelease", release.InactiveReason);
        release.FixCommand.Execute(null);
        Assert.Equal(PadPlayMode.Gate, editor.SelectedPad.PlayMode);

        // Spielen: ohne Choke-Gruppe keine Art; „Abschneiden“ sperrt die Ausblendzeit; Wirbel sperrt die Flam-Zeit.
        MonoSectionViewModel play = Section(editor, "Pads_SectionPlay");
        MonoControlViewModel fade = Control(play, "Pads_ChokeFade");
        Assert.Equal(0, editor.SelectedPad.ChokeGroup);
        Assert.Equal("Pads_ReasonNoChoke", fade.InactiveReason);
        fade.FixCommand.Execute(null);
        Assert.Equal(1, editor.SelectedPad.ChokeGroup);
        Assert.Equal("Pads_ReasonChokeCut", fade.InactiveReason);
        fade.FixCommand.Execute(null);
        Assert.Equal(PadChokeMode.Fade, editor.SelectedPad.ChokeMode);
        Assert.False(fade.IsLocked);
        ((MonoChoiceViewModel)Control(play, "Pads_Articulation")).Select((int)PadArticulation.Roll);
        Assert.True(Control(play, "Pads_FlamTime").IsLocked);
        Assert.False(Control(play, "Pads_RollDivision").IsLocked);
        Assert.Contains("1/32", Module(editor, "play").TileCaption, StringComparison.Ordinal);
        Assert.True(editor.PlayDisplay.Hits.Count > 10);
    }

    [Fact]
    public void SampleLayers_LockTheSynthControls_TheFixAddsAndSelectsASynthLayer()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        PadsEditorViewModel editor = OpenEditor(main);
        editor.SelectedPadIndex = 2;
        editor.DropFiles([WaveFile("pads-modules-snare")], 2);
        Assert.Equal(PadLayerSource.File, editor.SelectedLayer!.Source);

        MonoSectionViewModel layers = Section(editor, "Pads_SectionLayers");
        MonoControlViewModel kind = Control(layers, "Pads_SynthKind");
        Assert.True(kind.IsLocked);
        Assert.Equal("Pads_FixAddSynthLayer", kind.FixText);
        Assert.False(Control(layers, "Pads_Stretch").IsLocked);
        Assert.True(editor.LayerDisplay.HasEdges);
        Assert.True(editor.LayerDisplay.SourceText.StartsWith("Pads_SourceFile", StringComparison.Ordinal));

        kind.FixCommand.Execute(null);
        Assert.Equal(2, editor.SelectedPad.Layers.Count);
        Assert.Equal(1, editor.SelectedLayerIndex);
        Assert.False(kind.IsLocked);
        Assert.False(editor.LayerDisplay.HasEdges);
        Assert.Equal(2, editor.LayerDisplay.Zones.Count);

        // Leeres Pad: alle klingenden Module gesperrt, die Lösung legt eine Synth-Ebene an.
        editor.SelectedPadIndex = 30;
        Assert.False(editor.SelectedPad.HasSound);
        Assert.True(Module(editor, "pitch").IsLocked);
        Assert.Equal("Pads_ReasonEmptyPad", Module(editor, "pitch").InactiveReason);
        Assert.Equal("Pads_EmptyPad", Module(editor, "layers").TileValue);
        Section(editor, "Pads_SectionPitch").FixCommand.Execute(null);
        Assert.True(editor.SelectedPad.HasSound);
        Assert.False(Module(editor, "pitch").IsLocked);
    }

    [Fact]
    public void DraggedSources_FillTheSlotsOfThePad_ShowTheirLinks_AndReachTheEngine()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        PadsEditorViewModel editor = OpenEditor(main);
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.Pads);
        editor.SelectedPadIndex = 0;
        ISoundModulationHost host = editor;
        MonoKnobViewModel pitch = (MonoKnobViewModel)Control(Section(editor, "Pads_SectionPitch"), "Pads_Pitch");
        Assert.True(pitch.IsModulatable);
        Assert.False(pitch.HasModulation);

        // Mod-Hüllkurve auf die Tonhöhe: Platz 1, +12 HT, ein Rückgängig-Schritt.
        host.Assign(editor.Sources[2], (int)PadModulationTarget.Pitch);
        PadModulationSlot slot = editor.SelectedPad.Modulation!.Slots[0];
        Assert.Equal(PadModulationSource.Envelope, slot.Source);
        Assert.Equal(PadModulationTarget.Pitch, slot.Target);
        Assert.Equal(0.5, slot.Amount);
        Assert.True(pitch.HasModulation);
        Assert.Equal("Brush.Track.Amber", pitch.ModulationColorKey);
        Assert.Equal(0.5 * 24.0 / 72.0, pitch.ModulationAmount, 6);
        SoundModuleViewModel pitchModule = Module(editor, "pitch");
        Assert.True(pitchModule.IsModulated);
        Assert.Equal("+12.0 Mono_UnitSemitones", pitchModule.Modulations[0].AmountText.Replace(',', '.'));
        Assert.Single(editor.Sources[2].Targets);
        Assert.True(editor.ModulationStrip.Tabs.First(tab => tab.Id == "envelope").IsUsed);
        PadsParameters played = (PadsParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);
        Assert.Equal(PadModulationSource.Envelope, played.Pads[0].Modulation!.Slots[0].Source);

        // Zufall auf Panorama, Anschlag auf Frequenz, LFO auf Pegel: Standard füllt vier Plätze, der fünfte meldet „voll“.
        host.Assign(editor.Sources[1], (int)PadModulationTarget.Pan);
        host.Assign(editor.Sources[0], (int)PadModulationTarget.Cutoff);
        host.Assign(editor.Sources[3], (int)PadModulationTarget.Level);
        Assert.Equal(4, editor.VisibleSlots.Count(visible => visible.IsUsed));
        host.Assign(editor.Sources[3], (int)PadModulationTarget.Drive);
        Assert.Equal(4, editor.SelectedPad.Modulation!.Slots.Count(candidate => candidate.IsUsed));
        Assert.True(editor.Slots[1].Amount.ValueText.StartsWith('±'));

        // Rechtsklick: stärker, umkehren, entfernen.
        IReadOnlyList<AF.Mixer.ViewModels.Menus.MenuEntryViewModel> menu = host.MenuFor((int)PadModulationTarget.Pitch);
        Assert.Single(menu);
        editor.ScaleSlot(0, -1.0);
        Assert.Equal(-0.5, editor.SelectedPad.Modulation!.Slots[0].Amount);
        editor.RemoveSlot(0);
        Assert.False(pitch.HasModulation);
        main.UndoCommand.Execute(null);
        Assert.True(pitch.HasModulation);

        // „+ Modulation“: ein vorbereiteter Platz ohne Quelle in der Matrix, hervorgehoben.
        editor.RemoveSlot(3);
        host.AddModulation((int)PadModulationTarget.Resonance);
        Assert.Equal("matrix", editor.ModulationStrip.SelectedTab?.Id);
        Assert.Equal(3, editor.HighlightedSlot);
        Assert.True(editor.Slots[3].IsUsed);
        Assert.False(editor.Slots[3].IsActive);
        editor.Slots[3].Source.Select((int)PadModulationSource.Lfo);
        Assert.True(editor.Slots[3].IsActive);
        Assert.Equal("Brush.Track.Violet", editor.Slots[3].ColorKey);

        // Jedes Pad hat seine eigene Matrix.
        editor.SelectedPadIndex = 1;
        Assert.DoesNotContain(editor.Slots, candidate => candidate.IsUsed);
        Assert.False(pitch.HasModulation);
    }

    [Fact]
    public void SourcesAndKit_ShowTheirControls_AndTheLfoSharesRateAndNote()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        PadsEditorViewModel editor = OpenEditor(main);
        Assert.Equal(["velocity", "random", "envelope", "lfo", "kit", "recording", "matrix"], editor.ModulationStrip.Tabs.Select(tab => tab.Id));
        Assert.Equal("velocity", editor.ModulationStrip.SelectedTab?.Id);
        Assert.Equal(["Pads_VelocityToLevel", "Pads_VelocityToFilter"], editor.Sources[0].Section.AllControls.Select(control => control.LabelKey));
        Assert.Equal(["volume", "pitch", "length", "brightness"], editor.KitMacros.Select(macro => macro.Identifier));

        // LFO: mit Sync der Takt, ohne das Tempo in Hz – auf einem Platz. Änderungen legen die Modulation des Pads an.
        Assert.Null(editor.SelectedPad.Modulation);
        MonoSharedSlotViewModel rate = editor.Sources[3].Section.AllControls.OfType<MonoSharedSlotViewModel>().Single();
        Assert.Equal("Pads_LfoDivision", rate.Current.LabelKey);
        ((MonoToggleViewModel)editor.Sources[3].Section.AllControls.First(control => control.LabelKey == "Pads_LfoSync")).IsChecked = false;
        Assert.NotNull(editor.SelectedPad.Modulation);
        Assert.Equal("Pads_LfoRate", rate.Current.LabelKey);

        // Mod-Hüllkurve: Bild folgt dem Abklingen.
        MonoKnobViewModel decay = (MonoKnobViewModel)editor.Sources[2].Section.AllControls.First(control => control.LabelKey == "Pads_ModDecay");
        decay.Position = 0.9;
        Assert.True(editor.SelectedPad.Modulation!.EnvelopeDecayMilliseconds > 1_000.0);
        Assert.Equal(ModuleVisualKind.Line, editor.Sources[2].Visual.Kind);
    }

    [Fact]
    public void PlayedPad_MovesTheModulatedKnob()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        PadsEditorViewModel editor = OpenEditor(main);
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.Pads);
        editor.SelectedPadIndex = 0;
        editor.Assign(PadModulationSource.Velocity, PadModulationTarget.Pitch);
        MonoKnobViewModel pitch = (MonoKnobViewModel)Control(Section(editor, "Pads_SectionPitch"), "Pads_Pitch");

        PadsInstrument instrument = Instrument(track);
        editor.RefreshLive();
        Assert.False(pitch.HasLiveMotion);
        instrument.TriggerPad(0, 1f);
        float[] left = new float[256];
        float[] right = new float[256];
        instrument.Render(left, right);
        editor.RefreshLive();
        Assert.True(pitch.HasLiveMotion);
        Assert.Equal(pitch.Scale.ToPosition(pitch.Value) + (0.1 * 24.0 / 72.0), pitch.LivePosition, 3);
    }

    [Fact]
    public void EveryTextKey_IsTranslated()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        PadsEditorViewModel editor = OpenEditor(main);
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
                used.AddRange(choice.OptionNames.Where(name => name.StartsWith("Pads_", StringComparison.Ordinal)));
            }
        }

        foreach (MonoSectionViewModel section in editor.ModuleSections.Concat(editor.SourceSections))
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
        }

        foreach (MonoControlViewModel control in editor.HeadControls)
        {
            AddControl(control);
        }

        foreach (PadsMatrixSlotViewModel slot in editor.Slots)
        {
            AddControl(slot.Source);
            AddControl(slot.Target);
            AddControl(slot.Amount);
        }

        used.AddRange(editor.ModulationStrip.Tabs.SelectMany(tab => (string[])[tab.Title, tab.HelpKey]));
        used.AddRange(Enum.GetNames<PadModulationSource>().Select(name => "Pads_PadModulationSource_" + name));
        used.AddRange(Enum.GetNames<PadModulationTarget>().Select(name => "Pads_PadModulationTarget_" + name));
        used.AddRange(Enum.GetNames<PadLfoShape>().Select(name => "Pads_PadLfoShape_" + name));
        used.AddRange(
        [
            "Pads_ReasonNoChoke", "Pads_FixChoke", "Pads_ReasonChokeCut", "Pads_FixChokeFade", "Pads_ReasonNoFlam", "Pads_FixFlam", "Pads_ReasonNoRoll", "Pads_FixRoll",
            "Pads_ReasonNotByVelocity", "Pads_FixByVelocity", "Pads_ReasonSynthStretch", "Pads_ReasonNotSynth", "Pads_FixAddSynthLayer", "Pads_ReasonEmptyPad",
            "Pads_ReasonFilterOff", "Pads_FixFilterLowPass", "Pads_ReasonEnvelopeOff", "Pads_FixEnvelopeAhd", "Pads_ReasonOneShotRelease", "Pads_FixPlayGate",
            "Pads_ReasonFirstEffect", "Pads_KitHint", "Pads_MatrixFull", "Pads_MatrixFullStandard", "Pads_EmptyPad", "Pads_OneLayer", "Pads_LayerCount",
            "Pads_EffectsUsed", "Pads_DescPad", "Pads_DescLayer", "Pads_DescVelocityRange", "Pads_DescFilterOff", "Pads_SourceFile", "Pads_SourceFactory",
            "Pads_SourceSynth", "Pads_VelocityMap", "Pads_VelocityMapInactive", "Pads_EnvelopeNatural", "Pads_ChokeNoGroup", "Pads_ChokeNoGroupText",
            "Pads_ChokeTitle", "Pads_ChokeText", "Pads_ChokeHowCut", "Pads_ChokeHowFade", "Pads_DragSourceHint",
        ]);
        string[] missing = [.. used.Distinct().Where(key => !english.Contains(key) || !german.Contains(key))];
        Assert.True(missing.Length == 0, string.Join(", ", missing));
    }

    private static SoundModuleViewModel Module(PadsEditorViewModel editor, string id) => editor.SignalPath.Modules.First(module => module.Id == id);

    private static MonoSectionViewModel Section(PadsEditorViewModel editor, string layoutKey)
        => editor.ModuleSections.Concat(editor.SourceSections).First(section => section.LayoutKey == layoutKey);

    private static MonoControlViewModel Control(MonoSectionViewModel section, string labelKey)
        => section.AllControls.SelectMany(control => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : (IEnumerable<MonoControlViewModel>)[control])
            .First(control => control.LabelKey == labelKey);

    // Ein Block im Instrument-Knoten übernimmt das Kit (sonst erst im Audio-Thread).
    private static PadsInstrument Instrument(TrackViewModel track)
    {
        track.Runtime.InstrumentNode.Process(new ProcessContext(48_000, 256, 0, 120, false));
        return (PadsInstrument)track.Runtime.InstrumentNode.Instrument;
    }

    private static string WaveFile(string name)
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-pads-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name + ".wav");
        float[] samples = [.. Enumerable.Range(0, 4_800).Select(index => (float)(0.5 * Math.Sin(index * 0.1) * Math.Exp(-index / 1_200.0)))];
        Dsp.AfPadsCoreTests.WriteWave(path, samples, stereo: false);
        return path;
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

    private static PadsEditorViewModel OpenEditor(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Pads, PadsKits.DefaultIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).PadsEditor!;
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
        main.PadsPresetLibrary.FolderPath = empty;
        return main;
    }
}
