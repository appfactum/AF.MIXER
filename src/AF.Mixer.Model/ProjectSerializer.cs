using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Model;

/// <summary>Liest und schreibt Projektdateien (.afmix, JSON, UTF-8).</summary>
public static class ProjectSerializer
{
    /// <summary>Dateiendung für Projektdateien.</summary>
    public const string FileExtension = ".afmix";

    /// <summary>Wandelt ein Projekt in JSON um.</summary>
    public static string ToJson(ProjectDocument projectDocument)
    {
        // Gespeichert wird immer im aktuellen Format.
        projectDocument.FileFormatVersion = ProjectDocument.CurrentFileFormatVersion;
        return JsonSerializer.Serialize(projectDocument, ProjectJsonContext.Default.ProjectDocument);
    }

    /// <summary>Liest ein Projekt aus JSON.</summary>
    /// <exception cref="InvalidDataException">Wenn der Inhalt kein gültiges Projekt ist.</exception>
    public static ProjectDocument FromJson(string jsonText)
    {
        ProjectDocument? projectDocument;
        try
        {
            projectDocument = JsonSerializer.Deserialize(jsonText, ProjectJsonContext.Default.ProjectDocument);
        }
        catch (JsonException jsonException)
        {
            throw new InvalidDataException("The project file is not valid JSON.", jsonException);
        }

        if (projectDocument is null)
        {
            throw new InvalidDataException("The project file is empty.");
        }

        if (projectDocument.FileFormatVersion > ProjectDocument.CurrentFileFormatVersion)
        {
            throw new InvalidDataException(
                $"The project was saved with a newer AF.MIXER (format {projectDocument.FileFormatVersion}).");
        }

        // Ein ausdrückliches null aus einer fremden Datei: wie ein älteres Projekt behandeln (Quelle Interface).
        foreach (TrackDefinition track in projectDocument.Tracks)
        {
            track.RecordingSource ??= new RecordingSourceDefinition();
        }

        return projectDocument;
    }

    /// <summary>Speichert ein Projekt; schreibt erst in eine temporäre Datei, damit nie eine halbe Datei entsteht.</summary>
    public static async Task SaveAsync(ProjectDocument projectDocument, string filePath, CancellationToken cancellationToken = default)
    {
        string temporaryFilePath = filePath + ".tmp";
        await File.WriteAllTextAsync(temporaryFilePath, ToJson(projectDocument), cancellationToken).ConfigureAwait(false);
        File.Move(temporaryFilePath, filePath, overwrite: true);
    }

    /// <summary>Lädt ein Projekt.</summary>
    public static async Task<ProjectDocument> LoadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        string jsonText = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
        return FromJson(jsonText);
    }
}

/// <summary>Quellgenerierter JSON-Kontext (schnell, ohne Reflection, Native-AOT-tauglich).</summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(ProjectDocument))]
internal sealed partial class ProjectJsonContext : JsonSerializerContext;
