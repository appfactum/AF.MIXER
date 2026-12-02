namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Findet Anschläge (Transienten) in einer Aufnahme: die Stellen, an denen ein Ton oder Schlag beginnt. Grundlage für
/// Warp-Marker, Quantisieren und „An Anschlägen teilen“ im Audio-Editor.
/// Verfahren: Die Aufnahme wird in kurzen Schritten (etwa 3 ms) gemessen – Energie des Signals und, stärker gewichtet,
/// seiner Änderung von Probe zu Probe (betont helle, schnelle Einsätze). Ein Anschlag ist ein deutlicher Anstieg dieser
/// Kurve über ihren Durchschnitt der Umgebung; zwischen zwei Anschlägen liegt ein Mindestabstand.
/// </summary>
public static class TransientDetector
{
    /// <summary>Mindestabstand zweier Anschläge in Sekunden.</summary>
    public const double MinimumGapSeconds = 0.05;

    /// <summary>Findet die Anschläge.</summary>
    /// <param name="source">Aufnahme.</param>
    /// <param name="sensitivity">Empfindlichkeit 0 (nur sehr deutliche Anschläge) … 1 (auch leise).</param>
    /// <returns>Stellen in Sekunden ab Beginn der Aufnahme, aufsteigend.</returns>
    public static IReadOnlyList<double> Detect(AudioSource source, double sensitivity = 0.6)
    {
        ArgumentNullException.ThrowIfNull(source);
        double sampleRate = source.SampleRate;
        int hop = Math.Max(16, (int)Math.Round(sampleRate * 0.003));
        int frameCount = source.FrameCount / hop;
        if (frameCount < 8 || sampleRate <= 0.0)
        {
            return [];
        }

        // Kurve: logarithmische Energie je Schritt (Signal plus betonte Änderung).
        float[] left = source.Left;
        float[] right = source.Right;
        double[] level = new double[frameCount];
        float previousSample = 0f;
        for (int frame = 0; frame < frameCount; frame++)
        {
            double energy = 0.0;
            double difference = 0.0;
            int start = frame * hop;
            for (int index = start; index < start + hop; index++)
            {
                float sample = (left[index] + right[index]) * 0.5f;
                energy += sample * sample;
                float delta = sample - previousSample;
                difference += delta * delta;
                previousSample = sample;
            }

            level[frame] = Math.Log10(1e-9 + ((energy + (4.0 * difference)) / hop));
        }

        // Anstieg gegenüber dem Schritt davor (nur nach oben), leicht geglättet über zwei Schritte.
        double[] rise = new double[frameCount];
        for (int frame = 2; frame < frameCount; frame++)
        {
            rise[frame] = Math.Max(0.0, level[frame] - Math.Min(level[frame - 1], level[frame - 2]));
        }

        // Schwelle: Durchschnitt der Umgebung (±100 ms) plus ein fester Abstand, der mit der Empfindlichkeit sinkt.
        double clampedSensitivity = Math.Clamp(double.IsFinite(sensitivity) ? sensitivity : 0.6, 0.0, 1.0);
        double margin = 1.6 - (1.35 * clampedSensitivity);
        int neighbourhood = Math.Max(4, (int)Math.Round(0.1 * sampleRate / hop));
        int minimumGap = Math.Max(1, (int)Math.Round(MinimumGapSeconds * sampleRate / hop));
        double floorLevel = level.Max() - 4.5; // leiser als −45 dB unter dem lautesten Schritt: kein Anschlag
        double[] prefix = new double[frameCount + 1];
        for (int frame = 0; frame < frameCount; frame++)
        {
            prefix[frame + 1] = prefix[frame] + rise[frame];
        }

        List<double> onsets = [];
        int lastOnset = -minimumGap;
        for (int frame = 2; frame < frameCount - 1; frame++)
        {
            int from = Math.Max(0, frame - neighbourhood);
            int to = Math.Min(frameCount, frame + neighbourhood + 1);
            double average = (prefix[to] - prefix[from]) / (to - from);
            bool isPeak = rise[frame] >= rise[frame - 1] && rise[frame] > rise[frame + 1];
            if (!isPeak || rise[frame] < average + margin || level[frame] < floorLevel || frame - lastOnset < minimumGap)
            {
                continue;
            }

            // Der Anstieg beginnt meist einen Schritt früher: dorthin zurückgehen, solange die Kurve schon steigt.
            int onset = frame;
            while (onset > 1 && onset > lastOnset + 1 && rise[onset - 1] > rise[frame] * 0.25)
            {
                onset--;
            }

            onsets.Add(onset * hop / sampleRate);
            lastOnset = frame;
        }

        return onsets;
    }
}
