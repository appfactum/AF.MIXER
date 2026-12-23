using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Swarm;

/// <summary>
/// Die Wellentabellen der Klangquellen von AF Schwarm: je Quelle acht verwandte Wellen, zwischen denen jede Stimme
/// langsam wandert – 64 Stimmen klingen dadurch nie gleich. Jede Tabelle wird einmal außerhalb des Echtzeit-Threads
/// berechnet und danach nur noch gelesen.
/// </summary>
public static class SwarmSources
{
    private const int FrameCount = 8;
    private static readonly Lazy<Wavetable>[] s_tables =
        [.. Enum.GetValues<SwarmSource>().Select(source => new Lazy<Wavetable>(() => create(source)))];

    /// <summary>Name einer Quelle in beiden Sprachen.</summary>
    public static LocalizedName NameOf(SwarmSource source) => source switch
    {
        SwarmSource.Synth => new("Synth", "Synth"),
        SwarmSource.Strings => new("Strings", "Streicher"),
        SwarmSource.Choir => new("Choir", "Chor"),
        SwarmSource.Brass => new("Brass", "Blech"),
        SwarmSource.Organ => new("Organ", "Orgel"),
        SwarmSource.Glass => new("Glass", "Glas"),
        SwarmSource.Pulse => new("Pulse", "Puls"),
        SwarmSource.Bells => new("Bells", "Glocken"),
        SwarmSource.Metal => new("Metal", "Metall"),
        _ => new("Sync", "Sync"),
    };

    /// <summary>Bandbegrenzte Tabelle einer Quelle (nicht im Echtzeit-Thread aufrufen: rechnet beim ersten Mal).</summary>
    public static Wavetable Get(SwarmSource source) => s_tables[(int)source].Value;

    /// <summary>Pegel der Schicht je Quelle, damit alle Quellen ähnlich laut sind.</summary>
    internal static double LevelOf(SwarmSource source) => source switch
    {
        SwarmSource.Choir => 1.15,
        SwarmSource.Brass => 0.95,
        SwarmSource.Organ => 0.62,
        SwarmSource.Glass => 0.85,
        SwarmSource.Pulse => 0.8,
        SwarmSource.Bells => 0.85,
        SwarmSource.Metal => 0.75,
        SwarmSource.Sync => 0.8,
        _ => 1.0,
    };

    private static Wavetable create(SwarmSource source)
    {
        const int All = WavetableSynthesis.HighestHarmonic;
        float[][] frames = WavetableSynthesis.Sequence(FrameCount, position => source switch
        {
            // Säge, deren gerade Obertöne sich leicht verschieben (wie zwei gegeneinander laufende Oszillatoren).
            SwarmSource.Synth => WavetableSynthesis.FromHarmonics(All, harmonic => 1.0 / harmonic * (1.0 + (0.45 * Math.Cos(Math.PI * harmonic * (0.12 + (0.5 * position)))))),
            SwarmSource.Strings => WavetableSynthesis.FromHarmonics(400, harmonic => (harmonic == 1 ? 0.8 : 1.0) / Math.Pow(harmonic, 1.08) * (1.0 + (0.4 * Math.Cos((harmonic * 1.7) + (position * 5.0))))),
            SwarmSource.Choir => WavetableSynthesis.FromHarmonics(300, harmonic => 1.0 / Math.Pow(harmonic, 0.8 + (0.2 * position))),
            SwarmSource.Brass => WavetableSynthesis.FromHarmonics(300, harmonic => Math.Min(1.0, (harmonic + 1.0) / (4.0 + (3.0 * position))) / Math.Pow(harmonic, 0.75 + (0.1 * position)) * Math.Exp(-harmonic / 60.0)),
            SwarmSource.Organ => WavetableSynthesis.FromHarmonics(16, harmonic => organPartial(harmonic, position)),
            SwarmSource.Glass => WavetableSynthesis.FromHarmonics(24, harmonic => glassPartial(harmonic, position)),
            SwarmSource.Pulse => WavetableSynthesis.FromHarmonics(All, harmonic => Math.Sin(Math.PI * harmonic * (0.5 - (0.36 * position))) / harmonic),
            SwarmSource.Bells => WavetableSynthesis.FromHarmonics(40, harmonic => bellPartial(harmonic, position)),
            SwarmSource.Metal => WavetableSynthesis.FromFunction(phase => Math.Sin(2.0 * Math.PI * (phase + ((0.12 + (0.3 * position)) * Math.Sin(2.0 * Math.PI * 7.0 * phase)) + (0.1 * Math.Sin(2.0 * Math.PI * 3.0 * phase))))),
            _ => WavetableSynthesis.FromFunction(phase => syncSaw(phase, 1.5 + (2.5 * position))),
        });
        Wavetable table = new("swarm." + source.ToString().ToLowerInvariant(), frames);
        table.EnsureBandLimited();
        return table;
    }

    private static double organPartial(int harmonic, double position) => harmonic switch
    {
        1 => 1.0,
        2 => 0.8,
        3 => 0.55 - (0.2 * position),
        4 => 0.6,
        6 => 0.2 + (0.2 * position),
        8 => 0.36,
        10 => 0.1,
        12 => 0.05 + (0.12 * position),
        16 => 0.14,
        _ => 0.0,
    };

    private static double glassPartial(int harmonic, double position) => harmonic switch
    {
        1 => 1.0,
        3 => 0.10 + (0.12 * position),
        4 => 0.36 - (0.16 * position),
        7 => 0.05,
        9 => 0.08 + (0.12 * position),
        14 => 0.04,
        19 => 0.05,
        _ => 0.0,
    };

    private static double bellPartial(int harmonic, double position) => harmonic switch
    {
        1 => 0.55,
        2 => 1.0,
        5 => 0.5 - (0.2 * position),
        8 => 0.32,
        11 => 0.12 + (0.2 * position),
        16 => 0.18,
        21 => 0.1 * position,
        29 => 0.08,
        _ => 0.0,
    };

    // Fenster nimmt dem Rücksprung am Periodenende die Härte.
    private static double syncSaw(double phase, double ratio)
    {
        double slave = phase * ratio;
        return ((2.0 * (slave - Math.Floor(slave))) - 1.0) * Math.Cos(phase * Math.PI / 2.0);
    }
}
