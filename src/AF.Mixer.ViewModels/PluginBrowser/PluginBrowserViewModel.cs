using AF.Mixer.PluginInterop;
using AF.Mixer.Plugins;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.PluginBrowser;

/// <summary>Filter des Plugin-Reiters.</summary>
public enum PluginFilter
{
    /// <summary>Alle.</summary>
    All,

    /// <summary>Nur Effekte.</summary>
    Effects,

    /// <summary>Nur Instrumente.</summary>
    Instruments,

    /// <summary>Nur Favoriten.</summary>
    Favorites,

    /// <summary>Eigene Effekte und Effektketten (statt der Plugins).</summary>
    Chains,
}

/// <summary>Ein gespeicherter Effekt bzw. eine gespeicherte Kette in der Liste.</summary>
public sealed class EffectChainItemViewModel
{
    private readonly PluginBrowserViewModel _browser;

    internal EffectChainItemViewModel(PluginBrowserViewModel browser, Devices.EffectChainPreset preset)
    {
        _browser = browser;
        Preset = preset;
    }

    /// <summary>Die gespeicherte Kette.</summary>
    public Devices.EffectChainPreset Preset { get; }

    /// <summary>Name.</summary>
    public string Name => Preset.Name;

    /// <summary>„3 Effekte: EQ, Kompressor, Hall“ bzw. der Name des einen Effekts.</summary>
    public string MetaText => Preset.Effects.Count == 1
        ? _browser.EffectName(Preset.Effects[0])
        : string.Format(_browser.Culture, _browser.Text("Chains_Meta"), Preset.Effects.Count, string.Join(", ", Preset.Effects.Select(_browser.EffectName)));

    /// <summary>Kürzel im Kästchen: „fx“ für einen Effekt, sonst die Anzahl.</summary>
    public string Glyph => Preset.Effects.Count == 1 ? "fx" : Preset.Effects.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Ein Plugin im Browser.</summary>
public sealed class PluginItemViewModel : ObservableObject
{
    private readonly PluginBrowserViewModel _browser;

    internal PluginItemViewModel(PluginBrowserViewModel browser, PluginDescription plugin)
    {
        _browser = browser;
        Plugin = plugin;
    }

    /// <summary>Beschreibung.</summary>
    public PluginDescription Plugin { get; }

    /// <summary>Name.</summary>
    public string Name => Plugin.Name;

    /// <summary>Hersteller.</summary>
    public string Vendor => Plugin.Vendor.Length > 0 ? Plugin.Vendor : "—";

    /// <summary>„VST3“ oder „CLAP“.</summary>
    public string FormatText => Plugin.Format == PluginFormat.Vst3 ? "VST3" : "CLAP";

    /// <summary>Instrument.</summary>
    public bool IsInstrument => Plugin.Kind == PluginKind.Instrument;

    /// <summary>„Effekt“ bzw. „Instrument“.</summary>
    public string KindText => _browser.Text(IsInstrument ? "Plugins_KindInstrument" : "Plugins_KindEffect");

    /// <summary>Zeile unter dem Namen.</summary>
    public string MetaText => Vendor + " · " + FormatText + " · " + KindText + (IsAra ? " · ARA" : string.Empty);

    /// <summary>True, wenn das Plugin ARA 2 anbietet (sieht die ganze Aufnahme, z. B. Melodyne).</summary>
    public bool IsAra => Plugin.SupportsAra;

    /// <summary>Angaben der Karte (Parameter, Latenz, Oberfläche).</summary>
    public string DetailText => string.Format(
        _browser.Culture,
        _browser.Text("Plugins_Details"),
        Plugin.Parameters.Count(parameter => !parameter.IsHidden),
        Plugin.LatencySamples,
        _browser.Text(Plugin.HasEditor ? "Plugins_HasEditor" : "Plugins_NoEditor"));

    /// <summary>Als Favorit markiert (wird in den Einstellungen gespeichert).</summary>
    public bool IsFavorite
    {
        get => _browser.IsFavorite(this);
        set
        {
            if (value != IsFavorite)
            {
                _browser.SetFavorite(this, value);
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Kennbuchstabe für die Liste.</summary>
    public string Glyph => IsInstrument ? "♪" : "fx";
}

/// <summary>Problem einer Plugin-Datei (Einstellungen „Plugins“).</summary>
/// <param name="Name">Datei.</param>
/// <param name="Path">Pfad.</param>
/// <param name="Problem">Beschreibung.</param>
public sealed record PluginProblemViewModel(string Name, string Path, string Problem);

/// <summary>
/// Reiter „Plugins“ im Browser: alle geprüften VST3- und CLAP-Plugins, Suche, Filter Effekte/Instrumente;
/// im Experten-Modus nach Hersteller gruppiert. Klick fügt das Plugin der gewählten Spur hinzu.
/// </summary>
public sealed class PluginBrowserViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private List<PluginItemViewModel> _all = [];
    private string _searchText = string.Empty;
    private PluginFilter _filter;
    private PluginItemViewModel? _selected;

    /// <summary>Erzeugt den Reiter.</summary>
    public PluginBrowserViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        AddToSelectedTrackCommand = new RelayCommand<PluginItemViewModel>(item =>
        {
            if (item is not null)
            {
                _main.AddPluginToTrack(item.Plugin, _main.SelectedTrack);
            }
        });

        // Neu gespeicherte, umbenannte und gelöschte Ketten erscheinen sofort in der Liste.
        _main.EffectChains.Changed += (_, _) => OnChainsChanged();
        AddAsNewTrackCommand = new RelayCommand<PluginItemViewModel>(item =>
        {
            if (item is not null)
            {
                _main.AddPluginTrack(item.Plugin);
            }
        });
        SetFilterCommand = new RelayCommand<PluginFilter>(filter => Filter = filter);
        Refresh();
    }

    /// <summary>Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Suche.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                RaiseListChanged();
            }
        }
    }

    /// <summary>Filter.</summary>
    public PluginFilter Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value))
            {
                // Die Karte zeigt nur, was zur Liste gehört.
                if (value == PluginFilter.Chains)
                {
                    SelectedPlugin = null;
                }
                else
                {
                    _lastPluginFilter = value;
                    SelectedChain = null;
                }

                RaiseListChanged();
            }
        }
    }

    /// <summary>Gefilterte Liste.</summary>
    public IReadOnlyList<PluginItemViewModel> FilteredPlugins => [.. _all.Where(Matches)];

    /// <summary>Gewähltes Plugin.</summary>
    public PluginItemViewModel? SelectedPlugin
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(HasSelectedPlugin));
                OnPropertyChanged(nameof(ApplyButtonText));
            }
        }
    }

    /// <summary>Ein Plugin ist gewählt.</summary>
    public bool HasSelectedPlugin => _selected is not null;

    /// <summary>„Auf Spur legen“ (Effekt) bzw. „Instrument der Spur ersetzen“.</summary>
    public string ApplyButtonText => Text(_selected?.IsInstrument == true ? "Plugins_ReplaceInstrument" : "Plugins_AddToTrack");

    /// <summary>Keine Plugins gefunden.</summary>
    public bool IsEmpty => _all.Count == 0;

    /// <summary>Hinweis bei leerer Liste.</summary>
    public string EmptyText => Text(_main.IsPluginScanRunning ? "Plugins_Scanning" : "Plugins_Empty");

    /// <summary>Stand der Prüfung („142 VST3 · 12 CLAP geprüft …“).</summary>
    public string ScanText => _main.PluginScanText;

    /// <summary>Hinweis auf VST2-Plugins, die AF.MIXER nicht lädt.</summary>
    public string Vst2NoticeText => _main.Vst2NoticeText;

    /// <summary>True, wenn VST2-Plugins gefunden wurden.</summary>
    public bool HasVst2Notice => _main.HasVst2Notice;

    /// <summary>Prüfung läuft.</summary>
    public bool IsScanning => _main.IsPluginScanRunning;

    /// <summary>Neue Plugins suchen.</summary>
    public IAsyncRelayCommand ScanCommand => _main.ScanPluginsCommand;

    /// <summary>Plugin der gewählten Spur hinzufügen.</summary>
    public IRelayCommand<PluginItemViewModel> AddToSelectedTrackCommand { get; }

    /// <summary>Instrument-Plugin als neue Spur.</summary>
    public IRelayCommand<PluginItemViewModel> AddAsNewTrackCommand { get; }

    /// <summary>Filter setzen.</summary>
    public IRelayCommand<PluginFilter> SetFilterCommand { get; }

    /// <summary>Liest die Plugin-Liste neu.</summary>
    public void Refresh()
    {
        string? selectedKey = _selected?.Plugin.Key;
        _all = [.. PluginRuntime.Registry.Plugins.Select(plugin => new PluginItemViewModel(this, plugin))];
        _selected = _all.FirstOrDefault(item => item.Plugin.Key == selectedKey);
        RaiseListChanged();
        OnPropertyChanged(nameof(SelectedPlugin));
        OnPropertyChanged(nameof(HasSelectedPlugin));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyText));
    }

    internal string Text(string key) => _localizationService[key];

    /// <summary>True, wenn das Plugin als Favorit gespeichert ist.</summary>
    internal bool IsFavorite(PluginItemViewModel item) => _main.AppSettings.FavoritePlugins.Contains(item.Plugin.Key);

    /// <summary>Speichert einen Favoriten.</summary>
    internal void SetFavorite(PluginItemViewModel item, bool isFavorite)
    {
        bool hasChanged = isFavorite ? _main.AppSettings.FavoritePlugins.Add(item.Plugin.Key) : _main.AppSettings.FavoritePlugins.Remove(item.Plugin.Key);
        if (!hasChanged)
        {
            return;
        }

        _main.SaveSettings();
        if (_filter == PluginFilter.Favorites)
        {
            RaiseListChanged();
        }
    }

    internal void RaiseScanChanged()
    {
        OnPropertyChanged(nameof(Vst2NoticeText));
        OnPropertyChanged(nameof(HasVst2Notice));
        OnPropertyChanged(nameof(ScanText));
        OnPropertyChanged(nameof(IsScanning));
        OnPropertyChanged(nameof(EmptyText));
    }

    // ===== Eigene Effekte und Ketten =====

    private EffectChainItemViewModel? _selectedChain;

    /// <summary>True, wenn der Filter „Eigene Ketten“ gewählt ist: Die Liste zeigt gespeicherte Effekte und Ketten statt Plugins.</summary>
    public bool IsChainsFilter => _filter == PluginFilter.Chains;

    /// <summary>True, wenn die Plugin-Liste zu sehen ist.</summary>
    public bool IsPluginList => _filter != PluginFilter.Chains;

    /// <summary>
    /// Oberste Wahl der Seite: „Plugins“. Die Filter (alle, Favoriten, Effekte, Instrumente) gelten nur hier; beim
    /// Zurückwechseln gilt wieder der zuletzt gewählte.
    /// </summary>
    public bool IsPluginsSource
    {
        get => IsPluginList;
        set
        {
            if (value && !IsPluginList)
            {
                Filter = _lastPluginFilter;
            }
        }
    }

    /// <summary>Oberste Wahl der Seite: „Eigene Ketten“ – eine eigene Liste, kein Filter über die Plugins.</summary>
    public bool IsChainsSource
    {
        get => IsChainsFilter;
        set
        {
            if (value && !IsChainsFilter)
            {
                Filter = PluginFilter.Chains;
            }
        }
    }

    /// <summary>Zahl der gefundenen Plugins.</summary>
    public int PluginCount => _all.Count;

    /// <summary>Zahl der gespeicherten Effekte und Ketten.</summary>
    public int ChainCount => _main.EffectChains.Presets.Count;

    private PluginFilter _lastPluginFilter = PluginFilter.All;

    /// <summary>Gespeicherte Effekte und Ketten (gefiltert nach dem Suchtext).</summary>
    public IReadOnlyList<EffectChainItemViewModel> Chains => [.. _main.EffectChains.Presets
        .Where(preset => _searchText.Length == 0 || preset.Name.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase))
        .Select(preset => new EffectChainItemViewModel(this, preset))];

    /// <summary>True, wenn noch nichts gespeichert ist.</summary>
    public bool HasNoChains => _main.EffectChains.Presets.Count == 0;

    /// <summary>Gewählte Kette (Karte).</summary>
    public EffectChainItemViewModel? SelectedChain
    {
        get => _selectedChain;
        set => SetProperty(ref _selectedChain, value);
    }

    /// <summary>Kette an die gewählte Spur hängen.</summary>
    public IRelayCommand<EffectChainItemViewModel> AddChainToSelectedTrackCommand => _addChainCommand ??= new RelayCommand<EffectChainItemViewModel>(
        chain =>
        {
            if (chain is not null)
            {
                _main.AddEffectChainToTrack(chain.Preset, _main.SelectedTrack);
            }
        });

    /// <summary>Kette löschen (nach Rückfrage).</summary>
    public IRelayCommand<EffectChainItemViewModel> DeleteChainCommand => _deleteChainCommand ??= new RelayCommand<EffectChainItemViewModel>(chain => DeleteChain(chain));

    /// <summary>Gespeicherte Kette umbenennen (fragt nach dem Namen).</summary>
    public IRelayCommand<EffectChainItemViewModel> RenameChainCommand => _renameChainCommand ??= new RelayCommand<EffectChainItemViewModel>(chain => RenameChain(chain));

    private RelayCommand<EffectChainItemViewModel>? _renameChainCommand;

    /// <summary>Fragt nach einem neuen Namen und benennt die gespeicherte Kette um; sie bleibt gewählt.</summary>
    /// <returns>True, wenn umbenannt wurde.</returns>
    public bool RenameChain(EffectChainItemViewModel? chain)
    {
        if (chain is null)
        {
            return false;
        }

        string? entered = _main.PromptText(Text("Chains_RenameTitle"), Text("Browser_RenameLabel"), chain.Name);
        if (string.IsNullOrWhiteSpace(entered))
        {
            return false;
        }

        try
        {
            Devices.EffectChainPreset renamed = _main.EffectChains.Rename(chain.Preset, entered);
            if (ReferenceEquals(renamed, chain.Preset))
            {
                return false;
            }

            SelectedChain = Chains.FirstOrDefault(item => item.Preset.FilePath == renamed.FilePath);
            _main.ShowStatus(string.Format(Culture, Text("Browser_Renamed"), chain.Name, renamed.Name));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _main.ShowStatus(string.Format(Culture, Text("Browser_RenameFailed"), exception.Message));
            return false;
        }
    }

    /// <summary>Löscht eine gespeicherte Kette nach Rückfrage.</summary>
    /// <returns>True, wenn gelöscht wurde.</returns>
    public bool DeleteChain(EffectChainItemViewModel? chain)
    {
        if (chain is null || !_main.Confirm(Text("Chains_DeleteTitle"), string.Format(Culture, Text("Chains_DeleteQuestion"), chain.Name)))
        {
            return false;
        }

        try
        {
            _main.EffectChains.Delete(chain.Preset);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _main.ShowStatus(string.Format(Culture, Text("Chains_SaveFailed"), exception.Message));
            return false;
        }
    }

    /// <summary>Name eines Effekts für die Beschreibung einer Kette.</summary>
    internal string EffectName(AF.Mixer.Model.EffectDefinition effect)
        => AF.Mixer.Dsp.Effects.EffectCatalog.Find(effect.Kind)?.Name.ForCulture(Culture) ?? effect.Kind;

    private RelayCommand<EffectChainItemViewModel>? _addChainCommand;
    private RelayCommand<EffectChainItemViewModel>? _deleteChainCommand;

    private void OnChainsChanged()
    {
        SelectedChain = null;
        OnPropertyChanged(nameof(Chains));
        OnPropertyChanged(nameof(HasNoChains));
        OnPropertyChanged(nameof(ChainCount));
    }

    private bool Matches(PluginItemViewModel item)
    {
        if ((_filter == PluginFilter.Effects && item.IsInstrument) || (_filter == PluginFilter.Instruments && !item.IsInstrument) || (_filter == PluginFilter.Favorites && !item.IsFavorite))
        {
            return false;
        }

        return _searchText.Length == 0
            || item.Name.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase)
            || item.Vendor.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase)
            || item.Plugin.Category.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase);
    }

    private void RaiseListChanged()
    {
        OnPropertyChanged(nameof(FilteredPlugins));
        OnPropertyChanged(nameof(Chains));
        OnPropertyChanged(nameof(IsChainsFilter));
        OnPropertyChanged(nameof(IsPluginList));
        OnPropertyChanged(nameof(IsPluginsSource));
        OnPropertyChanged(nameof(IsChainsSource));
        OnPropertyChanged(nameof(PluginCount));
        OnPropertyChanged(nameof(ChainCount));
    }
}
