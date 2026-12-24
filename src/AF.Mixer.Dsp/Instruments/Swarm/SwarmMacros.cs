using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Swarm;

/// <summary>
/// Regler von AF Schwarm auf der Geräte-Karte, alle automatisierbar: die sechs Hauptregler, Flugzeit, Magnet, Schichten
/// und Raum.
/// </summary>
public static class SwarmMacros
{
    /// <summary>Die Regler in der Reihenfolge der Karte.</summary>
    public static IReadOnlyList<EffectParameterInfo> Definitions { get; } =
    [
        new("tension", new("Tension", "Spannung"), 0, 100, 0, ParameterUnit.Percent),
        new("size", new("Size", "Größe"), 0, 100, 85, ParameterUnit.Percent),
        new("light", new("Light", "Licht"), 0, 100, 62, ParameterUnit.Percent),
        new("pulse", new("Pulse", "Puls"), 0, 100, 0, ParameterUnit.Percent),
        new("drive", new("Drive", "Druck"), 0, 100, 20, ParameterUnit.Percent),
        new("voices", new("Voices", "Stimmen"), SwarmParameters.LayerCount, SwarmSynthesizer.VoiceCount, SwarmSynthesizer.VoiceCount, ParameterUnit.None, StepCount: SwarmSynthesizer.VoiceCount - SwarmParameters.LayerCount),
        new("flight", new("Flight (beats)", "Flug (Schläge)"), SwarmParameters.MinimumFlightBeats, SwarmParameters.MaximumFlightBeats, 2, ParameterUnit.None, IsLogarithmic: true),
        new("pull", new("Magnet", "Magnet"), 0, 100, 0, ParameterUnit.Percent),
        new("pullPitch", new("Magnet pitch", "Magnet Tonhöhe"), 24, 96, 60, ParameterUnit.None),
        new("pullPan", new("Magnet pan", "Magnet Panorama"), -100, 100, 0, ParameterUnit.Percent),
        new("low", new("Low layer", "Schicht Tief"), 0, 100, 80, ParameterUnit.Percent),
        new("middle", new("Middle layer", "Schicht Mitte"), 0, 100, 80, ParameterUnit.Percent),
        new("high", new("High layer", "Schicht Hoch"), 0, 100, 60, ParameterUnit.Percent),
        new("impact", new("Impact", "Einschlag"), 0, 100, 50, ParameterUnit.Percent),
        new("air", new("Air", "Luft"), 0, 100, 40, ParameterUnit.Percent),
        new("reverb", new("Reverb", "Hall"), 0, 100, 45, ParameterUnit.Percent),
        new("echo", new("Echo", "Echo"), 0, 100, 35, ParameterUnit.Percent),
        new("attack", new("Attack", "Einschwingen"), 1, 10_000, 120, ParameterUnit.Milliseconds, IsLogarithmic: true),
        new("release", new("Release", "Ausklang"), 10, 20_000, 2_500, ParameterUnit.Milliseconds, IsLogarithmic: true),
        new("volume", new("Volume", "Lautstärke"), 0, 100, 80, ParameterUnit.Percent),
    ];

    /// <summary>Setzt die Regler in den Klang.</summary>
    public static void Apply(SwarmParameters parameters, Func<string, double, double> value)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(value);
        parameters.Tension = value("tension", parameters.Tension * 100.0) / 100.0;
        parameters.Size = value("size", parameters.Size * 100.0) / 100.0;
        parameters.Light = value("light", parameters.Light * 100.0) / 100.0;
        parameters.Pulse = value("pulse", parameters.Pulse * 100.0) / 100.0;
        parameters.Drive = value("drive", parameters.Drive * 100.0) / 100.0;
        parameters.Voices = (int)Math.Round(value("voices", parameters.Voices));
        parameters.FlightBeats = value("flight", parameters.FlightBeats);
        parameters.Pull = value("pull", parameters.Pull * 100.0) / 100.0;
        parameters.PullPitch = value("pullPitch", parameters.PullPitch);
        parameters.PullPan = value("pullPan", parameters.PullPan * 100.0) / 100.0;
        parameters.Layers[0].Level = value("low", parameters.Layers[0].Level * 100.0) / 100.0;
        parameters.Layers[1].Level = value("middle", parameters.Layers[1].Level * 100.0) / 100.0;
        parameters.Layers[2].Level = value("high", parameters.Layers[2].Level * 100.0) / 100.0;
        parameters.Impact = value("impact", parameters.Impact * 100.0) / 100.0;
        parameters.Air = value("air", parameters.Air * 100.0) / 100.0;
        parameters.Reverb = value("reverb", parameters.Reverb * 100.0) / 100.0;
        parameters.Echo = value("echo", parameters.Echo * 100.0) / 100.0;
        parameters.AttackMilliseconds = value("attack", parameters.AttackMilliseconds);
        parameters.ReleaseMilliseconds = value("release", parameters.ReleaseMilliseconds);
        parameters.Volume = value("volume", parameters.Volume * 100.0) / 100.0;
        parameters.Normalize();
    }

    /// <summary>Liest einen Regler aus dem Klang; null bei unbekannter Kennung.</summary>
    public static double? Read(SwarmParameters parameters, string identifier)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return identifier switch
        {
            "tension" => parameters.Tension * 100.0,
            "size" => parameters.Size * 100.0,
            "light" => parameters.Light * 100.0,
            "pulse" => parameters.Pulse * 100.0,
            "drive" => parameters.Drive * 100.0,
            "voices" => parameters.Voices,
            "flight" => parameters.FlightBeats,
            "pull" => parameters.Pull * 100.0,
            "pullPitch" => parameters.PullPitch,
            "pullPan" => parameters.PullPan * 100.0,
            "low" => parameters.Layers[0].Level * 100.0,
            "middle" => parameters.Layers[1].Level * 100.0,
            "high" => parameters.Layers[2].Level * 100.0,
            "impact" => parameters.Impact * 100.0,
            "air" => parameters.Air * 100.0,
            "reverb" => parameters.Reverb * 100.0,
            "echo" => parameters.Echo * 100.0,
            "attack" => parameters.AttackMilliseconds,
            "release" => parameters.ReleaseMilliseconds,
            "volume" => parameters.Volume * 100.0,
            _ => null,
        };
    }
}
