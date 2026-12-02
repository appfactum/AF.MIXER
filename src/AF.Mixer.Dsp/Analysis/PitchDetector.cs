namespace AF.Mixer.Dsp.Analysis;

/// <summary>Erkannte Tonhöhe.</summary>
/// <param name="FrequencyHz">Grundfrequenz.</param>
/// <param name="NoteNumber">Nächste MIDI-Note.</param>
/// <param name="Cents">Abweichung von dieser Note in Cent (−50…+50).</param>
/// <param name="Clarity">Sicherheit 0…1 (1 = sehr klar periodisch).</param>
public readonly record struct PitchReading(double FrequencyHz, int NoteNumber, double Cents, double Clarity)
{
    private static readonly string[] SharpNames = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    /// <summary>Notenname mit Oktave (z. B. „A4“, „C#3“).</summary>
    public string NoteName => $"{SharpNames[((NoteNumber % 12) + 12) % 12]}{(NoteNumber / 12) - 1}";
}

/// <summary>
/// Tonhöhenerkennung nach dem YIN-Verfahren (de Cheveigné/Kawahara 2002): kumulativ normierte Differenzfunktion,
/// erste Periode unter der Schwelle, parabolische Verfeinerung. Für einstimmige Signale (Stimme, Gitarre, Bass).
/// </summary>
public static class PitchDetector
{
    /// <summary>Schwelle der normierten Differenz (kleiner = strenger).</summary>
    public const double Threshold = 0.15;

    /// <summary>Erkennt die Tonhöhe; null bei Stille, Rauschen oder mehrstimmigem Material.</summary>
    /// <param name="samples">Mono-Samples (mindestens 2 × längste Periode).</param>
    /// <param name="sampleRate">Abtastrate der Samples.</param>
    /// <param name="referenceA4">Stimmton (z. B. 440 Hz).</param>
    /// <param name="minimumFrequency">Tiefste gesuchte Frequenz.</param>
    /// <param name="maximumFrequency">Höchste gesuchte Frequenz.</param>
    public static PitchReading? Detect(ReadOnlySpan<float> samples, double sampleRate, double referenceA4 = 440.0, double minimumFrequency = 38.0, double maximumFrequency = 1_600.0)
    {
        int maximumLag = Math.Min(samples.Length / 2, (int)Math.Ceiling(sampleRate / minimumFrequency));
        int minimumLag = Math.Max(2, (int)Math.Floor(sampleRate / maximumFrequency));
        int windowLength = samples.Length - maximumLag;
        if (maximumLag <= minimumLag + 2 || windowLength < maximumLag)
        {
            return null;
        }

        double energy = 0.0;
        for (int index = 0; index < samples.Length; index++)
        {
            energy += samples[index] * samples[index];
        }

        if (energy / samples.Length < 1e-7)
        {
            return null;
        }

        double[] difference = new double[maximumLag + 1];
        for (int lag = 1; lag <= maximumLag; lag++)
        {
            double sum = 0.0;
            for (int index = 0; index < windowLength; index++)
            {
                double delta = samples[index] - samples[index + lag];
                sum += delta * delta;
            }

            difference[lag] = sum;
        }

        // Kumulativ normiert: d'(τ) = d(τ) · τ / Σ d(1…τ).
        double runningSum = 0.0;
        difference[0] = 1.0;
        for (int lag = 1; lag <= maximumLag; lag++)
        {
            runningSum += difference[lag];
            difference[lag] = runningSum > 0.0 ? difference[lag] * lag / runningSum : 1.0;
        }

        int bestLag = -1;
        for (int lag = minimumLag; lag < maximumLag; lag++)
        {
            if (difference[lag] < Threshold)
            {
                while (lag + 1 < maximumLag && difference[lag + 1] < difference[lag])
                {
                    lag++;
                }

                bestLag = lag;
                break;
            }
        }

        if (bestLag < 0)
        {
            return null;
        }

        double refinedLag = bestLag;
        if (bestLag > 1 && bestLag < maximumLag)
        {
            double previous = difference[bestLag - 1];
            double current = difference[bestLag];
            double next = difference[bestLag + 1];
            double denominator = previous - (2.0 * current) + next;
            if (Math.Abs(denominator) > 1e-12)
            {
                refinedLag += 0.5 * (previous - next) / denominator;
            }
        }

        double frequency = sampleRate / refinedLag;
        double exactNote = 69.0 + (12.0 * Math.Log2(frequency / referenceA4));
        int noteNumber = (int)Math.Round(exactNote);
        return new PitchReading(frequency, noteNumber, (exactNote - noteNumber) * 100.0, Math.Clamp(1.0 - difference[bestLag], 0.0, 1.0));
    }
}
