using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>
/// Schnellregler von AF.Rack für die Instrument-Karte und den Spielplatz: die vier Regler des Makro-Moduls (wirken nur,
/// wenn eines eingebaut ist) und die Lautstärke. Alle sind automatisierbar.
/// </summary>
public static class RackMacros
{
    /// <summary>Kennung des Schnellreglers für Makro 1–4 („macro1“ …).</summary>
    public static string MacroIdentifier(int macroIndex) => "macro" + (macroIndex + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Die Schnellregler.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        .. Enumerable.Range(0, RackMacroProcessor.MacroNames.Length).Select(index => new EffectParameterInfo(
            MacroIdentifier(index),
            new("Macro " + (index + 1).ToString(CultureInfo.InvariantCulture), "Makro " + (index + 1).ToString(CultureInfo.InvariantCulture)),
            0, 100, 50, ParameterUnit.Percent)),
        new("volume", new("Volume", "Lautstärke"), -36, 6, 0, ParameterUnit.Decibels),
    ];

    /// <summary>Wendet Schnellregler auf einen Patch an (Wert je Kennung oder der Ersatzwert).</summary>
    public static void Apply(RackPatch patch, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(value);
        patch.VolumeDecibels = value("volume", patch.VolumeDecibels);
        if (macroModule(patch) is not { } macro)
        {
            return;
        }

        for (int index = 0; index < RackMacroProcessor.MacroNames.Length; index++)
        {
            string name = RackMacroProcessor.MacroNames[index];
            macro.Parameters[name] = Math.Clamp(value(MacroIdentifier(index), macro.GetParameter(name, 0.5) * 100.0) / 100.0, 0.0, 1.0);
        }
    }

    /// <summary>Wert eines Schnellreglers im Patch (null = unbekannt).</summary>
    public static double? Read(RackPatch patch, string identifier)
    {
        ArgumentNullException.ThrowIfNull(patch);
        if (identifier == "volume")
        {
            return patch.VolumeDecibels;
        }

        for (int index = 0; index < RackMacroProcessor.MacroNames.Length; index++)
        {
            if (identifier == MacroIdentifier(index))
            {
                return macroModule(patch) is { } macro ? macro.GetParameter(RackMacroProcessor.MacroNames[index], 0.5) * 100.0 : null;
            }
        }

        return null;
    }

    // Das (erste) Makro-Modul des Patches.
    private static RackModuleState? macroModule(RackPatch patch) => patch.Modules.FirstOrDefault(module => module.Type == RackModuleCatalog.MacroType);
}
