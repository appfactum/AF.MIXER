using System.Collections.ObjectModel;
using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Seite „Audio-CD“ (Entwurf A): Laufwerke links, rechts „Titel einlesen“ (digital, bitgenau, schneller als Echtzeit)
/// oder „In Echtzeit“ (zum Mitspielen), Titeltabelle mit Zustand, Bereich für Teilstücke, Ziel und unten der
/// Fortschritt. Standard-Ziel: hintereinander auf diese Spur ab der Abspielposition.
/// </summary>
public sealed partial class RecordingWindowViewModel
{
    private AudioCdInfo? _cdInfo;
    private CdTrackItem? _focusedCdTrack;
    private bool _isCdRealtime;
    private CdImportTarget _cdTarget = CdImportTarget.AppendToTrack;
    private int _cdReadOffsetSamples;
    private int _cdMaximumRetries = 8;
    private int _cdReadSpeedFactor;
    private bool _isCdImporting;
    private CancellationTokenSource? _cdCancellation;
    private RecordingChoice[]? _cdModeChoices;
    private RecordingChoice[]? _cdTargetChoices;
    private RecordingChoice[]? _cdSpeedChoices;
    private IAsyncRelayCommand? _importCdCommand;
    private IRelayCommand? _cancelCdImportCommand;
    private double _cdProgress;
    private string _cdProgressTitle = string.Empty;
    private string _cdSpeedText = string.Empty;
    private string _cdTimeText = string.Empty;
    private string _cdRemainingText = string.Empty;

    /// <summary>Titel der eingelegten Audio-CD.</summary>
    public ObservableCollection<CdTrackItem> CdTracks { get; } = [];

    /// <summary>Rechts steht die Audio-CD (Seite „Audio-CD“ mit gewählter Disc).</summary>
    public bool HasCdPanel => _page == RecordingPage.AudioCd && _cdInfo is not null;

    /// <summary>Rechts steht eine gewöhnliche Quelle.</summary>
    public bool HasStandardDetail => HasSelection && _page != RecordingPage.AudioCd;

    /// <summary>Unten steht der Fortschritt des Einlesens statt des Pegels.</summary>
    public bool IsCdImportFooter => HasCdPanel && !_isCdRealtime;

    /// <summary>Unten steht der Pegel.</summary>
    public bool IsMeterFooter => !IsCdImportFooter;

    /// <summary>„Titel einlesen“ oder „In Echtzeit“.</summary>
    public IReadOnlyList<RecordingChoice> CdModeChoices => _cdModeChoices ??=
    [
        new RecordingChoice(_localization["Rec_Cd_ModeImport"], new RelayCommand(() => SetCdRealtime(false))),
        new RecordingChoice(_localization["Rec_Cd_ModeRealtime"], new RelayCommand(() => SetCdRealtime(true))),
    ];

    /// <summary>Zeile neben dem Modus.</summary>
    public string CdModeNote => _localization[_isCdRealtime ? "Rec_Cd_ModeRealtimeNote" : "Rec_Cd_ModeImportNote"];

    /// <summary>In Echtzeit: die Spur nimmt den gewählten Titel beim Start der Aufnahme auf.</summary>
    public bool IsCdRealtime => _isCdRealtime;

    /// <summary>Titel einlesen.</summary>
    public bool IsCdImportMode => !_isCdRealtime;

    /// <summary>Albumtitel und Interpret aus dem CD-Text (leer ohne CD-Text).</summary>
    public string CdAlbumText => _cdInfo is null ? string.Empty
        : string.Join(" – ", new[] { _cdInfo.AlbumTitle, _cdInfo.AlbumPerformer }.Where(part => part.Length > 0));

    /// <summary>True mit Albumtitel.</summary>
    public bool HasCdAlbumText => CdAlbumText.Length > 0;

    /// <summary>Ziel beim Einlesen.</summary>
    public IReadOnlyList<RecordingChoice> CdTargetChoices => _cdTargetChoices ??=
    [
        new RecordingChoice(_localization["Rec_Cd_TargetAppend"], new RelayCommand(() => SetCdTarget(CdImportTarget.AppendToTrack))) { IsSelected = true },
        new RecordingChoice(_localization["Rec_Cd_TargetTracks"], new RelayCommand(() => SetCdTarget(CdImportTarget.TrackPerTitle))),
        new RecordingChoice(_localization["Rec_Cd_TargetFolder"], new RelayCommand(() => SetCdTarget(CdImportTarget.FolderOnly))),
    ];

    /// <summary>Gewähltes Ziel.</summary>
    public CdImportTarget CdTarget => _cdTarget;

    /// <summary>Hinweis neben dem Ziel.</summary>
    public string CdTargetNote => _localization[_cdTarget switch
    {
        CdImportTarget.TrackPerTitle => "Rec_Cd_TargetTracksNote",
        CdImportTarget.FolderOnly => "Rec_Cd_TargetFolderNote",
        _ => "Rec_Cd_TargetAppendNote",
    }];

    /// <summary>Lesegeschwindigkeit (Experte).</summary>
    public IReadOnlyList<RecordingChoice> CdSpeedChoices => _cdSpeedChoices ??=
    [
        new RecordingChoice(_localization["Rec_Cd_SpeedMax"], new RelayCommand(() => SetCdSpeed(0))) { IsSelected = true },
        new RecordingChoice("8×", new RelayCommand(() => SetCdSpeed(8))),
        new RecordingChoice("4×", new RelayCommand(() => SetCdSpeed(4))),
    ];

    /// <summary>Leseversatz des Laufwerks in Samples (Experte, Standard 0).</summary>
    public int CdReadOffsetSamples
    {
        get => _cdReadOffsetSamples;
        set => SetProperty(ref _cdReadOffsetSamples, Math.Clamp(value, -3_000, 3_000));
    }

    /// <summary>Wiederholungen je Block bei Abweichung (Experte).</summary>
    public int CdMaximumRetries
    {
        get => _cdMaximumRetries;
        set => SetProperty(ref _cdMaximumRetries, Math.Clamp(value, 1, 32));
    }

    /// <summary>Die gewählte Zeile (Bereich bearbeiten).</summary>
    public CdTrackItem? FocusedCdTrack => _focusedCdTrack;

    /// <summary>Es gibt eine gewählte Zeile.</summary>
    public bool HasFocusedCdTrack => _focusedCdTrack is not null;

    /// <summary>Beginn des Bereichs der gewählten Zeile („1:00“).</summary>
    public string CdRangeStartText
    {
        get => _focusedCdTrack is null ? string.Empty : FormatTime(_focusedCdTrack.StartSeconds, _localization.CurrentCulture);
        set
        {
            if (_focusedCdTrack is CdTrackItem item && TryParseTime(value, out double seconds))
            {
                item.StartSeconds = Math.Clamp(seconds, 0, Math.Max(0, item.Track.Seconds - 0.1));
                if (item.EndSeconds > 0 && item.EndSeconds <= item.StartSeconds)
                {
                    item.EndSeconds = 0;
                }

                ApplyRealtimeRange(item);
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(CdRangeEndText));
        }
    }

    /// <summary>Ende des Bereichs der gewählten Zeile („2:30“; leer = bis zum Ende).</summary>
    public string CdRangeEndText
    {
        get => _focusedCdTrack is null ? string.Empty : FormatTime(_focusedCdTrack.EndSeconds > 0 ? _focusedCdTrack.EndSeconds : _focusedCdTrack.Track.Seconds, _localization.CurrentCulture);
        set
        {
            if (_focusedCdTrack is CdTrackItem item)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    item.EndSeconds = 0;
                }
                else if (TryParseTime(value, out double seconds))
                {
                    item.EndSeconds = seconds >= item.Track.Seconds - 0.05 || seconds <= item.StartSeconds ? 0 : seconds;
                }

                ApplyRealtimeRange(item);
            }

            OnPropertyChanged();
        }
    }

    /// <summary>Einlesen läuft.</summary>
    public bool IsCdImporting
    {
        get => _isCdImporting;
        private set
        {
            if (SetProperty(ref _isCdImporting, value))
            {
                OnPropertyChanged(nameof(IsCdIdle));
                ImportCdCommand.NotifyCanExecuteChanged();
                CancelCdImportCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Kein Einlesen läuft (Ankreuzen und Modus wählbar).</summary>
    public bool IsCdIdle => !_isCdImporting;

    /// <summary>Leseversatz, Wiederholungen, Lesegeschwindigkeit (Stufe Experte, Titel einlesen).</summary>
    public bool ShowsCdExpertFields => Level.IsExpert && !_isCdRealtime;

    /// <summary>Liest die angekreuzten Titel ein.</summary>
    public IAsyncRelayCommand ImportCdCommand => _importCdCommand ??= new AsyncRelayCommand(ImportCdAsync, () => !_isCdImporting && CdTracks.Any(item => item.IsChecked));

    /// <summary>Bricht das Einlesen ab.</summary>
    public IRelayCommand CancelCdImportCommand => _cancelCdImportCommand ??= new RelayCommand(() => _cdCancellation?.Cancel(), () => _isCdImporting);

    /// <summary>Beschriftung des Knopfs („5 Titel einlesen“).</summary>
    public string CdImportButtonText => string.Format(_localization.CurrentCulture, _localization["Rec_Cd_ImportButton"], CdTracks.Count(item => item.IsChecked));

    /// <summary>Fortschritt aller Titel (0 … 1).</summary>
    public double CdProgress => _cdProgress;

    /// <summary>„Titel 3 / 5“ oder „Bereit“.</summary>
    public string CdProgressTitle => _cdProgressTitle.Length > 0 ? _cdProgressTitle : _localization["Rec_Cd_Ready"];

    /// <summary>„8,4 × Echtzeit“.</summary>
    public string CdSpeedText => _cdSpeedText;

    /// <summary>„11:08 von 21:11“.</summary>
    public string CdTimeText => _cdTimeText.Length > 0 ? _cdTimeText : string.Format(_localization.CurrentCulture, _localization["Rec_Cd_TimeOf"], "0:00", FormatDuration(CheckedSeconds));

    /// <summary>„noch etwa 1 min“.</summary>
    public string CdRemainingText => _cdRemainingText;

    private double CheckedSeconds => CdTracks.Where(item => item.IsChecked).Sum(item => item.RangeSeconds);

    /// <summary>Zeit „m:ss“, mit Zehnteln, wenn nötig („1:02,5“).</summary>
    public static string FormatTime(double seconds, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        double clamped = Math.Max(0, seconds);
        int minutes = (int)(clamped / 60);
        double rest = clamped - (minutes * 60);
        int tenths = (int)Math.Round((rest - Math.Floor(rest)) * 10);
        int wholeSeconds = (int)Math.Floor(rest);
        if (tenths == 10)
        {
            tenths = 0;
            wholeSeconds++;
        }

        string text = minutes.ToString(CultureInfo.InvariantCulture) + ":" + wholeSeconds.ToString("00", CultureInfo.InvariantCulture);
        return tenths > 0 ? text + culture.NumberFormat.NumberDecimalSeparator + tenths.ToString(CultureInfo.InvariantCulture) : text;
    }

    /// <summary>Liest „m:ss“, „m:ss,f“, „h:mm:ss“ oder Sekunden.</summary>
    public static bool TryParseTime(string? text, out double seconds)
    {
        seconds = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Trim().Replace(',', '.').Split(':');
        double total = 0;
        foreach (string part in parts)
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value < 0)
            {
                return false;
            }

            total = (total * 60) + value;
        }

        seconds = total;
        return parts.Length <= 3;
    }

    // Laufwerk gewählt: Inhaltsverzeichnis und CD-Text lesen, alle Titel angekreuzt.
    private void LoadCd(OpticalDriveInfo drive)
    {
        _cdInfo = drive.DiscKind == OpticalDiscKind.AudioCd ? _context.Sources.Service.ReadAudioCd(drive.Drive) : null;
        foreach (CdTrackItem old in CdTracks)
        {
            old.PropertyChanged -= OnCdTrackChanged;
        }

        CdTracks.Clear();
        _focusedCdTrack = null;
        if (_cdInfo is not null)
        {
            foreach (AudioCdTrack track in _cdInfo.Tracks)
            {
                string title = track.Title.Length > 0 ? track.Title : string.Format(_localization.CurrentCulture, _localization["Rec_Cd_TrackName"], track.Number.ToString("00", CultureInfo.InvariantCulture));
                CdTrackItem item = null!;
                item = new CdTrackItem(track, title, new RelayCommand(() => FocusCdTrack(item)));
                item.PropertyChanged += OnCdTrackChanged;
                CdTracks.Add(item);
            }

            // In Echtzeit nimmt die Spur schon von dieser CD auf: ihren Titel und Bereich zeigen.
            RecordingSourceDefinition source = Track.RecordingSource;
            if (source.Kind == RecordingSourceKind.AudioCd && string.Equals(source.Identifier, drive.Drive, StringComparison.OrdinalIgnoreCase))
            {
                _isCdRealtime = true;
                if (CdTracks.FirstOrDefault(item => item.Track.Number == source.CdTrackNumber) is CdTrackItem current)
                {
                    current.StartSeconds = source.CdStartSeconds;
                    current.EndSeconds = source.CdEndSeconds;
                    FocusCdTrack(current, applyToTrack: false);
                }
            }
        }

        RefreshCdChoices();
        RaiseCdChanged();
    }

    private void OnCdTrackChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArguments)
    {
        if (eventArguments.PropertyName is nameof(CdTrackItem.IsChecked) or nameof(CdTrackItem.StartSeconds) or nameof(CdTrackItem.EndSeconds))
        {
            ImportCdCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(CdImportButtonText));
            OnPropertyChanged(nameof(CdTimeText));
        }
    }

    private void FocusCdTrack(CdTrackItem item) => FocusCdTrack(item, applyToTrack: true);

    private void FocusCdTrack(CdTrackItem item, bool applyToTrack)
    {
        if (_isCdImporting)
        {
            return;
        }

        foreach (CdTrackItem other in CdTracks)
        {
            other.IsFocused = ReferenceEquals(other, item);
        }

        _focusedCdTrack = item;
        if (applyToTrack && _isCdRealtime)
        {
            ApplyRealtimeRange(item);
        }

        OnPropertyChanged(nameof(FocusedCdTrack));
        OnPropertyChanged(nameof(HasFocusedCdTrack));
        OnPropertyChanged(nameof(CdRangeStartText));
        OnPropertyChanged(nameof(CdRangeEndText));
    }

    // In Echtzeit: Die Spur nimmt diesen Titel (und Bereich) dieser CD auf.
    private void ApplyRealtimeRange(CdTrackItem item)
    {
        if (!_isCdRealtime || _selectedDrive is null)
        {
            return;
        }

        TrackDefinition definition = Track.Runtime.Definition;
        RecordingSourceDefinition source = definition.RecordingSource.Kind == RecordingSourceKind.AudioCd ? definition.RecordingSource.Clone() : new RecordingSourceDefinition();
        source.Kind = RecordingSourceKind.AudioCd;
        source.Identifier = _selectedDrive.Drive;
        source.DisplayName = string.Format(_localization.CurrentCulture, _localization["Rec_Cd_SourceName"], _selectedDrive.Drive, item.Track.Number.ToString("00", CultureInfo.InvariantCulture));
        source.CdTrackNumber = item.Track.Number;
        source.CdStartSeconds = item.StartSeconds;
        source.CdEndSeconds = item.EndSeconds;
        source.SumsToMono = false;
        bool monitoring = definition.RecordingSource.Kind == RecordingSourceKind.AudioCd ? definition.IsInputMonitoringEnabled : true;
        Track.SetRecordingSource(source, 0, true, monitoring, "RecordingCd");
    }

    private void SetCdRealtime(bool isRealtime)
    {
        if (_isCdImporting || _isCdRealtime == isRealtime)
        {
            return;
        }

        _isCdRealtime = isRealtime;
        if (isRealtime)
        {
            FocusCdTrack(_focusedCdTrack ?? CdTracks.FirstOrDefault()!, applyToTrack: true);
        }

        RefreshCdChoices();
        RaiseCdChanged();
    }

    private void SetCdTarget(CdImportTarget target)
    {
        _cdTarget = target;
        RefreshCdChoices();
        OnPropertyChanged(nameof(CdTarget));
        OnPropertyChanged(nameof(CdTargetNote));
    }

    private void SetCdSpeed(int speedFactor)
    {
        _cdReadSpeedFactor = speedFactor;
        RefreshCdChoices();
    }

    private void RefreshCdChoices()
    {
        CdModeChoices[0].IsSelected = !_isCdRealtime;
        CdModeChoices[1].IsSelected = _isCdRealtime;
        for (int index = 0; index < CdTargetChoices.Count; index++)
        {
            CdTargetChoices[index].IsSelected = index == (int)_cdTarget;
        }

        CdSpeedChoices[0].IsSelected = _cdReadSpeedFactor == 0;
        CdSpeedChoices[1].IsSelected = _cdReadSpeedFactor == 8;
        CdSpeedChoices[2].IsSelected = _cdReadSpeedFactor == 4;
    }

    private void RaiseCdChanged()
    {
        OnPropertyChanged(nameof(HasCdPanel));
        OnPropertyChanged(nameof(HasStandardDetail));
        OnPropertyChanged(nameof(IsCdImportFooter));
        OnPropertyChanged(nameof(IsMeterFooter));
        OnPropertyChanged(nameof(IsCdRealtime));
        OnPropertyChanged(nameof(IsCdImportMode));
        OnPropertyChanged(nameof(ShowsCdExpertFields));
        OnPropertyChanged(nameof(ShowsNoSelection));
        OnPropertyChanged(nameof(CdModeNote));
        OnPropertyChanged(nameof(CdAlbumText));
        OnPropertyChanged(nameof(HasCdAlbumText));
        OnPropertyChanged(nameof(CdImportButtonText));
        OnPropertyChanged(nameof(CdTimeText));
        OnPropertyChanged(nameof(CdProgressTitle));
        OnPropertyChanged(nameof(FocusedCdTrack));
        OnPropertyChanged(nameof(HasFocusedCdTrack));
        OnPropertyChanged(nameof(CdRangeStartText));
        OnPropertyChanged(nameof(CdRangeEndText));
        ImportCdCommand.NotifyCanExecuteChanged();
    }

    private async Task ImportCdAsync()
    {
        if (_cdInfo is null || _selectedDrive is null)
        {
            return;
        }

        List<CdTrackItem> chosen = [.. CdTracks.Where(item => item.IsChecked)];
        if (chosen.Count == 0)
        {
            return;
        }

        using CancellationTokenSource cancellation = new();
        _cdCancellation = cancellation;
        IsCdImporting = true;
        foreach (CdTrackItem item in chosen)
        {
            SetCdState(item, "Rec_Cd_StateWaiting", RecordingTone.Neutral);
        }

        CultureInfo culture = _localization.CurrentCulture;
        double totalSeconds = Math.Max(0.001, chosen.Sum(item => item.RangeSeconds));
        double doneSeconds = 0;
        List<CdImportedTrack> imported = [];
        string drive = _selectedDrive.Drive;
        string album = _cdInfo.AlbumTitle;
        CdImportTarget target = _cdTarget;
        Stopwatch watch = Stopwatch.StartNew();
        try
        {
            for (int index = 0; index < chosen.Count; index++)
            {
                CdTrackItem item = chosen[index];
                item.IsReading = true;
                _cdProgressTitle = string.Format(culture, _localization["Rec_Cd_ProgressTitle"], index + 1, chosen.Count);
                OnPropertyChanged(nameof(CdProgressTitle));
                double itemSeconds = item.RangeSeconds;
                double before = doneSeconds;
                string baseName = (album.Length > 0 ? album + " - " : string.Empty) + item.NumberText + " " + item.Title;
                string path = _context.CdTargetPath(baseName);
                Progress<AudioCdReadProgress> progress = new(update =>
                {
                    SetCdState(item, string.Format(culture, _localization["Rec_Cd_StateReading"], (int)Math.Round(update.Fraction * 100)), RecordingTone.Accent, isFormatted: true);
                    UpdateCdProgress(before + (update.Fraction * itemSeconds), totalSeconds, update.SpeedFactor, watch.Elapsed.TotalSeconds, culture);
                });
                AudioCdReadRequest request = new(drive, item.Track, item.StartSeconds, item.EndSeconds, path, _cdReadOffsetSamples, _cdMaximumRetries, _cdReadSpeedFactor);
                AudioCdReadResult result = await _context.Sources.Service.ReadAudioCdTrackAsync(request, progress, cancellation.Token).ConfigureAwait(true);
                item.IsReading = false;
                if (result.UncertainBlocks > 0)
                {
                    SetCdState(item, string.Format(culture, _localization["Rec_Cd_StateUncertain"], result.UncertainBlocks), RecordingTone.Warn, isFormatted: true);
                }
                else
                {
                    SetCdState(item, "Rec_Cd_StateDone", RecordingTone.Ok);
                }

                doneSeconds += itemSeconds;
                UpdateCdProgress(doneSeconds, totalSeconds, 0, watch.Elapsed.TotalSeconds, culture);
                imported.Add(new CdImportedTrack(result.FilePath, item.Title, result.Frames));
            }

            _context.PlaceCdTracks?.Invoke(Track, imported, target);
        }
        catch (OperationCanceledException)
        {
            foreach (CdTrackItem item in chosen.Where(item => item.StateTone is RecordingTone.Neutral or RecordingTone.Accent))
            {
                item.IsReading = false;
                SetCdState(item, "Rec_Cd_StateCancelled", RecordingTone.Neutral);
            }

            if (imported.Count > 0)
            {
                _context.PlaceCdTracks?.Invoke(Track, imported, target);
            }
        }
        catch (IOException exception)
        {
            foreach (CdTrackItem item in chosen.Where(item => item.IsReading))
            {
                item.IsReading = false;
                SetCdState(item, "Rec_Cd_StateFailed", RecordingTone.Error);
            }

            _context.ReportStatus?.Invoke(string.Format(culture, _localization["Rec_Cd_ImportFailed"], exception.Message));
        }
        finally
        {
            _cdCancellation = null;
            _cdProgressTitle = string.Empty;
            _cdSpeedText = string.Empty;
            _cdRemainingText = string.Empty;
            IsCdImporting = false;
            OnPropertyChanged(nameof(CdProgressTitle));
            OnPropertyChanged(nameof(CdSpeedText));
            OnPropertyChanged(nameof(CdRemainingText));
        }
    }

    private void SetCdState(CdTrackItem item, string keyOrText, RecordingTone tone, bool isFormatted = false)
    {
        item.StateText = isFormatted ? keyOrText : _localization[keyOrText];
        item.StateTone = tone;
    }

    private void UpdateCdProgress(double doneSeconds, double totalSeconds, double speedFactor, double elapsedSeconds, CultureInfo culture)
    {
        _cdProgress = Math.Clamp(doneSeconds / totalSeconds, 0, 1);
        _cdTimeText = string.Format(culture, _localization["Rec_Cd_TimeOf"], FormatDuration(doneSeconds), FormatDuration(totalSeconds));
        double rate = elapsedSeconds > 0.5 ? doneSeconds / elapsedSeconds : speedFactor;
        if (speedFactor > 0)
        {
            _cdSpeedText = string.Format(culture, _localization["Rec_Cd_Speed"], speedFactor.ToString("0.0", culture));
        }

        double remaining = rate > 0 ? (totalSeconds - doneSeconds) / rate : 0;
        _cdRemainingText = remaining <= 0 ? string.Empty
            : remaining < 60 ? string.Format(culture, _localization["Rec_Cd_RemainingSeconds"], (int)Math.Ceiling(remaining))
            : string.Format(culture, _localization["Rec_Cd_Remaining"], (int)Math.Ceiling(remaining / 60));
        OnPropertyChanged(nameof(CdProgress));
        OnPropertyChanged(nameof(CdTimeText));
        OnPropertyChanged(nameof(CdSpeedText));
        OnPropertyChanged(nameof(CdRemainingText));
    }
}
