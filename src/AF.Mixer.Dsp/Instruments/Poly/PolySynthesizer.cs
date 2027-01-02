namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>Rolle einer Stimme im Verbund einer Note.</summary>
/// <param name="IsSecondLayer">Gehört zu Ebene B.</param>
/// <param name="UnisonIndex">Platz im Unison-Stapel 0 … <paramref name="UnisonCount"/> − 1.</param>
/// <param name="UnisonCount">Größe des Unison-Stapels.</param>
/// <param name="Side">Binaural: −1 links, +1 rechts, sonst 0.</param>
/// <param name="LayerGain">Pegel der Ebene aus der Balance.</param>
internal readonly record struct PolyVoiceRole(bool IsSecondLayer, int UnisonIndex, int UnisonCount, int Side, double LayerGain);

/// <summary>
/// AF Poly: analoger Poly-Synth mit bis zu 32 Stimmen (Standard 16). Jede Stimme rechnet mit zweifacher Abtastrate
/// (beim Export vierfach) in eine gemeinsame Summe, die einmal für alle Stimmen dezimiert wird. Modelle nach Prophet-5
/// und Juno-60, Vintage-Streuung je Stimme mit festen Startwerten: Zweimal rendern ergibt dasselbe.
/// </summary>
public sealed partial class PolySynthesizer : PolyphonicInstrument<PolyVoice>, ITempoAwareInstrument
{
    /// <summary>Höchste Stimmenzahl.</summary>
    public const int MaximumVoices = 32;

    /// <summary>Gemeinsamer Pegel aller Klänge vor dem Ausgangsregler (ein voller Akkord übersteuert nicht).</summary>
    internal const double OutputHeadroom = 0.42;

    private const double HighRateThreshold = 80_000.0;
    private const int MinimumCapacityFrames = 4_096;

    private readonly bool _isHighQuality;
    private readonly HalfBandDecimator _firstLeft = new(31, 8.0);
    private readonly HalfBandDecimator _firstRight = new(31, 8.0);
    private readonly HalfBandDecimator _secondLeft = new(95, 9.0);
    private readonly HalfBandDecimator _secondRight = new(95, 9.0);
    private readonly DcBlocker _dcLeft = new();
    private readonly DcBlocker _dcRight = new();
    private PolyParameters _parameters;
    private int _parameterVersion;
    private double _outputGain;
    private double _tempo = 120.0;
    private int _factor = 2;
    private double _oversampledRate = 96_000.0;
    private double[] _mixLeft = [];
    private double[] _mixRight = [];
    private int _capacityFrames;

    /// <summary>Erzeugt das Instrument.</summary>
    /// <param name="parameters">Klang (wird begrenzt).</param>
    /// <param name="isHighQuality">Vierfache statt zweifacher Überabtastung (Export).</param>
    public PolySynthesizer(PolyParameters? parameters = null, bool isHighQuality = false)
        : base(MaximumVoices, () => null!)
    {
        _parameters = (parameters ?? new PolyParameters()).Normalize();
        _isHighQuality = isHighQuality;
        for (int index = 0; index < Voices.Length; index++)
        {
            Voices[index] = new PolyVoice(this, index);
        }

        _outputGain = AudioMath.DecibelsToGain(_parameters.OutputGainDecibels) * OutputHeadroom;
        ConstructMore();
    }

    /// <summary>Aktuelle Parameter.</summary>
    public PolyParameters Parameters => _parameters;

    /// <summary>Überabtastung des Klangkerns (1, 2 oder 4).</summary>
    public int OversamplingFactor => _factor;

    /// <summary>Tempo in BPM (für Tempo-Sync).</summary>
    public double Tempo => _tempo;

    /// <summary>Die Stimmen (für Anzeige und Tests, nicht für den Echtzeit-Thread).</summary>
    public IReadOnlyList<PolyVoice> VoiceList => Voices;

    internal PolyParameters Current => _parameters;

    internal int ParameterVersion => _parameterVersion;

    internal int Factor => _factor;

    internal double OversampledRate => _oversampledRate;

    internal double[] MixLeft => _mixLeft;

    internal double[] MixRight => _mixRight;

    internal int CapacityFrames => _capacityFrames;

    /// <inheritdoc />
    protected override int VoiceLimit => _parameters.VoiceCount;

    /// <inheritdoc />
    protected override VoiceAllocation Allocation => _parameters.VoiceAssignment;

    /// <inheritdoc />
    protected override PolyphonicPlayMode PlayMode => _parameters.PlayMode;

    /// <inheritdoc />
    protected override int VoicesForNote(int noteNumber)
    {
        PolyParameters root = _parameters;
        if (root.HasSecondLayer && root.LayerB is { } second)
        {
            return root.LayerMode == PolyLayerMode.Dual
                ? root.VoicesPerNote + second.VoicesPerNote
                : noteNumber < root.SplitNote ? second.VoicesPerNote : root.VoicesPerNote;
        }

        return root.VoicesPerNote;
    }

    /// <summary>Rolle einer Stimme im Verbund einer Note: Ebene, Platz im Unison-Stapel, Seite bei Binaural.</summary>
    internal PolyVoiceRole RoleOf(int noteNumber, int unisonIndex)
    {
        PolyParameters root = _parameters;
        PolyParameters layer = root;
        bool isSecondLayer = false;
        int local = Math.Max(0, unisonIndex);
        if (root.HasSecondLayer && root.LayerB is { } second)
        {
            if (root.LayerMode == PolyLayerMode.Dual)
            {
                if (local >= root.VoicesPerNote)
                {
                    layer = second;
                    isSecondLayer = true;
                    local -= root.VoicesPerNote;
                }
            }
            else if (noteNumber < root.SplitNote)
            {
                layer = second;
                isSecondLayer = true;
            }
        }

        int side = 0;
        if (layer.IsBinaural)
        {
            side = local % 2 == 0 ? -1 : 1;
            local /= 2;
        }

        double balance = root.HasSecondLayer ? root.LayerBalance : 0.0;
        double layerGain = isSecondLayer ? Math.Min(1.0, 1.0 + balance) : Math.Min(1.0, 1.0 - balance);
        return new PolyVoiceRole(isSecondLayer, Math.Min(local, layer.UnisonVoices - 1), layer.UnisonVoices, side, layerGain);
    }

    /// <summary>Klang einer Ebene (B fällt auf A zurück, wenn leer).</summary>
    internal PolyParameters LayerOf(bool isSecondLayer)
        => isSecondLayer && _parameters.LayerB is { } second ? second : _parameters;

    /// <summary>Hält eine Taste gerade (für Glide nur bei gebundenem Spiel).</summary>
    internal bool IsAnyKeyHeld { get; private set; }

    /// <inheritdoc />
    protected override void OnNoteStarting(int noteNumber, float velocity, bool isAnyKeyHeld)
    {
        IsAnyKeyHeld = isAnyKeyHeld;
        if (!isAnyKeyHeld)
        {
            // Erste Taste nach einer Pause: die gemeinsame LFO-Verzögerung beginnt neu (Juno: LFO TRIG auf AUTO).
            _sharedLfoElapsedMilliseconds = 0.0;
        }
    }

    /// <summary>Übernimmt neue (begrenzte) Parameter – im Echtzeit-Thread ohne Allokation.</summary>
    public void LoadParameters(PolyParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        _parameters = parameters;
        _parameterVersion++;
        _outputGain = AudioMath.DecibelsToGain(parameters.OutputGainDecibels) * OutputHeadroom;
        LoadMore(parameters);
        LoadVocoder(parameters);
    }

    /// <inheritdoc />
    public void SetTempo(double beatsPerMinute)
    {
        _tempo = Math.Clamp(double.IsFinite(beatsPerMinute) ? beatsPerMinute : 120.0, 20.0, 400.0);
        _vocoder.SetTempo(_tempo);
    }

    /// <inheritdoc />
    public override void Prepare(double sampleRate, int maximumBlockSize)
    {
        int factor = _isHighQuality ? 4 : 2;
        if (sampleRate >= HighRateThreshold)
        {
            factor /= 2;
        }

        _factor = factor;
        _oversampledRate = sampleRate * factor;
        _capacityFrames = Math.Max(MinimumCapacityFrames, maximumBlockSize);
        _mixLeft = new double[_capacityFrames * factor];
        _mixRight = new double[_capacityFrames * factor];
        _dcLeft.Prepare(sampleRate, 6.0);
        _dcRight.Prepare(sampleRate, 6.0);
        base.Prepare(sampleRate, maximumBlockSize);
        PrepareOutput(sampleRate, maximumBlockSize);
        PrepareVocoder(sampleRate, maximumBlockSize);
        Reset();
    }

    /// <inheritdoc />
    public override void Reset()
    {
        base.Reset();
        _firstLeft.Reset();
        _firstRight.Reset();
        _secondLeft.Reset();
        _secondRight.Reset();
        _dcLeft.Reset();
        _dcRight.Reset();
        ResetMore();
        _vocoder.Reset();
    }

    internal double PitchBendSemitones(PolyVoice voice) => (GlobalPitchBend * _parameters.PitchBendRange) + (NotePitchBend(voice) * _parameters.MpePitchBendRange) + NotePitch(voice);

    /// <inheritdoc />
    protected override void OnRenderStarting(int frameCount)
    {
        int length = Math.Min(frameCount, _capacityFrames) * _factor;
        Array.Clear(_mixLeft, 0, length);
        Array.Clear(_mixRight, 0, length);
        AnalyzeVoice(frameCount);
        PrepareBlock(frameCount);
    }

    /// <inheritdoc />
    protected override (double[] Left, double[] Right, int SamplesPerFrame)? VoiceBus => (_mixLeft, _mixRight, _factor);

    /// <inheritdoc />
    protected override void ProcessOutput(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(Math.Min(leftChannel.Length, rightChannel.Length), _capacityFrames);
        double gain = _outputGain;
        double[] left = _mixLeft;
        double[] right = _mixRight;
        int factor = _factor;
        for (int frame = 0; frame < frameCount; frame++)
        {
            double leftSample;
            double rightSample;
            int offset = frame * factor;
            switch (factor)
            {
                case 4:
                    leftSample = _secondLeft.Process(_firstLeft.Process(left[offset], left[offset + 1]), _firstLeft.Process(left[offset + 2], left[offset + 3]));
                    rightSample = _secondRight.Process(_firstRight.Process(right[offset], right[offset + 1]), _firstRight.Process(right[offset + 2], right[offset + 3]));
                    break;
                case 2:
                    leftSample = _secondLeft.Process(left[offset], left[offset + 1]);
                    rightSample = _secondRight.Process(right[offset], right[offset + 1]);
                    break;
                default:
                    leftSample = left[offset];
                    rightSample = right[offset];
                    break;
            }

            leftChannel[frame] = (float)_dcLeft.Process(leftSample * gain);
            rightChannel[frame] = (float)_dcRight.Process(rightSample * gain);
        }

        ProcessVocoder(leftChannel[..frameCount], rightChannel[..frameCount]);
        ProcessEffects(leftChannel[..frameCount], rightChannel[..frameCount]);
    }

    partial void ConstructMore();

    partial void LoadMore(PolyParameters parameters);

    partial void PrepareOutput(double sampleRate, int maximumBlockSize);

    partial void ResetMore();

    partial void PrepareBlock(int frameCount);

    partial void ProcessEffects(Span<float> leftChannel, Span<float> rightChannel);
}
