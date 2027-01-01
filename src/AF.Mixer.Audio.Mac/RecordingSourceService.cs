using System.Collections.Concurrent;
using AF.Mixer.Engine.AudioCd;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Mac;

/// <summary>
/// Weitere Aufnahmequellen unter macOS (Fenster „Aufnahme“): Aufnahmegeräte, einzelne Programme, die gesamte Wiedergabe
/// (beides ab macOS 14.2) und Audio-CDs.
/// </summary>
public sealed class RecordingSourceService : IRecordingSourceService
{
    private const int DriveIdleMilliseconds = 15_000;
    private const int WatchMilliseconds = 2_000;
    private const nint AccessRestricted = 1;
    private const nint AccessDenied = 2;

    private static readonly string[] s_cameraWords = ["webcam", "camera", "kamera", "facetime"];
    private static readonly string[] s_programFolders = ["/Applications/", "/System/Applications/", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Applications") + "/"];

    private readonly Func<string> _interfaceCaptureDevice;
    private readonly PropertyWatch _systemWatch;
    private readonly ConcurrentDictionary<ProgramFeed, byte> _programFeeds = new();
    private readonly Timer _watch;
    private string? _driveSignature;
    private long _lastDriveRequest = long.MinValue / 2;
    private volatile bool _isDisposed;

    /// <summary>
    /// Erzeugt den Dienst. <paramref name="interfaceCaptureDevice"/> liefert die Kennung des Aufnahmegeräts, das als
    /// Interface in den Audio-Einstellungen läuft; es erscheint nicht ein zweites Mal.
    /// </summary>
    public RecordingSourceService(Func<string> interfaceCaptureDevice)
    {
        _interfaceCaptureDevice = interfaceCaptureDevice;
        _systemWatch = new PropertyWatch(CoreAudio.SystemObject, onChanged, "dev#", "dIn ", "prs#");
        _watch = new Timer(_ => watchDrives(), null, WatchMilliseconds, WatchMilliseconds);
    }

    /// <inheritdoc />
    public event EventHandler? SourcesChanged;

    /// <inheritdoc />
    public bool IsApplicationCaptureSupported => OperatingSystem.IsMacOSVersionAtLeast(14, 2);

    /// <inheritdoc />
    public bool IsMicrophoneAccessBlocked
    {
        get
        {
            _ = ObjectiveC.LoadFramework("AVFoundation");
            nint audio = CoreFoundation.NewString("soun");
            nint status = ObjectiveC.Send(ObjectiveC.Class("AVCaptureDevice"), "authorizationStatusForMediaType:", audio);
            CoreFoundation.Release(audio);
            return status is AccessRestricted or AccessDenied;
        }
    }

    /// <inheritdoc />
    public string SystemPlaybackDeviceName => CoreAudioDevice.DefaultOutput()?.Name ?? string.Empty;

    /// <inheritdoc />
    public IReadOnlyList<CaptureDeviceInfo> GetCaptureDevices()
    {
        string interfaceDevice = _interfaceCaptureDevice();
        return [.. CoreAudioDevice.All().Where(device => device.InputChannelCount > 0 && device.Identifier != interfaceDevice).Select(describe)];
    }

    /// <inheritdoc />
    public IReadOnlyList<AudioApplicationInfo> GetApplications()
        => [.. AudioProcess.Others()
            .Where(process => process.IsPlaying || s_programFolders.Any(folder => process.ProgramPath.StartsWith(folder, StringComparison.Ordinal)))
            .GroupBy(process => process.ProgramPath, StringComparer.Ordinal)
            .Select(program => new AudioApplicationInfo((program.FirstOrDefault(process => process.IsPlaying) ?? program.First()).ProcessId, program.Key, program.First().ProgramName,
                string.Empty, program.Count(), Peak: 0f, program.Any(process => process.IsPlaying), Volume: 1f, IsMuted: false))];

    /// <inheritdoc />
    /// <remarks>Pegel fremder Programme gibt macOS nur über einen Mitschnitt her; die Liste bleibt deshalb ohne.</remarks>
    public IReadOnlyDictionary<int, float> GetSessionPeaks() => new Dictionary<int, float>();

    /// <inheritdoc />
    public IReadOnlyList<OpticalDriveInfo> GetOpticalDrives()
    {
        Volatile.Write(ref _lastDriveRequest, Environment.TickCount64);
        List<OpticalDriveInfo> drives = [];
        foreach (string volume in OpticalDrive.Volumes())
        {
            using OpticalDrive? drive = OpticalDrive.Open(volume);
            List<CdTocTrack> audio = [.. drive?.Tracks.Where(track => track.IsAudio) ?? []];
            double seconds = audio.Sum(track => track.SectorCount) * (double)CdAudioFormat.FramesPerSector / CdAudioFormat.SampleRate;
            drives.Add(new OpticalDriveInfo(volume, Path.GetFileName(volume), audio.Count > 0 ? OpticalDiscKind.AudioCd : OpticalDiscKind.NotReady, audio.Count, seconds));
        }

        return drives;
    }

    /// <inheritdoc />
    public AudioCdInfo? ReadAudioCd(string drive)
    {
        using OpticalDrive? disc = OpticalDrive.Volumes().Contains(drive) ? OpticalDrive.Open(drive) : null;
        return disc is null || !disc.Tracks.Any(track => track.IsAudio) ? null
            : new AudioCdInfo(drive, disc.DiscName, string.Empty, [.. disc.Tracks.Where(track => track.IsAudio)
                .Select(track => new AudioCdTrack(track.Number, (int)track.StartSector, (int)track.SectorCount, disc.TitleOf(track.Number), string.Empty))]);
    }

    /// <inheritdoc />
    public Task<AudioCdReadResult> ReadAudioCdTrackAsync(AudioCdReadRequest request, IProgress<AudioCdReadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.Run(() =>
        {
            using OpticalDrive drive = OpticalDrive.Open(request.Drive) ?? throw new IOException("The disc " + request.Drive + " cannot be opened.");
            long discSectors = drive.Tracks.Count == 0 ? request.Track.StartSector + request.Track.SectorCount : drive.Tracks.Max(track => track.StartSector + track.SectorCount);
            (long firstFrame, long endFrame) = FrameRange(request.Track.StartSector, request.Track.SectorCount, request.StartSeconds, request.EndSeconds);
            int uncertain = CdRipper.Rip(drive, firstFrame, endFrame, discSectors, request.ReadOffsetSamples, request.MaximumRetries, request.TargetFilePath,
                new ForwardProgress(progress), cancellationToken);
            return new AudioCdReadResult(request.TargetFilePath, endFrame - firstFrame, uncertain);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public IRecordingSourceFeed? Open(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem)
    {
        ArgumentNullException.ThrowIfNull(source);
        problem = RecordingSourceProblem.None;
        bool isProgramSound = source.Kind is RecordingSourceKind.SystemPlayback or RecordingSourceKind.SystemExceptSelf or RecordingSourceKind.Application;
        if (isProgramSound && !IsApplicationCaptureSupported)
        {
            problem = RecordingSourceProblem.Unsupported;
            return null;
        }

        try
        {
            switch (source.Kind)
            {
                case RecordingSourceKind.Device when source.Identifier.Length > 0:
                    return openDevice(source.Identifier, engineSampleRate, out problem);
                case RecordingSourceKind.SystemPlayback:
                    return register(new ProgramFeed(string.Empty, includesSelf: true, engineSampleRate, onEnded: null));
                case RecordingSourceKind.SystemExceptSelf:
                    return register(new ProgramFeed(string.Empty, includesSelf: false, engineSampleRate, onEnded: null));
                case RecordingSourceKind.Application when source.Identifier.Length > 0:
                    if (AudioProcess.Others().All(process => process.ProgramPath != source.Identifier))
                    {
                        // Das Programm läuft nicht: Startet es, meldet Core Audio einen neuen Prozess, und die Spur nimmt wieder auf.
                        problem = RecordingSourceProblem.Missing;
                        return null;
                    }

                    return register(new ProgramFeed(source.Identifier, includesSelf: false, engineSampleRate, raiseChanged));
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
        _isDisposed = true;
        _watch.Dispose();
        _systemWatch.Dispose();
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

    private static CaptureDeviceInfo describe(CoreAudioDevice device)
    {
        bool isCamera = s_cameraWords.Any(word => device.Name.Contains(word, StringComparison.OrdinalIgnoreCase));
        uint source = CoreAudio.Read<uint>(device.Number, "ssrc", CoreAudio.Input);
        CaptureDeviceForm form = isCamera ? CaptureDeviceForm.Webcam
            : device.IsBluetooth ? CaptureDeviceForm.Headset
            : source == CoreAudio.Code("imic") || source == CoreAudio.Code("emic") || device.Transport == CoreAudio.Code("bltn")
                || device.Name.Contains("mi", StringComparison.OrdinalIgnoreCase) && device.InputChannelCount <= 2 && device.OutputChannelCount == 0 ? CaptureDeviceForm.Microphone
            : CaptureDeviceForm.Line;
        return new CaptureDeviceInfo(device.Identifier, device.Name, form, CaptureDeviceState.Active, device.InputChannelCount, device.SampleRate, device.InputBits(), device.IsBluetooth, SupportsRawSignal: false);
    }

    private DeviceFeed? openDevice(string identifier, double engineSampleRate, out RecordingSourceProblem problem)
    {
        CoreAudioDevice? device = CoreAudioDevice.All().FirstOrDefault(candidate => candidate.Identifier == identifier && candidate.InputChannelCount > 0);
        problem = device is null ? RecordingSourceProblem.Missing : IsMicrophoneAccessBlocked ? RecordingSourceProblem.AccessBlocked : RecordingSourceProblem.None;
        return problem == RecordingSourceProblem.None ? new DeviceFeed(device!, engineSampleRate, raiseChanged) : null;
    }

    private static CdRealtimeFeed? openAudioCd(RecordingSourceDefinition source, double engineSampleRate, out RecordingSourceProblem problem)
    {
        if (OpticalDrive.Open(source.Identifier) is not { } drive)
        {
            problem = RecordingSourceProblem.Missing;
            return null;
        }

        if (drive.Tracks.FirstOrDefault(candidate => candidate.IsAudio && candidate.Number == source.CdTrackNumber) is not { } track)
        {
            drive.Dispose();
            problem = RecordingSourceProblem.NoDisc;
            return null;
        }

        (long firstFrame, long endFrame) = FrameRange(track.StartSector, track.SectorCount, source.CdStartSeconds, source.CdEndSeconds);
        problem = RecordingSourceProblem.None;
        return new CdRealtimeFeed(drive, firstFrame, endFrame, drive.Tracks.Max(candidate => candidate.StartSector + candidate.SectorCount), engineSampleRate);
    }

    private ProgramFeed register(ProgramFeed feed)
    {
        _programFeeds[feed] = 0;
        return feed;
    }

    private void raiseChanged() => SourcesChanged?.Invoke(this, EventArgs.Empty);

    private void onChanged()
    {
        if (_isDisposed)
        {
            return;
        }

        foreach (ProgramFeed feed in _programFeeds.Keys)
        {
            if (feed.IsDisposed)
            {
                _programFeeds.TryRemove(feed, out _);
                continue;
            }

            try
            {
                feed.Update();
            }
            catch (InvalidOperationException exception)
            {
                DiagnosticsLog.Write("audio: recording source: " + exception.Message);
            }
        }

        raiseChanged();
    }

    // Eingelegte oder entnommene Discs melden, solange jemand danach fragt.
    private void watchDrives()
    {
        if (_isDisposed || Environment.TickCount64 - Volatile.Read(ref _lastDriveRequest) > DriveIdleMilliseconds)
        {
            return;
        }

        string signature = string.Join('\n', OpticalDrive.Volumes());
        bool hasChanged = _driveSignature is not null && signature != _driveSignature;
        _driveSignature = signature;
        if (hasChanged)
        {
            raiseChanged();
        }
    }

    private sealed class ForwardProgress(IProgress<AudioCdReadProgress>? target) : IProgress<CdRipProgress>
    {
        public void Report(CdRipProgress value) => target?.Report(new AudioCdReadProgress(value.Fraction, value.SpeedFactor, value.UncertainSectors));
    }
}
