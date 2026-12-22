using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Automation;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels;

/// <summary>Namen der Standard-Return-Busse in der aktuellen Sprache.</summary>
public static class ReturnBusNames
{
    /// <summary>Anzeigename eines Busses: die mitgelieferten „Hall“ und „Echo“ werden übersetzt, eigene Namen bleiben.</summary>
    public static string Display(ReturnBusDefinition definition, ILocalizationService localizationService) => definition.Name switch
    {
        ProjectDocument.DefaultReverbBusName => localizationService["Bus_Reverb"],
        ProjectDocument.DefaultDelayBusName => localizationService["Bus_Delay"],
        _ => definition.Name,
    };
}

/// <summary>Send einer Spur zu einem Return-Bus (Drehregler im Mixer).</summary>
public sealed class SendViewModel : ObservableObject
{
    private readonly TrackRuntime _trackRuntime;
    private readonly PlaybackEngine _playbackEngine;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;

    /// <summary>Erzeugt den Send.</summary>
    public SendViewModel(TrackRuntime trackRuntime, int busIndex, PlaybackEngine playbackEngine, ILocalizationService localizationService, UndoHistory undoHistory)
    {
        _trackRuntime = trackRuntime;
        BusIndex = busIndex;
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
    }

    /// <summary>Index des Busses.</summary>
    public int BusIndex { get; }

    /// <summary>Name des Busses.</summary>
    public string BusName => ReturnBusNames.Display(_playbackEngine.ReturnBuses[BusIndex].Definition, _localizationService);

    /// <summary>Hilfetext-Schlüssel (Hall oder Echo).</summary>
    public string HelpKey => BusIndex == 0 ? "Help_SendReverb" : "Help_SendDelay";

    /// <summary>Automation (vom Hauptfenster gesetzt).</summary>
    public AutomationHub? Automation { get; set; }

    private string ChannelKey => RoutingKeys.Track(_trackRuntime.Definition.Identifier);

    /// <summary>Send-Pegel 0 bis 1.</summary>
    public double Level
    {
        get => Automation?.AutomatedValue(ChannelKey, RoutingKeys.Send(BusIndex)) ?? _trackRuntime.Definition.SendLevel(BusIndex);
        set
        {
            double levelBefore = _trackRuntime.Definition.SendLevel(BusIndex);
            double newLevel = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(newLevel - levelBefore) < 1e-6)
            {
                return;
            }

            if (Automation?.HandleControlChange(ChannelKey, RoutingKeys.Send(BusIndex), newLevel) is AutomationControlResult.Locked or AutomationControlResult.Trimmed)
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(LevelText));
                return;
            }

            Apply(newLevel);
            _undoHistory.Record(new ValueEdit<double>(this, nameof(Level), levelBefore, newLevel, Apply, "Edit_SendLevel"));
        }
    }

    /// <summary>Titel des Tooltips: Bus und aktueller Pegel („Hall · 35 %“).</summary>
    public string ToolTipTitle => BusName + " · " + LevelText;

    /// <summary>Pegel als Text.</summary>
    public string LevelText => (Level * 100.0).ToString("0", _localizationService.CurrentCulture) + " %";

    /// <summary>Aktualisiert Texte.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    private double _livePosition = double.NaN;

    /// <summary>Send-Pegel 0 … 1, den ein LFO gerade spielt; NaN ohne LFO. Der Regler zeigt ihn als wandernden Punkt.</summary>
    public double LivePosition => _livePosition;

    /// <summary>True, solange ein LFO den Send führt.</summary>
    public bool HasLive => !double.IsNaN(_livePosition);

    /// <summary>Folgt der Automation (einmal pro Bild).</summary>
    public void RefreshAutomatedValue()
    {
        double live = Automation?.ModulatedValue(ChannelKey, RoutingKeys.Send(BusIndex)) ?? double.NaN;
        bool hadLive = HasLive;
        if (hadLive != !double.IsNaN(live) || (!double.IsNaN(live) && Math.Abs(live - _livePosition) >= 0.002))
        {
            _livePosition = live;
            OnPropertyChanged(nameof(LivePosition));
            if (hadLive != HasLive)
            {
                OnPropertyChanged(nameof(HasLive));
            }
        }

        if (Automation?.AutomatedValue(ChannelKey, RoutingKeys.Send(BusIndex)) is not null)
        {
            OnPropertyChanged(nameof(Level));
            OnPropertyChanged(nameof(LevelText));
            OnPropertyChanged(nameof(ToolTipTitle));
        }
    }

    private void Apply(double level)
    {
        _playbackEngine.SetSendLevel(_trackRuntime, BusIndex, level);
        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(LevelText));
        OnPropertyChanged(nameof(ToolTipTitle));
    }
}

/// <summary>Kanalzug eines Return-Busses im Mixer.</summary>
public sealed class ReturnBusChannelViewModel : ObservableObject
{
    private readonly ReturnBusRuntime _busRuntime;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private double _meterLeftPosition;
    private double _meterRightPosition;

    /// <summary>Erzeugt den Kanalzug.</summary>
    public ReturnBusChannelViewModel(ReturnBusRuntime busRuntime, int busIndex, ILocalizationService localizationService, UndoHistory undoHistory, DeviceTargetViewModel? deviceTarget)
    {
        _busRuntime = busRuntime;
        BusIndex = busIndex;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        DeviceTarget = deviceTarget;
    }

    /// <summary>Index des Busses.</summary>
    public int BusIndex { get; }

    /// <summary>Ziel in der Geräte-Ansicht (Effekte des Busses).</summary>
    public DeviceTargetViewModel? DeviceTarget { get; }

    /// <summary>Löscht den Bus (nur selbst angelegte; vom Hauptfenster gesetzt).</summary>
    public CommunityToolkit.Mvvm.Input.IRelayCommand? DeleteCommand { get; set; }

    /// <summary>True, wenn der Bus gelöscht werden kann.</summary>
    public bool CanDelete => DeleteCommand is not null;

    /// <summary>Benennt den Bus um (fragt nach dem Namen; vom Hauptfenster gesetzt).</summary>
    public CommunityToolkit.Mvvm.Input.IRelayCommand? RenameCommand { get; set; }

    /// <summary>Kontextmenü (Umbenennen, Löschen).</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> ContextMenu
    {
        get
        {
            List<Menus.MenuEntryViewModel> entries = [];
            if (RenameCommand is not null)
            {
                entries.Add(Menus.MenuEntryViewModel.Item(_localizationService["Bus_Rename"], RenameCommand));
            }

            if (DeleteCommand is not null)
            {
                entries.Add(Menus.MenuEntryViewModel.Item(_localizationService["Bus_Delete"], DeleteCommand));
            }

            return entries;
        }
    }

    /// <summary>Name.</summary>
    public string Name => ReturnBusNames.Display(_busRuntime.Definition, _localizationService);

    /// <summary>Effekte als Kurztext („Hall“).</summary>
    public string EffectsSummary => DeviceTarget is null ? string.Empty : string.Join(" · ", DeviceTarget.Effects.Select(effect => effect.Name));

    /// <summary>Automation (vom Hauptfenster gesetzt).</summary>
    public AutomationHub? Automation { get; set; }

    /// <summary>Kanalschlüssel.</summary>
    public string ChannelKey => RoutingKeys.ReturnBus(BusIndex);

    /// <summary>Lautstärke in dB.</summary>
    public double VolumeDecibels
    {
        get => Automation?.AutomatedValue(ChannelKey, RoutingKeys.Volume) ?? _busRuntime.Definition.VolumeDecibels;
        set
        {
            double volumeBefore = _busRuntime.Definition.VolumeDecibels;
            if (Math.Abs(volumeBefore - value) < 0.001)
            {
                return;
            }

            if (Automation?.HandleControlChange(ChannelKey, RoutingKeys.Volume, value) is AutomationControlResult.Locked or AutomationControlResult.Trimmed)
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(VolumeText));
                return;
            }

            ApplyVolume(value);
            _undoHistory.Record(new ValueEdit<double>(this, nameof(VolumeDecibels), volumeBefore, value, ApplyVolume, "Edit_Volume"));
        }
    }

    /// <summary>Lautstärke als Text.</summary>
    public string VolumeText => DisplayFormat.Decibels(VolumeDecibels, _localizationService.CurrentCulture);

    /// <summary>Stumm.</summary>
    public bool IsMuted
    {
        get => _busRuntime.Definition.IsMuted;
        set
        {
            if (value == IsMuted)
            {
                return;
            }

            ApplyMuted(value);
            _undoHistory.Record(new ValueEdit<bool>(this, nameof(IsMuted), !value, value, ApplyMuted, "Edit_Mute"));
        }
    }

    /// <summary>Pegel links 0 bis 1.</summary>
    public double MeterLeftPosition
    {
        get => _meterLeftPosition;
        private set => SetProperty(ref _meterLeftPosition, value);
    }

    /// <summary>Pegel rechts 0 bis 1.</summary>
    public double MeterRightPosition
    {
        get => _meterRightPosition;
        private set => SetProperty(ref _meterRightPosition, value);
    }

    /// <summary>Spitzenpegel seit dem Zurücksetzen (Zahl im Kanalzug, Marke in der Pegelanzeige, Übersteuerung).</summary>
    public ChannelPeakHold Peak => _peakHold ??= new ChannelPeakHold(_busRuntime.ChannelStrip.Meter, () => _localizationService.CurrentCulture);
    private ChannelPeakHold? _peakHold;

    /// <summary>Übernimmt die Pegel aus der Engine.</summary>
    public void RefreshMeter()
    {
        Peak.Refresh(global::AF.Mixer.ViewModels.Film.FilmClock.Now);
        if (Automation?.AutomatedValue(ChannelKey, RoutingKeys.Volume) is not null)
        {
            OnPropertyChanged(nameof(VolumeDecibels));
            OnPropertyChanged(nameof(VolumeText));
        }

        MeterLeftPosition = MeterScale.ToDisplayPosition(_busRuntime.ChannelStrip.Meter.LeftPeak);
        MeterRightPosition = MeterScale.ToDisplayPosition(_busRuntime.ChannelStrip.Meter.RightPeak);
    }

    /// <summary>Aktualisiert Texte (Sprachwechsel, geänderte Effekte).</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    private void ApplyVolume(double volumeDecibels)
    {
        _busRuntime.Definition.VolumeDecibels = volumeDecibels;
        _busRuntime.ChannelStrip.VolumeDecibels = volumeDecibels;
        OnPropertyChanged(nameof(VolumeDecibels));
        OnPropertyChanged(nameof(VolumeText));
    }

    private void ApplyMuted(bool isMuted)
    {
        _busRuntime.Definition.IsMuted = isMuted;
        _busRuntime.ChannelStrip.IsMuted = isMuted;
        OnPropertyChanged(nameof(IsMuted));
    }
}

/// <summary>Kanalzug eines Gruppenbusses (Subgruppe) im Mixer: Lautstärke, Panorama, Stumm, Ziel, Effekte.</summary>
public sealed class GroupBusChannelViewModel : ObservableObject
{
    private readonly GroupBusRuntime _busRuntime;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private double _meterLeftPosition;
    private double _meterRightPosition;
    private IReadOnlyList<Menus.MenuEntryViewModel> _outputMenu = [];

    /// <summary>Erzeugt den Kanalzug.</summary>
    public GroupBusChannelViewModel(GroupBusRuntime busRuntime, ILocalizationService localizationService, UndoHistory undoHistory, DeviceTargetViewModel? deviceTarget)
    {
        _busRuntime = busRuntime;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        DeviceTarget = deviceTarget;
    }

    /// <summary>Laufzeitobjekte.</summary>
    public GroupBusRuntime Runtime => _busRuntime;

    /// <summary>Automation (vom Hauptfenster gesetzt).</summary>
    public AutomationHub? Automation { get; set; }

    /// <summary>Kanalschlüssel.</summary>
    public string ChannelKey => RoutingKeys.GroupBus(_busRuntime.Definition.Identifier);

    /// <summary>Ziel in der Geräte-Ansicht.</summary>
    public DeviceTargetViewModel? DeviceTarget { get; }

    /// <summary>Name.</summary>
    public string Name => _busRuntime.Definition.Name;

    /// <summary>Farbe.</summary>
    public string ColorResourceKey => DesignTokenKeys.BrushKeyForToken(_busRuntime.Definition.ColorToken);

    /// <summary>Effekte als Kurztext.</summary>
    public string EffectsSummary => DeviceTarget is null ? string.Empty : string.Join(" · ", DeviceTarget.Effects.Select(effect => effect.Name));

    /// <summary>Name des Ziels („Master“ oder ein anderer Bus).</summary>
    public string OutputName { get; set; } = string.Empty;

    /// <summary>Auswahl des Ziels (vom Hauptfenster aufgebaut).</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> OutputMenu
    {
        get => _outputMenu;
        set => SetProperty(ref _outputMenu, value);
    }

    /// <summary>Löscht den Bus (vom Hauptfenster gesetzt).</summary>
    public CommunityToolkit.Mvvm.Input.IRelayCommand? DeleteCommand { get; set; }

    /// <summary>Benennt den Bus um (fragt nach dem Namen; vom Hauptfenster gesetzt).</summary>
    public CommunityToolkit.Mvvm.Input.IRelayCommand? RenameCommand { get; set; }

    /// <summary>Farben zur Wahl, die aktuelle abgehakt (vom Hauptfenster gesetzt).</summary>
    public Func<IReadOnlyList<Menus.MenuEntryViewModel>>? ColorMenu { get; set; }

    /// <summary>Kontextmenü (Umbenennen, Farbe, Ziel, Löschen).</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> ContextMenu
    {
        get
        {
            List<Menus.MenuEntryViewModel> entries = [];
            if (RenameCommand is not null)
            {
                entries.Add(Menus.MenuEntryViewModel.Item(_localizationService["Bus_Rename"], RenameCommand));
            }

            if (ColorMenu is not null)
            {
                entries.Add(Menus.MenuEntryViewModel.DynamicSubmenu(_localizationService["Menu_Color"], ColorMenu));
            }

            if (entries.Count > 0)
            {
                entries.Add(Menus.MenuEntryViewModel.Separator());
            }

            entries.Add(Menus.MenuEntryViewModel.Submenu(_localizationService["Routing_Output"], OutputMenu));
            if (DeleteCommand is not null)
            {
                entries.Add(Menus.MenuEntryViewModel.Item(_localizationService["Bus_Delete"], DeleteCommand));
            }

            return entries;
        }
    }

    /// <summary>Anzahl der Spuren, die hierhin laufen (Untertitel).</summary>
    public int SourceCount { get; set; }

    /// <summary>Untertitel („3 Spuren“).</summary>
    public string SourceText => string.Format(_localizationService.CurrentCulture, _localizationService["Bus_SourceCount"], SourceCount);

    /// <summary>Lautstärke in dB.</summary>
    public double VolumeDecibels
    {
        get => Automation?.AutomatedValue(ChannelKey, RoutingKeys.Volume) ?? _busRuntime.Definition.VolumeDecibels;
        set
        {
            double volumeBefore = _busRuntime.Definition.VolumeDecibels;
            if (Math.Abs(volumeBefore - value) < 0.001)
            {
                return;
            }

            if (Automation?.HandleControlChange(ChannelKey, RoutingKeys.Volume, value) is AutomationControlResult.Locked or AutomationControlResult.Trimmed)
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(VolumeText));
                return;
            }

            ApplyVolume(value);
            _undoHistory.Record(new ValueEdit<double>(this, nameof(VolumeDecibels), volumeBefore, value, ApplyVolume, "Edit_Volume"));
        }
    }

    /// <summary>Lautstärke als Text.</summary>
    public string VolumeText => DisplayFormat.Decibels(VolumeDecibels, _localizationService.CurrentCulture);

    /// <summary>Panorama.</summary>
    public double Pan
    {
        get => Automation?.AutomatedValue(ChannelKey, RoutingKeys.Pan) ?? _busRuntime.Definition.Pan;
        set
        {
            double panBefore = _busRuntime.Definition.Pan;
            if (Math.Abs(panBefore - value) < 0.0001)
            {
                return;
            }

            if (Automation?.HandleControlChange(ChannelKey, RoutingKeys.Pan, value) is AutomationControlResult.Locked or AutomationControlResult.Trimmed)
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(PanText));
                return;
            }

            ApplyPan(value);
            _undoHistory.Record(new ValueEdit<double>(this, nameof(Pan), panBefore, value, ApplyPan, "Edit_Pan"));
        }
    }

    /// <summary>Panorama als Text.</summary>
    public string PanText => DisplayFormat.Pan(Pan);

    /// <summary>Stumm.</summary>
    public bool IsMuted
    {
        get => _busRuntime.Definition.IsMuted;
        set
        {
            if (value == IsMuted)
            {
                return;
            }

            ApplyMuted(value);
            _undoHistory.Record(new ValueEdit<bool>(this, nameof(IsMuted), !value, value, ApplyMuted, "Edit_Mute"));
        }
    }

    /// <summary>Pegel links.</summary>
    public double MeterLeftPosition
    {
        get => _meterLeftPosition;
        private set => SetProperty(ref _meterLeftPosition, value);
    }

    /// <summary>Pegel rechts.</summary>
    public double MeterRightPosition
    {
        get => _meterRightPosition;
        private set => SetProperty(ref _meterRightPosition, value);
    }

    /// <summary>Spitzenpegel seit dem Zurücksetzen (Zahl im Kanalzug, Marke in der Pegelanzeige, Übersteuerung).</summary>
    public ChannelPeakHold Peak => _peakHold ??= new ChannelPeakHold(_busRuntime.ChannelStrip.Meter, () => _localizationService.CurrentCulture);
    private ChannelPeakHold? _peakHold;

    /// <summary>Übernimmt Pegel und automatisierte Werte.</summary>
    public void RefreshMeter()
    {
        Peak.Refresh(global::AF.Mixer.ViewModels.Film.FilmClock.Now);
        if (Automation?.AutomatedValue(ChannelKey, RoutingKeys.Volume) is not null)
        {
            OnPropertyChanged(nameof(VolumeDecibels));
            OnPropertyChanged(nameof(VolumeText));
        }

        if (Automation?.AutomatedValue(ChannelKey, RoutingKeys.Pan) is not null)
        {
            OnPropertyChanged(nameof(Pan));
            OnPropertyChanged(nameof(PanText));
        }

        MeterLeftPosition = MeterScale.ToDisplayPosition(_busRuntime.ChannelStrip.Meter.LeftPeak);
        MeterRightPosition = MeterScale.ToDisplayPosition(_busRuntime.ChannelStrip.Meter.RightPeak);
    }

    /// <summary>Aktualisiert Texte.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    private void ApplyVolume(double volumeDecibels)
    {
        _busRuntime.Definition.VolumeDecibels = volumeDecibels;
        _busRuntime.ChannelStrip.VolumeDecibels = volumeDecibels;
        OnPropertyChanged(nameof(VolumeDecibels));
        OnPropertyChanged(nameof(VolumeText));
    }

    private void ApplyPan(double pan)
    {
        _busRuntime.Definition.Pan = pan;
        _busRuntime.ChannelStrip.Pan = pan;
        OnPropertyChanged(nameof(Pan));
        OnPropertyChanged(nameof(PanText));
    }

    private void ApplyMuted(bool isMuted)
    {
        _busRuntime.Definition.IsMuted = isMuted;
        _busRuntime.ChannelStrip.IsMuted = isMuted;
        OnPropertyChanged(nameof(IsMuted));
    }
}

/// <summary>
/// VCA-Fader im Mischpult: verschiebt die Lautstärke aller zugeordneten Spuren gemeinsam (ihre eigenen Fader bleiben
/// stehen), Stumm schaltet sie gemeinsam stumm. Kein eigenes Signal, daher keine Pegelanzeige.
/// </summary>
public sealed class VcaGroupViewModel : ObservableObject
{
    private readonly VcaGroupDefinition _definition;
    private readonly PlaybackEngine _playbackEngine;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;

    /// <summary>Erzeugt den Fader.</summary>
    public VcaGroupViewModel(VcaGroupDefinition definition, PlaybackEngine playbackEngine, ILocalizationService localizationService, UndoHistory undoHistory)
    {
        _definition = definition;
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
    }

    /// <summary>Die Gruppe im Projekt.</summary>
    public VcaGroupDefinition Definition => _definition;

    /// <summary>Name.</summary>
    public string Name => _definition.Name;

    /// <summary>Farbe.</summary>
    public string ColorResourceKey => DesignTokenKeys.BrushKeyForToken(_definition.ColorToken);

    /// <summary>Anzahl der zugeordneten Spuren.</summary>
    public int MemberCount => _playbackEngine.Project.Tracks.Count(track => track.VcaGroupIdentifier == _definition.Identifier);

    /// <summary>Untertitel („3 Spuren“).</summary>
    public string MemberText => string.Format(_localizationService.CurrentCulture, _localizationService["Vca_MemberCount"], MemberCount);

    /// <summary>Löscht die Gruppe (vom Hauptfenster gesetzt).</summary>
    public CommunityToolkit.Mvvm.Input.IRelayCommand? DeleteCommand { get; set; }

    /// <summary>Spuren zum An- und Abwählen (vom Hauptfenster aufgebaut).</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> MemberMenu { get; set; } = [];

    /// <summary>Kontextmenü.</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> ContextMenu
    {
        get
        {
            List<Menus.MenuEntryViewModel> entries = [];
            if (MemberMenu.Count > 0)
            {
                entries.Add(Menus.MenuEntryViewModel.Submenu(_localizationService["Vca_Members"], MemberMenu));
            }

            if (DeleteCommand is not null)
            {
                entries.Add(Menus.MenuEntryViewModel.Item(_localizationService["Vca_Delete"], DeleteCommand));
            }

            return entries;
        }
    }

    /// <summary>Verschiebung in dB.</summary>
    public double VolumeDecibels
    {
        get => _definition.VolumeDecibels;
        set
        {
            double volumeBefore = _definition.VolumeDecibels;
            double volumeAfter = Math.Clamp(value, -120.0, 12.0);
            if (Math.Abs(volumeBefore - volumeAfter) < 0.001)
            {
                return;
            }

            ApplyVolume(volumeAfter);
            _undoHistory.Record(new ValueEdit<double>(this, nameof(VolumeDecibels), volumeBefore, volumeAfter, ApplyVolume, "Edit_VcaVolume"));
        }
    }

    /// <summary>Verschiebung als Text.</summary>
    public string VolumeText => DisplayFormat.Decibels(VolumeDecibels, _localizationService.CurrentCulture);

    /// <summary>Alle Spuren der Gruppe stumm.</summary>
    public bool IsMuted
    {
        get => _definition.IsMuted;
        set
        {
            if (value == _definition.IsMuted)
            {
                return;
            }

            ApplyMuted(value);
            _undoHistory.Record(new ValueEdit<bool>(this, nameof(IsMuted), !value, value, ApplyMuted, "Edit_Mute"));
        }
    }

    /// <summary>Aktualisiert Texte.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    private void ApplyVolume(double volumeDecibels)
    {
        _definition.VolumeDecibels = volumeDecibels;
        _playbackEngine.RefreshVcaGroups();
        OnPropertyChanged(nameof(VolumeDecibels));
        OnPropertyChanged(nameof(VolumeText));
    }

    private void ApplyMuted(bool isMuted)
    {
        _definition.IsMuted = isMuted;
        _playbackEngine.RefreshVcaGroups();
        OnPropertyChanged(nameof(IsMuted));
    }
}
