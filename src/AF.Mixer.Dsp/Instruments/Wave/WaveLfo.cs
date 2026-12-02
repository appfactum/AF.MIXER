namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Laufzeit eines LFO von AF Wave (Echtzeit-Thread, ohne Allokation): Grundformen, gezeichnete Form, Zufall und
/// Chaos (Lorenz-Attraktor), mit Verzögerung und Einblenden. Wird je Abschnitt (32 Samples) weitergerechnet.
/// </summary>
internal sealed class WaveLfoRuntime
{
    private const double ChaosSigma = 10.0;
    private const double ChaosRho = 28.0;
    private const double ChaosBeta = 8.0 / 3.0;

    private readonly uint _seed;
    private double _phase;
    private uint _random;
    private double _heldValue;
    private double _previousRandom;
    private double _nextRandom;
    private double _elapsedMilliseconds;
    private double _chaosX = 0.1;
    private double _chaosY;
    private double _chaosZ;

    public WaveLfoRuntime(uint seed)
    {
        _seed = seed;
        _random = seed;
        Restart(0.0);
    }

    /// <summary>Letzter Wert (bipolar −1 … +1 bzw. unipolar 0 … 1, mit Einblendung).</summary>
    public double Value { get; private set; }

    /// <summary>Startet neu (Anschlag).</summary>
    public void Restart(double phase)
    {
        _phase = phase - Math.Floor(phase);
        _elapsedMilliseconds = 0.0;
        _random = _seed;
        _previousRandom = NextRandom();
        _nextRandom = NextRandom();
        _heldValue = _previousRandom;
        _chaosX = 0.1;
        _chaosY = 0.0;
        _chaosZ = 0.0;
    }

    /// <summary>Rechnet um eine Dauer weiter und liefert den Wert am Ende.</summary>
    /// <param name="settings">Einstellungen.</param>
    /// <param name="rateHz">Tempo (schon mit Sync und Modulation).</param>
    /// <param name="seconds">Dauer des Abschnitts.</param>
    public double Advance(WaveLfoSettings settings, double rateHz, double seconds)
    {
        double rate = Math.Clamp(rateHz, 0.001, 2_000.0);
        double step = rate * seconds;
        double next = _phase + step;
        bool wrapped = next >= 1.0;
        if (wrapped)
        {
            _previousRandom = _nextRandom;
            _nextRandom = NextRandom();
            _heldValue = _previousRandom;
        }

        _phase = next - Math.Floor(next);
        if (settings.Shape == WaveLfoShape.Chaos)
        {
            AdvanceChaos(rate, seconds);
        }

        double value = settings.Shape switch
        {
            WaveLfoShape.Sine => Math.Sin(2.0 * Math.PI * _phase),
            WaveLfoShape.Triangle => 1.0 - (4.0 * Math.Abs(_phase - 0.5)),
            WaveLfoShape.SawUp => (2.0 * _phase) - 1.0,
            WaveLfoShape.SawDown => 1.0 - (2.0 * _phase),
            WaveLfoShape.Square => _phase < 0.5 ? 1.0 : -1.0,
            WaveLfoShape.SampleAndHold => _heldValue,
            WaveLfoShape.SmoothRandom => _previousRandom + ((_nextRandom - _previousRandom) * SmoothStep(_phase)),
            WaveLfoShape.Drawn => Drawn(settings.Points, _phase),
            WaveLfoShape.Chaos => Math.Clamp(_chaosX / 20.0, -1.0, 1.0),
            _ => 0.0,
        };

        if (settings.IsUnipolar)
        {
            value = 0.5 + (0.5 * value);
        }

        _elapsedMilliseconds += seconds * 1_000.0;
        double fade = 1.0;
        if (_elapsedMilliseconds < settings.DelayMilliseconds)
        {
            fade = 0.0;
        }
        else if (settings.FadeMilliseconds > 0.0)
        {
            fade = Math.Clamp((_elapsedMilliseconds - settings.DelayMilliseconds) / settings.FadeMilliseconds, 0.0, 1.0);
        }

        Value = value * fade;
        return Value;
    }

    /// <summary>Wert einer gezeichneten Form an einer Phase (Punkte sortiert, Krümmung je Abschnitt).</summary>
    public static double Drawn(WaveLfoPoint[] points, double phase)
    {
        if (points.Length == 0)
        {
            return 0.0;
        }

        if (points.Length == 1 || phase <= points[0].X)
        {
            // Vor dem ersten Punkt: vom letzten Punkt (über das Periodenende) herüberkommen.
            WaveLfoPoint last = points[^1];
            WaveLfoPoint first = points[0];
            double span = (1.0 - last.X) + first.X;
            double t = span <= 1e-9 ? 0.0 : ((phase + 1.0 - last.X) % 1.0) / span;
            return Segment(last.Y, first.Y, last.Curve, Math.Clamp(t, 0.0, 1.0));
        }

        for (int index = 1; index < points.Length; index++)
        {
            if (phase <= points[index].X)
            {
                WaveLfoPoint start = points[index - 1];
                WaveLfoPoint end = points[index];
                double span = end.X - start.X;
                double t = span <= 1e-9 ? 1.0 : (phase - start.X) / span;
                return Segment(start.Y, end.Y, start.Curve, t);
            }
        }

        WaveLfoPoint tail = points[^1];
        WaveLfoPoint head = points[0];
        double tailSpan = (1.0 - tail.X) + head.X;
        double tailT = tailSpan <= 1e-9 ? 0.0 : (phase - tail.X) / tailSpan;
        return Segment(tail.Y, head.Y, tail.Curve, Math.Clamp(tailT, 0.0, 1.0));
    }

    private static double Segment(double from, double to, double curve, double t)
    {
        // Krümmung: Potenz der Zeit (−1 = schnell, +1 = langsam am Anfang).
        double exponent = Math.Pow(4.0, Math.Clamp(curve, -1.0, 1.0));
        return from + ((to - from) * Math.Pow(Math.Clamp(t, 0.0, 1.0), exponent));
    }

    private static double SmoothStep(double t) => t * t * (3.0 - (2.0 * t));

    private double NextRandom() => (WaveOscillator.NextUnit(ref _random) * 2.0) - 1.0;

    private void AdvanceChaos(double rate, double seconds)
    {
        // Lorenz-System, Zeit skaliert mit dem Tempo; feste Schrittweite für Stabilität.
        double time = seconds * rate * 0.6;
        int steps = Math.Clamp((int)Math.Ceiling(time / 0.005), 1, 64);
        double dt = time / steps;
        for (int step = 0; step < steps; step++)
        {
            double dx = ChaosSigma * (_chaosY - _chaosX);
            double dy = (_chaosX * (ChaosRho - _chaosZ)) - _chaosY;
            double dz = (_chaosX * _chaosY) - (ChaosBeta * _chaosZ);
            _chaosX += dx * dt;
            _chaosY += dy * dt;
            _chaosZ += dz * dt;
        }

        if (!double.IsFinite(_chaosX) || !double.IsFinite(_chaosY) || !double.IsFinite(_chaosZ))
        {
            _chaosX = 0.1;
            _chaosY = 0.0;
            _chaosZ = 0.0;
        }
    }
}

/// <summary>Laufzeit des Schritt-Modulators (Echtzeit-Thread, ohne Allokation).</summary>
internal sealed class WaveStepRuntime
{
    private double _position;

    /// <summary>Letzter Wert −1 … +1.</summary>
    public double Value { get; private set; }

    /// <summary>Laufender Schritt (0 … Länge − 1).</summary>
    public int Step => (int)_position;

    /// <summary>Beginnt beim ersten Schritt.</summary>
    public void Restart() => _position = 0.0;

    /// <summary>Rechnet weiter (Schritte je Sekunde) und liefert den Wert am Ende.</summary>
    public double Advance(WaveStepModulatorSettings settings, double stepsPerSecond, double seconds)
    {
        int length = Math.Clamp(settings.Length, 1, WaveStepModulatorSettings.MaximumSteps);
        _position += Math.Max(0.0, stepsPerSecond) * seconds;
        _position %= length;
        int step = (int)_position;
        double fraction = _position - step;
        double current = settings.Values[step];
        double glide = settings.Glides[step];
        if (glide > 0.0)
        {
            // Gleiten im letzten Teil des Schritts zum nächsten Wert.
            double start = 1.0 - glide;
            if (fraction > start)
            {
                double t = (fraction - start) / Math.Max(glide, 1e-9);
                double next = settings.Values[(step + 1) % length];
                current += (next - current) * t;
            }
        }

        Value = current;
        return current;
    }
}

/// <summary>Form eines LFO für die Anzeige im Editor (eine Periode; Zufall und Chaos als feste Beispielkurve).</summary>
public static class WaveLfoPreview
{
    /// <summary>Wert an einer Phase 0 … 1 (bipolar −1 … +1 bzw. unipolar 0 … 1).</summary>
    public static double ValueAt(WaveLfoSettings settings, double phase)
    {
        ArgumentNullException.ThrowIfNull(settings);
        phase -= Math.Floor(phase);
        double value = settings.Shape switch
        {
            WaveLfoShape.Sine => Math.Sin(2.0 * Math.PI * phase),
            WaveLfoShape.Triangle => 1.0 - (4.0 * Math.Abs(phase - 0.5)),
            WaveLfoShape.SawUp => (2.0 * phase) - 1.0,
            WaveLfoShape.SawDown => 1.0 - (2.0 * phase),
            WaveLfoShape.Square => phase < 0.5 ? 1.0 : -1.0,
            WaveLfoShape.SampleAndHold => s_steps[(int)(phase * s_steps.Length) % s_steps.Length],
            WaveLfoShape.SmoothRandom => Smooth(phase),
            WaveLfoShape.Drawn => WaveLfoRuntime.Drawn(settings.Points, phase),
            WaveLfoShape.Chaos => (0.6 * Math.Sin(2.0 * Math.PI * phase * 3.0)) + (0.35 * Math.Sin((2.0 * Math.PI * phase * 7.0) + 1.0)),
            _ => 0.0,
        };

        return settings.IsUnipolar ? 0.5 + (0.5 * value) : value;
    }

    private static readonly double[] s_steps = [0.6, -0.3, 0.9, -0.8, 0.1, 0.5, -0.6, -0.1];

    private static double Smooth(double phase)
    {
        double position = phase * s_steps.Length;
        int index = (int)position % s_steps.Length;
        double t = position - Math.Floor(position);
        t = t * t * (3.0 - (2.0 * t));
        return s_steps[index] + ((s_steps[(index + 1) % s_steps.Length] - s_steps[index]) * t);
    }
}
