using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Materia;

/// <summary>Speichert Klänge von AF Materia als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class MateriaSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afmateria1:{…}“).</summary>
    public const string Prefix = "afmateria1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(MateriaParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, MateriaJsonContext.Default.MateriaParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Klang von AF Materia.</summary>
    public static MateriaParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), MateriaJsonContext.Default.MateriaParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(MateriaParameters))]
internal sealed partial class MateriaJsonContext : JsonSerializerContext;

/// <summary>
/// Morph-Modus des Pads von AF Materia: überblendet die vier Klänge in den Ecken nach der Pad-Lage. Zahlen (Material,
/// Ausklang, Härte …) werden gemischt, Formen, Schalter und Matrix kommen aus der nächstgelegenen Ecke; die Spielhilfen
/// stammen aus dem Hauptklang. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class MateriaMorph
{
    private static readonly HashSet<string> s_nearestOnly = ["Matrix", "Points", "MorphCorners"];

    /// <summary>Im Morph-Modus der überblendete Klang (als normaler Klang ohne Ecken), sonst die Parameter selbst.</summary>
    public static MateriaParameters Resolve(MateriaParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PadMode != PadMode.Morph || parameters.MorphCorners is not { Length: 4 } corners || corners.Any(corner => corner is null))
        {
            return parameters;
        }

        double[] weights = JsonMorph.CornerWeights(parameters.PadX, parameters.PadY);
        int nearest = Array.IndexOf(weights, weights.Max());
        JsonNode?[] nodes = [.. corners.Select(corner => JsonSerializer.SerializeToNode(corner!, MateriaJsonContext.Default.MateriaParameters))];
        JsonNode? blended = JsonMorph.Blend(nodes, weights, nearest, typeof(MateriaParameters), string.Empty, MateriaJsonContext.Default.Options, s_nearestOnly);
        MateriaParameters result = blended?.Deserialize(MateriaJsonContext.Default.MateriaParameters) ?? corners[nearest]!.Clone();
        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.MacroValues = (double[])parameters.MacroValues.Clone();
        result.LengthOffset = parameters.LengthOffset;
        result.BrightnessOffset = parameters.BrightnessOffset;
        result.SpaceOffset = parameters.SpaceOffset;
        result.Volume = parameters.Volume;
        result.OutputTrimDecibels = parameters.OutputTrimDecibels;
        result.PadMode = PadMode.Assign;
        result.MorphCorners = new MateriaParameters?[4];
        return result.Normalize();
    }
}

/// <summary>
/// Schnellregler von AF Materia für die Instrument-Karte: Material, Härte, Länge, Kopplung, Helligkeit, Raum, Reibung,
/// Lautstärke, die drei Pad-Achsen und die acht Makros des Klangs. Alle sind automatisierbar.
/// </summary>
public static class MateriaMacros
{
    /// <summary>Kennung des Schnellreglers für Makro 1–8 („macro1“ …).</summary>
    public static string MacroIdentifier(int macroIndex) => "macro" + (macroIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Die Schnellregler.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        new("material", new("Material", "Material"), 0, 100, 75, ParameterUnit.Percent),
        new("hardness", new("Hardness", "Härte"), 0, 100, 50, ParameterUnit.Percent),
        new("length", new("Length", "Länge"), -100, 100, 0, ParameterUnit.Percent),
        new("coupling", new("Coupling", "Kopplung"), 0, 100, 40, ParameterUnit.Percent),
        new("brightness", new("Brightness", "Helligkeit"), -100, 100, 0, ParameterUnit.Percent),
        new("space", new("Space", "Raum"), -100, 100, 0, ParameterUnit.Percent),
        new("friction", new("Friction", "Reibung"), 0, 100, 0, ParameterUnit.Percent),
        new("position", new("Strike point", "Anschlagpunkt"), 0, 100, 22, ParameterUnit.Percent),
        new("volume", new("Volume", "Lautstärke"), 0, 100, 70, ParameterUnit.Percent),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
        .. Enumerable.Range(0, MateriaParameters.MacroCount).Select(index => new EffectParameterInfo(
            MacroIdentifier(index),
            new("Macro " + (index + 1).ToString(CultureInfo.InvariantCulture), "Makro " + (index + 1).ToString(CultureInfo.InvariantCulture)),
            0, 100, 0, ParameterUnit.Percent)),
    ];

    /// <summary>Wendet Schnellregler auf einen Klang an (Wert je Kennung oder der Ersatzwert).</summary>
    public static void Apply(MateriaParameters sound, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(value);
        sound.Bodies[0].Material = value("material", sound.Bodies[0].Material * 100.0) / 100.0;
        sound.Bodies[0].Position = value("position", sound.Bodies[0].Position * 100.0) / 100.0;
        sound.Strike.Hardness = value("hardness", sound.Strike.Hardness * 100.0) / 100.0;
        sound.Friction.Level = value("friction", sound.Friction.Level * 100.0) / 100.0;
        sound.LengthOffset = value("length", sound.LengthOffset * 100.0) / 100.0;
        sound.CouplingAmount = value("coupling", sound.CouplingAmount * 100.0) / 100.0;
        sound.BrightnessOffset = value("brightness", sound.BrightnessOffset * 100.0) / 100.0;
        sound.SpaceOffset = value("space", sound.SpaceOffset * 100.0) / 100.0;
        sound.Volume = value("volume", sound.Volume * 100.0) / 100.0;
        sound.PadX = value("padX", sound.PadX * 100.0) / 100.0;
        sound.PadY = value("padY", sound.PadY * 100.0) / 100.0;
        sound.PadZ = value("padZ", sound.PadZ * 100.0) / 100.0;
        for (int index = 0; index < MateriaParameters.MacroCount; index++)
        {
            sound.MacroValues[index] = value(MacroIdentifier(index), sound.MacroValues[index] * 100.0) / 100.0;
        }

        sound.Normalize();
    }

    /// <summary>Wert eines Schnellreglers aus einem Klang (für die Anzeige); null bei unbekannter Kennung.</summary>
    public static double? Read(MateriaParameters sound, string identifier)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(identifier);
        if (identifier.StartsWith("macro", StringComparison.Ordinal)
            && int.TryParse(identifier.AsSpan(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            && number >= 1 && number <= MateriaParameters.MacroCount)
        {
            return sound.MacroValues[number - 1] * 100.0;
        }

        return identifier switch
        {
            "material" => sound.Bodies[0].Material * 100.0,
            "position" => sound.Bodies[0].Position * 100.0,
            "hardness" => sound.Strike.Hardness * 100.0,
            "friction" => sound.Friction.Level * 100.0,
            "length" => sound.LengthOffset * 100.0,
            "coupling" => sound.CouplingAmount * 100.0,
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
