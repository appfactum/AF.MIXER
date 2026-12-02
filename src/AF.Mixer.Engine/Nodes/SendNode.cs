using AF.Mixer.Dsp;
using AF.Mixer.Engine.Automation;
using AF.Mixer.Engine.Buffers;
using AF.Mixer.Engine.Graph;

namespace AF.Mixer.Engine.Nodes;

/// <summary>
/// Send: führt einen Anteil des Kanalsignals (nach dem Fader) zu einem Return-Bus. Mit Automation des Pegels und
/// Verzögerung für den Latenzausgleich.
/// </summary>
public sealed class SendNode : AudioNode
{
    private readonly ParameterSmoother _levelSmoother = new(0.0);
    private readonly StereoDelayLine _delayLine = new();
    private double _level;
    private int _delaySamples;
    private ParameterAutomation? _levelAutomation;

    /// <summary>Erzeugt den Send.</summary>
    public SendNode(string name)
        : base(name)
    {
    }

    /// <summary>Pegel 0 bis 1 (beliebiger Thread).</summary>
    public double Level
    {
        get => Volatile.Read(ref _level);
        set
        {
            double clampedLevel = Math.Clamp(value, 0.0, 1.0);
            Volatile.Write(ref _level, clampedLevel);
            _levelSmoother.TargetValue = clampedLevel * clampedLevel;
        }
    }

    /// <summary>Automation des Pegels (null = keine).</summary>
    public ParameterAutomation? LevelAutomation
    {
        get => Volatile.Read(ref _levelAutomation);
        set => Volatile.Write(ref _levelAutomation, value);
    }

    /// <summary>Verzögerung für den Latenzausgleich in Samples.</summary>
    public int DelaySamples
    {
        get => Volatile.Read(ref _delaySamples);
        set => Volatile.Write(ref _delaySamples, Math.Max(0, value));
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _levelSmoother.Prepare(sampleRate, 20.0);
        _levelSmoother.SnapToTarget();
        _delayLine.Prepare((int)Math.Ceiling(sampleRate * LatencyDelayNode.MaximumDelaySeconds));
    }

    /// <inheritdoc />
    public override void Process(in ProcessContext context)
    {
        int frameCount = context.FrameCount;
        ReadOnlySpan<float> inputLeft = InputBuffer.GetChannel(0, frameCount);
        ReadOnlySpan<float> inputRight = InputBuffer.GetChannel(1, frameCount);
        Span<float> outputLeft = OutputBuffer.GetChannel(0, frameCount);
        Span<float> outputRight = OutputBuffer.GetChannel(1, frameCount);
        ParameterAutomation? automation = LevelAutomation;
        if (automation is null)
        {
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                float gain = (float)_levelSmoother.NextValue();
                outputLeft[frameIndex] = inputLeft[frameIndex] * gain;
                outputRight[frameIndex] = inputRight[frameIndex] * gain;
            }
        }
        else
        {
            double manualLevel = Level;
            double currentGain = _levelSmoother.CurrentValue;
            for (int chunkStart = 0; chunkStart < frameCount; chunkStart += ChannelStripNode.AutomationChunkFrames)
            {
                int chunkLength = Math.Min(ChannelStripNode.AutomationChunkFrames, frameCount - chunkStart);
                long chunkEndSample = context.TimelineStartSample + chunkStart + chunkLength;
                double level = automation.Resolve(manualLevel, context.SampleToBeat(chunkEndSample), chunkEndSample / context.SampleRate);
                double step = ((level * level) - currentGain) / chunkLength;
                for (int frameIndex = chunkStart; frameIndex < chunkStart + chunkLength; frameIndex++)
                {
                    currentGain += step;
                    outputLeft[frameIndex] = inputLeft[frameIndex] * (float)currentGain;
                    outputRight[frameIndex] = inputRight[frameIndex] * (float)currentGain;
                }
            }

            _levelSmoother.SetCurrentValue(currentGain);
        }

        int delaySamples = DelaySamples;
        if (delaySamples > 0)
        {
            _delayLine.Process(outputLeft, outputRight, delaySamples);
        }
    }
}
