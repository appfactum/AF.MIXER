using AF.Mixer.Engine.Stems;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Stems;

/// <summary>Eine Möglichkeit einer Auswahl (Gerät, Ablageort, Modell) als Knopf.</summary>
public sealed class StemOptionViewModel : ObservableObject
{
    private readonly Func<bool> _isSelected;
    private readonly Action _select;

    internal StemOptionViewModel(string name, string note, string sizeText, Func<bool> isSelected, Action select)
    {
        Name = name;
        Note = note;
        SizeText = sizeText;
        _isSelected = isSelected;
        _select = select;
    }

    /// <summary>Name.</summary>
    public string Name { get; internal set; }

    /// <summary>Kurzbeschreibung.</summary>
    public string Note { get; internal set; }

    /// <summary>Größe („166 MB“); leer, wenn keine.</summary>
    public string SizeText { get; internal set; }

    /// <summary>Gewählt (zum Binden an Optionsfelder).</summary>
    public bool IsSelected
    {
        get => _isSelected();
        set
        {
            if (value && !_isSelected())
            {
                _select();
            }

            OnPropertyChanged();
        }
    }

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// Dialog „Modell für Stems laden“: drei Möglichkeiten (HTDemucs v4, HTDemucs FT, eigene ONNX-Datei), Lizenzvermerk,
/// Rechengerät; „Laden und trennen“ lädt mit Fortschritt und prüft die Prüfsumme.
/// </summary>
public sealed class StemModelDialogViewModel : ObservableObject, IDisposable
{
    private readonly StemService _service;
    private readonly ILocalizationService _localization;
    private string _selectedIdentifier;
    private string _customPath;
    private bool _isDownloading;
    private double _downloadFraction;
    private string _errorText = string.Empty;
    private CancellationTokenSource? _download;

    /// <summary>Erzeugt den Dialog.</summary>
    public StemModelDialogViewModel(StemService service, ILocalizationService localization)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _localization = localization;
        _selectedIdentifier = service.Settings.ModelIdentifier;
        _customPath = service.Settings.CustomModelPath;
        List<StemOptionViewModel> options = [.. StemModelCatalog.All.Select(model => new StemOptionViewModel(
            model.Name.ForCulture(localization.CurrentCulture),
            model.Note.ForCulture(localization.CurrentCulture),
            FormatBytes(model.ApproximateBytes, localization.CurrentCulture),
            () => _selectedIdentifier == model.Identifier,
            () => Select(model.Identifier)))];
        options.Add(new StemOptionViewModel(
            localization["Stems_CustomModel"],
            localization["Stems_CustomModelNote"],
            string.Empty,
            () => _selectedIdentifier == StemSettings.CustomModel,
            () => Select(StemSettings.CustomModel)));
        Options = options;
        Devices = StemSettingsViewModel.CreateDeviceOptions(service, localization);
        StartCommand = new AsyncRelayCommand(StartAsync, () => !_isDownloading && (_selectedIdentifier != StemSettings.CustomModel || File.Exists(_customPath)));
        CancelCommand = new RelayCommand(Cancel);
        ChooseFileCommand = new RelayCommand(() => ChooseCustomFile?.Invoke());
    }

    /// <summary>Die drei Möglichkeiten.</summary>
    public IReadOnlyList<StemOptionViewModel> Options { get; }

    /// <summary>Rechengerät (Automatisch, Grafikkarte, Prozessor).</summary>
    public IReadOnlyList<StemOptionViewModel> Devices { get; }

    /// <summary>Lizenzvermerk des gewählten Modells.</summary>
    public string LicenseNote => SelectedModel?.LicenseNote.ForCulture(_localization.CurrentCulture) ?? _localization["Stems_CustomModelLicense"];

    /// <summary>Seite mit dem Lizenzvermerk; leer bei eigener Datei.</summary>
    public string LicenseUrl => SelectedModel?.LicenseUrl ?? string.Empty;

    /// <summary>Es gibt eine Seite mit dem Lizenzvermerk.</summary>
    public bool HasLicenseUrl => LicenseUrl.Length > 0;

    /// <summary>Eigene Datei gewählt.</summary>
    public bool IsCustomSelected => _selectedIdentifier == StemSettings.CustomModel;

    /// <summary>Gewählte eigene Datei („keine gewählt“).</summary>
    public string CustomFileText => File.Exists(_customPath) ? Path.GetFileName(_customPath) : _localization["Stems_NoFileChosen"];

    /// <summary>Lädt gerade.</summary>
    public bool IsDownloading
    {
        get => _isDownloading;
        private set
        {
            if (SetProperty(ref _isDownloading, value))
            {
                StartCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(StartText));
            }
        }
    }

    /// <summary>Anteil des Ladens 0 … 1.</summary>
    public double DownloadFraction
    {
        get => _downloadFraction;
        private set
        {
            if (SetProperty(ref _downloadFraction, value))
            {
                OnPropertyChanged(nameof(DownloadText));
            }
        }
    }

    /// <summary>„48 von 166 MB“.</summary>
    public string DownloadText => SelectedModel is { } model
        ? string.Format(_localization.CurrentCulture, _localization["Stems_DownloadProgress"], FormatBytes((long)(model.ApproximateBytes * _downloadFraction), _localization.CurrentCulture), FormatBytes(model.ApproximateBytes, _localization.CurrentCulture))
        : string.Empty;

    /// <summary>„Laden und trennen“ bzw. „Trennen“ (eigene Datei oder schon geladen).</summary>
    public string StartText => IsCustomSelected || (SelectedModel is { } model && _service.Store.IsInstalled(model)) ? _localization["Stems_Separate"] : _localization["Stems_LoadAndSeparate"];

    /// <summary>Fehler beim Laden.</summary>
    public string ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    /// <summary>Es gibt einen Fehler.</summary>
    public bool HasError => _errorText.Length > 0;

    /// <summary>Ergebnis: true, wenn ein Modell bereitsteht.</summary>
    public bool Result { get; private set; }

    /// <summary>„Laden und trennen“.</summary>
    public IAsyncRelayCommand StartCommand { get; }

    /// <summary>„Abbrechen“ (bricht auch ein laufendes Laden ab).</summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>„Wählen …“ für die eigene Datei.</summary>
    public IRelayCommand ChooseFileCommand { get; }

    /// <summary>Die Ansicht zeigt den Dateidialog und ruft danach <see cref="SetCustomFile"/>.</summary>
    public Action? ChooseCustomFile { get; set; }

    /// <summary>Das Fenster soll sich schließen (mit <see cref="Result"/>).</summary>
    public event EventHandler? CloseRequested;

    private StemModelInfo? SelectedModel => StemModelCatalog.Find(_selectedIdentifier);

    /// <inheritdoc />
    public void Dispose()
    {
        _download?.Cancel();
        _download?.Dispose();
        _download = null;
    }

    /// <summary>Übernimmt die gewählte eigene ONNX-Datei.</summary>
    public void SetCustomFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _customPath = path;
        _selectedIdentifier = StemSettings.CustomModel;
        RefreshSelection();
    }

    private void Select(string identifier)
    {
        if (_isDownloading)
        {
            return;
        }

        _selectedIdentifier = identifier;
        ErrorText = string.Empty;
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        foreach (StemOptionViewModel option in Options)
        {
            option.Refresh();
        }

        OnPropertyChanged(nameof(LicenseNote));
        OnPropertyChanged(nameof(LicenseUrl));
        OnPropertyChanged(nameof(HasLicenseUrl));
        OnPropertyChanged(nameof(IsCustomSelected));
        OnPropertyChanged(nameof(CustomFileText));
        OnPropertyChanged(nameof(StartText));
        OnPropertyChanged(nameof(DownloadText));
        StartCommand.NotifyCanExecuteChanged();
    }

    private async Task StartAsync()
    {
        ErrorText = string.Empty;
        if (_selectedIdentifier == StemSettings.CustomModel)
        {
            _service.SelectModel(StemSettings.CustomModel, _customPath);
            Close(_service.IsModelReady);
            return;
        }

        StemModelInfo model = SelectedModel ?? StemModelCatalog.HtDemucs;
        if (!_service.Store.IsInstalled(model))
        {
            _download = new CancellationTokenSource();
            IsDownloading = true;
            DownloadFraction = 0.0;
            try
            {
                await _service.InstallAsync(model, new SynchronousProgress(value => DownloadFraction = value), _download.Token).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                ErrorText = _localization["Stems_DownloadCancelled"];
                return;
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ErrorText = string.Format(_localization.CurrentCulture, _localization["Stems_DownloadFailed"], exception.Message);
                return;
            }
            finally
            {
                IsDownloading = false;
                _download.Dispose();
                _download = null;
            }
        }

        _service.SelectModel(model.Identifier);
        Close(_service.IsModelReady);
    }

    private void Cancel()
    {
        if (_download is { } download)
        {
            download.Cancel();
            return;
        }

        Close(false);
    }

    private void Close(bool result)
    {
        Result = result;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>„166 MB“, „1,26 GB“.</summary>
    public static string FormatBytes(long bytes, CultureInfo culture)
    {
        const double Megabyte = 1024.0 * 1024.0;
        double megabytes = Math.Max(0, bytes) / Megabyte;
        return megabytes >= 1000.0
            ? string.Format(culture, "{0:0.00} GB", megabytes / 1000.0)
            : string.Format(culture, "{0:0} MB", megabytes);
    }

    // Fortschritt ohne Umweg über den Synchronisationskontext (Werte kommen schon im UI-Thread an bzw. werden nur gesetzt).
    private sealed class SynchronousProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}

/// <summary>Eine Zeile der Modell-Liste in Einstellungen › KI-Modelle.</summary>
public sealed class StemModelRowViewModel : ObservableObject
{
    private readonly StemSettingsViewModel _owner;

    internal StemModelRowViewModel(StemSettingsViewModel owner, StemModelInfo? model)
    {
        _owner = owner;
        Model = model;
        ActionCommand = new AsyncRelayCommand(() => owner.RunRowActionAsync(this), () => !IsBusy);
    }

    /// <summary>Modell; null = eigene ONNX-Datei.</summary>
    public StemModelInfo? Model { get; }

    /// <summary>Name.</summary>
    public string Name => Model?.Name.ForCulture(_owner.Culture) is { } name ? ShortName(name) : _owner.Text("Stems_CustomModelShort");

    /// <summary>„Standard · geprüft“, „nicht geladen“, „wird geladen … 34 %“.</summary>
    public string StateText => _owner.StateOf(this);

    /// <summary>„166 MB“ bzw. „—“.</summary>
    public string SizeText => _owner.SizeOf(this);

    /// <summary>„Entfernen“, „Laden“, „Wählen …“.</summary>
    public string ActionText => _owner.ActionOf(this);

    /// <summary>Lädt gerade.</summary>
    public bool IsBusy { get; internal set; }

    /// <summary>Anteil des Ladens.</summary>
    public double Fraction { get; internal set; }

    /// <summary>Zum Standard machen (Klick auf die Zeile).</summary>
    public bool IsDefault
    {
        get => _owner.IsDefault(this);
        set
        {
            if (value)
            {
                _owner.MakeDefault(this);
            }
        }
    }

    /// <summary>Laden, Entfernen oder Datei wählen.</summary>
    public IAsyncRelayCommand ActionCommand { get; }

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        ActionCommand.NotifyCanExecuteChanged();
    }

    // „HTDemucs v4 – empfohlen“ → „HTDemucs v4“.
    private static string ShortName(string name)
    {
        int dash = name.IndexOf(" – ", StringComparison.Ordinal);
        return dash > 0 ? name[..dash] : name;
    }
}

/// <summary>
/// Einstellungen › KI-Modelle: geladene Modelle (Standard, prüfen, laden, entfernen, eigene Datei), Rechengerät, wo die
/// Stems liegen und wie viel Platz der gemeinsame Zwischenspeicher belegt.
/// </summary>
public sealed class StemSettingsViewModel : ObservableObject
{
    private readonly StemService _service;
    private readonly ILocalizationService _localization;
    private readonly IDialogService _dialogs;
    private readonly IFileDialogService _files;

    /// <summary>Erzeugt die Seite.</summary>
    public StemSettingsViewModel(StemService service, ILocalizationService localization, IDialogService dialogs, IFileDialogService files)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _localization = localization;
        _dialogs = dialogs;
        _files = files;
        Rows = [.. StemModelCatalog.All.Select(model => new StemModelRowViewModel(this, model)), new StemModelRowViewModel(this, null)];
        Devices = CreateDeviceOptions(service, localization);
        Locations =
        [
            Location(StemStorageLocation.ProjectFolder, "Stems_LocationProject"),
            Location(StemStorageLocation.NextToSong, "Stems_LocationNextToSong"),
            Location(StemStorageLocation.SharedCache, "Stems_LocationShared"),
        ];
        CleanUpCommand = new RelayCommand(CleanUp, () => SharedCacheBytes() > 0);
    }

    /// <summary>Modelle.</summary>
    public IReadOnlyList<StemModelRowViewModel> Rows { get; }

    /// <summary>Rechengerät.</summary>
    public IReadOnlyList<StemOptionViewModel> Devices { get; }

    /// <summary>Ablageorte.</summary>
    public IReadOnlyList<StemOptionViewModel> Locations { get; }

    /// <summary>„Belegt: 412 MB“ (gemeinsamer Zwischenspeicher).</summary>
    public string UsedSpaceText => string.Format(Culture, Text("Stems_UsedSpace"), StemModelDialogViewModel.FormatBytes(SharedCacheBytes(), Culture));

    /// <summary>Leert den gemeinsamen Zwischenspeicher (nach Rückfrage).</summary>
    public IRelayCommand CleanUpCommand { get; }

    internal CultureInfo Culture => _localization.CurrentCulture;

    internal string Text(string key) => _localization[key];

    /// <summary>Zeilen, Auswahl und Platz neu lesen.</summary>
    public void Refresh()
    {
        foreach (StemModelRowViewModel row in Rows)
        {
            row.Refresh();
        }

        foreach (StemOptionViewModel option in Devices.Concat(Locations))
        {
            option.Refresh();
        }

        OnPropertyChanged(nameof(UsedSpaceText));
        CleanUpCommand.NotifyCanExecuteChanged();
    }

    internal static IReadOnlyList<StemOptionViewModel> CreateDeviceOptions(StemService service, ILocalizationService localization)
    {
        List<StemOptionViewModel> options = [];
        foreach ((StemDevice device, string key, string noteKey) in new[]
        {
            (StemDevice.Automatic, "Stems_DeviceAutomatic", "Stems_DeviceAutomaticNote"),
            (StemDevice.Gpu, "Stems_DeviceGpu", "Stems_DeviceGpuNote"),
            (StemDevice.Cpu, "Stems_DeviceCpu", "Stems_DeviceCpuNote"),
        })
        {
            options.Add(new StemOptionViewModel(localization[key], localization[noteKey], string.Empty, () => service.Settings.Device == device, () =>
            {
                service.Settings.Device = device;
                service.SaveSettings();
                foreach (StemOptionViewModel option in options)
                {
                    option.Refresh();
                }
            }));
        }

        return options;
    }

    internal bool IsDefault(StemModelRowViewModel row) => row.Model is { } model
        ? _service.Settings.ModelIdentifier == model.Identifier
        : _service.Settings.ModelIdentifier == StemSettings.CustomModel;

    internal void MakeDefault(StemModelRowViewModel row)
    {
        if (row.Model is { } model)
        {
            _service.SelectModel(model.Identifier);
        }
        else if (File.Exists(_service.Settings.CustomModelPath))
        {
            _service.SelectModel(StemSettings.CustomModel);
        }

        Refresh();
    }

    internal string StateOf(StemModelRowViewModel row)
    {
        if (row.IsBusy)
        {
            return string.Format(Culture, Text("Stems_StateDownloading"), row.Fraction * 100.0);
        }

        bool isReady = row.Model is { } model ? _service.Store.IsInstalled(model) : File.Exists(_service.Settings.CustomModelPath);
        string state = row.Model is null && isReady ? Path.GetFileName(_service.Settings.CustomModelPath)
            : row.Model is null ? Text("Stems_NoFileChosen")
            : isReady ? Text("Stems_StateVerified") : Text("Stems_StateNotLoaded");
        return IsDefault(row) && isReady ? Text("Stems_StateDefault") + " · " + state : state;
    }

    internal string SizeOf(StemModelRowViewModel row)
    {
        if (row.Model is { } model)
        {
            long installed = _service.Store.InstalledBytes(model);
            return StemModelDialogViewModel.FormatBytes(installed > 0 && _service.Store.IsInstalled(model) ? installed : model.ApproximateBytes, Culture);
        }

        return File.Exists(_service.Settings.CustomModelPath) ? StemModelDialogViewModel.FormatBytes(new FileInfo(_service.Settings.CustomModelPath).Length, Culture) : "—";
    }

    internal string ActionOf(StemModelRowViewModel row) => row.Model is { } model
        ? (row.IsBusy ? Text("Stems_Cancel") : _service.Store.IsInstalled(model) ? Text("Stems_Remove") : Text("Stems_Load"))
        : Text("Stems_Choose");

    internal async Task RunRowActionAsync(StemModelRowViewModel row)
    {
        if (row.Model is not { } model)
        {
            if (_files.ShowOpenModelFileDialog(Text("Stems_CustomModel")) is { } path)
            {
                _service.SelectModel(StemSettings.CustomModel, path);
            }

            Refresh();
            return;
        }

        if (_service.Store.IsInstalled(model))
        {
            if (_dialogs.Confirm(Text("Stems_RemoveTitle"), string.Format(Culture, Text("Stems_RemoveMessage"), row.Name)))
            {
                _service.Remove(model);
            }

            Refresh();
            return;
        }

        row.IsBusy = true;
        row.Fraction = 0.0;
        row.Refresh();
        try
        {
            await _service.InstallAsync(model, new RowProgress(_dialogs, row), CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException or OperationCanceledException)
        {
            _dialogs.Confirm(Text("Stems_DownloadFailedTitle"), string.Format(Culture, Text("Stems_DownloadFailed"), exception.Message));
        }
        finally
        {
            row.IsBusy = false;
            Refresh();
        }
    }

    private StemOptionViewModel Location(StemStorageLocation location, string key) => new(Text(key), string.Empty, string.Empty, () => _service.Settings.Location == location, () =>
    {
        _service.Settings.Location = location;
        _service.SaveSettings();
        foreach (StemOptionViewModel option in Locations)
        {
            option.Refresh();
        }
    });

    private static long SharedCacheBytes()
    {
        try
        {
            return Directory.Exists(StemFiles.SharedCacheRoot)
                ? new DirectoryInfo(StemFiles.SharedCacheRoot).EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length)
                : 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private void CleanUp()
    {
        if (!_dialogs.Confirm(Text("Stems_CleanUpTitle"), string.Format(Culture, Text("Stems_CleanUpMessage"), StemModelDialogViewModel.FormatBytes(SharedCacheBytes(), Culture))))
        {
            return;
        }

        foreach (string folder in Directory.Exists(StemFiles.SharedCacheRoot) ? Directory.GetDirectories(StemFiles.SharedCacheRoot) : [])
        {
            if (_service.Jobs.Any(job => job.IsRunning && string.Equals(job.OutputFolder, folder, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }

        Refresh();
    }

    private sealed class RowProgress(IDialogService dialogs, StemModelRowViewModel row) : IProgress<double>
    {
        public void Report(double value) => dialogs.RunOnUiThread(() =>
        {
            row.Fraction = value;
            row.Refresh();
        });
    }
}
