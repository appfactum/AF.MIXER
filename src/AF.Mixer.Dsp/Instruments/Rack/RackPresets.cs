namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>Kategorien der Werks-Patches von AF.Rack.</summary>
public static class RackPresetCategories
{
    /// <summary>Grundpatches zum Lernen.</summary>
    public const string Basics = "AF.Rack · Basics";

    /// <summary>Sequenzen (Berliner Schule, Elektronik).</summary>
    public const string Sequences = "AF.Rack · Sequences";

    /// <summary>Bässe.</summary>
    public const string Bass = "AF.Rack · Bass";

    /// <summary>Leads.</summary>
    public const string Lead = "AF.Rack · Leads";

    /// <summary>Perkussion und Effekte.</summary>
    public const string Effects = "AF.Rack · Percussion & FX";

    /// <summary>Techno und Hardtrance der 90er (Matrix-Sequenzer).</summary>
    public const string Techno = "AF.Rack · Techno";

    /// <summary>Sprechende Patches (Stimme und Vocoder).</summary>
    public const string Vocoder = "AF.Rack · Vocoder";
}

/// <summary>Ein Werks-Patch mit Kategorie und zweisprachigen Notizen.</summary>
/// <param name="Preset">Kennung, Name und Erzeugung.</param>
/// <param name="Category">Kategorie im Klang-Browser.</param>
/// <param name="Notes">Spielhinweise (erscheinen im Notizfeld des Patches).</param>
public sealed record RackFactoryPatch(InstrumentPreset<RackPatch> Preset, string Category, LocalizedName Notes);

/// <summary>Werks-Patches von AF.Rack (die Patches selbst stehen in <see cref="RackFactoryPatches"/>).</summary>
public static class RackPresets
{
    /// <summary>Kennung des Grundpatches (Standard neuer Spuren).</summary>
    public const string DefaultIdentifier = "rack.basic";

    private static readonly Lazy<IReadOnlyList<RackFactoryPatch>> s_all = new(RackFactoryPatches.CreateAll);

    /// <summary>Alle Werks-Patches mit Kategorie und Notizen.</summary>
    public static IReadOnlyList<RackFactoryPatch> Factory => s_all.Value;

    /// <summary>Alle Werks-Patches.</summary>
    public static IReadOnlyList<InstrumentPreset<RackPatch>> All => [.. s_all.Value.Select(entry => entry.Preset)];

    /// <summary>Standard-Patch.</summary>
    public static InstrumentPreset<RackPatch> Default => FindByIdentifier(DefaultIdentifier) ?? All[0];

    /// <summary>Sucht einen Werks-Patch.</summary>
    public static InstrumentPreset<RackPatch>? FindByIdentifier(string? identifier)
        => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier)?.Preset;

    /// <summary>Kategorie eines Werks-Patches (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string? identifier)
        => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier)?.Category ?? string.Empty;

    /// <summary>Notizen eines Werks-Patches in der Sprache der Oberfläche (leer, wenn unbekannt).</summary>
    public static string NotesOf(string? identifier, CultureInfo culture)
        => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier)?.Notes.ForCulture(culture) ?? string.Empty;

    /// <summary>Kurzform für einen Werks-Patch.</summary>
    internal static RackFactoryPatch Patch(string identifier, string english, string german, string category, string notesEnglish, string notesGerman, Func<RackPatchBuilder, RackPatchBuilder> build)
    {
        LocalizedName notes = new(notesEnglish, notesGerman);
        return new RackFactoryPatch(
            new InstrumentPreset<RackPatch>(identifier, new LocalizedName(english, german), () =>
            {
                RackPatch patch = build(new RackPatchBuilder()).Build();
                patch.Notes = notes.ForCulture(CultureInfo.CurrentUICulture);
                return patch;
            }),
            category,
            notes);
    }
}
