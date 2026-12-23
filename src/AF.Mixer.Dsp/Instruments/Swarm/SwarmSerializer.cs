using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Swarm;

/// <summary>Speichert Klänge von AF Schwarm als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class SwarmSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afswarm1:{…}“).</summary>
    public const string Prefix = "afswarm1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(SwarmParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, SwarmJsonContext.Default.SwarmParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Klang von AF Schwarm.</summary>
    public static SwarmParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), SwarmJsonContext.Default.SwarmParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SwarmParameters))]
internal sealed partial class SwarmJsonContext : JsonSerializerContext;
