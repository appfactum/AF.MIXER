using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Audio;

namespace AF.Mixer.Engine.Nodes;

/// <summary>Live-Eingang (Mikrofon) als Stimme eines Vocoders: ein Mono-Block je Engine-Block.</summary>
internal sealed class LiveVoiceSignal : ISidechainSignal
{
    private readonly float[] _block;
    private readonly float[] _second;
    private readonly float _gain;
    private long _blockStartSample = long.MinValue;
    private int _blockFrameCount;

    /// <summary>Erzeugt das Signal für einen Eingang.</summary>
    public LiveVoiceSignal(LiveInputBuffer input, int channel, bool sumsToMono, double gainDecibels, int maximumBlockSize)
    {
        Input = input;
        Channel = Math.Max(0, channel);
        SumsToMono = sumsToMono;
        GainDecibels = gainDecibels;
        _gain = (float)Math.Pow(10.0, gainDecibels / 20.0);
        _block = new float[Math.Max(64, maximumBlockSize)];
        _second = sumsToMono ? new float[_block.Length] : [];
    }

    /// <summary>Eingang.</summary>
    public LiveInputBuffer Input { get; }

    /// <summary>Kanal.</summary>
    public int Channel { get; }

    /// <summary>Zwei Kanäle zusammenfassen.</summary>
    public bool SumsToMono { get; }

    /// <summary>Verstärkung in dB.</summary>
    public double GainDecibels { get; }

    /// <summary>Größter Block, den das Signal fasst.</summary>
    public int Capacity => _block.Length;

    /// <summary>Holt den Block des Eingangs ab (Audio-Thread, einmal je Block vor den Knoten).</summary>
    public void BeginBlock(long timelineSample, int frameCount)
    {
        int count = Math.Min(frameCount, _block.Length);
        Span<float> block = _block.AsSpan(0, count);
        block.Clear();
        Input.CopyChannel(Channel, block);
        if (SumsToMono)
        {
            Span<float> second = _second.AsSpan(0, count);
            second.Clear();
            Input.CopyChannel(Channel + 1, second);
            for (int frame = 0; frame < count; frame++)
            {
                block[frame] = 0.5f * (block[frame] + second[frame]);
            }
        }

        if (_gain != 1f)
        {
            foreach (ref float sample in block)
            {
                sample *= _gain;
            }
        }

        _blockStartSample = timelineSample;
        _blockFrameCount = count;
    }

    /// <inheritdoc />
    public bool TryGetBlock(long timelineSample, int frameCount, out ReadOnlySpan<float> leftChannel, out ReadOnlySpan<float> rightChannel)
    {
        long offset = timelineSample - _blockStartSample;
        if (offset < 0 || offset + frameCount > _blockFrameCount)
        {
            leftChannel = default;
            rightChannel = default;
            return false;
        }

        leftChannel = _block.AsSpan((int)offset, frameCount);
        rightChannel = leftChannel;
        return true;
    }
}
