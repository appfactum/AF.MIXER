using AF.Mixer.Engine.Audio;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Ein weiteres Aufnahmegerät – oder die gesamte Wiedergabe über die Mithörquelle des Standardgeräts. Der Server liefert
/// die Abtastrate der Engine, der Puffer gleicht die eigene Uhr des Geräts aus.
/// </summary>
internal sealed class PulseDeviceFeed : IRecordingSourceFeed
{
    private const double BufferSeconds = 0.01;

    private readonly PulseStream _stream;
    private volatile RecordingSourceProblem _problem;

    /// <summary>Öffnet die Quelle.</summary>
    /// <param name="connection">Verbindung.</param>
    /// <param name="device">Gerät.</param>
    /// <param name="engineSampleRate">Abtastrate der Engine.</param>
    /// <param name="onStopped">Meldet ein späteres Ende.</param>
    /// <exception cref="InvalidOperationException">Der Server lehnt ab.</exception>
    public PulseDeviceFeed(PulseConnection connection, PulseDevice device, double engineSampleRate, Action onStopped)
    {
        ChannelCount = device.IsMonitor ? 2 : Math.Clamp(device.ChannelCount, 1, 8);
        SampleRate = device.SampleRate;
        Buffer.ConfigureAdaptive(ChannelCount, engineSampleRate, engineSampleRate);
        int channelCount = ChannelCount;
        _stream = PulseStream.OpenCapture(connection, device.Name, channelCount, (int)engineSampleRate, (int)(engineSampleRate * BufferSeconds), samples => Buffer.Write(samples, channelCount));
        Buffer.LatencySeconds = _stream.BufferFrames / engineSampleRate;
        _stream.Failed += (_, _) =>
        {
            _problem = RecordingSourceProblem.Missing;
            onStopped();
        };
    }

    /// <inheritdoc />
    public LiveInputBuffer Buffer { get; } = new();

    /// <inheritdoc />
    public int ChannelCount { get; }

    /// <inheritdoc />
    public double SampleRate { get; }

    /// <inheritdoc />
    public string FormatText => string.Empty;

    /// <inheritdoc />
    public RecordingSourceProblem Problem => _problem;

    /// <inheritdoc />
    public string ProblemDetail => string.Empty;

    /// <inheritdoc />
    public void Dispose() => _stream.Dispose();
}
