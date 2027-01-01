using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Frei angeordnete Reiter der Instrument-Fenster: Layout-Modus, Bereiche, dauerhafte Speicherung.</summary>
public sealed class EditorLayoutTests
{
    [Fact]
    public void LeavingLayoutMode_AsksTheViewToSave_SnappedToTheGrid()
    {
        MemoryStore store = new();
        EditorLayoutViewModel layout = new(store);
        int endings = 0;
        layout.LayoutModeEnding += (_, _) =>
        {
            endings++;
            layout.Save("scope", [new EditorLayoutItem { Id = "0/1", X = 31, Y = 9, Width = 5, Height = 129 }]);
        };

        layout.ToggleCommand.Execute(null);
        Assert.True(layout.IsLayoutMode);
        Assert.Equal(0, endings);
        layout.ToggleCommand.Execute(null);
        Assert.False(layout.IsLayoutMode);
        Assert.Equal(1, endings);

        EditorLayoutItem saved = store.Load("scope")!.Single();
        Assert.Equal((30.0, 10.0, 10.0, 130.0), (saved.X, saved.Y, saved.Width, saved.Height));
        bool isReset = false;
        layout.ResetRequested += (_, _) => isReset = true;
        layout.ResetCommand.Execute(null);
        Assert.True(isReset);
    }

    [Fact]
    public void Layouts_AreStoredInTheProgramSettings_AndSurviveARestart()
    {
        InMemorySettingsStore settingsStore = new();
        using (MainViewModel main = CreateMain(settingsStore))
        {
            InstrumentEditorViewModel window = OpenWindow(main, InstrumentKind.Organ);
            window.Layout.Save(window.LayoutScope, [new EditorLayoutItem { Id = "0/0/3", X = 100, Y = 40, Width = 360, Height = 280 }]);
        }

        using MainViewModel restarted = CreateMain(settingsStore);
        InstrumentEditorViewModel reopened = OpenWindow(restarted, InstrumentKind.Organ);
        EditorLayoutItem item = reopened.Layout.Load(reopened.LayoutScope)!.Single();
        Assert.Equal("0/0/3", item.Id);
        Assert.Equal(360.0, item.Width);
    }

    [Fact]
    public void Scope_DependsOnInstrumentTabAndLevel_NotOnTheOrganModel()
    {
        using MainViewModel main = CreateMain(new InMemorySettingsStore());
        InstrumentEditorViewModel window = OpenWindow(main, InstrumentKind.Organ);
        main.Complexity.SetAll(ComplexityLevel.Standard);
        List<string> changes = [];
        window.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(InstrumentEditorViewModel.LayoutScope))
            {
                changes.Add(window.LayoutScope);
            }
        };

        // Seite Klang: dieselben vier Kästen für alle Modelle, daher eine Anordnung je Stufe.
        string soundPage = window.LayoutScope;
        Assert.Equal("Organ|Organ|Sound|Standard", soundPage);
        window.OrganEditor!.IsPresetsPage = true;
        Assert.Equal("Organ|Organ|Presets|Standard", window.LayoutScope);
        window.OrganEditor.IsSoundPage = true;
        main.Complexity.SetAll(ComplexityLevel.Expert);
        Assert.True(window.LayoutScope.EndsWith("|Expert", StringComparison.Ordinal), window.LayoutScope);
        string expert = window.LayoutScope;
        window.OrganEditor.Model.Select((int)AF.Mixer.Dsp.Instruments.Organ.OrganModel.Vox);
        Assert.Equal(expert, window.LayoutScope);
        Assert.True(changes.Count >= 3);

        InstrumentEditorViewModel mono = OpenWindow(main, InstrumentKind.MonoSynth);
        Assert.True(mono.LayoutScope.StartsWith("MonoSynth|Mono|", StringComparison.Ordinal), mono.LayoutScope);
    }

    [Fact]
    public void OrganSoundPage_HasNoBuiltInLayout_ItsFourBoxesArrangeThemselves()
    {
        using MainViewModel main = CreateMain(new InMemorySettingsStore());
        InstrumentEditorViewModel window = OpenWindow(main, InstrumentKind.Organ);
        Assert.Null(window.Layout.DefaultFor("Organ|Organ|Sound|Expert"));
        Assert.Null(window.Layout.DefaultFor("Organ|Organ|Sound|Standard"));
        Assert.Null(window.Layout.DefaultFor("Organ|Organ|Presets|Expert"));
    }

    [Fact]
    public void FmSoundPage_HasNoBuiltInLayout_ItsFourBoxesArrangeThemselves()
    {
        using MainViewModel main = CreateMain(new InMemorySettingsStore());
        InstrumentEditorViewModel window = OpenWindow(main, InstrumentKind.FmSynth);
        Assert.True(window.LayoutScope.StartsWith("FmSynth|Fm|Sound|", StringComparison.Ordinal), window.LayoutScope);
        Assert.Null(window.Layout.DefaultFor("FmSynth|Fm|Sound|Expert"));
        Assert.Null(window.Layout.DefaultFor("FmSynth|Fm|Sound|Standard"));
        Assert.Null(window.Layout.DefaultFor("FmSynth|Fm|Presets|Expert"));
    }

    [Fact]
    public void InstrumentWindow_OffersThreeDemos_ThatToggleAndReplaceEachOther()
    {
        using MainViewModel main = CreateMain(new InMemorySettingsStore());
        InstrumentEditorViewModel window = OpenWindow(main, InstrumentKind.FmSynth);
        Assert.Equal(3, window.Demos.Count);
        Assert.Equal(["Demo_FmChords", "Demo_FmBells", "Demo_FmBass"], window.Demos.Select(demo => demo.Title));
        Assert.Same(window.Demos, window.Demos);

        window.Demos[0].ToggleCommand.Execute(null);
        Assert.True(window.Demos[0].IsPlaying);
        Assert.False(main.IsPlaying);

        // Ein anderes Beispiel ersetzt das laufende.
        window.Demos[2].ToggleCommand.Execute(null);
        Assert.False(window.Demos[0].IsPlaying);
        Assert.True(window.Demos[2].IsPlaying);

        // Noch ein Klick hält an; Schließen des Fensters ebenfalls.
        window.Demos[2].ToggleCommand.Execute(null);
        Assert.All(window.Demos, demo => Assert.False(demo.IsPlaying));
        window.Demos[1].ToggleCommand.Execute(null);
        main.CloseInstrumentEditor(window);
        Assert.Null(window.Track.Runtime.Demo.ActiveClip);
        Assert.All(window.Demos, demo => Assert.False(demo.IsPlaying));
    }

    private static InstrumentEditorViewModel OpenWindow(MainViewModel main, InstrumentKind kind)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == kind);
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
    }

    private static MainViewModel CreateMain(InMemorySettingsStore settingsStore) => new(
        new AudioRecoveryTests.KeyEchoLocalization(),
        new AudioRecoveryTests.FakeThemeService(),
        new AudioRecoveryTests.FakeAudioOutputService(),
        new AudioRecoveryTests.FakeFileDialogService(),
        new AudioRecoveryTests.ImmediateDialogService(),
        new AudioRecoveryTests.FakeMidiInputService(),
        settingsStore);

    [Fact]
    public void Layout_IsStoredPerScope_AndResetRemovesIt()
    {
        MemoryStore store = new();
        EditorLayoutViewModel layout = new(store);
        layout.Save("Keys|Keys|Sound|Standard", [new EditorLayoutItem { Id = "Pad", X = 3, Y = 41, Width = 905, Height = 200 }]);
        EditorLayoutItem saved = layout.Load("Keys|Keys|Sound|Standard")!.Single();
        Assert.Equal((0.0, 40.0, 900.0), (saved.X, saved.Y, saved.Width));
        Assert.Null(layout.Load("Keys|Keys|Sound|Expert"));

        layout.Clear("Keys|Keys|Sound|Standard");
        Assert.Null(layout.Load("Keys|Keys|Sound|Standard"));
    }

    private sealed class MemoryStore : IEditorLayoutStore
    {
        private readonly Dictionary<string, List<EditorLayoutItem>> _layouts = [];

        public IReadOnlyList<EditorLayoutItem>? Load(string scope) => _layouts.TryGetValue(scope, out List<EditorLayoutItem>? items) ? items : null;

        public void Save(string scope, IReadOnlyList<EditorLayoutItem> items) => _layouts[scope] = [.. items];

        public void Clear(string scope) => _layouts.Remove(scope);
    }
}
