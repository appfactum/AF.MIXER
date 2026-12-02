using System.Collections.ObjectModel;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Projects;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Editing;

/// <summary>Seite des Verlaufs-Panels.</summary>
public enum HistoryPanelPage
{
    /// <summary>Schritte dieser Sitzung (Undo-Zeitleiste).</summary>
    Steps,

    /// <summary>Gespeicherte Stände (Projekt-Zeitreise).</summary>
    Snapshots,
}

/// <summary>Eine Zeile der Undo-Zeitleiste.</summary>
public sealed class HistoryStepRowViewModel
{
    internal HistoryStepRowViewModel(string title, string detail, string timeText, string relativeText, int targetUndoCount, bool isDone, bool isCurrent, bool isStateStep, bool isBase, bool isAvailable)
    {
        Title = title;
        Detail = detail;
        TimeText = timeText;
        RelativeText = relativeText;
        TargetUndoCount = targetUndoCount;
        IsDone = isDone;
        IsCurrent = isCurrent;
        IsStateStep = isStateStep;
        IsBase = isBase;
        IsAvailable = isAvailable;
    }

    /// <summary>Beschreibung („Clip verschoben“, „12 Änderungen“).</summary>
    public string Title { get; }

    /// <summary>Was in einem zusammengefassten Schritt steckt; sonst leer.</summary>
    public string Detail { get; }

    /// <summary>True mit Detailtext.</summary>
    public bool HasDetail => Detail.Length > 0;

    /// <summary>Uhrzeit („14:03“, Experte mit Sekunden).</summary>
    public string TimeText { get; }

    /// <summary>„vor 3 Min.“ (Tooltip).</summary>
    public string RelativeText { get; }

    /// <summary>Anzahl erledigter Schritte nach einem Sprung hierher.</summary>
    public int TargetUndoCount { get; }

    /// <summary>True für erledigte Schritte (über der Linie „Jetzt“).</summary>
    public bool IsDone { get; }

    /// <summary>True für den Stand, an dem das Projekt gerade steht (darunter die Linie „Jetzt“).</summary>
    public bool IsCurrent { get; }

    /// <summary>True für Strukturänderungen und eingefrorene Schritte (Symbol).</summary>
    public bool IsStateStep { get; }

    /// <summary>True für die erste Zeile („Projekt geöffnet“).</summary>
    public bool IsBase { get; }

    /// <summary>False, wenn der Stand nicht mehr erreichbar ist (älteste Schritte weggefallen).</summary>
    public bool IsAvailable { get; }

    /// <summary>True für wiederholbare Schritte (gedämpft).</summary>
    public bool IsRedoable => !IsDone && !IsBase;
}

/// <summary>Ein gespeicherter Stand in der Liste der Zeitreise.</summary>
public sealed class SnapshotRowViewModel : ObservableObject
{
    internal SnapshotRowViewModel(ProjectSnapshotInfo info, string timeText, string dayHeader, bool isFirstOfDay, string kindText, string sizeText)
    {
        Info = info;
        TimeText = timeText;
        DayHeader = dayHeader;
        IsFirstOfDay = isFirstOfDay;
        KindText = kindText;
        SizeText = sizeText;
    }

    /// <summary>Der Stand.</summary>
    public ProjectSnapshotInfo Info { get; }

    /// <summary>Uhrzeit.</summary>
    public string TimeText { get; }

    /// <summary>Tag („Heute“, „Gestern“, „Montag, 16. November“).</summary>
    public string DayHeader { get; }

    /// <summary>True für den ersten Stand eines Tages (Überschrift davor).</summary>
    public bool IsFirstOfDay { get; }

    /// <summary>Art in Worten („Automatisch gespeichert“).</summary>
    public string KindText { get; }

    /// <summary>Markierung; leer ohne.</summary>
    public string Label => Info.Label;

    /// <summary>True für markierte Stände.</summary>
    public bool IsPinned => Info.IsPinned;

    /// <summary>Art des Stands (Symbol).</summary>
    public ProjectSnapshotKind Kind => Info.Kind;

    /// <summary>Dateigröße (Experte).</summary>
    public string SizeText { get; }

    /// <summary>Dateiname (Experte).</summary>
    public string FileName => Info.FileName;
}

/// <summary>Vorschau eines gespeicherten Stands: Mini-Übersicht, Kennzahlen und Unterschied zu jetzt.</summary>
/// <param name="Lanes">Spuren mit Clips.</param>
/// <param name="MoreLanesText">„+3 weitere Spuren“; leer, wenn alle zu sehen sind.</param>
/// <param name="SummaryText">„6 Spuren · 42 Clips · 118 BPM · 3:12“.</param>
/// <param name="DifferenceText">„Im Vergleich zu jetzt: …“.</param>
/// <param name="Document">Der geladene Stand.</param>
public sealed record SnapshotPreview(IReadOnlyList<PreviewLane> Lanes, string MoreLanesText, string SummaryText, string DifferenceText, ProjectDocument Document)
{
    /// <summary>True mit Hinweis auf weitere Spuren.</summary>
    public bool HasMoreLanes => MoreLanesText.Length > 0;
}

/// <summary>
/// Panel „Verlauf“ rechts: Undo-Zeitleiste mit Sprung zu jedem Schritt und die Projekt-Zeitreise mit Vorschau,
/// Kopie öffnen, Wiederherstellen und Markieren.
/// </summary>
public sealed class HistoryPanelViewModel : ObservableObject
{
    /// <summary>So viele Spuren zeigt die Mini-Übersicht.</summary>
    public const int PreviewLaneCount = 12;

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private HistoryPanelPage _page;
    private bool _isStepsDirty = true;
    private SnapshotRowViewModel? _selectedSnapshot;
    private SnapshotPreview? _preview;
    private string _previewStatusText = string.Empty;
    private int _previewVersion;

    internal HistoryPanelViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        JumpCommand = new RelayCommand<HistoryStepRowViewModel>(row =>
        {
            if (row is { IsAvailable: true })
            {
                _main.JumpInHistory(row.TargetUndoCount);
            }
        });
        SetPageCommand = new RelayCommand<HistoryPanelPage>(page => Page = page);
        OpenCopyCommand = new RelayCommand(OpenCopy, () => _preview is not null);
        RestoreCommand = new RelayCommand(Restore, () => _preview is not null);
        PinCommand = new RelayCommand(Pin, () => _selectedSnapshot is not null);
        ShowInFolderCommand = new RelayCommand(() => _main.ShowInFileExplorer(_selectedSnapshot?.Info.FilePath), () => _selectedSnapshot is not null);
        RefreshSnapshotsCommand = new RelayCommand(RefreshSnapshots);
        CloseCommand = new RelayCommand(() => _main.IsHistoryOpen = false);
        _main.UndoHistory.HistoryChanged += (_, _) => _isStepsDirty = true;
    }

    /// <summary>Gewählte Seite.</summary>
    public HistoryPanelPage Page
    {
        get => _page;
        set
        {
            if (SetProperty(ref _page, value))
            {
                OnPropertyChanged(nameof(IsStepsPage));
                OnPropertyChanged(nameof(IsSnapshotsPage));
                if (value == HistoryPanelPage.Snapshots)
                {
                    RefreshSnapshots();
                }
                else
                {
                    RefreshSteps();
                }
            }
        }
    }

    /// <summary>True auf der Seite „Schritte“.</summary>
    public bool IsStepsPage => _page == HistoryPanelPage.Steps;

    /// <summary>True auf der Seite „Gespeicherte Stände“.</summary>
    public bool IsSnapshotsPage => _page == HistoryPanelPage.Snapshots;

    /// <summary>Zeilen der Undo-Zeitleiste: „Projekt geöffnet“, erledigte, dann wiederholbare Schritte.</summary>
    public ObservableCollection<HistoryStepRowViewModel> Steps { get; } = [];

    /// <summary>True ohne Schritte (Hinweistext).</summary>
    public bool HasNoSteps => Steps.Count <= 1;

    /// <summary>Hinweis über wiederholbaren Schritten; leer ohne.</summary>
    public string RedoHintText { get; private set; } = string.Empty;

    /// <summary>True mit Hinweis.</summary>
    public bool HasRedoHint => RedoHintText.Length > 0;

    /// <summary>Gespeicherte Stände, der neueste zuerst.</summary>
    public ObservableCollection<SnapshotRowViewModel> Snapshots { get; } = [];

    /// <summary>True, wenn das Projekt eine Datei hat (sonst gibt es keine Stände).</summary>
    public bool HasProjectFile => _main.SnapshotProjectFilePath is not null;

    /// <summary>True, wenn es (noch) keine Stände gibt.</summary>
    public bool HasNoSnapshots => Snapshots.Count == 0;

    /// <summary>Hinweis ohne Stände („Speichere das Projekt einmal …“).</summary>
    public string NoSnapshotsText => _localizationService[HasProjectFile ? (_main.IsSnapshottingEnabled ? "History_NoSnapshots" : "History_SnapshotsOff") : "History_NoFile"];

    /// <summary>Gewählter Stand (lädt die Vorschau).</summary>
    public SnapshotRowViewModel? SelectedSnapshot
    {
        get => _selectedSnapshot;
        set
        {
            if (SetProperty(ref _selectedSnapshot, value))
            {
                PreviewTask = LoadPreviewAsync(value);
                PinCommand.NotifyCanExecuteChanged();
                ShowInFolderCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(PinText));
            }
        }
    }

    /// <summary>Vorschau des gewählten Stands; null, solange keiner gewählt ist oder er lädt.</summary>
    public SnapshotPreview? Preview
    {
        get => _preview;
        private set
        {
            if (SetProperty(ref _preview, value))
            {
                OnPropertyChanged(nameof(HasPreview));
                OpenCopyCommand.NotifyCanExecuteChanged();
                RestoreCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>True mit Vorschau.</summary>
    public bool HasPreview => _preview is not null;

    /// <summary>„Vorschau wird geladen …“ oder Fehlermeldung; leer sonst.</summary>
    public string PreviewStatusText
    {
        get => _previewStatusText;
        private set
        {
            if (SetProperty(ref _previewStatusText, value))
            {
                OnPropertyChanged(nameof(HasPreviewStatus));
            }
        }
    }

    /// <summary>True mit Statustext.</summary>
    public bool HasPreviewStatus => _previewStatusText.Length > 0;

    /// <summary>Das Laden der laufenden Vorschau (für Tests).</summary>
    public Task PreviewTask { get; private set; } = Task.CompletedTask;

    /// <summary>„Markieren …“ oder „Markierung entfernen“.</summary>
    public string PinText => _localizationService[_selectedSnapshot?.IsPinned == true ? "Snapshot_Unpin" : "Snapshot_Pin"];

    /// <summary>Bedienstufe des Panels.</summary>
    public AreaLevel Level => _main.Complexity.Browser;

    /// <summary>Springt zu einem Schritt (Parameter: Zeile).</summary>
    public IRelayCommand<HistoryStepRowViewModel> JumpCommand { get; }

    /// <summary>Wechselt die Seite.</summary>
    public IRelayCommand<HistoryPanelPage> SetPageCommand { get; }

    /// <summary>Öffnet den gewählten Stand als Kopie.</summary>
    public IRelayCommand OpenCopyCommand { get; }

    /// <summary>Setzt das Projekt auf den gewählten Stand zurück (nach Rückfrage, rückgängig zu machen).</summary>
    public IRelayCommand RestoreCommand { get; }

    /// <summary>Markiert den gewählten Stand oder hebt die Markierung auf.</summary>
    public IRelayCommand PinCommand { get; }

    /// <summary>Zeigt die Datei des Stands im Explorer (Experte).</summary>
    public IRelayCommand ShowInFolderCommand { get; }

    /// <summary>Liest die Stände neu ein.</summary>
    public IRelayCommand RefreshSnapshotsCommand { get; }

    /// <summary>Schließt das Panel.</summary>
    public IRelayCommand CloseCommand { get; }

    /// <summary>Baut die Zeitleiste neu auf, wenn sich der Verlauf geändert hat (aus dem Anzeige-Takt).</summary>
    public void RefreshIfDirty()
    {
        if (_isStepsDirty && _page == HistoryPanelPage.Steps)
        {
            RefreshSteps();
        }
    }

    /// <summary>Baut die Zeitleiste neu auf.</summary>
    public void RefreshSteps()
    {
        _isStepsDirty = false;
        UndoHistory history = _main.UndoHistory;
        DateTime now = history.Clock.GetLocalNow().DateTime;
        bool showSeconds = Level.IsExpert;
        IReadOnlyList<HistoryStep> done = history.UndoSteps;
        IReadOnlyList<HistoryStep> redoable = history.RedoSteps;
        List<HistoryStepRowViewModel> rows =
        [
            new(_localizationService[history.HasDroppedOldestSteps ? "History_OlderDropped" : "History_Opened"], string.Empty,
                FormatTime(history.StartedAt, showSeconds), RelativeText(history.StartedAt, now), 0, isDone: true, isCurrent: done.Count == 0,
                isStateStep: false, isBase: true, isAvailable: !history.HasDroppedOldestSteps),
        ];
        for (int index = 0; index < done.Count; index++)
        {
            rows.Add(Row(done[index], index + 1, isDone: true, isCurrent: index == done.Count - 1, now, showSeconds));
        }

        for (int index = 0; index < redoable.Count; index++)
        {
            rows.Add(Row(redoable[index], done.Count + index + 1, isDone: false, isCurrent: false, now, showSeconds));
        }

        Steps.Clear();
        foreach (HistoryStepRowViewModel row in rows)
        {
            Steps.Add(row);
        }

        RedoHintText = redoable.Count == 0 ? string.Empty : string.Format(_localizationService.CurrentCulture, _localizationService["History_RedoHint"], redoable.Count);
        OnPropertyChanged(nameof(RedoHintText));
        OnPropertyChanged(nameof(HasRedoHint));
        OnPropertyChanged(nameof(HasNoSteps));
    }

    /// <summary>Liest die gespeicherten Stände neu ein.</summary>
    public void RefreshSnapshots()
    {
        string? previousPath = _selectedSnapshot?.Info.FilePath;
        Snapshots.Clear();
        IReadOnlyList<ProjectSnapshotInfo> snapshots = [];
        if (_main.SnapshotProjectFilePath is string projectFilePath)
        {
            try
            {
                snapshots = ProjectSnapshots.List(projectFilePath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                PreviewStatusText = exception.Message;
            }
        }

        CultureInfo culture = _localizationService.CurrentCulture;
        DateTime today = DateTime.Now.Date;
        DateTime? previousDay = null;

        // Im Einstieg nur „Heute“ und „Gestern“ (markierte Stände immer).
        foreach (ProjectSnapshotInfo snapshot in snapshots.Where(snapshot => !Level.IsBeginner || snapshot.IsPinned || snapshot.Time.Date >= today.AddDays(-1)))
        {
            DateTime day = snapshot.Time.Date;
            string dayHeader = day == today ? _localizationService["History_Today"]
                : day == today.AddDays(-1) ? _localizationService["History_Yesterday"]
                : day.ToString(_localizationService["History_DayFormat"], culture);
            Snapshots.Add(new SnapshotRowViewModel(snapshot, FormatTime(snapshot.Time, Level.IsExpert), dayHeader, previousDay != day,
                _localizationService["Snapshot_Kind_" + snapshot.Kind], FormatSize(snapshot.SizeBytes, culture)));
            previousDay = day;
        }

        OnPropertyChanged(nameof(HasNoSnapshots));
        OnPropertyChanged(nameof(HasProjectFile));
        OnPropertyChanged(nameof(NoSnapshotsText));
        SelectedSnapshot = Snapshots.FirstOrDefault(row => string.Equals(row.Info.FilePath, previousPath, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Nach dem Laden bzw. Neuaufbau: bei einem anderen Projekt Auswahl und Vorschau zurücksetzen.</summary>
    internal void ProjectChanged(bool isOtherProject)
    {
        _isStepsDirty = true;
        if (!isOtherProject)
        {
            if (_main.IsHistoryOpen && _page == HistoryPanelPage.Steps)
            {
                RefreshSteps();
            }

            return;
        }

        SelectedSnapshot = null;
        Preview = null;
        PreviewStatusText = string.Empty;
        if (_main.IsHistoryOpen)
        {
            if (_page == HistoryPanelPage.Snapshots)
            {
                RefreshSnapshots();
            }
            else
            {
                RefreshSteps();
            }
        }
    }

    /// <summary>Texte nach einem Sprachwechsel.</summary>
    internal void RefreshTexts()
    {
        RefreshSteps();
        if (_page == HistoryPanelPage.Snapshots)
        {
            RefreshSnapshots();
        }

        OnPropertyChanged(nameof(PinText));
    }

    private HistoryStepRowViewModel Row(HistoryStep step, int targetUndoCount, bool isDone, bool isCurrent, DateTime now, bool showSeconds)
    {
        string title = step.IsCollapsed
            ? string.Format(_localizationService.CurrentCulture, _localizationService["History_Collapsed"], step.InnerDescriptionKeys.Count)
            : _localizationService[step.Edit.DescriptionKey];
        string detail = step.IsCollapsed
            ? string.Join(", ", step.InnerDescriptionKeys.Distinct(StringComparer.Ordinal).Take(4).Select(key => _localizationService[key]))
              + (step.InnerDescriptionKeys.Distinct(StringComparer.Ordinal).Count() > 4 ? " …" : string.Empty)
            : string.Empty;
        return new HistoryStepRowViewModel(title, detail, FormatTime(step.Time, showSeconds), RelativeText(step.Time, now), targetUndoCount, isDone, isCurrent,
            step.IsStateStep, isBase: false, isAvailable: true);
    }

    private string FormatTime(DateTime time, bool showSeconds)
        => time.ToString(showSeconds ? "HH:mm:ss" : "HH:mm", _localizationService.CurrentCulture);

    private string RelativeText(DateTime time, DateTime now)
    {
        TimeSpan age = now - time;
        return age.TotalMinutes < 1 ? _localizationService["History_JustNow"]
            : age.TotalHours < 1 ? string.Format(_localizationService.CurrentCulture, _localizationService["History_MinutesAgo"], (int)age.TotalMinutes)
            : string.Format(_localizationService.CurrentCulture, _localizationService["History_HoursAgo"], (int)age.TotalHours);
    }

    private static string FormatSize(long bytes, CultureInfo culture)
        => bytes >= 1_048_576 ? (bytes / 1_048_576.0).ToString("0.0", culture) + " MB" : Math.Max(1, bytes / 1024).ToString(culture) + " KB";

    private async Task LoadPreviewAsync(SnapshotRowViewModel? row)
    {
        int version = ++_previewVersion;
        Preview = null;
        if (row is null)
        {
            PreviewStatusText = string.Empty;
            return;
        }

        PreviewStatusText = _localizationService["Snapshot_Loading"];
        ProjectDocument document;
        try
        {
            document = await Task.Run(() => ProjectSerializer.LoadAsync(row.Info.FilePath)).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (version == _previewVersion)
            {
                PreviewStatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Snapshot_LoadFailed"], exception.Message);
            }

            return;
        }

        if (version != _previewVersion)
        {
            return;
        }

        Preview = BuildPreview(document);
        PreviewStatusText = string.Empty;
    }

    /// <summary>Baut die Vorschau eines geladenen Stands (öffentlich für Tests).</summary>
    public SnapshotPreview BuildPreview(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        CultureInfo culture = _localizationService.CurrentCulture;
        ProjectSummary summary = ProjectComparison.Summarize(document);
        double seconds = summary.LengthBeats * 60.0 / Math.Max(1.0, summary.Tempo);
        string length = ((int)(seconds / 60)).ToString(culture) + ":" + ((int)(seconds % 60)).ToString("00", culture);
        string summaryText = string.Format(culture, _localizationService["Snapshot_Summary"], summary.TrackCount, summary.ClipCount, summary.Tempo.ToString("0.#", culture), length);
        ProjectDifference difference = ProjectComparison.Compare(document, _main.Project);
        string differenceText = DescribeDifference(difference, culture);
        int hiddenLanes = Math.Max(0, document.Tracks.Count - PreviewLaneCount);
        string moreLanes = hiddenLanes == 0 ? string.Empty : string.Format(culture, _localizationService["Snapshot_MoreLanes"], hiddenLanes);
        return new SnapshotPreview(ProjectComparison.Lanes(document, PreviewLaneCount), moreLanes, summaryText, differenceText, document);
    }

    private string DescribeDifference(ProjectDifference difference, CultureInfo culture)
    {
        if (difference.IsIdentical)
        {
            return _localizationService["Snapshot_Same"];
        }

        List<string> parts = [];
        if (difference.TrackDelta > 0)
        {
            parts.Add(string.Format(culture, _localizationService["Snapshot_DiffTracksMore"], difference.TrackDelta));
        }
        else if (difference.TrackDelta < 0)
        {
            parts.Add(string.Format(culture, _localizationService["Snapshot_DiffTracksFewer"], -difference.TrackDelta));
        }

        if (difference.ChangedClips > 0)
        {
            parts.Add(string.Format(culture, _localizationService["Snapshot_DiffClips"], difference.ChangedClips));
        }

        if (difference.IsTempoChanged)
        {
            parts.Add(string.Format(culture, _localizationService["Snapshot_DiffTempo"], difference.TempoBefore.ToString("0.#", culture), difference.TempoNow.ToString("0.#", culture)));
        }

        if (difference.MixChanges > 0)
        {
            parts.Add(string.Format(culture, _localizationService["Snapshot_DiffMix"], difference.MixChanges));
        }

        if (difference.EffectChanges > 0)
        {
            parts.Add(string.Format(culture, _localizationService["Snapshot_DiffEffects"], difference.EffectChanges));
        }

        if (difference.RenamedTracks > 0)
        {
            parts.Add(string.Format(culture, _localizationService["Snapshot_DiffRenamed"], difference.RenamedTracks));
        }

        return string.Format(culture, _localizationService["Snapshot_DiffPrefix"], string.Join(", ", parts));
    }

    // Mit einer frischen Kopie des Stands: die Vorschau bleibt unverändert, falls der Vorgang abgebrochen wird.
    private void OpenCopy()
    {
        if (_selectedSnapshot is { } row && _preview is { } preview)
        {
            _main.OpenSnapshotAsCopy(row.Info, ProjectSerializer.FromJson(ProjectSerializer.ToJson(preview.Document)));
        }
    }

    private void Restore()
    {
        if (_selectedSnapshot is { } row && _preview is { } preview)
        {
            _main.RestoreSnapshot(row.Info, ProjectSerializer.FromJson(ProjectSerializer.ToJson(preview.Document)));
        }
    }

    private void Pin()
    {
        if (_selectedSnapshot is not { } row)
        {
            return;
        }

        string label = string.Empty;
        if (!row.IsPinned)
        {
            string? entered = _main.PromptText(_localizationService["Snapshot_PinTitle"], _localizationService["Snapshot_PinLabel"], _localizationService["Snapshot_PinDefault"]);
            if (string.IsNullOrWhiteSpace(entered))
            {
                return;
            }

            label = entered;
        }

        try
        {
            ProjectSnapshots.SetLabel(row.Info, label);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            PreviewStatusText = exception.Message;
            return;
        }

        RefreshSnapshots();
    }
}
