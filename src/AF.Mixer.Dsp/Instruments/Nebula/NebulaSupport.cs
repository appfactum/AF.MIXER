using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Speichert Klänge von AF Nebula als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class NebulaSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afnebula1:{…}“).</summary>
    public const string Prefix = "afnebula1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(NebulaParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, NebulaJsonContext.Default.NebulaParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Klang von AF Nebula.</summary>
    public static NebulaParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), NebulaJsonContext.Default.NebulaParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(NebulaParameters))]
internal sealed partial class NebulaJsonContext : JsonSerializerContext;

/// <summary>
/// Morph-Modus des Pads von AF Nebula: überblendet die vier Klänge in den Ecken nach der Pad-Lage. Zahlen (Ort, Größe,
/// Dichte …) werden gemischt, Aufnahmen, Schalter und Matrix kommen aus der nächstgelegenen Ecke; die Spielhilfen
/// stammen aus dem Hauptklang. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class NebulaMorph
{
    private static readonly HashSet<string> s_nearestOnly = ["Matrix", "MorphCorners"];

    /// <summary>Im Morph-Modus der überblendete Klang (als normaler Klang ohne Ecken), sonst die Parameter selbst.</summary>
    public static NebulaParameters Resolve(NebulaParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PadMode != PadMode.Morph || parameters.MorphCorners is not { Length: 4 } corners || corners.Any(corner => corner is null))
        {
            return parameters;
        }

        double[] weights = JsonMorph.CornerWeights(parameters.PadX, parameters.PadY);
        int nearest = Array.IndexOf(weights, weights.Max());
        JsonNode?[] nodes = [.. corners.Select(corner => JsonSerializer.SerializeToNode(corner!, NebulaJsonContext.Default.NebulaParameters))];
        JsonNode? blended = JsonMorph.Blend(nodes, weights, nearest, typeof(NebulaParameters), string.Empty, NebulaJsonContext.Default.Options, s_nearestOnly);
        NebulaParameters result = blended?.Deserialize(NebulaJsonContext.Default.NebulaParameters) ?? corners[nearest]!.Clone();
        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.MacroValues = (double[])parameters.MacroValues.Clone();
        result.PositionOffset = parameters.PositionOffset;
        result.ScanOffset = parameters.ScanOffset;
        result.SprayOffset = parameters.SprayOffset;
        result.SizeOffset = parameters.SizeOffset;
        result.DensityOffset = parameters.DensityOffset;
        result.BrightnessOffset = parameters.BrightnessOffset;
        result.SpaceOffset = parameters.SpaceOffset;
        result.Volume = parameters.Volume;
        result.OutputTrimDecibels = parameters.OutputTrimDecibels;
        result.PadMode = PadMode.Assign;
        result.MorphCorners = new NebulaParameters?[4];
        return result.Normalize();
    }
}

/// <summary>
/// Schnellregler von AF Nebula für die Instrument-Karte: Ort, Lauf, Umkreis, Größe, Dichte, Helligkeit, Raum,
/// Lautstärke, die drei Pad-Achsen und die acht Makros des Klangs. Alle sind automatisierbar.
/// </summary>
public static class NebulaMacros
{
    /// <summary>Kennung des Schnellreglers für Makro 1–8 („macro1“ …).</summary>
    public static string MacroIdentifier(int macroIndex) => "macro" + (macroIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Die Schnellregler.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        new("position", new("Position", "Ort"), -100, 100, 0, ParameterUnit.Percent),
        new("scan", new("Scan", "Lauf"), -100, 100, 0, ParameterUnit.Percent),
        new("spray", new("Spray", "Umkreis"), -100, 100, 0, ParameterUnit.Percent),
        new("size", new("Grain Size", "Größe"), -100, 100, 0, ParameterUnit.Percent),
        new("density", new("Density", "Dichte"), -100, 100, 0, ParameterUnit.Percent),
        new("brightness", new("Brightness", "Helligkeit"), -100, 100, 0, ParameterUnit.Percent),
        new("space", new("Space", "Raum"), -100, 100, 0, ParameterUnit.Percent),
        new("volume", new("Volume", "Lautstärke"), 0, 100, 70, ParameterUnit.Percent),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
        .. Enumerable.Range(0, NebulaParameters.MacroCount).Select(index => new EffectParameterInfo(
            MacroIdentifier(index),
            new("Macro " + (index + 1).ToString(CultureInfo.InvariantCulture), "Makro " + (index + 1).ToString(CultureInfo.InvariantCulture)),
            0, 100, 0, ParameterUnit.Percent)),
    ];

    /// <summary>Wendet Schnellregler auf einen Klang an (Wert je Kennung oder der Ersatzwert).</summary>
    public static void Apply(NebulaParameters sound, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(value);
        sound.PositionOffset = value("position", sound.PositionOffset * 100.0) / 100.0;
        sound.ScanOffset = value("scan", sound.ScanOffset * 100.0) / 100.0;
        sound.SprayOffset = value("spray", sound.SprayOffset * 100.0) / 100.0;
        sound.SizeOffset = value("size", sound.SizeOffset * 100.0) / 100.0;
        sound.DensityOffset = value("density", sound.DensityOffset * 100.0) / 100.0;
        sound.BrightnessOffset = value("brightness", sound.BrightnessOffset * 100.0) / 100.0;
        sound.SpaceOffset = value("space", sound.SpaceOffset * 100.0) / 100.0;
        sound.Volume = value("volume", sound.Volume * 100.0) / 100.0;
        sound.PadX = value("padX", sound.PadX * 100.0) / 100.0;
        sound.PadY = value("padY", sound.PadY * 100.0) / 100.0;
        sound.PadZ = value("padZ", sound.PadZ * 100.0) / 100.0;
        for (int index = 0; index < NebulaParameters.MacroCount; index++)
        {
            sound.MacroValues[index] = value(MacroIdentifier(index), sound.MacroValues[index] * 100.0) / 100.0;
        }

        sound.Normalize();
    }

    /// <summary>Wert eines Schnellreglers aus einem Klang (für die Anzeige); null bei unbekannter Kennung.</summary>
    public static double? Read(NebulaParameters sound, string identifier)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(identifier);
        if (identifier.StartsWith("macro", StringComparison.Ordinal)
            && int.TryParse(identifier.AsSpan(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            && number >= 1 && number <= NebulaParameters.MacroCount)
        {
            return sound.MacroValues[number - 1] * 100.0;
        }

        return identifier switch
        {
            "position" => sound.PositionOffset * 100.0,
            "scan" => sound.ScanOffset * 100.0,
            "spray" => sound.SprayOffset * 100.0,
            "size" => sound.SizeOffset * 100.0,
            "density" => sound.DensityOffset * 100.0,
            "brightness" => sound.BrightnessOffset * 100.0,
            "space" => sound.SpaceOffset * 100.0,
            "volume" => sound.Volume * 100.0,
            "padX" => sound.PadX * 100.0,
            "padY" => sound.PadY * 100.0,
            "padZ" => sound.PadZ * 100.0,
            _ => null,
        };
    }
}
