namespace AF.Mixer.Dsp.Vocoder;

/// <summary>
/// Spielt eine Aufnahme als Stimme des Vocoders. Sie läuft auf Wunsch schneller oder langsamer, ohne die Klangfarbe zu
/// ändern: zwei überlappende Abschnitte von 40 ms, deren Anfang mit eigenem Tempo durch die Aufnahme wandert.
/// </summary>
public sealed class VoiceSamplePlayer
{
    private const double GrainSeconds = 0.04;
    private const double MaximumSpeed = 1.15;
    private const double MinimumSpeed = 0.87;

    private readonly float[] _window = new float[1_025];
    private double _sampleRate = 48_000.0;
    private int _grainFrames = 1_920;
    private double _position;
    private double _step = 1.0;
    private double _firstStart;
    private double _secondStart;
    private long _elapsedFrames;
    private int _firstAge;
    private int _secondAge;

    /// <summary>Erzeugt den Spieler.</summary>
    public VoiceSamplePlayer()
    {
        for (int index = 0; index < _window.Length; index++)
        {
            _window[index] = (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / (_window.Length - 1))));
        }
    }

    /// <summary>Stelle in der Aufnahme (in Samples der Aufnahme).</summary>
    public double Position => _position;

    /// <summary>Spielt gerade.</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>Bereitet den Spieler auf die Abtastrate vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        _grainFrames = Math.Max(16, (int)(GrainSeconds * sampleRate) / 2 * 2);
        Stop();
    }

    /// <summary>Beginnt am Anfang der Aufnahme.</summary>
    public void Start() => StartAt(0.0);

    /// <summary>Beginnt an einer Stelle der Aufnahme (in Samples der Aufnahme).</summary>
    public void StartAt(double samplePosition)
    {
        _position = Math.Max(0.0, samplePosition);
        _firstAge = _grainFrames / 2;
        _firstStart = _position - (_firstAge * _step);
        _secondStart = _position;
        _secondAge = 0;
        _elapsedFrames = 0;
        IsPlaying = true;
    }

    /// <summary>Hält an.</summary>
    public void Stop() => IsPlaying = false;

    /// <summary>
    /// Passt eine Aufnahme an das Songtempo an: Sie belegt 1, 2, 4, 8 … ganze Schläge und läuft dafür höchstens 15 %
    /// schneller oder 13 % langsamer; was dann noch fehlt, ist Pause bis zur nächsten Wiederholung.
    /// </summary>
    /// <returns>Tempo (1 = original) und Länge eines Durchlaufs in Schlägen.</returns>
    public static (double Speed, double Beats) Fit(VoiceSample sample, double beatsPerMinute)
    {
        double duration = Math.Max(0.01, sample.DurationSeconds * beatsPerMinute / 60.0);
        double beats = Math.Pow(2.0, Math.Max(0.0, Math.Ceiling(Math.Log2(duration / MaximumSpeed) - 1e-9)));
        return (Math.Clamp(duration / beats, MinimumSpeed, MaximumSpeed), beats);
    }

    /// <summary>Schreibt einen Abschnitt; nach dem Ende Stille.</summary>
    /// <param name="sample">Aufnahme.</param>
    /// <param name="speed">Tempo (1 = original).</param>
    /// <param name="cycleFrames">Länge eines Durchlaufs in Frames bis zur Wiederholung; 0 = nicht wiederholen.</param>
    /// <param name="destination">Ziel.</param>
    public void Render(VoiceSample sample, double speed, long cycleFrames, Span<float> destination)
    {
        if (!IsPlaying || sample.Samples.Length < 2)
        {
            destination.Clear();
            return;
        }

        double step = sample.SampleRate / _sampleRate;
        if (step != _step)
        {
            _step = step;
            StartAt(_position);
        }

        double advance = step * speed;
        float windowStep = 1_024f / _grainFrames;
        for (int frame = 0; frame < destination.Length; frame++)
        {
            if (cycleFrames > 0 && _elapsedFrames >= cycleFrames)
            {
                StartAt(0.0);
            }

            _elapsedFrames++;
            if (_position >= sample.Samples.Length)
            {
                destination[frame] = 0f;
                continue;
            }

            float first = read(sample.Samples, _firstStart + (_firstAge * step)) * _window[(int)(_firstAge * windowStep)];
            float second = read(sample.Samples, _secondStart + (_secondAge * step)) * _window[(int)(_secondAge * windowStep)];
            destination[frame] = first + second;
            _position += advance;

            // Ein neuer Abschnitt beginnt an der aktuellen Stelle; bei Originaltempo liegen beide genau übereinander.
            if (++_firstAge >= _grainFrames)
            {
                _firstAge = 0;
                _firstStart = _position;
            }

            if (++_secondAge >= _grainFrames)
            {
                _secondAge = 0;
                _secondStart = _position;
            }
        }
    }

    private static float read(float[] samples, double position)
    {
        int index = (int)position;
        if (position < 0.0 || index + 1 >= samples.Length)
        {
            return 0f;
        }

        float fraction = (float)(position - index);
        return samples[index] + (fraction * (samples[index + 1] - samples[index]));
    }
}
