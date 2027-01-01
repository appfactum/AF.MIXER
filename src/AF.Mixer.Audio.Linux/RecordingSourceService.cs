using System.Collections.Concurrent;
using AF.Mixer.Engine.AudioCd;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Weitere Aufnahmequellen unter Linux (Fenster „Aufnahme“): Aufnahmegeräte, einzelne Programme, die gesamte Wiedergabe
/// und Audio-CDs. Ein Programm erscheint, sobald es Ton ausgibt; erkannt wird es an seiner Programmdatei.
/// </summary>
public sealed class RecordingSourceService : IRecordingSourceService
{
    private const int MeterSampleRate = 25;
    private const int MeterIdleMilliseconds = 5_000;
    private const int DriveIdleMilliseconds = 15_000;
    private const int WatchMilliseconds = 2_000;

    private static readonly string[] s_cameraWords = ["webcam", "camera", "kamera", " cam"];

    private readonly Func<string> _interfaceCaptureDevice;
    private readonly PulseConnection _control = new("Quellen", isObserving: true);
    private readonly PulseConnection _streams = new("Aufnahme", isObserving: false);
    private readonly ConcurrentDictionary<ProgramFeed, byte> _programFeeds = new();
    private readonly Dictionary<uint, ProgramMeter> _meters = [];
    private readonly Dictionary<string, (string Signature, OpticalDriveInfo Drive, AudioCdInfo? Disc)> _driveCache = [];
    private readonly Timer _watch;
    private string _driveSignature = string.Empty;
    private long _lastMeterRequest;
    private long _lastDriveRequest = long.MinValue / 2;
    private volatile bool _isDisposed;

    /// <summary>
    /// Erzeugt den Dienst. <paramref name="interfaceCaptureDevice"/> liefert die Kennung des Aufnahmegeräts, das als
    /// Interface in den Audio-Einstellungen läuft; es erscheint nicht ein zweites Mal.
    /// </summary>
    public RecordingSourceService(Func<string> interfaceCaptureDevice)
    {
        _interfaceCaptureDevice = interfaceCaptureDevice;
        _control.Changed += (_, _) => onChanged();
        _watch = new Timer(_ => watch(), null, WatchMilliseconds, WatchMilliseconds);
    }

    /// <inheritdoc />
    public event EventHandler? SourcesChanged;

    /// <inheritdoc />
    public bool IsApplicationCaptureSupported => true;

    /// <inheritdoc />
    public string SystemPlaybackDeviceName
    {
        get
        {
            string defaultSink = _control.DefaultDevices().Sink;
            return _control.Sinks().FirstOrDefault(sink => sink.Name == defaultSink)?.Description ?? string.Empty;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<CaptureDeviceInfo> GetCaptureDevices()
    {
        string interfaceDevice = _interfaceCaptureDevice();
        return [.. _control.Sources().Where(source => !source.IsMonitor && source.Name != interfaceDevice).Select(describe)];
    }

    /// <inheritdoc />
    public IReadOnlyList<AudioApplicationInfo> GetApplications()
    {
        Dictionary<string, AudioApplicationInfo> programs = new(StringComparer.Ordinal);
        IReadOnlyDictionary<int, float> peaks = GetSessionPeaks();
        foreach (PulseProgramStream stream in _control.ProgramStreams())
        {
            if (isOwn(stream))
            {
                continue;
            }

            string identifier = identifierOf(stream);
            int processId = processIdOf(stream);
            AudioApplicationInfo program = new(processId, identifier, stream.ProgramName, stream.Title, 1, peaks.GetValueOrDefault(processId), !stream.IsCorked, stream.Volume, stream.IsMuted);
            programs[identifier] = programs.TryGetValue(identifier, out AudioApplicationInfo? known)
                ? known with
                {
                    WindowCount = known.WindowCount + 1,
                    Peak = Math.Max(known.Peak, program.Peak),
                    HasAudioSession = known.HasAudioSession || program.HasAudioSession,
                    Volume = Math.Max(known.Volume, program.Volume),
                    IsMuted = known.IsMuted && program.IsMuted,
                }
                : program;
        }

        return [.. programs.Values];
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<int, float> GetSessionPeaks()
    {
        Volatile.Write(ref _lastMeterRequest, Environment.TickCount64);
        Dictionary<int, float> peaks = [];
        lock (_meters)
        {
            if (_meters.Count == 0)
            {
                updateMeters();
            }

            foreach (ProgramMeter meter in _meters.Values)
            {
                peaks[meter.ProcessId] = Math.Max(peaks.GetValueOrDefault(meter.ProcessId), meter.Peak);
            }
        }

        return peaks;
    }

    /// <inheritdoc />
    public IReadOnlyList<OpticalDriveInfo> GetOpticalDrives()
    {
        Volatile.Write(ref _lastDriveRequest, Environment.TickCount64);
        return [.. OpticalDrive.DevicePaths().Select(path => readDrive(path).Drive)];
    }

    /// <inheritdoc />
    public AudioCdInfo? ReadAudioCd(string drive) => OpticalDrive.DevicePaths().Contains(drive) ? readDrive(drive).Disc : null;

    /// <inheritdoc />
    public Task<AudioCdReadResult> ReadAudioCdTrackAsync(AudioCdReadRequest request, IProgress<AudioCdReadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.Run(() =>
        {
            using OpticalDrive drive = OpticalDrive.Open(request.Drive) ?? throw new IOException("The drive " + request.Drive + " cannot be opened.");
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
        problem = RecordingSourceProblem.None;
        try
        {
            switch (source.Kind)
            {
                case RecordingSourceKind.Device when source.Identifier.Length > 0:
                    return openDevice(source.Identifier, engineSampleRate, out problem);
                case RecordingSourceKind.SystemPlayback:
                    string defaultSink = _control.DefaultDevices().Sink;
                    string monitorName = _control.Sinks().FirstOrDefault(sink => sink.Name == defaultSink)?.MonitorName ?? string.Empty;
                    return openDevice(monitorName, engineSampleRate, out problem);
                case RecordingSourceKind.SystemExceptSelf:
                    return register(new ProgramFeed(_streams, engineSampleRate, compensatesVolume: false, stream => !isOwn(stream), onEnded: null));
                case RecordingSourceKind.Application when source.Identifier.Length > 0:
                    return openProgram(source, engineSampleRate, out problem);
                case RecordingSourceKind.AudioCd when source.Identifier.Length > 0:
                    return openAudioCd(source, engineSampleRate, out problem);
                default:
                    problem = RecordingSourceProblem.Unsupported;
                    return null;
            }
        }
        catch (InvalidOperationException exception)
        {
            DiagnosticsLog.Write("audio: recording source: " + exception.Message);
            problem = RecordingSourceProblem.Failed;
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
        _watch.Dispose();
        closeMeters();
        _control.Dispose();
        _streams.Dispose();
    }

    /// <summary>Frames eines Titels (absolut auf der Disc) für einen Bereich in Sekunden (Ende 0 = Titelende).</summary>
    internal static (long FirstFrame, long EndFrame) FrameRange(long startSector, long sectorCount, double startSeconds, double endSeconds)
    {
        long trackStart = startSector * CdAudioFormat.FramesPerSector;
        long trackEnd = trackStart + (sectorCount * CdAudioFormat.FramesPerSector);
        long first = Math.Clamp(trackStart + (long)Math.Round(Math.Max(0, startSeconds) * CdAudioFormat.SampleRate), trackStart, trackEnd);
        long end = endSeconds > 0 ? Math.Clamp(trackStart + (long)Math.Round(endSeconds * CdAudioFormat.SampleRate), first, trackEnd) : trackEnd;
        return (first, end);
    }

    private static CaptureDeviceInfo describe(PulseDevice source)
    {
        bool isBluetooth = source.Bus == "bluetooth";
        bool isCamera = source.FormFactor == "webcam" || s_cameraWords.Any(word => source.Description.Contains(word, StringComparison.OrdinalIgnoreCase));
        CaptureDeviceForm form = isCamera ? CaptureDeviceForm.Webcam
            : isBluetooth || source.FormFactor is "headset" or "headphone" or "handset" or "hands-free" ? CaptureDeviceForm.Headset
            : source.FormFactor == "microphone" || source.PortName.Contains("mic", StringComparison.OrdinalIgnoreCase) ? CaptureDeviceForm.Microphone
            : CaptureDeviceForm.Line;
        return new CaptureDeviceInfo(source.Name, source.Description, form, source.IsPluggedIn ? CaptureDeviceState.Active : CaptureDeviceState.Unplugged,
            source.ChannelCount, source.SampleRate, source.BitsPerSample, isBluetooth, SupportsRawSignal: false);
    }

    private static bool isOwn(PulseProgramStream stream) => stream.ProcessId == Environment.ProcessId || stream.ProgramName == "AF.MIXER";

    // Programme aus einer Sandbox (Flatpak) nennen ihre Prozessnummer dort; dann bleibt der Name als Kennung.
    private static string identifierOf(PulseProgramStream stream)
    {
        if (stream.ProcessId > 0)
        {
            try
            {
                if (new FileInfo("/proc/" + stream.ProcessId.ToString(CultureInfo.InvariantCulture) + "/exe").LinkTarget is { Length: > 0 } path
                    && (stream.BinaryName.Length == 0 || Path.GetFileName(path).StartsWith(stream.BinaryName, StringComparison.Ordinal)))
                {
                    return path;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Gehört einem anderen Benutzer.
            }
        }

        return stream.BinaryName.Length > 0 ? stream.BinaryName : stream.ProgramName;
    }

    private static int processIdOf(PulseProgramStream stream) => stream.ProcessId > 0 ? stream.ProcessId : -1 - (int)stream.Index;

    private PulseDeviceFeed? openDevice(string deviceName, double engineSampleRate, out RecordingSourceProblem problem)
    {
        PulseDevice? device = _control.Sources().FirstOrDefault(candidate => candidate.Name == deviceName);
        problem = device is null ? RecordingSourceProblem.Missing : RecordingSourceProblem.None;
        return device is null ? null : new PulseDeviceFeed(_streams, device, engineSampleRate, onChanged);
    }

    private ProgramFeed? openProgram(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem)
    {
        string identifier = source.Identifier;
        if (!_control.ProgramStreams().Any(stream => identifierOf(stream) == identifier))
        {
            // Das Programm spielt nicht: Beginnt es, meldet der Server einen neuen Strom, und die Spur nimmt wieder auf.
            problem = RecordingSourceProblem.Missing;
            return null;
        }

        problem = RecordingSourceProblem.None;
        return register(new ProgramFeed(_streams, engineSampleRate, source.CompensatesApplicationVolume, stream => !isOwn(stream) && identifierOf(stream) == identifier, () => SourcesChanged?.Invoke(this, EventArgs.Empty)));
    }

    private static CdRealtimeFeed? openAudioCd(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem)
    {
        if (OpticalDrive.Open(source.Identifier) is not { } drive)
        {
            problem = RecordingSourceProblem.Missing;
            return null;
        }

        IReadOnlyList<CdTocTrack> toc = drive.ReadToc();
        if (toc.FirstOrDefault(candidate => candidate.IsAudio && candidate.Number == source.CdTrackNumber) is not { } track)
        {
            drive.Dispose();
            problem = RecordingSourceProblem.NoDisc;
            return null;
        }

        (long firstFrame, long endFrame) = FrameRange(track.StartSector, track.SectorCount, source.CdStartSeconds, source.CdEndSeconds);
        problem = RecordingSourceProblem.None;
        return new CdRealtimeFeed(drive, firstFrame, endFrame, toc.Max(candidate => candidate.StartSector + candidate.SectorCount), engineSampleRate);
    }

    private ProgramFeed register(ProgramFeed feed)
    {
        _programFeeds[feed] = 0;
        return feed;
    }

    private void onChanged()
    {
        if (_isDisposed)
        {
            return;
        }

        if (!_programFeeds.IsEmpty)
        {
            IReadOnlyList<PulseProgramStream> streams = _control.ProgramStreams();
            foreach (ProgramFeed feed in _programFeeds.Keys)
            {
                if (feed.IsDisposed)
                {
                    _programFeeds.TryRemove(feed, out _);
                }
                else
                {
                    feed.Update(streams);
                }
            }
        }

        lock (_meters)
        {
            if (_meters.Count > 0)
            {
                updateMeters();
            }
        }

        SourcesChanged?.Invoke(this, EventArgs.Empty);
    }

    // Kleine Pegel der Programmliste: je Strom ein Messstrom, den der Server schon auf Spitzenwerte verdichtet.
    private void updateMeters()
    {
        IReadOnlyList<PulseProgramStream> streams = _control.ProgramStreams();
        foreach (uint index in _meters.Keys.Where(index => streams.All(stream => stream.Index != index)).ToList())
        {
            _meters.Remove(index, out ProgramMeter? ended);
            ended?.Dispose();
        }

        foreach (PulseProgramStream stream in streams)
        {
            if (!isOwn(stream) && !_meters.ContainsKey(stream.Index) && ProgramMeter.TryOpen(_streams, stream, processIdOf(stream)) is { } meter)
            {
                _meters[stream.Index] = meter;
            }
        }
    }

    private void closeMeters()
    {
        lock (_meters)
        {
            foreach (ProgramMeter meter in _meters.Values)
            {
                meter.Dispose();
            }

            _meters.Clear();
        }
    }

    // Alle zwei Sekunden: nicht mehr gebrauchte Pegel schließen, eingelegte oder entnommene Discs melden.
    private void watch()
    {
        if (_isDisposed)
        {
            return;
        }

        if (Environment.TickCount64 - Volatile.Read(ref _lastMeterRequest) > MeterIdleMilliseconds)
        {
            closeMeters();
        }

        if (Environment.TickCount64 - Volatile.Read(ref _lastDriveRequest) > DriveIdleMilliseconds)
        {
            return;
        }

        string signature = string.Join(';', OpticalDrive.DevicePaths().Select(signatureOf));
        bool isFirst = _driveSignature.Length == 0;
        if (signature != _driveSignature)
        {
            _driveSignature = signature;
            if (!isFirst)
            {
                SourcesChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    // Zustand und Inhaltsverzeichnis einer Disc: ändert sich, sobald eine andere im Laufwerk liegt.
    private static string signatureOf(string devicePath)
    {
        using OpticalDrive? drive = OpticalDrive.Open(devicePath);
        return drive is null ? devicePath + "|?"
            : drive.MissingDisc() is { } missing ? devicePath + "|" + missing
            : devicePath + "|" + string.Join(',', drive.ReadToc().Select(track => track.StartSector));
    }

    private (OpticalDriveInfo Drive, AudioCdInfo? Disc) readDrive(string devicePath)
    {
        string signature = signatureOf(devicePath);
        lock (_driveCache)
        {
            if (_driveCache.TryGetValue(devicePath, out var cached) && cached.Signature == signature)
            {
                return (cached.Drive, cached.Disc);
            }
        }

        string name = OpticalDrive.ProductName(devicePath);
        OpticalDriveInfo drive = new(devicePath, name, OpticalDiscKind.None, 0, 0);
        AudioCdInfo? disc = null;
        using (OpticalDrive? device = OpticalDrive.Open(devicePath))
        {
            if (device is not null)
            {
                IReadOnlyList<CdTocTrack> toc = device.ReadToc();
                List<CdTocTrack> audio = [.. toc.Where(track => track.IsAudio)];
                OpticalDiscKind kind = device.MissingDisc() ?? (audio.Count > 0 ? OpticalDiscKind.AudioCd : toc.Count > 0 ? OpticalDiscKind.Data : OpticalDiscKind.NotReady);
                double seconds = audio.Sum(track => track.SectorCount) * (double)CdAudioFormat.FramesPerSector / CdAudioFormat.SampleRate;
                drive = new OpticalDriveInfo(devicePath, name, kind, audio.Count, seconds);
                if (kind == OpticalDiscKind.AudioCd)
                {
                    CdText text = device.ReadCdText();
                    disc = new AudioCdInfo(devicePath, text.AlbumTitle, text.AlbumPerformer,
                        [.. audio.Select(track => new AudioCdTrack(track.Number, (int)track.StartSector, (int)track.SectorCount,
                            text.Titles.GetValueOrDefault(track.Number, string.Empty), text.Performers.GetValueOrDefault(track.Number, string.Empty)))]);
                }
            }
        }

        lock (_driveCache)
        {
            _driveCache[devicePath] = (signature, drive, disc);
        }

        return (drive, disc);
    }

    private sealed class ForwardProgress(IProgress<AudioCdReadProgress>? target) : IProgress<CdRipProgress>
    {
        public void Report(CdRipProgress value) => target?.Report(new AudioCdReadProgress(value.Fraction, value.SpeedFactor, value.UncertainSectors));
    }

    private sealed class ProgramMeter : IDisposable
    {
        private PulseStream? _stream;
        private float _peak;

        private ProgramMeter(int processId) => ProcessId = processId;

        public int ProcessId { get; }

        public float Peak => Volatile.Read(ref _peak);

        public static ProgramMeter? TryOpen(PulseConnection connection, PulseProgramStream stream, int processId)
        {
            ProgramMeter meter = new(processId);
            try
            {
                meter._stream = PulseStream.OpenCapture(connection, stream.SinkName + ".monitor", 1, MeterSampleRate, 1, meter.measure, stream.Index, isPeakMeter: true);
                return meter;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        public void Dispose() => _stream?.Dispose();

        private void measure(ReadOnlySpan<float> samples)
        {
            float peak = 0f;
            foreach (float sample in samples)
            {
                peak = Math.Max(peak, Math.Abs(sample));
            }

            Volatile.Write(ref _peak, peak);
        }
    }
}
