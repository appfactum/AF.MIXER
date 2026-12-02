using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels.Services;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.Asio;

namespace AF.Mixer.Audio;

/// <summary>
/// Audioausgabe über NAudio 3 – wahlweise WASAPI (geteilt oder exklusiv, jedes Gerät) oder ASIO (Audio-Interfaces,
/// niedrigste Latenz). Abtastrate und Puffergröße kommen aus den Einstellungen; „automatisch“ heißt: wie das Gerät.
/// <para>
/// WASAPI geteilt: Windows rechnet eine abweichende Abtastrate um; kleine Puffer nutzen den Niedriglatenz-Modus von
/// Windows (IAudioClient3), wenn Gerät und Abtastrate es erlauben. WASAPI exklusiv: das Gerät läuft mit genau dieser
/// Abtastrate und Puffergröße, andere Programme sind solange stumm. ASIO: Ein- und Ausgänge im selben Takt
/// (<see cref="AsioDevice"/> im Duplex-Betrieb), Puffergröße im erlaubten Bereich des Treibers.
/// </para>
/// <para>
/// Gerätewechsel in Windows werden über die Gerätebenachrichtigungen erkannt und als <see cref="DevicesChanged"/>
/// gemeldet: neues Standardgerät, abgezogenes Gerät, geändertes Format, abgebrochene Wiedergabe, geänderte
/// ASIO-Einstellungen. Fehlt das gewählte Gerät, wird ersatzweise das Standardgerät verwendet, bis es wieder da ist.
/// </para>
/// </summary>
public sealed class AudioOutputService : IAudioOutputService
{
    private const int PreferredAsioSampleRate = 48_000;
    private const int FallbackAsioSampleRate = 44_100;

    // PKEY_AudioEngine_DeviceFormat: ändert sich, wenn in Windows Abtastrate oder Bittiefe umgestellt wird.
    private static readonly Guid DeviceFormatPropertyGroup = new("f19f064d-082c-4e27-bc73-6882a1bb8e4c");

    // PKEY_AudioEndpoint_FormFactor (EndpointFormFactor: 3 = Kopfhörer, 5 = Headset).
    private static readonly PropertyKey FormFactorPropertyKey = new(new Guid("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), 0);

    private readonly Lock _outputLock = new();
    private readonly DeviceNotificationListener _notificationListener;
    private readonly EndpointNotificationRegistration? _notificationRegistration;
    private AudioOutputSettings _settings = AudioOutputSettings.Default;
    private WasapiPlayer? _wasapiPlayer;
    private MMDevice? _wasapiDevice;
    private AsioDevice? _asioDevice;

    // Für das Treiberfenster geöffneter Treiber, der gerade nicht spielt. Er bleibt offen, solange das Fenster offen
    // sein kann: Viele Treiber stürzen ab, wenn ihre Instanz freigegeben wird, während ihr Einstellfenster noch
    // sichtbar ist und dort ein Wert geändert wird.
    private AsioDevice? _asioPanelDevice;

    // Der Treiber hat einen Neustart verlangt (Wert im Treiberfenster geändert); die Ausgabe ist dafür schon angehalten.
    private volatile bool _isAsioResetPending;
    private volatile PlaybackEngine? _asioEngine;
    private EngineSampleProvider? _asioProvider;
    private float[] _asioInterleaved = [];
    private string _deviceDescription = string.Empty;
    private bool? _isHeadphoneOutput;
    private int _outputChannelCount = 2;
    private double _outputLatencySeconds;
    private int _activeBufferSize;
    private volatile string _activeWasapiDeviceIdentifier = string.Empty;
    private volatile bool _isUsingFallbackDevice;
    private volatile bool _isStoppingIntentionally;
    private volatile bool _isOutputActive;
    private WasapiRecorder? _wasapiRecorder;
    private MMDevice? _captureDevice;
    private IReadOnlyList<string> _inputChannelNames = [];
    private string _captureDeviceIdentifier = string.Empty;
    private double _inputLatencySeconds;
    private string _inputDescription = string.Empty;

    /// <summary>Erzeugt den Dienst und meldet sich für Gerätebenachrichtigungen von Windows an.</summary>
    public AudioOutputService()
    {
        // Windows soll dieses Programm nicht drosseln (Effizienz-Modus, Hintergrundfenster) – einmal je Prozess.
        bool isUnthrottled = PowerManagement.DisableProcessThrottling();
        Model.DiagnosticsLog.Write("audio: process power throttling " + (isUnthrottled ? "disabled" : "unchanged"));
        _notificationListener = new DeviceNotificationListener(this);
        try
        {
            _notificationRegistration = EndpointNotificationRegistration.TryRegister(_notificationListener);
        }
        catch (Exception registrationException) when (registrationException is COMException or InvalidCastException)
        {
            // Ohne Benachrichtigungen funktioniert die Ausgabe trotzdem; die Überwachung der Oberfläche greift dann.
            _notificationRegistration = null;
        }
    }

    /// <inheritdoc />
    public event EventHandler<AudioDeviceChangeKind>? DevicesChanged;

    /// <inheritdoc />
    public AudioOutputSettings CurrentSettings => _settings;

    /// <inheritdoc />
    public string DeviceDescription => _deviceDescription;

    /// <inheritdoc />
    public bool? IsHeadphoneOutput => _isHeadphoneOutput;

    /// <inheritdoc />
    public int OutputChannelCount => _outputChannelCount;

    /// <inheritdoc />
    public double OutputLatencySeconds => _outputLatencySeconds;

    /// <inheritdoc />
    public int ActiveBufferSize => _activeBufferSize;

    /// <inheritdoc />
    public bool IsUsingFallbackDevice => _isUsingFallbackDevice;

    /// <inheritdoc />
    public IReadOnlyList<string> InputChannelNames => _inputChannelNames;

    /// <inheritdoc />
    public double InputLatencySeconds => _inputLatencySeconds;

    /// <inheritdoc />
    public string InputDescription => _inputDescription;

    /// <summary>Kennung des WASAPI-Aufnahmegeräts, das als Interface-Eingang läuft; leer bei ASIO oder ohne Eingang.</summary>
    public string InputCaptureDeviceIdentifier => _captureDeviceIdentifier;

    /// <summary>Lässt die Engine auch MP3, FLAC, AIFF und andere Formate lesen (über Media Foundation).</summary>
    public static void RegisterAudioFileDecoder() => AudioSourceCache.ExternalDecoder = DecodeWithMediaFoundation;

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetAvailableInputDevices()
    {
        List<AudioDeviceInfo> deviceInfos = [];
        try
        {
            using MMDeviceEnumerator deviceEnumerator = new();
            foreach (MMDevice captureDevice in deviceEnumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                deviceInfos.Add(new AudioDeviceInfo(AudioDriverKind.Wasapi, captureDevice.ID, captureDevice.FriendlyName));
                captureDevice.Dispose();
            }
        }
        catch (COMException)
        {
            // Keine Aufnahmegeräte abfragbar.
        }

        return deviceInfos;
    }

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetAvailableDevices(AudioDriverKind driverKind)
    {
        return driverKind == AudioDriverKind.Asio ? GetAsioDevices() : GetWasapiDevices();
    }

    /// <inheritdoc />
    public void Configure(AudioOutputSettings settings)
    {
        StopOutput();
        lock (_outputLock)
        {
            // Ein anderes Gerät oder ein anderer Treiber: beim nächsten Start neu öffnen.
            ReleaseDevices();
            _settings = settings;
        }
    }

    /// <inheritdoc />
    public AudioDeviceCapabilities QueryCapabilities(AudioDriverKind driverKind, string deviceIdentifier, bool isExclusive)
    {
        try
        {
            lock (_outputLock)
            {
                return driverKind == AudioDriverKind.Asio
                    ? QueryAsioCapabilities(deviceIdentifier)
                    : QueryWasapiCapabilities(deviceIdentifier, isExclusive);
            }
        }
        catch (Exception exception) when (IsDeviceError(exception))
        {
            // Gerät belegt, entfernt oder Treiber fehlerhaft: Auswahl trotzdem anbieten, der Start meldet dann den Grund.
            return AudioDeviceCapabilities.Unknown;
        }
    }

    /// <inheritdoc />
    public int QueryDeviceSampleRate()
    {
        try
        {
            return QueryDeviceSampleRateCore();
        }
        catch (Exception exception) when (exception is not InvalidOperationException && IsDeviceError(exception))
        {
            throw new InvalidOperationException(exception.Message, exception);
        }
    }

    private int QueryDeviceSampleRateCore()
    {
        lock (_outputLock)
        {
            int requested = _settings.SampleRate;
            if (_settings.DriverKind == AudioDriverKind.Asio)
            {
                AsioDevice asioDevice = EnsureAsioDevice();
                if (requested > 0 && asioDevice.IsSampleRateSupported(requested))
                {
                    return requested;
                }

                int current = asioDevice.CurrentSampleRate;
                if (current > 0 && asioDevice.IsSampleRateSupported(current))
                {
                    return current;
                }

                if (asioDevice.IsSampleRateSupported(PreferredAsioSampleRate))
                {
                    return PreferredAsioSampleRate;
                }

                // Der Treiber bestätigt keine der üblichen Raten: zuerst die versuchen, mit der er nach eigener Angabe läuft.
                return asioDevice.IsSampleRateSupported(FallbackAsioSampleRate) || current <= 0 ? FallbackAsioSampleRate : current;
            }

            MMDevice wasapiDevice = EnsureWasapiDevice();
            using AudioClient audioClient = wasapiDevice.CreateAudioClient();
            int mixSampleRate = audioClient.MixFormat.SampleRate;
            if (!_settings.IsExclusive)
            {
                // Geteilt: Windows rechnet jede Abtastrate auf das Format des Geräts um.
                return requested > 0 ? requested : mixSampleRate;
            }

            if (requested > 0 && SupportsExclusive(audioClient, requested))
            {
                return requested;
            }

            return SupportsExclusive(audioClient, mixSampleRate)
                ? mixSampleRate
                : AudioOutputSettings.StandardSampleRates.FirstOrDefault(rate => SupportsExclusive(audioClient, rate), mixSampleRate);
        }
    }

    /// <inheritdoc />
    public void Start(PlaybackEngine playbackEngine)
    {
        lock (_outputLock)
        {
            _isStoppingIntentionally = false;
            _isAsioResetPending = false;
            try
            {
                if (_settings.DriverKind == AudioDriverKind.Asio)
                {
                    StartAsio(playbackEngine);
                }
                else
                {
                    StartWasapi(playbackEngine);
                }
            }
            catch (Exception exception) when (exception is not InvalidOperationException && IsDeviceError(exception))
            {
                // Treiber melden Fehler mit eigenen Typen (ASIO) – einheitlich weitergeben, damit der Aufrufer sie abfängt.
                throw new InvalidOperationException(exception.Message, exception);
            }

            _isOutputActive = true;
        }
    }

    /// <inheritdoc />
    public void StopOutput()
    {
        lock (_outputLock)
        {
            _isStoppingIntentionally = true;
            _isOutputActive = false;
            _activeWasapiDeviceIdentifier = string.Empty;
            _activeBufferSize = 0;
            StopInput();

            if (_wasapiPlayer is not null)
            {
                WasapiPlayer wasapiPlayer = _wasapiPlayer;
                _wasapiPlayer = null;
                wasapiPlayer.PlaybackStopped -= OnPlaybackStopped;

                // Ein entferntes Gerät meldet beim Anhalten oft Fehler – das Objekt wird trotzdem freigegeben.
                TryIgnoringDeviceErrors(wasapiPlayer.Stop);
                TryIgnoringDeviceErrors(wasapiPlayer.Dispose);
            }

            // ASIO-Treiber freigeben: Viele Treiber erlauben nur eine Instanz (Treiberfenster, andere Programme).
            if (_asioDevice is not null)
            {
                AsioDevice asioDevice = _asioDevice;
                _asioDevice = null;
                asioDevice.Stopped -= OnAsioStopped;
                asioDevice.DriverResetRequest -= OnAsioDriverResetRequest;
                TryIgnoringDeviceErrors(asioDevice.Dispose);
            }

            _asioEngine = null;
            _asioProvider = null;

            if (_wasapiDevice is not null)
            {
                MMDevice wasapiDevice = _wasapiDevice;
                _wasapiDevice = null;
                TryIgnoringDeviceErrors(wasapiDevice.Dispose);
            }
        }
    }

    /// <inheritdoc />
    public void ShowDriverControlPanel(string asioDriverName)
    {
        if (string.IsNullOrEmpty(asioDriverName))
        {
            return;
        }

        try
        {
            AsioDevice device;
            lock (_outputLock)
            {
                // Läuft der Treiber bereits, dessen Instanz verwenden – ASIO-Treiber erlauben meist nur eine.
                if (_asioDevice is not null && _asioDevice.DriverName == asioDriverName)
                {
                    device = _asioDevice;
                }
                else
                {
                    if (_asioPanelDevice is null || _asioPanelDevice.DriverName != asioDriverName)
                    {
                        ReleasePanelDevice();
                        _asioPanelDevice = AsioDevice.Open(asioDriverName);
                    }

                    device = _asioPanelDevice;
                }
            }

            // Das Fenster vieler Treiber bleibt nach diesem Aufruf offen; der Treiber wird deshalb nicht wieder geschlossen.
            device.ShowControlPanel();
        }
        catch (Exception exception) when (IsDeviceError(exception))
        {
            throw new InvalidOperationException(exception.Message, exception);
        }
    }

    private void ReleasePanelDevice()
    {
        if (_asioPanelDevice is not null)
        {
            AsioDevice panelDevice = _asioPanelDevice;
            _asioPanelDevice = null;
            TryIgnoringDeviceErrors(panelDevice.Dispose);
        }
    }

    /// <inheritdoc />
    public void SetKeepAwake(bool isKeptAwake) => PowerManagement.SetKeepAwake(isKeptAwake);

    /// <inheritdoc />
    public void Dispose()
    {
        PowerManagement.SetKeepAwake(false);
        StopOutput();
        lock (_outputLock)
        {
            ReleasePanelDevice();
        }

        if (_notificationRegistration is { } notificationRegistration)
        {
            TryIgnoringDeviceErrors(notificationRegistration.Dispose);
        }
    }

    private static string DescribeRefusedSampleRate(AsioDevice asioDevice, int sampleRate)
    {
        List<int> accepted = [.. AudioOutputSettings.StandardSampleRates.Where(asioDevice.IsSampleRateSupported)];
        string acceptedText = accepted.Count > 0 ? string.Join(", ", accepted.Select(rate => rate.ToString(CultureInfo.InvariantCulture))) + " Hz" : "none";
        return string.Format(
            CultureInfo.InvariantCulture,
            "Driver does not support sample rate {0} Hz. Driver reports: running at {1} Hz; rates it accepts: {2}.",
            sampleRate,
            asioDevice.CurrentSampleRate,
            acceptedText);
    }

    private static bool IsDeviceError(Exception exception)
        => exception is ExternalException or InvalidOperationException or ArgumentException or NotSupportedException or UnauthorizedAccessException
            or InvalidCastException or NullReferenceException or DllNotFoundException or BadImageFormatException or EntryPointNotFoundException
            || exception.GetType().Name == "AsioException";

    private static bool SupportsExclusive(AudioClient audioClient, int sampleRate)
    {
        // Wie WasapiPlayer im exklusiven Modus: 32 Bit Float/PCM, 24 oder 16 Bit PCM, Stereo.
        foreach (int bitsPerSample in (int[])[32, 24, 16])
        {
            if (audioClient.IsFormatSupported(AudioClientShareMode.Exclusive, new WaveFormatExtensible(sampleRate, bitsPerSample, 2, 0)))
            {
                return true;
            }
        }

        return false;
    }

    private static AudioDeviceCapabilities QueryWasapiCapabilities(string deviceIdentifier, bool isExclusive)
    {
        using MMDeviceEnumerator deviceEnumerator = new();
        using MMDevice? device = string.IsNullOrEmpty(deviceIdentifier)
            ? deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
            : TryGetActiveDevice(deviceEnumerator, deviceIdentifier);
        if (device is null)
        {
            return AudioDeviceCapabilities.Unknown;
        }

        using AudioClient audioClient = device.CreateAudioClient();
        int mixSampleRate = audioClient.MixFormat.SampleRate;
        double defaultPeriodMilliseconds = audioClient.DefaultDevicePeriod / 10_000.0;
        double minimumPeriodMilliseconds = audioClient.MinimumDevicePeriod / 10_000.0;
        List<int> sampleRates = [.. AudioOutputSettings.StandardSampleRates];
        if (!sampleRates.Contains(mixSampleRate))
        {
            sampleRates.Add(mixSampleRate);
            sampleRates.Sort();
        }

        if (isExclusive)
        {
            sampleRates = [.. sampleRates.Where(rate => SupportsExclusive(audioClient, rate))];
        }

        // Geteilt mit IAudioClient3 sind auch Puffer unter dem Takt von Windows möglich (bei gleicher Abtastrate) – wie
        // klein, sagt der Treiber: Viele bieten 2,7–5 ms, manche nur den normalen Takt (dann gibt es nichts zu gewinnen).
        (int lowLatencyFrames, int defaultFrames) = isExclusive ? (0, 0) : ReadSharedEnginePeriods(audioClient);
        double minimumLatency = isExclusive
            ? minimumPeriodMilliseconds
            : lowLatencyFrames > 0 ? lowLatencyFrames * 1000.0 / mixSampleRate : defaultPeriodMilliseconds;
        return new AudioDeviceCapabilities(
            mixSampleRate,
            sampleRates.Count > 0 ? sampleRates : [mixSampleRate],
            AudioOutputSettings.StandardBufferSizes,
            AudioOutputSettings.AutomaticWasapiBufferSize(mixSampleRate),
            minimumLatency,
            lowLatencyFrames,
            defaultFrames);
    }

    // Takt des geteilten Modus in Samples: kleinster (nur wenn kleiner als der normale) und normaler; 0 = unbekannt.
    private static (int LowLatencyFrames, int DefaultFrames) ReadSharedEnginePeriods(AudioClient audioClient)
    {
        if (!audioClient.SupportsAudioClient3)
        {
            return (0, 0);
        }

        try
        {
            AudioClientPeriodInfo periods = audioClient.GetSharedModeEnginePeriod(audioClient.MixFormat);
            int lowest = (int)periods.ChooseLowestLatencyPeriod();
            int normal = (int)periods.DefaultPeriodInFrames;
            return (lowest > 0 && lowest < normal ? lowest : 0, normal);
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException or NotSupportedException)
        {
            return (0, 0);
        }
    }

    private AudioDeviceCapabilities QueryAsioCapabilities(string deviceIdentifier)
    {
        string driverName = string.IsNullOrEmpty(deviceIdentifier) ? AsioDevice.GetDriverNames().FirstOrDefault() ?? string.Empty : deviceIdentifier;
        if (driverName.Length == 0)
        {
            return AudioDeviceCapabilities.Unknown;
        }

        // Läuft der Treiber gerade (oder ist er für sein Einstellfenster offen), dessen Instanz fragen; sonst kurz öffnen.
        AsioDevice? openDevice = _asioDevice is not null && _asioDevice.DriverName == driverName ? _asioDevice
            : _asioPanelDevice is not null && _asioPanelDevice.DriverName == driverName ? _asioPanelDevice
            : null;
        AsioDevice? temporaryDevice = openDevice is null ? AsioDevice.Open(driverName) : null;
        try
        {
            AsioDevice device = temporaryDevice ?? openDevice!;
            AsioDriverCapability capabilities = device.Capabilities;
            List<int> sampleRates = [.. AudioOutputSettings.StandardSampleRates.Where(device.IsSampleRateSupported)];
            int current = device.CurrentSampleRate;
            if (current > 0 && !sampleRates.Contains(current))
            {
                sampleRates.Add(current);
                sampleRates.Sort();
            }

            List<int> bufferSizes = AsioBufferSizes(capabilities);
            return new AudioDeviceCapabilities(current, sampleRates, bufferSizes, capabilities.BufferPreferredSize);
        }
        finally
        {
            temporaryDevice?.Dispose();
        }
    }

    // Erlaubte ASIO-Puffergrößen: Zweierpotenzen (Granularität −1), Vielfache der Granularität oder nur die Vorgabe.
    private static List<int> AsioBufferSizes(AsioDriverCapability capabilities)
    {
        int minimum = capabilities.BufferMinSize;
        int maximum = capabilities.BufferMaxSize;
        int preferred = capabilities.BufferPreferredSize;
        SortedSet<int> sizes = [];
        if (minimum > 0 && maximum >= minimum && capabilities.BufferGranularity != 0)
        {
            foreach (int size in AudioOutputSettings.StandardBufferSizes)
            {
                bool isAllowed = size >= minimum && size <= maximum
                    && (capabilities.BufferGranularity < 0 || (size - minimum) % capabilities.BufferGranularity == 0);
                if (isAllowed)
                {
                    sizes.Add(size);
                }
            }
        }

        if (preferred > 0)
        {
            sizes.Add(preferred);
        }

        return [.. sizes];
    }

    private void StartAsio(PlaybackEngine playbackEngine)
    {
        Model.CueMixDefinition cue = playbackEngine.Project.CueMix;
        AsioDevice asioDevice = EnsureAsioDevice();
        AsioDriverCapability capabilities = asioDevice.Capabilities;
        int asioOutputs = Math.Max(2, capabilities.NbOutputChannels);
        _outputChannelCount = asioOutputs;
        int outputChannelCount = cue.IsEnabled && asioOutputs >= cue.FirstOutputChannel + 2 ? cue.FirstOutputChannel + 2 : 2;
        int inputChannelCount = _settings.InputDeviceIdentifier == AudioOutputSettings.NoInputDevice
            ? 0
            : Math.Min(capabilities.NbInputChannels, LiveInputBuffer.MaximumChannelCount);

        playbackEngine.LiveInput.Configure(inputChannelCount);
        _asioProvider = new EngineSampleProvider(playbackEngine, outputChannelCount, cue.FirstOutputChannel);
        int sampleRate = (int)playbackEngine.SampleRate;
        int? requestedBufferSize = _settings.BufferSize > 0
            ? Math.Clamp(_settings.BufferSize, Math.Max(1, capabilities.BufferMinSize), Math.Max(capabilities.BufferMinSize, capabilities.BufferMaxSize))
            : null;
        AsioDuplexOptions options = new()
        {
            InputChannels = inputChannelCount > 0 ? [.. Enumerable.Range(0, inputChannelCount)] : null,
            OutputChannels = [.. Enumerable.Range(0, outputChannelCount)],
            SampleRate = sampleRate,
            BufferSize = requestedBufferSize,
            Processor = ProcessAsioBuffers,
        };

        if (!asioDevice.IsSampleRateSupported(sampleRate))
        {
            // Der Treiber lehnt die Rate ab. Die Meldung nennt, was er selbst angibt – daran lässt sich erkennen, ob er
            // nur eine Rate kann oder gerade gar keine bestätigt (Gerät belegt, Treiber fehlerhaft).
            throw new InvalidOperationException(DescribeRefusedSampleRate(asioDevice, sampleRate));
        }

        try
        {
            asioDevice.InitDuplex(options);
        }
        catch (Exception exception) when (requestedBufferSize is not null && IsDeviceError(exception))
        {
            // Der Treiber lehnt die gewünschte Größe ab: mit seiner Vorgabe arbeiten.
            asioDevice.InitDuplex(new AsioDuplexOptions
            {
                InputChannels = options.InputChannels,
                OutputChannels = options.OutputChannels,
                SampleRate = sampleRate,
                Processor = ProcessAsioBuffers,
            });
        }

        int framesPerBuffer = asioDevice.FramesPerBuffer;
        _asioInterleaved = new float[framesPerBuffer * outputChannelCount];
        _activeBufferSize = framesPerBuffer;

        // Vom Treiber gemeldete Latenzen (Puffer und Wandler); ohne Angabe die Puffergröße.
        int outputLatencyFrames = ReadLatency(() => asioDevice.OutputLatencySamples, framesPerBuffer);
        int inputLatencyFrames = ReadLatency(() => asioDevice.InputLatencySamples, framesPerBuffer);
        _outputLatencySeconds = outputLatencyFrames / (double)sampleRate;
        _inputLatencySeconds = inputLatencyFrames / (double)sampleRate;
        playbackEngine.InputLatencySeconds = _inputLatencySeconds;
        _inputChannelNames = [.. Enumerable.Range(0, inputChannelCount).Select(channelIndex => AsioChannelName(capabilities, channelIndex))];
        _inputDescription = inputChannelCount > 0 ? $"{asioDevice.DriverName} · {inputChannelCount} ASIO" : string.Empty;

        asioDevice.Stopped += OnAsioStopped;
        asioDevice.DriverResetRequest += OnAsioDriverResetRequest;
        _asioEngine = playbackEngine;
        asioDevice.Start();
        _deviceDescription = $"{asioDevice.DriverName} · ASIO · {sampleRate / 1000.0:0.#} kHz · {framesPerBuffer} Samples";
        _isHeadphoneOutput = null;
    }

    private static int ReadLatency(Func<int> read, int fallback)
    {
        try
        {
            int frames = read();
            return frames > 0 ? frames : fallback;
        }
        catch (Exception exception) when (IsDeviceError(exception))
        {
            return fallback;
        }
    }

    private static string AsioChannelName(AsioDriverCapability capabilities, int channelIndex)
    {
        string name = channelIndex < capabilities.InputChannelInfos.Length ? capabilities.InputChannelInfos[channelIndex].name : string.Empty;
        return string.IsNullOrWhiteSpace(name) ? (channelIndex + 1).ToString(CultureInfo.InvariantCulture) : name;
    }

    // ASIO-Rückruf (Echtzeit-Thread des Treibers, ohne Speicheranforderung): Eingänge in die Engine, Engine in die Ausgänge.
    private void ProcessAsioBuffers(in AsioProcessBuffers buffers)
    {
        PlaybackEngine? engine = _asioEngine;
        EngineSampleProvider? provider = _asioProvider;
        int frameCount = buffers.Frames;
        int outputCount = buffers.OutputChannelCount;
        if (engine is null || provider is null || frameCount * outputCount > _asioInterleaved.Length)
        {
            for (int channelIndex = 0; channelIndex < outputCount; channelIndex++)
            {
                buffers.GetOutput(channelIndex).Clear();
            }

            return;
        }

        int inputCount = buffers.InputChannelCount;
        for (int channelIndex = 0; channelIndex < inputCount; channelIndex++)
        {
            engine.LiveInput.WriteChannel(channelIndex, buffers.GetInput(channelIndex), channelIndex == inputCount - 1);
        }

        Span<float> interleaved = _asioInterleaved.AsSpan(0, frameCount * outputCount);
        provider.Read(interleaved);
        for (int channelIndex = 0; channelIndex < outputCount; channelIndex++)
        {
            Span<float> output = buffers.GetOutput(channelIndex);
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                output[frameIndex] = interleaved[(frameIndex * outputCount) + channelIndex];
            }
        }
    }

    private void StartWasapi(PlaybackEngine playbackEngine)
    {
        Model.CueMixDefinition cue = playbackEngine.Project.CueMix;
        MMDevice wasapiDevice = EnsureWasapiDevice();
        int mixChannels;
        int mixSampleRate;
        double defaultPeriodMilliseconds;
        double minimumPeriodMilliseconds;
        int sharedLowLatencyFrames;
        using (AudioClient audioClient = wasapiDevice.CreateAudioClient())
        {
            mixChannels = audioClient.MixFormat.Channels;
            mixSampleRate = audioClient.MixFormat.SampleRate;
            defaultPeriodMilliseconds = audioClient.DefaultDevicePeriod / 10_000.0;
            minimumPeriodMilliseconds = audioClient.MinimumDevicePeriod / 10_000.0;
            sharedLowLatencyFrames = _settings.IsExclusive ? 0 : ReadSharedEnginePeriods(audioClient).LowLatencyFrames;
        }

        _outputChannelCount = mixChannels;
        int wasapiChannels = cue.IsEnabled && mixChannels >= cue.FirstOutputChannel + 2 ? mixChannels : 2;
        IWaveProvider wasapiWaveProvider = new EngineSampleProvider(playbackEngine, wasapiChannels, cue.FirstOutputChannel).ToWaveProvider();
        int sampleRate = (int)playbackEngine.SampleRate;
        int bufferSize = _settings.BufferSize > 0 ? _settings.BufferSize : AudioOutputSettings.AutomaticWasapiBufferSize(sampleRate);
        if (_settings.IsExclusive)
        {
            // Exklusiv lehnt Windows Puffer unter dem kleinsten Takt des Geräts ab: auf diesen anheben.
            bufferSize = Math.Max(bufferSize, (int)Math.Ceiling(minimumPeriodMilliseconds * sampleRate / 1000.0));
        }

        int requestedLatencyMilliseconds = Math.Max(1, (int)Math.Ceiling(bufferSize * 1000.0 / sampleRate));

        bool wantsLowLatency = false;
        WasapiPlayerBuilder builder = new WasapiPlayerBuilder()
            .WithDevice(wasapiDevice)
            .WithLatency(requestedLatencyMilliseconds)
            .WithMmcssThreadPriority("Pro Audio");
        if (_settings.IsExclusive)
        {
            builder = builder.WithExclusiveMode();
        }
        else if (bufferSize * 1000.0 / sampleRate < defaultPeriodMilliseconds - 0.05 && sampleRate == mixSampleRate && sharedLowLatencyFrames > 0)
        {
            // Kleiner als der Takt von Windows: Niedriglatenz-Modus (IAudioClient3) mit dem kleinsten Takt, den der Treiber
            // anbietet. Geht nur mit der Abtastrate des Geräts; lehnt Windows ab, läuft der normale geteilte Modus.
            builder = builder.WithLowLatency();
            wantsLowLatency = true;
        }

        WasapiPlayer wasapiPlayer = builder.Build();
        wasapiPlayer.PlaybackStopped += OnPlaybackStopped;
        try
        {
            wasapiPlayer.Init(wasapiWaveProvider);
        }
        catch
        {
            wasapiPlayer.PlaybackStopped -= OnPlaybackStopped;
            TryIgnoringDeviceErrors(wasapiPlayer.Dispose);
            throw;
        }

        StartWasapiInput(playbackEngine, requestedLatencyMilliseconds, wantsLowLatency && wasapiPlayer.LowLatencyActive);
        wasapiPlayer.Play();
        _wasapiPlayer = wasapiPlayer;
        _activeWasapiDeviceIdentifier = wasapiDevice.ID;

        // Tatsächliche Latenz nach dem Öffnen (geteilt: von Windows bestimmt, oft größer als gewünscht).
        int actualLatencyMilliseconds = Math.Max(1, wasapiPlayer.LatencyMilliseconds);
        _outputLatencySeconds = actualLatencyMilliseconds / 1000.0;
        _activeBufferSize = _settings.IsExclusive || Math.Abs(actualLatencyMilliseconds - requestedLatencyMilliseconds) <= 1
            ? bufferSize
            : (int)Math.Round(actualLatencyMilliseconds * sampleRate / 1000.0);
        if (wasapiPlayer.LowLatencyActive && sharedLowLatencyFrames > 0)
        {
            // Niedriglatenz: Windows läuft mit dem kleinsten Takt des Treibers (genauer als die gerundeten Millisekunden).
            _activeBufferSize = sharedLowLatencyFrames;
            _outputLatencySeconds = sharedLowLatencyFrames / (double)sampleRate;
        }
        else if (wantsLowLatency)
        {
            Model.DiagnosticsLog.Write("audio: WASAPI low latency not active: " + (wasapiPlayer.LowLatencyUnavailableReason ?? "unknown"));
        }
        string mode = _settings.IsExclusive ? "WASAPI (Exclusive)" : wasapiPlayer.LowLatencyActive ? "WASAPI (Low Latency)" : "WASAPI";
        _deviceDescription = $"{wasapiDevice.FriendlyName} · {mode} · {sampleRate / 1000.0:0.#} kHz · {_activeBufferSize} Samples";
        _isHeadphoneOutput = ReadIsHeadphone(wasapiDevice);
    }

    private static AudioSource DecodeWithMediaFoundation(string filePath)
    {
        using MediaFoundationReader reader = new(filePath);
        ISampleProvider sampleProvider = reader.ToSampleProvider();
        int channelCount = sampleProvider.WaveFormat.Channels;
        List<float> left = [];
        List<float> right = [];
        float[] buffer = new float[16_384 * channelCount];
        int samplesRead;
        while ((samplesRead = sampleProvider.Read(buffer.AsSpan())) > 0)
        {
            for (int sampleIndex = 0; sampleIndex + channelCount <= samplesRead; sampleIndex += channelCount)
            {
                left.Add(buffer[sampleIndex]);
                right.Add(channelCount > 1 ? buffer[sampleIndex + 1] : buffer[sampleIndex]);
            }
        }

        return new AudioSource([.. left], [.. right], sampleProvider.WaveFormat.SampleRate);
    }

    // WASAPI: Aufnahmegerät getrennt von der Ausgabe; der Eingangspuffer der Engine gleicht die Uhren aus.
    private void StartWasapiInput(PlaybackEngine playbackEngine, int latencyMilliseconds, bool prefersLowLatency = false)
    {
        _inputChannelNames = [];
        _inputDescription = string.Empty;
        playbackEngine.LiveInput.Configure(0);
        if (_settings.InputDeviceIdentifier == AudioOutputSettings.NoInputDevice)
        {
            return;
        }

        MMDevice? captureDevice = null;
        try
        {
            using MMDeviceEnumerator deviceEnumerator = new();
            captureDevice = string.IsNullOrEmpty(_settings.InputDeviceIdentifier)
                ? deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia)
                : TryGetActiveDevice(deviceEnumerator, _settings.InputDeviceIdentifier);
            if (captureDevice is null)
            {
                return;
            }

            int captureChannels;
            using (AudioClient captureClient = captureDevice.CreateAudioClient())
            {
                captureChannels = captureClient.MixFormat.Channels;
            }

            int channelCount = Math.Clamp(captureChannels, 1, LiveInputBuffer.MaximumChannelCount);
            int captureSampleRate;
            using (AudioClient captureClient = captureDevice.CreateAudioClient())
            {
                captureSampleRate = captureClient.MixFormat.SampleRate;
            }

            WasapiRecorderBuilder recorderBuilder = new WasapiRecorderBuilder()
                .WithDevice(captureDevice)
                .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat((int)playbackEngine.SampleRate, channelCount))
                .WithBufferLength(Math.Clamp(latencyMilliseconds, 10, 100))
                .WithMmcssThreadPriority("Pro Audio");
            if (prefersLowLatency && captureSampleRate == (int)playbackEngine.SampleRate)
            {
                // Die Ausgabe läuft im Niedriglatenz-Modus: den Eingang ebenso (sonst hinge das Mithören am 10-ms-Takt).
                // Lehnt Windows ab, läuft der Eingang im normalen geteilten Modus.
                recorderBuilder = recorderBuilder.WithLowLatency();
            }

            WasapiRecorder recorder = recorderBuilder.Build();
            playbackEngine.LiveInput.Configure(channelCount);
            recorder.DataAvailable += (buffer, _, _, _) => playbackEngine.LiveInput.Write(MemoryMarshal.Cast<byte, float>(buffer), channelCount);
            recorder.StartRecording();
            _wasapiRecorder = recorder;
            _inputLatencySeconds = recorder.LatencyMilliseconds / 1000.0;
            playbackEngine.InputLatencySeconds = _inputLatencySeconds;
            string deviceName = captureDevice.FriendlyName;
            _inputChannelNames = [.. Enumerable.Range(1, channelCount).Select(channelNumber => channelNumber.ToString(CultureInfo.InvariantCulture))];
            _inputDescription = $"{deviceName} · {channelCount} WASAPI";
            _captureDevice = captureDevice;
            _captureDeviceIdentifier = captureDevice.ID;
            captureDevice = null;
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or ArgumentException)
        {
            // Kein (nutzbares) Aufnahmegerät: Wiedergabe läuft trotzdem, Audiospuren können nur nicht aufnehmen.
            _inputDescription = exception.Message;
            playbackEngine.LiveInput.Configure(0);
        }
        finally
        {
            captureDevice?.Dispose();
        }
    }

    private void StopInput()
    {
        if (_wasapiRecorder is not null)
        {
            WasapiRecorder recorder = _wasapiRecorder;
            _wasapiRecorder = null;
            TryIgnoringDeviceErrors(recorder.StopRecording);
            TryIgnoringDeviceErrors(recorder.Dispose);
        }

        if (_captureDevice is not null)
        {
            MMDevice captureDevice = _captureDevice;
            _captureDevice = null;
            TryIgnoringDeviceErrors(captureDevice.Dispose);
        }

        _captureDeviceIdentifier = string.Empty;
        _inputChannelNames = [];
    }

    private static void TryIgnoringDeviceErrors(Action deviceAction)
    {
        try
        {
            deviceAction();
        }
        catch (Exception exception) when (IsDeviceError(exception))
        {
            // Gerät nicht mehr vorhanden oder bereits freigegeben.
        }
    }

    private static List<AudioDeviceInfo> GetWasapiDevices()
    {
        List<AudioDeviceInfo> deviceInfos = [];
        using MMDeviceEnumerator deviceEnumerator = new();
        foreach (MMDevice renderDevice in deviceEnumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            deviceInfos.Add(new AudioDeviceInfo(AudioDriverKind.Wasapi, renderDevice.ID, renderDevice.FriendlyName));
            renderDevice.Dispose();
        }

        return deviceInfos;
    }

    private static IReadOnlyList<AudioDeviceInfo> GetAsioDevices()
    {
        try
        {
            return [.. AsioDevice.GetDriverNames().Select(driverName => new AudioDeviceInfo(AudioDriverKind.Asio, driverName, driverName))];
        }
        catch (Exception exception) when (exception is InvalidOperationException or COMException or UnauthorizedAccessException)
        {
            // Kein ASIO-Treiber installiert oder Registrierung nicht lesbar: dann gibt es eben keine ASIO-Geräte.
            return [];
        }
    }

    private AsioDevice EnsureAsioDevice()
    {
        if (_asioDevice is not null)
        {
            return _asioDevice;
        }

        string driverName = string.IsNullOrEmpty(_settings.DeviceIdentifier)
            ? AsioDevice.GetDriverNames().FirstOrDefault() ?? throw new InvalidOperationException("No ASIO driver is installed.")
            : _settings.DeviceIdentifier;
        if (_asioPanelDevice is not null && _asioPanelDevice.DriverName == driverName)
        {
            // Der Treiber ist für sein Einstellfenster schon offen: dieselbe Instanz spielt (meist ist nur eine erlaubt).
            _asioDevice = _asioPanelDevice;
            _asioPanelDevice = null;
            return _asioDevice;
        }

        _asioDevice = AsioDevice.Open(driverName);
        return _asioDevice;
    }

    private void ReleaseDevices()
    {
        if (_asioDevice is not null)
        {
            AsioDevice asioDevice = _asioDevice;
            _asioDevice = null;
            TryIgnoringDeviceErrors(asioDevice.Dispose);
        }

        if (_wasapiDevice is not null)
        {
            MMDevice wasapiDevice = _wasapiDevice;
            _wasapiDevice = null;
            TryIgnoringDeviceErrors(wasapiDevice.Dispose);
        }
    }

    private static bool? ReadIsHeadphone(MMDevice device)
    {
        try
        {
            if (!device.Properties.Contains(FormFactorPropertyKey))
            {
                return null;
            }

            uint formFactor = Convert.ToUInt32(device.Properties[FormFactorPropertyKey].Value, CultureInfo.InvariantCulture);
            return formFactor is 3 or 5;
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException or FormatException or NotSupportedException)
        {
            return null;
        }
    }

    private MMDevice EnsureWasapiDevice()
    {
        if (_wasapiDevice is not null)
        {
            return _wasapiDevice;
        }

        using MMDeviceEnumerator deviceEnumerator = new();
        _isUsingFallbackDevice = false;
        if (!string.IsNullOrEmpty(_settings.DeviceIdentifier))
        {
            MMDevice? chosenDevice = TryGetActiveDevice(deviceEnumerator, _settings.DeviceIdentifier);
            if (chosenDevice is not null)
            {
                _wasapiDevice = chosenDevice;
                return chosenDevice;
            }

            // Gewähltes Gerät fehlt (abgezogen, deaktiviert): vorübergehend das Standardgerät verwenden.
            _isUsingFallbackDevice = true;
        }

        _wasapiDevice = deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        return _wasapiDevice;
    }

    private static MMDevice? TryGetActiveDevice(MMDeviceEnumerator deviceEnumerator, string deviceIdentifier)
    {
        try
        {
            MMDevice device = deviceEnumerator.GetDevice(deviceIdentifier);
            if (device.State == DeviceState.Active)
            {
                return device;
            }

            device.Dispose();
            return null;
        }
        catch (Exception exception) when (exception is COMException or ArgumentException)
        {
            return null;
        }
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs stoppedEventArguments)
    {
        // Nur unerwartete Abbrüche melden (z. B. Gerät entfernt) – nicht das eigene Anhalten.
        if (!_isStoppingIntentionally && _isOutputActive)
        {
            RaiseDevicesChanged(AudioDeviceChangeKind.PlaybackFailed);
        }
    }

    private void OnAsioStopped(object? sender, StoppedEventArgs stoppedEventArguments)
    {
        if (!_isStoppingIntentionally && _isOutputActive && !_isAsioResetPending)
        {
            RaiseDevicesChanged(AudioDeviceChangeKind.PlaybackFailed);
        }
    }

    // Im Treiberfenster wurden Abtastrate oder Puffergröße geändert: Ausgabe neu starten (liest die Werte neu).
    private void OnAsioDriverResetRequest(object? sender, EventArgs eventArguments)
    {
        if (!_isOutputActive)
        {
            return;
        }

        // Sofort anhalten: Der Treiber baut seine Puffer um; Rückrufe in die alten Puffer wären ein Absturz im Treiber.
        // (Kommt nie aus dem Audio-Rückruf selbst – NAudio reicht die Meldung über den UI- oder einen Pool-Thread weiter.)
        _isAsioResetPending = true;
        if (_asioDevice is { } asioDevice)
        {
            TryIgnoringDeviceErrors(asioDevice.Stop);
        }

        RaiseDevicesChanged(AudioDeviceChangeKind.DeviceFormatChanged);
    }

    private void RaiseDevicesChanged(AudioDeviceChangeKind changeKind) => DevicesChanged?.Invoke(this, changeKind);

    private bool FollowsDefaultDevice
        => _settings.DriverKind == AudioDriverKind.Wasapi && (string.IsNullOrEmpty(_settings.DeviceIdentifier) || _isUsingFallbackDevice);

    private bool IsActiveDevice(string deviceIdentifier)
        => _settings.DriverKind == AudioDriverKind.Wasapi
            && _activeWasapiDeviceIdentifier.Length > 0
            && string.Equals(deviceIdentifier, _activeWasapiDeviceIdentifier, StringComparison.OrdinalIgnoreCase);

    private bool IsMissingChosenDevice(string deviceIdentifier)
        => _isUsingFallbackDevice && string.Equals(deviceIdentifier, _settings.DeviceIdentifier, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Empfängt Gerätemeldungen von Windows. Die Methoden laufen in einem Thread von Windows und dürfen dort
    /// keine Audio-Funktionen aufrufen – sie melden nur weiter; der Neustart geschieht im UI-Thread.
    /// </summary>
    [ComVisible(true)]
    private sealed class DeviceNotificationListener : IEndpointNotificationClient
    {
        private const int ResultOk = 0;

        private readonly AudioOutputService _owner;

        public DeviceNotificationListener(AudioOutputService owner)
        {
            _owner = owner;
        }

        public int OnDeviceStateChanged(string deviceIdentifier, EndpointDeviceState newState)
        {
            if (newState != EndpointDeviceState.Active && _owner.IsActiveDevice(deviceIdentifier))
            {
                _owner.RaiseDevicesChanged(AudioDeviceChangeKind.DeviceUnavailable);
            }
            else if (newState == EndpointDeviceState.Active && _owner.IsMissingChosenDevice(deviceIdentifier))
            {
                _owner.RaiseDevicesChanged(AudioDeviceChangeKind.DeviceAvailableAgain);
            }

            return ResultOk;
        }

        public int OnDeviceAdded(string deviceIdentifier)
        {
            if (_owner.IsMissingChosenDevice(deviceIdentifier))
            {
                _owner.RaiseDevicesChanged(AudioDeviceChangeKind.DeviceAvailableAgain);
            }

            return ResultOk;
        }

        public int OnDeviceRemoved(string deviceIdentifier)
        {
            if (_owner.IsActiveDevice(deviceIdentifier))
            {
                _owner.RaiseDevicesChanged(AudioDeviceChangeKind.DeviceUnavailable);
            }

            return ResultOk;
        }

        public int OnDefaultDeviceChanged(EndpointDataFlow dataFlow, EndpointRole role, string? defaultDeviceIdentifier)
        {
            bool isRelevantDefault = dataFlow == EndpointDataFlow.Render && role == EndpointRole.Multimedia;
            if (isRelevantDefault && _owner.FollowsDefaultDevice
                && !string.Equals(defaultDeviceIdentifier ?? string.Empty, _owner._activeWasapiDeviceIdentifier, StringComparison.OrdinalIgnoreCase))
            {
                _owner.RaiseDevicesChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
            }

            return ResultOk;
        }

        public int OnPropertyValueChanged(string deviceIdentifier, EndpointPropertyKey propertyKey)
        {
            if (propertyKey.FormatIdentifier == DeviceFormatPropertyGroup && _owner.IsActiveDevice(deviceIdentifier))
            {
                _owner.RaiseDevicesChanged(AudioDeviceChangeKind.DeviceFormatChanged);
            }

            return ResultOk;
        }
    }
}
