using System.Collections.ObjectModel;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Help;

/// <summary>Ein Artikel des Hilfe-Centers.</summary>
/// <param name="Id">Kennung („mixer“).</param>
/// <param name="ShowCommandId">Befehl für „Zeig es mir“ (leer ohne).</param>
/// <param name="CoachPathId">Passender Lernpfad des Coachs (leer ohne).</param>
/// <param name="KeyPrefixes">Hilfetexte, die zu diesem Artikel gehören (Anfang des Schlüssels nach „Help_“).</param>
public sealed record HelpArticle(string Id, string ShowCommandId, string CoachPathId, IReadOnlyList<string> KeyPrefixes)
{
    /// <summary>Ressourcenschlüssel des Titels.</summary>
    public string TitleKey => "HelpArticle_" + Id + "_Title";

    /// <summary>Ressourcenschlüssel der Zusammenfassung.</summary>
    public string SummaryKey => "HelpArticle_" + Id + "_Summary";

    /// <summary>Ressourcenschlüssel des Texts (Absätze durch Leerzeilen, Aufzählungen mit „• “).</summary>
    public string BodyKey => "HelpArticle_" + Id + "_Body";
}

/// <summary>Die Artikel des Hilfe-Centers und welche Hilfetexte zu welchem Artikel gehören.</summary>
public static class HelpArticles
{
    /// <summary>Kennung des Artikels „Tastenkürzel“ (zeigt die Liste aller Kürzel).</summary>
    public const string ShortcutsId = "shortcuts";

    /// <summary>Alle Artikel in Lesereihenfolge.</summary>
    public static IReadOnlyList<HelpArticle> All { get; } =
    [
        new("start", "view.arrangement", "first-song", ["Complexity", "Coach", "Theme", "Language", "Settings", "Window", "Simple", "Header", "Inspector", "CommandPalette", "Layout"]),
        new("arrangement", "view.arrangement", "first-song", ["Arrangement", "Track", "Section", "Song", "Ruler", "Follow", "Loop", "Zoom", "Add", "Duplicate", "Delete", "Split", "Clip", "ViewArrangement", "Tool"]),
        new("notes", "view.pianoRoll", string.Empty, ["Piano", "Quantize", "Transpose", "Note", "Drum", "Velocity", "Chord", "Scale", "Groove", "Humanize", "Accompanist", "Virtual", "Arpeggiator"]),
        new("recording", "view.arrangement", "vocals", ["Record", "Rec", "Punch", "Capture", "Metronome", "CountIn", "Input", "Take", "Comp", "Audio", "Cue", "Waveform", "Warp"]),
        new("instruments", "view.browser", string.Empty, ["Instrument", "Fm", "Mono", "Poly", "Wave", "Pads", "Keys", "Organ", "Sampler", "Stems", "Sound", "Browser", "Plugin", "Knob", "Macro", "Saw", "Swarm", "SwarmMacro", "MonoMacro", "Materia", "Vector", "Nebula", "Prisma", "Rack", "Vocoder", "Demo", "Morph"]),
        new("effects", "view.deviceChain", string.Empty, ["Effect", "Device", "Eq", "Compressor", "Reverb", "Delay", "Modulator", "Sidechain", "Gate", "Saturation", "Filter", "BuildUp", "Smart"]),
        new("vocoder", string.Empty, string.Empty, ["Vocoder", "Voice", "EffectDisplay_vocoder"]),
        new("mixer", "view.mixer", "mix", ["Mixer", "Mix", "Fader", "Pan", "Mute", "Solo", "Send", "MasterEffects", "MasterMeter", "Loudness", "Volume", "Gain", "Dock", "ViewMixer"]),
        new("buses", "view.routing", string.Empty, ["Bus", "Group", "Return", "Vca", "Routing", "Output"]),
        new("automation", "view.automation", string.Empty, ["Automation", "Envelope", "ViewAutomation"]),
        new("launcher", "view.clipLauncher", "loops", ["Launcher", "Scene", "ViewClipLauncher", "Precompute", "Freeze"]),
        new("export", "project.masterAssistant", string.Empty, ["Export", "MasterAssistant", "MasterTarget", "MasterReference", "MasterCharacter", "MasterIntensity", "MasterCompare", "MasterCompensation", "MasterBypass", "MasterApply", "MasterCurves", "MasterOpen", "Stem"]),
        new("history", "edit.history", string.Empty, ["History", "Snapshot", "Undo", "Redo", "ViewHistory", "Backups", "Autosave"]),
        new("projects", "project.settings", string.Empty, ["Save", "Open", "New", "Project", "WorkFolder", "ProjectsFolder", "Example", "Demo", "ImportMidi", "ExportMidi", "StartPage", "Recent"]),
        new("control", "options.settings", string.Empty, ["Midi", "Control", "ComputerKeyboard", "Keyboard", "Shortcut", "Keymap", "Mpe"]),
        new(ShortcutsId, "help.shortcuts", string.Empty, []),
    ];

    /// <summary>Artikel zu einer Kennung.</summary>
    public static HelpArticle? Find(string? id) => All.FirstOrDefault(article => string.Equals(article.Id, id, StringComparison.Ordinal));

    /// <summary>Artikel zu einem Hilfetext („Help_MixerFader“ → Mixer): der längste passende Anfang gewinnt.</summary>
    public static HelpArticle? ForHelpKey(string? helpKey)
    {
        if (string.IsNullOrEmpty(helpKey) || !helpKey.StartsWith("Help_", StringComparison.Ordinal))
        {
            return null;
        }

        string name = helpKey["Help_".Length..];
        return All
            .SelectMany(article => article.KeyPrefixes.Select(prefix => (Article: article, Prefix: prefix)))
            .Where(candidate => name.StartsWith(candidate.Prefix, StringComparison.Ordinal)
                && (name.Length == candidate.Prefix.Length || char.IsUpper(name[candidate.Prefix.Length]) || char.IsDigit(name[candidate.Prefix.Length]) || name[candidate.Prefix.Length] == '_'))
            .OrderByDescending(candidate => candidate.Prefix.Length)
            .Select(candidate => candidate.Article)
            .FirstOrDefault();
    }
}

/// <summary>Art eines Suchtreffers.</summary>
public enum HelpResultKind
{
    /// <summary>Artikel.</summary>
    Article,

    /// <summary>Hilfetext eines Bedienelements.</summary>
    HelpText,

    /// <summary>Befehl (wird ausgeführt).</summary>
    Command,
}

/// <summary>Ein Suchtreffer oder ein verwandtes Element.</summary>
/// <param name="Kind">Art.</param>
/// <param name="Title">Titel.</param>
/// <param name="Snippet">Ausschnitt bzw. Kürzel.</param>
/// <param name="Key">Artikel-Kennung, Hilfeschlüssel bzw. Befehlskennung.</param>
public sealed record HelpResult(HelpResultKind Kind, string Title, string Snippet, string Key);

/// <summary>Ein Absatz eines Artikels.</summary>
/// <param name="Text">Text.</param>
/// <param name="IsBullet">True für Aufzählungspunkte.</param>
public sealed record HelpParagraph(string Text, bool IsBullet);

/// <summary>Ein Thema in der Liste links.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Title">Titel.</param>
/// <param name="Summary">Ein Satz.</param>
public sealed record HelpTopic(string Id, string Title, string Summary);

/// <summary>
/// Hilfe-Center (F1): links Themen und Suche, rechts der Artikel bzw. die Erklärung des Bedienelements unter der Maus
/// mit Kürzel, passendem Artikel und verwandten Elementen. „Zeig es mir“ öffnet die Ansicht, „Lernpfad starten“ den Coach.
/// </summary>
public sealed class HelpCenterViewModel : ObservableObject
{
    private const int MaximumResults = 40;
    private const int MaximumRelated = 6;

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private readonly Stack<Action> _backStack = new();
    private Action? _currentPage;
    private string _searchText = string.Empty;
    private string _selectedTopicId = string.Empty;
    private HelpArticle? _currentArticle;
    private string _elementHelpKey = string.Empty;
    private string _relatedArticleId = string.Empty;

    internal HelpCenterViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        OpenTopicCommand = new RelayCommand<string>(id => Navigate(() => ShowArticleCore(id ?? HelpArticles.All[0].Id)));
        OpenResultCommand = new RelayCommand<HelpResult>(OpenResult);
        BackCommand = new RelayCommand(Back, () => _backStack.Count > 0);
        ShowMeCommand = new RelayCommand(ShowMe, () => ShowCommandId.Length > 0);
        StartCoachCommand = new RelayCommand(() => _main.StartCoachPath(CoachPathId), () => CoachPathId.Length > 0);
        OpenRelatedArticleCommand = new RelayCommand(() => Navigate(() => ShowArticleCore(_relatedArticleId)), () => _relatedArticleId.Length > 0);
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
        RefreshTopics();
        ShowArticleCore(HelpArticles.All[0].Id);
    }

    /// <summary>Themen links.</summary>
    public ObservableCollection<HelpTopic> Topics { get; } = [];

    /// <summary>Gewähltes Thema (Kennung); leer bei einem Bedienelement.</summary>
    public string SelectedTopicId
    {
        get => _selectedTopicId;
        private set => SetProperty(ref _selectedTopicId, value);
    }

    /// <summary>Suchtext; nicht leer zeigt Treffer statt der Themen.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                RunSearch();
                OnPropertyChanged(nameof(IsSearching));
            }
        }
    }

    /// <summary>True während einer Suche.</summary>
    public bool IsSearching => _searchText.Trim().Length > 0;

    /// <summary>Suchtreffer: Artikel, Hilfetexte, Befehle.</summary>
    public ObservableCollection<HelpResult> Results { get; } = [];

    /// <summary>True ohne Treffer bei einer Suche.</summary>
    public bool HasNoResults => IsSearching && Results.Count == 0;

    /// <summary>Überschrift der rechten Seite.</summary>
    public string PageTitle { get; private set; } = string.Empty;

    /// <summary>Kürzel des Elements bzw. Befehls („Strg+H“); leer ohne.</summary>
    public string PageShortcutText { get; private set; } = string.Empty;

    /// <summary>True mit Kürzel.</summary>
    public bool HasPageShortcut => PageShortcutText.Length > 0;

    /// <summary>Absätze.</summary>
    public ObservableCollection<HelpParagraph> Paragraphs { get; } = [];

    /// <summary>True, wenn ein Bedienelement erklärt wird (statt eines Artikels).</summary>
    public bool IsElementPage => _elementHelpKey.Length > 0;

    /// <summary>Titel des passenden Artikels (Elementseite); leer ohne.</summary>
    public string RelatedArticleTitle { get; private set; } = string.Empty;

    /// <summary>True mit passendem Artikel.</summary>
    public bool HasRelatedArticle => _relatedArticleId.Length > 0;

    /// <summary>Verwandte Elemente desselben Bereichs.</summary>
    public ObservableCollection<HelpResult> RelatedElements { get; } = [];

    /// <summary>True mit verwandten Elementen.</summary>
    public bool HasRelatedElements => RelatedElements.Count > 0;

    /// <summary>Alle Tastenkürzel (Artikel „Tastenkürzel“).</summary>
    public IReadOnlyList<ShortcutListEntry> Shortcuts { get; private set; } = [];

    /// <summary>True im Artikel „Tastenkürzel“.</summary>
    public bool IsShortcutsPage => _currentArticle?.Id == HelpArticles.ShortcutsId && !IsElementPage;

    /// <summary>Befehl für „Zeig es mir“; leer ohne.</summary>
    public string ShowCommandId { get; private set; } = string.Empty;

    /// <summary>True mit „Zeig es mir“.</summary>
    public bool HasShowMe => ShowCommandId.Length > 0;

    /// <summary>Lernpfad für „Lernpfad starten“; leer ohne.</summary>
    public string CoachPathId { get; private set; } = string.Empty;

    /// <summary>True mit Lernpfad.</summary>
    public bool HasCoachPath => CoachPathId.Length > 0;

    /// <summary>Thema öffnen (Parameter: Kennung).</summary>
    public IRelayCommand<string> OpenTopicCommand { get; }

    /// <summary>Treffer öffnen (Artikel, Element) bzw. Befehl ausführen.</summary>
    public IRelayCommand<HelpResult> OpenResultCommand { get; }

    /// <summary>Zur vorigen Seite.</summary>
    public IRelayCommand BackCommand { get; }

    /// <summary>„Zeig es mir“: die Ansicht öffnen.</summary>
    public IRelayCommand ShowMeCommand { get; }

    /// <summary>Lernpfad im Coach starten.</summary>
    public IRelayCommand StartCoachCommand { get; }

    /// <summary>Passenden Artikel öffnen.</summary>
    public IRelayCommand OpenRelatedArticleCommand { get; }

    /// <summary>Suche leeren.</summary>
    public IRelayCommand ClearSearchCommand { get; }

    /// <summary>Zeigt einen Artikel.</summary>
    public void ShowArticle(string id) => Navigate(() => ShowArticleCore(id));

    /// <summary>Zeigt die Erklärung eines Bedienelements (F1 über dem Element).</summary>
    public void ShowElement(string helpKey, string title, string shortcutText) => Navigate(() => ShowElementCore(helpKey, title, shortcutText));

    /// <summary>Texte nach einem Sprachwechsel.</summary>
    public void RefreshTexts()
    {
        RefreshTopics();
        _currentPage?.Invoke();
        RunSearch();
    }

    /// <summary>Alle Hilfetexte als (Titel, Beschreibung) – wie im Super-Tooltip („Fader: Lautstärke …“).</summary>
    internal static (string Title, string Description) Split(string helpText, string explicitTitle)
    {
        string title = explicitTitle.Trim();
        string description = helpText.Trim();
        int colonIndex = description.IndexOf(':', StringComparison.Ordinal);
        if (colonIndex > 0 && colonIndex <= 40 && colonIndex < description.Length - 1)
        {
            string prefix = description[..colonIndex].Trim();
            if (title.Length == 0 || string.Equals(prefix, title, StringComparison.OrdinalIgnoreCase))
            {
                title = prefix;
                description = description[(colonIndex + 1)..].Trim();
            }
        }

        return (title, description);
    }

    private void Navigate(Action page)
    {
        if (_currentPage is not null)
        {
            _backStack.Push(_currentPage);
        }

        _currentPage = page;
        page();
        BackCommand.NotifyCanExecuteChanged();
    }

    private void Back()
    {
        if (_backStack.Count == 0)
        {
            return;
        }

        _currentPage = _backStack.Pop();
        _currentPage();
        BackCommand.NotifyCanExecuteChanged();
    }

    private void RefreshTopics()
    {
        Topics.Clear();
        foreach (HelpArticle article in HelpArticles.All)
        {
            Topics.Add(new HelpTopic(article.Id, _localizationService[article.TitleKey], _localizationService[article.SummaryKey]));
        }
    }

    private void ShowArticleCore(string id)
    {
        HelpArticle article = HelpArticles.Find(id) ?? HelpArticles.All[0];
        _currentArticle = article;
        _elementHelpKey = string.Empty;
        _relatedArticleId = string.Empty;
        SelectedTopicId = article.Id;
        PageTitle = _localizationService[article.TitleKey];
        PageShortcutText = article.ShowCommandId.Length > 0 && article.Id == HelpArticles.ShortcutsId ? _main.ShortcutTextForIdentifier(article.ShowCommandId) : string.Empty;
        SetParagraphs(_localizationService[article.BodyKey]);
        ShowCommandId = article.Id == HelpArticles.ShortcutsId ? string.Empty : article.ShowCommandId;
        CoachPathId = article.CoachPathId;
        RelatedElements.Clear();
        RelatedArticleTitle = string.Empty;
        Shortcuts = article.Id == HelpArticles.ShortcutsId ? _main.ShortcutList : [];
        RaisePageChanged();
    }

    private void ShowElementCore(string helpKey, string title, string shortcutText)
    {
        HelpArticle? article = HelpArticles.ForHelpKey(helpKey);
        (string resolvedTitle, string description) = Split(_localizationService[helpKey], title);
        _currentArticle = article;
        _elementHelpKey = helpKey;
        SelectedTopicId = string.Empty;
        PageTitle = resolvedTitle.Length > 0 ? resolvedTitle : _localizationService["HelpCenter_Element"];
        PageShortcutText = shortcutText;
        SetParagraphs(description);
        ShowCommandId = string.Empty;
        CoachPathId = article?.CoachPathId ?? string.Empty;
        _relatedArticleId = article?.Id ?? string.Empty;
        RelatedArticleTitle = article is null ? string.Empty : _localizationService[article.TitleKey];
        RelatedElements.Clear();
        if (article is not null)
        {
            string ownPrefix = PrefixOf(helpKey);
            foreach (string key in _main.HelpKeys
                .Where(key => key != helpKey && PrefixOf(key) == ownPrefix && HelpArticles.ForHelpKey(key) == article)
                .Take(MaximumRelated))
            {
                (string relatedTitle, string relatedDescription) = Split(_localizationService[key], string.Empty);
                RelatedElements.Add(new HelpResult(HelpResultKind.HelpText, relatedTitle.Length > 0 ? relatedTitle : Shorten(relatedDescription, 40), Shorten(relatedDescription, 90), key));
            }
        }

        Shortcuts = [];
        RaisePageChanged();
    }

    // Absätze durch Leerzeilen; Zeilen mit „• “ werden Aufzählungspunkte, andere Zeilen eines Absatzes fließen zusammen.
    private void SetParagraphs(string text)
    {
        Paragraphs.Clear();
        foreach (string block in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            List<string> running = [];
            foreach (string line in block.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (line.StartsWith('•'))
                {
                    if (running.Count > 0)
                    {
                        Paragraphs.Add(new HelpParagraph(string.Join(" ", running), false));
                        running.Clear();
                    }

                    Paragraphs.Add(new HelpParagraph(line.TrimStart('•', ' '), true));
                }
                else
                {
                    running.Add(line);
                }
            }

            if (running.Count > 0)
            {
                Paragraphs.Add(new HelpParagraph(string.Join(" ", running), false));
            }
        }
    }

    private void RaisePageChanged()
    {
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(PageShortcutText));
        OnPropertyChanged(nameof(HasPageShortcut));
        OnPropertyChanged(nameof(IsElementPage));
        OnPropertyChanged(nameof(RelatedArticleTitle));
        OnPropertyChanged(nameof(HasRelatedArticle));
        OnPropertyChanged(nameof(HasRelatedElements));
        OnPropertyChanged(nameof(Shortcuts));
        OnPropertyChanged(nameof(IsShortcutsPage));
        OnPropertyChanged(nameof(ShowCommandId));
        OnPropertyChanged(nameof(HasShowMe));
        OnPropertyChanged(nameof(CoachPathId));
        OnPropertyChanged(nameof(HasCoachPath));
        ShowMeCommand.NotifyCanExecuteChanged();
        StartCoachCommand.NotifyCanExecuteChanged();
        OpenRelatedArticleCommand.NotifyCanExecuteChanged();
    }

    private void RunSearch()
    {
        Results.Clear();
        string query = _searchText.Trim();
        if (query.Length > 0)
        {
            List<(int Score, HelpResult Result)> found = [];
            foreach (HelpArticle article in HelpArticles.All)
            {
                string title = _localizationService[article.TitleKey];
                string body = _localizationService[article.BodyKey];
                int score = Math.Max(CommandPaletteViewModel.Score(title, query) + 40, Contains(body, query) ? 30 : 0);
                if (score > 40 || Contains(body, query))
                {
                    found.Add((score + 20, new HelpResult(HelpResultKind.Article, title, Shorten(_localizationService[article.SummaryKey], 90), article.Id)));
                }
            }

            foreach ((CommandPaletteEntry entry, string searchText) in _main.CommandPalette.AllEntries())
            {
                int score = CommandPaletteViewModel.Score(searchText, query);
                if (score > 0)
                {
                    found.Add((score, new HelpResult(HelpResultKind.Command, entry.Title, entry.ShortcutText.Length > 0 ? entry.ShortcutText : entry.Group, entry.Title)));
                }
            }

            foreach (string key in _main.HelpKeys)
            {
                string text = _localizationService[key];
                if (Contains(text, query))
                {
                    (string title, string description) = Split(text, string.Empty);
                    found.Add((10 + (Contains(title, query) ? 10 : 0), new HelpResult(HelpResultKind.HelpText, title.Length > 0 ? title : Shorten(description, 40), Shorten(description, 90), key)));
                }
            }

            foreach ((int _, HelpResult result) in found.OrderByDescending(item => item.Score).ThenBy(item => item.Result.Title, StringComparer.CurrentCulture).Take(MaximumResults))
            {
                Results.Add(result);
            }
        }

        OnPropertyChanged(nameof(HasNoResults));
    }

    private void OpenResult(HelpResult? result)
    {
        switch (result?.Kind)
        {
            case HelpResultKind.Article:
                SearchText = string.Empty;
                Navigate(() => ShowArticleCore(result.Key));
                break;
            case HelpResultKind.HelpText:
                SearchText = string.Empty;
                Navigate(() => ShowElementCore(result.Key, string.Empty, string.Empty));
                break;
            case HelpResultKind.Command:
                _main.CommandPalette.AllEntries().FirstOrDefault(item => item.Entry.Title == result.Key).Entry?.Command.Execute(null);
                break;
        }
    }

    private void ShowMe()
    {
        if (ShowCommandId.Length > 0)
        {
            _main.ExecuteCommandById(ShowCommandId);
        }
    }

    private static bool Contains(string text, string query) => text.Contains(query, StringComparison.CurrentCultureIgnoreCase);

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..(length - 1)].TrimEnd() + "…";

    // „Help_MixerFaderScale“ → „Mixer“: das erste Wort nach „Help_“.
    private static string PrefixOf(string helpKey)
    {
        string name = helpKey.StartsWith("Help_", StringComparison.Ordinal) ? helpKey[5..] : helpKey;
        int end = 1;
        while (end < name.Length && !char.IsUpper(name[end]) && name[end] != '_')
        {
            end++;
        }

        return name[..Math.Min(end, name.Length)];
    }
}
