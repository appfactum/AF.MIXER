namespace AF.Mixer.Engine.Nodes;

/// <summary>
/// Spitzenpegel je Kanal mit Rückfall wie bei Studio-Metern. Der Audio-Thread schreibt,
/// die Oberfläche liest – ohne Locks.
/// </summary>
public sealed class PeakMeter
{
    private const float FallbackDecibelsPerSecond = 26f;

    private float _leftPeak;
    private float _rightPeak;
    private float _maximumPeakSinceReset;

    /// <summary>Aktueller Spitzenpegel links (linear).</summary>
    public float LeftPeak => Volatile.Read(ref _leftPeak);

    /// <summary>Aktueller Spitzenpegel rechts (linear).</summary>
    public float RightPeak => Volatile.Read(ref _rightPeak);

    /// <summary>Höchster Pegel seit dem letzten Zurücksetzen (für die Übersteuerungsanzeige).</summary>
    public float MaximumPeakSinceReset => Volatile.Read(ref _maximumPeakSinceReset);

    /// <summary>True, wenn seit dem Zurücksetzen 0 dBFS überschritten wurde.</summary>
    public bool HasClipped => MaximumPeakSinceReset > 1f;

    /// <summary>Setzt die Übersteuerungsanzeige zurück.</summary>
    public void ResetClipIndicator() => Volatile.Write(ref _maximumPeakSinceReset, 0f);

    /// <summary>Übernimmt die Spitzenwerte eines Blocks.</summary>
    public void Update(float blockLeftPeak, float blockRightPeak, int frameCount, double sampleRate)
    {
        float fallbackFactor = MathF.Pow(10f, -FallbackDecibelsPerSecond * (float)(frameCount / sampleRate) / 20f);
        Volatile.Write(ref _leftPeak, MathF.Max(blockLeftPeak, _leftPeak * fallbackFactor));
        Volatile.Write(ref _rightPeak, MathF.Max(blockRightPeak, _rightPeak * fallbackFactor));
        float blockMaximum = MathF.Max(blockLeftPeak, blockRightPeak);
        if (blockMaximum > _maximumPeakSinceReset)
        {
            Volatile.Write(ref _maximumPeakSinceReset, blockMaximum);
        }
    }
}
