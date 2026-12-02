namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>
/// Mitschwingende Saiten des Flügels: je Taste (A0 … C8) ein Kammfilter auf die Saitenfrequenz – er nimmt alle
/// Teiltöne auf, die zu dieser Saite passen. Frei (ungedämpft) sind die Saiten gehaltener Tasten (Saitenresonanz),
/// bei getretenem Haltepedal alle (Dämpferresonanz, mit Halbpedal stufenlos) und die obersten Töne ohne Dämpfer
/// (Duplex-Skala/Aliquot). Gedämpfte Saiten klingen schnell aus und werden dann nicht mehr gerechnet.
/// Eingang ist der trockene Klang der Schicht; Saiten, die gerade selbst angeschlagen klingen, nehmen nichts auf.
/// </summary>
internal sealed class KeysResonanceBank
{
    private const int CombCount = KeysParameters.KeyCount;
    private const float InputGain = 0.012f;

    private readonly float[][] _buffers = new float[CombCount][];
    private readonly int[] _writeIndices = new int[CombCount];
    private readonly double[] _delays = new double[CombCount];
    private readonly float[] _gains = new float[CombCount];
    private readonly float[] _targetGains = new float[CombCount];
    private readonly float[] _outputLevels = new float[CombCount];
    private readonly float[] _targetOutputLevels = new float[CombCount];
    private readonly float[] _lowPassStates = new float[CombCount];
    private readonly float[] _inputGains = new float[CombCount];
    private readonly float[] _energies = new float[CombCount];
    private readonly float[] _leftPans = new float[CombCount];
    private readonly float[] _rightPans = new float[CombCount];
    private readonly double[] _undampedSeconds = new double[CombCount];
    private double _sampleRate = 48_000.0;
    private bool _isPrepared;

    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;

        // Jede Saite bekommt genau so viel Puffer, wie ihre Periode (gespreizt, mit Kammertonspielraum) braucht.
        for (int index = 0; index < CombCount; index++)
        {
            double lowestFrequency = 415.0 * Math.Pow(2.0, (KeysParameters.FirstKey + index - 69 - 0.6) / 12.0);
            _buffers[index] = new float[(int)(sampleRate / lowestFrequency) + 8];
        }

        _isPrepared = true;
        Reset();
    }

    public void Reset()
    {
        foreach (float[] buffer in _buffers)
        {
            if (buffer is not null)
            {
                Array.Clear(buffer);
            }
        }

        Array.Clear(_energies);
        Array.Clear(_writeIndices);
        Array.Clear(_lowPassStates);
        Array.Clear(_gains);
        Array.Clear(_outputLevels);
    }

    /// <summary>Stimmt die Saiten (Frequenzen der Tasten 21 … 108) und ihre Nachhallzeit (ohne Speicheranlage).</summary>
    public void Tune(ReadOnlySpan<double> frequenciesHz, double decayFactor, double stereoWidth)
    {
        if (!_isPrepared)
        {
            return;
        }

        for (int index = 0; index < CombCount; index++)
        {
            int note = KeysParameters.FirstKey + index;
            double frequency = Math.Max(20.0, frequenciesHz[note]);
            _delays[index] = Math.Clamp(_sampleRate / frequency, 2.0, _buffers[index].Length - 3);
            _undampedSeconds[index] = Math.Clamp(12.0 * Math.Pow(2.0, -(note - 21) / 22.0), 0.8, 12.0) * decayFactor;
            double pan = Math.Clamp((note - 64) / 44.0, -1.0, 1.0) * stereoWidth;
            _leftPans[index] = (float)(Math.Cos((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0));
            _rightPans[index] = (float)(Math.Sin((pan + 1.0) * Math.PI / 4.0) * Math.Sqrt(2.0));
        }
    }

    /// <summary>
    /// Zustand einer Saite für den nächsten Block: frei 0 … 1 (1 = ungedämpft), Ausgangspegel, ob sie selbst klingt.
    /// </summary>
    public void SetString(int keyIndex, double freedom, double outputLevel, bool isSounding)
    {
        double frequency = _sampleRate / _delays[keyIndex];
        double decay = Math.Exp(Math.Log(0.08) + ((Math.Log(_undampedSeconds[keyIndex]) - Math.Log(0.08)) * Math.Clamp(freedom, 0.0, 1.0)));
        _targetGains[keyIndex] = (float)Math.Pow(10.0, -3.0 / (decay * frequency));
        _targetOutputLevels[keyIndex] = (float)outputLevel;
        _inputGains[keyIndex] = isSounding || freedom < 0.05 ? 0f : InputGain;
    }

    /// <summary>Verarbeitet einen Block: Eingang (Mono) → mitschwingende Saiten, addiert auf Stereo.</summary>
    public void Process(ReadOnlySpan<float> input, Span<float> left, Span<float> right)
    {
        int length = input.Length;
        for (int index = 0; index < CombCount; index++)
        {
            float targetGain = _targetGains[index];
            float inputGain = _inputGains[index];
            if (_energies[index] < 1e-9f && inputGain == 0f)
            {
                _gains[index] = targetGain;
                _outputLevels[index] = _targetOutputLevels[index];
                continue;
            }

            float[] buffer = _buffers[index];
            int size = buffer.Length;
            int writeIndex = _writeIndices[index];
            double delay = _delays[index];
            int integer = (int)delay;
            float fraction = (float)(delay - integer);
            float gain = _gains[index];
            float gainStep = (targetGain - gain) / length;
            float level = _outputLevels[index];
            float levelStep = (_targetOutputLevels[index] - level) / length;
            float lowPass = _lowPassStates[index];
            float leftPan = _leftPans[index];
            float rightPan = _rightPans[index];
            float energy = 0f;
            for (int frame = 0; frame < length; frame++)
            {
                int read = writeIndex - integer;
                if (read < 0)
                {
                    read += size;
                }

                int previous = read == 0 ? size - 1 : read - 1;
                float delayed = buffer[read] + (fraction * (buffer[previous] - buffer[read]));

                // Leichter Tiefpass in der Schleife: hohe Teiltöne klingen kürzer mit.
                lowPass += 0.55f * (delayed - lowPass);
                float value = (gain * lowPass) + (input[frame] * inputGain);
                buffer[writeIndex] = value;
                writeIndex++;
                if (writeIndex == size)
                {
                    writeIndex = 0;
                }
                float output = value * level;
                left[frame] += output * leftPan;
                right[frame] += output * rightPan;
                energy += value * value;
                gain += gainStep;
                level += levelStep;
            }

            _writeIndices[index] = writeIndex;
            _gains[index] = targetGain;
            _outputLevels[index] = _targetOutputLevels[index];
            _lowPassStates[index] = Math.Abs(lowPass) < 1e-20f ? 0f : lowPass;
            _energies[index] = energy / length;
            if (_energies[index] < 1e-9f && inputGain == 0f)
            {
                Array.Clear(buffer);
                _lowPassStates[index] = 0f;
            }
        }
    }
}

/// <summary>Vierstufiger Phaser (wie im analogen Effektteil klassischer E-Pianos): Allpässe, Sinus-LFO, Rückkopplung.</summary>
internal sealed class KeysPhaser
{
    private const int StageCount = 4;
    private readonly float[] _leftStates = new float[StageCount];
    private readonly float[] _rightStates = new float[StageCount];
    private double _phase;
    private double _sampleRate = 48_000.0;
    private float _leftFeedback;
    private float _rightFeedback;
    private float _leftCoefficient;
    private float _rightCoefficient;

    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        Reset();
    }

    public void Reset()
    {
        Array.Clear(_leftStates);
        Array.Clear(_rightStates);
        _leftFeedback = 0f;
        _rightFeedback = 0f;
    }

    public void Process(Span<float> left, Span<float> right, double rateHz, double depth, double mix)
    {
        double increment = rateHz / _sampleRate;
        float wet = (float)Math.Clamp(mix, 0.0, 1.0);
        float dry = 1f - (wet * 0.5f);
        const float feedback = 0.45f;
        for (int frame = 0; frame < left.Length; frame++)
        {
            _phase += increment;
            if (_phase >= 1.0)
            {
                _phase -= 1.0;
            }

            // Sweep 200 Hz … 200·2^(4,5·Tiefe) Hz; rechts um 90° versetzt (Stereo-Breite). Alle 16 Samples neu.
            if ((frame & 15) == 0)
            {
                double leftSweep = 0.5 + (0.5 * SineTable.Lookup(_phase));
                double rightSweep = 0.5 + (0.5 * SineTable.Lookup(_phase + 0.25 - Math.Floor(_phase + 0.25)));
                _leftCoefficient = Coefficient(200.0 * Math.Pow(2.0, 4.5 * depth * leftSweep));
                _rightCoefficient = Coefficient(200.0 * Math.Pow(2.0, 4.5 * depth * rightSweep));
            }

            float leftCoefficient = _leftCoefficient;
            float rightCoefficient = _rightCoefficient;
            float inputLeft = left[frame];
            float inputRight = right[frame];
            float leftValue = AllPassChain(inputLeft + (_leftFeedback * feedback), leftCoefficient, _leftStates);
            float rightValue = AllPassChain(inputRight + (_rightFeedback * feedback), rightCoefficient, _rightStates);
            _leftFeedback = leftValue;
            _rightFeedback = rightValue;
            left[frame] = (inputLeft * dry) + (leftValue * wet * 0.5f);
            right[frame] = (inputRight * dry) + (rightValue * wet * 0.5f);
        }

        if (Math.Abs(_leftFeedback) < 1e-20f)
        {
            _leftFeedback = 0f;
        }

        if (Math.Abs(_rightFeedback) < 1e-20f)
        {
            _rightFeedback = 0f;
        }
    }

    private float Coefficient(double frequencyHz)
    {
        double tangent = Math.Tan(Math.PI * Math.Min(frequencyHz, _sampleRate * 0.45) / _sampleRate);
        return (float)((tangent - 1.0) / (tangent + 1.0));
    }

    private static float AllPassChain(float input, float coefficient, float[] states)
    {
        float value = input;
        for (int stage = 0; stage < StageCount; stage++)
        {
            float output = (coefficient * value) + states[stage];
            states[stage] = value - (coefficient * output);
            value = output;
        }

        return value;
    }
}
