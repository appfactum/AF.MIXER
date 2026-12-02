using AF.Mixer.Engine.Buffers;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Nodes;

/// <summary>
/// Metronom: kurzer, klarer Klick auf jedem Schlag, betont auf dem ersten Schlag des Takts.
/// Der Klick ist ein schnell abklingender Sinus mit kurzem Einschwingen – gut hörbar, ohne zu nerven.
/// </summary>
public sealed class MetronomeNode : AudioNode
{
    private const double AccentFrequencyHertz = 1_760.0;
    private const double BeatFrequencyHertz = 1_175.0;
    private const double ClickDecaySeconds = 0.018;
    private const double ClickAttackSeconds = 0.0008;
    private const double ClickLengthSeconds = 0.09;
    private const float AccentGain = 0.45f;
    private const float BeatGain = 0.3f;

    private double _sampleRate = 48_000.0;
    private double _clickPhase;
    private double _clickPhaseIncrement;
    private int _clickSamplesRemaining;
    private int _clickSampleIndex;
    private float _clickGain;
    private double _decayFactorPerSample;
    private double _clickEnvelope;
    private volatile bool _isEnabled;
    private int _beatsPerBar;
    private MeterMap? _meter;
    private MeterMap _fallbackMeter;
    private readonly int[] _countInOffsets = new int[MaximumClicksPerBlock];
    private readonly bool[] _countInAccents = new bool[MaximumClicksPerBlock];
    private int _countInClickCount;

    /// <summary>Erzeugt das Metronom.</summary>
    public MetronomeNode(int beatsPerBar)
        : base("Metronome")
    {
        _beatsPerBar = Math.Max(1, beatsPerBar);
        _fallbackMeter = MeterMap.Constant(_beatsPerBar, 4);
    }

    /// <summary>Ein- oder ausgeschaltet.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set => _isEnabled = value;
    }

    /// <summary>Schläge pro Takt (für die Betonung).</summary>
    public int BeatsPerBar
    {
        get => Volatile.Read(ref _beatsPerBar);
        set
        {
            Volatile.Write(ref _beatsPerBar, Math.Max(1, value));
            Volatile.Write(ref _fallbackMeter, MeterMap.Constant(Math.Max(1, value), 4));
        }
    }

    /// <summary>
    /// Taktartkarte: Klick auf jeder Zählzeit (6/8: Achtel), betont am Taktanfang, auch mit Taktartwechseln.
    /// Ohne Karte: <see cref="BeatsPerBar"/> Viertel je Takt.
    /// </summary>
    public MeterMap? Meter
    {
        get => Volatile.Read(ref _meter);
        set => Volatile.Write(ref _meter, value);
    }

    /// <inheritdoc />
    /// <summary>Klick nur im Kopfhörer-Mix: der Master bekommt ihn nicht.</summary>
    public bool IsMutedInMaster { get; set; }

    /// <summary>Klick dieses Blocks (auch wenn er im Master stumm ist) – für den Kopfhörer-Mix.</summary>
    public AudioBuffer CueBuffer => _cueBuffer ?? throw new InvalidOperationException("Not prepared.");

    private AudioBuffer? _cueBuffer;

    /// <summary>
    /// Vorzähler: Klick im nächsten Block an <paramref name="offset"/>, auch wenn das Metronom aus ist und der Transport
    /// noch steht (nur aus dem Audio-Thread, vor der Verarbeitung des Blocks).
    /// </summary>
    internal void ScheduleCountInClick(int offset, bool isAccent)
    {
        if (_countInClickCount < MaximumClicksPerBlock)
        {
            _countInOffsets[_countInClickCount] = offset;
            _countInAccents[_countInClickCount] = isAccent;
            _countInClickCount++;
        }
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        base.Prepare(sampleRate, maximumBlockSize);
        _cueBuffer?.Dispose();
        _cueBuffer = new AudioBuffer(2, maximumBlockSize);
        _sampleRate = sampleRate;
        _decayFactorPerSample = Math.Exp(-1.0 / (ClickDecaySeconds * sampleRate));
        _clickSamplesRemaining = 0;
    }

    /// <inheritdoc />
    public override void Process(in ProcessContext context)
    {
        int frameCount = context.FrameCount;
        Span<float> leftChannel = OutputBuffer.GetChannel(0, frameCount);
        Span<float> rightChannel = OutputBuffer.GetChannel(1, frameCount);
        leftChannel.Clear();
        rightChannel.Clear();

        bool shouldClick = _isEnabled && context.IsPlaying;
        if (!shouldClick && _clickSamplesRemaining == 0 && _countInClickCount == 0)
        {
            if (_cueBuffer is not null)
            {
                _cueBuffer.GetChannel(0, frameCount).Clear();
                _cueBuffer.GetChannel(1, frameCount).Clear();
            }

            return;
        }

        // Klicks dieses Blocks vorab bestimmen (Zählzeiten über Tempo- und Taktartkarte), dann Sample für Sample rechnen.
        Span<int> clickOffsets = stackalloc int[MaximumClicksPerBlock];
        Span<bool> clickAccents = stackalloc bool[MaximumClicksPerBlock];
        int clickCount = shouldClick ? FindClicks(in context, clickOffsets, clickAccents) : 0;
        for (int countInIndex = 0; countInIndex < _countInClickCount && clickCount < MaximumClicksPerBlock; countInIndex++)
        {
            clickOffsets[clickCount] = _countInOffsets[countInIndex];
            clickAccents[clickCount] = _countInAccents[countInIndex];
            clickCount++;
        }

        _countInClickCount = 0;
        SortClicks(clickOffsets[..clickCount], clickAccents[..clickCount]);
        int nextClick = 0;

        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            while (nextClick < clickCount && clickOffsets[nextClick] <= frameIndex)
            {
                StartClick(clickAccents[nextClick]);
                nextClick++;
            }

            if (_clickSamplesRemaining > 0)
            {
                float clickSample = NextClickSample();
                leftChannel[frameIndex] = clickSample;
                rightChannel[frameIndex] = clickSample;
            }
        }

        if (_cueBuffer is not null)
        {
            leftChannel.CopyTo(_cueBuffer.GetChannel(0, frameCount));
            rightChannel.CopyTo(_cueBuffer.GetChannel(1, frameCount));
        }

        if (IsMutedInMaster)
        {
            leftChannel.Clear();
            rightChannel.Clear();
        }
    }

    private const int MaximumClicksPerBlock = 16;

    // Zählzeiten im Block: Anfang des Takts, dann je Zählzeit der Taktart; Positionen über die Tempokarte.
    private int FindClicks(in ProcessContext context, Span<int> clickOffsets, Span<bool> clickAccents)
    {
        MeterMap meter = Meter ?? Volatile.Read(ref _fallbackMeter);
        double startBeat = context.StartBeat;
        double endBeat = context.EndBeat;
        int bar = Math.Max(0, meter.BarAtBeat(Math.Max(0.0, startBeat)));
        MeterSegment segment = meter.SegmentAtBar(bar);
        double barStart = meter.BarStartBeat(bar);
        int beatInBar = Math.Max(0, (int)Math.Ceiling(((startBeat - barStart) / segment.BeatUnitBeats) - 1e-9));
        int clickCount = 0;
        while (clickCount < clickOffsets.Length)
        {
            if (beatInBar >= segment.Numerator)
            {
                bar++;
                segment = meter.SegmentAtBar(bar);
                barStart = meter.BarStartBeat(bar);
                beatInBar = 0;
            }

            double clickBeat = barStart + (beatInBar * segment.BeatUnitBeats);
            if (clickBeat >= endBeat)
            {
                break;
            }

            long offset = context.BeatToSample(clickBeat) - context.TimelineStartSample;
            if (offset >= 0 && offset < context.FrameCount)
            {
                clickOffsets[clickCount] = (int)offset;
                clickAccents[clickCount] = beatInBar == 0;
                clickCount++;
            }

            beatInBar++;
        }

        return clickCount;
    }

    private static void SortClicks(Span<int> offsets, Span<bool> accents)
    {
        for (int index = 1; index < offsets.Length; index++)
        {
            for (int other = index; other > 0 && offsets[other - 1] > offsets[other]; other--)
            {
                (offsets[other - 1], offsets[other]) = (offsets[other], offsets[other - 1]);
                (accents[other - 1], accents[other]) = (accents[other], accents[other - 1]);
            }
        }
    }

    private void StartClick(bool isAccent)
    {
        _clickPhase = 0.0;
        _clickPhaseIncrement = 2.0 * Math.PI * (isAccent ? AccentFrequencyHertz : BeatFrequencyHertz) / _sampleRate;
        _clickGain = isAccent ? AccentGain : BeatGain;
        _clickSamplesRemaining = (int)(ClickLengthSeconds * _sampleRate);
        _clickSampleIndex = 0;
        _clickEnvelope = 1.0;
    }

    private float NextClickSample()
    {
        double attackSamples = ClickAttackSeconds * _sampleRate;
        double attackGain = _clickSampleIndex < attackSamples ? _clickSampleIndex / attackSamples : 1.0;
        double sampleValue = Math.Sin(_clickPhase) * _clickEnvelope * attackGain * _clickGain;
        _clickPhase += _clickPhaseIncrement;
        _clickEnvelope *= _decayFactorPerSample;
        _clickSampleIndex++;
        _clickSamplesRemaining--;
        return (float)sampleValue;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cueBuffer?.Dispose();
            _cueBuffer = null;
        }

        base.Dispose(disposing);
    }
}
