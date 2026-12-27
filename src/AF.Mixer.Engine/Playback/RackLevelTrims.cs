namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Pegelabgleich der Werks-Patches von AF.Rack auf −20 LUFS (Messphrase C4–E4–G4, Anschlag 0,8; gemessen mit
/// <see cref="InstrumentLevelCalibration.MeasurePhraseLoudness"/>).
/// </summary>
internal static class RackLevelTrims
{
    /// <summary>Abgleich in dB je Patch.</summary>
    internal static readonly Dictionary<string, double> TrimDecibels = new(StringComparer.Ordinal)
    {
        ["rack.basic"] = -3.9, // gemessen -16.1 LUFS
        ["rack.two-oscillators"] = -7.2, // gemessen -12.8 LUFS
        ["rack.filter-sweep"] = -4.3, // gemessen -15.7 LUFS
        ["rack.macro-patch"] = -5.9, // gemessen -14.1 LUFS
        ["rack.berlin-sequence"] = 1.0, // gemessen -21.0 LUFS
        ["rack.phaedra-drift"] = -3.2, // gemessen -16.8 LUFS
        ["rack.rubycon-pulse"] = 0.5, // gemessen -20.5 LUFS
        ["rack.oxygene-arp"] = -2.7, // gemessen -17.3 LUFS
        ["rack.equinoxe-sequence"] = 1.5, // gemessen -21.5 LUFS
        ["rack.autobahn-bass"] = -1.6, // gemessen -18.4 LUFS
        ["rack.computer-world"] = -1.0, // gemessen -19.0 LUFS
        ["rack.trans-europe"] = 2.6, // gemessen -22.6 LUFS
        ["rack.stratosfear-echo"] = 4.6, // gemessen -24.6 LUFS
        ["rack.random-bubbles"] = 6.6, // gemessen -26.6 LUFS
        ["rack.synth-pop-arp"] = -2.0, // gemessen -18.0 LUFS
        ["rack.wavefold-sequence"] = -2.7, // gemessen -17.3 LUFS
        ["rack.munich-pulse"] = 5.7, // gemessen -25.7 LUFS
        ["rack.night-drive"] = 2.1, // gemessen -22.1 LUFS
        ["rack.fat-bass"] = -9.6, // gemessen -10.4 LUFS
        ["rack.acid-squelch"] = 5.6, // gemessen -25.6 LUFS
        ["rack.sub-pulse"] = -8.2, // gemessen -11.8 LUFS
        ["rack.robot-bass"] = 3.3, // gemessen -23.3 LUFS
        ["rack.fm-growl"] = -9.1, // gemessen -10.9 LUFS
        ["rack.oxygene-lead"] = -9.9, // gemessen -10.1 LUFS
        ["rack.berlin-solo"] = -2.5, // gemessen -17.5 LUFS
        ["rack.theremin"] = -11.6, // gemessen -8.4 LUFS
        ["rack.pwm-lead"] = -7.7, // gemessen -12.3 LUFS
        ["rack.folded-lead"] = -11.8, // gemessen -8.2 LUFS
        ["rack.analog-kick"] = -2.3, // gemessen -17.7 LUFS
        ["rack.noise-snare"] = 8.4, // gemessen -28.4 LUFS
        ["rack.space-wind"] = 1.6, // gemessen -21.6 LUFS
        ["rack.ring-bells"] = -3.2, // gemessen -16.8 LUFS
        ["rack.acid-matrix"] = 1.2, // gemessen -21.2 LUFS
        ["rack.trance-progression"] = -0.4, // gemessen -19.6 LUFS
        ["rack.rave-hoover"] = -6.7, // gemessen -13.3 LUFS
        ["rack.rolling-bass"] = -2.2, // gemessen -17.8 LUFS
        ["rack.dub-chords"] = 6.3, // gemessen -26.3 LUFS
        ["rack.vocoder-talking-circuit"] = -15.6, // gemessen -4.4 LUFS
        ["rack.vocoder-whispering-wind"] = -10.5, // gemessen -9.5 LUFS
        ["rack.vocoder-sing-along"] = -16.1, // gemessen -3.9 LUFS
        ["rack.vocoder-syllable-steps"] = -15.2, // gemessen -4.8 LUFS
        ["rack.vocoder-chord-choir"] = -14.6, // gemessen -5.4 LUFS
        ["rack.vocoder-stutter"] = -12.4, // gemessen -7.6 LUFS
        ["rack.vocoder-talking-filter"] = -10.2, // gemessen -9.8 LUFS
        ["rack.vocoder-metal-mouth"] = -15.5, // gemessen -4.5 LUFS
    };
}
