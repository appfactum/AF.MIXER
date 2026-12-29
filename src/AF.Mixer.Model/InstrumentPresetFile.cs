using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Model;

/// <summary>
/// Eigenes Preset als Datei (<c>.afpreset</c>, JSON): Instrument, Name, Kategorie und die Klangdaten des Instruments
/// (beim FM-Synthesizer „fm8:{…}“). Lesbar, versioniert und für alle eingebauten Instrumente nutzbar.
/// </summary>
public sealed class InstrumentPresetFile
{
    /// <summary>Kennung des Formats.</summary>
    public const string FormatName = "AF.MIXER-Preset";

    /// <summary>Dateiendung.</summary>
    public const string FileExtension = ".afpreset";

    /// <summary>Aktuelle Version des Formats.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Formatkennung (immer <see cref="FormatName"/>).</summary>
    public string Format { get; set; } = FormatName;

    /// <summary>Version des Formats.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>Instrument, für das der Klang gilt.</summary>
    public InstrumentKind Instrument { get; set; }

    /// <summary>Name des Presets.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie (frei wählbar, z. B. „Bass“ oder der Name einer importierten DX7-Bank).</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Urheber (optional).</summary>
    public string Author { get; set; } = string.Empty;

    /// <summary>Angelegt (UTC).</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>Klangdaten des Instruments.</summary>
    public string Data { get; set; } = string.Empty;

    /// <summary>Beigelegte Aufnahmen, die im Klang stecken (Kennung → Daten).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? EmbeddedAudio { get; set; }

    /// <summary>Als JSON-Text (eingerückt, gut lesbar).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, InstrumentPresetJsonContext.Default.InstrumentPresetFile);

    /// <summary>Liest ein Preset; null, wenn der Text kein gültiges AF.MIXER-Preset (dieser oder einer älteren Version) ist.</summary>
    public static InstrumentPresetFile? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            InstrumentPresetFile? preset = JsonSerializer.Deserialize(json, InstrumentPresetJsonContext.Default.InstrumentPresetFile);
            if (preset is null || preset.Format != FormatName || preset.Version < 1 || preset.Version > CurrentVersion || string.IsNullOrEmpty(preset.Data))
            {
                return null;
            }

            preset.Name = (preset.Name ?? string.Empty).Trim();
            preset.Category = (preset.Category ?? string.Empty).Trim();
            preset.Author ??= string.Empty;
            EmbeddedAudioFiles.Register(preset.EmbeddedAudio);
            return preset;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(InstrumentPresetFile))]
internal sealed partial class InstrumentPresetJsonContext : JsonSerializerContext;
