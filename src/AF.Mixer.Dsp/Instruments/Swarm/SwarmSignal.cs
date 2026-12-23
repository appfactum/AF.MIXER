namespace AF.Mixer.Dsp.Instruments.Swarm;

/// <summary>Zustand einer Stimme für die Bühne: was man sieht, ist genau das, was klingt.</summary>
/// <param name="Pitch">Tonhöhe als MIDI-Note mit Bruchteil.</param>
/// <param name="Pan">Stereoposition −1 … +1.</param>
/// <param name="Level">Pegel 0 … 1 (1 = lauteste mögliche Stimme).</param>
/// <param name="TargetPitch">Zielton.</param>
/// <param name="Layer">Schicht (0 = Tief, 1 = Mitte, 2 = Hoch).</param>
public readonly record struct SwarmVoiceState(float Pitch, float Pan, float Level, float TargetPitch, int Layer);

/// <summary>Stereo-Zustandsfilter (Topologie-erhaltend, 12 dB/Oktave) mit Tiefpass- und Bandpass-Ausgang.</summary>
internal struct SwarmFilter
{
    private float _leftBand;
    private float _leftLow;
    private float _rightBand;
    private float _rightLow;
    private float _gain;
    private float _damping;
    private float _scale;

    /// <summary>Setzt Frequenz und Güte.</summary>
    public void Configure(double frequencyHz, double quality, double sampleRate)
    {
        double limited = Math.Clamp(frequencyHz, 10.0, sampleRate * 0.45);
        double gain = Math.Tan(Math.PI * limited / sampleRate);
        double damping = 1.0 / Math.Max(0.1, quality);
        _gain = (float)gain;
        _damping = (float)damping;
        _scale = (float)(1.0 / (1.0 + (gain * (gain + damping))));
    }

    /// <summary>Tiefpass an Ort und Stelle.</summary>
    public void LowPass(Span<float> left, Span<float> right)
    {
        for (int frame = 0; frame < left.Length; frame++)
        {
            step(left[frame], ref _leftBand, ref _leftLow, out left[frame]);
            step(right[frame], ref _rightBand, ref _rightLow, out right[frame]);
        }
    }

    /// <summary>Bandpass (Spitze 1), mit <paramref name="level"/> gewichtet zum Ziel addiert.</summary>
    public void AddBandPass(ReadOnlySpan<float> left, ReadOnlySpan<float> right, Span<float> targetLeft, Span<float> targetRight, float level)
    {
        float weight = level * _damping;
        for (int frame = 0; frame < left.Length; frame++)
        {
            targetLeft[frame] += weight * step(left[frame], ref _leftBand, ref _leftLow, out _);
            targetRight[frame] += weight * step(right[frame], ref _rightBand, ref _rightLow, out _);
        }
    }

    /// <summary>Löscht den Zustand.</summary>
    public void Reset() => _leftBand = _leftLow = _rightBand = _rightLow = 0f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private readonly float step(float input, ref float bandState, ref float lowState, out float low)
    {
        float high = (input - ((_gain + _damping) * bandState) - lowState) * _scale;
        float band = (_gain * high) + bandState;
        bandState = (_gain * high) + band;
        low = (_gain * band) + lowState;
        lowState = (_gain * band) + low;
        return band;
    }
}

/// <summary>
/// Sättigung mit doppelter Abtastrate: Halbband-Interpolation, tanh, Halbband-Dezimierung – der Regler Druck bleibt
/// dadurch auch bei voller Stellung frei von Spiegeltönen.
/// </summary>
internal sealed class SwarmSaturator
{
    private const int HistoryLength = 16;
    private static readonly double[] s_interpolation = createInterpolation();

    private readonly double[] _history = new double[HistoryLength * 2];
    private readonly HalfBandDecimator _decimator = new(31, 8.0);
    private int _writeIndex;

    /// <summary>Ein Sample sättigen (Eingang bereits verstärkt).</summary>
    public double Process(double input)
    {
        _history[_writeIndex] = input;
        _history[_writeIndex + HistoryLength] = input;
        _writeIndex = (_writeIndex + 1) & (HistoryLength - 1);
        double between = 0.0;
        for (int tap = 0; tap < HistoryLength; tap++)
        {
            between += _history[_writeIndex + tap] * s_interpolation[tap];
        }

        // Der ältere der beiden mittleren Werte liegt zeitlich genau vor dem Zwischenwert.
        double direct = _history[_writeIndex + (HistoryLength / 2) - 1];
        return _decimator.Process(AudioMath.FastTanh(direct), AudioMath.FastTanh(between));
    }

    /// <summary>Löscht den Zustand.</summary>
    public void Reset()
    {
        Array.Clear(_history);
        _decimator.Reset();
        _writeIndex = 0;
    }

    // Gefensterter Sinc an den halben Stellen (Hann-Fenster), auf Summe 1.
    private static double[] createInterpolation()
    {
        double[] taps = new double[HistoryLength];
        double sum = 0.0;
        for (int tap = 0; tap < HistoryLength; tap++)
        {
            double distance = tap - ((HistoryLength - 1) / 2.0);
            double window = 0.5 + (0.5 * Math.Cos(Math.PI * distance / (HistoryLength / 2.0)));
            taps[tap] = Math.Sin(Math.PI * distance) / (Math.PI * distance) * window;
            sum += taps[tap];
        }

        return [.. taps.Select(value => value / sum)];
    }
}

/// <summary>Ping-Pong-Echo der hohen Schicht: punktierte Achtel im Songtempo.</summary>
internal sealed class SwarmEcho
{
    private const double BeatsPerEcho = 0.75;
    private const float Feedback = 0.42f;
    private float[] _left = [0f];
    private float[] _right = [0f];
    private int _mask;
    private int _writeIndex;
    private double _delaySamples = 1.0;

    /// <summary>Legt die Puffer an (bis 2,25 s: punktierte Achtel bei 20 Schlägen pro Minute).</summary>
    public void Prepare(double sampleRate)
    {
        int length = 1;
        while (length < (sampleRate * 2.3) + 4)
        {
            length <<= 1;
        }

        _left = new float[length];
        _right = new float[length];
        _mask = length - 1;
        _writeIndex = 0;
        _delaySamples = 0.0;
    }

    /// <summary>Löscht die Puffer.</summary>
    public void Reset()
    {
        Array.Clear(_left);
        Array.Clear(_right);
        _delaySamples = 0.0;
    }

    /// <summary>Rechnet einen Abschnitt: Eingang mono, Wiederholungen abwechselnd links und rechts.</summary>
    public void Process(ReadOnlySpan<float> input, Span<float> left, Span<float> right, double samplesPerBeat)
    {
        double target = Math.Clamp(samplesPerBeat * BeatsPerEcho, 1.0, _mask - 2);
        if (_delaySamples <= 0.0)
        {
            _delaySamples = target;
        }

        for (int frame = 0; frame < input.Length; frame++)
        {
            // Tempowechsel gleiten, statt zu knacken.
            _delaySamples += (target - _delaySamples) * 0.0005;
            int whole = (int)_delaySamples;
            float fraction = (float)(_delaySamples - whole);
            int newer = (_writeIndex - whole) & _mask;
            int older = (newer - 1) & _mask;
            float delayedLeft = _left[newer] + ((_left[older] - _left[newer]) * fraction);
            float delayedRight = _right[newer] + ((_right[older] - _right[newer]) * fraction);
            _left[_writeIndex] = input[frame] + (delayedRight * Feedback) + 1e-20f;
            _right[_writeIndex] = delayedLeft;
            left[frame] = delayedLeft;
            right[frame] = delayedRight;
            _writeIndex = (_writeIndex + 1) & _mask;
        }
    }
}
