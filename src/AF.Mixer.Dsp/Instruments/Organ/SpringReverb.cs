namespace AF.Mixer.Dsp.Instruments.Organ;

/// <summary>
/// Federhall, wie er in vielen Orgeln vor dem Leslie eingebaut ist: zwei Federn unterschiedlicher Länge. Jede Feder
/// ist eine Rückkopplungsschleife mit einer Kette von Allpässen (Dispersion – das typische „Zwitschern“ und
/// „Tropfen“), Dämpfung der Höhen in der Schleife und einem Hochpass am Eingang (Federn übertragen kaum Bass).
/// </summary>
public sealed class SpringReverb
{
    private const int AllpassStages = 5;
    private const double AllpassCoefficient = 0.62;
    private const double Feedback = 0.8;

    private readonly Spring _first = new(0.0371, 2);
    private readonly Spring _second = new(0.0437, 3);
    private double _highPassState;
    private double _highPassCoefficient;
    private double _dampingCoefficient;

    /// <summary>Bereitet die Federn vor.</summary>
    public void Prepare(double sampleRate)
    {
        _first.Prepare(sampleRate);
        _second.Prepare(sampleRate);
        _highPassCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * 180.0 / sampleRate);
        _dampingCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * Math.Min(4_500.0, 0.45 * sampleRate) / sampleRate);
    }

    /// <summary>Mischt den Hall mit Anteil <paramref name="amount"/> (0 bis 1) zum trockenen Signal.</summary>
    public double Process(double inputSample, double amount)
    {
        _highPassState = AudioMath.FlushTiny(_highPassState + ((inputSample - _highPassState) * _highPassCoefficient));
        double input = (inputSample - _highPassState) * 0.5;
        double wet = _first.Process(input, _dampingCoefficient) + _second.Process(input, _dampingCoefficient);
        return inputSample + (wet * amount * 0.9);
    }

    /// <summary>Löscht den Nachhall.</summary>
    public void Reset()
    {
        _first.Reset();
        _second.Reset();
        _highPassState = 0.0;
    }

    private sealed class Spring(double lengthSeconds, int nominalAllpassDelay)
    {
        private readonly double[] _allpassBuffers = new double[AllpassStages * 8];
        private readonly int[] _allpassPositions = new int[AllpassStages];
        private double[] _loop = new double[2];
        private int _loopPosition;
        private double _dampingState;
        private int _allpassDelay = 1;

        public void Prepare(double sampleRate)
        {
            _loop = new double[Math.Max(2, (int)Math.Round(lengthSeconds * sampleRate))];
            _allpassDelay = Math.Clamp((int)Math.Round(nominalAllpassDelay * sampleRate / 48_000.0), 1, 7);
            Reset();
        }

        public double Process(double input, double dampingCoefficient)
        {
            double delayed = _loop[_loopPosition];
            _dampingState = AudioMath.FlushTiny(_dampingState + ((delayed - _dampingState) * dampingCoefficient));
            double signal = input + (_dampingState * Feedback);

            // Allpass-Kette (Schroeder-Form): w = x + a·w[n−k], y = w[n−k] − a·w.
            for (int stage = 0; stage < AllpassStages; stage++)
            {
                int offset = stage * 8;
                int position = _allpassPositions[stage];
                int readPosition = (position - _allpassDelay + 8) & 7;
                double stored = _allpassBuffers[offset + readPosition];
                double written = signal + (AllpassCoefficient * stored);
                _allpassBuffers[offset + position] = written;
                _allpassPositions[stage] = (position + 1) & 7;
                signal = stored - (AllpassCoefficient * written);
            }

            _loop[_loopPosition] = signal;
            _loopPosition = _loopPosition + 1 == _loop.Length ? 0 : _loopPosition + 1;
            return delayed;
        }

        public void Reset()
        {
            Array.Clear(_loop);
            Array.Clear(_allpassBuffers);
            Array.Clear(_allpassPositions);
            _loopPosition = 0;
            _dampingState = 0.0;
        }
    }
}
