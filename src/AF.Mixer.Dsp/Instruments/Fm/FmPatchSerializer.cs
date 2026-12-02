using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>Speichert FM-Klänge als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class FmPatchSerializer
{
    /// <summary>Kennung vor dem JSON-Text in Projektdaten („fm8:{…}“).</summary>
    public const string Prefix = "fm8:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(FmPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        return Prefix + JsonSerializer.Serialize(patch, FmPatchJsonContext.Default.FmPatch);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger FM-Klang.</summary>
    public static FmPatch? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), FmPatchJsonContext.Default.FmPatch)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(FmPatch))]
internal sealed partial class FmPatchJsonContext : JsonSerializerContext;
