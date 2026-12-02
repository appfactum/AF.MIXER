using System.Text.Json;
using System.Text.Json.Nodes;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>
/// Morph-Modus des Pads von AF Wave: überblendet die vier Klänge in den Ecken nach der Pad-Lage (bilinear). Jeder
/// Zahlenwert wird überblendet – Frequenzen, Zeiten und Verhältnisse logarithmisch –, Schalter, Arten, Tabellen und
/// die Modulationsplätze kommen aus der nächstgelegenen Ecke. Die Spielhilfen (Pad, Makros, Lautstärke) stammen aus dem
/// Hauptklang. Läuft außerhalb des Echtzeit-Threads (beim Erzeugen der Parameter).
/// </summary>
public static class WaveMorph
{
    // Felder, die als Ganzes aus der nächstgelegenen Ecke kommen (Reihenfolge und Bedeutung der Einträge können abweichen).
    private static readonly HashSet<string> s_nearestOnly = ["Matrix", "Points", "MorphCorners", "CustomTable"];

    /// <summary>Im Morph-Modus der überblendete Klang (als normaler Klang ohne Ecken), sonst die Parameter selbst.</summary>
    public static WaveParameters Resolve(WaveParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PadMode != PadMode.Morph || parameters.MorphCorners is not { Length: 4 } corners || corners.Any(corner => corner is null))
        {
            return parameters;
        }

        double x = Math.Clamp(parameters.PadX, 0.0, 1.0);
        double y = Math.Clamp(parameters.PadY, 0.0, 1.0);
        double[] weights = [(1.0 - x) * (1.0 - y), x * (1.0 - y), (1.0 - x) * y, x * y];
        int nearest = Array.IndexOf(weights, weights.Max());
        JsonNode?[] nodes = [.. corners.Select(corner => JsonSerializer.SerializeToNode(corner!, WaveJsonContext.Default.WaveParameters))];
        JsonNode? blended = JsonMorph.Blend(nodes, weights, nearest, typeof(WaveParameters), string.Empty, WaveJsonContext.Default.Options, s_nearestOnly);
        WaveParameters result = blended?.Deserialize(WaveJsonContext.Default.WaveParameters) ?? corners[nearest]!.Clone();

        // Spielhilfen aus dem Hauptklang; das Ergebnis ist ein einfacher Klang.
        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.MacroValues = (double[])parameters.MacroValues.Clone();
        result.PositionOffset = parameters.PositionOffset;
        result.WidthScale = parameters.WidthScale;
        result.ReleaseScale = parameters.ReleaseScale;
        result.MotionScale = parameters.MotionScale;
        result.BrightnessOffset = parameters.BrightnessOffset;
        result.SpaceOffset = parameters.SpaceOffset;
        result.OutputGainDecibels = parameters.OutputGainDecibels;
        result.PadMode = PadMode.Assign;
        result.MorphCorners = new WaveParameters?[4];
        return result.Normalize();
    }
}
