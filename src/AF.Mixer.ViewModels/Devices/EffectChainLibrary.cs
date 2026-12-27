using System.Globalization;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Ein gespeicherter Effekt oder eine gespeicherte Effektkette.</summary>
/// <param name="Name">Name.</param>
/// <param name="FilePath">Datei.</param>
/// <param name="Effects">Die Effekte in ihrer Reihenfolge, mit allen Einstellungen.</param>
public sealed record EffectChainPreset(string Name, string FilePath, IReadOnlyList<EffectDefinition> Effects);

/// <summary>
/// Eigene Effekte und Effektketten als Dateien (<c>.afchain</c>) im Ordner &lt;Arbeitsordner&gt;\Presets\Effekte. Eine
/// Datei enthält die Effekte mit allen Einstellungen (bei Plugins samt ihrem Zustand); Bezüge auf Spuren eines Projekts
/// (Sidechain-Quelle) werden nicht gespeichert.
/// </summary>
public sealed class EffectChainLibrary
{
    /// <summary>Dateiendung.</summary>
    public const string FileExtension = ".afchain";

    private readonly Func<string> _folder;
    private List<EffectChainPreset>? _presets;

    /// <summary>Erzeugt die Bibliothek.</summary>
    /// <param name="folder">Liefert den Ordner (folgt dem Arbeitsordner).</param>
    public EffectChainLibrary(Func<string> folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        _folder = folder;
    }

    /// <summary>Die Liste hat sich geändert.</summary>
    public event EventHandler? Changed;

    /// <summary>Ordner der Dateien.</summary>
    public string FolderPath => _folder();

    /// <summary>Alle gespeicherten Ketten, nach Namen.</summary>
    public IReadOnlyList<EffectChainPreset> Presets => _presets ??= ReadFolder();

    /// <summary>Liest den Ordner neu.</summary>
    public void Refresh()
    {
        _presets = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Speichert Effekte unter einem Namen (ist er vergeben, wird hochgezählt – nichts wird überschrieben).
    /// </summary>
    /// <exception cref="IOException">Die Datei ließ sich nicht schreiben.</exception>
    public EffectChainPreset Save(string name, IEnumerable<EffectDefinition> effects)
    {
        ArgumentNullException.ThrowIfNull(effects);
        List<EffectDefinition> copies = [.. effects.Select(Detach)];
        if (copies.Count == 0)
        {
            throw new ArgumentException("Keine Effekte.", nameof(effects));
        }

        string folder = FolderPath;
        Directory.CreateDirectory(folder);
        string baseName = SafeName(name);
        string path = Path.Combine(folder, baseName + FileExtension);
        string finalName = baseName;
        for (int number = 2; File.Exists(path); number++)
        {
            finalName = baseName + " " + number.ToString(CultureInfo.InvariantCulture);
            path = Path.Combine(folder, finalName + FileExtension);
        }

        // Ein kleines Projekt als Hülle: so gelten für die Effekte dieselben Regeln wie beim Speichern eines Projekts.
        ProjectDocument wrapper = new();
        wrapper.Tracks.Add(new TrackDefinition { Name = finalName, Effects = copies });
        string temporaryPath = path + ".part";
        File.WriteAllText(temporaryPath, ProjectSerializer.ToJson(wrapper));
        File.Move(temporaryPath, path, overwrite: true);
        Refresh();
        return Presets.First(preset => string.Equals(preset.FilePath, path, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Gibt einer gespeicherten Kette einen neuen Namen (ihre Datei wird umbenannt; ist der Name vergeben, wird
    /// hochgezählt – nichts wird überschrieben).
    /// </summary>
    /// <returns>Die Kette unter ihrem neuen Namen; dieselbe, wenn sich nichts geändert hat.</returns>
    /// <exception cref="IOException">Die Datei ließ sich nicht umbenennen.</exception>
    public EffectChainPreset Rename(EffectChainPreset preset, string name)
    {
        ArgumentNullException.ThrowIfNull(preset);
        string baseName = SafeName(name);
        if (string.Equals(baseName, preset.Name, StringComparison.Ordinal) || !File.Exists(preset.FilePath))
        {
            return preset;
        }

        string folder = Path.GetDirectoryName(preset.FilePath) ?? FolderPath;
        string path = Path.Combine(folder, baseName + FileExtension);
        bool isOnlyCase = string.Equals(path, preset.FilePath, StringComparison.OrdinalIgnoreCase);
        for (int number = 2; !isOnlyCase && File.Exists(path); number++)
        {
            path = Path.Combine(folder, baseName + " " + number.ToString(CultureInfo.InvariantCulture) + FileExtension);
        }

        File.Move(preset.FilePath, path);
        Refresh();
        return Presets.First(candidate => string.Equals(candidate.FilePath, path, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Löscht eine gespeicherte Kette.</summary>
    /// <exception cref="IOException">Die Datei ließ sich nicht löschen.</exception>
    public void Delete(EffectChainPreset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        if (File.Exists(preset.FilePath))
        {
            File.Delete(preset.FilePath);
        }

        Refresh();
    }

    /// <summary>Kopie eines Effekts für eine andere Kette: neue Kennung, ohne Bezug auf eine Sidechain-Quelle.</summary>
    public static EffectDefinition Detach(EffectDefinition effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        EffectDefinition copy = effect.Clone();
        copy.Identifier = Guid.NewGuid();
        copy.SidechainSourceIdentifier = Guid.Empty;
        if (copy.VoiceSource is { Kind: VoiceSourceKind.Track })
        {
            copy.VoiceSource = null;
        }

        return copy;
    }

    private List<EffectChainPreset> ReadFolder()
    {
        List<EffectChainPreset> presets = [];
        string folder = FolderPath;
        if (!Directory.Exists(folder))
        {
            return presets;
        }

        try
        {
            foreach (string path in Directory.EnumerateFiles(folder, "*" + FileExtension))
            {
                try
                {
                    ProjectDocument wrapper = ProjectSerializer.FromJson(File.ReadAllText(path));
                    if (wrapper.Tracks.Count > 0 && wrapper.Tracks[0].Effects.Count > 0)
                    {
                        presets.Add(new EffectChainPreset(Path.GetFileNameWithoutExtension(path), path, wrapper.Tracks[0].Effects));
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or NotSupportedException)
                {
                    // Unlesbare Datei: sie fehlt in der Liste.
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Ordner nicht lesbar.
        }

        presets.Sort((first, second) => string.Compare(first.Name, second.Name, StringComparison.OrdinalIgnoreCase));
        return presets;
    }

    private static string SafeName(string? name)
    {
        string cleaned = MainViewModel.SafeLoopName(name);
        return cleaned.Length > 0 ? cleaned : "Effekte";
    }
}
