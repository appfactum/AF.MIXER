using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>Speichert Klänge von AF Poly als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class PolySerializer
{
    /// <summary>Kennung vor dem JSON-Text („afpoly1:{…}“).</summary>
    public const string Prefix = "afpoly1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(PolyParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, PolyJsonContext.Default.PolyParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Klang von AF Poly.</summary>
    public static PolyParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), PolyJsonContext.Default.PolyParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PolyParameters))]
internal sealed partial class PolyJsonContext : JsonSerializerContext;
