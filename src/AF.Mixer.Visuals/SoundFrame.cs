namespace AF.Mixer.Visuals;

/// <summary>Der Klang eines Augenblicks: Frequenzbänder, Wellenform und Pegel, alles auf 0 … 1 gebracht.</summary>
public sealed class SoundFrame
{
    /// <summary>Anzahl der Frequenzbänder (35 Hz … 15 kHz, logarithmisch).</summary>
    public const int BandCount = 64;

    /// <summary>Punkte der Wellenform.</summary>
    public const int WaveCount = 96;

    /// <summary>Frequenzbänder, tief nach hoch.</summary>
    public float[] Bands { get; } = new float[BandCount];

    /// <summary>Wellenform −1 … 1.</summary>
    public float[] Wave { get; } = new float[WaveCount];

    /// <summary>Bass (bis etwa 130 Hz).</summary>
    public float Bass { get; private set; }

    /// <summary>Mitten.</summary>
    public float Middle { get; private set; }

    /// <summary>Höhen.</summary>
    public float High { get; private set; }

    /// <summary>Lautstärke.</summary>
    public float Level { get; set; }

    /// <summary>Aus dem Klang erkannter Bass-Schlag, abklingend (für Songs ohne Schlagzeug-Noten).</summary>
    public float BassOnset { get; set; }

    /// <summary>Aus dem Klang erkannter heller Schlag, abklingend.</summary>
    public float HighOnset { get; set; }

    /// <summary>True, wenn praktisch nichts klingt.</summary>
    public bool IsSilent { get; set; } = true;

    /// <summary>Fasst die Bänder zu Bass, Mitten und Höhen zusammen.</summary>
    public void Summarize()
    {
        Bass = average(0, 14);
        Middle = average(18, 42);
        High = average(44, BandCount);
    }

    /// <summary>Übernimmt einen anderen Klang und verstärkt oder dämpft dabei die Ausschläge.</summary>
    public void CopyFrom(SoundFrame source, float strength)
    {
        ArgumentNullException.ThrowIfNull(source);
        for (int band = 0; band < BandCount; band++)
        {
            Bands[band] = Math.Clamp(source.Bands[band] * strength, 0f, 1f);
        }

        source.Wave.CopyTo(Wave, 0);
        Level = Math.Clamp(source.Level * strength, 0f, 1f);
        BassOnset = source.BassOnset * strength;
        HighOnset = source.HighOnset * strength;
        IsSilent = source.IsSilent;
        Summarize();
    }

    private float average(int first, int end)
    {
        float sum = 0f;
        for (int band = first; band < end; band++)
        {
            sum += Bands[band];
        }

        return sum / (end - first);
    }
}
