using System.Net.Http;
using System.Text.Json;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Updates;

/// <summary>
/// Hinweis auf eine neue Fassung: ein Knopf in der Titelzeile und eine Karte mit den Änderungen. Die Karte öffnet sich
/// von selbst nur einmal je Fassung, danach bleibt der Knopf. Geladen wird im Browser, installiert wird nichts von allein.
/// </summary>
public sealed class UpdateNoticeViewModel : ObservableObject
{
    private const long SameClickMilliseconds = 250;

    private readonly ILocalizationService _localizationService;
    private readonly IDialogService _dialogService;
    private readonly Func<AppSettings> _settingsProvider;
    private readonly Action _saveSettings;
    private readonly Action<string> _showStatus;
    private UpdateRelease? _release;
    private long _closedTick = long.MinValue / 2;

    /// <summary>Erzeugt den Hinweis.</summary>
    /// <param name="localizationService">Texte.</param>
    /// <param name="dialogService">Dialoge und Browser.</param>
    /// <param name="settingsProvider">Aktuelle Einstellungen.</param>
    /// <param name="saveSettings">Einstellungen speichern.</param>
    /// <param name="showStatus">Meldung in der Statuszeile.</param>
    internal UpdateNoticeViewModel(ILocalizationService localizationService, IDialogService dialogService, Func<AppSettings> settingsProvider, Action saveSettings, Action<string> showStatus)
    {
        _localizationService = localizationService;
        _dialogService = dialogService;
        _settingsProvider = settingsProvider;
        _saveSettings = saveSettings;
        _showStatus = showStatus;
        CheckNowCommand = new AsyncRelayCommand(checkNowAsync);
        DownloadCommand = new RelayCommand(() => openAndClose(_release?.DownloadUrl));
        ShowChangesCommand = new RelayCommand(() => openAndClose(_release?.PageUrl));
        LaterCommand = new RelayCommand(() => IsCardOpen = false);
        localizationService.PropertyChanged += (_, _) => raiseTexts();
    }

    /// <summary>Laufende Version (vom Programm gesetzt, „1.7.0“).</summary>
    public string CurrentVersion { get; set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Stellt die Verbindung bereit.</summary>
    public Func<HttpClient> HttpClientFactory { get; set; } = () => new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>„Nach Updates suchen“: meldet auch, wenn es nichts Neues gibt.</summary>
    public IAsyncRelayCommand CheckNowCommand { get; }

    /// <summary>Lädt das Setup im Browser.</summary>
    public IRelayCommand DownloadCommand { get; }

    /// <summary>Zeigt die Seite der Fassung im Browser.</summary>
    public IRelayCommand ShowChangesCommand { get; }

    /// <summary>Schließt die Karte; der Knopf in der Titelzeile bleibt.</summary>
    public IRelayCommand LaterCommand { get; }

    /// <summary>True, wenn es eine neuere Fassung gibt.</summary>
    public bool IsUpdateAvailable => _release is not null;

    /// <summary>Karte geöffnet.</summary>
    public bool IsCardOpen
    {
        get;
        set
        {
            if (SetProperty(ref field, value && IsUpdateAvailable))
            {
                // Der Schalter steht auch in den Einstellungen: beim Öffnen den aktuellen Stand zeigen.
                OnPropertyChanged(nameof(ChecksOnStart));
                OnPropertyChanged(nameof(IsButtonPressed));
                _closedTick = field ? _closedTick : Environment.TickCount64;
            }
        }
    }

    /// <summary>
    /// Knopf in der Titelzeile: öffnet und schließt die Karte. Ein Klick auf den Knopf schließt die offene Karte schon,
    /// weil er neben ihr liegt; derselbe Klick darf sie nicht gleich wieder öffnen.
    /// </summary>
    public bool IsButtonPressed
    {
        get => IsCardOpen;
        set
        {
            if (!value || Environment.TickCount64 - _closedTick > SameClickMilliseconds)
            {
                IsCardOpen = value;
            }

            OnPropertyChanged();
        }
    }

    /// <summary>Beim Programmstart suchen.</summary>
    public bool ChecksOnStart
    {
        get => _settingsProvider().ChecksForUpdatesOnStart;
        set
        {
            if (_settingsProvider().ChecksForUpdatesOnStart != value)
            {
                _settingsProvider().ChecksForUpdatesOnStart = value;
                _saveSettings();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Beschriftung des Knopfs („Update 1.8.0“).</summary>
    public string ButtonText => format("Update_Button", _release?.VersionText);

    /// <summary>Überschrift der Karte.</summary>
    public string TitleText => format("Update_Title", _release?.VersionText);

    /// <summary>Installierte Version, Datum und Größe.</summary>
    public string DetailText
    {
        get
        {
            if (_release is not { } release)
            {
                return string.Empty;
            }

            CultureInfo culture = _localizationService.CurrentCulture;
            string text = string.Format(culture, _localizationService["Update_Detail"], CurrentVersion, release.PublishedAt.ToLocalTime().ToString("d", culture));
            return release.DownloadBytes > 0 ? text + " · " + (release.DownloadBytes / 1_000_000.0).ToString("0", culture) + " MB" : text;
        }
    }

    /// <summary>Beschreibung der Änderungen.</summary>
    public string NotesText => _release?.Notes ?? string.Empty;

    /// <summary>
    /// Sucht beim Programmstart im Hintergrund, wenn es eingeschaltet ist. Fehler (kein Netz) bleiben still. Die Karte
    /// öffnet sich nur, wenn diese Fassung noch nicht gemeldet wurde.
    /// </summary>
    public async Task CheckOnStartAsync()
    {
        if (!ChecksOnStart || await findUpdateAsync().ConfigureAwait(true) is not { Release: { } release })
        {
            return;
        }

        adopt(release);
        if (_settingsProvider().LastAnnouncedUpdate != release.VersionText)
        {
            _settingsProvider().LastAnnouncedUpdate = release.VersionText;
            _saveSettings();
            IsCardOpen = true;
        }
    }

    private async Task checkNowAsync()
    {
        (bool isReachable, UpdateRelease? release) = await findUpdateAsync().ConfigureAwait(true);
        if (release is not null)
        {
            adopt(release);
            IsCardOpen = true;
            return;
        }

        string message = isReachable ? format("Update_UpToDate", CurrentVersion) : _localizationService["Update_Unreachable"];
        _showStatus(message);
        _dialogService.ShowMessage(_localizationService["Update_CheckTitle"], message);
    }

    // Neuere Fassung oder null; IsReachable = GitHub hat geantwortet.
    private async Task<(bool IsReachable, UpdateRelease? Release)> findUpdateAsync()
    {
        if (UpdateFeed.ParseVersion(CurrentVersion) is not { } currentVersion)
        {
            return (false, null);
        }

        try
        {
            using HttpClient client = HttpClientFactory();
            UpdateRelease? latest = await UpdateFeed.FetchLatestAsync(client).ConfigureAwait(true);
            return (latest is not null, latest is not null && latest.Version > currentVersion ? latest : null);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException or IOException)
        {
            AF.Mixer.Model.DiagnosticsLog.Write("update check: " + exception.Message);
            return (false, null);
        }
    }

    private void adopt(UpdateRelease release)
    {
        _release = release;
        OnPropertyChanged(nameof(IsUpdateAvailable));
        raiseTexts();
    }

    private void raiseTexts()
    {
        OnPropertyChanged(nameof(ButtonText));
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(DetailText));
        OnPropertyChanged(nameof(NotesText));
    }

    private void openAndClose(string? url)
    {
        IsCardOpen = false;
        if (!string.IsNullOrEmpty(url))
        {
            _dialogService.OpenLink(url);
        }
    }

    private string format(string key, string? value) => string.Format(_localizationService.CurrentCulture, _localizationService[key], value);
}
