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

    /// <summary>Wie <see cref="ToJson"/>, für Dateien: mit den Aufnahmen, die in Klängen stecken.</summary>
    public static string ToFileJson(ProjectDocument projectDocument)
    {
        string jsonText = ToJson(projectDocument);
        if (EmbeddedAudioFiles.Collect(jsonText) is not { Count: > 0 } attachments)
        {
            return jsonText;
        }

        projectDocument.EmbeddedAudio = attachments;
        try
        {
            return ToJson(projectDocument);
        }
        finally
        {
            projectDocument.EmbeddedAudio = null;
        }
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

        EmbeddedAudioFiles.Register(projectDocument.EmbeddedAudio);
        projectDocument.EmbeddedAudio = null;

        return projectDocument;
    }

    /// <summary>
    /// Speichert ein Projekt; schreibt erst in eine temporäre Datei, damit nie eine halbe Datei entsteht. Jeder
    /// Speichervorgang hat seine eigene temporäre Datei: Laufen zwei gleichzeitig (etwa Speichern und automatisches
    /// Speichern), behindern sie sich unter Windows nicht – dort ist eine Datei, in die geschrieben wird, gesperrt.
    /// Das Ersetzen der Zieldatei geschieht je Pfad nacheinander (zwei gleichzeitige Umbenennungen auf dieselbe Datei
    /// scheitern unter Windows mit „Zugriff verweigert“) und wird bei kurzzeitigen Sperren (Virenscanner, Sicherung)
    /// einige Male wiederholt.
    /// </summary>
    public static async Task SaveAsync(ProjectDocument projectDocument, string filePath, CancellationToken cancellationToken = default)
    {
        string temporaryFilePath = filePath + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporaryFilePath, ToFileJson(projectDocument), cancellationToken).ConfigureAwait(false);
            SemaphoreSlim replaceGate = ReplaceGates.GetOrAdd(Path.GetFullPath(filePath), static _ => new SemaphoreSlim(1, 1));
            await replaceGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await replaceWithRetryAsync(temporaryFilePath, filePath, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                replaceGate.Release();
            }
        }
        catch
        {
            // Bei einem Fehler keine Reste liegen lassen; der Fehler selbst geht an den Aufrufer.
            try
            {
                File.Delete(temporaryFilePath);
            }
            catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException)
            {
            }

            throw;
        }
    }

    private const int ReplaceAttempts = 6;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> ReplaceGates = new(StringComparer.OrdinalIgnoreCase);

    // Ersetzt die Zieldatei; kurzzeitige Sperren durch andere Programme werden mit wachsender Pause abgewartet.
    private static async Task replaceWithRetryAsync(string temporaryFilePath, string filePath, CancellationToken cancellationToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temporaryFilePath, filePath, overwrite: true);
                return;
            }
            catch (Exception exception) when (attempt < ReplaceAttempts && exception is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(40 * attempt, cancellationToken).ConfigureAwait(false);
            }
        }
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
