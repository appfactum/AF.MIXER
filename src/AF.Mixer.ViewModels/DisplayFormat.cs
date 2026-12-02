namespace AF.Mixer.ViewModels;

/// <summary>Einheitliche Textformate für Messwerte (mit echtem Minuszeichen und Landesformat).</summary>
public static class DisplayFormat
{
    private const char MinusSign = '−';

    /// <summary>Pegel in dB, z. B. „−2,4 dB“ (Deutsch) oder „−2.4 dB“ (Englisch); unter −59 dB „−∞ dB“.</summary>
    public static string Decibels(double decibels, CultureInfo culture)
    {
        if (decibels <= -59.9)
        {
            return MinusSign + "∞ dB";
        }

        string numberText = Math.Abs(decibels).ToString("0.0", culture);
        string signText = decibels < -0.05 ? MinusSign.ToString() : decibels > 0.05 ? "+" : string.Empty;
        return signText + numberText + " dB";
    }

    /// <summary>Panorama als „L 30“, „C“ oder „R 15“ (Prozent).</summary>
    public static string Pan(double pan)
    {
        int percentValue = (int)Math.Round(Math.Abs(pan) * 100.0);
        if (percentValue == 0)
        {
            return "C";
        }

        return (pan < 0 ? "L " : "R ") + percentValue.ToString(CultureInfo.InvariantCulture);
    }
}
