namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>
/// Analoges Delay der Effektsektion (Eimerketten-Charakter): Wiederholungen werden dunkler und leicht gesättigt,
/// Ping-Pong zwischen links und rechts, weiche Änderung der Zeit. Der Speicher (2 s) entsteht erst, wenn das Delay
/// zum ersten Mal eingeschaltet wird.
/// </summary>
internal sealed class KeysDelay
{
    private const double MaximumSeconds = 2.0;
    private float[] _left = [];
    private float[] _right = [];
    private int _writeIndex;
    private double _sampleRate = 48_000.0;
    private double _currentDelay = -1.0;
    private double _leftTone;
    private double _rightTone;
    private double _leftLowCut;
    private double _rightLowCut;

    public bool IsAllocated => _left.Length > 0;

    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        if (IsAllocated)
        {
            _left = [];
            _right = [];
            Allocate();
        }
    }

    public void Allocate()
    {
        if (IsAllocated)
        {
            return;
        }

        int size = (int)(MaximumSeconds * _sampleRate) + 4;
        _left = new float[size];
        _right = new float[size];
        Reset();
    }

    public void Reset()
    {
        Array.Clear(_left);
        Array.Clear(_right);
        _writeIndex = 0;
        _leftTone = 0.0;
        _rightTone = 0.0;
        _leftLowCut = 0.0;
        _rightLowCut = 0.0;
        _currentDelay = -1.0;
    }

    public void Process(Span<float> left, Span<float> right, double delaySeconds, double feedback, double mix)
    {
        if (!IsAllocated)
        {
            return;
        }

        int size = _left.Length;
        double target = Math.Clamp(delaySeconds * _sampleRate, 4.0, size - 4.0);
        if (_currentDelay < 0.0)
        {
            _currentDelay = target;
        }

        double glide = 1.0 - Math.Exp(-1.0 / (0.08 * _sampleRate));
        double toneCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * 3_200.0 / _sampleRate);
        double lowCutCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * 160.0 / _sampleRate);
        double wet = Math.Clamp(mix, 0.0, 1.0);
        double dry = 1.0 - (0.5 * wet);
        double gain = Math.Clamp(feedback, 0.0, 0.9);
        for (int frame = 0; frame < left.Length; frame++)
        {
            _currentDelay += (target - _currentDelay) * glide;
            double read = _writeIndex - _currentDelay;
            if (read < 0.0)
            {
                read += size;
            }

            int index = (int)read;
            double fraction = read - index;
            int next = index + 1 == size ? 0 : index + 1;
            double echoLeft = _left[index] + (fraction * (_left[next] - _left[index]));
            double echoRight = _right[index] + (fraction * (_right[next] - _right[index]));

            // Eimerkette: Höhen weg, Tiefen schlank, sanft gesättigt; Ping-Pong über Kreuz.
            _leftTone += (echoLeft - _leftTone) * toneCoefficient;
            _rightTone += (echoRight - _rightTone) * toneCoefficient;
            _leftLowCut += (_leftTone - _leftLowCut) * lowCutCoefficient;
            _rightLowCut += (_rightTone - _rightLowCut) * lowCutCoefficient;
            double shapedLeft = AudioMath.FastTanh(_leftTone - _leftLowCut);
            double shapedRight = AudioMath.FastTanh(_rightTone - _rightLowCut);
            double input = 0.5 * (left[frame] + right[frame]);
            _left[_writeIndex] = (float)(input + (shapedRight * gain));
            _right[_writeIndex] = (float)(shapedLeft * gain);
            _writeIndex = _writeIndex + 1 == size ? 0 : _writeIndex + 1;
            left[frame] = (float)((left[frame] * dry) + (shapedLeft * wet));
            right[frame] = (float)((right[frame] * dry) + (shapedRight * wet));
        }

        _leftTone = AudioMath.FlushTiny(_leftTone);
        _rightTone = AudioMath.FlushTiny(_rightTone);
        _leftLowCut = AudioMath.FlushTiny(_leftLowCut);
        _rightLowCut = AudioMath.FlushTiny(_rightLowCut);
    }
}
