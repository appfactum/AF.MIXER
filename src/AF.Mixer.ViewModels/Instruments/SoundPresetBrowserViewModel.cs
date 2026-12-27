using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Dienste, die der FM-Editor für Presets braucht (Bibliothek, Dateiauswahl, Rückfragen, Statuszeile).</summary>
/// <param name="Library">Eigene Presets.</param>
/// <param name="FileDialogs">Dateiauswahl (DX7-Bänke).</param>
/// <param name="Dialogs">Rückfragen (Überschreiben, Löschen).</param>
/// <param name="ReportStatus">Text für die Statuszeile des Hauptfensters.</param>
public sealed record FmEditorServices(FmPresetLibrary Library, IFileDialogService FileDialogs, IDialogService Dialogs, Action<string> ReportStatus);

/// <summary>Dienste, die der Editor des AF Mono für Presets braucht.</summary>
/// <param name="Library">Eigene Klänge.</param>
/// <param name="Dialogs">Rückfragen (Überschreiben, Löschen).</param>
/// <param name="ReportStatus">Text für die Statuszeile des Hauptfensters.</param>
/// <param name="Voice">Auswahl der Stimme für den Vocoder.</param>
public sealed record MonoEditorServices(MonoPresetLibrary Library, IDialogService Dialogs, Action<string> ReportStatus, Voices.VoiceSourceViewModel? Voice = null);

/// <summary>Dienste, die der Editor der AF Organ für Presets braucht.</summary>
/// <param name="Library">Eigene Klänge.</param>
/// <param name="Dialogs">Rückfragen (Überschreiben, Löschen).</param>
/// <param name="ReportStatus">Text für die Statuszeile des Hauptfensters.</param>
public sealed record OrganEditorServices(OrganPresetLibrary Library, IDialogService Dialogs, Action<string> ReportStatus);

/// <summary>Was die Seite „Klänge“ vom Editor eines Instruments braucht.</summary>
internal interface ISoundPresetHost
{
    /// <summary>Instrument.</summary>
    InstrumentKind Kind { get; }

    /// <summary>Aktuelle Sprache.</summary>
    CultureInfo Culture { get; }

    /// <summary>Texte.</summary>
    ILocalizationService Localization { get; }

    /// <summary>Kennung des gespielten Presets.</summary>
    string CurrentPresetIdentifier { get; }

    /// <summary>Name des aktuellen Klangs (Vorschlag beim Speichern).</summary>
    string SoundName { get; }

    /// <summary>Lädt einen anderen Klang in die Spur (rückgängig zu machen).</summary>
    void LoadSound(TrackSoundState sound, string descriptionKey);

    /// <summary>Klangdaten des aktuellen Klangs unter neuem Namen (zum Speichern).</summary>
    string EncodeSoundForSaving(string name);

    /// <summary>Der Klang hat Notizen, die beim Speichern mit eingegeben werden (AF.Rack).</summary>
    bool HasNotes => false;

    /// <summary>Notizen des aktuellen Klangs.</summary>
    string Notes => string.Empty;

    /// <summary>Klangdaten unter neuem Namen und mit neuen Notizen (ohne Notizen: wie ohne).</summary>
    string EncodeSoundForSaving(string name, string notes) => EncodeSoundForSaving(name);

    /// <summary>Nach dem Speichern: Die Spur spielt jetzt das eigene Preset.</summary>
    void UseUserPreset(UserPreset preset);
}

/// <summary>Eine Kategorie im Preset-Browser.</summary>
/// <param name="Key">„all“, „own“, „own:Name“ oder „factory:Name“.</param>
/// <param name="Title">Anzeige.</param>
/// <param name="Count">Anzahl Presets.</param>
/// <param name="IsOwnGroup">Gehört zu den eigenen Presets (eingerückt angezeigt).</param>
public sealed record FmPresetCategoryViewModel(string Key, string Title, int Count, bool IsOwnGroup)
{
    /// <summary>„Name (12)“.</summary>
    public string DisplayText => Title + "  " + Count.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Ein Preset in der Liste.</summary>
public sealed class FmPresetItemViewModel : ObservableObject
{
    private bool _isCurrent;

    internal FmPresetItemViewModel(string identifier, string name, string category, bool isOwn, Action<FmPresetItemViewModel> load, Action<FmPresetItemViewModel>? delete)
    {
        Identifier = identifier;
        Name = name;
        Category = category;
        IsOwn = isOwn;
        LoadCommand = new RelayCommand(() => load(this));
        DeleteCommand = new RelayCommand(() => delete?.Invoke(this), () => delete is not null);
    }

    /// <summary>Kennung („fm8.saw-lead“, „dx7rom.brass-1“, „user:…“).</summary>
    public string Identifier { get; }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Kategorie.</summary>
    public string Category { get; }

    /// <summary>Eigenes Preset.</summary>
    public bool IsOwn { get; }

    /// <summary>Die Spur spielt dieses Preset.</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        internal set => SetProperty(ref _isCurrent, value);
    }

    /// <summary>Laden (rückgängig zu machen).</summary>
    public IRelayCommand LoadCommand { get; }

    /// <summary>Löschen (nur eigene).</summary>
    public IRelayCommand DeleteCommand { get; }
}

/// <summary>
/// Seite „Klänge“ der Instrument-Editoren (FM-Synth, AF Mono): alle Werks- und eigenen Presets mit Suche und
/// Kategorien. Ein Klick lädt den Klang (rückgängig zu machen); der aktuelle Klang lässt sich als eigenes Preset
/// speichern, beim FM-Synth lassen sich DX7-Bänke importieren.
/// </summary>
public sealed class SoundPresetBrowserViewModel : ObservableObject
{
    private const string AllKey = "all";
    private const string OwnKey = "own";
    private const string OwnPrefix = "own:";
    private const string FactoryPrefix = "factory:";

    private readonly ISoundPresetHost _editor;
    private readonly UserPresetLibrary? _library;
    private readonly IFileDialogService? _fileDialogs;
    private readonly IDialogService? _dialogs;
    private readonly Action<string>? _reportStatus;
    private IReadOnlyList<FmPresetCategoryViewModel> _categories = [];
    private IReadOnlyList<FmPresetItemViewModel> _allItems = [];
    private FmPresetCategoryViewModel? _selectedCategory;
    private string _searchText = string.Empty;
    private string _saveName;
    private string _saveCategory;
    private string _saveNotes;
    private string _syncedNotes;
    private string _statusText = string.Empty;
    private FmPresetItemViewModel? _selectedItem;
    private bool _isSyncingSelection;

    internal SoundPresetBrowserViewModel(ISoundPresetHost editor, UserPresetLibrary? library, IDialogService? dialogs, Action<string>? reportStatus, IFileDialogService? fileDialogs = null)
    {
        _editor = editor;
        _library = library;
        _dialogs = dialogs;
        _reportStatus = reportStatus;
        _fileDialogs = fileDialogs;
        _saveName = editor.SoundName;
        _saveCategory = editor.Localization["FmPresets_DefaultCategory"];
        _saveNotes = editor.Notes;
        _syncedNotes = editor.Notes;
        SaveCommand = new RelayCommand(Save, () => HasLibrary && !string.IsNullOrWhiteSpace(_saveName));
        ImportBankCommand = new RelayCommand(ImportBank, () => CanImportBank);
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
        if (library is not null)
        {
            library.Changed += (_, _) => Rebuild();
        }

        Rebuild();
    }

    /// <summary>Eigene Presets sind möglich (Bibliothek vorhanden).</summary>
    public bool HasLibrary => _library is not null;

    /// <summary>DX7-Bänke lassen sich importieren (nur beim FM-Synth).</summary>
    public bool CanImportBank => _library is FmPresetLibrary && _fileDialogs is not null;

    /// <summary>Super-Tipp der Kategorien (beim FM-Synth mit den DX7-ROM-Bänken).</summary>
    public string CategoriesHelpKey => _editor.Kind == InstrumentKind.FmSynth ? "Help_FmPresetCategories" : "Help_PresetCategories";

    /// <summary>Kategorien: Alle, Eigene (mit Unterkategorien), AF.MIXER-Kategorien, ROM-Bänke.</summary>
    public IReadOnlyList<FmPresetCategoryViewModel> Categories => _categories;

    /// <summary>Gewählte Kategorie.</summary>
    public FmPresetCategoryViewModel? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
            {
                RaiseItemsChanged();
            }
        }
    }

    /// <summary>Suchtext (sucht in allen Kategorien, wenn „Alle“ gewählt ist, sonst in der gewählten).</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(HasSearchText));
                RaiseItemsChanged();
            }
        }
    }

    /// <summary>Im Suchfeld steht etwas (Platzhalter ausblenden).</summary>
    public bool HasSearchText => _searchText.Length > 0;

    /// <summary>Suche leeren.</summary>
    public IRelayCommand ClearSearchCommand { get; }

    /// <summary>Gefilterte Presets.</summary>
    public IReadOnlyList<FmPresetItemViewModel> Items => [.. _allItems.Where(MatchesCategory).Where(MatchesSearch)];

    /// <summary>Alle Presets (eigene zuerst, dann die Werks-Presets) – auch für die Morph-Ecken.</summary>
    internal IReadOnlyList<FmPresetItemViewModel> AllItems => _allItems;

    /// <summary>Kennung der Kategorie „Alle“.</summary>
    internal static string AllCategoryKey => AllKey;

    /// <summary>Wird nach jedem Neuaufbau der Liste ausgelöst (eigene Presets gespeichert oder gelöscht).</summary>
    internal event EventHandler? ItemsRebuilt;

    /// <summary>Kategorie, zu der ein Preset gehört („factory:AF Poly · Juno-60“, „own:Bässe“, „own“).</summary>
    internal static string CategoryKeyOf(FmPresetItemViewModel item)
        => item.IsOwn ? (item.Category.Length > 0 ? OwnPrefix + item.Category : OwnKey) : FactoryPrefix + item.Category;

    /// <summary>Passt ein Preset zu Kategorie und Suchtext (dieselben Regeln wie die Liste)?</summary>
    internal static bool Matches(FmPresetItemViewModel item, string categoryKey, string searchText)
    {
        bool category = categoryKey == AllKey
            || (categoryKey == OwnKey && item.IsOwn)
            || (categoryKey.StartsWith(OwnPrefix, StringComparison.Ordinal) && item.IsOwn && item.Category == categoryKey[OwnPrefix.Length..])
            || (categoryKey.StartsWith(FactoryPrefix, StringComparison.Ordinal) && !item.IsOwn && item.Category == categoryKey[FactoryPrefix.Length..]);
        string search = searchText.Trim();
        return category && (search.Length == 0
            || item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || item.Category.Contains(search, StringComparison.CurrentCultureIgnoreCase));
    }

    /// <summary>Das gespielte Preset in der Liste; null, wenn es keins ist (eigene Klangdaten).</summary>
    internal FmPresetItemViewModel? CurrentItem => _allItems.FirstOrDefault(item => item.IsCurrent);

    /// <summary>Klang eines Presets, wie ihn das Laden in die Spur setzen würde.</summary>
    internal TrackSoundState StateOf(FmPresetItemViewModel item)
        => item.IsOwn && _library?.Find(item.Identifier) is UserPreset preset
            ? new TrackSoundState(_editor.Kind, preset.Identifier, preset.Data, string.Empty, 0)
            : new TrackSoundState(_editor.Kind, item.Identifier, string.Empty, string.Empty, 0);

    /// <summary>
    /// Gewähltes Preset in der Liste: Wählen (Klick, Pfeiltasten) lädt den Klang. Zeigt sonst das gespielte Preset.
    /// </summary>
    public FmPresetItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (SetProperty(ref _selectedItem, value) && value is not null && !_isSyncingSelection && !value.IsCurrent)
            {
                Load(value);
            }
        }
    }

    /// <summary>„24 Klänge“.</summary>
    public string CountText => string.Format(_editor.Culture, _editor.Localization["FmPresets_Count"], Items.Count);

    /// <summary>Keine Treffer.</summary>
    public bool HasNoItems => Items.Count == 0;

    /// <summary>Name für „Als eigenes Preset speichern“.</summary>
    public string SaveName
    {
        get => _saveName;
        set
        {
            if (SetProperty(ref _saveName, value ?? string.Empty))
            {
                SaveCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Kategorie für „Als eigenes Preset speichern“.</summary>
    public string SaveCategory
    {
        get => _saveCategory;
        set => SetProperty(ref _saveCategory, value ?? string.Empty);
    }

    /// <summary>Das Instrument speichert Notizen mit dem Klang (Feld beim Speichern zeigen).</summary>
    public bool HasNotes => _editor.HasNotes;

    /// <summary>Notizen für „Als eigenes Preset speichern“ (vorbelegt mit denen des aktuellen Klangs).</summary>
    public string SaveNotes
    {
        get => _saveNotes;
        set => SetProperty(ref _saveNotes, value ?? string.Empty);
    }

    /// <summary>Vorhandene eigene Kategorien zur Auswahl.</summary>
    public IReadOnlyList<MenuEntryViewModel> SaveCategoryMenu => [.. OwnCategories().DefaultIfEmpty(_editor.Localization["FmPresets_DefaultCategory"])
        .Select(category => MenuEntryViewModel.Item(category, new RelayCommand(() => SaveCategory = category), category == _saveCategory))];

    /// <summary>Als eigenes Preset speichern.</summary>
    public IRelayCommand SaveCommand { get; }

    /// <summary>DX7-Bank (.syx) als eigene Presets übernehmen.</summary>
    public IRelayCommand ImportBankCommand { get; }

    /// <summary>Ergebnis der letzten Aktion.</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>Ordner der eigenen Presets (Anzeige).</summary>
    public string FolderText => _library?.FolderPath ?? string.Empty;

    internal void Refresh()
    {
        string currentIdentifier = _editor.CurrentPresetIdentifier;
        foreach (FmPresetItemViewModel item in _allItems)
        {
            item.IsCurrent = item.Identifier == currentIdentifier;
        }

        SyncSelection();

        if (!string.Equals(_saveName, _editor.SoundName, StringComparison.Ordinal) && _editor.SoundName.Length > 0)
        {
            SaveName = _editor.SoundName;
        }

        // Anderer Klang geladen: seine Notizen vorbelegen (eigene Eingaben bleiben, solange der Klang derselbe ist).
        if (!string.Equals(_syncedNotes, _editor.Notes, StringComparison.Ordinal))
        {
            _syncedNotes = _editor.Notes;
            SaveNotes = _editor.Notes;
        }
    }

    private void Rebuild()
    {
        ILocalizationService localization = _editor.Localization;
        CultureInfo culture = _editor.Culture;
        List<FmPresetItemViewModel> items = [];
        IReadOnlyList<UserPreset> own = _library?.Presets ?? [];
        foreach (UserPreset preset in own)
        {
            items.Add(new FmPresetItemViewModel(preset.Identifier, preset.Name, preset.Category, true, Load, Delete));
        }

        foreach (InstrumentPresetInfo preset in InstrumentCatalog.PresetsFor(_editor.Kind))
        {
            items.Add(new FmPresetItemViewModel(preset.Identifier, preset.Name.ForCulture(culture), preset.Category ?? string.Empty, false, Load, null));
        }

        _allItems = items;
        List<FmPresetCategoryViewModel> categories = [new(AllKey, localization["FmPresets_All"], items.Count, false)];
        if (own.Count > 0)
        {
            categories.Add(new FmPresetCategoryViewModel(OwnKey, localization["FmPresets_Own"], own.Count, false));
            categories.AddRange(OwnCategories().Select(category =>
                new FmPresetCategoryViewModel(OwnPrefix + category, category, own.Count(preset => preset.Category == category), true)));
        }

        categories.AddRange(items.Where(item => !item.IsOwn).GroupBy(item => item.Category)
            .Select(group => new FmPresetCategoryViewModel(FactoryPrefix + group.Key, group.Key, group.Count(), false)));
        string? previousKey = _selectedCategory?.Key;
        _categories = categories;
        _selectedCategory = categories.FirstOrDefault(category => category.Key == previousKey) ?? categories[0];
        OnPropertyChanged(nameof(Categories));
        OnPropertyChanged(nameof(SelectedCategory));
        OnPropertyChanged(nameof(SaveCategoryMenu));
        OnPropertyChanged(nameof(FolderText));
        Refresh();
        RaiseItemsChanged();
        ItemsRebuilt?.Invoke(this, EventArgs.Empty);
    }

    private IEnumerable<string> OwnCategories()
        => (_library?.Presets ?? []).Select(preset => preset.Category).Where(category => category.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase);

    private bool MatchesCategory(FmPresetItemViewModel item) => Matches(item, _selectedCategory?.Key ?? AllKey, string.Empty);

    private bool MatchesSearch(FmPresetItemViewModel item) => Matches(item, AllKey, _searchText);

    private void RaiseItemsChanged()
    {
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(HasNoItems));
        SyncSelection();
    }

    // Auswahl zeigt das gespielte Preset, ohne es neu zu laden.
    private void SyncSelection()
    {
        _isSyncingSelection = true;
        try
        {
            SelectedItem = _allItems.FirstOrDefault(item => item.IsCurrent);
        }
        finally
        {
            _isSyncingSelection = false;
        }
    }

    private void Load(FmPresetItemViewModel item)
    {
        if (item.IsOwn)
        {
            if (_library?.Find(item.Identifier) is UserPreset preset)
            {
                _editor.LoadSound(new TrackSoundState(_editor.Kind, preset.Identifier, preset.Data, string.Empty, 0), "Edit_LoadSound");
            }

            return;
        }

        _editor.LoadSound(new TrackSoundState(_editor.Kind, item.Identifier, string.Empty, string.Empty, 0), "Edit_ChangeSound");
    }

    private void Save()
    {
        if (_library is null)
        {
            return;
        }

        string name = _saveName.Trim();
        ILocalizationService localization = _editor.Localization;
        if (_library.Exists(name)
            && _dialogs?.Confirm(localization["FmPresets_OverwriteTitle"], string.Format(_editor.Culture, localization["FmPresets_OverwriteMessage"], name)) == false)
        {
            return;
        }

        try
        {
            UserPreset saved = _library.SaveData(name, _saveCategory, _editor.HasNotes ? _editor.EncodeSoundForSaving(name, _saveNotes) : _editor.EncodeSoundForSaving(name));
            _editor.UseUserPreset(saved);
            Report(string.Format(_editor.Culture, localization["FmPresets_Saved"], saved.Name));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Report(localization["FmPresets_SaveFailed"] + " " + exception.Message);
        }
    }

    private void Delete(FmPresetItemViewModel item)
    {
        if (_library?.Find(item.Identifier) is not UserPreset preset)
        {
            return;
        }

        ILocalizationService localization = _editor.Localization;
        if (_dialogs?.Confirm(localization["FmPresets_DeleteTitle"], string.Format(_editor.Culture, localization["FmPresets_DeleteMessage"], preset.Name)) != true)
        {
            return;
        }

        try
        {
            _library.Delete(preset);
            Report(string.Format(_editor.Culture, localization["FmPresets_Deleted"], preset.Name));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Report(localization["FmPresets_SaveFailed"] + " " + exception.Message);
        }
    }

    private void ImportBank()
    {
        if (_library is not FmPresetLibrary fmLibrary || _fileDialogs?.ShowOpenSoundFileDialog(SoundFileKind.Dx7Sysex) is not string path)
        {
            return;
        }

        ILocalizationService localization = _editor.Localization;
        try
        {
            FmBankImportResult result = fmLibrary.ImportDx7Bank(path);
            string category = Path.GetFileNameWithoutExtension(path);
            SelectedCategory = _categories.FirstOrDefault(entry => entry.Key == OwnPrefix + category) ?? _selectedCategory;
            Report(string.Format(_editor.Culture, localization["FmPresets_Imported"], result.ImportedCount, result.SkippedCount)
                + (result.HasChecksumErrors ? " " + localization["Sound_ChecksumWarning"] : string.Empty));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Report(localization["FmPresets_ImportFailed"] + " " + exception.Message);
        }
    }

    private void Report(string text)
    {
        StatusText = text;
        _reportStatus?.Invoke(text);
    }
}
