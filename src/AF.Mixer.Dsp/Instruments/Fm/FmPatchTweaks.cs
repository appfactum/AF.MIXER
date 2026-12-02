namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Schnellregler für FM-Klänge, wie sie Hardware-Synthesizer als „Performance“-Regler anbieten: verändern eine Kopie
/// des Klangs, das Original (Preset, SysEx) bleibt unverändert.
/// </summary>
public static class FmPatchTweaks
{
    private const int MaximumOutputLevel = 99;
    private const int MaximumRate = 99;
    private const int BrightnessRangeLevels = 20;
    private const int ReleaseRangeRates = 35;

    /// <summary>
    /// Wendet Helligkeit (−1 … +1: Pegel der Modulatoren ±20), Rückkopplung (0 … 7, null = unverändert) und Ausklang
    /// (−1 kurz … +1 lang: Release-Rate ∓35) an.
    /// </summary>
    public static FmPatch Apply(FmPatch patch, double brightness, double? feedback, double release)
    {
        ArgumentNullException.ThrowIfNull(patch);
        FmPatch tweaked = patch.Clone();
        int levelOffset = LevelOffset(brightness);
        int rateOffset = ReleaseRateOffset(release);
        foreach (FmOperatorSettings op in tweaked.Operators)
        {
            if (!op.IsCarrier)
            {
                op.OutputLevel = Math.Clamp(op.OutputLevel + levelOffset, 0, MaximumOutputLevel);
            }

            op.Rates[3] = Math.Clamp(op.Rates[3] + rateOffset, 0, MaximumRate);
        }

        if (feedback is double feedbackValue)
        {
            tweaked.FeedbackAmount = Math.Clamp(Math.Round(feedbackValue), 0.0, 7.0);
        }

        return tweaked;
    }

    /// <summary>Um so viel hebt die Helligkeit (−1 … +1) die Pegel der Modulatoren (±20).</summary>
    public static int LevelOffset(double brightness) => (int)Math.Round(Math.Clamp(double.IsFinite(brightness) ? brightness : 0.0, -1.0, 1.0) * BrightnessRangeLevels);

    /// <summary>Um so viel ändert der Ausklang (−1 kurz … +1 lang) die Release-Rate R4 aller Operatoren (∓35).</summary>
    public static int ReleaseRateOffset(double release) => -(int)Math.Round(Math.Clamp(double.IsFinite(release) ? release : 0.0, -1.0, 1.0) * ReleaseRangeRates);
}
