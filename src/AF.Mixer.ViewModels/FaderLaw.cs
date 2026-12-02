namespace AF.Mixer.ViewModels;

/// <summary>
/// Regelweg der Mixer-Fader wie am Mischpult: Um 0 dB ist der Weg gespreizt (feines Einstellen dort, wo gemischt wird),
/// nach unten rückt die Skala zusammen. Der Wert bleibt in Dezibel – nur die Stelle der Kappe folgt dieser Kurve.
/// </summary>
public static class FaderLaw
{
    /// <summary>Stützstellen: Dezibel → Stelle 0 (unten) bis 1 (oben), dazwischen gerade.</summary>
    private static readonly (double Decibels, double Position)[] Points =
    [
        (6.0, 1.0), (0.0, 0.78), (-6.0, 0.62), (-12.0, 0.48), (-18.0, 0.37), (-24.0, 0.28), (-36.0, 0.16), (-48.0, 0.07), (-60.0, 0.0),
    ];

    /// <summary>Stützstellen der Pegelanzeige neben dem Fader (dBFS, +6 oben).</summary>
    private static readonly (double Decibels, double Position)[] MeterPoints =
    [
        (6.0, 1.0), (0.0, 0.9), (-6.0, 0.76), (-12.0, 0.62), (-18.0, 0.5), (-24.0, 0.4), (-36.0, 0.24), (-48.0, 0.1), (-60.0, 0.0),
    ];

    /// <summary>Größter Wert des Regelwegs.</summary>
    public const double MaximumDecibels = 6.0;

    /// <summary>Kleinster Wert des Regelwegs (Anschlag unten).</summary>
    public const double MinimumDecibels = -60.0;

    /// <summary>Stelle der Kappe 0 (unten) bis 1 (oben) für einen Wert in Dezibel.</summary>
    public static double PositionOf(double decibels) => Interpolate(Points, decibels);

    /// <summary>Wert in Dezibel für eine Stelle der Kappe 0 (unten) bis 1 (oben).</summary>
    public static double DecibelsAt(double position) => Invert(Points, position);

    /// <summary>Stelle 0 (unten) bis 1 (oben) eines Pegels in der Pegelanzeige neben dem Fader.</summary>
    public static double MeterPositionOf(double decibels) => Interpolate(MeterPoints, decibels);

    /// <summary>
    /// Rechnet die gleichmäßige Pegelstelle der ViewModels (<see cref="MeterScale"/>, −60 … +6 dB auf 0 … 1) in die
    /// Stelle der Pegelanzeige neben dem Fader um.
    /// </summary>
    public static double MeterPositionFromDisplay(double displayPosition)
    {
        double clamped = double.IsNaN(displayPosition) ? 0.0 : Math.Clamp(displayPosition, 0.0, 1.0);
        return MeterPositionOf(MeterScale.MinimumDecibels + (clamped * (MeterScale.MaximumDecibels - MeterScale.MinimumDecibels)));
    }

    private static double Interpolate((double Decibels, double Position)[] points, double decibels)
    {
        if (double.IsNaN(decibels) || decibels <= points[^1].Decibels)
        {
            return 0.0;
        }

        if (decibels >= points[0].Decibels)
        {
            return 1.0;
        }

        for (int index = 1; index < points.Length; index++)
        {
            (double upperDecibels, double upperPosition) = points[index - 1];
            (double lowerDecibels, double lowerPosition) = points[index];
            if (decibels >= lowerDecibels)
            {
                return lowerPosition + ((upperPosition - lowerPosition) * (decibels - lowerDecibels) / (upperDecibels - lowerDecibels));
            }
        }

        return 0.0;
    }

    private static double Invert((double Decibels, double Position)[] points, double position)
    {
        if (double.IsNaN(position) || position <= 0.0)
        {
            return points[^1].Decibels;
        }

        if (position >= 1.0)
        {
            return points[0].Decibels;
        }

        for (int index = 1; index < points.Length; index++)
        {
            (double upperDecibels, double upperPosition) = points[index - 1];
            (double lowerDecibels, double lowerPosition) = points[index];
            if (position >= lowerPosition)
            {
                return lowerDecibels + ((upperDecibels - lowerDecibels) * (position - lowerPosition) / (upperPosition - lowerPosition));
            }
        }

        return points[^1].Decibels;
    }
}
