using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Projects;

/// <summary>
/// Ordner eines Projekts. Mit Arbeitsverzeichnis: „&lt;Ordner&gt;\&lt;Name&gt;.afmix“, Aufnahmen und eingesammeltes Audio in
/// „&lt;Ordner&gt;\Audio“, Exporte in „&lt;Ordner&gt;\Export“. Ohne (ältere Projekte): neben der Projektdatei wie bisher.
/// </summary>
public static class ProjectFolders
{
    /// <summary>Unterordner für Aufnahmen und eingesammelte Audiodateien.</summary>
    public const string AudioFolderName = "Audio";

    /// <summary>Unterordner für Exporte.</summary>
    public const string ExportFolderName = "Export";

    /// <summary>Üblicher Ort neuer Projekte: Dokumente\AF.MIXER.</summary>
    public static string DefaultProjectsRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AF.MIXER");

    /// <summary>Vorschlag für das Arbeitsverzeichnis eines neuen Projekts (eigener Ordner je Projekt).</summary>
    public static string SuggestWorkingDirectory(string projectsRoot, string projectName)
        => Path.Combine(projectsRoot.Length > 0 ? projectsRoot : DefaultProjectsRoot, SafeName(projectName));

    /// <summary>True, wenn das Projekt ein Arbeitsverzeichnis hat.</summary>
    public static bool HasWorkingDirectory(ProjectDocument project) => project is { WorkingDirectory.Length: > 0 };

    /// <summary>Projektdatei im Arbeitsverzeichnis.</summary>
    public static string ProjectFilePath(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        return Path.Combine(project.WorkingDirectory, SafeName(project.Name) + ProjectSerializer.FileExtension);
    }

    /// <summary>Ordner für Aufnahmen und Audio; null ohne Arbeitsverzeichnis und ohne Projektdatei.</summary>
    public static string? AudioFolder(ProjectDocument project, string? projectFilePath)
    {
        ArgumentNullException.ThrowIfNull(project);
        return HasWorkingDirectory(project) ? Path.Combine(project.WorkingDirectory, AudioFolderName)
            : projectFilePath is null ? null : MainViewModel.AudioFolderFor(projectFilePath);
    }

    /// <summary>Ordner für Exporte (Vorschlag im Speichern-Dialog).</summary>
    public static string? ExportFolder(ProjectDocument project, string? projectFilePath)
    {
        ArgumentNullException.ThrowIfNull(project);
        return HasWorkingDirectory(project) ? Path.Combine(project.WorkingDirectory, ExportFolderName)
            : projectFilePath is null ? null : Path.GetDirectoryName(Path.GetFullPath(projectFilePath));
    }

    /// <summary>Dateiname ohne verbotene Zeichen.</summary>
    public static string SafeName(string name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        char[] invalid = Path.GetInvalidFileNameChars();
        string safe = new([.. trimmed.Select(character => invalid.Contains(character) || character is '\\' or '/' or ':' or '*' or '?' or '"' or '<' or '>' or '|' ? '_' : character)]);
        return safe.Length == 0 ? "Projekt" : safe;
    }
}
