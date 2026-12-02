using System.Xml.Linq;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>
/// Kompakte Oberfläche der AF Keys (Variante B): acht Module in der Reihenfolge des Klangs, Schicht im Kopf, Mechanik je
/// Modell, Sperren mit Grund und Lösung, Regler der Karte statt Klang (auch für Schicht B), Pad-Ziele per Ziehen.
/// </summary>
public sealed class KeysModulesTests
{
    private static readonly string[] ModuleIds = ["instrument", "mechanics", "resonance", "noises", "preamp", "varipan", "effects", "room"];

    [Fact]
    public void SignalPath_HasEightModules_InTheOrderOfTheSound_MechanicsFollowsTheModel()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        KeysEditorViewModel editor = OpenEditor(main);
        SelectModel(editor, KeysModel.ConcertGrand);
        SignalPathViewModel path = editor.SignalPath;
        Assert.Equal(ModuleIds, path.Modules.Select(module => module.Id));
        Assert.Equal("instrument", path.SelectedModule?.Id);
        Assert.All(path.Modules, module =>
        {
            Assert.False(string.IsNullOrEmpty(module.ShortTitle));
            Assert.False(string.IsNullOrEmpty(module.Description));
        });

        // Instrument: Modell als Wert, Familie darunter, Familie und Modelle im großen Bild.
        SoundModuleViewModel instrument = Module(editor, "instrument");
        Assert.True(instrument.HasTileValue);
        Assert.Equal("Keys_KeysModel_ConcertGrand", instrument.TileValue);
        Assert.Equal("Keys_KeysFamily_Grand", instrument.TileCaption);
        Assert.True(instrument.Display is KeysInstrumentDisplayViewModel);
        Assert.DoesNotContain(instrument.Section.AllControls, control => control.LabelKey == "Keys_Hardness");

        // Mechanik: Flügel Deckel und Chorsaiten, E-Piano Bell und Voicing, Clavinet Wippen als Wert.
        SoundModuleViewModel mechanics = Module(editor, "mechanics");
        Assert.False(mechanics.HasTileValue);
        Assert.Equal(["Keys_Lid", "Keys_Unison"], mechanics.PrimaryControls.Select(control => control.LabelKey));
        KeysMechanicsDisplayViewModel picture = (KeysMechanicsDisplayViewModel)mechanics.Display!;
        Assert.True(picture.ShowsLid);
        SelectModel(editor, KeysModel.Tine);
        Assert.Equal(["Keys_Bell", "Keys_Voicing"], mechanics.PrimaryControls.Select(control => control.LabelKey));
        Assert.True(picture.ShowsTine);
        SelectModel(editor, KeysModel.Clavinet);
        Assert.True(mechanics.HasTileValue);
        Assert.True(picture.ShowsClavFilters);
        Assert.False(string.IsNullOrEmpty(mechanics.TileValue));
        SelectModel(editor, KeysModel.Harpsichord);
        Assert.True(picture.ShowsRegisters);
        Assert.Empty(mechanics.DetailControls);

        // Effekte: Standard das Wesentliche ohne Gruppen, Experte drei feste Gruppen.
        SoundModuleViewModel effects = Module(editor, "effects");
        Assert.False(effects.ShowsGroups);
        Assert.Equal(8, effects.DetailControls.Count);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.True(effects.ShowsGroups);
        Assert.Equal(["Keys_Compressor", "Keys_Modulation", "Keys_Delay"], effects.Groups.Select(group => group.Title));
        Assert.All(path.Modules, module => Assert.True(module.DetailControls.Count <= SoundModuleViewModel.MaxDetailControls, module.Id));
    }

    [Fact]
    public void ModulesTheModelLacks_StayLocked_TheFixSetsTheModel_AndIsUndoable()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        KeysEditorViewModel editor = OpenEditor(main);
        SelectModel(editor, KeysModel.ConcertGrand);
        SoundModuleViewModel resonance = Module(editor, "resonance");
        SoundModuleViewModel preamp = Module(editor, "preamp");
        SoundModuleViewModel variPan = Module(editor, "varipan");
        Assert.False(resonance.IsLocked);
        Assert.True(preamp.IsLocked);
        Assert.Equal("Keys_ReasonPreampOnly", preamp.InactiveReason);
        Assert.Equal("Keys_FixTine", preamp.Section.FixText);
        Assert.True(variPan.IsLocked);
        Assert.Equal("Keys_ReasonElectricOnly", variPan.InactiveReason);
        Assert.Contains(Knob(preamp.Section, "Keys_Bark"), preamp.Section.VisibleControls);

        // „Modell: Tine-Piano“ setzt das Modell der Schicht – Resonanz ist jetzt gesperrt, Preamp und Vari-Pan offen.
        preamp.Section.FixCommand.Execute(null);
        Assert.Equal(KeysModel.Tine, editor.Sound.LayerA.Model);
        Assert.False(preamp.IsLocked);
        Assert.False(variPan.IsLocked);
        Assert.True(resonance.IsLocked);
        Assert.Equal("Keys_ReasonBodyOnly", resonance.InactiveReason);
        Assert.Equal("Keys_FixConcertGrand", resonance.Section.FixText);
        main.UndoCommand.Execute(null);
        Assert.Equal(KeysModel.ConcertGrand, editor.Sound.LayerA.Model);

        // Clavinet: kein Haltepedal (ohne Lösung); Cembalo: nur das Gehäuse klingt mit.
        SelectModel(editor, KeysModel.Clavinet);
        MonoControlViewModel pedal = Control(Module(editor, "noises").Section, "Keys_PedalNoise");
        Assert.True(pedal.IsLocked);
        Assert.Equal("Keys_ReasonNoPedal", pedal.InactiveReason);
        Assert.False(pedal.HasFix);
        SelectModel(editor, KeysModel.Harpsichord);
        Assert.False(resonance.IsLocked);
        Assert.True(resonance.HasTileValue);
        Assert.True(Control(resonance.Section, "Keys_StringResonance").IsLocked);
        Assert.False(Control(resonance.Section, "Keys_Cabinet").IsLocked);

        // Die Sperren folgen der Schicht im Kopf: B ist ein Tine-Piano, A ein Flügel.
        SelectModel(editor, KeysModel.ConcertGrand);
        editor.AddLayerCommand.Execute(null);
        SelectModel(editor, KeysModel.Tine);
        Assert.Equal(1, editor.SelectedLayer);
        Assert.True(resonance.IsLocked);
        Assert.Equal("Keys_KeysModel_Tine", Module(editor, "instrument").TileValue);
        editor.LayerTabs[0].SelectCommand.Execute(null);
        Assert.False(resonance.IsLocked);
        Assert.True(variPan.IsLocked);
    }

    [Fact]
    public void CardKnobs_AreChangedThroughTheCardWhileSet_AndLayerBSoundsAsShown()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        TrackViewModel track = Track(main);
        KeysEditorViewModel editor = OpenEditor(main, track);
        Dictionary<string, double> macros = track.Runtime.Definition.InstrumentMacros;
        MonoKnobViewModel brightness = Knob(editor.InstrumentSection, "Keys_Brightness");
        MonoKnobViewModel room = Knob(editor.RoomSection, "Keys_RoomAmount");

        // Ohne gesetzten Regler: der Klang.
        brightness.Position = 0.5;
        Assert.Equal(0.5, editor.Sound.LayerA.Brightness, 6);
        Assert.False(macros.ContainsKey("brightness"));

        // Gesetzter Regler der Karte: Der Editor ändert ihn (sonst wäre nichts zu hören), der Klang bleibt.
        macros["brightness"] = 30.0;
        macros["room"] = 10.0;
        editor.RefreshFromCard();
        Assert.Equal(0.3, brightness.Value, 6);
        brightness.Position = 0.8;
        Assert.Equal(80.0, macros["brightness"], 6);
        Assert.Equal(0.5, editor.Sound.LayerA.Brightness, 6);
        Assert.Equal(0.8, Sounding(track).LayerA.Brightness, 6);
        room.Position = 0.4;
        Assert.Equal(40.0, macros["room"], 6);
        Assert.Equal(0.4, Sounding(track).RoomAmount, 6);
        main.UndoCommand.Execute(null);
        Assert.Equal(10.0, macros["room"], 6);

        // Schicht B folgt dem Regler um dieselbe Änderung: Sie bekommt im Klang den Wert, mit dem sie wie gezeigt klingt.
        editor.AddLayerCommand.Execute(null);
        editor.Change("test.b", sound => sound.LayerB.Brightness = 0.4);
        Assert.Equal(1, editor.SelectedLayer);
        Assert.Equal(0.7, brightness.Value, 6);
        brightness.Position = 0.6;
        Assert.Equal(80.0, macros["brightness"], 6);
        Assert.Equal(0.6, Sounding(track).LayerB.Brightness, 6);
        Assert.Equal(0.3, editor.Sound.LayerB.Brightness, 6);

        // Schicht A über die Karte ändern lässt B so klingen, wie sie gezeigt wird.
        editor.LayerTabs[0].SelectCommand.Execute(null);
        brightness.Position = 0.5;
        Assert.Equal(50.0, macros["brightness"], 6);
        Assert.Equal(0.6, Sounding(track).LayerB.Brightness, 6);

        // Ausklang: B folgt im Verhältnis.
        macros["decay"] = 150.0;
        editor.Change("test.decay", sound =>
        {
            sound.LayerA.DecayFactor = 1.0;
            sound.LayerB.DecayFactor = 1.2;
        });
        editor.LayerTabs[1].SelectCommand.Execute(null);
        MonoKnobViewModel decay = Knob(editor.InstrumentSection, "Keys_Decay");
        Assert.Equal(1.8, decay.Value, 6);
        decay.Position = new MonoKnobScale(0.3, 3.0, true).ToPosition(0.9);
        Assert.Equal(0.9, Sounding(track).LayerB.DecayFactor, 3);
        Assert.Equal(1.5, Sounding(track).LayerA.DecayFactor, 6);
    }

    [Fact]
    public void ModelAndCharacter_AreHeard_EvenWhileTheCardSetsTheBrightness()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = Track(main);
        KeysEditorViewModel editor = OpenEditor(main, track);
        SelectModel(editor, KeysModel.ConcertGrand);
        track.Runtime.Definition.InstrumentMacros["brightness"] = 10.0;
        editor.RefreshFromCard();

        SelectModel(editor, KeysModel.PopGrand);
        double popBrightness = KeysLayerParameters.ForModel(KeysModel.PopGrand).Brightness;
        Assert.Equal(popBrightness * 100.0, track.Runtime.Definition.InstrumentMacros["brightness"], 6);
        Assert.Equal(popBrightness, Sounding(track).LayerA.Brightness, 6);

        editor.Characters.Single(character => character.Name == "Keys_Character_Warm").ApplyCommand.Execute(null);
        Assert.Equal(35.0, track.Runtime.Definition.InstrumentMacros["brightness"], 6);
        Assert.Equal(0.35, Sounding(track).LayerA.Brightness, 6);

        // Klang und Karte ändern sich zusammen: ein Rückgängig-Schritt nimmt beides zurück, Wiederholen bringt beides.
        main.UndoCommand.Execute(null);
        Assert.Equal(popBrightness * 100.0, track.Runtime.Definition.InstrumentMacros["brightness"], 6);
        main.UndoCommand.Execute(null);
        Assert.Equal(KeysModel.ConcertGrand, editor.Sound.LayerA.Model);
        Assert.Equal(10.0, track.Runtime.Definition.InstrumentMacros["brightness"], 6);
        Assert.Equal(0.1, Knob(editor.InstrumentSection, "Keys_Brightness").Value, 6);
        main.RedoCommand.Execute(null);
        Assert.Equal(KeysModel.PopGrand, editor.Sound.LayerA.Model);
        Assert.Equal(popBrightness, Sounding(track).LayerA.Brightness, 6);
    }

    [Fact]
    public void PadAxes_AreDragSources_ThatCreatePadTargets_OnKnobs()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        KeysEditorViewModel editor = OpenEditor(main);
        SelectModel(editor, KeysModel.ConcertGrand);
        editor.Change("test.clear", sound =>
        {
            foreach (KeysPadAssignment assignment in sound.PadAssignments)
            {
                assignment.Target = KeysPadTarget.None;
            }
        });
        Assert.Equal(["X", "Y", "Z"], editor.PadAxisGroups.Select(group => group.AxisName));
        Assert.All(editor.PadAxisGroups, group => Assert.Equal("Brush.Track.Blue", group.Source!.ColorKey));
        Assert.Equal(["pad", "padmode", "morph", "keyboard", "touch", "tuning"], editor.ModulationStrip.Tabs.Select(tab => tab.Id));

        // Pad Y auf den Deckel: ein Pad-Ziel mit 50 %, Ring und „Bewegt von“ in Blau.
        SoundModuleViewModel mechanics = Module(editor, "mechanics");
        MonoKnobViewModel lid = Knob(mechanics.Section, "Keys_Lid");
        ModulationSourceChipViewModel padY = editor.PadAxisGroups[1].Source!;
        lid.AcceptModulation(padY);
        Assert.Equal((KeysPadTarget.Lid, 0.5), (editor.Sound.PadAssignments[3].Target, editor.Sound.PadAssignments[3].Amount));
        lid.Refresh();
        Assert.True(lid.HasModulation);
        Assert.Equal("Brush.Track.Blue", lid.ModulationColorKey);
        ModulationLinkViewModel link = Assert.Single(mechanics.Modulations);
        Assert.True(link.IsPadSource);
        Assert.True(mechanics.IsModulated);
        lid.AcceptModulation(padY);
        Assert.True(editor.PadAssignments[4].IsEmpty);

        // Pad Z auf Raum und Ausklang; der Ring des Ausklangs folgt der logarithmischen Skala.
        Knob(editor.RoomSection, "Keys_RoomAmount").AcceptModulation(editor.PadAxisGroups[2].Source!);
        Assert.Equal(KeysPadTarget.Room, editor.Sound.PadAssignments[6].Target);
        MonoKnobViewModel decay = Knob(editor.InstrumentSection, "Keys_Decay");
        decay.AcceptModulation(editor.PadAxisGroups[2].Source!);
        decay.Refresh();
        Assert.Equal(0.5 * Math.Log(3.0) / Math.Log(10.0), decay.ModulationAmount, 6);

        // Gesperrte Regler nehmen nichts an (Bark beim Flügel).
        MonoKnobViewModel bark = Knob(Module(editor, "preamp").Section, "Keys_Bark");
        Assert.False(bark.CanAcceptModulation);

        // Klick auf eine Verbindung zeigt die Pad-Ziele, × entfernt sie.
        editor.ModulationStrip.Select("tuning");
        link.SelectCommand.Execute(null);
        Assert.Equal("pad", editor.ModulationStrip.SelectedTab?.Id);
        link.RemoveCommand.Execute(null);
        Assert.Equal(KeysPadTarget.None, editor.Sound.PadAssignments[3].Target);
    }

    [Fact]
    public void KeyboardTouchAndTuningTabs_ShowTheirControls_ForBothLayers()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        KeysEditorViewModel editor = OpenEditor(main);
        KeysKeyboardTabViewModel keyboard = editor.KeyboardTab;
        Assert.Equal(["Keys_KeysLayerMode_Solo", "Keys_KeysLayerMode_Layer", "Keys_KeysLayerMode_Split"], keyboard.Mode.Options.Select(option => option.Name));
        Assert.Equal(["Keys_SplitPoint", "Keys_Balance"], keyboard.Knobs.Select(control => control.LabelKey));
        Assert.All(keyboard.Knobs, control => Assert.True(control.IsLocked));
        Assert.Single(keyboard.Zones);

        keyboard.Mode.Options[2].SelectCommand.Execute(null);
        Assert.True(keyboard.IsSplit);
        Assert.All(keyboard.Knobs, control => Assert.False(control.IsLocked));
        keyboard.SplitNote = 60;
        Assert.Equal(60, editor.Sound.SplitNote);
        Assert.Equal(2, keyboard.Zones.Count);
        Assert.Equal("Keys_KeyboardHintSplit", keyboard.Hint);
        Assert.True(editor.ModulationStrip.Tabs.Single(tab => tab.Id == "keyboard").IsUsed);

        // Anschlag: feste Stärke nur bei „Fest“; Stimmung je Taste nur im Experten-Modus.
        MonoControlViewModel fixedVelocity = Control(editor.TouchTab.Section, "Keys_FixedVelocity");
        Assert.True(fixedVelocity.IsLocked);
        fixedVelocity.FixCommand.Execute(null);
        Assert.Equal(KeysVelocityCurve.Fixed, editor.Sound.VelocityCurve);
        Assert.True(editor.ModulationStrip.Tabs.Single(tab => tab.Id == "touch").IsUsed);
        Assert.False(editor.TuningTab.ShowsKeyTuning);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.True(editor.TuningTab.ShowsKeyTuning);
        Assert.True(Control(editor.TuningTab.Section, "Keys_TemperamentRoot").IsLocked);
    }

    [Fact]
    public void EveryTextOfModulesTabsAndLocks_HasEnglishAndGermanText()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        KeysEditorViewModel editor = OpenEditor(main);
        HashSet<string> used = [];
        void Control(MonoControlViewModel control)
        {
            used.Add(control.LabelKey);
            used.Add(control.HelpKey);
            if (control.IsLocked)
            {
                used.Add(control.InactiveReason);
                used.Add(control.FixText);
            }
        }

        foreach (KeysModel model in Enum.GetValues<KeysModel>())
        {
            SelectModel(editor, model);
            editor.Change("test.off", sound =>
            {
                sound.LayerA.IsCompressorOn = false;
                sound.LayerA.IsDelayOn = false;
                sound.LayerA.ModulationEffect = KeysModulationEffect.Off;
                sound.Mode = KeysLayerMode.Solo;
                sound.VelocityCurve = KeysVelocityCurve.Normal;
                sound.Temperament = KeysTemperament.Equal;
            });
            foreach (MonoSectionViewModel section in editor.AllSections.Append(editor.PadSettings))
            {
                used.Add(section.Title);
                used.Add(section.HelpKey);
                foreach (MonoControlViewModel control in section.AllControls)
                {
                    Control(control);
                }

                if (section.IsLocked)
                {
                    used.Add(section.InactiveReason);
                    used.Add(section.FixText);
                }
            }

            foreach (SoundModuleViewModel module in editor.SignalPath.Modules)
            {
                used.UnionWith([module.ShortTitle, module.HelpKey, module.Description, module.TileCaption, module.TileValue]);
                used.UnionWith(module.Groups.SelectMany(group => (string[])[group.Title, group.HelpKey]));
            }

            KeysMechanicsDisplayViewModel picture = (KeysMechanicsDisplayViewModel)Module(editor, "mechanics").Display!;
            used.UnionWith([picture.Caption, picture.LidText, editor.KeyboardTab.Hint, editor.ModeText]);
            used.UnionWith(editor.Characters.Select(character => character.Name));
        }

        used.UnionWith(editor.ModulationStrip.Tabs.SelectMany(tab => (string[])[tab.Title, tab.HelpKey]));
        used.UnionWith(editor.LayerTabs.Select(tab => tab.HelpKey));
        used.UnionWith(editor.PadAxisGroups.Select(group => group.Source!.Name));
        used.UnionWith(editor.KeyboardTab.Mode.Options.Select(option => option.Name));
        used.UnionWith(["Help_Keys_AddLayer", "Help_Keys_LayerTab", "Keys_ModeSplitAt", "Keys_LayerName"]);

        // Feste Beschriftungen ohne Schlüssel („+0,7 ct“) zählen nicht; zusammengesetzte Texte zählen je Teil.
        used = [.. used.SelectMany(text => text.Split([" · ", ", ", "  "], StringSplitOptions.RemoveEmptyEntries))];
        used.RemoveWhere(text => !text.Contains('_', StringComparison.Ordinal) || text.Contains(' ', StringComparison.Ordinal));
        string folder = RepositoryFolder();
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            Assert.All(used, key => Assert.True(keys.Contains(key), file + ": " + key));
        }
    }

    private static KeysParameters Sounding(TrackViewModel track) => (KeysParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition);

    private static void SelectModel(KeysEditorViewModel editor, KeysModel model)
    {
        editor.Families.Single(family => family.Family == KeysLayerParameters.FamilyOf(model)).IsSelected = true;
        editor.ModelTiles.Single(tile => tile.Model == model).IsSelected = true;
    }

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

    private static SoundModuleViewModel Module(KeysEditorViewModel editor, string id) => editor.SignalPath.Modules.First(module => module.Id == id);

    private static MonoControlViewModel Control(MonoSectionViewModel section, string label) => section.AllControls.First(control => control.LabelKey == label);

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label) => (MonoKnobViewModel)Control(section, label);

    private static TrackViewModel Track(MainViewModel main) => main.Tracks.First(track => track.InstrumentKind == InstrumentKind.Keys);

    private static KeysEditorViewModel OpenEditor(MainViewModel main, TrackViewModel? track = null)
    {
        track ??= Track(main);
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).KeysEditor!;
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
