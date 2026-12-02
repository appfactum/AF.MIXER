namespace AF.Mixer.Dsp.Instruments;

/// <summary>Zweisprachiger Name eines Presets.</summary>
/// <param name="English">Englischer Name.</param>
/// <param name="German">Deutscher Name.</param>
public readonly record struct LocalizedName(string English, string German)
{
    /// <summary>Liefert den Namen passend zur Kultur (Deutsch bei „de“, sonst Englisch).</summary>
    public string ForCulture(CultureInfo culture)
        => culture.TwoLetterISOLanguageName == "de" ? German : English;
}

/// <summary>Ein Werks-Preset eines Instruments.</summary>
/// <typeparam name="TParameters">Parametertyp des Instruments.</typeparam>
/// <param name="Identifier">Stabiler, sprachneutraler Bezeichner für Projektdateien.</param>
/// <param name="Name">Angezeigter Name in beiden Sprachen.</param>
/// <param name="CreateParameters">Erzeugt jeweils frische Parameter.</param>
public sealed record InstrumentPreset<TParameters>(string Identifier, LocalizedName Name, Func<TParameters> CreateParameters);
