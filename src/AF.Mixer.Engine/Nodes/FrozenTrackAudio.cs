namespace AF.Mixer.Engine.Nodes;

/// <summary>
/// Vorausberechnetes Signal einer Spur (Instrument und Inserts, vor dem Fader) über den ganzen Song, Sample für Sample
/// auf der Zeitleiste. Wird nur gelesen; außerhalb des Bereichs (oder bei angehaltener Wiedergabe) ist es still.
/// </summary>
public sealed class FrozenTrackAudio
{
    /// <summary>Erzeugt das Signal.</summary>
    public FrozenTrackAudio(float[] left, float[] right, double sampleRate, string contentKey)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        Left = left;
        Right = right;
        SampleRate = sampleRate;
        ContentKey = contentKey;
    }

    /// <summary>Links.</summary>
    public float[] Left { get; }

    /// <summary>Rechts.</summary>
    public float[] Right { get; }

    /// <summary>Abtastrate.</summary>
    public double SampleRate { get; }

    /// <summary>Kennung des berechneten Zustands (Inhalt der Spur, Tempo, Abtastrate).</summary>
    public string ContentKey { get; }

    /// <summary>Speicherbedarf in Bytes.</summary>
    public long ByteCount => (Left.LongLength + Right.LongLength) * sizeof(float);

    /// <summary>Kopiert einen Block ab <paramref name="timelineSample"/> (−1 = Stille).</summary>
    public void Read(long timelineSample, Span<float> left, Span<float> right)
    {
        left.Clear();
        right.Clear();
        if (timelineSample < 0 || timelineSample >= Left.Length)
        {
            return;
        }

        int start = (int)timelineSample;
        int count = Math.Min(left.Length, Left.Length - start);
        Left.AsSpan(start, count).CopyTo(left);
        Right.AsSpan(start, count).CopyTo(right);
    }
}
