using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.General;

/// <summary>
/// Regler des AF GMSynth auf der Geräte-Karte, alle automatisierbar. „Klang“ ist die Programmnummer: als Automation
/// der Spur entspricht sie einem Programmwechsel mitten im Stück.
/// </summary>
public static class GmMacros
{
    /// <summary>Die Regler in der Reihenfolge der Karte.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        new("reverb", new("Reverb", "Hall"), 0, 100, 30, ParameterUnit.Percent),
        new("chorus", new("Chorus", "Chorus"), 0, 100, 0, ParameterUnit.Percent),
        new("brightness", new("Brightness", "Helligkeit"), 0, 100, 50, ParameterUnit.Percent),
        new("release", new("Release", "Ausklang"), -100, 100, 0, ParameterUnit.Percent),
        new("attack", new("Swell", "Anschwellen"), 0, 100, 0, ParameterUnit.Percent),
        new("volume", new("Volume", "Lautstärke"), 0, 100, 80, ParameterUnit.Percent),
        new("program", new("Sound", "Klang"), 1, 128, 1, ParameterUnit.None, StepCount: 127),
    ];

    /// <summary>Setzt die Regler in die Einstellungen.</summary>
    public static void Apply(GmSynthParameters parameters, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(value);
        parameters.Reverb = value("reverb", parameters.Reverb * 100.0) / 100.0;
        parameters.Chorus = value("chorus", parameters.Chorus * 100.0) / 100.0;
        parameters.Brightness = value("brightness", parameters.Brightness * 100.0) / 100.0;
        parameters.Release = value("release", parameters.Release * 100.0) / 100.0;
        parameters.Attack = value("attack", parameters.Attack * 100.0) / 100.0;
        parameters.Volume = value("volume", parameters.Volume * 100.0) / 100.0;
        parameters.Program = (int)Math.Round(value("program", parameters.Program + 1.0)) - 1;
        parameters.Normalize();
    }

    /// <summary>Liest einen Regler aus den Einstellungen; null bei unbekannter Kennung.</summary>
    public static double? Read(GmSynthParameters parameters, string identifier)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return identifier switch
        {
            "reverb" => parameters.Reverb * 100.0,
            "chorus" => parameters.Chorus * 100.0,
            "brightness" => parameters.Brightness * 100.0,
            "release" => parameters.Release * 100.0,
            "attack" => parameters.Attack * 100.0,
            "volume" => parameters.Volume * 100.0,
            "program" => parameters.Program + 1.0,
            _ => null,
        };
    }
}
