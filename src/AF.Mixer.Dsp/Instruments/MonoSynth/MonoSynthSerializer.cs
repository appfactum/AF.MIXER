using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>Speichert AF-Mono-Klänge als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class MonoSynthSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afmono1:{…}“).</summary>
    public const string Prefix = "afmono1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(MonoSynthParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, MonoSynthJsonContext.Default.MonoSynthParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger AF-Mono-Klang.</summary>
    public static MonoSynthParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), MonoSynthJsonContext.Default.MonoSynthParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(MonoSynthParameters))]
internal sealed partial class MonoSynthJsonContext : JsonSerializerContext;
