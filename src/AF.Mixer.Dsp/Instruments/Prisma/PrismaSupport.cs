using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>Speichert Klänge von AF Prisma als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class PrismaSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afprisma1:{…}“).</summary>
    public const string Prefix = "afprisma1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(PrismaParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, PrismaJsonContext.Default.PrismaParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Klang von AF Prisma.</summary>
    public static PrismaParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), PrismaJsonContext.Default.PrismaParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PrismaParameters))]
internal sealed partial class PrismaJsonContext : JsonSerializerContext;

/// <summary>
/// Morph-Modus des Pads von AF Prisma: überblendet die vier Klänge in den Ecken nach der Pad-Lage. Zahlen (Morph, Dehnen,
/// Relief …) werden gemischt, Quellen, Schalter und Matrix kommen aus der nächstgelegenen Ecke; die Spielhilfen
/// stammen aus dem Hauptklang. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class PrismaMorph
{
    private static readonly HashSet<string> s_nearestOnly = ["Matrix", "MorphCorners"];

    /// <summary>Im Morph-Modus der überblendete Klang (als normaler Klang ohne Ecken), sonst die Parameter selbst.</summary>
    public static PrismaParameters Resolve(PrismaParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PadMode != PadMode.Morph || parameters.MorphCorners is not { Length: 4 } corners || corners.Any(corner => corner is null))
        {
            return parameters;
        }

        double[] weights = JsonMorph.CornerWeights(parameters.PadX, parameters.PadY);
        int nearest = Array.IndexOf(weights, weights.Max());
        JsonNode?[] nodes = [.. corners.Select(corner => JsonSerializer.SerializeToNode(corner!, PrismaJsonContext.Default.PrismaParameters))];
        JsonNode? blended = JsonMorph.Blend(nodes, weights, nearest, typeof(PrismaParameters), string.Empty, PrismaJsonContext.Default.Options, s_nearestOnly);
        PrismaParameters result = blended?.Deserialize(PrismaJsonContext.Default.PrismaParameters) ?? corners[nearest]!.Clone();
        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.MacroValues = (double[])parameters.MacroValues.Clone();
        result.MorphOffset = parameters.MorphOffset;
        result.StretchOffset = parameters.StretchOffset;
        result.MagnetOffset = parameters.MagnetOffset;
        result.BrightnessOffset = parameters.BrightnessOffset;
        result.DampingOffset = parameters.DampingOffset;
        result.SpreadOffset = parameters.SpreadOffset;
        result.SpaceOffset = parameters.SpaceOffset;
        result.Volume = parameters.Volume;
        result.OutputTrimDecibels = parameters.OutputTrimDecibels;
        result.PadMode = PadMode.Assign;
        result.MorphCorners = new PrismaParameters?[4];
        return result.Normalize();
    }
}

/// <summary>
/// Schnellregler von AF Prisma für die Instrument-Karte: Morph, Dehnen, Magnet, Helligkeit, Dämpfung, Fächer,
/// Raum, Lautstärke, die drei Pad-Achsen und die acht Makros des Klangs. Alle sind automatisierbar.
/// </summary>
public static class PrismaMacros
{
    /// <summary>Kennung des Schnellreglers für Makro 1–8 („macro1“ …).</summary>
    public static string MacroIdentifier(int macroIndex) => "macro" + (macroIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Die Schnellregler.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        new("morph", new("Morph", "Morph"), -100, 100, 0, ParameterUnit.Percent),
        new("stretch", new("Stretch", "Dehnen"), -100, 100, 0, ParameterUnit.Percent),
        new("magnet", new("Magnet", "Magnet"), -100, 100, 0, ParameterUnit.Percent),
        new("brightness", new("Brightness", "Helligkeit"), -100, 100, 0, ParameterUnit.Percent),
        new("damping", new("Damping", "Dämpfung"), -100, 100, 0, ParameterUnit.Percent),
        new("spread", new("Fan", "Fächer"), -100, 100, 0, ParameterUnit.Percent),
        new("space", new("Space", "Raum"), -100, 100, 0, ParameterUnit.Percent),
        new("volume", new("Volume", "Lautstärke"), 0, 100, 70, ParameterUnit.Percent),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
        .. Enumerable.Range(0, PrismaParameters.MacroCount).Select(index => new EffectParameterInfo(
            MacroIdentifier(index),
            new("Macro " + (index + 1).ToString(CultureInfo.InvariantCulture), "Makro " + (index + 1).ToString(CultureInfo.InvariantCulture)),
            0, 100, 0, ParameterUnit.Percent)),
    ];

    /// <summary>Wendet Schnellregler auf einen Klang an (Wert je Kennung oder der Ersatzwert).</summary>
    public static void Apply(PrismaParameters sound, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(value);
        sound.MorphOffset = value("morph", sound.MorphOffset * 100.0) / 100.0;
        sound.StretchOffset = value("stretch", sound.StretchOffset * 100.0) / 100.0;
        sound.MagnetOffset = value("magnet", sound.MagnetOffset * 100.0) / 100.0;
        sound.BrightnessOffset = value("brightness", sound.BrightnessOffset * 100.0) / 100.0;
        sound.DampingOffset = value("damping", sound.DampingOffset * 100.0) / 100.0;
        sound.SpreadOffset = value("spread", sound.SpreadOffset * 100.0) / 100.0;
        sound.SpaceOffset = value("space", sound.SpaceOffset * 100.0) / 100.0;
        sound.Volume = value("volume", sound.Volume * 100.0) / 100.0;
        sound.PadX = value("padX", sound.PadX * 100.0) / 100.0;
        sound.PadY = value("padY", sound.PadY * 100.0) / 100.0;
        sound.PadZ = value("padZ", sound.PadZ * 100.0) / 100.0;
        for (int index = 0; index < PrismaParameters.MacroCount; index++)
        {
            sound.MacroValues[index] = value(MacroIdentifier(index), sound.MacroValues[index] * 100.0) / 100.0;
        }

        sound.Normalize();
    }

    /// <summary>Wert eines Schnellreglers aus einem Klang (für die Anzeige); null bei unbekannter Kennung.</summary>
    public static double? Read(PrismaParameters sound, string identifier)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(identifier);
        if (identifier.StartsWith("macro", StringComparison.Ordinal)
            && int.TryParse(identifier.AsSpan(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            && number >= 1 && number <= PrismaParameters.MacroCount)
        {
            return sound.MacroValues[number - 1] * 100.0;
        }

        return identifier switch
        {
            "morph" => sound.MorphOffset * 100.0,
            "stretch" => sound.StretchOffset * 100.0,
            "magnet" => sound.MagnetOffset * 100.0,
            "brightness" => sound.BrightnessOffset * 100.0,
            "damping" => sound.DampingOffset * 100.0,
            "spread" => sound.SpreadOffset * 100.0,
            "space" => sound.SpaceOffset * 100.0,
            "volume" => sound.Volume * 100.0,
            "padX" => sound.PadX * 100.0,
            "padY" => sound.PadY * 100.0,
            "padZ" => sound.PadZ * 100.0,
            _ => null,
        };
    }
}
