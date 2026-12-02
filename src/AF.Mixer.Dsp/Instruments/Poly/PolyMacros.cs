using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Poly;

/// <summary>
/// Schnellregler von AF Poly für die Instrument-Karte: die sechs großen Regler der Einsteiger-Ansicht (Helligkeit,
/// Wärme, Bewegung, Breite, Länge, Raum), Vintage, Lautstärke, die drei Pad-Achsen und die sechs Makros des Klangs
/// (Quellen der Modulationsmatrix). Alle sind automatisierbar.
/// </summary>
public static class PolyMacros
{
    /// <summary>Kennung des Schnellreglers für Makro 1–6 („macro1“ …).</summary>
    public static string MacroIdentifier(int macroIndex) => "macro" + (macroIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Die Schnellregler.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        new("brightness", new("Brightness", "Helligkeit"), -100, 100, 0, ParameterUnit.Percent),
        new("warmth", new("Warmth", "Wärme"), -100, 100, 0, ParameterUnit.Percent),
        new("motion", new("Motion", "Bewegung"), 0, 200, 100, ParameterUnit.Percent),
        new("width", new("Width", "Breite"), 0, 200, 100, ParameterUnit.Percent),
        new("length", new("Length", "Länge"), -100, 100, 0, ParameterUnit.Percent),
        new("space", new("Space", "Raum"), -100, 100, 0, ParameterUnit.Percent),
        new("vintage", new("Vintage", "Vintage"), 0, 100, 35, ParameterUnit.Percent),
        new("volume", new("Volume", "Lautstärke"), -36, 6, 0, ParameterUnit.Decibels),
        new("padX", new("Pad X", "Pad X"), 0, 100, 0, ParameterUnit.Percent),
        new("padY", new("Pad Y", "Pad Y"), 0, 100, 0, ParameterUnit.Percent),
        new("padZ", new("Pad Z", "Pad Z"), 0, 100, 0, ParameterUnit.Percent),
        .. Enumerable.Range(0, PolyParameters.MacroCount).Select(index => new EffectParameterInfo(
            MacroIdentifier(index),
            new("Macro " + (index + 1).ToString(CultureInfo.InvariantCulture), "Makro " + (index + 1).ToString(CultureInfo.InvariantCulture)),
            0, 100, 0, ParameterUnit.Percent)),
    ];

    /// <summary>Wendet Schnellregler auf einen Klang an (Wert je Kennung oder der Ersatzwert).</summary>
    public static void Apply(PolyParameters sound, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(value);
        sound.BrightnessOffset = value("brightness", sound.BrightnessOffset * 100.0) / 100.0;
        sound.WarmthOffset = value("warmth", sound.WarmthOffset * 100.0) / 100.0;
        sound.MotionScale = value("motion", sound.MotionScale * 100.0) / 100.0;
        sound.WidthScale = value("width", sound.WidthScale * 100.0) / 100.0;
        sound.ReleaseScale = Math.Pow(4.0, value("length", Math.Log(sound.ReleaseScale, 4.0) * 100.0) / 100.0);
        sound.SpaceOffset = value("space", sound.SpaceOffset * 100.0) / 100.0;
        sound.Vintage = value("vintage", sound.Vintage * 100.0) / 100.0;
        sound.OutputGainDecibels = value("volume", sound.OutputGainDecibels);
        sound.PadX = value("padX", sound.PadX * 100.0) / 100.0;
        sound.PadY = value("padY", sound.PadY * 100.0) / 100.0;
        sound.PadZ = value("padZ", sound.PadZ * 100.0) / 100.0;
        for (int index = 0; index < PolyParameters.MacroCount; index++)
        {
            sound.MacroValues[index] = value(MacroIdentifier(index), sound.MacroValues[index] * 100.0) / 100.0;
        }

        sound.Normalize();
    }

    /// <summary>Wert eines Schnellreglers aus einem Klang (für die Anzeige); null bei unbekannter Kennung.</summary>
    public static double? Read(PolyParameters sound, string identifier)
    {
        ArgumentNullException.ThrowIfNull(sound);
        if (identifier.StartsWith("macro", StringComparison.Ordinal)
            && int.TryParse(identifier.AsSpan(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            && number >= 1 && number <= PolyParameters.MacroCount)
        {
            return sound.MacroValues[number - 1] * 100.0;
        }

        return identifier switch
        {
            "brightness" => sound.BrightnessOffset * 100.0,
            "warmth" => sound.WarmthOffset * 100.0,
            "motion" => sound.MotionScale * 100.0,
            "width" => sound.WidthScale * 100.0,
            "length" => Math.Log(sound.ReleaseScale, 4.0) * 100.0,
            "space" => sound.SpaceOffset * 100.0,
            "vintage" => sound.Vintage * 100.0,
            "volume" => sound.OutputGainDecibels,
            "padX" => sound.PadX * 100.0,
            "padY" => sound.PadY * 100.0,
            "padZ" => sound.PadZ * 100.0,
            _ => null,
        };
    }
}
