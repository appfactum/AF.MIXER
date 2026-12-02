using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Speichert Klänge von AF Wave als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class WaveSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afwave1:{…}“).</summary>
    public const string Prefix = "afwave1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(WaveParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, WaveJsonContext.Default.WaveParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Klang von AF Wave.</summary>
    public static WaveParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), WaveJsonContext.Default.WaveParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(WaveParameters))]
internal sealed partial class WaveJsonContext : JsonSerializerContext;
