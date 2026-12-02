using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Speichert Kits von AF Pads als Text (JSON) in Projektdateien und Kit-Dateien.</summary>
public static class PadsSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afpads1:{…}“).</summary>
    public const string Prefix = "afpads1:";

    /// <summary>Kit → Text mit Kennung.</summary>
    public static string Encode(PadsParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, PadsJsonContext.Default.PadsParameters);
    }

    /// <summary>Text mit Kennung → Kit (Werte begrenzt, Klänge noch nicht geladen); null, wenn kein gültiges Kit.</summary>
    public static PadsParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), PadsJsonContext.Default.PadsParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PadsParameters))]
internal sealed partial class PadsJsonContext : JsonSerializerContext;
