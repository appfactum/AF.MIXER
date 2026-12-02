namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Familien der Werks-Wavetables.</summary>
public static class WavetableFamilies
{
    /// <summary>Analog: Sinus, Dreieck, Säge, Rechteck, Pulsbreiten, Sync.</summary>
    public const string Analog = "Analog";

    /// <summary>Additiv: Obertonreihen, gerade/ungerade, Glocken, Zugriegel.</summary>
    public const string Additive = "Additive";

    /// <summary>Vokal: Formantfahrten.</summary>
    public const string Vocal = "Vocal";

    /// <summary>FM: Zwei-Operator-Fahrten.</summary>
    public const string Fm = "FM";

    /// <summary>Digital: PPG-artig, 8 Bit, Chip.</summary>
    public const string Digital = "Digital";

    /// <summary>Textur: Rauschspektren.</summary>
    public const string Texture = "Texture";

    /// <summary>Eigene, importierte Tabellen.</summary>
    public const string User = "User";
}

/// <summary>Beschreibung einer Werks-Wavetable.</summary>
/// <param name="Identifier">Kennung („analog.basic“).</param>
/// <param name="Name">Name in beiden Sprachen.</param>
/// <param name="Family">Familie (<see cref="WavetableFamilies"/>).</param>
/// <param name="Generate">Berechnet die Wellen.</param>
public sealed record WavetableInfo(string Identifier, LocalizedName Name, string Family, Func<float[][]> Generate);

/// <summary>
/// Die Werks-Wavetables von AF Wave. Alle Tabellen berechnet AF.MIXER selbst (keine fremden Aufnahmen); gleiche
/// Kennung ergibt immer dieselben Wellen.
/// </summary>
public static partial class WavetableFactoryTables
{
    /// <summary>Standardtabelle neuer Klänge.</summary>
    public const string DefaultIdentifier = "analog.basic";

    private const int Frames = 64;

    private static readonly Lazy<IReadOnlyList<WavetableInfo>> s_all = new(BuildAll);

    /// <summary>Alle Werkstabellen in der Reihenfolge des Menüs.</summary>
    public static IReadOnlyList<WavetableInfo> All => s_all.Value;

    /// <summary>Sucht eine Werkstabelle.</summary>
    public static WavetableInfo? Find(string? identifier) => All.FirstOrDefault(info => info.Identifier == identifier);

    private static List<WavetableInfo> BuildAll()
    {
        List<WavetableInfo> tables = [];
        AddAnalog(tables);
        AddAdditive(tables);
        AddMoreTables(tables);
        return tables;
    }

    /// <summary>Weitere Familien (Vokal, FM, Digital, Textur) aus den übrigen Teilen der Klasse.</summary>
    static partial void AddMoreTables(List<WavetableInfo> tables);

    // ---- Grundformen (bandbegrenzt aus Obertönen) ----

    /// <summary>Sägezahn mit <paramref name="harmonics"/> Obertönen.</summary>
    public static float[] Saw(int harmonics = WavetableSynthesis.HighestHarmonic)
        => WavetableSynthesis.FromHarmonics(harmonics, harmonic => 2.0 / (Math.PI * harmonic) * (harmonic % 2 == 0 ? -1.0 : 1.0));

    /// <summary>Rechteck.</summary>
    public static float[] Square(int harmonics = WavetableSynthesis.HighestHarmonic)
        => WavetableSynthesis.FromHarmonics(harmonics, harmonic => harmonic % 2 == 1 ? 4.0 / (Math.PI * harmonic) : 0.0);

    /// <summary>Dreieck.</summary>
    public static float[] Triangle(int harmonics = WavetableSynthesis.HighestHarmonic)
        => WavetableSynthesis.FromHarmonics(harmonics, harmonic => harmonic % 2 == 1 ? 8.0 / (Math.PI * Math.PI * harmonic * harmonic) * (((harmonic - 1) / 2) % 2 == 0 ? 1.0 : -1.0) : 0.0);

    /// <summary>Sinus.</summary>
    public static float[] Sine() => WavetableSynthesis.FromHarmonics(1, _ => 1.0);

    /// <summary>Puls mit Tastverhältnis <paramref name="width"/> (0 … 1).</summary>
    public static float[] Pulse(double width)
    {
        double duty = Math.Clamp(width, 0.005, 0.995);
        return WavetableSynthesis.FromHarmonics(WavetableSynthesis.HighestHarmonic,
            harmonic => 2.0 / (Math.PI * harmonic) * Math.Sin(Math.PI * harmonic * duty),
            harmonic => (Math.PI / 2.0) - (Math.PI * harmonic * duty));
    }

    private static void AddAnalog(List<WavetableInfo> tables)
    {
        tables.Add(new("analog.basic", new("Basic Shapes", "Grundformen"), WavetableFamilies.Analog,
            () => WavetableSynthesis.Morph(Frames, [Sine(), Triangle(), Saw(), Square()])));
        tables.Add(new("analog.pwm", new("Pulse Width", "Pulsbreite"), WavetableFamilies.Analog,
            () => WavetableSynthesis.Sequence(Frames, position => Pulse(0.5 - (0.48 * position)))));
        tables.Add(new("analog.sync", new("Sync Sweep", "Sync-Fahrt"), WavetableFamilies.Analog,
            () => WavetableSynthesis.Sequence(Frames, position =>
            {
                double ratio = 1.0 + (7.0 * position);
                return WavetableSynthesis.FromFunction(phase =>
                {
                    double slave = phase * ratio;
                    return (2.0 * (slave - Math.Floor(slave))) - 1.0;
                });
            })));
        tables.Add(new("analog.square-sync", new("Square Sync", "Rechteck-Sync"), WavetableFamilies.Analog,
            () => WavetableSynthesis.Sequence(Frames, position =>
            {
                double ratio = 1.0 + (5.0 * position);
                return WavetableSynthesis.FromFunction(phase =>
                {
                    double slave = phase * ratio;
                    return slave - Math.Floor(slave) < 0.5 ? 1.0 : -1.0;
                });
            })));
        tables.Add(new("analog.shark", new("Triangle to Saw", "Dreieck zu Säge"), WavetableFamilies.Analog,
            () => WavetableSynthesis.Sequence(Frames, position =>
            {
                // Haifischzahn: Anstieg wird kürzer, bis aus dem Dreieck ein Sägezahn wird.
                double rise = Math.Clamp(0.5 + (0.495 * position), 0.5, 0.995);
                return WavetableSynthesis.FromFunction(phase => phase < rise ? (2.0 * phase / rise) - 1.0 : 1.0 - (2.0 * (phase - rise) / (1.0 - rise)));
            })));
        tables.Add(new("analog.saw-filter", new("Filtered Saw", "Gefilterte Säge"), WavetableFamilies.Analog,
            () => WavetableSynthesis.Sequence(Frames, position =>
            {
                // Tiefpass-Fahrt im Spektrum mit einer Resonanzspitze, wie ein offener werdendes Filter.
                double cutoff = 1.0 + (Math.Pow(position, 2.0) * 120.0);
                return WavetableSynthesis.FromHarmonics(WavetableSynthesis.HighestHarmonic, harmonic =>
                {
                    double ratio = harmonic / cutoff;
                    double response = 1.0 / Math.Sqrt(1.0 + Math.Pow(ratio, 8.0));
                    double peak = 1.0 + (1.5 * Math.Exp(-Math.Pow((harmonic - cutoff) / Math.Max(1.0, cutoff * 0.15), 2.0)));
                    return 2.0 / (Math.PI * harmonic) * response * peak * (harmonic % 2 == 0 ? -1.0 : 1.0);
                });
            })));
    }

    private static void AddAdditive(List<WavetableInfo> tables)
    {
        tables.Add(new("additive.harmonics", new("Harmonic Series", "Obertonreihe"), WavetableFamilies.Additive,
            () => WavetableSynthesis.Sequence(Frames, position =>
            {
                // Welle für Welle kommt ein Oberton hinzu (1 … 64).
                int count = 1 + (int)Math.Round(position * 63.0);
                return WavetableSynthesis.FromHarmonics(count, harmonic => 1.0 / harmonic);
            })));
        tables.Add(new("additive.odd-even", new("Odd to Even", "Ungerade zu gerade"), WavetableFamilies.Additive,
            () => WavetableSynthesis.Sequence(Frames, position => WavetableSynthesis.FromHarmonics(48, harmonic =>
            {
                double odd = harmonic % 2 == 1 ? 1.0 - position : position;
                return (harmonic == 1 ? 1.0 : odd) / Math.Pow(harmonic, 0.9);
            }))));
        tables.Add(new("additive.bells", new("Bell Partials", "Glocken-Teiltöne"), WavetableFamilies.Additive,
            () => WavetableSynthesis.Sequence(Frames, position =>
            {
                // Glockenartige Teiltöne auf ganzzahligen Vielfachen, die mit der Position nach oben wandern.
                int[] partials = [1, 2, 3, 5, 7, 9, 12, 15, 19, 24];
                double shift = position * 3.0;
                return WavetableSynthesis.FromHarmonics(64, harmonic =>
                {
                    double sum = 0.0;
                    for (int index = 0; index < partials.Length; index++)
                    {
                        double center = partials[index] * (1.0 + (shift * index / partials.Length));
                        double distance = harmonic - center;
                        sum += Math.Exp(-distance * distance * 2.0) / (1.0 + (index * 0.35));
                    }

                    return sum;
                });
            })));
        tables.Add(new("additive.drawbars", new("Drawbar Organ", "Zugriegel-Orgel"), WavetableFamilies.Additive,
            () =>
            {
                // Registrierungen einer Tonrad-Orgel (8′ als Grundton: 8′, 4′, 2⅔′, 2′, 1⅗′, 1⅓′, 1′ = Obertöne 1, 2, 3, 4, 5, 6, 8).
                int[] harmonicOfBar = [1, 2, 3, 4, 5, 6, 8];
                int[][] registrations =
                [
                    [8, 0, 0, 0, 0, 0, 0],
                    [8, 8, 0, 0, 0, 0, 0],
                    [8, 8, 8, 0, 0, 0, 0],
                    [8, 6, 8, 4, 0, 0, 0],
                    [8, 8, 8, 8, 4, 0, 0],
                    [8, 8, 8, 8, 8, 6, 4],
                    [8, 8, 8, 8, 8, 8, 8],
                ];
                float[][] keyFrames = [.. registrations.Select(bars => WavetableSynthesis.FromHarmonics(8, harmonic =>
                {
                    int bar = Array.IndexOf(harmonicOfBar, harmonic);
                    return bar < 0 || bars[bar] == 0 ? 0.0 : Math.Pow(10.0, -3.0 * (8 - bars[bar]) / 20.0);
                }))];
                return WavetableSynthesis.Morph(Frames, keyFrames);
            }));
        tables.Add(new("additive.spectral-saw", new("Spectral Saw", "Spektral-Säge"), WavetableFamilies.Additive,
            () => WavetableSynthesis.Sequence(Frames, position =>
            {
                // Sägezahn, dessen Obertöne mit der Position zunehmend gestreckt werden (Neigung von −6 auf −2 dB/Oktave).
                double slope = 1.0 - (0.65 * position);
                return WavetableSynthesis.FromHarmonics(WavetableSynthesis.HighestHarmonic, harmonic => 1.0 / Math.Pow(harmonic, slope));
            })));
    }
}
