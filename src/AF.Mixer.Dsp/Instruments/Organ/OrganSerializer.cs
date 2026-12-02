using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Organ;

/// <summary>Speichert Klänge der AF Organ als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class OrganSerializer
{
    /// <summary>Kennung vor dem JSON-Text („aforgan1:{…}“).</summary>
    public const string Prefix = "aforgan1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(TonewheelOrganParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, OrganJsonContext.Default.TonewheelOrganParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Orgel-Klang.</summary>
    public static TonewheelOrganParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), OrganJsonContext.Default.TonewheelOrganParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(TonewheelOrganParameters))]
internal sealed partial class OrganJsonContext : JsonSerializerContext;
