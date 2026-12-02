namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Pegel-Abgleich der Werks-Klänge von AF Wave (<see cref="Dsp.Instruments.Wave.WavePresets"/>), gemessen wie in
/// <see cref="InstrumentLevelCalibration"/> (ohne Abgleich). Erzeugt mit dem Messwerkzeug, nicht von Hand ändern.
/// </summary>
internal static class WaveLevelTrims
{
    /// <summary>Abgleich in dB je Preset.</summary>
    internal static readonly Dictionary<string, double> TrimDecibels = new(StringComparer.Ordinal)
    {
        ["wave.basic"] = 0.5, // gemessen -20.5 LUFS
        ["wave.wide-saw"] = -1.7, // gemessen -18.3 LUFS
        ["wave.drawbar-keys"] = 5.7, // gemessen -25.7 LUFS
        ["wave.pwm-strings"] = 4.6, // gemessen -24.6 LUFS
        ["wave.sync-lead"] = -2.3, // gemessen -17.7 LUFS
        ["wave.fm-bell"] = 0.0, // gemessen -20.0 LUFS
        ["wave.spectral-shimmer"] = 0.2, // gemessen -20.2 LUFS
        ["wave.ppg-choir"] = 2.4, // gemessen -22.4 LUFS
        ["wave.wobble-reese"] = -2.3, // gemessen -17.7 LUFS
        ["wave.vowel-lead"] = 3.5, // gemessen -23.5 LUFS
        ["wave.drift-pad"] = 3.0, // gemessen -23.0 LUFS
        ["wave.physics-pad"] = 1.9, // gemessen -21.9 LUFS
        ["wave.sub-foundation"] = 2.0, // gemessen -22.0 LUFS
        ["wave.growl"] = -1.5, // gemessen -18.5 LUFS
        ["wave.formant-bass"] = 4.6, // gemessen -24.6 LUFS
        ["wave.fm-bass"] = 2.4, // gemessen -22.4 LUFS
        ["wave.acid-wave"] = 0.8, // gemessen -20.8 LUFS
        ["wave.digital-bass"] = 5.3, // gemessen -25.3 LUFS
        ["wave.pluck-bass"] = 3.4, // gemessen -23.4 LUFS
        ["wave.hollow-bass"] = 5.6, // gemessen -25.6 LUFS
        ["wave.reese-classic"] = 1.5, // gemessen -21.5 LUFS
        ["wave.neuro"] = -1.0, // gemessen -19.0 LUFS
        ["wave.sync-bass"] = 5.3, // gemessen -25.3 LUFS
        ["wave.808-wave"] = 2.8, // gemessen -22.8 LUFS
        ["wave.chip-bass"] = 5.3, // gemessen -25.3 LUFS
        ["wave.glass-lead"] = 5.4, // gemessen -25.4 LUFS
        ["wave.supersaw-anthem"] = 5.1, // gemessen -25.1 LUFS
        ["wave.chip-lead"] = 3.8, // gemessen -23.8 LUFS
        ["wave.fm-lead"] = 3.2, // gemessen -23.2 LUFS
        ["wave.screamer"] = 2.2, // gemessen -22.2 LUFS
        ["wave.soft-lead"] = 4.0, // gemessen -24.0 LUFS
        ["wave.bit-lead"] = 5.1, // gemessen -25.1 LUFS
        ["wave.wandering-pad"] = 3.4, // gemessen -23.4 LUFS
        ["wave.dark-drift"] = 1.7, // gemessen -21.7 LUFS
        ["wave.glass-pad"] = 2.5, // gemessen -22.5 LUFS
        ["wave.aah-choir"] = 4.4, // gemessen -24.4 LUFS
        ["wave.ooh-pad"] = 3.4, // gemessen -23.4 LUFS
        ["wave.strings-pad"] = 5.0, // gemessen -25.0 LUFS
        ["wave.ppg-pad"] = 4.7, // gemessen -24.7 LUFS
        ["wave.warm-pad"] = 3.1, // gemessen -23.1 LUFS
        ["wave.evolving"] = 4.2, // gemessen -24.2 LUFS
        ["wave.wave-pluck"] = 3.7, // gemessen -23.7 LUFS
        ["wave.mallet"] = 4.4, // gemessen -24.4 LUFS
        ["wave.8bit-keys"] = 4.2, // gemessen -24.2 LUFS
        ["wave.e-piano"] = 3.7, // gemessen -23.7 LUFS
        ["wave.harp"] = 3.6, // gemessen -23.6 LUFS
        ["wave.marimba"] = 2.0, // gemessen -22.0 LUFS
        ["wave.clav"] = 4.9, // gemessen -24.9 LUFS
        ["wave.wave-sequence"] = 3.8, // gemessen -23.8 LUFS
        ["wave.gate-pad"] = 5.1, // gemessen -25.1 LUFS
        ["wave.rhythmic-formant"] = 4.4, // gemessen -24.4 LUFS
        ["wave.morph-keys"] = 4.4, // gemessen -24.4 LUFS
        ["wave.pulse-motion"] = 3.5, // gemessen -23.5 LUFS
        ["wave.spectral-steps"] = 4.0, // gemessen -24.0 LUFS
        ["wave.noise-wind"] = 5.0, // gemessen -25.0 LUFS
        ["wave.metal-breath"] = 4.4, // gemessen -24.4 LUFS
        ["wave.spectral-fog"] = 5.4, // gemessen -25.4 LUFS
        ["wave.ocean"] = 8.5, // gemessen -28.5 LUFS
        ["wave.shimmer-air"] = 4.5, // gemessen -24.5 LUFS
        ["wave.dust-cloud"] = 6.5, // gemessen -26.5 LUFS
        ["wave.laser"] = 5.4, // gemessen -25.4 LUFS
        ["wave.riser"] = 3.0, // gemessen -23.0 LUFS
        ["wave.crash-down"] = 5.6, // gemessen -25.6 LUFS
        ["wave.radio"] = 3.7, // gemessen -23.7 LUFS
    };
}
