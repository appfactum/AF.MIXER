using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Eingebaute Standardanordnungen der Instrument-Fenster (gelten, solange keine eigene gespeichert ist; „Standard“ in der
/// Titelleiste kehrt zu ihnen zurück). Alle eigenen Instrumente haben auf der Seite Klang vier feste Kästen (Signalweg,
/// Detailfeld, Pad, Leiste), die sich selbst anordnen; die früheren Anordnungen der FM-Seiten Operatoren und Modulation
/// sind mit der kompakten Oberfläche entfallen.
/// </summary>
public static class DefaultEditorLayouts
{
    /// <summary>Standardanordnung eines Bereichs („FmSynth|Fm|Sound|Expert“); null = automatische Anordnung.</summary>
    public static IReadOnlyList<EditorLayoutItem>? For(string scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return null;
    }
}
