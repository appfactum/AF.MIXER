using System.Text.Json;
using System.Text.Json.Serialization;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Eine gesicherte Schleife in „Meine Schleifen“: Instrument und Inhalt des Platzes.</summary>
public sealed class PlaygroundLoopFile
{
    /// <summary>Name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Instrument, für das die Schleife entstand.</summary>
    public InstrumentKind InstrumentKind { get; set; }

    /// <summary>Tonart beim Sichern (Grundton 0–11).</summary>
    public int KeyRootPitchClass { get; set; }

    /// <summary>Moll beim Sichern.</summary>
    public bool KeyIsMinor { get; set; }

    /// <summary>Inhalt des Platzes.</summary>
    public PlaygroundSlotDefinition Slot { get; set; } = new();

    /// <summary>Datei (beim Laden gesetzt, nicht gespeichert).</summary>
    [JsonIgnore]
    public string FilePath { get; set; } = string.Empty;
}

/// <summary>
/// „Meine Schleifen“: gesicherte Schleifen für alle Projekte, je eine Datei im Benutzerordner
/// (%LOCALAPPDATA%\AF.MIXER\Spielplatz\Schleifen). Beim Einsetzen in eine andere Tonart wird transponiert.
/// </summary>
public static class PlaygroundLoopStore
{
    /// <summary>Dateiendung.</summary>
    public const string FileExtension = ".afloop";

    /// <summary>Ordner der gesicherten Schleifen (änderbar für Tests).</summary>
    public static string Folder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "Spielplatz", "Schleifen");

    /// <summary>Sichert eine Schleife; liefert den Dateipfad.</summary>
    public static string Save(PlaygroundLoopFile loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        Directory.CreateDirectory(Folder);
        string baseName = string.Concat((string.IsNullOrWhiteSpace(loop.Name) ? "Schleife" : loop.Name).Select(character => Path.GetInvalidFileNameChars().Contains(character) ? '_' : character)).Trim();
        string path = Path.Combine(Folder, baseName + FileExtension);
        for (int number = 2; File.Exists(path); number++)
        {
            path = Path.Combine(Folder, baseName + " " + number.ToString(System.Globalization.CultureInfo.InvariantCulture) + FileExtension);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(loop, PlaygroundJsonContext.Default.PlaygroundLoopFile));
        loop.FilePath = path;
        return path;
    }

    /// <summary>Alle gesicherten Schleifen (unlesbare Dateien werden übersprungen), nach Name.</summary>
    public static IReadOnlyList<PlaygroundLoopFile> LoadAll()
    {
        if (!Directory.Exists(Folder))
        {
            return [];
        }

        List<PlaygroundLoopFile> loops = [];
        foreach (string path in Directory.EnumerateFiles(Folder, "*" + FileExtension))
        {
            try
            {
                if (JsonSerializer.Deserialize(File.ReadAllText(path), PlaygroundJsonContext.Default.PlaygroundLoopFile) is { } loop)
                {
                    loop.FilePath = path;
                    loops.Add(loop);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                // Beschädigte oder gesperrte Datei: nicht anbieten.
            }
        }

        return [.. loops.OrderBy(loop => loop.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
}

/// <summary>Quellgenerierter JSON-Kontext für „Meine Schleifen“.</summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(PlaygroundLoopFile))]
internal sealed partial class PlaygroundJsonContext : JsonSerializerContext;
