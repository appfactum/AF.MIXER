using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Organ;

/// <summary>Kategorien der Werksklänge der AF Organ.</summary>
public static class OrganPresetCategories
{
    /// <summary>Jazz.</summary>
    public const string Jazz = "AF Organ · Jazz";

    /// <summary>Gospel und Soul.</summary>
    public const string GospelSoul = "AF Organ · Gospel & Soul";

    /// <summary>Rock und Blues.</summary>
    public const string RockBlues = "AF Organ · Rock & Blues";

    /// <summary>Ballade und Pop.</summary>
    public const string BalladPop = "AF Organ · Ballad & Pop";

    /// <summary>Combo-Orgeln (Vox, Farfisa).</summary>
    public const string Combo = "AF Organ · Combo";

    /// <summary>Kirche und Flächen.</summary>
    public const string ChurchPads = "AF Organ · Church & Pads";

    /// <summary>Moderne Klänge und Effekte.</summary>
    public const string ModernEffects = "AF Organ · Modern & FX";
}

/// <summary>
/// Werksklänge der AF Organ: die fünf ursprünglichen Registrierungen (Kennungen und Klang unverändert, damit ältere
/// Projekte gleich klingen) und die Klänge in <c>OrganFactoryPresets.cs</c>.
/// </summary>
public static partial class OrganPresets
{
    /// <summary>Jazz: 888000000 mit Perkussion auf dem 3. Teilton.</summary>
    public static InstrumentPreset<TonewheelOrganParameters> JazzPercussion { get; } = new(
        "organ.jazz",
        new LocalizedName("Jazz Organ", "Jazz-Orgel"),
        () => new TonewheelOrganParameters
        {
            Drawbars = [8, 8, 8, 0, 0, 0, 0, 0, 0],
            IsPercussionEnabled = true,
            IsPercussionThirdHarmonic = true,
            IsPercussionFast = true,
            VibratoMode = OrganVibratoMode.Chorus3,
            KeyClick = 0.6,
            Drive = 0.15,
        });

    /// <summary>Gospel/Rock: alle Zugriegel voll, schneller Rotor, kräftige Übersteuerung.</summary>
    public static InstrumentPreset<TonewheelOrganParameters> FullGospel { get; } = new(
        "organ.full-gospel",
        new LocalizedName("Full Gospel Organ", "Volle Gospel-Orgel"),
        () => new TonewheelOrganParameters
        {
            Drawbars = [8, 8, 8, 8, 8, 8, 8, 8, 8],
            VibratoMode = OrganVibratoMode.Chorus3,
            KeyClick = 0.7,
            RotarySpeed = RotarySpeed.Fast,
            Drive = 0.45,
            Volume = 0.6,
        });

    /// <summary>Rock: 888800000, angezerrt.</summary>
    public static InstrumentPreset<TonewheelOrganParameters> RockOrgan { get; } = new(
        "organ.rock",
        new LocalizedName("Rock Organ", "Rock-Orgel"),
        () => new TonewheelOrganParameters
        {
            Drawbars = [8, 8, 8, 8, 0, 0, 0, 0, 0],
            VibratoMode = OrganVibratoMode.Off,
            KeyClick = 0.8,
            Drive = 0.7,
            Volume = 0.65,
        });

    /// <summary>Sanfte Ballade: 008800000, ohne Klick, langsamer Rotor.</summary>
    public static InstrumentPreset<TonewheelOrganParameters> SoftBallad { get; } = new(
        "organ.soft-ballad",
        new LocalizedName("Soft Ballad Organ", "Sanfte Balladen-Orgel"),
        () => new TonewheelOrganParameters
        {
            Drawbars = [0, 0, 8, 8, 0, 0, 0, 0, 0],
            VibratoMode = OrganVibratoMode.Chorus2,
            KeyClick = 0.1,
            Drive = 0.05,
            Volume = 0.9,
        });

    /// <summary>Kirchlich: 16′ und 8′ mit Aliquoten, ohne Rotor.</summary>
    public static InstrumentPreset<TonewheelOrganParameters> Cathedral { get; } = new(
        "organ.cathedral",
        new LocalizedName("Cathedral Organ", "Kathedral-Orgel"),
        () => new TonewheelOrganParameters
        {
            Drawbars = [8, 6, 8, 7, 4, 5, 2, 3, 4],
            VibratoMode = OrganVibratoMode.Off,
            KeyClick = 0.0,
            IsRotarySpeakerEnabled = false,
            Drive = 0.0,
            Volume = 0.7,
        });

    private static IReadOnlyList<InstrumentPreset<TonewheelOrganParameters>>? s_all;

    /// <summary>Alle Werksklänge, nach Kategorien geordnet.</summary>
    public static IReadOnlyList<InstrumentPreset<TonewheelOrganParameters>> All => s_all ??= BuildAll();

    /// <summary>Sucht ein Preset über seinen Bezeichner.</summary>
    public static InstrumentPreset<TonewheelOrganParameters>? FindByIdentifier(string identifier)
        => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string identifier) => Categories.TryGetValue(identifier, out string? category) ? category : string.Empty;
}
