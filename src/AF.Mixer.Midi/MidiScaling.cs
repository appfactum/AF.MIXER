namespace AF.Mixer.Midi;

/// <summary>
/// Umrechnung von Reglerwerten zwischen den Auflösungen von MIDI 1.0 (7 und 14 Bit) und MIDI 2.0 (16 und 32 Bit) nach
/// dem Verfahren der MIDI-Spezifikation: Kleinstwert, Mitte und Größtwert bleiben genau erhalten.
/// </summary>
public static class MidiScaling
{
    private const double Center16 = 32_768.0;
    private const double Center32 = 2_147_483_648.0;

    // Mitte eines 7-Bit-Reglers (64 von 127): So ergibt ein aus MIDI 1.0 vergrößerter Wert wieder genau Wert / 127.
    private const double UnitCenter = 64.0 / 127.0;

    /// <summary>Vergrößert die Auflösung eines Werts (z. B. 7 → 16 Bit).</summary>
    public static uint ScaleUp(uint value, int sourceBits, int destinationBits)
    {
        int scaleBits = destinationBits - sourceBits;
        uint shifted = value << scaleBits;
        if (value <= 1u << (sourceBits - 1))
        {
            return shifted;
        }

        // Obere Hälfte: die unteren Bits wiederholen, damit der Größtwert ganz oben ankommt.
        int repeatBits = sourceBits - 1;
        uint repeated = value & ((1u << repeatBits) - 1);
        repeated = scaleBits > repeatBits ? repeated << (scaleBits - repeatBits) : repeated >> (repeatBits - scaleBits);
        while (repeated != 0)
        {
            shifted |= repeated;
            repeated >>= repeatBits;
        }

        return shifted;
    }

    /// <summary>Verringert die Auflösung eines Werts (z. B. 16 → 7 Bit).</summary>
    public static uint ScaleDown(uint value, int sourceBits, int destinationBits) => value >> (sourceBits - destinationBits);

    /// <summary>16-Bit-Wert als 0 … 1.</summary>
    public static double ToUnit16(ushort value) => ToUnit(value, Center16);

    /// <summary>32-Bit-Wert als 0 … 1.</summary>
    public static double ToUnit32(uint value) => ToUnit(value, Center32);

    /// <summary>32-Bit-Wert um die Mitte 0x80000000 als −1 … +1.</summary>
    public static double ToBipolar32(uint value)
        => value >= 0x8000_0000u ? (value - Center32) / (Center32 - 1.0) : (value - Center32) / Center32;

    /// <summary>0 … 1 als 16-Bit-Wert.</summary>
    public static ushort FromUnit16(double value) => (ushort)FromUnit(value, Center16);

    /// <summary>0 … 1 als 32-Bit-Wert.</summary>
    public static uint FromUnit32(double value) => (uint)FromUnit(value, Center32);

    /// <summary>−1 … +1 als 32-Bit-Wert um die Mitte 0x80000000.</summary>
    public static uint FromBipolar32(double value)
    {
        double clean = Clean(value, -1.0);
        return (uint)Math.Round(Center32 + (clean * (clean >= 0.0 ? Center32 - 1.0 : Center32)));
    }

    private static double ToUnit(double value, double center)
        => value <= center ? value / center * UnitCenter : UnitCenter + ((value - center) / (center - 1.0) * (1.0 - UnitCenter));

    private static double FromUnit(double value, double center)
    {
        double clean = Clean(value, 0.0);
        return Math.Round(clean <= UnitCenter ? clean / UnitCenter * center : center + ((clean - UnitCenter) / (1.0 - UnitCenter) * (center - 1.0)));
    }

    private static double Clean(double value, double minimum) => double.IsFinite(value) ? Math.Clamp(value, minimum, 1.0) : 0.0;
}
