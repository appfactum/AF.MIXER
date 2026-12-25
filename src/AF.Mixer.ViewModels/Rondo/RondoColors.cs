using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Rondo;

/// <summary>Farben der Ringe und Hilfen zum Mischen (ARGB).</summary>
public static class RondoColors
{
    /// <summary>Akzent von AF Rondo (Bernstein).</summary>
    public const uint Accent = 0xFFF5AE3D;

    /// <summary>Weiß.</summary>
    public const uint White = 0xFFFFFFFF;

    private static readonly uint[] s_drumColors = [0xFFF5AE3D, 0xFFF0707E, 0xFF4FD1C5, 0xFFB48CF2, 0xFF5AA9F7, 0xFFF2789F, 0xFF9CCF5C, 0xFFD9B98A];

    /// <summary>Farbe eines Rings.</summary>
    public static uint ForRing(RondoRingKind kind, int ringIndex) => kind switch
    {
        RondoRingKind.Rhythm => 0xFFF5AE3D,
        RondoRingKind.Pitch => 0xFF4FD1C5,
        RondoRingKind.Strength => 0xFFB48CF2,
        RondoRingKind.Length => 0xFF5AA9F7,
        RondoRingKind.Motion => 0xFFF2789F,
        _ => s_drumColors[ringIndex % s_drumColors.Length],
    };

    /// <summary>Farbe als „#RRGGBB“ für XAML.</summary>
    public static string ToHex(uint color) => "#" + (color & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture);

    /// <summary>Gleiche Farbe mit anderer Deckkraft (0 … 1).</summary>
    public static uint WithOpacity(uint color, double opacity) => (color & 0xFFFFFF) | ((uint)Math.Round(Math.Clamp(opacity, 0.0, 1.0) * 255.0) << 24);

    /// <summary>Mischt zwei Farben (0 = erste, 1 = zweite), Deckkraft der ersten.</summary>
    public static uint Mix(uint first, uint second, double share)
    {
        double amount = Math.Clamp(share, 0.0, 1.0);
        uint red = blend(first >> 16, second >> 16, amount);
        uint green = blend(first >> 8, second >> 8, amount);
        uint blue = blend(first, second, amount);
        return (first & 0xFF000000) | (red << 16) | (green << 8) | blue;
    }

    private static uint blend(uint first, uint second, double amount) => (uint)Math.Round(((first & 0xFF) * (1.0 - amount)) + ((second & 0xFF) * amount));
}
