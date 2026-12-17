namespace AF.Mixer.Dsp.Sampling;

/// <summary>
/// Pfade in heruntergeladene Sample-Bibliotheken (z. B. VCSL): Projekte speichern sie als
/// „afmixer-library:vcsl/Ordner/Datei.wav“, damit sie auf jedem Rechner gelten; aufgelöst wird gegen den Ordner der
/// Bibliotheken (Lokale Anwendungsdaten\AF.MIXER\Samples).
/// </summary>
public static class LibrarySamplePaths
{
    /// <summary>Vorsilbe der Bibliothekspfade.</summary>
    public const string Scheme = "afmixer-library:";

    /// <summary>Ordner aller Bibliotheken (Tests setzen einen eigenen).</summary>
    public static string Root { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "Samples");

    /// <summary>True, wenn der Pfad in eine Bibliothek zeigt.</summary>
    public static bool IsLibraryPath(string? path) => path?.StartsWith(Scheme, StringComparison.Ordinal) == true;

    /// <summary>Bibliothekspfad zu einem Pfad relativ zum Bibliotheksordner („vcsl/Ordner/Datei.wav“).</summary>
    public static string Create(string relativePath)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        return Scheme + relativePath.Replace('\\', '/');
    }

    /// <summary>Datei auf der Platte zu einem Pfad; andere Pfade unverändert.</summary>
    public static string Resolve(string path)
    {
        if (!IsLibraryPath(path))
        {
            return path;
        }

        string relative = path[Scheme.Length..];

        // Nur innerhalb des Bibliotheksordners: „..“ wird nicht aufgelöst.
        if (relative.Split('/').Any(segment => segment == ".."))
        {
            return string.Empty;
        }

        return Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));
    }
}
