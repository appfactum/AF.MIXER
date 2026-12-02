namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Pegel-Abgleich der Werksklänge von AF Saw (<see cref="Dsp.Instruments.Saw.SawPresets"/>), gemessen wie in
/// <see cref="InstrumentLevelCalibration"/> beschrieben: Abgleich = Ziel-Lautheit − Messwert.
/// </summary>
internal static class SawLevelTrims
{
    /// <summary>Abgleich in dB je Werksklang.</summary>
    public static IReadOnlyDictionary<string, double> TrimDecibels { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["supersaw.trance-lead"] = -5.4, // gemessen -14.6 LUFS
        ["supersaw.huge-pad"] = -4.2, // gemessen -15.8 LUFS
        ["supersaw.pluck"] = 5.5, // gemessen -27.9 LUFS; begrenzt, damit die Spitze unter −3 dBFS bleibt
        ["supersaw.big-room-stab"] = -7.2, // gemessen -12.8 LUFS
        ["saw.lead.festival"] = -3.6, // gemessen -16.4 LUFS
        ["saw.lead.anthem"] = -7.3, // gemessen -12.7 LUFS
        ["saw.lead.glass"] = -1.1, // gemessen -18.9 LUFS
        ["saw.lead.glide"] = 1.4, // gemessen -21.4 LUFS
        ["saw.lead.octave"] = -5.9, // gemessen -14.1 LUFS
        ["saw.lead.pulse"] = -7.4, // gemessen -12.6 LUFS
        ["saw.lead.soft"] = -4.7, // gemessen -15.3 LUFS
        ["saw.lead.edge"] = -2.5, // gemessen -17.5 LUFS
        ["saw.lead.singing"] = 2.7, // gemessen -22.7 LUFS
        ["saw.lead.fifth"] = -5.1, // gemessen -14.9 LUFS
        ["saw.pluck.crystal"] = 9.0, // gemessen -29.0 LUFS
        ["saw.pluck.short"] = 8.9, // gemessen -29.5 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["saw.pluck.echo"] = 11.3, // gemessen -31.8 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["saw.pluck.soft"] = 6.4, // gemessen -26.5 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["saw.pluck.hollow"] = 5.1, // gemessen -25.9 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["saw.pluck.bell"] = 2.6, // gemessen -22.6 LUFS
        ["saw.pluck.wide"] = 6.5, // gemessen -27.0 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["saw.pluck.dark"] = 1.7, // gemessen -21.9 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["saw.pluck.thin"] = 10.8, // gemessen -30.8 LUFS
        ["saw.pad.warm"] = -3.3, // gemessen -16.7 LUFS
        ["saw.pad.slow-rise"] = 3.4, // gemessen -23.4 LUFS
        ["saw.pad.airy"] = -1.8, // gemessen -18.2 LUFS
        ["saw.pad.dark"] = -7.4, // gemessen -12.6 LUFS
        ["saw.pad.moving"] = 0.2, // gemessen -20.2 LUFS
        ["saw.pad.strings"] = -2.8, // gemessen -17.2 LUFS
        ["saw.pad.hollow"] = -5.6, // gemessen -14.4 LUFS
        ["saw.pad.shimmer"] = -0.9, // gemessen -19.1 LUFS
        ["saw.pad.thin-sky"] = 0.3, // gemessen -20.3 LUFS
        ["saw.pad.fifths"] = -2.8, // gemessen -17.2 LUFS
        ["saw.bass.detuned"] = -9.6, // gemessen -10.4 LUFS
        ["saw.bass.sub"] = -16.3, // gemessen -3.7 LUFS
        ["saw.bass.saw"] = -10.6, // gemessen -9.4 LUFS
        ["saw.bass.pluck"] = 3.2, // gemessen -23.2 LUFS
        ["saw.bass.growl"] = -7.9, // gemessen -12.1 LUFS
        ["saw.bass.wide"] = -13.2, // gemessen -6.8 LUFS
        ["saw.bass.pulse"] = -3.5, // gemessen -16.5 LUFS
        ["saw.bass.rolling"] = -8.2, // gemessen -11.8 LUFS
        ["saw.chords.house"] = 2.1, // gemessen -22.1 LUFS
        ["saw.chords.soft"] = -2.3, // gemessen -17.7 LUFS
        ["saw.chords.brass"] = -5.7, // gemessen -14.3 LUFS
        ["saw.chords.short"] = 8.0, // gemessen -28.8 LUFS; begrenzt (Spitze unter −3 dBFS)
        ["saw.chords.wide"] = -1.9, // gemessen -18.1 LUFS
        ["saw.chords.dark"] = -4.8, // gemessen -15.2 LUFS
        ["saw.chords.fifth"] = -0.7, // gemessen -19.3 LUFS
        ["saw.chords.hard"] = -4.6, // gemessen -15.4 LUFS
        ["saw.gate.trance-1"] = 0.9, // gemessen -20.9 LUFS
        ["saw.gate.trance-2"] = 0.3, // gemessen -20.3 LUFS
        ["saw.gate.offbeat"] = 2.7, // gemessen -22.7 LUFS
        ["saw.gate.gallop"] = -4.9, // gemessen -15.1 LUFS
        ["saw.gate.stutter"] = -2.2, // gemessen -17.8 LUFS
        ["saw.gate.filter"] = 4.7, // gemessen -24.7 LUFS
        ["saw.gate.stereo"] = 2.2, // gemessen -22.2 LUFS
        ["saw.gate.triplet"] = -0.6, // gemessen -19.4 LUFS
        ["saw.gate.swing"] = 0.0, // gemessen -20.0 LUFS
        ["saw.pump.pad"] = -3.3, // gemessen -16.7 LUFS
        ["saw.pump.chords"] = -6.4, // gemessen -13.6 LUFS
        ["saw.pump.gate"] = 0.5, // gemessen -20.5 LUFS
        ["saw.fx.riser"] = 5.0, // gemessen -25.0 LUFS
        ["saw.fx.downer"] = 2.1, // gemessen -22.1 LUFS
        ["saw.fx.noise-sweep"] = 11.5, // gemessen -31.5 LUFS
        ["saw.fx.siren"] = 4.7, // gemessen -24.7 LUFS
        ["saw.fx.wobble"] = -10.3, // gemessen -9.7 LUFS
        ["saw.fx.detune-drop"] = -2.2, // gemessen -17.8 LUFS
        ["saw.fx.sparkle"] = -1.1, // gemessen -18.9 LUFS
    };
}
