using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Schnellregler von AF Pads für die Instrument-Karte: Lautstärke, Tonhöhe, Länge, Helligkeit (automatisierbar).</summary>
public static class PadsMacros
{
    /// <summary>Die Schnellregler.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        new("volume", new("Volume", "Lautstärke"), -36, 6, 0, ParameterUnit.Decibels),
        new("pitch", new("Pitch", "Tonhöhe"), -12, 12, 0, ParameterUnit.Semitones),
        new("length", new("Length", "Länge"), -100, 100, 0, ParameterUnit.Percent),
        new("brightness", new("Brightness", "Helligkeit"), -100, 100, 0, ParameterUnit.Percent),
    ];

    /// <summary>Wendet Schnellregler auf ein Kit an (Wert je Kennung oder der Ersatzwert).</summary>
    public static void Apply(PadsParameters kit, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(kit);
        ArgumentNullException.ThrowIfNull(value);
        kit.OutputGainDecibels = value("volume", kit.OutputGainDecibels);
        kit.PitchOffset = value("pitch", kit.PitchOffset);
        kit.LengthScale = Math.Pow(4.0, value("length", Math.Log(kit.LengthScale, 4.0) * 100.0) / 100.0);
        kit.BrightnessOffset = value("brightness", kit.BrightnessOffset * 100.0) / 100.0;
        kit.Normalize();
    }

    /// <summary>Wert eines Schnellreglers aus einem Kit (für die Anzeige); null bei unbekannter Kennung.</summary>
    public static double? Read(PadsParameters kit, string identifier)
    {
        ArgumentNullException.ThrowIfNull(kit);
        return identifier switch
        {
            "volume" => kit.OutputGainDecibels,
            "pitch" => kit.PitchOffset,
            "length" => Math.Log(kit.LengthScale, 4.0) * 100.0,
            "brightness" => kit.BrightnessOffset * 100.0,
            _ => null,
        };
    }
}
