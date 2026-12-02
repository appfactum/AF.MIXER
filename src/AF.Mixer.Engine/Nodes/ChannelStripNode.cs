using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Automation;
using AF.Mixer.Engine.Buffers;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Engine.Graph;

namespace AF.Mixer.Engine.Nodes;

/// <summary>
/// Kanalzug: Insert-Effekte, Lautstärke (geglättet), Panorama mit gleichbleibender Leistung, Stummschaltung,
/// Pegelanzeige. Automation und Modulatoren werden in Abschnitten von <see cref="AutomationChunkFrames"/> Samples
/// berechnet und dazwischen linear übergeblendet – sample-genau ohne Treppenstufen.
/// </summary>
public sealed class ChannelStripNode : AudioNode
{
    /// <summary>Länge eines Automationsabschnitts in Samples.</summary>
    public const int AutomationChunkFrames = 32;

    /// <summary>Wertebereich der Lautstärke-Automation in dB.</summary>
    public const double AutomationMinimumDecibels = -60.0;

    private readonly ParameterSmoother _leftGain = new(1.0);
    private readonly ParameterSmoother _rightGain = new(1.0);
    private AudioBuffer? _preFaderBuffer;
    private double _volumeDecibels;
    private double _pan;
    private volatile bool _isMuted;
    private volatile bool _isSoloSuppressed;
    private volatile bool _isVcaMuted;
    private double _vcaOffsetDecibels;
    private volatile bool _isPreFaderTapNeeded;
    private ParameterAutomation? _volumeAutomation;
    private ParameterAutomation? _panAutomation;
    private EffectParameterAutomation[] _effectAutomations = [];
    private long _lastBlockStartSample = long.MinValue;
    private int _lastBlockFrameCount;

    /// <summary>Erzeugt einen Kanalzug.</summary>
    public ChannelStripNode(string name)
        : base(name)
    {
        UpdateTargetGains();
    }

    /// <summary>Pegelanzeige nach dem Fader.</summary>
    public PeakMeter Meter { get; } = new();

    /// <summary>Zuletzt gespielte Samples nach dem Fader (Mono) – für Mix-Analyse und Smart Doctor.</summary>
    public Dsp.Analysis.SampleTap OutputTap { get; } = new(4_096);

    /// <summary>Insert-Effekte vor dem Fader (null = keine).</summary>
    public EffectChainRuntime? Inserts { get; init; }

    /// <summary>Lautstärke in dB (−∞ bis +12).</summary>
    public double VolumeDecibels
    {
        get => Volatile.Read(ref _volumeDecibels);
        set
        {
            Volatile.Write(ref _volumeDecibels, Math.Clamp(value, -120.0, 12.0));
            UpdateTargetGains();
        }
    }

    /// <summary>Panorama −1 (links) bis +1 (rechts).</summary>
    public double Pan
    {
        get => Volatile.Read(ref _pan);
        set
        {
            Volatile.Write(ref _pan, Math.Clamp(value, -1.0, 1.0));
            UpdateTargetGains();
        }
    }

    /// <summary>Stummschaltung.</summary>
    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            _isMuted = value;
            UpdateTargetGains();
        }
    }

    /// <summary>
    /// True, wenn eine andere Spur solo ist und diese deshalb nicht zu hören sein soll.
    /// Wird von der Engine gesetzt, unabhängig von der Stummschaltung der Spur.
    /// </summary>
    public bool IsSoloSuppressed
    {
        get => _isSoloSuppressed;
        set
        {
            _isSoloSuppressed = value;
            UpdateTargetGains();
        }
    }

    /// <summary>Verschiebung durch eine VCA-Gruppe in dB (0 = keine); wird zur Lautstärke addiert, auch automatisiert.</summary>
    public double VcaOffsetDecibels
    {
        get => Volatile.Read(ref _vcaOffsetDecibels);
        set
        {
            Volatile.Write(ref _vcaOffsetDecibels, Math.Clamp(value, -120.0, 12.0));
            UpdateTargetGains();
        }
    }

    /// <summary>Durch die VCA-Gruppe stummgeschaltet (unabhängig vom eigenen Stumm).</summary>
    public bool IsVcaMuted
    {
        get => _isVcaMuted;
        set
        {
            _isVcaMuted = value;
            UpdateTargetGains();
        }
    }

    /// <summary>Automation der Lautstärke (null = keine).</summary>
    public ParameterAutomation? VolumeAutomation
    {
        get => Volatile.Read(ref _volumeAutomation);
        set => Volatile.Write(ref _volumeAutomation, value);
    }

    /// <summary>Automation des Panoramas (null = keine).</summary>
    public ParameterAutomation? PanAutomation
    {
        get => Volatile.Read(ref _panAutomation);
        set => Volatile.Write(ref _panAutomation, value);
    }

    /// <summary>Automatisierte Effektparameter.</summary>
    public IReadOnlyList<EffectParameterAutomation> EffectAutomations
    {
        get => Volatile.Read(ref _effectAutomations);
        set => Volatile.Write(ref _effectAutomations, [.. value]);
    }

    /// <summary>Signal nach den Effekten, vor dem Fader (für Sidechain „Pre-Fader“).</summary>
    public AudioBuffer PreFaderBuffer => _preFaderBuffer ?? throw new InvalidOperationException($"Node '{Name}' is not prepared.");

    private FrozenTrackAudio? _frozenAudio;

    /// <summary>Vorausberechnetes Signal (nach den Inserts, vor dem Fader); null = live.</summary>
    public FrozenTrackAudio? FrozenAudio
    {
        get => Volatile.Read(ref _frozenAudio);
        set => Volatile.Write(ref _frozenAudio, value);
    }

    /// <summary>Ein Sidechain liest das Signal vor dem Fader.</summary>
    public bool IsPreFaderTapNeeded
    {
        get => _isPreFaderTapNeeded;
        set => _isPreFaderTapNeeded = value;
    }

    /// <summary>Anfang des zuletzt berechneten Blocks (Sidechain prüft damit die Gültigkeit).</summary>
    public long LastBlockStartSample => Volatile.Read(ref _lastBlockStartSample);

    /// <summary>Länge des zuletzt berechneten Blocks.</summary>
    public int LastBlockFrameCount => Volatile.Read(ref _lastBlockFrameCount);

    /// <summary>Verzögerung der Effektkette in Samples.</summary>
    public int LatencySamples => (Inserts?.LatencySamples ?? 0) + (SourceLatency?.Invoke() ?? 0);

    /// <summary>Verzögerung der Quelle vor dem Kanalzug (Instrument-Plugins); null = keine.</summary>
    public Func<int>? SourceLatency { get; set; }

    /// <summary>Verstärkung links/rechts für Lautstärke und Panorama (gleichbleibende Leistung, Mitte = −3 dB je Seite).</summary>
    public static (double Left, double Right) CalculateGains(double volumeDecibels, double pan, bool isSilent)
    {
        double linearGain = isSilent ? 0.0 : AudioMath.DecibelsToGain(volumeDecibels);
        double panAngle = (Math.Clamp(pan, -1.0, 1.0) + 1.0) * 0.25 * Math.PI;
        return (linearGain * Math.Cos(panAngle) * Math.Sqrt(2.0), linearGain * Math.Sin(panAngle) * Math.Sqrt(2.0));
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _preFaderBuffer?.Dispose();
        _preFaderBuffer = new AudioBuffer(2, maximumBlockSize);
        _leftGain.Prepare(sampleRate, 15.0);
        _rightGain.Prepare(sampleRate, 15.0);
        _leftGain.SnapToTarget();
        _rightGain.SnapToTarget();
        Inserts?.Prepare(sampleRate, maximumBlockSize);
    }

    /// <inheritdoc />
    public override void Process(in ProcessContext context)
    {
        int frameCount = context.FrameCount;
        ReadOnlySpan<float> inputLeft = InputBuffer.GetChannel(0, frameCount);
        ReadOnlySpan<float> inputRight = InputBuffer.GetChannel(1, frameCount);
        Span<float> outputLeft = OutputBuffer.GetChannel(0, frameCount);
        Span<float> outputRight = OutputBuffer.GetChannel(1, frameCount);
        double samplesPerBeat = context.SamplesPerBeat;
        EffectParameterAutomation[] effectAutomations = Volatile.Read(ref _effectAutomations);
        FrozenTrackAudio? frozen = Volatile.Read(ref _frozenAudio);
        if (frozen is not null)
        {
            // Vorausberechnet: Instrument und Inserts kommen aus dem Speicher, Fader/Pan/Sends bleiben live.
            frozen.Read(context.IsPlaying ? context.TimelineStartSample : -1, outputLeft, outputRight);
        }
        else
        {
            inputLeft.CopyTo(outputLeft);
            inputRight.CopyTo(outputRight);
        }

        if (Inserts is not null && frozen is null)
        {
            if (effectAutomations.Length == 0)
            {
                Inserts.Process(outputLeft, outputRight, context.EffectTiming());
            }
            else
            {
                ProcessInsertsWithAutomation(outputLeft, outputRight, in context, effectAutomations);
            }
        }

        if (_isPreFaderTapNeeded)
        {
            outputLeft.CopyTo(PreFaderBuffer.GetChannel(0, frameCount));
            outputRight.CopyTo(PreFaderBuffer.GetChannel(1, frameCount));
        }

        ParameterAutomation? volumeAutomation = VolumeAutomation;
        ParameterAutomation? panAutomation = PanAutomation;
        if (volumeAutomation is null && panAutomation is null)
        {
            for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
            {
                outputLeft[frameIndex] *= (float)_leftGain.NextValue();
                outputRight[frameIndex] *= (float)_rightGain.NextValue();
            }
        }
        else
        {
            ApplyAutomatedGain(outputLeft, outputRight, in context, volumeAutomation, panAutomation);
        }

        Volatile.Write(ref _lastBlockFrameCount, frameCount);
        Volatile.Write(ref _lastBlockStartSample, context.TimelineStartSample);
        Meter.Update(VectorMath.PeakAbsolute(outputLeft), VectorMath.PeakAbsolute(outputRight), frameCount, context.SampleRate);
        OutputTap.Write(outputLeft, outputRight);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _preFaderBuffer?.Dispose();
            _preFaderBuffer = null;
            Inserts?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void ProcessInsertsWithAutomation(Span<float> outputLeft, Span<float> outputRight, in ProcessContext context, EffectParameterAutomation[] effectAutomations)
    {
        double samplesPerBeat = context.SamplesPerBeat;
        for (int chunkStart = 0; chunkStart < context.FrameCount; chunkStart += AutomationChunkFrames)
        {
            int chunkLength = Math.Min(AutomationChunkFrames, context.FrameCount - chunkStart);
            long chunkSample = context.TimelineStartSample + chunkStart;
            double chunkBeat = context.SampleToBeat(chunkSample);
            double chunkSeconds = chunkSample / context.SampleRate;
            for (int bindingIndex = 0; bindingIndex < effectAutomations.Length; bindingIndex++)
            {
                EffectParameterAutomation binding = effectAutomations[bindingIndex];
                double automatedValue = binding.Automation.Resolve(chunkBeat, chunkSeconds);
                if (Math.Abs(binding.Effect.GetParameter(binding.ParameterIndex) - automatedValue) > 1e-9)
                {
                    binding.Effect.SetParameter(binding.ParameterIndex, automatedValue);
                }
            }

            Inserts!.Process(outputLeft.Slice(chunkStart, chunkLength), outputRight.Slice(chunkStart, chunkLength), context.EffectTimingAt(chunkSample));
        }
    }

    private void ApplyAutomatedGain(Span<float> outputLeft, Span<float> outputRight, in ProcessContext context, ParameterAutomation? volumeAutomation, ParameterAutomation? panAutomation)
    {
        bool isSilent = _isMuted || _isSoloSuppressed || _isVcaMuted;
        double vcaOffset = VcaOffsetDecibels;
        double manualVolume = VolumeDecibels;
        double manualPan = Pan;
        double samplesPerBeat = context.SamplesPerBeat;
        double currentLeft = _leftGain.CurrentValue;
        double currentRight = _rightGain.CurrentValue;
        for (int chunkStart = 0; chunkStart < context.FrameCount; chunkStart += AutomationChunkFrames)
        {
            int chunkLength = Math.Min(AutomationChunkFrames, context.FrameCount - chunkStart);
            long chunkEndSample = context.TimelineStartSample + chunkStart + chunkLength;
            double chunkEndBeat = context.SampleToBeat(chunkEndSample);
            double chunkEndSeconds = chunkEndSample / context.SampleRate;
            double volume = volumeAutomation?.Resolve(manualVolume, chunkEndBeat, chunkEndSeconds) ?? manualVolume;
            double pan = panAutomation?.Resolve(manualPan, chunkEndBeat, chunkEndSeconds) ?? manualPan;
            if (volumeAutomation is not null && volume <= AutomationMinimumDecibels + 1e-9)
            {
                volume = -120.0;
            }

            (double targetLeft, double targetRight) = CalculateGains(volume + vcaOffset, pan, isSilent);
            double stepLeft = (targetLeft - currentLeft) / chunkLength;
            double stepRight = (targetRight - currentRight) / chunkLength;
            for (int frameIndex = chunkStart; frameIndex < chunkStart + chunkLength; frameIndex++)
            {
                currentLeft += stepLeft;
                currentRight += stepRight;
                outputLeft[frameIndex] *= (float)currentLeft;
                outputRight[frameIndex] *= (float)currentRight;
            }
        }

        _leftGain.SetCurrentValue(currentLeft);
        _rightGain.SetCurrentValue(currentRight);
    }

    private void UpdateTargetGains()
    {
        (double leftGain, double rightGain) = CalculateGains(VolumeDecibels + VcaOffsetDecibels, Pan, _isMuted || _isSoloSuppressed || _isVcaMuted);
        _leftGain.TargetValue = leftGain;
        _rightGain.TargetValue = rightGain;
    }
}
