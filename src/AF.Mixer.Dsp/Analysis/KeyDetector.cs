namespace AF.Mixer.Dsp.Analysis;

/// <summary>Erkannte Tonart.</summary>
/// <param name="RootPitchClass">Grundton 0 = C … 11 = H.</param>
/// <param name="IsMinor">Moll.</param>
/// <param name="Confidence">Sicherheit 0 … 1 (Abstand der besten zur zweitbesten Tonart).</param>
public readonly record struct KeyEstimate(int RootPitchClass, bool IsMinor, double Confidence)
{
    private static readonly string[] Names = ["C", "C♯", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B", "H"];

    /// <summary>Kurzer Name, z. B. „a-Moll“, „C-Dur“.</summary>
    public string Name => IsMinor ? Names[RootPitchClass].ToLowerInvariant() + "-Moll" : Names[RootPitchClass] + "-Dur";

    /// <summary>
    /// Kleinster Halbtonschritt in eine andere Tonart gleichen Geschlechts (−6 … +5); bei verschiedenem Geschlecht
    /// über die Paralleltonart (a-Moll entspricht C-Dur).
    /// </summary>
    public int SemitonesTo(KeyEstimate target)
    {
        int sourceRoot = IsMinor == target.IsMinor ? RootPitchClass : (IsMinor ? (RootPitchClass + 3) % 12 : (RootPitchClass + 9) % 12);
        int difference = (((target.RootPitchClass - sourceRoot) % 12) + 12) % 12;
        return difference > 5 ? difference - 12 : difference;
    }
}

/// <summary>Erkennt die Tonart eines Songs: Chromagramm gegen die Profile der 24 Tonarten (Krumhansl–Kessler).</summary>
public static class KeyDetector
{
    /// <summary>Erkennt die Tonart; null bei Stille.</summary>
    public static KeyEstimate? Detect(float[] mono, int sampleRate)
    {
        double[] chroma = AudioFeatures.Chroma(mono, sampleRate);
        return chroma.Sum() <= 0.0 ? null : FromChroma(chroma);
    }

    /// <summary>Tonart aus einem Chromagramm.</summary>
    public static KeyEstimate FromChroma(IReadOnlyList<double> chroma)
    {
        ArgumentNullException.ThrowIfNull(chroma);
        double best = double.NegativeInfinity, second = double.NegativeInfinity;
        int bestRoot = 0;
        bool bestMinor = false;
        double[] rotated = new double[12];
        for (int root = 0; root < 12; root++)
        {
            for (int degree = 0; degree < 12; degree++)
            {
                rotated[degree] = chroma[(root + degree) % 12];
            }

            foreach (bool isMinor in (bool[])[false, true])
            {
                double score = AudioFeatures.Correlation(rotated, isMinor ? AudioFeatures.MinorProfile : AudioFeatures.MajorProfile);
                if (score > best)
                {
                    second = best;
                    best = score;
                    bestRoot = root;
                    bestMinor = isMinor;
                }
                else if (score > second)
                {
                    second = score;
                }
            }
        }

        return new KeyEstimate(bestRoot, bestMinor, Math.Clamp((best - second) * 5.0, 0.0, 1.0));
    }
}
