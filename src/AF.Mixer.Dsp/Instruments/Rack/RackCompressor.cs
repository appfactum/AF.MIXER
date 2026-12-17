namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Stereo-Kompressor (Feed-Forward, VCA-Prinzip) mit Seitenkette:
/// <list type="bullet">
/// <item>Seitenkette: externer Eingang „SC“ oder die Mono-Summe von L und R, durch ein umschaltbares Hoch- oder Tiefpass
/// (6 dB/Okt, 10 Hz – 9 kHz, Cutoff per CV in 1 V/Okt).</item>
/// <item>Pegelerkennung (Spitzenwert in dBV), statische Kennlinie mit weichem Knie: Ratio von „Aus“ über 4:1 und 8:1 bis
/// „Limit“ und weiter in die Überkompression (−1/4 bis −1/1) – laute Anschläge werden dann leiser als ihr Ausklang.</item>
/// <item>Attack (1–500 ms) und Release (5 ms – 3,5 s) formen die Pegelreduktion, beide per CV (1 V = Faktor 2).</item>
/// <item>Gain: Aufholverstärkung bis +20 dB; ganz links stumm. Die Gain-CV öffnet zusätzlich (10 V = 0 dB) – mit Gain auf
/// „Aus“ wird das Modul so zum Stereo-VCA.</item>
/// <item>Warm: röhrenartige, leicht unsymmetrische weiche Sättigung; Bypass: Eingänge unverändert durch.</item>
/// <item>Ausgang „Env“: die Pegelreduktion als Spannung (0,5 V je dB, höchstens 10 V).</item>
/// </list>
/// </summary>
public sealed class RackCompressorProcessor : RackModuleProcessor
{
    /// <summary>Weiches Knie in dB (Breite um die Schwelle).</summary>
    public const double KneeDecibels = 4.0;

    private const double DetectorReleaseSeconds = 0.004;
    private const double MinimumLevelDecibels = -120.0;
    private const double WarmVolts = 6.0;

    private readonly int _ratio;
    private readonly int _threshold;
    private readonly int _attack;
    private readonly int _release;
    private readonly int _gain;
    private readonly int _cutoff;
    private readonly int _filterMode;
    private readonly int _warm;
    private readonly int _bypass;
    private readonly int _sidechainInput;
    private readonly int _gainInput;
    private readonly int _leftInput;
    private readonly int _rightInput;
    private readonly int _attackInput;
    private readonly int _releaseInput;
    private readonly int _cutoffInput;
    private readonly int _envelopeOutput;
    private readonly int _leftOutput;
    private readonly int _rightOutput;
    private double _filterState;
    private double _detector;
    private double _reductionDecibels;
    private double _currentReductionDecibels;
    private double _currentInputDecibels = MinimumLevelDecibels;

    /// <summary>Erzeugt das Modul.</summary>
    public RackCompressorProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _ratio = ParameterIndex("ratio");
        _threshold = ParameterIndex("threshold");
        _attack = ParameterIndex("attack");
        _release = ParameterIndex("release");
        _gain = ParameterIndex("gain");
        _cutoff = ParameterIndex("cutoff");
        _filterMode = ParameterIndex("filter");
        _warm = ParameterIndex("warm");
        _bypass = ParameterIndex("bypass");
        _sidechainInput = InputIndex("sidechain");
        _gainInput = InputIndex("gain");
        _leftInput = InputIndex("left");
        _rightInput = InputIndex("right");
        _attackInput = InputIndex("attack");
        _releaseInput = InputIndex("release");
        _cutoffInput = InputIndex("cutoff");
        _envelopeOutput = OutputIndex("envelope");
        _leftOutput = OutputIndex("leftOut");
        _rightOutput = OutputIndex("rightOut");
    }

    /// <summary>Aktuelle Pegelreduktion in dB (positiv; für das LCD).</summary>
    public double CurrentReductionDecibels => Volatile.Read(ref _currentReductionDecibels);

    /// <summary>Aktueller Pegel der Seitenkette in dBV (für das LCD).</summary>
    public double CurrentInputDecibels => Volatile.Read(ref _currentInputDecibels);

    /// <summary>
    /// Steigung der Reduktion zur Stellung des Ratio-Reglers (0 bis 1): 0 = aus, 0,75 = 4:1, 1 = Limit, 2 = −1/1. Die erste
    /// Hälfte des Drehwegs reicht bis „Limit“, die zweite führt in die Überkompression.
    /// </summary>
    public static double ReductionSlope(double position)
    {
        double clamped = Math.Clamp(position, 0.0, 1.0);
        return clamped <= 0.5 ? 1.0 - Math.Pow(1.0 - (2.0 * clamped), 2.0) : 1.0 + ((clamped - 0.5) * 2.0);
    }

    /// <summary>Ratio als Text: „Aus“, „4.0:1“, „Limit“ oder „−1/4“.</summary>
    public static string FormatRatio(double position, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        double slope = ReductionSlope(position);
        if (slope < 0.01)
        {
            return culture.TwoLetterISOLanguageName == "de" ? "Aus" : "Off";
        }

        if (Math.Abs(slope - 1.0) < 0.02)
        {
            return "Limit";
        }

        return slope < 1.0
            ? (1.0 / (1.0 - slope)).ToString(slope < 0.9 ? "0.0" : "0", culture) + ":1"
            : "−1/" + (1.0 / (slope - 1.0)).ToString("0.#", culture);
    }

    /// <summary>Pegelreduktion in dB (positiv) der statischen Kennlinie mit weichem Knie.</summary>
    public static double StaticReduction(double levelDecibels, double thresholdDecibels, double slope)
    {
        double over = levelDecibels - thresholdDecibels;
        if (over <= -KneeDecibels / 2.0)
        {
            return 0.0;
        }

        if (over < KneeDecibels / 2.0)
        {
            // Weiches Knie: quadratischer Übergang.
            double inKnee = over + (KneeDecibels / 2.0);
            return slope * inKnee * inKnee / (2.0 * KneeDecibels);
        }

        return slope * over;
    }

    /// <inheritdoc />
    public override void Reset()
    {
        _filterState = 0.0;
        _detector = 0.0;
        _reductionDecibels = 0.0;
        _currentReductionDecibels = 0.0;
        _currentInputDecibels = MinimumLevelDecibels;
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] sidechain = inputs.Buffers[_sidechainInput];
        double[] gainCv = inputs.Buffers[_gainInput];
        double[] left = inputs.Buffers[_leftInput];
        double[] right = inputs.Buffers[inputs.IsPatched(_rightInput) ? _rightInput : _leftInput];
        double[] attackCv = inputs.Buffers[_attackInput];
        double[] releaseCv = inputs.Buffers[_releaseInput];
        double[] cutoffCv = inputs.Buffers[_cutoffInput];
        double[] envelope = Outputs[_envelopeOutput];
        double[] leftOut = Outputs[_leftOutput];
        double[] rightOut = Outputs[_rightOutput];
        bool hasExternalSidechain = inputs.IsPatched(_sidechainInput);
        bool hasGainCv = inputs.IsPatched(_gainInput);
        bool isHighPass = Parameter(_filterMode) >= 0.5;
        bool isWarm = Parameter(_warm) >= 0.5;
        bool isBypassed = Parameter(_bypass) >= 0.5;
        double slope = ReductionSlope(Parameter(_ratio));
        double threshold = Parameter(_threshold);
        RackParameterDescriptor gainDescriptor = Descriptor.Parameters[_gain];
        double gainDecibels = Parameter(_gain);
        double knobGain = gainDecibels <= gainDescriptor.Minimum + 0.01 ? 0.0 : Math.Pow(10.0, gainDecibels / 20.0);
        double sampleRate = Context.SampleRate;
        double detectorRelease = Math.Exp(-1.0 / (DetectorReleaseSeconds * sampleRate));

        // CV der Zeiten und des Cutoffs ändert sich langsam: einmal je Block auswerten (Mitte des Blocks).
        int middle = (firstSample + endSample) / 2;
        double attackSeconds = Math.Clamp(Parameter(_attack) * Math.Pow(2.0, attackCv[middle]), 0.5, 2_000.0) / 1_000.0;
        double releaseSeconds = Math.Clamp(Parameter(_release) * Math.Pow(2.0, releaseCv[middle]), 2.0, 10_000.0) / 1_000.0;
        double attackCoefficient = Math.Exp(-1.0 / (attackSeconds * sampleRate));
        double releaseCoefficient = Math.Exp(-1.0 / (releaseSeconds * sampleRate));
        double cutoffHz = Math.Clamp(Parameter(_cutoff) * Math.Pow(2.0, cutoffCv[middle]), 5.0, sampleRate * 0.45);
        double filterCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * cutoffHz / sampleRate);
        double levelDecibels = MinimumLevelDecibels;

        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            double inputLeft = left[sampleIndex];
            double inputRight = right[sampleIndex];

            // Seitenkette filtern (6 dB/Okt) und Spitzenwert erkennen (sofortiger Anstieg, kurzes Abklingen).
            double source = hasExternalSidechain ? sidechain[sampleIndex] : 0.5 * (inputLeft + inputRight);
            _filterState += filterCoefficient * (source - _filterState);
            double filtered = isHighPass ? source - _filterState : _filterState;
            double rectified = Math.Abs(filtered);
            _detector = rectified > _detector ? rectified : rectified + (detectorRelease * (_detector - rectified));
            levelDecibels = _detector > 1e-6 ? 20.0 * Math.Log10(_detector) : MinimumLevelDecibels;

            // Kennlinie, dann Attack/Release auf die Reduktion.
            double target = StaticReduction(levelDecibels, threshold, slope);
            double coefficient = target > _reductionDecibels ? attackCoefficient : releaseCoefficient;
            _reductionDecibels = target + (coefficient * (_reductionDecibels - target));
            envelope[sampleIndex] = Math.Min(RackVolts.GateHigh, _reductionDecibels * 0.5);
            if (isBypassed)
            {
                leftOut[sampleIndex] = inputLeft;
                rightOut[sampleIndex] = inputRight;
                continue;
            }

            double cvGain = hasGainCv ? Math.Max(0.0, gainCv[sampleIndex] / RackVolts.GateHigh) : 0.0;
            double amplitude = Math.Min(10.0, (knobGain + cvGain) * Math.Pow(10.0, -_reductionDecibels / 20.0));
            double outputLeft = inputLeft * amplitude;
            double outputRight = inputRight * amplitude;
            if (isWarm)
            {
                outputLeft = warm(outputLeft);
                outputRight = warm(outputRight);
            }

            leftOut[sampleIndex] = outputLeft;
            rightOut[sampleIndex] = outputRight;
        }

        Volatile.Write(ref _currentReductionDecibels, _reductionDecibels);
        Volatile.Write(ref _currentInputDecibels, levelDecibels);
    }

    // Röhrenartige Sättigung: weiche Begrenzung bei etwa ±6 V, die positive Halbwelle etwas früher (gerade Obertöne).
    private static double warm(double volts)
    {
        double scaled = volts / WarmVolts;
        double saturated = scaled >= 0.0 ? Math.Tanh(scaled * 1.15) / 1.15 : Math.Tanh(scaled * 0.9) / 0.9;
        return saturated * WarmVolts;
    }
}
