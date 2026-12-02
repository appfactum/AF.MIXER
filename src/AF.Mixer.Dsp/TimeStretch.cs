namespace AF.Mixer.Dsp;

/// <summary>
/// Zeitdehnung ohne Tonhöhenänderung nach WSOLA: überlappende Hann-Fenster werden an der jeweils ähnlichsten Stelle
/// nahe der Sollposition gesetzt, damit keine Phasensprünge entstehen. Gemeinsam genutzt von der Audio-Bearbeitung
/// und AF Pads. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class TimeStretch
{
    /// <summary>Fensterlänge in Sekunden.</summary>
    public const double WindowSeconds = 0.045;

    /// <summary>Suchbereich um die Sollposition in Sekunden.</summary>
    public const double SearchSeconds = 0.012;

    /// <summary>Dehnt um einen festen Faktor (neue Länge ÷ alte Länge).</summary>
    /// <param name="left">Linker Kanal.</param>
    /// <param name="right">Rechter Kanal; dasselbe Feld wie <paramref name="left"/> bei Mono.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="lengthFactor">Neue Länge ÷ alte Länge.</param>
    public static (float[] Left, float[] Right) Stretch(float[] left, float[] right, double sampleRate, double lengthFactor)
    {
        ArgumentNullException.ThrowIfNull(left);
        return StretchToMap(left, right, sampleRate, outputPosition => outputPosition / lengthFactor, (int)Math.Ceiling(left.Length * lengthFactor));
    }

    /// <summary>
    /// Spielt die Quelle entlang einer Abbildung Ausgabe-Position → Quell-Position ab, ohne zu dehnen: Die Tonhöhe
    /// folgt der Geschwindigkeit wie bei einem Tonband. Zwischen den Abtastwerten wird kubisch interpoliert.
    /// </summary>
    public static (float[] Left, float[] Right) RepitchToMap(float[] left, float[] right, Func<double, double> outputToSourceFrame, int outputLength)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(outputToSourceFrame);
        bool isMono = ReferenceEquals(left, right);
        float[] outLeft = new float[Math.Max(0, outputLength)];
        float[] outRight = isMono ? outLeft : new float[outLeft.Length];
        int last = left.Length - 1;
        for (int outputPosition = 0; outputPosition < outLeft.Length; outputPosition++)
        {
            double position = outputToSourceFrame(outputPosition);
            if (!(position >= 0.0) || position > last)
            {
                continue;
            }

            int index = (int)position;
            float fraction = (float)(position - index);
            outLeft[outputPosition] = Cubic(left, index, fraction, last);
            if (!isMono)
            {
                outRight[outputPosition] = Cubic(right, index, fraction, last);
            }
        }

        return (outLeft, outRight);
    }

    private static float Cubic(float[] data, int index, float fraction, int last)
    {
        float before = data[Math.Max(0, index - 1)];
        float at = data[index];
        float after = data[Math.Min(last, index + 1)];
        float afterNext = data[Math.Min(last, index + 2)];
        // Catmull-Rom.
        float a = (-0.5f * before) + (1.5f * at) - (1.5f * after) + (0.5f * afterNext);
        float b = before - (2.5f * at) + (2f * after) - (0.5f * afterNext);
        float c = (-0.5f * before) + (0.5f * after);
        return (((((a * fraction) + b) * fraction) + c) * fraction) + at;
    }

    /// <summary>Dehnt nach einer Abbildung Ausgabe-Position → Quell-Position (beliebig veränderliche Dehnung).</summary>
    public static (float[] Left, float[] Right) StretchToMap(float[] left, float[] right, double sampleRate, Func<double, double> outputToSourceFrame, int outputLength)
        => StretchToMap(left, right, sampleRate, outputToSourceFrame, outputLength, WindowSeconds, SearchSeconds);

    /// <summary>
    /// Wie oben, mit wählbarer Fensterlänge und wählbarem Suchbereich: kurze Fenster halten Anschläge knackig,
    /// lange halten gehaltene Töne ruhig.
    /// </summary>
    public static (float[] Left, float[] Right) StretchToMap(float[] left, float[] right, double sampleRate, Func<double, double> outputToSourceFrame, int outputLength, double windowSeconds, double searchSeconds)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(outputToSourceFrame);
        int frameCount = left.Length;
        bool isMono = ReferenceEquals(left, right);
        int windowLength = Math.Max(64, (int)(windowSeconds * sampleRate)) & ~1;
        int hopOut = windowLength / 2;
        int searchRange = (int)(searchSeconds * sampleRate);
        float[] outLeft = new float[outputLength + windowLength];
        float[] outRight = isMono ? outLeft : new float[outLeft.Length];
        float[] window = new float[windowLength];
        for (int index = 0; index < windowLength; index++)
        {
            window[index] = (float)(0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / windowLength)));
        }

        int previousSourcePosition = 0;
        for (int outputPosition = 0, frameNumber = 0; outputPosition < outputLength; outputPosition += hopOut, frameNumber++)
        {
            int nominal = (int)Math.Round(outputToSourceFrame(outputPosition));
            int bestPosition = nominal;
            if (frameNumber > 0)
            {
                // Die natürliche Fortsetzung des letzten Fensters suchen und die ähnlichste Stelle nahe der Sollposition wählen.
                int continuation = previousSourcePosition + hopOut;
                double bestScore = double.NegativeInfinity;
                int searchStart = Math.Max(0, nominal - searchRange);
                int searchEnd = Math.Min(frameCount - windowLength, nominal + searchRange);
                for (int candidate = searchStart; candidate <= searchEnd; candidate += 3)
                {
                    double score = 0.0;
                    for (int index = 0; index < hopOut; index += 6)
                    {
                        int a = continuation + index;
                        int b = candidate + index;
                        if (a >= frameCount || b >= frameCount)
                        {
                            break;
                        }

                        score += (left[a] + right[a]) * (left[b] + right[b]);
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPosition = candidate;
                    }
                }
            }

            bestPosition = Math.Clamp(bestPosition, 0, Math.Max(0, frameCount - 1));
            for (int index = 0; index < windowLength; index++)
            {
                int sourceIndex = bestPosition + index;
                if (sourceIndex >= frameCount)
                {
                    break;
                }

                outLeft[outputPosition + index] += left[sourceIndex] * window[index];
                if (!isMono)
                {
                    outRight[outputPosition + index] += right[sourceIndex] * window[index];
                }
            }

            previousSourcePosition = bestPosition;
        }

        Array.Resize(ref outLeft, outputLength);
        outRight = isMono ? outLeft : outRight[..outputLength];
        return (outLeft, outRight);
    }
}
