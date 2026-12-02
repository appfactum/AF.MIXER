using AF.Mixer.Dsp;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Abtastraten-Wandlung und Time-Stretch für geladene Audiodateien und Loops. Läuft nicht im Echtzeit-Thread:
/// Ergebnisse werden vorab gerechnet und als neue <see cref="AudioSource"/> übergeben.
/// </summary>
public static class AudioProcessing
{
    /// <summary>
    /// Wandelt auf eine andere Abtastrate (bzw. ändert Tonhöhe und Tempo zugleich um <paramref name="rateFactor"/>)
    /// mit windowed-sinc-Interpolation (16 Stützstellen, Kaiser-Fenster) – ohne hörbare Spiegelfrequenzen.
    /// </summary>
    /// <param name="source">Quelle.</param>
    /// <param name="targetSampleRate">Ziel-Abtastrate.</param>
    /// <param name="rateFactor">Zusätzliche Abspielgeschwindigkeit (1 = gleich; 2 = doppelt so schnell und eine Oktave höher).</param>
    public static AudioSource Resample(AudioSource source, double targetSampleRate, double rateFactor = 1.0)
    {
        ArgumentNullException.ThrowIfNull(source);
        double step = source.SampleRate / targetSampleRate * rateFactor;
        if (Math.Abs(step - 1.0) < 1e-9)
        {
            return source.SampleRate == targetSampleRate ? source : new AudioSource(source.Left, source.Right, targetSampleRate);
        }

        int outputLength = (int)Math.Floor((source.FrameCount - 1) / step) + 1;
        float[] left = new float[Math.Max(0, outputLength)];
        float[] right = ReferenceEquals(source.Left, source.Right) ? left : new float[left.Length];
        double cutoff = Math.Min(1.0, 1.0 / step);
        const int halfTaps = 8;
        const int phaseCount = 512;
        const int tapCount = 2 * halfTaps;

        // Kernel-Tabelle für 512 Zwischenpositionen, je Zeile normiert (keine Pegeländerung).
        float[] kernel = new float[(phaseCount + 1) * tapCount];
        for (int phase = 0; phase <= phaseCount; phase++)
        {
            double fraction = phase / (double)phaseCount;
            double weightSum = 0.0;
            for (int tap = 0; tap < tapCount; tap++)
            {
                double distance = (tap - halfTaps + 1) - fraction;
                double sinc = Math.Abs(distance) < 1e-9 ? 1.0 : Math.Sin(Math.PI * distance * cutoff) / (Math.PI * distance * cutoff);
                double weight = sinc * KaiserWindow(distance / halfTaps);
                kernel[(phase * tapCount) + tap] = (float)weight;
                weightSum += weight;
            }

            for (int tap = 0; tap < tapCount; tap++)
            {
                kernel[(phase * tapCount) + tap] = (float)(kernel[(phase * tapCount) + tap] / weightSum);
            }
        }

        bool isMono = ReferenceEquals(left, right);
        for (int outputIndex = 0; outputIndex < left.Length; outputIndex++)
        {
            double position = outputIndex * step;
            int center = (int)Math.Floor(position);
            int kernelOffset = (int)Math.Round((position - center) * phaseCount) * tapCount;
            float sumLeft = 0f;
            float sumRight = 0f;
            int firstSource = center - halfTaps + 1;
            for (int tap = 0; tap < tapCount; tap++)
            {
                int sourceIndex = firstSource + tap;
                if ((uint)sourceIndex >= (uint)source.FrameCount)
                {
                    continue;
                }

                float weight = kernel[kernelOffset + tap];
                sumLeft += source.Left[sourceIndex] * weight;
                sumRight += source.Right[sourceIndex] * weight;
            }

            left[outputIndex] = sumLeft;
            if (!isMono)
            {
                right[outputIndex] = sumRight;
            }
        }

        return new AudioSource(left, right, targetSampleRate);
    }

    /// <summary>
    /// Ändert die Länge um <paramref name="lengthFactor"/> ohne Tonhöhenänderung (WSOLA: überlappende Fenster an der
    /// jeweils ähnlichsten Stelle, damit keine Phasensprünge entstehen) und transponiert um <paramref name="semitones"/>.
    /// </summary>
    /// <param name="source">Quelle.</param>
    /// <param name="lengthFactor">Neue Länge ÷ alte Länge (z. B. 92 → 120 BPM: 92/120).</param>
    /// <param name="semitones">Transposition in Halbtönen.</param>
    public static AudioSource StretchAndTranspose(AudioSource source, double lengthFactor, int semitones)
        => StretchAndTranspose(source, lengthFactor, semitones, AudioStretchMode.Automatic);

    /// <summary>Wie oben, mit wählbarer Art der Dehnung.</summary>
    /// <param name="source">Quelle.</param>
    /// <param name="lengthFactor">Neue Länge ÷ alte Länge.</param>
    /// <param name="semitones">Transposition in Halbtönen.</param>
    /// <param name="mode">Art der Dehnung.</param>
    public static AudioSource StretchAndTranspose(AudioSource source, double lengthFactor, int semitones, AudioStretchMode mode)
    {
        ArgumentNullException.ThrowIfNull(source);
        double pitchFactor = Math.Pow(2.0, semitones / 12.0);
        if (mode == AudioStretchMode.Repitch)
        {
            // Wie Tonband: Länge durch schnelleres/langsameres Abspielen; eine zusätzliche Transposition danach wie üblich.
            AudioSource repitched = Math.Abs(lengthFactor - 1.0) < 1e-6 ? source : Resample(source, source.SampleRate, 1.0 / lengthFactor);
            return semitones == 0 ? repitched : StretchAndTranspose(repitched, 1.0, semitones, AudioStretchMode.Automatic);
        }

        // Transponieren = länger strecken und danach schneller abspielen.
        double stretchFactor = lengthFactor * pitchFactor;
        AudioSource stretched = Math.Abs(stretchFactor - 1.0) < 1e-6 ? source : StretchCore(source, outputPosition => outputPosition / stretchFactor, (int)Math.Ceiling(source.FrameCount * stretchFactor), mode);
        return Math.Abs(pitchFactor - 1.0) < 1e-6 ? stretched : Resample(stretched, source.SampleRate, pitchFactor);
    }

    /// <summary>
    /// Ändert die Tonhöhe um <paramref name="semitones"/> (auch Bruchteile: 0,01 = 1 Cent), die Länge bleibt.
    /// </summary>
    /// <param name="source">Quelle.</param>
    /// <param name="semitones">Verschiebung in Halbtönen.</param>
    public static AudioSource PitchShift(AudioSource source, double semitones)
    {
        ArgumentNullException.ThrowIfNull(source);
        double pitchFactor = Math.Pow(2.0, semitones / 12.0);
        if (Math.Abs(pitchFactor - 1.0) < 1e-6 || source.FrameCount < 512)
        {
            return source;
        }

        return Resample(Stretch(source, pitchFactor), source.SampleRate, pitchFactor);
    }

    /// <summary>
    /// Verschiebt die Tonhöhe einzelner Abschnitte einer Aufnahme (Tonhöhenkorrektur einzelner Töne). Die Ränder jedes
    /// Abschnitts werden kurz übergeblendet, damit kein Knacken entsteht. Die Quelle bleibt unverändert.
    /// </summary>
    /// <param name="source">Quelle.</param>
    /// <param name="edits">Abschnitte: Beginn und Ende in Sekunden, Verschiebung in Halbtönen.</param>
    public static AudioSource ShiftSegments(AudioSource source, IReadOnlyList<(double StartSeconds, double EndSeconds, double Semitones)> edits)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(edits);
        float[] left = (float[])source.Left.Clone();
        float[] right = (float[])source.Right.Clone();
        int fade = Math.Max(8, (int)(0.008 * source.SampleRate));
        foreach ((double startSeconds, double endSeconds, double semitones) in edits)
        {
            int start = Math.Clamp((int)(startSeconds * source.SampleRate) - fade, 0, source.FrameCount);
            int end = Math.Clamp((int)(endSeconds * source.SampleRate) + fade, 0, source.FrameCount);
            int length = end - start;
            if (length < 1024 || Math.Abs(semitones) < 1e-4)
            {
                continue;
            }

            float[] segmentLeft = new float[length];
            float[] segmentRight = new float[length];
            Array.Copy(source.Left, start, segmentLeft, 0, length);
            Array.Copy(source.Right, start, segmentRight, 0, length);
            AudioSource shifted = PitchShift(new AudioSource(segmentLeft, segmentRight, source.SampleRate), semitones);
            int usable = Math.Min(length, shifted.FrameCount);
            for (int index = 0; index < usable; index++)
            {
                // Am Anfang und Ende weich vom Original in die verschobene Fassung und zurück.
                float weight = Math.Min(1f, Math.Min(index, usable - 1 - index) / (float)fade);
                left[start + index] = (source.Left[start + index] * (1f - weight)) + (shifted.Left[index] * weight);
                right[start + index] = (source.Right[start + index] * (1f - weight)) + (shifted.Right[index] * weight);
            }
        }

        return new AudioSource(left, right, source.SampleRate);
    }

    /// <summary>Kleinste Transposition (−6 … +5 Halbtöne) von einer Tonart zur anderen.</summary>
    public static int SemitonesBetweenKeys(int sourceRootPitchClass, int targetRootPitchClass)
    {
        int difference = ((targetRootPitchClass - sourceRootPitchClass) % 12 + 12) % 12;
        return difference > 5 ? difference - 12 : difference;
    }

    /// <summary>Spielt eine Quelle rückwärts (neue Quelle).</summary>
    public static AudioSource Reverse(AudioSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        float[] left = [.. source.Left];
        Array.Reverse(left);
        float[] right;
        if (ReferenceEquals(source.Left, source.Right))
        {
            right = left;
        }
        else
        {
            right = [.. source.Right];
            Array.Reverse(right);
        }

        return new AudioSource(left, right, source.SampleRate);
    }

    /// <summary>
    /// Zeitdehnung mit veränderlichem Verhältnis (WSOLA wie <see cref="StretchAndTranspose(AudioSource, double, int)"/>): Für jede Ausgabeposition
    /// liefert <paramref name="outputToSourceFrame"/> die Sollposition in der Quelle. So folgt Audio Tempowechseln und
    /// Warp-Markern in einem Durchgang, ohne Nahtstellen.
    /// </summary>
    /// <param name="source">Quelle.</param>
    /// <param name="outputToSourceFrame">Ausgabe-Frame → Quell-Frame (monoton steigend).</param>
    /// <param name="outputLength">Länge der Ausgabe in Frames.</param>
    public static AudioSource StretchToMap(AudioSource source, Func<double, double> outputToSourceFrame, int outputLength)
        => StretchToMap(source, outputToSourceFrame, outputLength, AudioStretchMode.Automatic);

    /// <summary>Wie oben, mit wählbarer Art der Dehnung.</summary>
    /// <param name="source">Quelle.</param>
    /// <param name="outputToSourceFrame">Ausgabe-Frame → Quell-Frame (monoton steigend).</param>
    /// <param name="outputLength">Länge der Ausgabe in Frames.</param>
    /// <param name="mode">Art der Dehnung.</param>
    public static AudioSource StretchToMap(AudioSource source, Func<double, double> outputToSourceFrame, int outputLength, AudioStretchMode mode)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(outputToSourceFrame);
        return StretchCore(source, outputToSourceFrame, Math.Max(0, outputLength), mode);
    }

    private static AudioSource Stretch(AudioSource source, double stretchFactor)
        => StretchCore(source, outputPosition => outputPosition / stretchFactor, (int)Math.Ceiling(source.FrameCount * stretchFactor), AudioStretchMode.Automatic);

    private static AudioSource StretchCore(AudioSource source, Func<double, double> outputToSourceFrame, int outputLength, AudioStretchMode mode)
    {
        (float[] left, float[] right) = mode switch
        {
            AudioStretchMode.Repitch => TimeStretch.RepitchToMap(source.Left, source.Right, outputToSourceFrame, outputLength),
            // Kurze Fenster: Anschläge verschmieren nicht. Lange Fenster: gehaltene Töne flattern nicht.
            AudioStretchMode.Rhythmic => TimeStretch.StretchToMap(source.Left, source.Right, source.SampleRate, outputToSourceFrame, outputLength, 0.022, 0.007),
            AudioStretchMode.Tonal => TimeStretch.StretchToMap(source.Left, source.Right, source.SampleRate, outputToSourceFrame, outputLength, 0.085, 0.018),
            _ => TimeStretch.StretchToMap(source.Left, source.Right, source.SampleRate, outputToSourceFrame, outputLength),
        };
        return new AudioSource(left, right, source.SampleRate);
    }

    private static double KaiserWindow(double normalizedPosition)
    {
        const double beta = 6.0;
        double x = Math.Clamp(normalizedPosition, -1.0, 1.0);
        return BesselI0(beta * Math.Sqrt(1.0 - (x * x))) / BesselI0(beta);
    }

    private static double BesselI0(double value)
    {
        double sum = 1.0;
        double term = 1.0;
        double halfValue = value / 2.0;
        for (int k = 1; k < 25; k++)
        {
            term *= halfValue / k;
            sum += term * term;
        }

        return sum;
    }
}
