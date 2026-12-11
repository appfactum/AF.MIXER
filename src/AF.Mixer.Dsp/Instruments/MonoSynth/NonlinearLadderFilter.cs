namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>
/// Transistor-Ladder-Tiefpass von AF Mono: vier Stufen mit tanh-Kennlinie am Leiterfuß und in jeder Stufe
/// (Huovilainen-Modell), gelöst als Zero-Delay-Feedback-Struktur. Die Kennlinien werden pro Sample um den Zustand des
/// vorigen Samples linearisiert; dadurch bleibt das Filter auch bei Selbstoszillation stabil und stimmt bis in hohe
/// Lagen. Abgriff nach 1 bis 4 Stufen ergibt 6, 12, 18 oder 24 dB/Oktave. Wie beim Model D nimmt die Resonanz bei sehr
/// tiefer Grenzfrequenz leicht ab, damit Bässe mit Resonanz ihren Körper behalten.
/// </summary>
public sealed class NonlinearLadderFilter : IMonoFilterCore
{
    private const int StageCount = 4;
    private const double MaximumFeedback = 4.2;
    private const double ResonanceTaperStartHz = 150.0;
    private const double ResonanceTaperRangeHz = 110.0;
    private const double ResonanceTaperDepth = 0.3;


    // Leichte Unsymmetrie des Differenzverstärkers am Leiterfuß: gerade Obertöne, die Wärme gefahrener Moog-Filter.
    private const double InputAsymmetry = 0.08;

    /// <summary>
    /// Warme Drive-Stimmung (AF Mono): schwächerer Pegelausgleich des Drives und leichte Unsymmetrie am Eingang für
    /// gerade Obertöne. Aus (AF Wave) bleibt das Filter neutral wie bisher.
    /// </summary>
    public bool IsWarmDrive { get; set; }

    private readonly double[] _stageStates = new double[StageCount];
    private readonly double[] _stageOutputs = new double[StageCount];

    // Linearisierte Steilheit tanh(v)/v je Kennlinie: [0] Leiterfuß, [1..4] Stufen.
    private readonly double[] _slopes = [1.0, 1.0, 1.0, 1.0, 1.0];
    private double _sampleRate = 192_000.0;
    private double _warpedGain;
    private double _cutoffHz = 1_000.0;
    private double _resonanceTaper = 1.0;
    private double _averageSlope = 1.0;
    private double _slopeSmoothing = 0.002;

    /// <summary>Flankensteilheit.</summary>
    public LadderFilterSlope Slope { get; set; } = LadderFilterSlope.FourPole;

    /// <summary>
    /// Ausgleich des Bassverlusts bei Resonanz: der Eingang wird um (1 + Ausgleich · Rückkopplung) angehoben
    /// (0 = wie die Schaltung, 1 = voll ausgeglichen). Standard: Resonanz 80 % kostet knapp 6 dB Grundton.
    /// </summary>
    public double BassCompensation { get; set; } = 0.36;

    /// <summary>Bereitet das Filter auf eine (überabgetastete) Abtastrate vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _slopeSmoothing = 1.0 - Math.Exp(-1.0 / (0.004 * sampleRate));
        SetCutoff(_cutoffHz);
        Reset();
    }

    /// <summary>Löscht den inneren Zustand.</summary>
    public void Reset()
    {
        Array.Clear(_stageStates);
        Array.Clear(_stageOutputs);
        Array.Fill(_slopes, 1.0);
        _averageSlope = 1.0;
    }

    /// <summary>Setzt die Grenzfrequenz (einmal pro Ausgangssample genügt).</summary>
    public void SetCutoff(double cutoffHz)
    {
        double limited = Math.Clamp(double.IsFinite(cutoffHz) ? cutoffHz : 1_000.0, 8.0, Math.Min(22_000.0, _sampleRate * 0.45));
        _cutoffHz = limited;
        _warpedGain = FilterMath.FastTan(Math.PI * limited / _sampleRate);
        double taper = Math.Clamp((ResonanceTaperStartHz - limited) / ResonanceTaperRangeHz, 0.0, 1.0);
        _resonanceTaper = 1.0 - (ResonanceTaperDepth * taper);
    }

    /// <summary>Filtert ein Sample.</summary>
    /// <param name="inputSample">Eingangssignal (etwa ±1).</param>
    /// <param name="resonance">Resonanz 0 bis 1; ab etwa 0,95 schwingt das Filter selbst.</param>
    /// <param name="drive">Verstärkung vor dem Leiterfuß (1 = sauber, 4 = deutlich gesättigt).</param>
    public double Process(double inputSample, double resonance, double drive)
    {
        double feedback = Math.Clamp(resonance, 0.0, 1.05) * MaximumFeedback * _resonanceTaper;

        // Große Pegel senken die Steilheit der Stufen und damit ihre Polfrequenz; schwingt das Filter (fast) selbst,
        // würde es zu tief klingen. Nahe der Selbstoszillation wird das über die geglättete Steilheit ausgeglichen.
        double tuningWeight = Math.Clamp((feedback - 3.0) / 1.0, 0.0, 1.0);
        double gain = _warpedGain / (1.0 + ((_averageSlope - 1.0) * tuningWeight));
        double safeDrive = Math.Max(0.1, drive);
        // Unsymmetrie wächst mit dem Drive: bei Drive 1 bleibt das Filter sauber, ab Drive 2 wirkt sie voll.
        double driven = inputSample * safeDrive;
        double asymmetry = IsWarmDrive ? InputAsymmetry * Math.Clamp(safeDrive - 1.0, 0.0, 1.0) : 0.0;
        double input = (driven + (asymmetry * driven * driven / (1.0 + Math.Abs(driven)))) * (1.0 + (BassCompensation * feedback));

        // Jede Stufe: y = a·(Eingang) + c mit a = g·s(Eingang)/(1 + g·s(Ausgang)), c = Zustand/(1 + g·s(Ausgang)).
        double chainGain = 1.0;
        double chainOffset = 0.0;
        for (int stage = 0; stage < StageCount; stage++)
        {
            double denominator = 1.0 + (gain * _slopes[stage + 1]);
            double stageGain = gain * _slopes[stage] / denominator;
            chainOffset = (stageGain * chainOffset) + (_stageStates[stage] / denominator);
            chainGain *= stageGain;
        }

        double lastStage = ((chainGain * input) + chainOffset) / (1.0 + (feedback * chainGain));
        double ladderBase = input - (feedback * lastStage);

        double stageInput = ladderBase;
        for (int stage = 0; stage < StageCount; stage++)
        {
            double denominator = 1.0 + (gain * _slopes[stage + 1]);
            double stageOutput = ((gain * _slopes[stage] * stageInput) + _stageStates[stage]) / denominator;
            double integratorStep = stageOutput - _stageStates[stage];
            _stageStates[stage] = AudioMath.FlushTiny(stageOutput + integratorStep);
            _stageOutputs[stage] = stageOutput;
            stageInput = stageOutput;
        }

        _slopes[0] = TanhSlope(ladderBase);
        double slopeSum = 0.5 * _slopes[0];
        for (int stage = 0; stage < StageCount; stage++)
        {
            _slopes[stage + 1] = TanhSlope(_stageOutputs[stage]);
            slopeSum += _slopes[stage + 1];
        }

        _averageSlope += ((slopeSum / (StageCount + 0.5)) - _averageSlope) * _slopeSmoothing;

        double output = Slope switch
        {
            LadderFilterSlope.OnePole => _stageOutputs[0],
            LadderFilterSlope.TwoPole => _stageOutputs[1],
            LadderFilterSlope.ThreePole => _stageOutputs[2],
            _ => _stageOutputs[3],
        };
        // Pegelausgleich des Drives: neutral über die Wurzel, „warm“ nur über die vierte Wurzel – Übersteuern macht dann
        // wie beim echten Ladder dichter und lauter, statt nur zu verzerren.
        double driveCompensation = Math.Sqrt(Math.Max(1.0, safeDrive));
        if (IsWarmDrive)
        {
            driveCompensation = Math.Sqrt(driveCompensation);
        }

        return output / driveCompensation;
    }

    // tanh(v)/v: 1 bei kleinen Pegeln, kleiner bei großen – die Steilheit der Transistorkennlinie.
    private static double TanhSlope(double value)
        => Math.Abs(value) < 1e-5 ? 1.0 : AudioMath.FastTanh(value) / value;
}
