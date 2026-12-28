using AF.Mixer.PluginInterop;

namespace AF.Mixer.Plugins;

/// <summary>Ergebnis der Prüfung einer Datei (für Zwischenspeicher und Liste der Probleme).</summary>
public sealed class PluginFileRecord
{
    /// <summary>Format.</summary>
    public PluginFormat Format { get; set; }

    /// <summary>Datei bzw. Bundle.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Änderungszeit (UTC-Ticks) bei der Prüfung.</summary>
    public long LastWriteTicks { get; set; }

    /// <summary>Stand der Prüfung; ältere Einträge werden neu geprüft (z. B. nach besserer Erkennung von Instrumenten).</summary>
    public int ScanVersion { get; set; }

    /// <summary>Aktueller Stand der Prüfung.</summary>
    public const int CurrentScanVersion = 4;

    /// <summary>Gefundene Plugins.</summary>
    public List<PluginDescription> Plugins { get; set; } = [];

    /// <summary>Problem (leer = in Ordnung).</summary>
    public string Problem { get; set; } = string.Empty;

    /// <summary>Art des Problems: „crashed“, „timeout“, „failed“, „partial“ (nur ein Teil der Plugins lädt) oder leer.</summary>
    public string ProblemKind { get; set; } = string.Empty;
}

/// <summary>Alle geprüften Plugins (Liste für Browser und Projekte), mit Zwischenspeicher auf der Platte.</summary>
public sealed class PluginRegistry
{
    private readonly Lock _gate = new();
    private Dictionary<string, PluginDescription> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private List<PluginFileRecord> _files = [];

    /// <summary>Die Liste der Anwendung.</summary>
    public static PluginRegistry Shared { get; } = new();

    /// <summary>Alle Plugins, nach Name sortiert.</summary>
    public IReadOnlyList<PluginDescription> Plugins
    {
        get
        {
            lock (_gate)
            {
                return [.. _byKey.Values.OrderBy(plugin => plugin.Name, StringComparer.CurrentCultureIgnoreCase)];
            }
        }
    }

    /// <summary>Geprüfte Dateien (mit Problemen).</summary>
    public IReadOnlyList<PluginFileRecord> Files
    {
        get
        {
            lock (_gate)
            {
                return [.. _files];
            }
        }
    }

    /// <summary>Liste hat sich geändert.</summary>
    public event EventHandler? Changed;

    /// <summary>Plugin zum Schlüssel.</summary>
    public PluginDescription? Find(string key)
    {
        lock (_gate)
        {
            return _byKey.GetValueOrDefault(key);
        }
    }

    /// <summary>Ersetzt die Liste.</summary>
    public void Replace(IEnumerable<PluginFileRecord> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        lock (_gate)
        {
            _files = [.. files];
            _byKey = new Dictionary<string, PluginDescription>(StringComparer.OrdinalIgnoreCase);
            foreach (PluginDescription plugin in _files.SelectMany(file => file.Plugins))
            {
                _byKey.TryAdd(plugin.Key, plugin);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Fügt ein Plugin hinzu (Tests, Ziehen einer Datei).</summary>
    public void Add(PluginFileRecord file)
    {
        ArgumentNullException.ThrowIfNull(file);
        lock (_gate)
        {
            _files.RemoveAll(existing => string.Equals(existing.Path, file.Path, StringComparison.OrdinalIgnoreCase));
            _files.Add(file);
            foreach (PluginDescription plugin in file.Plugins)
            {
                _byKey[plugin.Key] = plugin;
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Lädt den Zwischenspeicher.</summary>
    public void Load(string cachePath)
    {
        if (!File.Exists(cachePath))
        {
            return;
        }

        try
        {
            List<PluginFileRecord>? files = ControlChannel.Deserialize<List<PluginFileRecord>>(File.ReadAllText(cachePath));
            if (files is not null)
            {
                Replace(files);
            }
        }
        catch (Exception exception) when (exception is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Schreibt den Zwischenspeicher.</summary>
    public void Save(string cachePath)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
            File.WriteAllText(cachePath, ControlChannel.Serialize(Files));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
