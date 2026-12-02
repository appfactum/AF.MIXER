using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Saw;

/// <summary>Speichert Klänge von AF Saw als Text (JSON) in Projektdateien und Preset-Dateien.</summary>
public static class SawSerializer
{
    /// <summary>Kennung vor dem JSON-Text („afsaw1:{…}“).</summary>
    public const string Prefix = "afsaw1:";

    /// <summary>Klang → Text mit Kennung.</summary>
    public static string Encode(SawParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Prefix + JsonSerializer.Serialize(parameters, SawJsonContext.Default.SawParameters);
    }

    /// <summary>Text mit Kennung → Klang (Werte begrenzt); null, wenn kein gültiger Klang von AF Saw.</summary>
    public static SawParameters? TryDecode(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(text.AsSpan(Prefix.Length), SawJsonContext.Default.SawParameters)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SawParameters))]
internal sealed partial class SawJsonContext : JsonSerializerContext;

/// <summary>
/// Morph-Modus des Pads von AF Saw: überblendet die vier Klänge in den Ecken nach der Pad-Lage (bilinear), wie bei
/// AF Poly. Zahlen werden gemischt, Schalter, Wellen, Matrix und das Gate-Muster kommen aus der nächstgelegenen Ecke; die
/// Spielhilfen (Pad, Makros, Schnellregler, Lautstärke) stammen aus dem Hauptklang. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class SawMorph
{
    private static readonly HashSet<string> s_nearestOnly = ["Matrix", "Points", "MorphCorners", "Steps"];

    /// <summary>Im Morph-Modus der überblendete Klang (als normaler Klang ohne Ecken), sonst die Parameter selbst.</summary>
    public static SawParameters Resolve(SawParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PadMode != PadMode.Morph || parameters.MorphCorners is not { Length: 4 } corners || corners.Any(corner => corner is null))
        {
            return parameters;
        }

        double[] weights = JsonMorph.CornerWeights(parameters.PadX, parameters.PadY);
        int nearest = Array.IndexOf(weights, weights.Max());
        JsonNode?[] nodes = [.. corners.Select(corner => JsonSerializer.SerializeToNode(corner!, SawJsonContext.Default.SawParameters))];
        JsonNode? blended = JsonMorph.Blend(nodes, weights, nearest, typeof(SawParameters), string.Empty, SawJsonContext.Default.Options, s_nearestOnly);
        SawParameters result = blended?.Deserialize(SawJsonContext.Default.SawParameters) ?? corners[nearest]!.Clone();
        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.MacroValues = (double[])parameters.MacroValues.Clone();
        result.BrightnessOffset = parameters.BrightnessOffset;
        result.AttackOffset = parameters.AttackOffset;
        result.WidthScale = parameters.WidthScale;
        result.RhythmAmount = parameters.RhythmAmount;
        result.MotionScale = parameters.MotionScale;
        result.SpaceOffset = parameters.SpaceOffset;
        result.Volume = parameters.Volume;
        result.OutputTrimDecibels = parameters.OutputTrimDecibels;
        result.Quality = parameters.Quality;
        result.PadMode = PadMode.Assign;
        result.MorphCorners = new SawParameters?[4];
        return result.Normalize();
    }
}

/// <summary>
/// Schnellregler von AF Saw für die Instrument-Karte: die sechs großen Regler der Einsteiger-Ansicht (Verstimmung, Weite,
/// Helligkeit, Einsatz, Rhythmus, Raum), die bisherigen Regler des Supersaw (Mischung, Sub, Cutoff, Resonanz,
/// Filter-Hüllkurve, Lautstärke – Automation alter Projekte läuft weiter), die drei Pad-Achsen und die sechs Makros des
/// Klangs. Alle sind automatisierbar.
/// </summary>
public static class SawMacros
{
    /// <summary>Kennung des Schnellreglers für Makro 1–6 („macro1“ …).</summary>
    public static string MacroIdentifier(int macroIndex) => "macro" + (macroIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Die Schnellregler.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        new("detune", new("Detune", "Verstimmung"), 0, 100, 35, ParameterUnit.Percent),
        new("width", new("Width", "Weite"), 0, 100, 80, ParameterUnit.Percent),
        new("brightness", new("Brightness", "Helligkeit"), -100, 100, 0, ParameterUnit.Percent),
        new("attack", new("Onset", "Einsatz"), -100, 100, 0, ParameterUnit.Percent),
        new("rhythm", new("Rhythm", "Rhythmus"), 0, 100, 100, ParameterUnit.Percent),
        new("space", new("Space", "Raum"), -100, 100, 0, ParameterUnit.Percent),
        new("mix", new("Blend", "Mischung"), 0, 100, 75, ParameterUnit.Percent),
        new("sub", new("Sub", "Sub"), 0, 100, 0, ParameterUnit.Percent),
        new("cutoff", new("Cutoff", "Cutoff"), 80, 18_000, 6_000, ParameterUnit.Hertz, IsLogarithmic: true),
        new("resonance", new("Resonance", "Resonanz"), 0, 100, 15, ParameterUnit.Percent),
        new("filterEnvelope", new("Filter env", "Filter-Hüllk."), 0, 6, 1, ParameterUnit.None),
        new("volume", new("Volume", "Lautstärke"), 0, 100, 70, ParameterUnit.Percent),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
        .. Enumerable.Range(0, SawParameters.MacroCount).Select(index => new EffectParameterInfo(
            MacroIdentifier(index),
            new("Macro " + (index + 1).ToString(CultureInfo.InvariantCulture), "Makro " + (index + 1).ToString(CultureInfo.InvariantCulture)),
            0, 100, 0, ParameterUnit.Percent)),
    ];

    /// <summary>Wendet Schnellregler auf einen Klang an (Wert je Kennung oder der Ersatzwert).</summary>
    public static void Apply(SawParameters sound, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(value);
        SawStackSettings stack = sound.Stacks[0];
        stack.Detune = value("detune", stack.Detune * 100.0) / 100.0;
        stack.Width = value("width", stack.Width * 100.0) / 100.0;
        stack.Blend = value("mix", stack.Blend * 100.0) / 100.0;
        sound.BrightnessOffset = value("brightness", sound.BrightnessOffset * 100.0) / 100.0;
        sound.AttackOffset = value("attack", sound.AttackOffset * 100.0) / 100.0;
        sound.RhythmAmount = value("rhythm", sound.RhythmAmount * 100.0) / 100.0;
        sound.SpaceOffset = value("space", sound.SpaceOffset * 100.0) / 100.0;
        sound.SubLevel = value("sub", sound.SubLevel * 100.0) / 100.0;
        sound.FilterCutoffHz = value("cutoff", sound.FilterCutoffHz);
        sound.FilterResonance = value("resonance", sound.FilterResonance * 100.0) / 100.0;
        sound.FilterEnvelopeOctaves = value("filterEnvelope", sound.FilterEnvelopeOctaves);
        sound.Volume = value("volume", sound.Volume * 100.0) / 100.0;
        sound.PadX = value("padX", sound.PadX * 100.0) / 100.0;
        sound.PadY = value("padY", sound.PadY * 100.0) / 100.0;
        sound.PadZ = value("padZ", sound.PadZ * 100.0) / 100.0;
        for (int index = 0; index < SawParameters.MacroCount; index++)
        {
            sound.MacroValues[index] = value(MacroIdentifier(index), sound.MacroValues[index] * 100.0) / 100.0;
        }

        sound.Normalize();
    }

    /// <summary>Wert eines Schnellreglers aus einem Klang (für die Anzeige); null bei unbekannter Kennung.</summary>
    public static double? Read(SawParameters sound, string identifier)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(identifier);
        if (identifier.StartsWith("macro", StringComparison.Ordinal)
            && int.TryParse(identifier.AsSpan(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            && number >= 1 && number <= SawParameters.MacroCount)
        {
            return sound.MacroValues[number - 1] * 100.0;
        }

        return identifier switch
        {
            "detune" => sound.Stacks[0].Detune * 100.0,
            "width" => sound.Stacks[0].Width * 100.0,
            "mix" => sound.Stacks[0].Blend * 100.0,
            "brightness" => sound.BrightnessOffset * 100.0,
            "attack" => sound.AttackOffset * 100.0,
            "rhythm" => sound.RhythmAmount * 100.0,
            "space" => sound.SpaceOffset * 100.0,
            "sub" => sound.SubLevel * 100.0,
            "cutoff" => sound.FilterCutoffHz,
            "resonance" => sound.FilterResonance * 100.0,
            "filterEnvelope" => sound.FilterEnvelopeOctaves,
            "volume" => sound.Volume * 100.0,
            "padX" => sound.PadX * 100.0,
            "padY" => sound.PadY * 100.0,
            "padZ" => sound.PadZ * 100.0,
            _ => null,
        };
    }
}
