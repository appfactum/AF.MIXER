using System.Collections.ObjectModel;
using System.Globalization;
using AF.Mixer.ViewModels.Examples;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Start;

/// <summary>Ziele der Startseite „Was möchtest du machen?“.</summary>
public enum StartGoal
{
    /// <summary>Beat bauen: AF Pads, Bass, E-Piano, 90 BPM; Pads-Editor öffnet sich.</summary>
    Beat,

    /// <summary>Song schreiben: Flügel, E-Piano, Bass, Drums mit Abschnitten.</summary>
    Song,

    /// <summary>Elektronische Musik: Drum-Machine, AF Poly, Bass, FM, 124 BPM.</summary>
    Electronic,

    /// <summary>Aufnehmen: Gesang- und Gitarrenspur, Metronom an, Gesang scharfgeschaltet.</summary>
    Record,

    /// <summary>Mischen und Mastern: fertige Spuren laden, Mixer.</summary>
    MixMaster,

    /// <summary>Einfach spielen: Spielplatz im Clip-Launcher.</summary>
    Play,
}

/// <summary>Was ein Ziel anlegt und öffnet: Vorlage, Ansicht, Coach-Lernpfad und Hilfe-Artikel.</summary>
/// <param name="Goal">Ziel.</param>
/// <param name="Purpose">Projektvorlage (beim Spielplatz ohne Bedeutung).</param>
/// <param name="View">Ansicht nach dem Anlegen.</param>
/// <param name="CoachPathId">Passender Lernpfad.</param>
/// <param name="HelpArticleId">Passender Artikel im Hilfe-Center.</param>
/// <param name="Glyph">Symbol (Segoe Fluent Icons).</param>
public sealed record StartGoalDefinition(StartGoal Goal, ProjectPurpose Purpose, WorkspaceView View, string CoachPathId, string HelpArticleId, string Glyph)
{
    /// <summary>Titel („Beat bauen“).</summary>
    public string TitleKey => "Start_Goal_" + Goal;

    /// <summary>Ein Satz, was man bekommt.</summary>
    public string HintKey => TitleKey + "Hint";

    /// <summary>Inhalt der Vorlage („AF Pads, Bass, E-Piano · 90 BPM“).</summary>
    public string DetailKey => TitleKey + "Detail";

    /// <summary>Name des neuen Projekts („Neuer Beat“).</summary>
    public string ProjectNameKey => TitleKey + "Name";
}

/// <summary>Die sechs Ziele in Anzeigereihenfolge.</summary>
public static class StartGoals
{
    /// <summary>Alle Ziele.</summary>
    public static IReadOnlyList<StartGoalDefinition> All { get; } =
    [
        new(StartGoal.Beat, ProjectPurpose.Beats, WorkspaceView.Arrangement, "first-song", "notes", ""),
        new(StartGoal.Song, ProjectPurpose.Songwriting, WorkspaceView.Arrangement, "first-song", "start", ""),
        new(StartGoal.Electronic, ProjectPurpose.Electronic, WorkspaceView.Arrangement, "loops", "instruments", ""),
        new(StartGoal.Record, ProjectPurpose.Recording, WorkspaceView.Arrangement, "vocals", "recording", ""),
        new(StartGoal.MixMaster, ProjectPurpose.Mixing, WorkspaceView.Mixer, "mix", "export", ""),
        new(StartGoal.Play, ProjectPurpose.Empty, WorkspaceView.Arrangement, "loops", "launcher", ""),
    ];

    /// <summary>Definition eines Ziels.</summary>
    public static StartGoalDefinition For(StartGoal goal) => All.First(definition => definition.Goal == goal);
}

/// <summary>Kachel bzw. Zeile eines Ziels.</summary>
public sealed class StartGoalItemViewModel
{
    internal StartGoalItemViewModel(StartGoalDefinition definition, string title, string hint, string detail, string learningPathText, string helpText, IAsyncRelayCommand chooseCommand, IRelayCommand openHelpCommand)
    {
        Definition = definition;
        Title = title;
        Hint = hint;
        Detail = detail;
        LearningPathText = learningPathText;
        HelpText = helpText;
        ChooseCommand = chooseCommand;
        OpenHelpCommand = openHelpCommand;
    }

    /// <summary>Was das Ziel anlegt.</summary>
    public StartGoalDefinition Definition { get; }

    /// <summary>Ziel.</summary>
    public StartGoal Goal => Definition.Goal;

    /// <summary>Symbol.</summary>
    public string Glyph => Definition.Glyph;

    /// <summary>Titel.</summary>
    public string Title { get; }

    /// <summary>Ein Satz, was man bekommt.</summary>
    public string Hint { get; }

    /// <summary>Inhalt der Vorlage.</summary>
    public string Detail { get; }

    /// <summary>„Lernpfad: Erster Song“.</summary>
    public string LearningPathText { get; }

    /// <summary>„Hilfe: Aufnehmen“.</summary>
    public string HelpText { get; }

    /// <summary>Legt das Projekt an und öffnet die Ansicht.</summary>
    public IAsyncRelayCommand ChooseCommand { get; }

    /// <summary>Öffnet den passenden Hilfe-Artikel.</summary>
    public IRelayCommand OpenHelpCommand { get; }
}

/// <summary>Eintrag „Zuletzt geöffnet“.</summary>
public sealed class RecentProjectItemViewModel
{
    internal RecentProjectItemViewModel(RecentProjectEntry entry, bool exists, string dateText, string stateText, IAsyncRelayCommand openCommand, IRelayCommand removeCommand)
    {
        FilePath = entry.FilePath;
        Name = entry.Name.Length > 0 ? entry.Name : Path.GetFileNameWithoutExtension(entry.FilePath);
        FolderText = Path.GetDirectoryName(entry.FilePath) ?? string.Empty;
        Exists = exists;
        DateText = dateText;
        StateText = stateText;
        OpenCommand = openCommand;
        RemoveCommand = removeCommand;
    }

    /// <summary>Projektdatei.</summary>
    public string FilePath { get; }

    /// <summary>Projektname.</summary>
    public string Name { get; }

    /// <summary>Ordner der Datei.</summary>
    public string FolderText { get; }

    /// <summary>Datei vorhanden (sonst ausgegraut).</summary>
    public bool Exists { get; }

    /// <summary>Datei fehlt.</summary>
    public bool IsMissing => !Exists;

    /// <summary>„Heute, 14:32“, „Gestern, 09:10“ oder Datum.</summary>
    public string DateText { get; }

    /// <summary>Datum bzw. „Nicht gefunden“.</summary>
    public string StateText { get; }

    /// <summary>Öffnet das Projekt.</summary>
    public IAsyncRelayCommand OpenCommand { get; }

    /// <summary>Entfernt den Eintrag aus der Liste.</summary>
    public IRelayCommand RemoveCommand { get; }
}

/// <summary>
/// Startseite „Was möchtest du machen?“ (Etappe 17, A5): erscheint beim Start (abschaltbar) und bei Projekt › Neu.
/// Ein Ziel verbindet Vorlage, Ansicht, Coach-Lernpfad und Hilfe-Artikel zu einem Klick; daneben „Zuletzt geöffnet“
/// (zehn Projekte mit Datum, fehlende ausgegraut) und die Beispiele. Einstieg: sechs große Kacheln; Standard: Kacheln,
/// Zuletzt und Beispiele; Experte: kompakte Liste, auf Wunsch öffnet der Start direkt das letzte Projekt.
/// </summary>
public sealed class StartPageViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private bool _isOpen;
    private bool _withLearningPath;
    private bool _isBusy;
    private RecentProjectItemViewModel? _continueProject;

    /// <summary>Erzeugt die Startseite.</summary>
    public StartPageViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        OpenFileCommand = new AsyncRelayCommand(OpenFileAsync);
        CustomProjectCommand = new RelayCommand(() => _main.OpenNewProjectWizard());
        EmptyProjectCommand = new AsyncRelayCommand(StartEmptyAsync);
        CloseCommand = new RelayCommand(Close);
        ContinueCommand = new AsyncRelayCommand(() => OpenRecentAsync(_continueProject?.FilePath), () => _continueProject is not null);
        ClearRecentCommand = new RelayCommand(ClearRecent, () => RecentProjects.Count > 0);
        Level.PropertyChanged += (_, _) => OnPropertyChanged(nameof(IsContinueVisible));
        _main.PropertyChanged += (_, arguments) =>
        {
            // Die Stufe lässt sich auch im Hauptfenster umstellen: der Schalter der Startseite folgt.
            if (arguments.PropertyName is nameof(MainViewModel.HeaderLevelIndex) or nameof(MainViewModel.IsIndividualLevel))
            {
                OnPropertyChanged(nameof(LevelIndex));
                OnPropertyChanged(nameof(IsIndividualLevel));
                OnPropertyChanged(nameof(IsLearningPathOptionVisible));
            }
        };
    }

    /// <summary>Uhr für „Heute“/„Gestern“ (Tests).</summary>
    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>Startseite sichtbar.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    /// <summary>Bedienstufe (Bereich Browser/Projekt): Kacheln, Kacheln mit Seitenleiste oder kompakte Liste.</summary>
    public AreaLevel Level => _main.Complexity.Browser;

    /// <summary>
    /// Stufe der ganzen Oberfläche, schon auf der Startseite umschaltbar: 0 Einsteiger, 1 Standard, 2 Experte; −1, wenn die
    /// Bereiche unterschiedlich eingestellt sind. Setzen stellt alle Bereiche um – die Startseite zeigt sich sofort so.
    /// </summary>
    public int LevelIndex
    {
        get => _main.HeaderLevelIndex;
        set
        {
            if (value is >= 0 and <= 2 && value != _main.HeaderLevelIndex)
            {
                _main.HeaderLevelIndex = value;
                WithLearningPath = Level.IsBeginner && IsLearningPathOptionVisible;
            }
        }
    }

    /// <summary>True, wenn die Bereiche unterschiedlich eingestellt sind (dann ist keine der drei Stufen gewählt).</summary>
    public bool IsIndividualLevel => _main.IsIndividualLevel;

    /// <summary>Die sechs Ziele.</summary>
    public IReadOnlyList<StartGoalItemViewModel> Goals { get; private set; } = [];

    /// <summary>Zuletzt geöffnete Projekte (neuestes zuerst).</summary>
    public ObservableCollection<RecentProjectItemViewModel> RecentProjects { get; } = [];

    /// <summary>Mindestens ein Eintrag in „Zuletzt geöffnet“.</summary>
    public bool HasRecentProjects => RecentProjects.Count > 0;

    /// <summary>Beispielprojekte.</summary>
    public IReadOnlyList<ExampleProjectItemViewModel> Examples { get; private set; } = [];

    /// <summary>Neuestes vorhandenes Projekt („Weiterarbeiten“ im Einstieg).</summary>
    public RecentProjectItemViewModel? ContinueProject
    {
        get => _continueProject;
        private set
        {
            if (SetProperty(ref _continueProject, value))
            {
                OnPropertyChanged(nameof(HasContinueProject));
                OnPropertyChanged(nameof(IsContinueVisible));
                OnPropertyChanged(nameof(ContinueText));
                ContinueCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Es gibt ein Projekt zum Weiterarbeiten.</summary>
    public bool HasContinueProject => _continueProject is not null;

    /// <summary>„Weiterarbeiten“ zeigen: im Einstieg (dort ohne Seitenleiste), wenn es ein Projekt gibt.</summary>
    public bool IsContinueVisible => Level.IsBeginner && _continueProject is not null;

    /// <summary>„Weiterarbeiten: Mein Song“.</summary>
    public string ContinueText => _continueProject is null ? string.Empty
        : string.Format(_localizationService.CurrentCulture, _localizationService["Start_Continue"], _continueProject.Name);

    /// <summary>Nach dem Anlegen den passenden Lernpfad im Coach starten (Einstieg: an).</summary>
    public bool WithLearningPath
    {
        get => _withLearningPath;
        set => SetProperty(ref _withLearningPath, value);
    }

    /// <summary>Lernpfade sind in den Einstellungen eingeschaltet.</summary>
    public bool IsLearningPathOptionVisible => _main.AppSettings.OfferLearningPaths;

    /// <summary>Startseite beim Programmstart zeigen.</summary>
    public bool ShowOnStartup
    {
        get => _main.AppSettings.ShowStartPage;
        set
        {
            if (_main.AppSettings.ShowStartPage != value)
            {
                _main.AppSettings.ShowStartPage = value;
                _main.SaveSettings();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Beim Programmstart direkt das letzte Projekt öffnen (Experte).</summary>
    public bool OpenLastProjectOnStart
    {
        get => _main.AppSettings.OpenLastProjectOnStart;
        set
        {
            if (_main.AppSettings.OpenLastProjectOnStart != value)
            {
                _main.AppSettings.OpenLastProjectOnStart = value;
                _main.SaveSettings();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Ein Ziel wird gerade angelegt (Kacheln gesperrt).</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsIdle));
            }
        }
    }

    /// <summary>Kein Ziel in Arbeit (Kacheln bedienbar).</summary>
    public bool IsIdle => !_isBusy;

    /// <summary>Öffnen-Dialog für eine Projektdatei.</summary>
    public IAsyncRelayCommand OpenFileCommand { get; }

    /// <summary>Neues Projekt mit allen Einstellungen (Assistent: Name, Ordner, Tempo, Tonart, Vorlage).</summary>
    public IRelayCommand CustomProjectCommand { get; }

    /// <summary>Direkt mit einem leeren Projekt beginnen (keine Spuren, kein Assistent).</summary>
    public IAsyncRelayCommand EmptyProjectCommand { get; }

    /// <summary>Schließt die Startseite (das offene Projekt bleibt).</summary>
    public IRelayCommand CloseCommand { get; }

    /// <summary>Öffnet das neueste vorhandene Projekt.</summary>
    public IAsyncRelayCommand ContinueCommand { get; }

    /// <summary>Leert „Zuletzt geöffnet“.</summary>
    public IRelayCommand ClearRecentCommand { get; }

    /// <summary>Zeigt die Startseite mit frischen Listen.</summary>
    public void Open()
    {
        Refresh();
        WithLearningPath = Level.IsBeginner && IsLearningPathOptionVisible;
        OnPropertyChanged(nameof(IsLearningPathOptionVisible));
        OnPropertyChanged(nameof(ShowOnStartup));
        OnPropertyChanged(nameof(OpenLastProjectOnStart));
        IsOpen = true;
    }

    /// <summary>Schließt die Startseite.</summary>
    public void Close() => IsOpen = false;

    /// <summary>Beginnt mit einem leeren Projekt (keine Spuren, kein Assistent).</summary>
    public async Task StartEmptyAsync()
    {
        if (_isBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            Close();
            await _main.StartWithEmptyProjectAsync().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Legt das Projekt eines Ziels an (wie ein Klick auf die Kachel).</summary>
    public async Task ChooseAsync(StartGoal goal)
    {
        if (_isBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            bool withLearningPath = _withLearningPath && IsLearningPathOptionVisible;
            Close();
            await _main.StartWithGoalAsync(goal, withLearningPath).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Erneuert Ziele (Sprache), Zuletzt und Beispiele.</summary>
    internal void Refresh()
    {
        Dictionary<string, string> pathTitles = _main.Coach.PathChoices.ToDictionary(choice => choice.Identifier, choice => choice.Title, StringComparer.Ordinal);
        CultureInfo culture = _localizationService.CurrentCulture;
        Goals =
        [
            .. StartGoals.All.Select(definition => new StartGoalItemViewModel(
                definition,
                _localizationService[definition.TitleKey],
                _localizationService[definition.HintKey],
                _localizationService[definition.DetailKey],
                pathTitles.TryGetValue(definition.CoachPathId, out string? pathTitle) ? string.Format(culture, _localizationService["Start_LearningPathFormat"], pathTitle) : string.Empty,
                string.Format(culture, _localizationService["Start_HelpFormat"], _localizationService["HelpArticle_" + definition.HelpArticleId + "_Title"]),
                new AsyncRelayCommand(() => ChooseAsync(definition.Goal)),
                new RelayCommand(() => _main.OpenHelpArticle(definition.HelpArticleId))))
        ];
        OnPropertyChanged(nameof(Goals));

        Examples =
        [
            .. ExampleProjects.All.Select(info => new ExampleProjectItemViewModel(
                info,
                _localizationService[info.TitleKey],
                _localizationService[info.DescriptionKey],
                new RelayCommand(() =>
                {
                    Close();
                    _main.OpenExampleProject(info.Kind);
                })))
        ];
        OnPropertyChanged(nameof(Examples));
        RefreshRecent();
    }

    /// <summary>Erneuert „Zuletzt geöffnet“ (prüft, welche Dateien noch da sind).</summary>
    internal void RefreshRecent()
    {
        RecentProjects.Clear();
        foreach (RecentProjectEntry entry in _main.AppSettings.RecentProjects)
        {
            bool exists = File.Exists(entry.FilePath);
            string dateText = DateText(entry.LastOpenedUtc);
            string stateText = exists ? dateText : _localizationService["Start_RecentMissing"];
            string filePath = entry.FilePath;
            RecentProjects.Add(new RecentProjectItemViewModel(
                entry,
                exists,
                dateText,
                stateText,
                new AsyncRelayCommand(() => OpenRecentAsync(filePath), () => exists),
                new RelayCommand(() => Forget(filePath))));
        }

        ContinueProject = RecentProjects.FirstOrDefault(item => item.Exists);
        OnPropertyChanged(nameof(HasRecentProjects));
        ClearRecentCommand.NotifyCanExecuteChanged();
    }

    /// <summary>„Heute, 14:32“, „Gestern, 09:10“ oder das Datum.</summary>
    internal string DateText(DateTime utc)
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        DateTime local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Clock.LocalTimeZone);
        DateTime today = Clock.GetLocalNow().Date;
        string time = local.ToString("t", culture);
        return local.Date == today ? string.Format(culture, _localizationService["Start_DateToday"], time)
            : local.Date == today.AddDays(-1) ? string.Format(culture, _localizationService["Start_DateYesterday"], time)
            : local.ToString("d", culture);
    }

    private async Task OpenRecentAsync(string? filePath)
    {
        if (filePath is null)
        {
            return;
        }

        Close();
        if (!await _main.OpenRecentProjectAsync(filePath).ConfigureAwait(true))
        {
            Open();
        }
    }

    private async Task OpenFileAsync()
    {
        if (await _main.ChooseAndOpenProjectAsync().ConfigureAwait(true))
        {
            Close();
        }
    }

    private void Forget(string filePath)
    {
        _main.ForgetRecentProject(filePath);
        RefreshRecent();
    }

    private void ClearRecent()
    {
        _main.ClearRecentProjects();
        RefreshRecent();
    }
}
