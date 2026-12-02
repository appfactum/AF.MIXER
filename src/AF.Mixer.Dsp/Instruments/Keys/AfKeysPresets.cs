namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>Kategorien der Werksklänge der AF Keys.</summary>
public static class KeysPresetCategories
{
    /// <summary>Flügel.</summary>
    public const string Grand = "AF Keys · Grand";

    /// <summary>Klavier.</summary>
    public const string Upright = "AF Keys · Upright";

    /// <summary>E-Pianos.</summary>
    public const string Electric = "AF Keys · Electric";

    /// <summary>Clavinet und Cembalo.</summary>
    public const string Plucked = "AF Keys · Clav & Harpsichord";

    /// <summary>Layer- und Split-Klänge.</summary>
    public const string Combinations = "AF Keys · Layers & Splits";
}

/// <summary>
/// Werksklänge der AF Keys. Die sieben Kennungen der früheren Instrumente Flügel und E-Piano bleiben gültig, damit
/// ältere Projekte nach der Umstellung denselben Klang wählen.
/// </summary>
public static partial class AfKeysPresets
{
    private static Dictionary<string, string>? s_categories;
    private static IReadOnlyList<InstrumentPreset<KeysParameters>>? s_all;

    /// <summary>Konzertflügel (Standardklang neuer Spuren).</summary>
    public static InstrumentPreset<KeysParameters> ConcertGrand { get; } = Preset("piano.concert-grand", "Concert Grand", "Konzertflügel", KeysPresetCategories.Grand, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.ConcertGrand);
        s.RoomType = KeysRoomType.Hall;
        s.RoomAmount = 0.7;
        s.LayerA.Brightness = 0.65;
        s.Distance = 1.0;
    });

    /// <summary>Heller Pop-Flügel.</summary>
    public static InstrumentPreset<KeysParameters> BrightPop { get; } = Preset("piano.bright-pop", "Bright Pop Piano", "Helles Pop-Piano", KeysPresetCategories.Grand, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.PopGrand);
        s.LayerA.StereoWidth = 0.7;
        s.LayerA.IsCompressorOn = true;
        s.LayerA.CompressorAmount = 0.3;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.18;
        s.Distance = 0.2;
    });

    /// <summary>Saloon-Klavier.</summary>
    public static InstrumentPreset<KeysParameters> UprightSaloon { get; } = Preset("piano.upright-saloon", "Saloon Upright", "Saloon-Klavier", KeysPresetCategories.Upright, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Saloon);
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.15;
        s.StretchTuning = 0.6;
        s.Distance = 0.5;
    });

    /// <summary>Klassisches Tine-Piano.</summary>
    public static InstrumentPreset<KeysParameters> ClassicTine { get; } = Preset("epiano.classic-tine", "Classic Tine Piano", "Klassisches Tine-Piano", KeysPresetCategories.Electric, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerA.Bark = 0.45;
        s.LayerA.Bell = 0.35;
        s.LayerA.VariPanDepth = 0.35;
        s.LayerA.VariPanRateHz = 4.2;
        s.LayerA.Brightness = 0.55;
        s.RoomType = KeysRoomType.Plate;
        s.RoomAmount = 0.15;
        s.StretchTuning = 0.0;
    });

    /// <summary>Bellendes Tine-Piano.</summary>
    public static InstrumentPreset<KeysParameters> BarkingTine { get; } = Preset("epiano.barking-tine", "Barking Tine Piano", "Bellendes Tine-Piano", KeysPresetCategories.Electric, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerA.Bark = 0.9;
        s.LayerA.Bell = 0.55;
        s.LayerA.Voicing = 0.6;
        s.LayerA.VariPanDepth = 0.0;
        s.LayerA.Brightness = 0.8;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.12;
        s.StretchTuning = 0.0;
    });

    /// <summary>Sanftes Tine-Piano.</summary>
    public static InstrumentPreset<KeysParameters> MellowTine { get; } = Preset("epiano.mellow-tine", "Mellow Tine Piano", "Sanftes Tine-Piano", KeysPresetCategories.Electric, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerA.Bark = 0.15;
        s.LayerA.Bell = 0.2;
        s.LayerA.Voicing = 0.15;
        s.LayerA.VariPanDepth = 0.5;
        s.LayerA.VariPanRateHz = 3.2;
        s.LayerA.Brightness = 0.35;
        s.LayerA.DecayFactor = 1.2;
        s.RoomType = KeysRoomType.Plate;
        s.RoomAmount = 0.2;
        s.StretchTuning = 0.0;
    });

    /// <summary>Zungen-E-Piano.</summary>
    public static InstrumentPreset<KeysParameters> ReedPiano { get; } = Preset("epiano.reed", "Reed Piano", "Zungen-E-Piano", KeysPresetCategories.Electric, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Reed);
        s.LayerA.Bark = 0.6;
        s.LayerA.Bell = 0.1;
        s.LayerA.VariPanDepth = 0.3;
        s.LayerA.VariPanRateHz = 5.5;
        s.LayerA.Brightness = 0.7;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.12;
        s.StretchTuning = 0.0;
    });

    // Kategorien je Kennung; träge angelegt, weil die Klänge auf mehrere Dateien verteilt sind.
    private static Dictionary<string, string> Categories => s_categories ??= new(StringComparer.Ordinal);

    /// <summary>Alle Werksklänge, nach Kategorien geordnet.</summary>
    public static IReadOnlyList<InstrumentPreset<KeysParameters>> All => s_all ??= BuildAll();

    /// <summary>Sucht ein Preset über seinen Bezeichner.</summary>
    public static InstrumentPreset<KeysParameters>? FindByIdentifier(string identifier)
        => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string identifier)
    {
        _ = All;
        return Categories.TryGetValue(identifier, out string? category) ? category : string.Empty;
    }

    private static InstrumentPreset<KeysParameters> Preset(string identifier, string english, string german, string category, Action<KeysParameters> configure)
    {
        Categories[identifier] = category;
        return new InstrumentPreset<KeysParameters>(identifier, new LocalizedName(english, german), () =>
        {
            KeysParameters sound = new() { Name = english, Category = category };
            configure(sound);
            return sound.Normalize();
        });
    }
}
