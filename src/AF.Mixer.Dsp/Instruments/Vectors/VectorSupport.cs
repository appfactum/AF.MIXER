using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>Speichert Klänge von AF Vector als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class VectorSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afvector1:{…}“).</summary>
    public const string Prefix = "afvector1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(VectorParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, VectorJsonContext.Default.VectorParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Klang von AF Vector.</summary>
    public static VectorParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), VectorJsonContext.Default.VectorParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(VectorParameters))]
internal sealed partial class VectorJsonContext : JsonSerializerContext;

/// <summary>
/// Morph-Modus des Pads von AF Vector: überblendet die vier Klänge in den Ecken nach der Pad-Lage. Zahlen (Lage der Quellen,
/// Schärfe, Dauer …) werden gemischt, Wellen, Schalter und Matrix kommen aus der nächstgelegenen Ecke; die Spielhilfen
/// stammen aus dem Hauptklang. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class VectorMorph
{
    private static readonly HashSet<string> s_nearestOnly = ["Matrix", "Points", "MorphCorners", "CustomTable"];

    /// <summary>Im Morph-Modus der überblendete Klang (als normaler Klang ohne Ecken), sonst die Parameter selbst.</summary>
    public static VectorParameters Resolve(VectorParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PadMode != PadMode.Morph || parameters.MorphCorners is not { Length: 4 } corners || corners.Any(corner => corner is null))
        {
            return parameters;
        }

        double[] weights = JsonMorph.CornerWeights(parameters.PadX, parameters.PadY);
        int nearest = Array.IndexOf(weights, weights.Max());
        JsonNode?[] nodes = [.. corners.Select(corner => JsonSerializer.SerializeToNode(corner!, VectorJsonContext.Default.VectorParameters))];
        JsonNode? blended = JsonMorph.Blend(nodes, weights, nearest, typeof(VectorParameters), string.Empty, VectorJsonContext.Default.Options, s_nearestOnly);
        VectorParameters result = blended?.Deserialize(VectorJsonContext.Default.VectorParameters) ?? corners[nearest]!.Clone();
        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.MacroValues = (double[])parameters.MacroValues.Clone();
        result.SpeedOffset = parameters.SpeedOffset;
        result.BrightnessOffset = parameters.BrightnessOffset;
        result.SpaceOffset = parameters.SpaceOffset;
        result.Volume = parameters.Volume;
        result.OutputTrimDecibels = parameters.OutputTrimDecibels;
        result.PadMode = PadMode.Assign;
        result.MorphCorners = new VectorParameters?[4];
        return result.Normalize();
    }
}

/// <summary>
/// Schnellregler von AF Vector für die Instrument-Karte: Ort, Tempo, Tiefe, Schärfe, Umlauf, Helligkeit, Raum,
/// Lautstärke, die drei Pad-Achsen und die acht Makros des Klangs. Alle sind automatisierbar.
/// </summary>
public static class VectorMacros
{
    /// <summary>Kennung des Schnellreglers für Makro 1–8 („macro1“ …).</summary>
    public static string MacroIdentifier(int macroIndex) => "macro" + (macroIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Die Schnellregler.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        new("placeX", new("Place X", "Ort X"), 0, 100, 50, ParameterUnit.Percent),
        new("placeY", new("Place Y", "Ort Y"), 0, 100, 50, ParameterUnit.Percent),
        new("speed", new("Speed", "Tempo"), -100, 100, 0, ParameterUnit.Percent),
        new("depth", new("Depth", "Tiefe"), 0, 100, 100, ParameterUnit.Percent),
        new("sharpness", new("Sharpness", "Schärfe"), 0, 100, 40, ParameterUnit.Percent),
        new("orbit", new("Orbit", "Umlauf"), 0, 100, 0, ParameterUnit.Percent),
        new("brightness", new("Brightness", "Helligkeit"), -100, 100, 0, ParameterUnit.Percent),
        new("space", new("Space", "Raum"), -100, 100, 0, ParameterUnit.Percent),
        new("volume", new("Volume", "Lautstärke"), 0, 100, 70, ParameterUnit.Percent),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
        .. Enumerable.Range(0, VectorParameters.MacroCount).Select(index => new EffectParameterInfo(
            MacroIdentifier(index),
            new("Macro " + (index + 1).ToString(CultureInfo.InvariantCulture), "Makro " + (index + 1).ToString(CultureInfo.InvariantCulture)),
            0, 100, 0, ParameterUnit.Percent)),
    ];

    /// <summary>Wendet Schnellregler auf einen Klang an (Wert je Kennung oder der Ersatzwert).</summary>
    public static void Apply(VectorParameters sound, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(value);
        sound.CenterX = value("placeX", sound.CenterX * 100.0) / 100.0;
        sound.CenterY = value("placeY", sound.CenterY * 100.0) / 100.0;
        sound.SpeedOffset = value("speed", sound.SpeedOffset * 100.0) / 100.0;
        sound.Depth = value("depth", sound.Depth * 100.0) / 100.0;
        sound.Sharpness = value("sharpness", sound.Sharpness * 100.0) / 100.0;
        sound.Orbit.Size = value("orbit", sound.Orbit.Size * 100.0) / 100.0;
        sound.BrightnessOffset = value("brightness", sound.BrightnessOffset * 100.0) / 100.0;
        sound.SpaceOffset = value("space", sound.SpaceOffset * 100.0) / 100.0;
        sound.Volume = value("volume", sound.Volume * 100.0) / 100.0;
        sound.PadX = value("padX", sound.PadX * 100.0) / 100.0;
        sound.PadY = value("padY", sound.PadY * 100.0) / 100.0;
        sound.PadZ = value("padZ", sound.PadZ * 100.0) / 100.0;
        for (int index = 0; index < VectorParameters.MacroCount; index++)
        {
            sound.MacroValues[index] = value(MacroIdentifier(index), sound.MacroValues[index] * 100.0) / 100.0;
        }

        sound.Normalize();
    }

    /// <summary>Wert eines Schnellreglers aus einem Klang (für die Anzeige); null bei unbekannter Kennung.</summary>
    public static double? Read(VectorParameters sound, string identifier)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(identifier);
        if (identifier.StartsWith("macro", StringComparison.Ordinal)
            && int.TryParse(identifier.AsSpan(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            && number >= 1 && number <= VectorParameters.MacroCount)
        {
            return sound.MacroValues[number - 1] * 100.0;
        }

        return identifier switch
        {
            "placeX" => sound.CenterX * 100.0,
            "placeY" => sound.CenterY * 100.0,
            "speed" => sound.SpeedOffset * 100.0,
            "depth" => sound.Depth * 100.0,
            "sharpness" => sound.Sharpness * 100.0,
            "orbit" => sound.Orbit.Size * 100.0,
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
