using System.Collections.ObjectModel;
using AF.Mixer.Engine.Stems;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Stems;

/// <summary>Zustand einer Stem-Trennung.</summary>
public enum StemJobState
{
    /// <summary>Rechnet.</summary>
    Running,

    /// <summary>Fertig: vier Stem-Dateien liegen im Ordner.</summary>
    Done,

    /// <summary>Fehlgeschlagen (Text in <see cref="StemJobViewModel.ErrorText"/>).</summary>
    Failed,

    /// <summary>Abgebrochen.</summary>
    Cancelled,
}

/// <summary>
/// Eine laufende oder beendete Stem-Trennung: Fortschritt je Abschnitt, schon spielbarer Teil, Gerät, Abbruch.
/// </summary>
public sealed class StemJobViewModel : ObservableObject, IDisposable
{
    private readonly ILocalizationService _localization;
    private readonly CancellationTokenSource _cancellation = new();
    private StemJobState _state = StemJobState.Running;
    private StemProgress _progress;
    private string _deviceName = string.Empty;
    private string _errorText = string.Empty;

    internal StemJobViewModel(ILocalizationService localization, string songPath, string outputFolder, bool hasPartialStems)
    {
        _localization = localization;
        SongPath = songPath;
        OutputFolder = outputFolder;
        HasPartialStems = hasPartialStems;
        CancelCommand = new RelayCommand(Cancel, () => IsRunning);
    }

    /// <summary>Song.</summary>
    public string SongPath { get; }

    /// <summary>Ordner der Stems.</summary>
    public string OutputFolder { get; }

    /// <summary>Fertige Abschnitte sind schon während der Trennung spielbar (Song mit 44,1 kHz).</summary>
    public bool HasPartialStems { get; }

    /// <summary>Zustand.</summary>
    public StemJobState State
    {
        get => _state;
        internal set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(IsRunning));
                OnPropertyChanged(nameof(IsDone));
                OnPropertyChanged(nameof(HasFailed));
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(ReadyText));
                CancelCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Rechnet noch.</summary>
    public bool IsRunning => _state == StemJobState.Running;

    /// <summary>Fertig.</summary>
    public bool IsDone => _state == StemJobState.Done;

    /// <summary>Fehlgeschlagen.</summary>
    public bool HasFailed => _state == StemJobState.Failed;

    /// <summary>Anteil 0 … 1.</summary>
    public double Fraction => _state == StemJobState.Done ? 1.0 : _progress.Fraction;

    /// <summary>„34 %“.</summary>
    public string PercentText => string.Format(_localization.CurrentCulture, "{0:0} %", Fraction * 100.0);

    /// <summary>Fertige Abschnitte.</summary>
    public int Segment => _progress.Segment;

    /// <summary>Anzahl der Abschnitte.</summary>
    public int SegmentCount => _progress.SegmentCount;

    /// <summary>Endgültig fertiger Teil des Songs in Sekunden.</summary>
    public double ReadySeconds => _progress.ReadyFrames / (double)StemModelInfo.SampleRate;

    /// <summary>Gerät der Rechnung („DirectML“, „CPU“).</summary>
    public string DeviceName
    {
        get => _deviceName;
        internal set
        {
            if (SetProperty(ref _deviceName, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    /// <summary>„Abschnitt 9 von 27 · Grafikkarte“ bzw. „Stems fertig · Grafikkarte“.</summary>
    public string StatusText
    {
        get
        {
            string device = DeviceText(_localization, _deviceName);
            string state = _state switch
            {
                StemJobState.Done => _localization["Stems_JobDone"],
                StemJobState.Failed => _localization["Stems_JobFailed"],
                StemJobState.Cancelled => _localization["Stems_JobCancelled"],
                _ when _progress.SegmentCount == 0 => _localization["Stems_JobStarting"],
                _ => string.Format(_localization.CurrentCulture, _localization["Stems_JobSegment"], _progress.Segment, _progress.SegmentCount),
            };
            return device.Length == 0 || _state is StemJobState.Failed or StemJobState.Cancelled ? state : state + " · " + device;
        }
    }

    /// <summary>„Die ersten 1:15 sind schon spielbar …“ (nur während der Trennung).</summary>
    public string ReadyText
    {
        get
        {
            if (_state != StemJobState.Running)
            {
                return string.Empty;
            }

            if (!HasPartialStems)
            {
                return _localization["Stems_ReadyAtEnd"];
            }

            if (_progress.ReadyFrames <= 0)
            {
                return _localization["Stems_ReadySoon"];
            }

            TimeSpan ready = TimeSpan.FromSeconds(Math.Floor(ReadySeconds));
            return string.Format(_localization.CurrentCulture, _localization["Stems_ReadyPart"], ready.ToString(ready.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Fehlermeldung.</summary>
    public string ErrorText
    {
        get => _errorText;
        internal set => SetProperty(ref _errorText, value ?? string.Empty);
    }

    /// <summary>Bricht die Trennung ab (die Teildateien werden gelöscht).</summary>
    public IRelayCommand CancelCommand { get; }

    internal CancellationToken Token => _cancellation.Token;

    /// <inheritdoc />
    public void Dispose() => _cancellation.Dispose();

    /// <summary>Name des Geräts in der Sprache der Oberfläche.</summary>
    public static string DeviceText(ILocalizationService localization, string deviceName)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return deviceName switch
        {
            "" or null => string.Empty,
            "DirectML" => localization["Stems_DeviceGpu"],
            "CPU" => localization["Stems_DeviceCpu"],
            _ => deviceName,
        };
    }

    internal void Report(StemProgress progress)
    {
        if (progress.Segment < _progress.Segment)
        {
            return;
        }

        _progress = progress;
        OnPropertyChanged(nameof(Fraction));
        OnPropertyChanged(nameof(PercentText));
        OnPropertyChanged(nameof(Segment));
        OnPropertyChanged(nameof(SegmentCount));
        OnPropertyChanged(nameof(ReadySeconds));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ReadyText));
    }

    internal void RefreshTexts() => OnPropertyChanged(string.Empty);

    private void Cancel()
    {
        if (IsRunning)
        {
            _cancellation.Cancel();
        }
    }
}

/// <summary>
/// Stem-Trennung für den AF Sampler: hält das gewählte Modell bereit (laden, prüfen, eigene Datei), startet die Trennung
/// im Helfer-Prozess und meldet Fortschritt und Ende. Eine Trennung je Ordner; weitere Songs warten nicht aufeinander.
/// </summary>
public sealed class StemService : ObservableObject
{
    private readonly ILocalizationService _localization;
    private readonly IDialogService _dialogs;
    private readonly Func<StemSettings> _settings;
    private readonly Action _saveSettings;

    /// <summary>Erzeugt den Dienst.</summary>
    /// <param name="localization">Texte.</param>
    /// <param name="dialogs">Dialoge (Modell laden, UI-Thread).</param>
    /// <param name="store">Ablage der Modelle.</param>
    /// <param name="settings">Einstellungen der Stem-Trennung.</param>
    /// <param name="saveSettings">Speichert die Programmeinstellungen.</param>
    public StemService(ILocalizationService localization, IDialogService dialogs, StemModelStore store, Func<StemSettings> settings, Action saveSettings)
    {
        _localization = localization;
        _dialogs = dialogs;
        Store = store;
        _settings = settings;
        _saveSettings = saveSettings;
    }

    /// <summary>Ablage der Modelle.</summary>
    public StemModelStore Store { get; }

    /// <summary>Einstellungen.</summary>
    public StemSettings Settings => _settings();

    /// <summary>Erzeugt die Trennung (Standard: Helfer-Prozess mit ONNX Runtime). Für Tests austauschbar.</summary>
    public Func<IReadOnlyList<string>, StemDevice, IStemBackend> BackendFactory { get; set; } = (modelFiles, device) =>
        new HostProcessStemBackend(HostProcessStemBackend.DefaultHostPath, modelFiles, device switch
        {
            StemDevice.Gpu => "gpu",
            StemDevice.Cpu => "cpu",
            _ => "auto",
        });

    /// <summary>Erzeugt die Verbindung zum Laden der Modelle. Für Tests austauschbar.</summary>
    public Func<HttpClient> HttpClientFactory { get; set; } = () => new HttpClient { Timeout = TimeSpan.FromMinutes(30) };

    /// <summary>Prüft, ob der Helfer-Prozess vorhanden ist (Standard: neben AF.Mixer.exe). Für Tests austauschbar.</summary>
    public Func<bool> IsHostAvailable { get; set; } = () => File.Exists(HostProcessStemBackend.DefaultHostPath);

    /// <summary>Laufende und beendete Trennungen dieser Sitzung.</summary>
    public ObservableCollection<StemJobViewModel> Jobs { get; } = [];

    /// <summary>Eine Trennung hat Fortschritt gemacht, ist fertig, fehlgeschlagen oder abgebrochen.</summary>
    public event EventHandler<StemJobViewModel>? JobChanged;

    /// <summary>Gewähltes Modell aus dem Katalog; null bei eigener Datei.</summary>
    public StemModelInfo? SelectedModel => Settings.ModelIdentifier == StemSettings.CustomModel ? null : StemModelCatalog.Find(Settings.ModelIdentifier) ?? StemModelCatalog.HtDemucs;

    /// <summary>Das gewählte Modell steht bereit (geladen und geprüft bzw. eigene Datei vorhanden).</summary>
    public bool IsModelReady => SelectedModel is { } model ? Store.IsInstalled(model) : File.Exists(Settings.CustomModelPath);

    /// <summary>Dateien des gewählten Modells.</summary>
    public IReadOnlyList<string> ModelFiles => SelectedModel is { } model ? Store.FilePaths(model) : [Settings.CustomModelPath];

    /// <summary>Laufende Trennung in einen Ordner.</summary>
    public StemJobViewModel? FindJob(string outputFolder)
        => Jobs.LastOrDefault(job => string.Equals(job.OutputFolder, outputFolder, StringComparison.OrdinalIgnoreCase));

    /// <summary>Wählt ein Modell (und speichert die Einstellungen).</summary>
    public void SelectModel(string identifier, string? customPath = null)
    {
        Settings.ModelIdentifier = string.IsNullOrWhiteSpace(identifier) ? StemSettings.DefaultModel : identifier;
        if (customPath is not null)
        {
            Settings.CustomModelPath = customPath;
        }

        _saveSettings();
        OnPropertyChanged(nameof(SelectedModel));
        OnPropertyChanged(nameof(IsModelReady));
    }

    /// <summary>Speichert geänderte Einstellungen.</summary>
    public void SaveSettings() => _saveSettings();

    /// <summary>
    /// Sorgt dafür, dass ein Modell bereitsteht: sofort true, wenn es schon geladen ist; sonst der Dialog „Modell für
    /// Stems laden“ (Lizenzvermerk, Laden). false, wenn der Nutzer abbricht.
    /// </summary>
    public bool EnsureModel()
    {
        if (IsModelReady)
        {
            return true;
        }

        using StemModelDialogViewModel dialog = new(this, _localization);
        bool isReady = _dialogs.ShowStemModelDialog(dialog) && IsModelReady;
        OnPropertyChanged(nameof(IsModelReady));
        return isReady;
    }

    /// <summary>Lädt ein Modell aus dem Katalog (mit Prüfsumme).</summary>
    public async Task InstallAsync(StemModelInfo model, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);
        using HttpClient client = HttpClientFactory();
        await Store.InstallAsync(model, client, progress, cancellationToken).ConfigureAwait(true);
        OnPropertyChanged(nameof(IsModelReady));
    }

    /// <summary>Entfernt ein geladenes Modell.</summary>
    public void Remove(StemModelInfo model)
    {
        Store.Remove(model);
        OnPropertyChanged(nameof(IsModelReady));
    }

    /// <summary>
    /// Startet die Trennung eines Songs in einen Ordner (läuft dort schon eine, wird sie zurückgegeben). Fortschritt,
    /// Ende und Fehler kommen im UI-Thread über <see cref="JobChanged"/>.
    /// </summary>
    public StemJobViewModel Start(string songPath, string outputFolder, double songSampleRate)
    {
        ArgumentException.ThrowIfNullOrEmpty(songPath);
        ArgumentException.ThrowIfNullOrEmpty(outputFolder);
        if (FindJob(outputFolder) is { IsRunning: true } running)
        {
            return running;
        }

        StemJobViewModel job = new(_localization, songPath, outputFolder, Math.Abs(songSampleRate - StemModelInfo.SampleRate) < 0.5);
        Jobs.Add(job);
        if (SelectedModel is null && !File.Exists(Settings.CustomModelPath))
        {
            Fail(job, _localization["Stems_NoModel"]);
            return job;
        }

        IStemBackend backend = BackendFactory(ModelFiles, Settings.Device);
        if (backend is HostProcessStemBackend && !IsHostAvailable())
        {
            Fail(job, _localization["Stems_HostMissing"]);
            return job;
        }

        _ = RunAsync(job, backend);
        return job;
    }

    /// <summary>Texte nach einem Sprachwechsel.</summary>
    public void RefreshLocalization()
    {
        foreach (StemJobViewModel job in Jobs)
        {
            job.RefreshTexts();
        }
    }

    private async Task RunAsync(StemJobViewModel job, IStemBackend backend)
    {
        UiProgress progress = new(_dialogs, step =>
        {
            if (!job.IsRunning)
            {
                return;
            }

            job.DeviceName = backend.DeviceName;
            job.Report(step);
            JobChanged?.Invoke(this, job);
        });
        try
        {
            await Task.Run(() => backend.RunAsync(job.SongPath, job.OutputFolder, progress, job.Token), job.Token).ConfigureAwait(false);
            _dialogs.RunOnUiThread(() =>
            {
                job.DeviceName = backend.DeviceName;
                job.State = StemFiles.HasFinalStems(job.OutputFolder) ? StemJobState.Done : StemJobState.Failed;
                if (job.HasFailed)
                {
                    job.ErrorText = _localization["Stems_JobFailed"];
                }

                JobChanged?.Invoke(this, job);
                job.Dispose();
            });
        }
        catch (OperationCanceledException)
        {
            _dialogs.RunOnUiThread(() =>
            {
                job.State = StemJobState.Cancelled;
                JobChanged?.Invoke(this, job);
                job.Dispose();
            });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Jede Störung beendet die Trennung mit einer Meldung (sonst bliebe sie für immer „läuft“).
            _dialogs.RunOnUiThread(() => Fail(job, exception.Message));
        }
    }

    private void Fail(StemJobViewModel job, string message)
    {
        job.ErrorText = message;
        job.State = StemJobState.Failed;
        JobChanged?.Invoke(this, job);
        job.Dispose();
    }

    // Fortschritt aus dem Lese-Thread des Helfers in den UI-Thread.
    private sealed class UiProgress(IDialogService dialogs, Action<StemProgress> report) : IProgress<StemProgress>
    {
        public void Report(StemProgress value) => dialogs.RunOnUiThread(() => report(value));
    }
}
