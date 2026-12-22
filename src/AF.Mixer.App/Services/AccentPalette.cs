using System.Windows.Media;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.App.Services;

/// <summary>Akzentfarben und ihre abgeleiteten Töne (Schrift, weiche Hinterlegung, Schrift auf der Farbe).</summary>
public static class AccentPalette
{
    private static readonly Color DarkInk = Color.FromRgb(0x1D, 0x14, 0x04);

    /// <summary>Die Akzentfarbe selbst (Flächen: Hauptknopf, Wiedergabe, Auswahl).</summary>
    public static Color ColorFor(AccentColor accent) => accent switch
    {
        AccentColor.Blue => Color.FromRgb(0x2F, 0x6F, 0xEB),
        AccentColor.Violet => Color.FromRgb(0x7C, 0x5C, 0xFF),
        AccentColor.Teal => Color.FromRgb(0x0E, 0x9F, 0x8E),
        AccentColor.Orange => Color.FromRgb(0xE8, 0x83, 0x3A),
        AccentColor.Red => Color.FromRgb(0xE5, 0x48, 0x4D),
        AccentColor.Graphite => Color.FromRgb(0x5A, 0x61, 0x70),
        _ => Color.FromRgb(0xF0, 0xA5, 0x3A),
    };

    /// <summary>Akzent als Schrift oder Icon auf den Flächen des Themas (hell: bei hellen Akzenten abgedunkelt, damit sie lesbar bleibt).</summary>
    public static Color TextColorFor(AccentColor accent, bool isDarkTheme)
    {
        Color color = ColorFor(accent);
        if (isDarkTheme)
        {
            return Mix(color, Colors.White, IsBright(color) ? 0.28 : 0.45);
        }

        return IsBright(color) ? Mix(color, Colors.Black, 0.45) : color;
    }

    /// <summary>Weiche Hinterlegung (aktive Reiter, gewählte Zeilen).</summary>
    public static Color SoftColorFor(AccentColor accent, bool isDarkTheme)
        => isDarkTheme ? Mix(ColorFor(accent), Color.FromRgb(0x18, 0x17, 0x14), 0.78) : Mix(ColorFor(accent), Colors.White, 0.72);

    /// <summary>Schrift und Icons auf der Akzentfarbe: dunkel auf hellen Akzenten (Bernstein, Orange), sonst weiß.</summary>
    public static Color OnColorFor(AccentColor accent) => IsBright(ColorFor(accent)) ? DarkInk : Colors.White;

    /// <summary>Schrift der hellen Displays („Papier“): dunkle Tinte.</summary>
    public static readonly Color PaperInk = Color.FromRgb(0x23, 0x21, 0x1D);

    /// <summary>Beschriftungen der hellen Displays.</summary>
    public static readonly Color PaperLabel = Color.FromRgb(0x5C, 0x57, 0x4F);

    /// <summary>Linien und Ränder der hellen Displays.</summary>
    public static readonly Color PaperBorder = Color.FromRgb(0xCF, 0xC9, 0xBD);

    /// <summary>Schrift der dunklen Displays (Laufzeit, Anzeigefelder): die Akzentfarbe, deutlich aufgehellt.</summary>
    public static Color DisplayTextFor(AccentColor accent) => Mix(ColorFor(accent), Colors.White, 0.45);

    /// <summary>Schrift der Displays je nach Farbschema: dunkel die aufgehellte Akzentfarbe, hell die Tinte.</summary>
    public static Color DisplayTextFor(AccentColor accent, bool isDarkTheme) => isDarkTheme ? DisplayTextFor(accent) : PaperInk;

    /// <summary>Beschriftungen der Displays je nach Farbschema.</summary>
    public static Color DisplayLabelFor(AccentColor accent, bool isDarkTheme) => isDarkTheme ? DisplayLabelFor(accent) : PaperLabel;

    /// <summary>Linien und Ränder der Displays je nach Farbschema.</summary>
    public static Color DisplayBorderFor(AccentColor accent, bool isDarkTheme) => isDarkTheme ? DisplayBorderFor(accent) : PaperBorder;

    /// <summary>Beschriftungen in den Displays: die Display-Schrift, gedämpft (bleibt auf dem dunklen Grund gut lesbar).</summary>
    public static Color DisplayLabelFor(AccentColor accent) => Mix(DisplayTextFor(accent), Colors.Black, 0.28);

    /// <summary>Linien und Ränder in den Displays: sehr dunkel, mit einem Hauch der Akzentfarbe.</summary>
    public static Color DisplayBorderFor(AccentColor accent) => Mix(ColorFor(accent), Color.FromRgb(0x14, 0x14, 0x14), 0.82);

    /// <summary>Fläche eines gewählten Kanalzugs, oben: ein Hauch der Akzentfarbe auf der Kartenfläche.</summary>
    public static Color SelectedCardTopFor(AccentColor accent, bool isDarkTheme)
        => isDarkTheme ? Mix(ColorFor(accent), Color.FromRgb(0x22, 0x21, 0x1F), 0.85) : Mix(ColorFor(accent), Colors.White, 0.78);

    /// <summary>Fläche eines gewählten Kanalzugs im Stil „Neumorphism“: der Grund mit einem Hauch der Akzentfarbe, ohne Verlauf.</summary>
    public static Color SelectedSurfaceFor(AccentColor accent, bool isDarkTheme)
        => Mix(ColorFor(accent), isDarkTheme ? Color.FromRgb(0x2A, 0x2C, 0x33) : Color.FromRgb(0xE3, 0xE0, 0xD9), 0.88);

    /// <summary>Fläche eines gewählten Kanalzugs, unten.</summary>
    public static Color SelectedCardBottomFor(AccentColor accent, bool isDarkTheme)
        => isDarkTheme ? Mix(ColorFor(accent), Color.FromRgb(0x17, 0x16, 0x1A), 0.9) : Mix(ColorFor(accent), Color.FromRgb(0xF0, 0xED, 0xE6), 0.82);

    // Relative Leuchtdichte (sRGB) über 0,3: Weiß hätte darauf weniger als 3:1 Kontrast.
    private static bool IsBright(Color color)
    {
        static double Linear(byte channel)
        {
            double value = channel / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B)) > 0.3;
    }

    private static Color Mix(Color first, Color second, double secondShare) => Color.FromRgb(
        (byte)Math.Round((first.R * (1 - secondShare)) + (second.R * secondShare)),
        (byte)Math.Round((first.G * (1 - secondShare)) + (second.G * secondShare)),
        (byte)Math.Round((first.B * (1 - secondShare)) + (second.B * secondShare)));
}
