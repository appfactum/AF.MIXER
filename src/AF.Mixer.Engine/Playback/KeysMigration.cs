using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Stellt Spuren der früheren Instrumente Flügel und E-Piano auf AF Keys um: Die Preset-Kennung bleibt (AF Keys hat
/// gleichnamige Werksklänge), Schnellregler mit gleicher Bedeutung behalten ihren Wert und ihre Automation
/// (Hammerhärte → Helligkeit, Tremolo → Tremolo …), die übrigen (Saitensteife, Chorsaiten, Breite, Biss, Glocke,
/// Tremolo-Tempo) wandern in einen eigenen Klang der Spur.
/// </summary>
public static class KeysMigration
{
    // Werksklänge der früheren Instrumente; AF Keys hat Klänge mit denselben Kennungen. Der erste ist der Ersatz für unbekannte.
    private static readonly string[] PianoPresetIdentifiers = ["piano.concert-grand", "piano.bright-pop", "piano.upright-saloon"];
    private static readonly string[] ElectricPianoPresetIdentifiers = ["epiano.classic-tine", "epiano.barking-tine", "epiano.mellow-tine", "epiano.reed"];

    /// <summary>Stellt eine Spur um; false, wenn sie kein früheres Klavier-Instrument war.</summary>
    public static bool Migrate(TrackDefinition track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.InstrumentKind is not (InstrumentKind.Piano or InstrumentKind.ElectricPiano))
        {
            return false;
        }

        bool isPiano = track.InstrumentKind == InstrumentKind.Piano;
        string[] knownIdentifiers = isPiano ? PianoPresetIdentifiers : ElectricPianoPresetIdentifiers;
        string presetIdentifier = knownIdentifiers.Contains(track.PresetIdentifier, StringComparer.Ordinal) ? track.PresetIdentifier : knownIdentifiers[0];
        track.InstrumentKind = InstrumentKind.Keys;
        track.PresetIdentifier = presetIdentifier;
        track.InstrumentData = string.Empty;

        Dictionary<string, string> renamed = isPiano
            ? new(StringComparer.Ordinal) { ["hardness"] = "brightness", ["decay"] = "decay", ["volume"] = "volume" }
            : new(StringComparer.Ordinal) { ["brightness"] = "brightness", ["decay"] = "decay", ["volume"] = "volume", ["tremoloDepth"] = "tremolo" };
        string[] baked = isPiano ? ["inharmonicity", "unison", "width"] : ["bark", "bell", "tremoloRate"];

        // Werte ohne Gegenstück auf der Karte: in einen eigenen Klang der Spur übernehmen.
        if (baked.Any(track.InstrumentMacros.ContainsKey))
        {
            KeysParameters sound = (AfKeysPresets.FindByIdentifier(presetIdentifier) ?? AfKeysPresets.ConcertGrand).CreateParameters();
            KeysLayerParameters layer = sound.LayerA;
            Dictionary<string, double> macros = track.InstrumentMacros;
            if (macros.TryGetValue("inharmonicity", out double inharmonicity))
            {
                layer.Stiffness = inharmonicity / 100.0;
            }

            if (macros.TryGetValue("unison", out double unison))
            {
                layer.UnisonDetuneCents = unison;
            }

            if (macros.TryGetValue("width", out double width))
            {
                layer.StereoWidth = width / 100.0;
            }

            if (macros.TryGetValue("bark", out double bark))
            {
                layer.Bark = bark / 100.0;
            }

            if (macros.TryGetValue("bell", out double bell))
            {
                layer.Bell = bell / 100.0;
            }

            if (macros.TryGetValue("tremoloRate", out double tremoloRate))
            {
                layer.VariPanRateHz = tremoloRate;
            }

            sound.Normalize();
            track.InstrumentData = KeysSerializer.Encode(sound);
        }

        Dictionary<string, double> kept = new(StringComparer.Ordinal);
        foreach ((string identifier, double value) in track.InstrumentMacros)
        {
            if (renamed.TryGetValue(identifier, out string? newIdentifier))
            {
                kept[newIdentifier] = value;
            }
        }

        track.InstrumentMacros.Clear();
        foreach ((string identifier, double value) in kept)
        {
            track.InstrumentMacros[identifier] = value;
        }

        // Automation und Modulatoren folgen den umbenannten Reglern.
        string Rename(string targetKey)
            => RoutingKeys.TryParseInstrumentMacro(targetKey, out string macro) && renamed.TryGetValue(macro, out string? newMacro)
                ? RoutingKeys.InstrumentMacro(newMacro)
                : targetKey;

        foreach (AutomationLaneDefinition lane in track.AutomationLanes)
        {
            lane.TargetKey = Rename(lane.TargetKey);
        }

        foreach (ModulatorDefinition modulator in track.Modulators)
        {
            foreach (ModulatorTarget target in modulator.Targets)
            {
                target.TargetKey = Rename(target.TargetKey);
            }
        }

        return true;
    }
}
