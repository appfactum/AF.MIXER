using AF.Mixer.Engine.Audio;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Audio.Mac;

/// <summary>Ein weiteres Aufnahmegerät; der Puffer gleicht dessen eigene Uhr und Abtastrate aus.</summary>
internal sealed class DeviceFeed : IRecordingSourceFeed
{
    private const int BufferFrames = 512;

    private readonly CoreAudioStream _stream;
    private readonly PropertyWatch _watch;
    private volatile RecordingSourceProblem _problem;

    /// <summary>Öffnet das Gerät.</summary>
    /// <param name="device">Gerät.</param>
    /// <param name="engineSampleRate">Abtastrate der Engine.</param>
    /// <param name="onStopped">Meldet ein späteres Ende.</param>
    /// <exception cref="InvalidOperationException">Core Audio lehnt ab.</exception>
    public DeviceFeed(CoreAudioDevice device, double engineSampleRate, Action onStopped)
    {
        ChannelCount = Math.Clamp(device.InputChannelCount, 1, 8);
        SampleRate = device.SampleRate;
        int channelCount = ChannelCount;
        int bufferFrames = device.SetBufferFrames(BufferFrames);
        Buffer.ConfigureAdaptive(channelCount, SampleRate, engineSampleRate);
        Buffer.LatencySeconds = (bufferFrames + device.LatencyFrames(CoreAudio.Input)) / SampleRate;
        _stream = new CoreAudioStream(device.Number, bufferFrames, 0, null, channelCount, samples => Buffer.Write(samples, channelCount));
        try
        {
            _stream.Start();
        }
        catch
        {
            _stream.Dispose();
            throw;
        }

        _watch = new PropertyWatch(device.Number, () =>
        {
            if (!device.IsAlive)
            {
                _problem = RecordingSourceProblem.Missing;
                onStopped();
            }
        }, "livn");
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
    public void Dispose()
    {
        _watch.Dispose();
        _stream.Dispose();
    }
}
