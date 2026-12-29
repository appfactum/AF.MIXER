using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Projects;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Ein eigenes Preset aus einer Bibliothek (FM-Synth oder AF Mono).</summary>
/// <param name="Identifier">„user:Dateiname“ (wird in der Spur als Preset gemerkt).</param>
/// <param name="Name">Name.</param>
/// <param name="Category">Kategorie.</param>
/// <param name="FilePath">Datei.</param>
/// <param name="Data">Klangdaten („fm8:{…}“, „afmono1:{…}“).</param>
public sealed record UserPreset(string Identifier, string Name, string Category, string FilePath, string Data);

/// <summary>Ergebnis eines Bank-Imports.</summary>
/// <param name="ImportedCount">Neu angelegte Presets.</param>
/// <param name="SkippedCount">Übersprungen, weil es den Namen schon gab.</param>
/// <param name="HasChecksumErrors">Die Datei hatte Prüfsummenfehler (Klänge trotzdem gelesen).</param>
public readonly record struct FmBankImportResult(int ImportedCount, int SkippedCount, bool HasChecksumErrors);

/// <summary>
/// Eigene Presets eines Instruments als <c>.afpreset</c>-Dateien in einem Ordner (&lt;Arbeitsordner&gt;\Presets\…).
/// Ein Projekt enthält immer die vollständigen Klangdaten – es klingt also auch auf einem Rechner ohne die Datei gleich.
/// </summary>
public abstract class UserPresetLibrary
{
    /// <summary>Vorsilbe der Kennung eigener Presets.</summary>
    public const string IdentifierPrefix = "user:";

    private readonly InstrumentKind _instrument;
    private readonly string _fallbackName;
    private readonly Func<string, bool> _isValidData;
    private List<UserPreset>? _presets;
    private string _folderPath;

    /// <summary>Erzeugt die Bibliothek.</summary>
    /// <param name="instrument">Instrument der Presets.</param>
    /// <param name="defaultFolder">Standardordner.</param>
    /// <param name="fallbackName">Name ohne Eingabe.</param>
    /// <param name="isValidData">Prüft die Klangdaten einer Datei.</param>
    protected UserPresetLibrary(InstrumentKind instrument, string defaultFolder, string fallbackName, Func<string, bool> isValidData)
    {
        _instrument = instrument;
        _folderPath = defaultFolder;
        _fallbackName = fallbackName;
        _isValidData = isValidData;
    }

    /// <summary>Ordner der Presets (folgt dem Arbeitsordner; für Tests änderbar).</summary>
    public string FolderPath
    {
        get => _folderPath;
        set
        {
            _folderPath = value;
            _presets = null;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Instrument der Presets.</summary>
    public InstrumentKind Instrument => _instrument;

    /// <summary>Die Bibliothek hat sich geändert (gespeichert, gelöscht, importiert).</summary>
    public event EventHandler? Changed;

    /// <summary>Alle eigenen Presets, nach Kategorie und Name sortiert (beim ersten Zugriff gelesen).</summary>
    public IReadOnlyList<UserPreset> Presets => _presets ??= ReadFolder();

    /// <summary>True für Kennungen eigener Presets.</summary>
    public static bool IsUserIdentifier(string? identifier) => identifier?.StartsWith(IdentifierPrefix, StringComparison.Ordinal) == true;

    /// <summary>Sucht ein eigenes Preset.</summary>
    public UserPreset? Find(string? identifier) => IsUserIdentifier(identifier) ? Presets.FirstOrDefault(preset => preset.Identifier == identifier) : null;

    /// <summary>Gibt es schon ein Preset mit diesem Namen (Groß-/Kleinschreibung egal)?</summary>
    public bool Exists(string name) => Presets.Any(preset => string.Equals(preset.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Liest den Ordner neu.</summary>
    public void Refresh()
    {
        _presets = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Speichert fertige Klangdaten (ein vorhandenes Preset gleichen Namens wird überschrieben).</summary>
    /// <exception cref="IOException">Die Datei ließ sich nicht schreiben.</exception>
    public UserPreset SaveData(string name, string category, string data)
    {
        UserPreset saved = Write(TrimmedName(name), category, data);
        Refresh();
        return Presets.First(preset => preset.Identifier == saved.Identifier);
    }

    /// <summary>Löscht ein eigenes Preset.</summary>
    /// <exception cref="IOException">Die Datei ließ sich nicht löschen.</exception>
    public void Delete(UserPreset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        if (File.Exists(preset.FilePath))
        {
            File.Delete(preset.FilePath);
        }

        Refresh();
    }

    /// <summary>Name ohne Leerzeichen am Rand, sonst der Ersatzname.</summary>
    protected string TrimmedName(string name) => string.IsNullOrWhiteSpace(name) ? _fallbackName : name.Trim();

    /// <summary>Schreibt eine Datei, ohne die Liste neu zu lesen.</summary>
    protected UserPreset Write(string name, string category, string data)
    {
        Directory.CreateDirectory(_folderPath);
        UserPreset? existing = Presets.FirstOrDefault(preset => string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase));
        string filePath = existing?.FilePath ?? UniqueFilePath(name);
        InstrumentPresetFile file = new()
        {
            Instrument = _instrument,
            Name = name,
            Category = string.IsNullOrWhiteSpace(category) ? string.Empty : category.Trim(),
            CreatedUtc = DateTime.UtcNow,
            Data = data,
            EmbeddedAudio = EmbeddedAudioFiles.Collect(data) is { Count: > 0 } attachments ? attachments : null,
        };
        File.WriteAllText(filePath, file.ToJson());
        _presets?.RemoveAll(preset => preset.FilePath == filePath);
        UserPreset written = new(IdentifierFor(filePath), name, file.Category, filePath, data);
        _presets?.Add(written);
        return written;
    }

    private string UniqueFilePath(string name)
    {
        string baseName = SafeFileName(name);
        string filePath = Path.Combine(_folderPath, baseName + InstrumentPresetFile.FileExtension);
        for (int counter = 2; File.Exists(filePath); counter++)
        {
            filePath = Path.Combine(_folderPath, baseName + " " + counter.ToString(CultureInfo.InvariantCulture) + InstrumentPresetFile.FileExtension);
        }

        return filePath;
    }

    private string SafeFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string safe = new([.. name.Select(character => invalid.Contains(character) || character is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' ? '_' : character)]);
        safe = safe.Trim().TrimEnd('.');
        return safe.Length == 0 ? _fallbackName : safe;
    }

    private static string IdentifierFor(string filePath) => IdentifierPrefix + Path.GetFileNameWithoutExtension(filePath);

    private List<UserPreset> ReadFolder()
    {
        List<UserPreset> presets = [];
        if (!Directory.Exists(_folderPath))
        {
            return presets;
        }

        foreach (string filePath in Directory.EnumerateFiles(_folderPath, "*" + InstrumentPresetFile.FileExtension))
        {
            try
            {
                InstrumentPresetFile? file = InstrumentPresetFile.TryParse(File.ReadAllText(filePath));
                if (file is not null && file.Instrument == _instrument && _isValidData(file.Data))
                {
                    string name = file.Name.Length > 0 ? file.Name : Path.GetFileNameWithoutExtension(filePath);
                    presets.Add(new UserPreset(IdentifierFor(filePath), name, file.Category, filePath, file.Data));
                }
            }
            catch (IOException)
            {
                // Gesperrte oder beschädigte Datei überspringen; die übrigen bleiben nutzbar.
            }
            catch (UnauthorizedAccessException)
            {
                // Ebenso.
            }
        }

        return [.. presets.OrderBy(preset => preset.Category, StringComparer.CurrentCultureIgnoreCase).ThenBy(preset => preset.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
}

/// <summary>Eigene FM-Presets (Standard: &lt;Arbeitsordner&gt;\Presets\FM), mit Import von DX7-Bänken.</summary>
public sealed class FmPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public FmPresetLibrary()
        : base(InstrumentKind.FmSynth, DefaultFolder, "FM", data => FmPatchSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "FM");

    /// <summary>Speichert einen Klang (ein vorhandenes Preset gleichen Namens wird überschrieben).</summary>
    /// <exception cref="IOException">Die Datei ließ sich nicht schreiben.</exception>
    public UserPreset Save(string name, string category, FmPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        FmPatch named = patch.Clone();
        named.Name = TrimmedName(name);
        return SaveData(named.Name, category, InstrumentCatalog.EncodeFmPatch(named.Normalize()));
    }

    /// <summary>
    /// Übernimmt alle Voices einer DX7-Bank (.syx) als eigene Presets. Kategorie = Dateiname; Namen, die es schon gibt,
    /// werden übersprungen.
    /// </summary>
    /// <exception cref="IOException">Lesen oder Schreiben schlug fehl.</exception>
    public FmBankImportResult ImportDx7Bank(string sysexFilePath)
    {
        Dx7Sysex.ReadResult readResult = Dx7Sysex.ReadFile(sysexFilePath);
        string category = Path.GetFileNameWithoutExtension(sysexFilePath);
        HashSet<string> names = new(Presets.Select(preset => preset.Name), StringComparer.OrdinalIgnoreCase);
        int imported = 0;
        int skipped = 0;
        foreach (Dx7VoiceData voice in readResult.Voices)
        {
            string name = voice.Name.Trim();
            if (name.Length == 0 || !names.Add(name))
            {
                skipped++;
                continue;
            }

            FmPatch patch = FmPatch.FromDx7(voice);
            Write(name, category, InstrumentCatalog.EncodeFmPatch(patch));
            imported++;
        }

        Refresh();
        return new FmBankImportResult(imported, skipped, readResult.HasChecksumErrors);
    }
}

/// <summary>Eigene Klänge des AF Mono (Standard: &lt;Arbeitsordner&gt;\Presets\Analog).</summary>
public sealed class MonoPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public MonoPresetLibrary()
        : base(InstrumentKind.MonoSynth, DefaultFolder, "AF Mono", data => MonoSynthSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Analog");
}

/// <summary>Eigene Klänge der AF Organ (Standard: &lt;Arbeitsordner&gt;\Presets\Orgel).</summary>
public sealed class OrganPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public OrganPresetLibrary()
        : base(InstrumentKind.Organ, DefaultFolder, "AF Organ", data => OrganSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Orgel");
}

/// <summary>Eigene Klänge von AF Wave (Standard: &lt;Arbeitsordner&gt;\Presets\Wavetable).</summary>
public sealed class WavePresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public WavePresetLibrary()
        : base(InstrumentKind.Wavetable, DefaultFolder, "AF Wave", data => WaveSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Wavetable");
}

/// <summary>Eigene Klänge von AF Saw (Standard: &lt;Arbeitsordner&gt;\Presets\Saw).</summary>
public sealed class SawPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public SawPresetLibrary()
        : base(InstrumentKind.Supersaw, DefaultFolder, "AF Saw", data => AF.Mixer.Dsp.Instruments.Saw.SawSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Saw");
}

/// <summary>Eigene Klänge von AF Poly (Standard: &lt;Arbeitsordner&gt;\Presets\Poly).</summary>
public sealed class PolyPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public PolyPresetLibrary()
        : base(InstrumentKind.Poly, DefaultFolder, "AF Poly", data => PolySerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Poly");
}

/// <summary>Eigene Patches von AF.Rack (Standard: &lt;Arbeitsordner&gt;\Presets\Rack).</summary>
public sealed class RackPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public RackPresetLibrary()
        : base(InstrumentKind.Rack, DefaultFolder, "AF.Rack", data => AF.Mixer.Dsp.Instruments.Rack.RackSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Rack");
}

/// <summary>Eigene Klänge von AF Schwarm (Standard: &lt;Arbeitsordner&gt;\Presets\Schwarm).</summary>
public sealed class SwarmPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public SwarmPresetLibrary()
        : base(InstrumentKind.Swarm, DefaultFolder, "AF Schwarm", data => AF.Mixer.Dsp.Instruments.Swarm.SwarmSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Schwarm");
}

/// <summary>Eigene Klänge von AF Materia (Standard: &lt;Arbeitsordner&gt;\Presets\Materia).</summary>
public sealed class MateriaPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public MateriaPresetLibrary()
        : base(InstrumentKind.Materia, DefaultFolder, "AF Materia", data => AF.Mixer.Dsp.Instruments.Materia.MateriaSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Materia");
}

/// <summary>Eigene Klänge von AF Vector (Standard: &lt;Arbeitsordner&gt;\Presets\Vector).</summary>
public sealed class VectorPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public VectorPresetLibrary()
        : base(InstrumentKind.Vector, DefaultFolder, "AF Vector", data => AF.Mixer.Dsp.Instruments.Vectors.VectorSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Vector");
}

/// <summary>Eigene Klänge von AF Nebula (Standard: &lt;Arbeitsordner&gt;\Presets\Nebula).</summary>
public sealed class NebulaPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public NebulaPresetLibrary()
        : base(InstrumentKind.Nebula, DefaultFolder, "AF Nebula", data => AF.Mixer.Dsp.Instruments.Nebula.NebulaSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Nebula");
}

/// <summary>Eigene Klänge von AF Prisma (Standard: &lt;Arbeitsordner&gt;\Presets\Prisma).</summary>
public sealed class PrismaPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public PrismaPresetLibrary()
        : base(InstrumentKind.Prisma, DefaultFolder, "AF Prisma", data => AF.Mixer.Dsp.Instruments.Prisma.PrismaSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Prisma");
}

/// <summary>Eigene Kits von AF Pads (Standard: &lt;Arbeitsordner&gt;\Presets\Pads).</summary>
public sealed class PadsPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public PadsPresetLibrary()
        : base(InstrumentKind.Pads, DefaultFolder, "AF Pads", data => AF.Mixer.Dsp.Instruments.Pads.PadsSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Pads");
}

/// <summary>
/// Eigene Klänge des AF Sampler (Dokumente\AF.MIXER\Presets\Sampler): Zonen bzw. Chops mit Seite Klang und Effekten.
/// Die Samples bleiben, wo sie sind; der Klang verweist auf die Dateien.
/// </summary>
public sealed class SamplerPresetLibrary : UserPresetLibrary
{
    /// <summary>Erzeugt die Bibliothek im Standardordner.</summary>
    public SamplerPresetLibrary()
        : base(InstrumentKind.Sampler, DefaultFolder, "AF Sampler", data => AF.Mixer.Dsp.Instruments.Sampler.SamplerSerializer.TryDecode(data) is not null)
    {
    }

    /// <summary>Standardordner der eigenen Klänge.</summary>
    public static string DefaultFolder => Path.Combine(ProjectFolders.DefaultProjectsRoot, "Presets", "Sampler");
}
