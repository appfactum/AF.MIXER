using AF.Mixer.Engine.Buffers;
using AF.Mixer.Engine.Graph;

namespace AF.Mixer.Engine.Nodes;

/// <summary>Verzögert ein Signal um einige Samples, damit alle Wege gleichzeitig am Ziel ankommen (Latenzausgleich).</summary>
public sealed class LatencyDelayNode : AudioNode
{
    /// <summary>Höchste ausgleichbare Verzögerung in Sekunden.</summary>
    public const double MaximumDelaySeconds = 0.25;

    private readonly StereoDelayLine _delayLine = new();
    private int _delaySamples;

    /// <summary>Erzeugt den Knoten.</summary>
    public LatencyDelayNode(string name)
        : base(name)
    {
    }

    /// <summary>Verzögerung in Samples (beliebiger Thread).</summary>
    public int DelaySamples
    {
        get => Volatile.Read(ref _delaySamples);
        set => Volatile.Write(ref _delaySamples, Math.Max(0, value));
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _delayLine.Prepare((int)Math.Ceiling(sampleRate * MaximumDelaySeconds));
    }

    /// <inheritdoc />
    public override void Process(in ProcessContext context)
    {
        int frameCount = context.FrameCount;
        OutputBuffer.CopyFrom(InputBuffer, frameCount);
        _delayLine.Process(OutputBuffer.GetChannel(0, frameCount), OutputBuffer.GetChannel(1, frameCount), DelaySamples);
    }
}
