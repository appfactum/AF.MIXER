using static AF.Mixer.Audio.Mac.CoreAudio;

namespace AF.Mixer.Audio.Mac;

/// <summary>Füllt einen Block verschachtelter Samples.</summary>
internal delegate void RenderSamples(Span<float> samples);

/// <summary>Nimmt einen Block verschachtelter Samples entgegen.</summary>
internal delegate void CaptureSamples(ReadOnlySpan<float> samples);

/// <summary>
/// Läuft im Takt eines Geräts mit: Ausgabe, Eingabe oder beides zugleich. Core Audio ruft in einem Thread mit
/// Echtzeit-Vorrang; hier wird deshalb weder gewartet noch Speicher angefordert.
/// </summary>
internal sealed unsafe class CoreAudioStream : IDisposable
{
    private readonly uint _device;
    private readonly int _outputChannelCount;
    private readonly int _inputChannelCount;
    private readonly RenderSamples? _render;
    private readonly CaptureSamples? _capture;
    private readonly float[] _outputBlock;
    private readonly float[] _inputBlock;
    private GCHandle _self;
    private nint _identifier;

    /// <summary>Meldet sich beim Gerät an; es läuft noch nicht.</summary>
    /// <param name="device">Gerät.</param>
    /// <param name="maximumFrames">Größter erwarteter Takt.</param>
    /// <param name="outputChannelCount">Ausgangskanäle, 0 ohne Ausgabe.</param>
    /// <param name="render">Liefert die Ausgabe.</param>
    /// <param name="inputChannelCount">Eingangskanäle, 0 ohne Eingabe.</param>
    /// <param name="capture">Nimmt die Eingabe entgegen; gerufen wird es vor <paramref name="render"/>.</param>
    /// <exception cref="InvalidOperationException">Core Audio lehnt ab.</exception>
    public CoreAudioStream(uint device, int maximumFrames, int outputChannelCount, RenderSamples? render, int inputChannelCount, CaptureSamples? capture)
    {
        _device = device;
        _render = render;
        _capture = capture;
        _outputChannelCount = outputChannelCount;
        _inputChannelCount = inputChannelCount;
        int capacity = Math.Max(8_192, maximumFrames);
        _outputBlock = render is null ? [] : new float[capacity * outputChannelCount];
        _inputBlock = capture is null ? [] : new float[capacity * inputChannelCount];
        _self = GCHandle.Alloc(this);
        nint identifier = 0;
        int status = AudioDeviceCreateIOProcID(device, &onBlock, GCHandle.ToIntPtr(_self), &identifier);
        if (status != 0)
        {
            _self.Free();
            Check(status, "Audio device");
        }

        _identifier = identifier;
        if (capture is null)
        {
            // Ohne Aufnahme bleiben die Eingänge des Geräts aus: Sonst fragt macOS unnötig nach dem Mikrofon.
            switchStreamsOff(Input);
        }

        if (render is null)
        {
            switchStreamsOff(Output);
        }
    }

    /// <summary>Startet den Takt.</summary>
    /// <exception cref="InvalidOperationException">Das Gerät startet nicht.</exception>
    public void Start() => Check(AudioDeviceStart(_device, _identifier), "Audio device");

    /// <inheritdoc />
    public void Dispose()
    {
        if (_identifier == 0)
        {
            return;
        }

        // Nach dem Anhalten ruft Core Audio nicht mehr.
        _ = AudioDeviceStop(_device, _identifier);
        _ = AudioDeviceDestroyIOProcID(_device, _identifier);
        _identifier = 0;
        _self.Free();
    }

    [UnmanagedCallersOnly]
    private static int onBlock(uint device, void* now, AudioBufferList* input, void* inputTime, AudioBufferList* output, void* outputTime, nint context)
    {
        if (GCHandle.FromIntPtr(context).Target is CoreAudioStream stream)
        {
            if (stream._capture is not null && input != null && input->Count > 0)
            {
                stream.receive(input);
            }

            if (stream._render is not null && output != null && output->Count > 0)
            {
                stream.deliver(output);
            }
        }

        return 0;
    }

    /// <summary>Sammelt die Kanäle aller Puffer zu verschachtelten Samples; fehlende bleiben still.</summary>
    internal static int Interleave(AudioBufferList* list, Span<float> target, int channelCount)
    {
        ref AudioBuffer first = ref AudioBufferList.At(list, 0);
        int frameCount = Math.Min((int)(first.ByteCount / (sizeof(float) * Math.Max(1, first.ChannelCount))), target.Length / channelCount);
        Span<float> samples = target[..(frameCount * channelCount)];
        samples.Clear();
        int firstChannel = 0;
        for (int bufferIndex = 0; bufferIndex < list->Count && firstChannel < channelCount; bufferIndex++)
        {
            ref AudioBuffer buffer = ref AudioBufferList.At(list, bufferIndex);
            int bufferChannels = (int)buffer.ChannelCount;
            float* source = (float*)buffer.Data;
            if (source != null)
            {
                int copied = Math.Min(bufferChannels, channelCount - firstChannel);
                for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
                {
                    for (int channelIndex = 0; channelIndex < copied; channelIndex++)
                    {
                        samples[(frameIndex * channelCount) + firstChannel + channelIndex] = source[(frameIndex * bufferChannels) + channelIndex];
                    }
                }
            }

            firstChannel += bufferChannels;
        }

        return frameCount;
    }

    /// <summary>Verteilt verschachtelte Samples auf die Puffer; überzählige Kanäle bleiben still, Mono bekommt die Mitte.</summary>
    internal static void Scatter(ReadOnlySpan<float> samples, int channelCount, AudioBufferList* list)
    {
        int deviceChannels = 0;
        for (int bufferIndex = 0; bufferIndex < list->Count; bufferIndex++)
        {
            deviceChannels += (int)AudioBufferList.At(list, bufferIndex).ChannelCount;
        }

        int frameCount = samples.Length / channelCount;
        int firstChannel = 0;
        for (int bufferIndex = 0; bufferIndex < list->Count; bufferIndex++)
        {
            ref AudioBuffer buffer = ref AudioBufferList.At(list, bufferIndex);
            int bufferChannels = (int)buffer.ChannelCount;
            float* target = (float*)buffer.Data;
            for (int frameIndex = 0; target != null && frameIndex < frameCount; frameIndex++)
            {
                ReadOnlySpan<float> frame = samples.Slice(frameIndex * channelCount, channelCount);
                for (int channelIndex = 0; channelIndex < bufferChannels; channelIndex++)
                {
                    int source = firstChannel + channelIndex;
                    target[(frameIndex * bufferChannels) + channelIndex] = deviceChannels == 1 && channelCount > 1 ? (frame[0] + frame[1]) * 0.5f
                        : source < channelCount ? frame[source] : 0f;
                }
            }

            firstChannel += bufferChannels;
        }
    }

    private void receive(AudioBufferList* input)
    {
        ref AudioBuffer first = ref AudioBufferList.At(input, 0);
        if (input->Count == 1 && first.ChannelCount == _inputChannelCount && first.Data != null)
        {
            _capture!(new ReadOnlySpan<float>(first.Data, (int)(first.ByteCount / sizeof(float))));
            return;
        }

        int frameCount = Interleave(input, _inputBlock, _inputChannelCount);
        _capture!(_inputBlock.AsSpan(0, frameCount * _inputChannelCount));
    }

    private void deliver(AudioBufferList* output)
    {
        ref AudioBuffer first = ref AudioBufferList.At(output, 0);
        if (first.Data == null || first.ChannelCount == 0)
        {
            return;
        }

        if (output->Count == 1 && first.ChannelCount == _outputChannelCount)
        {
            _render!(new Span<float>(first.Data, (int)(first.ByteCount / sizeof(float))));
            return;
        }

        int frameCount = Math.Min((int)(first.ByteCount / (sizeof(float) * first.ChannelCount)), _outputBlock.Length / _outputChannelCount);
        Span<float> samples = _outputBlock.AsSpan(0, frameCount * _outputChannelCount);
        _render!(samples);
        Scatter(samples, _outputChannelCount, output);
    }

    private void switchStreamsOff(uint scope)
    {
        int streamCount = ReadList<uint>(_device, "stm#", scope).Length;
        if (streamCount is 0 or > 64)
        {
            return;
        }

        // Aufbau: Funktion, Anzahl, dann je Strom eine 0 für „aus“.
        byte* usage = stackalloc byte[sizeof(nint) + sizeof(uint) + (64 * sizeof(uint))];
        *(nint*)usage = _identifier;
        uint* counts = (uint*)(usage + sizeof(nint));
        counts[0] = (uint)streamCount;
        for (int index = 1; index <= streamCount; index++)
        {
            counts[index] = 0;
        }

        PropertyAddress address = new() { Selector = Code("suse"), Scope = scope };
        _ = AudioObjectSetPropertyData(_device, &address, 0, null, (uint)(sizeof(nint) + ((streamCount + 1) * sizeof(uint))), usage);
    }
}
