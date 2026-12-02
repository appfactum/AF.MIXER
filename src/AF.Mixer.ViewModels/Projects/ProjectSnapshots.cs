using System.Text.Json;
using System.Text.RegularExpressions;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Projects;

/// <summary>Wie ein gespeicherter Stand entstanden ist.</summary>
public enum ProjectSnapshotKind
{
    /// <summary>Beim Speichern.</summary>
    Save,

    /// <summary>Beim automatischen Speichern.</summary>
    Autosave,

    /// <summary>Der Stand vor einer Zeitreise (Wiederherstellen).</summary>
    Restore,

    /// <summary>Die Datei, wie sie vor dem ersten Speichern dieser Sitzung auf der Festplatte lag.</summary>
    Opened,

    /// <summary>Der Stand vor dem Master-Assistenten.</summary>
    Assistant,
}

/// <summary>Ein gespeicherter Stand eines Projekts (eine Datei im Ordner „Projekt.backups“).</summary>
/// <param name="FilePath">Datei des Stands.</param>
/// <param name="Time">Zeitpunkt (lokal).</param>
/// <param name="Kind">Art.</param>
/// <param name="SizeBytes">Dateigröße.</param>
/// <param name="Label">Markierung („Vor dem Mix“); leer = nicht markiert.</param>
public sealed record ProjectSnapshotInfo(string FilePath, DateTime Time, ProjectSnapshotKind Kind, long SizeBytes, string Label)
{
    /// <summary>True für markierte Stände (werden nie ausgedünnt).</summary>
    public bool IsPinned => Label.Length > 0;

    /// <summary>Dateiname.</summary>
    public string FileName => Path.GetFileName(FilePath);
}

/// <summary>
/// Projekt-Zeitreise: Jedes Speichern legt den gespeicherten Stand im Ordner „Projekt.backups“ ab. Ausgedünnt wird
/// statt einfach gelöscht – die letzten Stände bleiben immer, ältere einer je Stunde für den letzten Tag, danach einer
/// je Tag für 30 Tage; markierte Stände bleiben für immer.
/// </summary>
public static partial class ProjectSnapshots
{
    /// <summary>Datei mit den Markierungen im Stand-Ordner.</summary>
    public const string IndexFileName = "zeitreise.json";

    /// <summary>So lange bleibt je Stunde ein Stand.</summary>
    public static readonly TimeSpan HourlyWindow = TimeSpan.FromDays(1);

    /// <summary>So lange bleibt je Tag ein Stand.</summary>
    public static readonly TimeSpan DailyWindow = TimeSpan.FromDays(30);

    private const string TimeFormat = "yyyy-MM-dd HHmmss";

    private static readonly JsonSerializerOptions IndexOptions = new() { WriteIndented = true };

    /// <summary>Ordner der Stände zu einer Projektdatei.</summary>
    public static string FolderFor(string projectFilePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(projectFilePath);
        return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(projectFilePath)) ?? string.Empty, Path.GetFileNameWithoutExtension(projectFilePath) + ".backups");
    }

    /// <summary>Alle Stände einer Projektdatei, der neueste zuerst.</summary>
    public static IReadOnlyList<ProjectSnapshotInfo> List(string projectFilePath)
    {
        string folder = FolderFor(projectFilePath);
        if (!Directory.Exists(folder))
        {
            return [];
        }

        string projectName = Path.GetFileNameWithoutExtension(projectFilePath);
        Dictionary<string, string> labels = ReadLabels(folder);
        List<(ProjectSnapshotInfo Info, DateTime WrittenUtc)> snapshots = [];
        foreach (FileInfo file in new DirectoryInfo(folder).GetFiles("*" + ProjectSerializer.FileExtension))
        {
            (DateTime time, ProjectSnapshotKind kind) = TryParseFileName(file.Name, projectName) ?? (file.LastWriteTime, ProjectSnapshotKind.Save);
            snapshots.Add((new ProjectSnapshotInfo(file.FullName, time, kind, file.Length, labels.GetValueOrDefault(file.Name, string.Empty)), file.LastWriteTimeUtc));
        }

        // In derselben Sekunde entscheidet, welche Datei zuletzt geschrieben wurde.
        return [.. snapshots.OrderByDescending(snapshot => snapshot.Info.Time).ThenByDescending(snapshot => snapshot.WrittenUtc)
            .ThenByDescending(snapshot => snapshot.Info.FileName.Length).ThenByDescending(snapshot => snapshot.Info.FileName, StringComparer.Ordinal)
            .Select(snapshot => snapshot.Info)];
    }

    /// <summary>Legt die gespeicherte Projektdatei als Stand ab.</summary>
    /// <returns>Der neue Stand; null, wenn die Datei fehlt.</returns>
    public static ProjectSnapshotInfo? Create(string projectFilePath, ProjectSnapshotKind kind, DateTime time)
    {
        if (!File.Exists(projectFilePath))
        {
            return null;
        }

        string target = TargetPath(projectFilePath, kind, time);
        File.Copy(projectFilePath, target, overwrite: true);
        return new ProjectSnapshotInfo(target, TruncateToSeconds(time), kind, new FileInfo(target).Length, string.Empty);
    }

    /// <summary>Legt einen Stand aus JSON ab (der aktuelle, noch nicht gespeicherte Stand vor einer Zeitreise).</summary>
    public static ProjectSnapshotInfo CreateFromJson(string projectFilePath, string projectJson, ProjectSnapshotKind kind, DateTime time)
    {
        string target = TargetPath(projectFilePath, kind, time);
        File.WriteAllText(target, projectJson);
        return new ProjectSnapshotInfo(target, TruncateToSeconds(time), kind, new FileInfo(target).Length, string.Empty);
    }

    /// <summary>
    /// Vor dem Überschreiben: Liegt in der Projektdatei ein Stand, den noch kein gespeicherter Stand enthält (zum Beispiel
    /// aus einer älteren Version oder von außen geändert), wird er zuerst als „Beim Öffnen“ abgelegt.
    /// </summary>
    /// <returns>Der abgelegte Stand oder null.</returns>
    public static ProjectSnapshotInfo? KeepCurrentFile(string projectFilePath)
    {
        if (!File.Exists(projectFilePath))
        {
            return null;
        }

        DateTime fileTime = File.GetLastWriteTime(projectFilePath);
        IReadOnlyList<ProjectSnapshotInfo> snapshots = List(projectFilePath);
        ProjectSnapshotInfo? newest = snapshots.Count > 0 ? snapshots[0] : null;
        if (newest is not null && newest.Time >= TruncateToSeconds(fileTime).AddSeconds(-2))
        {
            return null;
        }

        return Create(projectFilePath, ProjectSnapshotKind.Opened, fileTime);
    }

    /// <summary>Dünnt die Stände aus; liefert die Anzahl gelöschter Dateien.</summary>
    /// <param name="projectFilePath">Projektdatei.</param>
    /// <param name="now">Jetzt.</param>
    /// <param name="keepRecent">So viele neueste Stände bleiben immer.</param>
    public static int Thin(string projectFilePath, DateTime now, int keepRecent)
    {
        IReadOnlyList<ProjectSnapshotInfo> snapshots = List(projectFilePath);
        int deleted = 0;
        foreach (int index in SelectForDeletion([.. snapshots.Select(snapshot => (snapshot.Time, snapshot.IsPinned))], now, keepRecent))
        {
            File.Delete(snapshots[index].FilePath);
            deleted++;
        }

        return deleted;
    }

    /// <summary>
    /// Wählt aus, welche Stände wegfallen (Liste nach Zeit, beliebig sortiert): markierte und die
    /// <paramref name="keepRecent"/> neuesten bleiben; sonst je Stunde einer für den letzten Tag, je Tag einer für 30 Tage.
    /// </summary>
    /// <returns>Indizes der zu löschenden Stände.</returns>
    public static IReadOnlyList<int> SelectForDeletion(IReadOnlyList<(DateTime Time, bool IsPinned)> snapshots, DateTime now, int keepRecent)
    {
        ArgumentNullException.ThrowIfNull(snapshots);
        int[] order = [.. Enumerable.Range(0, snapshots.Count).OrderByDescending(index => snapshots[index].Time)];
        HashSet<DateTime> coveredHours = [];
        HashSet<DateTime> coveredDays = [];
        List<int> deletions = [];
        for (int position = 0; position < order.Length; position++)
        {
            (DateTime time, bool isPinned) = snapshots[order[position]];
            TimeSpan age = now - time;
            DateTime hour = new(time.Year, time.Month, time.Day, time.Hour, 0, 0, time.Kind);
            DateTime day = time.Date;
            bool isProtected = isPinned || position < keepRecent;
            bool keep = isProtected
                || (age <= HourlyWindow && !coveredHours.Contains(hour))
                || (age > HourlyWindow && age <= DailyWindow && !coveredDays.Contains(day));
            if (keep)
            {
                coveredHours.Add(hour);
                coveredDays.Add(day);
            }
            else
            {
                deletions.Add(order[position]);
            }
        }

        return deletions;
    }

    /// <summary>Markiert einen Stand („Vor dem Mix“) oder hebt die Markierung auf (leerer Text).</summary>
    public static void SetLabel(ProjectSnapshotInfo snapshot, string label)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        string folder = Path.GetDirectoryName(snapshot.FilePath) ?? string.Empty;
        Dictionary<string, string> labels = ReadLabels(folder);
        string trimmed = (label ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            labels.Remove(snapshot.FileName);
        }
        else
        {
            labels[snapshot.FileName] = trimmed;
        }

        File.WriteAllText(Path.Combine(folder, IndexFileName), JsonSerializer.Serialize(labels, IndexOptions));
    }

    /// <summary>Dateiname eines Stands („Song 2026-11-19 153012 auto.afmix“).</summary>
    public static string FileNameFor(string projectName, DateTime time, ProjectSnapshotKind kind)
    {
        string suffix = kind switch
        {
            ProjectSnapshotKind.Autosave => " auto",
            ProjectSnapshotKind.Restore => " restore",
            ProjectSnapshotKind.Opened => " open",
            ProjectSnapshotKind.Assistant => " master",
            _ => string.Empty,
        };
        return projectName + " " + time.ToString(TimeFormat, CultureInfo.InvariantCulture) + suffix + ProjectSerializer.FileExtension;
    }

    /// <summary>Liest Zeit und Art aus einem Dateinamen; null bei fremden Dateien.</summary>
    public static (DateTime Time, ProjectSnapshotKind Kind)? TryParseFileName(string fileName, string projectName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(projectName);
        if (!fileName.StartsWith(projectName + " ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        Match match = SnapshotNamePattern().Match(fileName[(projectName.Length + 1)..]);
        if (!match.Success || !DateTime.TryParseExact(match.Groups["time"].Value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime time))
        {
            return null;
        }

        ProjectSnapshotKind kind = match.Groups["kind"].Value switch
        {
            "auto" => ProjectSnapshotKind.Autosave,
            "restore" => ProjectSnapshotKind.Restore,
            "open" => ProjectSnapshotKind.Opened,
            "master" => ProjectSnapshotKind.Assistant,
            _ => ProjectSnapshotKind.Save,
        };
        return (time, kind);
    }

    [GeneratedRegex(@"^(?<time>\d{4}-\d{2}-\d{2} \d{6})(?: (?<kind>auto|restore|open|master))?(?:-\d+)?\.afmix$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SnapshotNamePattern();

    // Zwei Stände in derselben Sekunde bekommen „-2“, „-3“ … angehängt.
    private static string TargetPath(string projectFilePath, ProjectSnapshotKind kind, DateTime time)
    {
        string folder = FolderFor(projectFilePath);
        Directory.CreateDirectory(folder);
        string fileName = FileNameFor(Path.GetFileNameWithoutExtension(projectFilePath), time, kind);
        string target = Path.Combine(folder, fileName);
        for (int number = 2; File.Exists(target); number++)
        {
            target = Path.Combine(folder, Path.GetFileNameWithoutExtension(fileName) + "-" + number.ToString(CultureInfo.InvariantCulture) + ProjectSerializer.FileExtension);
        }

        return target;
    }

    private static DateTime TruncateToSeconds(DateTime time) => new(time.Ticks - (time.Ticks % TimeSpan.TicksPerSecond), time.Kind);

    private static Dictionary<string, string> ReadLabels(string folder)
    {
        string indexPath = Path.Combine(folder, IndexFileName);
        try
        {
            return File.Exists(indexPath)
                ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(indexPath)) ?? []
                : [];
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
