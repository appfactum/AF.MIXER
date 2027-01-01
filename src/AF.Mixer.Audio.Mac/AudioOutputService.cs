using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels.Services;
using static AF.Mixer.Audio.Mac.CoreAudio;

namespace AF.Mixer.Audio.Mac;

/// <summary>
/// Tonausgabe unter macOS über Core Audio; <see cref="AudioDriverKind.Wasapi"/> steht hier dafür, ASIO gibt es nicht.
/// <para>
/// AF.MIXER läuft direkt im Takt des Geräts, ohne Umrechnung: Die gewählte Abtastrate und Puffergröße gelten für das
/// Gerät selbst. Andere Programme spielen weiter mit; im exklusiven Modus gehört das Gerät AF.MIXER allein.
/// </para>
/// <para>
/// Ist das Aufnahmegerät zugleich das Wiedergabegerät (Interface), kommen Ein- und Ausgang im selben Takt. Sonst läuft
/// der Eingang getrennt, und der Eingangspuffer der Engine gleicht Uhr und Abtastrate aus.
/// </para>
/// </summary>
public sealed class AudioOutputService : IAudioOutputService
{
    private readonly Lock _outputLock = new();
    private readonly PropertyWatch _systemWatch;
    private AudioOutputSettings _settings = AudioOutputSettings.Default;
    private PropertyWatch? _deviceWatch;
    private CoreAudioStream? _output;
    private CoreAudioStream? _input;
    private CoreAudioDevice? _active;
    private uint _ownedDevice;
    private volatile int _activeSampleRate;
    private volatile bool _isOutputActive;
    private volatile bool _isUsingFallbackDevice;

    /// <summary>Erzeugt den Dienst und beobachtet die Geräte.</summary>
    public AudioOutputService()
    {
        _systemWatch = new PropertyWatch(SystemObject, onDevicesChanged, "dev#", "dOut");
        MicrophoneAccess.Granted += onMicrophoneGranted;
    }

    /// <inheritdoc />
    public event EventHandler<AudioDeviceChangeKind>? DevicesChanged;

    /// <inheritdoc />
    public AudioOutputSettings CurrentSettings => _settings;

    /// <inheritdoc />
    public string DeviceDescription { get; private set; } = string.Empty;

    /// <inheritdoc />
    public bool? IsHeadphoneOutput { get; private set; }

    /// <inheritdoc />
    public int OutputChannelCount { get; private set; } = 2;

    /// <inheritdoc />
    public double OutputLatencySeconds { get; private set; }

    /// <inheritdoc />
    public int ActiveBufferSize { get; private set; }

    /// <inheritdoc />
    public bool IsUsingFallbackDevice => _isUsingFallbackDevice;

    /// <inheritdoc />
    public IReadOnlyList<string> InputChannelNames { get; private set; } = [];

    /// <inheritdoc />
    public double InputLatencySeconds { get; private set; }

    /// <inheritdoc />
    public string InputDescription { get; private set; } = string.Empty;

    /// <summary>Kennung des Aufnahmegeräts, das als Interface-Eingang läuft; leer ohne Eingang.</summary>
    public string InputCaptureDeviceIdentifier { get; private set; } = string.Empty;

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetAvailableInputDevices()
        => [.. CoreAudioDevice.All().Where(device => device.InputChannelCount > 0).Select(device => new AudioDeviceInfo(AudioDriverKind.Wasapi, device.Identifier, device.Name))];

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetAvailableDevices(AudioDriverKind driverKind)
        => driverKind == AudioDriverKind.Asio ? []
            : [.. CoreAudioDevice.All().Where(device => device.OutputChannelCount > 0).Select(device => new AudioDeviceInfo(AudioDriverKind.Wasapi, device.Identifier, device.Name))];

    /// <inheritdoc />
    public void Configure(AudioOutputSettings settings)
    {
        StopOutput();
        lock (_outputLock)
        {
            // Aus einem Projekt oder einer Einstellung von Windows kann noch ASIO stehen.
            _settings = settings.DriverKind == AudioDriverKind.Asio ? AudioOutputSettings.Default : settings;
        }
    }

    /// <inheritdoc />
    public AudioDeviceCapabilities QueryCapabilities(AudioDriverKind driverKind, string deviceIdentifier, bool isExclusive)
    {
        if (driverKind == AudioDriverKind.Asio || findOutput(deviceIdentifier, out _) is not { } device)
        {
            return AudioDeviceCapabilities.Unknown;
        }

        int sampleRate = device.SampleRate;
        (int minimum, int maximum) = device.BufferRange();
        int[] bufferSizes = [.. AudioOutputSettings.StandardBufferSizes.Where(size => size >= minimum && size <= maximum)];
        return new AudioDeviceCapabilities(sampleRate, device.SampleRates(AudioOutputSettings.StandardSampleRates),
            bufferSizes.Length > 0 ? bufferSizes : AudioOutputSettings.StandardBufferSizes, AudioOutputSettings.AutomaticWasapiBufferSize(sampleRate));
    }

    /// <inheritdoc />
    public int QueryDeviceSampleRate()
    {
        lock (_outputLock)
        {
            if (findOutput(_settings.DeviceIdentifier, out _) is not { } device)
            {
                return _settings.SampleRate > 0 ? _settings.SampleRate : 48_000;
            }

            return _settings.SampleRate > 0 && device.SampleRates(AudioOutputSettings.StandardSampleRates).Contains(_settings.SampleRate) ? _settings.SampleRate : device.SampleRate;
        }
    }

    /// <inheritdoc />
    public void Start(PlaybackEngine playbackEngine)
    {
        ArgumentNullException.ThrowIfNull(playbackEngine);
        lock (_outputLock)
        {
            CoreAudioDevice device = findOutput(_settings.DeviceIdentifier, out bool isFallback) ?? throw new InvalidOperationException("No audio output device found.");
            try
            {
                start(playbackEngine, device);
            }
            catch
            {
                StopOutput();
                throw;
            }

            _isUsingFallbackDevice = isFallback;
            _isOutputActive = true;
        }
    }

    /// <inheritdoc />
    public void StopOutput()
    {
        lock (_outputLock)
        {
            _isOutputActive = false;
            ActiveBufferSize = 0;
            _deviceWatch?.Dispose();
            _deviceWatch = null;
            _input?.Dispose();
            _input = null;
            _output?.Dispose();
            _output = null;
            _active = null;
            if (_ownedDevice != 0)
            {
                // Dieselbe Eigenschaft gibt das Gerät wieder frei.
                _ = Write(_ownedDevice, "oink", Global, -1);
                _ownedDevice = 0;
            }

            InputCaptureDeviceIdentifier = string.Empty;
            InputChannelNames = [];
        }
    }

    /// <inheritdoc />
    /// <remarks>Alle Einstellungen eines Interfaces stehen im Audio-MIDI-Setup von macOS.</remarks>
    public void ShowDriverControlPanel(string asioDriverName)
        => Process.Start(new ProcessStartInfo("/usr/bin/open", ["-b", "com.apple.audio.AudioMIDISetup"]) { UseShellExecute = false })?.Dispose();

    /// <inheritdoc />
    public void SetKeepAwake(bool isKeptAwake) => PowerAssertion.Set(isKeptAwake);

    /// <inheritdoc />
    public void Dispose()
    {
        MicrophoneAccess.Granted -= onMicrophoneGranted;
        SetKeepAwake(false);
        StopOutput();
        _systemWatch.Dispose();
    }

    private static CoreAudioDevice? findOutput(string identifier, out bool isFallback)
    {
        CoreAudioDevice? chosen = identifier.Length == 0 ? null : CoreAudioDevice.All().FirstOrDefault(device => device.Identifier == identifier && device.OutputChannelCount > 0);
        isFallback = identifier.Length > 0 && chosen is null;
        return chosen ?? CoreAudioDevice.DefaultOutput() ?? CoreAudioDevice.All().FirstOrDefault(device => device.OutputChannelCount > 0);
    }

    private void start(PlaybackEngine engine, CoreAudioDevice device)
    {
        int sampleRate = (int)engine.SampleRate;
        if (_settings.IsExclusive)
        {
            Check(Write(device.Number, "oink", Global, Environment.ProcessId), device.Name + " (exclusive)");
            _ownedDevice = device.Number;
        }

        device.SetSampleRate(sampleRate);
        int bufferSize = device.SetBufferFrames(_settings.BufferSize > 0 ? _settings.BufferSize : AudioOutputSettings.AutomaticWasapiBufferSize(sampleRate));
        Model.CueMixDefinition cue = engine.Project.CueMix;
        OutputChannelCount = Math.Max(2, device.OutputChannelCount);
        EngineRenderer renderer = new(engine, cue.IsEnabled && OutputChannelCount >= cue.FirstOutputChannel + 2 ? OutputChannelCount : 2, cue.FirstOutputChannel);

        InputChannelNames = [];
        InputDescription = string.Empty;
        InputLatencySeconds = 0.0;
        engine.LiveInput.Configure(0);
        CoreAudioDevice? inputDevice = findInput();
        int sharedInputCount = inputDevice?.Number == device.Number ? Math.Min(inputDevice.InputChannelCount, LiveInputBuffer.MaximumChannelCount) : 0;
        if (sharedInputCount > 0)
        {
            engine.LiveInput.Configure(sharedInputCount);
            describeInput(engine, inputDevice!, sharedInputCount, bufferSize + device.LatencyFrames(Input), sampleRate);
        }

        _output = new CoreAudioStream(device.Number, bufferSize, renderer.ChannelCount, renderer.Render, sharedInputCount,
            sharedInputCount > 0 ? samples => engine.LiveInput.Write(samples, sharedInputCount) : null);
        if (inputDevice is not null && sharedInputCount == 0)
        {
            startSeparateInput(engine, inputDevice, bufferSize);
        }

        _output.Start();
        _active = device;
        _activeSampleRate = sampleRate;
        _deviceWatch = new PropertyWatch(device.Number, onDevicesChanged, "livn", "nsrt");
        ActiveBufferSize = bufferSize;
        OutputLatencySeconds = (bufferSize + device.LatencyFrames(Output)) / (double)sampleRate;
        IsHeadphoneOutput = device.IsHeadphone;
        DeviceDescription = $"{device.Name} · Core Audio{(_settings.IsExclusive ? " (Exclusive)" : string.Empty)} · {sampleRate / 1000.0:0.#} kHz · {bufferSize} Samples";
    }

    private CoreAudioDevice? findInput()
    {
        if (_settings.InputDeviceIdentifier == AudioOutputSettings.NoInputDevice)
        {
            return null;
        }

        string wanted = _settings.InputDeviceIdentifier;
        CoreAudioDevice? device = wanted.Length == 0 ? CoreAudioDevice.DefaultInput() : CoreAudioDevice.All().FirstOrDefault(candidate => candidate.Identifier == wanted);
        if (device is not { InputChannelCount: > 0 })
        {
            return null;
        }

        if (MicrophoneAccess.IsUndecided)
        {
            // Erst fragen, ohne darauf zu warten: Die Wiedergabe beginnt sofort, der Eingang kommt nach der Erlaubnis dazu.
            MicrophoneAccess.Request();
            return null;
        }

        return device;
    }

    // Neu starten, diesmal mit Eingang.
    private void onMicrophoneGranted(object? sender, EventArgs eventArguments)
    {
        if (_isOutputActive)
        {
            DevicesChanged?.Invoke(this, AudioDeviceChangeKind.DeviceFormatChanged);
        }
    }

    private void startSeparateInput(PlaybackEngine engine, CoreAudioDevice device, int bufferSize)
    {
        int channelCount = Math.Min(device.InputChannelCount, LiveInputBuffer.MaximumChannelCount);
        int deviceRate = device.SampleRate;
        try
        {
            int inputFrames = device.SetBufferFrames(bufferSize);
            engine.LiveInput.ConfigureAdaptive(channelCount, deviceRate, engine.SampleRate);
            CoreAudioStream input = new(device.Number, inputFrames, 0, null, channelCount, samples => engine.LiveInput.Write(samples, channelCount));
            _input = input;
            input.Start();
            describeInput(engine, device, channelCount, inputFrames + device.LatencyFrames(Input), deviceRate);
        }
        catch (InvalidOperationException exception)
        {
            // Kein nutzbares Aufnahmegerät: Die Wiedergabe läuft trotzdem.
            _input?.Dispose();
            _input = null;
            InputDescription = exception.Message;
            engine.LiveInput.Configure(0);
        }
    }

    private void describeInput(PlaybackEngine engine, CoreAudioDevice device, int channelCount, int latencyFrames, int sampleRate)
    {
        InputLatencySeconds = latencyFrames / (double)sampleRate;
        engine.InputLatencySeconds = InputLatencySeconds;
        InputChannelNames = device.InputNames(channelCount);
        InputDescription = $"{device.Name} · {channelCount} Core Audio";
        InputCaptureDeviceIdentifier = device.Identifier;
    }

    // Core Audio sagt nur, dass sich etwas geändert hat; was es für die laufende Ausgabe heißt, entscheidet der Vergleich.
    private void onDevicesChanged()
    {
        CoreAudioDevice? active = _active;
        if (!_isOutputActive || active is null)
        {
            return;
        }

        string chosenDevice = _settings.DeviceIdentifier;
        AudioDeviceChangeKind? change =
            !active.IsAlive || CoreAudioDevice.All().All(device => device.Identifier != active.Identifier) ? AudioDeviceChangeKind.DeviceUnavailable
            : _isUsingFallbackDevice && CoreAudioDevice.All().Any(device => device.Identifier == chosenDevice) ? AudioDeviceChangeKind.DeviceAvailableAgain
            // Ein allein belegtes Gerät ist nicht mehr das Standardgerät; das ist kein Wechsel durch den Benutzer.
            : (chosenDevice.Length == 0 || _isUsingFallbackDevice) && _ownedDevice == 0
                && CoreAudioDevice.DefaultOutput() is { } defaultDevice && defaultDevice.Identifier != active.Identifier ? AudioDeviceChangeKind.DefaultDeviceChanged
            : active.SampleRate != _activeSampleRate ? AudioDeviceChangeKind.DeviceFormatChanged
            : null;
        if (change is { } changeKind && _isOutputActive)
        {
            DevicesChanged?.Invoke(this, changeKind);
        }
    }
}
