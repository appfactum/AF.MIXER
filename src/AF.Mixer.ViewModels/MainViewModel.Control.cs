using System.Globalization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Automation;
using AF.Mixer.ViewModels.Control;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Steuerung von außen: MIDI-Learn (Regler und Tasten eines Controllers auf Werte und Befehle legen), Mackie Control
/// (Motorfader, Display, Transport) und Vorlagen für Tastenkürzel.
/// </summary>
public sealed partial class MainViewModel
{
    private const long ControlSurfaceIntervalMilliseconds = 50;

    private readonly MidiMappingEngine _mappingEngine = new();
    private readonly IMidiOutputService _midiOutputService;
    private MidiMappingDefinition[] _mappingSnapshot = [];
    private volatile bool _isMidiLearnActive;
    private volatile bool _isLearnTargetPending;
    private string _learnChannelKey = string.Empty;
    private string _learnTargetKey = string.Empty;
    private IReadOnlyList<MenuEntryViewModel> _midiLearnMenu = [];
    private MackieControlSurface? _mackie;
    private long _lastSurfaceRefresh;
    private IRelayCommand? _toggleMidiLearnCommand;

    /// <summary>MIDI-Learn an: erst einen Regler in AF.MIXER bedienen, dann einen am Controller.</summary>
    public bool IsMidiLearnActive
    {
        get => _isMidiLearnActive;
        set
        {
            if (_isMidiLearnActive == value)
            {
                return;
            }

            _isMidiLearnActive = value;
            _isLearnTargetPending = false;
            _learnChannelKey = string.Empty;
            _learnTargetKey = string.Empty;
            StatusText = _localizationService[value ? "MidiLearn_Started" : "MidiLearn_Stopped"];
            OnPropertyChanged();
        }
    }

    /// <summary>Schaltet MIDI-Learn um.</summary>
    public IRelayCommand ToggleMidiLearnCommand => _toggleMidiLearnCommand ??= new RelayCommand(() => IsMidiLearnActive = !IsMidiLearnActive);

    /// <summary>Zuweisungen des Projekts.</summary>
    public IReadOnlyList<MidiMappingDefinition> MidiMappings => _project.MidiMappings;

    /// <summary>Menü der MIDI-Learn-Taste: Zuweisungen (Modus, Entfernen), Befehl zuweisen, alle löschen.</summary>
    public IReadOnlyList<MenuEntryViewModel> MidiLearnMenu
    {
        get => _midiLearnMenu;
        private set => SetProperty(ref _midiLearnMenu, value);
    }

    /// <summary>Anzahl der Zuweisungen als Text (Tooltip).</summary>
    public string MidiMappingCountText => string.Format(_localizationService.CurrentCulture, _localizationService["MidiLearn_Count"], _project.MidiMappings.Count);

    /// <summary>Das verbundene Mackie-Control-Pult (null = keins).</summary>
    public MackieControlSurface? ControlSurface => _mackie;

    /// <summary>Namen der MIDI-Ausgänge (für die Einstellungen).</summary>
    public IReadOnlyList<string> MidiOutputDeviceNames => _midiOutputService.DeviceNames;

    /// <summary>Status der Mackie Control für die Einstellungen.</summary>
    public string ControlSurfaceStatusText => _mackie is null
        ? _localizationService["Mackie_Off"]
        : string.Format(_localizationService.CurrentCulture, _localizationService["Mackie_Connected"], _mackie.InputDeviceName, _midiOutputService.OpenDeviceName.Length > 0 ? _midiOutputService.OpenDeviceName : "–");

    /// <summary>
    /// Verbindet ein Mackie-Control-Pult (leerer Eingang = trennen) und merkt sich die Geräte in den Einstellungen.
    /// Nachrichten des Eingangs spielen danach keine Noten mehr.
    /// </summary>
    public void ConnectControlSurface(string inputDeviceName, string outputDeviceName)
    {
        _mackie?.Reset();
        _midiOutputService.Close();
        _mackie = null;
        _settings.MackieInputDeviceName = inputDeviceName ?? string.Empty;
        _settings.MackieOutputDeviceName = outputDeviceName ?? string.Empty;
        SaveSettings();
        if (_settings.MackieInputDeviceName.Length > 0)
        {
            if (_settings.MackieOutputDeviceName.Length > 0)
            {
                _midiOutputService.Open(_settings.MackieOutputDeviceName);
            }

            _mackie = new MackieControlSurface(this, _midiOutputService, _settings.MackieInputDeviceName);
            _mackie.Reset();
            _mackie.Refresh();
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_MackieConnected"], _settings.MackieInputDeviceName);
        }

        OnPropertyChanged(nameof(ControlSurface));
        OnPropertyChanged(nameof(ControlSurfaceStatusText));
    }

    /// <summary>Lernt den nächsten Controller-Knopf für einen Befehl (z. B. „transport.play“).</summary>
    public void BeginLearnCommand(string commandIdentifier)
    {
        if (!_commandsByIdentifier.TryGetValue(commandIdentifier, out AppCommandDefinition? definition))
        {
            return;
        }

        IsMidiLearnActive = true;
        SetLearnTarget(MidiMappingDefinition.CommandChannel, commandIdentifier, _localizationService[definition.TitleKey]);
    }

    /// <summary>Entfernt eine Zuweisung.</summary>
    public void RemoveMidiMapping(MidiMappingDefinition mapping)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        if (_project.MidiMappings.Remove(mapping))
        {
            _mappingEngine.Forget(mapping);
            OnMidiMappingsChanged();
        }
    }

    /// <summary>Setzt den Modus einer Zuweisung.</summary>
    public void SetMidiMappingMode(MidiMappingDefinition mapping, MidiMappingMode mode)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        mapping.Mode = mode;
        _mappingEngine.Forget(mapping);
        OnMidiMappingsChanged();
    }

    /// <summary>Löscht alle Zuweisungen des Projekts.</summary>
    public void ClearMidiMappings()
    {
        foreach (MidiMappingDefinition mapping in _project.MidiMappings)
        {
            _mappingEngine.Forget(mapping);
        }

        _project.MidiMappings.Clear();
        OnMidiMappingsChanged();
    }

    /// <summary>Verarbeitet eine Controller-Eingabe im UI-Thread: lernen oder Zuweisungen anwenden.</summary>
    /// <returns>True, wenn die Eingabe verbraucht wurde.</returns>
    public bool HandleControlInput(MidiControlInput input)
    {
        if (_isMidiLearnActive && _isLearnTargetPending)
        {
            LearnFrom(input);
            return true;
        }

        bool isHandled = false;
        foreach (MidiMappingDefinition mapping in _project.MidiMappings.ToArray())
        {
            if (MidiMappingEngine.Matches(mapping, input))
            {
                Apply(mapping, input);
                isHandled = true;
            }
        }

        return isHandled;
    }

    /// <summary>Text einer Zuweisung für Menüs („CC 21 · K1 → Bass: Lautstärke“).</summary>
    public string DescribeMidiMapping(MidiMappingDefinition mapping)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        return DescribeSource(mapping.Source, mapping.Number, mapping.Channel) + " → " + (ResolveControlTarget(mapping.ChannelKey, mapping.TargetKey)?.Name ?? _localizationService["MidiLearn_Missing"]);
    }

    /// <summary>Verschiebt die Abspielposition um Takte (Pult: Spulen).</summary>
    public void MoveTransportByBars(int bars)
    {
        if (_playbackEngine is null)
        {
            return;
        }

        MeterMap meter = TempoTrack.MeterMap;
        double position = _playbackEngine.TargetPositionBeats;
        int bar = meter.BarAtBeat(position + 1e-6);
        double barStart = meter.BarStartBeat(bar);
        int target = bars < 0 && position - barStart > 0.05 ? bar : bar + bars;
        _playbackEngine.SeekToBeat(meter.BarStartBeat(Math.Max(0, target)));
    }

    /// <summary>Verschiebt die Abspielposition um Schläge (Pult: Jog-Rad).</summary>
    public void MoveTransportByBeats(double beats)
    {
        if (_playbackEngine is not null)
        {
            _playbackEngine.SeekToBeat(Math.Max(0.0, _playbackEngine.TargetPositionBeats + beats));
        }
    }

    /// <summary>Beschreibung eines Ziels (Name, Bereich, Lesen, Setzen) – auch für Tests.</summary>
    internal ControlTarget? ResolveControlTarget(string channelKey, string targetKey)
    {
        if (channelKey == MidiMappingDefinition.CommandChannel)
        {
            return _commandsByIdentifier.TryGetValue(targetKey, out AppCommandDefinition? definition)
                ? new ControlTarget(_localizationService[definition.TitleKey], 0, 1, false, () => 0.0, _ => { }, () =>
                {
                    if (definition.Command.CanExecute(null))
                    {
                        definition.Command.Execute(null);
                    }
                })
                : null;
        }

        string channelName = ChannelDisplayName(channelKey);
        if (channelName.Length == 0)
        {
            return null;
        }

        TrackViewModel? track = Tracks.FirstOrDefault(candidate => candidate.ChannelKey == channelKey);
        if (track is not null && targetKey is MidiMappingDefinition.MuteTarget or MidiMappingDefinition.SoloTarget or MidiMappingDefinition.ArmTarget)
        {
            (string nameKey, Func<bool> get, Action<bool> set) = targetKey switch
            {
                MidiMappingDefinition.MuteTarget => ("Track_MuteTooltip", (Func<bool>)(() => track.IsMuted), (Action<bool>)(value => track.IsMuted = value)),
                MidiMappingDefinition.SoloTarget => ("Track_SoloTooltip", () => track.IsSoloed, value => track.IsSoloed = value),
                _ => ("Track_ArmTooltip", () => track.IsRecordArmed, value => track.IsRecordArmed = value),
            };
            return new ControlTarget(channelName + ": " + _localizationService[nameKey], 0, 1, true, () => get() ? 1.0 : 0.0, value => set(value >= 0.5));
        }

        AutomationTargetInfo? info = _automationHub?.FindChannel(channelKey) is AutomationChannel channel ? _automationHub.TargetInfo(channel, targetKey) : null;
        if (info is null)
        {
            return null;
        }

        string name = channelName + ": " + info.Name;
        if (targetKey == RoutingKeys.Volume)
        {
            (Func<double> get, Action<double> set)? access = channelKey == RoutingKeys.Master && MasterChannel is { } master
                ? (() => master.VolumeDecibels, value => master.VolumeDecibels = value)
                : track is not null ? (() => track.VolumeDecibels, value => track.VolumeDecibels = value)
                : GroupBuses.FirstOrDefault(bus => bus.ChannelKey == channelKey) is { } bus ? (() => bus.VolumeDecibels, value => bus.VolumeDecibels = value)
                : ReturnBuses.FirstOrDefault(returnBus => returnBus.ChannelKey == channelKey) is { } returnBus ? (() => returnBus.VolumeDecibels, value => returnBus.VolumeDecibels = value)
                : null;
            return access is { } volume ? new ControlTarget(name, info.Minimum, info.Maximum, false, volume.get, volume.set) : null;
        }

        if (targetKey == RoutingKeys.Pan)
        {
            (Func<double> get, Action<double> set)? access = track is not null ? (() => track.Pan, value => track.Pan = value)
                : GroupBuses.FirstOrDefault(bus => bus.ChannelKey == channelKey) is { } bus ? (() => bus.Pan, value => bus.Pan = value)
                : null;
            return access is { } pan ? new ControlTarget(name, info.Minimum, info.Maximum, false, pan.get, pan.set) : null;
        }

        if (track is not null && RoutingKeys.TryParseSend(targetKey, out int busIndex) && busIndex < track.Sends.Count)
        {
            SendViewModel send = track.Sends[busIndex];
            return new ControlTarget(name, info.Minimum, info.Maximum, false, () => send.Level, value => send.Level = value);
        }

        if (RoutingKeys.TryParseEffectParameter(targetKey, out Guid effectIdentifier, out string parameterIdentifier) && _devices is { } devices)
        {
            EffectDefinition? effect = devices.Targets.SelectMany(target => target.ChainDefinitions).FirstOrDefault(definition => definition.Identifier == effectIdentifier);
            if (effect is null)
            {
                return null;
            }

            double fallback = EffectCatalog.Find(effect.Kind)?.ResolveParameters().FirstOrDefault(parameter => parameter.Identifier == parameterIdentifier)?.DefaultValue ?? info.DefaultValue;
            return new ControlTarget(name, info.Minimum, info.Maximum, false, () => effect.Parameters.TryGetValue(parameterIdentifier, out double value) ? value : fallback, value => devices.ChangeParameter(effect, parameterIdentifier, value));
        }

        return null;
    }

    // Aus dem MIDI-Thread: Nachrichten des Pults, beim Lernen und für Zuweisungen in den UI-Thread geben.
    private bool TryRouteControlInput(MidiInputMessage message)
    {
        if (Volatile.Read(ref _mackie) is { } surface && surface.IsSurfaceDevice(message.DeviceName))
        {
            _dialogService.RunOnUiThread(() => surface.HandleInput(message));
            return true;
        }

        if (MidiControlInput.From(message) is not { } input)
        {
            return false;
        }

        bool isLearning = _isMidiLearnActive && _isLearnTargetPending;
        if (!isLearning && !Array.Exists(Volatile.Read(ref _mappingSnapshot), mapping => MidiMappingEngine.Matches(mapping, input)))
        {
            return false;
        }

        _dialogService.RunOnUiThread(() => HandleControlInput(input));
        return true;
    }

    // Einmal pro Bild: das Pult höchstens 20-mal pro Sekunde auffrischen.
    private void RefreshControlSurface()
    {
        if (_mackie is null)
        {
            return;
        }

        long now = Environment.TickCount64;
        if (now - _lastSurfaceRefresh >= ControlSurfaceIntervalMilliseconds)
        {
            _lastSurfaceRefresh = now;
            _mackie.Refresh();
        }
    }

    private void ConnectStoredControlSurface()
    {
        if (_settings.MackieInputDeviceName.Length > 0)
        {
            ConnectControlSurface(_settings.MackieInputDeviceName, _settings.MackieOutputDeviceName);
        }
    }

    private void NotifyControlTouched(string channelKey, string targetKey)
    {
        if (!_isMidiLearnActive)
        {
            return;
        }

        if (ResolveControlTarget(channelKey, targetKey) is { } target)
        {
            SetLearnTarget(channelKey, targetKey, target.Name);
        }
    }

    private void SetLearnTarget(string channelKey, string targetKey, string name)
    {
        _learnChannelKey = channelKey;
        _learnTargetKey = targetKey;
        _isLearnTargetPending = true;
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["MidiLearn_TargetChosen"], name);
    }

    private void LearnFrom(MidiControlInput input)
    {
        if (input.Source == MidiMappingSource.Note && !input.IsPress)
        {
            return;
        }

        ControlTarget? target = ResolveControlTarget(_learnChannelKey, _learnTargetKey);
        _isLearnTargetPending = false;
        if (target is null)
        {
            return;
        }

        // Eine Quelle steuert genau ein Ziel: alte Zuweisung derselben Quelle ersetzen.
        _project.MidiMappings.RemoveAll(existing => MidiMappingEngine.Matches(existing, input) && existing.DeviceName == input.DeviceName);
        MidiMappingDefinition mapping = new()
        {
            DeviceName = input.DeviceName,
            Channel = input.Channel,
            Source = input.Source,
            Number = input.Source == MidiMappingSource.PitchBend ? 0 : input.Number,
            ChannelKey = _learnChannelKey,
            TargetKey = _learnTargetKey,
            Mode = MidiMappingEngine.DefaultMode(input.Source, target.IsBoolean, target.Trigger is not null),
        };
        _project.MidiMappings.Add(mapping);
        OnMidiMappingsChanged();
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["MidiLearn_Assigned"], DescribeMidiMapping(mapping));
    }

    private void Apply(MidiMappingDefinition mapping, MidiControlInput input)
    {
        if (ResolveControlTarget(mapping.ChannelKey, mapping.TargetKey) is not { } target)
        {
            return;
        }

        double current = target.Maximum <= target.Minimum ? 0.0 : Math.Clamp((target.GetValue() - target.Minimum) / (target.Maximum - target.Minimum), 0.0, 1.0);
        MidiMappingAction action = _mappingEngine.Evaluate(mapping, input, current);
        switch (action.Kind)
        {
            case MidiMappingActionKind.Trigger:
                target.Trigger?.Invoke();
                break;
            case MidiMappingActionKind.Toggle when target.Trigger is not null:
                target.Trigger();
                break;
            case MidiMappingActionKind.Toggle:
                target.SetValue(target.IsBoolean ? (current >= 0.5 ? 0.0 : 1.0) : (current >= 0.5 ? target.Minimum : target.Maximum));
                break;
            case MidiMappingActionKind.SetValue:
                target.SetValue(target.IsBoolean ? (action.Normalized >= 0.5 ? 1.0 : 0.0) : target.Minimum + (action.Normalized * (target.Maximum - target.Minimum)));
                break;
        }
    }

    private void OnMidiMappingsChanged()
    {
        Volatile.Write(ref _mappingSnapshot, [.. _project.MidiMappings]);
        _hasUnsavedChanges = true;
        RefreshMidiLearnMenu();
        OnPropertyChanged(nameof(MidiMappings));
        OnPropertyChanged(nameof(MidiMappingCountText));
    }

    // Nach dem Laden eines Projekts und nach Sprachwechsel.
    private void RefreshMidiMappings()
    {
        Volatile.Write(ref _mappingSnapshot, [.. _project.MidiMappings]);
        RefreshMidiLearnMenu();
        OnPropertyChanged(nameof(MidiMappings));
        OnPropertyChanged(nameof(MidiMappingCountText));
    }

    private void RefreshMidiLearnMenu()
    {
        List<MenuEntryViewModel> entries = [];
        foreach (MidiMappingDefinition mapping in _project.MidiMappings)
        {
            MidiMappingDefinition current = mapping;
            List<MenuEntryViewModel> options = [];
            MidiMappingMode[] modes = current.IsCommand
                ? [MidiMappingMode.Trigger]
                : ResolveControlTarget(current.ChannelKey, current.TargetKey)?.IsBoolean == true
                    ? [MidiMappingMode.Toggle, MidiMappingMode.Absolute]
                    : [MidiMappingMode.Absolute, MidiMappingMode.Pickup, MidiMappingMode.Relative, MidiMappingMode.Toggle];
            options.AddRange(modes.Select(mode => MenuEntryViewModel.Item(_localizationService["MidiLearn_Mode" + mode], new RelayCommand(() => SetMidiMappingMode(current, mode)), current.Mode == mode)));
            options.Add(MenuEntryViewModel.Separator());
            options.Add(MenuEntryViewModel.Item(_localizationService["MidiLearn_Remove"], new RelayCommand(() => RemoveMidiMapping(current))));
            entries.Add(MenuEntryViewModel.Submenu(DescribeMidiMapping(current), options));
        }

        if (entries.Count > 0)
        {
            entries.Add(MenuEntryViewModel.Separator());
        }

        entries.Add(MenuEntryViewModel.Submenu(_localizationService["MidiLearn_AssignCommand"], [.. _commandsInOrder
            .GroupBy(definition => definition.GroupKey)
            .Select(group => MenuEntryViewModel.Submenu(_localizationService[group.Key].Replace("_", string.Empty, StringComparison.Ordinal), [.. group.Select(definition => MenuEntryViewModel.Item(
                _localizationService[definition.TitleKey],
                new RelayCommand(() => BeginLearnCommand(definition.Identifier))))]))]));
        if (_project.MidiMappings.Count > 0)
        {
            entries.Add(MenuEntryViewModel.Item(_localizationService["MidiLearn_ClearAll"], new RelayCommand(ClearMidiMappings)));
        }

        MidiLearnMenu = entries;
    }

    private string DescribeSource(MidiMappingSource source, int number, int channel)
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        string channelText = channel >= 0 ? " · " + string.Format(culture, _localizationService["MidiLearn_Channel"], channel + 1) : string.Empty;
        return source switch
        {
            MidiMappingSource.Note => string.Format(culture, _localizationService["MidiLearn_SourceNote"], KeyboardNoteName(number)) + channelText,
            MidiMappingSource.PitchBend => _localizationService["MidiLearn_SourcePitchBend"] + channelText,
            _ => string.Format(culture, _localizationService["MidiLearn_SourceControl"], number) + channelText,
        };
    }

    private static string KeyboardNoteName(int noteNumber)
    {
        string[] names = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
        return names[((noteNumber % 12) + 12) % 12] + ((noteNumber / 12) - 1).ToString(CultureInfo.InvariantCulture);
    }

    private string ChannelDisplayName(string channelKey)
    {
        if (channelKey == RoutingKeys.Master)
        {
            return _localizationService["Master_Label"];
        }

        return Tracks.FirstOrDefault(track => track.ChannelKey == channelKey)?.Name
            ?? GroupBuses.FirstOrDefault(bus => bus.ChannelKey == channelKey)?.Name
            ?? ReturnBuses.FirstOrDefault(bus => bus.ChannelKey == channelKey)?.Name
            ?? string.Empty;
    }
}

/// <summary>Ein steuerbares Ziel: Name, Bereich, Ein/Aus, Lesen, Setzen und (bei Befehlen) Auslösen.</summary>
/// <param name="Name">Anzeigename („Bass: Lautstärke“).</param>
/// <param name="Minimum">Kleinster Wert.</param>
/// <param name="Maximum">Größter Wert.</param>
/// <param name="IsBoolean">Ein/Aus-Ziel (Stumm, Solo, Aufnahme).</param>
/// <param name="GetValue">Liest den Wert.</param>
/// <param name="SetValue">Setzt den Wert (mit Rückgängig wie in der Oberfläche).</param>
/// <param name="Trigger">Löst einen Befehl aus (null bei Werten).</param>
internal sealed record ControlTarget(string Name, double Minimum, double Maximum, bool IsBoolean, Func<double> GetValue, Action<double> SetValue, Action? Trigger = null);
