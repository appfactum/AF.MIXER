namespace AF.Mixer.Engine.Buffers;

/// <summary>Stereo-Verzögerung mit fester Höchstlänge (Latenzausgleich). Ohne Allokation im Audio-Thread.</summary>
public sealed class StereoDelayLine
{
    private float[] _leftRing = new float[1];
    private float[] _rightRing = new float[1];
    private int _writeIndex;

    /// <summary>Höchste Verzögerung in Samples.</summary>
    public int CapacitySamples => _leftRing.Length - 1;

    /// <summary>Legt den Speicher an (nicht im Audio-Thread).</summary>
    public void Prepare(int capacitySamples)
    {
        int ringLength = Math.Max(1, capacitySamples) + 1;
        _leftRing = new float[ringLength];
        _rightRing = new float[ringLength];
        _writeIndex = 0;
    }

    /// <summary>Löscht den Inhalt.</summary>
    public void Clear()
    {
        Array.Clear(_leftRing);
        Array.Clear(_rightRing);
    }

    /// <summary>Verzögert einen Block an Ort und Stelle um <paramref name="delaySamples"/>.</summary>
    public void Process(Span<float> leftChannel, Span<float> rightChannel, int delaySamples)
    {
        int ringLength = _leftRing.Length;
        int delay = Math.Clamp(delaySamples, 0, ringLength - 1);
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex++)
        {
            _leftRing[_writeIndex] = leftChannel[frameIndex];
            _rightRing[_writeIndex] = rightChannel[frameIndex];
            int readIndex = _writeIndex - delay;
            if (readIndex < 0)
            {
                readIndex += ringLength;
            }

            leftChannel[frameIndex] = _leftRing[readIndex];
            rightChannel[frameIndex] = _rightRing[readIndex];
            _writeIndex = _writeIndex + 1 == ringLength ? 0 : _writeIndex + 1;
        }
    }
}
