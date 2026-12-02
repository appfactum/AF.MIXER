namespace AF.Mixer.Dsp;

/// <summary>
/// Alias-armer Oszillator nach dem PolyBLEP-Verfahren (polynomiale bandbegrenzte Stufe).
/// Die harten Sprünge von Sägezahn und Puls werden um die Sprungstelle herum geglättet,
/// sodass auch hohe Töne ohne hörbare Spiegelfrequenzen klingen. Das Dreieck entsteht – wie in
/// analogen Schaltungen – durch Integration des bandbegrenzten Rechtecks.
/// </summary>
public sealed class PolyBlepOscillator
{
    private const double MaximumPhaseIncrement = 0.45;
    private const double TriangleLeakFactor = 0.9995;

    private double _phase;
    private double _phaseIncrement;
    private double _triangleIntegratorState;

    /// <summary>Gewählte Wellenform.</summary>
    public Waveform Waveform { get; set; } = Waveform.Sawtooth;

    /// <summary>Pulsbreite zwischen 0,05 und 0,95 (0,5 = symmetrisches Rechteck).</summary>
    public double PulseWidth { get; set; } = 0.5;

    /// <summary>Aktuelle Phase im Bereich 0 bis 1.</summary>
    public double Phase => _phase;

    /// <summary>Setzt die Frequenz für die nächsten Samples.</summary>
    public void SetFrequency(double frequencyHz, double sampleRate)
    {
        double normalizedIncrement = frequencyHz / sampleRate;
        _phaseIncrement = Math.Clamp(normalizedIncrement, 0.0, MaximumPhaseIncrement);
    }

    /// <summary>Setzt die Phase zurück, z. B. für einen definierten Anschlag.</summary>
    public void ResetPhase(double startPhase = 0.0)
    {
        _phase = startPhase - Math.Floor(startPhase);
        _triangleIntegratorState = 0.0;
    }

    /// <summary>Berechnet das nächste Sample im Bereich etwa −1 bis +1.</summary>
    public double NextSample()
    {
        double outputValue = Waveform switch
        {
            Waveform.Sine => Math.Sin(2.0 * Math.PI * _phase),
            Waveform.Sawtooth => RenderSawtooth(),
            Waveform.Pulse => RenderPulse(),
            Waveform.Triangle => RenderTriangle(),
            _ => 0.0,
        };

        _phase += _phaseIncrement;
        if (_phase >= 1.0)
        {
            _phase -= 1.0;
        }

        return outputValue;
    }

    private double RenderSawtooth()
    {
        double naiveSawtooth = (2.0 * _phase) - 1.0;
        return naiveSawtooth - PolyBlepCorrection(_phase, _phaseIncrement);
    }

    private double RenderPulse()
    {
        double clampedPulseWidth = Math.Clamp(PulseWidth, 0.05, 0.95);
        double naivePulse = _phase < clampedPulseWidth ? 1.0 : -1.0;
        double fallingEdgePhase = _phase - clampedPulseWidth;
        if (fallingEdgePhase < 0.0)
        {
            fallingEdgePhase += 1.0;
        }

        return naivePulse
            + PolyBlepCorrection(_phase, _phaseIncrement)
            - PolyBlepCorrection(fallingEdgePhase, _phaseIncrement);
    }

    private double RenderTriangle()
    {
        double previousPulseWidth = PulseWidth;
        PulseWidth = 0.5;
        double bandLimitedSquare = RenderPulse();
        PulseWidth = previousPulseWidth;

        // Integration des Rechtecks: Steigung 4·Inkrement ergibt eine Amplitude von ±1.
        _triangleIntegratorState = (4.0 * _phaseIncrement * bandLimitedSquare)
            + (TriangleLeakFactor * _triangleIntegratorState);
        return _triangleIntegratorState;
    }

    /// <summary>
    /// Polynom zweiter Ordnung, das eine Sprungstelle über je ein Sample davor und danach glättet.
    /// </summary>
    private static double PolyBlepCorrection(double phasePosition, double phaseIncrement)
    {
        if (phaseIncrement <= 0.0)
        {
            return 0.0;
        }

        if (phasePosition < phaseIncrement)
        {
            double distanceAfterEdge = phasePosition / phaseIncrement;
            return distanceAfterEdge + distanceAfterEdge - (distanceAfterEdge * distanceAfterEdge) - 1.0;
        }

        if (phasePosition > 1.0 - phaseIncrement)
        {
            double distanceBeforeEdge = (phasePosition - 1.0) / phaseIncrement;
            return (distanceBeforeEdge * distanceBeforeEdge) + distanceBeforeEdge + distanceBeforeEdge + 1.0;
        }

        return 0.0;
    }
}
