using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace AF.Mixer.Dsp.Instruments;

/// <summary>
/// Überblendet Klänge über ihre JSON-Form (für den Morph-Modus der Pads): Zahlen werden gewichtet gemischt –
/// Frequenzen, Zeiten und Verhältnisse logarithmisch –, Zahlenreihen Element für Element, Objekte Feld für Feld;
/// alles andere (Schalter, Arten, Texte) kommt aus der nächstgelegenen Ecke. Außerhalb des Echtzeit-Threads.
/// </summary>
internal static class JsonMorph
{
    /// <summary>Gewichte der vier Ecken (links unten, rechts unten, links oben, rechts oben) für eine Pad-Lage.</summary>
    public static double[] CornerWeights(double x, double y)
    {
        double clampedX = Math.Clamp(x, 0.0, 1.0);
        double clampedY = Math.Clamp(y, 0.0, 1.0);
        return [(1.0 - clampedX) * (1.0 - clampedY), clampedX * (1.0 - clampedY), (1.0 - clampedX) * clampedY, clampedX * clampedY];
    }

    /// <summary>Überblendet einen Wert.</summary>
    /// <param name="nodes">Der Wert in jeder Ecke.</param>
    /// <param name="weights">Gewichte der Ecken.</param>
    /// <param name="nearest">Nächstgelegene Ecke.</param>
    /// <param name="type">Typ des Werts.</param>
    /// <param name="name">Name der Eigenschaft (bestimmt logarithmisches Mischen).</param>
    /// <param name="options">Optionen mit den Typinformationen des Klangs.</param>
    /// <param name="nearestOnly">Eigenschaften, die als Ganzes aus der nächstgelegenen Ecke kommen.</param>
    /// <param name="roundedIntegers">
    /// Ganzzahlige Eigenschaften (auch Reihen), die gemischt und gerundet werden (FM-Synth: Pegel und Raten 0 … 99); alle
    /// anderen ganzen Zahlen sind Nummern oder Arten und kommen aus der nächstgelegenen Ecke.
    /// </param>
    public static JsonNode? Blend(JsonNode?[] nodes, double[] weights, int nearest, Type type, string name, JsonSerializerOptions options, IReadOnlySet<string> nearestOnly,
        IReadOnlySet<string>? roundedIntegers = null)
    {
        JsonNode? nearestNode = nodes[nearest];
        if (nearestNode is null || nodes.Any(node => node is null) || nearestOnly.Contains(name))
        {
            return nearestNode?.DeepClone();
        }

        Type valueType = Nullable.GetUnderlyingType(type) ?? type;
        if (valueType == typeof(double) || valueType == typeof(float))
        {
            return BlendNumber(nodes, weights, IsLogarithmic(name)) ?? nearestNode.DeepClone();
        }

        if (valueType == typeof(double[]))
        {
            return BlendNumbers(nodes, weights) ?? nearestNode.DeepClone();
        }

        if (roundedIntegers is not null && roundedIntegers.Contains(name))
        {
            if (valueType == typeof(int))
            {
                return BlendNumber(nodes, weights, isLogarithmic: false) is { } blended && blended.TryGetValue(out double number)
                    ? JsonValue.Create((int)Math.Round(number))
                    : nearestNode.DeepClone();
            }

            if (valueType == typeof(int[]))
            {
                return BlendNumbers(nodes, weights) is { } blendedArray
                    ? new JsonArray([.. blendedArray.Select(element => (JsonNode?)JsonValue.Create((int)Math.Round(element!.GetValue<double>())))])
                    : nearestNode.DeepClone();
            }
        }

        if (!options.TryGetTypeInfo(valueType, out JsonTypeInfo? info))
        {
            return nearestNode.DeepClone();
        }

        switch (info.Kind)
        {
            case JsonTypeInfoKind.Object when nodes.All(node => node is JsonObject):
                JsonObject result = [];
                JsonObject nearestObject = (JsonObject)nearestNode;
                foreach (KeyValuePair<string, JsonNode?> entry in nearestObject)
                {
                    JsonPropertyInfo? property = info.Properties.FirstOrDefault(candidate => candidate.Name == entry.Key);
                    JsonNode?[] children = [.. nodes.Select(node => ((JsonObject)node!)[entry.Key])];
                    result[entry.Key] = property is null ? entry.Value?.DeepClone() : Blend(children, weights, nearest, property.PropertyType, entry.Key, options, nearestOnly, roundedIntegers);
                }

                return result;
            case JsonTypeInfoKind.Enumerable when info.ElementType is { } elementType && nodes.All(node => node is JsonArray array && array.Count == ((JsonArray)nearestNode).Count):
                JsonArray blendedArray = [];
                for (int index = 0; index < ((JsonArray)nearestNode).Count; index++)
                {
                    int position = index;
                    JsonNode?[] elements = [.. nodes.Select(node => ((JsonArray)node!)[position])];
                    blendedArray.Add(Blend(elements, weights, nearest, elementType, name, options, nearestOnly, roundedIntegers));
                }

                return blendedArray;
            default:
                return nearestNode.DeepClone();
        }
    }

    private static JsonValue? BlendNumber(JsonNode?[] nodes, double[] weights, bool isLogarithmic)
    {
        double[] values = new double[nodes.Length];
        for (int index = 0; index < nodes.Length; index++)
        {
            if (nodes[index] is not JsonValue value || !value.TryGetValue(out double number) || !double.IsFinite(number))
            {
                return null;
            }

            values[index] = number;
        }

        if (isLogarithmic && values.All(value => value > 0.0))
        {
            return JsonValue.Create(Math.Exp(values.Select((value, index) => Math.Log(value) * weights[index]).Sum()));
        }

        return JsonValue.Create(values.Select((value, index) => value * weights[index]).Sum());
    }

    private static JsonArray? BlendNumbers(JsonNode?[] nodes, double[] weights)
    {
        if (nodes.Any(node => node is not JsonArray) || nodes.Select(node => ((JsonArray)node!).Count).Distinct().Count() != 1)
        {
            return null;
        }

        JsonArray result = [];
        for (int index = 0; index < ((JsonArray)nodes[0]!).Count; index++)
        {
            int position = index;
            JsonValue? value = BlendNumber([.. nodes.Select(node => ((JsonArray)node!)[position])], weights, isLogarithmic: false);
            if (value is null)
            {
                return null;
            }

            result.Add(value);
        }

        return result;
    }

    private static bool IsLogarithmic(string name)
        => name.EndsWith("Hz", StringComparison.Ordinal)
            || name.EndsWith("Milliseconds", StringComparison.Ordinal)
            || name.EndsWith("Seconds", StringComparison.Ordinal)
            || name == "Ratio";
}
