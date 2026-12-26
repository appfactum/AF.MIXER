using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Automation;

/// <summary>Art eines automatisierbaren Kanals.</summary>
public enum AutomationChannelKind
{
    /// <summary>Spur.</summary>
    Track,

    /// <summary>Gruppenbus.</summary>
    GroupBus,

    /// <summary>Return-Bus.</summary>
    ReturnBus,

    /// <summary>Master.</summary>
    Master,
}

/// <summary>Ein automatisierbares Ziel mit Wertebereich und Anzeigeformat.</summary>
/// <param name="TargetKey">Schlüssel.</param>
/// <param name="Name">Anzeigename („Lautstärke“, „Kompressor: Schwelle“).</param>
/// <param name="Minimum">Kleinster Wert.</param>
/// <param name="Maximum">Größter Wert.</param>
/// <param name="DefaultValue">Standardwert (neue Automationsspur).</param>
/// <param name="Format">Wert als Text.</param>
public sealed record AutomationTargetInfo(string TargetKey, string Name, double Minimum, double Maximum, double DefaultValue, Func<double, string> Format)
{
    /// <summary>Wert → 0 … 1.</summary>
    public double ToNormalized(double value) => Maximum <= Minimum ? 0.0 : Math.Clamp((value - Minimum) / (Maximum - Minimum), 0.0, 1.0);

    /// <summary>0 … 1 → Wert.</summary>
    public double FromNormalized(double normalized) => Minimum + (Math.Clamp(normalized, 0.0, 1.0) * (Maximum - Minimum));
}

/// <summary>
/// Ein Kanal mit Automationsspuren (Spur, Gruppen- oder Return-Bus, Master): verbindet das Modell mit den Reglern
/// der Oberfläche.
/// </summary>
public sealed class AutomationChannel
{
    /// <summary>Erzeugt den Kanal.</summary>
    public AutomationChannel(
        string key,
        AutomationChannelKind kind,
        Func<string> nameProvider,
        string colorResourceKey,
        List<AutomationLaneDefinition> lanes,
        EffectChainRuntime effects,
        Func<string, double> manualValue)
    {
        Key = key;
        Kind = kind;
        NameProvider = nameProvider;
        ColorResourceKey = colorResourceKey;
        Lanes = lanes;
        Effects = effects;
        ManualValue = manualValue;
    }

    /// <summary>Kanalschlüssel.</summary>
    public string Key { get; }

    /// <summary>Art.</summary>
    public AutomationChannelKind Kind { get; }

    /// <summary>Name.</summary>
    public Func<string> NameProvider { get; }

    /// <summary>Farbe.</summary>
    public string ColorResourceKey { get; }

    /// <summary>Automationsspuren im Modell.</summary>
    public List<AutomationLaneDefinition> Lanes { get; }

    /// <summary>Modulatoren (nur Spuren).</summary>
    public List<ModulatorDefinition>? Modulators { get; init; }

    /// <summary>Effekte des Kanals.</summary>
    public EffectChainRuntime Effects { get; }

    /// <summary>Reglerwert eines Ziels ohne Automation.</summary>
    public Func<string, double> ManualValue { get; }

    /// <summary>Spur (nur bei Spuren) – für Clips und Untertitel.</summary>
    public TrackViewModel? Track { get; init; }

    /// <summary>Namen der Return-Busse für Send-Ziele (leer = keine Sends).</summary>
    public IReadOnlyList<string> SendNames { get; init; } = [];

    /// <summary>True, wenn der Kanal ein Panorama hat.</summary>
    public bool HasPan => Kind != AutomationChannelKind.Master && Kind != AutomationChannelKind.ReturnBus;

    /// <summary>Alle Ziele des Kanals: Lautstärke, Panorama, Sends, Effektparameter.</summary>
    public IReadOnlyList<AutomationTargetInfo> Targets(Func<string, string> text, CultureInfo culture)
    {
        List<AutomationTargetInfo> targets =
        [
            new(RoutingKeys.Volume, text("Automation_TargetVolume"), Engine.Nodes.ChannelStripNode.AutomationMinimumDecibels, Engine.Playback.PlaybackEngine.AutomationMaximumDecibels, 0.0, value => DisplayFormat.Decibels(value, culture)),
        ];
        if (HasPan)
        {
            targets.Add(new(RoutingKeys.Pan, text("Automation_TargetPan"), -1.0, 1.0, 0.0, DisplayFormat.Pan));
        }

        for (int busIndex = 0; busIndex < SendNames.Count; busIndex++)
        {
            targets.Add(new(RoutingKeys.Send(busIndex), string.Format(culture, text("Automation_TargetSend"), SendNames[busIndex]), 0.0, 1.0, 0.0, value => (value * 100.0).ToString("0", culture) + " %"));
        }

        // Schnellregler des Instruments (Automation und LFO).
        if (Track is { IsInstrumentTrack: true } track)
        {
            TrackDefinition trackDefinition = track.Runtime.Definition;
            string instrumentName = text("Automation_Instrument");
            foreach (EffectParameterInfo macro in Engine.Playback.InstrumentMacros.ForTrack(trackDefinition).Where(info => info.Unit != ParameterUnit.Choice))
            {
                targets.Add(new(
                    RoutingKeys.InstrumentMacro(macro.Identifier),
                    instrumentName + ": " + macro.Name.ForCulture(culture),
                    macro.Minimum,
                    macro.Maximum,
                    Engine.Playback.InstrumentMacros.CurrentValue(trackDefinition, macro.Identifier),
                    value => macro.Format(value, culture)));
            }
        }

        // Die vier großen Regler von AF Rondo, sobald die Spur einen Rondo-Clip hat.
        if (Track is { IsInstrumentTrack: true } rondoTrack && rondoTrack.Runtime.Definition.Clips.Find(clip => clip.IsRondo) is MidiClipDefinition { Rondo.Pattern: RondoPattern pattern })
        {
            foreach (RondoMacro macro in Enum.GetValues<RondoMacro>())
            {
                targets.Add(new(RoutingKeys.RondoMacro(macro), "Rondo: " + text("Rondo_Macro_" + macro), 0.0, 1.0, pattern.MacroValue(macro), value => (value * 100.0).ToString("0", culture) + " %"));
            }
        }

        foreach (EffectDefinition definition in Effects.Definitions)
        {
            if (Effects.InstanceFor(definition) is not AudioEffect effect || EffectCatalog.Find(definition.Kind) is not EffectKindInfo kindInfo)
            {
                continue;
            }

            string effectName = kindInfo.Name.ForCulture(culture);
            foreach (EffectParameterInfo parameter in effect.Parameters)
            {
                targets.Add(new(
                    RoutingKeys.EffectParameter(definition.Identifier, parameter.Identifier),
                    effectName + ": " + parameter.Name.ForCulture(culture),
                    parameter.Minimum,
                    parameter.Maximum,
                    definition.Parameters.TryGetValue(parameter.Identifier, out double storedValue) ? storedValue : parameter.DefaultValue,
                    value => parameter.Format(value, culture)));
            }
        }

        return targets;
    }

    /// <summary>Spur eines Ziels oder null.</summary>
    public AutomationLaneDefinition? LaneFor(string targetKey) => Lanes.FirstOrDefault(lane => lane.TargetKey == targetKey);
}
