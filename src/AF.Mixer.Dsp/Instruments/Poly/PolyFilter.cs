namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Hauptfilter einer Stimme von AF Poly: vier gleiche Zero-Delay-Feedback-Tiefpässe mit Rückkopplung (24 dB/Oktave).
/// Die Rückkopplung wird für jedes Sample exakt (linear) gelöst; erst danach sättigt sie (OTA-Kennlinie). Kleine Pegel
/// verhalten sich dadurch wie das ideale Filter (Selbstoszillation genau auf der Grenzfrequenz), große Resonanz wird
/// weich begrenzt. Der Signalweg selbst bleibt ohne Drive linear und erzeugt so keine Spiegelfrequenzen; Drive
/// sättigt den Eingang. Die Koeffizienten werden je Abschnitt gesetzt (<see cref="SetCutoff"/>), damit 16 Stimmen mit
/// zweifacher Überabtastung bezahlbar bleiben. Die Modelle unterscheiden sich in Sättigung, Bass-Ausgleich und der
/// Sättigung der ersten Stufe; OTA 12 dB nimmt den Ausgang nach der zweiten Stufe (Jupiter-8). Das SEM ist ein
/// Zustandsvariablenfilter (12 dB) mit stufenlosem Modus Tiefpass → Bandpass → Hochpass → Kerbe.
/// </summary>
internal sealed class PolyFilter
{
    internal const double MaximumFeedback = 4.16;
    private const double SemMinimumDamping = 0.04;
    private const double OpenCutoffHz = 22_000.0;

    // Das SEM hat keinen Bassverlust durch Rückkopplung; so klingt es bei gleicher Einstellung etwa so laut wie die Kaskaden.
    private const double SemLevel = 0.6;

    private double _sampleRate = 96_000.0;
    private double _gain;
    private double _gain2;
    private double _gain3;
    private double _gain4;
    private double _beta;
    private double _feedback;
    private double _inverseDenominator = 1.0;
    private double _inputGain = 1.0;
    private bool _isAnalogDrive;
    private double _driveKnee;
    private double _driveCeiling;
    private double _asymmetry;
    private double _bassCompensationGain = 1.0;
    private double _outputGain = 1.0;
    private double _driveSaturation;
    private double _inverseDriveSaturation = 1.0;
    private double _saturation = 1.0;
    private double _inverseSaturation = 1.0;
    private double _bassCompensation;
    private double _stageSaturation;
    private double _inverseStageSaturation = 1.0;
    private double _state1;
    private double _state2;
    private double _state3;
    private double _state4;
    private bool _isTwoPole;
    private bool _isStateVariable;
    private double _damping = 2.0;
    private double _svfA1;
    private double _svfA2;
    private double _svfA3;
    private double _svfState1;
    private double _svfState2;
    private double _lowWeight = 1.0;
    private double _bandWeight;
    private double _highWeight;

    /// <summary>Bereitet auf die (überabgetastete) Rate vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        Reset();
    }

    /// <summary>Löscht den Zustand.</summary>
    public void Reset()
    {
        _state1 = 0.0;
        _state2 = 0.0;
        _state3 = 0.0;
        _state4 = 0.0;
        _svfState1 = 0.0;
        _svfState2 = 0.0;
    }

    /// <summary>Rückkopplung, ab der die Kaskade von selbst schwingt.</summary>
    internal const double SelfOscillationFeedback = 4.0;

    /// <summary>Das Filter schwingt bei der eingestellten Resonanz von selbst (Kaskaden, nicht das SEM).</summary>
    public bool IsSelfOscillating => !_isStateVariable && _feedback >= SelfOscillationFeedback;

    /// <summary>
    /// Stößt das Filter an: Ein analoges Filter schwingt bei voller Resonanz ständig, auch bei geschlossenem
    /// Verstärker – die Schwingung ist beim Anschlag sofort da. Nach einem Neustart der Stimme wäre der Zustand leer
    /// und der Ton müsste sich erst aus dem Nichts aufschaukeln (oder bliebe ohne Oszillator ganz aus).
    /// </summary>
    /// <param name="amount">Auslenkung der letzten Stufe, etwa die Größe der Schwingung.</param>
    public void Excite(double amount)
    {
        _state4 += amount;
        _state3 += amount * 0.5;
    }

    /// <summary>Stellt Modell und Eingangssättigung ein.</summary>
    /// <param name="type">Filtermodell.</param>
    /// <param name="drive">Eingangssättigung 0 … 1.</param>
    /// <param name="mode">Modus des SEM 0 … 3 (Tiefpass, Bandpass, Hochpass, Kerbe).</param>
    /// <param name="isAnalogDrive">
    /// Analoge Drive-Stimmung (P-5, JP-8, OB-X): Drive macht dichter und lauter (Ausgleich nur über die vierte Wurzel),
    /// sättigt weich mit Knick statt den Sägezahn zu plätten und gibt Curtis und SSM leichte gerade Obertöne. Aus
    /// (JU-60) bleibt das Filter wie kalibriert.
    /// </param>
    public void Configure(PolyFilterType type, double drive, double mode = 0.0, bool isAnalogDrive = false)
    {
        _isTwoPole = type == PolyFilterType.Ota12;
        _isStateVariable = type == PolyFilterType.Sem;
        ConfigureMode(Math.Clamp(double.IsFinite(mode) ? mode : 0.0, 0.0, 3.0));
        (double saturation, double bassCompensation, double stageSaturation) = type switch
        {
            PolyFilterType.Ssm => (1.6, 0.15, 0.7),
            PolyFilterType.Ota24 or PolyFilterType.Ota12 => (1.2, 0.0, 0.0),
            PolyFilterType.Sem => (0.8, 0.0, 0.0),
            _ => (0.9, 0.35, 0.0),
        };

        double safeDrive = Math.Clamp(double.IsFinite(drive) ? drive : 0.0, 0.0, 1.0);
        _inputGain = 1.0 + (3.0 * safeDrive);
        _outputGain = 1.0 / Math.Sqrt(_inputGain);
        _isAnalogDrive = isAnalogDrive;
        if (isAnalogDrive)
        {
            _outputGain = Math.Sqrt(_outputGain);
            _driveKnee = 1.6;
            _driveCeiling = 2.6;
            _asymmetry = type is PolyFilterType.Curtis or PolyFilterType.Ssm ? 0.06 * safeDrive : 0.0;
        }

        _driveSaturation = safeDrive > 0.0 ? 0.5 + safeDrive : 0.0;
        _inverseDriveSaturation = safeDrive > 0.0 ? 1.0 / _driveSaturation : 1.0;
        _saturation = saturation;
        _inverseSaturation = 1.0 / saturation;
        _bassCompensation = bassCompensation;
        _stageSaturation = stageSaturation;
        _inverseStageSaturation = stageSaturation > 0.0 ? 1.0 / stageSaturation : 1.0;
    }

    /// <summary>Setzt Grenzfrequenz und Resonanz (einmal je Abschnitt).</summary>
    public void SetCutoff(double cutoffHz, double resonance)
    {
        // Bis 22 kHz die schnelle Näherung; darüber (ganz offenes Filter, bis 36 kHz) der genaue Tangens.
        double g = cutoffHz <= OpenCutoffHz
            ? MonoSynth.FilterMath.WarpedGain(cutoffHz, _sampleRate)
            : Math.Tan(Math.PI * Math.Min(Math.Min(cutoffHz, PolyParameters.MaximumCutoffHz), _sampleRate * 0.45) / _sampleRate);
        double gain = g / (1.0 + g);
        _gain = gain;
        _gain2 = gain * gain;
        _gain3 = _gain2 * gain;
        _gain4 = _gain2 * _gain2;
        _beta = 1.0 - gain;
        double safeResonance = Math.Clamp(double.IsFinite(resonance) ? resonance : 0.0, 0.0, 1.0);
        _feedback = safeResonance * MaximumFeedback;
        _inverseDenominator = 1.0 / (1.0 + (_feedback * _gain4));
        _bassCompensationGain = 1.0 + (_bassCompensation * _feedback);
        if (_isStateVariable)
        {
            // Zustandsvariablenfilter (Topology-Preserving Transform): Dämpfung 2 … 0,04.
            _damping = 2.0 - ((2.0 - SemMinimumDamping) * safeResonance);
            _svfA1 = 1.0 / (1.0 + (g * (g + _damping)));
            _svfA2 = g * _svfA1;
            _svfA3 = g * _svfA2;
        }
    }

    /// <summary>Filtert ein Sample.</summary>
    public double Process(double inputSample)
    {
        double input = inputSample * _inputGain;
        if (_isAnalogDrive)
        {
            // Weicher Knick statt tanh über den ganzen Bereich: der Sägezahn bleibt ein Sägezahn, nur Spitzen sättigen.
            // Der Bass-Ausgleich der Resonanz liegt vor dem Knick: auch bei voller Resonanz bleibt der Eingang begrenzt.
            if (_asymmetry > 0.0)
            {
                input += _asymmetry * input * input / (1.0 + Math.Abs(input));
            }

            input = AudioMath.SoftKnee(input * _bassCompensationGain, _driveKnee, _driveCeiling);
        }
        else if (_driveSaturation > 0.0)
        {
            input = AudioMath.FastTanh(input * _driveSaturation) * _inverseDriveSaturation;
        }

        if (_isStateVariable)
        {
            return ProcessStateVariable(input) * _outputGain * SemLevel;
        }

        if (!_isAnalogDrive)
        {
            input *= 1.0 + (_bassCompensation * _feedback);
        }
        double gain = _gain;
        double state1 = _state1;
        double state2 = _state2;
        double state3 = _state3;
        double state4 = _state4;

        // Lineare Lösung der Rückkopplung (Ausgang der vierten Stufe ohne Verzögerung), dann die OTA-Kennlinie in der
        // Rückkopplung: begrenzt die Selbstoszillation und lässt laute Signale die Resonanz zusammendrücken.
        double sigma = _beta * ((_gain3 * state1) + (_gain2 * state2) + (gain * state3) + state4);
        double predicted = ((_gain4 * input) + sigma) * _inverseDenominator;
        double stageInput = input - (AudioMath.FastTanh(_feedback * predicted * _saturation) * _inverseSaturation);

        double step = (stageInput - state1) * gain;
        double output = step + state1;
        _state1 = output + step;
        if (_stageSaturation > 0.0)
        {
            output = AudioMath.FastTanh(output * _stageSaturation) * _inverseStageSaturation;
        }

        step = (output - state2) * gain;
        output = step + state2;
        _state2 = output + step;
        double secondStage = output;
        step = (output - state3) * gain;
        output = step + state3;
        _state3 = output + step;
        step = (output - state4) * gain;
        output = step + state4;
        _state4 = output + step;
        return (_isTwoPole ? secondStage : output) * _outputGain;
    }

    private double ProcessStateVariable(double input)
    {
        double state1 = _svfState1;
        double state2 = _svfState2;
        double v3 = input - state2;
        double band = (_svfA1 * state1) + (_svfA2 * v3);
        double low = state2 + (_svfA2 * state1) + (_svfA3 * v3);

        // Sanfte Begrenzung im Bandpass-Zweig: hohe Resonanz bleibt stabil und klingt wie das SEM etwas weicher.
        double limitedBand = band * _saturation > 1.5 || band * _saturation < -1.5
            ? AudioMath.FastTanh(band * _saturation) * _inverseSaturation
            : band;
        _svfState1 = (2.0 * limitedBand) - state1;
        _svfState2 = (2.0 * low) - state2;
        double high = input - (_damping * band) - low;
        return (_lowWeight * low) + (_bandWeight * band * _damping) + (_highWeight * high);
    }

    // Stufenloser Modus: 0 Tiefpass, 1 Bandpass, 2 Hochpass, 3 Kerbe (= Tiefpass + Hochpass).
    private void ConfigureMode(double mode)
    {
        if (mode <= 1.0)
        {
            _lowWeight = 1.0 - mode;
            _bandWeight = mode;
            _highWeight = 0.0;
        }
        else if (mode <= 2.0)
        {
            _lowWeight = 0.0;
            _bandWeight = 2.0 - mode;
            _highWeight = mode - 1.0;
        }
        else
        {
            _lowWeight = mode - 2.0;
            _bandWeight = 0.0;
            _highWeight = 1.0;
        }
    }

    /// <summary>Setzt winzige Zustände auf null (gegen Denormals, einmal je Abschnitt).</summary>
    public void FlushDenormals()
    {
        _svfState1 = AudioMath.FlushTiny(_svfState1);
        _svfState2 = AudioMath.FlushTiny(_svfState2);
        _state1 = AudioMath.FlushTiny(_state1);
        _state2 = AudioMath.FlushTiny(_state2);
        _state3 = AudioMath.FlushTiny(_state3);
        _state4 = AudioMath.FlushTiny(_state4);
    }
}
