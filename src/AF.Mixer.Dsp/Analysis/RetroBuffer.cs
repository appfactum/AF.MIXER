namespace AF.Mixer.Dsp.Analysis;

/// <summary>
/// Rückblick-Puffer: Der Audio-Thread schreibt ständig Stereo-Samples hinein, die letzten Sekunden (Standard 60 s)
/// bleiben erhalten und lassen sich jederzeit aus einem anderen Thread herauskopieren – ohne Sperren und ohne
/// Allokation beim Schreiben. Was der Schreiber während des Kopierens überschreibt, wird vorn abgeschnitten, so dass
/// die Kopie immer lückenlos ist.
/// </summary>
public sealed class RetroBuffer
{
    // Reserve für den Block, den der Schreiber gerade schreibt, während kopiert wird.
    private const int GuardFrames = 4_096;

    private readonly float[] _left;
    private readonly float[] _right;
    private readonly int _size;
    private long _writtenFrames;

    /// <summary>Erzeugt den Puffer für eine Abtastrate und Dauer.</summary>
    public RetroBuffer(double sampleRate, double seconds = 60.0)
    {
        SampleRate = sampleRate;
        Capacity = Math.Max(1, (int)Math.Ceiling(sampleRate * seconds));
        _size = Capacity + GuardFrames;
        _left = new float[_size];
        _right = new float[_size];
    }

    /// <summary>Abtastrate.</summary>
    public double SampleRate { get; }

    /// <summary>Größe in Frames (so viel lässt sich kopieren).</summary>
    public int Capacity { get; }

    /// <summary>Bisher geschriebene Frames (wächst stetig).</summary>
    public long WrittenFrames => Interlocked.Read(ref _writtenFrames);

    /// <summary>Verfügbare Frames (höchstens die Größe).</summary>
    public int AvailableFrames => (int)Math.Min(Capacity, WrittenFrames);

    /// <summary>Schreibt einen Block (Audio-Thread).</summary>
    public void Write(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        int count = Math.Min(left.Length, right.Length);
        long written = _writtenFrames;
        int position = (int)(written % _size);
        int first = Math.Min(count, _size - position);
        left[..first].CopyTo(_left.AsSpan(position));
        right[..first].CopyTo(_right.AsSpan(position));
        if (first < count)
        {
            int rest = Math.Min(count - first, _size);
            left.Slice(first, rest).CopyTo(_left);
            right.Slice(first, rest).CopyTo(_right);
        }

        Interlocked.Exchange(ref _writtenFrames, written + count);
    }

    /// <summary>Leert den Puffer (nicht während geschrieben wird).</summary>
    public void Clear() => Interlocked.Exchange(ref _writtenFrames, 0);

    /// <summary>
    /// Kopiert die letzten <paramref name="seconds"/> Sekunden (höchstens die Größe). Liefert die Kanäle und die
    /// Gesamtposition des ersten Frames (für das Zuordnen zur Zeitleiste).
    /// </summary>
    public (float[] Left, float[] Right, long FirstFrame) Snapshot(double seconds)
    {
        long end = WrittenFrames;
        int wanted = (int)Math.Min(Math.Min(Capacity, end), Math.Max(0.0, Math.Round(seconds * SampleRate)));
        long start = end - wanted;
        float[] left = new float[wanted];
        float[] right = new float[wanted];
        CopyRange(start, left, right);

        // Was inzwischen überschrieben wurde (oder gerade wird), gilt nicht mehr: vorn abschneiden.
        long overwrittenUntil = WrittenFrames - _size + GuardFrames;
        if (overwrittenUntil > start)
        {
            int drop = (int)Math.Min(wanted, overwrittenUntil - start);
            return (left[drop..], right[drop..], start + drop);
        }

        return (left, right, start);
    }

    private void CopyRange(long start, float[] left, float[] right)
    {
        int count = left.Length;
        int position = (int)(start % _size);
        int first = Math.Min(count, _size - position);
        _left.AsSpan(position, first).CopyTo(left);
        _right.AsSpan(position, first).CopyTo(right);
        if (first < count)
        {
            _left.AsSpan(0, count - first).CopyTo(left.AsSpan(first));
            _right.AsSpan(0, count - first).CopyTo(right.AsSpan(first));
        }
    }
}
