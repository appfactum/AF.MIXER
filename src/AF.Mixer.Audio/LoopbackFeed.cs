using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace AF.Mixer.Audio;

/// <summary>
/// Ton von Programmen: ein Programm samt Unterprozessen (Prozess-Loopback), alles außer AF.MIXER (derselbe Weg, mit
/// ausgeschlossenem eigenem Prozess) oder die gesamte Wiedergabe (Loopback des Standardgeräts).
/// <para>
/// Windows liefert den Ton eines Programms nach seiner Lautstärke im Windows-Mixer; der Strom gleicht sie aus, damit
/// die Aufnahme davon unabhängig ist. Stumm geschaltete Programme, Programme ohne Ton und geschützte Inhalte (die
/// Sitzung spielt hörbar, im Strom kommt nur Stille an) meldet er als Zustand.
/// </para>
/// </summary>
internal sealed class LoopbackFeed : IRecordingSourceFeed
{
    private const int BufferMilliseconds = 20;
    private const double MonitorSeconds = 0.1;
    private const float MaximumCompensation = 100f;

    private readonly WasapiRecorder _recorder;
    private readonly MMDevice? _device;
    private readonly AudioSessionMonitor _monitor;
    private readonly RecordingSourceKind _kind;
    private readonly int _processId;
    private readonly bool _compensatesVolume;
    private readonly Action _onStopped;
    private readonly Action<IReadOnlyDictionary<int, AudioSessionMonitor.ProcessAudio>> _listener;
    private readonly Process? _process;
    private float[] _scratch = new float[4_096];
    private volatile float _compensation = 1f;
    private float _capturedPeak;
    private double _silentSeconds;
    private double _protectedSeconds;
    private volatile RecordingSourceProblem _problem;
    private volatile bool _hasEnded;
    private string _problemDetail = string.Empty;
    private bool _isDisposed;

    private LoopbackFeed(WasapiRecorder recorder, MMDevice? device, AudioSessionMonitor monitor, RecordingSourceDefinition source, int processId,
        double sourceSampleRate, double engineSampleRate, Action onStopped)
    {
        _recorder = recorder;
        _device = device;
        _monitor = monitor;
        _kind = source.Kind;
        _processId = processId;
        _compensatesVolume = source.CompensatesApplicationVolume && source.Kind == RecordingSourceKind.Application;
        _onStopped = onStopped;
        SampleRate = sourceSampleRate;
        Buffer.ConfigureAdaptive(2, sourceSampleRate, engineSampleRate);
        _recorder.DataAvailable += OnDataAvailable;
        _recorder.RecordingStopped += OnRecordingStopped;
        _listener = OnSessions;
        _monitor.AddListener(_listener);
        if (source.Kind == RecordingSourceKind.Application)
        {
            try
            {
                _process = Process.GetProcessById(processId);
                _process.EnableRaisingEvents = true;
                _process.Exited += OnProcessExited;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // Schon beendet oder nicht zugänglich: Der Beobachter merkt das Ende an der fehlenden Sitzung.
                _process = null;
            }
        }
    }

    /// <inheritdoc />
    public LiveInputBuffer Buffer { get; } = new();

    /// <inheritdoc />
    public int ChannelCount => 2;

    /// <inheritdoc />
    public double SampleRate { get; }

    /// <inheritdoc />
    public string FormatText => string.Empty;

    /// <inheritdoc />
    public RecordingSourceProblem Problem => _problem;

    /// <inheritdoc />
    public string ProblemDetail => _problemDetail;

    /// <summary>
    /// Öffnet den Strom. Programme brauchen die Prozess-ID der Wurzel (<paramref name="processId"/>); die gesamte
    /// Wiedergabe nimmt das Standard-Wiedergabegerät.
    /// </summary>
    public static LoopbackFeed? TryOpen(RecordingSourceDefinition source, int processId, double engineSampleRate, AudioSessionMonitor monitor, Action onStopped,
        out RecordingSourceProblem problem, out string problemDetail)
    {
        problemDetail = string.Empty;
        try
        {
            LoopbackFeed? feed = source.Kind == RecordingSourceKind.SystemPlayback
                ? OpenSystemPlayback(source, engineSampleRate, monitor, onStopped)
                : OpenProcessLoopback(source, processId, engineSampleRate, monitor, onStopped);
            problem = feed is null ? RecordingSourceProblem.Failed : RecordingSourceProblem.None;
            return feed;
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or TimeoutException or ArgumentException
                                              or UnauthorizedAccessException or PlatformNotSupportedException or AggregateException)
        {
            problem = exception is PlatformNotSupportedException ? RecordingSourceProblem.Unsupported : RecordingSourceProblem.Failed;
            problemDetail = (exception as AggregateException)?.InnerException?.Message ?? exception.Message;
            return null;
        }
    }

    // Ein Programm (mit Unterprozessen) oder alles außer AF.MIXER. Die Aktivierung läuft asynchron und braucht einen
    // Thread ohne Oberfläche; versucht werden die Abtastrate der Engine, dann 48 und 44,1 kHz.
    private static LoopbackFeed? OpenProcessLoopback(RecordingSourceDefinition source, int processId, double engineSampleRate, AudioSessionMonitor monitor, Action onStopped)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348))
        {
            throw new PlatformNotSupportedException("Process loopback needs Windows 11.");
        }

        ProcessLoopbackMode mode = source.Kind == RecordingSourceKind.SystemExceptSelf ? ProcessLoopbackMode.ExcludeTargetProcessTree : ProcessLoopbackMode.IncludeTargetProcessTree;
        uint target = source.Kind == RecordingSourceKind.SystemExceptSelf ? (uint)Environment.ProcessId : (uint)processId;
        COMException? lastFormatError = null;
        foreach (int sampleRate in CandidateRates(engineSampleRate))
        {
            WasapiRecorderBuilder builder = new WasapiRecorderBuilder()
                .WithProcessLoopback(target, mode)
                .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 2))
                .WithBufferLength(BufferMilliseconds)
                .WithMmcssThreadPriority("Pro Audio");
            WasapiRecorder recorder = Task.Run(builder.BuildAsync).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            LoopbackFeed feed = new(recorder, null, monitor, source, processId, sampleRate, engineSampleRate, onStopped);
            try
            {
                recorder.StartRecording();
                feed.Buffer.LatencySeconds = recorder.LatencyMilliseconds / 1000.0;
                return feed;
            }
            catch (COMException exception)
            {
                // Format nicht angenommen: die nächste Abtastrate versuchen.
                feed.Dispose();
                lastFormatError = exception;
            }
        }

        throw (Exception?)lastFormatError ?? new InvalidOperationException("No sample rate accepted.");
    }

    // Gesamte Wiedergabe: Loopback des Standard-Wiedergabegeräts; Windows rechnet Kanäle und Rate um.
    private static LoopbackFeed? OpenSystemPlayback(RecordingSourceDefinition source, double engineSampleRate, AudioSessionMonitor monitor, Action onStopped)
    {
        using MMDeviceEnumerator enumerator = new();
        if (!enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out MMDevice? device))
        {
            return null;
        }

        int sampleRate = (int)Math.Round(engineSampleRate);
        WasapiRecorder recorder;
        try
        {
            recorder = new WasapiRecorderBuilder()
                .WithDevice(device)
                .WithLoopbackCapture()
                .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 2))
                .WithBufferLength(BufferMilliseconds)
                .WithMmcssThreadPriority("Pro Audio")
                .Build();
        }
        catch
        {
            device.Dispose();
            throw;
        }

        LoopbackFeed feed = new(recorder, device, monitor, source, 0, sampleRate, engineSampleRate, onStopped);
        try
        {
            recorder.StartRecording();
        }
        catch
        {
            feed.Dispose();
            throw;
        }

        feed.Buffer.LatencySeconds = recorder.LatencyMilliseconds / 1000.0;
        return feed;
    }

    private static IEnumerable<int> CandidateRates(double engineSampleRate)
    {
        int engineRate = (int)Math.Round(engineSampleRate);
        yield return engineRate;
        if (engineRate != 48_000)
        {
            yield return 48_000;
        }

        if (engineRate != 44_100)
        {
            yield return 44_100;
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
        _monitor.RemoveListener(_listener);
        _recorder.DataAvailable -= OnDataAvailable;
        _recorder.RecordingStopped -= OnRecordingStopped;
        if (_process is not null)
        {
            _process.Exited -= OnProcessExited;
            _process.Dispose();
        }

        try
        {
            _recorder.StopRecording();
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
            // Strom schon beendet.
        }

        _recorder.Dispose();
        _device?.Dispose();
    }

    // Aufnahme-Thread: Lautstärke des Programms ausgleichen, Pegel für die Erkennung geschützter Inhalte merken.
    private void OnDataAvailable(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
    {
        ReadOnlySpan<float> samples = MemoryMarshal.Cast<byte, float>(buffer);
        float peak = 0f;
        for (int index = 0; index < samples.Length; index++)
        {
            peak = Math.Max(peak, Math.Abs(samples[index]));
        }

        _capturedPeak = Math.Max(_capturedPeak, peak);
        float compensation = _compensation;
        if (Math.Abs(compensation - 1f) < 1e-4f)
        {
            Buffer.Write(samples, 2);
            return;
        }

        if (_scratch.Length < samples.Length)
        {
            _scratch = new float[samples.Length * 2];
        }

        Span<float> scaled = _scratch.AsSpan(0, samples.Length);
        for (int index = 0; index < samples.Length; index++)
        {
            scaled[index] = samples[index] * compensation;
        }

        Buffer.Write(scaled, 2);
    }

    // Thread des Beobachters, zehnmal je Sekunde.
    private void OnSessions(IReadOnlyDictionary<int, AudioSessionMonitor.ProcessAudio> sessions)
    {
        if (_isDisposed || _hasEnded)
        {
            return;
        }

        float sessionPeak = 0f;
        float volume = 0f;
        bool isMuted = false;
        bool hasSession = false;
        int ownProcess = Environment.ProcessId;
        if (_kind == RecordingSourceKind.Application)
        {
            if (sessions.TryGetValue(_processId, out AudioSessionMonitor.ProcessAudio audio))
            {
                sessionPeak = audio.Peak;
                volume = audio.Volume;
                isMuted = audio.IsMuted;
                hasSession = true;
            }
        }
        else
        {
            foreach ((int processId, AudioSessionMonitor.ProcessAudio audio) in sessions)
            {
                if (_kind == RecordingSourceKind.SystemExceptSelf && processId == ownProcess)
                {
                    continue;
                }

                sessionPeak = Math.Max(sessionPeak, audio.Peak);
                hasSession = true;
            }
        }

        if (_compensatesVolume && hasSession && !isMuted)
        {
            _compensation = volume > 0.001f ? Math.Min(1f / volume, MaximumCompensation) : 1f;
        }

        float captured = _capturedPeak;
        _capturedPeak = 0f;
        _silentSeconds = !hasSession || sessionPeak < 0.0005f ? _silentSeconds + MonitorSeconds : 0;
        _protectedSeconds = hasSession && sessionPeak > 0.005f && captured < 1e-5f ? _protectedSeconds + MonitorSeconds : 0;
        _problem = isMuted ? RecordingSourceProblem.MutedInMixer
            : _silentSeconds >= 1.0 ? RecordingSourceProblem.Silent
            : _protectedSeconds >= 2.0 ? RecordingSourceProblem.Protected
            : RecordingSourceProblem.None;
    }

    private void OnProcessExited(object? sender, EventArgs eventArguments)
    {
        _hasEnded = true;
        _problemDetail = "process ended";
        _problem = RecordingSourceProblem.Missing;
        _onStopped();
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs eventArguments)
    {
        if (_isDisposed || eventArguments.Exception is null)
        {
            return;
        }

        _hasEnded = true;
        _problemDetail = eventArguments.Exception.Message;
        _problem = RecordingSourceProblem.Failed;
        _onStopped();
    }
}
