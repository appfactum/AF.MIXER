using System.Windows;
using AF.Mixer.App.Services;
using AF.Mixer.Audio;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.App;

/// <summary>Einstiegspunkt: setzt Dienste zusammen, öffnet das Hauptfenster und räumt beim Beenden auf.</summary>
public partial class App : Application
{
    private MainViewModel? _mainViewModel;

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs eventArguments)
    {
        base.OnStartup(eventArguments);

        // Echtzeit-Audio: Die Speicherbereinigung soll große, blockierende Läufe vermeiden, solange das Programm läuft –
        // eine Pause von einigen Millisekunden ist bei kleinen Puffern ein hörbarer Knackser. (Der Audio-Thread selbst
        // fordert beim Abspielen keinen Speicher an; die Läufe entstehen durch die Oberfläche.)
        System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;

        // Diagnoseprotokoll: Fehler und Abstürze immer; das ausführliche Protokoll (langsame Schritte, Plugin-Start und
        // -Fenster) nur, wenn es in den Einstellungen eingeschaltet ist (siehe unten).
        AF.Mixer.Model.DiagnosticsLog.UiThreadId = Environment.CurrentManagedThreadId;
        AF.Mixer.Model.DiagnosticsLog.FilePath = AF.Mixer.Model.DiagnosticsLog.DefaultFilePath;

        // Kein Absturz ohne Meldung: Fehler im UI-Thread werden protokolliert und gemeldet, das Programm läuft weiter;
        // Fehler in anderen Threads und unbeobachtete Aufgaben landen wenigstens im Protokoll.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, unhandled) =>
            AF.Mixer.Model.DiagnosticsLog.WriteError("FATAL (thread): " + unhandled.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, unobserved) =>
        {
            AF.Mixer.Model.DiagnosticsLog.WriteError("unobserved task: " + unobserved.Exception);
            unobserved.SetObserved();
        };
        if (Environment.GetEnvironmentVariable("AFMIXER_FILM") is null or "cards")
        {
            Services.ContextHelp.Initialize();
        }

        // Einstellungen zuerst lesen, damit Farbschema und Akzent schon beim ersten Bild stimmen.
        JsonFileSettingsStore settingsStore = new(JsonFileSettingsStore.DefaultFilePath);
        AppSettings startupSettings = settingsStore.Load();
        AF.Mixer.Model.DiagnosticsLog.IsEnabled = startupSettings.IsDiagnosticsLogEnabled;
        AF.Mixer.Model.DiagnosticsLog.Write("start, AF.MIXER " + typeof(App).Assembly.GetName().Version);
        ThemeService themeService = new();
        themeService.ApplyAppearance(startupSettings.Accent, startupSettings.IsHighContrast);
        themeService.ApplyThemeMode(startupSettings.Theme);

        // Startbildschirm, solange geladen wird: in Farbschema, Akzentfarbe und Sprache der Einstellungen. Er läuft in
        // einem eigenen Thread, damit seine Bewegung nicht stockt, während hier geladen wird.
        if (startupSettings.Language is "de" or "en" && LocalizationService.Instance.CurrentCulture.TwoLetterISOLanguageName != startupSettings.Language)
        {
            LocalizationService.Instance.SetCulture(System.Globalization.CultureInfo.GetCultureInfo(startupSettings.Language));
        }

        SplashScreenHost.Show(
            Controls.BrandPalette.FromResources(TryFindResource),
            LocalizationService.Instance["Splash_Loading"],
            LocalizationService.Instance["About_Version"] + " " + AF.Mixer.ViewModels.Help.AboutInfo.DisplayVersion(Views.AboutWindow.RawVersion()),
            isAnimated: !startupSettings.ReduceMotion);
        AudioOutputService.RegisterAudioFileDecoder();

        // Weitere Aufnahmequellen (Fenster „Aufnahme“): ohne das Gerät, das schon als Interface-Eingang läuft.
        AudioOutputService audioOutputService = new();
        string? filmScene = Environment.GetEnvironmentVariable("AFMIXER_FILM");
        Film.FilmAudioOutput filmAudio = new();
        _mainViewModel = new MainViewModel(
            LocalizationService.Instance,
            themeService,
            filmScene is null ? audioOutputService : filmAudio,
            new FileDialogService(LocalizationService.Instance),
            new DialogService(),
            new MidiInputService(),
            settingsStore,
            new WindowsAudioEncoder(),
            new MidiOutputService(),
            filmScene is null ? new RecordingSourceService(() => audioOutputService.InputCaptureDeviceIdentifier) : new global::AF.Mixer.ViewModels.Film.FilmRecordingSources(),
            new WindowsSpeechService());
        global::AF.Mixer.App.MainWindow mainWindow = new() { DataContext = _mainViewModel };
        MainWindow = mainWindow;
        AppearanceService.Apply(_mainViewModel.AppSettings, themeService, mainWindow.ScaledRoot);
        _mainViewModel.AppearanceSettingsChanged += (_, _) => AppearanceService.Apply(_mainViewModel.AppSettings, themeService, mainWindow.ScaledRoot);
        // Der Startbildschirm geht, sobald das Hauptfenster sein erstes Bild gezeigt hat (frühestens nach seiner Mindestzeit).
        mainWindow.ContentRendered += (_, _) => SplashScreenHost.Close();
        mainWindow.Show();
        mainWindow.Activate();
        if (filmScene is not null)
        {
            _ = Film.FilmRecorder.RunAsync(_mainViewModel, mainWindow, filmAudio, filmScene);
            return;
        }


        // Neue Fassung? Läuft im Hintergrund, hält den Start nicht auf und bleibt ohne Internet still.
        _mainViewModel.Updates.CurrentVersion = AF.Mixer.ViewModels.Help.AboutInfo.DisplayVersion(Views.AboutWindow.RawVersion());
        _ = _mainViewModel.Updates.CheckOnStartAsync();

        // Mit Projektdatei gestartet (Doppelklick auf eine .afmix-Datei): diese öffnen; die Ersteinrichtung kommt dann
        // beim nächsten Start ohne Datei, damit ihre Vorlage das geöffnete Projekt nicht ersetzt.
        string? startupProjectFile = eventArguments.Args.FirstOrDefault(argument
            => argument.EndsWith(AF.Mixer.Model.ProjectSerializer.FileExtension, StringComparison.OrdinalIgnoreCase) && File.Exists(argument));
        if (startupProjectFile is not null)
        {
            _ = _mainViewModel.OpenProjectFileAsync(Path.GetFullPath(startupProjectFile));
        }
        else
        {
            _mainViewModel.OpenStartupScreens();
        }
    }

    private bool _isShowingError;

    // Fehler im UI-Thread: ins Diagnoseprotokoll (mit Stapel), kurz melden, weiterlaufen.
    private void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs eventArguments)
    {
        AF.Mixer.Model.DiagnosticsLog.WriteError("ERROR (UI): " + eventArguments.Exception);
        // Eine Fehlermeldung beim Start darf nicht hinter dem Startbildschirm liegen.
        SplashScreenHost.Close();
        eventArguments.Handled = true;
        if (_isShowingError)
        {
            return;
        }

        _isShowingError = true;
        try
        {
            MessageBox.Show(
                string.Format(System.Globalization.CultureInfo.CurrentCulture, LocalizationService.Instance["App_ErrorMessage"], eventArguments.Exception.Message,
                    AF.Mixer.Model.DiagnosticsLog.DefaultFilePath),
                LocalizationService.Instance["App_ErrorTitle"], MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _isShowingError = false;
        }
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs eventArguments)
    {
        SplashScreenHost.Close();
        _mainViewModel?.Dispose();
        base.OnExit(eventArguments);
    }
}
