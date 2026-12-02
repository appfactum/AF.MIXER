using System.Xml.Linq;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Kompakte Oberfläche der AF Organ (Variante B): sieben Module, Modell im Kopf, Sperren, Karte statt Klang, Pad-Ziele per Ziehen.</summary>
public sealed class OrganModulesTests
{
    private static readonly string[] ModuleIds = ["upper", "lower", "pedal", "percussion", "vibrato", "preamp", "leslie"];

    [Fact]
    public void SignalPath_HasSevenModules_ManualsShowTheirRegistration()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        OrganEditorViewModel editor = OpenEditor(main);
        Assert.True(editor.ShowsSoundPage);
        SignalPathViewModel path = editor.SignalPath;
        Assert.Equal(ModuleIds, path.Modules.Select(module => module.Id));
        Assert.Equal("upper", path.SelectedModule?.Id);
        Assert.All(path.Modules, module =>
        {
            Assert.False(string.IsNullOrEmpty(module.ShortTitle));
            Assert.False(string.IsNullOrEmpty(module.Description));
            Assert.False(module.IsLocked);
        });

        // Manuale, Pedal, Perkussion, Vibrato und Leslie zeigen einen Wert statt Reglern, die Vorstufe Klick und Röhre.
        SoundModuleViewModel upper = Module(editor, "upper");
        Assert.True(upper.HasTileValue);
        Assert.Equal(editor.UpperManual.Readout, upper.TileValue);
        Assert.True(upper.Display is OrganUpperVoiceViewModel);
        Assert.Equal(["Organ_KeyClick", "Organ_Drive"], Module(editor, "preamp").PrimaryControls.Select(control => control.LabelKey));
        Assert.False(Module(editor, "preamp").HasTileValue);
        SoundModuleViewModel leslie = Module(editor, "leslie");
        Assert.Same(editor.Leslie, leslie.HeadDisplay!);
        Assert.Equal(["Organ_LeslieModel"], leslie.HeadControls.Select(control => control.LabelKey));

        // Das Modell als Segment im Kopf.
        Assert.Equal(["Organ_ModelShort_Tonewheel", "Organ_ModelShort_Vox", "Organ_ModelShort_Farfisa"], editor.Model.Options.Select(option => option.Name));
        Assert.True(editor.Model.Options[0].IsSelected);

        // Experte: Vorstufe mit genau zehn Reglern (ohne Gruppen), Leslie in zwei festen Gruppen.
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Equal(10, Module(editor, "preamp").DetailControls.Count);
        Assert.False(Module(editor, "preamp").ShowsGroups);
        Assert.True(leslie.ShowsGroups);
        Assert.Equal(["Organ_GroupCabinet", "Organ_GroupRotors"], leslie.Groups.Select(group => group.Title));
        Assert.All(path.Modules, module => Assert.True(module.DetailControls.Count <= SoundModuleViewModel.MaxDetailControls));
    }

    [Fact]
    public void ComboModels_LockTheTonewheelModules_AndTheUpperManualFollowsTheModel()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        OrganEditorViewModel editor = OpenEditor(main);
        editor.Model.Options[2].SelectCommand.Execute(null);
        Assert.True(editor.IsFarfisa);
        Assert.True(editor.Model.Options[2].IsSelected);

        foreach (string id in (string[])["lower", "pedal", "percussion", "vibrato"])
        {
            SoundModuleViewModel module = Module(editor, id);
            Assert.True(module.IsLocked, id);
            Assert.Equal("Organ_ReasonTonewheelOnly", module.InactiveReason);
            Assert.Equal("—", module.TileValue);
        }

        Assert.True(editor.VibratoSwitch.IsLocked);
        Assert.True(editor.KeyboardTab.IsLocked);

        // Oberes Manual: Register der Farfisa mit ihren vier Reglern, ohne Zugriegel-Gruppen.
        OrganUpperVoiceViewModel upper = (OrganUpperVoiceViewModel)Module(editor, "upper").Display!;
        Assert.True(upper.IsFarfisa);
        Assert.False(upper.HasGroups);
        Assert.Equal(4, upper.ComboControls.Count);
        Assert.False(Module(editor, "upper").IsLocked);

        // Combo-Vibrato schnell nur mit Vibrato.
        MonoControlViewModel fast = upper.ComboControls[3];
        editor.Change("test.vibrato", sound => sound.ComboVibrato = ComboVibrato.Off);
        Assert.Equal("Organ_ReasonComboVibratoOff", fast.InactiveReason);
        fast.FixCommand.Execute(null);
        Assert.Equal(ComboVibrato.Light, editor.Sound.ComboVibrato);

        // Lösung im gesperrten Modul: zurück zum Tonrad.
        Module(editor, "percussion").Section.FixCommand.Execute(null);
        Assert.True(editor.IsTonewheel);
        Assert.False(Module(editor, "percussion").IsLocked);
        Assert.False(editor.KeyboardTab.IsLocked);
    }

    [Fact]
    public void CardBackedKnobs_ChangeTheCardWhileItsValueIsSet_OtherwiseTheSound()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel track = Track(main);
        OrganEditorViewModel editor = OpenEditor(main, track);
        MonoKnobViewModel click = Knob(Module(editor, "preamp").Section, "Organ_KeyClick");

        // Ohne gesetzten Regler: der Klang.
        click.Position = 0.8;
        Assert.Equal(0.8, editor.Sound.KeyClick, 6);
        Assert.False(track.Runtime.Definition.InstrumentMacros.ContainsKey("keyClick"));

        // Mit gesetztem Regler der Karte: die Karte (sonst wäre es nicht zu hören), der Klang bleibt.
        track.Runtime.Definition.InstrumentMacros["keyClick"] = 30.0;
        editor.RefreshFromCard();
        Assert.Equal(0.3, click.Value, 6);
        click.Position = 0.6;
        Assert.Equal(60.0, track.Runtime.Definition.InstrumentMacros["keyClick"], 6);
        Assert.Equal(0.8, editor.Sound.KeyClick, 6);
        main.UndoCommand.Execute(null);
        Assert.Equal(30.0, track.Runtime.Definition.InstrumentMacros["keyClick"], 6);

        // Klang und Karte zugleich (etwa eine Lösung, die beides setzt): ein gemeinsamer Rückgängig-Schritt.
        double depth = editor.Sound.VibratoDepth;
        ((ISoundEditor)editor).ChangeSound("test.both", sound =>
        {
            ((TonewheelOrganParameters)sound).KeyClick = 0.5;
            ((TonewheelOrganParameters)sound).VibratoDepth = depth > 0.5 ? 0.2 : 0.9;
        });
        Assert.Equal(50.0, track.Runtime.Definition.InstrumentMacros["keyClick"], 6);
        Assert.NotEqual(depth, editor.Sound.VibratoDepth);
        main.UndoCommand.Execute(null);
        Assert.Equal(30.0, track.Runtime.Definition.InstrumentMacros["keyClick"], 6);
        Assert.Equal(depth, editor.Sound.VibratoDepth, 6);
        main.RedoCommand.Execute(null);
        Assert.Equal(50.0, track.Runtime.Definition.InstrumentMacros["keyClick"], 6);
    }

    [Fact]
    public void Percussion_LocksItsSwitchesWhileOff_AndTheFixGoesThroughTheCard()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        TrackViewModel track = Track(main);
        OrganEditorViewModel editor = OpenEditor(main, track);
        track.Runtime.Definition.InstrumentMacros["percussion"] = 0.0;
        editor.Change("test.percussion", sound =>
        {
            sound.IsPercussionThirdHarmonic = true;
            sound.IsPercussionSoft = false;
            sound.IsPercussionFast = true;
        });
        MonoSectionViewModel percussion = Module(editor, "percussion").Section;
        MonoControlViewModel soft = Control(percussion, "Organ_PercussionSoft");
        Assert.True(soft.IsLocked);
        Assert.Equal("Organ_ReasonPercussionOff", soft.InactiveReason);
        Assert.Equal("Organ_FixPercussionOn", soft.FixText);
        soft.FixCommand.Execute(null);
        Assert.Equal(2.0, track.Runtime.Definition.InstrumentMacros["percussion"]);
        Assert.False(soft.IsLocked);

        // Pegel und Zeiten: es wirkt jeweils nur einer.
        Assert.False(Control(percussion, "Organ_PercussionNormalLevel").IsLocked);
        MonoControlViewModel softLevel = Control(percussion, "Organ_PercussionSoftLevel");
        Assert.Equal("Organ_ReasonPercussionNormal", softLevel.InactiveReason);
        MonoControlViewModel slow = Control(percussion, "Organ_PercussionSlowTime");
        Assert.Equal("Organ_ReasonPercussionFast", slow.InactiveReason);
        slow.FixCommand.Execute(null);
        Assert.False(editor.Sound.IsPercussionFast);
        Assert.True(Control(percussion, "Organ_PercussionFastTime").IsLocked);
        softLevel.FixCommand.Execute(null);
        Assert.True(editor.Sound.IsPercussionSoft);
        Assert.Equal("Organ_ReasonPercussionSoft", Control(percussion, "Organ_PercussionLowersDrawbars").InactiveReason);
    }

    [Fact]
    public void LeslieOff_LocksTheCabinet_ButKeepsTheSwitch()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        TrackViewModel track = Track(main);
        OrganEditorViewModel editor = OpenEditor(main, track);
        SoundModuleViewModel leslie = Module(editor, "leslie");
        editor.Leslie.OffCommand.Execute(null);
        Assert.True(leslie.IsLocked);
        Assert.Equal("Organ_ReasonLeslieOff", leslie.InactiveReason);
        Assert.True(leslie.HeadControls[0].IsLocked);
        Assert.Equal("Organ_ReasonLeslieOff", Control(Module(editor, "pedal").Section, "Organ_PedalBypass").InactiveReason);
        Assert.Equal("Organ_FixLeslieSlow", leslie.Section.FixText);
        leslie.Section.FixCommand.Execute(null);
        Assert.Equal(1.0, track.Runtime.Definition.InstrumentMacros["rotary"]);
        Assert.False(leslie.IsLocked);
        Assert.True(editor.Leslie.IsSlow);
        Assert.True(editor.Leslie.ShowsBrake);
    }

    [Fact]
    public void PadAxes_AreDragSources_ThatCreatePadTargets_OnKnobsDrawbarGroupsAndTheLeslie()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        OrganEditorViewModel editor = OpenEditor(main);
        editor.Change("test.clear", sound =>
        {
            foreach (OrganPadAssignment assignment in sound.PadAssignments)
            {
                assignment.Target = OrganPadTarget.None;
            }
        });
        Assert.Equal(["X", "Y", "Z"], editor.PadAxisGroups.Select(group => group.AxisName));
        Assert.All(editor.PadAxisGroups, group => Assert.Equal("Brush.Track.Blue", group.Source!.ColorKey));
        Assert.Equal(["pad", "padmode", "morph", "keyboard"], editor.ModulationStrip.Tabs.Select(tab => tab.Id));
        Assert.Equal("Brush.Track.Blue", editor.ModulationStrip.Tabs[0].ColorKey);

        // Pad Y auf die Röhre: ein Pad-Ziel mit 50 %, Ring und „Bewegt von“ in Blau.
        SoundModuleViewModel preamp = Module(editor, "preamp");
        MonoKnobViewModel drive = Knob(preamp.Section, "Organ_Drive");
        ModulationSourceChipViewModel padY = editor.PadAxisGroups[1].Source!;
        drive.AcceptModulation(padY);
        Assert.Equal((OrganPadTarget.Drive, 0.5), (editor.Sound.PadAssignments[3].Target, editor.Sound.PadAssignments[3].Amount));
        drive.Refresh();
        Assert.True(drive.HasModulation);
        Assert.Equal("Brush.Track.Blue", drive.ModulationColorKey);
        ModulationLinkViewModel link = Assert.Single(preamp.Modulations);
        Assert.True(link.IsPadSource);
        Assert.True(padY.IsUsed);
        drive.AcceptModulation(padY);
        Assert.Equal(OrganPadTarget.None, editor.Sound.PadAssignments[4].Target);
        Assert.False(editor.PadAssignments[3].IsEmpty);
        Assert.True(editor.PadAssignments[4].IsEmpty);

        // Pad Z auf die Glanz-Gruppe, Pad X auf den Leslie-Schalter.
        OrganUpperVoiceViewModel upper = (OrganUpperVoiceViewModel)Module(editor, "upper").Display!;
        OrganDrawbarGroupViewModel brilliance = upper.Groups.Single(group => group.Target == OrganPadTarget.DrawbarsBrilliance);
        brilliance.AcceptModulation(editor.PadAxisGroups[2].Source!);
        Assert.Equal(OrganPadTarget.DrawbarsBrilliance, editor.Sound.PadAssignments[6].Target);
        Assert.True(brilliance.IsMoved);
        Assert.Contains("Z", brilliance.AmountText, StringComparison.Ordinal);
        editor.Leslie.AcceptModulation(editor.PadAxisGroups[0].Source!);
        Assert.Equal(OrganPadTarget.LeslieTempo, editor.Sound.PadAssignments[0].Target);
        Assert.True(editor.Leslie.IsMovedByPad);

        // Klick auf eine Verbindung zeigt die Pad-Ziele, × entfernt sie.
        editor.ModulationStrip.Select("keyboard");
        link.SelectCommand.Execute(null);
        Assert.Equal("pad", editor.ModulationStrip.SelectedTab?.Id);
        link.RemoveCommand.Execute(null);
        Assert.Equal(OrganPadTarget.None, editor.Sound.PadAssignments[3].Target);

        // Alle drei Plätze einer Achse belegt: nichts Neues.
        foreach (OrganPadTarget target in (OrganPadTarget[])[OrganPadTarget.Expression, OrganPadTarget.SpringReverb, OrganPadTarget.KeyClick, OrganPadTarget.Leakage])
        {
            Knob(preamp.Section, target switch
            {
                OrganPadTarget.Expression => "Organ_Expression",
                OrganPadTarget.SpringReverb => "Organ_SpringReverb",
                OrganPadTarget.KeyClick => "Organ_KeyClick",
                _ => "Organ_Leakage",
            }).AcceptModulation(padY);
        }

        Assert.DoesNotContain(editor.Sound.PadAssignments.Skip(3).Take(3), assignment => assignment.Target == OrganPadTarget.Leakage);
    }

    [Fact]
    public void KeyboardTab_LocksTheSplitsThatDoNotApply_AndShowsTheZones()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        OrganEditorViewModel editor = OpenEditor(main);
        editor.Change("test.whole", sound => sound.KeyboardMode = OrganKeyboardMode.Whole);
        OrganKeyboardTabViewModel keyboard = editor.KeyboardTab;
        MonoControlViewModel split = Control(keyboard.Section, "Organ_SplitNote");
        Assert.True(split.IsLocked);
        Assert.Single(keyboard.Zones);
        split.FixCommand.Execute(null);
        Assert.Equal(OrganKeyboardMode.Split, editor.Sound.KeyboardMode);
        Assert.Equal(2, keyboard.Zones.Count);
        MonoControlViewModel pedalSplit = Control(keyboard.Section, "Organ_PedalSplitNote");
        Assert.Equal("Organ_ReasonNoPedalSplit", pedalSplit.InactiveReason);
        pedalSplit.FixCommand.Execute(null);
        Assert.Equal(3, keyboard.Zones.Count);
        Assert.Equal(420.0, keyboard.Zones.Sum(zone => zone.Width), 0);
        Assert.DoesNotContain(keyboard.Section.VisibleControls, control => control.LabelKey == "Organ_MidiChannels");
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.Contains(keyboard.Section.VisibleControls, control => control.LabelKey == "Organ_MidiChannels");
    }

    [Fact]
    public void Morph_LocksThePadTargetsOfXAndY_ButNotZ()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Standard);
        OrganEditorViewModel editor = OpenEditor(main);
        foreach (OrganMorphCornerViewModel corner in editor.MorphCorners)
        {
            corner.StoreCommand.Execute(null);
        }

        Assert.False(editor.PadAssignments[0].Destination.IsLocked);
        ((MonoChoiceViewModel)editor.PadSettings.AllControls[0]).Select((int)PadMode.Morph);
        Assert.True(editor.IsMorphActive);
        Assert.Equal("Pad_ReasonMorphXY", editor.PadAssignments[0].Destination.InactiveReason);
        Assert.True(editor.PadAssignments[4].Amount.IsLocked);
        Assert.False(editor.PadAssignments[7].Destination.IsLocked);
        editor.PadAssignments[0].Destination.FixCommand.Execute(null);
        Assert.Equal(PadMode.Assign, editor.Sound.PadMode);

        // Federn nur, wenn das Pad nicht hält.
        MonoControlViewModel spring = editor.PadSettings.AllControls[2];
        editor.Change("test.hold", sound => sound.PadReleaseBehavior = PadReleaseBehavior.Hold);
        Assert.Equal("Poly_ReasonPadHolds", spring.InactiveReason);
    }

    [Fact]
    public void EveryTextOfModulesTabsAndLocks_HasEnglishAndGermanText()
    {
        using MainViewModel main = CreateMainViewModel();
        main.Complexity.SetAll(ComplexityLevel.Expert);
        OrganEditorViewModel editor = OpenEditor(main);
        HashSet<string> used = [];
        void Control(MonoControlViewModel control)
        {
            used.Add(control.LabelKey);
            used.Add(control.HelpKey);
        }

        foreach (OrganModel model in Enum.GetValues<OrganModel>())
        {
            editor.Model.Select((int)model);
            editor.Leslie.OffCommand.Execute(null);
            editor.Change("test.whole", sound =>
            {
                sound.KeyboardMode = OrganKeyboardMode.Whole;
                sound.VibratoMode = OrganVibratoMode.Off;
                sound.ComboVibrato = ComboVibrato.Off;
            });
            foreach (MonoSectionViewModel section in editor.AllSections.Append(editor.PadSettings))
            {
                used.Add(section.Title);
                used.Add(section.HelpKey);
                foreach (MonoControlViewModel control in section.AllControls)
                {
                    Control(control);
                    if (control.IsLocked)
                    {
                        used.Add(control.InactiveReason);
                        used.Add(control.FixText);
                    }
                }

                if (section.IsLocked)
                {
                    used.Add(section.InactiveReason);
                    used.Add(section.FixText);
                }
            }

            foreach (SoundModuleViewModel module in editor.SignalPath.Modules)
            {
                used.UnionWith([module.ShortTitle, module.HelpKey, module.Description, module.TileCaption]);
                used.UnionWith(module.Groups.SelectMany(group => (string[])[group.Title, group.HelpKey]));
                foreach (MonoControlViewModel control in module.HeadControls)
                {
                    Control(control);
                }
            }

            if (Module(editor, "upper").Display is OrganUpperVoiceViewModel upper)
            {
                used.UnionWith(upper.Groups.SelectMany(group => (string[])[group.Name, group.HelpKey]));
            }

            foreach (MonoPadAssignmentViewModel assignment in editor.PadAssignments)
            {
                Control(assignment.Destination);
                Control(assignment.Amount);
            }
        }

        used.UnionWith(editor.ModulationStrip.Tabs.SelectMany(tab => (string[])[tab.Title, tab.HelpKey]));
        used.UnionWith(editor.Model.Options.Select(option => option.Name));
        used.UnionWith(editor.PadAxisGroups.Select(group => group.Source!.Name));
        // Feste Beschriftungen ohne Schlüssel („16′ · 8′“, „—“) zählen nicht.
        used.RemoveWhere(text => !text.Contains('_', StringComparison.Ordinal));
        used = [.. used.SelectMany(text => text.Split(", "))];

        string folder = RepositoryFolder();
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            Assert.All(used, key => Assert.True(keys.Contains(key), file + ": " + key));
        }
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

    private static SoundModuleViewModel Module(OrganEditorViewModel editor, string id) => editor.SignalPath.Modules.First(module => module.Id == id);

    private static MonoControlViewModel Control(MonoSectionViewModel section, string label) => section.AllControls.First(control => control.LabelKey == label);

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label) => (MonoKnobViewModel)Control(section, label);

    private static TrackViewModel Track(MainViewModel main) => main.Tracks.First(track => track.InstrumentKind == InstrumentKind.Organ);

    private static OrganEditorViewModel OpenEditor(MainViewModel main, TrackViewModel? track = null)
    {
        track ??= Track(main);
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).OrganEditor!;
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
        return main;
    }
}
