using System.IO.Compression;
using System.Text;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Editing;

/// <summary>
/// Ein ganzer Projektstand im Speicher (JSON, komprimiert) – Grundlage der Zustandsschritte im Verlauf. Ein Stand
/// braucht je nach Projekt einige bis einige hundert Kilobyte.
/// </summary>
public sealed class ProjectStateSnapshot
{
    private readonly byte[] _compressedJson;

    private ProjectStateSnapshot(byte[] compressedJson, int jsonLength, int contentHash)
    {
        _compressedJson = compressedJson;
        JsonLength = jsonLength;
        ContentHash = contentHash;
    }

    /// <summary>Länge des JSON-Texts in Zeichen.</summary>
    public int JsonLength { get; }

    /// <summary>Prüfsumme des Inhalts (nur innerhalb eines Programmlaufs vergleichbar).</summary>
    public int ContentHash { get; }

    /// <summary>Belegter Speicher in Byte.</summary>
    public int CompressedSize => _compressedJson.Length;

    /// <summary>Hält den aktuellen Stand eines Projekts fest.</summary>
    public static ProjectStateSnapshot Capture(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        string json = ProjectSerializer.ToJson(project);
        using MemoryStream compressed = new();
        using (GZipStream zip = new(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            zip.Write(bytes, 0, bytes.Length);
        }

        return new ProjectStateSnapshot(compressed.ToArray(), json.Length, string.GetHashCode(json, StringComparison.Ordinal));
    }

    /// <summary>Erzeugt aus dem Stand ein neues, eigenständiges Projekt.</summary>
    public ProjectDocument Restore() => ProjectSerializer.FromJson(ToJson());

    /// <summary>Der Stand als JSON-Text.</summary>
    public string ToJson()
    {
        using MemoryStream compressed = new(_compressedJson);
        using GZipStream zip = new(compressed, CompressionMode.Decompress);
        using StreamReader reader = new(zip, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>True, wenn beide Stände denselben Inhalt haben.</summary>
    public bool HasSameContent(ProjectStateSnapshot? other)
        => other is not null && (ReferenceEquals(this, other) || (other.JsonLength == JsonLength && other.ContentHash == ContentHash && string.Equals(other.ToJson(), ToJson(), StringComparison.Ordinal)));
}

/// <summary>Setzt das Projekt auf einen ganzen Stand zurück bzw. wieder vor (Strukturänderungen, eingefrorene Schritte, Zeitreise).</summary>
/// <param name="before">Stand vor dem Schritt.</param>
/// <param name="after">Stand nach dem Schritt.</param>
/// <param name="apply">Lädt einen Stand in das offene Projekt (baut neu auf).</param>
/// <param name="descriptionKey">Beschreibung.</param>
public sealed class ProjectStateEdit(ProjectStateSnapshot before, ProjectStateSnapshot after, Action<ProjectStateSnapshot> apply, string descriptionKey) : IStateEdit
{
    /// <summary>Stand vor dem Schritt.</summary>
    public ProjectStateSnapshot Before { get; } = before;

    /// <summary>Stand nach dem Schritt.</summary>
    public ProjectStateSnapshot After { get; } = after;

    /// <inheritdoc />
    public string DescriptionKey { get; } = descriptionKey;

    /// <inheritdoc />
    public void Undo() => apply(Before);

    /// <inheritdoc />
    public void Redo() => apply(After);
}
