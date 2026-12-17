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
    };
}
