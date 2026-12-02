using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace AF.Mixer.Audio;

/// <summary>
/// Ein weiteres Aufnahmegerät über WASAPI (geteilt): Windows liefert 32-Bit-Float in der Abtastrate der Engine, der
/// Puffer gleicht die eigene Uhr des Geräts aus. Wird das Gerät abgezogen, meldet der Strom „fehlt“.
/// </summary>
internal sealed class WasapiDeviceFeed : IRecordingSourceFeed
{
    private const int BufferMilliseconds = 20;
    private const int MaximumChannels = 8;

    // HRESULT-Werte von Windows (Core Audio und allgemein).
    private const int AccessDenied = unchecked((int)0x80070005);
    private const int NotFound = unchecked((int)0x80070490);
    private const int DeviceInvalidated = unchecked((int)0x88890004);
    private const int DeviceInUse = unchecked((int)0x8889000A);

    private readonly MMDevice _device;
    private readonly WasapiRecorder _recorder;
    private readonly int _channelCount;
    private readonly Action _onStopped;
    private volatile RecordingSourceProblem _problem;
    private string _problemDetail = string.Empty;
    private bool _isDisposed;

    private WasapiDeviceFeed(MMDevice device, WasapiRecorder recorder, int channelCount, double nativeSampleRate, double engineSampleRate, Action onStopped)
    {
        _device = device;
        _recorder = recorder;
        _channelCount = channelCount;
        _onStopped = onStopped;
        SampleRate = nativeSampleRate;
        Buffer.ConfigureAdaptive(channelCount, engineSampleRate, engineSampleRate);
        _recorder.DataAvailable += OnDataAvailable;
        _recorder.RecordingStopped += OnRecordingStopped;
    }

    /// <inheritdoc />
    public LiveInputBuffer Buffer { get; } = new();

    /// <inheritdoc />
    public int ChannelCount => _channelCount;

    /// <inheritdoc />
    public double SampleRate { get; }

    /// <inheritdoc />
    public string FormatText => string.Empty;

    /// <inheritdoc />
    public RecordingSourceProblem Problem => _problem;

    /// <inheritdoc />
    public string ProblemDetail => _problemDetail;

    /// <summary>
    /// Öffnet ein Aufnahmegerät; null mit <paramref name="problem"/>, wenn es fehlt, deaktiviert, gesperrt oder belegt
    /// ist. <paramref name="onStopped"/> meldet ein späteres Ende (Gerät abgezogen).
    /// </summary>
    public static WasapiDeviceFeed? TryOpen(RecordingSourceDefinition source, double engineSampleRate, bool isAccessBlocked, Action onStopped,
        out RecordingSourceProblem problem, out string problemDetail)
    {
        problemDetail = string.Empty;
        MMDevice? device = null;
        try
        {
            using (MMDeviceEnumerator enumerator = new())
            {
                device = enumerator.GetDevice(source.Identifier);
            }

            DeviceState state = device.State;
            if (state != DeviceState.Active)
            {
                problem = state == DeviceState.Disabled ? RecordingSourceProblem.Disabled : RecordingSourceProblem.Missing;
                return null;
            }

            if (isAccessBlocked)
            {
                problem = RecordingSourceProblem.AccessBlocked;
                return null;
            }

            WaveFormat mixFormat;
            using (AudioClient client = device.CreateAudioClient())
            {
                mixFormat = client.MixFormat;
            }

            int channelCount = Math.Clamp(mixFormat.Channels, 1, MaximumChannels);
            bool wantsRaw = source.UsesRawSignal && RecordingSourceService.SupportsRawSignal(device);
            WasapiDeviceFeed feed = Start(device, engineSampleRate, channelCount, wantsRaw, mixFormat.SampleRate, onStopped);
            feed.Buffer.LatencySeconds = feed._recorder.LatencyMilliseconds / 1000.0;
            device = null;
            problem = RecordingSourceProblem.None;
            return feed;
        }
        catch (COMException exception)
        {
            problem = exception.HResult switch
            {
                AccessDenied => RecordingSourceProblem.AccessBlocked,
                NotFound or DeviceInvalidated => RecordingSourceProblem.Missing,
                DeviceInUse => RecordingSourceProblem.InUse,
                _ => RecordingSourceProblem.Failed,
            };
            problemDetail = exception.Message;
            return null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or UnauthorizedAccessException)
        {
            problem = exception is UnauthorizedAccessException ? RecordingSourceProblem.AccessBlocked : RecordingSourceProblem.Failed;
            problemDetail = exception.Message;
            return null;
        }
        finally
        {
            device?.Dispose();
        }
    }

    // Startet die Aufnahme; scheitert das Rohsignal (vom Treiber nicht unterstützt), geht es ohne weiter.
    private static WasapiDeviceFeed Start(MMDevice device, double engineSampleRate, int channelCount, bool wantsRaw, double nativeSampleRate, Action onStopped)
    {
        try
        {
            return StartOnce(device, engineSampleRate, channelCount, wantsRaw, nativeSampleRate, onStopped);
        }
        catch (InvalidOperationException) when (wantsRaw)
        {
            return StartOnce(device, engineSampleRate, channelCount, wantsRaw: false, nativeSampleRate, onStopped);
        }
    }

    private static WasapiDeviceFeed StartOnce(MMDevice device, double engineSampleRate, int channelCount, bool wantsRaw, double nativeSampleRate, Action onStopped)
    {
        WasapiRecorder recorder = Build(device, engineSampleRate, channelCount, wantsRaw);
        WasapiDeviceFeed feed = new(device, recorder, channelCount, nativeSampleRate, engineSampleRate, onStopped);
        try
        {
            recorder.StartRecording();
            return feed;
        }
        catch
        {
            feed.Detach();
            recorder.Dispose();
            throw;
        }
    }

    private static WasapiRecorder Build(MMDevice device, double engineSampleRate, int channelCount, bool wantsRaw)
    {
        WasapiRecorderBuilder builder = new WasapiRecorderBuilder()
            .WithDevice(device)
            .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat((int)Math.Round(engineSampleRate), channelCount))
            .WithBufferLength(BufferMilliseconds)
            .WithMmcssThreadPriority("Pro Audio");
        if (wantsRaw)
        {
            builder = builder.WithRawMode();
        }

        return builder.Build();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        Detach();
        try
        {
            _recorder.StopRecording();
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
            // Gerät schon weg.
        }

        _recorder.Dispose();
        _device.Dispose();
    }

    private void Detach()
    {
        _recorder.DataAvailable -= OnDataAvailable;
        _recorder.RecordingStopped -= OnRecordingStopped;
    }

    private void OnDataAvailable(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
        => Buffer.Write(MemoryMarshal.Cast<byte, float>(buffer), _channelCount);

    private void OnRecordingStopped(object? sender, StoppedEventArgs eventArguments)
    {
        if (_isDisposed || eventArguments.Exception is null)
        {
            return;
        }

        _problemDetail = eventArguments.Exception.Message;
        _problem = eventArguments.Exception is COMException { HResult: DeviceInvalidated or NotFound } ? RecordingSourceProblem.Missing : RecordingSourceProblem.Failed;
        _onStopped();
    }
}
