using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Samples;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Stems;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Samples;

/// <summary>Ein Paket der Sample-Bibliothek: Name, Inhalt, Größe, Zustand und eine Aktion (Laden, Abbrechen, Entfernen).</summary>
public sealed class SamplePackageRowViewModel : ObservableObject
{
    private readonly SampleLibraryViewModel _owner;
    private CancellationTokenSource? _download;

    internal SamplePackageRowViewModel(SampleLibraryViewModel owner, VcslPackage package, long sizeBytes)
    {
        _owner = owner;
        Package = package;
        SizeBytes = sizeBytes;
        ActionCommand = new AsyncRelayCommand(RunActionAsync);
    }

    /// <summary>Paket.</summary>
    public VcslPackage Package { get; }

    /// <summary>Größe in Bytes.</summary>
    public long SizeBytes { get; }

    /// <summary>Name.</summary>
    public string Name => Package.Name.ForCulture(_owner.Culture);

    /// <summary>Inhalt in einem Satz.</summary>
    public string Description => Package.Description.ForCulture(_owner.Culture);

    /// <summary>„850 MB“.</summary>
    public string SizeText => StemModelDialogViewModel.FormatBytes(SizeBytes, _owner.Culture);

    /// <summary>Vollständig geladen.</summary>
    public bool IsInstalled => _owner.Library.IsInstalled(Package);

    /// <summary>Lädt gerade.</summary>
    public bool IsDownloading => _download is not null;

    /// <summary>Anteil des Ladens 0 … 1.</summary>
    public double Fraction { get; private set; }

    /// <summary>Fehler des letzten Ladens (leer, wenn keiner).</summary>
    public string ErrorText { get; private set; } = string.Empty;

    /// <summary>„Geladen“, „Nicht geladen“, „Wird geladen … 34 %“ oder der Fehler.</summary>
    public string StateText => IsDownloading ? string.Format(_owner.Culture, _owner.Text("SampleLibrary_Downloading"), Fraction * 100.0)
        : ErrorText.Length > 0 ? ErrorText
        : IsInstalled ? _owner.Text("SampleLibrary_Installed")
        : _owner.Text("SampleLibrary_NotInstalled");

    /// <summary>„Laden“, „Abbrechen“ oder „Entfernen“.</summary>
    public string ActionText => _owner.Text(IsDownloading ? "SampleLibrary_Cancel" : IsInstalled ? "SampleLibrary_Remove" : "SampleLibrary_Download");

    /// <summary>Laden, Abbrechen oder Entfernen.</summary>
    public IAsyncRelayCommand ActionCommand { get; }

    /// <summary>Lädt das Paket (nichts, wenn es schon geladen ist oder gerade lädt).</summary>
    public async Task DownloadAsync()
    {
        if (IsDownloading || IsInstalled)
        {
            return;
        }

        using CancellationTokenSource cancellation = new();
        _download = cancellation;
        ErrorText = string.Empty;
        Fraction = 0.0;
        Refresh();
        try
        {
            using HttpClient http = _owner.HttpClientFactory();
            await _owner.Library.InstallAsync(Package, http, new UiProgress(_owner.Dialogs, value =>
            {
                Fraction = value;
                OnPropertyChanged(nameof(Fraction));
                OnPropertyChanged(nameof(StateText));
            }), cancellation.Token).ConfigureAwait(true);
            _owner.OnPackagesChanged();
        }
        catch (OperationCanceledException)
        {
            // Abgebrochen: fertige Dateien bleiben, das nächste Laden setzt fort.
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            ErrorText = _owner.Text("SampleLibrary_Failed");
        }
        finally
        {
            _download = null;
            Refresh();
        }
    }

    /// <summary>Bricht ein laufendes Laden ab.</summary>
    public void Cancel() => _download?.Cancel();

    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        ActionCommand.NotifyCanExecuteChanged();
        _owner.RefreshSummary();
    }

    private async Task RunActionAsync()
    {
        if (IsDownloading)
        {
            Cancel();
        }
        else if (IsInstalled)
        {
            if (_owner.Dialogs.Confirm(_owner.Text("SampleLibrary_RemoveTitle"), string.Format(_owner.Culture, _owner.Text("SampleLibrary_RemoveMessage"), Name)))
            {
                _owner.Library.Remove(Package);
                _owner.OnPackagesChanged();
                Refresh();
            }
        }
        else
        {
            await DownloadAsync().ConfigureAwait(true);
        }
    }

    // Fortschritt im UI-Thread melden.
    private sealed class UiProgress(IDialogService dialogs, Action<double> report) : IProgress<double>
    {
        public void Report(double value) => dialogs.RunOnUiThread(() => report(value));
    }
}

/// <summary>
/// Sample-Bibliothek (Einstellungen und Ersteinrichtung): Pakete der VCSL laden, abbrechen und entfernen. Geladen wird
/// im Hintergrund; neue Klänge erscheinen danach im Klang-Browser und in den Klangmenüs von AF Sampler und AF Pads.
/// </summary>
public sealed class SampleLibraryViewModel : ObservableObject
{
    private readonly ILocalizationService _localization;
    private readonly Action _packagesChanged;

    /// <summary>Erzeugt die Bibliothek.</summary>
    /// <param name="library">Ablage der VCSL.</param>
    /// <param name="localization">Texte.</param>
    /// <param name="dialogs">Rückfragen, UI-Thread.</param>
    /// <param name="packagesChanged">Wird nach Laden oder Entfernen gerufen (Browser auffrischen).</param>
    public SampleLibraryViewModel(VcslLibrary library, ILocalizationService localization, IDialogService dialogs, Action packagesChanged)
    {
        Library = library ?? throw new ArgumentNullException(nameof(library));
        _localization = localization;
        Dialogs = dialogs;
        _packagesChanged = packagesChanged;
        Rows = [.. VcslPackages.All.Select(package => new SamplePackageRowViewModel(this, package, library.SizeOf(package)))];
        DownloadAllCommand = new AsyncRelayCommand(DownloadAllAsync, () => Rows.Any(row => !row.IsInstalled && !row.IsDownloading));
    }

    /// <summary>Ablage der VCSL.</summary>
    public VcslLibrary Library { get; }

    /// <summary>Pakete.</summary>
    public IReadOnlyList<SamplePackageRowViewModel> Rows { get; }

    /// <summary>Erzeugt den Client zum Laden (Tests setzen einen eigenen).</summary>
    public Func<HttpClient> HttpClientFactory { get; set; } = () => new HttpClient { Timeout = TimeSpan.FromMinutes(30) };

    /// <summary>„Alle laden“.</summary>
    public IAsyncRelayCommand DownloadAllCommand { get; }

    /// <summary>„Belegt: 1,2 GB von 2,2 GB“.</summary>
    public string UsedSpaceText => string.Format(
        Culture,
        Text("SampleLibrary_UsedSpace"),
        StemModelDialogViewModel.FormatBytes(Rows.Where(row => row.IsInstalled).Sum(row => row.SizeBytes), Culture),
        StemModelDialogViewModel.FormatBytes(Rows.Sum(row => row.SizeBytes), Culture));

    /// <summary>Ein Paket lädt gerade.</summary>
    public bool IsDownloading => Rows.Any(row => row.IsDownloading);

    /// <summary>Quelle und Lizenz („VCSL, CC0 …“).</summary>
    public string SourceText => string.Format(Culture, Text("SampleLibrary_Source"), VcslLibrary.ProjectUrl);

    internal IDialogService Dialogs { get; }

    internal CultureInfo Culture => _localization.CurrentCulture;

    internal string Text(string key) => _localization[key];

    /// <summary>Lädt die Pakete, die noch fehlen, nacheinander.</summary>
    public async Task DownloadAllAsync()
    {
        foreach (SamplePackageRowViewModel row in Rows)
        {
            await row.DownloadAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Zustände, Texte und Sprache neu lesen.</summary>
    public void Refresh()
    {
        foreach (SamplePackageRowViewModel row in Rows)
        {
            row.Refresh();
        }

        OnPropertyChanged(string.Empty);
        DownloadAllCommand.NotifyCanExecuteChanged();
    }

    // Belegter Platz, „lädt gerade“ und „Alle laden“ neu lesen.
    internal void RefreshSummary()
    {
        OnPropertyChanged(nameof(UsedSpaceText));
        OnPropertyChanged(nameof(IsDownloading));
        DownloadAllCommand.NotifyCanExecuteChanged();
    }

    // Nach Laden oder Entfernen: zwischengespeicherte fehlende Pads-Samples verwerfen, Browser auffrischen.
    internal void OnPackagesChanged()
    {
        PadSamples.ClearCache();
        _packagesChanged();
        RefreshSummary();
    }
}
