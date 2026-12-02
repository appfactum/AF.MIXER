using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Automation;
using AF.Mixer.Engine.Buffers;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Engine.Graph;

namespace AF.Mixer.Engine.Nodes;

/// <summary>
/// Master-Summe: Gesamtlautstärke und Pegelanzeige. Bewusst ohne versteckten Limiter –
/// Übersteuerung wird angezeigt und vom Smart Doctor erklärt, nicht still kaschiert.
/// </summary>
public sealed class MasterOutputNode : AudioNode
{
    private readonly ParameterSmoother _masterGain = new(1.0);
    private double _volumeDecibels;
    private ParameterAutomation? _volumeAutomation;

    /// <summary>Erzeugt den Master.</summary>
    public MasterOutputNode()
        : base("Master")
    {
    }

    /// <summary>Pegelanzeige des Masters.</summary>
    public PeakMeter Meter { get; } = new();

    /// <summary>Lautheit nach EBU R128 / ITU-R BS.1770 (LUFS, True Peak, Korrelation, Breite) hinter den Master-Effekten.</summary>
    public LoudnessMeter Loudness { get; } = new();

    /// <summary>Signal hinter den Master-Effekten für Spektrum und Mix-Check.</summary>
    public SampleTap OutputTap { get; } = new(8_192);

    /// <summary>Dasselbe Signal mit getrennten Kanälen (Stereobild, Korrelation, Oszilloskop der Ausgangs-Analyse).</summary>
    public StereoSampleTap StereoTap { get; } = new(8_192);

    /// <summary>Master-Effekte nach dem Master-Fader (z. B. Limiter).</summary>
    public EffectChainRuntime? Inserts { get; set; }

    /// <summary>Master-Lautstärke in dB.</summary>
    public double VolumeDecibels
    {
        get => Volatile.Read(ref _volumeDecibels);
        set
        {
            Volatile.Write(ref _volumeDecibels, Math.Clamp(value, -120.0, 12.0));
            _masterGain.TargetValue = AudioMath.DecibelsToGain(value);
        }
    }

    /// <summary>Automation der Master-Lautstärke (z. B. Fade-out); null = keine.</summary>
    public ParameterAutomation? VolumeAutomation
    {
        get => Volatile.Read(ref _volumeAutomation);
        set => Volatile.Write(ref _volumeAutomation, value);
    }

    /// <summary>Verzögerung der Master-Effekte in Samples.</summary>
    public int LatencySamples => Inserts?.LatencySamples ?? 0;

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _masterGain.Prepare(sampleRate, 20.0);
        _masterGain.SnapToTarget();
        Inserts?.Prepare(sampleRate, maximumBlockSize);
        Loudness.Prepare(sampleRate);
    }

    /// <inheritdoc />
    public override void Process(in ProcessContext context)
    {
        int frameCount = context.FrameCount;
        ReadOnlySpan<float> inputLeft = InputBuffer.GetChannel(0, frameCount);
        ReadOnlySpan<float> inputRight = InputBuffer.GetChannel(1, frameCount);
        Span<float> outputLeft = OutputBuffer.GetChannel(0, frameCount);
        Span<float> outputRight = OutputBuffer.GetChannel(1, frameCount);

        ParameterAutomation? automation = VolumeAutomation;
        if (automation is null)
        {
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                float gainValue = (float)_masterGain.NextValue();
                outputLeft[frameIndex] = inputLeft[frameIndex] * gainValue;
                outputRight[frameIndex] = inputRight[frameIndex] * gainValue;
            }
        }
        else
        {
            double manualVolume = VolumeDecibels;
            double currentGain = _masterGain.CurrentValue;
            for (int chunkStart = 0; chunkStart < frameCount; chunkStart += ChannelStripNode.AutomationChunkFrames)
            {
                int chunkLength = Math.Min(ChannelStripNode.AutomationChunkFrames, frameCount - chunkStart);
                long chunkEndSample = context.TimelineStartSample + chunkStart + chunkLength;
                double volume = automation.Resolve(manualVolume, context.SampleToBeat(chunkEndSample), chunkEndSample / context.SampleRate);
                double targetGain = volume <= ChannelStripNode.AutomationMinimumDecibels + 1e-9 ? 0.0 : AudioMath.DecibelsToGain(volume);
                double step = (targetGain - currentGain) / chunkLength;
                for (int frameIndex = chunkStart; frameIndex < chunkStart + chunkLength; frameIndex++)
                {
                    currentGain += step;
                    outputLeft[frameIndex] = inputLeft[frameIndex] * (float)currentGain;
                    outputRight[frameIndex] = inputRight[frameIndex] * (float)currentGain;
                }
            }

            _masterGain.SetCurrentValue(currentGain);
        }

        Inserts?.Process(outputLeft, outputRight, context.EffectTiming());

        Loudness.Process(outputLeft, outputRight);
        OutputTap.Write(outputLeft, outputRight);
        StereoTap.Write(outputLeft, outputRight);
        Meter.Update(VectorMath.PeakAbsolute(outputLeft), VectorMath.PeakAbsolute(outputRight), frameCount, context.SampleRate);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Inserts?.Dispose();
        }

        base.Dispose(disposing);
    }
}
