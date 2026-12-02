using System.Text.Json;
using System.Text.Json.Nodes;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Morph-Modus des Pads von AF Poly: überblendet die vier Klänge in den Ecken nach der Pad-Lage (bilinear), wie bei
/// AF Wave. Zahlen werden gemischt, Schalter, Modelle, Matrix und Ebenen kommen aus der nächstgelegenen Ecke; die
/// Spielhilfen (Pad, Makros, Schnellregler, Lautstärke) stammen aus dem Hauptklang. Außerhalb des Echtzeit-Threads.
/// </summary>
public static class PolyMorph
{
    private static readonly HashSet<string> s_nearestOnly = ["Matrix", "Points", "MorphCorners", "LayerB"];

    /// <summary>Im Morph-Modus der überblendete Klang (als normaler Klang ohne Ecken), sonst die Parameter selbst.</summary>
    public static PolyParameters Resolve(PolyParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PadMode != PadMode.Morph || parameters.MorphCorners is not { Length: 4 } corners || corners.Any(corner => corner is null))
        {
            return parameters;
        }

        double[] weights = JsonMorph.CornerWeights(parameters.PadX, parameters.PadY);
        int nearest = Array.IndexOf(weights, weights.Max());
        JsonNode?[] nodes = [.. corners.Select(corner => JsonSerializer.SerializeToNode(corner!, PolyJsonContext.Default.PolyParameters))];
        JsonNode? blended = JsonMorph.Blend(nodes, weights, nearest, typeof(PolyParameters), string.Empty, PolyJsonContext.Default.Options, s_nearestOnly);
        PolyParameters result = blended?.Deserialize(PolyJsonContext.Default.PolyParameters) ?? corners[nearest]!.Clone();

        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.MacroValues = (double[])parameters.MacroValues.Clone();
        result.BrightnessOffset = parameters.BrightnessOffset;
        result.WarmthOffset = parameters.WarmthOffset;
        result.ReleaseScale = parameters.ReleaseScale;
        result.MotionScale = parameters.MotionScale;
        result.WidthScale = parameters.WidthScale;
        result.SpaceOffset = parameters.SpaceOffset;
        result.OutputGainDecibels = parameters.OutputGainDecibels;
        result.PadMode = PadMode.Assign;
        result.MorphCorners = new PolyParameters?[4];
        return result.Normalize();
    }
}
