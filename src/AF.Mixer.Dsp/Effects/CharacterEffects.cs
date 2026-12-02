using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Sättigung mit doppelter Überabtastung (weniger Aliasing): Band (weich, symmetrisch), Röhre (asymmetrisch,
/// geradzahlige Obertöne), Clipper (hart). Danach Klangfarbe (Kippfilter um 1 kHz) und Ausgangspegel.
/// </summary>
public sealed class SaturationEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "saturation";

    private const int DriveIndex = 0;
    private const int CharacterIndex = 1;
    private const int ToneIndex = 2;
    private const int OutputIndex = 3;
    private const int MixIndex = 4;

    private readonly BiquadFilter[] _upsamplingFilters = [new(), new()];
    private readonly BiquadFilter[] _downsamplingFilters = [new(), new()];
    private readonly BiquadFilter[] _toneFilters = [new(), new()];
    private readonly DcBlocker[] _dcBlockers = [new(), new()];
    private double _driveGain;
    private double _outputGain;
    private double _wetAmount;
    private int _character;

    /// <summary>Erzeugt die Sättigung.</summary>
    public SaturationEffect()
        : base(
        [
            new("drive", new("Drive", "Antrieb"), 0, 36, 9, ParameterUnit.Decibels),
            new("character", new("Character", "Charakter"), 0, 2, 0, ParameterUnit.Choice, Choices: [new("Tape", "Band"), new("Tube", "Röhre"), new("Clipper", "Clipper")]),
            new("tone", new("Tone", "Klangfarbe"), -12, 12, 0, ParameterUnit.Decibels),
            new("output", new("Output", "Ausgang"), -24, 12, -3, ParameterUnit.Decibels),
            new("mix", new("Mix", "Mischung"), 0, 100, 100, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        foreach (DcBlocker dcBlocker in _dcBlockers)
        {
            dcBlocker.Prepare(sampleRate);
        }
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _driveGain = AudioMath.DecibelsToGain(GetParameter(DriveIndex));
        _outputGain = AudioMath.DecibelsToGain(GetParameter(OutputIndex));
        _wetAmount = GetParameter(MixIndex) / 100.0;
        _character = ChoiceParameter(CharacterIndex);
        double oversampledRate = SampleRate * 2.0;
        for (int channelIndex = 0; channelIndex < 2; channelIndex++)
        {
            _upsamplingFilters[channelIndex].Configure(BiquadFilterType.LowPass, SampleRate * 0.45, 0.707, oversampledRate);
            _downsamplingFilters[channelIndex].Configure(BiquadFilterType.LowPass, SampleRate * 0.45, 0.707, oversampledRate);
            _toneFilters[channelIndex].Configure(BiquadFilterType.HighShelf, 1_000.0, 0.5, SampleRate, GetParameter(ToneIndex));
        }
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        for (int channelIndex = 0; channelIndex < 2; channelIndex++)
        {
            _upsamplingFilters[channelIndex].Reset();
            _downsamplingFilters[channelIndex].Reset();
            _toneFilters[channelIndex].Reset();
        }
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        ProcessChannel(leftChannel, 0);
        ProcessChannel(rightChannel, 1);
    }

    private void ProcessChannel(Span<float> channelSamples, int channelIndex)
    {
        BiquadFilter upsamplingFilter = _upsamplingFilters[channelIndex];
        BiquadFilter downsamplingFilter = _downsamplingFilters[channelIndex];
        BiquadFilter toneFilter = _toneFilters[channelIndex];
        DcBlocker dcBlocker = _dcBlockers[channelIndex];
        double makeup = 1.0 / Math.Max(1.0, Math.Sqrt(_driveGain));
        for (int frameIndex = 0; frameIndex < channelSamples.Length; frameIndex++)
        {
            double drySample = channelSamples[frameIndex];

            // Zweifache Überabtastung: Nullen einfügen, filtern, verzerren, filtern, jeden zweiten Wert behalten.
            double firstUpsampled = upsamplingFilter.Process(drySample * 2.0);
            double secondUpsampled = upsamplingFilter.Process(0.0);
            double firstShaped = downsamplingFilter.Process(Shape(firstUpsampled * _driveGain));
            downsamplingFilter.Process(Shape(secondUpsampled * _driveGain));
            double wetSample = dcBlocker.Process(toneFilter.Process(firstShaped * makeup));
            channelSamples[frameIndex] = (float)(((drySample * (1.0 - _wetAmount)) + (wetSample * _wetAmount)) * _outputGain);
        }
    }

    private double Shape(double inputSample) => _character switch
    {
        1 => inputSample >= 0.0 ? Math.Tanh(inputSample) : Math.Tanh(inputSample * 0.7) / 0.85,
        2 => Math.Clamp(inputSample, -1.0, 1.0),
        _ => Math.Tanh(inputSample),
    };
}

/// <summary>
/// Resonanzfilter (Zustandsvariablen-Filter, „TPT“: stabil auch bei schneller Modulation) mit tempo-synchronem LFO –
/// für Filterfahrten und „Wobble“-Effekte.
/// </summary>
public sealed class FilterEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "filter";

    private const int TypeIndex = 0;
    private const int CutoffIndex = 1;
    private const int ResonanceIndex = 2;
    private const int LfoDepthIndex = 3;
    private const int LfoRateIndex = 4;
    private const int MixIndex = 5;
    private const int ControlInterval = 16;

    private readonly double[] _firstIntegrators = new double[2];
    private double _currentCutoffHertz = 2_000.0;
    private readonly double[] _secondIntegrators = new double[2];
    private double _gCoefficient;
    private double _dampingFactor;
    private double _normalization;
    private double _wetAmount;
    private int _filterType;

    /// <summary>Erzeugt das Filter.</summary>
    public FilterEffect()
        : base(
        [
            new("type", new("Type", "Art"), 0, 2, 0, ParameterUnit.Choice, Choices: [new("Low-pass", "Tiefpass"), new("High-pass", "Hochpass"), new("Band-pass", "Bandpass")]),
            new("cutoff", new("Cutoff", "Frequenz"), 20, 20_000, 2_000, ParameterUnit.Hertz, IsLogarithmic: true),
            new("resonance", new("Resonance", "Resonanz"), 0, 100, 25, ParameterUnit.Percent),
            new("lfoDepth", new("LFO depth", "LFO-Tiefe"), 0, 100, 0, ParameterUnit.Percent),
            new("lfoRate", new("LFO rate", "LFO-Takt"), 0, NoteDivisions.All.Count - 1, 8, ParameterUnit.Choice, Choices: NoteDivisions.Names),
            new("mix", new("Mix", "Mischung"), 0, 100, 100, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _filterType = ChoiceParameter(TypeIndex);
        double resonance = GetParameter(ResonanceIndex) / 100.0;
        _dampingFactor = 2.0 * (1.0 - (resonance * 0.97));
        _wetAmount = GetParameter(MixIndex) / 100.0;
    }

    /// <summary>Frequenz, auf der der LFO das Filter gerade hält (Hz; ohne LFO die eingestellte).</summary>
    public double CurrentCutoffHertz => Volatile.Read(ref _currentCutoffHertz);

    /// <inheritdoc />
    protected override void OnReset()
    {
        Array.Clear(_firstIntegrators);
        Array.Clear(_secondIntegrators);
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        double cutoffHz = GetParameter(CutoffIndex);
        double lfoDepthOctaves = GetParameter(LfoDepthIndex) / 100.0 * 4.0;
        double lfoPeriodBeats = NoteDivisions.BeatsAt(ChoiceParameter(LfoRateIndex));
        double blockStartBeat = timing.BeatPosition;

        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            if (frameIndex % ControlInterval == 0)
            {
                double modulatedCutoff = cutoffHz;
                if (lfoDepthOctaves > 0.0)
                {
                    // LFO an der Zeitleiste ausgerichtet (in Schlägen, auch bei Tempowechseln): Der Wobble sitzt im Takt.
                    double lfoPhase = (blockStartBeat + (frameIndex / timing.SamplesPerBeat)) / lfoPeriodBeats;
                    modulatedCutoff *= Math.Pow(2.0, lfoDepthOctaves * -0.5 * (1.0 + SineTable.Lookup(lfoPhase + 0.25)));
                }

                UpdateCoefficients(Math.Clamp(modulatedCutoff, 20.0, SampleRate * 0.45));
                if (frameIndex == 0)
                {
                    Volatile.Write(ref _currentCutoffHertz, modulatedCutoff);
                }
            }

            leftChannel[frameIndex] = (float)ProcessSample(leftChannel[frameIndex], 0);
            rightChannel[frameIndex] = (float)ProcessSample(rightChannel[frameIndex], 1);
        }
    }

    private void UpdateCoefficients(double cutoffHz)
    {
        _gCoefficient = Math.Tan(Math.PI * cutoffHz / SampleRate);
        _normalization = 1.0 / (1.0 + (_gCoefficient * (_gCoefficient + _dampingFactor)));
    }

    private double ProcessSample(double inputSample, int channelIndex)
    {
        double highPass = (inputSample - ((_dampingFactor + _gCoefficient) * _firstIntegrators[channelIndex]) - _secondIntegrators[channelIndex]) * _normalization;
        double bandPass = (_gCoefficient * highPass) + _firstIntegrators[channelIndex];
        _firstIntegrators[channelIndex] = (_gCoefficient * highPass) + bandPass;
        double lowPass = (_gCoefficient * bandPass) + _secondIntegrators[channelIndex];
        _secondIntegrators[channelIndex] = (_gCoefficient * bandPass) + lowPass;
        double filteredSample = _filterType switch
        {
            1 => highPass,
            2 => bandPass * _dampingFactor,
            _ => lowPass,
        };
        return (inputSample * (1.0 - _wetAmount)) + (filteredSample * _wetAmount);
    }
}

/// <summary>
/// „Pump“: tempo-synchrones Absenken der Lautstärke auf jedem Schlag – der typische Sidechain-Effekt elektronischer
/// Musik, ohne dass eine Bassdrum angeschlossen werden muss. Die Kurve ist an der Zeitleiste ausgerichtet.
/// </summary>
public sealed class PumpEffect : AudioEffect
{
    /// <summary>Kennung.</summary>
    public const string Kind = "pump";

    private const int RateIndex = 0;
    private const int DepthIndex = 1;
    private const int ReleaseIndex = 2;
    private const int CurveIndex = 3;

    private readonly ParameterSmoother _gainSmoother = new(1.0);
    private long _freeRunningSample;
    private double _beatPosition;

    /// <summary>Erzeugt den Pump-Effekt.</summary>
    public PumpEffect()
        : base(
        [
            new("rate", new("Rate", "Takt"), 0, NoteDivisions.All.Count - 1, 8, ParameterUnit.Choice, Choices: NoteDivisions.Names),
            new("depth", new("Depth", "Tiefe"), 0, 100, 80, ParameterUnit.Percent),
            new("release", new("Release", "Erholung"), 5, 100, 55, ParameterUnit.Percent),
            new("curve", new("Curve", "Kurve"), 0, 100, 50, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>Position im Takt beim letzten Block (in Schlägen; ohne Wiedergabe frei laufend).</summary>
    public double BeatPosition => Volatile.Read(ref _beatPosition);

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize) => _gainSmoother.Prepare(sampleRate, 1.5);

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        _gainSmoother.TargetValue = 1.0;
        _gainSmoother.SnapToTarget();
        _freeRunningSample = 0;
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        double periodBeats = NoteDivisions.BeatsAt(ChoiceParameter(RateIndex));
        double depth = GetParameter(DepthIndex) / 100.0;
        double releasePortion = GetParameter(ReleaseIndex) / 100.0;
        double curveExponent = 0.4 + (GetParameter(CurveIndex) / 100.0 * 2.6);

        // Während der Wiedergabe im Takt (in Schlägen, auch bei Tempowechseln), sonst frei laufend.
        double blockStartBeat = timing.IsPlaying ? timing.BeatPosition : _freeRunningSample / timing.SamplesPerBeat;
        Volatile.Write(ref _beatPosition, blockStartBeat);

        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            double cycle = (blockStartBeat + (frameIndex / timing.SamplesPerBeat)) / periodBeats;
            double cyclePosition = cycle - Math.Floor(cycle);
            double recovery = Math.Min(1.0, cyclePosition / releasePortion);
            _gainSmoother.TargetValue = 1.0 - (depth * (1.0 - Math.Pow(recovery, curveExponent)));
            float gain = (float)_gainSmoother.NextValue();
            leftChannel[frameIndex] *= gain;
            rightChannel[frameIndex] *= gain;
        }

        _freeRunningSample += leftChannel.Length;
    }
}
