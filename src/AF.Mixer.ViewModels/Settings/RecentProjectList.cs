namespace AF.Mixer.ViewModels.Settings;

/// <summary>Ein zuletzt geöffnetes Projekt (Startseite, Menü „Zuletzt geöffnet“).</summary>
public sealed class RecentProjectEntry
{
    /// <summary>Vollständiger Pfad der Projektdatei.</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Projektname beim letzten Öffnen oder Speichern.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Zeitpunkt des letzten Öffnens oder Speicherns (UTC).</summary>
    public DateTime LastOpenedUtc { get; set; }
}

/// <summary>Pflegt die Liste „Zuletzt geöffnet“: neuestes zuerst, ohne Doppelte, höchstens zehn Einträge.</summary>
public static class RecentProjectList
{
    /// <summary>Größte Länge der Liste.</summary>
    public const int MaximumCount = 10;

    /// <summary>Setzt ein Projekt an den Anfang der Liste (ersetzt einen älteren Eintrag derselben Datei).</summary>
    public static void Remember(List<RecentProjectEntry> entries, string filePath, string name, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        string fullPath = FullPath(filePath);
        entries.RemoveAll(entry => SamePath(entry.FilePath, fullPath));
        entries.Insert(0, new RecentProjectEntry { FilePath = fullPath, Name = name ?? string.Empty, LastOpenedUtc = utcNow });
        if (entries.Count > MaximumCount)
        {
            entries.RemoveRange(MaximumCount, entries.Count - MaximumCount);
        }
    }

    /// <summary>Entfernt ein Projekt aus der Liste; true, wenn es darin stand.</summary>
    public static bool Forget(List<RecentProjectEntry> entries, string filePath)
    {
        ArgumentNullException.ThrowIfNull(entries);
        string fullPath = FullPath(filePath);
        return entries.RemoveAll(entry => SamePath(entry.FilePath, fullPath)) > 0;
    }

    /// <summary>Bereinigt eine gelesene Liste (leere und doppelte Einträge, Länge).</summary>
    public static List<RecentProjectEntry> Normalize(List<RecentProjectEntry>? entries)
    {
        List<RecentProjectEntry> result = [];
        foreach (RecentProjectEntry entry in entries ?? [])
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.FilePath) || result.Exists(existing => SamePath(existing.FilePath, entry.FilePath)))
            {
                continue;
            }

            entry.Name ??= string.Empty;
            result.Add(entry);
            if (result.Count == MaximumCount)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>Gleiche Datei (Windows: Groß- und Kleinschreibung egal).</summary>
    public static bool SamePath(string first, string second) => string.Equals(FullPath(first), FullPath(second), StringComparison.OrdinalIgnoreCase);

    private static string FullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path;
        }
    }
}
