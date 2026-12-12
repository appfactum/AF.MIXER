using System.Collections.ObjectModel;
using System.Globalization;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>Rechte Seite des Aufnahme-Fensters: Kopf der gewählten Quelle, Hinweise und Einstellungen.</summary>
public sealed partial class RecordingWindowViewModel
{
    private string _channelSignature = string.Empty;
    private StatusAction _statusAction;

    private enum StatusAction
    {
        None,
        MicrophonePrivacy,
        AudioSettings,
    }

    /// <summary>Eine Quelle ist gewählt (sonst steht rechts ein Hinweis).</summary>
    public bool HasSelection => _selectedItem is not null;

    /// <summary>Rechts steht nur der Hinweis (keine Quelle gewählt, keine Audio-CD).</summary>
    public bool ShowsNoSelection => !HasStandardDetail && !HasCdPanel;

    /// <summary>Text rechts ohne gewählte Quelle.</summary>
    public string NoSelectionText { get; private set; } = string.Empty;

    /// <summary>Symbol der gewählten Quelle.</summary>
    public RecordingIcon DetailIcon => _selectedItem?.Icon ?? RecordingIcon.Input;

    /// <summary>Name der gewählten Quelle.</summary>
    public string DetailName { get; private set; } = string.Empty;

    /// <summary>Zweite Zeile (Programme: Fenster).</summary>
    public string DetailSubtitle { get; private set; } = string.Empty;

    /// <summary>True mit zweiter Zeile.</summary>
    public bool HasDetailSubtitle => DetailSubtitle.Length > 0;

    /// <summary>Format („WASAPI · 48 kHz · 16 Bit · Mono · Latenz 21 ms“).</summary>
    public string DetailFormat { get; private set; } = string.Empty;

    /// <summary>Zustand („Bereit“, „Gesperrt“ …).</summary>
    public string StatusText { get; private set; } = string.Empty;

    /// <summary>Ton des Zustands.</summary>
    public RecordingTone StatusTone { get; private set; }

    /// <summary>Symbol des Zustands (check, speaker, warn, lock oder leer).</summary>
    public string StatusIcon { get; private set; } = string.Empty;

    /// <summary>Knopf zum Beheben (leer = keiner).</summary>
    public string StatusActionText { get; private set; } = string.Empty;

    /// <summary>True mit Knopf zum Beheben.</summary>
    public bool HasStatusAction => StatusActionText.Length > 0;

    /// <summary>Behebt das Problem (Windows-Einstellung öffnen …).</summary>
    public IRelayCommand StatusActionCommand { get; }

    /// <summary>Hinweis des Coaches zur Quelle oder zum Problem.</summary>
    public string CoachText { get; private set; } = string.Empty;

    /// <summary>Ton des Hinweises (Akzent oder Warnung).</summary>
    public RecordingTone CoachTone { get; private set; } = RecordingTone.Accent;

    /// <summary>Hinweis oben (Programme) statt unten.</summary>
    public bool IsCoachAtTop { get; private set; }

    /// <summary>True mit Hinweis oben.</summary>
    public bool HasTopCoach => IsCoachAtTop && CoachText.Length > 0;

    /// <summary>True mit Hinweis unten.</summary>
    public bool HasBottomCoach => !IsCoachAtTop && CoachText.Length > 0;

    /// <summary>Kleine Zeile ganz unten („Gespräche nur mit Einverständnis …“).</summary>
    public string NoteText { get; private set; } = string.Empty;

    /// <summary>True mit Zeile ganz unten.</summary>
    public bool HasNote => NoteText.Length > 0;

    /// <summary>Kanal, Verstärkung, Mithören und Projekt-Rate (ab Stufe Standard).</summary>
    public bool ShowsStandardFields => _selectedItem is not null && Level.IsAtLeastStandard;

    /// <summary>Phase, Rohsignal, Latenzausgleich, Puffer (Stufe Experte).</summary>
    public bool ShowsExpertFields => _selectedItem is not null && Level.IsExpert;

    /// <summary>Wahl des Kanals.</summary>
    public ObservableCollection<RecordingChoice> ChannelChoices { get; } = [];

    /// <summary>Hinweis neben der Kanalwahl.</summary>
    public string ChannelNote { get; private set; } = string.Empty;

    /// <summary>True mit Hinweis neben der Kanalwahl.</summary>
    public bool HasChannelNote => ChannelNote.Length > 0;

    /// <summary>Kleinster Wert der Verstärkung in dB.</summary>
    public static double GainMinimum => -GainRange;

    /// <summary>Größter Wert der Verstärkung in dB.</summary>
    public static double GainMaximum => GainRange;

    /// <summary>Verstärkung in dB (digital in AF.MIXER); Ziehen ergibt einen Rückgängig-Schritt.</summary>
    public double GainDecibels
    {
        get => Track.RecordingSource.GainDecibels;
        set
        {
            double clamped = Math.Round(Math.Clamp(value, -GainRange, GainRange), 1);
            if (Math.Abs(clamped - Track.RecordingSource.GainDecibels) < 0.05)
            {
                return;
            }

            ApplySource(source => source.GainDecibels = clamped, "RecordingGain");
        }
    }

    /// <summary>Verstärkung als Text („+6,0 dB“).</summary>
    public string GainText => RecordingMeterScale.FormatDecibels(Track.RecordingSource.GainDecibels, _localization.CurrentCulture);

    /// <summary>Wahl des Mithörens.</summary>
    public IReadOnlyList<RecordingChoice> MonitorChoices => _monitorChoices ??=
    [
        new RecordingChoice(_localization["Rec_Monitor_Off"], new RelayCommand(() => SetMonitoring(false, false))),
        new RecordingChoice(_localization["Rec_Monitor_WhenArmed"], new RelayCommand(() => SetMonitoring(true, false))),
        new RecordingChoice(_localization["Rec_Monitor_Always"], new RelayCommand(() => SetMonitoring(true, true))),
    ];

    private RecordingChoice[]? _monitorChoices;

    /// <summary>Hinweis neben dem Mithören.</summary>
    public string MonitorNote { get; private set; } = string.Empty;

    /// <summary>True mit Hinweis neben dem Mithören.</summary>
    public bool HasMonitorNote => MonitorNote.Length > 0;

    /// <summary>Abtastrate des Projekts („44,1 kHz“).</summary>
    public string ProjectRateText { get; private set; } = string.Empty;

    /// <summary>Hinweis zur Abtastrate („wird umgerechnet“).</summary>
    public string ProjectRateNote { get; private set; } = string.Empty;

    /// <summary>Phase umkehren.</summary>
    public bool InvertsPhase
    {
        get => Track.RecordingSource.InvertsPhase;
        set
        {
            if (value != Track.RecordingSource.InvertsPhase)
            {
                ApplySource(source => source.InvertsPhase = value, "RecordingPhase");
            }
        }
    }

    /// <summary>Rohsignal ohne Klangverbesserung von Windows.</summary>
    public bool UsesRawSignal
    {
        get => Track.RecordingSource.UsesRawSignal;
        set
        {
            if (value != Track.RecordingSource.UsesRawSignal)
            {
                ApplySource(source => source.UsesRawSignal = value, "RecordingRaw");
            }
        }
    }

    /// <summary>Feld „Rohsignal“ (nur Aufnahmegeräte).</summary>
    public bool HasRawSignalField => _selectedItem?.Source.Kind == RecordingSourceKind.Device;

    /// <summary>Der Treiber bietet das Rohsignal an.</summary>
    public bool IsRawSignalAvailable { get; private set; }

    /// <summary>Hinweis zum Rohsignal.</summary>
    public string RawSignalNote { get; private set; } = string.Empty;

    /// <summary>Kleinster Latenzausgleich in ms.</summary>
    public static double LatencyOffsetMinimum => -LatencyOffsetRange;

    /// <summary>Größter Latenzausgleich in ms.</summary>
    public static double LatencyOffsetMaximum => LatencyOffsetRange;

    /// <summary>Latenzausgleich in ms zusätzlich zum gemessenen Wert.</summary>
    public double LatencyOffsetMilliseconds
    {
        get => Track.RecordingSource.LatencyOffsetMilliseconds;
        set
        {
            double clamped = Math.Round(Math.Clamp(value, -LatencyOffsetRange, LatencyOffsetRange), 1);
            if (Math.Abs(clamped - Track.RecordingSource.LatencyOffsetMilliseconds) >= 0.05)
            {
                ApplySource(source => source.LatencyOffsetMilliseconds = clamped, "RecordingLatency");
            }
        }
    }

    /// <summary>Latenzausgleich als Text („+2,5 ms“).</summary>
    public string LatencyOffsetText => RecordingMeterScale.FormatDecibels(Track.RecordingSource.LatencyOffsetMilliseconds, _localization.CurrentCulture, "ms");

    /// <summary>Puffer und Taktabweichung („Puffer 45 ms · Takt +0,012 %“).</summary>
    public string BufferText { get; private set; } = string.Empty;

    private void RefreshSelection()
    {
        string key = MatchKeyOfTrack();
        _selectedItem = null;
        foreach (RecordingSourceItem item in Rows.OfType<RecordingSourceItem>())
        {
            bool isSelected = _page == RecordingPage.AudioCd
                ? _selectedDrive is not null && item.MatchKey == "C:" + _selectedDrive.Drive.ToUpperInvariant()
                : key.Length > 0 && item.MatchKey == key;
            item.IsSelected = isSelected;
            if (isSelected)
            {
                _selectedItem = item;
            }
        }

        RefreshDetail();
    }

    private void RefreshDetail()
    {
        RecordingSourceItem? item = _selectedItem;
        TrackDefinition definition = Track.Runtime.Definition;
        RecordingSourceDefinition source = definition.RecordingSource;
        CultureInfo culture = _localization.CurrentCulture;
        CoachText = string.Empty;
        CoachTone = RecordingTone.Accent;
        IsCoachAtTop = false;
        NoteText = string.Empty;
        MonitorNote = string.Empty;
        ChannelNote = string.Empty;
        StatusActionText = string.Empty;
        _statusAction = StatusAction.None;
        if (item is null || _page == RecordingPage.AudioCd)
        {
            NoSelectionText = _page == RecordingPage.AudioCd
                ? _localization["Rec_NoSelection_Cd"]
                : definition.AudioInputChannel < 0 && source.Kind == RecordingSourceKind.Interface
                    ? _localization["Rec_NoSelection_None"]
                    : string.Format(culture, _localization["Rec_NoSelection_Elsewhere"], DescribeSetting(CurrentSetting()));
            DetailName = string.Empty;
            DetailSubtitle = string.Empty;
            DetailFormat = string.Empty;
            StatusText = string.Empty;
            ChannelChoices.Clear();
            _channelSignature = string.Empty;
            OnPropertyChanged(string.Empty);
            return;
        }

        bool isApplication = IsApplicationLike(item.Source.Kind);
        DetailName = item.Source.Kind == RecordingSourceKind.Application ? item.Source.DisplayName : item.Name;
        DetailSubtitle = item.Source.Kind == RecordingSourceKind.Application && item.WindowTitle.Length > 0
            ? item.WindowCount > 1
                ? string.Format(culture, _localization["Rec_App_WindowAndMore"], item.WindowTitle, item.WindowCount - 1)
                : string.Format(culture, _localization["Rec_App_WindowTitle"], item.WindowTitle)
            : string.Empty;
        DetailFormat = FormatLine(item);
        RefreshStatus(item);
        RefreshCoach(item);
        if (isApplication)
        {
            NoteText = _localization["Rec_Note_Consent"];
        }

        RefreshChannelChoices(item, definition, source);
        bool monitorsAlways = source.MonitorsAlways;
        bool whenArmed = definition.IsInputMonitoringEnabled && !monitorsAlways;
        MonitorChoices[0].IsSelected = !monitorsAlways && !definition.IsInputMonitoringEnabled;
        MonitorChoices[1].IsSelected = whenArmed;
        MonitorChoices[2].IsSelected = monitorsAlways;
        if (isApplication && MonitorChoices[0].IsSelected)
        {
            MonitorNote = _localization["Rec_Monitor_AppNote"];
        }
        else if (item.Source.Kind == RecordingSourceKind.SystemPlayback && !MonitorChoices[0].IsSelected)
        {
            MonitorNote = _localization["Rec_Monitor_FeedbackWarning"];
        }

        PlaybackEngine? engine = _context.Engine();
        double projectRate = engine?.SampleRate ?? 0;
        double sourceRate = SourceRateOf(item);
        ProjectRateText = projectRate > 0 ? FormatKilohertz(projectRate) : "–";
        ProjectRateNote = projectRate > 0 && sourceRate > 0 && Math.Abs(sourceRate - projectRate) > 0.5 ? _localization["Rec_Rate_Converted"]
            : item.Source.Kind == RecordingSourceKind.Interface ? _localization["Rec_Rate_SameClock"] : string.Empty;
        CaptureDeviceInfo? device = item.Source.Kind == RecordingSourceKind.Device
            ? _devices.FirstOrDefault(candidate => string.Equals(candidate.Identifier, item.Source.Identifier, StringComparison.OrdinalIgnoreCase))
            : null;
        IsRawSignalAvailable = device?.SupportsRawSignal ?? false;
        RawSignalNote = HasRawSignalField && !IsRawSignalAvailable ? _localization["Rec_Raw_NotOffered"] : string.Empty;
        RefreshBufferText();
        OnPropertyChanged(string.Empty);
    }

    private RecordingSetting CurrentSetting()
    {
        TrackDefinition definition = Track.Runtime.Definition;
        return new RecordingSetting(definition.RecordingSource, definition.AudioInputChannel, definition.IsAudioInputStereo, definition.IsInputMonitoringEnabled);
    }

    private double SourceRateOf(RecordingSourceItem item)
    {
        if (item.Source.Kind == RecordingSourceKind.Interface)
        {
            return _context.Engine()?.SampleRate ?? 0;
        }

        IRecordingSourceFeed? feed = _context.Sources.StreamOf(item.Source);
        return feed?.SampleRate ?? item.SourceSampleRate;
    }

    private string FormatLine(RecordingSourceItem item)
    {
        IRecordingSourceFeed? feed = item.Source.Kind == RecordingSourceKind.Interface ? null : _context.Sources.StreamOf(item.Source);
        string format = feed is not null && feed.FormatText.Length > 0 ? feed.FormatText : item.FormatText;
        double latencySeconds = item.Source.Kind == RecordingSourceKind.Interface ? 0 : feed?.Buffer.LatencySeconds ?? 0;
        if (latencySeconds > 0)
        {
            format += " · " + string.Format(_localization.CurrentCulture, _localization["Rec_Format_Latency"], Math.Round(latencySeconds * 1000));
        }

        return format;
    }

    private void RefreshStatus(RecordingSourceItem item)
    {
        (string key, RecordingTone tone, string icon) = StatusOf(item);
        StatusText = _localization[key];
        StatusTone = tone;
        StatusIcon = icon;
    }

    private (string Key, RecordingTone Tone, string Icon) StatusOf(RecordingSourceItem item)
    {
        if (!item.IsAvailable)
        {
            return item.Source.Kind == RecordingSourceKind.Application ? ("Rec_Status_NotRunning", RecordingTone.Neutral, string.Empty) : ("Rec_Status_Missing", RecordingTone.Error, "warn");
        }

        if (!_context.IsAudioRunning())
        {
            _statusAction = StatusAction.AudioSettings;
            StatusActionText = _localization["Rec_Action_AudioSettings"];
            return ("Rec_Status_AudioOff", RecordingTone.Neutral, string.Empty);
        }

        if (item.Source.Kind == RecordingSourceKind.Playground)
        {
            // Der Spielplatz liegt in der Engine: bereit, sobald der Ton läuft.
            return ("Rec_Status_Ready", RecordingTone.Ok, "check");
        }

        if (item.Source.Kind == RecordingSourceKind.Interface)
        {
            return _context.Engine()?.LiveInput.IsReceiving == true ? ("Rec_Status_Ready", RecordingTone.Ok, "check") : ("Rec_Status_Waiting", RecordingTone.Warn, "warn");
        }

        RecordingSourceProblem problem = _context.Sources.ProblemOf(item.Source);
        IRecordingSourceFeed? feed = _context.Sources.StreamOf(item.Source);
        switch (problem)
        {
            case RecordingSourceProblem.Missing:
                return ("Rec_Status_Missing", RecordingTone.Error, "warn");
            case RecordingSourceProblem.Disabled:
                return ("Rec_Status_Disabled", RecordingTone.Neutral, string.Empty);
            case RecordingSourceProblem.AccessBlocked:
                _statusAction = StatusAction.MicrophonePrivacy;
                StatusActionText = _localization["Rec_Action_PrivacySettings"];
                return ("Rec_Status_Blocked", RecordingTone.Error, "lock");
            case RecordingSourceProblem.InUse:
                return ("Rec_Status_InUse", RecordingTone.Warn, "warn");
            case RecordingSourceProblem.Silent:
                return ("Rec_Status_Silent", RecordingTone.Neutral, string.Empty);
            case RecordingSourceProblem.MutedInMixer:
                return ("Rec_Status_Muted", RecordingTone.Warn, "warn");
            case RecordingSourceProblem.Protected:
                return ("Rec_Status_Protected", RecordingTone.Error, "lock");
            case RecordingSourceProblem.Unsupported:
                return ("Rec_Status_Unsupported", RecordingTone.Neutral, string.Empty);
            case RecordingSourceProblem.NoDisc:
                return ("Rec_Status_NoDisc", RecordingTone.Neutral, string.Empty);
            case RecordingSourceProblem.Failed:
                return ("Rec_Status_Failed", RecordingTone.Error, "warn");
            default:
                break;
        }

        if (feed is null)
        {
            return ("Rec_Status_Opening", RecordingTone.Neutral, string.Empty);
        }

        return IsApplicationLike(item.Source.Kind) ? ("Rec_Status_Playing", RecordingTone.Ok, "speaker") : ("Rec_Status_Ready", RecordingTone.Ok, "check");
    }

    private void RefreshCoach(RecordingSourceItem item)
    {
        CultureInfo culture = _localization.CurrentCulture;
        RecordingSourceProblem problem = item.Source.Kind == RecordingSourceKind.Interface ? RecordingSourceProblem.None : _context.Sources.ProblemOf(item.Source);
        if (!item.IsAvailable && item.Source.Kind != RecordingSourceKind.Application)
        {
            problem = RecordingSourceProblem.Missing;
        }

        if (problem != RecordingSourceProblem.None)
        {
            CoachTone = RecordingTone.Warn;
            CoachText = problem switch
            {
                RecordingSourceProblem.Missing => string.Format(culture, _localization["Rec_Problem_Missing"], item.Name) + SimilarSourceHint(item),
                RecordingSourceProblem.Failed => string.Format(culture, _localization["Rec_Problem_Failed"], _context.Sources.ProblemDetailOf(item.Source)),
                _ => _localization["Rec_Problem_" + problem],
            };
            IsCoachAtTop = IsApplicationLike(item.Source.Kind);
            return;
        }

        if (!item.IsAvailable)
        {
            CoachText = _localization["Rec_Coach_AppNotRunning"];
            return;
        }

        CaptureDeviceInfo? device = item.Source.Kind == RecordingSourceKind.Device
            ? _devices.FirstOrDefault(candidate => string.Equals(candidate.Identifier, item.Source.Identifier, StringComparison.OrdinalIgnoreCase))
            : null;
        switch (item.Source.Kind)
        {
            case RecordingSourceKind.Interface:
                CoachText = _localization["Rec_Coach_Interface"];
                break;
            case RecordingSourceKind.Device when device is not null && device.IsBluetooth:
                CoachText = _localization["Rec_Coach_Bluetooth"];
                CoachTone = RecordingTone.Warn;
                break;
            case RecordingSourceKind.Device when device?.Form == CaptureDeviceForm.Webcam:
                CoachText = _localization["Rec_Coach_Webcam"];
                break;
            case RecordingSourceKind.Device when device?.Form is CaptureDeviceForm.Microphone or CaptureDeviceForm.Headset:
                CoachText = _localization["Rec_Coach_Microphone"];
                break;
            case RecordingSourceKind.Device:
                CoachText = _localization["Rec_Coach_LineDevice"];
                break;
            case RecordingSourceKind.Application:
                CoachText = RecordingIcons.IsBrowser(item.Source.Identifier) ? _localization["Rec_Coach_Browser"] : _localization["Rec_Coach_Application"];
                IsCoachAtTop = true;
                break;
            case RecordingSourceKind.SystemExceptSelf:
                CoachText = _localization["Rec_Coach_ExceptSelf"];
                IsCoachAtTop = true;
                break;
            case RecordingSourceKind.SystemPlayback:
                CoachText = _localization["Rec_Coach_System"];
                IsCoachAtTop = true;
                break;
            case RecordingSourceKind.Playground:
                CoachText = _localization["Rec_Coach_Playground"];
                break;
            default:
                break;
        }
    }

    // Fehlt die Quelle, schlägt das Fenster eine ähnliche vor (gleiche Bauform, verfügbar).
    private string SimilarSourceHint(RecordingSourceItem item)
    {
        if (item.Source.Kind != RecordingSourceKind.Device)
        {
            return string.Empty;
        }

        CaptureDeviceInfo? known = _devices.FirstOrDefault(device => string.Equals(device.Identifier, item.Source.Identifier, StringComparison.OrdinalIgnoreCase));
        CaptureDeviceForm form = known?.Form ?? (_page == RecordingPage.Inputs ? CaptureDeviceForm.Line : CaptureDeviceForm.Microphone);
        CaptureDeviceInfo? similar = _devices.FirstOrDefault(device => device.State == CaptureDeviceState.Active && device.Form == form
                && !string.Equals(device.Identifier, item.Source.Identifier, StringComparison.OrdinalIgnoreCase))
            ?? _devices.FirstOrDefault(device => device.State == CaptureDeviceState.Active && IsMicrophone(device) == (form != CaptureDeviceForm.Line));
        return similar is null ? string.Empty : " " + string.Format(_localization.CurrentCulture, _localization["Rec_Problem_Similar"], DeviceDisplayName(similar));
    }

    private void RefreshChannelChoices(RecordingSourceItem item, TrackDefinition definition, RecordingSourceDefinition source)
    {
        List<(string Key, int Channel, bool IsStereo, bool Sums, bool IsEnabled)> options = [];
        int first = Math.Max(0, definition.AudioInputChannel);
        switch (item.Source.Kind)
        {
            case RecordingSourceKind.Interface when item.IsStereo:
                options.Add(("Rec_Channel_Stereo", item.Channel, true, false, true));
                options.Add(("Rec_Channel_Sum", item.Channel, true, true, true));
                break;
            case RecordingSourceKind.Interface:
                options.Add(("Rec_Channel_Mono", item.Channel, false, false, true));
                options.Add(("Rec_Channel_Stereo", item.Channel, true, false, false));
                ChannelNote = _localization["Rec_Channel_PickPair"];
                break;
            case RecordingSourceKind.Device when item.SourceChannelCount <= 1:
                options.Add(("Rec_Channel_Mono", 0, false, false, true));
                options.Add(("Rec_Channel_Stereo", 0, true, false, false));
                ChannelNote = _localization["Rec_Channel_DeviceMono"];
                break;
            case RecordingSourceKind.Device:
                options.Add(("Rec_Channel_Left", 0, false, false, true));
                options.Add(("Rec_Channel_Right", 1, false, false, true));
                options.Add(("Rec_Channel_Stereo", 0, true, false, true));
                options.Add(("Rec_Channel_Sum", 0, true, true, true));
                break;
            default:
                options.Add(("Rec_Channel_Stereo", 0, true, false, true));
                options.Add(("Rec_Channel_Sum", 0, true, true, true));
                break;
        }

        string signature = string.Join("|", options.Select(option => option.Key + option.Channel + option.IsStereo + option.Sums + option.IsEnabled));
        if (signature != _channelSignature)
        {
            _channelSignature = signature;
            ChannelChoices.Clear();
            foreach ((string key, int channel, bool isStereo, bool sums, bool isEnabled) in options)
            {
                ChannelChoices.Add(new RecordingChoice(_localization[key], new RelayCommand(() => SetChannel(channel, isStereo, sums)), isEnabled));
            }
        }

        for (int index = 0; index < options.Count; index++)
        {
            (string _, int channel, bool isStereo, bool sums, bool _) = options[index];
            bool currentStereo = definition.IsAudioInputStereo || source.SumsToMono;
            ChannelChoices[index].IsSelected = first == channel && currentStereo == isStereo && source.SumsToMono == sums;
        }
    }

    private void SetChannel(int channel, bool isStereo, bool sumsToMono)
    {
        TrackDefinition definition = Track.Runtime.Definition;
        RecordingSourceDefinition source = definition.RecordingSource.Clone();
        source.SumsToMono = sumsToMono;
        Track.SetRecordingSource(source, channel, isStereo, definition.IsInputMonitoringEnabled, "RecordingChannel");
    }

    private void SetMonitoring(bool isMonitoringEnabled, bool monitorsAlways)
    {
        TrackDefinition definition = Track.Runtime.Definition;
        RecordingSourceDefinition source = definition.RecordingSource.Clone();
        source.MonitorsAlways = monitorsAlways;
        Track.SetRecordingSource(source, definition.AudioInputChannel, definition.IsAudioInputStereo, isMonitoringEnabled, "RecordingMonitor");
    }

    private void ApplySource(Action<RecordingSourceDefinition> change, string changeKind)
    {
        TrackDefinition definition = Track.Runtime.Definition;
        RecordingSourceDefinition source = definition.RecordingSource.Clone();
        change(source);
        Track.SetRecordingSource(source, definition.AudioInputChannel, definition.IsAudioInputStereo, definition.IsInputMonitoringEnabled, changeKind);
    }

    private void RefreshBufferText()
    {
        if (_selectedItem is null || _selectedItem.Source.Kind == RecordingSourceKind.Interface)
        {
            BufferText = _localization["Rec_Buffer_Interface"];
            return;
        }

        LiveInputBuffer? buffer = _context.Sources.StreamOf(_selectedItem.Source)?.Buffer;
        double engineRate = _context.Engine()?.SampleRate ?? 0;
        if (buffer is null || engineRate <= 0)
        {
            BufferText = "–";
            return;
        }

        double bufferMilliseconds = buffer.BufferingSeconds(engineRate) * 1000;
        double nominal = buffer.SourceSampleRate > 0 ? buffer.SourceSampleRate / engineRate : 1.0;
        double driftPercent = nominal > 0 ? ((buffer.CurrentStep / nominal) - 1.0) * 100 : 0;
        string drift = (driftPercent < 0 ? "−" : "+") + Math.Abs(driftPercent).ToString("0.000", _localization.CurrentCulture) + " %";
        BufferText = string.Format(_localization.CurrentCulture, _localization["Rec_Buffer_Text"], Math.Round(bufferMilliseconds), drift);
    }

    private void RunStatusAction()
    {
        switch (_statusAction)
        {
            case StatusAction.MicrophonePrivacy:
                _context.OpenMicrophonePrivacySettings?.Invoke();
                break;
            case StatusAction.AudioSettings:
                _context.ShowAudioSettings?.Invoke();
                break;
            default:
                break;
        }
    }
}
