using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playground;

/// <summary>
/// Ein Audio-Loop eines Platzes, fertig für die Wiedergabe: auf die Länge des Loops beim aktuellen Tempo gedehnt, in
/// der Abtastrate der Engine und (falls gewünscht) in der Tonart des Spielplatzes. Wird außerhalb des Audio-Threads
/// gerechnet und dann nur noch gelesen.
/// </summary>
public sealed class PlaygroundAudioClip
{
    /// <summary>Erzeugt den Clip aus fertig gerechneten Kanälen.</summary>
    /// <param name="left">Linker Kanal, genau eine Loop-Länge.</param>
    /// <param name="right">Rechter Kanal, so lang wie der linke.</param>
    /// <param name="lengthBeats">Länge des Loops in Schlägen.</param>
    /// <param name="gain">Pegel (linear).</param>
    /// <param name="isMuted">Stumm (läuft mit, ohne zu klingen).</param>
    public PlaygroundAudioClip(float[] left, float[] right, double lengthBeats, float gain, bool isMuted)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if (left.Length != right.Length || left.Length == 0)
        {
            throw new ArgumentException("Beide Kanäle müssen gleich lang und nicht leer sein.", nameof(right));
        }

        Left = left;
        Right = right;
        LengthBeats = lengthBeats;
        Gain = gain;
        IsMuted = isMuted;
    }

    /// <summary>Linker Kanal (eine Loop-Länge).</summary>
    public float[] Left { get; }

    /// <summary>Rechter Kanal (eine Loop-Länge).</summary>
    public float[] Right { get; }

    /// <summary>Länge des Loops in Schlägen.</summary>
    public double LengthBeats { get; }

    /// <summary>Pegel (linear).</summary>
    public float Gain { get; }

    /// <summary>Stumm.</summary>
    public bool IsMuted { get; }

    /// <summary>Speicherbedarf in Bytes.</summary>
    public long ByteCount => (long)Left.Length * sizeof(float) * 2;

    /// <summary>
    /// Rechnet einen Audio-Loop für die Wiedergabe: Ausschnitt ab <paramref name="startOffsetBeats"/> über
    /// <paramref name="lengthBeats"/> Schläge der Datei (im Tempo der Datei), gedehnt auf dieselbe Schlagzahl beim
    /// Zieltempo, transponiert und auf die genaue Länge gebracht. An Anfang und Ende 64 Frames Überblendung gegen Knacken.
    /// </summary>
    /// <param name="source">Die geladene Datei.</param>
    /// <param name="sampleRate">Abtastrate der Engine.</param>
    /// <param name="sourceTempo">Tempo der Datei (BPM; ≤ 0: wie das Zieltempo).</param>
    /// <param name="targetTempo">Tempo des Spielplatzes (BPM).</param>
    /// <param name="lengthBeats">Länge des Loops in Schlägen.</param>
    /// <param name="startOffsetBeats">Beginn in der Datei (Schläge).</param>
    /// <param name="semitones">Transposition in Halbtönen.</param>
    /// <param name="mode">Verfahren der Zeitdehnung.</param>
    /// <param name="gain">Pegel (linear).</param>
    /// <param name="isMuted">Stumm.</param>
    public static PlaygroundAudioClip Render(AudioSource source, double sampleRate, double sourceTempo, double targetTempo, double lengthBeats, double startOffsetBeats, int semitones, AudioStretchMode mode, float gain, bool isMuted)
    {
        ArgumentNullException.ThrowIfNull(source);
        double tempo = Math.Max(20.0, targetTempo);
        double fileTempo = sourceTempo > 0 ? sourceTempo : tempo;
        AudioSource resampled = Math.Abs(source.SampleRate - sampleRate) < 0.5 ? source : AudioProcessing.Resample(source, sampleRate);

        // Ausschnitt im Tempo der Datei; reicht die Datei nicht, wird mit Stille aufgefüllt, ein Versatz läuft im Kreis.
        int sourceFrames = Math.Max(1, (int)Math.Round(lengthBeats * 60.0 / fileTempo * sampleRate));
        int offsetFrames = (int)Math.Round(Math.Max(0.0, startOffsetBeats) * 60.0 / fileTempo * sampleRate);
        float[] regionLeft = new float[sourceFrames];
        float[] regionRight = new float[sourceFrames];
        int available = resampled.FrameCount;
        if (available > 0)
        {
            int start = offsetFrames % available;
            for (int frameIndex = 0; frameIndex < sourceFrames; frameIndex++)
            {
                int sourceIndex = start + frameIndex;
                if (sourceIndex >= available)
                {
                    if (offsetFrames == 0)
                    {
                        break;
                    }

                    sourceIndex -= available;
                    if (sourceIndex >= start)
                    {
                        break;
                    }
                }

                regionLeft[frameIndex] = resampled.Left[sourceIndex];
                regionRight[frameIndex] = resampled.Right[sourceIndex];
            }
        }

        AudioSource region = new(regionLeft, regionRight, sampleRate);
        double lengthFactor = fileTempo / tempo;
        AudioSource processed = Math.Abs(lengthFactor - 1.0) < 1e-4 && semitones == 0
            ? region
            : AudioProcessing.StretchAndTranspose(region, lengthFactor, semitones, mode);

        // Genau eine Loop-Länge beim Zieltempo.
        int targetFrames = Math.Max(1, (int)Math.Round(lengthBeats * 60.0 / tempo * sampleRate));
        float[] left = new float[targetFrames];
        float[] right = new float[targetFrames];
        int copied = Math.Min(targetFrames, processed.FrameCount);
        Array.Copy(processed.Left, left, copied);
        Array.Copy(processed.Right, right, copied);
        applyEdgeFades(left, right);
        return new PlaygroundAudioClip(left, right, lengthBeats, gain, isMuted);
    }

    // Kurze Blende an Anfang und Ende: Der Sprung vom Ende zum Anfang knackt nicht.
    private static void applyEdgeFades(float[] left, float[] right)
    {
        const int fadeFrames = 64;
        int count = Math.Min(fadeFrames, left.Length / 2);
        for (int frameIndex = 0; frameIndex < count; frameIndex++)
        {
            float factor = (frameIndex + 0.5f) / count;
            left[frameIndex] *= factor;
            right[frameIndex] *= factor;
            left[left.Length - 1 - frameIndex] *= factor;
            right[right.Length - 1 - frameIndex] *= factor;
        }
    }
}
