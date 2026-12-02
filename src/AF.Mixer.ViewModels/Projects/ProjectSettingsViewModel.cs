using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Projects;

/// <summary>Eine Auswahl (Taktart, Grundton) für die Projekt-Einstellungen.</summary>
/// <param name="Title">Angezeigter Text.</param>
/// <param name="Value">Wert (Zähler·100 + Nenner bzw. Tonhöhenklasse).</param>
public sealed record ProjectChoice(string Title, int Value);

/// <summary>
/// Projekt-Einstellungen: als Assistent für ein neues Projekt (Name und Arbeitsverzeichnis → Tempo, Taktart, Tonart →
/// Vorlage) und später als eine Seite zum Ändern (Menü „Projekt → Projekt-Einstellungen …“, Klick auf Tempo/Tonart).
/// </summary>
public sealed class ProjectSettingsViewModel : ObservableObject
{
    /// <summary>Kleinstes Tempo.</summary>
    public const double MinimumTempo = 20.0;

    /// <summary>Größtes Tempo.</summary>
    public const double MaximumTempo = 300.0;

    private const int WizardStepCount = 3;
    private static readonly (int Numerator, int Denominator)[] TimeSignatures = [(2, 4), (3, 4), (4, 4), (5, 4), (6, 8), (7, 8), (9, 8), (12, 8)];

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private readonly IFileDialogService _fileDialogService;
    private bool _isOpen;
    private bool _isNewProject;
    private int _stepIndex;
    private string _name = string.Empty;
    private string _workingDirectory = string.Empty;
    private bool _isFolderChosenByUser;
    private string _tempoText = "120";
    private int _timeSignature = 404;
    private int _keyRoot;
    private bool _isMinor;
    private ProjectPurpose _purpose = ProjectPurpose.Empty;

    /// <summary>Erzeugt die Projekt-Einstellungen.</summary>
    public ProjectSettingsViewModel(MainViewModel main, ILocalizationService localizationService, IFileDialogService fileDialogService)
    {
        _main = main;
        _localizationService = localizationService;
        _fileDialogService = fileDialogService;
        BrowseFolderCommand = new RelayCommand(BrowseFolder);
        NextCommand = new RelayCommand(Next, () => CanContinue);
        BackCommand = new RelayCommand(() => StepIndex--, () => _isNewProject && _stepIndex > 0);
        CancelCommand = new RelayCommand(() => IsOpen = false);
        SetPurposeCommand = new RelayCommand<ProjectPurpose>(purpose => Purpose = purpose);
        SetMajorCommand = new RelayCommand(() => IsMinor = false);
        SetMinorCommand = new RelayCommand(() => IsMinor = true);
        SetTimeSignatureCommand = new RelayCommand<int>(value => TimeSignature = value);
        SetKeyRootCommand = new RelayCommand<int>(value => KeyRoot = value);
    }

    /// <summary>Sichtbar.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    /// <summary>Assistent für ein neues Projekt (sonst: Einstellungen des offenen Projekts ändern).</summary>
    public bool IsNewProject
    {
        get => _isNewProject;
        private set
        {
            if (SetProperty(ref _isNewProject, value))
            {
                RaiseStepChanged();
            }
        }
    }

    /// <summary>Schritt des Assistenten (0 … 2).</summary>
    public int StepIndex
    {
        get => _stepIndex;
        private set
        {
            if (SetProperty(ref _stepIndex, Math.Clamp(value, 0, WizardStepCount - 1)))
            {
                RaiseStepChanged();
            }
        }
    }

    /// <summary>Titel oben („Neues Projekt“ bzw. „Projekt-Einstellungen“).</summary>
    public string Title => _localizationService[_isNewProject ? "ProjectSettings_NewTitle" : "ProjectSettings_Title"];

    /// <summary>„Schritt 2 von 3“ (nur Assistent).</summary>
    public string StepText => _isNewProject ? string.Format(_localizationService.CurrentCulture, _localizationService["FirstRun_StepFormat"], _stepIndex + 1, WizardStepCount) : string.Empty;

    /// <summary>Teil „Name und Ordner“ sichtbar.</summary>
    public bool IsFolderPartVisible => !_isNewProject || _stepIndex == 0;

    /// <summary>Teil „Tempo, Taktart, Tonart“ sichtbar.</summary>
    public bool IsMusicPartVisible => !_isNewProject || _stepIndex == 1;

    /// <summary>Teil „Vorlage“ sichtbar (nur beim neuen Projekt).</summary>
    public bool IsTemplatePartVisible => _isNewProject && _stepIndex == 2;

    /// <summary>Beschriftung des Hauptknopfs.</summary>
    public string NextText => _localizationService[!_isNewProject ? "ProjectSettings_Apply" : _stepIndex == WizardStepCount - 1 ? "ProjectSettings_Create" : "FirstRun_Next"];

    /// <summary>Projektname.</summary>
    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value ?? string.Empty))
            {
                // Solange der Ordner nicht selbst gewählt wurde, folgt er dem Namen (eigener Ordner je Projekt).
                if (_isNewProject && !_isFolderChosenByUser)
                {
                    SetWorkingDirectory(ProjectFolders.SuggestWorkingDirectory(_main.ProjectsFolder, _name), chosenByUser: false);
                }

                RaiseValidity();
            }
        }
    }

    /// <summary>Arbeitsverzeichnis.</summary>
    public string WorkingDirectory
    {
        get => _workingDirectory;
        set => SetWorkingDirectory(value ?? string.Empty, chosenByUser: true);
    }

    /// <summary>„Projektdatei, Aufnahmen (Audio) und Exporte (Export) landen in …“.</summary>
    public string FolderHintText => _workingDirectory.Length == 0 ? string.Empty
        : string.Format(_localizationService.CurrentCulture, _localizationService["ProjectSettings_FolderHint"], ProjectFolders.SafeName(_name) + ProjectSerializer.FileExtension, ProjectFolders.AudioFolderName, ProjectFolders.ExportFolderName);

    /// <summary>Warnung, wenn im gewählten Ordner schon ein Projekt gleichen Namens liegt.</summary>
    public string FolderWarningText
    {
        get
        {
            if (_workingDirectory.Length == 0)
            {
                return _localizationService["ProjectSettings_FolderMissing"];
            }

            string path = Path.Combine(_workingDirectory, ProjectFolders.SafeName(_name) + ProjectSerializer.FileExtension);
            bool isOtherFile = _isNewProject || !string.Equals(Path.GetFullPath(path), _main.ProjectFilePath is string current ? Path.GetFullPath(current) : string.Empty, StringComparison.OrdinalIgnoreCase);
            return isOtherFile && File.Exists(path) ? string.Format(_localizationService.CurrentCulture, _localizationService["ProjectSettings_FolderExists"], Path.GetFileName(path)) : string.Empty;
        }
    }

    /// <summary>True, wenn eine Warnung zum Ordner angezeigt wird.</summary>
    public bool HasFolderWarning => FolderWarningText.Length > 0;

    /// <summary>Tempo als Text (Eingabe).</summary>
    public string TempoText
    {
        get => _tempoText;
        set
        {
            if (SetProperty(ref _tempoText, value ?? string.Empty))
            {
                RaiseValidity();
            }
        }
    }

    /// <summary>Gültiges Tempo oder null.</summary>
    public double? Tempo => double.TryParse(_tempoText.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double tempo) && tempo is >= MinimumTempo and <= MaximumTempo ? tempo : null;

    /// <summary>„20 bis 300 BPM“, wenn die Eingabe ungültig ist.</summary>
    public string TempoErrorText => Tempo is null ? string.Format(_localizationService.CurrentCulture, _localizationService["ProjectSettings_TempoRange"], MinimumTempo, MaximumTempo) : string.Empty;

    /// <summary>Taktarten zur Auswahl.</summary>
    public IReadOnlyList<ProjectChoice> TimeSignatureChoices { get; } = [.. TimeSignatures.Select(signature => new ProjectChoice(signature.Numerator + "/" + signature.Denominator, (signature.Numerator * 100) + signature.Denominator))];

    /// <summary>Gewählte Taktart (Zähler·100 + Nenner).</summary>
    public int TimeSignature
    {
        get => _timeSignature;
        set => SetProperty(ref _timeSignature, value);
    }

    /// <summary>Grundtöne zur Auswahl.</summary>
    public IReadOnlyList<ProjectChoice> KeyRootChoices => [.. Enumerable.Range(0, 12).Select(root => new ProjectChoice(KeyNameFormatter.Format(root, _isMinor, _localizationService.CurrentCulture), root))];

    /// <summary>Grundton (0 = C).</summary>
    public int KeyRoot
    {
        get => _keyRoot;
        set => SetProperty(ref _keyRoot, Math.Clamp(value, 0, 11));
    }

    /// <summary>Moll statt Dur.</summary>
    public bool IsMinor
    {
        get => _isMinor;
        set
        {
            if (SetProperty(ref _isMinor, value))
            {
                OnPropertyChanged(nameof(KeyRootChoices));
                OnPropertyChanged(nameof(KeyRoot));
                OnPropertyChanged(nameof(IsMajor));
            }
        }
    }

    /// <summary>Dur (Gegenteil von <see cref="IsMinor"/>; für die Anzeige).</summary>
    public bool IsMajor => !_isMinor;

    /// <summary>Vorlage des neuen Projekts.</summary>
    public ProjectPurpose Purpose
    {
        get => _purpose;
        set => SetProperty(ref _purpose, value);
    }

    /// <summary>Alle Eingaben gültig.</summary>
    public bool CanContinue => _name.Trim().Length > 0 && _workingDirectory.Length > 0 && Tempo is not null;

    /// <summary>Ordner wählen.</summary>
    public IRelayCommand BrowseFolderCommand { get; }

    /// <summary>Weiter, Projekt anlegen bzw. übernehmen.</summary>
    public IRelayCommand NextCommand { get; }

    /// <summary>Zurück.</summary>
    public IRelayCommand BackCommand { get; }

    /// <summary>Abbrechen.</summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>Vorlage wählen.</summary>
    public IRelayCommand<ProjectPurpose> SetPurposeCommand { get; }

    /// <summary>Dur wählen.</summary>
    public IRelayCommand SetMajorCommand { get; }

    /// <summary>Moll wählen.</summary>
    public IRelayCommand SetMinorCommand { get; }

    /// <summary>Taktart wählen (Zähler·100 + Nenner).</summary>
    public IRelayCommand<int> SetTimeSignatureCommand { get; }

    /// <summary>Grundton wählen.</summary>
    public IRelayCommand<int> SetKeyRootCommand { get; }

    /// <summary>Öffnet den Assistenten für ein neues Projekt.</summary>
    public void OpenForNewProject()
    {
        IsNewProject = true;
        StepIndex = 0;
        _isFolderChosenByUser = false;
        _name = _localizationService["Project_UntitledName"];
        OnPropertyChanged(nameof(Name));
        SetWorkingDirectory(UniqueFolder(ProjectFolders.SuggestWorkingDirectory(_main.ProjectsFolder, _name)), chosenByUser: false);
        TempoText = "120";
        TimeSignature = 404;
        IsMinor = false;
        KeyRoot = 0;
        Purpose = ProjectPurpose.Empty;
        RaiseValidity();
        IsOpen = true;
    }

    /// <summary>Öffnet die Einstellungen des offenen Projekts.</summary>
    public void OpenForCurrentProject(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        IsNewProject = false;
        StepIndex = 0;
        _isFolderChosenByUser = true;
        _name = project.Name;
        OnPropertyChanged(nameof(Name));

        // Ältere Projekte ohne Arbeitsverzeichnis: Ordner der Projektdatei vorschlagen (bzw. neuen Ordner).
        string folder = project.WorkingDirectory.Length > 0 ? project.WorkingDirectory
            : _main.ProjectFilePath is string path ? Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty
            : ProjectFolders.SuggestWorkingDirectory(_main.ProjectsFolder, project.Name);
        SetWorkingDirectory(folder, chosenByUser: true);
        TempoText = project.TempoBeatsPerMinute.ToString("0.##", CultureInfo.InvariantCulture);
        TimeSignature = (project.TimeSignatureNumerator * 100) + project.TimeSignatureDenominator;
        IsMinor = project.KeyIsMinor;
        KeyRoot = project.KeyRootPitchClass;
        RaiseValidity();
        IsOpen = true;
    }

    /// <summary>Schreibt die Eingaben in ein Projekt (Tempo, Taktart, Tonart, Name, Ordner).</summary>
    public void ApplyTo(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        project.Name = _name.Trim();
        project.WorkingDirectory = _workingDirectory;
        project.TempoBeatsPerMinute = Tempo ?? project.TempoBeatsPerMinute;
        project.TimeSignatureNumerator = _timeSignature / 100;
        project.TimeSignatureDenominator = _timeSignature % 100;
        project.KeyRootPitchClass = _keyRoot;
        project.KeyIsMinor = _isMinor;
    }

    private void Next()
    {
        if (!CanContinue)
        {
            return;
        }

        if (_isNewProject && _stepIndex < WizardStepCount - 1)
        {
            StepIndex++;
            return;
        }

        IsOpen = false;
        if (_isNewProject)
        {
            _main.CreateProjectFromSettings(this);
        }
        else
        {
            _main.ApplyProjectSettings(this);
        }
    }

    private void BrowseFolder()
    {
        if (_fileDialogService.ShowFolderDialog(_localizationService["ProjectSettings_ChooseFolder"], _workingDirectory) is string folder)
        {
            // Im Assistenten: gewählter Ordner ist der Elternordner, wenn er schon Dateien hat (eigener Unterordner je Projekt).
            bool isEmptyOrMissing = !Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any();
            WorkingDirectory = _isNewProject && !isEmptyOrMissing ? Path.Combine(folder, ProjectFolders.SafeName(_name)) : folder;
        }
    }

    private void SetWorkingDirectory(string folder, bool chosenByUser)
    {
        _isFolderChosenByUser |= chosenByUser;
        if (SetProperty(ref _workingDirectory, folder, nameof(WorkingDirectory)))
        {
            RaiseValidity();
        }
    }

    private static string UniqueFolder(string folder)
    {
        string candidate = folder;
        for (int number = 2; Directory.Exists(candidate) && Directory.EnumerateFileSystemEntries(candidate).Any() && number < 1_000; number++)
        {
            candidate = folder + " " + number.ToString(CultureInfo.InvariantCulture);
        }

        return candidate;
    }

    private void RaiseValidity()
    {
        OnPropertyChanged(nameof(FolderHintText));
        OnPropertyChanged(nameof(FolderWarningText));
        OnPropertyChanged(nameof(HasFolderWarning));
        OnPropertyChanged(nameof(Tempo));
        OnPropertyChanged(nameof(TempoErrorText));
        OnPropertyChanged(nameof(CanContinue));
        NextCommand.NotifyCanExecuteChanged();
    }

    private void RaiseStepChanged()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(StepText));
        OnPropertyChanged(nameof(IsFolderPartVisible));
        OnPropertyChanged(nameof(IsMusicPartVisible));
        OnPropertyChanged(nameof(IsTemplatePartVisible));
        OnPropertyChanged(nameof(NextText));
        BackCommand.NotifyCanExecuteChanged();
    }
}
