using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Tonausgabe unter Linux. <see cref="AudioDriverKind.Wasapi"/> steht hier für das System-Audio (PipeWire oder
/// PulseAudio, jedes Gerät), <see cref="AudioDriverKind.Asio"/> für JACK (Interfaces, geringste Latenz).
/// <para>
/// Geteilt: Der Server rechnet eine abweichende Abtastrate um, der Takt folgt der gewählten Puffergröße. Exklusiv: Der
/// Server gibt das Gerät solange frei, und ALSA spielt direkt darauf. Läuft gar kein Server, spielt ALSA ebenfalls
/// direkt. Aufgenommen wird beim System-Audio immer über den Server; bei JACK kommen die Eingänge im selben Takt.
/// </para>
/// <para>
/// Gerätewechsel meldet der Server; sie kommen als <see cref="DevicesChanged"/> an. Fehlt das gewählte Gerät, spielt
/// ersatzweise das Standardgerät, bis es wieder da ist.
/// </para>
/// </summary>
public sealed class AudioOutputService : IAudioOutputService
{
    private const int PreferredSampleRate = 48_000;
    private const string JackIdentifier = "jack";
    private const string DirectPrefix = "plughw:";

    private static readonly string[] s_jackTools = ["qpwgraph", "qjackctl", "helvum", "patchage", "pavucontrol"];

    private readonly Lock _outputLock = new();
    private readonly PulseConnection _control = new("Geräte", isObserving: true);
    private readonly PulseConnection _streams = new("Wiedergabe", isObserving: false);
    private AudioOutputSettings _settings = AudioOutputSettings.Default;
    private PulseStream? _pulseOutput;
    private PulseStream? _pulseInput;
    private AlsaOutput? _alsaOutput;
    private JackOutput? _jack;
    private string _suspendedSink = string.Empty;
    private double _estimatedLatencySeconds;
    private volatile string _activeDevice = string.Empty;
    private volatile int _activeDeviceSampleRate;
    private volatile bool _isOutputActive;
    private volatile bool _isUsingFallbackDevice;

    /// <summary>Erzeugt den Dienst und beobachtet die Geräte.</summary>
    public AudioOutputService()
    {
        Engine.Graph.RealtimeThreadPriority.LinuxFallback = DesktopBus.RequestHighPriority;
        _control.Changed += (_, _) => onDevicesChanged();
        _ = Task.Run(_control.EnsureConnected);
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
    public double OutputLatencySeconds
    {
        get
        {
            // Der Server misst laufend mit (samt Gerät, bei Bluetooth mehrere Hundert Millisekunden).
            lock (_outputLock)
            {
                return _pulseOutput?.MeasuredLatencySeconds is > 0.0 and < 2.0 and var measured ? measured : _estimatedLatencySeconds;
            }
        }
    }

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

    /// <summary>Kennung des Aufnahmegeräts, das als Interface-Eingang läuft; leer bei JACK oder ohne Eingang.</summary>
    public string InputCaptureDeviceIdentifier { get; private set; } = string.Empty;

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetAvailableInputDevices()
        => [.. _control.Sources().Where(source => !source.IsMonitor).Select(source => new AudioDeviceInfo(AudioDriverKind.Wasapi, source.Name, source.Description))];

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetAvailableDevices(AudioDriverKind driverKind)
    {
        if (driverKind == AudioDriverKind.Asio)
        {
            lock (_outputLock)
            {
                if (_jack is not null)
                {
                    return [new AudioDeviceInfo(AudioDriverKind.Asio, JackIdentifier, "JACK")];
                }
            }

            using JackOutput? probe = JackOutput.TryOpen();
            return probe is null ? [] : [new AudioDeviceInfo(AudioDriverKind.Asio, JackIdentifier, "JACK")];
        }

        return _control.EnsureConnected()
            ? [.. _control.Sinks().Select(sink => new AudioDeviceInfo(AudioDriverKind.Wasapi, sink.Name, sink.Description))]
            : [.. alsaCards().Select(card => new AudioDeviceInfo(AudioDriverKind.Wasapi, card.DeviceName, card.Description))];
    }

    /// <inheritdoc />
    public void Configure(AudioOutputSettings settings)
    {
        StopOutput();
        lock (_outputLock)
        {
            _settings = settings;
        }
    }

    /// <inheritdoc />
    public AudioDeviceCapabilities QueryCapabilities(AudioDriverKind driverKind, string deviceIdentifier, bool isExclusive)
    {
        if (driverKind == AudioDriverKind.Asio)
        {
            return queryJackCapabilities();
        }

        PulseDevice? sink = findSink(deviceIdentifier, out _);
        string directDevice = directDeviceOf(sink, deviceIdentifier);
        if (sink is null && directDevice.Length == 0)
        {
            return AudioDeviceCapabilities.Unknown;
        }

        int deviceRate = sink?.SampleRate ?? PreferredSampleRate;
        IReadOnlyList<int> sampleRates = AudioOutputSettings.StandardSampleRates.Contains(deviceRate)
            ? AudioOutputSettings.StandardSampleRates
            : [.. AudioOutputSettings.StandardSampleRates.Append(deviceRate).Order()];
        double minimumLatency = 0.0;
        if (directDevice.Length > 0 && (isExclusive || sink is null))
        {
            // Spielt AF.MIXER gerade auf dem Gerät, ist es belegt; dann bleiben die üblichen Werte stehen.
            (IReadOnlyList<int> directRates, int minimumPeriod, _) = AlsaOutput.Query(directDevice);
            if (directRates.Count > 0)
            {
                sampleRates = directRates;
                minimumLatency = minimumPeriod * 1000.0 / deviceRate;
            }
        }

        return new AudioDeviceCapabilities(deviceRate, sampleRates, AudioOutputSettings.StandardBufferSizes, AudioOutputSettings.AutomaticWasapiBufferSize(deviceRate), minimumLatency);
    }

    /// <inheritdoc />
    public int QueryDeviceSampleRate()
    {
        lock (_outputLock)
        {
            if (_settings.DriverKind == AudioDriverKind.Asio)
            {
                // JACK gibt die Abtastrate vor.
                return ensureJack().SampleRate;
            }

            PulseDevice? sink = findSink(_settings.DeviceIdentifier, out _);
            return _settings.SampleRate > 0 ? _settings.SampleRate : sink?.SampleRate ?? PreferredSampleRate;
        }
    }

    /// <inheritdoc />
    public void Start(PlaybackEngine playbackEngine)
    {
        ArgumentNullException.ThrowIfNull(playbackEngine);
        lock (_outputLock)
        {
            if (_settings.DriverKind == AudioDriverKind.Asio)
            {
                startJack(playbackEngine);
            }
            else
            {
                startSystemAudio(playbackEngine);
            }

            _isOutputActive = true;
        }
    }

    /// <inheritdoc />
    public void StopOutput()
    {
        lock (_outputLock)
        {
            _isOutputActive = false;
            _activeDevice = string.Empty;
            ActiveBufferSize = 0;
            _pulseInput?.Dispose();
            _pulseInput = null;
            _pulseOutput?.Dispose();
            _pulseOutput = null;
            _alsaOutput?.Dispose();
            _alsaOutput = null;
            _jack?.Dispose();
            _jack = null;
            if (_suspendedSink.Length > 0)
            {
                _control.SuspendSink(_suspendedSink, isSuspended: false);
                _suspendedSink = string.Empty;
            }

            InputCaptureDeviceIdentifier = string.Empty;
            InputChannelNames = [];
        }
    }

    /// <inheritdoc />
    /// <remarks>JACK hat kein eigenes Fenster: Es öffnet sich das erste installierte Programm zum Verschalten.</remarks>
    public void ShowDriverControlPanel(string asioDriverName)
    {
        foreach (string tool in s_jackTools)
        {
            if (SystemTools.Find(tool) is { } path)
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = false })?.Dispose();
                return;
            }
        }

        throw new InvalidOperationException("qpwgraph, qjackctl, helvum: not installed.");
    }

    /// <inheritdoc />
    public void SetKeepAwake(bool isKeptAwake) => DesktopBus.SetKeepAwake(isKeptAwake);

    /// <inheritdoc />
    public void Dispose()
    {
        SetKeepAwake(false);
        StopOutput();
        _streams.Dispose();
        _control.Dispose();
    }

    private static IReadOnlyList<(string DeviceName, string Description)> alsaCards()
    {
        try
        {
            return AlsaOutput.Cards();
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return [];
        }
    }

    // Das gewählte Wiedergabegerät, sonst das Standardgerät; null ohne Tonserver.
    private PulseDevice? findSink(string identifier, out bool isFallback)
    {
        IReadOnlyList<PulseDevice> sinks = _control.Sinks();
        PulseDevice? chosen = identifier.Length == 0 ? null : sinks.FirstOrDefault(sink => sink.Name == identifier);
        isFallback = identifier.Length > 0 && chosen is null;
        if (chosen is not null)
        {
            return chosen;
        }

        string defaultSink = _control.DefaultDevices().Sink;
        return sinks.FirstOrDefault(sink => sink.Name == defaultSink) ?? (sinks.Count > 0 ? sinks[0] : null);
    }

    private string directDeviceOf(PulseDevice? sink, string identifier)
        => sink is { AlsaDevice.Length: > 0 } ? DirectPrefix + sink.AlsaDevice
            : sink is not null ? string.Empty
            : identifier.StartsWith(DirectPrefix, StringComparison.Ordinal) ? identifier
            : alsaCards() is [{ } firstCard, ..] ? firstCard.DeviceName
            : string.Empty;

    private void startSystemAudio(PlaybackEngine engine)
    {
        PulseDevice? sink = findSink(_settings.DeviceIdentifier, out bool isFallback);
        string directDevice = directDeviceOf(sink, _settings.DeviceIdentifier);
        if (sink is null && directDevice.Length == 0)
        {
            throw new InvalidOperationException("No sound server (PipeWire, PulseAudio) and no sound card found.");
        }

        _isUsingFallbackDevice = sink is not null && isFallback;
        int sampleRate = (int)engine.SampleRate;
        int bufferSize = _settings.BufferSize > 0 ? _settings.BufferSize : AudioOutputSettings.AutomaticWasapiBufferSize(sampleRate);
        Model.CueMixDefinition cue = engine.Project.CueMix;
        OutputChannelCount = Math.Max(2, sink?.ChannelCount ?? AlsaOutput.Query(directDevice).ChannelCount);
        EngineRenderer renderer = new(engine, cue.IsEnabled && OutputChannelCount >= cue.FirstOutputChannel + 2 ? OutputChannelCount : 2, cue.FirstOutputChannel);

        startSystemInput(engine, bufferSize);
        string mode;
        if (sink is null || (_settings.IsExclusive && directDevice.Length > 0))
        {
            startDirect(sink, directDevice, renderer, sampleRate, bufferSize);
            mode = sink is null ? "ALSA" : "ALSA (Exclusive)";
        }
        else
        {
            // Ohne feste Wahl bleibt der Name leer: Der Server darf den Strom dann mit dem Standardgerät umhängen.
            string streamDevice = _settings.DeviceIdentifier.Length > 0 && !isFallback ? sink.Name : string.Empty;
            _pulseOutput = PulseStream.OpenPlayback(_streams, streamDevice, renderer.ChannelCount, sampleRate, bufferSize, renderer.Render);
            _pulseOutput.Failed += (_, _) => raise(AudioDeviceChangeKind.PlaybackFailed);
            ActiveBufferSize = _pulseOutput.PeriodFrames > 0 ? _pulseOutput.PeriodFrames : bufferSize;
            _estimatedLatencySeconds = _pulseOutput.BufferFrames / (double)sampleRate;
            mode = "PipeWire/PulseAudio";
        }

        _activeDevice = sink?.Name ?? directDevice;
        _activeDeviceSampleRate = sink?.SampleRate ?? 0;
        IsHeadphoneOutput = sink?.IsHeadphone;
        DeviceDescription = $"{sink?.Description ?? directDevice} · {mode} · {sampleRate / 1000.0:0.#} kHz · {ActiveBufferSize} Samples";
    }

    private void startDirect(PulseDevice? sink, string directDevice, EngineRenderer renderer, int sampleRate, int bufferSize)
    {
        if (sink is not null)
        {
            // Der Server hält das Gerät sonst selbst offen.
            _control.SuspendSink(sink.Name, isSuspended: true);
            _suspendedSink = sink.Name;
        }

        try
        {
            _alsaOutput = AlsaOutput.Open(directDevice, renderer.ChannelCount, sampleRate, bufferSize, renderer.Render);
        }
        catch
        {
            StopOutput();
            throw;
        }

        _alsaOutput.Failed += (_, _) => raise(AudioDeviceChangeKind.PlaybackFailed);
        ActiveBufferSize = _alsaOutput.PeriodFrames;
        _estimatedLatencySeconds = _alsaOutput.BufferFrames / (double)sampleRate;
        _alsaOutput.Start();
    }

    // Aufnahmegerät getrennt von der Ausgabe; der Eingangspuffer der Engine gleicht die Uhren aus.
    private void startSystemInput(PlaybackEngine engine, int bufferSize)
    {
        InputChannelNames = [];
        InputDescription = string.Empty;
        engine.LiveInput.Configure(0);
        if (_settings.InputDeviceIdentifier == AudioOutputSettings.NoInputDevice)
        {
            return;
        }

        string wanted = _settings.InputDeviceIdentifier.Length > 0 ? _settings.InputDeviceIdentifier : _control.DefaultDevices().Source;
        PulseDevice? source = _control.Sources().FirstOrDefault(candidate => candidate.Name == wanted && !candidate.IsMonitor);
        if (source is null)
        {
            return;
        }

        int channelCount = Math.Clamp(source.ChannelCount, 1, LiveInputBuffer.MaximumChannelCount);
        int sampleRate = (int)engine.SampleRate;
        try
        {
            engine.LiveInput.Configure(channelCount);
            _pulseInput = PulseStream.OpenCapture(_streams, source.Name, channelCount, sampleRate, bufferSize, samples => engine.LiveInput.Write(samples, channelCount));
            InputLatencySeconds = _pulseInput.BufferFrames / (double)sampleRate;
            engine.InputLatencySeconds = InputLatencySeconds;
            InputChannelNames = [.. Enumerable.Range(1, channelCount).Select(channelNumber => channelNumber.ToString(CultureInfo.InvariantCulture))];
            InputDescription = $"{source.Description} · {channelCount} PipeWire/PulseAudio";
            InputCaptureDeviceIdentifier = source.Name;
        }
        catch (InvalidOperationException exception)
        {
            // Kein nutzbares Aufnahmegerät: Die Wiedergabe läuft trotzdem.
            InputDescription = exception.Message;
            engine.LiveInput.Configure(0);
        }
    }

    private JackOutput ensureJack()
    {
        if (_jack is null)
        {
            _jack = JackOutput.TryOpen() ?? throw new InvalidOperationException("JACK is not running (package pipewire-jack or jackd2).");
            _jack.RequestBufferFrames(_settings.BufferSize);
        }

        return _jack;
    }

    private void startJack(PlaybackEngine engine)
    {
        JackOutput jack = ensureJack();
        int sampleRate = (int)engine.SampleRate;
        if (jack.SampleRate != sampleRate)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"JACK runs at {jack.SampleRate} Hz, not at {sampleRate} Hz."));
        }

        _isUsingFallbackDevice = false;
        Model.CueMixDefinition cue = engine.Project.CueMix;
        OutputChannelCount = Math.Max(2, jack.PhysicalOutputCount);
        EngineRenderer renderer = new(engine, cue.IsEnabled && OutputChannelCount >= cue.FirstOutputChannel + 2 ? cue.FirstOutputChannel + 2 : 2, cue.FirstOutputChannel);
        IReadOnlyList<string> inputNames = jack.PhysicalInputNames;
        int inputCount = _settings.InputDeviceIdentifier == AudioOutputSettings.NoInputDevice ? 0 : Math.Min(inputNames.Count, LiveInputBuffer.MaximumChannelCount);
        engine.LiveInput.Configure(inputCount);
        jack.Failed += (_, _) => raise(AudioDeviceChangeKind.PlaybackFailed);
        jack.FormatChanged += (_, _) => raise(AudioDeviceChangeKind.DeviceFormatChanged);
        try
        {
            jack.Start(engine, renderer, inputCount);
        }
        catch
        {
            StopOutput();
            throw;
        }

        ActiveBufferSize = jack.BufferFrames;
        _estimatedLatencySeconds = jack.OutputLatencyFrames / (double)sampleRate;
        InputLatencySeconds = jack.InputLatencyFrames / (double)sampleRate;
        engine.InputLatencySeconds = InputLatencySeconds;
        InputChannelNames = [.. inputNames.Take(inputCount).Select(name => name[(name.LastIndexOf(':') + 1)..])];
        InputDescription = inputCount > 0 ? $"JACK · {inputCount}" : string.Empty;
        IsHeadphoneOutput = null;
        DeviceDescription = $"JACK · {sampleRate / 1000.0:0.#} kHz · {ActiveBufferSize} Samples";
    }

    private AudioDeviceCapabilities queryJackCapabilities()
    {
        lock (_outputLock)
        {
            JackOutput? temporary = _jack is null ? JackOutput.TryOpen() : null;
            try
            {
                return (_jack ?? temporary) is { } jack
                    ? new AudioDeviceCapabilities(jack.SampleRate, [jack.SampleRate], AudioOutputSettings.StandardBufferSizes, jack.BufferFrames)
                    : AudioDeviceCapabilities.Unknown;
            }
            finally
            {
                temporary?.Dispose();
            }
        }
    }

    private void raise(AudioDeviceChangeKind changeKind)
    {
        if (_isOutputActive)
        {
            DevicesChanged?.Invoke(this, changeKind);
        }
    }

    // Der Server sagt nur, dass sich etwas geändert hat; was es für die laufende Ausgabe heißt, entscheidet der Vergleich.
    private void onDevicesChanged()
    {
        string activeDevice = _activeDevice;
        if (!_isOutputActive || _settings.DriverKind != AudioDriverKind.Wasapi || activeDevice.Length == 0)
        {
            return;
        }

        IReadOnlyList<PulseDevice> sinks = _control.Sinks();
        PulseDevice? active = sinks.FirstOrDefault(sink => sink.Name == activeDevice);
        string chosenDevice = _settings.DeviceIdentifier;
        if (active is null)
        {
            raise(AudioDeviceChangeKind.DeviceUnavailable);
        }
        else if (_isUsingFallbackDevice && sinks.Any(sink => sink.Name == chosenDevice))
        {
            raise(AudioDeviceChangeKind.DeviceAvailableAgain);
        }
        else if ((chosenDevice.Length == 0 || _isUsingFallbackDevice) && _control.DefaultDevices().Sink is { Length: > 0 } defaultSink && defaultSink != activeDevice)
        {
            raise(AudioDeviceChangeKind.DefaultDeviceChanged);
        }
        else if (active.SampleRate != _activeDeviceSampleRate && _settings.SampleRate == AudioOutputSettings.AutomaticSampleRate)
        {
            raise(AudioDeviceChangeKind.DeviceFormatChanged);
        }
    }
}
