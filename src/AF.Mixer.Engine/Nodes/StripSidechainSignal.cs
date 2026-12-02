using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Engine.Nodes;

/// <summary>Sidechain aus einem Kanalzug (vor oder nach dem Fader) für einen Kompressor in einem anderen Kanal.</summary>
internal sealed class StripSidechainSignal(ChannelStripNode sourceStrip, bool isPreFader) : ISidechainSignal
{
    /// <summary>Quelle.</summary>
    public ChannelStripNode SourceStrip { get; } = sourceStrip;

    /// <summary>Abgriff vor dem Fader.</summary>
    public bool IsPreFader { get; } = isPreFader;

    /// <inheritdoc />
    public bool TryGetBlock(long timelineSample, int frameCount, out ReadOnlySpan<float> leftChannel, out ReadOnlySpan<float> rightChannel)
    {
        long offset = timelineSample - SourceStrip.LastBlockStartSample;
        if (offset < 0 || offset + frameCount > SourceStrip.LastBlockFrameCount)
        {
            leftChannel = default;
            rightChannel = default;
            return false;
        }

        Buffers.AudioBuffer buffer = IsPreFader ? SourceStrip.PreFaderBuffer : SourceStrip.OutputBuffer;
        leftChannel = buffer.GetChannel(0).Slice((int)offset, frameCount);
        rightChannel = buffer.GetChannel(1).Slice((int)offset, frameCount);
        return true;
    }
}
