using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.PluginBrowser;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Effekte und Ketten aus der Geräte-Kette im Browser speichern und auf andere Spuren zurückziehen.</summary>
public sealed class EffectChainToBrowserTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "afmixer-chains-" + Guid.NewGuid().ToString("N"));

    public EffectChainToBrowserTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private (MainViewModel Main, DeviceTargetViewModel Source, DeviceTargetViewModel Other) Create()
    {
        MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        main.AppSettings.ProjectsFolder = _folder;
        DevicesViewModel devices = main.Devices!;
        DeviceTargetViewModel source = devices.TargetFor(main.Tracks[0])!;
        DeviceTargetViewModel other = devices.TargetFor(main.Tracks[1])!;
        foreach (DeviceTargetViewModel target in new[] { source, other })
        {
            foreach (EffectDefinition existing in target.ChainDefinitions.ToArray())
            {
                devices.RemoveEffect(target, existing);
            }
        }

        devices.AddEffect(source, "compressor");
        devices.AddEffect(source, "delay");
        return (main, devices.TargetFor(main.Tracks[0])!, devices.TargetFor(main.Tracks[1])!);
    }

    [Fact]
    public void ASingleEffect_IsSavedWithItsSettings_AndComesBackAsACopyOnAnotherTrack()
    {
        (MainViewModel main, DeviceTargetViewModel source, DeviceTargetViewModel other) = Create();
        using MainViewModel owner = main;
        EffectDefinition delay = source.ChainDefinitions.First(effect => effect.Kind == "delay");
        KeyValuePair<string, double> setting = EffectCatalog.Find("delay")!.Presets.SelectMany(preset => preset.ParameterValues).First();
        string parameter = setting.Key;
        main.Devices!.ChangeParameter(delay, parameter, setting.Value);
        double stored = delay.Parameters[parameter];
        EffectViewModel effect = source.Effects.First(item => ReferenceEquals(item.Definition, delay));

        BrowserViewModel browser = main.Browser;
        browser.ActiveTab = BrowserTab.Loops;
        Assert.False(browser.UpdateEffectDropHover(effect, wholeChain: false));
        Assert.Null(browser.DropEffect(effect, wholeChain: false));

        browser.ActiveTab = BrowserTab.Plugins;
        Assert.True(browser.UpdateEffectDropHover(effect, wholeChain: false));
        Assert.True(browser.HasDropHint);
        EffectChainPreset? saved = browser.DropEffect(effect, wholeChain: false);
        Assert.NotNull(saved);
        Assert.False(browser.HasDropHint);
        Assert.Equal(PluginFilter.Chains, browser.Plugins.Filter);
        Assert.True(browser.Plugins.IsChainsFilter);
        EffectChainItemViewModel item = Assert.Single(browser.Plugins.Chains);

        // Oben stehen zwei getrennte Listen mit Anzahl; die Plugin-Filter gelten nur für die Plugins, und beim
        // Zurückwechseln gilt wieder der zuletzt gewählte.
        Assert.True(browser.Plugins.IsChainsSource);
        Assert.False(browser.Plugins.IsPluginsSource);
        Assert.Equal(1, browser.Plugins.ChainCount);
        browser.Plugins.IsPluginsSource = true;
        Assert.Equal(PluginFilter.All, browser.Plugins.Filter);
        browser.Plugins.Filter = PluginFilter.Effects;
        browser.Plugins.IsChainsSource = true;
        Assert.True(browser.Plugins.IsChainsFilter);
        browser.Plugins.IsPluginsSource = true;
        Assert.Equal(PluginFilter.Effects, browser.Plugins.Filter);
        browser.Plugins.IsChainsSource = true;
        item = Assert.Single(browser.Plugins.Chains);
        Assert.Equal("fx", item.Glyph);
        Assert.Equal(2, source.ChainDefinitions.Count); // die Spur behält ihre Kette

        // Von der Platte gelesen: derselbe Effekt mit seinem Wert, aber eigener Kennung.
        main.EffectChains.Refresh();
        EffectChainPreset reread = Assert.Single(main.EffectChains.Presets);
        EffectDefinition copy = Assert.Single(reread.Effects);
        Assert.Equal("delay", copy.Kind);
        Assert.Equal(stored, copy.Parameters[parameter]);
        Assert.NotEqual(delay.Identifier, copy.Identifier);

        Assert.True(main.AddEffectChainToTrack(reread, main.Tracks[1]));
        other = main.Devices!.TargetFor(main.Tracks[1])!;
        EffectDefinition added = Assert.Single(other.ChainDefinitions);
        Assert.Equal(stored, added.Parameters[parameter]);
        Assert.NotEqual(copy.Identifier, added.Identifier);

        main.UndoCommand.Execute(null);
        Assert.Empty(main.Devices.TargetFor(main.Tracks[1])!.ChainDefinitions);
    }

    [Fact]
    public void ASavedChain_AppearsInTheListAtOnce_AndCanBeRenamed()
    {
        ImmediateDialogService dialogs = new();
        using MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), dialogs, new FakeMidiInputService());
        main.AppSettings.ProjectsFolder = _folder;
        DevicesViewModel devices = main.Devices!;
        devices.AddEffect(devices.TargetFor(main.Tracks[0])!, "delay");
        EffectViewModel effect = devices.TargetFor(main.Tracks[0])!.Effects.First(item => item.Definition.Kind == "delay");

        // Die Liste „Eigene Ketten“ ist schon offen: Das Speichern muss sie von selbst erneuern.
        BrowserViewModel browser = main.Browser;
        browser.ActiveTab = BrowserTab.Plugins;
        browser.Plugins.Filter = PluginFilter.Chains;
        Assert.Empty(browser.Plugins.Chains);
        List<string> changed = [];
        browser.Plugins.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);
        EffectChainPreset saved = browser.DropEffect(effect, wholeChain: false)!;
        Assert.Contains(nameof(PluginBrowserViewModel.Chains), changed);
        Assert.Contains(nameof(PluginBrowserViewModel.HasNoChains), changed);
        Assert.Equal(saved.FilePath, browser.Plugins.SelectedChain?.Preset.FilePath);

        // Umbenennen: abgebrochen bleibt der Name; sonst heißt die Datei neu und die Kette bleibt gewählt.
        dialogs.PromptResult = null;
        Assert.False(browser.Plugins.RenameChain(browser.Plugins.SelectedChain));
        dialogs.PromptResult = saved.Name;
        Assert.False(browser.Plugins.RenameChain(browser.Plugins.SelectedChain));
        dialogs.PromptResult = "Gesang Echo";
        changed.Clear();
        Assert.True(browser.Plugins.RenameChain(browser.Plugins.SelectedChain));
        Assert.Contains(nameof(PluginBrowserViewModel.Chains), changed);
        EffectChainItemViewModel renamed = Assert.Single(browser.Plugins.Chains);
        Assert.Equal("Gesang Echo", renamed.Name);
        Assert.Equal("Gesang Echo", browser.Plugins.SelectedChain?.Name);
        Assert.False(File.Exists(saved.FilePath));
        Assert.True(File.Exists(renamed.Preset.FilePath));
        Assert.Equal("delay", Assert.Single(renamed.Preset.Effects).Kind);

        // Ein vergebener Name wird hochgezählt, nichts überschrieben.
        EffectChainPreset second = browser.DropEffect(effect, wholeChain: false)!;
        Assert.Equal(2, browser.Plugins.Chains.Count);
        EffectChainPreset moved = main.EffectChains.Rename(second, "Gesang Echo");
        Assert.Equal("Gesang Echo 2", moved.Name);
        Assert.Equal(2, main.EffectChains.Presets.Count);
    }

    [Fact]
    public void TheSaveButton_StoresTheChainOfTheSelectedChannel_AndShowsItInTheBrowser()
    {
        (MainViewModel main, DeviceTargetViewModel source, DeviceTargetViewModel other) = Create();
        using MainViewModel owner = main;
        main.IsBrowserVisible = false;
        main.Browser.ActiveTab = BrowserTab.Sounds;

        // Ein Kanal ohne Effekte: nichts wird gespeichert.
        main.Devices!.SelectedTarget = other;
        main.Browser.SaveSelectedChainCommand.Execute(null);
        Assert.Empty(main.EffectChains.Presets);

        main.Devices.SelectedTarget = main.Devices.TargetFor(main.Tracks[0]);
        main.Browser.SaveSelectedChainCommand.Execute(null);
        EffectChainPreset saved = Assert.Single(main.EffectChains.Presets);
        Assert.Equal(["compressor", "delay"], saved.Effects.Select(effect => effect.Kind).ToArray());
        Assert.True(main.IsBrowserVisible);
        Assert.Equal(BrowserTab.Plugins, main.Browser.ActiveTab);
        Assert.Equal(PluginFilter.Chains, main.Browser.Plugins.Filter);
        Assert.Equal(saved.FilePath, main.Browser.Plugins.SelectedChain?.Preset.FilePath);
        Assert.Equal(2, source.ChainDefinitions.Count); // die Spur behält ihre Kette
    }

    [Fact]
    public void WithShift_TheWholeChainIsSaved_InOrder_AndStaysInFrontOfALimiter()
    {
        (MainViewModel main, DeviceTargetViewModel source, DeviceTargetViewModel other) = Create();
        using MainViewModel owner = main;
        main.Browser.ActiveTab = BrowserTab.Plugins;

        EffectChainPreset? saved = main.Browser.DropEffect(source.Effects[0], wholeChain: true);
        Assert.NotNull(saved);
        Assert.Equal(["compressor", "delay"], saved!.Effects.Select(effect => effect.Kind).ToArray());
        Assert.Equal("2", main.Browser.Plugins.Chains[0].Glyph);

        // Zweimal speichern: zwei Einträge, nichts überschrieben.
        main.Browser.DropEffect(source.Effects[0], wholeChain: true);
        Assert.Equal(2, main.EffectChains.Presets.Count);

        main.Devices!.AddEffect(other, "limiter");
        other = main.Devices.TargetFor(main.Tracks[1])!;
        Assert.True(main.AddEffectChain(saved, other));
        Assert.Equal(["compressor", "delay", "limiter"], main.Devices.TargetFor(main.Tracks[1])!.ChainDefinitions.Select(effect => effect.Kind).ToArray());
    }

    [Fact]
    public void Library_SkipsBrokenFiles_AndDeleteRemovesTheFile()
    {
        EffectChainLibrary library = new(() => _folder);
        Assert.Empty(library.Presets);
        EffectChainPreset saved = library.Save("Mein: Hall?", [new EffectDefinition { Kind = "reverb" }]);
        Assert.Equal("Mein Hall", saved.Name);
        File.WriteAllText(Path.Combine(_folder, "kaputt" + EffectChainLibrary.FileExtension), "kein JSON");
        library.Refresh();
        Assert.Single(library.Presets);
        library.Delete(saved);
        Assert.Empty(library.Presets);
        Assert.False(File.Exists(saved.FilePath));
        Assert.Throws<ArgumentException>(() => library.Save("leer", []));
    }
}
