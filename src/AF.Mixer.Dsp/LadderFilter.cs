namespace AF.Mixer.Dsp;

/// <summary>Flankensteilheit des Ladder-Filters.</summary>
public enum LadderFilterSlope
{
    /// <summary>24 dB pro Oktave – der klassische, fette Vierpol-Tiefpass.</summary>
    FourPole,

    /// <summary>12 dB pro Oktave – offener, etwas heller.</summary>
    TwoPole,

    /// <summary>6 dB pro Oktave – sehr offen (nur AF Mono).</summary>
    OnePole,

    /// <summary>18 dB pro Oktave (nur AF Mono).</summary>
    ThreePole,
}

/// <summary>
/// Vierpoliger Transistor-Ladder-Tiefpass als Zero-Delay-Feedback-Modell (Topology-Preserving Transform).
/// Die Rückkopplung wird ohne Verzögerung um ein Sample aufgelöst; dadurch stimmen Grenzfrequenz und
/// Resonanz bis in hohe Lagen. Eine tanh-Sättigung am Eingang bildet das Verhalten der Differenzverstärker ab:
/// Bei hoher Resonanz und Drive wird der Klang rund und komprimiert statt digital zu kippen.
/// </summary>
public sealed class LadderFilter
{
    private const int StageCount = 4;
    private const double MaximumFeedback = 4.2;

    private readonly double[] _stageStates = new double[StageCount];
    private double _sampleRate = 48_000.0;
    private double _cachedCutoff = double.NaN;
    private double _cachedWarpedGain;
    private double _cachedDrive = double.NaN;
    private double _cachedDriveCompensation = 1.0;

    /// <summary>Flankensteilheit (Standard: 24 dB/Oktave).</summary>
    public LadderFilterSlope Slope { get; set; } = LadderFilterSlope.FourPole;

    /// <summary>
    /// Ausgleich des Bassverlusts bei hoher Resonanz (0 = wie das Original, 1 = voll ausgeglichen).
    /// </summary>
    public double BassCompensation { get; set; } = 0.35;

    /// <summary>Bereitet das Filter auf eine Abtastrate vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _cachedCutoff = double.NaN;
        Reset();
    }

    /// <summary>Löscht den inneren Zustand.</summary>
    public void Reset() => Array.Clear(_stageStates);

    /// <summary>
    /// Filtert ein Sample.
    /// </summary>
    /// <param name="inputSample">Eingangssignal.</param>
    /// <param name="cutoffFrequencyHz">Grenzfrequenz in Hz.</param>
    /// <param name="resonance">Resonanz 0 bis 1; ab etwa 0,95 schwingt das Filter selbst.</param>
    /// <param name="drive">Eingangsverstärkung vor der Sättigung (1 = sauber).</param>
    public double Process(double inputSample, double cutoffFrequencyHz, double resonance, double drive)
    {
        // Koeffizienten nur neu berechnen, wenn sich Frequenz oder Antrieb ändern (gehaltene Töne: fast nie).
        if (cutoffFrequencyHz != _cachedCutoff)
        {
            double limitedCutoff = Math.Clamp(cutoffFrequencyHz, 10.0, _sampleRate * 0.45);
            _cachedWarpedGain = Math.Tan(Math.PI * limitedCutoff / _sampleRate);
            _cachedCutoff = cutoffFrequencyHz;
        }

        if (drive != _cachedDrive)
        {
            _cachedDriveCompensation = 1.0 / Math.Max(1.0, Math.Sqrt(drive));
            _cachedDrive = drive;
        }

        double warpedGain = _cachedWarpedGain;
        double stageGain = warpedGain / (1.0 + warpedGain);
        double feedbackAmount = Math.Clamp(resonance, 0.0, 1.05) * MaximumFeedback;

        // Beitrag der gespeicherten Zustände zum Ausgang der vierten Stufe (lineare Schätzung).
        double stateContribution = 0.0;
        double stageGainPower = 1.0;
        for (int stageIndex = StageCount - 1; stageIndex >= 0; stageIndex--)
        {
            stateContribution += stageGainPower * _stageStates[stageIndex] / (1.0 + warpedGain);
            stageGainPower *= stageGain;
        }

        double stageGainToTheFourth = stageGainPower;
        double compensatedInput = inputSample * (1.0 + (BassCompensation * feedbackAmount * 0.25));
        double ladderInput = (compensatedInput - (feedbackAmount * stateContribution))
            / (1.0 + (feedbackAmount * stageGainToTheFourth));

        // Differenzverstärker am Fuß der Leiter: weiche Sättigung.
        double saturatedInput = AudioMath.SoftSaturate(ladderInput * drive) * _cachedDriveCompensation;

        double stageSignal = saturatedInput;
        double twoPoleOutput = 0.0;
        for (int stageIndex = 0; stageIndex < StageCount; stageIndex++)
        {
            double integratorInput = (stageSignal - _stageStates[stageIndex]) * stageGain;
            double stageOutput = integratorInput + _stageStates[stageIndex];
            _stageStates[stageIndex] = stageOutput + integratorInput;
            stageSignal = stageOutput;
            if (stageIndex == 1)
            {
                twoPoleOutput = stageOutput;
            }
        }

        return Slope == LadderFilterSlope.TwoPole ? twoPoleOutput : stageSignal;
    }
}
