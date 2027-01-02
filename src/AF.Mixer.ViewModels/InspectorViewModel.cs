using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Inspektor (linke Seite des Arbeitsplatzes) für die gewählte Spur. Standard: Instrument (Klang und MIDI-Eingang),
/// Lautstärke und Panorama, Effekte kompakt, Sends, Tipp. Einstieg: Avatar, Lautstärke und die drei Klangregler
/// Hall, Echo und Wärme. Die Stufe richtet sich nach dem Bereich „Arrangement“ (linke Seite).
/// </summary>
public sealed class InspectorViewModel : ObservableObject
{
    private const double MaximumWarmthDriveDecibels = 18.0;

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private TrackViewModel? _track;

    /// <summary>Erzeugt den Inspektor.</summary>
    public InspectorViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        OpenEffectCommand = new RelayCommand<EffectViewModel>(OpenEffect);
        OpenDeviceChainCommand = new RelayCommand(() => _main.ShowDevicesCommand.Execute(null));
        SetMidiInputCommand = new RelayCommand<string>(deviceName =>
        {
            if (_track is not null)
            {
                _track.MidiInputDevice = deviceName ?? string.Empty;
                OnPropertyChanged(nameof(MidiInputText));
            }
        });
        _localizationService.CultureChanged += (_, _) => RefreshAll();
    }

    /// <summary>Gewählte Spur.</summary>
    public TrackViewModel? Track => _track;

    /// <summary>Ausgewählter Audio-Clip (Abschnitt „Audio-Clip“); null ohne.</summary>
    public Recording.AudioClipEditorViewModel? AudioClip => _main.SelectedAudioClip;

    /// <summary>True mit ausgewähltem Audio-Clip.</summary>
    public bool HasAudioClip => _main.SelectedAudioClip is not null;

    /// <summary>True ab Stufe Experte (Tonhöhe, Datei, Originaltempo).</summary>
    public bool IsExpertLayout => _main.Complexity.Arrangement.IsExpert;

    /// <summary>True, wenn der Anteil im eigenen Kopfhörer-Mix gezeigt wird (ab Standard).</summary>
    public bool IsCueLevelVisible => _main.IsCueLevelVisible && IsStandardLayout;

    /// <summary>Kopfhörer-Mix geändert.</summary>
    public void RefreshCue() => OnPropertyChanged(nameof(IsCueLevelVisible));

    /// <summary>Meldet einen anderen Audio-Clip.</summary>
    public void RefreshAudioClip()
    {
        OnPropertyChanged(nameof(AudioClip));
        OnPropertyChanged(nameof(HasAudioClip));
    }

    /// <summary>True, wenn eine Spur gewählt ist.</summary>
    public bool HasTrack => _track is not null;

    /// <summary>Einfache Darstellung (Einstieg).</summary>
    public bool IsBeginnerLayout => _main.Complexity.Arrangement.IsBeginner;

    /// <summary>Vollständige Darstellung (Standard, Experte).</summary>
    public bool IsStandardLayout => !IsBeginnerLayout;

    /// <summary>Geräte-Ziel der Spur (Effekte, Arpeggiator).</summary>
    public DeviceTargetViewModel? DeviceTarget => _track is null ? null : _main.Devices?.TargetFor(_track);

    /// <summary>Effekte der Spur.</summary>
    public IReadOnlyList<EffectViewModel> Effects => DeviceTarget is DeviceTargetViewModel target ? [.. target.Effects] : [];

    /// <summary>True, wenn die Spur Effekte hat.</summary>
    public bool HasEffects => Effects.Count > 0;

    /// <summary>Menü „Effekt hinzufügen“.</summary>
    public IReadOnlyList<MenuEntryViewModel> AddEffectMenu => DeviceTarget?.AddEffectMenu ?? [];

    /// <summary>Öffnet die Geräte-Kette mit dem angeklickten Effekt.</summary>
    public IRelayCommand<EffectViewModel> OpenEffectCommand { get; }

    /// <summary>Öffnet die Geräte-Kette der Spur.</summary>
    public IRelayCommand OpenDeviceChainCommand { get; }

    /// <summary>Setzt den MIDI-Eingang (Parameter: Gerätename, leer = alle).</summary>
    public IRelayCommand<string> SetMidiInputCommand { get; }

    /// <summary>Auswahl des MIDI-Eingangs.</summary>
    public IReadOnlyList<MenuEntryViewModel> MidiInputMenu
    {
        get
        {
            List<MenuEntryViewModel> entries =
            [
                MenuEntryViewModel.Action(_localizationService["Input_AllMidi"], new RelayCommand(() => SetMidiInputCommand.Execute(string.Empty)), string.Empty, "Help_MidiInput", () => _track?.MidiInputDevice.Length == 0),
            ];
            entries.AddRange(_main.MidiDeviceNames.Select(deviceName => MenuEntryViewModel.Action(
                deviceName, new RelayCommand(() => SetMidiInputCommand.Execute(deviceName)), string.Empty, "Help_MidiInput", () => _track?.MidiInputDevice == deviceName)));
            return entries;
        }
    }

    /// <summary>Gewählter MIDI-Eingang als Text.</summary>
    public string MidiInputText => _track is null || _track.MidiInputDevice.Length == 0 ? _localizationService["Input_AllMidi"] : _track.MidiInputDevice;

    /// <summary>Auswahl des MIDI-Ausgangs: Gerät und Kanal.</summary>
    public IReadOnlyList<MenuEntryViewModel> MidiOutputMenu
    {
        get
        {
            List<MenuEntryViewModel> entries =
            [
                MenuEntryViewModel.Action(_localizationService["Output_NoMidi"], new RelayCommand(() => SetMidiOutput(string.Empty)), string.Empty, "Help_MidiOutput", () => _track?.MidiOutputDevice.Length == 0),
            ];
            entries.AddRange(_main.MidiOutputDeviceNames.Select(deviceName => MenuEntryViewModel.Action(
                deviceName, new RelayCommand(() => SetMidiOutput(deviceName)), string.Empty, "Help_MidiOutput", () => _track?.MidiOutputDevice == deviceName)));
            if (_track?.MidiOutputDevice.Length > 0)
            {
                entries.Add(MenuEntryViewModel.Separator());
                entries.Add(MenuEntryViewModel.Submenu(_localizationService["Output_MidiChannel"], [.. Enumerable.Range(0, 16).Select(channel => MenuEntryViewModel.Item(
                    (channel + 1).ToString(CultureInfo.InvariantCulture),
                    new RelayCommand(() =>
                    {
                        if (_track is not null)
                        {
                            _track.MidiOutputChannel = channel;
                        }
                    }),
                    _track.MidiOutputChannel == channel))]));
            }

            return entries;
        }
    }

    /// <summary>Gewählter MIDI-Ausgang als Text.</summary>
    public string MidiOutputText => _track?.MidiOutputText ?? _localizationService["Output_NoMidi"];

    /// <summary>Hall (Send zum ersten Bus) 0 … 1 – Einstieg.</summary>
    public double ReverbAmount
    {
        get => SendLevel(0);
        set => SetSendLevel(0, value);
    }

    /// <summary>Echo (Send zum zweiten Bus) 0 … 1 – Einstieg.</summary>
    public double EchoAmount
    {
        get => SendLevel(1);
        set => SetSendLevel(1, value);
    }

    /// <summary>Wärme (Sättigung) 0 … 1 – Einstieg. Legt bei Bedarf eine Sättigung in der Kette an.</summary>
    public double WarmthAmount
    {
        get => WarmthEffect() is EffectViewModel saturation && saturation.IsActive
            ? Math.Clamp(saturation.Parameters.First(parameter => parameter.Info.Identifier == "drive").Value / MaximumWarmthDriveDecibels, 0.0, 1.0)
            : 0.0;
        set => SetWarmth(Math.Clamp(value, 0.0, 1.0));
    }

    /// <summary>Hall als Text („35 %“).</summary>
    public string ReverbText => Percent(ReverbAmount);

    /// <summary>Echo als Text.</summary>
    public string EchoText => Percent(EchoAmount);

    /// <summary>Wärme als Text.</summary>
    public string WarmthText => Percent(WarmthAmount);

    /// <summary>Tipp zur Spur (abschaltbar; nicht in Stufe Experte der Hinweise).</summary>
    public string TipText
    {
        get
        {
            if (_track is null)
            {
                return string.Empty;
            }

            if (_main.MasterChannel?.HasClipped == true)
            {
                return _localizationService["Tip_MasterClipping"];
            }

            if (_track.Clips.Count == 0)
            {
                return _localizationService["Tip_NoClips"];
            }

            if (!HasEffects)
            {
                return _localizationService["Tip_NoEffects"];
            }

            return _track.IsDrumTrack ? _localizationService["Tip_Drums"] : _localizationService["Tip_SoundMenu"];
        }
    }

    /// <summary>True, wenn der Tipp angezeigt wird.</summary>
    public bool IsTipVisible => _track is not null && _main.AppSettings.ShowTips && !_main.Complexity.Hints.IsExpert;

    /// <summary>Zeigt eine Spur an.</summary>
    public void Load(TrackViewModel? track)
    {
        if (_track is not null)
        {
            _track.PropertyChanged -= OnTrackPropertyChanged;
            _track.SoundChanged -= OnTrackSoundChanged;
        }

        if (DeviceTarget is DeviceTargetViewModel previousTarget)
        {
            previousTarget.Effects.CollectionChanged -= OnEffectsChanged;
        }

        _track = track;
        if (_track is not null)
        {
            _track.PropertyChanged += OnTrackPropertyChanged;
            _track.SoundChanged += OnTrackSoundChanged;
        }

        if (DeviceTarget is DeviceTargetViewModel newTarget)
        {
            newTarget.Effects.CollectionChanged += OnEffectsChanged;
        }

        RefreshAll();
    }

    /// <summary>Stufe geändert.</summary>
    public void RefreshLevel()
    {
        OnPropertyChanged(nameof(IsBeginnerLayout));
        OnPropertyChanged(nameof(IsStandardLayout));
        OnPropertyChanged(nameof(IsExpertLayout));
        OnPropertyChanged(nameof(IsTipVisible));
    }

    /// <summary>Pro Bild: Werte, die sich ohne Ereignis ändern können (Übersteuerung für den Tipp).</summary>
    public void RefreshFromEngine()
    {
        if (_main.MasterChannel?.HasClipped == true)
        {
            OnPropertyChanged(nameof(TipText));
        }
    }

    /// <summary>Alle Anzeigen neu lesen.</summary>
    public void RefreshAll()
    {
        OnPropertyChanged(string.Empty);
    }

    private static string Percent(double amount) => Math.Round(amount * 100.0).ToString(CultureInfo.InvariantCulture) + " %";

    private void OnTrackPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArguments)
    {
        if (eventArguments.PropertyName is nameof(TrackViewModel.MidiInputDevice))
        {
            OnPropertyChanged(nameof(MidiInputText));
        }
        else if (eventArguments.PropertyName is nameof(TrackViewModel.MidiOutputText))
        {
            OnPropertyChanged(nameof(MidiOutputText));
            OnPropertyChanged(nameof(MidiOutputMenu));
        }
    }

    private void SetMidiOutput(string deviceName)
    {
        if (_track is not null)
        {
            _track.MidiOutputDevice = deviceName;
        }
    }

    private void OnTrackSoundChanged(object? sender, EventArgs eventArguments) => OnPropertyChanged(nameof(TipText));

    private void OnEffectsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs eventArguments)
    {
        OnPropertyChanged(nameof(Effects));
        OnPropertyChanged(nameof(HasEffects));
        OnPropertyChanged(nameof(WarmthAmount));
        OnPropertyChanged(nameof(WarmthText));
        OnPropertyChanged(nameof(TipText));
        OnPropertyChanged(nameof(AddEffectMenu));
    }

    private double SendLevel(int busIndex) => _track is not null && busIndex < _track.Sends.Count ? _track.Sends[busIndex].Level : 0.0;

    private void SetSendLevel(int busIndex, double level)
    {
        if (_track is null || busIndex >= _track.Sends.Count)
        {
            return;
        }

        _track.Sends[busIndex].Level = level;
        OnPropertyChanged(busIndex == 0 ? nameof(ReverbAmount) : nameof(EchoAmount));
        OnPropertyChanged(busIndex == 0 ? nameof(ReverbText) : nameof(EchoText));
    }

    private EffectViewModel? WarmthEffect() => DeviceTarget?.Effects.FirstOrDefault(effect => effect.KindInfo.Identifier == SaturationEffect.Kind);

    private void SetWarmth(double amount)
    {
        if (DeviceTarget is not DeviceTargetViewModel target || _main.Devices is not DevicesViewModel devices)
        {
            return;
        }

        if (WarmthEffect() is null)
        {
            if (amount <= 0.0)
            {
                return;
            }

            devices.AddEffect(target, SaturationEffect.Kind);
        }

        if (WarmthEffect() is EffectViewModel saturation)
        {
            if (!saturation.IsActive && amount > 0.0)
            {
                saturation.IsActive = true;
            }

            devices.ChangeParameter(saturation.Definition, "drive", amount * MaximumWarmthDriveDecibels);
            devices.ChangeParameter(saturation.Definition, "output", -amount * 6.0);
            saturation.Refresh();
        }

        OnPropertyChanged(nameof(WarmthAmount));
        OnPropertyChanged(nameof(WarmthText));
    }

    private void OpenEffect(EffectViewModel? effect)
    {
        if (_track is null)
        {
            return;
        }

        _main.ShowDevicesCommand.Execute(null);
        if (effect is not null && _main.Devices is DevicesViewModel devices)
        {
            devices.HighlightedEffect = effect;
        }
    }
}
