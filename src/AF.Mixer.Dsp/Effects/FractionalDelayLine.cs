using System.Numerics;

namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Verzögerungsleitung mit Lesen an Zwischenpositionen (kubische Hermite-Interpolation) –
/// Grundbaustein für Vibrato, Chorus, Leslie und Hall.
/// </summary>
public sealed class FractionalDelayLine
{
    private float[] _buffer = new float[4];
    private int _writeIndex;
    private int _indexMask = 3;

    /// <summary>Legt den Speicher an (aufgerundet auf eine Zweierpotenz).</summary>
    public void Prepare(int maximumDelaySamples)
    {
        int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(8, maximumDelaySamples + 4));
        _buffer = new float[capacity];
        _indexMask = capacity - 1;
        _writeIndex = 0;
    }

    /// <summary>Löscht den Inhalt.</summary>
    public void Clear() => Array.Clear(_buffer);

    /// <summary>Schreibt ein Sample.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write(double sampleValue)
    {
        _buffer[_writeIndex] = (float)sampleValue;
        _writeIndex = (_writeIndex + 1) & _indexMask;
    }

    /// <summary>Liest das Sample von vor <paramref name="delaySamples"/> Samples (mindestens 2, wegen der Interpolation).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Read(double delaySamples)
    {
        double clampedDelay = Math.Clamp(delaySamples, 2.0, _indexMask - 3);
        double readPosition = _writeIndex - clampedDelay;
        int baseIndex = (int)Math.Floor(readPosition);
        double fraction = readPosition - baseIndex;
        double previousSample = _buffer[(baseIndex - 1) & _indexMask];
        double currentSample = _buffer[baseIndex & _indexMask];
        double nextSample = _buffer[(baseIndex + 1) & _indexMask];
        double afterNextSample = _buffer[(baseIndex + 2) & _indexMask];
        // Catmull-Rom-Spline durch vier Stützstellen.
        double linearCoefficient = 0.5 * (nextSample - previousSample);
        double quadraticCoefficient = previousSample - (2.5 * currentSample) + (2.0 * nextSample) - (0.5 * afterNextSample);
        double cubicCoefficient = (0.5 * (afterNextSample - previousSample)) + (1.5 * (currentSample - nextSample));
        return (((((cubicCoefficient * fraction) + quadraticCoefficient) * fraction) + linearCoefficient) * fraction) + currentSample;
    }
}
