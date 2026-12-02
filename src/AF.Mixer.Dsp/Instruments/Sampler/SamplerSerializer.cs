using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Sampler;

/// <summary>Speichert Klänge des AF Sampler als Text (JSON) in Projekten und Preset-Dateien.</summary>
public static class SamplerSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afsampler1:{…}“).</summary>
    public const string Prefix = "afsampler1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(SamplerParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, SamplerJsonContext.Default.SamplerParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt, noch nicht vorbereitet); null, wenn kein gültiger Klang.</summary>
    public static SamplerParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), SamplerJsonContext.Default.SamplerParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SamplerParameters))]
[JsonSerializable(typeof(SamplerToneSettings))]
internal sealed partial class SamplerJsonContext : JsonSerializerContext;
