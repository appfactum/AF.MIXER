namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Matrix-Sequenzer: vier Reihen (A–D) zu 16 Schritten mit Tonhöhe und Gate. Takt, Länge, Richtung und Betrieb wie beim
/// Sequenzer mit acht Schritten. Welche Reihe spielt, bestimmt der Reihen-Modus:
/// <list type="bullet">
/// <item>Manuell: die gewählte Reihe – ein Wechsel gilt ab dem Ende der laufenden Reihe, damit nichts stolpert.</item>
/// <item>Kette A–B, A–C, A–D: nach jedem Durchlauf die nächste Reihe der Kette.</item>
/// <item>CV: der Eingang „Reihe“ wählt (0–10 V in vier Stufen), übernommen bei jedem Schritt.</item>
/// <item>Taste: die Oktave der gespielten Taste wählt die Reihe (C4 = A, C5 = B, …); transponiert wird dann nur
/// innerhalb der Oktave.</item>
/// </list>
/// Ein Trigger an „Weiter“ springt sofort zur nächsten Reihe; „Ende“ gibt am Ende jedes Durchlaufs einen Trigger.
/// </summary>
public sealed class RackMatrixSequencerProcessor : RackModuleProcessor, IRackRowSource
{
    /// <summary>Zahl der Reihen.</summary>
    public const int RowCount = 4;

    /// <summary>Schritte je Reihe.</summary>
    public const int StepCount = 16;

    private const int ManualMode = 0;
    private const int ChainToBMode = 1;
    private const int ChainToDMode = 3;
    private const int CvMode = 4;
    private const int KeyRowMode = 5;

    private readonly int[,] _steps = new int[RowCount, StepCount];
    private readonly int[,] _gates = new int[RowCount, StepCount];
    private readonly int _editRow;
    private readonly int _rowMode;
    private readonly int _length;
    private readonly int _direction;
    private readonly int _mode;
    private readonly int _rate;
    private readonly int _clockInput;
    private readonly int _resetInput;
    private readonly int _rowInput;
    private readonly int _nextInput;
    private readonly int _transposeInput;
    private readonly int _runInput;
    private readonly int _pitchOutput;
    private readonly int _gateOutput;
    private readonly int _endOutput;
    private RackGateDetector _clock;
    private RackGateDetector _reset;
    private RackGateDetector _next;
    private RackGateDetector _run;
    private int _currentStep = -1;
    private int _currentRow;
    private int _lastManualRow;
    private int _pendingRow = -1;
    private int _pendulumDirection = 1;
    private int _stepsInPass;
    private long _localSamples;
    private long _lastStepIndex = -1;
    private double _stepStartPosition;
    private double _transposeVolts;
    private int _endSamples;
    private uint _randomState = 0x9E37_79B9u;

    /// <summary>Erzeugt das Modul.</summary>
    public RackMatrixSequencerProcessor(RackModuleDescriptor descriptor)
        : base(descriptor)
    {
        for (int row = 0; row < RowCount; row++)
        {
            for (int step = 0; step < StepCount; step++)
            {
                string suffix = RowLetter(row) + (step + 1).ToString(CultureInfo.InvariantCulture);
                _steps[row, step] = ParameterIndex("step" + suffix);
                _gates[row, step] = ParameterIndex("gate" + suffix);
            }
        }

        _editRow = ParameterIndex("editRow");
        _rowMode = ParameterIndex("rowMode");
        _length = ParameterIndex("length");
        _direction = ParameterIndex("direction");
        _mode = ParameterIndex("mode");
        _rate = ParameterIndex("rate");
        _clockInput = InputIndex("clock");
        _resetInput = InputIndex("reset");
        _rowInput = InputIndex("row");
        _nextInput = InputIndex("next");
        _transposeInput = InputIndex("transpose");
        _runInput = InputIndex("run");
        _pitchOutput = OutputIndex("pitch");
        _gateOutput = OutputIndex("gate");
        _endOutput = OutputIndex("end");
    }

    /// <summary>Spielende Reihe (0 = A).</summary>
    public int CurrentRow => Volatile.Read(ref _currentRow);

    /// <summary>Laufender Schritt (0 bis 15, −1 = steht).</summary>
    public int CurrentStep => Volatile.Read(ref _currentStep);

    /// <summary>Buchstabe einer Reihe („A“ …).</summary>
    public static string RowLetter(int row) => ((char)('A' + row)).ToString();

    /// <inheritdoc />
    public override void Reset()
    {
        _clock.Reset();
        _reset.Reset();
        _next.Reset();
        _run.Reset();
        _currentStep = -1;
        _currentRow = (int)ParameterTarget(_editRow);
        _lastManualRow = _currentRow;
        _pendingRow = -1;
        _pendulumDirection = 1;
        _stepsInPass = 0;
        _localSamples = 0;
        _lastStepIndex = -1;
        _transposeVolts = 0.0;
        _endSamples = 0;
        _randomState = 0x9E37_79B9u ^ ((uint)ModuleId * 2_246_822_519u);
    }

    /// <inheritdoc />
    protected override void OnBlockStart()
    {
        // Manuell: eine neue Wahl gilt ab dem Ende der laufenden Reihe (steht der Sequenzer, sofort).
        int chosen = (int)Parameter(_editRow);
        if ((int)Parameter(_rowMode) == ManualMode && chosen != _lastManualRow)
        {
            _lastManualRow = chosen;
            if (_currentStep < 0)
            {
                _currentRow = chosen;
            }
            else
            {
                _pendingRow = chosen;
            }
        }
    }

    /// <inheritdoc />
    public override void Process(in RackInputs inputs, int firstSample, int endSample)
    {
        double[] clock = inputs.Buffers[_clockInput];
        double[] reset = inputs.Buffers[_resetInput];
        double[] rowCv = inputs.Buffers[_rowInput];
        double[] next = inputs.Buffers[_nextInput];
        double[] transpose = inputs.Buffers[_transposeInput];
        double[] run = inputs.Buffers[_runInput];
        double[] pitch = Outputs[_pitchOutput];
        double[] gate = Outputs[_gateOutput];
        double[] end = Outputs[_endOutput];
        bool hasExternalClock = inputs.IsPatched(_clockInput);
        bool isKeyMode = Parameter(_mode) >= 0.5;
        int rowMode = (int)Parameter(_rowMode);
        double stepBeats = RackSequencerProcessor.RateBeats[Math.Clamp((int)Parameter(_rate), 0, RackSequencerProcessor.RateBeats.Length - 1)];
        double samplesPerStep = stepBeats / Context.BeatsPerSample;
        int triggerLength = Math.Max(1, (int)(RackVolts.TriggerSeconds * Context.SampleRate));
        if (!isKeyMode && Context.IsRestart && firstSample == 0)
        {
            restart(rowMode);
        }

        for (int sampleIndex = firstSample; sampleIndex < endSample; sampleIndex++)
        {
            bool isRunning = true;
            if (isKeyMode)
            {
                bool wasRunning = _run.IsHigh;
                if (_run.Rising(run[sampleIndex]))
                {
                    // Neuer Anschlag: von vorn, eigener Takt ab jetzt.
                    restart(rowMode);
                    _localSamples = 0;
                }

                isRunning = _run.IsHigh;
                if (wasRunning || isRunning)
                {
                    _transposeVolts = transpose[sampleIndex];
                }
            }

            if (_reset.Rising(reset[sampleIndex]))
            {
                restart(rowMode);
            }

            if (_next.Rising(next[sampleIndex]))
            {
                _currentRow = (_currentRow + 1) % RowCount;
                _pendingRow = -1;
            }

            bool stepGate;
            if (!isRunning)
            {
                stepGate = false;
            }
            else if (hasExternalClock)
            {
                if (_clock.Rising(clock[sampleIndex]) || _currentStep < 0)
                {
                    advance(rowMode, rowCv[sampleIndex], triggerLength);
                }

                stepGate = _clock.IsHigh;
            }
            else
            {
                double position = isKeyMode ? _localSamples / samplesPerStep : Context.BeatAt(sampleIndex) / stepBeats;
                long stepIndex = (long)Math.Floor(position);
                if (stepIndex != _lastStepIndex)
                {
                    advance(rowMode, rowCv[sampleIndex], triggerLength);
                    _lastStepIndex = stepIndex;
                    _stepStartPosition = stepIndex;
                }

                stepGate = position - _stepStartPosition < 0.5;
                _localSamples++;
            }

            int step = Math.Max(0, _currentStep);
            int row = _currentRow;
            gate[sampleIndex] = stepGate && Parameter(_gates[row, step]) >= 0.5 ? RackVolts.GateHigh : 0.0;
            double transposeVolts = 0.0;
            if (isKeyMode)
            {
                // Taste wählt die Reihe: transponiert wird nur innerhalb der Oktave.
                transposeVolts = rowMode == KeyRowMode ? _transposeVolts - Math.Floor(_transposeVolts) : _transposeVolts;
            }

            pitch[sampleIndex] = (Parameter(_steps[row, step]) / 12.0) + transposeVolts;
            end[sampleIndex] = _endSamples > 0 ? RackVolts.GateHigh : 0.0;
            if (_endSamples > 0)
            {
                _endSamples--;
            }
        }
    }

    // Von vorn: erster Schritt; die Kette beginnt bei A, sonst bleibt die Reihe.
    private void restart(int rowMode)
    {
        _currentStep = -1;
        _lastStepIndex = -1;
        _pendulumDirection = 1;
        _stepsInPass = 0;
        if (rowMode is >= ChainToBMode and <= ChainToDMode)
        {
            _currentRow = 0;
        }
        else if (rowMode == ManualMode)
        {
            _currentRow = (int)Parameter(_editRow);
            _pendingRow = -1;
        }
        else if (rowMode == KeyRowMode)
        {
            _currentRow = keyRow();
        }
    }

    // Reihe aus der Oktave der gespielten Taste (C4 = A, C5 = B, C6 = C, C7 = D, darunter reihum).
    private int keyRow() => (((int)Math.Floor(_transposeVolts) % RowCount) + RowCount) % RowCount;

    // Nächster Schritt; am Ende eines Durchlaufs Reihenwechsel nach dem Modus und Trigger an „Ende“.
    private void advance(int rowMode, double rowVolts, int triggerLength)
    {
        int length = Math.Clamp((int)Parameter(_length) + 1, 1, StepCount);
        int direction = (int)Parameter(_direction);
        bool isFirst = _currentStep < 0;
        _currentStep = nextStep(_currentStep, length, direction);
        _stepsInPass++;
        bool isPassEnd = !isFirst && _stepsInPass > length;
        if (isPassEnd)
        {
            _stepsInPass = 1;
            _endSamples = triggerLength;
            if (_pendingRow >= 0)
            {
                _currentRow = _pendingRow;
                _pendingRow = -1;
            }
            else if (rowMode is >= ChainToBMode and <= ChainToDMode)
            {
                int chainLength = rowMode + 1;
                _currentRow = (_currentRow + 1) % chainLength;
            }
        }

        if (rowMode == CvMode)
        {
            _currentRow = Math.Clamp((int)Math.Floor(rowVolts / 2.5), 0, RowCount - 1);
        }
        else if (rowMode == KeyRowMode)
        {
            _currentRow = keyRow();
        }
    }

    // Schritt nach Richtung (vorwärts, rückwärts, Pendel, Zufall).
    private int nextStep(int step, int length, int direction)
    {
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
