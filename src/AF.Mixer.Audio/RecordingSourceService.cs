using AF.Mixer.Engine.AudioCd;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Services;
using NAudio.CoreAudioApi;

namespace AF.Mixer.Audio;

/// <summary>
/// Weitere Aufnahmequellen unter Windows (Fenster „Aufnahme“): Aufnahmegeräte über WASAPI, sortiert nach Bauform
/// in Eingänge und Mikrofone, Webcams über ihre Gerätegruppe, Bluetooth-Headsets, Datenschutz-Sperre; Programme mit
/// Fenstern und Tonsitzungen (Prozess-Loopback), die gesamte Wiedergabe und alles außer AF.MIXER. Anstecken,
/// Abziehen und das Wiederkommen eines beendeten Programms meldet <see cref="SourcesChanged"/>.
/// </summary>
public sealed class RecordingSourceService : IRecordingSourceService
{
    private static readonly PropertyKey RawProcessingSupportedKey = new(new Guid("8943b373-388c-4395-b557-bc6dbaffafdb"), 2);
    private static readonly PropertyKey ContainerIdKey = new(CameraDevices.ContainerIdFormat, 2);

    private readonly Func<string> _interfaceCaptureDevice;
    private readonly Lock _cacheLock = new();
    private readonly MMDeviceEnumerator? _notificationEnumerator;
    private readonly MMDeviceNotificationClient? _notifications;
    private readonly AudioSessionMonitor _sessions = new();
    private readonly HashSet<string> _waitingPrograms = new(StringComparer.OrdinalIgnoreCase);
    private readonly Timer _programWatch;
    private readonly Timer _driveWatch;
    private readonly Dictionary<string, (string Signature, OpticalDriveInfo Drive, AudioCdInfo? Disc)> _driveCache = new(StringComparer.OrdinalIgnoreCase);
    private string _driveSignature = string.Empty;
    private long _lastDriveRequest;
    private IReadOnlyList<CaptureDeviceInfo>? _devices;
    private string _cachedForInterface = string.Empty;
    private bool _isDisposed;

    /// <summary>
    /// Erzeugt den Dienst. <paramref name="interfaceCaptureDevice"/> liefert die Kennung des Aufnahmegeräts, das als
    /// Interface in den Audio-Einstellungen läuft (leer bei ASIO); es erscheint nicht ein zweites Mal.
    /// </summary>
    public RecordingSourceService(Func<string> interfaceCaptureDevice)
    {
        _interfaceCaptureDevice = interfaceCaptureDevice ?? throw new ArgumentNullException(nameof(interfaceCaptureDevice));
        _programWatch = new Timer(_ => WatchWaitingPrograms(), null, Timeout.Infinite, Timeout.Infinite);
        _driveWatch = new Timer(_ => WatchDrives(), null, 2_000, 2_000);
        try
        {
            _notificationEnumerator = new MMDeviceEnumerator();
            _notifications = _notificationEnumerator.CreateNotificationClient(useSynchronizationContext: false);
            _notifications.DeviceStateChanged += (_, _) => OnDevicesChanged();
            _notifications.DeviceAdded += (_, _) => OnDevicesChanged();
            _notifications.DeviceRemoved += (_, _) => OnDevicesChanged();
            _notifications.DefaultDeviceChanged += (_, _) => OnDevicesChanged();
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException or InvalidOperationException)
        {
            // Ohne Benachrichtigungen bleibt die Liste bis zum nächsten Öffnen des Fensters stehen.
            _notifications = null;
        }
    }

    /// <inheritdoc />
    public event EventHandler? SourcesChanged;

    /// <inheritdoc />
    public bool IsApplicationCaptureSupported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348);

    /// <inheritdoc />
    public bool IsMicrophoneAccessBlocked => MicrophonePrivacy.IsDesktopAccessBlocked();

    /// <inheritdoc />
    public string SystemPlaybackDeviceName
    {
        get
        {
            try
            {
                using MMDeviceEnumerator enumerator = new();
                if (enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out MMDevice? device))
                {
                    using (device)
                    {
                        return device.FriendlyName;
                    }
                }
            }
            catch (COMException)
            {
                // Kein Wiedergabegerät.
            }

            return string.Empty;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<CaptureDeviceInfo> GetCaptureDevices()
    {
        string interfaceDevice = _interfaceCaptureDevice() ?? string.Empty;
        lock (_cacheLock)
        {
            if (_devices is not null && _cachedForInterface == interfaceDevice)
            {
                return _devices;
            }
        }

        IReadOnlyList<CaptureDeviceInfo> devices = EnumerateCaptureDevices(interfaceDevice);
        lock (_cacheLock)
        {
            _devices = devices;
            _cachedForInterface = interfaceDevice;
        }

        return devices;
    }

    /// <inheritdoc />
    public IReadOnlyList<AudioApplicationInfo> GetApplications()
    {
        if (!IsApplicationCaptureSupported)
        {
            return [];
        }

        try
        {
            return CollectApplications(_sessions.Current);
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return [];
        }
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<int, float> GetSessionPeaks()
        => _sessions.Current.ToDictionary(entry => entry.Key, entry => entry.Value.IsMuted ? 0f : entry.Value.Peak);

    /// <inheritdoc />
    public IReadOnlyList<OpticalDriveInfo> GetOpticalDrives()
    {
        Volatile.Write(ref _lastDriveRequest, Environment.TickCount64);
        List<OpticalDriveInfo> drives = [];
        foreach (DriveInfo drive in OpticalDriveInfos())
        {
            drives.Add(ReadDrive(drive).Drive);
        }

        return drives;
    }

    /// <inheritdoc />
    public AudioCdInfo? ReadAudioCd(string drive)
    {
        DriveInfo? info = OpticalDriveInfos().FirstOrDefault(candidate => string.Equals(LetterOf(candidate), drive, StringComparison.OrdinalIgnoreCase));
        return info is null ? null : ReadDrive(info).Disc;
    }

    /// <inheritdoc />
    public Task<AudioCdReadResult> ReadAudioCdTrackAsync(AudioCdReadRequest request, IProgress<AudioCdReadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.Run(() =>
        {
            using WindowsCdDrive drive = WindowsCdDrive.Open(request.Drive) ?? throw new IOException("The drive " + request.Drive + " cannot be opened.");
            drive.SetReadSpeed(request.ReadSpeedFactor);
            IReadOnlyList<CdTocTrack> toc = drive.ReadToc();
            long discSectors = toc.Count == 0 ? request.Track.StartSector + request.Track.SectorCount : toc.Max(track => track.StartSector + track.SectorCount);
            (long firstFrame, long endFrame) = FrameRange(request.Track.StartSector, request.Track.SectorCount, request.StartSeconds, request.EndSeconds);
            int uncertain = CdRipper.Rip(drive, firstFrame, endFrame, discSectors, request.ReadOffsetSamples, request.MaximumRetries, request.TargetFilePath,
                new ForwardProgress(progress), cancellationToken);
            drive.SetReadSpeed(0);
            return new AudioCdReadResult(request.TargetFilePath, endFrame - firstFrame, uncertain);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public IRecordingSourceFeed? Open(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem)
    {
        ArgumentNullException.ThrowIfNull(source);
        switch (source.Kind)
        {
            case RecordingSourceKind.Device when source.Identifier.Length > 0:
                return WasapiDeviceFeed.TryOpen(source, engineSampleRate, IsMicrophoneAccessBlocked, OnDevicesChanged, out problem, out _);
            case RecordingSourceKind.SystemPlayback:
            case RecordingSourceKind.SystemExceptSelf:
                return LoopbackFeed.TryOpen(source, 0, engineSampleRate, _sessions, OnDevicesChanged, out problem, out _);
            case RecordingSourceKind.AudioCd when source.Identifier.Length > 0:
                return OpenAudioCd(source, engineSampleRate, out problem);
            case RecordingSourceKind.Application when source.Identifier.Length > 0:
                int processId = FindRunningProgram(source.Identifier);
                if (processId == 0)
                {
                    // Das Programm läuft nicht: Startet es, meldet der Dienst das, und die Spur nimmt wieder auf.
                    WaitForProgram(source.Identifier);
                    problem = RecordingSourceProblem.Missing;
                    return null;
                }

                lock (_waitingPrograms)
                {
                    _waitingPrograms.Remove(source.Identifier);
                }

                return LoopbackFeed.TryOpen(source, processId, engineSampleRate, _sessions, () => OnProgramEnded(source.Identifier), out problem, out _);
            default:
                problem = RecordingSourceProblem.Unsupported;
                return null;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _programWatch.Dispose();
        _driveWatch.Dispose();
        _notifications?.Dispose();
        _notificationEnumerator?.Dispose();
        _sessions.Dispose();
    }

    /// <summary>True, wenn der Treiber das Rohsignal ohne Klangverbesserung von Windows anbietet.</summary>
    internal static bool SupportsRawSignal(MMDevice device)
    {
        try
        {
            return device.Properties.TryGetValue(RawProcessingSupportedKey, out bool isSupported) && isSupported;
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException or NotSupportedException)
        {
            return false;
        }
    }

    // ===== Audio-CD =====

    /// <summary>Frames eines Titels (absolut auf der Disc) für einen Bereich in Sekunden (Ende 0 = Titelende).</summary>
    internal static (long FirstFrame, long EndFrame) FrameRange(long startSector, long sectorCount, double startSeconds, double endSeconds)
    {
        long trackStart = startSector * CdAudioFormat.FramesPerSector;
        long trackEnd = trackStart + (sectorCount * CdAudioFormat.FramesPerSector);
        long first = Math.Clamp(trackStart + (long)Math.Round(Math.Max(0, startSeconds) * CdAudioFormat.SampleRate), trackStart, trackEnd);
        long end = endSeconds > 0 ? Math.Clamp(trackStart + (long)Math.Round(endSeconds * CdAudioFormat.SampleRate), first, trackEnd) : trackEnd;
        return (first, end);
    }

    private static CdRealtimeFeed? OpenAudioCd(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem)
    {
        WindowsCdDrive? drive = WindowsCdDrive.Open(source.Identifier);
        if (drive is null)
        {
            problem = RecordingSourceProblem.Missing;
            return null;
        }

        IReadOnlyList<CdTocTrack> toc = drive.ReadToc();
        CdTocTrack? track = toc.FirstOrDefault(candidate => candidate.IsAudio && candidate.Number == source.CdTrackNumber);
        if (track is null)
        {
            drive.Dispose();
            problem = RecordingSourceProblem.NoDisc;
            return null;
        }

        (long firstFrame, long endFrame) = FrameRange(track.StartSector, track.SectorCount, source.CdStartSeconds, source.CdEndSeconds);
        problem = RecordingSourceProblem.None;
        return new CdRealtimeFeed(drive, firstFrame, endFrame, toc.Max(candidate => candidate.StartSector + candidate.SectorCount), engineSampleRate);
    }

    private static IEnumerable<DriveInfo> OpticalDriveInfos()
    {
        try
        {
            return [.. DriveInfo.GetDrives().Where(drive => drive.DriveType == DriveType.CDRom)];
        }
        catch (IOException)
        {
            return [];
        }
    }

    private static string LetterOf(DriveInfo drive) => drive.Name[..2].ToUpperInvariant();

    private static string SignatureOf(DriveInfo drive)
    {
        try
        {
            return drive.IsReady ? string.Create(CultureInfo.InvariantCulture, $"{LetterOf(drive)}|{drive.VolumeLabel}|{drive.TotalSize}|{drive.DriveFormat}") : LetterOf(drive) + "|-";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return LetterOf(drive) + "|?";
        }
    }

    // Zustand eines Laufwerks und Inhaltsverzeichnis der Disc; gemerkt, bis eine andere Disc im Laufwerk liegt.
    private (OpticalDriveInfo Drive, AudioCdInfo? Disc) ReadDrive(DriveInfo info)
    {
        string letter = LetterOf(info);
        string signature = SignatureOf(info);
        lock (_driveCache)
        {
            if (_driveCache.TryGetValue(letter, out var cached) && cached.Signature == signature)
            {
                return (cached.Drive, cached.Disc);
            }
        }

        OpticalDriveInfo drive = new(letter, "CD/DVD", OpticalDiscKind.None, 0, 0);
        AudioCdInfo? disc = null;
        using (WindowsCdDrive? device = WindowsCdDrive.Open(letter))
        {
            if (device is not null)
            {
                string name = device.ReadProductName();
                name = name.Length > 0 ? name : "CD/DVD";
                IReadOnlyList<CdTocTrack> toc = device.ReadToc();
                List<CdTocTrack> audio = [.. toc.Where(track => track.IsAudio)];
                OpticalDiscKind kind = toc.Count == 0 ? (signature.EndsWith("|-", StringComparison.Ordinal) ? OpticalDiscKind.None : OpticalDiscKind.NotReady)
                    : audio.Count > 0 ? OpticalDiscKind.AudioCd
                    : IsVideoDisc(info) ? OpticalDiscKind.Video
                    : OpticalDiscKind.Data;
                double seconds = audio.Sum(track => track.SectorCount) * (double)CdAudioFormat.FramesPerSector / CdAudioFormat.SampleRate;
                drive = new OpticalDriveInfo(letter, name, kind, audio.Count, seconds);
                if (kind == OpticalDiscKind.AudioCd)
                {
                    CdText text = device.ReadCdText();
                    disc = new AudioCdInfo(letter, text.AlbumTitle, text.AlbumPerformer,
                        [.. audio.Select(track => new AudioCdTrack(track.Number, (int)track.StartSector, (int)track.SectorCount,
                            text.Titles.GetValueOrDefault(track.Number, string.Empty), text.Performers.GetValueOrDefault(track.Number, string.Empty)))]);
                }
            }
        }

        lock (_driveCache)
        {
            _driveCache[letter] = (signature, drive, disc);
        }

        return (drive, disc);
    }

    private static bool IsVideoDisc(DriveInfo drive)
    {
        try
        {
            return drive.IsReady && (Directory.Exists(Path.Combine(drive.RootDirectory.FullName, "VIDEO_TS")) || Directory.Exists(Path.Combine(drive.RootDirectory.FullName, "BDMV")));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Alle zwei Sekunden, solange die Seite „Audio-CD“ vor Kurzem gefragt hat: eingelegte oder entnommene Discs melden.
    private void WatchDrives()
    {
        if (_isDisposed || Environment.TickCount64 - Volatile.Read(ref _lastDriveRequest) > 15_000)
        {
            return;
        }

        string signature = string.Join(';', OpticalDriveInfos().Select(SignatureOf));
        if (signature == _driveSignature)
        {
            return;
        }

        bool isFirst = _driveSignature.Length == 0;
        _driveSignature = signature;
        if (!isFirst)
        {
            SourcesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class ForwardProgress(IProgress<AudioCdReadProgress>? target) : IProgress<CdRipProgress>
    {
        public void Report(CdRipProgress value) => target?.Report(new AudioCdReadProgress(value.Fraction, value.SpeedFactor, value.UncertainSectors));
    }

    // Programme mit sichtbaren Fenstern oder Tonsitzungen, je Programmdatei ein Eintrag (ohne AF.MIXER selbst).
    private static List<AudioApplicationInfo> CollectApplications(IReadOnlyDictionary<int, AudioSessionMonitor.ProcessAudio> sessions)
    {
        Dictionary<int, ApplicationInterop.ProcessEntry> processes = ApplicationInterop.Processes();
        List<ApplicationInterop.WindowInfo> windows = ApplicationInterop.VisibleWindows();
        HashSet<int> windowed = [.. windows.Select(window => window.ProcessId)];
        int ownRoot = AudioSessionMonitor.RootOf(Environment.ProcessId, processes, windowed);
        Dictionary<int, List<ApplicationInterop.WindowInfo>> windowsByRoot = [];
        foreach (ApplicationInterop.WindowInfo window in windows)
        {
            int root = AudioSessionMonitor.RootOf(window.ProcessId, processes, windowed);
            if (!windowsByRoot.TryGetValue(root, out List<ApplicationInterop.WindowInfo>? list))
            {
                list = [];
                windowsByRoot[root] = list;
            }

            list.Add(window);
        }

        Dictionary<string, AudioApplicationInfo> byPath = new(StringComparer.OrdinalIgnoreCase);
        foreach (int root in windowsByRoot.Keys.Concat(sessions.Keys).Distinct())
        {
            if (root == ownRoot || root == Environment.ProcessId || !processes.ContainsKey(root))
            {
                continue;
            }

            string path = ApplicationInterop.ExecutablePath(root);
            if (path.Length == 0)
            {
                continue;
            }

            List<ApplicationInterop.WindowInfo> own = windowsByRoot.GetValueOrDefault(root) ?? [];
            string title = own.OrderByDescending(window => window.Area).Select(window => window.Title).FirstOrDefault() ?? string.Empty;
            AudioSessionMonitor.ProcessAudio audio = sessions.GetValueOrDefault(root);
            bool hasSession = sessions.ContainsKey(root);
            AudioApplicationInfo info = new(root, path, ProgramName(path), title, own.Count, audio.Peak, hasSession && audio.HasActiveSession,
                hasSession ? audio.Volume : 1f, hasSession && audio.IsMuted);
            if (byPath.TryGetValue(path, out AudioApplicationInfo? existing))
            {
                // Mehrere Instanzen eines Programms: die mit Ton oder den meisten Fenstern.
                bool isBetter = (info.HasAudioSession && !existing.HasAudioSession) || (info.HasAudioSession == existing.HasAudioSession && info.WindowCount > existing.WindowCount);
                info = isBetter ? info with { WindowCount = info.WindowCount + existing.WindowCount }
                    : existing with { WindowCount = existing.WindowCount + info.WindowCount };
            }

            byPath[path] = info;
        }

        return [.. byPath.Values];
    }

    // Name eines Programms aus der Programmdatei („Google Chrome“), sonst der Dateiname.
    private static string ProgramName(string path)
    {
        try
        {
            FileVersionInfo version = FileVersionInfo.GetVersionInfo(path);
            string? name = !string.IsNullOrWhiteSpace(version.FileDescription) ? version.FileDescription : version.ProductName;
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name.Trim();
            }
        }
        catch (Exception exception) when (exception is FileNotFoundException or IOException or UnauthorizedAccessException)
        {
            // Ohne Versionsangaben bleibt der Dateiname.
        }

        return Path.GetFileNameWithoutExtension(path);
    }

    // Prozess-ID der Wurzel eines laufenden Programms (bevorzugt mit Ton, dann mit Fenstern); 0, wenn es nicht läuft.
    private int FindRunningProgram(string executablePath)
    {
        try
        {
            return CollectApplications(_sessions.Current)
                .Where(application => string.Equals(application.ExecutablePath, executablePath, StringComparison.OrdinalIgnoreCase))
                .Select(application => application.ProcessId)
                .FirstOrDefault();
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return 0;
        }
    }

    private void WaitForProgram(string executablePath)
    {
        lock (_waitingPrograms)
        {
            if (_waitingPrograms.Add(executablePath) && _waitingPrograms.Count == 1)
            {
                _programWatch.Change(2_000, 2_000);
            }
        }
    }

    private void OnProgramEnded(string executablePath)
    {
        WaitForProgram(executablePath);
        OnDevicesChanged();
    }

    // Alle zwei Sekunden: Läuft ein erwartetes Programm wieder, melden (die Spur öffnet es dann neu).
    private void WatchWaitingPrograms()
    {
        string[] waiting;
        lock (_waitingPrograms)
        {
            waiting = [.. _waitingPrograms];
            if (waiting.Length == 0)
            {
                _programWatch.Change(Timeout.Infinite, Timeout.Infinite);
                return;
            }
        }

        HashSet<string> runningNames = new(ApplicationInterop.Processes().Values.Select(process => process.ExecutableName), StringComparer.OrdinalIgnoreCase);
        if (waiting.Any(path => runningNames.Contains(Path.GetFileName(path))))
        {
            OnDevicesChanged();
        }
    }

    private void OnDevicesChanged()
    {
        lock (_cacheLock)
        {
            _devices = null;
        }

        SourcesChanged?.Invoke(this, EventArgs.Empty);
    }

    private static List<CaptureDeviceInfo> EnumerateCaptureDevices(string interfaceDevice)
    {
        List<CaptureDeviceInfo> devices = [];
        HashSet<Guid> cameraContainers;
        try
        {
            cameraContainers = CameraDevices.ContainerIdentifiers();
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            cameraContainers = [];
        }

        try
        {
            using MMDeviceEnumerator enumerator = new();
            using MMDeviceCollection endpoints = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active | DeviceState.Disabled | DeviceState.Unplugged);
            foreach (MMDevice endpoint in endpoints)
            {
                using (endpoint)
                {
                    if (string.Equals(endpoint.ID, interfaceDevice, StringComparison.OrdinalIgnoreCase)
                        || ReadDevice(endpoint, cameraContainers) is not CaptureDeviceInfo info)
                    {
                        continue;
                    }

                    devices.Add(info);
                }
            }
        }
        catch (COMException)
        {
            // Ohne Audiodienst gibt es keine weiteren Geräte.
        }

        return devices;
    }

    private static CaptureDeviceInfo? ReadDevice(MMDevice endpoint, HashSet<Guid> cameraContainers)
    {
        try
        {
            CaptureDeviceState state = endpoint.State switch
            {
                DeviceState.Active => CaptureDeviceState.Active,
                DeviceState.Disabled => CaptureDeviceState.Disabled,
                _ => CaptureDeviceState.Unplugged,
            };
            PropertyStore properties = endpoint.Properties;
            string friendlyName = endpoint.FriendlyName;
            string deviceName = SafeDeviceName(endpoint);
            uint formFactor = properties.TryGetValue(PropertyKeys.PKEY_AudioEndpoint_FormFactor, out uint factor) ? factor : 10;
            bool isInCameraGroup = properties.TryGetValue(ContainerIdKey, out Guid container) && cameraContainers.Contains(container);
            bool isCamera = isInCameraGroup || CameraDevices.LooksLikeCamera(friendlyName) || CameraDevices.LooksLikeCamera(deviceName);
            bool isBluetooth = LooksLikeBluetooth(friendlyName) || LooksLikeBluetooth(deviceName);
            CaptureDeviceForm form = isCamera ? CaptureDeviceForm.Webcam
                : formFactor switch
                {
                    4 => CaptureDeviceForm.Microphone,
                    5 or 6 => CaptureDeviceForm.Headset,
                    _ when isBluetooth => CaptureDeviceForm.Headset,
                    _ => CaptureDeviceForm.Line,
                };
            (int channels, int sampleRate, int bits) = ReadFormat(properties);
            string name = form == CaptureDeviceForm.Webcam && deviceName.Length > 0 ? deviceName : friendlyName;
            return new CaptureDeviceInfo(endpoint.ID, name, form, state, channels, sampleRate, bits, isBluetooth, state == CaptureDeviceState.Active && SupportsRawSignal(endpoint));
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException or NotSupportedException or InvalidDataException)
        {
            return null;
        }
    }

    private static string SafeDeviceName(MMDevice endpoint)
    {
        try
        {
            return endpoint.DeviceFriendlyName;
        }
        catch (COMException)
        {
            return string.Empty;
        }
    }

    private static bool LooksLikeBluetooth(string name)
        => name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) || name.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase)
           || name.Contains("Freisprech", StringComparison.OrdinalIgnoreCase) || name.Contains("AG Audio", StringComparison.OrdinalIgnoreCase);

    // Format des Geräts aus PKEY_AudioEngine_DeviceFormat (WAVEFORMATEX, bei WAVE_FORMAT_EXTENSIBLE mit gültigen Bits).
    private static (int Channels, int SampleRate, int Bits) ReadFormat(PropertyStore properties)
    {
        if (!properties.TryGetValue(PropertyKeys.PKEY_AudioEngine_DeviceFormat, out byte[]? blob) || blob is null || blob.Length < 16)
        {
            return (1, 0, 0);
        }

        int formatTag = BitConverter.ToUInt16(blob, 0);
        int channels = BitConverter.ToUInt16(blob, 2);
        int sampleRate = BitConverter.ToInt32(blob, 4);
        int bits = BitConverter.ToUInt16(blob, 14);
        if (formatTag == 0xFFFE && blob.Length >= 20)
        {
            int validBits = BitConverter.ToUInt16(blob, 18);
            bits = validBits > 0 ? validBits : bits;
        }

        return (Math.Max(1, channels), Math.Max(0, sampleRate), Math.Max(0, bits));
    }
}
