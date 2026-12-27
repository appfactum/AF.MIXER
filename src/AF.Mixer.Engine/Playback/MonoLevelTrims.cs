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
        ["mono.fat-bass"] = -9.5, // gemessen -10.5 LUFS
        ["mono.driven-bass"] = -9.8, // gemessen -10.2 LUFS
        ["mono.acid-bass"] = -9.2, // gemessen -10.8 LUFS
        ["mono.sine-sub"] = -15.8, // gemessen -4.2 LUFS
        ["mono.ladder-bass"] = -11.2, // gemessen -8.8 LUFS
        ["mono.feedback-growl"] = -10.8, // gemessen -9.2 LUFS
        ["mono.round-bass"] = -6.6, // gemessen -13.4 LUFS
        ["mono.rubber-bass"] = -5.5, // gemessen -14.5 LUFS
        ["mono.pluck-bass"] = -4.1, // gemessen -15.9 LUFS
        ["mono.deep-reese"] = -2.0, // gemessen -18.0 LUFS
        ["mono.funk-pulse"] = -2.8, // gemessen -17.2 LUFS
        ["mono.sub-thump"] = -3.6, // gemessen -16.4 LUFS
        ["mono.growl-bass"] = -0.3, // gemessen -19.7 LUFS
        ["mono.wide-saw-bass"] = -7.3, // gemessen -12.7 LUFS
        ["mono.wobble-bass"] = -2.5, // gemessen -17.5 LUFS
        ["mono.octave-duo-bass"] = -5.9, // gemessen -14.1 LUFS
        ["mono.smooth-bass"] = -3.8, // gemessen -16.2 LUFS
        ["mono.classic-lead"] = -9.8, // gemessen -10.2 LUFS
        ["mono.sync-lead"] = -11.0, // gemessen -9.0 LUFS
        ["mono.ms-screamer"] = -8.2, // gemessen -11.8 LUFS
        ["mono.singing-lead"] = -4.0, // gemessen -16.0 LUFS
        ["mono.square-lead"] = -3.6, // gemessen -16.4 LUFS
        ["mono.fifth-lead"] = -5.2, // gemessen -14.8 LUFS
        ["mono.screaming-sync"] = -0.5, // gemessen -19.5 LUFS
        ["mono.soft-flute"] = -3.1, // gemessen -16.9 LUFS
        ["mono.brass-lead"] = -5.3, // gemessen -14.7 LUFS
        ["mono.duo-lead"] = -6.3, // gemessen -13.7 LUFS
        ["mono.glide-lead"] = -14.9, // gemessen -5.1 LUFS
        ["mono.tape-lead"] = -2.2, // gemessen -17.8 LUFS
        ["mono.ring-lead"] = -2.5, // gemessen -17.5 LUFS
        ["mono.pwm-lead"] = -3.7, // gemessen -16.3 LUFS
        ["mono.curtis-sequence"] = -3.8, // gemessen -16.2 LUFS
        ["mono.bandpass-pluck"] = -0.5, // gemessen -19.5 LUFS
        ["mono.bouncing-sequence"] = -6.1, // gemessen -13.9 LUFS
        ["mono.arp-pluck"] = -4.7, // gemessen -15.3 LUFS
        ["mono.dark-sequence"] = -3.7, // gemessen -16.3 LUFS
        ["mono.resonant-steps"] = -1.4, // gemessen -18.6 LUFS
        ["mono.glass-sequence"] = -2.9, // gemessen -17.1 LUFS
        ["mono.pulse-sequence"] = -0.8, // gemessen -19.2 LUFS
        ["mono.bandpass-steps"] = -2.4, // gemessen -17.6 LUFS
        ["mono.hollow-sequence"] = -5.8, // gemessen -14.2 LUFS
        ["mono.stereo-drone"] = -10.9, // gemessen -9.1 LUFS
        ["mono.warm-swell"] = -6.2, // gemessen -13.8 LUFS
        ["mono.evolving-drone"] = -6.7, // gemessen -13.3 LUFS
        ["mono.dark-drone"] = -5.3, // gemessen -14.7 LUFS
        ["mono.wide-strings"] = -7.0, // gemessen -13.0 LUFS
        ["mono.breathing-pad"] = -5.5, // gemessen -14.5 LUFS
        ["mono.morph-pad"] = -5.3, // gemessen -14.7 LUFS
        ["mono.vowel-pad"] = -3.3, // gemessen -16.7 LUFS
        ["mono.analog-kick"] = -1.3, // gemessen -18.7 LUFS
        ["mono.analog-tom"] = -3.8, // gemessen -16.2 LUFS
        ["mono.noise-snare"] = -3.4, // gemessen -16.6 LUFS
        ["mono.hi-hat"] = 0.2, // gemessen -20.2 LUFS
        ["mono.clave"] = -0.9, // gemessen -19.1 LUFS
        ["mono.zap"] = -1.5, // gemessen -18.5 LUFS
        ["mono.siren"] = -3.3, // gemessen -16.7 LUFS
        ["mono.laser"] = -3.3, // gemessen -16.7 LUFS
        ["mono.wind"] = 0.2, // gemessen -20.2 LUFS
        ["mono.random-bleeps"] = -0.9, // gemessen -19.1 LUFS
        ["mono.feedback-howl"] = -2.4, // gemessen -17.6 LUFS
        ["mono.ring-bells"] = -7.2, // gemessen -12.8 LUFS
        ["mono.rising-sweep"] = -7.0, // gemessen -13.0 LUFS
        ["mono.alarm"] = -1.5, // gemessen -18.5 LUFS
        ["mono.bubbles"] = -3.4, // gemessen -16.6 LUFS
        ["mono.machine-drone"] = -1.9, // gemessen -18.1 LUFS
        ["mono.vocoder-talking-robot"] = -0.8, // gemessen -19.2 LUFS
        ["mono.vocoder-sung-lead"] = 0.1, // gemessen -20.1 LUFS
        ["mono.vocoder-hard-tune"] = 0.4, // gemessen -20.4 LUFS
        ["mono.vocoder-electro-bass"] = -0.2, // gemessen -19.8 LUFS
        ["mono.vocoder-giant-bass"] = -0.2, // gemessen -19.8 LUFS
        ["mono.vocoder-chatterbox"] = -1.4, // gemessen -18.6 LUFS
        ["mono.vocoder-expressive"] = -2.5, // gemessen -17.5 LUFS
        ["mono.vocoder-voice-wah"] = -7.2, // gemessen -12.8 LUFS
        ["mono.vocoder-noise-ghost"] = -1.3, // gemessen -18.7 LUFS
        ["mono.vocoder-scrambled"] = 5.3, // gemessen -25.3 LUFS
    };
}
