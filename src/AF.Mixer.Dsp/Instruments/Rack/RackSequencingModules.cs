using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Clock im Songtempo: der Teiler wählt den Grundtakt (1/4 bis 1/32), dazu die doppelte und die viertel Rate. Gates mit
/// 50 % Länge, an die Stelle im Lied gebunden (bei laufender Wiedergabe) oder frei laufend.
/// </summary>
public sealed class RackClockProcessor : RackModuleProcessor
{
    /// <summary>Grundtakt je Teilerstellung in Schlägen.</summary>
    public static readonly double[] DivisionBeats = [1.0, 0.5, 0.25, 0.125];

    /// <summary>Beschriftung der Teilerstellungen.</summary>
    public static readonly string[] DivisionLabels = ["1/4", "1/8", "1/16", "1/32"];

    private readonly int _division;
    private readonly int _doubleOutput;
    private readonly int _baseOutput;
    private readonly int _quarterOutput;

    /// <summary>Erzeugt das Modul.</summary>
    public RackClockProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _division = ParameterIndex("division");
        _doubleOutput = OutputIndex("double");
        _baseOutput = OutputIndex("base");
        _quarterOutput = OutputIndex("quarter");
    }

    /// <summary>Tempo (für das LCD).</summary>
    public double Tempo => Context.Tempo;

    /// <inheritdoc />
    public override void Reset()
    {
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double pulseBeats = DivisionBeats[Math.Clamp((int)Parameter(_division), 0, DivisionBeats.Length - 1)];
        double[] doubled = Outputs[_doubleOutput];
        double[] baseRate = Outputs[_baseOutput];
        double[] quarter = Outputs[_quarterOutput];
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            double beat = Context.BeatAt(sampleIndex);
            doubled[sampleIndex] = gate(beat, pulseBeats * 0.5);
            baseRate[sampleIndex] = gate(beat, pulseBeats);
            quarter[sampleIndex] = gate(beat, pulseBeats * 4.0);
        }
    }

    // Offen in der ersten Hälfte jeder Periode.
    private static double gate(double beat, double periodBeats)
    {
        double cycles = beat / periodBeats;
        return cycles - Math.Floor(cycles) < 0.5 ? RackVolts.GateHigh : 0.0;
    }
}

/// <summary>
/// Sequenzer mit acht Schritten: Tonhöhe je Schritt in Halbtönen, Gate-Taste je Schritt, Länge, Richtung und Takt. Ohne
/// Kabel am Clock-Eingang läuft er im eingestellten Notenwert zum Songtempo. Im Betrieb „Taste“ läuft er nur, solange eine
/// Taste gehalten wird: ein neuer Anschlag startet bei Schritt 1, die gespielte Note transponiert die Folge (C4 =
/// unverändert) – so wird jede Sequenz spielbar wie ein Instrument. Gates sind halb so lang wie ein Schritt.
/// </summary>
public sealed class RackSequencerProcessor : RackModuleProcessor
{
    /// <summary>Zahl der Schritte.</summary>
    public const int StepCount = 8;

    /// <summary>Schrittlänge je Takt-Stellung in Schlägen.</summary>
    public static readonly double[] RateBeats = [0.5, 0.25, 0.125, 1.0 / 6.0, 1.0 / 3.0];

    /// <summary>Beschriftung der Takt-Stellungen.</summary>
    public static readonly string[] RateLabels = ["1/8", "1/16", "1/32", "1/16T", "1/8T"];

    private readonly int[] _steps = new int[StepCount];
    private readonly int[] _gates = new int[StepCount];
    private readonly int _length;
    private readonly int _direction;
    private readonly int _mode;
    private readonly int _rate;
    private readonly int _clockInput;
    private readonly int _resetInput;
    private readonly int _transposeInput;
    private readonly int _runInput;
    private readonly int _pitchOutput;
    private readonly int _gateOutput;
    private RackGateDetector _clock;
    private RackGateDetector _reset;
    private RackGateDetector _run;
    private int _currentStep = -1;
    private int _pendulumDirection = 1;
    private long _localSamples;
    private long _lastStepIndex = -1;
    private double _stepStartPosition;
    private double _transposeVolts;
    private uint _randomState = 0x9E37_79B9u;
    private bool _isStepGateOpen;

    /// <summary>Erzeugt das Modul.</summary>
    public RackSequencerProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        for (int step = 0; step < StepCount; step++)
        {
            _steps[step] = ParameterIndex("step" + (step + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            _gates[step] = ParameterIndex("gate" + (step + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        _length = ParameterIndex("length");
        _direction = ParameterIndex("direction");
        _mode = ParameterIndex("mode");
        _rate = ParameterIndex("rate");
        _clockInput = InputIndex("clock");
        _resetInput = InputIndex("reset");
        _transposeInput = InputIndex("transpose");
        _runInput = InputIndex("run");
        _pitchOutput = OutputIndex("pitch");
        _gateOutput = OutputIndex("gate");
    }

    /// <summary>Aktueller Schritt (0 bis 7, −1 = steht) für das LCD.</summary>
    public int CurrentStep => Volatile.Read(ref _currentStep);

    /// <inheritdoc />
    public override void Reset()
    {
        _clock.Reset();
        _reset.Reset();
        _run.Reset();
        _currentStep = -1;
        _pendulumDirection = 1;
        _localSamples = 0;
        _lastStepIndex = -1;
        _isStepGateOpen = false;
        _transposeVolts = 0.0;
        _randomState = 0x9E37_79B9u ^ ((uint)ModuleId * 2_246_822_519u);
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] clock = inputs.Buffers[_clockInput];
        double[] reset = inputs.Buffers[_resetInput];
        double[] transpose = inputs.Buffers[_transposeInput];
        double[] run = inputs.Buffers[_runInput];
        double[] pitch = Outputs[_pitchOutput];
        double[] gate = Outputs[_gateOutput];
        bool hasExternalClock = inputs.IsPatched(_clockInput);
        bool isKeyMode = Parameter(_mode) >= 0.5;
        double stepBeats = RateBeats[Math.Clamp((int)Parameter(_rate), 0, RateBeats.Length - 1)];
        double samplesPerStep = stepBeats / Context.BeatsPerSample;
        if (!isKeyMode && Context.IsRestart && firstSample == 0)
        {
            _currentStep = -1;
            _lastStepIndex = -1;
        }

        int currentStep = _currentStep;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            bool isRunning = true;
            if (isKeyMode)
            {
                bool wasRunning = _run.IsHigh;
                if (_run.Rising(run[sampleIndex]))
                {
                    // Neuer Anschlag: von vorn, eigener Takt ab jetzt.
                    currentStep = -1;
                    _pendulumDirection = 1;
                    _localSamples = 0;
                    _lastStepIndex = -1;
                }

                isRunning = _run.IsHigh;
                if (wasRunning || isRunning)
                {
                    _transposeVolts = transpose[sampleIndex];
                }
            }

            if (_reset.Rising(reset[sampleIndex]))
            {
                currentStep = -1;
                _pendulumDirection = 1;
                _lastStepIndex = -1;
            }

            bool stepGate;
            if (!isRunning)
            {
                stepGate = false;
            }
            else if (hasExternalClock)
            {
                if (_clock.Rising(clock[sampleIndex]) || currentStep < 0)
                {
                    currentStep = advance(currentStep);
                }

                stepGate = _clock.IsHigh;
            }
            else
            {
                // Eigener Takt: im Betrieb „Taste“ ab dem Anschlag, sonst an der Stelle im Lied (bzw. der freien Uhr).
                double position = isKeyMode ? _localSamples / samplesPerStep : Context.BeatAt(sampleIndex) / stepBeats;
                long stepIndex = (long)Math.Floor(position);
                if (stepIndex != _lastStepIndex)
                {
                    currentStep = advance(currentStep);
                    _lastStepIndex = stepIndex;
                    _stepStartPosition = stepIndex;
                }

                stepGate = position - _stepStartPosition < 0.5;
                _localSamples++;
            }

            int step = Math.Max(0, currentStep);
            _isStepGateOpen = stepGate && Parameter(_gates[step]) >= 0.5;
            gate[sampleIndex] = _isStepGateOpen ? RackVolts.GateHigh : 0.0;
            pitch[sampleIndex] = (Parameter(_steps[step]) / 12.0) + (isKeyMode ? _transposeVolts : 0.0);
        }

        Volatile.Write(ref _currentStep, currentStep);
    }

    /// <summary>Nächster Schritt nach Richtung und Länge.</summary>
    private int advance(int step)
    {
        int length = Math.Clamp((int)Parameter(_length) + 1, 1, StepCount);
        int direction = (int)Parameter(_direction);
        if (step < 0)
        {
            return direction == 1 ? length - 1 : 0;
        }

        switch (direction)
        {
            case 1:
                return step <= 0 ? length - 1 : step - 1;
            case 2:
                if (length == 1)
                {
                    return 0;
                }

                int next = step + _pendulumDirection;
                if (next >= length || next < 0)
                {
                    _pendulumDirection = -_pendulumDirection;
                    next = step + _pendulumDirection;
                }

                return Math.Clamp(next, 0, length - 1);
            case 3:
                _randomState ^= _randomState << 13;
                _randomState ^= _randomState >> 17;
                _randomState ^= _randomState << 5;
                return (int)(_randomState % (uint)length);
            default:
                return step + 1 >= length ? 0 : step + 1;
        }
    }
}

/// <summary>
/// Quantisierer: rundet eine Steuerspannung auf den nächsten Ton einer Tonleiter (1 V/Okt), mit Grundton und Transposition.
/// </summary>
public sealed class RackQuantizerProcessor : RackModuleProcessor
{
    /// <summary>Tonleitern als Bitmaske der zwölf Halbtöne (Bit 0 = Grundton).</summary>
    public static readonly int[] ScaleMasks =
    [
        0b1111_1111_1111, // chromatisch
        0b1010_1011_0101, // Dur
        0b0101_1010_1101, // Moll (natürlich)
        0b0010_1001_0101, // Pentatonik Dur
        0b0100_1010_1001, // Pentatonik Moll
        0b0110_1010_1101, // Dorisch
        0b0101_1010_1011, // Phrygisch
    ];

    private readonly int _transpose;
    private readonly int _scale;
    private readonly int _root;
    private readonly int _cvInput;
    private readonly int _pitchOutput;
    private int _currentSemitone = -1;

    /// <summary>Erzeugt das Modul.</summary>
    public RackQuantizerProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _transpose = ParameterIndex("transpose");
        _scale = ParameterIndex("scale");
        _root = ParameterIndex("root");
        _cvInput = InputIndex("cv");
        _pitchOutput = OutputIndex("pitch");
    }

    /// <summary>Zuletzt ausgegebener Halbton (0 bis 11, −1 = keiner) für das LCD.</summary>
    public int CurrentSemitone => Volatile.Read(ref _currentSemitone);

    /// <summary>Rundet eine Note (in Halbtönen ab C4) auf den nächsten Ton der Tonleiter.</summary>
    public static int Quantize(double semitones, int scaleMask, int root)
    {
        int nearest = (int)Math.Round(semitones);
        if (scaleMask == 0)
        {
            return nearest;
        }

        for (int distance = 0; distance <= 6; distance++)
        {
            foreach (int candidate in (ReadOnlySpan<int>)[nearest - distance, nearest + distance])
            {
                int pitchClass = (((candidate - root) % 12) + 12) % 12;
                if ((scaleMask & (1 << pitchClass)) != 0)
                {
                    return candidate;
                }
            }
        }

        return nearest;
    }

    /// <inheritdoc />
    public override void Reset() => _currentSemitone = -1;

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] cv = inputs.Buffers[_cvInput];
        double[] pitch = Outputs[_pitchOutput];
        int mask = ScaleMasks[Math.Clamp((int)Parameter(_scale), 0, ScaleMasks.Length - 1)];
        int root = (int)Parameter(_root);
        int transpose = (int)Parameter(_transpose);
        int semitone = 0;
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            semitone = Quantize(cv[sampleIndex] * 12.0, mask, root) + transpose;
            pitch[sampleIndex] = semitone / 12.0;
        }

        Volatile.Write(ref _currentSemitone, ((semitone % 12) + 12) % 12);
    }
}

/// <summary>Sample &amp; Hold: hält bei jeder steigenden Flanke den Eingang fest (ohne Kabel internes weißes Rauschen ±5 V).</summary>
public sealed class RackSampleHoldProcessor : RackModuleProcessor
{
    private ColoredNoise _noise = new(1) { Color = NoiseColor.White };
    private readonly int _signalInput;
    private readonly int _triggerInput;
    private RackGateDetector _trigger;
    private double _held;

    /// <summary>Erzeugt das Modul.</summary>
    public RackSampleHoldProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        _signalInput = InputIndex("signal");
        _triggerInput = InputIndex("trigger");
    }

    /// <inheritdoc />
    public override void Reset()
    {
        _trigger.Reset();
        _held = 0.0;
    }

    /// <inheritdoc />
    protected override void OnPrepare() => _noise = new ColoredNoise(((uint)ModuleId + 7u) * 747_796_405u) { Color = NoiseColor.White };

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] signal = inputs.Buffers[_signalInput];
        double[] trigger = inputs.Buffers[_triggerInput];
        double[] output = Outputs[0];
        bool hasSignal = inputs.IsPatched(_signalInput);
        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            double noise = _noise.Next();
            if (_trigger.Rising(trigger[sampleIndex]))
            {
                _held = hasSignal ? signal[sampleIndex] : Math.Clamp(noise * 2.0, -1.0, 1.0) * RackVolts.AudioPeak;
            }

            output[sampleIndex] = _held;
        }
    }
}
