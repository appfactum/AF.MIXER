using System.Xml.Linq;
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

/// <summary>Editor von AF Wave (Etappe W5).</summary>
public sealed class WaveEditorTests
{
    [Fact]
    public void Levels_ShowMacrosPagesAndTheWaveEditor()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Beginner);
        InstrumentEditorViewModel window = OpenWindow(main, track);
        WaveEditorViewModel editor = window.WaveEditor!;
        Assert.True(window.ShowsWaveEditor);
        Assert.False(window.ShowsParameterList);
        Assert.True(editor.IsBeginner);
        Assert.Equal(["wave", "motion", "brightness", "width", "length", "space"], editor.BeginnerMacros.Select(macro => macro.Identifier));

        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.True(editor.ShowsSoundPage);
        editor.IsTablesPage = true;
        Assert.False(editor.ShowsTablesPage);
        Assert.DoesNotContain(editor.ModulationStrip.VisibleTabs, tab => tab.Id == "matrix");
        Assert.Equal(2, editor.ModulationStrip.VisibleTabs.Count(tab => tab.Id.StartsWith("lfo", StringComparison.Ordinal)));

        main.Complexity.SetAll(ComplexityLevel.Expert);
        editor.IsTablesPage = true;
        Assert.True(editor.ShowsTablesPage);
        Assert.Contains(editor.ModulationStrip.VisibleTabs, tab => tab.Id == "matrix");
        Assert.Equal(4, editor.ModulationStrip.VisibleTabs.Count(tab => tab.Id.StartsWith("lfo", StringComparison.Ordinal)));
        Assert.Contains(editor.Oscillators[0].Section.VisibleControls, control => control.Label == "Wave_Warp2");
        main.Complexity.SetAll(ComplexityLevel.Standard);
        Assert.DoesNotContain(editor.Oscillators[0].Section.VisibleControls, control => control.Label == "Wave_Warp2");
        Assert.True(editor.ShowsSoundPage, "the wave editor closes below expert");
    }

    [Fact]
    public void Knobs_ChangeTheSound_AndUndoRestoresIt()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        WaveEditorViewModel editor = OpenWindow(main, track).WaveEditor!;
        MonoKnobViewModel position = Knob(editor.Oscillators[0].Section, "Wave_Position");
        position.Position = 0.25;
        Assert.Equal(0.25, WaveSerializer.TryDecode(track.Runtime.Definition.InstrumentData)!.Oscillators[0].Position, 3);
        Assert.Equal(0.25, ((WaveParameters)InstrumentFactory.CreateParameters(track.Runtime.Definition)).Oscillators[0].Position, 3);
        Assert.True(editor.IsEdited);

        main.UndoCommand.Execute(null);
        Assert.True(Math.Abs(editor.Sound.Oscillators[0].Position - 0.25) > 1e-3);

        editor.Oscillators[0].Position = 0.8;
        Assert.Equal(0.8, editor.Sound.Oscillators[0].Position, 3);
        editor.RevertToPresetCommand.Execute(null);
        Assert.False(editor.IsEdited);
    }

    [Fact]
    public void DroppingASource_OnAKnob_AddsAMatrixSlot_ShownAsARing()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        WaveEditorViewModel editor = OpenWindow(main, track).WaveEditor!;
        foreach (WaveMatrixSlotViewModel slot in editor.Modulation.Slots)
        {
            slot.RemoveCommand.Execute(null);
        }

        MonoKnobViewModel position = Knob(editor.Oscillators[0].Section, "Wave_Level");
        ModulatorViewModel lfo1 = (ModulatorViewModel)editor.ModulationStrip.Tabs.First(tab => tab.Id == "lfo1").Content;
        Assert.True(position.CanAcceptModulation);
        Assert.False(position.HasModulation);

        position.AcceptModulation(lfo1);
        Assert.True(position.HasModulation);
        Assert.Equal(0.5, position.ModulationAmount, 6);
        Assert.Equal("Brush.Track.Violet", position.ModulationColorKey);
        Assert.Contains(editor.Sound.Matrix, slot => slot.Source == WaveModSource.Lfo1 && slot.Destination == WaveModDestination.LevelA && slot.Amount == 0.5);
        Assert.Single(lfo1.Targets);

        // Dieselbe Quelle noch einmal: kein zweiter Platz. Der Reiter der Quelle hebt ihre Ziele hervor.
        position.AcceptModulation(lfo1);
        Assert.Equal(1, editor.Sound.Matrix.Count(slot => slot.Source == WaveModSource.Lfo1));
        editor.ModulationStrip.Select("lfo1");
        Assert.True(position.IsModulationHighlighted);
        editor.ModulationStrip.Select("steps");
        Assert.False(position.IsModulationHighlighted);

        // Menü am Ring: mehr, umkehren, entfernen.
        Assert.Single(position.ModulationMenu);
        int slotIndex = Array.FindIndex(editor.Sound.Matrix, slot => slot.Source == WaveModSource.Lfo1);
        editor.Modulation.ScaleSlot(slotIndex, -1.0);
        Assert.Equal(-0.5, editor.Sound.Matrix[slotIndex].Amount, 6);
        editor.Modulation.RemoveSlot(slotIndex);
        Assert.False(position.HasModulation);

        // Nicht modulierbare Bedienelemente nehmen nichts an.
        Assert.False(Knob(editor.Oscillators[0].Section, "Wave_Unison").CanAcceptModulation);
    }

    [Fact]
    public void WaveDisplay_ShowsTheTable_AndTheMouseWheelChangesIt()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        WaveEditorViewModel editor = OpenWindow(main, track).WaveEditor!;
        WaveOscillatorCardViewModel oscillator = editor.Oscillators[0];
        Assert.Equal(24, oscillator.Frames.Count);
        Assert.Equal(128, oscillator.Frames[0].Length);
        Assert.Equal(128, oscillator.CurrentWave.Length);
        Assert.NotEmpty(oscillator.TableMenu);
        string before = editor.Sound.Oscillators[0].Table;

        oscillator.NextTableCommand.Execute(null);
        Assert.NotEqual(before, editor.Sound.Oscillators[0].Table);
        oscillator.PreviousTableCommand.Execute(null);
        Assert.Equal(before, editor.Sound.Oscillators[0].Table);

        // Ein Phasen-Warp verändert die angezeigte Welle.
        float[] plain = oscillator.CurrentWave;
        editor.Change("test.warp", sound => sound.Oscillators[0].WithWarp(0, WaveWarpType.BendPlus, 0.8));
        Assert.False(plain.SequenceEqual(oscillator.CurrentWave));
    }

    [Fact]
    public void PadTargets_AreMatrixSlots_AndMorphCornersStoreTheSound()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        WaveEditorViewModel editor = OpenWindow(main, track).WaveEditor!;
        MonoPadAssignmentViewModel x = editor.Modulation.PadAssignments[0];
        x.Destination.Select((int)WaveModDestination.Filter1Cutoff);
        Assert.Contains(editor.Sound.Matrix, slot => slot.Source == WaveModSource.PadX && slot.Destination == WaveModDestination.Filter1Cutoff && slot.Amount != 0.0);
        x.Amount.Position = x.Amount.Scale.ToPosition(-0.4);
        Assert.Equal(-0.4, editor.Sound.Matrix.First(slot => slot.Source == WaveModSource.PadX).Amount, 6);
        Assert.Equal("X  Wave_WaveModDestination_Filter1Cutoff", editor.Pad.XLabel);
        x.Destination.Select((int)WaveModDestination.None);
        Assert.DoesNotContain(editor.Sound.Matrix, slot => slot.Source == WaveModSource.PadX);

        foreach (WaveMorphCornerViewModel corner in editor.Modulation.Corners)
        {
            corner.StoreCommand.Execute(null);
        }

        editor.Change("test.mode", sound => sound.PadMode = PadMode.Morph);
        Assert.True(editor.IsMorphActive);
        Assert.True(editor.Modulation.IsMorphMode);
        editor.Modulation.ClearCornersCommand.Execute(null);
        Assert.False(editor.IsMorphActive);
    }

    [Fact]
    public void Lfos_StepsAndEffects_AreEditable()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        WaveEditorViewModel editor = OpenWindow(main, track).WaveEditor!;
        WaveLfoCardViewModel lfo = editor.Modulation.Lfos[0];
        lfo.TemplateMenu[1].Command!.Execute(null);
        Assert.Equal(WaveLfoShape.Drawn, editor.Sound.Lfos[0].Shape);
        Assert.True(lfo.IsEditable);
        int added = lfo.AddPoint(0.5, 0.2);
        Assert.Equal(3, lfo.Points.Count);
        lfo.MovePoint(added, 0.4, -0.6);
        Assert.Contains(lfo.Points, point => Math.Abs(point.X - 0.4) < 1e-9 && Math.Abs(point.Y + 0.6) < 1e-9);
        lfo.RemovePoint(added);
        Assert.Equal(2, lfo.Points.Count);
        Assert.InRange(lfo.ValueAt(0.5), -1.0, 1.0);

        editor.Modulation.Steps.SetValue(3, -0.75);
        Assert.Equal(-0.75, editor.Sound.StepModulator.Values[3], 6);

        MonoSectionViewModel reverb = editor.EffectSections.Single(section => section.LayoutKey == "Wave_FxReverb");
        ((MonoToggleViewModel)reverb.AllControls[0]).IsChecked = false;
        MonoControlViewModel decay = reverb.AllControls.First(control => control.Label == "Wave_ReverbDecay");
        Assert.Contains(decay, reverb.VisibleControls);
        Assert.True(decay.IsLocked, "a switched-off effect keeps its knobs, locked");
        Assert.Equal("Poly_ReasonReverbOff", decay.InactiveReason);
        decay.FixCommand.Execute(null);
        Assert.True(editor.Sound.Effects.Reverb.IsEnabled);
        Assert.False(decay.IsLocked);

        // Alle 32 Plätze stehen als feste Zeilen; ein freier wird über die Quelle belegt und lässt sich verschieben.
        Assert.Equal(WaveParameters.MatrixSize, editor.Modulation.Slots.Count);
        WaveMatrixSlotViewModel free = editor.Modulation.Slots.First(slot => slot.IsEmpty && slot.SlotIndex < WaveParameters.MatrixSize - 1 && editor.Modulation.Slots[slot.SlotIndex + 1].IsEmpty);
        int addedSlot = free.SlotIndex;
        free.Source.Select((int)WaveModSource.Lfo1);
        Assert.True(free.IsUsed);
        Assert.Equal(0.5, editor.Sound.Matrix[addedSlot].Amount, 6);
        free.MoveDownCommand.Execute(null);
        Assert.Equal(WaveModSource.Lfo1, editor.Sound.Matrix[addedSlot + 1].Source);
    }

    [Fact]
    public void WaveEditor_ShowsTheSelectedWaveAtItsPlaceInTheStack_AndDraggingSelectsAnother()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        WaveTableEditorViewModel tables = OpenWindow(main, track).WaveEditor!.Tables;
        int last = tables.FrameCount - 1;
        Assert.True(last >= 2);
        List<string> changed = [];
        tables.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);

        // Vorn die erste Welle, hinten die letzte; die gewählte liegt anteilig dazwischen.
        tables.SelectedFrame = 0;
        Assert.Equal(0.0, tables.SelectedFramePosition);
        tables.SelectedFrame = last;
        Assert.Equal(1.0, tables.SelectedFramePosition);
        Assert.Contains(nameof(WaveTableEditorViewModel.SelectedFramePosition), changed);

        // Ziehen in der Anzeige: die nächstgelegene Welle wird gewählt.
        tables.SelectedFramePosition = (1.0 / last) + (0.2 / last);
        Assert.Equal(1, tables.SelectedFrame);
        tables.SelectedFramePosition = 5.0;
        Assert.Equal(last, tables.SelectedFrame);
        tables.SelectedFramePosition = double.NaN;
        Assert.Equal(last, tables.SelectedFrame);

        // Mausrad: eine Welle weiter bzw. zurück, an den Enden bleibt es stehen.
        tables.NextFrameCommand.Execute(null);
        Assert.Equal(last, tables.SelectedFrame);
        tables.PreviousFrameCommand.Execute(null);
        Assert.Equal(last - 1, tables.SelectedFrame);

        // Der Stapel zeigt alle Wellen, die hervorgehobene ist die gewählte.
        Assert.Equal(tables.FrameCount, tables.Frames.Count);
        Assert.Equal(256, tables.CurrentFrame.Length);
    }

    [Fact]
    public void WaveEditor_DrawsHarmonics_AndEditsFrames()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = WaveTrack(main);
        main.Complexity.SetAll(ComplexityLevel.Expert);
        WaveEditorViewModel editor = OpenWindow(main, track).WaveEditor!;
        WaveTableEditorViewModel tables = editor.Tables;
        int frames = tables.FrameCount;
        Assert.Equal(64, tables.Values.Count);
        Assert.Equal(frames, tables.Frames.Count);

        tables.SelectedFrame = 2;
        tables.SetValue(0, 1.0);
        tables.SetValue(1, 0.0);
        tables.SetValue(2, 1.0);
        tables.EndEdit();
        Assert.True(tables.IsCustom);
        Assert.NotNull(editor.Sound.Oscillators[0].CustomTable);
        Assert.True(editor.Sound.Oscillators[0].Table.StartsWith("user:", StringComparison.Ordinal));
        Assert.Equal(frames, tables.FrameCount);
        Assert.True(tables.Values[1] < 0.05, "the second harmonic was removed");

        tables.AddFrameCommand.Execute(null);
        Assert.Equal(frames + 1, tables.FrameCount);
        tables.RemoveFrameCommand.Execute(null);
        Assert.Equal(frames, tables.FrameCount);
        tables.NormalizeCommand.Execute(null);
        tables.RevertCommand.Execute(null);
        Assert.False(tables.IsCustom);
        Assert.Null(editor.Sound.Oscillators[0].CustomTable);

        // Doppelklick auf die Wellenanzeige öffnet den Editor für diesen Oszillator.
        editor.Oscillators[2].OpenEditorCommand.Execute(null);
        Assert.Equal(2, tables.SelectedOscillator);
        Assert.True(editor.ShowsTablesPage);
    }

    [Fact]
    public void OwnSounds_AreSavedInPresetsWavetable()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-presets-" + Guid.NewGuid().ToString("N"));
        using MainViewModel main = CreateMainViewModel();
        main.WavePresetLibrary.FolderPath = folder;
        TrackViewModel track = WaveTrack(main);
        WaveEditorViewModel editor = OpenWindow(main, track).WaveEditor!;
        editor.Oscillators[0].Position = 0.3;
        editor.Presets.SaveName = "Meine Welle";
        editor.Presets.SaveCategory = "Pad";
        editor.Presets.SaveCommand.Execute(null);
        Assert.Contains(main.WavePresetLibrary.Presets, preset => preset.Name == "Meine Welle");
        Assert.True(Directory.EnumerateFiles(folder, "*.afpreset").Any());
        Assert.True(MainViewModel.WavePresetFolderFor("Work").EndsWith(Path.Combine("Presets", "Wavetable"), StringComparison.Ordinal));
        TestFiles.DeleteDirectory(folder);
    }

    [Fact]
    public void EveryChoiceOfTheEditor_HasEnglishAndGermanText()
    {
        string folder = RepositoryFolder();
        foreach (string file in (string[])["Strings.resx", "Strings.de.resx"])
        {
            HashSet<string> keys = [.. XDocument.Load(Path.Combine(folder, "src", "AF.Mixer.App", "Resources", file)).Root!.Elements("data").Select(element => (string)element.Attribute("name")!)];
            foreach (Type type in (Type[])[typeof(WaveWarpType), typeof(WaveModulatorSource), typeof(WavePhaseMode), typeof(WaveCharacter), typeof(WaveSubShape), typeof(NoiseColor),
                typeof(WaveFilterType), typeof(WaveFilterRouting), typeof(PolyphonicPlayMode), typeof(WaveLfoShape), typeof(WaveSyncDivision), typeof(WaveModCurve), typeof(WaveDriveType),
                typeof(WaveModSource), typeof(WaveModDestination)])
            {
                foreach (string name in Enum.GetNames(type))
                {
                    Assert.True(keys.Contains("Wave_" + type.Name + "_" + name), $"{file}: Wave_{type.Name}_{name}");
                }
            }

            foreach (string family in WavetableFactoryTables.All.Select(info => info.Family).Distinct())
            {
                Assert.True(keys.Contains("Wave_Family_" + family), $"{file}: Wave_Family_{family}");
            }

            foreach (string name in Enum.GetNames<PadBumpShape>().Select(name => "Mono_PadBumpShape_" + name).Concat(Enum.GetNames<PadWallMode>().Select(name => "Mono_PadWallMode_" + name)))
            {
                Assert.True(keys.Contains(name), $"{file}: {name}");
            }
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

    private static MonoKnobViewModel Knob(MonoSectionViewModel section, string label)
        => (MonoKnobViewModel)section.AllControls.First(control => control.LabelKey == label);

    private static TrackViewModel WaveTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Wavetable, "wave.wide-saw", string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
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
        return main;
    }
}
