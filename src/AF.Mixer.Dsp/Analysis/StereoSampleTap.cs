using System.Numerics;

namespace AF.Mixer.Dsp.Analysis;

/// <summary>
/// Ringpuffer für die zuletzt gespielten Stereo-Samples (links und rechts getrennt): Der Audio-Thread schreibt, die
/// Oberfläche liest jederzeit die jüngsten Werte für Stereobild, Korrelation und Oszilloskop. Ohne Sperren und ohne
/// Allokation; ein Lesen während des Schreibens kann am Rand einen Block mischen – für Anzeigen unerheblich.
/// </summary>
public sealed class StereoSampleTap
{
    private readonly float[] _left;
    private readonly float[] _right;
    private readonly int _indexMask;
    private long _writtenFrameCount;

    /// <summary>Erzeugt den Puffer; <paramref name="capacity"/> wird auf eine Zweierpotenz aufgerundet.</summary>
    public StereoSampleTap(int capacity = 8_192)
    {
        int roundedCapacity = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(64, capacity));
        _left = new float[roundedCapacity];
        _right = new float[roundedCapacity];
        _indexMask = roundedCapacity - 1;
    }

    /// <summary>Größe des Puffers in Frames.</summary>
    public int Capacity => _left.Length;

    /// <summary>Anzahl der bisher geschriebenen Frames (wächst stetig).</summary>
    public long WrittenFrameCount => Interlocked.Read(ref _writtenFrameCount);

    /// <summary>Schreibt einen Stereo-Block (Audio-Thread).</summary>
    public void Write(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        long writePosition = _writtenFrameCount;
        for (int frameIndex = 0; frameIndex < left.Length; frameIndex++)
        {
            int index = (int)((writePosition + frameIndex) & _indexMask);
            _left[index] = left[frameIndex];
            _right[index] = right[frameIndex];
        }

        Interlocked.Exchange(ref _writtenFrameCount, writePosition + left.Length);
    }

    /// <summary>Kopiert die jüngsten Frames (älteste zuerst) in beide Ziele gleicher Länge. Liefert die Anzahl gültiger Frames.</summary>
    public int CopyLatest(Span<float> left, Span<float> right)
    {
        long endPosition = Interlocked.Read(ref _writtenFrameCount);
        int frameCount = (int)Math.Min(Math.Min(Math.Min(left.Length, right.Length), _left.Length), endPosition);
        long startPosition = endPosition - frameCount;
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            int index = (int)((startPosition + frameIndex) & _indexMask);
            left[frameIndex] = _left[index];
            right[frameIndex] = _right[index];
        }

        left[frameCount..].Clear();
        right[frameCount..].Clear();
        return frameCount;
    }
}
