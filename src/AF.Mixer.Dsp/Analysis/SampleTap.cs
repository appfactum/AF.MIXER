using System.Numerics;

namespace AF.Mixer.Dsp.Analysis;

/// <summary>
/// Ringpuffer, in den der Audio-Thread die zuletzt gespielten Samples (Mono-Summe) schreibt und aus dem die
/// Oberfläche jederzeit die jüngsten Werte für Oszilloskop und Spektrum liest. Ohne Sperren und ohne Allokation.
/// </summary>
public sealed class SampleTap
{
    private readonly float[] _ringBuffer;
    private readonly int _indexMask;
    private long _writtenSampleCount;

    /// <summary>Erzeugt den Puffer; <paramref name="capacity"/> wird auf eine Zweierpotenz aufgerundet.</summary>
    public SampleTap(int capacity = 8_192)
    {
        int roundedCapacity = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(64, capacity));
        _ringBuffer = new float[roundedCapacity];
        _indexMask = roundedCapacity - 1;
    }

    /// <summary>Größe des Puffers.</summary>
    public int Capacity => _ringBuffer.Length;

    /// <summary>Anzahl der bisher geschriebenen Samples (wächst stetig).</summary>
    public long WrittenSampleCount => Interlocked.Read(ref _writtenSampleCount);

    /// <summary>Schreibt einen Stereo-Block als Mono-Summe (Audio-Thread).</summary>
    public void Write(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        long writePosition = _writtenSampleCount;
        for (int frameIndex = 0; frameIndex < left.Length; frameIndex++)
        {
            _ringBuffer[(int)((writePosition + frameIndex) & _indexMask)] = 0.5f * (left[frameIndex] + right[frameIndex]);
        }

        Interlocked.Exchange(ref _writtenSampleCount, writePosition + left.Length);
    }

    /// <summary>Kopiert die jüngsten <c>destination.Length</c> Samples (älteste zuerst). Liefert die Anzahl gültiger Samples.</summary>
    public int CopyLatest(Span<float> destination)
    {
        long endPosition = Interlocked.Read(ref _writtenSampleCount);
        int sampleCount = (int)Math.Min(Math.Min(destination.Length, _ringBuffer.Length), endPosition);
        long startPosition = endPosition - sampleCount;
        for (int sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
        {
            destination[sampleIndex] = _ringBuffer[(int)((startPosition + sampleIndex) & _indexMask)];
        }

        destination[sampleCount..].Clear();
        return sampleCount;
    }
}
