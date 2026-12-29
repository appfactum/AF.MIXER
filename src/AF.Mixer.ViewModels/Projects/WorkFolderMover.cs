using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Projects;

/// <summary>Ergebnis eines Umzugs des Arbeitsordners.</summary>
/// <param name="MovedEntryCount">Verschobene Dateien und Ordner der obersten Ebene.</param>
/// <param name="RenamedFileCount">Dateien, die wegen eines gleichnamigen Ziels einen neuen Namen bekamen.</param>
/// <param name="UpdatedProjectCount">Projektdateien (auch Sicherungen), deren Pfade angepasst wurden.</param>
/// <param name="FailedPaths">Was sich nicht verschieben ließ (bleibt im alten Ordner).</param>
public sealed record WorkFolderMoveResult(int MovedEntryCount, int RenamedFileCount, int UpdatedProjectCount, IReadOnlyList<string> FailedPaths);

/// <summary>
/// Zieht den Arbeitsordner (Projekte, eigene Presets) um: verschiebt den gesamten Inhalt in den neuen Ordner,
/// führt gleichnamige Ordner zusammen, benennt gleichnamige Dateien um und passt in allen Projektdateien die
/// Pfade an, die in den alten Ordner zeigten (Arbeitsverzeichnis, Aufnahmen, Sound-Dateien).
/// </summary>
public static class WorkFolderMover
{
    /// <summary>Vollständiger Pfad ohne abschließenden Trenner.</summary>
    public static string Normalize(string folder)
        => Path.TrimEndingDirectorySeparator(Path.GetFullPath((folder ?? string.Empty).Trim()));

    /// <summary>True, wenn beide Pfade denselben Ordner meinen.</summary>
    public static bool IsSameFolder(string firstFolder, string secondFolder)
        => string.Equals(Normalize(firstFolder), Normalize(secondFolder), StringComparison.OrdinalIgnoreCase);

    /// <summary>True, wenn ein Ordner im anderen liegt (dann ist kein Umzug möglich).</summary>
    public static bool IsNested(string firstFolder, string secondFolder)
    {
        string first = Normalize(firstFolder) + Path.DirectorySeparatorChar;
        string second = Normalize(secondFolder) + Path.DirectorySeparatorChar;
        return !string.Equals(first, second, StringComparison.OrdinalIgnoreCase)
            && (first.StartsWith(second, StringComparison.OrdinalIgnoreCase) || second.StartsWith(first, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>True, wenn der Ordner existiert und etwas enthält.</summary>
    public static bool HasContent(string folder) => Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();

    /// <summary>Ersetzt den alten Ordner am Anfang eines absoluten Pfads durch den neuen; andere Pfade bleiben.</summary>
    public static string Remap(string path, string oldFolder, string newFolder)
    {
        if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path))
        {
            return path;
        }

        string oldRoot = Normalize(oldFolder);
        if (string.Equals(Path.TrimEndingDirectorySeparator(path), oldRoot, StringComparison.OrdinalIgnoreCase))
        {
            return Normalize(newFolder);
        }

        return path.StartsWith(oldRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(Normalize(newFolder), path[(oldRoot.Length + 1)..])
            : path;
    }

    /// <summary>Passt alle Pfade eines Projekts an; true, wenn sich etwas geändert hat.</summary>
    public static bool RemapProject(ProjectDocument project, string oldFolder, string newFolder)
    {
        ArgumentNullException.ThrowIfNull(project);
        bool isChanged = false;
        string Update(string path)
        {
            string remapped = Remap(path, oldFolder, newFolder);
            isChanged |= !string.Equals(remapped, path, StringComparison.Ordinal);
            return remapped;
        }

        project.WorkingDirectory = Update(project.WorkingDirectory);
        foreach (TrackDefinition track in project.Tracks)
        {
            track.SoundFilePath = Update(track.SoundFilePath);
            IEnumerable<MidiClipDefinition> clips = track.Clips.Concat(track.LauncherSlots.Select(slot => slot.Clip));
            foreach (AudioTakeDefinition take in clips.Where(clip => clip?.Audio is not null).SelectMany(clip => clip.Audio!.Takes))
            {
                take.FilePath = Update(take.FilePath);
                if (take.Ara is { RenderedFilePath.Length: > 0 } ara)
                {
                    ara.RenderedFilePath = Update(ara.RenderedFilePath);
                }
            }
        }

        foreach (VoiceSourceDefinition voice in project.AllVoices())
        {
            voice.FilePath = Update(voice.FilePath);
        }

        return isChanged;
    }

    /// <summary>
    /// Verschiebt den gesamten Inhalt von <paramref name="oldFolder"/> nach <paramref name="newFolder"/> und passt die
    /// Projektdateien an. Der alte Ordner wird entfernt, wenn er danach leer ist.
    /// </summary>
    /// <exception cref="ArgumentException">Die Ordner sind gleich oder liegen ineinander.</exception>
    public static WorkFolderMoveResult Move(string oldFolder, string newFolder)
    {
        string source = Normalize(oldFolder);
        string target = Normalize(newFolder);
        if (IsSameFolder(source, target) || IsNested(source, target))
        {
            throw new ArgumentException("Source and target folder must be different and must not contain each other.", nameof(newFolder));
        }

        Directory.CreateDirectory(target);
        List<string> failed = [];
        int moved = 0;
        int renamed = 0;
        if (Directory.Exists(source))
        {
            foreach (string entry in Directory.EnumerateFileSystemEntries(source).ToList())
            {
                if (MoveEntry(entry, Path.Combine(target, Path.GetFileName(entry)), failed, ref renamed))
                {
                    moved++;
                }
            }

            TryDeleteIfEmpty(source);
        }

        int updated = 0;
        foreach (string projectFile in Directory.EnumerateFiles(target, "*" + ProjectSerializer.FileExtension, SearchOption.AllDirectories))
        {
            try
            {
                ProjectDocument project = ProjectSerializer.FromJson(File.ReadAllText(projectFile));
                if (RemapProject(project, source, target))
                {
                    File.WriteAllText(projectFile, ProjectSerializer.ToFileJson(project));
                    updated++;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
            {
                failed.Add(projectFile);
            }
        }

        return new WorkFolderMoveResult(moved, renamed, updated, failed);
    }

    private static bool MoveEntry(string sourcePath, string targetPath, List<string> failed, ref int renamed)
    {
        try
        {
            if (Directory.Exists(sourcePath))
            {
                if (!Directory.Exists(targetPath) && !File.Exists(targetPath) && TryMoveDirectory(sourcePath, targetPath))
                {
                    return true;
                }

                // Ziel gibt es schon oder anderes Laufwerk: Ordner zusammenführen, Eintrag für Eintrag.
                Directory.CreateDirectory(targetPath);
                bool isComplete = true;
                foreach (string child in Directory.EnumerateFileSystemEntries(sourcePath).ToList())
                {
                    isComplete &= MoveEntry(child, Path.Combine(targetPath, Path.GetFileName(child)), failed, ref renamed);
                }

                TryDeleteIfEmpty(sourcePath);
                return isComplete;
            }

            string finalPath = targetPath;
            if (File.Exists(finalPath) || Directory.Exists(finalPath))
            {
                finalPath = FreeName(targetPath);
                renamed++;
            }

            File.Move(sourcePath, finalPath);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            failed.Add(sourcePath);
            return false;
        }
    }

    private static bool TryMoveDirectory(string sourcePath, string targetPath)
    {
        try
        {
            Directory.Move(sourcePath, targetPath);
            return true;
        }
        catch (IOException)
        {
            // Directory.Move geht nicht über Laufwerksgrenzen – dann einzeln verschieben.
            return false;
        }
    }

    private static string FreeName(string desiredPath)
    {
        string directory = Path.GetDirectoryName(desiredPath) ?? string.Empty;
        string name = Path.GetFileNameWithoutExtension(desiredPath);
        string extension = Path.GetExtension(desiredPath);
        for (int number = 2; ; number++)
        {
            string candidate = Path.Combine(directory, $"{name} ({number}){extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    private static void TryDeleteIfEmpty(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Bleibt stehen – nicht schlimm.
        }
    }
}
