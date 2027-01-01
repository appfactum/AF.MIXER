using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>Was das Aufnahme-Fenster vom Hauptfenster braucht.</summary>
public sealed class RecordingWindowContext
{
    /// <summary>Texte.</summary>
    public required ILocalizationService Localization { get; init; }

    /// <summary>Offene weitere Quellen.</summary>
    public required RecordingSourceManager Sources { get; init; }

    /// <summary>Spitzenpegel der Puffer (einmal je Anzeige-Takt abgeholt).</summary>
    public required RecordingPeakSampler Peaks { get; init; }

    /// <summary>Aktuelle Engine (null ohne Projekt).</summary>
    public required Func<PlaybackEngine?> Engine { get; init; }

    /// <summary>Läuft die Audioausgabe?</summary>
    public required Func<bool> IsAudioRunning { get; init; }

    /// <summary>Kanalnamen des Interfaces (Eingänge aus den Audio-Einstellungen).</summary>
    public required Func<IReadOnlyList<string>> InterfaceChannelNames { get; init; }

    /// <summary>Beschreibung des Interface-Eingangs („Mikrofon · 2 Kanäle · 5 ms“).</summary>
    public required Func<string> InterfaceDescription { get; init; }

    /// <summary>Bedienstufe des Fensters.</summary>
    public required AreaLevel Level { get; init; }

    /// <summary>Schließt das Fenster.</summary>
    public required Action<RecordingWindowViewModel> Close { get; init; }

    /// <summary>Öffnet die Audio-Einstellungen.</summary>
    public Action? ShowAudioSettings { get; init; }

    /// <summary>Öffnet die Mikrofon-Einstellungen von Windows (Datenschutz).</summary>
    public Action? OpenMicrophonePrivacySettings { get; init; }

    /// <summary>Spielplatz des Projekts (Seite „Spielplatz“: Summe und Klangkörper als Quelle).</summary>
    public Func<PlaygroundDefinition?> Playground { get; init; } = () => null;

    /// <summary>Freier Dateipfad (WAV) im Ordner „Audio“ des Projekts für einen eingelesenen CD-Titel.</summary>
    public Func<string, string> CdTargetPath { get; init; } = name => Path.Combine(Path.GetTempPath(), name + ".wav");

    /// <summary>Legt eingelesene CD-Titel ins Projekt (hintereinander auf die Spur, je Titel eine Spur oder nur Ordner).</summary>
    public Action<TrackViewModel, IReadOnlyList<CdImportedTrack>, CdImportTarget>? PlaceCdTracks { get; init; }

    /// <summary>Meldung in der Statuszeile.</summary>
    public Action<string>? ReportStatus { get; init; }
}

/// <summary>
/// Fenster „Aufnahme“ einer Audiospur (Entwurf A): links die Quellenart, in der Mitte die Quellen mit kleinem Pegel,
/// rechts die Einstellungen der gewählten Quelle, unten der große Pegel mit Zielbereich und „Probe“. Eine Wahl wirkt
/// sofort auf die Spur und lässt sich rückgängig machen.
/// </summary>
public sealed partial class RecordingWindowViewModel : ObservableObject, IDisposable
{
    private const double GainRange = 24.0;
    private const double LatencyOffsetRange = 100.0;

    private readonly RecordingWindowContext _context;
    private readonly ILocalizationService _localization;
    private RecordingPage _page;
    private RecordingSourceItem? _selectedItem;
    private OpticalDriveInfo? _selectedDrive;
    private bool _showsOnlyApplicationsWithSound = true;
    private IReadOnlyList<CaptureDeviceInfo> _devices = [];
    private IReadOnlyList<AudioApplicationInfo> _applications = [];
    private IReadOnlyList<OpticalDriveInfo> _drives = [];
    private IReadOnlyList<string> _interfaceChannels = [];
    private bool _isDisposed;

    /// <summary>Erzeugt das Fenster einer Audiospur.</summary>
    public RecordingWindowViewModel(TrackViewModel track, RecordingWindowContext context)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(context);
        Track = track;
        _context = context;
        _localization = context.Localization;
        CloseCommand = new RelayCommand(() => _context.Close(this));
        ProbeCommand = new RelayCommand(ToggleProbe);
        ResetPeakCommand = new RelayCommand(ResetPeak);
        RestoreLastSourceCommand = new RelayCommand(RestoreLastSource, () => Track.PreviousRecordingSetting is not null);
        EmptyActionCommand = new RelayCommand(RunEmptyAction);
        StatusActionCommand = new RelayCommand(RunStatusAction);
        Pages =
        [
            new RecordingPageItem(RecordingPage.Inputs, _localization["Rec_Page_Inputs"], RecordingIcon.Input, new RelayCommand(() => SelectedPage = RecordingPage.Inputs)),
            new RecordingPageItem(RecordingPage.Microphones, _localization["Rec_Page_Microphones"], RecordingIcon.Microphone, new RelayCommand(() => SelectedPage = RecordingPage.Microphones)),
            new RecordingPageItem(RecordingPage.AudioCd, _localization["Rec_Page_AudioCd"], RecordingIcon.Disc, new RelayCommand(() => SelectedPage = RecordingPage.AudioCd)),
            new RecordingPageItem(RecordingPage.Applications, _localization["Rec_Page_Applications"], RecordingIcon.Application, new RelayCommand(() => SelectedPage = RecordingPage.Applications)),
            new RecordingPageItem(RecordingPage.Playground, _localization["Rec_Page_Playground"], RecordingIcon.Note, new RelayCommand(() => SelectedPage = RecordingPage.Playground)),
        ];
        LevelChoices =
        [
            new RecordingChoice(_localization["Complexity_Beginner"], new RelayCommand(() => Level.LevelIndex = 0)),
            new RecordingChoice(_localization["Complexity_Standard"], new RelayCommand(() => Level.LevelIndex = 1)),
            new RecordingChoice(_localization["Complexity_Expert"], new RelayCommand(() => Level.LevelIndex = 2)),
        ];
        Level.PropertyChanged += OnLevelChanged;
        Track.PropertyChanged += OnTrackPropertyChanged;
        Track.RecordingSourceChanged += OnTrackRecordingSourceChanged;
        RefreshLevel();
        LoadSources();
        _page = PageOf(Track.RecordingSource);
        RebuildRows();
    }

    /// <summary>Die Spur.</summary>
    public TrackViewModel Track { get; }

    /// <summary>Kennung der Spur (das echte Fenster bleibt beim Neuaufbau des Projekts offen).</summary>
    public Guid TrackIdentifier => Track.Runtime.Definition.Identifier;

    /// <summary>Fenstertitel („Aufnahme – Gesang“).</summary>
    public string Title => string.Format(_localization.CurrentCulture, _localization["Rec_WindowTitle"], Track.Name);

    /// <summary>Name der Spur (Chip in der Titelzeile).</summary>
    public string TrackName => Track.Name;

    /// <summary>Farbe der Spur (Ressourcenschlüssel).</summary>
    public string TrackColorKey => Track.ColorResourceKey;

    /// <summary>Bedienstufe (Bereich „Editor“, wie die Instrument-Fenster).</summary>
    public AreaLevel Level => _context.Level;

    /// <summary>Die drei Stufen für den Schalter in der Titelzeile.</summary>
    public IReadOnlyList<RecordingChoice> LevelChoices { get; }

    /// <summary>Spur scharf geschaltet (Schalter „Scharf“).</summary>
    public bool IsArmed
    {
        get => Track.IsRecordArmed;
        set => Track.IsRecordArmed = value;
    }

    /// <summary>Schließt das Fenster.</summary>
    public IRelayCommand CloseCommand { get; }

    /// <summary>Die vier Quellenarten.</summary>
    public IReadOnlyList<RecordingPageItem> Pages { get; }

    /// <summary>Gewählte Quellenart.</summary>
    public RecordingPage SelectedPage
    {
        get => _page;
        set
        {
            if (_page == value)
            {
                return;
            }

            _page = value;
            OnPropertyChanged();
            RebuildRows();
        }
    }

    /// <summary>Seite „Audio-CD“ (andere Einstellungen rechts).</summary>
    public bool IsAudioCdPage => _page == RecordingPage.AudioCd;

    /// <summary>Seite „Anwendungen“.</summary>
    public bool IsApplicationsPage => _page == RecordingPage.Applications;

    /// <summary>Überschrift der Liste.</summary>
    public string ListTitle => _page == RecordingPage.AudioCd ? _localization["Rec_List_Drives"] : Pages[(int)_page].Name;

    /// <summary>Zeile rechts neben der Überschrift („3 verfügbar, 1 nicht angeschlossen“).</summary>
    public string ListNote { get; private set; } = string.Empty;

    /// <summary>Zeilen der Liste: <see cref="RecordingSourceItem"/> und <see cref="RecordingListHeader"/>.</summary>
    public ObservableCollection<object> Rows { get; } = [];

    /// <summary>Die Liste ist leer.</summary>
    public bool IsListEmpty => !Rows.OfType<RecordingSourceItem>().Any();

    /// <summary>Text der leeren Liste (warum, was tun).</summary>
    public string EmptyText { get; private set; } = string.Empty;

    /// <summary>Knopf der leeren Liste (leer = keiner).</summary>
    public string EmptyActionText { get; private set; } = string.Empty;

    /// <summary>True, wenn die leere Liste einen Knopf hat.</summary>
    public bool HasEmptyAction => EmptyActionText.Length > 0;

    /// <summary>Knopf der leeren Liste.</summary>
    public IRelayCommand EmptyActionCommand { get; }

    /// <summary>Nur Programme zeigen, die gerade Ton ausgeben (Seite „Anwendungen“).</summary>
    public bool ShowsOnlyApplicationsWithSound
    {
        get => _showsOnlyApplicationsWithSound;
        set
        {
            if (SetProperty(ref _showsOnlyApplicationsWithSound, value) && _page == RecordingPage.Applications)
            {
                RebuildRows();
            }
        }
    }

    /// <summary>Suchfeld der Programmliste offen.</summary>
    public bool IsApplicationSearchOpen
    {
        get => _isApplicationSearchOpen;
        set
        {
            if (SetProperty(ref _isApplicationSearchOpen, value) && !value && _applicationFilter.Length > 0)
            {
                ApplicationFilter = string.Empty;
            }
        }
    }

    private bool _isApplicationSearchOpen;

    /// <summary>Öffnet oder schließt das Suchfeld der Programmliste.</summary>
    public IRelayCommand ToggleApplicationSearchCommand => _toggleApplicationSearchCommand ??= new RelayCommand(() => IsApplicationSearchOpen = !IsApplicationSearchOpen);

    private IRelayCommand? _toggleApplicationSearchCommand;

    /// <summary>Suchtext für Programme und Fenstertitel.</summary>
    public string ApplicationFilter
    {
        get => _applicationFilter;
        set
        {
            if (SetProperty(ref _applicationFilter, value ?? string.Empty) && _page == RecordingPage.Applications)
            {
                RebuildRows();
            }
        }
    }

    private string _applicationFilter = string.Empty;

    /// <summary>Text der Karte „Zuletzt auf dieser Spur“.</summary>
    public string LastSourceText => Track.PreviousRecordingSetting is RecordingSetting previous ? DescribeSetting(previous) : string.Empty;

    /// <summary>Es gibt eine frühere Quelle.</summary>
    public bool HasLastSource => Track.PreviousRecordingSetting is not null;

    /// <summary>Setzt die frühere Quelle wieder (mit ihren Einstellungen).</summary>
    public IRelayCommand RestoreLastSourceCommand { get; }

    /// <summary>Quellen, die für das Fenster laufen sollen: die der Spur und die Geräte der Seite (für die kleinen Pegel).</summary>
    public IEnumerable<RecordingSourceDefinition> WantedSources
    {
        get
        {
            if (Track.RecordingSource.Kind != RecordingSourceKind.Interface)
            {
                yield return Track.RecordingSource;
            }

            foreach (RecordingSourceItem item in Rows.OfType<RecordingSourceItem>())
            {
                if (item.IsAvailable && item.Source.Kind == RecordingSourceKind.Device)
                {
                    yield return item.Source;
                }
            }
        }
    }

    /// <summary>Die gewünschten Quellen haben sich geändert (Seite gewechselt, Liste neu).</summary>
    public event EventHandler? WantedSourcesChanged;

    /// <summary>Liest Geräte, Programme und Laufwerke neu (nach einer Änderung in Windows oder der Audio-Einstellungen).</summary>
    public void RefreshSources()
    {
        LoadSources();
        RebuildRows();
    }

    /// <summary>Das Fenster wurde geschlossen: Probe beenden, Ereignisse lösen.</summary>
    public void OnWindowClosed() => Dispose();

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        CancelProbe();
        Level.PropertyChanged -= OnLevelChanged;
        Track.PropertyChanged -= OnTrackPropertyChanged;
        Track.RecordingSourceChanged -= OnTrackRecordingSourceChanged;
    }

    // ===== Quellen und Liste =====

    private void LoadSources()
    {
        IRecordingSourceService service = _context.Sources.Service;
        _interfaceChannels = _context.InterfaceChannelNames();
        _devices = service.GetCaptureDevices();
        _applications = service.GetApplications();
        _drives = service.GetOpticalDrives();
        Pages[(int)RecordingPage.Inputs].Count = _interfaceChannels.Count + _devices.Count(device => !IsMicrophone(device) && device.State == CaptureDeviceState.Active);
        Pages[(int)RecordingPage.Microphones].Count = _devices.Count(device => IsMicrophone(device) && device.State == CaptureDeviceState.Active);
        Pages[(int)RecordingPage.AudioCd].Count = _drives.Count(drive => drive.DiscKind == OpticalDiscKind.AudioCd);
        Pages[(int)RecordingPage.Applications].Count = service.IsApplicationCaptureSupported ? _applications.Count + 2 : 0;
        int bodies = _context.Playground()?.Bodies.Count ?? 0;
        Pages[(int)RecordingPage.Playground].Count = bodies == 0 ? 0 : bodies + 1;
    }

    private static bool IsMicrophone(CaptureDeviceInfo device) => device.Form != CaptureDeviceForm.Line;

    private void RebuildRows()
    {
        Rows.Clear();
        _selectedItem = null;
        EmptyText = string.Empty;
        EmptyActionText = string.Empty;
        _emptyAction = EmptyAction.None;
        switch (_page)
        {
            case RecordingPage.Inputs:
                BuildInputRows();
                break;
            case RecordingPage.Microphones:
                BuildMicrophoneRows();
                break;
            case RecordingPage.AudioCd:
                BuildDriveRows();
                break;
            case RecordingPage.Playground:
                BuildPlaygroundRows();
                break;
            default:
                BuildApplicationRows();
                break;
        }

        foreach (RecordingPageItem pageItem in Pages)
        {
            pageItem.IsSelected = pageItem.Page == _page;
        }

        // Zuerst die gebrauchten Quellen öffnen lassen, dann rechts den Zustand zeigen.
        WantedSourcesChanged?.Invoke(this, EventArgs.Empty);
        RefreshSelection();
        RaiseCdChanged();
        OnPropertyChanged(nameof(ListTitle));
        OnPropertyChanged(nameof(ListNote));
        OnPropertyChanged(nameof(IsListEmpty));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(EmptyActionText));
        OnPropertyChanged(nameof(HasEmptyAction));
        OnPropertyChanged(nameof(IsAudioCdPage));
        OnPropertyChanged(nameof(IsApplicationsPage));
    }

    private void BuildInputRows()
    {
        CultureInfo culture = _localization.CurrentCulture;
        string description = _context.InterfaceDescription();
        LiveInputBuffer? interfaceBuffer = _context.Engine()?.LiveInput;
        if (_interfaceChannels.Count > 0)
        {
            Rows.Add(new RecordingListHeader(_localization["Rec_Group_Interface"]));
            for (int channel = 0; channel < _interfaceChannels.Count; channel++)
            {
                Rows.Add(InterfaceRow(channel, false, description, interfaceBuffer));
            }

            for (int channel = 0; channel + 1 < _interfaceChannels.Count; channel += 2)
            {
                Rows.Add(InterfaceRow(channel, true, description, interfaceBuffer));
            }
        }

        List<CaptureDeviceInfo> lineDevices = [.. _devices.Where(device => !IsMicrophone(device))];
        if (lineDevices.Count > 0)
        {
            Rows.Add(new RecordingListHeader(_localization["Rec_Group_MoreInputs"]));
            foreach (CaptureDeviceInfo device in lineDevices)
            {
                Rows.Add(DeviceRow(device));
            }
        }

        AddMissingRow(RecordingPage.Inputs);
        int available = _interfaceChannels.Count + lineDevices.Count(device => device.State == CaptureDeviceState.Active);
        ListNote = available == 0 ? string.Empty : string.Format(culture, _localization["Rec_List_Available"], available);
        if (_interfaceChannels.Count == 0 && lineDevices.Count == 0)
        {
            EmptyText = _localization["Rec_Empty_Inputs"];
            EmptyActionText = _localization["Rec_Action_AudioSettings"];
            _emptyAction = EmptyAction.AudioSettings;
        }
    }

    private RecordingSourceItem InterfaceRow(int channel, bool isStereo, string description, LiveInputBuffer? buffer)
    {
        RecordingSourceDefinition source = new() { Kind = RecordingSourceKind.Interface };
        string name = string.Format(_localization.CurrentCulture, _localization["Rec_InterfaceName"], ChannelName(channel, isStereo));
        string detail = (isStereo ? _localization["Rec_Format_Stereo"] : _localization["Rec_Format_Mono"]) + (description.Length > 0 ? " · " + description : string.Empty);
        int left = channel;
        int right = isStereo ? channel + 1 : channel;
        return new RecordingSourceItem(name, detail, RecordingIcon.Input, source, channel, isStereo, true)
        {
            SourceChannelCount = isStereo ? 2 : 1,
            FormatText = description,
            MatchKey = MatchKeyOfInterface(channel, isStereo),
            PeakSource = () => Math.Max(_context.Peaks.PeakOf(buffer, left), _context.Peaks.PeakOf(buffer, right)),
        }.WithSelf(ChooseItem);
    }

    private string ChannelName(int channel, bool isStereo)
    {
        if (_interfaceChannels.Count == 0)
        {
            return string.Format(_localization.CurrentCulture, _localization["Audio_InputUnavailable"], channel + 1);
        }

        int first = Math.Clamp(channel, 0, _interfaceChannels.Count - 1);
        return isStereo && first + 1 < _interfaceChannels.Count
            ? string.Format(_localization.CurrentCulture, _localization["Rec_ChannelPair"], _interfaceChannels[first], _interfaceChannels[first + 1])
            : _interfaceChannels[first];
    }

    private RecordingSourceItem DeviceRow(CaptureDeviceInfo device)
    {
        RecordingSourceDefinition source = new() { Kind = RecordingSourceKind.Device, Identifier = device.Identifier, DisplayName = DeviceDisplayName(device) };
        bool isAvailable = device.State == CaptureDeviceState.Active;
        string format = DeviceFormat(device);
        string detail = device.State switch
        {
            CaptureDeviceState.Unplugged => _localization["Rec_Device_UnpluggedDetail"],
            CaptureDeviceState.Disabled => _localization["Rec_Device_DisabledDetail"],
            _ => ShortFormat(device) + (device.Form == CaptureDeviceForm.Webcam ? " · " + _localization["Rec_Device_WebcamNote"]
                : device.IsBluetooth ? " · " + _localization["Rec_Device_BluetoothNote"] : string.Empty),
        };
        RecordingSourceItem item = new(source.DisplayName, detail, IconOf(device), source, 0, device.ChannelCount > 1, isAvailable)
        {
            SourceChannelCount = Math.Max(1, device.ChannelCount),
            SourceSampleRate = device.SampleRate,
            FormatText = format,
            MatchKey = MatchKeyOf(source),
            PeakSource = () => PeakOfSource(source),
        };
        if (!isAvailable)
        {
            item.ChipText = _localization[device.State == CaptureDeviceState.Unplugged ? "Rec_Chip_Unplugged" : "Rec_Chip_Disabled"];
        }
        else if (_context.Sources.Service.IsMicrophoneAccessBlocked)
        {
            item.ChipText = _localization["Rec_Chip_Blocked"];
            item.ChipTone = RecordingTone.Error;
        }
        else if (device.IsBluetooth)
        {
            item.ChipText = _localization["Rec_Chip_Hint"];
            item.ChipTone = RecordingTone.Warn;
        }

        return item.WithSelf(ChooseItem);
    }

    private string DeviceDisplayName(CaptureDeviceInfo device)
        => device.Form switch
        {
            CaptureDeviceForm.Webcam => string.Format(_localization.CurrentCulture, _localization["Rec_Device_Webcam"], device.Name),
            CaptureDeviceForm.Headset when !device.Name.Contains("Headset", StringComparison.OrdinalIgnoreCase)
                => string.Format(_localization.CurrentCulture, _localization["Rec_Device_Headset"], device.Name),
            _ => device.Name,
        };

    private string ShortFormat(CaptureDeviceInfo device)
    {
        string channels = device.ChannelCount <= 1 ? _localization["Rec_Format_Mono"] : _localization["Rec_Format_Stereo"];
        return device.SampleRate > 0 ? channels + " · " + FormatKilohertz(device.SampleRate) : channels;
    }

    private string DeviceFormat(CaptureDeviceInfo device)
    {
        List<string> parts = [OperatingSystem.IsWindows() ? "WASAPI" : OperatingSystem.IsMacOS() ? "Core Audio" : "PipeWire/PulseAudio"];
        if (device.SampleRate > 0)
        {
            parts.Add(FormatKilohertz(device.SampleRate));
        }

        if (device.BitsPerSample > 0)
        {
            parts.Add(string.Format(_localization.CurrentCulture, _localization["Rec_Format_Bits"], device.BitsPerSample));
        }

        parts.Add(device.ChannelCount <= 1 ? _localization["Rec_Format_Mono"] : device.ChannelCount == 2 ? _localization["Rec_Format_Stereo"]
            : string.Format(_localization.CurrentCulture, _localization["Rec_Format_Channels"], device.ChannelCount));
        return string.Join(" · ", parts);
    }

    private string FormatKilohertz(double sampleRate) => (sampleRate / 1000.0).ToString("0.#", _localization.CurrentCulture) + " kHz";

    private static RecordingIcon IconOf(CaptureDeviceInfo device) => device.Form switch
    {
        CaptureDeviceForm.Webcam => RecordingIcon.Webcam,
        CaptureDeviceForm.Headset => RecordingIcon.Headset,
        CaptureDeviceForm.Microphone => RecordingIcon.Microphone,
        _ => RecordingIcon.Input,
    };

    private void BuildMicrophoneRows()
    {
        List<CaptureDeviceInfo> microphones = [.. _devices.Where(IsMicrophone).OrderBy(device => device.State != CaptureDeviceState.Active)];
        foreach (CaptureDeviceInfo device in microphones)
        {
            Rows.Add(DeviceRow(device));
        }

        AddMissingRow(RecordingPage.Microphones);
        int available = microphones.Count(device => device.State == CaptureDeviceState.Active);
        int unavailable = microphones.Count - available;
        ListNote = microphones.Count == 0 ? string.Empty
            : unavailable == 0 ? string.Format(_localization.CurrentCulture, _localization["Rec_List_Available"], available)
            : string.Format(_localization.CurrentCulture, _localization["Rec_List_AvailableUnplugged"], available, unavailable);
        if (microphones.Count == 0)
        {
            EmptyText = _localization["Rec_Empty_Microphones"];
        }
    }

    // Spielplatz: die Summe (empfohlen) und jeder Klangkörper einzeln – ohne Latenz, direkt aus der Engine.
    private void BuildPlaygroundRows()
    {
        ListNote = string.Empty;
        PlaygroundDefinition? playground = _context.Playground();
        if (playground is null || playground.Bodies.Count == 0)
        {
            EmptyText = _localization["Rec_Empty_Playground"];
            return;
        }

        RecordingSourceDefinition sum = new() { Kind = RecordingSourceKind.Playground, DisplayName = _localization["Rec_Playground_Sum"] };
        Rows.Add(new RecordingSourceItem(sum.DisplayName, _localization["Rec_Playground_SumDetail"], RecordingIcon.Note, sum, 0, true, true)
        {
            SourceChannelCount = 2,
            FormatText = _localization["Rec_Format_Playground"],
            MatchKey = MatchKeyOf(sum),
            PeakSource = () => PeakOfSource(sum),
            ChipText = _localization["Rec_Chip_Recommended"],
            ChipTone = RecordingTone.Accent,
        }.WithSelf(ChooseItem));
        Rows.Add(new RecordingListHeader(_localization["Rec_Group_PlaygroundBodies"]));
        foreach (PlaygroundBodyDefinition body in playground.Bodies)
        {
            RecordingSourceDefinition source = new() { Kind = RecordingSourceKind.Playground, Identifier = body.Identifier.ToString("D"), DisplayName = body.Name };
            Rows.Add(new RecordingSourceItem(body.Name, _localization["Rec_Playground_BodyDetail"], RecordingIcon.Note, source, 0, true, true)
            {
                SourceChannelCount = 2,
                FormatText = _localization["Rec_Format_Playground"],
                MatchKey = MatchKeyOf(source),
                PeakSource = () => PeakOfSource(source),
            }.WithSelf(ChooseItem));
        }

        AddMissingRow(RecordingPage.Playground);
    }

    private void BuildApplicationRows()
    {
        IRecordingSourceService service = _context.Sources.Service;
        ListNote = string.Empty;
        if (!service.IsApplicationCaptureSupported)
        {
            EmptyText = _localization["Rec_Empty_ApplicationsUnsupported"];
            return;
        }

        string playbackDevice = service.SystemPlaybackDeviceName;
        RecordingSourceDefinition exceptSelf = new() { Kind = RecordingSourceKind.SystemExceptSelf, DisplayName = _localization["Rec_App_ExceptSelf"] };
        RecordingSourceItem exceptSelfItem = new(exceptSelf.DisplayName, _localization["Rec_App_ExceptSelfDetail"], RecordingIcon.Speaker, exceptSelf, 0, true, true)
        {
            SourceChannelCount = 2,
            FormatText = _localization["Rec_Format_ProcessLoopbackExclude"],
            MatchKey = MatchKeyOf(exceptSelf),
            PeakSource = () => SessionPeak(excludeOwn: true),
            ChipText = _localization["Rec_Chip_Recommended"],
            ChipTone = RecordingTone.Accent,
        };
        Rows.Add(exceptSelfItem.WithSelf(ChooseItem));
        RecordingSourceDefinition system = new() { Kind = RecordingSourceKind.SystemPlayback, DisplayName = _localization["Rec_App_System"] };
        Rows.Add(new RecordingSourceItem(system.DisplayName, playbackDevice.Length > 0 ? playbackDevice : _localization["Rec_App_SystemDetail"], RecordingIcon.Monitor, system, 0, true, true)
        {
            SourceChannelCount = 2,
            FormatText = _localization["Rec_Format_Loopback"],
            MatchKey = MatchKeyOf(system),
            PeakSource = () => SessionPeak(excludeOwn: false),
        }.WithSelf(ChooseItem));
        Rows.Add(new RecordingListHeader(_localization["Rec_Group_ProgramsWithSound"], _localization["Rec_OnlyWithSound"]));
        int ownProcess = Environment.ProcessId;
        foreach (AudioApplicationInfo application in _applications
                     .Where(application => application.ProcessId != ownProcess && (!_showsOnlyApplicationsWithSound || application.HasAudioSession)
                         && (_applicationFilter.Length == 0 || application.ProgramName.Contains(_applicationFilter, StringComparison.CurrentCultureIgnoreCase)
                             || application.WindowTitle.Contains(_applicationFilter, StringComparison.CurrentCultureIgnoreCase)))
                     .OrderByDescending(application => application.HasAudioSession).ThenBy(application => application.ProgramName, StringComparer.CurrentCultureIgnoreCase))
        {
            Rows.Add(ApplicationRow(application));
        }

        AddMissingRow(RecordingPage.Applications);
        if (!Rows.OfType<RecordingSourceItem>().Any(item => item.Source.Kind == RecordingSourceKind.Application))
        {
            Rows.Add(new RecordingListHeader(_localization[_showsOnlyApplicationsWithSound ? "Rec_App_NoneWithSound" : "Rec_App_None"], isNote: true));
        }
    }

    private RecordingSourceItem ApplicationRow(AudioApplicationInfo application)
    {
        string name = application.WindowTitle.Length > 0 ? application.ProgramName + " · " + application.WindowTitle : application.ProgramName;
        RecordingSourceDefinition source = new() { Kind = RecordingSourceKind.Application, Identifier = application.ExecutablePath, DisplayName = application.ProgramName };
        string windows = application.WindowCount switch
        {
            0 => _localization["Rec_App_NoWindow"],
            1 => _localization["Rec_App_OneWindow"],
            _ => string.Format(_localization.CurrentCulture, _localization["Rec_App_Windows"], application.WindowCount),
        };
        int processId = application.ProcessId;
        RecordingSourceItem item = new(name, windows, RecordingIcons.ForApplication(application.ExecutablePath), source, 0, true, true)
        {
            SourceChannelCount = 2,
            FormatText = _localization["Rec_Format_ProcessLoopback"],
            MatchKey = MatchKeyOf(source),
            PeakSource = () => _sessionPeaks.TryGetValue(processId, out float peak) ? peak : 0f,
            WindowTitle = application.WindowTitle,
            WindowCount = application.WindowCount,
        };
        if (application.IsMuted)
        {
            item.ChipText = _localization["Rec_Chip_Muted"];
            item.ChipTone = RecordingTone.Warn;
        }

        return item.WithSelf(ChooseItem);
    }

    private void BuildDriveRows()
    {
        CultureInfo culture = _localization.CurrentCulture;
        foreach (OpticalDriveInfo drive in _drives)
        {
            RecordingSourceDefinition source = new() { Kind = RecordingSourceKind.AudioCd, Identifier = drive.Drive, DisplayName = drive.Name };
            bool isAudio = drive.DiscKind == OpticalDiscKind.AudioCd;
            string detail = drive.DiscKind switch
            {
                OpticalDiscKind.AudioCd => string.Format(culture, _localization["Rec_Cd_AudioDetail"], drive.TrackCount, FormatDuration(drive.TotalSeconds)),
                OpticalDiscKind.Data => _localization["Rec_Cd_Data"],
                OpticalDiscKind.Video => _localization["Rec_Cd_Video"],
                OpticalDiscKind.NotReady => _localization["Rec_Cd_NotReady"],
                _ => _localization["Rec_Cd_Empty"],
            };
            string name = string.Format(culture, _localization["Rec_Cd_DriveName"], drive.Drive, drive.Name);
            OpticalDriveInfo driveInfo = drive;
            RecordingSourceItem item = new(name, detail, RecordingIcon.Disc, source, 0, true, isAudio)
            {
                SourceChannelCount = 2,
                SourceSampleRate = 44_100,
                HasMeter = false,
                MatchKey = "C:" + drive.Drive.ToUpperInvariant(),
                FormatText = isAudio ? _localization["Rec_Format_Cd"] : string.Empty,
                ChooseCommand = new RelayCommand(() => SelectDrive(driveInfo)),
            };
            if (drive.DiscKind is OpticalDiscKind.Video or OpticalDiscKind.Data)
            {
                item.ChipText = _localization["Rec_Chip_Unsupported"];
            }

            Rows.Add(item);
        }

        ListNote = string.Empty;
        if (_drives.Count == 0)
        {
            EmptyText = _localization["Rec_Empty_Drives"];
        }

        // Ein Laufwerk mit Audio-CD ist gewählt (das der Spur, sonst das erste); wechselt die Disc, neu lesen.
        OpticalDriveInfo? chosen = _drives.FirstOrDefault(drive => _selectedDrive is not null && string.Equals(drive.Drive, _selectedDrive.Drive, StringComparison.OrdinalIgnoreCase))
            ?? _drives.FirstOrDefault(drive => drive.DiscKind == OpticalDiscKind.AudioCd
                && string.Equals(drive.Drive, Track.RecordingSource.Kind == RecordingSourceKind.AudioCd ? Track.RecordingSource.Identifier : drive.Drive, StringComparison.OrdinalIgnoreCase))
            ?? _drives.FirstOrDefault(drive => drive.DiscKind == OpticalDiscKind.AudioCd);
        if (chosen is not null && (_cdInfo is null || chosen != _selectedDrive))
        {
            _selectedDrive = chosen;
            LoadCd(chosen);
        }
        else if (chosen is null)
        {
            _selectedDrive = null;
            _cdInfo = null;
            CdTracks.Clear();
        }

        foreach (RecordingSourceItem item in Rows.OfType<RecordingSourceItem>().Where(item => item.IsAvailable))
        {
            if (_context.Sources.Service.ReadAudioCd(item.Source.Identifier) is AudioCdInfo disc && !disc.HasCdText)
            {
                item.ChipText = _localization["Rec_Chip_NoCdText"];
            }
        }
    }

    private void SelectDrive(OpticalDriveInfo drive)
    {
        if (drive.DiscKind != OpticalDiscKind.AudioCd)
        {
            return;
        }

        if (_isCdImporting)
        {
            return;
        }

        _selectedDrive = drive;
        LoadCd(drive);
        RefreshSelection();
    }

    /// <summary>Dauer „47:32“ oder „1:02:05“.</summary>
    public static string FormatDuration(double seconds)
    {
        TimeSpan span = TimeSpan.FromSeconds(Math.Max(0, Math.Round(seconds)));
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}" : $"{(int)span.TotalMinutes}:{span.Seconds:00}";
    }

    // Die Quelle der Spur fehlt auf diesem PC: gedimmt mit „Fehlt“ stehen lassen.
    private void AddMissingRow(RecordingPage page)
    {
        RecordingSourceDefinition current = Track.RecordingSource;
        if (current.Kind == RecordingSourceKind.Interface || PageOf(current) != page || Rows.OfType<RecordingSourceItem>().Any(item => item.MatchKey == MatchKeyOf(current)))
        {
            return;
        }

        if (current.Kind == RecordingSourceKind.Application && page == RecordingPage.Applications)
        {
            // Programm läuft gerade nicht: es nimmt beim nächsten Start wieder auf.
            RecordingSourceItem closed = new(current.DisplayName, _localization["Rec_App_NotRunning"], RecordingIcons.ForApplication(current.Identifier), current.Clone(), 0, true, false)
            {
                SourceChannelCount = 2,
                FormatText = _localization["Rec_Format_ProcessLoopback"],
                MatchKey = MatchKeyOf(current),
                ChipText = _localization["Rec_Chip_NotRunning"],
            };
            Rows.Add(closed);
            return;
        }

        RecordingSourceItem missing = new(current.DisplayName.Length > 0 ? current.DisplayName : current.Identifier, _localization["Rec_Missing_Detail"],
            current.Kind == RecordingSourceKind.AudioCd ? RecordingIcon.Disc : RecordingIcon.Microphone, current.Clone(), 0, false, false)
        {
            MatchKey = MatchKeyOf(current),
            ChipText = _localization["Rec_Chip_Missing"],
            ChipTone = RecordingTone.Error,
        };
        Rows.Add(missing);
    }

    private static RecordingPage PageOf(RecordingSourceDefinition source, IReadOnlyList<CaptureDeviceInfo> devices) => source.Kind switch
    {
        RecordingSourceKind.Device => devices.FirstOrDefault(device => string.Equals(device.Identifier, source.Identifier, StringComparison.OrdinalIgnoreCase)) is CaptureDeviceInfo device
            ? device.Form == CaptureDeviceForm.Line ? RecordingPage.Inputs : RecordingPage.Microphones
            : RecordingPage.Microphones,
        RecordingSourceKind.Application or RecordingSourceKind.SystemPlayback or RecordingSourceKind.SystemExceptSelf => RecordingPage.Applications,
        RecordingSourceKind.AudioCd => RecordingPage.AudioCd,
        RecordingSourceKind.Playground => RecordingPage.Playground,
        _ => RecordingPage.Inputs,
    };

    private RecordingPage PageOf(RecordingSourceDefinition source) => PageOf(source, _devices);

    private static string MatchKeyOfInterface(int channel, bool isStereo) => "I:" + channel.ToString(CultureInfo.InvariantCulture) + (isStereo ? ":S" : ":M");

    private static string MatchKeyOf(RecordingSourceDefinition source) => source.Kind switch
    {
        RecordingSourceKind.Device => "D:" + source.Identifier.ToUpperInvariant(),
        RecordingSourceKind.Application => "A:" + source.Identifier.ToUpperInvariant(),
        RecordingSourceKind.AudioCd => "C:" + source.Identifier.ToUpperInvariant(),
        RecordingSourceKind.Playground => "P:" + source.Identifier.ToUpperInvariant(),
        RecordingSourceKind.Interface => "I",
        _ => source.Kind.ToString(),
    };

    private string MatchKeyOfTrack()
    {
        TrackDefinition definition = Track.Runtime.Definition;
        RecordingSourceDefinition source = definition.RecordingSource;
        return source.Kind == RecordingSourceKind.Interface
            ? definition.AudioInputChannel < 0 ? string.Empty : MatchKeyOfInterface(definition.AudioInputChannel, definition.IsAudioInputStereo)
            : MatchKeyOf(source);
    }

    // ===== Wahl der Quelle =====

    private void ChooseItem(RecordingSourceItem item)
    {
        if (!item.IsAvailable)
        {
            return;
        }

        if (item.Source.Kind == RecordingSourceKind.AudioCd)
        {
            return;
        }

        TrackDefinition definition = Track.Runtime.Definition;
        RecordingSourceDefinition current = definition.RecordingSource;
        if (item.MatchKey == MatchKeyOfTrack())
        {
            return;
        }

        RecordingSourceDefinition source = item.Source.Clone();
        bool isAppLike = IsApplicationLike(source.Kind);
        bool wasAppLike = IsApplicationLike(current.Kind);
        bool monitoring = !isAppLike && source.Kind != RecordingSourceKind.Playground && (wasAppLike || definition.IsInputMonitoringEnabled);
        if (source.Kind == RecordingSourceKind.Interface && current.Kind == RecordingSourceKind.Interface)
        {
            // Anderer Kanal desselben Interfaces: Verstärkung und Experten-Einstellungen bleiben.
            source = current.Clone();
            source.SumsToMono = false;
        }

        Track.SetRecordingSource(source, item.Channel, item.IsStereo, monitoring);
    }

    private static bool IsApplicationLike(RecordingSourceKind kind)
        => kind is RecordingSourceKind.Application or RecordingSourceKind.SystemPlayback or RecordingSourceKind.SystemExceptSelf;

    private void RestoreLastSource()
    {
        if (Track.PreviousRecordingSetting is RecordingSetting previous)
        {
            Track.SetRecordingSource(previous.Source, previous.Channel, previous.IsStereo, previous.IsMonitoringEnabled);
            SelectedPage = PageOf(previous.Source);
        }
    }

    /// <summary>Kurzer Name einer Einstellung („Interface – Eingang 1“, „Webcam – USB-Kamera“).</summary>
    public string DescribeSetting(RecordingSetting setting)
    {
        ArgumentNullException.ThrowIfNull(setting);
        if (setting.Source.Kind == RecordingSourceKind.Interface)
        {
            return setting.Channel < 0 ? _localization["Audio_InputNone"]
                : string.Format(_localization.CurrentCulture, _localization["Rec_InterfaceName"], ChannelName(setting.Channel, setting.IsStereo));
        }

        return setting.Source.DisplayName.Length > 0 ? setting.Source.DisplayName : setting.Source.Identifier;
    }

    private void OnTrackRecordingSourceChanged(object? sender, EventArgs eventArguments)
    {
        RecordingPage page = PageOf(Track.RecordingSource);
        if (page != _page && Track.RecordingSource.Kind != RecordingSourceKind.Interface)
        {
            _page = page;
            OnPropertyChanged(nameof(SelectedPage));
            RebuildRows();
        }
        else if (!Rows.OfType<RecordingSourceItem>().Any(item => item.MatchKey == MatchKeyOfTrack()) && Track.RecordingSource.Kind != RecordingSourceKind.Interface)
        {
            RebuildRows();
        }
        else
        {
            WantedSourcesChanged?.Invoke(this, EventArgs.Empty);
            RefreshSelection();
        }

        ResetMeter();
        OnPropertyChanged(nameof(LastSourceText));
        OnPropertyChanged(nameof(HasLastSource));
        RestoreLastSourceCommand.NotifyCanExecuteChanged();
    }

    private void OnTrackPropertyChanged(object? sender, PropertyChangedEventArgs eventArguments)
    {
        switch (eventArguments.PropertyName)
        {
            case nameof(TrackViewModel.IsRecordArmed):
                OnPropertyChanged(nameof(IsArmed));
                break;
            case nameof(TrackViewModel.Name):
                OnPropertyChanged(nameof(TrackName));
                OnPropertyChanged(nameof(Title));
                break;
            case nameof(TrackViewModel.ColorResourceKey):
                OnPropertyChanged(nameof(TrackColorKey));
                break;
            default:
                break;
        }
    }

    private void OnLevelChanged(object? sender, PropertyChangedEventArgs eventArguments)
    {
        if (eventArguments.PropertyName == nameof(AreaLevel.Level))
        {
            RefreshLevel();
            RefreshDetail();
        }
    }

    private void RefreshLevel()
    {
        for (int index = 0; index < LevelChoices.Count; index++)
        {
            LevelChoices[index].IsSelected = index == Level.LevelIndex;
        }
    }

    // ===== Leere Liste und Hinweise =====

    private enum EmptyAction
    {
        None,
        AudioSettings,
    }

    private EmptyAction _emptyAction;

    private void RunEmptyAction()
    {
        if (_emptyAction == EmptyAction.AudioSettings)
        {
            _context.ShowAudioSettings?.Invoke();
        }
    }
}

/// <summary>Überschrift in der Liste („INTERFACE“, „PROGRAMME MIT TON“), wahlweise mit Schalter oder als Hinweiszeile.</summary>
public sealed class RecordingListHeader
{
    /// <summary>Erzeugt die Überschrift.</summary>
    public RecordingListHeader(string text, string switchText = "", bool isNote = false)
    {
        Text = text;
        SwitchText = switchText;
        IsNote = isNote;
    }

    /// <summary>Text.</summary>
    public string Text { get; }

    /// <summary>Beschriftung des Schalters rechts (leer = keiner).</summary>
    public string SwitchText { get; }

    /// <summary>Hat einen Schalter („nur mit Ton“).</summary>
    public bool HasSwitch => SwitchText.Length > 0;

    /// <summary>Hinweiszeile statt Überschrift (normaler Text, keine Großbuchstaben).</summary>
    public bool IsNote { get; }
}

/// <summary>Symbole der Programme nach ihrer Datei (Browser, Musik, Konferenz, Video).</summary>
public static class RecordingIcons
{
    private static readonly (string[] Names, RecordingIcon Icon)[] KnownPrograms =
    [
        (["chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "iexplore", "arc", "waterfox", "librewolf"], RecordingIcon.Globe),
        (["spotify", "vlc", "foobar2000", "winamp", "musicbee", "itunes", "wmplayer", "aimp", "groove", "music", "tidal", "deezer", "amazon music", "mediamonkey", "clementine", "audacious"], RecordingIcon.Note),
        (["teams", "ms-teams", "zoom", "discord", "skype", "slack", "webex", "ciscowebex", "signal", "whatsapp", "telegram"], RecordingIcon.People),
        (["netflix", "disneyplus", "primevideo", "mpc-hc", "mpc-hc64", "mpc-be64", "potplayer", "potplayermini64", "mpv", "kodi", "video.ui", "plex"], RecordingIcon.Film),
    ];

    /// <summary>Symbol eines Programms anhand des Dateinamens.</summary>
    public static RecordingIcon ForApplication(string executablePath)
    {
        // Windows-Pfade auch dort zerlegen, wo „\“ kein Trenner ist (Prüfungen unter Linux).
        string path = executablePath ?? string.Empty;
        int separator = path.LastIndexOfAny(['\\', '/']);
        string name = Path.GetFileNameWithoutExtension(separator >= 0 ? path[(separator + 1)..] : path).ToLowerInvariant();
        foreach ((string[] names, RecordingIcon icon) in KnownPrograms)
        {
            if (names.Contains(name))
            {
                return icon;
            }
        }

        return RecordingIcon.Application;
    }

    /// <summary>True für Webbrowser (alle Tabs werden gemeinsam aufgenommen).</summary>
    public static bool IsBrowser(string executablePath) => ForApplication(executablePath) == RecordingIcon.Globe;
}

internal static class RecordingSourceItemExtensions
{
    // Der Befehl einer Zeile braucht die Zeile selbst; so lässt er sich nach dem Erzeugen setzen.
    public static RecordingSourceItem WithSelf(this RecordingSourceItem item, Action<RecordingSourceItem> choose)
    {
        item.ChooseCommand = new RelayCommand(() => choose(item));
        return item;
    }
}
