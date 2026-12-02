using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Etappe 6: Preset-Format, eigene Presets, Bank-Import, Preset-Browser, Werks-Bibliothek, Umstellung.</summary>
public sealed class FmPresetTests
{
    [Fact]
    public void PresetFile_RoundTripsAndRejectsForeignFiles()
    {
        InstrumentPresetFile file = new() { Instrument = InstrumentKind.FmSynth, Name = " My Bass ", Category = "Bass", Data = "fm8:{}" };
        string json = file.ToJson();
        Assert.Contains("\"Format\": \"AF.MIXER-Preset\"", json, StringComparison.Ordinal);
        Assert.Contains("\"Instrument\": \"FmSynth\"", json, StringComparison.Ordinal);

        InstrumentPresetFile? parsed = InstrumentPresetFile.TryParse(json);
        Assert.Equal("My Bass", parsed!.Name);
        Assert.Equal("Bass", parsed.Category);
        Assert.Null(InstrumentPresetFile.TryParse("{\"Format\":\"Other\",\"Version\":1,\"Data\":\"x\"}"));
        Assert.Null(InstrumentPresetFile.TryParse(json.Replace("\"Version\": 1", "\"Version\": 99", StringComparison.Ordinal)));
        Assert.Null(InstrumentPresetFile.TryParse("not json"));
    }

    [Fact]
    public void Library_SavesFindsOverwritesAndDeletes()
    {
        using TemporaryFolder folder = new();
        FmPresetLibrary library = new() { FolderPath = folder.Path };
        Assert.Empty(library.Presets);
        int changes = 0;
        library.Changed += (_, _) => changes++;

        FmPatch patch = FmPresets.Catalog[0].CreateParameters();
        UserPreset saved = library.Save("Bass: Low/Dark", "Bass", patch);
        Assert.True(saved.Identifier.StartsWith(FmPresetLibrary.IdentifierPrefix, StringComparison.Ordinal));
        Assert.True(File.Exists(saved.FilePath));
        Assert.True(library.Exists("bass: low/dark"));
        Assert.Equal("Bass: Low/Dark", FmPatchSerializer.TryDecode(saved.Data)!.Name);

        patch.TransposeSemitones = 5;
        UserPreset overwritten = library.Save("Bass: Low/Dark", "Bass", patch);
        Assert.Equal(saved.FilePath, overwritten.FilePath);
        Assert.Single(library.Presets);
        Assert.Equal(5, FmPatchSerializer.TryDecode(library.Find(overwritten.Identifier)!.Data)!.TransposeSemitones);

        // Neu gelesen aus dem Ordner (anderes Objekt).
        FmPresetLibrary reread = new() { FolderPath = folder.Path };
        Assert.Equal("Bass", reread.Presets.Single().Category);

        library.Delete(overwritten);
        Assert.Empty(library.Presets);
        Assert.True(changes >= 3);
    }

    [Fact]
    public void Library_ImportsADx7BankAndSkipsKnownNames()
    {
        using TemporaryFolder folder = new();
        FmPresetLibrary library = new() { FolderPath = folder.Path };
        List<Dx7VoiceData> voices = [.. Dx7RomPresets.All.Take(32).Select(rom => rom.CreateVoice())];
        string bankPath = System.IO.Path.Combine(folder.Path, "My Bank.syx");
        File.WriteAllBytes(bankPath, Dx7Sysex.CreateBankMessage(voices));
        library.Save(voices[3].Name.Trim(), "Elsewhere", FmPatch.FromDx7(voices[3]));

        FmBankImportResult result = library.ImportDx7Bank(bankPath);

        Assert.Equal(31, result.ImportedCount);
        Assert.Equal(1, result.SkippedCount);
        Assert.Equal(32, library.Presets.Count);
        Assert.Equal(31, library.Presets.Count(preset => preset.Category == "My Bank"));
        FmBankImportResult again = library.ImportDx7Bank(bankPath);
        Assert.Equal(0, again.ImportedCount);
        Assert.Equal(32, again.SkippedCount);
    }

    [Fact]
    public void Browser_ListsCategoriesSearchesAndLoadsWithUndo()
    {
        using TemporaryFolder folder = new();
        using MainViewModel main = CreateMainViewModel(folder.Path);
        TrackViewModel track = Track(main);
        SoundPresetBrowserViewModel browser = OpenFmEditor(main, track).Presets;

        Assert.Equal("all", browser.Categories[0].Key);
        Assert.Contains(browser.Categories, category => category.Key == "factory:" + FmPresetCategories.Bass);
        Assert.Contains(browser.Categories, category => category.Key == "factory:ROM 4B");
        Assert.DoesNotContain(browser.Categories, category => category.Key == "own");

        browser.SelectedCategory = browser.Categories.First(category => category.Key == "factory:" + FmPresetCategories.Bass);
        Assert.All(browser.Items, item => Assert.Equal(FmPresetCategories.Bass, item.Category));
        browser.SelectedCategory = browser.Categories[0];
        browser.SearchText = "acid";
        FmPresetItemViewModel acid = browser.Items.Single();
        Assert.Equal("fm8.acid-fm-bass", acid.Identifier);

        string before = track.Runtime.Definition.PresetIdentifier;
        acid.LoadCommand.Execute(null);
        Assert.Equal("fm8.acid-fm-bass", track.Runtime.Definition.PresetIdentifier);
        Assert.True(acid.IsCurrent);
        main.UndoCommand.Execute(null);
        Assert.Equal(before, track.Runtime.Definition.PresetIdentifier);

        // Auswahl in der Liste lädt ebenfalls; die Anzeige folgt dem gespielten Preset.
        browser.SearchText = string.Empty;
        FmPresetItemViewModel wobble = browser.Items.First(item => item.Identifier == "fm8.wobble-bass");
        browser.SelectedItem = wobble;
        Assert.Equal("fm8.wobble-bass", track.Runtime.Definition.PresetIdentifier);
        main.UndoCommand.Execute(null);
        Assert.True(ReferenceEquals(browser.Items.First(item => item.Identifier == before), browser.SelectedItem));
    }

    [Fact]
    public void SaveAsOwnPreset_SwitchesTheTrackToIt_AndRevertReturnsToIt()
    {
        using TemporaryFolder folder = new();
        using MainViewModel main = CreateMainViewModel(folder.Path);
        TrackViewModel track = Track(main);
        FmEditorViewModel editor = OpenFmEditor(main, track);
        SoundPresetBrowserViewModel browser = editor.Presets;

        SetDetune(editor, 2);
        browser.SaveName = "My EP";
        browser.SaveCategory = "Keys";
        browser.SaveCommand.Execute(null);

        UserPreset saved = main.FmPresetLibrary.Presets.Single();
        Assert.Equal("My EP", saved.Name);
        Assert.Equal(saved.Identifier, track.Runtime.Definition.PresetIdentifier);
        Assert.Equal(saved.Data, track.Runtime.Definition.InstrumentData);
        Assert.False(editor.IsEdited);
        Assert.Contains(browser.Categories, category => category.Key == "own:Keys");
        Assert.Contains(track.SoundMenu, entry => entry.Title.EndsWith("FmPresets_Own", StringComparison.Ordinal));

        SetDetune(editor, -3);
        Assert.True(editor.IsEdited);
        editor.RevertToPresetCommand.Execute(null);
        Assert.Equal(saved.Data, track.Runtime.Definition.InstrumentData);
        Assert.Equal(2.0, Detune(editor).Value);

        // Löschen fragt nach (hier: „Nein“) – das Preset bleibt.
        FmPresetItemViewModel ownItem = browser.Items.First(item => item.IsOwn);
        ownItem.DeleteCommand.Execute(null);
        Assert.Single(main.FmPresetLibrary.Presets);
        main.FmPresetLibrary.Delete(saved);
        Assert.DoesNotContain(browser.Items, item => item.IsOwn);
    }

    [Fact]
    public void EditingAFactoryPreset_KeepsItsLevel()
    {
        using MainViewModel main = CreateMainViewModel(null);
        TrackViewModel track = Track(main);
        TrackDefinition definition = track.Runtime.Definition;
        definition.PresetIdentifier = "fm.tine-epiano";
        definition.InstrumentData = string.Empty;
        double factoryTrim = InstrumentLevelCalibration.TrimDecibels(definition);
        Assert.True(factoryTrim < -10.0);

        FmEditorViewModel editor = OpenFmEditor(main, track);
        editor.Reload();
        Assert.Equal(Math.Round(factoryTrim, 2), editor.Patch.VolumeDecibels, 6);
        SetDetune(editor, 1);

        Assert.Equal(0.0, InstrumentLevelCalibration.TrimDecibels(definition));
        Assert.Equal(Math.Round(factoryTrim, 2), FmPatchSerializer.TryDecode(definition.InstrumentData)!.VolumeDecibels, 6);
    }

    [Fact]
    public void OldProjects_WithDx7VoiceData_AreConvertedLosslessly()
    {
        Dx7VoiceData voice = FmPresets.TineElectricPiano.CreateParameters();
        ProjectDocument project = new();
        project.Tracks.Add(new TrackDefinition { InstrumentKind = InstrumentKind.FmSynth, PresetIdentifier = "syx", InstrumentData = InstrumentCatalog.EncodeFmVoice(voice) });
        project.Tracks.Add(new TrackDefinition { InstrumentKind = InstrumentKind.FmSynth, PresetIdentifier = "fm.marimba" });

        Assert.Equal(1, InstrumentCatalog.MigrateLegacyInstrumentData(project));
        string data = project.Tracks[0].InstrumentData;
        Assert.True(data.StartsWith(FmPatchSerializer.Prefix, StringComparison.Ordinal));
        Assert.Equal(FmPatchSerializer.Encode(FmPatch.FromDx7(voice)), data);
        Assert.Equal(string.Empty, project.Tracks[1].InstrumentData);
        Assert.Equal(0, InstrumentCatalog.MigrateLegacyInstrumentData(project));
    }

    [Fact]
    public void FactoryLibrary_HasEveryCategoryAndUsesTheNewFeatures()
    {
        Assert.Equal(18, FmFactoryPresets.All.Count);
        Assert.All(FmPresetCategories.All, category => Assert.Contains(FmFactoryPresets.All, entry => entry.Category == category));
        FmPatch[] patches = [.. FmFactoryPresets.All.Select(entry => entry.Preset.CreateParameters())];
        Assert.Contains(patches, patch => patch.Filter.Type != FmFilterType.Off);
        Assert.Contains(patches, patch => patch.UnisonVoices > 1);
        Assert.Contains(patches, patch => patch.PlayMode == AF.Mixer.Dsp.Instruments.PolyphonicPlayMode.Legato);
        Assert.Contains(patches, patch => patch.IsMpeEnabled);
        Assert.Contains(patches, patch => patch.Lfo2.IsTempoSynced);
        Assert.All(patches, patch => Assert.Equal(patch.Clone().Normalize().Filter.CutoffHz, patch.Filter.CutoffHz));
        Assert.All(FmFactoryPresets.All, entry => Assert.Equal(entry.Category, FmPresets.CategoryOf(entry.Preset.Identifier)));
    }

    private static MonoKnobViewModel Detune(FmEditorViewModel editor)
        => (MonoKnobViewModel)editor.SignalPath.Modules.First(module => module.Id == "op1").Section.AllControls.First(control => control.LabelKey == "Fm_OpDetune");

    private static void SetDetune(FmEditorViewModel editor, double value) => Detune(editor).Position = Detune(editor).Scale.ToPosition(value);

    private static FmEditorViewModel OpenFmEditor(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).FmEditor!;
    }

    private static TrackViewModel Track(MainViewModel main) => main.Tracks.First(track => track.InstrumentKind == InstrumentKind.FmSynth);

    private static MainViewModel CreateMainViewModel(string? presetFolder)
    {
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        main.FmPresetLibrary.FolderPath = presetFolder ?? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        return main;
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afmixer-presets-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
