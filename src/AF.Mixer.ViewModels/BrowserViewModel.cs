using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Reiter des Browsers. Plugins (Etappe 9) folgen.</summary>
public enum BrowserTab
{
    /// <summary>Mitgelieferte Klänge.</summary>
    Sounds,

    /// <summary>Loops (selbst erzeugt und eigene Ordner).</summary>
    Loops,

    /// <summary>Klangdateien auf dem Rechner (SF2, SFZ, SYX, WAV).</summary>
    Files,

    /// <summary>VST3- und CLAP-Plugins.</summary>
    Plugins,
}

/// <summary>Ein Klang im Browser.</summary>
public sealed class SoundItemViewModel : ObservableObject
{
    private readonly BrowserViewModel _browser;
    private bool _isFavorite;
    private bool _isPreviewing;

    internal SoundItemViewModel(BrowserViewModel browser, InstrumentKind kind, InstrumentPresetInfo preset, bool isFavorite)
    {
        _browser = browser;
        Kind = kind;
        Preset = preset;
        _isFavorite = isFavorite;
    }

    /// <summary>Eigener Klang aus der Bibliothek eines Instruments.</summary>
    internal SoundItemViewModel(BrowserViewModel browser, InstrumentKind kind, Instruments.UserPreset userPreset, bool isFavorite)
        : this(browser, kind, new InstrumentPresetInfo(kind, userPreset.Identifier, new AF.Mixer.Dsp.Instruments.LocalizedName(userPreset.Name, userPreset.Name)), isFavorite)
    {
        UserPreset = userPreset;
    }

    /// <summary>Kennung des Eintrags „Mikrofon / Audio“ (leerer Audio-Körper im Spielplatz).</summary>
    public const string MicrophoneIdentifier = "microphone";

    /// <summary>Der Eintrag „Mikrofon / Audio“: nur im Spielplatz, legt einen leeren Audio-Körper an.</summary>
    internal static SoundItemViewModel CreateMicrophone(BrowserViewModel browser, bool isFavorite)
        => new(browser, InstrumentKind.Audio, new InstrumentPresetInfo(InstrumentKind.Audio, MicrophoneIdentifier,
            new AF.Mixer.Dsp.Instruments.LocalizedName("Microphone / audio", "Mikrofon / Audio")), isFavorite);

    /// <summary>True für „Mikrofon / Audio“: kein Klang zum Vorhören, nur im Spielplatz.</summary>
    public bool IsMicrophone => Kind == InstrumentKind.Audio;

    /// <summary>True, wenn sich der Eintrag vorhören lässt (alles außer „Mikrofon / Audio“).</summary>
    public bool CanPreview => !IsMicrophone;

    /// <summary>Der eigene Klang hinter diesem Eintrag (null: Werksklang).</summary>
    public Instruments.UserPreset? UserPreset { get; }

    /// <summary>True für eigene Klänge.</summary>
    public bool IsUserSound => UserPreset is not null;

    /// <summary>Klangdaten eines eigenen Klangs (leer bei Werksklängen).</summary>
    public string InstrumentData => UserPreset?.Data ?? string.Empty;

    /// <summary>Instrument.</summary>
    public InstrumentKind Kind { get; }

    /// <summary>Preset.</summary>
    public InstrumentPresetInfo Preset { get; }

    /// <summary>Kennung für Favoriten („Piano/concert-grand“).</summary>
    public string FavoriteKey => Kind + "/" + Preset.Identifier;

    /// <summary>Name.</summary>
    public string Name => Preset.Name.ForCulture(_browser.Culture);

    /// <summary>Kategorie (Instrument).</summary>
    public string CategoryName => InstrumentCatalog.Info(Kind).Name.ForCulture(_browser.Culture);

    /// <summary>Arten des Klangs über alle Instrumente hinweg (Bass, Lead, Fläche …) – für das Auswahlfeld „Art“.</summary>
    public IReadOnlyList<SoundArt> Arts => _arts ??= SoundArts.Of(Kind, UserPreset is not null ? UserPreset.Category : Preset.Category);

    private IReadOnlyList<SoundArt>? _arts;

    /// <summary>Zeile unter dem Namen: „AF Mono · Bass“ (ohne Art, wenn der Klang zu keiner gehört).</summary>
    public string MetaText => Arts[0] == SoundArt.Other ? CategoryName : CategoryName + " · " + _browser.ArtTitle(Arts[0]);

    /// <summary>Farbe der Kategorie.</summary>
    public string ColorResourceKey => DesignTokenKeys.BrushKeyForToken(InstrumentCatalog.Info(Kind).DefaultColorToken);

    /// <summary>Favorit (Stern).</summary>
    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (SetProperty(ref _isFavorite, value))
            {
                _browser.SetFavorite(this, value);
            }
        }
    }

    /// <summary>True, solange dieser Klang vorgehört wird.</summary>
    public bool IsPreviewing
    {
        get => _isPreviewing;
        internal set => SetProperty(ref _isPreviewing, value);
    }

    /// <summary>Spurdefinition dieses Klangs (für Vorhören und neue Spuren).</summary>
    public TrackDefinition ToTrackDefinition() => new()
    {
        Name = Name,
        InstrumentKind = Kind,
        PresetIdentifier = Preset.Identifier,
        InstrumentData = InstrumentData,
        ColorToken = InstrumentCatalog.Info(Kind).DefaultColorToken,
    };

    internal void RefreshLocalization()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(CategoryName));
        OnPropertyChanged(nameof(MetaText));
    }
}

/// <summary>Kategorie-Chip im Browser („Alle“, „Favoriten“, je Instrument).</summary>
public sealed class SoundCategoryViewModel : ObservableObject
{
    private bool _isSelected;
    private string _title;

    internal SoundCategoryViewModel(string title, InstrumentKind? kind, bool isFavorites, bool isUser = false)
    {
        _title = title;
        Kind = kind;
        IsFavorites = isFavorites;
        IsUser = isUser;
    }

    /// <summary>True für „Eigene“ (gespeicherte Klänge aller Instrumente).</summary>
    public bool IsUser { get; }

    /// <summary>Beschriftung.</summary>
    public string Title
    {
        get => _title;
        internal set => SetProperty(ref _title, value);
    }

    /// <summary>Instrument (null bei „Alle“ und „Favoriten“).</summary>
    public InstrumentKind? Kind { get; }

    /// <summary>Favoriten-Chip.</summary>
    public bool IsFavorites { get; }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>Eintrag im Dateien-Reiter: Ordner oder Klangdatei.</summary>
public sealed class FileEntryViewModel : ObservableObject
{
    private readonly string _displayName;
    private readonly string _metaText;

    internal FileEntryViewModel(string fullPath, bool isFolder, string metaText, bool isParentEntry = false, string? displayName = null)
    {
        FullPath = fullPath;
        IsFolder = isFolder;
        IsParentEntry = isParentEntry;
        _metaText = metaText;
        _displayName = displayName ?? (Path.GetFileName(fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) is { Length: > 0 } name ? name : fullPath);
    }

    /// <summary>Vollständiger Pfad (beim Eintrag „Eine Ebene höher“ das Ziel, leer = Übersicht der Ordner).</summary>
    public string FullPath { get; }

    /// <summary>Anzeigename.</summary>
    public string Name => _displayName;

    /// <summary>Ordner (auch der Eintrag „Eine Ebene höher“).</summary>
    public bool IsFolder { get; }

    /// <summary>Erster Eintrag der Liste: zurück zum übergeordneten Ordner.</summary>
    public bool IsParentEntry { get; }

    /// <summary>Datei, die sich auf eine Spur legen lässt.</summary>
    public bool IsFile => !IsFolder;

    /// <summary>Art der Datei („SF2“, „SYX“ …).</summary>
    public string KindText => IsFolder ? string.Empty : Path.GetExtension(FullPath).TrimStart('.').ToUpperInvariant();

    /// <summary>Zweite Zeile: „Ordner“, Ziel von „Eine Ebene höher“ oder Art und Größe der Datei.</summary>
    public string MetaText => _metaText;
}

/// <summary>
/// Browser (rechte Seite): Klänge mit Suche, Kategorien, Favoriten und Vorhören; Dateien von der Festplatte.
/// Standard zeigt Listen, Experte einen Baum; im Einstieg steht dort der Coach.
/// </summary>
public sealed class BrowserViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private readonly List<SoundItemViewModel> _allSounds = [];
    private BrowserTab _activeTab = BrowserTab.Sounds;
    private string _searchText = string.Empty;
    private BrowserSource _source;
    private readonly ObservableCollection<BrowserFilterOption> _instrumentOptions = [];
    private readonly ObservableCollection<BrowserFilterOption> _artOptions = [];
    private BrowserFilterOption? _selectedInstrument;
    private BrowserFilterOption? _selectedArt;
    private SoundItemViewModel? _selectedSound;
    private SoundItemViewModel? _previewingSound;
    private string _currentFolder = string.Empty;
    private FileEntryViewModel? _selectedFile;

    /// <summary>Erzeugt den Browser.</summary>
    public BrowserViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        PreviewCommand = new RelayCommand<SoundItemViewModel>(TogglePreview);
        StopPreviewCommand = new RelayCommand(StopPreview);
        ApplyToSelectedTrackCommand = new RelayCommand<SoundItemViewModel>(sound => _ = ApplyToTrackAsync(sound, _main.SelectedTrack));
        AddAsNewTrackCommand = new RelayCommand<SoundItemViewModel>(AddAsNewTrack);
        ApplyFileToSelectedTrackCommand = new RelayCommand<FileEntryViewModel>(file => _ = ApplyFileToTrackAsync(file, _main.SelectedTrack));
        AddFileAsNewTrackCommand = new RelayCommand<FileEntryViewModel>(AddFileAsNewTrack);
        OpenFolderCommand = new RelayCommand<FileEntryViewModel>(OpenEntry);
        FolderUpCommand = new RelayCommand(() => CurrentFolder = ParentOf(_currentFolder));
        ShowTabCommand = new RelayCommand<BrowserTab>(tab => ActiveTab = tab);
        SelectCategoryCommand = new RelayCommand<SoundCategoryViewModel>(category => SelectedCategory = category);
        Loops = new LoopBrowserViewModel(main, localizationService);
        BuildSounds();
        _localizationService.CultureChanged += (_, _) => RefreshLocalization();
    }

    /// <summary>Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Aktiver Reiter.</summary>
    public BrowserTab ActiveTab
    {
        get => _activeTab;
        set
        {
            if (SetProperty(ref _activeTab, value))
            {
                OnPropertyChanged(nameof(IsSoundsTab));
                OnPropertyChanged(nameof(IsLoopsTab));
                OnPropertyChanged(nameof(IsFilesTab));
                OnPropertyChanged(nameof(IsPluginsTab));
                if (value != BrowserTab.Loops)
                {
                    Loops.StopPreview();
                }
                else if (Loops.HasUserFolders && Loops.AllLoops.All(loop => loop.UserFile is null))
                {
                    Loops.RescanFolders();
                }
            }
        }
    }

    /// <summary>Reiter „Loops“.</summary>
    public LoopBrowserViewModel Loops { get; }

    /// <summary>
    /// True, solange der Spielplatz zu sehen ist (der Browser des Arrangements ist dann verborgen): Klänge, Loops und
    /// Auswahlfelder zeigen nur, was auf dem Spielplatz funktioniert – Klänge eingebauter Instrumente ohne Dateien und
    /// Plugins, Loops mit Noten.
    /// </summary>
    public bool IsPlaygroundScope
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            Loops.IsPlaygroundScope = value;
            if (_selectedSound is not null && !isInScope(_selectedSound))
            {
                SelectedSound = null;
            }

            RebuildSoundFilterOptions();
            RaiseSoundFilterChanged();
        }
    }

    // Klang im aktuellen Umfang (im Spielplatz nur Instrumente, die auf die Bühne dürfen).
    // „Mikrofon / Audio“ gibt es nur im Spielplatz.
    private bool isInScope(SoundItemViewModel sound) => IsPlaygroundScope ? Playground.PlaygroundViewModel.CanPlaceSound(sound.Kind) : !sound.IsMicrophone;

    /// <summary>Reiter Loops aktiv.</summary>
    public bool IsLoopsTab => _activeTab == BrowserTab.Loops;

    /// <summary>Reiter Klänge aktiv.</summary>
    public bool IsSoundsTab => _activeTab == BrowserTab.Sounds;

    /// <summary>Reiter Dateien aktiv.</summary>
    public bool IsFilesTab => _activeTab == BrowserTab.Files;

    /// <summary>Reiter Plugins aktiv.</summary>
    public bool IsPluginsTab => _activeTab == BrowserTab.Plugins;

    /// <summary>Reiter „Plugins“.</summary>
    public PluginBrowser.PluginBrowserViewModel Plugins => _main.Plugins;

    /// <summary>Suchtext; durchsucht Namen und Kategorien.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                RaiseSoundFilterChanged();
            }
        }
    }

    /// <summary>Kategorien (ältere Einfach-Wahl: „Alle“, „Favoriten“, „Eigene“, je Instrument).</summary>
    public ObservableCollection<SoundCategoryViewModel> Categories { get; } = [];

    /// <summary>
    /// Die Filter als eine Kategorie gelesen bzw. gesetzt: „Alle“, „Favoriten“, „Eigene“ oder ein Instrument. Null,
    /// wenn die Filter mehr sagen, als eine Kategorie kann (z. B. Favoriten eines Instruments oder eine Art).
    /// </summary>
    public SoundCategoryViewModel? SelectedCategory
    {
        get
        {
            InstrumentKind? kind = SelectedInstrumentKind;
            if (SelectedSoundArt is not null || (kind is not null && _source != BrowserSource.All))
            {
                return null;
            }

            return Categories.FirstOrDefault(category => kind is not null ? category.Kind == kind
                : _source == BrowserSource.Favorites ? category.IsFavorites
                : _source == BrowserSource.Own ? category.IsUser
                : category.Kind is null && !category.IsFavorites && !category.IsUser);
        }

        set
        {
            _source = value is null ? BrowserSource.All : value.IsFavorites ? BrowserSource.Favorites : value.IsUser ? BrowserSource.Own : BrowserSource.All;
            _selectedInstrument = _instrumentOptions.FirstOrDefault(option => Equals(option.Key, value?.Kind)) ?? _instrumentOptions.FirstOrDefault();
            _selectedArt = _artOptions.FirstOrDefault();
            RaiseSoundFilterChanged();
        }
    }

    /// <summary>Dreier-Wahl über der Liste: alle Klänge, nur Favoriten oder nur eigene.</summary>
    public BrowserSource Source
    {
        get => _source;
        set
        {
            if (_source != value)
            {
                _source = value;
                RaiseSoundFilterChanged();
            }
        }
    }

    /// <summary>Auswahlfeld „Instrument“: „Alle Instrumente“ und jedes Instrument mit Klängen, je mit Trefferzahl.</summary>
    public IReadOnlyList<BrowserFilterOption> InstrumentOptions => _instrumentOptions;

    /// <summary>Gewähltes Instrument (der erste Eintrag steht für alle).</summary>
    public BrowserFilterOption? SelectedInstrumentOption
    {
        get => _selectedInstrument;
        set
        {
            // Ein Auswahlfeld meldet beim Neuaufbau kurz „nichts gewählt“: Das ändert den Filter nicht.
            if (value is not null && !ReferenceEquals(_selectedInstrument, value))
            {
                _selectedInstrument = value;
                RaiseSoundFilterChanged();
            }
        }
    }

    /// <summary>Auswahlfeld „Art“: „Alle Arten“ und jede Art, die es unter den Klängen gibt, je mit Trefferzahl.</summary>
    public IReadOnlyList<BrowserFilterOption> ArtOptions => _artOptions;

    /// <summary>Gewählte Art (der erste Eintrag steht für alle).</summary>
    public BrowserFilterOption? SelectedArtOption
    {
        get => _selectedArt;
        set
        {
            if (value is not null && !ReferenceEquals(_selectedArt, value))
            {
                _selectedArt = value;
                RaiseSoundFilterChanged();
            }
        }
    }

    /// <summary>True, wenn ein Instrument gewählt ist (das Feld ist dann hervorgehoben).</summary>
    public bool HasInstrumentFilter => SelectedInstrumentKind is not null;

    /// <summary>True, wenn eine Art gewählt ist (das Feld ist dann hervorgehoben).</summary>
    public bool HasArtFilter => SelectedSoundArt is not null;

    /// <summary>True, wenn eines der beiden Auswahlfelder etwas einschränkt: dann erscheint „Filter zurücksetzen“.</summary>
    public bool HasSoundFilter => HasInstrumentFilter || HasArtFilter;

    /// <summary>Setzt die beiden Auswahlfelder auf „Alle“ (Suche und Dreier-Wahl bleiben).</summary>
    public IRelayCommand ResetSoundFiltersCommand => _resetSoundFiltersCommand ??= new RelayCommand(() =>
    {
        _selectedInstrument = _instrumentOptions.FirstOrDefault();
        _selectedArt = _artOptions.FirstOrDefault();
        RaiseSoundFilterChanged();
    });

    private RelayCommand? _resetSoundFiltersCommand;

    /// <summary>Zahl aller Klänge unter den übrigen Filtern (Dreier-Wahl „Alle“).</summary>
    public int AllSoundsCount => CountSounds(BrowserSource.All, SelectedInstrumentKind, SelectedSoundArt);

    /// <summary>Zahl der Favoriten unter den übrigen Filtern.</summary>
    public int FavoriteSoundsCount => CountSounds(BrowserSource.Favorites, SelectedInstrumentKind, SelectedSoundArt);

    /// <summary>Zahl der eigenen Klänge unter den übrigen Filtern.</summary>
    public int OwnSoundsCount => CountSounds(BrowserSource.Own, SelectedInstrumentKind, SelectedSoundArt);

    /// <summary>„36 Klänge“ – Zeile über der Liste.</summary>
    public string SoundResultText => string.Format(Culture, _localizationService["Browser_SoundCount"], FilteredSounds.Count);

    /// <summary>Beschriftung einer Art.</summary>
    public string ArtTitle(SoundArt art) => _localizationService["Browser_Art" + art];

    private InstrumentKind? SelectedInstrumentKind => _selectedInstrument?.Key as InstrumentKind?;

    private SoundArt? SelectedSoundArt => _selectedArt?.Key as SoundArt?;

    private int CountSounds(BrowserSource source, InstrumentKind? kind, SoundArt? art)
        => _allSounds.Count(sound => MatchesFilter(sound, source, kind, art));

    // Auswahlfelder aufbauen bzw. an die vorhandenen Klänge anpassen; die Wahl bleibt (über ihren Schlüssel) erhalten.
    private void RebuildSoundFilterOptions()
    {
        List<(object? Key, string Title)> instruments = [(null, _localizationService["Browser_AllInstruments"]),
            .. InstrumentCatalog.Kinds.Where(info => _allSounds.Any(sound => sound.Kind == info.Kind && isInScope(sound)))
                .Select(info => ((object?)info.Kind, info.Name.ForCulture(Culture)))];
        List<(object? Key, string Title)> arts = [(null, _localizationService["Browser_AllArts"]),
            .. Enum.GetValues<SoundArt>().Where(art => _allSounds.Any(sound => isInScope(sound) && sound.Arts.Contains(art)))
                .Select(art => ((object?)art, ArtTitle(art)))];

        // Fällt der gewählte Eintrag weg, gilt „Alle“ – schon bevor er aus der Liste verschwindet.
        if (_selectedInstrument is { } instrument && !instruments.Any(entry => Equals(entry.Key, instrument.Key)))
        {
            _selectedInstrument = _instrumentOptions[0];
            OnPropertyChanged(nameof(SelectedInstrumentOption));
        }

        if (_selectedArt is { } chosenArt && !arts.Any(entry => Equals(entry.Key, chosenArt.Key)))
        {
            _selectedArt = _artOptions[0];
            OnPropertyChanged(nameof(SelectedArtOption));
        }

        BrowserFilterOption.Synchronize(_instrumentOptions, instruments);
        BrowserFilterOption.Synchronize(_artOptions, arts);
        _selectedInstrument ??= _instrumentOptions[0];
        _selectedArt ??= _artOptions[0];
    }

    // Nach jeder Änderung an Filtern, Suche, Favoriten oder der Liste der Klänge: Trefferzahlen und Liste erneuern.
    private void RaiseSoundFilterChanged(bool listChanged = true)
    {
        InstrumentKind? kind = SelectedInstrumentKind;
        SoundArt? art = SelectedSoundArt;
        foreach (BrowserFilterOption option in _instrumentOptions)
        {
            option.Count = CountSounds(_source, option.Key as InstrumentKind?, art);
        }

        foreach (BrowserFilterOption option in _artOptions)
        {
            option.Count = CountSounds(_source, kind, option.Key as SoundArt?);
        }

        SoundCategoryViewModel? selected = SelectedCategory;
        foreach (SoundCategoryViewModel category in Categories)
        {
            category.IsSelected = ReferenceEquals(category, selected);
        }

        OnPropertyChanged(nameof(Source));
        OnPropertyChanged(nameof(SelectedInstrumentOption));
        OnPropertyChanged(nameof(SelectedArtOption));
        OnPropertyChanged(nameof(SelectedCategory));
        OnPropertyChanged(nameof(HasInstrumentFilter));
        OnPropertyChanged(nameof(HasArtFilter));
        OnPropertyChanged(nameof(HasSoundFilter));
        OnPropertyChanged(nameof(AllSoundsCount));
        OnPropertyChanged(nameof(FavoriteSoundsCount));
        OnPropertyChanged(nameof(OwnSoundsCount));
        if (listChanged)
        {
            OnPropertyChanged(nameof(FilteredSounds));
        }

        OnPropertyChanged(nameof(SoundResultText));
    }

    /// <summary>Gefilterte Klänge (Liste).</summary>
    public IReadOnlyList<SoundItemViewModel> FilteredSounds => [.. _allSounds.Where(MatchesFilter)];


    /// <summary>Vorgeschlagene Klänge für den Coach (Einstieg): je Instrument der erste Klang, Favoriten zuerst.</summary>
    public IReadOnlyList<SoundItemViewModel> SuggestedSounds => [.. _allSounds.Where(sound => sound.IsFavorite && !sound.IsMicrophone)
        .Concat(_allSounds.Where(sound => !sound.IsMicrophone).GroupBy(sound => sound.Kind).Select(group => group.First()))
        .Distinct()
        .Take(6)];

    /// <summary>Gewählter Klang (Vorschau-Karte).</summary>
    public SoundItemViewModel? SelectedSound
    {
        get => _selectedSound;
        set
        {
            if (SetProperty(ref _selectedSound, value))
            {
                OnPropertyChanged(nameof(HasSelectedSound));
            }
        }
    }

    /// <summary>True, wenn ein Klang gewählt ist.</summary>
    public bool HasSelectedSound => _selectedSound is not null;

    /// <summary>Hört einen Klang vor oder beendet das Vorhören.</summary>
    public IRelayCommand<SoundItemViewModel> PreviewCommand { get; }

    /// <summary>Beendet das Vorhören.</summary>
    public IRelayCommand StopPreviewCommand { get; }

    /// <summary>Legt einen Klang auf die gewählte Spur.</summary>
    public IRelayCommand<SoundItemViewModel> ApplyToSelectedTrackCommand { get; }

    /// <summary>Legt mit einem Klang eine neue Spur an.</summary>
    public IRelayCommand<SoundItemViewModel> AddAsNewTrackCommand { get; }

    /// <summary>Lädt eine Datei in die gewählte Spur.</summary>
    public IRelayCommand<FileEntryViewModel> ApplyFileToSelectedTrackCommand { get; }

    /// <summary>Legt mit einer Datei eine neue Spur an.</summary>
    public IRelayCommand<FileEntryViewModel> AddFileAsNewTrackCommand { get; }

    /// <summary>Öffnet einen Ordner (Liste).</summary>
    public IRelayCommand<FileEntryViewModel> OpenFolderCommand { get; }

    /// <summary>Eine Ebene höher.</summary>
    public IRelayCommand FolderUpCommand { get; }

    /// <summary>Wechselt den Reiter (Parameter: <see cref="BrowserTab"/>).</summary>
    public IRelayCommand<BrowserTab> ShowTabCommand { get; }

    /// <summary>Wählt eine Kategorie.</summary>
    public IRelayCommand<SoundCategoryViewModel> SelectCategoryCommand { get; }

    /// <summary>Wurzeln des Dateien-Reiters: eigene Ordner aus den Einstellungen, sonst Musik und Dokumente.</summary>
    public IReadOnlyList<string> RootFolders
    {
        get
        {
            List<string> roots = [.. _main.AppSettings.SoundFolders.Where(Directory.Exists)];
            if (roots.Count == 0)
            {
                foreach (Environment.SpecialFolder specialFolder in new[] { Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyDocuments })
                {
                    string folderPath = Environment.GetFolderPath(specialFolder);
                    if (folderPath.Length > 0 && Directory.Exists(folderPath))
                    {
                        roots.Add(folderPath);
                    }
                }
            }

            return roots;
        }
    }

    /// <summary>Aktueller Ordner der Liste (leer = Wurzeln).</summary>
    public string CurrentFolder
    {
        get => _currentFolder;
        set
        {
            if (SetProperty(ref _currentFolder, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(FileEntries));
                OnPropertyChanged(nameof(CanGoUp));
                OnPropertyChanged(nameof(CurrentFolderTitle));
            }
        }
    }

    /// <summary>True, wenn eine Ebene höher möglich ist.</summary>
    public bool CanGoUp => _currentFolder.Length > 0;

    /// <summary>
    /// Einträge des aktuellen Ordners als Liste: zuerst „Eine Ebene höher“, dann die Unterordner, dann die Klangdateien.
    /// Ohne Ordner die Übersicht der Wurzelordner.
    /// </summary>
    public IReadOnlyList<FileEntryViewModel> FileEntries
    {
        get
        {
            if (_currentFolder.Length == 0)
            {
                return [.. RootFolders.Select(root => new FileEntryViewModel(root, isFolder: true, root))];
            }

            string parent = ParentOf(_currentFolder);
            string parentText = parent.Length == 0 ? _localizationService["Browser_AllFolders"] : Path.GetFileName(parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) is { Length: > 0 } name ? name : parent;
            FileEntryViewModel parentEntry = new(parent, isFolder: true, parentText, isParentEntry: true, displayName: _localizationService["Browser_FolderUp"]);
            return [parentEntry, .. ReadFolder(_currentFolder)];
        }
    }

    /// <summary>Name des aktuellen Ordners für die Kopfzeile (leer = „Alle Ordner“).</summary>
    public string CurrentFolderTitle => _currentFolder.Length == 0
        ? _localizationService["Browser_AllFolders"]
        : Path.GetFileName(_currentFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) is { Length: > 0 } name ? name : _currentFolder;

    /// <summary>Doppelklick auf einen Eintrag: Ordner öffnen, „Eine Ebene höher“ gehen oder die Datei auf die gewählte Spur legen.</summary>
    public void OpenEntry(FileEntryViewModel? entry)
    {
        if (entry is null)
        {
            return;
        }

        if (entry.IsFolder)
        {
            SelectedFile = null;
            CurrentFolder = entry.FullPath;
            return;
        }

        _ = ApplyFileToTrackAsync(entry, _main.SelectedTrack);
    }

    private string ParentOf(string folder)
    {
        if (folder.Length == 0 || RootFolders.Any(root => string.Equals(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)))
        {
            return string.Empty;
        }

        return Directory.GetParent(folder) is DirectoryInfo parent && IsInsideRoots(parent.FullName) ? parent.FullName : string.Empty;
    }

    /// <summary>Gewählte Datei.</summary>
    public FileEntryViewModel? SelectedFile
    {
        get => _selectedFile;
        set => SetProperty(ref _selectedFile, value);
    }

    /// <summary>Liest einen Ordner: Unterordner und Klangdateien.</summary>
    public IReadOnlyList<FileEntryViewModel> ReadFolder(string folderPath)
    {
        try
        {
            DirectoryInfo directory = new(folderPath);
            IEnumerable<FileEntryViewModel> folders = directory.EnumerateDirectories()
                .Where(subdirectory => (subdirectory.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                .OrderBy(subdirectory => subdirectory.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(subdirectory => new FileEntryViewModel(subdirectory.FullName, isFolder: true, _localizationService["Browser_Folder"]));
            IEnumerable<FileEntryViewModel> files = directory.EnumerateFiles()
                .Where(file => IsListedFile(file.FullName))
                .OrderBy(file => file.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(file => new FileEntryViewModel(file.FullName, isFolder: false, Path.GetExtension(file.Name).TrimStart('.').ToUpperInvariant() + " · " + FormatSize(file.Length)));
            return [.. folders.Concat(files)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return [];
        }
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => bytes.ToString(CultureInfo.CurrentCulture) + " B",
        < 1024 * 1024 => (bytes / 1024.0).ToString("0", CultureInfo.CurrentCulture) + " KB",
        _ => (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.CurrentCulture) + " MB",
    };

    /// <summary>Speichert einen Favoriten.</summary>
    internal void SetFavorite(SoundItemViewModel sound, bool isFavorite)
    {
        if (isFavorite)
        {
            _main.AppSettings.FavoriteSounds.Add(sound.FavoriteKey);
        }
        else
        {
            _main.AppSettings.FavoriteSounds.Remove(sound.FavoriteKey);
        }

        _main.SaveSettings();

        // Die Zahl der Favoriten ändert sich immer; die Liste nur, wenn sie gerade nach Favoriten filtert.
        RaiseSoundFilterChanged(listChanged: _source == BrowserSource.Favorites);
    }

    /// <summary>Legt einen Klang auf eine Spur (Ziehen auf den Spurkopf oder „Auf Spur legen“).</summary>
    public async Task ApplyToTrackAsync(SoundItemViewModel? sound, TrackViewModel? track)
    {
        if (sound is null || track is null)
        {
            return;
        }

        StopPreview();
        if (track.IsAudioTrack)
        {
            // Audiospuren haben keinen Klang: den Klang als neue Instrumentspur anlegen.
            AddAsNewTrack(sound);
            return;
        }

        await track.ApplySoundAsync(new TrackSoundState(sound.Kind, sound.Preset.Identifier, sound.InstrumentData, string.Empty, 0), "Edit_ChangeSound").ConfigureAwait(true);
    }

    /// <summary>Lädt eine Datei in eine Spur.</summary>
    public async Task ApplyFileToTrackAsync(FileEntryViewModel? file, TrackViewModel? track)
    {
        if (file is null || file.IsFolder || track is null)
        {
            return;
        }

        StopPreview();
        if (MainViewModel.IsMidiFile(file.FullPath))
        {
            // MIDI-Datei: einspurig als Clip auf die Instrument-Spur (an der Abspielposition), sonst als ganzes Stück.
            if (!track.IsAudioTrack && Loops.ItemForFile(file.FullPath) is { Generated: { } pattern } midiLoop)
            {
                _main.InsertMidiLoop(track, pattern, midiLoop.Name, startBeat: null);
            }
            else
            {
                _main.ImportMidiFile(file.FullPath);
            }

            return;
        }

        if (track.IsAudioTrack)
        {
            // Audio-Datei auf eine Audiospur: als Clip einfügen (Tempo aus dem Namen oder der Länge).
            _main.SelectTrack(track);
            await _main.InsertAudioFileAsync(file.FullPath).ConfigureAwait(true);
            return;
        }

        if (MainViewModel.SoundFileKindOf(file.FullPath) == SoundFileKind.None)
        {
            // MP3, FLAC und Co. sind keine Klang-Bibliotheken: sie gehören als Clip auf eine Audiospur.
            _main.ShowStatus(_localizationService["Status_LoopNeedsAudioTrack"]);
            return;
        }

        await _main.LoadSoundFileFromPathAsync(track, file.FullPath).ConfigureAwait(true);
    }

    /// <summary>Stufe geändert.</summary>
    public void RefreshLevel() => OnPropertyChanged(nameof(FileEntries));

    /// <summary>So oft erklingt ein Instrument oder Loop beim Anspielen, dann endet es von selbst.</summary>
    public const int PreviewRepetitions = 3;

    /// <summary>Reiht eine Phrase mehrmals aneinander, jeweils ab einem vollen Takt (vier Schläge).</summary>
    public static IReadOnlyList<NoteDefinition> RepeatPhrase(IReadOnlyList<NoteDefinition> phrase, int repetitions)
    {
        ArgumentNullException.ThrowIfNull(phrase);
        const double BarBeats = 4.0;
        if (phrase.Count == 0 || repetitions <= 1)
        {
            return phrase;
        }

        double phraseBeats = Math.Max(1.0, Math.Ceiling(phrase.Max(note => note.StartBeat + note.LengthBeats) / BarBeats)) * BarBeats;
        List<NoteDefinition> repeated = new(phrase.Count * repetitions);
        for (int repetition = 0; repetition < repetitions; repetition++)
        {
            foreach (NoteDefinition note in phrase)
            {
                repeated.Add(new NoteDefinition
                {
                    StartBeat = note.StartBeat + (repetition * phraseBeats),
                    LengthBeats = note.LengthBeats,
                    NoteNumber = note.NoteNumber,
                    Velocity = note.Velocity,
                });
            }
        }

        return repeated;
    }

    /// <summary>
    /// Vorhör-Phrase eines Klangs: Klänge des AF Sampler mit Chops spielen ihre Chops der Reihe nach (sie liegen ab
    /// <see cref="SamplerParameters.ChopBaseNote"/>, ein Motiv in der Tonart träfe keinen); sonst wie
    /// <see cref="CreatePreviewPhrase(InstrumentKind, int, bool)"/>.
    /// </summary>
    public static IReadOnlyList<NoteDefinition> CreatePreviewPhrase(TrackDefinition sound, int keyRootPitchClass, bool isMinor)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return sound.InstrumentKind == InstrumentKind.Sampler && CreateChopPhrase(sound) is { } chops
            ? chops
            : CreatePreviewPhrase(sound.InstrumentKind, keyRootPitchClass, isMinor);
    }

    // Chops nacheinander, zusammen höchstens zwei Takte: so erklingt der Song (bzw. sein Anfang) wie im Original.
    private static List<NoteDefinition>? CreateChopPhrase(TrackDefinition sound)
    {
        const double PhraseBeats = 8.0;
        const double DefaultChopBeats = 0.5;
        SamplerParameters? parameters = SamplerSerializer.TryDecode(sound.InstrumentData);
        double chopBeats = DefaultChopBeats;
        if (parameters is null && string.IsNullOrEmpty(sound.SoundFilePath) && SamplerFactorySounds.FindByIdentifier(sound.PresetIdentifier) is { } factorySound)
        {
            parameters = SamplerFactorySounds.CreateParameters(factorySound);
            chopBeats = factorySound.Song?.ChopBeats is > 0.0 and double songChopBeats ? songChopBeats : DefaultChopBeats;
        }

        if (parameters is not { Mode: SamplerMode.Chops } || parameters.Chops.Count == 0)
        {
            return null;
        }

        int count = Math.Min(parameters.Chops.Count, Math.Max(1, (int)Math.Round(PhraseBeats / chopBeats)));
        List<NoteDefinition> notes = [];
        for (int index = 0; index < count; index++)
        {
            notes.Add(new NoteDefinition { StartBeat = index * chopBeats, LengthBeats = chopBeats * 0.98, NoteNumber = parameters.ChopBaseNote + index, Velocity = 0.8 });
        }

        return notes;
    }

    /// <summary>Vorhör-Phrase: Schlagzeug-Takt für Drums, sonst ein kurzes Motiv in der Tonart des Projekts.</summary>
    public static IReadOnlyList<NoteDefinition> CreatePreviewPhrase(InstrumentKind kind, int keyRootPitchClass, bool isMinor)
    {
        if (kind.IsDrumKit())
        {
            List<NoteDefinition> drumNotes = [];
            for (int eighthIndex = 0; eighthIndex < 8; eighthIndex++)
            {
                double startBeat = eighthIndex * 0.5;
                drumNotes.Add(new NoteDefinition { StartBeat = startBeat, LengthBeats = 0.25, NoteNumber = 42, Velocity = 0.6 });
                if (eighthIndex % 4 == 0)
                {
                    drumNotes.Add(new NoteDefinition { StartBeat = startBeat, LengthBeats = 0.25, NoteNumber = 36, Velocity = 0.9 });
                }

                if (eighthIndex % 4 == 2)
                {
                    drumNotes.Add(new NoteDefinition { StartBeat = startBeat, LengthBeats = 0.25, NoteNumber = 38, Velocity = 0.85 });
                }
            }

            return drumNotes;
        }

        int rootNote = 48 + keyRootPitchClass;
        int third = isMinor ? 3 : 4;
        return
        [
            new NoteDefinition { StartBeat = 0.0, LengthBeats = 1.75, NoteNumber = rootNote, Velocity = 0.75 },
            new NoteDefinition { StartBeat = 0.0, LengthBeats = 1.75, NoteNumber = rootNote + third, Velocity = 0.7 },
            new NoteDefinition { StartBeat = 0.0, LengthBeats = 1.75, NoteNumber = rootNote + 7, Velocity = 0.7 },
            new NoteDefinition { StartBeat = 2.0, LengthBeats = 0.5, NoteNumber = rootNote + 12, Velocity = 0.8 },
            new NoteDefinition { StartBeat = 2.5, LengthBeats = 0.5, NoteNumber = rootNote + 7, Velocity = 0.7 },
            new NoteDefinition { StartBeat = 3.0, LengthBeats = 1.0, NoteNumber = rootNote + third + 12, Velocity = 0.75 },
        ];
    }

    private bool MatchesFilter(SoundItemViewModel sound) => MatchesFilter(sound, _source, SelectedInstrumentKind, SelectedSoundArt);

    private bool MatchesFilter(SoundItemViewModel sound, BrowserSource source, InstrumentKind? kind, SoundArt? art)
    {
        if (!isInScope(sound))
        {
            return false;
        }

        if ((source == BrowserSource.Favorites && !sound.IsFavorite) || (source == BrowserSource.Own && !sound.IsUserSound))
        {
            return false;
        }

        if ((kind is InstrumentKind wantedKind && sound.Kind != wantedKind) || (art is SoundArt wantedArt && !sound.Arts.Contains(wantedArt)))
        {
            return false;
        }

        return _searchText.Length == 0
            || sound.Name.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase)
            || sound.MetaText.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase);
    }

    private void TogglePreview(SoundItemViewModel? sound)
    {
        if (sound is null || sound.IsMicrophone)
        {
            return;
        }

        if (ReferenceEquals(_previewingSound, sound))
        {
            StopPreview();
            return;
        }

        StopPreview();
        SelectedSound = sound;
        if (_main.PlaybackEngineForPreview is not PlaybackEngine playbackEngine)
        {
            return;
        }

        TrackDefinition definition = sound.ToTrackDefinition();
        playbackEngine.StartPreview(definition, RepeatPhrase(CreatePreviewPhrase(definition, _main.Project.KeyRootPitchClass, _main.Project.KeyIsMinor), PreviewRepetitions));
        _previewingSound = sound;
        sound.IsPreviewing = true;
    }

    private void StopPreview()
    {
        _main.PlaybackEngineForPreview?.StopPreview();
        if (_previewingSound is not null)
        {
            _previewingSound.IsPreviewing = false;
            _previewingSound = null;
        }
    }

    /// <summary>Beendet die Vorhör-Anzeige, wenn die Phrase verklungen ist (pro Bild).</summary>
    public void RefreshFromEngine()
    {
        Loops.RefreshFromEngine();
        if (_previewingSound is not null && _main.PlaybackEngineForPreview?.Preview.IsActive != true)
        {
            _previewingSound.IsPreviewing = false;
            _previewingSound = null;
        }
    }

    private void AddAsNewTrack(SoundItemViewModel? sound)
    {
        if (sound is not null)
        {
            StopPreview();
            if (sound.IsUserSound)
            {
                // Eigener Klang: Spur des Instruments anlegen und den Klang darauf setzen.
                _main.AddTrack(sound.Kind, presetIdentifier: null, soundFilePath: null);
                if (_main.SelectedTrack is { IsAudioTrack: false } created && created.InstrumentKind == sound.Kind)
                {
                    _ = created.ApplySoundAsync(new TrackSoundState(sound.Kind, sound.Preset.Identifier, sound.InstrumentData, string.Empty, 0), "Edit_ChangeSound");
                }

                return;
            }

            _main.AddTrack(sound.Kind, sound.Preset.Identifier, soundFilePath: null);
        }
    }

    private void AddFileAsNewTrack(FileEntryViewModel? file)
    {
        if (file is null || file.IsFolder)
        {
            return;
        }

        StopPreview();
        if (MainViewModel.IsMidiFile(file.FullPath))
        {
            _main.ImportMidiFile(file.FullPath);
            return;
        }

        if (MainViewModel.SoundFileKindOf(file.FullPath) == SoundFileKind.None)
        {
            // Audiodatei, die keine Klang-Bibliothek ist: neue Audiospur mit der Datei als Clip.
            if (Loops.ItemForFile(file.FullPath) is { } audioLoop)
            {
                Loops.AddAsNewTrackCommand.Execute(audioLoop);
            }

            return;
        }

        _main.AddTrack(MainViewModel.InstrumentKindForSoundFile(file.FullPath), presetIdentifier: null, file.FullPath);
    }

    // ===== Ablegen aus dem Arrangement (Clip, Spur) =====

    private string _dropHintText = string.Empty;

    /// <summary>Hinweis, was ein Ablegen im Browser jetzt bewirkt („Als Loop speichern: …“); leer: nichts schwebt über dem Browser.</summary>
    public string DropHintText
    {
        get => _dropHintText;
        private set
        {
            if (SetProperty(ref _dropHintText, value))
            {
                OnPropertyChanged(nameof(HasDropHint));
            }
        }
    }

    /// <summary>True, während etwas über dem Browser schwebt, das hier abgelegt werden kann.</summary>
    public bool HasDropHint => _dropHintText.Length > 0;

    /// <summary>Nimmt den Ablege-Hinweis weg.</summary>
    public void ClearDropHint() => DropHintText = string.Empty;

    /// <summary>
    /// Ein Clip schwebt über dem Browser: Im Loops-Reiter würde er als eigener Loop gespeichert, im Datei-Reiter in den
    /// Ordner unter der Maus (sonst den geöffneten) exportiert. Zeigt den passenden Hinweis.
    /// </summary>
    /// <returns>True, wenn hier abgelegt werden kann.</returns>
    public bool UpdateClipDropHover(ClipViewModel clip, FileEntryViewModel? entryUnderMouse)
    {
        ArgumentNullException.ThrowIfNull(clip);
        string name = clip.Name.Trim().Length > 0 ? clip.Name.Trim() : clip.Track.Name;
        if (_activeTab == BrowserTab.Loops)
        {
            DropHintText = string.Format(Culture, _localizationService["Browser_DropClipAsLoop"], name);
            return true;
        }

        if (_activeTab == BrowserTab.Files && ClipExportFolder(entryUnderMouse) is { } folder)
        {
            DropHintText = string.Format(Culture, _localizationService[clip.IsAudio ? "Browser_DropClipAsWave" : "Browser_DropClipAsMidi"], name, FolderLabel(folder));
            return true;
        }

        ClearDropHint();
        return false;
    }

    /// <summary>Legt den Clip im Browser ab: als Loop speichern (Loops-Reiter) bzw. als Datei exportieren (Datei-Reiter).</summary>
    /// <returns>Pfad der geschriebenen Datei oder null.</returns>
    public async Task<string?> DropClipAsync(ClipViewModel clip, FileEntryViewModel? entryUnderMouse)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ClearDropHint();
        if (_activeTab == BrowserTab.Loops)
        {
            return await _main.SaveClipAsLoopAsync(clip, askForName: false).ConfigureAwait(true);
        }

        if (_activeTab == BrowserTab.Files && ClipExportFolder(entryUnderMouse) is { } folder)
        {
            return await _main.ExportClipToFolderAsync(clip, folder).ConfigureAwait(true);
        }

        return null;
    }

    // Zielordner im Datei-Reiter: der Ordner unter der Maus, sonst der geöffnete (in der Übersicht der Startordner: keiner).
    private string? ClipExportFolder(FileEntryViewModel? entryUnderMouse)
        => entryUnderMouse is { IsFolder: true, IsParentEntry: false } ? entryUnderMouse.FullPath
            : _currentFolder.Length > 0 ? _currentFolder
            : null;

    private static string FolderLabel(string folder)
    {
        string name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return name.Length > 0 ? name : folder;
    }

    /// <summary>True für Dateien, die der Datei-Reiter zeigt: Klangdateien, Audiodateien und MIDI-Dateien.</summary>
    public static bool IsListedFile(string filePath)
        => MainViewModel.SoundFileKindOf(filePath) != SoundFileKind.None || AF.Mixer.ViewModels.Loops.LoopLibrary.IsAudioFile(filePath) || MainViewModel.IsMidiFile(filePath);

    private bool IsInsideRoots(string folderPath)
        => RootFolders.Any(root => folderPath.StartsWith(root, StringComparison.OrdinalIgnoreCase));

    private void BuildSounds()
    {
        HashSet<string> favorites = _main.AppSettings.FavoriteSounds;

        // Ganz oben: „Mikrofon / Audio“ (nur im Spielplatz sichtbar).
        _allSounds.Add(SoundItemViewModel.CreateMicrophone(this, favorites.Contains(InstrumentKind.Audio + "/" + SoundItemViewModel.MicrophoneIdentifier)));
        foreach (InstrumentKindInfo kindInfo in InstrumentCatalog.Kinds)
        {
            foreach (InstrumentPresetInfo preset in InstrumentCatalog.PresetsFor(kindInfo.Kind))
            {
                _allSounds.Add(new SoundItemViewModel(this, kindInfo.Kind, preset, favorites.Contains(kindInfo.Kind + "/" + preset.Identifier)));
            }
        }

        Categories.Add(new SoundCategoryViewModel(_localizationService["Browser_All"], null, isFavorites: false));
        Categories.Add(new SoundCategoryViewModel(_localizationService["Browser_Favorites"], null, isFavorites: true));
        Categories.Add(new SoundCategoryViewModel(_localizationService["Browser_OwnSounds"], null, isFavorites: false, isUser: true));
        foreach (InstrumentKindInfo kindInfo in InstrumentCatalog.Kinds.Where(kindInfo => InstrumentCatalog.PresetsFor(kindInfo.Kind).Count > 0))
        {
            Categories.Add(new SoundCategoryViewModel(kindInfo.Name.ForCulture(Culture), kindInfo.Kind, isFavorites: false));
        }

        RebuildSoundFilterOptions();
        SelectedCategory = Categories[0];
        foreach (Instruments.UserPresetLibrary library in _main.PresetLibraries)
        {
            library.Changed += (_, _) => RebuildUserSounds();
        }

        RebuildUserSounds();
    }

    // Eigene Klänge aller Instrumente (aus den Preset-Ordnern): bei jeder Änderung einer Bibliothek neu gelesen.
    /// <summary>
    /// Nimmt die Klänge geladener Bibliotheken (VCSL) neu in die Liste auf – nach dem Laden oder Entfernen eines Pakets.
    /// </summary>
    public void RefreshLibrarySounds()
    {
        HashSet<string> favorites = _main.AppSettings.FavoriteSounds;
        _allSounds.RemoveAll(sound => !sound.IsUserSound && !sound.IsMicrophone && sound.Preset.Identifier.StartsWith(LibrarySoundPrefix, StringComparison.Ordinal));
        foreach (InstrumentKind kind in (InstrumentKind[])[InstrumentKind.Sampler, InstrumentKind.Pads])
        {
            foreach (InstrumentPresetInfo preset in InstrumentCatalog.PresetsFor(kind).Where(preset => preset.Identifier.StartsWith(LibrarySoundPrefix, StringComparison.Ordinal)))
            {
                _allSounds.Add(new SoundItemViewModel(this, kind, preset, favorites.Contains(kind + "/" + preset.Identifier)));
            }
        }

        RebuildSoundFilterOptions();
        RaiseSoundFilterChanged();
    }

    // Kennungen der Klänge aus heruntergeladenen Bibliotheken.
    private const string LibrarySoundPrefix = "vcsl.";

    private void RebuildUserSounds()
    {
        HashSet<string> favorites = _main.AppSettings.FavoriteSounds;
        _allSounds.RemoveAll(sound => sound.IsUserSound);
        foreach (Instruments.UserPresetLibrary library in _main.PresetLibraries)
        {
            try
            {
                foreach (Instruments.UserPreset preset in library.Presets)
                {
                    _allSounds.Add(new SoundItemViewModel(this, library.Instrument, preset, favorites.Contains(library.Instrument + "/" + preset.Identifier)));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ordner nicht lesbar: diese Bibliothek fehlt in der Liste.
            }
        }

        RebuildSoundFilterOptions();
        RaiseSoundFilterChanged();
    }

    /// <summary>
    /// Ein Effekt aus der Geräte-Kette schwebt über dem Browser: Im Reiter „Plugins“ würde er gespeichert – allein oder
    /// (<paramref name="wholeChain"/>, Umschalt gedrückt) mit der ganzen Kette seiner Spur. Zeigt den passenden Hinweis.
    /// </summary>
    /// <returns>True, wenn hier abgelegt werden kann.</returns>
    public bool UpdateEffectDropHover(Devices.EffectViewModel effect, bool wholeChain)
    {
        ArgumentNullException.ThrowIfNull(effect);
        if (_activeTab != BrowserTab.Plugins)
        {
            ClearDropHint();
            return false;
        }

        DropHintText = wholeChain
            ? string.Format(Culture, _localizationService["Browser_DropChain"], effect.Target.Name, effect.Target.ChainDefinitions.Count)
            : string.Format(Culture, _localizationService["Browser_DropEffect"], effect.Name);
        return true;
    }

    /// <summary>Kette des in der Geräte-Kette gewählten Kanals unter „Eigene Ketten“ speichern (Knopf „Speichern“).</summary>
    public IRelayCommand SaveSelectedChainCommand => _saveSelectedChainCommand ??= new RelayCommand(() => SaveChain(_main.Devices?.SelectedTarget));

    private RelayCommand? _saveSelectedChainCommand;

    /// <summary>
    /// Speichert alle Effekte eines Kanals als Kette unter „Eigene Ketten“ und zeigt sie dort: Der Browser wird sichtbar,
    /// wechselt auf „Plugins“ › „Eigene Ketten“ und wählt den neuen Eintrag. Ohne Effekte sagt die Statuszeile, warum
    /// nichts gespeichert wurde. Die Kette des Kanals bleibt, wie sie ist.
    /// </summary>
    /// <returns>Die gespeicherte Kette oder null.</returns>
    public Devices.EffectChainPreset? SaveChain(Devices.DeviceTargetViewModel? target)
    {
        if (target is null || target.ChainDefinitions.Count == 0)
        {
            _main.ShowStatus(_localizationService["Chains_NothingToSave"]);
            return null;
        }

        try
        {
            Devices.EffectChainPreset saved = _main.EffectChains.Save(string.Format(Culture, _localizationService["Chains_DefaultName"], target.Name), target.ChainDefinitions);
            _main.IsBrowserVisible = true;
            ActiveTab = BrowserTab.Plugins;
            Plugins.Filter = PluginBrowser.PluginFilter.Chains;
            Plugins.SelectedChain = Plugins.Chains.FirstOrDefault(item => item.Preset.FilePath == saved.FilePath);
            _main.ShowStatus(string.Format(Culture, _localizationService["Chains_Saved"], saved.Name));
            return saved;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _main.ShowStatus(string.Format(Culture, _localizationService["Chains_SaveFailed"], exception.Message));
            return null;
        }
    }

    /// <summary>
    /// Speichert den Effekt (oder die ganze Kette seiner Spur) unter „Eigene Ketten“. Die Kette der Spur bleibt, wie sie ist.
    /// </summary>
    /// <returns>Die gespeicherte Kette oder null.</returns>
    public Devices.EffectChainPreset? DropEffect(Devices.EffectViewModel effect, bool wholeChain)
    {
        ArgumentNullException.ThrowIfNull(effect);
        ClearDropHint();
        if (_activeTab != BrowserTab.Plugins)
        {
            return null;
        }

        try
        {
            Devices.EffectChainPreset saved = wholeChain
                ? _main.EffectChains.Save(string.Format(Culture, _localizationService["Chains_DefaultName"], effect.Target.Name), effect.Target.ChainDefinitions)
                : _main.EffectChains.Save(effect.Name, [effect.Definition]);
            Plugins.Filter = PluginBrowser.PluginFilter.Chains;
            Plugins.SelectedChain = Plugins.Chains.FirstOrDefault(item => item.Preset.FilePath == saved.FilePath);
            _main.ShowStatus(string.Format(Culture, _localizationService["Chains_Saved"], saved.Name));
            return saved;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _main.ShowStatus(string.Format(Culture, _localizationService["Chains_SaveFailed"], exception.Message));
            return null;
        }
    }

    /// <summary>
    /// Eine Spur schwebt über dem Browser: Im Reiter „Klänge“ würde ihr Klang gespeichert. Zeigt den passenden Hinweis.
    /// </summary>
    /// <returns>True, wenn hier abgelegt werden kann.</returns>
    public bool UpdateTrackDropHover(TrackViewModel track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (_activeTab == BrowserTab.Sounds && !track.IsAudioTrack && track.InstrumentKind != InstrumentKind.Plugin)
        {
            bool isOwn = track.Runtime.Definition.InstrumentData.Length > 0 && _main.PresetLibraryFor(track.InstrumentKind) is not null;
            DropHintText = string.Format(Culture, _localizationService[isOwn ? "Browser_DropTrackSaveSound" : "Browser_DropTrackFavorite"], track.PresetName);
            return true;
        }

        ClearDropHint();
        return false;
    }

    /// <summary>
    /// Legt eine Spur im Reiter „Klänge“ ab: Ein eigener (bearbeiteter) Klang wird in der Bibliothek seines Instruments
    /// gespeichert und steht unter „Eigene“; ein Werksklang wird als Favorit gemerkt. Die Spur bleibt, wo sie ist.
    /// </summary>
    /// <returns>Der Eintrag des Klangs in der Liste oder null.</returns>
    public SoundItemViewModel? DropTrack(TrackViewModel track)
    {
        ArgumentNullException.ThrowIfNull(track);
        ClearDropHint();
        if (_activeTab != BrowserTab.Sounds || track.IsAudioTrack || track.InstrumentKind == InstrumentKind.Plugin)
        {
            return null;
        }

        TrackDefinition definition = track.Runtime.Definition;
        if (definition.InstrumentData.Length > 0 && _main.PresetLibraryFor(track.InstrumentKind) is { } library)
        {
            try
            {
                // Derselbe Klang ist schon gespeichert: kein zweites Mal.
                Instruments.UserPreset saved = library.Presets.FirstOrDefault(preset => preset.Data == definition.InstrumentData)
                    ?? library.SaveData(FreePresetName(library, track.PresetName), string.Empty, definition.InstrumentData);
                SoundItemViewModel? item = _allSounds.FirstOrDefault(sound => sound.Kind == library.Instrument && sound.Preset.Identifier == saved.Identifier);
                SelectedCategory = Categories.FirstOrDefault(category => category.IsUser) ?? SelectedCategory;
                SelectedSound = item;
                _main.ShowStatus(string.Format(Culture, _localizationService["Status_SoundSaved"], saved.Name));
                return item;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _main.ShowStatus(string.Format(Culture, _localizationService["Status_SoundSaveFailed"], exception.Message));
                return null;
            }
        }

        SoundItemViewModel? factory = _allSounds.FirstOrDefault(sound => sound.Kind == track.InstrumentKind && sound.Preset.Identifier == definition.PresetIdentifier);
        if (factory is not null)
        {
            factory.IsFavorite = true;
            SelectedSound = factory;
            _main.ShowStatus(string.Format(Culture, _localizationService["Status_SoundFavorite"], factory.Name));
        }

        return factory;
    }

    private static string FreePresetName(Instruments.UserPresetLibrary library, string wanted)
    {
        string name = string.IsNullOrWhiteSpace(wanted) ? "Klang" : wanted.Trim();
        if (!library.Exists(name))
        {
            return name;
        }

        for (int number = 2; ; number++)
        {
            string candidate = name + " " + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!library.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    private void RefreshLocalization()
    {
        Categories[0].Title = _localizationService["Browser_All"];
        Categories[1].Title = _localizationService["Browser_Favorites"];
        Categories[2].Title = _localizationService["Browser_OwnSounds"];
        foreach (SoundCategoryViewModel category in Categories.Where(category => category.Kind is not null))
        {
            category.Title = InstrumentCatalog.Info(category.Kind!.Value).Name.ForCulture(Culture);
        }

        RebuildSoundFilterOptions();
        foreach (SoundItemViewModel sound in _allSounds)
        {
            sound.RefreshLocalization();
        }

        RaiseSoundFilterChanged();
        OnPropertyChanged(string.Empty);
    }
}
