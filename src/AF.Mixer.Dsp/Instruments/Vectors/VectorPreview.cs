namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>Bilder der Quellen für die Oberfläche: eine Periode der Welle, der Verlauf der Aufnahme, Rauschen.</summary>
public static class VectorPreview
{
    private const int ShownHarmonics = 40;

    /// <summary>Kennfarben der acht Plätze (0xRRGGBB): Punkt auf der Karte, Knopf und Balken derselben Quelle.</summary>
    public static IReadOnlyList<uint> SourceColors { get; } = [0xF0A53A, 0xF2745C, 0xC796F5, 0x84D68C, 0x78D6EC, 0xF4D66E, 0x5C96F5, 0xEC8CBE];

    /// <summary>
    /// Schreibt die Form einer Quelle (höchster Wert 1): eine Periode bei Wellen, die Hüllkurve mit Vorzeichen bei
    /// Aufnahmen. Berechnet beim ersten Mal die Wavetable, also nicht im Echtzeit-Thread aufrufen.
    /// </summary>
    public static void WaveOf(VectorSourceSettings source, Span<float> samples)
    {
        ArgumentNullException.ThrowIfNull(source);
        samples.Clear();
        switch (source.Kind)
        {
            case VectorSourceKind.Noise:
                for (int index = 0; index < samples.Length; index++)
                {
                    // Dunkles Rauschen langsam, helles schnell.
                    double pace = 0.25 + (0.75 * source.Position);
                    samples[index] = (float)((Math.Sin(index * 1.93 * pace) * Math.Sin((index * 2.71 * pace) + 1.0)) + (0.4 * Math.Sin(index * 5.3 * pace)));
                }

                break;
            case VectorSourceKind.Recording:
                if (VectorRecording.Load(source.FilePath) is { } recording)
                {
                    drawRecording(recording.Left, samples);
                }

                break;
            default:
                drawWave(VectorWave.Get(source.TableIdentifier, source.CustomTable), source.Position, samples);
                break;
        }

        float highest = 1e-6f;
        foreach (float sample in samples)
        {
            highest = MathF.Max(highest, MathF.Abs(sample));
        }

        if (highest > 1e-5f)
        {
            for (int index = 0; index < samples.Length; index++)
            {
                samples[index] /= highest;
            }
        }
    }

    private static void drawWave(VectorWave wave, double position, Span<float> samples)
    {
        Span<float> real = stackalloc float[ShownHarmonics + 1];
        Span<float> imaginary = stackalloc float[ShownHarmonics + 1];
        real.Clear();
        imaginary.Clear();
        wave.AddTo(real, imaginary, ShownHarmonics, position, 1f, 0.0);
        for (int index = 0; index < samples.Length; index++)
        {
            double sum = 0.0;
            for (int harmonic = 1; harmonic <= ShownHarmonics; harmonic++)
            {
                (double sine, double cosine) = Math.SinCos(Math.Tau * harmonic * index / samples.Length);
                sum += (real[harmonic] * cosine) - (imaginary[harmonic] * sine);
            }

            samples[index] = (float)sum;
        }
    }

    // Je Punkt der größte Ausschlag seines Abschnitts, abwechselnd nach oben und unten.
    private static void drawRecording(float[] recording, Span<float> samples)
    {
        for (int index = 0; index < samples.Length; index++)
        {
            int start = (int)((long)index * recording.Length / samples.Length);
            int end = (int)((long)(index + 1) * recording.Length / samples.Length);
            float peak = 0f;
            for (int place = start; place < end; place++)
            {
                peak = MathF.Max(peak, MathF.Abs(recording[place]));
            }

            samples[index] = index % 2 == 0 ? peak : -peak;
        }
    }
}
