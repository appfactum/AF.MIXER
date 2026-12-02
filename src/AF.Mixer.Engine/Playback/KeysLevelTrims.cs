namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Pegelabgleich der Werksklänge der AF Keys in dB (gemessen mit der Messphrase von
/// <see cref="InstrumentLevelCalibration"/>, Ziel −20 LUFS).
/// </summary>
internal static class KeysLevelTrims
{
    /// <summary>Abgleich je Preset-Kennung.</summary>
    public static IReadOnlyDictionary<string, double> TrimDecibels { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["piano.concert-grand"] = 2.2, // gemessen -22.2 LUFS
        ["keys.chamber-grand"] = 0.2, // gemessen -20.2 LUFS
        ["keys.hall-grand"] = 2.0, // gemessen -22.0 LUFS
        ["keys.ballad-grand"] = -1.4, // gemessen -18.6 LUFS
        ["piano.bright-pop"] = -4.6, // gemessen -15.4 LUFS
        ["keys.rock-grand"] = -5.4, // gemessen -14.6 LUFS
        ["keys.historic-grand"] = 0.2, // gemessen -20.2 LUFS
        ["keys.studio-upright"] = -1.1, // gemessen -18.9 LUFS
        ["piano.upright-saloon"] = 0.8, // gemessen -20.8 LUFS
        ["keys.felt-upright"] = -2.3, // gemessen -17.7 LUFS
        ["keys.honky-tonk"] = 1.6, // gemessen -21.6 LUFS
        ["epiano.classic-tine"] = -0.6, // gemessen -19.4 LUFS
        ["epiano.mellow-tine"] = 5.4, // gemessen -25.4 LUFS
        ["epiano.barking-tine"] = -4.9, // gemessen -15.1 LUFS
        ["keys.suitcase-tine"] = -0.2, // gemessen -19.8 LUFS
        ["keys.phaser-tine"] = 4.1, // gemessen -24.1 LUFS
        ["keys.chorus-tine"] = 3.0, // gemessen -23.0 LUFS
        ["keys.wah-tine"] = 0.7, // gemessen -20.7 LUFS
        ["epiano.reed"] = 3.3, // gemessen -23.3 LUFS
        ["keys.dirty-reed"] = -1.2, // gemessen -18.8 LUFS
        ["keys.funk-clav"] = -3.2, // gemessen -16.8 LUFS
        ["keys.wah-clav"] = -0.1, // gemessen -19.9 LUFS
        ["keys.muted-clav"] = -1.8, // gemessen -18.2 LUFS
        ["keys.baroque-harpsichord"] = -1.4, // gemessen -18.6 LUFS
        ["keys.full-harpsichord"] = 0.2, // gemessen -20.2 LUFS
        ["keys.lute-harpsichord"] = 0.8, // gemessen -20.8 LUFS
        ["keys.grand-tine-layer"] = -0.5, // gemessen -19.5 LUFS
        ["keys.piano-harpsichord-layer"] = -1.8, // gemessen -18.2 LUFS
        ["keys.dual-tine-layer"] = -2.5, // gemessen -17.5 LUFS
        ["keys.tine-grand-split"] = -0.7, // gemessen -19.3 LUFS
        ["keys.clav-reed-split"] = 3.2, // gemessen -23.2 LUFS
    };
}
