namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Kategorien der Werksklänge von AF Wave.</summary>
public static class WavePresetCategories
{
    /// <summary>Bass.</summary>
    public const string Bass = "AF Wave · Bass";

    /// <summary>Lead.</summary>
    public const string Lead = "AF Wave · Lead";

    /// <summary>Flächen.</summary>
    public const string Pad = "AF Wave · Pads";

    /// <summary>Keys und Pluck.</summary>
    public const string KeysPluck = "AF Wave · Keys & Pluck";

    /// <summary>Bewegung.</summary>
    public const string Motion = "AF Wave · Motion";

    /// <summary>Textur.</summary>
    public const string Texture = "AF Wave · Texture";

    /// <summary>Effekte.</summary>
    public const string Effects = "AF Wave · FX";
}

/// <summary>Werksklänge von AF Wave (die Klänge selbst stehen in den übrigen Teilen der Klasse).</summary>
public static partial class WavePresets
{
    private static readonly Lazy<IReadOnlyList<(InstrumentPreset<WaveParameters> Preset, string Category)>> s_all = new(() =>
    {
        List<(InstrumentPreset<WaveParameters>, string)> presets = [];
        AddPresets(presets);
        return presets;
    });

    /// <summary>Standardklang neuer Spuren.</summary>
    public const string DefaultIdentifier = "wave.basic";

    /// <summary>Alle Werksklänge.</summary>
    public static IReadOnlyList<InstrumentPreset<WaveParameters>> All => [.. s_all.Value.Select(entry => entry.Preset)];

    /// <summary>Standardklang.</summary>
    public static InstrumentPreset<WaveParameters> Default => FindByIdentifier(DefaultIdentifier) ?? All[0];

    /// <summary>Sucht einen Werksklang.</summary>
    public static InstrumentPreset<WaveParameters>? FindByIdentifier(string? identifier)
        => s_all.Value.Select(entry => entry.Preset).FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string? identifier)
        => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier).Category ?? string.Empty;

    static partial void AddPresets(List<(InstrumentPreset<WaveParameters> Preset, string Category)> presets);

    /// <summary>Kurzform für einen Werksklang.</summary>
    internal static (InstrumentPreset<WaveParameters>, string) Preset(string identifier, string english, string german, string category, Action<WaveParameters> configure)
        => (new InstrumentPreset<WaveParameters>(identifier, new LocalizedName(english, german), () =>
        {
            WaveParameters parameters = new();
            configure(parameters);
            AddPerformanceControls(parameters);
            return parameters.Normalize();
        }), category);

    /// <summary>Stellt einen Oszillator ein.</summary>
    internal static WaveOscillatorSettings Osc(WaveParameters parameters, int index, string table, double position = 0.0, double level = 0.8, int unison = 1, double detune = 18.0)
    {
        WaveOscillatorSettings oscillator = parameters.Oscillators[index];
        oscillator.IsEnabled = true;
        oscillator.Table = table;
        oscillator.Position = position;
        oscillator.Level = level;
        oscillator.UnisonVoices = unison;
        oscillator.UnisonDetuneCents = detune;
        return oscillator;
    }
}
