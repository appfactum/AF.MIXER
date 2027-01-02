using System.Collections.ObjectModel;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Plugins;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Drums;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Export;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using AF.Mixer.ViewModels.Tempo;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Komplexitätsstufe der Oberfläche.</summary>
public enum ComplexityLevel
{
    /// <summary>Einstieg: wenige, große Bedienelemente und Coach.</summary>
    Beginner,

    /// <summary>Standard: vollständiger, aufgeräumter Funktionsumfang.</summary>
    Standard,

    /// <summary>Experte: alle Funktionen, hohe Informationsdichte.</summary>
    Expert,
}

/// <summary>Hauptansicht: der Arbeitsplatz oder eine Vollbildansicht.</summary>
public enum WorkspaceView
{
    /// <summary>Arbeitsplatz: Inspektor, Arrangement mit Dock, Browser.</summary>
    Arrangement,

    /// <summary>Mixer im Vollbild.</summary>
    Mixer,

    /// <summary>Piano-Roll im Vollbild.</summary>
    PianoRoll,

    /// <summary>Geräte-Kette im Vollbild.</summary>
    DeviceChain,

    /// <summary>Automation im Vollbild.</summary>
    Automation,

    /// <summary>Routing (Signalfluss) im Vollbild.</summary>
    Routing,

    /// <summary>Einstellungen.</summary>
    Settings,

    /// <summary>Spielplatz: live spielen mit Klangkörpern, Schleifen und Szenen.</summary>
    Playground,

    /// <summary>Visualizer: die gespielte Musik als Bild.</summary>
    Visualizer,
}

/// <summary>
/// Hauptfenster: Projekt, Transport, Ansichten (Arrangement, Mixer), Farbschema, Sprache, Audiogerät.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private const int EngineBlockSize = 256;

    // Windows meldet eine Umschaltung oft mehrfach kurz hintereinander: erst nach einer kurzen Ruhe neu starten.
    private static readonly TimeSpan AudioRestartDebounce = TimeSpan.FromMilliseconds(400);

    // Liefert das Gerät so lange keine Daten an, gilt es als hängend.
    private static readonly TimeSpan AudioStallTimeout = TimeSpan.FromSeconds(3);

    // Abstand zwischen automatischen Neustartversuchen, wenn kein Gerät verfügbar ist.
    private static readonly TimeSpan AudioRetryInterval = TimeSpan.FromSeconds(4);

    private string? _pendingAudioNotice;
    private bool _isKeepingAwake;

    private readonly ILocalizationService _localizationService;
    private readonly IThemeService _themeService;
    private readonly IAudioOutputService _audioOutputService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IDialogService _dialogService;
    private readonly IMidiInputService _midiInputService;
    private readonly NoteRecorder _noteRecorder = new();
    private readonly ComputerKeyboardPiano _computerKeyboardPiano = new();
    private TrackViewModel? _liveInputTrack;
    private TrackViewModel[] _liveInputTargets = [];
    private IReadOnlyList<string> _midiDeviceNames = [];
    private TrackViewModel? _selectedTrack;
    private bool _isRecording;
    private bool _isMetronomeEnabled;
    private bool _isComputerKeyboardEnabled;
    private bool _isAudioOutputRunning;
    private long _audioStartTimestamp;
    private long _audioRestartDueTimestamp;
    private long _lastAudioRestartAttemptTimestamp;
    private AudioDeviceChangeKind _pendingAudioRestartReason;
    private PlaybackEngine? _playbackEngine;
    private ProjectDocument _project;
    private MasterChannelViewModel? _masterChannel;
    private string? _projectFilePath;
    private string _positionText = "001.1.1";
    private bool _isPlaying;
    private string _statusText = string.Empty;
    private DevicesViewModel? _devices;
    private bool _isExporting;
    private double _exportProgress;
    private CancellationTokenSource? _exportCancellation;
    private readonly IAudioEncoder? _systemAudioEncoder;
    private WorkspaceView _activeView = WorkspaceView.Arrangement;

    /// <summary>Baut das Hauptfenster-Modell mit dem Demo-Projekt und startet die Audioausgabe.</summary>
    public MainViewModel(
        ILocalizationService localizationService,
        IThemeService themeService,
        IAudioOutputService audioOutputService,
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        IMidiInputService midiInputService,
        ISettingsStore? settingsStore = null,
        IAudioEncoder? systemAudioEncoder = null,
        IMidiOutputService? midiOutputService = null,
        IRecordingSourceService? recordingSourceService = null,
        ISpeechService? speechService = null)
    {
        _speechService = speechService ?? new NullSpeechService();
        _systemAudioEncoder = systemAudioEncoder;
        _recordingSourceService = recordingSourceService ?? new NullRecordingSourceService();
        _recordingSourceService.SourcesChanged += OnRecordingSourcesChanged;
        _midiOutputService = midiOutputService ?? new NullMidiOutputService();
        _settingsStore = settingsStore ?? new InMemorySettingsStore();
        _settings = _settingsStore.Load();
        _localizationService = localizationService;
        VirtualKeyboard = new VirtualKeyboardViewModel(_computerKeyboardPiano, (isNoteOn, noteNumber, velocity) => HandleLiveNote(isNoteOn, noteNumber, velocity),
            (controllerType, value) => HandleLiveController(controllerType, value), _localizationService, () => _selectedTrack?.Name ?? "–",
            () => IsComputerKeyboardEnabled = false);
        VirtualKeyboard.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(VirtualKeyboardViewModel.OctaveText))
            {
                OnPropertyChanged(nameof(ComputerKeyboardOctaveText));
            }
        };
        _themeService = themeService;
        _audioOutputService = audioOutputService;

        // Zuletzt gewählte Audio-Einstellungen (Treiber, Gerät, Abtastrate, Puffer) vor dem ersten Start übernehmen.
        _audioOutputService.Configure(AudioSettingsFromAppSettings(_settings));
        _fileDialogService = fileDialogService;
        _dialogService = dialogService;
        _midiInputService = midiInputService;

        Arrangement = new ArrangementViewModel(beatPosition => _playbackEngine?.SeekToBeat(beatPosition), openClip, SelectTrack)
        {
            SectionMenuProvider = BuildSectionMenu,
            RenameSectionRequested = RenameSectionAt,
        };
        TempoTrack = new TempoTrackViewModel(() => _project ?? new ProjectDocument(), UndoHistory, OnTempoMapChanged, _localizationService);
        Arrangement.TempoTrack = TempoTrack;
        UndoCommand = new RelayCommand(Undo, () => UndoHistory.CanUndo);
        RedoCommand = new RelayCommand(Redo, () => UndoHistory.CanRedo);
        UndoHistory.HistoryChanged += (_, _) =>
        {
            UndoCommand.NotifyCanExecuteChanged();
            RedoCommand.NotifyCanExecuteChanged();
        };
        ToggleRecordCommand = new RelayCommand(ToggleRecording);
        PianoRoll.SeekToAbsoluteBeat = beatPosition => _playbackEngine?.SeekToBeat(beatPosition);
        PianoRoll.LoopRangeRequested = SetLoopRange;
        PianoRoll.LoopEnabledRequested = isEnabled => IsLoopEnabled = isEnabled;
        PianoRoll.PreviewNotes = (soundDefinition, notes) => _playbackEngine?.StartPreview(soundDefinition, notes);
        PianoRoll.OpenAccompanist = () => Accompanist.Open();
        PianoRoll.CultureProvider = () => _localizationService.CurrentCulture;
        PianoRoll.TextProvider = key => _localizationService[key];
        Updates = new Updates.UpdateNoticeViewModel(_localizationService, _dialogService, () => _settings, SaveSettings, ShowStatus);
        ClipAudition = new ClipAuditionViewModel(
            () => _playbackEngine,
            () => IsAudioEditorShown ? AudioEditor.Clip?.Clip : PianoRoll is { HasClip: true, IsExternalClip: false } ? PianoRoll.Clip : null,
            Stop,
            _settings.IsClipAuditionLooping,
            isLooping =>
            {
                _settings.IsClipAuditionLooping = isLooping;
                SaveSettings();
            },
            track =>
            {
                if (track.IsMuted)
                {
                    ShowStatus(_localizationService["Status_ClipPlaysMuted"]);
                }
            });
        PianoRoll.Audition = ClipAudition;
        PianoRoll.NotesChanged += (_, _) => ClipAudition.NotifyNotesEdited(PianoRoll.Clip);
        PianoRoll.DeletesOnRightClick = () => _settings.DeletesOnRightClick;
        PianoRoll.ShortcutTextProvider = ShortcutTextOf;
        PianoRoll.IsVelocityLaneVisible = _settings.IsVelocityLaneVisible;
        PianoRoll.AreOverviewLanesVisible = _settings.AreOverviewLanesVisible;
        DrumEditor = new DrumEditorViewModel(PianoRoll, _localizationService, () => _project?.TempoBeatsPerMinute ?? 120.0);
        PianoRoll.PropertyChanged += (_, changeArguments) =>
        {
            if (changeArguments.PropertyName is nameof(PianoRollViewModel.Clip) or nameof(PianoRollViewModel.IsDrumTrack))
            {
                OnPropertyChanged(nameof(EditorViewTitle));
            }
            else if (changeArguments.PropertyName is nameof(PianoRollViewModel.IsVelocityLaneVisible) or nameof(PianoRollViewModel.AreOverviewLanesVisible))
            {
                _settings.IsVelocityLaneVisible = PianoRoll.IsVelocityLaneVisible;
                _settings.AreOverviewLanesVisible = PianoRoll.AreOverviewLanesVisible;
                SaveSettings();
            }
        };
        ShowEditorCommand = new RelayCommand(ShowEditor);
        PlayCommand = new RelayCommand(StartPlayback);
        StopCommand = new RelayCommand(Stop);
        TogglePlaybackCommand = new RelayCommand(TogglePlayback);
        ReturnToStartCommand = new RelayCommand(() => _playbackEngine?.SeekToBeat(0.0));
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        ToggleLanguageCommand = new RelayCommand(ToggleLanguage);
        ShowArrangementCommand = new RelayCommand(() => ActiveView = WorkspaceView.Arrangement);
        ShowMixerCommand = new RelayCommand(() => ActiveView = WorkspaceView.Mixer);
        ToggleMixerWindowCommand = new RelayCommand(toggleMixerWindow);
        ShowPlaygroundCommand = new RelayCommand(() => ActiveView = WorkspaceView.Playground);
        OpenProjectCommand = new AsyncRelayCommand(OpenProjectAsync);
        SaveProjectCommand = new AsyncRelayCommand(() => SaveProjectAsync(alwaysAskForPath: false));
        NewDemoProjectCommand = new RelayCommand(() => LoadProject(DemoProjectFactory.CreateInstrumentShowcase(), projectFilePath: null));
        NewProjectCommand = new RelayCommand(CreateNewProject);
        ShowAudioSettingsCommand = new RelayCommand(ShowAudioSettings);
        ShowDevicesCommand = new RelayCommand(() => ShowDockTab(DockTab.DeviceChain), () => AreTrackDetailsAvailable);
        ShowTrackDevicesCommand = new RelayCommand<TrackViewModel>(ShowTrackDevices);
        ShowBusDevicesCommand = new RelayCommand<ReturnBusChannelViewModel>(bus => ShowDeviceTarget(bus?.DeviceTarget));
        ShowMasterDevicesCommand = new RelayCommand(() => ShowDeviceTarget(_devices?.MasterTarget));
        ExportAudioCommand = new AsyncRelayCommand(ExportAudioAsync);
        CancelExportCommand = new RelayCommand(() => _exportCancellation?.Cancel());

        Inspector = new InspectorViewModel(this, _localizationService);
        Browser = new BrowserViewModel(this, _localizationService);
        SettingsPage = new SettingsPageViewModel(this, _localizationService);
        CommandPalette = new CommandPaletteViewModel(this, _localizationService);
        MixCheck = new MixCheckViewModel(this, _localizationService);
        FirstRun = new FirstRunViewModel(this, _localizationService);
        InitializeProjectSettings();
        InitializeMixing();
        InitializeAudioCommands();
        InitializeAssist();
        InitializeHistory();
        InitializeMasterAssistant();
        InitializeHelp();
        InitializeStartPage();
        InitializePlugins();
        InitializeWorkspace();
        InitializeAppCommands();
        ApplyStoredAppearance();
        _localizationService.CultureChanged += (_, _) => RaiseLocalizedPropertiesChanged();
        _localizationService.CultureChanged += (_, _) => refreshVoiceViews();
        _localizationService.CultureChanged += (_, _) => _playground?.RefreshTexts();
        _midiInputService.MessageReceived += (_, midiMessage) => HandleMidiInput(midiMessage);
        InitializeMidiDevices();
        FmPresetLibrary.FolderPath = FmPresetFolderFor(ProjectsFolder);
        FmPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        MonoPresetLibrary.FolderPath = MonoPresetFolderFor(ProjectsFolder);
        MonoPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        OrganPresetLibrary.FolderPath = OrganPresetFolderFor(ProjectsFolder);
        OrganPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        KeysPresetLibrary.FolderPath = KeysPresetFolderFor(ProjectsFolder);
        KeysPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        WavePresetLibrary.FolderPath = WavePresetFolderFor(ProjectsFolder);
        WavePresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        PolyPresetLibrary.FolderPath = PolyPresetFolderFor(ProjectsFolder);
        PolyPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        SawPresetLibrary.FolderPath = SawPresetFolderFor(ProjectsFolder);
        SawPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        RackPresetLibrary.FolderPath = RackPresetFolderFor(ProjectsFolder);
        RackPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        SwarmPresetLibrary.FolderPath = SwarmPresetFolderFor(ProjectsFolder);
        SwarmPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        MateriaPresetLibrary.FolderPath = MateriaPresetFolderFor(ProjectsFolder);
        MateriaPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        VectorPresetLibrary.FolderPath = VectorPresetFolderFor(ProjectsFolder);
        VectorPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        NebulaPresetLibrary.FolderPath = NebulaPresetFolderFor(ProjectsFolder);
        NebulaPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        PrismaPresetLibrary.FolderPath = PrismaPresetFolderFor(ProjectsFolder);
        PrismaPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        PadsPresetLibrary.FolderPath = PadsPresetFolderFor(ProjectsFolder);
        PadsPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        SamplerPresetLibrary.FolderPath = SamplerPresetFolderFor(ProjectsFolder);
        SamplerPresetLibrary.Changed += (_, _) => RefreshFmSoundMenus();
        _audioOutputService.DevicesChanged += (_, changeKind) => _dialogService.RunOnUiThread(() => RequestAudioRestart(changeKind));
        applyVirtualMidiPort();
        RefreshMidiInputs();
        _project = DemoProjectFactory.CreateInstrumentShowcase();
        loadProjectCore(_project, projectFilePath: null);
        SyncVirtualKeyboard();

        // Ohne MIDI-Keyboard gleich das Bildschirm-Keyboard zeigen: So lässt sich sofort spielen.
        if (_midiDeviceNames.Count == 0)
        {
            IsComputerKeyboardEnabled = true;
        }
        ConnectStoredControlSurface();
    }

    /// <summary>Geräte-Ansicht (Instrument, Arpeggiator, Effektketten).</summary>
    public DevicesViewModel? Devices
    {
        get => _devices;
        private set => SetProperty(ref _devices, value);
    }

    /// <summary>Return-Busse (Hall, Echo) im Mixer.</summary>
    public ObservableCollection<ReturnBusChannelViewModel> ReturnBuses { get; } = [];

    /// <summary>Zeigt die Geräte-Ansicht (Strg+4).</summary>
    public IRelayCommand ShowDevicesCommand { get; }

    /// <summary>Zeigt die Geräte einer Spur.</summary>
    public IRelayCommand<TrackViewModel> ShowTrackDevicesCommand { get; }

    /// <summary>Zeigt die Effekte eines Return-Busses.</summary>
    public IRelayCommand<ReturnBusChannelViewModel> ShowBusDevicesCommand { get; }

    /// <summary>Zeigt die Effekte des Masters.</summary>
    public IRelayCommand ShowMasterDevicesCommand { get; }

    /// <summary>Exportiert den Song als WAV-Datei.</summary>
    public IAsyncRelayCommand ExportAudioCommand { get; }

    /// <summary>Bricht einen laufenden Export ab.</summary>
    public IRelayCommand CancelExportCommand { get; }

    /// <summary>True, solange exportiert wird.</summary>
    public bool IsExporting
    {
        get => _isExporting;
        private set => SetProperty(ref _isExporting, value);
    }

    /// <summary>Fortschritt des Exports 0 bis 1.</summary>
    public double ExportProgress
    {
        get => _exportProgress;
        private set => SetProperty(ref _exportProgress, value);
    }

    /// <summary>Das geladene Projekt.</summary>
    public ProjectDocument Project => _project;

    /// <summary>Spuren.</summary>
    public ObservableCollection<TrackViewModel> Tracks { get; } = [];

    /// <summary>Arrangement-Ansicht.</summary>
    public ArrangementViewModel Arrangement { get; }

    /// <summary>Piano-Roll-Editor.</summary>
    public PianoRollViewModel PianoRoll { get; } = new();

    /// <summary>Reiter „Piano-Roll“ / „Drum-Editor“ (Kopfzeile und Dock) nur, wenn ein Noten-Clip gewählt ist.</summary>
    public bool IsEditorTabVisible => Arrangement.SelectedClip is not null || PianoRoll.IsLauncherClip;

    /// <summary>Audio-Editor: steht bei Audio-Clips an Stelle der Piano-Rolle.</summary>
    public AudioEditorViewModel AudioEditor { get; private set; } = null!;

    /// <summary>Drum-Editor: steht bei Clips von Drum-Spuren an Stelle der Piano-Roll (teilt Clip, Ausschnitt und Rückgängig).</summary>
    public DrumEditorViewModel DrumEditor { get; }

    /// <summary>
    /// Name der Editor-Ansicht in Kopfzeile und Dock: „Drum-Editor“, wenn eine Drum-Spur gewählt ist (bzw. ohne Auswahl
    /// ein Drum-Clip offen ist), sonst „Piano-Roll“.
    /// </summary>
    public string EditorViewTitle => Arrangement.SelectedClip is { IsAudio: true }
        ? _localizationService["View_AudioEditor"]
        : (Arrangement.SelectedClip?.Track.IsDrumTrack ?? _selectedTrack?.IsDrumTrack ?? PianoRoll.IsDrumTrack)
            ? _localizationService["View_DrumEditor"]
            : _localizationService["View_PianoRoll"];

    /// <summary>Verlauf für Rückgängig und Wiederholen.</summary>
    public UndoHistory UndoHistory { get; } = new();

    /// <summary>Rückgängig (Strg+Z).</summary>
    public IRelayCommand UndoCommand { get; }

    /// <summary>Wiederholen (Strg+Y).</summary>
    public IRelayCommand RedoCommand { get; }

    /// <summary>Aufnahme starten oder beenden (R).</summary>
    public IRelayCommand ToggleRecordCommand { get; }

    /// <summary>Piano-Roll anzeigen (Strg+3).</summary>
    public IRelayCommand ShowEditorCommand { get; }

    /// <summary>Ausgewählte Spur: empfängt MIDI-Keyboard und Computer-Tastatur, nimmt auf.</summary>
    public TrackViewModel? SelectedTrack => _selectedTrack;

    /// <summary>True während der Aufnahme.</summary>
    public bool IsRecording
    {
        get => _isRecording;
        private set => SetProperty(ref _isRecording, value);
    }

    /// <summary>Metronom ein/aus.</summary>
    public bool IsMetronomeEnabled
    {
        get => _isMetronomeEnabled;
        set
        {
            if (SetProperty(ref _isMetronomeEnabled, value) && _playbackEngine is not null)
            {
                _playbackEngine.Metronome.IsEnabled = value;
            }
        }
    }

    /// <summary>Virtuelles Keyboard: Bildschirm-Klaviatur mit Rädern und Pedal; die Computer-Tastatur spielt Noten.</summary>
    public VirtualKeyboardViewModel VirtualKeyboard { get; }

    // Stufe und Tonart an das Bildschirm-Keyboard weitergeben (Akkord-Spieler für Einsteiger).
    private void SyncVirtualKeyboard()
    {
        VirtualKeyboard.IsBeginner = Complexity.Arrangement.IsBeginner;
        if (_project is not null)
        {
            VirtualKeyboard.SetKey(_project.KeyRootPitchClass, _project.KeyIsMinor);
        }
    }

    /// <summary>Virtuelles Keyboard verwenden: Computer-Tastatur spielt (A S D F … = weiße Tasten), die Klaviatur ist eingeblendet.</summary>
    public bool IsComputerKeyboardEnabled
    {
        get => _isComputerKeyboardEnabled;
        set
        {
            if (SetProperty(ref _isComputerKeyboardEnabled, value))
            {
                VirtualKeyboard.IsShown = value;
                if (!value)
                {
                    // Ausgeschaltet: nichts darf weiterklingen oder verbogen bleiben.
                    VirtualKeyboard.Reset();
                }
            }
        }
    }

    /// <summary>Oktave der Computer-Tastatur als Text („C4“).</summary>
    public string ComputerKeyboardOctaveText => VirtualKeyboard.OctaveText;

    /// <summary>Erkannte MIDI-Eingänge als Text für die Statusleiste.</summary>
    public string MidiInputSummary { get; private set; } = string.Empty;

    /// <summary>Master-Kanal.</summary>
    public MasterChannelViewModel? MasterChannel
    {
        get => _masterChannel;
        private set => SetProperty(ref _masterChannel, value);
    }

    /// <summary>Wiedergabe starten.</summary>
    public IRelayCommand PlayCommand { get; }

    /// <summary>Hinweis auf eine neue Fassung.</summary>
    public Updates.UpdateNoticeViewModel Updates { get; }

    /// <summary>Abspielen und Schleife des Clips im Editor, während der Song steht.</summary>
    public ClipAuditionViewModel ClipAudition { get; }

    /// <summary>Anhalten; ein zweites Stopp springt zum Anfang.</summary>
    public IRelayCommand StopCommand { get; }

    /// <summary>Wiedergabe starten oder anhalten (Leertaste).</summary>
    public IRelayCommand TogglePlaybackCommand { get; }

    /// <summary>Zum Anfang springen.</summary>
    public IRelayCommand ReturnToStartCommand { get; }

    /// <summary>Hell/Dunkel umschalten.</summary>
    public IRelayCommand ToggleThemeCommand { get; }

    /// <summary>Deutsch/Englisch umschalten.</summary>
    public IRelayCommand ToggleLanguageCommand { get; }

    /// <summary>Arrangement anzeigen.</summary>
    public IRelayCommand ShowArrangementCommand { get; }

    /// <summary>Mixer anzeigen.</summary>
    public IRelayCommand ShowMixerCommand { get; }

    /// <summary>Projekt öffnen.</summary>
    public IAsyncRelayCommand OpenProjectCommand { get; }

    /// <summary>Projekt speichern.</summary>
    public IAsyncRelayCommand SaveProjectCommand { get; }

    /// <summary>Demo-Projekt neu laden.</summary>
    public IRelayCommand NewDemoProjectCommand { get; }

    /// <summary>Neues, leeres Projekt (mit einer Flügel-Spur).</summary>
    public IRelayCommand NewProjectCommand { get; }

    /// <summary>Menü „Spur hinzufügen“: ein Eintrag je Instrument.</summary>
    public IReadOnlyList<MenuEntryViewModel> AddTrackMenu
        =>
        [
            MenuEntryViewModel.Item(_localizationService["Track_AddAudio"], AddAudioTrackCommand),
            MenuEntryViewModel.Submenu(_localizationService["Add_Loop"], AddLoopMenu),
            MenuEntryViewModel.Item(_localizationService["Menu_Accompanist"], OpenAccompanistCommand),
            MenuEntryViewModel.Separator(),
            .. InstrumentCatalog.Kinds.Select(kindInfo => MenuEntryViewModel.Item(
                kindInfo.Name.ForCulture(_localizationService.CurrentCulture),
                new RelayCommand(() => AddTrack(kindInfo.Kind)))),
            .. PluginInstrumentMenu is { Count: > 0 } plugins
                ? (IEnumerable<MenuEntryViewModel>)[MenuEntryViewModel.Separator(), MenuEntryViewModel.Submenu(_localizationService["Plugins_InstrumentMenu"], plugins)]
                : [],
        ];

    /// <summary>Audio-Einstellungen öffnen.</summary>
    public IRelayCommand ShowAudioSettingsCommand { get; }

    /// <summary>Projektname.</summary>
    public string ProjectName => _project.Name;

    /// <summary>Tempo an der Wiedergabeposition als Text (folgt der Tempospur).</summary>
    public string TempoText => CurrentTempo.ToString("0.##", _localizationService.CurrentCulture);

    /// <summary>Tempo an der Wiedergabeposition in BPM.</summary>
    public double CurrentTempo => TempoTrack.TempoMap.TempoAt(_playbackEngine?.PositionBeats ?? 0.0);

    /// <summary>Tempospur und Taktartwechsel.</summary>
    public TempoTrackViewModel TempoTrack { get; }

    /// <summary>Tonart in der Notation der aktuellen Sprache (deutsch: H statt B).</summary>
    public string KeyText => KeyNameFormatter.Format(_project.KeyRootPitchClass, _project.KeyIsMinor, _localizationService.CurrentCulture);

    /// <summary>Position als Takt.Schlag.Sechzehntel.</summary>
    public string PositionText
    {
        get => _positionText;
        private set => SetProperty(ref _positionText, value);
    }

    /// <summary>True, solange der Transport läuft.</summary>
    public bool IsPlaying
    {
        get => _isPlaying;
        private set => SetProperty(ref _isPlaying, value);
    }

    /// <summary>Aktive Ansicht.</summary>
    public WorkspaceView ActiveView
    {
        get => _activeView;
        set
        {
            // Die Editor-Ansicht gibt es nur mit einem gewählten Noten-Clip (sonst ist ihr Reiter ausgeblendet).
            if (value == WorkspaceView.PianoRoll && !EnsureEditorClip())
            {
                return;
            }

            // Ausgelagerter Mixer: sein Fenster kommt nach vorn, das Hauptfenster behält seine Ansicht (die Einstellungen schließen).
            if (value == WorkspaceView.Mixer && IsMixerDetached)
            {
                MixerWindowActivationRequested?.Invoke(this, EventArgs.Empty);
                if (_activeView != WorkspaceView.Settings)
                {
                    return;
                }

                value = WorkspaceView.Arrangement;
            }

            // Ebenso der ausgelagerte Visualizer.
            if (value == WorkspaceView.Visualizer && IsVisualizerDetached)
            {
                VisualizerWindowActivationRequested?.Invoke(this, EventArgs.Empty);
                if (_activeView != WorkspaceView.Settings)
                {
                    return;
                }

                value = WorkspaceView.Arrangement;
            }

            if (SetProperty(ref _activeView, value))
            {
                OnPropertyChanged(nameof(IsVisualizerActive));
                OnPropertyChanged(nameof(IsArrangementActive));
                OnPropertyChanged(nameof(IsMixerActive));
                OnPropertyChanged(nameof(IsMixerVisible));
                OnPropertyChanged(nameof(IsPianoRollActive));
                OnPropertyChanged(nameof(IsDeviceChainFullActive));
                OnPropertyChanged(nameof(IsSettingsActive));
                OnPropertyChanged(nameof(IsPlaygroundActive));
                Playground.IsActive = value == WorkspaceView.Playground;
                Browser.IsPlaygroundScope = value == WorkspaceView.Playground;
                OnPropertyChanged(nameof(IsNavigationBarVisible));
                OnPropertyChanged(nameof(IsDeviceChainVisible));
                RaiseMixingViewChanged();
                if (value == WorkspaceView.PianoRoll)
                {
                    _editFocus = EditFocus.PianoRoll;
                }
                else if (value == WorkspaceView.DeviceChain)
                {
                    _editFocus = EditFocus.DeviceChain;
                }
                else if (value == WorkspaceView.Arrangement && _editFocus == EditFocus.PianoRoll && _activeDockTab != DockTab.PianoRoll)
                {
                    _editFocus = EditFocus.Arrangement;
                }

                RebuildMainMenu();
            }
        }
    }

    /// <summary>True, wenn das Arrangement sichtbar ist.</summary>
    public bool IsArrangementActive => _activeView == WorkspaceView.Arrangement;

    /// <summary>True, wenn der Mixer sichtbar ist.</summary>
    public bool IsMixerActive => _activeView == WorkspaceView.Mixer;

    /// <summary>True, wenn die Piano-Roll im Vollbild sichtbar ist.</summary>
    public bool IsPianoRollActive => _activeView == WorkspaceView.PianoRoll;

    /// <summary>True, wenn die Geräte-Kette im Vollbild sichtbar ist.</summary>
    public bool IsDeviceChainFullActive => _activeView == WorkspaceView.DeviceChain;

    /// <summary>Anzahl der Audio-Worker-Threads (für die Expertenanzeige).</summary>
    public int AudioWorkerThreadCount => _playbackEngine?.WorkerThreadCount ?? 0;

    /// <summary>True, wenn das dunkle Farbschema aktiv ist.</summary>
    public bool IsDarkTheme => _themeService.IsDarkTheme;


    /// <summary>Beschriftung des Sprach-Knopfs (zeigt die andere Sprache).</summary>
    public string LanguageToggleLabel => _localizationService.CurrentCulture.TwoLetterISOLanguageName == "de" ? "EN" : "DE";

    /// <summary>Statusmeldung (Audiogerät, Fehler, Speichern).</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }



    /// <summary>Übernimmt Position und Pegel aus der Engine. Einmal pro Bildschirmbild im UI-Thread aufrufen.</summary>
    public void RefreshFromEngine()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        if (_araMonitorKey.Length > 0 && --_araMonitorCountdown <= 0)
        {
            // Etwa viermal je Sekunde: Lage des ARA-Clips im Stück für die mitlaufende Abspielposition nachführen.
            _araMonitorCountdown = 15;
            UpdateAraMonitor();
        }

        long frameStart = System.Diagnostics.Stopwatch.GetTimestamp();
        long stepStart = frameStart;
        SuperviseAudioOutput();
        Step("SuperviseAudioOutput", ref stepStart);
        IsPlaying = _playbackEngine.IsPlaying;
        KeepAwakeWhileBusy();
        for (int editorIndex = 0; editorIndex < InstrumentEditors.Count; editorIndex++)
        {
            InstrumentEditors[editorIndex].RefreshDemos();
        }

        RondoConductor.UpdateIfNeeded();
        Step("RondoConductor.UpdateIfNeeded", ref stepStart);
        double positionBeats = _playbackEngine.PositionBeats;
        PositionText = TempoTrack.MeterMap.FormatPosition(positionBeats);
        RefreshTempoAndMeterTexts(positionBeats);
        RefreshTimeAndPerformance(positionBeats);
        Step("RefreshTimeAndPerformance", ref stepStart);
        ClipAudition.Refresh();
        Arrangement.UpdatePlayhead(positionBeats, IsPlaying);
        Step("Arrangement.UpdatePlayhead", ref stepStart);
        RefreshPlayground();
        PianoRoll.UpdatePlayhead(positionBeats, IsPlaying);
        AudioEditor.RefreshAuditionPlayhead();
        Step("PianoRoll.UpdatePlayhead", ref stepStart);
        MasterChannel?.RefreshMeter();
        _outputAnalyzer?.Refresh(_playbackEngine.Master, _playbackEngine.SampleRate, Environment.TickCount64, MasterChannel?.LoudnessTargetLufs ?? -14.0);
        foreach (TrackViewModel trackViewModel in Tracks)
        {
            trackViewModel.RefreshMeter();
        }

        foreach (ReturnBusChannelViewModel returnBus in ReturnBuses)
        {
            returnBus.RefreshMeter();
        }

        if (AreDeviceDisplaysVisible)
        {
            _devices?.RefreshMeters();
        }

        Step("Devices.RefreshMeters", ref stepStart);
        RefreshControlSurface();

        RefreshMixingFromEngine();
        Step("RefreshMixingFromEngine", ref stepStart);
        Inspector.RefreshFromEngine();
        Step("Inspector.RefreshFromEngine", ref stepStart);
        RefreshRecordingWindows();
        Step("RefreshRecordingWindows", ref stepStart);
        Browser.RefreshFromEngine();
        Step("Browser.RefreshFromEngine", ref stepStart);
        MixCheck.RefreshFromEngine();
        Step("MixCheck.RefreshFromEngine", ref stepStart);
        LatencyMeasurement.Refresh();
        Step("LatencyMeasurement.Refresh", ref stepStart);
        RefreshMixAssist();
        Step("RefreshMixAssist", ref stepStart);
        RefreshDoctor();
        Step("RefreshDoctor", ref stepStart);
        RefreshCoach();
        Step("RefreshCoach", ref stepStart);
        RefreshPrecompute();
        Step("RefreshPrecompute", ref stepStart);
        ProcessPluginEvents();
        Step("ProcessPluginEvents", ref stepStart);
        DrumEditor.Tick();
        Step("DrumEditor.Tick", ref stepStart);
        Visualizer.RefreshFromEngine();
        Model.DiagnosticsLog.WriteIfSlow("frame total", frameStart, 300);
    }

    // Diagnose: meldet einzelne Schritte des Bild-Takts, die das Programm spürbar aufhalten. Bei ausgeschaltetem
    // Protokoll (Voreinstellung) entsteht hier nichts – auch kein Text je Schritt und Bild.
    private static void Step(string name, ref long stepStart)
    {
        if (!Model.DiagnosticsLog.IsEnabled)
        {
            return;
        }

        Model.DiagnosticsLog.WriteIfSlow("frame " + name, stepStart, 100);
        stepStart = System.Diagnostics.Stopwatch.GetTimestamp();
    }

    /// <summary>
    /// Spur, auf die aufgenommen wird: die erste aufnahmebereite Spur, sonst die gewählte. Im Einstieg immer die gewählte
    /// Spur (dort ist höchstens eine aufnahmebereit, und Einschalten wählt sie) – ohne Auswahl die aufnahmebereite.
    /// </summary>
    public TrackViewModel? RecordTargetTrack
        => Complexity.Arrangement.IsBeginner && _selectedTrack is not null
            ? _selectedTrack
            : Tracks.FirstOrDefault(track => track.IsRecordArmed && track.IsInstrumentTrack)
              ?? Tracks.FirstOrDefault(track => track.IsRecordArmed)
              ?? _selectedTrack;

    /// <summary>Namen der geöffneten MIDI-Eingänge (Auswahl im Inspektor).</summary>
    public IReadOnlyList<string> MidiDeviceNames => _midiDeviceNames;

    /// <summary>Lädt ein Projekt: neue Engine, neue Spuren, Audioausgabe neu starten. Dauert es, erscheint „bitte warten“.</summary>
    public void LoadProject(ProjectDocument projectDocument, string? projectFilePath)
    {
        ArgumentNullException.ThrowIfNull(projectDocument);
        using IDisposable busy = BeginBusy(_localizationService["Busy_LoadingProject"], projectDocument.Name);
        loadProjectCore(projectDocument, projectFilePath);
    }

    // Lädt ein Projekt ohne Anzeige „bitte warten“ (beim Programmstart, bevor das Hauptfenster zu sehen ist).
    private void loadProjectCore(ProjectDocument projectDocument, string? projectFilePath)
    {
        // Während des Aufbaus entstehen keine Rückgängig-Schritte; ein Neuaufbau behält den Verlauf, ein anderes Projekt leert ihn.
        bool keepHistory = _keepHistoryOnLoad;
        _keepsRondoClip = keepHistory;
        _keepHistoryOnLoad = false;

        using (UndoHistory.SuspendRecording())
        {
            LoadProjectCore(projectDocument, projectFilePath);
        }

        if (!keepHistory)
        {
            UndoHistory.Clear();
        }

        CaptureHistoryCheckpoint();
        History.ProjectChanged(isOtherProject: !keepHistory);
    }

    private void LoadProjectCore(ProjectDocument projectDocument, string? projectFilePath)
    {
        (Guid, int, int)? rondoClip = _keepsRondoClip ? _rondoClipToRestore ?? rememberRondoClip() : null;
        _rondoClipToRestore = null;
        _rondo?.Close();
        _noteRecorder.Cancel();
        CancelAudioRecordings();
        IsRecording = false;
        ReleaseComputerKeyboard();
        Volatile.Write(ref _liveInputTrack, null);
        Volatile.Write(ref _liveInputTargets, []);
        PianoRoll.Close();
        if (_activeView == WorkspaceView.PianoRoll)
        {
            ActiveView = WorkspaceView.Arrangement;
        }

        if (_activeDockTab == DockTab.PianoRoll)
        {
            ActiveDockTab = DockTab.Mixer;
        }

        _isAudioOutputRunning = false;
        StopAudioOutputSafely();
        _playbackEngine?.Dispose();
        CloseAraSessions();

        InstrumentCatalog.MigrateLegacyInstrumentData(projectDocument);
        _project = projectDocument;
        _projectFilePath = projectFilePath;
        AdoptMovedWorkingDirectory(projectDocument, projectFilePath);
        _playbackEngine = new PlaybackEngine(projectDocument) { AudioFileResolver = ResolveAudioPath, IsMonitorProtectionEnabled = _settings.IsMonitorProtectionEnabled };
        _playbackEngine.Metronome.IsEnabled = _isMetronomeEnabled;
        UpdatePadsCapture();
        if (_project.IsLoopEnabled)
        {
            EnsureLoopRange();
        }

        ApplyLoopToEngine();
        PianoRoll.SetLoopRegion(_project.IsLoopEnabled, _project.LoopStartBeat, _project.LoopEndBeat);

        foreach (TrackViewModel previousTrack in Tracks)
        {
            previousTrack.ClipsEdited -= OnTrackClipsEdited;
            previousTrack.SoundChanged -= OnTrackSoundChanged;
            previousTrack.InputRoutingChanged -= OnTrackInputRoutingChanged;
            previousTrack.MidiOutputChanged -= OnTrackMidiOutputChanged;
            previousTrack.RecordArmedWithoutSource -= OnTrackRecordArmedWithoutSource;
            previousTrack.RecordingSourceChanged -= OnTrackRecordingSourceChanged;
            previousTrack.Dispose();
        }

        MasterChannel?.Dispose();
        Tracks.Clear();
        foreach (TrackRuntime trackRuntime in _playbackEngine.Tracks)
        {
            TrackViewModel trackViewModel = new(trackRuntime, _playbackEngine, _localizationService, UndoHistory) { ReportStatus = ShowStatus };
            trackViewModel.ClipsEdited += OnTrackClipsEdited;
            trackViewModel.SoundChanged += OnTrackSoundChanged;
            trackViewModel.InputRoutingChanged += OnTrackInputRoutingChanged;
            trackViewModel.MidiOutputChanged += OnTrackMidiOutputChanged;
            trackViewModel.RecordArmedWithoutSource += OnTrackRecordArmedWithoutSource;
            trackViewModel.RecordingSourceChanged += OnTrackRecordingSourceChanged;
            TrackViewModel trackForRecording = trackViewModel;
            trackViewModel.OpenRecordingWindowRequested = () => OpenRecordingWindow(trackForRecording);
            trackViewModel.SoundMenu = BuildSoundMenu(trackViewModel);
            trackViewModel.HeaderMenu = BuildTrackHeaderMenu(trackViewModel);
            trackViewModel.RenameRequested = RenameTrack;
            TrackViewModel trackForEffects = trackViewModel;
            trackViewModel.EffectBypassToggler = effect => _devices?.SetBypassed(effect, !effect.IsBypassed);
            trackViewModel.ShowDevicesRequested = () => ShowTrackDevices(trackForEffects);
            trackViewModel.Sends = [.. Enumerable.Range(0, _playbackEngine.ReturnBuses.Count)
                .Select(busIndex => new SendViewModel(trackRuntime, busIndex, _playbackEngine, _localizationService, UndoHistory))];
            Tracks.Add(trackViewModel);
        }

        if (_devices is not null)
        {
            _devices.ChainChanged -= OnDeviceChainChanged;
        }

        Devices = new DevicesViewModel(_playbackEngine, Tracks, _localizationService, UndoHistory)
        {
            StatusReporter = text => StatusText = text,
            ProjectChanged = MarkProjectChanged,
            VoiceSourceFactory = createVoiceSource,
        };
        Devices.ChainChanged += OnDeviceChainChanged;
        ReturnBuses.Clear();
        for (int busIndex = 0; busIndex < _playbackEngine.ReturnBuses.Count; busIndex++)
        {
            ReturnBuses.Add(new ReturnBusChannelViewModel(_playbackEngine.ReturnBuses[busIndex], busIndex, _localizationService, UndoHistory, Devices.TargetForBus(busIndex)));
        }

        MasterChannel = new MasterChannelViewModel(_playbackEngine, _localizationService) { LoudnessTargetLufs = _settings.LoudnessTargetLufs };
        BuildMixingViewModels();
        TempoTrack.Reload();
        Arrangement.Load(projectDocument, Tracks, _localizationService);
        Arrangement.SetPunchRegion(projectDocument.IsPunchEnabled, projectDocument.PunchStartBeat, projectDocument.PunchEndBeat);
        _retrospectiveRecorder.Clear();
        Arrangement.AttachBusChannels(GroupBuses);
        ConnectAudioEngine(_playbackEngine);
        Playground.Load();
        OnPropertyChanged(nameof(Project));
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(TempoText));
        OnPropertyChanged(nameof(KeyText));
        SyncVirtualKeyboard();
        OnPropertyChanged(nameof(AudioWorkerThreadCount));
        RaiseWorkspaceProjectChanged();
        Browser.Loops.RefreshProject();
        MixCheck.Load(_playbackEngine);
        ResetMixAssist();
        ResetDoctor();
        _precompute.Clear();
        RefreshPrecomputeText();
        _selectedTrack = null;
        if (Tracks.Count > 0)
        {
            SelectTrack(Tracks[0]);
        }

        ReopenInstrumentEditors();
        restoreRondoClip(rondoClip);
        ReattachRecordingWindows();
        RefreshMidiMappings();
        RefreshMidiOutputs();
        MarkSaved();
        StartAudio();
    }

    /// <summary>Verarbeitet eine Nachricht vom MIDI-Eingang (beliebiger Thread).</summary>
    public void HandleMidiInput(MidiInputMessage midiMessage)
    {
        if (TryRouteControlInput(midiMessage))
        {
            return;
        }

        switch (midiMessage.Kind)
        {
            case MidiInputMessageKind.NoteOn:
                HandleLiveNote(true, midiMessage.NoteNumber, midiMessage.Value, midiMessage.DeviceName, midiMessage.Channel);
                break;
            case MidiInputMessageKind.NoteOff:
                HandleLiveNote(false, midiMessage.NoteNumber, midiMessage.Value, midiMessage.DeviceName, midiMessage.Channel);
                break;
            case MidiInputMessageKind.PitchBend:
                HandleLiveController(MidiEventType.PitchBend, midiMessage.Value, midiMessage.DeviceName, 0, midiMessage.Channel);
                break;
            case MidiInputMessageKind.ChannelPressure:
                HandleLiveController(MidiEventType.ChannelPressure, midiMessage.Value, midiMessage.DeviceName, 0, midiMessage.Channel);
                break;
            case MidiInputMessageKind.PolyPressure:
                HandleLiveController(MidiEventType.PolyPressure, midiMessage.Value, midiMessage.DeviceName, midiMessage.NoteNumber, midiMessage.Channel);
                break;
            case MidiInputMessageKind.Breath:
                HandleLiveController(MidiEventType.Breath, midiMessage.Value, midiMessage.DeviceName, 0, midiMessage.Channel);
                break;
            case MidiInputMessageKind.Slide:
                HandleLiveController(MidiEventType.Slide, midiMessage.Value, midiMessage.DeviceName, 0, midiMessage.Channel);
                break;
            case MidiInputMessageKind.Expression:
                HandleLiveController(MidiEventType.Expression, midiMessage.Value, midiMessage.DeviceName, 0, midiMessage.Channel);
                break;
            case MidiInputMessageKind.SustainPedal:
                HandleLiveController(MidiEventType.SustainPedal, midiMessage.Value, midiMessage.DeviceName);
                break;
            case MidiInputMessageKind.SostenutoPedal:
                HandleLiveController(MidiEventType.SostenutoPedal, midiMessage.Value, midiMessage.DeviceName);
                break;
            case MidiInputMessageKind.SoftPedal:
                HandleLiveController(MidiEventType.SoftPedal, midiMessage.Value, midiMessage.DeviceName);
                break;
            case MidiInputMessageKind.ModulationWheel:
                HandleLiveController(MidiEventType.ModulationWheel, midiMessage.Value, midiMessage.DeviceName);
                break;
            case MidiInputMessageKind.ControlChange:
                HandleLiveController(MidiEventType.ControlChange, midiMessage.Value, midiMessage.DeviceName, midiMessage.NoteNumber, midiMessage.Channel);
                break;
            case MidiInputMessageKind.NotePitch:
                HandleLiveController(MidiEventType.NotePitch, midiMessage.Value, midiMessage.DeviceName, midiMessage.NoteNumber, midiMessage.Channel);
                break;
            case MidiInputMessageKind.NoteTimbre:
                HandleLiveController(MidiEventType.NoteTimbre, midiMessage.Value, midiMessage.DeviceName, midiMessage.NoteNumber, midiMessage.Channel);
                break;
            case MidiInputMessageKind.NoteVolume:
                HandleLiveController(MidiEventType.NoteVolume, midiMessage.Value, midiMessage.DeviceName, midiMessage.NoteNumber, midiMessage.Channel);
                break;
            case MidiInputMessageKind.NotePan:
                HandleLiveController(MidiEventType.NotePan, midiMessage.Value, midiMessage.DeviceName, midiMessage.NoteNumber, midiMessage.Channel);
                break;
        }
    }

    /// <summary>Regler (Pedal, Räder, Aftertouch, Blaswandler, Slide) an die ausgewählte Spur (beliebiger Thread).</summary>
    public void HandleLiveController(MidiEventType controllerType, double controllerValue, string deviceName = "", int noteNumber = 0, int channel = 0)
    {
        TrackViewModel? recordTarget = Volatile.Read(ref _liveInputTrack);
        PlaybackEngine? playbackEngine = _playbackEngine;
        if (playbackEngine is null)
        {
            return;
        }

        foreach (TrackViewModel targetTrack in Volatile.Read(ref _liveInputTargets))
        {
            if (targetTrack.AcceptsMidiDevice(deviceName))
            {
                targetTrack.SendLiveController(controllerType, controllerValue, noteNumber, channel);
            }
        }

        if (recordTarget is null || !recordTarget.AcceptsMidiDevice(deviceName))
        {
            return;
        }

        double beat = playbackEngine.EstimateAudiblePositionBeats();
        RecordController(_noteRecorder, recordTarget, controllerType, controllerValue, noteNumber, channel, beat);
        RecordController(_retrospectiveRecorder, recordTarget, controllerType, controllerValue, noteNumber, channel, beat);
    }

    /// <summary>Fügt eine Spur mit einem Instrument hinzu (das Projekt wird neu aufgebaut).</summary>
    public void AddTrack(InstrumentKind instrumentKind) => AddTrack(instrumentKind, presetIdentifier: null, soundFilePath: null);

    /// <summary>Fügt eine Spur mit einem bestimmten Klang hinzu (Browser: Klang auf freie Fläche ziehen).</summary>
    public void AddTrack(InstrumentKind instrumentKind, string? presetIdentifier, string? soundFilePath)
    {
        InstrumentKindInfo kindInfo = InstrumentCatalog.Info(instrumentKind);
        string instrumentName = kindInfo.Name.ForCulture(_localizationService.CurrentCulture);
        int sameKindCount = _project.Tracks.Count(track => track.InstrumentKind == instrumentKind);
        TrackDefinition newTrack = new()
        {
            Name = sameKindCount == 0 ? instrumentName : $"{instrumentName} {sameKindCount + 1}",
            InstrumentKind = instrumentKind,
            PresetIdentifier = presetIdentifier ?? kindInfo.DefaultPresetIdentifier,
            ColorToken = kindInfo.DefaultColorToken,
            VolumeDecibels = -6.0,
        };
        TrackViewModel? added = AddNewTrackDefinition(newTrack);
        StatusText = _localizationService["Status_TrackAdded"] + " " + newTrack.Name;
        if (added is null)
        {
            return;
        }

        OpenWindowOfNewTrack(added);
        if (soundFilePath is not null)
        {
            _ = LoadSoundFileFromPathAsync(added, soundFilePath);
        }
        else if (instrumentKind == InstrumentKind.Sampler)
        {
            _ = LoadSoundFileAsync(added);
        }
    }

    /// <summary>
    /// Eine neu hinzugefügte Spur öffnet gleich ihr Fenster: Instrument (bei Plugins mit dessen Oberfläche) bzw. bei
    /// Audiospuren das Fenster „Aufnahme“. Die Spur wird dafür gewählt.
    /// </summary>
    private void OpenWindowOfNewTrack(TrackViewModel track)
    {
        SelectTrack(track);
        if (track.IsAudioTrack)
        {
            OpenRecordingWindow(track);
        }
        else
        {
            OpenInstrumentEditor(track);
        }
    }

    // Rechtsklick auf den Spurkopf: das Wichtigste zur Spur, „Spur löschen“ zuletzt.
    private List<MenuEntryViewModel> BuildTrackHeaderMenu(TrackViewModel track)
    {
        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Item(_localizationService["Menu_TrackDevices"], new RelayCommand(() =>
            {
                SelectTrack(track);
                ShowTrackDevices(track);
            })),
        ];
        if (!track.IsAudioTrack)
        {
            entries.Add(MenuEntryViewModel.Item(_localizationService["Menu_InstrumentEditor"], new RelayCommand(() => OpenInstrumentEditor(track))));
            entries.Add(MenuEntryViewModel.Item(_localizationService["Menu_Rondo"], new RelayCommand(() =>
            {
                SelectTrack(track);
                openRondoForSelection();
            })));
        }
        else
        {
            entries.Add(MenuEntryViewModel.Item(_localizationService["Menu_RecordingSource"], new RelayCommand(() => OpenRecordingWindow(track))));
        }

        if (!track.IsAudioTrack && track.SoundMenu.Count > 0)
        {
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["Track_SoundMenu"], track.SoundMenu));
        }

        entries.Add(MenuEntryViewModel.Separator());
        entries.AddRange(TrackAppearanceMenuEntries(track));
        entries.Add(MenuEntryViewModel.DynamicSubmenu(_localizationService["Bus_Assign"], () => BuildAssignBusMenu(track)));
        entries.AddRange(TrackOrderMenuEntries(track));
        entries.Add(MenuEntryViewModel.Separator());
        entries.Add(MenuEntryViewModel.Item(_localizationService["Track_Delete"], new RelayCommand(() => DeleteTrack(track))));
        return entries;
    }

    /// <summary>Löscht eine Spur nach Rückfrage (das Projekt wird neu aufgebaut).</summary>
    public void DeleteTrack(TrackViewModel track)
    {
        int trackIndex = Tracks.IndexOf(track);
        if (trackIndex < 0 || !_dialogService.Confirm(_localizationService["Track_DeleteTitle"], string.Format(_localizationService.CurrentCulture, _localizationService["Track_DeleteQuestion"], track.Name)))
        {
            return;
        }

        ChangeStructure("Edit_DeleteTrack", () => _project.Tracks.RemoveAt(trackIndex), () => Math.Min(trackIndex, _project.Tracks.Count - 1));
        StatusText = _localizationService["Status_TrackDeleted"] + " " + track.Name;
    }

    /// <summary>Lädt eine Sound-Datei in eine Spur: DX7-.syx (FM-Synth) oder SF2/SFZ/WAV (Sampler).</summary>
    public async Task LoadSoundFileAsync(TrackViewModel track)
    {
        SoundFileKind soundFileKind = InstrumentCatalog.Info(track.InstrumentKind).SoundFileKind;
        if (soundFileKind == SoundFileKind.None)
        {
            return;
        }

        DiagnosticsLog.Write("load: sound dialog opens (" + track.Name + ")");
        string? soundFilePath = _fileDialogService.ShowOpenSoundFileDialog(soundFileKind);
        DiagnosticsLog.Write("load: sound dialog closed: " + (soundFilePath ?? "-"));
        if (soundFilePath is null)
        {
            return;
        }

        await LoadSoundFileFromPathAsync(track, soundFilePath).ConfigureAwait(true);
        DiagnosticsLog.Write("load: sound file done");
    }

    /// <summary>Art einer Klangdatei nach ihrer Endung (.syx, .sf2, .sfz, .wav); None für andere.</summary>
    public static SoundFileKind SoundFileKindOf(string filePath) => Path.GetExtension(filePath).ToUpperInvariant() switch
    {
        ".SYX" => SoundFileKind.Dx7Sysex,
        ".SF2" or ".SF3" or ".SFZ" or ".WAV" => SoundFileKind.SampleLibrary,
        ".DLS" => SoundFileKind.SoundBank,
        _ => SoundFileKind.None,
    };

    /// <summary>Instrument einer neuen Spur für eine Klangdatei: .syx → FM-Synth, .dls → AF GMSynth, sonst Sampler.</summary>
    public static InstrumentKind InstrumentKindForSoundFile(string filePath) => SoundFileKindOf(filePath) switch
    {
        SoundFileKind.Dx7Sysex => InstrumentKind.FmSynth,
        SoundFileKind.SoundBank => InstrumentKind.GmSynth,
        _ => InstrumentKind.Sampler,
    };

    /// <summary>
    /// Lädt eine Klangdatei in eine Spur (Browser, Ziehen und Ablegen). Wechselt bei Bedarf das Instrument:
    /// .syx → FM-Synth, .sf2/.sf3/.sfz/.wav → Sampler. Klangbänke für AF GMSynth: eine .dls-Datei immer, eine .sf2- oder
    /// .sf3-Datei dann, wenn die Spur schon ein AF GMSynth ist – sie wird zur Klangbank des ganzen Projekts.
    /// </summary>
    public async Task LoadSoundFileFromPathAsync(TrackViewModel track, string soundFilePath)
    {
        ArgumentNullException.ThrowIfNull(track);
        SoundFileKind soundFileKind = SoundFileKindOf(soundFilePath);
        if (soundFileKind == SoundFileKind.None)
        {
            return;
        }

        bool isSoundFont = Path.GetExtension(soundFilePath).ToUpperInvariant() is ".SF2" or ".SF3";
        if (soundFileKind == SoundFileKind.SoundBank || (isSoundFont && track.InstrumentKind == InstrumentKind.GmSynth))
        {
            await LoadGmBankFromPathAsync(track, soundFilePath).ConfigureAwait(true);
            return;
        }

        InstrumentKind requiredKind = soundFileKind == SoundFileKind.Dx7Sysex ? InstrumentKind.FmSynth : InstrumentKind.Sampler;
        if (track.InstrumentKind != requiredKind)
        {
            InstrumentKindInfo kindInfo = InstrumentCatalog.Info(requiredKind);
            await track.ApplySoundAsync(new TrackSoundState(requiredKind, kindInfo.DefaultPresetIdentifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").ConfigureAwait(true);
        }

        try
        {
            if (soundFileKind == SoundFileKind.Dx7Sysex)
            {
                await LoadDx7VoiceAsync(track, soundFilePath).ConfigureAwait(true);
            }
            else
            {
                await LoadSampleLibraryAsync(track, soundFilePath).ConfigureAwait(true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or EndOfStreamException or ArgumentException)
        {
            StatusText = _localizationService["Sound_LoadFailed"] + " " + exception.Message;
        }
    }

    /// <summary>
    /// Spielt eine Note live auf der ausgewählten Spur und nimmt sie bei laufender Aufnahme auf.
    /// Darf aus jedem Thread aufgerufen werden (MIDI-Treiber, Tastatur).
    /// </summary>
    public void HandleLiveNote(bool isNoteOn, int noteNumber, double velocity, string deviceName = "", int channel = 0)
    {
        TrackViewModel? recordTarget = Volatile.Read(ref _liveInputTrack);
        PlaybackEngine? playbackEngine = _playbackEngine;
        if (playbackEngine is null)
        {
            return;
        }

        if (_activeView == WorkspaceView.Playground)
        {
            // Im Spielplatz spielt das Keyboard den gewählten Klangkörper (und landet im Fang-Puffer).
            Playground.HandleExternalNote(isNoteOn, noteNumber, velocity);
            return;
        }

        foreach (TrackViewModel targetTrack in Volatile.Read(ref _liveInputTargets))
        {
            if (targetTrack.AcceptsMidiDevice(deviceName))
            {
                targetTrack.SendLiveNote(isNoteOn, noteNumber, velocity, channel);
            }
        }

        if (recordTarget is null || !recordTarget.AcceptsMidiDevice(deviceName))
        {
            return;
        }

        if (!_noteRecorder.IsRecording)
        {
            RememberLiveNote(isNoteOn, noteNumber, velocity, channel, playbackEngine);
            return;
        }

        double audibleBeat = playbackEngine.EstimateAudiblePositionBeats();
        if (isNoteOn)
        {
            _noteRecorder.NoteOn(noteNumber, velocity, audibleBeat, channel);
        }
        else
        {
            _noteRecorder.NoteOff(noteNumber, audibleBeat, velocity);
        }
    }

    /// <summary>
    /// Taste gedrückt (Name wie <c>Key.ToString()</c>). True, wenn die Computer-Tastatur sie als Note verwendet hat.
    /// </summary>
    public bool HandleComputerKeyDown(string keyName) => _isComputerKeyboardEnabled && VirtualKeyboard.KeyDown(keyName);

    /// <summary>Taste losgelassen. True, wenn sie zum virtuellen Keyboard gehört.</summary>
    public bool HandleComputerKeyUp(string keyName) => _isComputerKeyboardEnabled && VirtualKeyboard.KeyUp(keyName);

    /// <summary>Lässt alle Noten des virtuellen Keyboards los (Fenster verliert den Fokus).</summary>
    public void ReleaseComputerKeyboard() => VirtualKeyboard.ReleaseAll();

    /// <summary>
    /// Öffnet einen Noten-Clip des Clip-Launchers in der Piano-Roll bzw. im Drum-Editor (Doppelklick auf den Slot,
    /// „Im Editor bearbeiten“, neuer leerer Clip). Die Auswahl im Arrangement wird dafür aufgehoben.
    /// </summary>
    public void OpenLauncherClipInEditor(TrackViewModel track, int sceneIndex)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.Runtime.Definition.LauncherSlots.FirstOrDefault(slot => slot.SceneIndex == sceneIndex) is not { Clip.IsAudio: false } slot)
        {
            return;
        }

        if (slot.Clip.IsRondo)
        {
            OpenLauncherRondo(track, sceneIndex);
            return;
        }

        Arrangement.SelectClip(null);
        SelectTrack(track);
        PianoRoll.OpenLauncherClip(track, sceneIndex, ClipLauncher.SceneName(sceneIndex), slot.Clip, _project);
        raiseEditorTabChanged();
        if (_activeView == WorkspaceView.Arrangement && IsDockVisible)
        {
            ActiveDockTab = DockTab.PianoRoll;
            EditFocus = EditFocus.PianoRoll;
        }
        else
        {
            ActiveView = WorkspaceView.PianoRoll;
        }

        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_LauncherClipInEditor"], ClipLauncher.SceneName(sceneIndex), track.Name);
    }

    // Launcher: Editor beim Rückgängig nachladen, bei Umbau der Szenen schließen.
    private void ConnectLauncherEditing()
    {
        ClipLauncher.EditRequested = OpenLauncherClipInEditor;
        PianoRoll.LauncherClipCommitted = (track, sceneIndex, clip, descriptionKey) =>
        {
            ClipLauncher.CommitEditedClip(track, sceneIndex, clip, descriptionKey);
            MarkProjectChanged();
        };
        PianoRoll.LauncherPlayheadProvider = (track, sceneIndex) =>
        {
            MidiClipDefinition? active = track.Runtime.Launcher.ActiveClip;
            if (_playbackEngine is not PlaybackEngine engine || active is null
                || track.Runtime.Definition.LauncherSlots.FirstOrDefault(slot => slot.SceneIndex == sceneIndex) is not { } slot
                || !ReferenceEquals(slot.Clip, active))
            {
                return -1.0;
            }

            return track.Runtime.Launcher.Progress(engine.PositionSamples, engine.SamplesPerBeat) * active.LengthBeats;
        };
        PianoRoll.LauncherSoloChanged = (track, sceneIndex, solo) =>
        {
            // Neue Menge statt Änderung: der Audio-Thread liest sie gleichzeitig.
            if (track.Runtime.Definition.LauncherSlots.FirstOrDefault(slot => slot.SceneIndex == sceneIndex) is { } slot)
            {
                slot.Clip.SoloNoteNumbers = [.. solo];
            }
        };
        PianoRoll.LauncherTrialChanged = (track, sceneIndex, trialNotes) =>
        {
            if (track.Runtime.Definition.LauncherSlots.FirstOrDefault(slot => slot.SceneIndex == sceneIndex) is { } slot)
            {
                slot.Clip.TrialNotes = trialNotes;
            }

            // Läuft der Slot im Editor für sich, spielt dort eine Kopie.
            ClipAudition.NotifyNotesEdited(PianoRoll.Clip);
        };
        ClipLauncher.SlotsRestored += (_, track) =>
        {
            if (PianoRoll.IsLauncherClip && ReferenceEquals(PianoRoll.Track, track))
            {
                int sceneIndex = PianoRoll.LauncherSceneIndex;
                PianoRoll.ReloadLauncherClip(track.Runtime.Definition.LauncherSlots.FirstOrDefault(slot => slot.SceneIndex == sceneIndex)?.Clip, sceneIndex, ClipLauncher.SceneName(sceneIndex));
                if (!PianoRoll.HasClip)
                {
                    OnSelectedClipChangedForEditorTab();
                }
            }
        };
        ClipLauncher.ScenesRestructured += (_, _) =>
        {
            if (PianoRoll.IsLauncherClip)
            {
                PianoRoll.Close();
                OnSelectedClipChangedForEditorTab();
            }
        };
    }

    // Doppelklick oder Eingabetaste: Rondo-Clips öffnen ihr eigenes Fenster, alle anderen den Editor.
    private void openClip(ClipViewModel clip)
    {
        if (clip.IsRondo)
        {
            OpenRondo(clip);
        }
        else
        {
            OpenClipInEditor(clip);
        }
    }

    /// <summary>Öffnet einen Clip im Piano-Roll-Editor.</summary>
    public void OpenClipInEditor(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        Arrangement.SelectClip(clip);
        if (!clip.IsAudio)
        {
            PianoRoll.Open(clip.Track, clip, _project);
        }

        // Audio-Clips öffnen an derselben Stelle den Audio-Editor (die Auswahl oben hat ihn schon gefüllt).
        if (_activeView == WorkspaceView.Arrangement && IsDockVisible)
        {
            ActiveDockTab = DockTab.PianoRoll;
            EditFocus = clip.IsAudio ? EditFocus.Arrangement : EditFocus.PianoRoll;
        }
        else
        {
            ActiveView = WorkspaceView.PianoRoll;
        }
    }

    /// <summary>Wählt die Spur, die MIDI empfängt und aufnimmt.</summary>
    public void SelectTrack(TrackViewModel track)
    {
        if (ReferenceEquals(_selectedTrack, track))
        {
            // Erneut gewählt (z. B. nach Klick auf den Master): Geräte-Kette und Automation zeigen wieder diese Spur.
            _automationView?.SelectChannel(track.ChannelKey);
            if (_devices?.TargetFor(track) is { } sameTarget)
            {
                _devices.SelectedTarget = sameTarget;
            }

            return;
        }

        ReleaseComputerKeyboard();
        foreach (TrackViewModel trackViewModel in Tracks)
        {
            trackViewModel.IsSelected = ReferenceEquals(trackViewModel, track);
        }

        MakeLiveNow(track);

        _selectedTrack = track;

        // Einstieg: Aufnahmebereitschaft gehört zur gewählten Spur – andere Spuren schalten sich aus (nicht während einer Aufnahme).
        if (Complexity.Arrangement.IsBeginner && !_isRecording)
        {
            ArmOnly(track);
        }

        _openInstrumentEditorCommand?.NotifyCanExecuteChanged();
        _openRondoCommand?.NotifyCanExecuteChanged();
        _openRecordingWindowCommand?.NotifyCanExecuteChanged();
        _automationView?.SelectChannel(track.ChannelKey);
        RefreshInputRouting();
        OnPropertyChanged(nameof(SelectedTrack));
        OnPropertyChanged(nameof(EditorViewTitle));
        VirtualKeyboard.RefreshTarget();
        Inspector.Load(track);
        if (_devices?.TargetFor(track) is { } trackTarget)
        {
            _devices.SelectedTarget = trackTarget;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isKeepingAwake)
        {
            _audioOutputService.SetKeepAwake(false);
        }

        StopAudioOutputSafely();
        _audioOutputService.Dispose();
        _systemExclusive?.Leave();
        _midiOutputPump?.Dispose();
        _midiInputService.Dispose();
        _mackie?.Reset();
        _midiOutputService.Dispose();
        _recordingSources?.Dispose();
        _recordingSourceService.SourcesChanged -= OnRecordingSourcesChanged;
        _recordingSourceService.Dispose();
        _playbackEngine?.Dispose();
        _pluginScanCancellation?.Cancel();
        if (_pluginInstanceEventHandler is not null)
        {
            PluginRuntime.InstanceEvent -= _pluginInstanceEventHandler;
            _pluginInstanceEventHandler = null;
        }

        CloseAraSessions();
        PluginInstancePool.ShutdownAll();
    }

    /// <summary>Formatiert eine Position in Schlägen als „Takt.Schlag.Sechzehntel“ (1-basiert).</summary>
    public static string FormatPosition(double positionBeats, int beatsPerBar)
    {
        int sixteenthCount = (int)Math.Floor(Math.Max(0.0, positionBeats) * 4.0);
        int barNumber = (sixteenthCount / (beatsPerBar * 4)) + 1;
        int beatNumber = (sixteenthCount / 4 % beatsPerBar) + 1;
        int sixteenthNumber = (sixteenthCount % 4) + 1;
        return string.Create(CultureInfo.InvariantCulture, $"{barNumber:000}.{beatNumber}.{sixteenthNumber}");
    }

    private void StartAudio()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        _lastAudioRestartAttemptTimestamp = Stopwatch.GetTimestamp();
        int attemptedSampleRate = 0;
        try
        {
            int deviceSampleRate = _audioOutputService.QueryDeviceSampleRate();
            attemptedSampleRate = deviceSampleRate;
            _playbackEngine.Prepare(deviceSampleRate, EngineBlockSize);
            _audioOutputService.Start(_playbackEngine);
            _playbackEngine.OutputLatencySeconds = _audioOutputService.OutputLatencySeconds;
            OnAudioStarted(_playbackEngine);
            _isAudioOutputRunning = true;
            _audioStartTimestamp = Stopwatch.GetTimestamp();
            StatusText = _audioOutputService.IsUsingFallbackDevice
                ? _localizationService["Status_AudioFallbackDevice"] + " " + _audioOutputService.DeviceDescription
                : _audioOutputService.DeviceDescription;
        }
        catch (Exception exception) when (exception is InvalidOperationException or COMException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
        {
            _isAudioOutputRunning = false;
            StopAudioOutputSafely();
            StatusText = _localizationService["Status_AudioDeviceError"] + " " + exception.Message;
            if (_audioOutputService.CurrentSettings.DriverKind == AudioDriverKind.Asio && !TryStartAsioAtAnotherSampleRate(attemptedSampleRate))
            {
                FallBackFromAsio(exception.Message);
            }
        }

        OnPropertyChanged(nameof(AudioFormatText));
        OnPropertyChanged(nameof(IsAudioRunning));
        OnPropertyChanged(nameof(AudioDeviceText));
        OnPropertyChanged(nameof(OutputDeviceMenu));
    }

    /// <summary>
    /// Der ASIO-Treiber ist mit der gewünschten Abtastrate nicht gestartet. Manche Treiber können nur eine Rate (etwa
    /// 44,1 kHz) und melden trotzdem andere als möglich: der Reihe nach die übrigen Raten versuchen, zuerst 44,1 und
    /// 48 kHz. Gelingt eine, läuft der Treiber damit, und die Statuszeile nennt sie.
    /// </summary>
    private bool TryStartAsioAtAnotherSampleRate(int failedSampleRate)
    {
        if (_playbackEngine is null)
        {
            return false;
        }

        AudioOutputSettings settings = _audioOutputService.CurrentSettings;
        List<int> candidates = [44_100, 48_000];
        try
        {
            candidates.AddRange(_audioOutputService.QueryCapabilities(AudioDriverKind.Asio, settings.DeviceIdentifier, false).SampleRates);
        }
        catch (Exception exception) when (exception is InvalidOperationException or COMException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
        {
            // Der Treiber sagt nichts über seine Raten: es bleibt bei den beiden üblichen.
        }

        foreach (int sampleRate in candidates.Where(rate => rate > 0 && rate != failedSampleRate).Distinct())
        {
            try
            {
                StopAudioOutputSafely();
                _playbackEngine.Prepare(sampleRate, EngineBlockSize);
                _audioOutputService.Start(_playbackEngine);
                _playbackEngine.OutputLatencySeconds = _audioOutputService.OutputLatencySeconds;
                OnAudioStarted(_playbackEngine);
                _isAudioOutputRunning = true;
                _audioStartTimestamp = Stopwatch.GetTimestamp();
                StatusText = string.Format(
                    _localizationService.CurrentCulture,
                    _localizationService["Status_AsioSampleRateAdjusted"],
                    (sampleRate / 1000.0).ToString("0.#", _localizationService.CurrentCulture),
                    (failedSampleRate / 1000.0).ToString("0.#", _localizationService.CurrentCulture));
                return true;
            }
            catch (Exception exception) when (exception is InvalidOperationException or COMException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
            {
                _isAudioOutputRunning = false;
            }
        }

        StopAudioOutputSafely();
        return false;
    }

    /// <summary>
    /// Der ASIO-Treiber lässt sich nicht (mehr) starten – etwa nachdem in seinem Einstellfenster ein Wert geändert wurde:
    /// für diese Sitzung auf das Standardgerät von Windows (WASAPI) umschalten und den Grund melden. Die gespeicherte
    /// Einstellung bleibt ASIO; beim nächsten Programmstart wird der Treiber wieder versucht.
    /// </summary>
    private void FallBackFromAsio(string reason)
    {
        AudioOutputSettings asioSettings = _audioOutputService.CurrentSettings;
        string driverName = asioSettings.DeviceIdentifier.Length > 0 ? asioSettings.DeviceIdentifier : "ASIO";
        _audioOutputService.Configure(AudioOutputSettings.Default with { SampleRate = asioSettings.SampleRate });
        StartAudio();
        string outcomeKey = _isAudioOutputRunning ? "Audio_AsioFallbackMessage" : "Audio_AsioFallbackFailedMessage";
        _pendingAudioNotice = string.Format(CultureInfo.CurrentCulture, _localizationService[outcomeKey], driverName, reason, _audioOutputService.DeviceDescription);
        if (_isAudioOutputRunning)
        {
            StatusText = _localizationService["Status_AudioAsioFallback"] + " " + _audioOutputService.DeviceDescription;
        }
    }

    // Zeigt eine vorgemerkte Meldung zur Audioausgabe – außerhalb der Bildaktualisierung, damit der Dialog sie nicht aufhält.
    private void ShowPendingAudioNotice()
    {
        if (_pendingAudioNotice is not { } notice)
        {
            return;
        }

        _pendingAudioNotice = null;
        _dialogService.RunOnUiThread(() => _dialogService.ShowMessage(_localizationService["Audio_AsioFallbackTitle"], notice));
    }

    // Solange Musik läuft, aufgenommen oder exportiert wird, darf der Rechner nicht von selbst in den Ruhezustand gehen.
    private void KeepAwakeWhileBusy()
    {
        bool isBusy = IsPlaying || IsRecording || IsExporting;
        if (isBusy != _isKeepingAwake)
        {
            _isKeepingAwake = isBusy;
            _audioOutputService.SetKeepAwake(isBusy);
        }
    }

    /// <summary>Merkt einen Neustart der Audioausgabe vor (im UI-Thread); wird nach kurzer Ruhezeit ausgeführt.</summary>
    private void RequestAudioRestart(AudioDeviceChangeKind changeKind)
    {
        _pendingAudioRestartReason = changeKind;
        _audioRestartDueTimestamp = Stopwatch.GetTimestamp() + (long)(AudioRestartDebounce.TotalSeconds * Stopwatch.Frequency);
    }

    /// <summary>
    /// Läuft mit jeder Bildaktualisierung: führt vorgemerkte Neustarts aus und erkennt ein verstummtes Gerät
    /// (keine Datenanforderungen mehr) – etwa wenn Windows das Gerät umschaltet, ohne es zu melden.
    /// </summary>
    private void SuperviseAudioOutput()
    {
        ShowPendingAudioNotice();
        long nowTimestamp = Stopwatch.GetTimestamp();
        if (_audioRestartDueTimestamp != 0)
        {
            if (nowTimestamp >= _audioRestartDueTimestamp)
            {
                _audioRestartDueTimestamp = 0;
                RestartAudio(_pendingAudioRestartReason);
            }

            return;
        }

        if (Stopwatch.GetElapsedTime(_lastAudioRestartAttemptTimestamp, nowTimestamp) < AudioRetryInterval)
        {
            return;
        }

        if (!_isAudioOutputRunning)
        {
            // Kein Gerät verfügbar gewesen: regelmäßig erneut versuchen (z. B. nachdem ein Kopfhörer eingesteckt wurde).
            RestartAudio(AudioDeviceChangeKind.DeviceUnavailable);
            return;
        }

        long lastActivityTimestamp = Math.Max(_playbackEngine?.LastRenderTimestamp ?? 0, _audioStartTimestamp);
        if (Stopwatch.GetElapsedTime(lastActivityTimestamp, nowTimestamp) > AudioStallTimeout)
        {
            RestartAudio(AudioDeviceChangeKind.PlaybackFailed);
        }
    }

    /// <summary>Startet die Ausgabe neu; die Wiedergabe läuft an derselben Stelle weiter.</summary>
    private void RestartAudio(AudioDeviceChangeKind reason)
    {
        bool wasRunning = _isAudioOutputRunning;
        _isAudioOutputRunning = false;
        StopAudioOutputSafely();
        AudioDriverKind driverKindBefore = _audioOutputService.CurrentSettings.DriverKind;
        StartAudio();
        if (!_isAudioOutputRunning || _audioOutputService.CurrentSettings.DriverKind != driverKindBefore)
        {
            // Nicht gestartet – oder der ASIO-Treiber ist ausgefallen und die Statuszeile nennt bereits die Umschaltung.
            return;
        }

        string reasonKey = reason switch
        {
            AudioDeviceChangeKind.DefaultDeviceChanged => "Status_AudioDefaultDeviceChanged",
            AudioDeviceChangeKind.DeviceAvailableAgain => "Status_AudioDeviceBack",
            AudioDeviceChangeKind.DeviceFormatChanged => "Status_AudioFormatChanged",
            AudioDeviceChangeKind.DeviceUnavailable when !wasRunning => "Status_AudioDeviceFound",
            AudioDeviceChangeKind.DeviceUnavailable => "Status_AudioDeviceLost",
            _ => "Status_AudioRestarted",
        };
        string fallbackNote = _audioOutputService.IsUsingFallbackDevice ? " " + _localizationService["Status_AudioFallbackDevice"] : string.Empty;
        StatusText = _localizationService[reasonKey] + fallbackNote + " " + _audioOutputService.DeviceDescription;
    }

    private void StopAudioOutputSafely()
    {
        try
        {
            _audioOutputService.StopOutput();
        }
        catch (Exception exception) when (exception is InvalidOperationException or COMException or ObjectDisposedException)
        {
            // Ein bereits entferntes Gerät lässt sich nicht mehr sauber anhalten – dann wird es einfach verworfen.
        }
    }

    /// <summary>
    /// Wurde ein Projektordner verschoben (von Hand oder mit dem Arbeitsordner), gilt der Ordner, in dem die
    /// Projektdatei jetzt liegt; relative Audio-Pfade passen dann von selbst.
    /// </summary>
    private static void AdoptMovedWorkingDirectory(ProjectDocument project, string? projectFilePath)
    {
        if (projectFilePath is null || !Projects.ProjectFolders.HasWorkingDirectory(project))
        {
            return;
        }

        string fullPath = Path.GetFullPath(projectFilePath);
        string? actualFolder = Path.GetDirectoryName(fullPath);
        bool isMainProjectFile = string.Equals(Path.GetFileName(fullPath), Path.GetFileName(Projects.ProjectFolders.ProjectFilePath(project)), StringComparison.OrdinalIgnoreCase);
        if (actualFolder is not null && isMainProjectFile && !Projects.WorkFolderMover.IsSameFolder(actualFolder, project.WorkingDirectory))
        {
            Projects.WorkFolderMover.RemapProject(project, project.WorkingDirectory, actualFolder);
        }
    }

    private void Stop()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        if (_isRecording)
        {
            FinishRecording();
        }

        if (ClipAudition.IsPlaying)
        {
            // Stopp gilt zuerst dem, was zu hören ist; die Songposition bleibt stehen.
            ClipAudition.Stop();
            return;
        }

        if (_playbackEngine.IsPlaying)
        {
            _playbackEngine.Stop();
        }
        else
        {
            _playbackEngine.SeekToBeat(0.0);
        }
    }

    private void TogglePlayback()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        if (_playbackEngine.IsPlaying)
        {
            if (_isRecording)
            {
                FinishRecording();
            }

            _playbackEngine.Stop();
        }
        else
        {
            StartPlayback();
        }
    }

    // Wiedergabe starten. Ist die Schleife eingeschaltet und steht die Position außerhalb, beginnt sie am Anfang der
    // Schleife – sonst liefe das Stück erst lange (oder nie) in die Schleife hinein.
    private void StartPlayback()
    {
        if (_playbackEngine is not { } engine)
        {
            return;
        }

        if (!engine.IsPlaying && _project is { IsLoopEnabled: true } project && project.LoopEndBeat - project.LoopStartBeat > 1e-6)
        {
            double position = engine.PositionBeats;
            if (position < project.LoopStartBeat - 1e-6 || position >= project.LoopEndBeat - 1e-6)
            {
                engine.SeekToBeat(project.LoopStartBeat);
            }
        }

        engine.Play();
    }

    private void ToggleTheme()
    {
        ThemeMode = _themeService.IsDarkTheme ? ThemePreference.Light : ThemePreference.Dark;
    }

    private bool _isOpeningProject;

    private void ToggleLanguage()
    {
        bool isGerman = _localizationService.CurrentCulture.TwoLetterISOLanguageName == "de";
        _localizationService.SetCulture(CultureInfo.GetCultureInfo(isGerman ? "en" : "de"));
    }

    private async Task OpenProjectAsync()
    {
        string? selectedFilePath = _fileDialogService.ShowOpenProjectDialog();
        if (selectedFilePath is not null)
        {
            await OpenProjectFileAsync(selectedFilePath).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Öffnet eine Projektdatei (Menü „Öffnen“, Doppelklick im Explorer, Aufruf mit Dateipfad). Ist sie nicht lesbar,
    /// bleibt das aktuelle Projekt offen und die Statuszeile nennt den Grund.
    /// </summary>
    /// <returns>True, wenn das Projekt geladen wurde.</returns>
    public async Task<bool> OpenProjectFileAsync(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        // Sichtbare Rückmeldung: Das Öffnen kann dauern (Datei lesen, Instrumente und Plugins aufbauen, Audio laden).
        string projectName = Path.GetFileNameWithoutExtension(filePath);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_OpeningProject"], projectName);
        IsOpeningProject = true;
        using IDisposable busy = BeginBusy(_localizationService["Busy_OpeningProject"], projectName);
        try
        {
            ProjectDocument loadedProject = await ProjectSerializer.LoadAsync(filePath).ConfigureAwait(true);
            LoadProject(loadedProject, filePath);
            StartPage.Close();
            RememberRecentProject(filePath);
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_OpenedProject"], _project.Name);
            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            StatusText = _localizationService["Status_OpenFailed"] + " " + exception.Message;
            return false;
        }
        finally
        {
            IsOpeningProject = false;
        }
    }

    /// <summary>True, solange ein Projekt geöffnet wird.</summary>
    public bool IsOpeningProject
    {
        get => _isOpeningProject;
        private set => SetProperty(ref _isOpeningProject, value);
    }

    private async Task SaveProjectAsync(bool alwaysAskForPath)
    {
        _rondo?.CommitPendingEdit();
        RondoConductor.UpdateIfNeeded();
        // Mit Arbeitsverzeichnis landet die Projektdatei ohne Rückfrage dort (auch nach Umbenennen oder Ordnerwechsel).
        string? targetFilePath = !alwaysAskForPath && Projects.ProjectFolders.HasWorkingDirectory(_project)
            ? Projects.ProjectFolders.ProjectFilePath(_project)
            : alwaysAskForPath || _projectFilePath is null
                ? _fileDialogService.ShowSaveProjectDialog(Projects.ProjectFolders.SafeName(_project.Name) + ProjectSerializer.FileExtension, _project.WorkingDirectory is { Length: > 0 } folder ? folder : null)
                : _projectFilePath;
        if (targetFilePath is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(targetFilePath))!);
            KeepFileBeforeOverwrite(targetFilePath);
            CollectAudioFiles(_project, targetFilePath, ResolveAudioPath);
            _projectFilePath = targetFilePath;
            _playbackEngine?.CapturePluginStates();
            await ProjectSerializer.SaveAsync(_project, targetFilePath).ConfigureAwait(true);
            MarkSaved();
            StoreSnapshotAfterSave(targetFilePath, Projects.ProjectSnapshotKind.Save);
            RememberRecentProject(targetFilePath);
            StatusText = _localizationService["Status_Saved"] + " " + Path.GetFileName(targetFilePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = _localizationService["Status_SaveFailed"] + " " + exception.Message;
        }
    }

    private void ShowAudioSettings()
    {
        RefreshMidiInputs();
        AudioSettingsViewModel audioSettingsViewModel = new(_audioOutputService, _localizationService, _midiInputService.OpenDeviceNames);
        if (!_dialogService.ShowAudioSettings(audioSettingsViewModel))
        {
            return;
        }

        _isAudioOutputRunning = false;
        StopAudioOutputSafely();
        AudioOutputSettings chosenSettings = audioSettingsViewModel.ToSettings();
        _audioOutputService.Configure(chosenSettings);
        StoreAudioSettings(chosenSettings);
        StartAudio();
    }

    /// <summary>Audio-Einstellungen aus den gespeicherten Einstellungen.</summary>
    internal static AudioOutputSettings AudioSettingsFromAppSettings(AppSettings settings)
        => new(settings.AudioDriver, settings.AudioDevice, settings.AudioBufferSize, settings.AudioInputDevice, settings.AudioSampleRate, settings.IsAudioExclusive);

    private void StoreAudioSettings(AudioOutputSettings audioSettings)
    {
        _settings.AudioDriver = audioSettings.DriverKind;
        _settings.AudioDevice = audioSettings.DeviceIdentifier;
        _settings.AudioBufferSize = audioSettings.BufferSize;
        _settings.AudioInputDevice = audioSettings.InputDeviceIdentifier;
        _settings.AudioSampleRate = audioSettings.SampleRate;
        _settings.IsAudioExclusive = audioSettings.IsExclusive;
        SaveSettings();
    }

    private void ToggleRecording()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        if (_isRecording)
        {
            FinishRecording();
            return;
        }

        if (RecordTargetTrack is not TrackViewModel recordTarget)
        {
            StatusText = _localizationService["Status_SelectTrackToRecord"];
            return;
        }

        // Einstieg: genau die gewählte Spur nimmt auf – andere aufnahmebereite Spuren werden ausgeschaltet.
        if (Complexity.Arrangement.IsBeginner)
        {
            ArmOnly(recordTarget.IsAudioTrack ? recordTarget : null);
        }

        // Ausgewählte, nicht scharfgeschaltete Audiospur: für Einsteiger automatisch aufnahmebereit machen.
        if (recordTarget.IsAudioTrack && !recordTarget.IsRecordArmed)
        {
            recordTarget.IsRecordArmed = true;
        }

        // Punch, Vorlauf und Vorzähler: Fenster setzen, bevor der Eingang aufgenommen wird.
        bool wasPlaying = _playbackEngine.IsPlaying;
        // Ein gerade angeforderter Sprung zählt schon: Der Audio-Thread führt ihn erst mit dem nächsten Block aus.
        double startBeat = _playbackEngine.TargetPositionBeats;
        (double? windowStart, double? windowEnd, double playFromBeat, int countInBars) = PlanRecording(startBeat, wasPlaying);
        _playbackEngine.SetRecordingWindow(windowStart, windowEnd);
        int audioRecordingCount = StartAudioRecordings();
        bool isRecordingMidi = recordTarget.IsInstrumentTrack;
        if (audioRecordingCount == 0 && !isRecordingMidi)
        {
            _playbackEngine.SetRecordingWindow(null, null);
            StatusText = _localizationService["Status_AudioTrackNoInput"];
            return;
        }

        _playbackEngine.StopsAtSongEnd = false;
        if (isRecordingMidi)
        {
            _noteRecorder.Begin(windowStart ?? startBeat, windowEnd, ignoresEarlyNotes: windowStart is not null);
        }

        if (!wasPlaying && Math.Abs(playFromBeat - startBeat) > 1e-9)
        {
            _playbackEngine.SeekToBeat(playFromBeat);
        }

        IsRecording = true;
        StatusText = _localizationService["Status_Recording"] + " " + string.Join(", ", Tracks
            .Where(track => (track.IsAudioTrack && _audioRecordings.Any(session => ReferenceEquals(session.Track, track.Runtime))) || (isRecordingMidi && ReferenceEquals(track, recordTarget)))
            .Select(track => track.Name));
        if (!_playbackEngine.IsPlaying)
        {
            _playbackEngine.PlayWithCountIn(countInBars);
        }
    }

    private void FinishRecording()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        double stopBeat = _playbackEngine.EstimateAudiblePositionBeats();
        MidiClipDefinition? recordedClip = _noteRecorder.IsRecording ? _noteRecorder.Finish(stopBeat, TempoTrack.MeterMap, _localizationService["Clip_RecordingName"]) : null;
        _playbackEngine.StopsAtSongEnd = true;
        _playbackEngine.SetRecordingWindow(null, null);
        _retrospectiveRecorder.Clear();
        IsRecording = false;
        int audioClipCount = FinishAudioRecordings();
        TrackViewModel? recordTarget = Volatile.Read(ref _liveInputTrack);
        if (recordedClip is null || recordTarget is null || !recordTarget.IsInstrumentTrack)
        {
            StatusText = audioClipCount > 0
                ? string.Format(_localizationService.CurrentCulture, _localizationService["Status_RecordedAudio"], audioClipCount)
                : _localizationService["Status_RecordingEmpty"];
            return;
        }

        ClipViewModel recordedClipViewModel = recordTarget.AddClip(recordedClip, "Edit_Record");
        Arrangement.SelectClip(recordedClipViewModel);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_RecordedNotes"], recordedClip.Notes.Count);
    }

    private bool _keepsRondoClip;

    private void Undo()
    {
        _rondo?.CommitPendingEdit();
        // Ein Schritt, der Spuren oder Routing betrifft, baut das Projekt neu auf: „bitte warten“ mit seinem Namen.
        using IDisposable busy = beginHistoryBusy("Busy_Undo", UndoHistory.NextUndoDescriptionKey);
        string? undoneDescriptionKey = UndoHistory.Undo();
        if (undoneDescriptionKey is not null)
        {
            StatusText = _localizationService["Status_Undone"] + " " + _localizationService[undoneDescriptionKey];
        }
    }

    private void Redo()
    {
        _rondo?.CommitPendingEdit();
        using IDisposable busy = beginHistoryBusy("Busy_Redo", UndoHistory.NextRedoDescriptionKey);
        string? redoneDescriptionKey = UndoHistory.Redo();
        if (redoneDescriptionKey is not null)
        {
            StatusText = _localizationService["Status_Redone"] + " " + _localizationService[redoneDescriptionKey];
        }
    }

    /// <summary>True, wenn die Piano-Roll gerade zu sehen ist (Vollbild oder Dock unter dem Arrangement).</summary>
    private bool IsPianoRollShown => _activeView == WorkspaceView.PianoRoll
        || (_activeView == WorkspaceView.Arrangement && IsDockVisible && _activeDockTab == DockTab.PianoRoll);

    /// <summary>
    /// Bietet den im Arrangement gewählten MIDI-Clip in der Piano-Roll zur Bearbeitung an: beim Wechsel zur Piano-Roll und,
    /// solange sie sichtbar ist, bei jeder neuen Auswahl. Audio-Clips bleiben im Inspektor.
    /// </summary>
    private void ShowSelectedClipInPianoRoll(bool fallBackToSelectedTrack = false)
    {
        if (Arrangement.SelectedClip is { IsAudio: false } selectedClip)
        {
            if (!ReferenceEquals(PianoRoll.Clip, selectedClip))
            {
                PianoRoll.Open(selectedClip.Track, selectedClip, _project);
            }

            return;
        }

        // Beim Wechsel in den Editor ohne gewählten Clip (Menü, Tastenkürzel): ein Clip der gewählten Spur wird gewählt
        // (unter der Abspielposition, sonst der erste) – damit erscheint auch der Reiter.
        if (fallBackToSelectedTrack && _selectedTrack is { } track)
        {
            double playheadBeat = _playbackEngine?.PositionBeats ?? 0.0;
            ClipViewModel? clip = track.Clips.Where(candidate => !candidate.IsAudio)
                .OrderBy(candidate => candidate.StartBeat <= playheadBeat && playheadBeat < candidate.StartBeat + candidate.LengthBeats ? 0 : 1)
                .ThenBy(candidate => candidate.StartBeat)
                .FirstOrDefault();
            if (clip is not null)
            {
                Arrangement.SelectClip(clip);
                if (!ReferenceEquals(PianoRoll.Clip, clip))
                {
                    PianoRoll.Open(track, clip, _project);
                }
            }
        }
    }

    // True, wenn ein Noten-Clip gewählt ist (oder für die gewählte Spur gewählt werden konnte) und im Editor offen ist.
    private bool EnsureEditorClip()
    {
        // Ein Launcher-Clip im Editor bleibt dort, solange kein Arrangement-Clip gewählt wird.
        if (PianoRoll.IsLauncherClip && Arrangement.SelectedClip is null)
        {
            return true;
        }

        // Audio-Clip gewählt: An der Stelle der Piano-Rolle steht der Audio-Editor.
        if (Arrangement.SelectedClip is { IsAudio: true })
        {
            return true;
        }

        ShowSelectedClipInPianoRoll(fallBackToSelectedTrack: true);
        return IsEditorTabVisible;
    }

    // Auswahl weg (oder Audio-Clip): Reiter verschwindet, eine offene Editor-Ansicht macht Platz.
    private void OnSelectedClipChangedForEditorTab()
    {
        raiseEditorTabChanged();
        if (IsEditorTabVisible)
        {
            // Wechsel auf einen Audio-Clip bei offenem Editor: Löschen usw. gelten jetzt dem Clip, nicht den Noten des vorigen.
            if (Arrangement.SelectedClip is { IsAudio: true } && EditFocus == EditFocus.PianoRoll)
            {
                EditFocus = EditFocus.Arrangement;
            }

            return;
        }

        if (_activeView == WorkspaceView.PianoRoll)
        {
            ActiveView = WorkspaceView.Arrangement;
        }

        if (_activeDockTab == DockTab.PianoRoll)
        {
            ActiveDockTab = DockTab.DeviceChain;
        }
    }

    private void ShowEditor()
    {
        ShowSelectedClipInPianoRoll();

        if (PianoRoll.HasClip || AudioEditor.IsActive)
        {
            ActiveView = WorkspaceView.PianoRoll;
        }
        else
        {
            StatusText = _localizationService["Status_OpenClipHint"];
        }
    }

    private void OnTrackClipsEdited(object? sender, EventArgs eventArguments)
    {
        if (ReferenceEquals(sender, PianoRoll.Track) && PianoRoll.Clip?.Definition.DrumLanes is not null)
        {
            // Der Clip wurde im Arrangement länger oder kürzer: Die Wiederholungen im offenen Drum-Editor folgen.
            PianoRoll.SyncNotes();
        }

        Arrangement.RefreshProjectLength(_project);
        if (sender is TrackViewModel track)
        {
            MakeLiveNow(track);
            OnAudioTrackClipsEdited(track);
            RondoConductor.Update();
            _rondo?.RefreshClip();
        }
    }

    /// <summary>
    /// Schaltet einen Bus einer AF-Pads-Spur als eigenen Mixer-Kanal ein oder aus (eine Audiospur mit dem Bus als
    /// Quelle direkt hinter der Spur); das Projekt wird neu aufgebaut.
    /// </summary>
    public void SetPadsBusChannel(TrackViewModel track, int busIndex, bool isSeparate)
    {
        ArgumentNullException.ThrowIfNull(track);
        int trackIndex = Tracks.IndexOf(track);
        if (trackIndex < 0)
        {
            return;
        }

        TrackDefinition definition = _project.Tracks[trackIndex];
        string name = string.Format(CultureInfo.CurrentCulture, _localizationService["Pads_BusChannelName"], definition.Name, busIndex + 1);
        Instruments.PadsEditorViewModel? openEditor = InstrumentEditors.FirstOrDefault(editor => ReferenceEquals(editor.Track, track))?.PadsEditor;
        (Instruments.PadsEditorPage Page, int Bank, int Pad)? view = openEditor is null ? null : (openEditor.Page, openEditor.SelectedBank, openEditor.SelectedPadIndex);
        if (Instruments.PadsBusChannels.NeedsChange(_project, definition, busIndex, isSeparate))
        {
            ChangeStructure("Edit_PadsBusChannel", () => Instruments.PadsBusChannels.Set(_project, definition, busIndex, isSeparate, name), () => trackIndex);

            // Der Neuaufbau öffnet das Fenster neu: dieselbe Seite, Bank und dasselbe Pad wie vorher zeigen.
            if (view is { } shown && trackIndex < Tracks.Count
                && InstrumentEditors.FirstOrDefault(editor => ReferenceEquals(editor.Track, Tracks[trackIndex]))?.PadsEditor is { } reopened)
            {
                reopened.Page = shown.Page;
                reopened.SelectedPadIndex = shown.Pad;
                reopened.SelectedBank = shown.Bank;
            }
        }
    }

    // Mit einer Spur von AF Pads hält die Engine die letzten 60 Sekunden von Eingang und Summe für die
    // Rückblick-Aufnahme im Speicher.
    private void UpdatePadsCapture()
    {
        if (_project.Tracks.Any(track => track.InstrumentKind == InstrumentKind.Pads))
        {
            _playbackEngine?.EnablePadsCapture();
        }
    }

    private void OnTrackSoundChanged(object? sender, EventArgs eventArguments)
    {
        UpdatePadsCapture();
        if (sender is TrackViewModel track)
        {
            track.SoundMenu = BuildSoundMenu(track);
            track.HeaderMenu = BuildTrackHeaderMenu(track);
            if (track.HasLoadProblem)
            {
                StatusText = track.Name + ": " + track.LoadProblemText;
            }
        }
    }

    private List<MenuEntryViewModel> BuildSoundMenu(TrackViewModel track)
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        TrackSoundState currentSound = track.SoundState;
        List<MenuEntryViewModel> menuEntries = [];
        IReadOnlyList<InstrumentPresetInfo> presets = InstrumentCatalog.PresetsFor(track.InstrumentKind);
        MenuEntryViewModel PresetEntry(InstrumentPresetInfo preset)
        {
            TrackSoundState presetSound = new(track.InstrumentKind, preset.Identifier, string.Empty, string.Empty, 0);
            bool isCurrent = currentSound.PresetIdentifier == preset.Identifier && string.IsNullOrEmpty(currentSound.InstrumentData);
            return MenuEntryViewModel.Item(preset.Name.ForCulture(culture), new RelayCommand(() => _ = track.ApplySoundAsync(presetSound, "Edit_ChangeSound")), isCurrent);
        }

        if (presets.Any(preset => preset.Category is not null))
        {
            // Viele Presets: je Kategorie ein Untermenü, in der Reihenfolge des Katalogs; die DX7-ROM-Bänke gemeinsam darunter.
            List<MenuEntryViewModel> romBanks = [];
            bool romContainsCurrent = false;
            foreach (IGrouping<string, InstrumentPresetInfo> group in presets.GroupBy(preset => preset.Category ?? string.Empty))
            {
                bool containsCurrent = group.Any(preset => currentSound.PresetIdentifier == preset.Identifier && string.IsNullOrEmpty(currentSound.InstrumentData));
                MenuEntryViewModel submenu = MenuEntryViewModel.Submenu((containsCurrent ? "● " : string.Empty) + group.Key, [.. group.Select(PresetEntry)]);
                if (group.Key.StartsWith("ROM ", StringComparison.Ordinal))
                {
                    romBanks.Add(submenu);
                    romContainsCurrent |= containsCurrent;
                }
                else
                {
                    menuEntries.Add(submenu);
                }
            }

            if (romBanks.Count > 0)
            {
                menuEntries.Add(MenuEntryViewModel.Submenu((romContainsCurrent ? "● " : string.Empty) + _localizationService["Sound_Dx7RomBanks"], romBanks));
            }
        }
        else
        {
            menuEntries.AddRange(presets.Select(PresetEntry));
        }

        Instruments.UserPresetLibrary? ownLibrary = track.InstrumentKind switch
        {
            InstrumentKind.FmSynth => FmPresetLibrary,
            InstrumentKind.MonoSynth => MonoPresetLibrary,
            InstrumentKind.Organ => OrganPresetLibrary,
            InstrumentKind.Keys => KeysPresetLibrary,
            InstrumentKind.Wavetable => WavePresetLibrary,
            InstrumentKind.Poly => PolyPresetLibrary,
            InstrumentKind.Supersaw => SawPresetLibrary,
            InstrumentKind.Rack => RackPresetLibrary,
            InstrumentKind.Swarm => SwarmPresetLibrary,
            InstrumentKind.Materia => MateriaPresetLibrary,
            InstrumentKind.Vector => VectorPresetLibrary,
            InstrumentKind.Nebula => NebulaPresetLibrary,
            InstrumentKind.Prisma => PrismaPresetLibrary,
            InstrumentKind.Pads => PadsPresetLibrary,
            InstrumentKind.Sampler => SamplerPresetLibrary,
            _ => null,
        };
        if (ownLibrary is not null && ownLibrary.Presets.Count > 0)
        {
            // Eigene Presets (Dokumente\AF.MIXER\Presets\FM bzw. \Analog), je Kategorie ein Untermenü.
            List<MenuEntryViewModel> ownEntries = [];
            InstrumentKind ownKind = track.InstrumentKind;
            foreach (IGrouping<string, Instruments.UserPreset> group in ownLibrary.Presets.GroupBy(preset => preset.Category))
            {
                MenuEntryViewModel[] entries = [.. group.Select(preset => MenuEntryViewModel.Item(
                    preset.Name,
                    new RelayCommand(() => _ = track.ApplySoundAsync(new TrackSoundState(ownKind, preset.Identifier, preset.Data, string.Empty, 0), "Edit_LoadSound")),
                    currentSound.PresetIdentifier == preset.Identifier))];
                if (group.Key.Length == 0)
                {
                    ownEntries.AddRange(entries);
                }
                else
                {
                    ownEntries.Add(MenuEntryViewModel.Submenu(group.Key, entries));
                }
            }

            bool containsCurrent = ownLibrary.Find(currentSound.PresetIdentifier) is not null;
            menuEntries.Insert(0, MenuEntryViewModel.Submenu((containsCurrent ? "● " : string.Empty) + _localizationService["FmPresets_Own"], ownEntries));
        }

        SoundFileKind soundFileKind = InstrumentCatalog.Info(track.InstrumentKind).SoundFileKind;
        if (soundFileKind != SoundFileKind.None)
        {
            if (menuEntries.Count > 0)
            {
                menuEntries.Add(MenuEntryViewModel.Separator());
            }

            string loadTitleKey = soundFileKind == SoundFileKind.Dx7Sysex ? "Sound_LoadSysex" : "Sound_LoadSampleLibrary";
            menuEntries.Add(MenuEntryViewModel.Item(_localizationService[loadTitleKey], new RelayCommand(() => _ = LoadSoundFileAsync(track))));
        }

        List<MenuEntryViewModel> instrumentEntries = [.. InstrumentCatalog.Kinds.Select(kindInfo => MenuEntryViewModel.Item(
            kindInfo.Name.ForCulture(culture),
            new RelayCommand(() => ChangeInstrument(track, kindInfo)),
            kindInfo.Kind == track.InstrumentKind))];
        // Instrument-Plugins (VST3/CLAP) gleich hier zum Wechseln, nach Hersteller.
        IReadOnlyList<MenuEntryViewModel> pluginInstruments = PluginInstrumentEntries(plugin => AddPluginToTrack(plugin, track));
        if (pluginInstruments.Count > 0)
        {
            instrumentEntries.Add(MenuEntryViewModel.Separator());
            instrumentEntries.Add(MenuEntryViewModel.Submenu(_localizationService["Plugins_InstrumentMenu"], pluginInstruments));
        }

        menuEntries.Add(MenuEntryViewModel.Separator());
        menuEntries.Add(MenuEntryViewModel.Submenu(_localizationService["Sound_ChangeInstrument"], instrumentEntries));
        menuEntries.Add(MenuEntryViewModel.Separator());
        menuEntries.Add(MenuEntryViewModel.Item(_localizationService["Track_Delete"], new RelayCommand(() => DeleteTrack(track))));
        return menuEntries;
    }

    private void RefreshFmSoundMenus()
    {
        foreach (TrackViewModel track in Tracks.Where(track => track.InstrumentKind is InstrumentKind.FmSynth or InstrumentKind.MonoSynth))
        {
            track.SoundMenu = BuildSoundMenu(track);
        }
    }

    private void ChangeInstrument(TrackViewModel track, InstrumentKindInfo kindInfo)
    {
        if (kindInfo.Kind == track.InstrumentKind)
        {
            return;
        }

        TrackSoundState newSound = new(kindInfo.Kind, kindInfo.DefaultPresetIdentifier, string.Empty, string.Empty, 0);
        _ = ChangeInstrumentAsync(track, newSound);
    }

    private async Task ChangeInstrumentAsync(TrackViewModel track, TrackSoundState newSound)
    {
        await track.ApplySoundAsync(newSound, "Edit_ChangeInstrument").ConfigureAwait(true);
        if (newSound.Kind == InstrumentKind.Sampler)
        {
            await LoadSoundFileAsync(track).ConfigureAwait(true);
        }
    }

    private async Task LoadDx7VoiceAsync(TrackViewModel track, string sysexFilePath)
    {
        Dx7Sysex.ReadResult readResult = await Task.Run(() => Dx7Sysex.ReadFile(sysexFilePath)).ConfigureAwait(true);
        if (readResult.Voices.Count == 0)
        {
            StatusText = _localizationService["Sound_NoDx7Voices"];
            return;
        }

        int voiceIndex = 0;
        if (readResult.Voices.Count > 1)
        {
            List<string> voiceNames = [.. readResult.Voices.Select((voice, index) => $"{index + 1:00}  {voice.Name}")];
            if (_dialogService.ShowItemPicker(Path.GetFileName(sysexFilePath), voiceNames, 0) is not int pickedIndex)
            {
                return;
            }

            voiceIndex = pickedIndex;
        }

        Dx7VoiceData pickedVoice = readResult.Voices[voiceIndex];
        TrackSoundState newSound = new(InstrumentKind.FmSynth, "syx", InstrumentCatalog.EncodeFmPatch(FmPatch.FromDx7(pickedVoice)), string.Empty, 0);
        await track.ApplySoundAsync(newSound, "Edit_LoadSound").ConfigureAwait(true);
        StatusText = _localizationService["Status_SoundLoaded"] + " " + pickedVoice.Name
            + (readResult.HasChecksumErrors ? " " + _localizationService["Sound_ChecksumWarning"] : string.Empty);
    }

    private async Task LoadSampleLibraryAsync(TrackViewModel track, string libraryFilePath)
    {
        StatusText = _localizationService["Status_LoadingSound"] + " " + Path.GetFileName(libraryFilePath);
        SampleLibrary library = await Task.Run(() => SampleLibraryCache.Get(libraryFilePath)).ConfigureAwait(true);
        DiagnosticsLog.Write("load: library read, presets " + library.Presets.Count.ToString(CultureInfo.InvariantCulture));
        int presetIndex = 0;
        if (library.Presets.Count > 1)
        {
            List<string> presetNames = [.. library.Presets.Select(preset => preset.ToString())];
            if (_dialogService.ShowItemPicker(library.Name, presetNames, 0) is not int pickedIndex)
            {
                return;
            }

            presetIndex = pickedIndex;
        }

        TrackSoundState newSound = new(InstrumentKind.Sampler, string.Empty, string.Empty, libraryFilePath, presetIndex);
        DiagnosticsLog.Write("load: apply sound");
        await track.ApplySoundAsync(newSound, "Edit_LoadSound").ConfigureAwait(true);
        DiagnosticsLog.Write("load: sound applied");
        if (!track.HasLoadProblem)
        {
            StatusText = _localizationService["Status_SoundLoaded"] + " " + library.Presets[Math.Min(presetIndex, library.Presets.Count - 1)].Name;
        }
    }

    // „Neu“ öffnet den Assistenten (Name, Arbeitsverzeichnis, Tempo, Taktart, Tonart, Vorlage).
    private void CreateNewProject() => StartPage.Open();

    /// <summary>Leeres Projekt mit Klavierspur ohne Assistent (Tests, Notfall).</summary>
    public void CreateEmptyProject()
    {
        ProjectDocument newProject = new()
        {
            Name = _localizationService["Project_UntitledName"],
            Tracks =
            [
                new TrackDefinition
                {
                    Name = InstrumentCatalog.Info(InstrumentKind.Keys).Name.ForCulture(_localizationService.CurrentCulture),
                    InstrumentKind = InstrumentKind.Keys,
                    PresetIdentifier = InstrumentCatalog.Info(InstrumentKind.Keys).DefaultPresetIdentifier,
                    ColorToken = InstrumentCatalog.Info(InstrumentKind.Keys).DefaultColorToken,
                },
            ],
        };
        LoadProject(newProject, projectFilePath: null);
    }

    private void RebuildProjectKeepingView(int trackIndexToSelect)
    {
        long rebuildStart = System.Diagnostics.Stopwatch.GetTimestamp();
        using Model.SlowStepScope _ = new("RebuildProjectKeepingView", rebuildStart);
        using IDisposable busy = BeginBusy(_localizationService["Busy_RebuildingTitle"], _localizationService["Busy_RebuildingDetail"]);
        WorkspaceView previousView = _activeView == WorkspaceView.PianoRoll ? WorkspaceView.Arrangement : _activeView;
        double previousPositionBeats = _playbackEngine?.PositionBeats ?? 0.0;
        FreezeBeforePlainRebuild();
        _keepHistoryOnLoad = true;
        LoadProject(_project, _projectFilePath);
        _playbackEngine?.SeekToBeat(previousPositionBeats);
        ActiveView = previousView;
        if (trackIndexToSelect >= 0 && trackIndexToSelect < Tracks.Count)
        {
            SelectTrack(Tracks[trackIndexToSelect]);
        }
    }

    private void RefreshMidiInputs()
    {
        IReadOnlyList<string> openDeviceNames;
        try
        {
            openDeviceNames = _midiInputService.RefreshAndOpenAllDevices();
        }
        catch (Exception exception) when (exception is InvalidOperationException or COMException or ExternalException)
        {
            openDeviceNames = [];
            StatusText = _localizationService["Status_MidiError"] + " " + exception.Message;
        }

        _midiDeviceNames = openDeviceNames;
        Midi.MidiDeviceNames.KnownInputs = openDeviceNames;
        OnPropertyChanged(nameof(MidiDeviceNames));
        MidiInputSummary = openDeviceNames.Count == 0
            ? _localizationService["Midi_NoDevices"]
            : "MIDI: " + string.Join(", ", openDeviceNames);
        OnPropertyChanged(nameof(MidiInputSummary));
    }

    private void OnTrackInputRoutingChanged(object? sender, EventArgs eventArguments)
    {
        if (sender is TrackViewModel track && track.IsRecordArmed)
        {
            // Einstieg: immer nur eine Spur aufnahmebereit; die eingeschaltete wird gewählt (dorthin geht die Aufnahme).
            if (Complexity.Arrangement.IsBeginner)
            {
                ArmOnly(track);
                if (!ReferenceEquals(_selectedTrack, track))
                {
                    SelectTrack(track);
                }
            }

            MakeLiveNow(track);
        }

        RefreshInputRouting();
        SyncRecordingSources();
    }

    // Schaltet alle Spuren außer <paramref name="keep"/> aus der Aufnahmebereitschaft (Einstieg: nur eine Spur).
    private void ArmOnly(TrackViewModel? keep)
    {
        foreach (TrackViewModel other in Tracks.Where(other => other.IsRecordArmed && !ReferenceEquals(other, keep)).ToList())
        {
            other.IsRecordArmed = false;
        }
    }

    // Live-MIDI geht an alle aufnahmebereiten Spuren, ohne solche an die gewählte; aufgenommen wird auf die erste.
    // Im Einstieg geht es an die Aufnahmespur (die gewählte), damit Spielen und Aufnehmen dieselbe Spur meinen.
    private void RefreshInputRouting()
    {
        TrackViewModel[] armedTracks = [.. Tracks.Where(track => track.IsRecordArmed)];
        TrackViewModel[] targets = Complexity.Arrangement.IsBeginner && RecordTargetTrack is { } beginnerTarget
            ? [beginnerTarget]
            : armedTracks.Length > 0 ? armedTracks : _selectedTrack is null ? [] : [_selectedTrack];
        Volatile.Write(ref _liveInputTargets, targets);
        Volatile.Write(ref _liveInputTrack, RecordTargetTrack);
        OnPropertyChanged(nameof(RecordTargetTrack));
    }

    private void ShowTrackDevices(TrackViewModel? track)
    {
        if (track is null)
        {
            return;
        }

        SelectTrack(track);
        ShowDeviceTarget(_devices?.TargetFor(track));
    }

    /// <summary>
    /// Wählt einen Bus oder den Master im Mixer (Klick auf seinen Kanalzug): Die Geräte-Kette zeigt seine Effekte, so
    /// wie sie bei einem Klick auf einen Spur-Kanalzug die Geräte der Spur zeigt. Die Ansicht wechselt nicht.
    /// </summary>
    /// <returns>False, wenn es das Ziel nicht (mehr) gibt.</returns>
    public bool SelectMixerChannel(DeviceTargetViewModel? target)
    {
        if (_devices is null || target is null)
        {
            return false;
        }

        // Die Liste der Ziele wird beim Umbau neu aufgebaut: ein Kanalzug kann noch das alte Ziel halten.
        DeviceTargetViewModel? current = _devices.Targets.FirstOrDefault(candidate => ReferenceEquals(candidate, target))
            ?? (target.ChannelKey.Length > 0 ? _devices.Targets.FirstOrDefault(candidate => string.Equals(candidate.ChannelKey, target.ChannelKey, StringComparison.Ordinal)) : null);
        if (current is null)
        {
            return false;
        }

        _devices.SelectedTarget = current;
        if (current.ChannelKey.Length > 0)
        {
            // Die Automation unter dem Mixer zeigt denselben Kanal wie die Geräte-Kette, auch Busse und Master.
            _automationView?.SelectChannel(current.ChannelKey);
        }

        return true;
    }

    private void ShowDeviceTarget(DeviceTargetViewModel? target)
    {
        if (_devices is null || target is null)
        {
            return;
        }

        _devices.SelectedTarget = target;
        if ((_activeView == WorkspaceView.Mixer && IsMixerDeviceChainVisible) || IsMixerWindowActive)
        {
            // Im Mixer (Vollbild oder eigenes Fenster) steht die Geräte-Kette direkt darunter: dort bleiben.
            MixerWindowTab = DockTab.DeviceChain;
            EditFocus = EditFocus.DeviceChain;
        }
        else if (AreTrackDetailsAvailable)
        {
            ShowDockTab(DockTab.DeviceChain);
        }
    }

    private void OnDeviceChainChanged(object? sender, DeviceTargetViewModel target)
    {
        foreach (ReturnBusChannelViewModel returnBus in ReturnBuses.Where(returnBus => ReferenceEquals(returnBus.DeviceTarget, target)))
        {
            returnBus.Refresh();
        }
    }

    private async Task ExportAudioAsync()
    {
        if (IsExporting)
        {
            return;
        }

        string exportFolder = Projects.ProjectFolders.ExportFolder(_project, _projectFilePath)
                              ?? Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        ExportViewModel exportDialog = new(_project, _settings.Export, exportFolder, _localizationService, _fileDialogService, _systemAudioEncoder);
        if (!_dialogService.ShowExport(exportDialog))
        {
            return;
        }

        exportDialog.StoreTo(_settings.Export);
        SaveSettings();
        await RunExportAsync(exportDialog.Options(), exportDialog.OutputFolder.Trim(), exportDialog.FileName.Trim(), exportDialog.ResolveEncoder()).ConfigureAwait(true);
    }

    /// <summary>Exportiert mit fertigen Einstellungen (Dialog, Tests).</summary>
    internal async Task RunExportAsync(AudioExportOptions options, string outputFolder, string fileName, IAudioEncoder? encoder)
    {
        _rondo?.CommitPendingEdit();
        RondoConductor.UpdateIfNeeded();

        // Momentaufnahme: Während des Exports darf weiter bearbeitet und abgespielt werden.
        ProjectDocument projectSnapshot = ProjectSerializer.FromJson(ProjectSerializer.ToJson(_project));
        using CancellationTokenSource exportCancellation = new();
        _exportCancellation = exportCancellation;
        IsExporting = true;
        ExportProgress = 0.0;
        StatusText = _localizationService["Status_Exporting"];
        Progress<double> exportProgressReporter = new(progressValue => ExportProgress = progressValue);
        try
        {
            AudioExportResult result = await Task.Run(
                () => ProjectExporter.Export(projectSnapshot, outputFolder, fileName, options, encoder, exportProgressReporter, ResolveAudioPath, cancellationToken: exportCancellation.Token),
                exportCancellation.Token).ConfigureAwait(true);
            MarkExported();
            LastExportResult = result;
            StatusText = ExportStatusText(result);
        }
        catch (OperationCanceledException)
        {
            StatusText = _localizationService["Status_ExportCancelled"];
        }
        catch (Exception exportException) when (exportException is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            StatusText = _localizationService["Status_ExportFailed"] + " " + exportException.Message;
        }
        finally
        {
            _exportCancellation = null;
            IsExporting = false;
        }
    }

    /// <summary>Ergebnis des letzten Exports (Dateien mit Lautheit).</summary>
    public AudioExportResult? LastExportResult { get; private set; }

    private string ExportStatusText(AudioExportResult result)
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        if (result.Files.Count == 1)
        {
            ExportedAudioFile file = result.Files[0];
            return string.Format(
                culture,
                _localizationService["Status_ExportedLoudness"],
                Path.GetFileName(file.FilePath),
                file.Duration.ToString(@"m\:ss", culture),
                file.IntegratedLufs.ToString("0.0", culture),
                file.TruePeakDecibels.ToString("0.0", culture));
        }

        return string.Format(culture, _localizationService["Status_ExportedFiles"], result.Files.Count, Path.GetDirectoryName(result.Files[0].FilePath));
    }

    private static void TryDeleteFile(string filePath)
    {
        try
        {
            File.Delete(filePath);
        }
        catch (Exception deleteException) when (deleteException is IOException or UnauthorizedAccessException)
        {
            // Unvollständige Datei bleibt liegen – kein Grund, den Abbruch scheitern zu lassen.
        }
    }

    private void RaiseLocalizedPropertiesChanged()
    {
        RebuildMainMenu();
        if (_isHistoryOpen)
        {
            History.RefreshTexts();
        }

        OnPropertyChanged(nameof(EditorViewTitle));
        OnPropertyChanged(nameof(ThemeModeText));
        OnPropertyChanged(nameof(AddTrackMenu));
        OnPropertyChanged(nameof(AddInstrumentMenu));
        OnPropertyChanged(nameof(AddLoopMenu));
        _devices?.RefreshLocalization();
        RefreshInstrumentEditorTexts();
        foreach (ReturnBusChannelViewModel returnBus in ReturnBuses)
        {
            returnBus.Refresh();
        }

        RefreshVcaGroups();
        RefreshMidiLearnMenu();
        foreach (TrackViewModel track in Tracks)
        {
            track.SoundMenu = BuildSoundMenu(track);
            track.HeaderMenu = BuildTrackHeaderMenu(track);
        }

        OnPropertyChanged(nameof(LanguageToggleLabel));
        OnPropertyChanged(nameof(KeyText));
        SyncVirtualKeyboard();
        OnPropertyChanged(nameof(TempoText));
    }
}
