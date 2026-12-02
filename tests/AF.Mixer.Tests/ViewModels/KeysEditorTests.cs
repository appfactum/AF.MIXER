using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>AF Keys: Umstellung alter Projekte, Katalog und Editor (Schichten, Modelle, Mechanik, Pad, Texte).</summary>
public sealed class KeysEditorTests
{
    [Fact]
    public void Catalog_OffersAfKeysInsteadOfPianoAndElectricPiano()
    {
        Assert.Contains(InstrumentCatalog.Kinds, info => info.Kind == InstrumentKind.Keys);
        Assert.DoesNotContain(InstrumentCatalog.Kinds, info => info.Kind is InstrumentKind.Piano or InstrumentKind.ElectricPiano);
        foreach (string identifier in (string[])["piano.concert-grand", "piano.bright-pop", "piano.upright-saloon", "epiano.classic-tine", "epiano.barking-tine", "epiano.mellow-tine", "epiano.reed"])
        {
            Assert.NotNull(AfKeysPresets.FindByIdentifier(identifier));
        }

        Assert.True(InstrumentFactory.CreateForTrack(new TrackDefinition { InstrumentKind = InstrumentKind.Keys, PresetIdentifier = "epiano.reed" }) is KeysInstrument);
    }

    [Fact]
    public void Migration_TurnsOldTracksIntoAfKeys_KeepsMacrosAutomationAndSound()
    {
        ProjectDocument project = new();
        TrackDefinition piano = new()
        {
            InstrumentKind = InstrumentKind.Piano,
            PresetIdentifier = "piano.bright-pop",
            InstrumentMacros = { ["hardness"] = 70.0, ["inharmonicity"] = 150.0, ["volume"] = 60.0 },
            AutomationLanes = { new AutomationLaneDefinition { TargetKey = RoutingKeys.InstrumentMacro("hardness") } },
        };
        TrackDefinition electric = new()
        {
            InstrumentKind = InstrumentKind.ElectricPiano,
            PresetIdentifier = "unknown",
            InstrumentMacros = { ["tremoloDepth"] = 40.0 },
        };
        project.Tracks.Add(piano);
        project.Tracks.Add(electric);

        Assert.Equal(2, InstrumentCatalog.MigrateLegacyInstrumentData(project));
        Assert.Equal(InstrumentKind.Keys, piano.InstrumentKind);
        Assert.Equal("piano.bright-pop", piano.PresetIdentifier);
        Assert.Equal(70.0, piano.InstrumentMacros["brightness"]);
        Assert.Equal(60.0, piano.InstrumentMacros["volume"]);
        Assert.False(piano.InstrumentMacros.ContainsKey("inharmonicity"));
        Assert.Equal(RoutingKeys.InstrumentMacro("brightness"), piano.AutomationLanes[0].TargetKey);
        Assert.Equal(1.5, KeysSerializer.TryDecode(piano.InstrumentData)!.LayerA.Stiffness, 3);

        Assert.Equal(InstrumentKind.Keys, electric.InstrumentKind);
        Assert.Equal("epiano.classic-tine", electric.PresetIdentifier);
        Assert.Equal(40.0, electric.InstrumentMacros["tremolo"]);
        Assert.Equal(string.Empty, electric.InstrumentData);

        KeysParameters sounding = (KeysParameters)InstrumentFactory.CreateParameters(piano);
        Assert.Equal(0.7, sounding.LayerA.Brightness, 6);
        Assert.Equal(0, InstrumentCatalog.MigrateLegacyInstrumentData(project));
    }

    [Fact]
    public void Editor_IsShownOnAllLevels_WithPagesFromStandard()
    {
        using MainViewModel main = CreateMainViewModel();
        InstrumentEditorViewModel window = OpenWindow(main, KeysTrack(main));
        Assert.True(window.ShowsKeysEditor);
        Assert.False(window.ShowsParameterList);
        KeysEditorViewModel editor = window.KeysEditor!;

        main.Complexity.SetAll(ComplexityLevel.Beginner);
        Assert.False(editor.ShowsPages);
        Assert.True(editor.ShowsPad);
        Assert.Equal(Enum.GetValues<KeysModel>().Length, editor.BeginnerTiles.Count);
        Assert.Equal(["brightness", "room", "volume"], editor.BigMacros.Select(macro => macro.Identifier));

        // Ab Standard: Klang und Klänge; eine Anordnung je Seite und Stufe, keine eingebaute (vier feste Kästen).
        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.True(editor.ShowsSoundPage);
        Assert.True(editor.ShowsPad);
        Assert.Equal("Keys|Keys|Sound|Standard", window.LayoutScope);
        editor.Families.Single(family => family.Family == KeysFamily.PluckedKeys).IsSelected = true;
        Assert.Equal("Keys|Keys|Sound|Standard", window.LayoutScope);
        Assert.Null(DefaultEditorLayouts.For(window.LayoutScope));
        editor.IsPresetsPage = true;
        Assert.True(editor.ShowsPresetsPage);
        Assert.False(editor.ShowsPad);
        Assert.Equal("Keys|Keys|Presets|Standard", window.LayoutScope);
    }

    [Fact]
    public void SelectingAModel_KeepsTheLayerEffects_AndIsUndoable()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = KeysTrack(main);
        KeysEditorViewModel editor = OpenWindow(main, track).KeysEditor!;
        editor.EffectsSection.AllControls.OfType<MonoToggleViewModel>().Single(toggle => toggle.Label == "Keys_CompressorOn").IsChecked = true;

        editor.Families.Single(family => family.Family == KeysFamily.ElectricPiano).IsSelected = true;
        Assert.Equal(KeysModel.Tine, editor.CurrentLayer.Model);
        Assert.True(editor.CurrentLayer.IsCompressorOn);
        Assert.Equal(0.0, editor.Sound.StretchTuning);
        editor.ModelTiles.Single(tile => tile.Model == KeysModel.Reed).IsSelected = true;
        Assert.Equal(KeysModel.Reed, KeysSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.LayerA.Model);

        main.UndoCommand.Execute(null);
        Assert.Equal(KeysModel.Tine, editor.CurrentLayer.Model);
    }

    [Fact]
    public void LayerB_IsCreatedWithBPlus_AndControlsFollowTheSelectedLayer()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        KeysEditorViewModel editor = OpenWindow(main, KeysTrack(main)).KeysEditor!;
        Assert.False(editor.HasSecondLayer);
        Assert.True(editor.LayerTabs[1].IsAddButton);
        Assert.Equal("+", editor.LayerTabs[1].ModelText);
        Assert.True(editor.LayerTabs[0].IsSelected);
        Assert.False(editor.LayerTabs[1].IsSelected);

        // „B +“: zweite Schicht (Layer) und gleich gewählt – ein Rückgängig-Schritt.
        editor.LayerTabs[1].IsSelected = true;
        Assert.Equal(KeysLayerMode.Layer, editor.Sound.Mode);
        Assert.Equal(1, editor.SelectedLayer);
        Assert.False(editor.LayerTabs[1].IsAddButton);
        Assert.True(editor.LayerTabs[1].IsSelected);
        Assert.Equal("Keys_KeysLayerMode_Layer", editor.ModeText);

        MonoKnobViewModel brightness = editor.InstrumentSection.AllControls.OfType<MonoKnobViewModel>().Single(knob => knob.Label == "Keys_Brightness");
        brightness.Position = 0.9;
        Assert.Equal(0.9, editor.Sound.LayerB.Brightness, 2);
        Assert.True(Math.Abs(editor.Sound.LayerA.Brightness - 0.9) > 0.01);

        // Split-Punkt wirkt nur im Split: gesperrt stehen, Lösung „Split“.
        MonoKnobViewModel split = editor.LayersSection.AllControls.OfType<MonoKnobViewModel>().Single(knob => knob.Label == "Keys_SplitPoint");
        Assert.Contains(split, editor.LayersSection.VisibleControls);
        Assert.True(split.IsLocked);
        split.FixCommand.Execute(null);
        Assert.Equal(KeysLayerMode.Split, editor.Sound.Mode);
        editor.SplitNote = 55;
        Assert.Equal(55, editor.Sound.SplitNote);
        Assert.Equal("Keys_ModeSplitAt", editor.ModeText);
        Assert.Equal(2, editor.KeyboardTab.Zones.Count);

        editor.SetMode(KeysLayerMode.Solo);
        Assert.Equal(0, editor.SelectedLayer);
        Assert.True(editor.LayerTabs[1].IsAddButton);
        main.UndoCommand.Execute(null);
        Assert.Equal(KeysLayerMode.Split, editor.Sound.Mode);
    }

    [Fact]
    public void Mechanics_FollowsTheModel_AndCharactersSetSeveralControls()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        KeysEditorViewModel editor = OpenWindow(main, KeysTrack(main)).KeysEditor!;
        editor.Families.Single(family => family.Family == KeysFamily.Grand).IsSelected = true;
        string[] Mechanics() => [.. editor.MechanicsSection.VisibleControls.Select(control => control.LabelKey)];
        Assert.Equal(["Keys_Lid", "Keys_Stiffness", "Keys_Unison"], Mechanics());
        Assert.True(editor.ResonanceSection.IsActive);
        Assert.True(editor.PreampSection.IsLocked);

        editor.Characters.Single(character => character.Name == "Keys_Character_Warm").ApplyCommand.Execute(null);
        Assert.Equal(0.35, editor.CurrentLayer.Brightness, 6);
        Assert.Equal(0.65, editor.CurrentLayer.Lid, 6);

        editor.Families.Single(family => family.Family == KeysFamily.ElectricPiano).IsSelected = true;
        Assert.Equal(["Keys_Bell", "Keys_Voicing"], Mechanics());

        editor.Families.Single(family => family.Family == KeysFamily.PluckedKeys).IsSelected = true;
        Assert.True(editor.IsClavinet);
        Assert.Equal(["Keys_ClavPickup", "Keys_ClavMute"], Mechanics());
        Assert.True(editor.PreampSection.IsActive);
        Assert.True(editor.ResonanceSection.IsLocked);
        editor.Characters.Single(character => character.Name == "Keys_Character_Funk").ApplyCommand.Execute(null);
        Assert.Equal(KeysClavPickup.BothOutOfPhase, editor.CurrentLayer.ClavPickup);

        editor.ModelTiles.Single(tile => tile.Model == KeysModel.Harpsichord).IsSelected = true;
        Assert.True(editor.IsHarpsichord);
        Assert.Empty(Mechanics());
        editor.RegisterTabs.Single(tab => tab.Label == "Keys_Register4").IsChecked = true;
        Assert.True(editor.CurrentLayer.Harpsichord4);
    }

    [Fact]
    public void KeyTuning_ChangesSingleKeys_AndResets()
    {
        using MainViewModel main = CreateMainViewModel();
        KeysEditorViewModel editor = OpenWindow(main, KeysTrack(main)).KeysEditor!;
        KeysKeyTuningViewModel tuning = editor.KeyTuning;
        tuning.SelectNote(69);
        Assert.Equal(48, tuning.KeyIndex);
        tuning.CentsPosition = 0.6;
        tuning.VolumePosition = 0.5;
        Assert.Equal(10.0, editor.Sound.KeyTuningCents[48], 6);
        Assert.Equal(-3.0, editor.Sound.KeyVolumeDecibels[48], 6);
        Assert.Equal(1, tuning.ChangedKeyCount);
        tuning.NextCommand.Execute(null);
        Assert.False(tuning.IsKeyChanged);
        tuning.ResetAllCommand.Execute(null);
        Assert.Equal(0, editor.KeyTuning.ChangedKeyCount);
    }

    [Fact]
    public void PadTargets_AndMorphCorners_AreStoredInTheSound()
    {
        using MainViewModel main = CreateMainViewModel();
        KeysEditorViewModel editor = OpenWindow(main, KeysTrack(main)).KeysEditor!;
        Assert.Equal(["X", "Y", "Z"], editor.PadAxisGroups.Select(group => group.AxisName));
        editor.PadAssignments[1].Destination.Select((int)KeysPadTarget.Wah);
        Assert.Equal(KeysPadTarget.Wah, editor.Sound.PadAssignments[1].Target);
        Assert.Equal(1.0, editor.Sound.PadAssignments[1].Amount);

        editor.MorphCorners[0].StoreCommand.Execute(null);
        Assert.NotNull(editor.Sound.MorphCorners[0]);
        Assert.Equal("Keys_KeysModel_" + editor.CurrentLayer.Model, editor.MorphCorners[0].Description);

        KeysParameters sound = editor.Sound.Clone();
        sound.PadX = 1.0;
        Assert.Equal(Math.Min(1.0, sound.LayerA.Brightness + 0.6), KeysPad.Resolve(sound).LayerA.Brightness, 6);
    }

    [Fact]
    public void EveryTextKey_IsTranslated()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        KeysEditorViewModel editor = OpenWindow(main, KeysTrack(main)).KeysEditor!;
        string folder = RepositoryFolder();
        HashSet<string> english = Keys(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.resx"));
        HashSet<string> german = Keys(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", "Strings.de.resx"));

        List<string> used = [];
        foreach (MonoSectionViewModel section in editor.AllSections.Append(editor.PadSettings))
        {
            used.Add(section.Title);
            used.Add(section.HelpKey);
            foreach (MonoControlViewModel control in section.AllControls)
            {
                used.Add(control.Label);
                used.Add(control.HelpKey);
                if (control is MonoChoiceViewModel choice)
                {
                    used.AddRange(choice.OptionNames.Where(name => name.StartsWith("Keys_", StringComparison.Ordinal)));
                }
            }
        }

        used.AddRange(editor.SignalPath.Modules.SelectMany(module => (string[])[module.ShortTitle, module.Description]));
        used.AddRange(editor.ModulationStrip.Tabs.Select(tab => tab.Title));
        used.AddRange(editor.LayerTabs.Select(tab => tab.HelpKey));
        used.Add("Help_Keys_LayerTab");
        used.Add("Help_Keys_AddLayer");

        foreach (KeysFamily family in Enum.GetValues<KeysFamily>())
        {
            used.AddRange(KeysCharacters.For(family).Select(character => "Keys_Character_" + character.Key));
        }

        used.AddRange(editor.BeginnerTiles.SelectMany(tile => (string[])[tile.Name, tile.Description]));
        used.AddRange(editor.Families.Select(family => family.Name));
        used.AddRange(editor.ClavFilterTabs.Concat(editor.RegisterTabs).Select(tab => tab.Label));
        used.AddRange(Enum.GetNames<KeysPadTarget>().Select(name => "Keys_KeysPadTarget_" + name));
        string[] missing = [.. used.Distinct().Where(key => !english.Contains(key) || !german.Contains(key))];
        Assert.True(missing.Length == 0, string.Join(", ", missing));
    }

    [Fact]
    public void FactoryPresets_CoverAllModelsAndModes_AndAreLevelMatched()
    {
        IReadOnlyList<InstrumentPresetInfo> presets = InstrumentCatalog.PresetsFor(InstrumentKind.Keys);
        Assert.True(presets.Count >= 30, presets.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(presets.Count, presets.Select(preset => preset.Identifier).Distinct().Count());
        Assert.Equal(5, presets.Select(preset => preset.Category).Distinct().Count());
        List<KeysParameters> sounds = [.. presets.Select(preset => AfKeysPresets.FindByIdentifier(preset.Identifier)!.CreateParameters())];
        foreach (KeysModel model in Enum.GetValues<KeysModel>())
        {
            Assert.Contains(sounds, sound => sound.Mode == KeysLayerMode.Solo && sound.LayerA.Model == model);
        }

        Assert.Contains(sounds, sound => sound.Mode == KeysLayerMode.Layer);
        Assert.Contains(sounds, sound => sound.Mode == KeysLayerMode.Split);
        foreach (InstrumentPresetInfo preset in presets)
        {
            double trim = InstrumentLevelCalibration.TrimDecibels(new TrackDefinition { InstrumentKind = InstrumentKind.Keys, PresetIdentifier = preset.Identifier });
            Assert.True(Math.Abs(trim) < 8.0, $"{preset.Identifier}: {trim} dB");
        }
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

    private static TrackViewModel KeysTrack(MainViewModel main) => main.Tracks.First(track => track.InstrumentKind == InstrumentKind.Keys);

    private static InstrumentEditorViewModel OpenWindow(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => editor.Track == track);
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
        main.OrganPresetLibrary.FolderPath = empty;
        main.KeysPresetLibrary.FolderPath = empty;
        return main;
    }
}
