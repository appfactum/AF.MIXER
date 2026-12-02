using AF.Mixer.Dsp;

namespace AF.Mixer.ViewModels;

/// <summary>Rechnet Pegel in die Anzeigeskala der Meter um (−60 dB … +6 dB auf 0 … 1).</summary>
public static class MeterScale
{
    /// <summary>Unteres Ende der Skala in dB.</summary>
    public const double MinimumDecibels = -60.0;

    /// <summary>Oberes Ende der Skala in dB.</summary>
    public const double MaximumDecibels = 6.0;

    /// <summary>Linearer Pegel → Anzeigeposition 0 bis 1.</summary>
    public static double ToDisplayPosition(double linearLevel)
    {
        double levelDecibels = AudioMath.GainToDecibels(linearLevel);
        return Math.Clamp((levelDecibels - MinimumDecibels) / (MaximumDecibels - MinimumDecibels), 0.0, 1.0);
    }
}
