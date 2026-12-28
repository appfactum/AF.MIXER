using System.Collections.ObjectModel;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Loops;

/// <summary>Ein Loop im Browser – selbst erzeugt oder aus einem eigenen Ordner.</summary>
public sealed class LoopItemViewModel : ObservableObject
{
    private readonly LoopBrowserViewModel _browser;
    private bool _isPreviewing;
    private bool _isRendering;
    private LoopThumbnail? _thumbnail;
    private bool _isThumbnailRequested;

    internal LoopItemViewModel(LoopBrowserViewModel browser, GeneratedLoopDefinition? generated, UserLoopFile? userFile)
    {
        _browser = browser;
        Generated = generated;
        UserFile = userFile;
    }

    /// <summary>Mitgeliefertes Muster (sonst null).</summary>
    public GeneratedLoopDefinition? Generated { get; }

    /// <summary>Eigene Datei (sonst null).</summary>
    public UserLoopFile? UserFile { get; }

    /// <summary>Kategorie (Art): bei mitgelieferten Loops fest, bei eigenen die zugewiesene – ohne Zuweisung „Eigene Loops“.</summary>
    public LoopCategory Category => FilePath is { } filePath ? _browser.TagsOf(filePath).Category ?? LoopCategory.User : Generated!.Category;

    /// <summary>Musikrichtung (Stil): bei mitgelieferten Loops fest, bei eigenen die zugewiesene; sonst null.</summary>
    public LoopGenre? Genre => FilePath is { } filePath ? _browser.TagsOf(filePath).Genre : Generated!.Genre;

    /// <summary>Name.</summary>
    public string Name => Generated is not null ? Generated.Name.ForCulture(_browser.Culture) : Path.GetFileNameWithoutExtension(UserFile!.FilePath);

    /// <summary>Datei eines eigenen Loops (Audio oder MIDI); null bei mitgelieferten.</summary>
    public string? FilePath => UserFile?.FilePath ?? Generated?.SourceFilePath;

    /// <summary>True, wenn der Loop Noten hat (mitgelieferte Muster, eigene MIDI-Dateien): er passt auch auf Instrument-Spuren.</summary>
    public bool HasMidi => Generated is not null;

    /// <summary>True für eine eigene MIDI-Datei.</summary>
    public bool IsUserMidi => Generated?.SourceFilePath is not null;

    /// <summary>Kennzeichen in der Zeile: „MIDI“ für Loops mit Noten, „Audio“ für eigene Audiodateien.</summary>
    public string KindText => _browser.KindTitle(HasMidi);

    /// <summary>
    /// Das kleine Bild der Zeile: Noten sofort; die Wellenform einer eigenen Audiodatei wird beim ersten Hinsehen im
    /// Hintergrund gelesen und erscheint danach (bis dahin null).
    /// </summary>
    public LoopThumbnail? Thumbnail
    {
        get
        {
            if (!_isThumbnailRequested)
            {
                _isThumbnailRequested = true;
                _browser.ProvideThumbnail(this);
            }

            return _thumbnail;
        }

        internal set => SetProperty(ref _thumbnail, value);
    }

    /// <summary>Kategorie als Text.</summary>
    public string CategoryName => _browser.CategoryTitle(Category);

    /// <summary>Farbe (Design-Token) nach Kategorie.</summary>
    public string ColorResourceKey => DesignTokenKeys.BrushKeyForToken(ColorToken);

    /// <summary>Design-Token der Farbe nach Kategorie.</summary>
    public string ColorToken => Category switch
    {
        LoopCategory.Drums or LoopCategory.Percussion => "track-red",
        LoopCategory.Bass => "track-green",
        LoopCategory.Keys => "track-blue",
        LoopCategory.Organ => "track-orange",
        LoopCategory.Sequences => "track-pink",
        LoopCategory.Pads => "track-violet",
        LoopCategory.Leads or LoopCategory.Riffs => "track-amber",
        _ => "track-teal",
    };

    /// <summary>True für einen Audio-Loop (Audiodatei statt Noten).</summary>
    public bool IsAudio => UserFile is not null;

    /// <summary>Musikrichtung als Text (leer bei eigenen Dateien).</summary>
    public string GenreName => Generated is { SourceFilePath: null } ? _browser.GenreTitle(Generated.Genre) : string.Empty;

    /// <summary>Instrument, mit dem der Loop gerechnet wird (leer bei eigenen Dateien).</summary>
    public string InstrumentName => Generated is not null ? InstrumentCatalog.Info(Generated.InstrumentKind).Name.ForCulture(_browser.Culture) : string.Empty;

    /// <summary>„House · AF Pads · 1 Takt · 120 BPM“ oder „Loop · 92 BPM → 120“.</summary>
    public string MetaText => _browser.DescribeMeta(this);

    /// <summary>Eigener Loop (Datei aus einem Loop-Ordner) – lässt sich löschen.</summary>
    public bool IsUserLoop => FilePath is not null;

    /// <summary>True, wenn der Loop zur Tonart des Projekts passt (selbst erzeugte immer, Dateien laut Namen).</summary>
    public bool MatchesKey => _browser.MatchesProjectKey(this);

    /// <summary>Spielt gerade im Vorhören.</summary>
    public bool IsPreviewing
    {
        get => _isPreviewing;
        set => SetProperty(ref _isPreviewing, value);
    }

    /// <summary>Wird gerade gerechnet oder geladen.</summary>
    public bool IsRendering
    {
        get => _isRendering;
        set => SetProperty(ref _isRendering, value);
    }

    /// <summary>Kennung für Favoriten: „gen:Kennung“ (mitgeliefert) bzw. „file:Pfad“ (eigener Loop).</summary>
    public string FavoriteKey => FilePath is { } filePath ? "file:" + filePath : "gen:" + Generated!.Identifier;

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

    /// <summary>Sprache gewechselt.</summary>
    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(CategoryName));
        OnPropertyChanged(nameof(MetaText));
        OnPropertyChanged(nameof(KindText));
    }

    /// <summary>Projekt-Tempo oder -Tonart geändert.</summary>
    public void RefreshProject()
    {
        OnPropertyChanged(nameof(MetaText));
        OnPropertyChanged(nameof(MatchesKey));
    }
}

/// <summary>Als was ein Loop eingefügt wird.</summary>
public enum LoopInsertForm
{
    /// <summary>Die Spur entscheidet: Audiospur → Audio, Instrument-Spur → MIDI.</summary>
    Auto,

    /// <summary>Immer als Audio-Clip.</summary>
    Audio,

    /// <summary>Immer als MIDI-Clip (die Liste zeigt nur Loops mit Noten).</summary>
    Midi,
}

/// <summary>Kategorie-Auswahl im Loop-Browser (Chip).</summary>
public sealed class LoopCategoryChoice : ObservableObject
{
    private bool _isSelected;

    /// <summary>Erzeugt den Chip.</summary>
    public LoopCategoryChoice(LoopCategory? category, string title, bool isFavorites = false)
    {
        Category = category;
        Title = title;
        IsFavorites = isFavorites;
    }

    /// <summary>Favoriten-Chip.</summary>
    public bool IsFavorites { get; }

    /// <summary>Kategorie; null = alle.</summary>
    public LoopCategory? Category { get; }

    /// <summary>Titel.</summary>
    public string Title { get; }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>
/// Browser-Reiter „Loops“: mitgelieferte Muster, die AF.MIXER im Projekttempo und in der Projekttonart mit den eingebauten
/// Instrumenten rechnet, und eigene Loop-Ordner (Tempo-Anpassung per Time-Stretch). Vorhören läuft synchron zum Projekt.
/// </summary>
public sealed class LoopBrowserViewModel : ObservableObject
{
    private LoopInsertForm _insertForm = LoopInsertForm.Auto;
    private readonly Dictionary<string, Task<LoopThumbnail?>> _thumbnailTasks = new(StringComparer.OrdinalIgnoreCase);
    private static readonly SemaphoreSlim ThumbnailGate = new(2);
    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private readonly List<LoopItemViewModel> _generatedItems = [];
    private List<LoopItemViewModel> _userItems = [];
    private BrowserSource _source;
    private List<BrowserFilterOption> _artOptions = [];
    private List<BrowserFilterOption> _styleOptions = [];
    private BrowserFilterOption? _selectedArtOption;
    private BrowserFilterOption? _selectedStyleOption;
    private LoopItemViewModel? _selectedLoop;
    private LoopItemViewModel? _previewingLoop;
    private string _searchText = string.Empty;
    private bool _isKeyFilterActive;
    private int _previewVersion;

    private readonly Dictionary<string, double> _userLengths = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LoopItemViewModel?> _fileItems = new(StringComparer.OrdinalIgnoreCase);
    private LoopItemViewModel? _draggedLoop;

    /// <summary>Erzeugt den Reiter.</summary>
    public LoopBrowserViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        foreach (GeneratedLoopDefinition loop in LoopLibrary.All)
        {
            _generatedItems.Add(new LoopItemViewModel(this, loop, null));
        }

        PreviewCommand = new RelayCommand<LoopItemViewModel>(loop => _ = TogglePreviewAsync(loop));
        StopPreviewCommand = new RelayCommand(StopPreview);
        AddToSelectedTrackCommand = new RelayCommand<LoopItemViewModel>(loop => _ = AddToTrackAsync(loop, newTrack: false));
        AddAsNewTrackCommand = new RelayCommand<LoopItemViewModel>(loop => _ = AddToTrackAsync(loop, newTrack: true));
        RescanFoldersCommand = new RelayCommand(RescanFolders);
        DeleteLoopCommand = new RelayCommand<LoopItemViewModel>(loop => DeleteLoop(loop), loop => loop is { IsUserLoop: true });
        RenameLoopCommand = new RelayCommand<LoopItemViewModel>(loop => RenameLoop(loop), loop => loop is { IsUserLoop: true });
        SelectCategoryCommand = new RelayCommand<LoopCategoryChoice>(choice => SelectedCategory = choice);
        BuildCategories();
        _localizationService.CultureChanged += (_, _) => RefreshLocalization();
    }

    /// <summary>Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Kategorien.</summary>
    public ObservableCollection<LoopCategoryChoice> Categories { get; } = [];

    /// <summary>
    /// Die Filter als eine Kategorie gelesen bzw. gesetzt (ältere Einfach-Wahl): „Alle“, „Favoriten“, „Eigene Loops“
    /// oder eine Art. Null, wenn die Filter mehr sagen, als eine Kategorie kann (z. B. Favoriten einer Art oder ein Stil).
    /// </summary>
    public LoopCategoryChoice? SelectedCategory
    {
        get
        {
            LoopCategory? art = SelectedArt;
            if (SelectedGenre is not null || (art is not null && _source != BrowserSource.All))
            {
                return null;
            }

            return Categories.FirstOrDefault(choice => art is not null ? choice.Category == art
                : _source == BrowserSource.Favorites ? choice.IsFavorites
                : _source == BrowserSource.Own ? choice.Category == LoopCategory.User
                : choice.Category is null && !choice.IsFavorites);
        }

        set
        {
            _source = value is null ? BrowserSource.All : value.IsFavorites ? BrowserSource.Favorites : value.Category == LoopCategory.User ? BrowserSource.Own : BrowserSource.All;
            EnsureFilterOptions();
            LoopCategory? art = value?.Category is LoopCategory category && category != LoopCategory.User ? category : null;
            _selectedArtOption = _artOptions.FirstOrDefault(option => Equals(option.Key, art)) ?? _artOptions[0];
            _selectedStyleOption = _styleOptions[0];
            RaiseLoopFilterChanged();
        }
    }

    /// <summary>Dreier-Wahl über der Liste: alle Loops, nur Favoriten oder nur eigene.</summary>
    public BrowserSource Source
    {
        get => _source;
        set
        {
            if (_source != value)
            {
                _source = value;
                RaiseLoopFilterChanged();
            }
        }
    }

    /// <summary>Auswahlfeld „Art“: „Alle Arten“ und Schlagzeug, Bass, Tasten …, je mit Trefferzahl.</summary>
    public IReadOnlyList<BrowserFilterOption> ArtOptions
    {
        get
        {
            EnsureFilterOptions();
            return _artOptions;
        }
    }

    /// <summary>Gewählte Art (der erste Eintrag steht für alle).</summary>
    public BrowserFilterOption? SelectedArtOption
    {
        get
        {
            EnsureFilterOptions();
            return _selectedArtOption;
        }

        set
        {
            // Ein Auswahlfeld meldet beim Neuaufbau kurz „nichts gewählt“: Das ändert den Filter nicht.
            if (value is not null && !ReferenceEquals(_selectedArtOption, value))
            {
                _selectedArtOption = value;
                RaiseLoopFilterChanged();
            }
        }
    }

    /// <summary>Auswahlfeld „Stil“: „Alle Stile“ und jede Musikrichtung der mitgelieferten Loops, je mit Trefferzahl.</summary>
    public IReadOnlyList<BrowserFilterOption> StyleOptions
    {
        get
        {
            EnsureFilterOptions();
            return _styleOptions;
        }
    }

    /// <summary>Gewählter Stil (der erste Eintrag steht für alle).</summary>
    public BrowserFilterOption? SelectedStyleOption
    {
        get
        {
            EnsureFilterOptions();
            return _selectedStyleOption;
        }

        set
        {
            if (value is not null && !ReferenceEquals(_selectedStyleOption, value))
            {
                _selectedStyleOption = value;
                RaiseLoopFilterChanged();
            }
        }
    }

    /// <summary>True, wenn eine Art gewählt ist (das Feld ist dann hervorgehoben).</summary>
    public bool HasArtFilter => SelectedArt is not null;

    /// <summary>True, wenn ein Stil gewählt ist (das Feld ist dann hervorgehoben).</summary>
    public bool HasStyleFilter => SelectedGenre is not null;

    /// <summary>True, wenn eines der beiden Auswahlfelder etwas einschränkt: dann erscheint „Filter zurücksetzen“.</summary>
    public bool HasLoopFilter => HasArtFilter || HasStyleFilter;

    /// <summary>Setzt die beiden Auswahlfelder auf „Alle“ (Suche, Dreier-Wahl und „Einfügen als“ bleiben).</summary>
    public IRelayCommand ResetLoopFiltersCommand => _resetLoopFiltersCommand ??= new RelayCommand(() =>
    {
        EnsureFilterOptions();
        _selectedArtOption = _artOptions[0];
        _selectedStyleOption = _styleOptions[0];
        RaiseLoopFilterChanged();
    });

    private RelayCommand? _resetLoopFiltersCommand;

    /// <summary>Zahl aller Loops unter den übrigen Filtern (Dreier-Wahl „Alle“).</summary>
    public int AllLoopsCount => CountLoops(BrowserSource.All, SelectedArt, SelectedGenre);

    /// <summary>Zahl der Favoriten unter den übrigen Filtern.</summary>
    public int FavoriteLoopsCount => CountLoops(BrowserSource.Favorites, SelectedArt, SelectedGenre);

    /// <summary>Zahl der eigenen Loops unter den übrigen Filtern.</summary>
    public int OwnLoopsCount => CountLoops(BrowserSource.Own, SelectedArt, SelectedGenre);

    /// <summary>„24 Loops“ – Zeile über der Liste.</summary>
    public string LoopResultText => string.Format(Culture, _localizationService["Browser_LoopCount"], FilteredLoops.Count);

    private LoopCategory? SelectedArt => _selectedArtOption?.Key as LoopCategory?;

    private LoopGenre? SelectedGenre => _selectedStyleOption?.Key as LoopGenre?;

    private int CountLoops(BrowserSource source, LoopCategory? art, LoopGenre? genre)
        => AllLoops.Count(loop => Matches(loop, source, art, genre));

    private void EnsureFilterOptions()
    {
        if (_artOptions.Count == 0)
        {
            RebuildFilterOptions();
        }
    }

    // Auswahlfelder aufbauen (auch nach einem Sprachwechsel); die Wahl bleibt über ihren Schlüssel erhalten.
    private void RebuildFilterOptions()
    {
        object? artKey = _selectedArtOption?.Key;
        object? styleKey = _selectedStyleOption?.Key;
        _artOptions = [new BrowserFilterOption(null, _localizationService["Browser_AllArts"]),
            .. Enum.GetValues<LoopCategory>().Where(category => category != LoopCategory.User)
                .Select(category => new BrowserFilterOption(category, CategoryTitle(category)))];
        _styleOptions = [new BrowserFilterOption(null, _localizationService["Browser_AllStyles"]),
            .. Enum.GetValues<LoopGenre>().Where(genre => _generatedItems.Any(loop => loop.Genre == genre))
                .Select(genre => new BrowserFilterOption(genre, GenreTitle(genre)))];
        _selectedArtOption = _artOptions.FirstOrDefault(option => Equals(option.Key, artKey)) ?? _artOptions[0];
        _selectedStyleOption = _styleOptions.FirstOrDefault(option => Equals(option.Key, styleKey)) ?? _styleOptions[0];
        OnPropertyChanged(nameof(ArtOptions));
        OnPropertyChanged(nameof(StyleOptions));
    }

    // Nach jeder Änderung an Filtern, Suche, Favoriten oder der Liste der Loops: Trefferzahlen und Liste erneuern.
    private void RaiseLoopFilterChanged(bool listChanged = true)
    {
        EnsureFilterOptions();
        LoopCategory? art = SelectedArt;
        LoopGenre? genre = SelectedGenre;
        foreach (BrowserFilterOption option in _artOptions)
        {
            option.Count = CountLoops(_source, option.Key as LoopCategory?, genre);
        }

        foreach (BrowserFilterOption option in _styleOptions)
        {
            option.Count = CountLoops(_source, art, option.Key as LoopGenre?);
        }

        LoopCategoryChoice? selected = SelectedCategory;
        foreach (LoopCategoryChoice choice in Categories)
        {
            choice.IsSelected = ReferenceEquals(choice, selected);
        }

        OnPropertyChanged(nameof(Source));
        OnPropertyChanged(nameof(SelectedArtOption));
        OnPropertyChanged(nameof(SelectedStyleOption));
        OnPropertyChanged(nameof(SelectedCategory));
        OnPropertyChanged(nameof(HasArtFilter));
        OnPropertyChanged(nameof(HasStyleFilter));
        OnPropertyChanged(nameof(HasLoopFilter));
        OnPropertyChanged(nameof(AllLoopsCount));
        OnPropertyChanged(nameof(FavoriteLoopsCount));
        OnPropertyChanged(nameof(OwnLoopsCount));
        if (listChanged)
        {
            OnPropertyChanged(nameof(FilteredLoops));
        }

        OnPropertyChanged(nameof(LoopResultText));
    }

    /// <summary>Suchtext.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                RaiseLoopFilterChanged();
            }
        }
    }

    /// <summary>Nur Loops zeigen, die zur Tonart des Projekts passen (Chip „Passt zu …“).</summary>
    public bool IsKeyFilterActive
    {
        get => _isKeyFilterActive;
        set
        {
            if (SetProperty(ref _isKeyFilterActive, value))
            {
                RaiseLoopFilterChanged();
            }
        }
    }

    /// <summary>
    /// Als was Loops eingefügt werden: Die Spur entscheidet (Standard), immer Audio oder immer MIDI (dann zeigt die Liste
    /// nur Loops mit Noten).
    /// </summary>
    public LoopInsertForm InsertForm
    {
        get => _insertForm;
        set
        {
            if (SetProperty(ref _insertForm, value))
            {
                RaiseLoopFilterChanged();
                OnPropertyChanged(nameof(NewTrackButtonText));
            }
        }
    }

    /// <summary>Beschriftung von „Neue Spur“ auf der Karte: Audiospur, bei „MIDI“ Instrument-Spur.</summary>
    public string NewTrackButtonText => _localizationService[_insertForm == LoopInsertForm.Midi ? "Loops_NewInstrumentTrack" : "Loops_NewAudioTrack"];

    /// <summary>
    /// True, solange der Spielplatz zu sehen ist: Die Liste zeigt Loops mit Noten (für Instrument-Körper) und Audio-Loops
    /// (für Audio-Körper), unabhängig von „Einfügen als“ im Arrangement.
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
            RaiseLoopFilterChanged();
        }
    }

    /// <summary>Alle Loops (mitgelieferte, dann eigene).</summary>
    public IReadOnlyList<LoopItemViewModel> AllLoops => [.. _generatedItems, .. _userItems];

    /// <summary>Loops nach Kategorie und Suche.</summary>
    public IReadOnlyList<LoopItemViewModel> FilteredLoops => [.. AllLoops.Where(Matches)];

    /// <summary>Kategorie wählen (Parameter: Chip).</summary>
    public IRelayCommand<LoopCategoryChoice> SelectCategoryCommand { get; }

    /// <summary>Ausgewählter Loop.</summary>
    public LoopItemViewModel? SelectedLoop
    {
        get => _selectedLoop;
        set
        {
            if (SetProperty(ref _selectedLoop, value))
            {
                OnPropertyChanged(nameof(HasSelectedLoop));
            }
        }
    }

    /// <summary>True mit Auswahl.</summary>
    public bool HasSelectedLoop => _selectedLoop is not null;

    /// <summary>„Passt zu A-Moll“ – Chip über der Liste.</summary>
    public string KeyChipText => string.Format(Culture, _localizationService["Loops_MatchesKey"], _main.KeyText);

    /// <summary>Fußzeile beim Vorhören.</summary>
    public string PreviewFooterText => string.Format(Culture, _localizationService["Loops_PreviewFooter"], FormatTempo(_main.Project.TempoBeatsPerMinute), _main.KeyText);

    /// <summary>True, solange ein Loop vorgehört wird.</summary>
    public bool IsPreviewing => _previewingLoop is not null;

    /// <summary>True, wenn eigene Loop-Ordner eingetragen sind.</summary>
    public bool HasUserFolders => _main.AppSettings.LoopFolders.Count > 0;

    /// <summary>Vorhören an/aus.</summary>
    public IRelayCommand<LoopItemViewModel> PreviewCommand { get; }

    /// <summary>Vorhören beenden.</summary>
    public IRelayCommand StopPreviewCommand { get; }

    /// <summary>In die gewählte Audiospur einfügen (sonst neue Audiospur).</summary>
    public IRelayCommand<LoopItemViewModel> AddToSelectedTrackCommand { get; }

    /// <summary>Als neue Audiospur einfügen.</summary>
    public IRelayCommand<LoopItemViewModel> AddAsNewTrackCommand { get; }

    /// <summary>Eigene Ordner neu einlesen.</summary>
    public IRelayCommand RescanFoldersCommand { get; }

    /// <summary>Titel einer Kategorie.</summary>
    public string CategoryTitle(LoopCategory category) => _localizationService["Loops_Category" + category];

    /// <summary>Name einer Musikrichtung.</summary>
    public string GenreTitle(LoopGenre genre) => _localizationService["Loops_Genre" + genre];

    /// <summary>Beschreibung „Loop · 4 Takte · 92 BPM → 120“.</summary>
    public string DescribeMeta(LoopItemViewModel loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        double projectTempo = _main.Project.TempoBeatsPerMinute;
        int bars;
        double sourceTempo;
        if (loop.Generated is GeneratedLoopDefinition generated)
        {
            bars = generated.Bars;
            sourceTempo = projectTempo;
        }
        else
        {
            sourceTempo = loop.UserFile!.TempoBeatsPerMinute;
            bars = 0;
        }

        string barsText = bars > 0 ? string.Format(Culture, _localizationService[bars == 1 ? "Loops_Bar" : "Loops_Bars"], bars) : _localizationService["Loops_File"];
        string tempoText = Math.Abs(sourceTempo - projectTempo) < 0.01
            ? FormatTempo(projectTempo) + " BPM"
            : FormatTempo(sourceTempo) + " BPM → " + FormatTempo(projectTempo);
        if (loop.UserFile is { IsTempoEstimated: true })
        {
            tempoText = _localizationService["Loops_TempoUnknown"];
        }

        string lead = loop.IsUserMidi ? _localizationService["Loops_MidiLoop"]
            : loop.Generated is not null ? loop.GenreName + " · " + loop.InstrumentName
            : _localizationService["Loops_Loop"];
        return lead + " · " + barsText + " · " + tempoText;
    }

    /// <summary>Eigenen Loop umbenennen und einordnen (fragt nach Name, Art und Stil; die Datei im Loop-Ordner wird umbenannt).</summary>
    public IRelayCommand<LoopItemViewModel> RenameLoopCommand { get; }

    /// <summary>Art und Stil, die einem eigenen Loop zugewiesen sind (beides null: nichts zugewiesen).</summary>
    internal (LoopCategory? Category, LoopGenre? Genre) TagsOf(string filePath)
    {
        if (!_main.AppSettings.LoopTags.TryGetValue(filePath, out string? stored))
        {
            return (null, null);
        }

        string[] parts = stored.Split(';');
        LoopCategory? category = Enum.TryParse(parts[0], out LoopCategory parsedCategory) && parsedCategory != LoopCategory.User ? parsedCategory : null;
        LoopGenre? genre = parts.Length > 1 && Enum.TryParse(parts[1], out LoopGenre parsedGenre) ? parsedGenre : null;
        return (category, genre);
    }

    /// <summary>Weist einem eigenen Loop Art und Stil zu (null: keine Angabe) und merkt es in den Einstellungen.</summary>
    /// <returns>True, wenn sich etwas geändert hat.</returns>
    public bool SetLoopTags(LoopItemViewModel loop, LoopCategory? category, LoopGenre? genre)
    {
        ArgumentNullException.ThrowIfNull(loop);
        if (loop.FilePath is not { } filePath)
        {
            return false;
        }

        if (category == LoopCategory.User)
        {
            category = null;
        }

        if (TagsOf(filePath) == (category, genre))
        {
            return false;
        }

        if (category is null && genre is null)
        {
            _main.AppSettings.LoopTags.Remove(filePath);
        }
        else
        {
            _main.AppSettings.LoopTags[filePath] = (category?.ToString() ?? string.Empty) + ";" + (genre?.ToString() ?? string.Empty);
        }

        _main.SaveSettings();
        loop.RefreshLocalization();
        RaiseLoopFilterChanged();
        return true;
    }

    /// <summary>
    /// Fragt nach einem neuen Namen und benennt die Datei eines eigenen Loops um (die Endung bleibt). Mitgelieferte Loops
    /// behalten ihren Namen. Wird die Datei im offenen Projekt verwendet, bleibt sie (sonst verlöre ein Clip seinen
    /// Klang); ein vergebener Name wird nicht überschrieben. Ein Favorit bleibt Favorit.
    /// </summary>
    /// <returns>True, wenn umbenannt wurde.</returns>
    public bool RenameLoop(LoopItemViewModel? loop)
    {
        if (loop?.FilePath is not { } loopFilePath)
        {
            return false;
        }

        string path = Path.GetFullPath(loopFilePath);
        string previousName = loop.Name;
        string currentFileName = Path.GetFileNameWithoutExtension(path);

        // Name, Art und Stil in einer Eingabe; der erste Eintrag der Felder heißt „Keine Angabe“.
        LoopCategory[] arts = [.. Enum.GetValues<LoopCategory>().Where(category => category != LoopCategory.User)];
        LoopGenre[] styles = Enum.GetValues<LoopGenre>();
        (LoopCategory? currentArt, LoopGenre? currentStyle) = TagsOf(loopFilePath);
        string none = _localizationService["Loops_TagNone"];
        Services.PromptAnswer? answer = _main.PromptTextWithChoices(_localizationService["Loops_RenameTitle"], _localizationService["Browser_RenameLabel"], currentFileName,
        [
            new Services.PromptChoice(_localizationService["Browser_FilterArt"], [none, .. arts.Select(CategoryTitle)], currentArt is LoopCategory art ? Array.IndexOf(arts, art) + 1 : 0),
            new Services.PromptChoice(_localizationService["Browser_FilterStyle"], [none, .. styles.Select(GenreTitle)], currentStyle is LoopGenre style ? Array.IndexOf(styles, style) + 1 : 0),
        ]);
        if (answer is null)
        {
            return false;
        }

        int artIndex = answer.SelectedIndices.Count > 0 ? answer.SelectedIndices[0] : 0;
        int styleIndex = answer.SelectedIndices.Count > 1 ? answer.SelectedIndices[1] : 0;
        LoopCategory? chosenArt = artIndex >= 1 && artIndex <= arts.Length ? arts[artIndex - 1] : null;
        LoopGenre? chosenStyle = styleIndex >= 1 && styleIndex <= styles.Length ? styles[styleIndex - 1] : null;
        bool tagsChanged = SetLoopTags(loop, chosenArt, chosenStyle);

        string name = MainViewModel.SafeLoopName(answer.Text);
        if (name.Length == 0 || string.Equals(name, currentFileName, StringComparison.Ordinal))
        {
            return tagsChanged;
        }

        bool isUsed = _main.Project.Tracks.SelectMany(track => track.Clips).SelectMany(clip => clip.Audio?.Takes ?? [])
            .Any(take => take.FilePath.Length > 0 && string.Equals(Path.GetFullPath(_main.ResolveAudioPath(take.FilePath)), path, StringComparison.OrdinalIgnoreCase));
        if (isUsed)
        {
            _main.ShowStatus(string.Format(Culture, _localizationService["Loops_RenameInUse"], loop.Name));
            return tagsChanged;
        }

        string newPath = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, name + Path.GetExtension(path));
        if (File.Exists(newPath) && !string.Equals(newPath, path, StringComparison.OrdinalIgnoreCase))
        {
            _main.ShowStatus(string.Format(Culture, _localizationService["Loops_RenameExists"], name));
            return false;
        }

        StopPreview();
        bool wasFavorite = loop.IsFavorite;
        try
        {
            File.Move(path, newPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _main.ShowStatus(string.Format(Culture, _localizationService["Browser_RenameFailed"], exception.Message));
            return false;
        }

        // Der Eintrag wird aus der Datei neu gelesen: Tempo und Tonart stehen bei eigenen Loops im Dateinamen.
        LoopItemViewModel? renamed = loop.IsUserMidi
            ? (LoopLibrary.DescribeMidi(newPath) is { } midi ? new LoopItemViewModel(this, midi, null) : null)
            : CreateFileItem(newPath);
        if (wasFavorite)
        {
            _main.AppSettings.FavoriteLoops.Remove(loop.FavoriteKey);
            if (renamed is not null)
            {
                _main.AppSettings.FavoriteLoops.Add(renamed.FavoriteKey);
            }

            _main.SaveSettings();
        }

        // Art und Stil ziehen mit der Datei um.
        if (renamed?.FilePath is { } renamedPath && _main.AppSettings.LoopTags.Remove(loopFilePath, out string? storedTags))
        {
            _main.AppSettings.LoopTags[renamedPath] = storedTags;
            _main.SaveSettings();
        }

        _thumbnailTasks.Remove(loopFilePath);
        _fileItems.Remove(loopFilePath);
        bool wasSelected = ReferenceEquals(SelectedLoop, loop);
        _userItems = [.. _userItems.Select(item => ReferenceEquals(item, loop) ? renamed : item).OfType<LoopItemViewModel>()];
        OnPropertyChanged(nameof(AllLoops));
        RaiseLoopFilterChanged();
        if (wasSelected)
        {
            SelectedLoop = renamed;
        }

        _main.ShowStatus(string.Format(Culture, _localizationService["Browser_Renamed"], previousName, renamed?.Name ?? name));
        return true;
    }

    /// <summary>
    /// True, wenn der Schalter „Passt zu …“ etwas bewirken kann: Mitgelieferte Loops werden immer in der Tonart des
    /// Projekts gerechnet und passen deshalb alle; aussortieren lassen sich nur eigene Audio-Loops.
    /// </summary>
    public bool CanFilterByKey => _userItems.Any(item => item.Generated is null);

    /// <summary>Eigenen Loop löschen (Datei im Loop-Ordner, nach Rückfrage).</summary>
    public IRelayCommand<LoopItemViewModel> DeleteLoopCommand { get; }

    /// <summary>
    /// Löscht die Datei eines eigenen Loops nach Rückfrage und nimmt ihn aus der Liste. Mitgelieferte Loops bleiben.
    /// Wird die Datei im offenen Projekt verwendet, bleibt sie (sonst verlöre ein Clip seinen Klang).
    /// </summary>
    /// <returns>True, wenn gelöscht wurde.</returns>
    public bool DeleteLoop(LoopItemViewModel? loop)
    {
        if (loop?.FilePath is not { } loopFilePath)
        {
            return false;
        }

        string path = Path.GetFullPath(loopFilePath);
        bool isUsed = _main.Project.Tracks.SelectMany(track => track.Clips).SelectMany(clip => clip.Audio?.Takes ?? [])
            .Any(take => take.FilePath.Length > 0 && string.Equals(Path.GetFullPath(_main.ResolveAudioPath(take.FilePath)), path, StringComparison.OrdinalIgnoreCase));
        if (isUsed)
        {
            _main.ShowStatus(string.Format(Culture, _localizationService["Loops_DeleteInUse"], loop.Name));
            return false;
        }

        if (!_main.Confirm(_localizationService["Loops_DeleteTitle"], string.Format(Culture, _localizationService["Loops_DeleteQuestion"], loop.Name)))
        {
            return false;
        }

        StopPreview();
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _main.ShowStatus(string.Format(Culture, _localizationService["Loops_DeleteFailed"], exception.Message));
            return false;
        }

        _thumbnailTasks.Remove(loopFilePath);
        _userItems = [.. _userItems.Where(item => !ReferenceEquals(item, loop))];
        if (ReferenceEquals(SelectedLoop, loop))
        {
            SelectedLoop = null;
        }

        OnPropertyChanged(nameof(AllLoops));
        RaiseLoopFilterChanged();
        RaiseKeyFilterAvailability();
        _main.ShowStatus(string.Format(Culture, _localizationService["Loops_Deleted"], loop.Name));
        return true;
    }

    /// <summary>True, wenn der Loop zur Projekttonart passt.</summary>
    public bool MatchesProjectKey(LoopItemViewModel loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        if (loop.Generated is not null)
        {
            return !loop.Generated.IsKeyless;
        }

        UserLoopFile file = loop.UserFile!;
        return file.KeyRootPitchClass is int root && root == _main.Project.KeyRootPitchClass && file.IsMinor == _main.Project.KeyIsMinor;
    }

    /// <summary>
    /// Eintrag für eine Datei, die als Clip auf eine Spur gezogen wird (Datei-Reiter, Explorer): Audiodateien als
    /// Audio-Loop, einspurige MIDI-Dateien als MIDI-Loop. Null für alles andere (auch mehrspurige MIDI-Dateien – das sind
    /// ganze Stücke). Der Eintrag wird je Datei gemerkt, damit beim Ziehen nicht ständig neu gelesen wird.
    /// </summary>
    public LoopItemViewModel? ItemForFile(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return null;
        }

        if (_fileItems.TryGetValue(filePath, out LoopItemViewModel? known))
        {
            return known;
        }

        LoopItemViewModel? item = null;
        if (LoopLibrary.IsMidiLoopFile(filePath))
        {
            item = LoopLibrary.DescribeMidi(filePath, singleTrackOnly: true) is { } midi ? new LoopItemViewModel(this, midi, null) : null;
        }
        else if (LoopLibrary.IsAudioFile(filePath))
        {
            item = CreateFileItem(filePath);
        }

        if (_fileItems.Count > 64)
        {
            _fileItems.Clear();
        }

        _fileItems[filePath] = item;
        return item;
    }

    /// <summary>Eintrag für eine einzelne Datei (z. B. aus dem Datei-Reiter gezogen).</summary>
    public LoopItemViewModel CreateFileItem(string filePath) => new(this, null, LoopLibrary.Describe(filePath, _main.Project.TempoBeatsPerMinute));

    /// <summary>Eigene Ordner neu einlesen (im Hintergrund).</summary>
    public void RescanFolders()
    {
        List<string> folders = [.. _main.AppSettings.LoopFolders];
        double tempo = _main.Project.TempoBeatsPerMinute;
        _ = Task.Run(() => (Audio: folders.SelectMany(folder => LoopLibrary.ScanFolder(folder, tempo)).ToList(),
                Midi: folders.SelectMany(LoopLibrary.ScanMidiFolder).ToList())).ContinueWith(
            task =>
            {
                if (task.IsCompletedSuccessfully)
                {
                    _userItems = [.. task.Result.Audio.Select(file => new LoopItemViewModel(this, null, file)),
                        .. task.Result.Midi.Select(midi => new LoopItemViewModel(this, midi, null))];
                    OnPropertyChanged(nameof(AllLoops));
                    RaiseLoopFilterChanged();
                    OnPropertyChanged(nameof(HasUserFolders));
                    RaiseKeyFilterAvailability();
                }
            },
            UiScheduler());
    }

    /// <summary>Projekt gewechselt oder Tempo/Tonart geändert.</summary>
    public void RefreshProject()
    {
        // Geschätzte Längen hängen am Projekttempo.
        _userLengths.Clear();
        _fileItems.Clear();
        StopPreview();
        foreach (LoopItemViewModel loop in AllLoops)
        {
            loop.RefreshProject();
        }

        OnPropertyChanged(nameof(KeyChipText));
        OnPropertyChanged(nameof(PreviewFooterText));
        RaiseLoopFilterChanged();
    }

    /// <summary>Beendet die Vorhör-Anzeige, wenn das Vorhören fertig ist oder von außen gestoppt wurde.</summary>
    public void RefreshFromEngine()
    {
        if (_previewingLoop is { IsRendering: false } && _main.PlaybackEngineForPreview?.Preview.IsActive != true)
        {
            SetPreviewing(null);
        }
    }

    /// <summary>Beendet das Vorhören.</summary>
    public void StopPreview()
    {
        _previewVersion++;
        if (_previewingLoop is not null)
        {
            _main.PlaybackEngineForPreview?.Preview.StopAudio();
            SetPreviewing(null);
        }
    }

    /// <summary>
    /// Rechnet (mitgeliefert) bzw. liest (eigene Datei) den Loop und liefert Datei, Quelltempo und Länge in Schlägen.
    /// </summary>
    public async Task<(string FilePath, double SourceTempo, double LengthBeats)> PrepareAsync(LoopItemViewModel loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        ProjectDocument project = _main.Project;
        double tempo = project.TempoBeatsPerMinute;
        if (loop.Generated is GeneratedLoopDefinition generated)
        {
            int keyRoot = project.KeyRootPitchClass;
            bool isMinor = project.KeyIsMinor;
            string path = await Task.Run(() => LoopLibrary.RenderToCache(generated, tempo, keyRoot, isMinor)).ConfigureAwait(true);
            return (path, tempo, generated.LengthBeats);
        }

        UserLoopFile file = loop.UserFile!;
        AudioSource source = await Task.Run(() => AudioSourceCache.Shared.Load(file.FilePath)).ConfigureAwait(true);
        double sourceTempo = file.IsTempoEstimated ? LoopLibrary.EstimateTempo(source.DurationSeconds, tempo) : file.TempoBeatsPerMinute;
        double beats = source.DurationSeconds * sourceTempo / 60.0;
        double wholeBars = Math.Round(beats / 4.0) * 4.0;
        double userLength = Math.Abs(beats - wholeBars) < 0.1 && wholeBars > 0 ? wholeBars : Math.Max(0.25, beats);
        _userLengths[file.FilePath] = userLength;
        return (file.FilePath, sourceTempo, userLength);
    }

    /// <summary>
    /// Länge eines Loops in Schlägen, soweit ohne Lesen der Datei bekannt: mitgelieferte immer, eigene nach dem ersten
    /// Vorhören/Einfügen/Ziehen (null: noch unbekannt).
    /// </summary>
    public double? KnownLengthBeats(LoopItemViewModel loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        return loop.Generated is { } generated ? generated.LengthBeats
            : _userLengths.TryGetValue(loop.UserFile!.FilePath, out double beats) ? beats
            : null;
    }

    /// <summary>
    /// Ein Loop wird aus der Liste gezogen: das Arrangement zeigt ihn ab jetzt als Phantom-Clip auf der Audiospur unter
    /// der Maus. Ist die Länge einer eigenen Datei noch unbekannt, wird sie nebenher gelesen (bis dahin: ein Takt).
    /// </summary>
    /// <param name="loop">Der Loop.</param>
    /// <param name="isSoundFile">
    /// True für Dateien, die eine Instrument-Spur auch als Klang laden kann (WAV): Instrument-Spuren bleiben dann
    /// neutral statt gesperrt.
    /// </param>
    public void BeginDrag(LoopItemViewModel loop, bool isSoundFile = false)
    {
        ArgumentNullException.ThrowIfNull(loop);
        double? known = KnownLengthBeats(loop);
        _draggedLoop = loop;
        _main.Arrangement.BeginLoopDrag(loop.Name, known ?? MeterMap.FromProject(_main.Project).StartBeatsPerBar, NotesOf(loop), isSoundFile);
        if (known is null)
        {
            _ = MeasureDraggedLoopAsync(loop);
        }
    }

    /// <summary>Der gerade gezogene Loop (null: es wird nichts gezogen) – für Ablageziele außerhalb des Arrangements.</summary>
    public LoopItemViewModel? DraggedLoop => _draggedLoop;

    /// <summary>Das Ziehen ist vorbei (abgelegt oder abgebrochen): das Phantom verschwindet.</summary>
    public void EndDrag()
    {
        _draggedLoop = null;
        _main.Arrangement.EndLoopDrag();
    }

    /// <summary>
    /// Legt den Loop auf einer Audiospur an der gezeigten Stelle ab. Auf einer Instrument-Spur geschieht nichts (Hinweis in
    /// der Statuszeile).
    /// </summary>
    /// <returns>Der neue Clip oder null.</returns>
    public async Task<ClipViewModel?> DropAsync(LoopItemViewModel loop, TrackViewModel track, double startBeat)
    {
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(track);
        if (!track.IsAudioTrack)
        {
            // Instrument-Spur: die Noten des Loops als MIDI-Clip. Eine Audiodatei hat keine.
            if (loop.Generated is not { } pattern)
            {
                _main.ShowStatus(_localizationService["Status_LoopNeedsAudioTrack"]);
                return null;
            }

            StopPreview();
            return _main.InsertMidiLoop(track, pattern, loop.Name, startBeat);
        }

        StopPreview();
        loop.IsRendering = true;
        try
        {
            (string filePath, double sourceTempo, double lengthBeats) = await PrepareAsync(loop).ConfigureAwait(true);
            return _main.InsertAudioLoopAt(track, loop.Name, filePath, sourceTempo, lengthBeats, loop.Generated?.Identifier ?? string.Empty, startBeat);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            _main.ShowStatus(_localizationService["Status_LoopFailed"] + " " + exception.Message);
            return null;
        }
        finally
        {
            loop.IsRendering = false;
        }
    }

    /// <summary>True, wenn der Loop in einen Slot dieser Spur passt: Audiospuren immer, Instrument-Spuren nur Loops mit Noten.</summary>
    public static bool FitsSlot(LoopItemViewModel loop, Launcher.LauncherSlotViewModel slot)
    {
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(slot);
        return slot.Track.IsAudioTrack || loop.HasMidi;
    }

    /// <summary>
    /// Legt den Loop in einen Slot des Clip-Launchers: auf einer Audiospur als Audio-Clip, auf einer Instrument-Spur als
    /// MIDI-Clip. Ein belegter Slot wird ersetzt (ein Rückgängig-Schritt).
    /// </summary>
    /// <returns>True, wenn der Slot belegt wurde.</returns>
    public async Task<bool> DropOnSlotAsync(LoopItemViewModel loop, Launcher.LauncherSlotViewModel slot)
    {
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(slot);
        if (!FitsSlot(loop, slot))
        {
            _main.ShowStatus(_localizationService["Status_LoopNeedsAudioTrack"]);
            return false;
        }

        StopPreview();
        if (!slot.Track.IsAudioTrack)
        {
            _main.ClipLauncher.SetSlot(slot, _main.CreateMidiLoopClip(loop.Generated!, loop.Name, 0.0), "Edit_AddLoop");
            _main.ShowStatus(_localizationService["Status_LoopAdded"] + " " + loop.Name);
            return true;
        }

        loop.IsRendering = true;
        try
        {
            (string filePath, double sourceTempo, double lengthBeats) = await PrepareAsync(loop).ConfigureAwait(true);
            if (!_main.Tracks.Contains(slot.Track))
            {
                return false;
            }

            _main.ClipLauncher.SetSlot(slot, MainViewModel.CreateAudioLoopClip(loop.Name, filePath, sourceTempo, lengthBeats, loop.Generated?.Identifier ?? string.Empty, 0.0), "Edit_AddLoop");
            _main.ShowStatus(_localizationService["Status_LoopAdded"] + " " + loop.Name);
            return true;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            _main.ShowStatus(_localizationService["Status_LoopFailed"] + " " + exception.Message);
            return false;
        }
        finally
        {
            loop.IsRendering = false;
        }
    }

    private async Task MeasureDraggedLoopAsync(LoopItemViewModel loop)
    {
        try
        {
            (_, _, double lengthBeats) = await PrepareAsync(loop).ConfigureAwait(true);
            if (ReferenceEquals(_draggedLoop, loop))
            {
                _main.Arrangement.SetLoopDragLength(lengthBeats);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            // Nicht lesbar: das Phantom behält einen Takt; die Meldung kommt beim Ablegen.
        }
    }

    /// <summary>True, wenn der Loop als Favorit gespeichert ist.</summary>
    internal bool IsFavorite(LoopItemViewModel loop) => _main.AppSettings.FavoriteLoops.Contains(loop.FavoriteKey);

    // Ohne eigene Audio-Loops gibt es nichts auszusortieren: Der Schalter verschwindet und der Filter ist aus.
    private void RaiseKeyFilterAvailability()
    {
        OnPropertyChanged(nameof(CanFilterByKey));
        if (!CanFilterByKey)
        {
            IsKeyFilterActive = false;
        }
    }

    /// <summary>Speichert einen Favoriten.</summary>
    internal void SetFavorite(LoopItemViewModel loop, bool isFavorite)
    {
        bool hasChanged = isFavorite ? _main.AppSettings.FavoriteLoops.Add(loop.FavoriteKey) : _main.AppSettings.FavoriteLoops.Remove(loop.FavoriteKey);
        if (!hasChanged)
        {
            return;
        }

        _main.SaveSettings();

        // Die Zahl der Favoriten ändert sich immer; die Liste nur, wenn sie gerade nach Favoriten filtert.
        RaiseLoopFilterChanged(listChanged: _source == BrowserSource.Favorites);
    }

    private bool Matches(LoopItemViewModel loop) => Matches(loop, _source, SelectedArt, SelectedGenre);

    private bool Matches(LoopItemViewModel loop, BrowserSource source, LoopCategory? art, LoopGenre? genre)
    {
        if (!IsPlaygroundScope && _insertForm == LoopInsertForm.Midi && !loop.HasMidi)
        {
            return false;
        }

        if ((source == BrowserSource.Favorites && !loop.IsFavorite) || (source == BrowserSource.Own && !loop.IsUserLoop))
        {
            return false;
        }

        if ((art is LoopCategory category && loop.Category != category) || (genre is LoopGenre wantedGenre && loop.Genre != wantedGenre))
        {
            return false;
        }

        // Schlagzeug-Loops haben keine Tonart und passen zu jeder.
        if (_isKeyFilterActive && !MatchesProjectKey(loop) && loop.Generated?.IsKeyless != true)
        {
            return false;
        }

        return _searchText.Length == 0
            || loop.Name.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase)
            || loop.CategoryName.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase)
            || loop.GenreName.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase)
            || loop.InstrumentName.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase);
    }

    private async Task TogglePreviewAsync(LoopItemViewModel? loop)
    {
        if (loop is null)
        {
            return;
        }

        if (ReferenceEquals(loop, _previewingLoop))
        {
            StopPreview();
            return;
        }

        StopPreview();
        SelectedLoop = loop;
        int version = ++_previewVersion;
        SetPreviewing(loop);
        loop.IsRendering = true;
        try
        {
            (string filePath, double sourceTempo, double lengthBeats) = await PrepareAsync(loop).ConfigureAwait(true);
            if (_main.PlaybackEngineForPreview is not PlaybackEngine engine || version != _previewVersion)
            {
                return;
            }

            double lengthFactor = sourceTempo / _main.Project.TempoBeatsPerMinute;
            int sampleRate = (int)Math.Round(engine.SampleRate);
            AudioSource source = await Task.Run(() => AudioSourceCache.Shared.GetProcessed(filePath, sampleRate, lengthFactor, 0)).ConfigureAwait(true);
            if (version == _previewVersion)
            {
                engine.StartAudioPreview(source, lengthBeats, BrowserViewModel.PreviewRepetitions);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            SetPreviewing(null);
            _main.ShowStatus(_localizationService["Status_LoopFailed"] + " " + exception.Message);
        }
        finally
        {
            loop.IsRendering = false;
        }
    }

    private async Task AddToTrackAsync(LoopItemViewModel? loop, bool newTrack)
    {
        if (loop is null)
        {
            return;
        }

        StopPreview();
        if (loop.Generated is { } pattern && InsertsAsMidi(newTrack))
        {
            // Als MIDI: auf die gewählte Instrument-Spur, sonst (oder mit „Neue Spur“) auf eine neue mit dem Instrument des Loops.
            TrackViewModel? target = !newTrack && _main.SelectedTrack is { IsAudioTrack: false } selected ? selected : null;
            _main.InsertMidiLoop(target, pattern, loop.Name, startBeat: null);
            return;
        }

        loop.IsRendering = true;
        try
        {
            (string filePath, double sourceTempo, double lengthBeats) = await PrepareAsync(loop).ConfigureAwait(true);
            _main.InsertAudioLoop(loop.Name, filePath, sourceTempo, lengthBeats, loop.Generated?.Identifier ?? string.Empty, newTrack);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            _main.ShowStatus(_localizationService["Status_LoopFailed"] + " " + exception.Message);
        }
        finally
        {
            loop.IsRendering = false;
        }
    }

    // „MIDI“: immer. „Spur entscheidet“: wenn eine Instrument-Spur gewählt ist und keine neue Spur verlangt wird.
    private bool InsertsAsMidi(bool newTrack) => _insertForm switch
    {
        LoopInsertForm.Midi => true,
        LoopInsertForm.Audio => false,
        _ => !newTrack && _main.SelectedTrack is { IsAudioTrack: false },
    };

    // Noten eines Loops in der Tonart des Projekts (für das Phantom auf Instrument-Spuren); leer bei Audiodateien.
    private List<NoteDefinition> NotesOf(LoopItemViewModel loop)
        => loop.Generated is { } pattern ? pattern.CreateNotes(((_main.Project.KeyRootPitchClass % 12) + 12) % 12, _main.Project.KeyIsMinor) : [];

    internal string KindTitle(bool hasNotes) => _localizationService[hasNotes ? "Loops_KindMidi" : "Loops_KindAudio"];

    /// <summary>Wartet, bis alle angeforderten Wellenform-Bilder gelesen sind (für Tests).</summary>
    public Task ThumbnailsLoaded => Task.WhenAll([.. _thumbnailTasks.Values]);

    // Bild einer Zeile bereitstellen: Noten sofort, Wellenform im Hintergrund (höchstens zwei Dateien zugleich,
    // je Datei nur einmal – auch nach erneutem Einlesen der Ordner).
    internal void ProvideThumbnail(LoopItemViewModel loop)
    {
        if (loop.Generated is { } pattern)
        {
            try
            {
                loop.Thumbnail = LoopThumbnail.FromNotes(pattern.CreateNotes(0, false), pattern.LengthBeats);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                loop.Thumbnail = null;
            }

            return;
        }

        if (loop.UserFile is not { } file)
        {
            return;
        }

        if (!_thumbnailTasks.TryGetValue(file.FilePath, out Task<LoopThumbnail?>? task))
        {
            task = Task.Run(async () =>
            {
                await ThumbnailGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    return LoopThumbnail.FromAudio(AudioSourceCache.Decode(file.FilePath));
                }
                catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
                {
                    return null;
                }
                finally
                {
                    ThumbnailGate.Release();
                }
            });
            _thumbnailTasks[file.FilePath] = task;
        }

        if (task.IsCompletedSuccessfully)
        {
            loop.Thumbnail = task.Result;
            return;
        }

        _ = ApplyThumbnailAsync(loop, task);
    }

    private static async Task ApplyThumbnailAsync(LoopItemViewModel loop, Task<LoopThumbnail?> task)
        => loop.Thumbnail = await task.ConfigureAwait(true);

    private void SetPreviewing(LoopItemViewModel? loop)
    {
        if (_previewingLoop is not null)
        {
            _previewingLoop.IsPreviewing = false;
        }

        _previewingLoop = loop;
        if (loop is not null)
        {
            loop.IsPreviewing = true;
        }

        OnPropertyChanged(nameof(IsPreviewing));
        OnPropertyChanged(nameof(PreviewFooterText));
    }

    private static TaskScheduler UiScheduler()
        => SynchronizationContext.Current is null ? TaskScheduler.Default : TaskScheduler.FromCurrentSynchronizationContext();

    private string FormatTempo(double tempo) => tempo.ToString("0.#", Culture);

    private void BuildCategories()
    {
        Categories.Clear();
        Categories.Add(new LoopCategoryChoice(null, _localizationService["Browser_All"]));
        Categories.Add(new LoopCategoryChoice(null, _localizationService["Browser_Favorites"], isFavorites: true));
        foreach (LoopCategory category in Enum.GetValues<LoopCategory>())
        {
            Categories.Add(new LoopCategoryChoice(category, CategoryTitle(category)));
        }

    }

    private void RefreshLocalization()
    {
        BuildCategories();
        RebuildFilterOptions();
        RaiseLoopFilterChanged();
        foreach (LoopItemViewModel loop in AllLoops)
        {
            loop.RefreshLocalization();
        }

        OnPropertyChanged(nameof(KeyChipText));
        OnPropertyChanged(nameof(PreviewFooterText));
        OnPropertyChanged(nameof(NewTrackButtonText));
    }
}
