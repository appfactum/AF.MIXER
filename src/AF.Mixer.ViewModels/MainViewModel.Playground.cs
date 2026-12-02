using AF.Mixer.Model;
using AF.Mixer.ViewModels.Projects;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Etappe 17: Spielplatz-Projekt – ein Jam-Set im Clip-Launcher, in dem nichts gespeichert werden muss. „Als Projekt
/// behalten“ macht daraus ein normales Projekt im Arbeitsordner, „Zurücksetzen“ stellt das Set wieder her.
/// </summary>
public sealed partial class MainViewModel
{
    private bool _isPlayground;

    /// <summary>True, solange das Spielplatz-Projekt offen ist.</summary>
    public bool IsPlayground
    {
        get => _isPlayground;
        private set
        {
            if (SetProperty(ref _isPlayground, value))
            {
                OnPropertyChanged(nameof(IsClipLauncherVisible));
                RebuildMainMenu();
            }
        }
    }

    /// <summary>Öffnet den Spielplatz.</summary>
    public IRelayCommand OpenPlaygroundCommand { get; private set; } = null!;

    /// <summary>Macht aus dem Spielplatz ein normales Projekt (Name, Ordner, gespeichert).</summary>
    public IRelayCommand KeepPlaygroundCommand { get; private set; } = null!;

    /// <summary>Stellt das Jam-Set wieder her.</summary>
    public IRelayCommand ResetPlaygroundCommand { get; private set; } = null!;

    /// <summary>Öffnet das Jam-Set: Clip-Launcher offen, nichts wird gespeichert.</summary>
    public void OpenPlayground()
    {
        LoadProject(PlaygroundProject.Create(key => _localizationService[key]), projectFilePath: null);
        IsPlayground = true;
        IsClipLauncherOpen = true;
        StatusText = _localizationService["Status_PlaygroundOpened"];
    }

    /// <summary>
    /// Behält den Spielplatz als Projekt: fragt nach einem Namen, legt den Ordner im Arbeitsordner an und speichert.
    /// </summary>
    public async Task KeepPlaygroundAsync()
    {
        if (!_isPlayground)
        {
            return;
        }

        string? name = _dialogService.PromptText(_localizationService["Playground_KeepTitle"], _localizationService["Playground_KeepLabel"], _localizationService["Playground_KeepDefault"]);
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        string trimmed = name.Trim();
        string folder = ProjectFolders.SuggestWorkingDirectory(ProjectsFolder, trimmed);
        for (int number = 2; Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any(); number++)
        {
            folder = ProjectFolders.SuggestWorkingDirectory(ProjectsFolder, trimmed + " " + number.ToString(_localizationService.CurrentCulture));
        }

        _project.Name = trimmed;
        _project.WorkingDirectory = folder;
        IsPlayground = false;
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(WorkingDirectoryText));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, ProjectFolders.AudioFolderName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            StatusText = _localizationService["Status_SaveFailed"] + " " + exception.Message;
            return;
        }

        _hasUnsavedChanges = true;
        await SaveProjectAsync(alwaysAskForPath: false).ConfigureAwait(true);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_PlaygroundKept"], trimmed, folder);
    }

    private void InitializePlayground()
    {
        OpenPlaygroundCommand = new RelayCommand(OpenPlayground);
        KeepPlaygroundCommand = new AsyncRelayCommand(KeepPlaygroundAsync, () => _isPlayground);
        ResetPlaygroundCommand = new RelayCommand(OpenPlayground, () => _isPlayground);
        PropertyChanged += (_, changeArguments) =>
        {
            if (changeArguments.PropertyName == nameof(IsPlayground))
            {
                KeepPlaygroundCommand.NotifyCanExecuteChanged();
                ResetPlaygroundCommand.NotifyCanExecuteChanged();
            }
        };
    }
}
