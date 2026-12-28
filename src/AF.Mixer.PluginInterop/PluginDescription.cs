namespace AF.Mixer.PluginInterop;

/// <summary>Plugin-Format.</summary>
public enum PluginFormat
{
    /// <summary>Steinberg VST3 (MIT-lizenzierte Schnittstellen).</summary>
    Vst3,

    /// <summary>CLAP (MIT).</summary>
    Clap,
}

/// <summary>Art eines Plugins.</summary>
public enum PluginKind
{
    /// <summary>Effekt (Audio rein, Audio raus).</summary>
    Effect,

    /// <summary>Instrument (Noten rein, Audio raus).</summary>
    Instrument,
}

/// <summary>Ein Parameter, wie das Plugin ihn meldet.</summary>
public sealed class PluginParameterDescription
{
    /// <summary>Kennung im Plugin (VST3 ParamID, CLAP clap_id).</summary>
    public uint Id { get; set; }

    /// <summary>Name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gruppe/Modul (zum Ordnen; leer = keine).</summary>
    public string Group { get; set; } = string.Empty;

    /// <summary>Einheit als Text („dB“, „Hz“), falls gemeldet.</summary>
    public string Units { get; set; } = string.Empty;

    /// <summary>Kleinster Wert (VST3: 0, normalisiert; CLAP: Klartext-Wert).</summary>
    public double Minimum { get; set; }

    /// <summary>Größter Wert (VST3: 1).</summary>
    public double Maximum { get; set; } = 1.0;

    /// <summary>Standardwert.</summary>
    public double DefaultValue { get; set; }

    /// <summary>Anzahl Stufen (0 = stufenlos; 1 = Schalter).</summary>
    public int StepCount { get; set; }

    /// <summary>Automatisierbar.</summary>
    public bool IsAutomatable { get; set; } = true;

    /// <summary>Nur lesbar (Anzeige des Plugins).</summary>
    public bool IsReadOnly { get; set; }

    /// <summary>Versteckt (intern).</summary>
    public bool IsHidden { get; set; }

    /// <summary>Umgehen-Schalter des Plugins.</summary>
    public bool IsBypass { get; set; }
}

/// <summary>Beschreibung einer Plugin-Klasse aus einer Datei (Ergebnis der Prüfung).</summary>
public sealed class PluginDescription
{
    /// <summary>Format.</summary>
    public PluginFormat Format { get; set; }

    /// <summary>Datei bzw. Bundle-Ordner.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Klassen-Kennung (VST3: 32 Hex-Zeichen, CLAP: Plugin-ID).</summary>
    public string ClassId { get; set; } = string.Empty;

    /// <summary>Name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Hersteller.</summary>
    public string Vendor { get; set; } = string.Empty;

    /// <summary>Version.</summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>Kategorien laut Plugin („Fx|Reverb“, „instrument synthesizer“).</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Effekt oder Instrument.</summary>
    public PluginKind Kind { get; set; }

    /// <summary>Parameter.</summary>
    public List<PluginParameterDescription> Parameters { get; set; } = [];

    /// <summary>Eigene Latenz in Samples.</summary>
    public int LatencySamples { get; set; }

    /// <summary>Hat eine eigene Oberfläche.</summary>
    public bool HasEditor { get; set; }

    /// <summary>Audio-Eingänge (Kanäle des Haupt-Busses).</summary>
    public int InputChannels { get; set; }

    /// <summary>Audio-Ausgänge (Kanäle des Haupt-Busses).</summary>
    public int OutputChannels { get; set; } = 2;

    /// <summary>Angaben zu ARA (z. B. Melodyne); null, wenn das Plugin kein ARA anbietet.</summary>
    public AraFactoryInfo? Ara { get; set; }

    /// <summary>True, wenn das Plugin ARA 2 anbietet (ganze Aufnahme sehen und bearbeiten).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool SupportsAra => Ara is { HighestGeneration: >= AraFactoryInfo.Generation20Draft };

    /// <summary>Eindeutiger Schlüssel „vst3:…“ bzw. „clap:…“ (für Projektdateien).</summary>
    public string Key => KeyFor(Format, ClassId);

    /// <summary>Schlüssel aus Format und Klassen-Kennung.</summary>
    public static string KeyFor(PluginFormat format, string classId)
        => (format == PluginFormat.Vst3 ? "vst3:" : "clap:") + classId.ToLowerInvariant();
}

/// <summary>
/// Zeilen des Prüfberichts, den der Sandbox-Prozess Schritt für Schritt schreibt. AF.MIXER liest mit: Solange Zeilen
/// dazukommen, arbeitet die Prüfung, und nach einem Absturz bleibt alles bis dahin Gefundene erhalten. Wichtig für
/// Dateien mit Hunderten Plugins (z. B. WaveShell). Das erste Zeichen einer Zeile nennt ihre Art.
/// </summary>
public static class PluginScanReport
{
    /// <summary>Datei geöffnet; dahinter die Anzahl der Plugins.</summary>
    public const char Opened = 'C';

    /// <summary>Ein Plugin beginnt; dahinter seine Nummer ab 0.</summary>
    public const char Begin = 'B';

    /// <summary>Plugin geprüft; dahinter die Beschreibung als JSON.</summary>
    public const char Found = 'D';

    /// <summary>Plugin oder Datei lädt nicht; dahinter der Grund.</summary>
    public const char Failed = 'F';

    /// <summary>Alles geprüft.</summary>
    public const char End = 'E';
}
