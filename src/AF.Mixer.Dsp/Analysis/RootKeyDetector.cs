namespace AF.Mixer.Dsp.Analysis;

/// <summary>Erkannter Grundton eines Samples.</summary>
/// <param name="Note">MIDI-Note.</param>
/// <param name="Cents">Abweichung in Cent (−50 … +50).</param>
/// <param name="Confidence">Sicherheit 0 … 1.</param>
/// <param name="IsPitchClassOnly">True, wenn nur die Tonklasse sicher ist (mehrstimmiges Material; Oktave geschätzt).</param>
public readonly record struct RootKeyEstimate(int Note, double Cents, double Confidence, bool IsPitchClassOnly);

/// <summary>
/// Erkennt den Grundton eines Samples: YIN über den eingeschwungenen Teil (nach dem Anschlag), Median aller sicheren
/// Messungen; bei mehrstimmigem Material die stärkste Tonklasse im Chromagramm.
/// </summary>
public static class RootKeyDetector
{
    private const int WindowLength = 4_096;

    /// <summary>Erkennt den Grundton; null bei Stille oder Geräusch.</summary>
    public static RootKeyEstimate? Detect(float[] mono, int sampleRate, double referenceA4 = 440.0)
    {
        ArgumentNullException.ThrowIfNull(mono);
        int skip = Math.Max((int)(0.02 * sampleRate), mono.Length / 10);
        int end = Math.Min(mono.Length, skip + (int)(1.5 * sampleRate));
        List<double> notes = [];
        int windows = 0;
        for (int offset = skip; offset + WindowLength <= end; offset += WindowLength / 2)
        {
            windows++;
            if (PitchDetector.Detect(mono.AsSpan(offset, WindowLength), sampleRate, referenceA4, 30.0, 2_000.0) is { Clarity: >= 0.85 } reading)
            {
                notes.Add(69.0 + (12.0 * Math.Log2(reading.FrequencyHz / referenceA4)));
            }
        }

        if (notes.Count >= Math.Max(2, windows * 0.4))
        {
            notes.Sort();
            double median = notes[notes.Count / 2];
            int note = Math.Clamp((int)Math.Round(median), 0, 127);
            return new RootKeyEstimate(note, Math.Round((median - note) * 100.0, 1), (double)notes.Count / Math.Max(1, windows), IsPitchClassOnly: false);
        }

        double[] chroma = AudioFeatures.Chroma(mono, sampleRate, skip, end);
        if (chroma.Sum() <= 0.0)
        {
            return null;
        }

        int pitchClass = Array.IndexOf(chroma, chroma.Max());
        double share = chroma[pitchClass];
        return share < 0.15 ? null : new RootKeyEstimate(60 + pitchClass, 0.0, Math.Clamp((share - 0.1) * 3.0, 0.0, 1.0), IsPitchClassOnly: true);
    }
}
