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
        ["mono.warm-bass"] = -13.5, // gemessen -6.5 LUFS
        ["mono.fat-bass"] = -9.6, // gemessen -10.4 LUFS
        ["mono.driven-bass"] = -9.8, // gemessen -10.2 LUFS
        ["mono.acid-bass"] = -9.2, // gemessen -10.8 LUFS
        ["mono.sine-sub"] = -15.8, // gemessen -4.2 LUFS
        ["mono.ladder-bass"] = -11.4, // gemessen -8.6 LUFS
        ["mono.feedback-growl"] = -10.9, // gemessen -9.1 LUFS
        ["mono.round-bass"] = -6.6, // gemessen -13.4 LUFS
        ["mono.rubber-bass"] = -5.7, // gemessen -14.3 LUFS
        ["mono.pluck-bass"] = -4.1, // gemessen -15.9 LUFS
        ["mono.deep-reese"] = -2.2, // gemessen -17.8 LUFS
        ["mono.funk-pulse"] = -2.8, // gemessen -17.2 LUFS
        ["mono.sub-thump"] = -3.6, // gemessen -16.4 LUFS
        ["mono.growl-bass"] = -0.3, // gemessen -19.7 LUFS
        ["mono.wide-saw-bass"] = -7.4, // gemessen -12.6 LUFS
        ["mono.wobble-bass"] = -2.8, // gemessen -17.2 LUFS
        ["mono.octave-duo-bass"] = -6.0, // gemessen -14.0 LUFS
        ["mono.smooth-bass"] = -3.8, // gemessen -16.2 LUFS
        ["mono.classic-lead"] = -9.9, // gemessen -10.1 LUFS
        ["mono.sync-lead"] = -11.3, // gemessen -8.7 LUFS
        ["mono.ms-screamer"] = -8.3, // gemessen -11.7 LUFS
        ["mono.singing-lead"] = -4.2, // gemessen -15.8 LUFS
        ["mono.square-lead"] = -4.0, // gemessen -16.0 LUFS
        ["mono.fifth-lead"] = -5.3, // gemessen -14.7 LUFS
        ["mono.screaming-sync"] = -0.6, // gemessen -19.4 LUFS
        ["mono.soft-flute"] = -3.1, // gemessen -16.9 LUFS
        ["mono.brass-lead"] = -5.4, // gemessen -14.6 LUFS
        ["mono.duo-lead"] = -6.7, // gemessen -13.3 LUFS
        ["mono.glide-lead"] = -15.1, // gemessen -4.9 LUFS
        ["mono.tape-lead"] = -2.4, // gemessen -17.6 LUFS
        ["mono.ring-lead"] = -3.0, // gemessen -17.0 LUFS
        ["mono.pwm-lead"] = -4.0, // gemessen -16.0 LUFS
        ["mono.curtis-sequence"] = -3.9, // gemessen -16.1 LUFS
        ["mono.bandpass-pluck"] = -0.7, // gemessen -19.3 LUFS
        ["mono.bouncing-sequence"] = -6.2, // gemessen -13.8 LUFS
        ["mono.arp-pluck"] = -5.0, // gemessen -15.0 LUFS
        ["mono.dark-sequence"] = -3.7, // gemessen -16.3 LUFS
        ["mono.resonant-steps"] = -1.4, // gemessen -18.6 LUFS
        ["mono.glass-sequence"] = -3.1, // gemessen -16.9 LUFS
        ["mono.pulse-sequence"] = -0.9, // gemessen -19.1 LUFS
        ["mono.bandpass-steps"] = -2.4, // gemessen -17.6 LUFS
        ["mono.hollow-sequence"] = -6.0, // gemessen -14.0 LUFS
        ["mono.stereo-drone"] = -11.5, // gemessen -8.5 LUFS
        ["mono.warm-swell"] = -6.2, // gemessen -13.8 LUFS
        ["mono.evolving-drone"] = -6.8, // gemessen -13.2 LUFS
        ["mono.dark-drone"] = -5.3, // gemessen -14.7 LUFS
        ["mono.wide-strings"] = -7.2, // gemessen -12.8 LUFS
        ["mono.breathing-pad"] = -5.6, // gemessen -14.4 LUFS
        ["mono.morph-pad"] = -5.3, // gemessen -14.7 LUFS
        ["mono.vowel-pad"] = -3.4, // gemessen -16.6 LUFS
        ["mono.analog-kick"] = -1.3, // gemessen -18.7 LUFS
        ["mono.analog-tom"] = -3.8, // gemessen -16.2 LUFS
        ["mono.noise-snare"] = -3.4, // gemessen -16.6 LUFS
        ["mono.hi-hat"] = 0.2, // gemessen -20.2 LUFS
        ["mono.clave"] = -0.9, // gemessen -19.1 LUFS
        ["mono.zap"] = -1.5, // gemessen -18.5 LUFS
        ["mono.siren"] = -3.3, // gemessen -16.7 LUFS
        ["mono.laser"] = -3.4, // gemessen -16.6 LUFS
        ["mono.wind"] = 0.2, // gemessen -20.2 LUFS
        ["mono.random-bleeps"] = -0.9, // gemessen -19.1 LUFS
        ["mono.feedback-howl"] = -2.6, // gemessen -17.4 LUFS
        ["mono.ring-bells"] = -7.6, // gemessen -12.4 LUFS
        ["mono.rising-sweep"] = -7.3, // gemessen -12.7 LUFS
        ["mono.alarm"] = -1.5, // gemessen -18.5 LUFS
        ["mono.bubbles"] = -3.5, // gemessen -16.5 LUFS
        ["mono.machine-drone"] = -2.1, // gemessen -17.9 LUFS
    };
}
