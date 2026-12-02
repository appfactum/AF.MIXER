using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Assist;

/// <summary>Ein Schritt eines Lernpfads. Erledigt ist er, wenn der Projektzustand es zeigt (oder er schon einmal erledigt war).</summary>
/// <param name="Identifier">Kennung.</param>
/// <param name="TitleKey">Titel („Pegel einstellen“).</param>
/// <param name="DetailKey">Kurze Erklärung („Sing einmal den lautesten Teil“).</param>
/// <param name="ActionKey">Text des Knopfs („Pegel-Test starten“).</param>
/// <param name="IsDone">Prüft den Projektzustand.</param>
/// <param name="Run">Führt den Schritt aus (oder hilft dabei).</param>
public sealed record LearningStepDefinition(string Identifier, string TitleKey, string DetailKey, string ActionKey, Func<bool> IsDone, Action Run);

/// <summary>Ein Lernpfad.</summary>
/// <param name="Identifier">Kennung.</param>
/// <param name="TitleKey">Titel.</param>
/// <param name="DescriptionKey">Beschreibung.</param>
/// <param name="Steps">Schritte.</param>
public sealed record LearningPathDefinition(string Identifier, string TitleKey, string DescriptionKey, IReadOnlyList<LearningStepDefinition> Steps);

/// <summary>Ein Schritt in der Checkliste der Coach-Karte.</summary>
public sealed class LearningStepViewModel : ObservableObject
{
    internal LearningStepViewModel(int number, string title, string detail, bool isDone, bool isCurrent)
    {
        Number = number;
        Title = title;
        Detail = detail;
        IsDone = isDone;
        IsCurrent = isCurrent;
    }

    /// <summary>Nummer (1 …).</summary>
    public int Number { get; }

    /// <summary>Titel.</summary>
    public string Title { get; }

    /// <summary>Erklärung.</summary>
    public string Detail { get; }

    /// <summary>Erledigt (Haken).</summary>
    public bool IsDone { get; }

    /// <summary>Aktueller Schritt (gefüllter Kreis mit Ziffer).</summary>
    public bool IsCurrent { get; }

    /// <summary>Offen (Kreisrahmen).</summary>
    public bool IsOpen => !IsDone && !IsCurrent;
}

/// <summary>Auswahl eines Lernpfads.</summary>
/// <param name="Identifier">Kennung.</param>
/// <param name="Title">Titel.</param>
/// <param name="Description">Beschreibung.</param>
/// <param name="ProgressText">„3 von 7 erledigt“.</param>
public sealed record LearningPathChoice(string Identifier, string Title, string Description, string ProgressText);

/// <summary>
/// Coach: Lernpfade mit dem nächsten sinnvollen Schritt (Karte mit höchstens vier Schritten und genau einem Knopf). Die
/// Schritte prüfen den echten Projektzustand und haken sich selbst ab; der Fortschritt wird in den Einstellungen gemerkt.
/// </summary>
public sealed class CoachViewModel : ObservableObject
{
    private const int VisibleStepCount = 4;

    private readonly ILocalizationService _localizationService;
    private readonly Func<LearningState> _learning;
    private readonly Action _learningChanged;
    private readonly Func<bool> _isOffered;
    private IReadOnlyList<LearningPathDefinition> _paths = [];
    private IReadOnlyList<LearningStepViewModel> _visibleSteps = [];
    private LearningStepDefinition? _currentStep;

    /// <summary>Erzeugt den Coach.</summary>
    public CoachViewModel(ILocalizationService localizationService, Func<LearningState> learning, Action learningChanged, Func<bool> isOffered)
    {
        _localizationService = localizationService;
        _learning = learning;
        _learningChanged = learningChanged;
        _isOffered = isOffered;
        RunStepCommand = new RelayCommand(() => _currentStep?.Run());
        StartPathCommand = new RelayCommand<LearningPathChoice>(choice =>
        {
            if (choice is not null)
            {
                _learning().ActivePath = choice.Identifier;
                _learningChanged();
                Refresh();
            }
        });
        ChoosePathCommand = new RelayCommand(() =>
        {
            _learning().ActivePath = string.Empty;
            _learningChanged();
            Refresh();
        });
        RestartPathCommand = new RelayCommand(() =>
        {
            if (ActivePath is LearningPathDefinition path)
            {
                _learning().Progress.Remove(path.Identifier);
                _learningChanged();
                Refresh();
            }
        });
        _localizationService.CultureChanged += (_, _) => Refresh();
    }

    /// <summary>Die Pfade (vom Hauptfenster gesetzt, sie brauchen dessen Zustand).</summary>
    public IReadOnlyList<LearningPathDefinition> Paths
    {
        get => _paths;
        set
        {
            _paths = value;
            Refresh();
        }
    }

    /// <summary>True, wenn Lernpfade angeboten werden.</summary>
    public bool IsEnabled => _isOffered();

    /// <summary>Gewählter Pfad.</summary>
    public LearningPathDefinition? ActivePath => _paths.FirstOrDefault(path => path.Identifier == _learning().ActivePath);

    /// <summary>True, wenn ein Pfad läuft (Karte statt Auswahl).</summary>
    public bool HasActivePath => IsEnabled && ActivePath is not null;

    /// <summary>True, wenn die Pfadauswahl gezeigt wird.</summary>
    public bool IsChoosingPath => IsEnabled && ActivePath is null;

    /// <summary>Auswahl der Pfade mit Fortschritt.</summary>
    public IReadOnlyList<LearningPathChoice> PathChoices => [.. _paths.Select(path => new LearningPathChoice(
        path.Identifier,
        _localizationService[path.TitleKey],
        _localizationService[path.DescriptionKey],
        string.Format(_localizationService.CurrentCulture, _localizationService["Coach_PathProgress"], path.Steps.Count(step => IsStepDone(path, step)), path.Steps.Count)))];

    /// <summary>Titel des Pfads („Dein erster Song“).</summary>
    public string PathTitle => ActivePath is { } path ? _localizationService[path.TitleKey] : string.Empty;

    /// <summary>„Schritt 3 von 7“.</summary>
    public string StepCounterText { get; private set; } = string.Empty;

    /// <summary>Titel des aktuellen Schritts.</summary>
    public string CurrentStepTitle => _currentStep is { } step ? _localizationService[step.TitleKey] : _localizationService["Coach_AllDone"];

    /// <summary>Text des Knopfs.</summary>
    public string CurrentActionText => _currentStep is { } step ? _localizationService[step.ActionKey] : string.Empty;

    /// <summary>True, wenn alle Schritte erledigt sind.</summary>
    public bool IsPathComplete => HasActivePath && _currentStep is null;

    /// <summary>True mit aktuellem Schritt.</summary>
    public bool HasCurrentStep => _currentStep is not null;

    /// <summary>Höchstens vier Schritte rund um den aktuellen.</summary>
    public IReadOnlyList<LearningStepViewModel> VisibleSteps
    {
        get => _visibleSteps;
        private set => SetProperty(ref _visibleSteps, value);
    }

    /// <summary>Aktuellen Schritt ausführen.</summary>
    public IRelayCommand RunStepCommand { get; }

    /// <summary>Pfad beginnen (Parameter: Auswahl).</summary>
    public IRelayCommand<LearningPathChoice> StartPathCommand { get; }

    /// <summary>Zur Pfadauswahl.</summary>
    public IRelayCommand ChoosePathCommand { get; }

    /// <summary>Pfad neu beginnen.</summary>
    public IRelayCommand RestartPathCommand { get; }

    /// <summary>Prüft alle Schritte (etwa jede Sekunde und nach Änderungen).</summary>
    public void Refresh()
    {
        LearningPathDefinition? path = ActivePath;
        if (path is null || !IsEnabled)
        {
            _currentStep = null;
            VisibleSteps = [];
            StepCounterText = string.Empty;
        }
        else
        {
            List<bool> done = [.. path.Steps.Select(step => IsStepDone(path, step))];
            int currentIndex = done.IndexOf(false);
            _currentStep = currentIndex >= 0 ? path.Steps[currentIndex] : null;
            int focusIndex = currentIndex >= 0 ? currentIndex : path.Steps.Count - 1;
            int firstVisible = Math.Clamp(focusIndex - 1, 0, Math.Max(0, path.Steps.Count - VisibleStepCount));
            VisibleSteps = [.. path.Steps.Skip(firstVisible).Take(VisibleStepCount).Select((step, offset) => new LearningStepViewModel(
                firstVisible + offset + 1,
                _localizationService[step.TitleKey],
                _localizationService[step.DetailKey],
                done[firstVisible + offset],
                firstVisible + offset == currentIndex))];
            StepCounterText = currentIndex >= 0
                ? string.Format(_localizationService.CurrentCulture, _localizationService["Coach_StepCounter"], currentIndex + 1, path.Steps.Count)
                : string.Format(_localizationService.CurrentCulture, _localizationService["Coach_PathProgress"], path.Steps.Count, path.Steps.Count);
        }

        OnPropertyChanged(nameof(IsEnabled));
        OnPropertyChanged(nameof(ActivePath));
        OnPropertyChanged(nameof(HasActivePath));
        OnPropertyChanged(nameof(IsChoosingPath));
        OnPropertyChanged(nameof(PathChoices));
        OnPropertyChanged(nameof(PathTitle));
        OnPropertyChanged(nameof(StepCounterText));
        OnPropertyChanged(nameof(CurrentStepTitle));
        OnPropertyChanged(nameof(CurrentActionText));
        OnPropertyChanged(nameof(IsPathComplete));
        OnPropertyChanged(nameof(HasCurrentStep));
    }

    // Erledigt = schon einmal erledigt (gemerkt) oder jetzt am Projekt erkennbar; neu Erledigtes wird gemerkt.
    private bool IsStepDone(LearningPathDefinition path, LearningStepDefinition step)
    {
        LearningState learning = _learning();
        if (learning.Progress.TryGetValue(path.Identifier, out List<string>? done) && done.Contains(step.Identifier))
        {
            return true;
        }

        bool isDone;
        try
        {
            isDone = step.IsDone();
        }
        catch (InvalidOperationException)
        {
            isDone = false;
        }

        if (isDone)
        {
            if (!learning.Progress.TryGetValue(path.Identifier, out List<string>? list))
            {
                list = [];
                learning.Progress[path.Identifier] = list;
            }

            list.Add(step.Identifier);
            _learningChanged();
        }

        return isDone;
    }
}
