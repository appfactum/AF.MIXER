using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>
/// Morph-Ecken: jede Ecke direkt aus einem Preset belegen (Liste, Blättern, Esc), Anteile nach der Pad-Lage und „Ecken
/// behalten“ beim Presetwechsel – in allen sechs Instrumenten mit X/Y-Pad.
/// </summary>
public sealed class MorphCornerTests
{
    [Fact]
    public void Picker_PutsAPresetIntoTheCorner_AndLeavesTheMainSoundAlone()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel poly = OpenPoly(main);
        MorphCornersTabViewModel tab = MorphTab(poly);
        double cutoff = poly.Sound.FilterCutoffHz;
        string mainName = poly.Sound.Name;
        MorphCornerPickerViewModel picker = tab.Pickers[1];
        Assert.True(picker.IsEmpty);
        Assert.Equal("Morph_CornerChoose", picker.NameText);
        Assert.Equal("—", picker.WeightText);
        Assert.False(picker.ClearCommand.CanExecute(null));

        // Liste öffnen: Kategorie „Alle“ (leere Ecke), Wahl legt den Klang sofort in die Ecke.
        picker.IsOpen = true;
        Assert.Equal("all", picker.SelectedCategory?.Key);
        picker.SearchText = "Strings 1";
        MorphCornerPresetItemViewModel strings = picker.Items.First(item => item.Name == "Strings 1");
        picker.SelectedItem = strings;
        PolyParameters? corner = poly.Sound.MorphCorners[1];
        Assert.NotNull(corner);
        Assert.Equal("Strings 1", corner!.Name);
        Assert.Equal(PadMode.Assign, corner.PadMode);
        Assert.All(corner.MorphCorners, inner => Assert.Null(inner));
        Assert.Equal(mainName, poly.Sound.Name);
        Assert.Equal(cutoff, poly.Sound.FilterCutoffHz, 6);
        Assert.Equal("Strings 1", picker.NameText);
        Assert.Equal(strings.Category, picker.CategoryText);
        Assert.True(picker.Items.Single(item => item.IsCurrent).Name == "Strings 1");

        // ↓ ↑ im Suchfeld wählen in der Liste (klingt sofort); am Ende bleibt es stehen.
        picker.SearchText = "Strings";
        IReadOnlyList<MorphCornerPresetItemViewModel> listed = picker.Items;
        int start = listed.ToList().FindIndex(item => item.IsCurrent);
        picker.SelectNextCommand.Execute(null);
        Assert.Equal(listed[start + 1].Name, poly.Sound.MorphCorners[1]!.Name);
        picker.SelectPreviousCommand.Execute(null);
        Assert.Equal(listed[start].Name, poly.Sound.MorphCorners[1]!.Name);

        // Esc stellt die Belegung vor dem Öffnen zurück.
        picker.CancelCommand.Execute(null);
        Assert.False(picker.IsOpen);
        Assert.Null(poly.Sound.MorphCorners[1]);

        // Wählen und Enter: bleibt; ein Rückgängig-Schritt für mehrere Wahlen hintereinander.
        picker.IsOpen = true;
        picker.SearchText = "Strings";
        picker.SelectedItem = picker.Items[0];
        picker.SelectedItem = picker.Items[1];
        string chosen = picker.NameText;
        picker.CloseCommand.Execute(null);
        Assert.Equal(chosen, poly.Sound.MorphCorners[1]!.Name);
        main.UndoCommand.Execute(null);
        poly.Reload();
        Assert.Null(poly.Sound.MorphCorners[1]);

        // Die Liste zeigt, wo derselbe Klang schon liegt.
        tab.Pickers[0].IsOpen = true;
        tab.Pickers[0].SearchText = "Strings 1";
        tab.Pickers[0].SelectedItem = tab.Pickers[0].Items.First(item => item.Name == "Strings 1");
        tab.Pickers[0].CloseCommand.Execute(null);
        picker.IsOpen = true;
        picker.SearchText = "Strings 1";
        Assert.Equal("Morph_CornerAlso", picker.Items.First(item => item.Name == "Strings 1").Note);
    }

    [Fact]
    public void Stepping_StaysInTheCategory_AndWrapsAround()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel poly = OpenPoly(main);
        MorphCornerPickerViewModel picker = MorphTab(poly).Pickers[2];
        FmPresetItemViewModel current = poly.Presets.CurrentItem!;
        List<FmPresetItemViewModel> category = [.. poly.Presets.AllItems.Where(item => !item.IsOwn && item.Category == current.Category)];
        Assert.True(category.Count > 2);

        // Leere Ecke: beginnt in der Kategorie des Hauptklangs.
        picker.NextCommand.Execute(null);
        Assert.Equal(category[0].Name, picker.NameText);
        picker.NextCommand.Execute(null);
        Assert.Equal(category[1].Name, picker.NameText);
        picker.PreviousCommand.Execute(null);
        picker.PreviousCommand.Execute(null);
        Assert.Equal(category[^1].Name, picker.NameText);
        Assert.Equal(current.Category, picker.CategoryText);
        Assert.True(picker.ClearCommand.CanExecute(null));
        picker.ClearCommand.Execute(null);
        Assert.True(picker.IsEmpty);
    }

    [Fact]
    public void Weights_FollowThePad_OnceAllFourCornersAreSet()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel poly = OpenPoly(main);
        MorphCornersTabViewModel tab = MorphTab(poly);
        for (int index = 0; index < 3; index++)
        {
            tab.Pickers[index].StoreCurrentCommand.Execute(null);
        }

        Assert.False(tab.HasWeights);
        Assert.True(double.IsNaN(tab.Pickers[0].Weight));
        tab.Pickers[3].StoreCurrentCommand.Execute(null);
        poly.ChangeWhole("test.pad", sound =>
        {
            sound.PadX = 0.35;
            sound.PadY = 0.3;
        });
        tab.Refresh();
        Assert.True(tab.HasWeights);
        Assert.Equal(0.65 * 0.7, tab.Pickers[0].Weight, 6);
        Assert.Equal(0.35 * 0.7, tab.Pickers[1].Weight, 6);
        Assert.Equal(0.65 * 0.3, tab.Pickers[2].Weight, 6);
        Assert.Equal(0.35 * 0.3, tab.Pickers[3].Weight, 6);
        Assert.Equal(1.0, tab.Pickers.Sum(picker => picker.Weight), 9);
        Assert.Equal(0.35, tab.PadX, 6);
        Assert.Equal([2, 3, 0, 1], tab.PickersAsOnPad.Select(picker => picker.CornerIndex));
        Assert.Equal("Morph_PadDescription", tab.PadDescription);
    }

    [Fact]
    public void KeepCorners_LoadsOnlyTheBaseSound_AndUndoBringsEverythingBack()
    {
        using MainViewModel main = CreateMainViewModel();
        PolyEditorViewModel poly = OpenPoly(main);
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.Poly);
        MorphCornersTabViewModel tab = MorphTab(poly);
        ModulationTabViewModel morphTab = poly.ModulationStrip.Tabs.First(candidate => candidate.Id == "morph");
        foreach (MorphCornerPickerViewModel picker in tab.Pickers)
        {
            picker.NextCommand.Execute(null);
        }

        poly.ChangeWhole("test.morph", sound =>
        {
            sound.PadMode = PadMode.Morph;
            sound.PadX = 0.8;
        });
        string[] corners = [.. poly.Sound.MorphCorners.Select(corner => corner!.Name)];
        PolyModel originalModel = poly.Sound.Model;
        PolyModel organModel = PolyPresets.FindByIdentifier("poly.juno60-organ-1")!.CreateParameters().Model;
        Assert.NotEqual(originalModel, organModel);

        // Aus: Ein neues Preset ersetzt die Ecken, mit Hinweis.
        Assert.False(tab.KeepsCorners);
        Assert.False(morphTab.ShowsLock);
        LoadPreset(poly, "poly.juno60-organ-1");
        Assert.All(poly.Sound.MorphCorners, corner => Assert.Null(corner));
        Assert.Equal("Morph_CornersReplaced", main.StatusText);
        main.UndoCommand.Execute(null);
        poly.Reload();
        Assert.Equal(corners, poly.Sound.MorphCorners.Select(corner => corner!.Name));

        // An: nur der Grundklang wechselt; Ecken, Pad-Modus und Pad-Lage bleiben; Schloss am Reiter.
        tab.KeepsCorners = true;
        Assert.True(track.KeepsMorphCorners);
        Assert.True(morphTab.ShowsLock);
        Assert.Equal("Morph_KeepOn", tab.KeepsCornersText);
        LoadPreset(poly, "poly.juno60-organ-1");
        Assert.Equal(organModel, poly.Sound.Model);
        Assert.Equal(corners, poly.Sound.MorphCorners.Select(corner => corner!.Name));
        Assert.Equal(PadMode.Morph, poly.Sound.PadMode);
        Assert.Equal(0.8, poly.Sound.PadX, 6);
        Assert.Equal("Morph_KeptBaseLoaded", main.StatusText);
        Assert.Equal("poly.juno60-organ-1", track.SoundState.PresetIdentifier);

        // Rückgängig: der alte Grundklang mit denselben Ecken.
        main.UndoCommand.Execute(null);
        poly.Reload();
        Assert.Equal(originalModel, poly.Sound.Model);
        Assert.Equal(corners, poly.Sound.MorphCorners.Select(corner => corner!.Name));

        // Die Einstellung gehört zur Spur und wird mit dem Projekt gespeichert.
        TrackDefinition definition = ProjectSerializer.FromJson(ProjectSerializer.ToJson(new ProjectDocument { Tracks = [track.Runtime.Definition] })).Tracks[0];
        Assert.True(definition.KeepsMorphCorners);
    }

    [Theory]
    [InlineData(InstrumentKind.Poly)]
    [InlineData(InstrumentKind.Wavetable)]
    [InlineData(InstrumentKind.MonoSynth)]
    [InlineData(InstrumentKind.FmSynth)]
    [InlineData(InstrumentKind.Keys)]
    [InlineData(InstrumentKind.Organ)]
    public void EveryInstrumentWithAPad_FillsCornersFromPresets_AndKeepsThem(InstrumentKind kind)
    {
        using MainViewModel main = CreateMainViewModel();
        object editor = OpenEditor(main, kind, out TrackViewModel track);
        ModulationStripViewModel strip = (ModulationStripViewModel)editor.GetType().GetProperty("ModulationStrip")!.GetValue(editor)!;
        MorphCornersTabViewModel tab = (MorphCornersTabViewModel)strip.Tabs.First(candidate => candidate.Id == "morph").Content;
        SoundPresetBrowserViewModel presets = (SoundPresetBrowserViewModel)editor.GetType().GetProperty("Presets")!.GetValue(editor)!;
        Assert.Equal(4, tab.Pickers.Count);
        foreach (MorphCornerPickerViewModel picker in tab.Pickers)
        {
            picker.NextCommand.Execute(null);
            Assert.False(picker.IsEmpty, kind + " · Ecke " + picker.CornerIndex);
        }

        string[] names = [.. tab.Pickers.Select(picker => picker.NameText)];
        tab.KeepsCorners = true;
        FmPresetItemViewModel other = presets.AllItems.First(item => !item.IsOwn && !item.IsCurrent);
        other.LoadCommand.Execute(null);
        tab.Refresh();
        Assert.Equal(names, tab.Pickers.Select(picker => picker.NameText));
        Assert.Equal(other.Identifier, track.SoundState.PresetIdentifier);
    }

    private static void LoadPreset(PolyEditorViewModel poly, string identifier)
    {
        poly.Presets.AllItems.First(item => item.Identifier == identifier).LoadCommand.Execute(null);
        poly.Reload();
    }

    private static MorphCornersTabViewModel MorphTab(PolyEditorViewModel poly)
        => (MorphCornersTabViewModel)poly.ModulationStrip.Tabs.First(tab => tab.Id == "morph").Content;

    private static PolyEditorViewModel OpenPoly(MainViewModel main) => (PolyEditorViewModel)OpenEditor(main, InstrumentKind.Poly, out _);

    private static object OpenEditor(MainViewModel main, InstrumentKind kind, out TrackViewModel track)
    {
        string? preset = kind switch
        {
            InstrumentKind.Poly => PolyPresets.DefaultIdentifier,
            InstrumentKind.Wavetable => "wave.wide-saw",
            _ => null,
        };
        if (preset is null)
        {
            track = main.Tracks.First(candidate => candidate.InstrumentKind == kind);
        }
        else
        {
            track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
            track.ApplySoundAsync(new TrackSoundState(kind, preset, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        }

        main.OpenInstrumentEditor(track);
        TrackViewModel opened = track;
        InstrumentEditorViewModel host = main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, opened));
        return (object?)host.PolyEditor ?? (object?)host.WaveEditor ?? (object?)host.MonoEditor ?? (object?)host.FmEditor ?? (object?)host.KeysEditor ?? host.OrganEditor!;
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
