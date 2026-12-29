namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>Was die Oberfläche von AF Prisma zum Zeichnen braucht: Farben, Spektren, Brechung und die Kurve des Reliefs.</summary>
public static class PrismaPreview
{
    /// <summary>Tiefste gezeigte Frequenz.</summary>
    public const double LowestHertz = 40.0;

    /// <summary>Höchste gezeigte Frequenz.</summary>
    public const double HighestHertz = 16_000.0;

    /// <summary>Umfang des gezeichneten Reliefs in dB (ganz oben 0 dB).</summary>
    public const double ReliefRange = 60.0;

    /// <summary>Kennfarben von A und B (RGB): warmes und kühles Licht.</summary>
    public static IReadOnlyList<uint> SourceColors { get; } = [0xF6D696, 0x96C8FF];

    /// <summary>Spektrum einer Quelle; null bei Live-Eingang oder fehlender Datei. Rechnet beim ersten Mal, also nicht im Echtzeit-Thread aufrufen.</summary>
    public static PrismaSpectrum? SpectrumOf(PrismaSourceSettings source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return PrismaRuntime.Load(source);
    }

    /// <summary>Verstärkung des Reliefs in dB bei einer Frequenz.</summary>
    /// <param name="sound">Klang.</param>
    /// <param name="hertz">Frequenz.</param>
    /// <param name="octaves">Verschiebung durch Modulation und Schnellregler in Oktaven.</param>
    public static double ReliefDecibels(PrismaParameters sound, double hertz, double octaves = 0.0)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return PrismaVoice.ReliefDecibels(sound, hertz, octaves);
    }

    /// <summary>Tonhöhe eines Teiltons einer Quelle in Oktaven über der Taste.</summary>
    public static double OctavesOf(PrismaSourceSettings source, PrismaSpectrum? spectrum, int partial)
    {
        ArgumentNullException.ThrowIfNull(source);
        return (spectrum is null ? Math.Log2(partial + 1) : spectrum.IsHarmonic || partial < spectrum.PartialCount ? (partial < spectrum.PartialCount ? spectrum.OctavesOf(partial) : Math.Log2(partial + 1)) : spectrum.OctavesOf(spectrum.PartialCount - 1) + Math.Log2((partial + 1.0) / spectrum.PartialCount))
            + (source.PitchSemitones / 12.0) + (source.FineCents / 1_200.0);
    }

    /// <summary>
    /// Teiltöne vor und nach der Brechung in Oktaven über der Taste, wie sie bei einem A-Moll-Akkord ohne Modulation liegen.
    /// </summary>
    public static (double Before, double After)[] Refracted(PrismaParameters sound, IReadOnlyList<PrismaSpectrum?> spectra, int count)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(spectra);
        const int ChordMask = (1 << 9) | (1 << 0) | (1 << 4);
        const int ScaleMask = 0b1010_1011_0101;
        double share = sound.IsMorphSplit ? sound.MorphPitch : sound.Morph;
        int held = sound.MagnetTarget == PrismaMagnetTarget.Free ? 0 : (int)Math.Round(sound.Magnet * count);
        (double, double)[] partials = new (double, double)[count];
        for (int partial = 0; partial < count; partial++)
        {
            double first = OctavesOf(sound.Sources[0], spectra[0], partial);
            double before = first + ((OctavesOf(sound.Sources[1], spectra[1], partial) - first) * share);
            double after = Math.Log2(Math.Max(0.05, Math.Pow(2.0, before * (1.0 + (sound.Stretch * 0.5))) + (sound.Shift * 0.6 * Math.Min(1, partial))));
            if (partial < held)
            {
                int mask = sound.MagnetTarget switch { PrismaMagnetTarget.Scale => ScaleMask, PrismaMagnetTarget.Chord => ChordMask, _ => 0xFFF };
                double note = 57.0 + (after * 12.0);
                double nearest = double.MaxValue;
                for (int semitone = (int)note - 7; semitone <= note + 8; semitone++)
                {
                    nearest = (mask >> (((semitone % 12) + 12) % 12) & 1) != 0 && Math.Abs(semitone - note) < Math.Abs(nearest - note) ? semitone : nearest;
                }

                after = (nearest - 57.0) / 12.0;
            }

            partials[partial] = (before, after);
        }

        return partials;
    }
}
