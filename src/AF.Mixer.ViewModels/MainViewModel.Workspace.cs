using System.Collections.ObjectModel;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Reiter des Docks unter dem Arrangement (Stufen Standard und Experte).</summary>
public enum DockTab
{
    /// <summary>Kanalzüge (kompakt).</summary>
    Mixer,

    /// <summary>Geräte-Kette der gewählten Spur (Instrument, Arpeggiator, Effekte).</summary>
    DeviceChain,

    /// <summary>Piano-Roll des gewählten Clips.</summary>
    PianoRoll,

    /// <summary>Automation (Experte).</summary>
    Automation,

    /// <summary>Routing (Experte).</summary>
    Routing,
}

/// <summary>Bereich, auf den sich Bearbeiten-Befehle (Löschen, Duplizieren, Zoom) beziehen.</summary>
public enum EditFocus
{
    /// <summary>Clips im Arrangement.</summary>
    Arrangement,

    /// <summary>Noten in der Piano-Roll (Dock oder Vollbild).</summary>
    PianoRoll,

    /// <summary>Geräte-Kette.</summary>
    DeviceChain,
}

/// <summary>Last eines Audio-Threads (Expertenanzeige „Last je Kern“).</summary>
public sealed class CoreLoadViewModel : ObservableObject
{
    private double _load;

    internal CoreLoadViewModel(int index) => Index = index;

    /// <summary>Nummer des Threads (1 = Audio-Thread des Treibers).</summary>
    public int Index { get; }

    /// <summary>Last 0 … 1.</summary>
    public double Load
    {
        get => _load;
        internal set
        {
            if (SetProperty(ref _load, value))
            {
                OnPropertyChanged(nameof(LoadText));
            }
        }
    }

    /// <summary>Last als Text.</summary>
    public string LoadText => (_load * 100.0).ToString("0", CultureInfo.InvariantCulture) + " %";
}

/// <summary>
/// Arbeitsplatz nach Richtung A: Bedienstufen je Bereich, Dock mit Reitern, Seitenleisten, Schleife,
/// Anzeige von Zeit, Taktart und Rechenlast. Die Oberfläche richtet sich ausschließlich nach diesen Werten.
/// </summary>
public sealed partial class MainViewModel
{
    private const double DefaultStandardDockHeight = 232.0;
    private const double DefaultExpertDockHeight = 286.0;
    private const double MinimumDockHeight = 140.0;
    private const double DefaultSimpleMixHeight = 260.0;
    private const double MinimumSimpleMixHeight = 170.0;
    private const double DefaultMixerDeviceChainHeight = 270.0;
    // Keine feste Obergrenze: das Ziehen begrenzt allein der Platz (die Ansicht darüber behält ihre Mindesthöhe).
    private const double MaximumDockHeight = 10_000.0;
    private const int PerformanceRefreshFrames = 15;

    private readonly ISettingsStore _settingsStore;
    private AppSettings _settings;
    private DockTab _activeDockTab = DockTab.Mixer;
    private EditFocus _editFocus = EditFocus.Arrangement;
    private WorkspaceView _viewBeforeSettings = WorkspaceView.Arrangement;
    private string _timeText = "0:00.000";
    private string _songLengthText = "0:00.000";
    private string _songTracksText = string.Empty;
    private string _songFactsText = string.Empty;
    private double _dspLoad;
    private double _dspPeakLoad;
    private int _dropoutCount;
    private int _performanceFrameCounter;
    private long[] _previousBusyTicks = [];
    private long[] _busyTicksScratch = [];
    private bool _hasUnsavedChanges;
    private bool _isAutosaving;
    private bool _wasMasterClipping;
    private long _lastSaveTimestamp = Stopwatch.GetTimestamp();
    private long _previousBusyTimestamp;

    /// <summary>Inspektor (linke Seite) für die gewählte Spur.</summary>
    public InspectorViewModel Inspector { get; private set; } = null!;

    /// <summary>Browser (rechte Seite): Klänge und Dateien.</summary>
    public BrowserViewModel Browser { get; private set; } = null!;

    /// <summary>Einstellungsseite.</summary>
    public SettingsPageViewModel SettingsPage { get; private set; } = null!;

    /// <summary>Befehlssuche (Strg+K).</summary>
    public CommandPaletteViewModel CommandPalette { get; private set; } = null!;

    /// <summary>Mix-Check und Schnappschüsse (Mixer im Vollbild).</summary>
    public MixCheckViewModel MixCheck { get; private set; } = null!;

    /// <summary>Pfad der Einstellungsdatei (leer, wenn nur im Speicher).</summary>
    public string SettingsFilePath => _settingsStore is JsonFileSettingsStore ? JsonFileSettingsStore.DefaultFilePath : string.Empty;

    /// <summary>Ersteinrichtung.</summary>
    public FirstRunViewModel FirstRun { get; private set; } = null!;

    /// <summary>Der Master hat gerade zu übersteuern begonnen (Ansage für Screenreader, wenn eingeschaltet).</summary>
    public event EventHandler<string>? ClippingAnnounced;

    /// <summary>True, wenn das Projekt seit dem letzten Speichern geändert wurde.</summary>
    public bool HasUnsavedChanges => _hasUnsavedChanges;

    /// <summary>Darstellungs-Einstellungen geändert (Akzent, Größe, Schrift, Kontrast, Tooltips) – die Oberfläche wendet sie an.</summary>
    public event EventHandler? AppearanceSettingsChanged;

    /// <summary>Meldet geänderte Darstellungs-Einstellungen.</summary>
    public void RaiseAppearanceSettingsChanged() => AppearanceSettingsChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Öffnet beim ersten Start die Ersteinrichtung.</summary>
    public void OpenFirstRunIfNeeded()
    {
        if (!_settings.IsFirstRunCompleted)
        {
            FirstRun.Open();
        }
    }

    /// <summary>Fragt, ob alle Einstellungen zurückgesetzt werden sollen.</summary>
    public bool ConfirmResetSettings() => _dialogService.Confirm(_localizationService["Settings_ResetTitle"], _localizationService["Settings_ResetMessage"]);

    /// <summary>Setzt alle Einstellungen auf den Standard (die Ersteinrichtung gilt als erledigt).</summary>
    public void ResetSettings()
    {
        // Der Arbeitsordner bleibt: dort liegen die Projekte des Nutzers.
        _settings = new AppSettings { IsFirstRunCompleted = true, ProjectsFolder = _settings.ProjectsFolder };
        Complexity.LoadFrom(_settings);
        _settingsStore.Save(_settings);
        foreach (AppCommandDefinition definition in _commandsInOrder.ToList())
        {
            ReplaceDefinition(definition with { Shortcuts = DefaultShortcutsFor(definition.Identifier) });
        }

        OnPropertyChanged(nameof(KeyboardShortcuts));
        OnPropertyChanged(nameof(AppSettings));
        OnPropertyChanged(nameof(IsInspectorVisible));
        OnPropertyChanged(nameof(IsBrowserVisible));
        RaiseAppearanceSettingsChanged();
        raiseMixerDetachedChanged();
        raiseVisualizerDetachedChanged();
    }

    /// <summary>Entfernt das Kürzel eines Befehls.</summary>
    public void AssignShortcutNone(string identifier)
    {
        if (_commandsByIdentifier.TryGetValue(identifier, out AppCommandDefinition? definition))
        {
            ReplaceDefinition(definition with { Shortcuts = [] });
            _settings.ShortcutOverrides[identifier] = string.Empty;
            SaveSettings();
            OnPropertyChanged(nameof(KeyboardShortcuts));
            RebuildMainMenu();
        }
    }

    /// <summary>Engine für Vorhören und Testton (null ohne Projekt).</summary>
    public PlaybackEngine? PlaybackEngineForPreview => _playbackEngine;

    /// <summary>Bedienstufen je Bereich.</summary>
    public ComplexityProfile Complexity { get; } = new();

    /// <summary>Einstellungen der Anwendung (gelesen beim Start, gespeichert bei jeder Änderung).</summary>
    public AppSettings AppSettings => _settings;

    /// <summary>Stellung des Stufenschalters in der Kopfzeile: 0 … 2, −1 bei unterschiedlichen Stufen („Individuell“).</summary>
    public int HeaderLevelIndex
    {
        get => Complexity.UniformLevel is ComplexityLevel level ? (int)level : -1;
        set
        {
            if (value is >= 0 and <= 2)
            {
                Complexity.SetAll((ComplexityLevel)value);
            }
        }
    }

    /// <summary>True, wenn die Bereiche unterschiedlich eingestellt sind (Schalter zeigt „Individuell“).</summary>
    public bool IsIndividualLevel => Complexity.IsIndividual;

    /// <summary>Panorama und Solo im Mixer ab Standard.</summary>
    public bool ShowAdvancedChannelControls => Complexity.Mixer.IsAtLeastStandard;

    /// <summary>Zahlenwerte und Details (Arrangement-Bereich Experte).</summary>
    public bool ShowExpertDetails => Complexity.Arrangement.IsExpert;

    /// <summary>Aktiver Reiter des Docks.</summary>
    public DockTab ActiveDockTab
    {
        get => _activeDockTab;
        set
        {
            // Mixer, Geräte-Kette und Automation stehen im Mixer-Fenster: Hier bleibt der Editor (ohne Clip ausgeblendet).
            if (IsMixerDetached && value != DockTab.PianoRoll)
            {
                return;
            }

            if (value == DockTab.PianoRoll && !EnsureEditorClip())
            {
                return;
            }

            applyDockTab(value);
        }
    }

    private void applyDockTab(DockTab dockTab)
    {
        if (SetProperty(ref _activeDockTab, dockTab, nameof(ActiveDockTab)))
        {
            OnPropertyChanged(nameof(IsDockMixerActive));
            OnPropertyChanged(nameof(IsDockDeviceChainActive));
            OnPropertyChanged(nameof(IsDockPianoRollActive));
            RaiseMixingViewChanged();
            EditFocus = dockTab switch
            {
                // Im Audio-Editor gelten Löschen, Kopieren usw. dem Clip – nicht den Noten eines früheren Clips.
                DockTab.PianoRoll when Arrangement.SelectedClip is { IsAudio: true } => EditFocus.Arrangement,
                DockTab.PianoRoll => EditFocus.PianoRoll,
                DockTab.DeviceChain => EditFocus.DeviceChain,
                _ => EditFocus.Arrangement,
            };
            RebuildMainMenu();
        }
    }

    /// <summary>Dock zeigt den Mixer.</summary>
    public bool IsDockMixerActive => _activeDockTab == DockTab.Mixer;

    /// <summary>Dock zeigt die Geräte-Kette.</summary>
    public bool IsDockDeviceChainActive => _activeDockTab == DockTab.DeviceChain;

    /// <summary>Dock zeigt die Piano-Roll.</summary>
    public bool IsDockPianoRollActive => _activeDockTab == DockTab.PianoRoll;

    /// <summary>Dock mit Reitern (Standard, Experte); bei ausgelagertem Mixer nur, solange ein Clip gewählt ist (sein Editor).</summary>
    public bool IsDockVisible => !IsDockHidden && (IsMixerDetached ? IsEditorTabVisible : Complexity.Arrangement.IsAtLeastStandard);

    /// <summary>Film: Dock ausgeblendet.</summary>
    public bool IsDockHidden
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged(nameof(IsDockVisible));
        }
    }

    /// <summary>Einfacher Mix mit waagerechten Reglern und „Song exportieren“ (Einstieg).</summary>
    public bool IsSimpleMixVisible => Complexity.Arrangement.IsBeginner && !IsMixerDetached;

    /// <summary>Höhe des Docks (ziehbar, wird gespeichert).</summary>
    public double DockHeight
    {
        get => _settings.DockHeight > 0
            ? _settings.DockHeight
            : Complexity.Arrangement.IsExpert ? DefaultExpertDockHeight : DefaultStandardDockHeight;
        set
        {
            double clampedValue = Math.Clamp(value, MinimumDockHeight, MaximumDockHeight);
            if (Math.Abs(clampedValue - DockHeight) > 0.5)
            {
                _settings.DockHeight = clampedValue;
                OnPropertyChanged();
                SaveSettings();
            }
        }
    }

    /// <summary>Höhe des einfachen Mix im Einstieg (ziehbar, wird gespeichert; getrennt von der Dock-Höhe).</summary>
    public double SimpleMixHeight
    {
        get => _settings.SimpleMixHeight > 0 ? _settings.SimpleMixHeight : DefaultSimpleMixHeight;
        set
        {
            double clampedValue = Math.Clamp(value, MinimumSimpleMixHeight, MaximumDockHeight);
            if (Math.Abs(clampedValue - SimpleMixHeight) > 0.5)
            {
                _settings.SimpleMixHeight = clampedValue;
                OnPropertyChanged();
                SaveSettings();
            }
        }
    }

    /// <summary>Geräte-Kette der gewählten Spur unter dem Mixer (Vollbild); da, wo es auch die Geräte-Kette im Dock gibt.</summary>
    public bool IsMixerDeviceChainVisible => AreTrackDetailsAvailable;

    /// <summary>Höhe der Geräte-Kette unter dem Mixer (ziehbar, wird gespeichert).</summary>
    public double MixerDeviceChainHeight
    {
        get => _settings.MixerDeviceChainHeight > 0 ? _settings.MixerDeviceChainHeight : DefaultMixerDeviceChainHeight;
        set
        {
            double clampedValue = Math.Clamp(value, MinimumDockHeight, MaximumDockHeight);
            if (Math.Abs(clampedValue - MixerDeviceChainHeight) > 0.5)
            {
                _settings.MixerDeviceChainHeight = clampedValue;
                OnPropertyChanged();
                SaveSettings();
            }
        }
    }

    /// <summary>Bereich der Bearbeiten-Befehle.</summary>
    public EditFocus EditFocus
    {
        get => _editFocus;
        set
        {
            if (SetProperty(ref _editFocus, value))
            {
                RebuildMainMenu();
            }
        }
    }

    /// <summary>True, wenn Notenbefehle auf die Piano-Roll wirken (Vollbild oder Dock-Reiter mit Fokus).</summary>
    public bool IsPianoRollEditTarget => PianoRoll.HasClip
        // Steht dort gerade der Audio-Editor, hält die Piano-Roll noch einen früheren, unsichtbaren Clip: Er bleibt unberührt.
        && !IsAudioEditorShown
        && (_activeView == WorkspaceView.PianoRoll
            || (_activeView == WorkspaceView.Arrangement && IsDockVisible && _activeDockTab == DockTab.PianoRoll && _editFocus == EditFocus.PianoRoll));

    /// <summary>True, wenn an der Stelle der Piano-Roll der Audio-Editor zu sehen ist (Vollbild oder Dock-Reiter).</summary>
    public bool IsAudioEditorShown => AudioEditor is { IsActive: true } && IsPianoRollShown;

    /// <summary>True, wenn Clip-Befehle auf das Arrangement wirken.</summary>
    public bool IsArrangementEditTarget => _activeView == WorkspaceView.Arrangement && !IsPianoRollEditTarget;

    /// <summary>True, wenn die Geräte-Kette sichtbar ist (Dock-Reiter).</summary>
    public bool IsDeviceChainVisible => _activeView == WorkspaceView.DeviceChain
        || (_activeView == WorkspaceView.Arrangement && IsDockVisible && _activeDockTab == DockTab.DeviceChain);

    /// <summary>
    /// True, wenn die Gerätekarten irgendwo zu sehen sind – im Dock des Arrangements, im Vollbild der Geräte-Kette oder
    /// unter dem Mixer. Nur dann werden ihre Displays (Kurven, Pegelreduktion, wandernde Punkte) je Bild erneuert.
    /// </summary>
    public bool AreDeviceDisplaysVisible => IsDeviceChainVisible || (IsMixerVisible && IsMixerDeviceChainShown);

    /// <summary>Linke Seite (Inspektor) sichtbar.</summary>
    public bool IsInspectorVisible
    {
        get => _settings.IsInspectorVisible;
        set
        {
            if (_settings.IsInspectorVisible != value)
            {
                _settings.IsInspectorVisible = value;
                OnPropertyChanged();
                SaveSettings();
            }
        }
    }

    /// <summary>Rechte Seite (Browser, im Einstieg der Coach) sichtbar.</summary>
    public bool IsBrowserVisible
    {
        get => _settings.IsBrowserVisible;
        set
        {
            if (_settings.IsBrowserVisible != value)
            {
                _settings.IsBrowserVisible = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsBrowserPanelVisible));
                OnPropertyChanged(nameof(IsCoachPanelVisible));
                OnPropertyChanged(nameof(IsHistoryPanelVisible));
                SaveSettings();
            }
        }
    }

    /// <summary>Breite des Browsers (ziehbar, wird gespeichert; Experte schmaler als Standard).</summary>
    public double BrowserWidth
    {
        get => _settings.BrowserWidth > 0 ? _settings.BrowserWidth : Complexity.Browser.IsExpert ? 260.0 : 280.0;
        set
        {
            double clampedValue = Math.Clamp(value, 220.0, 560.0);
            if (Math.Abs(clampedValue - BrowserWidth) > 0.5)
            {
                _settings.BrowserWidth = clampedValue;
                OnPropertyChanged();
                SaveSettings();
            }
        }
    }

    /// <summary>Breite des Inspektors (ziehbar, wird gespeichert; Einstieg etwas breiter).</summary>
    public double InspectorWidth
    {
        get => _settings.InspectorWidth > 0 ? _settings.InspectorWidth : Complexity.Arrangement.IsBeginner ? 260.0 : 240.0;
        set
        {
            double clampedValue = Math.Clamp(value, 200.0, 520.0);
            if (Math.Abs(clampedValue - InspectorWidth) > 0.5)
            {
                _settings.InspectorWidth = clampedValue;
                OnPropertyChanged();
                SaveSettings();
            }
        }
    }

    /// <summary>Browser rechts (Standard, Experte).</summary>
    public bool IsBrowserPanelVisible => IsBrowserVisible && Complexity.Browser.IsAtLeastStandard && !_isCoachOpen && !_isHistoryOpen;

    /// <summary>Coach rechts (Browser-Bereich im Einstieg).</summary>
    public bool IsCoachPanelVisible => IsBrowserVisible && (Complexity.Browser.IsBeginner || _isCoachOpen) && !_isHistoryOpen;

    /// <summary>Zeigt einen Dock-Reiter (Parameter: <see cref="ViewModels.DockTab"/>).</summary>
    public IRelayCommand<DockTab> ShowDockTabCommand { get; private set; } = null!;

    /// <summary>Blendet den Inspektor ein oder aus.</summary>
    public IRelayCommand ToggleInspectorCommand { get; private set; } = null!;

    /// <summary>Blendet den Browser ein oder aus.</summary>
    public IRelayCommand ToggleBrowserCommand { get; private set; } = null!;

    /// <summary>Öffnet die Einstellungen.</summary>
    public IRelayCommand ShowSettingsCommand { get; private set; } = null!;

    /// <summary>Schließt die Einstellungen und kehrt zur vorherigen Ansicht zurück.</summary>
    public IRelayCommand CloseSettingsCommand { get; private set; } = null!;

    /// <summary>Schaltet die Wiedergabeschleife.</summary>
    public IRelayCommand ToggleLoopCommand { get; private set; } = null!;

    /// <summary>Setzt die Schleife auf den gewählten Clip oder Abschnitt.</summary>
    public IRelayCommand SetLoopToSelectionCommand { get; private set; } = null!;

    /// <summary>Setzt die Bedienstufe aller Bereiche (Parameter: <see cref="ComplexityLevel"/>).</summary>
    public IRelayCommand<ComplexityLevel> SetAllLevelsCommand { get; private set; } = null!;

    /// <summary>True, wenn die Einstellungen offen sind.</summary>
    public bool IsSettingsActive => _activeView == WorkspaceView.Settings;

    /// <summary>Ansichtsleiste (Arrangement · Mixer · Piano-Roll · Geräte-Kette · Automation · Routing) über dem Inhalt; nicht in den Einstellungen.</summary>
    public bool IsNavigationBarVisible => _activeView != WorkspaceView.Settings;

    /// <summary>Öffnet die Geräte-Kette im Vollbild.</summary>
    public IRelayCommand ShowDeviceChainFullscreenCommand { get; private set; } = null!;

    /// <summary>Schleife eingeschaltet.</summary>
    public bool IsLoopEnabled
    {
        get => _project.IsLoopEnabled;
        set
        {
            if (_project.IsLoopEnabled != value)
            {
                _project.IsLoopEnabled = value;
                EnsureLoopRange();
                ApplyLoopToEngine();
                OnPropertyChanged();
                RaiseLoopChanged();
            }
        }
    }

    /// <summary>Beginn der Schleife in Schlägen.</summary>
    public double LoopStartBeat => _project.LoopStartBeat;

    /// <summary>Ende der Schleife in Schlägen.</summary>
    public double LoopEndBeat => _project.LoopEndBeat;

    /// <summary>Schleife als Text („Takt 5 – 9“).</summary>
    public string LoopRangeText
    {
        get
        {
            MeterMap meter = TempoTrack.MeterMap;
            int startBar = meter.BarAtBeat(_project.LoopStartBeat) + 1;
            int endBarIndex = meter.BarAtBeat(_project.LoopEndBeat);
            int endBar = (Math.Abs(meter.BarStartBeat(endBarIndex) - _project.LoopEndBeat) < 1e-6 ? endBarIndex : endBarIndex + 1) + 1;
            return string.Format(_localizationService.CurrentCulture, _localizationService["Loop_RangeFormat"], startBar, endBar);
        }
    }

    /// <summary>Spielzeit als Text („1:23.456“).</summary>
    public string TimeText
    {
        get => _timeText;
        private set => SetProperty(ref _timeText, value);
    }

    /// <summary>Gesamtlänge des Songs (Ende des letzten Clips) als Zeit („3:12.500“).</summary>
    public string SongLengthText
    {
        get => _songLengthText;
        private set => SetProperty(ref _songLengthText, value);
    }

    /// <summary>Spuren des Songs nach Art („8 Spuren · Instrumente 5 · Schlagzeug 1 · Audio 2“), für die Songübersicht.</summary>
    public string SongTracksText
    {
        get
        {
            if (_songTracksText.Length == 0)
            {
                RefreshSongInfo();
            }

            return _songTracksText;
        }

        private set => SetProperty(ref _songTracksText, value);
    }

    /// <summary>Länge, Tempo, Taktart und Tonart des Songs in einer Zeile, für die Songübersicht.</summary>
    public string SongFactsText
    {
        get => _songFactsText;
        private set => SetProperty(ref _songFactsText, value);
    }

    // Angaben zum Song neben der Songübersicht; läuft mit der Anzeige der Songlänge mit.
    private void RefreshSongInfo()
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        int total = _project.Tracks.Count;
        int audio = _project.Tracks.Count(track => track.InstrumentKind == InstrumentKind.Audio);
        int drums = _project.Tracks.Count(track => track.IsDrumTrack());
        int instruments = total - audio - drums;
        List<string> parts = [string.Format(culture, _localizationService[total == 1 ? "Song_TrackOne" : "Song_TrackMany"], total)];
        if (instruments > 0)
        {
            parts.Add(string.Format(culture, _localizationService["Song_Instruments"], instruments));
        }

        if (drums > 0)
        {
            parts.Add(string.Format(culture, _localizationService["Song_Drums"], drums));
        }

        if (audio > 0)
        {
            parts.Add(string.Format(culture, _localizationService["Song_Audio"], audio));
        }

        SongTracksText = string.Join(" · ", parts);
        string length = FormatTime(Math.Floor(TempoTrack.TempoMap.BeatToSeconds(LastClipEndBeat)), culture);
        int fraction = length.LastIndexOfAny(['.', ',']);
        SongFactsText = string.Join(" · ",
            fraction > 0 ? length[..fraction] : length,
            TempoText + " BPM",
            _project.TimeSignatureNumerator.ToString(culture) + "/" + _project.TimeSignatureDenominator.ToString(culture),
            KeyText);
    }

    /// <summary>Ende des letzten Clips in Schlägen.</summary>
    public double LastClipEndBeat => _project.Tracks.SelectMany(track => track.Clips).Select(clip => clip.StartBeat + clip.LengthBeats).DefaultIfEmpty(0.0).Max();

    /// <summary>Taktart an der Wiedergabeposition („4/4“; folgt Taktartwechseln).</summary>
    public string TimeSignatureText
    {
        get
        {
            MeterSegment meter = TempoTrack.MeterMap.SegmentAtBeat(_playbackEngine?.PositionBeats ?? 0.0);
            return Tempo.TempoTrackViewModel.FormatSignature(meter.Numerator, meter.Denominator);
        }
    }

    /// <summary>Geglättete Rechenlast des Audio-Threads 0 … 1.</summary>
    public double DspLoad
    {
        get => _dspLoad;
        private set
        {
            if (SetProperty(ref _dspLoad, value))
            {
                OnPropertyChanged(nameof(DspLoadText));
                OnPropertyChanged(nameof(IsDspLoadHigh));
            }
        }
    }

    /// <summary>Spitzenlast seit der letzten Anzeige 0 … 1.</summary>
    public double DspPeakLoad
    {
        get => _dspPeakLoad;
        private set => SetProperty(ref _dspPeakLoad, value);
    }

    /// <summary>Rechenlast als Text („CPU 12 %“).</summary>
    public string DspLoadText => (_dspLoad * 100.0).ToString("0", CultureInfo.InvariantCulture) + " %";

    /// <summary>True ab 70 % Last (Anzeige wird gelb).</summary>
    public bool IsDspLoadHigh => _dspLoad >= 0.7;

    /// <summary>Anzahl der Aussetzer seit dem Start der Audioausgabe.</summary>
    public int DropoutCount
    {
        get => _dropoutCount;
        private set
        {
            if (SetProperty(ref _dropoutCount, value))
            {
                OnPropertyChanged(nameof(DropoutText));
            }
        }
    }

    /// <summary>Aussetzer als Text („0 Aussetzer“).</summary>
    public string DropoutText => string.Format(_localizationService.CurrentCulture, _localizationService["Status_DropoutsFormat"], _dropoutCount);

    /// <summary>Last je Audio-Thread (Experte).</summary>
    public ObservableCollection<CoreLoadViewModel> CoreLoads { get; } = [];

    /// <summary>True, solange die Audioausgabe läuft (Coach, Ersteinrichtung).</summary>
    public bool IsAudioRunning => _isAudioOutputRunning;

    /// <summary>Name des Audiogeräts.</summary>
    public string AudioDeviceText => _isAudioOutputRunning ? _audioOutputService.DeviceDescription : _localizationService["Status_NoAudio"];

    /// <summary>
    /// Auswahl des Ausgabegeräts (Klick auf das Gerät in der Statuszeile): Geräte des gewählten Treibers, bei WASAPI zuerst
    /// das Standardgerät von Windows, darunter „Audio-Einstellungen …“. Wird beim Öffnen neu ermittelt.
    /// </summary>
    public IReadOnlyList<MenuEntryViewModel> OutputDeviceMenu
    {
        get
        {
            AudioOutputSettings current = _audioOutputService.CurrentSettings;
            IReadOnlyList<AudioDeviceInfo> devices;
            try
            {
                devices = _audioOutputService.GetAvailableDevices(current.DriverKind);
            }
            catch (Exception exception) when (exception is InvalidOperationException or ExternalException or UnauthorizedAccessException)
            {
                devices = [];
            }

            List<MenuEntryViewModel> entries = [];
            if (current.DriverKind == AudioDriverKind.Wasapi)
            {
                entries.Add(MenuEntryViewModel.Action(_localizationService["Status_OutputDefaultDevice"], new RelayCommand(() => SelectOutputDevice(string.Empty)),
                    string.Empty, "Help_StatusOutputDevice", () => current.DeviceIdentifier.Length == 0));
            }

            foreach (AudioDeviceInfo device in devices)
            {
                string identifier = device.Identifier;
                entries.Add(MenuEntryViewModel.Action(device.DisplayName, new RelayCommand(() => SelectOutputDevice(identifier)),
                    string.Empty, "Help_StatusOutputDevice", () => string.Equals(current.DeviceIdentifier, identifier, StringComparison.Ordinal)));
            }

            if (entries.Count == 0)
            {
                entries.Add(MenuEntryViewModel.Item(_localizationService["Status_NoOutputDevices"], new RelayCommand(() => { }, () => false)));
            }

            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Action(_localizationService["Menu_AudioSettings"], ShowAudioSettingsCommand, string.Empty, "Help_AudioSettings"));
            return entries;
        }
    }

    /// <summary>Wechselt das Ausgabegerät (übrige Einstellungen bleiben) und startet die Ausgabe neu.</summary>
    public void SelectOutputDevice(string deviceIdentifier)
    {
        ArgumentNullException.ThrowIfNull(deviceIdentifier);
        AudioOutputSettings current = _audioOutputService.CurrentSettings;
        if (string.Equals(current.DeviceIdentifier, deviceIdentifier, StringComparison.Ordinal) && _isAudioOutputRunning)
        {
            return;
        }

        AudioOutputSettings chosen = current with { DeviceIdentifier = deviceIdentifier };
        _isAudioOutputRunning = false;
        StopAudioOutputSafely();
        _audioOutputService.Configure(chosen);
        StoreAudioSettings(chosen);
        StartAudio();
        OnPropertyChanged(nameof(OutputDeviceMenu));
    }

    /// <summary>Audioformat als Text („48 kHz · 256 Samples · 5,3 ms“): Abtastrate, Puffer des Geräts, Ausgabelatenz.</summary>
    public string AudioFormatText
    {
        get
        {
            if (_playbackEngine is null || !_isAudioOutputRunning)
            {
                return _localizationService["Status_NoAudio"];
            }

            double sampleRate = _playbackEngine.SampleRate;
            double latencyMilliseconds = _playbackEngine.OutputLatencySeconds * 1000.0;
            CultureInfo culture = _localizationService.CurrentCulture;
            return (sampleRate / 1000.0).ToString("0.#", culture) + " kHz · "
                + _audioOutputService.ActiveBufferSize.ToString(culture) + " " + _localizationService["Status_Samples"] + " · "
                + latencyMilliseconds.ToString("0.0", culture) + " ms";
        }
    }

    /// <summary>Speichert die Einstellungen sofort.</summary>
    public void SaveSettings()
    {
        Complexity.SaveTo(_settings);
        _settingsStore.Save(_settings);
    }

    /// <summary>Meldet, welcher Bereich zuletzt bedient wurde (aus der Oberfläche beim Klick oder Fokus).</summary>
    public void NotifyEditFocus(EditFocus focus) => EditFocus = focus;

    private void InitializeWorkspace()
    {
        if (IsMixerDetached)
        {
            // Mit ausgelagertem Mixer gestartet: Der voreingestellte Reiter „Mixer“ steht im eigenen Fenster.
            _activeDockTab = DockTab.PianoRoll;
        }

        Complexity.LoadFrom(_settings);
        Complexity.LevelsChanged += (_, _) => OnComplexityChanged();
        PianoRoll.Level = Complexity.Editor.Level;
        if (_playground is { } playground)
        {
            playground.Sequence.PianoRoll.Level = Complexity.Editor.Level;
            playground.Sequence.DrumEditor.Level = Complexity.Editor.Level;
        }
        DrumEditor.Level = Complexity.Editor.Level;
        UndoHistory.HistoryChanged += (_, _) => markEdited();
        ShowDockTabCommand = new RelayCommand<DockTab>(ShowDockTab);
        ToggleInspectorCommand = new RelayCommand(() => IsInspectorVisible = !IsInspectorVisible);
        ToggleBrowserCommand = new RelayCommand(() => IsBrowserVisible = !IsBrowserVisible);
        ShowSettingsCommand = new RelayCommand(ShowSettings);
        CloseSettingsCommand = new RelayCommand(() => ActiveView = _viewBeforeSettings == WorkspaceView.Settings ? WorkspaceView.Arrangement : _viewBeforeSettings);
        ToggleLoopCommand = new RelayCommand(() => IsLoopEnabled = !IsLoopEnabled);
        SetLoopToSelectionCommand = new RelayCommand(SetLoopToSelection);
        // Die Gerätekette ist keine eigene Ansicht mehr: sie liegt unten in den Details der Spur.
        ShowDeviceChainFullscreenCommand = new RelayCommand(() => ShowDockTab(DockTab.DeviceChain));
        SetAllLevelsCommand = new RelayCommand<ComplexityLevel>(level => Complexity.SetAll(level));
        Arrangement.LoopRangeRequested = range => SetLoopRange(range.StartBeat, range.EndBeat);
    }

    /// <summary>Stellt einen gespeicherten Mix-Stand her (Lautstärke, Panorama, Stumm, Sends, Busse, Master).</summary>
    public void ApplyMixSnapshot(Model.MixSnapshotDefinition snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        for (int trackIndex = 0; trackIndex < Math.Min(Tracks.Count, snapshot.Tracks.Count); trackIndex++)
        {
            TrackViewModel track = Tracks[trackIndex];
            Model.MixSnapshotChannel channel = snapshot.Tracks[trackIndex];
            track.VolumeDecibels = channel.VolumeDecibels;
            track.Pan = channel.Pan;
            track.IsMuted = channel.IsMuted;
            for (int sendIndex = 0; sendIndex < Math.Min(track.Sends.Count, channel.SendLevels.Count); sendIndex++)
            {
                track.Sends[sendIndex].Level = channel.SendLevels[sendIndex];
            }
        }

        for (int busIndex = 0; busIndex < Math.Min(ReturnBuses.Count, snapshot.ReturnBuses.Count); busIndex++)
        {
            ReturnBuses[busIndex].VolumeDecibels = snapshot.ReturnBuses[busIndex].VolumeDecibels;
            ReturnBuses[busIndex].IsMuted = snapshot.ReturnBuses[busIndex].IsMuted;
        }

        if (MasterChannel is not null)
        {
            MasterChannel.VolumeDecibels = snapshot.MasterVolumeDecibels;
        }

        Inspector.RefreshAll();
    }

    private void ApplyStoredAppearance()
    {
        if (_settings.Theme != _themeService.Mode)
        {
            _themeService.ApplyThemeMode(_settings.Theme);
            RaiseThemeChanged();
        }

        if (_settings.Language is "de" or "en" && _localizationService.CurrentCulture.TwoLetterISOLanguageName != _settings.Language)
        {
            _localizationService.SetCulture(CultureInfo.GetCultureInfo(_settings.Language));
        }

        _themeService.ThemeChanged += (_, _) => StoreAppearance();
        _localizationService.CultureChanged += (_, _) => StoreAppearance();
    }

    private void StoreAppearance()
    {
        string languageCode = _localizationService.CurrentCulture.TwoLetterISOLanguageName;
        if (_settings.Theme == _themeService.Mode && _settings.Language == languageCode)
        {
            return;
        }

        _settings.Theme = _themeService.Mode;
        _settings.Language = languageCode;
        SaveSettings();
    }

    private void ShowDockTab(DockTab dockTab)
    {
        // Routing ist kein Reiter der Spur-Details mehr: es öffnet die Ansicht „Routing“.
        if (dockTab == DockTab.Routing)
        {
            ActiveView = WorkspaceView.Routing;
            return;
        }

        if (IsMixerDetached && isMixerWindowTab(dockTab))
        {
            showInMixerWindow(dockTab);
            return;
        }

        ActiveView = WorkspaceView.Arrangement;
        ActiveDockTab = dockTab;
        EditFocus = dockTab switch
        {
            DockTab.PianoRoll => EditFocus.PianoRoll,
            DockTab.DeviceChain => EditFocus.DeviceChain,
            _ => EditFocus.Arrangement,
        };
    }

    private void ShowSettings()
    {
        if (_activeView != WorkspaceView.Settings)
        {
            _viewBeforeSettings = _activeView;
        }

        SettingsPage.Reload();
        ActiveView = WorkspaceView.Settings;
    }

    private void OnComplexityChanged()
    {
        SyncVirtualKeyboard();
        OnPropertyChanged(nameof(TrackHeaderWidth));
        OnPropertyChanged(nameof(IsTrackHeaderWide));
        // Experte hat links die Symbolleiste statt des Inspektors; die anderen Stufen zeigen ihn.
        _settings.IsInspectorVisible = !Complexity.Arrangement.IsExpert;
        if (!IsMixerDetached && ((!Complexity.Arrangement.IsAtLeastStandard && _activeDockTab != DockTab.Mixer)
            || (!Complexity.Arrangement.IsExpert && _activeDockTab is DockTab.Automation or DockTab.Routing)))
        {
            _activeDockTab = DockTab.Mixer;
            _editFocus = EditFocus.Arrangement;
        }

        _settings.DockHeight = 0;
        OnPropertyChanged(nameof(HeaderLevelIndex));
        OnPropertyChanged(nameof(IsIndividualLevel));
        OnPropertyChanged(nameof(ShowAdvancedChannelControls));
        OnPropertyChanged(nameof(ShowExpertDetails));
        OnPropertyChanged(nameof(IsDockVisible));
        OnPropertyChanged(nameof(IsMixerDeviceChainVisible));
        OnPropertyChanged(nameof(IsMixerDeviceChainShown));
        OnPropertyChanged(nameof(IsDetailAreaVisible));
        OnPropertyChanged(nameof(IsSimpleMixVisible));
        OnPropertyChanged(nameof(DockHeight));
        OnPropertyChanged(nameof(ActiveDockTab));
        OnPropertyChanged(nameof(IsDockMixerActive));
        OnPropertyChanged(nameof(IsDockDeviceChainActive));
        OnPropertyChanged(nameof(IsDockPianoRollActive));
        RaiseMixingViewChanged();
        OnPropertyChanged(nameof(IsInspectorVisible));
        OnPropertyChanged(nameof(IsBrowserPanelVisible));
        OnPropertyChanged(nameof(IsCoachPanelVisible));
        OnPropertyChanged(nameof(IsCoachClosable));
        OnPropertyChanged(nameof(BrowserWidth));
        OnPropertyChanged(nameof(InspectorWidth));
        if (_isHistoryOpen)
        {
            History.RefreshSteps();
        }

        Inspector.RefreshLevel();
        Browser.RefreshLevel();
        PianoRoll.Level = Complexity.Editor.Level;
        if (_playground is { } playground)
        {
            playground.Sequence.PianoRoll.Level = Complexity.Editor.Level;
            playground.Sequence.DrumEditor.Level = Complexity.Editor.Level;
        }
        DrumEditor.Level = Complexity.Editor.Level;
        SaveSettings();
        RebuildMainMenu();
    }

    private void EnsureLoopRange()
    {
        if (_project.LoopEndBeat > _project.LoopStartBeat)
        {
            return;
        }

        int beatsPerBar = MeterMap.FromProject(_project).StartBeatsPerBar;
        _project.LoopStartBeat = 0.0;
        _project.LoopEndBeat = beatsPerBar * 4.0;
    }

    private void SetLoopToSelection()
    {
        if (Arrangement.SelectedClip is ClipViewModel selectedClip)
        {
            _project.LoopStartBeat = selectedClip.StartBeat;
            _project.LoopEndBeat = selectedClip.EndBeat;
        }
        else
        {
            double playheadBeat = _playbackEngine?.PositionBeats ?? 0.0;
            Model.SongSection? section = _project.Sections.FirstOrDefault(candidate => playheadBeat >= candidate.StartBeat && playheadBeat < candidate.StartBeat + candidate.LengthBeats);
            if (section is null)
            {
                return;
            }

            _project.LoopStartBeat = section.StartBeat;
            _project.LoopEndBeat = section.StartBeat + section.LengthBeats;
        }

        _project.IsLoopEnabled = true;
        ApplyLoopToEngine();
        OnPropertyChanged(nameof(IsLoopEnabled));
        RaiseLoopChanged();
    }

    /// <summary>Setzt die Schleife auf einen Bereich und schaltet sie ein (Ziehen im Lineal).</summary>
    public void SetLoopRange(double startBeat, double endBeat)
    {
        if (endBeat <= startBeat)
        {
            return;
        }

        _project.LoopStartBeat = Math.Max(0.0, startBeat);
        _project.LoopEndBeat = endBeat;
        _project.IsLoopEnabled = true;
        ApplyLoopToEngine();
        OnPropertyChanged(nameof(IsLoopEnabled));
        RaiseLoopChanged();
    }

    private void ApplyLoopToEngine() => _playbackEngine?.SetLoop(_project.IsLoopEnabled, _project.LoopStartBeat, _project.LoopEndBeat);

    private void RaiseLoopChanged()
    {
        OnPropertyChanged(nameof(LoopStartBeat));
        OnPropertyChanged(nameof(LoopEndBeat));
        OnPropertyChanged(nameof(LoopRangeText));
        Arrangement.SetLoopRegion(_project.IsLoopEnabled, _project.LoopStartBeat, _project.LoopEndBeat);
        PianoRoll.SetLoopRegion(_project.IsLoopEnabled, _project.LoopStartBeat, _project.LoopEndBeat);
    }

    private void RaiseWorkspaceProjectChanged()
    {
        OnPropertyChanged(nameof(IsLoopEnabled));
        OnPropertyChanged(nameof(TimeSignatureText));
        RaiseLoopChanged();
    }

    private void RefreshTimeAndPerformance(double positionBeats)
    {
        if (_playbackEngine is null)
        {
            return;
        }

        double seconds = TempoTrack.TempoMap.BeatToSeconds(positionBeats);
        TimeText = FormatTime(seconds, _localizationService.CurrentCulture);
        if (++_performanceFrameCounter < PerformanceRefreshFrames)
        {
            return;
        }

        _performanceFrameCounter = 0;
        SongLengthText = FormatTime(TempoTrack.TempoMap.BeatToSeconds(LastClipEndBeat), _localizationService.CurrentCulture);
        if (IsArrangementOverviewVisible)
        {
            RefreshSongInfo();
        }

        RefreshClippingAnnouncement();
        AutosaveIfDue();
        if (_isHistoryOpen)
        {
            History.RefreshIfDirty();
        }

        DspLoad = _playbackEngine.Performance.AverageLoad;
        DspPeakLoad = _playbackEngine.Performance.TakePeakLoad();
        DropoutCount = Film.FilmClock.IsFilming ? 0 : _playbackEngine.Performance.OverloadCount;
        RefreshCoreLoads();
        RefreshAudioDiagnostics();
    }

    private void RefreshCoreLoads()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        int threadCount = _playbackEngine.AudioThreadCount;
        if (CoreLoads.Count != threadCount)
        {
            CoreLoads.Clear();
            for (int threadIndex = 0; threadIndex < threadCount; threadIndex++)
            {
                CoreLoads.Add(new CoreLoadViewModel(threadIndex + 1));
            }

            _previousBusyTicks = new long[threadCount];
            _playbackEngine.CopyThreadBusyTicks(_previousBusyTicks);
            _previousBusyTimestamp = Stopwatch.GetTimestamp();
            return;
        }

        // Puffer wiederverwenden: Die Anzeige läuft dauernd, jede Anforderung hier füttert die Speicherbereinigung.
        long[] busyTicks = _busyTicksScratch.Length == threadCount ? _busyTicksScratch : _busyTicksScratch = new long[threadCount];
        _playbackEngine.CopyThreadBusyTicks(busyTicks);
        long nowTimestamp = Stopwatch.GetTimestamp();
        double elapsedTicks = Math.Max(1, nowTimestamp - _previousBusyTimestamp);
        for (int threadIndex = 0; threadIndex < threadCount; threadIndex++)
        {
            CoreLoads[threadIndex].Load = Math.Clamp((busyTicks[threadIndex] - _previousBusyTicks[threadIndex]) / elapsedTicks, 0.0, 1.0);
        }

        _busyTicksScratch = _previousBusyTicks;
        _previousBusyTicks = busyTicks;
        _previousBusyTimestamp = nowTimestamp;
    }

    private void MarkSaved()
    {
        _hasUnsavedChanges = false;
        _lastSaveTimestamp = Stopwatch.GetTimestamp();
    }

    // Automatisch speichern: Projekte mit Datei oder Arbeitsverzeichnis, nur bei Änderungen, nie während eines Exports.
    private void AutosaveIfDue()
    {
        string? projectFilePath = Projects.ProjectFolders.HasWorkingDirectory(_project) ? Projects.ProjectFolders.ProjectFilePath(_project) : _projectFilePath;
        if (!_settings.IsAutosaveEnabled || !_hasUnsavedChanges || _isAutosaving || _isExporting || _isRecording || projectFilePath is null
            || Stopwatch.GetElapsedTime(_lastSaveTimestamp) < TimeSpan.FromMinutes(_settings.AutosaveIntervalMinutes))
        {
            return;
        }

        _projectFilePath = projectFilePath;

        _ = AutosaveAsync(projectFilePath);
    }

    private async Task AutosaveAsync(string projectFilePath)
    {
        _isAutosaving = true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(projectFilePath))!);
            KeepFileBeforeOverwrite(projectFilePath);
            CollectAudioFiles(_project, projectFilePath, ResolveAudioPath);
            _playbackEngine?.CapturePluginStates();
            await Model.ProjectSerializer.SaveAsync(_project, projectFilePath).ConfigureAwait(true);
            MarkSaved();
            StoreSnapshotAfterSave(projectFilePath, Projects.ProjectSnapshotKind.Autosave);
            StatusText = _localizationService["Status_Autosaved"] + " " + Path.GetFileName(projectFilePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _lastSaveTimestamp = Stopwatch.GetTimestamp();
            StatusText = _localizationService["Status_SaveFailed"] + " " + exception.Message;
        }
        finally
        {
            _isAutosaving = false;
        }
    }

    private void RefreshClippingAnnouncement()
    {
        bool isClipping = MasterChannel?.HasClipped == true;
        if (isClipping && !_wasMasterClipping && _settings.AnnounceClipping)
        {
            ClippingAnnounced?.Invoke(this, _localizationService["Status_ClippingAnnouncement"]);
        }

        _wasMasterClipping = isClipping;
    }

    /// <summary>Formatiert eine Spielzeit („1:23.456“).</summary>
    public static string FormatTime(double seconds, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        TimeSpan time = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
        return ((int)time.TotalMinutes).ToString(CultureInfo.InvariantCulture) + ":" + time.Seconds.ToString("00", CultureInfo.InvariantCulture)
            + culture.NumberFormat.NumberDecimalSeparator + time.Milliseconds.ToString("000", CultureInfo.InvariantCulture);
    }
}
