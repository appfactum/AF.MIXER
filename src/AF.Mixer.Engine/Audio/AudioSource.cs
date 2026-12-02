namespace AF.Mixer.Engine.Audio;

/// <summary>Unveränderliches Stereo-Audio im Speicher (eine geladene Datei, ein gerechneter Loop).</summary>
public sealed class AudioSource
{
    /// <summary>Erzeugt die Quelle. Mono-Material übergibt denselben Puffer für links und rechts.</summary>
    public AudioSource(float[] leftChannel, float[] rightChannel, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(leftChannel);
        ArgumentNullException.ThrowIfNull(rightChannel);
        if (leftChannel.Length != rightChannel.Length)
        {
            throw new ArgumentException("Channels must have the same length.", nameof(rightChannel));
        }

        Left = leftChannel;
        Right = rightChannel;
        SampleRate = sampleRate;
    }

    /// <summary>Linker Kanal.</summary>
    public float[] Left { get; }

    /// <summary>Rechter Kanal.</summary>
    public float[] Right { get; }

    /// <summary>Abtastrate.</summary>
    public double SampleRate { get; }

    /// <summary>Länge in Frames.</summary>
    public int FrameCount => Left.Length;

    /// <summary>Länge in Sekunden.</summary>
    public double DurationSeconds => FrameCount / SampleRate;

    /// <summary>
    /// Spitzenwerte für die Wellenform-Anzeige: je Abschnitt von <paramref name="framesPerPeak"/> Frames der größte Betrag
    /// beider Kanäle (0 … 1).
    /// </summary>
    public float[] CalculatePeaks(int framesPerPeak)
    {
        int step = Math.Max(1, framesPerPeak);
        float[] peaks = new float[(FrameCount + step - 1) / step];
        for (int peakIndex = 0; peakIndex < peaks.Length; peakIndex++)
        {
            int start = peakIndex * step;
            int end = Math.Min(FrameCount, start + step);
            float peak = 0f;
            for (int frameIndex = start; frameIndex < end; frameIndex++)
            {
                peak = MathF.Max(peak, MathF.Max(MathF.Abs(Left[frameIndex]), MathF.Abs(Right[frameIndex])));
            }

            peaks[peakIndex] = MathF.Min(1f, peak);
        }

        return peaks;
    }

    /// <summary>
    /// Effektivwerte (RMS) für den Pegelkern der Wellenform: je Abschnitt von <paramref name="framesPerPeak"/> Frames
    /// die Wurzel des mittleren Quadrats beider Kanäle (0 … 1) – gleiche Einteilung wie <see cref="CalculatePeaks"/>.
    /// </summary>
    public float[] CalculateRms(int framesPerPeak)
    {
        int step = Math.Max(1, framesPerPeak);
        float[] levels = new float[(FrameCount + step - 1) / step];
        for (int levelIndex = 0; levelIndex < levels.Length; levelIndex++)
        {
            int start = levelIndex * step;
            int end = Math.Min(FrameCount, start + step);
            double sum = 0.0;
            for (int frameIndex = start; frameIndex < end; frameIndex++)
            {
                sum += (Left[frameIndex] * (double)Left[frameIndex]) + (Right[frameIndex] * (double)Right[frameIndex]);
            }

            int count = Math.Max(1, (end - start) * 2);
            levels[levelIndex] = (float)Math.Min(1.0, Math.Sqrt(sum / count));
        }

        return levels;
    }

    /// <summary>Ein Ausschnitt als neue Quelle.</summary>
    public AudioSource Slice(int startFrame, int frameCount)
    {
        int start = Math.Clamp(startFrame, 0, FrameCount);
        int count = Math.Clamp(frameCount, 0, FrameCount - start);
        return new AudioSource(Left.AsSpan(start, count).ToArray(), Right.AsSpan(start, count).ToArray(), SampleRate);
    }
}
