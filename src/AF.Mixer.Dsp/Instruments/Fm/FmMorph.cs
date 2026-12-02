using System.Text.Json;
using System.Text.Json.Nodes;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Morph-Modus des Pads im FM-Synth (wie das Morph-Quadrat des FM8): überblendet die vier Klänge in den Ecken nach der
/// Pad-Lage (bilinear). Pegel, Raten, Tiefen der Matrix, Filter und Hüllkurven werden gemischt – Frequenzen und Zeiten
/// logarithmisch, Pegel und Raten gerundet –; Verhältnisse (Grob), Wellen, Modi, Kurven, die Rückkopplungs-Route und die
/// Modulationsplätze kommen aus der nächstgelegenen Ecke. Pad und Makros stammen aus dem Hauptklang; Plätze mit Pad X oder
/// Y als Quelle wirken nicht (die beiden Achsen überblenden ja schon). Außerhalb des Echtzeit-Threads.
/// </summary>
public static class FmMorph
{
    private static readonly HashSet<string> s_nearestOnly =
        ["ModulationSlots", "MorphCorners", "Name", "AlgorithmIdentifier", "FeedbackSource", "FeedbackTarget", "PadPhysics"];

    private static readonly HashSet<string> s_roundedIntegers =
    [
        "Rates", "Levels", "OutputLevel", "VelocitySensitivity", "AmplitudeModulationSensitivity", "RateScaling", "BreakPoint", "LeftDepth", "RightDepth",
        "Fine", "Detune", "Skirt", "Resonance", "PitchRates", "PitchLevels", "LfoSpeed", "LfoDelay", "LfoPitchDepth", "LfoAmplitudeDepth",
        "PitchModulationSensitivity",
    ];

    /// <summary>Im Morph-Modus der überblendete Klang (als normaler Klang ohne Ecken), sonst der Klang selbst.</summary>
    public static FmPatch Resolve(FmPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        if (!patch.IsMorphActive)
        {
            return patch;
        }

        FmPatch?[] corners = patch.MorphCorners;
        double[] weights = JsonMorph.CornerWeights(patch.PadX, patch.PadY);
        int nearest = Array.IndexOf(weights, weights.Max());
        JsonNode?[] nodes = [.. corners.Select(corner => JsonSerializer.SerializeToNode(corner!, FmPatchJsonContext.Default.FmPatch))];
        JsonNode? blended = JsonMorph.Blend(nodes, weights, nearest, typeof(FmPatch), string.Empty, FmPatchJsonContext.Default.Options, s_nearestOnly, s_roundedIntegers);
        FmPatch result = blended?.Deserialize(FmPatchJsonContext.Default.FmPatch) ?? corners[nearest]!.Clone();

        // Spielhilfen aus dem Hauptklang; das Ergebnis ist ein einfacher Klang.
        result.PadX = patch.PadX;
        result.PadY = patch.PadY;
        result.PadZ = patch.PadZ;
        result.MacroValues = (double[])patch.MacroValues.Clone();
        result.VolumeDecibels = patch.VolumeDecibels;
        result.PadMode = PadMode.Assign;
        result.MorphCorners = new FmPatch?[4];

        // X und Y überblenden die Ecken; ihre Ziele in der Matrix wirken dann nicht (Z bleibt eine Quelle).
        foreach (FmModulationSlot slot in result.ModulationSlots.Where(slot => slot.Source is FmModulationSource.PadX or FmModulationSource.PadY))
        {
            slot.Amount = 0.0;
        }

        return result.Normalize();
    }
}
