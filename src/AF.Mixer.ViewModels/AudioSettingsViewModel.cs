using System.Globalization;
using System.Collections.ObjectModel;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Eine Auswahl im Dialog „Audio-Einstellungen“ (Abtastrate oder Puffergröße); Wert 0 = automatisch.</summary>
/// <param name="Value">Wert (Hz oder Samples).</param>
/// <param name="DisplayName">Angezeigter Text.</param>
public sealed record AudioChoice(int Value, string DisplayName)
{
    /// <inheritdoc />
    public override string ToString() => DisplayName;
}

/// <summary>
/// Auswahl von Treiber, Gerät, Abtastrate, Puffergröße und Eingang im Dialog „Audio-Einstellungen“. Die angebotenen
/// Abtastraten und Puffergrößen kommen vom Gerät (<see cref="IAudioOutputService.QueryCapabilities"/>) und werden bei
/// jedem Wechsel von Treiber, Gerät oder Modus neu abgefragt; eine passende Auswahl bleibt dabei erhalten.
/// </summary>
public sealed class AudioSettingsViewModel : ObservableObject
{
    private readonly IAudioOutputService _audioOutputService;
    private readonly ILocalizationService _localizationService;
    private AudioDriverKind _selectedDriverKind;
    private AudioDeviceInfo? _selectedDevice;
    private AudioDeviceInfo? _selectedInputDevice;
    private AudioChoice? _selectedSampleRate;
    private AudioChoice? _selectedBufferSize;
    private bool _isExclusive;
    private bool _isRefreshing;
    private string _driverPanelError = string.Empty;
    private AudioDeviceCapabilities _capabilities = AudioDeviceCapabilities.Unknown;

    /// <summary>Erzeugt das Modell mit den aktuellen Einstellungen.</summary>
    /// <param name="audioOutputService">Audioausgabe.</param>
    /// <param name="localizationService">Texte (Gerätenamen „Windows-Standard“, Abtastraten, Hinweise).</param>
    /// <param name="midiInputDeviceNames">Erkannte MIDI-Eingänge (nur Anzeige: alle sind automatisch aktiv).</param>
    public AudioSettingsViewModel(IAudioOutputService audioOutputService, ILocalizationService localizationService, IReadOnlyList<string>? midiInputDeviceNames = null)
    {
        ArgumentNullException.ThrowIfNull(audioOutputService);
        ArgumentNullException.ThrowIfNull(localizationService);
        _audioOutputService = audioOutputService;
        _localizationService = localizationService;
        MidiInputDeviceNames = midiInputDeviceNames ?? [];
        AudioOutputSettings currentSettings = audioOutputService.CurrentSettings;
        _selectedDriverKind = currentSettings.DriverKind;
        _isExclusive = currentSettings.IsExclusive && currentSettings.DriverKind == AudioDriverKind.Wasapi;
        ShowDriverControlPanelCommand = new RelayCommand(ShowDriverControlPanel, () => IsAsioSelected && _selectedDevice is not null);
        _isRefreshing = true;
        ReloadDevices(currentSettings.DeviceIdentifier);
        _isRefreshing = false;
        RefreshCapabilities(currentSettings.SampleRate, currentSettings.BufferSize);

        InputDevices.Add(new AudioDeviceInfo(AudioDriverKind.Wasapi, string.Empty, _localizationService["Audio_DefaultInput"]));
        InputDevices.Add(new AudioDeviceInfo(AudioDriverKind.Wasapi, AudioOutputSettings.NoInputDevice, _localizationService["Audio_NoInput"]));
        foreach (AudioDeviceInfo inputDevice in audioOutputService.GetAvailableInputDevices())
        {
            InputDevices.Add(inputDevice);
        }

        _selectedInputDevice = InputDevices.FirstOrDefault(device => device.Identifier == currentSettings.InputDeviceIdentifier) ?? InputDevices[0];
    }

    /// <summary>Aufnahmegeräte (WASAPI): Standard, keines, alle Geräte.</summary>
    public ObservableCollection<AudioDeviceInfo> InputDevices { get; } = [];

    /// <summary>Gewähltes Aufnahmegerät.</summary>
    public AudioDeviceInfo? SelectedInputDevice
    {
        get => _selectedInputDevice;
        set => SetProperty(ref _selectedInputDevice, value);
    }

    /// <summary>Erkannte MIDI-Eingänge.</summary>
    public IReadOnlyList<string> MidiInputDeviceNames { get; }

    /// <summary>True, wenn kein MIDI-Eingang gefunden wurde.</summary>
    public bool HasNoMidiInputDevices => MidiInputDeviceNames.Count == 0;

    /// <summary>Verfügbare Treiberarten.</summary>
    public IReadOnlyList<AudioDriverKind> DriverKinds { get; } = OperatingSystem.IsMacOS() ? [AudioDriverKind.Wasapi] : [AudioDriverKind.Wasapi, AudioDriverKind.Asio];

    /// <summary>Geräte der gewählten Treiberart.</summary>
    public ObservableCollection<AudioDeviceInfo> Devices { get; } = [];

    /// <summary>Wählbare Abtastraten: „automatisch“ (wie das Gerät) und die Raten, die das Gerät erlaubt.</summary>
    public ObservableCollection<AudioChoice> SampleRates { get; } = [];

    /// <summary>Wählbare Puffergrößen in Samples: „automatisch“ und die Größen, die das Gerät erlaubt.</summary>
    public ObservableCollection<AudioChoice> BufferSizes { get; } = [];

    /// <summary>Öffnet das Treiberfenster (ASIO) und liest danach die Werte des Treibers neu.</summary>
    public IRelayCommand ShowDriverControlPanelCommand { get; }

    /// <summary>Gewählte Treiberart.</summary>
    public AudioDriverKind SelectedDriverKind
    {
        get => _selectedDriverKind;
        set
        {
            if (SetProperty(ref _selectedDriverKind, value))
            {
                _isRefreshing = true;
                ReloadDevices(string.Empty);
                _isRefreshing = false;
                OnPropertyChanged(nameof(IsAsioSelected));
                OnPropertyChanged(nameof(IsWasapiSelected));
                ShowDriverControlPanelCommand.NotifyCanExecuteChanged();
                RefreshCapabilities(_selectedSampleRate?.Value ?? 0, _selectedBufferSize?.Value ?? 0);
            }
        }
    }

    /// <summary>True bei ASIO.</summary>
    public bool IsAsioSelected => _selectedDriverKind == AudioDriverKind.Asio;

    /// <summary>True bei WASAPI (exklusiver Modus wählbar).</summary>
    public bool IsWasapiSelected => _selectedDriverKind == AudioDriverKind.Wasapi;

    /// <summary>Gewähltes Gerät.</summary>
    public AudioDeviceInfo? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (SetProperty(ref _selectedDevice, value))
            {
                ShowDriverControlPanelCommand?.NotifyCanExecuteChanged();
                if (!_isRefreshing)
                {
                    RefreshCapabilities(_selectedSampleRate?.Value ?? 0, _selectedBufferSize?.Value ?? 0);
                }
            }
        }
    }

    /// <summary>WASAPI exklusiv: geringere Latenz und genaue Abtastrate, andere Programme sind solange stumm.</summary>
    public bool IsExclusive
    {
        get => _isExclusive;
        set
        {
            if (SetProperty(ref _isExclusive, value))
            {
                RefreshCapabilities(_selectedSampleRate?.Value ?? 0, _selectedBufferSize?.Value ?? 0);
            }
        }
    }

    /// <summary>True, wenn für die gewählte Treiberart kein Gerät gefunden wurde.</summary>
    public bool HasNoDevices => !Devices.Any(deviceInfo => deviceInfo.Identifier.Length > 0);

    /// <summary>Gewählte Abtastrate (Wert 0 = automatisch).</summary>
    public AudioChoice? SelectedSampleRate
    {
        get => _selectedSampleRate;
        set
        {
            if (SetProperty(ref _selectedSampleRate, value) && !_isRefreshing)
            {
                // Die Dauer der Puffer hängt von der Abtastrate ab: Beschriftungen neu.
                RebuildBufferSizes(_selectedBufferSize?.Value ?? 0);
                RaiseHintsChanged();
            }
        }
    }

    /// <summary>Gewählte Puffergröße (Wert 0 = automatisch).</summary>
    public AudioChoice? SelectedBufferSize
    {
        get => _selectedBufferSize;
        set
        {
            if (SetProperty(ref _selectedBufferSize, value))
            {
                RaiseHintsChanged();
            }
        }
    }

    /// <summary>Abtastrate, mit der das Gerät laufen wird (automatisch = Rate des Geräts).</summary>
    public int EffectiveSampleRate
        => _selectedSampleRate is { Value: > 0 } chosen ? chosen.Value : _capabilities.DeviceSampleRate > 0 ? _capabilities.DeviceSampleRate : 48_000;

    /// <summary>Puffergröße, mit der das Gerät laufen soll (automatisch = Vorgabe).</summary>
    public int EffectiveBufferSize => _selectedBufferSize is { Value: > 0 } chosen ? chosen.Value : _capabilities.AutomaticBufferSize;

    /// <summary>Verzögerung durch den Puffer („Puffer: 5,3 ms je Richtung“).</summary>
    public string LatencyText => string.Format(_localizationService.CurrentCulture, _localizationService["Audio_LatencyFormat"], FormatMilliseconds(BufferMilliseconds));

    /// <summary>Hinweis zur Abtastrate (Umrechnung durch Windows, Umstellung des Treibers); leer = keiner.</summary>
    public string SampleRateHint
    {
        get
        {
            int deviceRate = _capabilities.DeviceSampleRate;
            if (_selectedSampleRate is not { Value: > 0 } chosen || deviceRate <= 0 || chosen.Value == deviceRate)
            {
                return string.Empty;
            }

            string key = IsAsioSelected ? "Audio_SampleRateHintAsio" : _isExclusive ? "Audio_SampleRateHintExclusive" : "Audio_SampleRateHintShared";
            return string.Format(_localizationService.CurrentCulture, _localizationService[key], FormatKilohertz(chosen.Value), FormatKilohertz(deviceRate));
        }
    }

    /// <summary>Hinweis zur Puffergröße (Untergrenze von Windows, Vorgabe des Treibers).</summary>
    public string BufferHint
    {
        get
        {
            if (IsAsioSelected && _driverPanelError.Length > 0)
            {
                return _driverPanelError;
            }

            if (IsAsioSelected)
            {
                return string.Format(_localizationService.CurrentCulture, _localizationService["Audio_BufferHintAsio"], _capabilities.AutomaticBufferSize);
            }

            if (!_isExclusive && _capabilities.SharedDefaultBufferSize > 0)
            {
                // Geteilt, Takt von Windows bekannt: sagen, was der Niedriglatenz-Modus hier bringt (oder warum er nicht geht).
                CultureInfo culture = _localizationService.CurrentCulture;
                int lowLatencySize = _capabilities.SharedLowLatencyBufferSize;
                int deviceRate = _capabilities.DeviceSampleRate;
                if (lowLatencySize <= 0)
                {
                    return string.Format(culture, _localizationService["Audio_BufferHintNoLowLatency"], FormatMilliseconds(_capabilities.SharedDefaultBufferSize * 1000.0 / deviceRate));
                }

                if (EffectiveSampleRate != deviceRate)
                {
                    return string.Format(culture, _localizationService["Audio_BufferHintLowLatencyRate"], FormatKilohertz(deviceRate), FormatMilliseconds(lowLatencySize * 1000.0 / deviceRate));
                }

                return IsSharedLowLatencySelected
                    ? string.Format(culture, _localizationService["Audio_BufferHintLowLatency"], FormatMilliseconds(BufferMilliseconds))
                    : string.Format(culture, _localizationService["Audio_BufferHintLowLatencyAvailable"], FormatMilliseconds(lowLatencySize * 1000.0 / deviceRate));
            }

            double minimum = _capabilities.MinimumLatencyMilliseconds;
            return !_isExclusive && minimum > 0 && BufferMilliseconds < minimum - 0.05
                ? string.Format(_localizationService.CurrentCulture, _localizationService["Audio_BufferHintWindowsMinimum"], FormatMilliseconds(minimum))
                : _localizationService["Audio_LatencyHint"];
        }
    }

    /// <summary>WASAPI geteilt: Der kleine Puffer des Niedriglatenz-Modus von Windows ist gewählt.</summary>
    public bool IsSharedLowLatencySelected
        => IsWasapiSelected && !_isExclusive && _capabilities.SharedLowLatencyBufferSize > 0
            && _selectedBufferSize?.Value == _capabilities.SharedLowLatencyBufferSize && EffectiveSampleRate == _capabilities.DeviceSampleRate;

    /// <summary>True, wenn ein Hinweis zur Abtastrate angezeigt wird.</summary>
    public bool HasSampleRateHint => SampleRateHint.Length > 0;

    private double BufferMilliseconds => EffectiveBufferSize * 1000.0 / EffectiveSampleRate;

    /// <summary>Die gewählten Einstellungen.</summary>
    public AudioOutputSettings ToSettings()
        => new(
            _selectedDriverKind,
            _selectedDevice?.Identifier ?? string.Empty,
            _selectedBufferSize?.Value ?? AudioOutputSettings.AutomaticBufferSize,
            _selectedInputDevice?.Identifier ?? string.Empty,
            _selectedSampleRate?.Value ?? AudioOutputSettings.AutomaticSampleRate,
            _isExclusive && IsWasapiSelected);

    private void ShowDriverControlPanel()
    {
        _driverPanelError = string.Empty;
        try
        {
            _audioOutputService.ShowDriverControlPanel(_selectedDevice?.Identifier ?? string.Empty);
        }
        catch (InvalidOperationException exception)
        {
            // Treiber belegt oder fehlerhaft: statt eines Absturzes den Grund unter der Pufferliste zeigen.
            _driverPanelError = _localizationService["Audio_DriverPanelFailed"] + " " + exception.Message;
        }

        // Im Treiberfenster können sich Vorgabe der Puffergröße und Abtastrate geändert haben.
        RefreshCapabilities(_selectedSampleRate?.Value ?? 0, _selectedBufferSize?.Value ?? 0);
    }

    private void ReloadDevices(string preferredIdentifier)
    {
        _driverPanelError = string.Empty;
        Devices.Clear();
        if (_selectedDriverKind == AudioDriverKind.Wasapi)
        {
            // Leere Kennung = Standardgerät von Windows; die Ausgabe wechselt dann automatisch mit.
            Devices.Add(new AudioDeviceInfo(AudioDriverKind.Wasapi, string.Empty, _localizationService["Audio_DefaultDevice"]));
        }

        foreach (AudioDeviceInfo deviceInfo in _audioOutputService.GetAvailableDevices(_selectedDriverKind))
        {
            Devices.Add(deviceInfo);
        }

        SelectedDevice = Devices.FirstOrDefault(deviceInfo => deviceInfo.Identifier == preferredIdentifier) ?? Devices.FirstOrDefault();
        OnPropertyChanged(nameof(HasNoDevices));
    }

    private void RefreshCapabilities(int preferredSampleRate, int preferredBufferSize)
    {
        _capabilities = _selectedDevice is null && IsAsioSelected
            ? AudioDeviceCapabilities.Unknown
            : _audioOutputService.QueryCapabilities(_selectedDriverKind, _selectedDevice?.Identifier ?? string.Empty, _isExclusive && IsWasapiSelected);

        _isRefreshing = true;
        SampleRates.Clear();
        string automaticRate = _capabilities.DeviceSampleRate > 0
            ? string.Format(_localizationService.CurrentCulture, _localizationService["Audio_AutomaticWithValue"], FormatKilohertz(_capabilities.DeviceSampleRate))
            : _localizationService["Audio_Automatic"];
        SampleRates.Add(new AudioChoice(AudioOutputSettings.AutomaticSampleRate, automaticRate));
        foreach (int sampleRate in _capabilities.SampleRates)
        {
            SampleRates.Add(new AudioChoice(sampleRate, FormatKilohertz(sampleRate)));
        }

        SelectedSampleRate = SampleRates.FirstOrDefault(choice => choice.Value == preferredSampleRate) ?? SampleRates[0];
        _isRefreshing = false;
        RebuildBufferSizes(preferredBufferSize);
        RaiseHintsChanged();
    }

    private void RebuildBufferSizes(int preferredBufferSize)
    {
        bool wasRefreshing = _isRefreshing;
        _isRefreshing = true;
        int sampleRate = EffectiveSampleRate;
        BufferSizes.Clear();
        int automaticSize = _capabilities.AutomaticBufferSize;
        string automaticKey = IsAsioSelected ? "Audio_BufferAutomaticAsio" : "Audio_BufferAutomatic";
        BufferSizes.Add(new AudioChoice(AudioOutputSettings.AutomaticBufferSize, string.Format(
            _localizationService.CurrentCulture, _localizationService[automaticKey], automaticSize, FormatMilliseconds(automaticSize * 1000.0 / sampleRate))));
        // Exklusiv lässt Windows keine Puffer unter dem kleinsten Takt des Geräts zu.
        double minimumMilliseconds = IsWasapiSelected && _isExclusive ? _capabilities.MinimumLatencyMilliseconds : 0.0;
        if (IsWasapiSelected && !_isExclusive && _capabilities.SharedDefaultBufferSize > 0 && _capabilities.DeviceSampleRate > 0)
        {
            // Geteilt: Unter dem normalen Takt von Windows gibt es genau einen Puffer – den kleinsten des Treibers im
            // Niedriglatenz-Modus, und nur bei der Abtastrate des Geräts. Andere kleine Größen würden nichts bewirken.
            minimumMilliseconds = _capabilities.SharedDefaultBufferSize * 1000.0 / _capabilities.DeviceSampleRate;
            int lowLatencySize = _capabilities.SharedLowLatencyBufferSize;
            if (lowLatencySize > 0 && sampleRate == _capabilities.DeviceSampleRate)
            {
                BufferSizes.Add(new AudioChoice(lowLatencySize, string.Format(
                    _localizationService.CurrentCulture, _localizationService["Audio_BufferLowLatencyFormat"], lowLatencySize, FormatMilliseconds(lowLatencySize * 1000.0 / sampleRate))));
                if (preferredBufferSize > 0 && preferredBufferSize * 1000.0 / sampleRate < minimumMilliseconds - 0.05)
                {
                    // Ein früher gewählter kleiner Puffer meint diesen.
                    preferredBufferSize = lowLatencySize;
                }
            }
        }

        foreach (int bufferSize in _capabilities.BufferSizes.Where(size => size * 1000.0 / sampleRate >= minimumMilliseconds - 0.05 && BufferSizes.All(choice => choice.Value != size)))
        {
            BufferSizes.Add(new AudioChoice(bufferSize, string.Format(
                _localizationService.CurrentCulture, _localizationService["Audio_BufferSizeFormat"], bufferSize, FormatMilliseconds(bufferSize * 1000.0 / sampleRate))));
        }

        SelectedBufferSize = BufferSizes.FirstOrDefault(choice => choice.Value == preferredBufferSize) ?? BufferSizes[0];
        _isRefreshing = wasRefreshing;
    }

    private void RaiseHintsChanged()
    {
        OnPropertyChanged(nameof(EffectiveSampleRate));
        OnPropertyChanged(nameof(EffectiveBufferSize));
        OnPropertyChanged(nameof(LatencyText));
        OnPropertyChanged(nameof(SampleRateHint));
        OnPropertyChanged(nameof(HasSampleRateHint));
        OnPropertyChanged(nameof(BufferHint));
    }

    private string FormatKilohertz(int sampleRate) => (sampleRate / 1000.0).ToString("0.#", _localizationService.CurrentCulture) + " kHz";

    private string FormatMilliseconds(double milliseconds) => milliseconds.ToString("0.0", _localizationService.CurrentCulture) + " ms";
}
