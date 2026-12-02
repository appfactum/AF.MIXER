namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Wellenformen der Operatoren als Tabellen mit je drei Bandbreiten (bis 64, 16 und 4 Obertöne): je höher der Ton,
/// desto weniger Obertöne, damit keine Spiegelfrequenzen entstehen. Spektralformen hängen von Skirt und Resonanz ab;
/// ihre Tabellen entstehen beim Laden eines Klangs (<see cref="Prepare"/>), nie im Echtzeit-Thread.
/// </summary>
public static class FmWaveTables
{
    /// <summary>Stützstellen je Tabelle.</summary>
    public const int TableSize = 2_048;

    /// <summary>Höchstzahl der Obertöne je Bandbreite.</summary>
    internal static readonly int[] HarmonicLimits = [64, 16, 4];

    private const int SpectralKeyCount = 3 * 8 * 8;
    private static readonly float[][]?[] FixedTables = new float[][]?[Enum.GetValues<FmWaveform>().Length];
    private static readonly float[][]?[] SpectralTables = new float[][]?[SpectralKeyCount];
    private static readonly int[] ResonancePeaks = [1, 2, 3, 4, 6, 8, 12, 16];
    private static readonly Lock CreationLock = new();

    /// <summary>Legt alle Tabellen an, die ein Klang braucht (außerhalb des Echtzeit-Threads aufrufen).</summary>
    public static void Prepare(FmPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        foreach (FmOperatorSettings op in patch.Operators)
        {
            if (op.IsEnabled)
            {
                _ = GetOrCreate(op.Waveform, op.Skirt, op.Resonance);
            }
        }
    }

    /// <summary>
    /// Tabellen (drei Bandbreiten) einer Wellenform; null für Sinus und Rauschen (eigene Wege) oder wenn noch nicht
    /// vorbereitet (dann klingt der Operator als Sinus). Echtzeitfähig: legt nichts an.
    /// </summary>
    public static float[][]? TryGet(FmWaveform waveform, int skirt, int resonance)
        => IsSpectral(waveform)
            ? Volatile.Read(ref SpectralTables[SpectralKey(waveform, skirt, resonance)])
            : waveform is FmWaveform.Sine or FmWaveform.Noise or FmWaveform.NoiseSampleAndHold ? null : Volatile.Read(ref FixedTables[(int)waveform]);

    /// <summary>Wert einer Tabelle an einer Phase (Zyklen, beliebig groß), linear interpoliert.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Lookup(float[] table, double phaseCycles)
    {
        double tablePosition = phaseCycles * TableSize;
        long wholePosition = (long)tablePosition;
        if (tablePosition < wholePosition)
        {
            wholePosition--;
        }

        double fraction = tablePosition - wholePosition;
        int lowerIndex = (int)(wholePosition & (TableSize - 1));
        float lowerValue = table[lowerIndex];
        return lowerValue + ((table[lowerIndex + 1] - lowerValue) * fraction);
    }

    /// <summary>Bandbreite (0–2) für einen Phasenschritt je Sample: so viele Obertöne, wie unter die halbe Abtastrate passen.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int BandFor(double phaseIncrement)
    {
        double harmonicsBelowNyquist = 0.5 / Math.Max(1e-9, phaseIncrement);
        return harmonicsBelowNyquist >= HarmonicLimits[0] ? 0 : harmonicsBelowNyquist >= HarmonicLimits[1] ? 1 : 2;
    }

    /// <summary>Tabellen einer Wellenform; legt sie bei Bedarf an (nicht im Echtzeit-Thread).</summary>
    public static float[][]? GetOrCreate(FmWaveform waveform, int skirt, int resonance)
    {
        float[][]? existing = TryGet(waveform, skirt, resonance);
        if (existing is not null || waveform is FmWaveform.Sine or FmWaveform.Noise or FmWaveform.NoiseSampleAndHold)
        {
            return existing;
        }

        lock (CreationLock)
        {
            existing = TryGet(waveform, skirt, resonance);
            if (existing is not null)
            {
                return existing;
            }

            float[][] created = [.. HarmonicLimits.Select(limit => CreateTable(waveform, Math.Clamp(skirt, 0, 7), Math.Clamp(resonance, 0, 7), limit))];
            if (IsSpectral(waveform))
            {
                Volatile.Write(ref SpectralTables[SpectralKey(waveform, skirt, resonance)], created);
            }
            else
            {
                Volatile.Write(ref FixedTables[(int)waveform], created);
            }

            return created;
        }
    }

    /// <summary>Lautstärke des Obertons <paramref name="harmonic"/> (1 = Grundton) einer Wellenform, vor der Normierung.</summary>
    internal static double HarmonicAmplitude(FmWaveform waveform, int skirt, int resonance, int harmonic)
    {
        int n = harmonic;
        switch (waveform)
        {
            case FmWaveform.Triangle:
                return n % 2 == 1 ? (((n - 1) / 2) % 2 == 0 ? 1.0 : -1.0) / (n * n) : 0.0;
            case FmWaveform.Saw:
                return 1.0 / n;
            case FmWaveform.Square:
                return n % 2 == 1 ? 1.0 / n : 0.0;
            case FmWaveform.Additive12:
                return n is 1 or 2 ? 1.0 : 0.0;
            case FmWaveform.Additive13:
                return n is 1 or 3 ? 1.0 : 0.0;
            case FmWaveform.Additive15:
                return n is 1 or 5 ? 1.0 : 0.0;
            case FmWaveform.Additive12345:
                return n <= 5 ? 1.0 : 0.0;
            case FmWaveform.SpectralAll or FmWaveform.SpectralOdd:
            {
                if (waveform == FmWaveform.SpectralOdd && n % 2 == 0)
                {
                    return 0.0;
                }

                // Skirt öffnet das Spektrum: 0 = nur der Grundton, 7 = alle 64 Obertöne mit 1/n (Säge bzw. Rechteck).
                double width = Math.Pow(2.0, skirt) * (skirt == 7 ? 1_000.0 : 1.0);
                double rollOff = n <= width ? 1.0 : Math.Exp(-(n - width) / Math.Max(0.5, width * 0.5));
                return rollOff / n;
            }

            case FmWaveform.SpectralResonant:
            {
                // Obertöne um eine Spitze (Resonanz 0–7 → Oberton 1–16); Skirt bestimmt die Breite.
                int peak = ResonancePeaks[resonance];
                double spread = 0.5 + (skirt * 0.75);
                double distance = n - peak;
                return Math.Exp(-(distance * distance) / (2.0 * spread * spread)) / Math.Sqrt(n);
            }

            default:
                return n == 1 ? 1.0 : 0.0;
        }
    }

    private static bool IsSpectral(FmWaveform waveform) => waveform is FmWaveform.SpectralAll or FmWaveform.SpectralOdd or FmWaveform.SpectralResonant;

    private static int SpectralKey(FmWaveform waveform, int skirt, int resonance)
    {
        int formIndex = waveform switch
        {
            FmWaveform.SpectralAll => 0,
            FmWaveform.SpectralOdd => 1,
            _ => 2,
        };
        int usedResonance = waveform == FmWaveform.SpectralResonant ? Math.Clamp(resonance, 0, 7) : 0;
        return (formIndex * 64) + (Math.Clamp(skirt, 0, 7) * 8) + usedResonance;
    }

    private static float[] CreateTable(FmWaveform waveform, int skirt, int resonance, int harmonicLimit)
    {
        double[] values = new double[TableSize + 1];
        if (waveform is FmWaveform.Sine12Bit or FmWaveform.Sine8Bit)
        {
            double steps = waveform == FmWaveform.Sine12Bit ? 2_047.0 : 127.0;
            for (int index = 0; index <= TableSize; index++)
            {
                values[index] = Math.Round(Math.Sin(2.0 * Math.PI * index / TableSize) * steps) / steps;
            }
        }
        else
        {
            for (int harmonic = 1; harmonic <= harmonicLimit; harmonic++)
            {
                double amplitude = HarmonicAmplitude(waveform, skirt, resonance, harmonic);
                if (Math.Abs(amplitude) < 1e-6)
                {
                    continue;
                }

                for (int index = 0; index <= TableSize; index++)
                {
                    values[index] += amplitude * Math.Sin(2.0 * Math.PI * harmonic * index / TableSize);
                }
            }
        }

        double peak = values.Max(Math.Abs);
        if (peak < 1e-9)
        {
            // Alle Obertöne über der Grenze (z. B. hohe Resonanzspitze bei hohen Tönen): Grundton statt Stille.
            for (int index = 0; index <= TableSize; index++)
            {
                values[index] = Math.Sin(2.0 * Math.PI * index / TableSize);
            }

            peak = 1.0;
        }
        float[] table = new float[TableSize + 1];
        for (int index = 0; index <= TableSize; index++)
        {
            table[index] = (float)(peak > 0.0 ? values[index] / peak : 0.0);
        }

        table[TableSize] = table[0];
        return table;
    }
}
