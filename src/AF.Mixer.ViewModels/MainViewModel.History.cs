using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Projects;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Etappe 17: Verlauf als Zeitleiste und Projekt-Zeitreise. Strukturänderungen (Spuren, Busse, Routing) sind jetzt
/// Rückgängig-Schritte: Sie merken sich den ganzen Projektstand vorher und nachher. Vor jedem Neuaufbau werden die
/// übrigen Schritte in solche Zustandsschritte umgewandelt, damit der Verlauf den Neuaufbau übersteht.
/// </summary>
public sealed partial class MainViewModel
{
    /// <summary>So viele der letzten Schritte bleiben beim Einfrieren einzeln.</summary>
    internal const int MaximumSeparateFrozenSteps = 30;

    private ProjectStateSnapshot? _historyCheckpoint;
    private bool _keepHistoryOnLoad;
    private bool _isApplyingHistoryState;
    private bool _isHistoryJump;
    private ProjectStateSnapshot? _pendingHistoryState;
    private bool _isHistoryOpen;

    /// <summary>Panel „Verlauf“ (Schritte und gespeicherte Stände).</summary>
    public HistoryPanelViewModel History { get; private set; } = null!;

    /// <summary>Verlauf ein-/ausblenden.</summary>
    public IRelayCommand ToggleHistoryCommand { get; private set; } = null!;

    /// <summary>Verlauf rechts geöffnet (an Stelle von Browser bzw. Coach).</summary>
    public bool IsHistoryOpen
    {
        get => _isHistoryOpen;
        set
        {
            if (SetProperty(ref _isHistoryOpen, value))
            {
                if (value && !IsBrowserVisible)
                {
                    IsBrowserVisible = true;
                }

                OnPropertyChanged(nameof(IsHistoryPanelVisible));
                OnPropertyChanged(nameof(IsBrowserPanelVisible));
                OnPropertyChanged(nameof(IsCoachPanelVisible));
                if (value)
                {
                    History.RefreshSteps();
                    if (History.IsSnapshotsPage)
                    {
                        History.RefreshSnapshots();
                    }
                }

                RebuildMainMenu();
            }
        }
    }

    /// <summary>Verlauf rechts sichtbar.</summary>
    public bool IsHistoryPanelVisible => IsBrowserVisible && _isHistoryOpen;

    /// <summary>Projektdatei, zu der Stände gehören; null, solange das Projekt nie gespeichert wurde.</summary>
    public string? SnapshotProjectFilePath
    {
        get
        {
            string? path = ProjectFolders.HasWorkingDirectory(_project) ? ProjectFolders.ProjectFilePath(_project) : _projectFilePath;
            return path is not null && File.Exists(path) ? path : null;
        }
    }

    /// <summary>True, wenn Stände angelegt werden (Einstellung „Gespeicherte Stände“ größer 0).</summary>
    public bool IsSnapshottingEnabled => _settings.BackupCount > 0;

    /// <summary>Springt im Verlauf zu einem Stand (Anzahl erledigter Schritte); mehrere Neuaufbauten werden zu einem.</summary>
    public void JumpInHistory(int undoCount)
    {
        int stepsBefore = UndoHistory.UndoCount;
        int movedSteps;
        _isHistoryJump = true;
        _pendingHistoryState = null;
        try
        {
            movedSteps = UndoHistory.JumpTo(undoCount);
        }
        finally
        {
            _isHistoryJump = false;
        }

        if (_pendingHistoryState is { } pendingState)
        {
            _pendingHistoryState = null;
            LoadHistoryState(pendingState);
        }

        if (movedSteps > 0)
        {
            string description = UndoHistory.UndoCount == 0
                ? _localizationService["History_Opened"]
                : _localizationService[UndoHistory.NextUndoDescriptionKey];
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService[UndoHistory.UndoCount < stepsBefore ? "History_JumpedBack" : "History_JumpedForward"], description, movedSteps);
        }

        History.RefreshSteps();
    }

    /// <summary>Hält den aktuellen Projektstand fest (mit den Zuständen offener Plugins).</summary>
    internal ProjectStateSnapshot CaptureProjectState()
    {
        _playbackEngine?.CapturePluginStates();
        return ProjectStateSnapshot.Capture(_project);
    }

    /// <summary>
    /// Führt eine Strukturänderung als einen Rückgängig-Schritt aus: Stand vorher festhalten, <paramref name="change"/>
    /// ändert das Modell, das Projekt wird neu aufgebaut, der Stand danach wird eingetragen. Vorbedingungen prüft der
    /// Aufrufer vorher – nach dem Festhalten wird immer neu aufgebaut.
    /// </summary>
    internal void ChangeStructure(string descriptionKey, Action change, Func<int> trackIndexToSelect)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(trackIndexToSelect);

        // Das Projekt wird neu aufgebaut; dauert das, nennt „bitte warten“ den Schritt („Spur löschen“).
        using IDisposable busy = BeginBusy(_localizationService[descriptionKey], _localizationService["Busy_RebuildingDetail"]);
        _rondo?.CommitPendingEdit();
        ProjectStateSnapshot before = CaptureProjectState();

        // Das Einfrieren macht Schritte kurz rückgängig und wieder vorwärts: vorher merken, welcher Clip im Rondo-Fenster steht.
        _rondoClipToRestore = rememberRondoClip();
        _modulesToRestore = rememberSelectedModules();
        FreezeLiveHistory(before, includeRedo: false);
        change();
        markEdited();
        RebuildKeepingHistory(trackIndexToSelect());
        markEdited();
        ProjectStateSnapshot after = _historyCheckpoint ?? CaptureProjectState();
        if (!after.HasSameContent(before))
        {
            UndoHistory.Record(new ProjectStateEdit(before, after, ApplyHistoryState, descriptionKey));
        }
    }

    private void InitializeHistory()
    {
        History = new HistoryPanelViewModel(this, _localizationService);
        ToggleHistoryCommand = new RelayCommand(() => IsHistoryOpen = !IsHistoryOpen);
    }

    // Neuaufbau mit Verlauf: Die an der Oberfläche hängenden Schritte werden vorher eingefroren (siehe RebuildProjectKeepingView).
    private void RebuildKeepingHistory(int trackIndexToSelect)
    {
        bool wasApplying = _isApplyingHistoryState;
        _isApplyingHistoryState = true;
        try
        {
            RebuildProjectKeepingView(trackIndexToSelect);
        }
        finally
        {
            _isApplyingHistoryState = wasApplying;
        }
    }

    // Vor einem Neuaufbau ohne Modelländerung (Plugins nachgeladen …): alle Schritte bleiben erhalten.
    private void FreezeBeforePlainRebuild()
    {
        if (_isApplyingHistoryState)
        {
            return;
        }

        FreezeLiveHistory(CaptureProjectState(), includeRedo: true);
    }

    private void FreezeLiveHistory(ProjectStateSnapshot currentState, bool includeRedo)
    {
        ProjectStateSnapshot segmentStart = _historyCheckpoint ?? currentState;
        UndoHistory.FreezeLiveUndo(currentState, segmentStart, CaptureProjectState, CreateStateEdit, MaximumSeparateFrozenSteps);
        if (includeRedo)
        {
            UndoHistory.FreezeLiveRedo(currentState, CaptureProjectState, CreateStateEdit, MaximumSeparateFrozenSteps);
        }
        else
        {
            UndoHistory.DropLiveRedo();
        }
    }

    private IStateEdit CreateStateEdit(ProjectStateSnapshot before, ProjectStateSnapshot after, string descriptionKey)
        => new ProjectStateEdit(before, after, ApplyHistoryState, descriptionKey);

    // Ein Zustandsschritt wird rückgängig gemacht oder wiederholt. Beim Sprung über mehrere wird nur der letzte geladen.
    private void ApplyHistoryState(ProjectStateSnapshot state)
    {
        if (_isHistoryJump && _pendingHistoryState is not null)
        {
            _pendingHistoryState = state;
            return;
        }

        FreezeLiveHistory(CaptureProjectState(), includeRedo: true);
        if (_isHistoryJump)
        {
            _pendingHistoryState = state;
            return;
        }

        LoadHistoryState(state);
    }

    private void LoadHistoryState(ProjectStateSnapshot state)
    {
        ProjectDocument restored = state.Restore();

        // Ort und Name gehören nicht zum Verlauf: die Datei bleibt, wo sie ist.
        restored.Name = _project.Name;
        restored.WorkingDirectory = _project.WorkingDirectory;
        int selectedIndex = SelectedTrackIndex;
        _project = restored;
        RebuildKeepingHistory(Math.Clamp(selectedIndex, 0, Math.Max(0, restored.Tracks.Count - 1)));
        markEdited();
    }

    // Nach jedem Laden und Neuaufbau: Ausgangspunkt der an der Oberfläche hängenden Schritte.
    private void CaptureHistoryCheckpoint() => _historyCheckpoint = ProjectStateSnapshot.Capture(_project);

    /// <summary>Öffnet einen gespeicherten Stand als Kopie (gleicher Ordner, neuer Name, noch nicht gespeichert).</summary>
    internal void OpenSnapshotAsCopy(ProjectSnapshotInfo snapshot, ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(document);
        string timeText = snapshot.Time.ToString(_localizationService["History_CopyTimeFormat"], _localizationService.CurrentCulture);
        string copyName = string.Format(_localizationService.CurrentCulture, _localizationService["Snapshot_CopyName"], _project.Name, timeText);
        string? originalFile = SnapshotProjectFilePath;
        document.Name = copyName;
        document.WorkingDirectory = _project.WorkingDirectory;
        string? copyPath = ProjectFolders.HasWorkingDirectory(document)
            ? ProjectFolders.ProjectFilePath(document)
            : originalFile is null ? null : Path.Combine(Path.GetDirectoryName(originalFile) ?? string.Empty, ProjectFolders.SafeName(copyName) + ProjectSerializer.FileExtension);
        LoadProject(document, copyPath);
        markEdited();
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_SnapshotCopyOpened"], timeText, copyName);
    }

    /// <summary>
    /// Setzt das Projekt auf einen gespeicherten Stand zurück – nach Rückfrage, als ein Rückgängig-Schritt und mit einer
    /// Sicherung des aktuellen Stands im Ordner der Stände.
    /// </summary>
    internal void RestoreSnapshot(ProjectSnapshotInfo snapshot, ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(document);
        string timeText = snapshot.Time.ToString(_localizationService["History_CopyTimeFormat"], _localizationService.CurrentCulture);
        if (!_dialogService.Confirm(_localizationService["Snapshot_RestoreTitle"], string.Format(_localizationService.CurrentCulture, _localizationService["Snapshot_RestoreQuestion"], timeText)))
        {
            return;
        }

        if (SnapshotProjectFilePath is string projectFilePath && IsSnapshottingEnabled)
        {
            try
            {
                _playbackEngine?.CapturePluginStates();
                ProjectSnapshots.CreateFromJson(projectFilePath, ProjectSerializer.ToFileJson(_project), ProjectSnapshotKind.Restore, DateTime.Now);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                StatusText = _localizationService["Status_BackupFailed"] + " " + exception.Message;
                return;
            }
        }

        ChangeStructure("Edit_RestoreSnapshot", () =>
        {
            document.Name = _project.Name;
            document.WorkingDirectory = _project.WorkingDirectory;
            _project = document;
        }, () => Math.Clamp(SelectedTrackIndex, 0, Math.Max(0, document.Tracks.Count - 1)));
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_SnapshotRestored"], timeText);
        History.RefreshSnapshots();
    }

    /// <summary>Fragt nach einem kurzen Text (für Unteransichten).</summary>
    internal string? PromptText(string title, string label, string initialText) => _dialogService.PromptText(title, label, initialText);

    /// <summary>Kurze Eingabe mit Auswahlfeldern; null bei Abbruch.</summary>
    internal Services.PromptAnswer? PromptTextWithChoices(string title, string label, string initialText, IReadOnlyList<Services.PromptChoice> choices)
        => _dialogService.PromptTextWithChoices(title, label, initialText, choices);

    internal bool Confirm(string title, string message) => _dialogService.Confirm(title, message);

    /// <summary>Zeigt eine Datei im Explorer.</summary>
    internal void ShowInFileExplorer(string? filePath)
    {
        if (filePath is not null)
        {
            _fileDialogService.ShowInFileExplorer(filePath);
        }
    }

    // Nach jedem Speichern (auch automatisch): den gespeicherten Stand ablegen und ausdünnen.
    private void StoreSnapshotAfterSave(string projectFilePath, ProjectSnapshotKind kind)
    {
        if (_settings.BackupCount <= 0)
        {
            return;
        }

        try
        {
            DateTime now = DateTime.Now;
            ProjectSnapshots.Create(projectFilePath, kind, now);
            ProjectSnapshots.Thin(projectFilePath, now, _settings.BackupCount);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = _localizationService["Status_BackupFailed"] + " " + exception.Message;
        }

        if (_isHistoryOpen && History.IsSnapshotsPage)
        {
            History.RefreshSnapshots();
        }
    }

    // Vor dem Überschreiben: einen Stand der Datei sichern, den es noch nicht als Stand gibt.
    private void KeepFileBeforeOverwrite(string projectFilePath)
    {
        if (_settings.BackupCount <= 0)
        {
            return;
        }

        try
        {
            ProjectSnapshots.KeepCurrentFile(projectFilePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = _localizationService["Status_BackupFailed"] + " " + exception.Message;
        }
    }
}
