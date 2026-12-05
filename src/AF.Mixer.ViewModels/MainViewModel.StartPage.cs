using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Projects;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Start;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Startseite „Was möchtest du machen?“ und „Zuletzt geöffnet“ (Etappe 17, A5).</summary>
public sealed partial class MainViewModel
{
    private static readonly string[] StemColorTokens = ["track-red", "track-orange", "track-amber", "track-green", "track-teal", "track-blue", "track-violet"];

    /// <summary>Startseite.</summary>
    public StartPageViewModel StartPage { get; private set; } = null!;

    /// <summary>Neues Projekt mit allen Einstellungen (Assistent).</summary>
    public IRelayCommand NewCustomProjectCommand { get; private set; } = null!;

    /// <summary>Leert „Zuletzt geöffnet“.</summary>
    public IRelayCommand ClearRecentProjectsCommand { get; private set; } = null!;

    /// <summary>
    /// Beim Programmstart ohne Projektdatei: erst die Ersteinrichtung; danach auf Wunsch das letzte Projekt (Experte),
    /// sonst die Startseite, wenn sie nicht abgeschaltet ist.
    /// </summary>
    public void OpenStartupScreens()
    {
        if (!_settings.IsFirstRunCompleted)
        {
            FirstRun.Open();
            return;
        }

        if (_settings.OpenLastProjectOnStart && _settings.RecentProjects.FirstOrDefault(entry => File.Exists(entry.FilePath)) is RecentProjectEntry last)
        {
            _ = OpenProjectFileAsync(last.FilePath);
            return;
        }

        if (_settings.ShowStartPage)
        {
            StartPage.Open();
        }
    }

    /// <summary>Öffnet den Assistenten für ein neues Projekt (Name, Ordner, Tempo, Tonart, Vorlage).</summary>
    internal void OpenNewProjectWizard()
    {
        StartPage.Close();
        ProjectSettings.OpenForNewProject();
    }

    /// <summary>Öffnet einen Artikel im Hilfe-Center.</summary>
    internal void OpenHelpArticle(string articleId)
    {
        HelpCenter.ShowArticle(articleId);
        _dialogService.ShowHelpCenter(HelpCenter);
    }

    /// <summary>
    /// Ein Klick auf ein Ziel: Projekt aus der Vorlage im eigenen Ordner anlegen, Ansicht öffnen, das Ziel vorbereiten
    /// (Pads-Editor, Aufnahme bereit, Spuren laden) und auf Wunsch den passenden Lernpfad starten.
    /// </summary>
    internal async Task StartWithGoalAsync(StartGoal goal, bool withLearningPath)
    {
        StartGoalDefinition definition = StartGoals.For(goal);
        await SaveBeforeLeavingAsync().ConfigureAwait(true);
        if (goal == StartGoal.Play)
        {
            OpenPlayground();
        }
        else
        {
            await CreateGoalProjectAsync(definition).ConfigureAwait(true);
        }

        ActiveView = definition.View;
        switch (goal)
        {
            case StartGoal.Beat when Tracks.FirstOrDefault(track => track.IsDrumTrack) is TrackViewModel drums:
                SelectTrack(drums);
                OpenInstrumentEditor(drums);
                break;
            case StartGoal.Record:
                IsMetronomeEnabled = true;
                if (Tracks.FirstOrDefault(track => track.IsRecordArmed) is TrackViewModel vocals)
                {
                    SelectTrack(vocals);
                }

                StatusText = _localizationService["Start_RecordReady"];
                break;
            case StartGoal.MixMaster:
                await ImportMixStemsAsync().ConfigureAwait(true);
                break;
            default:
                break;
        }

        if (withLearningPath && definition.CoachPathId.Length > 0)
        {
            StartCoachPath(definition.CoachPathId);
        }
    }

    /// <summary>
    /// Startet direkt mit einem leeren Projekt (keine Spuren, 120 BPM, 4/4, C-Dur) im Arbeitsordner – ohne Ziel und ohne
    /// Assistent. Ein offenes Projekt mit Ordner wird vorher gesichert.
    /// </summary>
    internal async Task StartWithEmptyProjectAsync()
    {
        await SaveBeforeLeavingAsync().ConfigureAwait(true);
        await createProjectInWorkingFolderAsync(ProjectPurpose.Mixing, _localizationService["Project_EmptyName"]).ConfigureAwait(true);
        ActiveView = WorkspaceView.Arrangement;
    }

    /// <summary>Öffnet ein Projekt aus „Zuletzt geöffnet“; fehlt die Datei, verschwindet der Eintrag.</summary>
    /// <returns>True, wenn das Projekt geladen wurde.</returns>
    public async Task<bool> OpenRecentProjectAsync(string filePath)
    {
        if (!File.Exists(filePath))
        {
            ForgetRecentProject(filePath);
            StatusText = _localizationService["Start_RecentMissing"] + ": " + filePath;
            return false;
        }

        await SaveBeforeLeavingAsync().ConfigureAwait(true);
        return await OpenProjectFileAsync(filePath).ConfigureAwait(true);
    }

    /// <summary>Öffnen-Dialog; true, wenn ein Projekt geladen wurde.</summary>
    internal async Task<bool> ChooseAndOpenProjectAsync()
    {
        string? selectedFilePath = _fileDialogService.ShowOpenProjectDialog();
        if (selectedFilePath is null)
        {
            return false;
        }

        await SaveBeforeLeavingAsync().ConfigureAwait(true);
        return await OpenProjectFileAsync(selectedFilePath).ConfigureAwait(true);
    }

    /// <summary>Merkt ein geöffnetes oder gespeichertes Projekt in „Zuletzt geöffnet“.</summary>
    internal void RememberRecentProject(string filePath, string? name = null)
    {
        if (_isPlayground || string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        RecentProjectList.Remember(_settings.RecentProjects, filePath, name ?? _project.Name, StartPage.Clock.GetUtcNow().UtcDateTime);
        SaveSettings();
    }

    /// <summary>Entfernt ein Projekt aus „Zuletzt geöffnet“.</summary>
    internal void ForgetRecentProject(string filePath)
    {
        if (RecentProjectList.Forget(_settings.RecentProjects, filePath))
        {
            SaveSettings();
        }
    }

    /// <summary>Leert „Zuletzt geöffnet“.</summary>
    internal void ClearRecentProjects()
    {
        if (_settings.RecentProjects.Count > 0)
        {
            _settings.RecentProjects.Clear();
            SaveSettings();
            StartPage.RefreshRecent();
        }
    }

    private void InitializeStartPage()
    {
        StartPage = new StartPageViewModel(this, _localizationService);
        NewCustomProjectCommand = new RelayCommand(OpenNewProjectWizard);
        ClearRecentProjectsCommand = new RelayCommand(ClearRecentProjects);
    }

    /// <summary>
    /// Menü „Zuletzt verwendete“: bis zu zehn Projekte, bei jedem Öffnen neu, fehlende Dateien ausgegraut. Die Einträge
    /// sind nummeriert (Ziffer als Zugriffstaste); gleichnamige Projekte tragen ihren Ordner dahinter.
    /// </summary>
    private MenuEntryViewModel RecentProjectsSubmenu()
        => MenuEntryViewModel.DynamicSubmenu(_localizationService["Menu_Recent"], RecentProjectMenuEntries, "Help_Recent");

    private IEnumerable<MenuEntryViewModel> RecentProjectMenuEntries()
    {
        if (_settings.RecentProjects.Count == 0)
        {
            yield return MenuEntryViewModel.Item(_localizationService["Menu_RecentEmpty"], new RelayCommand(() => { }, () => false));
            yield break;
        }

        List<RecentProjectEntry> entries = [.. _settings.RecentProjects.Take(RecentProjectList.MaximumCount)];
        List<string> names = [.. entries.Select(entry => entry.Name.Length > 0 ? entry.Name : Path.GetFileNameWithoutExtension(entry.FilePath))];
        for (int index = 0; index < entries.Count; index++)
        {
            string filePath = entries[index].FilePath;
            string name = names[index];
            if (names.Count(other => string.Equals(other, name, StringComparison.OrdinalIgnoreCase)) > 1
                && Path.GetFileName(Path.GetDirectoryName(filePath)) is { Length: > 0 } folder)
            {
                name += " – " + folder;
            }

            yield return MenuEntryViewModel.Item(RecentMenuTitle(index + 1, name), new AsyncRelayCommand(() => OpenRecentProjectAsync(filePath), () => File.Exists(filePath)));
        }

        yield return MenuEntryViewModel.Separator();
        yield return MenuEntryViewModel.Item(_localizationService["Menu_RecentClear"], ClearRecentProjectsCommand);
    }

    // „_1  Name“ … „1_0  Name“: Die Ziffer ist die Zugriffstaste; Unterstriche im Namen bleiben sichtbar (im Menü
    // stünde ein einzelner Unterstrich sonst für eine Zugriffstaste).
    private static string RecentMenuTitle(int number, string name)
    {
        string digits = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return digits[..^1] + "_" + digits[^1..] + "  " + name.Replace("_", "__", StringComparison.Ordinal);
    }

    /// <summary>Speichert ein Projekt mit Ordner, bevor ein anderes geladen wird (Spielplatz und Beispiele nicht).</summary>
    private async Task SaveBeforeLeavingAsync()
    {
        if (_hasUnsavedChanges && !_isPlayground && ProjectFolders.HasWorkingDirectory(_project))
        {
            await SaveProjectAsync(alwaysAskForPath: false).ConfigureAwait(true);
        }
    }

    /// <summary>Legt das Projekt eines Ziels im Arbeitsordner an („Neuer Beat“, „Neuer Beat 2“ …).</summary>
    private Task CreateGoalProjectAsync(StartGoalDefinition definition)
        => createProjectInWorkingFolderAsync(definition.Purpose, _localizationService[definition.ProjectNameKey]);

    /// <summary>Legt ein Projekt aus einer Vorlage im Arbeitsordner an, lädt und speichert es.</summary>
    private async Task createProjectInWorkingFolderAsync(ProjectPurpose purpose, string baseName)
    {
        (string name, string folder) = UniqueProjectLocation(baseName);
        ProjectDocument project = ProjectTemplates.Create(purpose, name, _localizationService.CurrentCulture);
        project.WorkingDirectory = folder;
        if (_audioOutputService.InputChannelNames.Count < 2)
        {
            // Nur ein Eingang: alle Aufnahmespuren hören auf Eingang 1.
            foreach (TrackDefinition track in project.Tracks.Where(track => track.InstrumentKind == InstrumentKind.Audio))
            {
                track.AudioInputChannel = 0;
            }
        }

        LoadProject(project, projectFilePath: null);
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
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_ProjectCreated"], name, folder);
    }

    /// <summary>Name und leerer Ordner im Arbeitsordner; bei Bedarf mit Nummer („Neuer Beat 2“).</summary>
    private (string Name, string Folder) UniqueProjectLocation(string baseName)
    {
        string name = baseName.Trim();
        string folder = ProjectFolders.SuggestWorkingDirectory(ProjectsFolder, name);
        for (int number = 2; Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any(); number++)
        {
            name = baseName.Trim() + " " + number.ToString(_localizationService.CurrentCulture);
            folder = ProjectFolders.SuggestWorkingDirectory(ProjectsFolder, name);
        }

        return (name, folder);
    }

    /// <summary>
    /// Mischen und Mastern: fertige Spuren wählen und je Datei eine Audiospur anlegen – ab Takt 1, in Originallänge (ohne
    /// Time-Stretch), ein Schritt im Verlauf.
    /// </summary>
    private async Task ImportMixStemsAsync()
    {
        IReadOnlyList<string> files = _fileDialogService.ShowOpenAudioFilesDialog(_localizationService["Start_MixChooseFiles"]);
        if (files.Count == 0)
        {
            StatusText = _localizationService["Start_MixNoFiles"];
            return;
        }

        List<(string Path, double Seconds)> stems = [];
        int failedCount = 0;
        foreach (string file in files)
        {
            try
            {
                AudioSource source = await Task.Run(() => AudioSourceCache.Shared.Load(file)).ConfigureAwait(true);
                stems.Add((file, source.DurationSeconds));
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                failedCount++;
            }
        }

        if (stems.Count > 0)
        {
            double tempo = _project.TempoBeatsPerMinute;
            int firstIndex = _project.Tracks.Count;
            ChangeStructure("Edit_ImportStems", () =>
            {
                for (int index = 0; index < stems.Count; index++)
                {
                    (string path, double seconds) = stems[index];
                    string name = Path.GetFileNameWithoutExtension(path);
                    _project.Tracks.Add(new TrackDefinition
                    {
                        Name = name,
                        InstrumentKind = InstrumentKind.Audio,
                        ColorToken = StemColorTokens[index % StemColorTokens.Length],
                        VolumeDecibels = 0.0,
                        AudioInputChannel = -1,
                        Clips =
                        [
                            new MidiClipDefinition
                            {
                                Name = name,
                                StartBeat = 0.0,
                                LengthBeats = Math.Max(0.25, seconds * tempo / 60.0),
                                Audio = new AudioClipContent
                                {
                                    Takes = [new AudioTakeDefinition { Name = name, FilePath = path }],
                                    IsWarped = false,
                                    SourceTempoBeatsPerMinute = tempo,
                                },
                            },
                        ],
                    });
                }
            }, () => firstIndex);
        }

        StatusText = failedCount == 0
            ? string.Format(_localizationService.CurrentCulture, _localizationService["Start_MixImported"], stems.Count)
            : string.Format(_localizationService.CurrentCulture, _localizationService["Start_MixSomeFailed"], stems.Count, failedCount);
    }
}
