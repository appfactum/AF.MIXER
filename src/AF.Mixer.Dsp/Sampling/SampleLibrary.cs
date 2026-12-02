using System.Collections.Concurrent;

namespace AF.Mixer.Dsp.Sampling;

/// <summary>
/// Eine geladene Sample-Bibliothek (SF2 mit mehreren Presets oder SFZ mit einem Instrument).
/// Wird je Datei nur einmal geladen und zwischen Spuren geteilt.
/// </summary>
public sealed class SampleLibrary
{
    private readonly SoundFont2Bank? _soundFont;
    private readonly SfzInstrument? _sfzInstrument;

    private SampleLibrary(string filePath, SoundFont2Bank? soundFont, SfzInstrument? sfzInstrument)
    {
        FilePath = filePath;
        _soundFont = soundFont;
        _sfzInstrument = sfzInstrument;
        Presets = soundFont?.Presets ?? [new SamplePresetInfo(0, sfzInstrument?.Name ?? Path.GetFileNameWithoutExtension(filePath), 0, 0)];
    }

    /// <summary>Datei.</summary>
    public string FilePath { get; }

    /// <summary>Name der Bibliothek.</summary>
    public string Name => _soundFont?.BankName ?? _sfzInstrument?.Name ?? Path.GetFileNameWithoutExtension(FilePath);

    /// <summary>Enthaltene Klänge.</summary>
    public IReadOnlyList<SamplePresetInfo> Presets { get; }

    /// <summary>Hinweis für die Oberfläche (fehlende oder nicht unterstützte Samples); leer, wenn alles geladen wurde.</summary>
    public string WarningText => _sfzInstrument is { } sfz && (sfz.MissingSampleCount > 0 || sfz.UnsupportedSampleCount > 0)
        ? $"missing:{sfz.MissingSampleCount};unsupported:{sfz.UnsupportedSampleCount}"
        : string.Empty;

    /// <summary>Zonen eines Klangs.</summary>
    public IReadOnlyList<SampleZone> CreateZones(int presetIndex)
        => _soundFont?.CreateZones(presetIndex) ?? _sfzInstrument?.Zones ?? [];

    /// <summary>Lädt eine .sf2- oder .sfz-Datei.</summary>
    public static SampleLibrary Load(string filePath)
    {
        string extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension switch
        {
            ".sf2" or ".sf3" => new SampleLibrary(filePath, SoundFont2Bank.Read(filePath), null),
            ".sfz" => new SampleLibrary(filePath, null, SfzReader.Read(filePath)),
            ".wav" => new SampleLibrary(filePath, null, CreateSingleSampleInstrument(filePath)),
            _ => throw new InvalidDataException($"Unsupported sample library format: {extension}"),
        };
    }

    /// <summary>Bibliothek aus fertigen Zonen (ohne Datei; z. B. für Tests und gerechnete Klänge).</summary>
    public static SampleLibrary FromZones(string name, IReadOnlyList<SampleZone> zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        return new SampleLibrary(name, null, new SfzInstrument(name, [.. zones], 0, 0));
    }

    private static SfzInstrument CreateSingleSampleInstrument(string wavePath)
    {
        SampleData sampleData = WaveFileReader.Read(wavePath);
        SampleZone zone = new()
        {
            Sample = sampleData,
            RootKey = sampleData.RootKeyFromFile ?? 60,
            LoopMode = sampleData.LoopFromFile is not null ? SampleLoopMode.Continuous : SampleLoopMode.NoLoop,
            LoopStartIndex = sampleData.LoopFromFile?.Start ?? 0,
            LoopEndIndex = sampleData.LoopFromFile?.End ?? 0,
            ReleaseSeconds = 0.25,
        };
        zone.ClampPositions();
        return new SfzInstrument(sampleData.Name, [zone], 0, 0);
    }
}

/// <summary>Zwischenspeicher geladener Bibliotheken: Jede Datei wird nur einmal gelesen.</summary>
public static class SampleLibraryCache
{
    private static readonly ConcurrentDictionary<string, Lazy<SampleLibrary>> CachedLibraries = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Liefert die Bibliothek (lädt sie beim ersten Zugriff). Fehler werden weitergereicht und nicht gespeichert.</summary>
    public static SampleLibrary Get(string filePath)
    {
        string fullPath = Path.GetFullPath(filePath);
        Lazy<SampleLibrary> lazyLibrary = CachedLibraries.GetOrAdd(fullPath, path => new Lazy<SampleLibrary>(() => SampleLibrary.Load(path)));
        try
        {
            return lazyLibrary.Value;
        }
        catch
        {
            CachedLibraries.TryRemove(fullPath, out _);
            throw;
        }
    }

    /// <summary>Gibt alle Bibliotheken frei (z. B. beim Schließen eines Projekts).</summary>
    public static void Clear() => CachedLibraries.Clear();
}
