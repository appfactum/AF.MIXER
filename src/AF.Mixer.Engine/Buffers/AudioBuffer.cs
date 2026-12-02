namespace AF.Mixer.Engine.Buffers;

/// <summary>
/// Mehrkanaliger Audiopuffer in nicht verwaltetem, auf 64 Byte ausgerichtetem Speicher.
/// Der Garbage Collector sieht diesen Speicher nicht; im Echtzeit-Thread entstehen keine Allokationen.
/// </summary>
public sealed unsafe class AudioBuffer : IDisposable
{
    private const nuint MemoryAlignmentBytes = 64;

    private readonly float*[] _channelPointers;
    private bool _isDisposed;

    /// <summary>Legt einen Puffer an.</summary>
    /// <param name="channelCount">Anzahl der Kanäle (2 = Stereo).</param>
    /// <param name="frameCapacity">Maximale Anzahl Frames pro Block.</param>
    public AudioBuffer(int channelCount, int frameCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(channelCount, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(frameCapacity, 1);

        ChannelCount = channelCount;
        FrameCapacity = frameCapacity;
        _channelPointers = new float*[channelCount];
        nuint byteCountPerChannel = (nuint)(frameCapacity * sizeof(float));
        for (int channelIndex = 0; channelIndex < channelCount; channelIndex++)
        {
            _channelPointers[channelIndex] = (float*)NativeMemory.AlignedAlloc(byteCountPerChannel, MemoryAlignmentBytes);
            NativeMemory.Clear(_channelPointers[channelIndex], byteCountPerChannel);
        }
    }

    /// <summary>Destruktor als Sicherheitsnetz, falls <see cref="Dispose"/> vergessen wurde.</summary>
    ~AudioBuffer() => ReleaseMemory();

    /// <summary>Anzahl der Kanäle.</summary>
    public int ChannelCount { get; }

    /// <summary>Maximale Anzahl Frames.</summary>
    public int FrameCapacity { get; }

    /// <summary>Zugriff auf einen Kanal über die volle Kapazität.</summary>
    public Span<float> GetChannel(int channelIndex)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        return new Span<float>(_channelPointers[channelIndex], FrameCapacity);
    }

    /// <summary>Zugriff auf die ersten <paramref name="frameCount"/> Frames eines Kanals.</summary>
    public Span<float> GetChannel(int channelIndex, int frameCount) => GetChannel(channelIndex)[..frameCount];

    /// <summary>Setzt die ersten <paramref name="frameCount"/> Frames aller Kanäle auf 0.</summary>
    public void Clear(int frameCount)
    {
        for (int channelIndex = 0; channelIndex < ChannelCount; channelIndex++)
        {
            GetChannel(channelIndex, frameCount).Clear();
        }
    }

    /// <summary>Addiert einen anderen Puffer (gleiche Kanalzahl) hinzu.</summary>
    public void AddFrom(AudioBuffer sourceBuffer, int frameCount)
    {
        int sharedChannelCount = Math.Min(ChannelCount, sourceBuffer.ChannelCount);
        for (int channelIndex = 0; channelIndex < sharedChannelCount; channelIndex++)
        {
            Span<float> destinationSamples = GetChannel(channelIndex, frameCount);
            ReadOnlySpan<float> sourceSamples = sourceBuffer.GetChannel(channelIndex, frameCount);
            VectorMath.AddInPlace(destinationSamples, sourceSamples);
        }
    }

    /// <summary>Kopiert einen anderen Puffer.</summary>
    public void CopyFrom(AudioBuffer sourceBuffer, int frameCount)
    {
        int sharedChannelCount = Math.Min(ChannelCount, sourceBuffer.ChannelCount);
        for (int channelIndex = 0; channelIndex < sharedChannelCount; channelIndex++)
        {
            sourceBuffer.GetChannel(channelIndex, frameCount).CopyTo(GetChannel(channelIndex, frameCount));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        ReleaseMemory();
        GC.SuppressFinalize(this);
    }

    private void ReleaseMemory()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        for (int channelIndex = 0; channelIndex < _channelPointers.Length; channelIndex++)
        {
            NativeMemory.AlignedFree(_channelPointers[channelIndex]);
            _channelPointers[channelIndex] = null;
        }
    }
}
