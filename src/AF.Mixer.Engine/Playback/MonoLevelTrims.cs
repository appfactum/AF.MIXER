namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Pegel-Abgleich der Werks-Klänge des AF Mono (<see cref="Dsp.Instruments.MonoSynth.MonoSynthPresets"/>), gemessen wie
/// in <see cref="InstrumentLevelCalibration"/> (ohne Abgleich). Die neueren Klänge sind schon im Preset auf das Ziel
/// eingestellt und brauchen kaum Abgleich. Erzeugt mit dem Messwerkzeug, nicht von Hand ändern.
/// </summary>
internal static class MonoLevelTrims
{
    /// <summary>Abgleich in dB je Preset.</summary>
    internal static readonly Dictionary<string, double> TrimDecibels = new(StringComparer.Ordinal)
    {
        ["mono.warm-bass"] = -8.8, // gemessen -11.2 LUFS
        ["mono.acid-bass"] = -6.4, // gemessen -13.6 LUFS
        ["mono.sine-sub"] = -13.0, // gemessen -7.0 LUFS
        ["mono.ladder-bass"] = -7.3, // gemessen -12.7 LUFS
        ["mono.feedback-growl"] = -8.6, // gemessen -11.4 LUFS
        ["mono.round-bass"] = 0.0, // gemessen -20.0 LUFS
        ["mono.rubber-bass"] = -0.2, // gemessen -19.8 LUFS
        ["mono.pluck-bass"] = -0.2, // gemessen -19.8 LUFS
        ["mono.deep-reese"] = 0.0, // gemessen -20.0 LUFS
        ["mono.funk-pulse"] = -0.2, // gemessen -19.8 LUFS
        ["mono.sub-thump"] = -0.2, // gemessen -19.8 LUFS
        ["mono.growl-bass"] = 0.0, // gemessen -20.0 LUFS
        ["mono.wide-saw-bass"] = -0.1, // gemessen -19.9 LUFS
        ["mono.wobble-bass"] = 0.0, // gemessen -20.0 LUFS
        ["mono.octave-duo-bass"] = -0.1, // gemessen -19.9 LUFS
        ["mono.smooth-bass"] = -0.2, // gemessen -19.8 LUFS
        ["mono.classic-lead"] = -2.8, // gemessen -17.2 LUFS
        ["mono.sync-lead"] = -7.8, // gemessen -12.2 LUFS
        ["mono.ms-screamer"] = -7.7, // gemessen -12.3 LUFS
        ["mono.singing-lead"] = 0.0, // gemessen -20.0 LUFS
        ["mono.square-lead"] = -0.2, // gemessen -19.8 LUFS
        ["mono.fifth-lead"] = 0.1, // gemessen -20.1 LUFS
        ["mono.screaming-sync"] = 0.1, // gemessen -20.1 LUFS
        ["mono.soft-flute"] = 0.0, // gemessen -20.0 LUFS
        ["mono.brass-lead"] = -0.1, // gemessen -19.9 LUFS
        ["mono.duo-lead"] = -0.1, // gemessen -19.9 LUFS
        ["mono.glide-lead"] = 0.2, // gemessen -20.2 LUFS
        ["mono.tape-lead"] = 0.1, // gemessen -20.1 LUFS
        ["mono.ring-lead"] = 0.1, // gemessen -20.1 LUFS
        ["mono.pwm-lead"] = 0.2, // gemessen -20.2 LUFS
        ["mono.curtis-sequence"] = 3.3, // gemessen -23.3 LUFS
        ["mono.bandpass-pluck"] = 3.9, // gemessen -23.9 LUFS
        ["mono.bouncing-sequence"] = 0.1, // gemessen -20.1 LUFS
        ["mono.arp-pluck"] = 0.0, // gemessen -20.0 LUFS
        ["mono.dark-sequence"] = 0.1, // gemessen -20.1 LUFS
        ["mono.resonant-steps"] = -0.1, // gemessen -19.9 LUFS
        ["mono.glass-sequence"] = 0.1, // gemessen -20.1 LUFS
        ["mono.pulse-sequence"] = 0.1, // gemessen -20.1 LUFS
        ["mono.bandpass-steps"] = 0.2, // gemessen -20.2 LUFS
        ["mono.hollow-sequence"] = -0.1, // gemessen -19.9 LUFS
        ["mono.stereo-drone"] = -7.4, // gemessen -12.6 LUFS
        ["mono.warm-swell"] = 0.0, // gemessen -20.0 LUFS
        ["mono.evolving-drone"] = -0.1, // gemessen -19.9 LUFS
        ["mono.dark-drone"] = 0.1, // gemessen -20.1 LUFS
        ["mono.wide-strings"] = -0.1, // gemessen -19.9 LUFS
        ["mono.breathing-pad"] = 0.0, // gemessen -20.0 LUFS
        ["mono.morph-pad"] = 0.0, // gemessen -20.0 LUFS
        ["mono.vowel-pad"] = -0.2, // gemessen -19.8 LUFS
        ["mono.analog-kick"] = 0.0, // gemessen -20.0 LUFS
        ["mono.analog-tom"] = 0.2, // gemessen -20.2 LUFS
        ["mono.noise-snare"] = -0.2, // gemessen -19.8 LUFS
        ["mono.hi-hat"] = 0.2, // gemessen -20.2 LUFS
        ["mono.clave"] = -0.2, // gemessen -19.8 LUFS
        ["mono.zap"] = 0.0, // gemessen -20.0 LUFS
        ["mono.siren"] = -0.1, // gemessen -19.9 LUFS
        ["mono.laser"] = 0.2, // gemessen -20.2 LUFS
        ["mono.wind"] = 0.2, // gemessen -20.2 LUFS
        ["mono.random-bleeps"] = 0.1, // gemessen -20.1 LUFS
        ["mono.feedback-howl"] = -0.1, // gemessen -19.9 LUFS
        ["mono.ring-bells"] = -0.1, // gemessen -19.9 LUFS
        ["mono.rising-sweep"] = -0.1, // gemessen -19.9 LUFS
        ["mono.alarm"] = -0.2, // gemessen -19.8 LUFS
        ["mono.bubbles"] = -0.2, // gemessen -19.8 LUFS
        ["mono.machine-drone"] = 0.0, // gemessen -20.0 LUFS
    };
}
