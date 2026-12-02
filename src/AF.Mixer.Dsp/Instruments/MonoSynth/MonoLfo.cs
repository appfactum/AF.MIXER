namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>LFO von AF Mono: sieben Wellenformen bis in den Audiobereich, Neustart pro Note und Einblenden.</summary>
public sealed class MonoLfo
{
    private double _sampleRate = 48_000.0;
    private double _phase;
    private uint _randomState;
    private double _held;
    private double _smoothFrom;
    private double _smoothTo;
    private double _fade = 1.0;
    private double _fadeStep;

    /// <summary>Erzeugt einen LFO mit festem Zufalls-Startwert.</summary>
    public MonoLfo(uint seed)
    {
        _randomState = seed == 0 ? 0x1234_5678u : seed;
    }

    /// <summary>Bereitet auf eine Abtastrate vor.</summary>
    public void Prepare(double sampleRate) => _sampleRate = sampleRate;

    /// <summary>Neustart (bei einem Anschlag mit „Neustart pro Note“).</summary>
    public void Restart() => _phase = 0.0;

    /// <summary>Beginnt das Einblenden über die angegebene Zeit (0 = sofort voll).</summary>
    public void StartFade(double milliseconds)
    {
        if (milliseconds <= 0.0)
        {
            _fade = 1.0;
            _fadeStep = 0.0;
            return;
        }

        _fade = 0.0;
        _fadeStep = 1.0 / Math.Max(1.0, milliseconds * 0.001 * _sampleRate);
    }

    /// <summary>Nächster Wert −1 … +1.</summary>
    public double Next(MonoLfoWaveform waveform, double rateHz)
    {
        double phase = _phase;
        double value = waveform switch
        {
            MonoLfoWaveform.Sine => Math.Sin(2.0 * Math.PI * phase),
            MonoLfoWaveform.SawUp => (2.0 * phase) - 1.0,
            MonoLfoWaveform.SawDown => 1.0 - (2.0 * phase),
            MonoLfoWaveform.Square => phase < 0.5 ? 1.0 : -1.0,
            MonoLfoWaveform.SampleAndHold => _held,
            MonoLfoWaveform.SmoothRandom => _smoothFrom + ((_smoothTo - _smoothFrom) * (0.5 - (0.5 * Math.Cos(Math.PI * phase)))),
            _ => phase < 0.5 ? (4.0 * phase) - 1.0 : 3.0 - (4.0 * phase),
        };

        _phase += Math.Clamp(rateHz, 0.0, _sampleRate * 0.45) / _sampleRate;
        if (_phase >= 1.0)
        {
            _phase -= Math.Floor(_phase);
            _held = NextRandom();
            _smoothFrom = _smoothTo;
            _smoothTo = _held;
        }

        if (_fade < 1.0)
        {
            _fade = Math.Min(1.0, _fade + _fadeStep);
        }

        return value * _fade;
    }

    private double NextRandom()
    {
        uint state = _randomState;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _randomState = state;
        return ((state / (double)uint.MaxValue) * 2.0) - 1.0;
    }
}
