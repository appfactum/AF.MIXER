namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>
/// Gemessene Obertonreihen eines Konzertflügels (Steinway Modell B, University of Iowa Electronic Music Studios,
/// Einzeltöne pp und mf, nah über den Saiten aufgenommen): Pegel der ersten 40 Teiltöne relativ zum Grundton in dB
/// (ab dem 4. Teilton leicht geglättet, damit Eigenheiten eines einzelnen Stütztons nicht eine ganze Oktave prägen),
/// gemessen in den ersten 100 ms nach dem Anschlag. Enthält Hammer, Anschlagstelle und Abstrahlung (der Grundton
/// tiefer Töne ist schwach). Zwischen den Stützstellen A0, C2 … C7 wird über die Tonhöhe, zwischen pp und mf über
/// die Anschlagstärke interpoliert; lauter als mf wird mit 85 % des pp→mf-Unterschieds weitergerechnet (der Filz
/// wird härter, aber nicht unbegrenzt), leiser als pp entsprechend dunkler. A0 ist aus ff abgeleitet, pp von C6/C7
/// aus mf und dem Unterschied bei C5 (im Original kaum über dem Rauschen).
/// </summary>
internal static class KeysHammerSpectra
{
    /// <summary>Anzahl der Teiltöne je Tabelle.</summary>
    public const int TableLength = 40;

    private static readonly int[] Notes = [21, 36, 48, 60, 72, 84, 96];

    private static readonly sbyte[][] Pianissimo =
    [
        [0, 19, 38, 37, 36, 33, 26, 17, 14, 17, 22, 23, 19, 15, 12, 5, 0, 1, 2, -3, -9, -14, -14, -15, -19, -24, -27, -20, -9, -5, -4, -9, -7, 4, 6, -3, -14, -12, 2, 7], // A0
        [0, 15, 16, 12, 11, 11, 8, 0, -5, -4, -2, -1, -1, -4, -10, -20, -28, -28, -26, -25, -26, -27, -28, -32, -35, -34, -37, -37, -32, -28, -31, -39, -43, -43, -42, -42, -42, -42, -42, -42], // C2
        [0, 4, -2, -4, -8, -12, -17, -28, -36, -37, -36, -37, -44, -47, -48, -53, -57, -58, -57, -57, -57, -56, -56, -56, -55, -55, -54, -54, -54, -54, -54, -54, -55, -56, -56, -57, -57, -57, -58, -58], // C3
        [0, -15, -30, -31, -35, -43, -53, -58, -60, -64, -68, -70, -72, -74, -76, -77, -79, -80, -82, -83, -84, -85, -86, -88, -89, -90, -91, -91, -92, -93, -94, -95, -96, -96, -96, -96, -96, -96, -96, -96], // C4
        [0, -36, -48, -58, -63, -66, -69, -73, -75, -77, -78, -80, -81, -82, -84, -85, -86, -87, -88, -89, -89, -90, -91, -92, -92, -93, -94, -94, -95, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96], // C5
        [0, -41, -62, -75, -83, -85, -86, -87, -88, -89, -92, -93, -93, -93, -93, -93, -93, -93, -93, -93, -93, -93, -93, -93, -93, -93, -94, -94, -95, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96], // C6
        [0, -49, -84, -92, -95, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96], // C7
    ];

    private static readonly sbyte[][] MezzoForte =
    [
        [0, 19, 38, 38, 38, 37, 31, 24, 23, 26, 31, 32, 30, 28, 27, 23, 18, 19, 21, 20, 17, 14, 14, 12, 8, 4, 4, 11, 18, 20, 19, 15, 14, 18, 18, 12, 4, 8, 18, 23], // A0
        [0, 16, 16, 13, 14, 15, 12, 6, 3, 5, 7, 8, 11, 10, 5, -3, -9, -10, -6, -2, 0, 2, 0, -6, -9, -7, -6, -7, -6, -4, -8, -15, -22, -29, -32, -28, -23, -22, -26, -27], // C2
        [0, 5, 2, 0, -3, -4, -5, -12, -13, -9, -12, -16, -16, -13, -16, -25, -34, -35, -34, -40, -45, -44, -46, -52, -54, -50, -48, -48, -50, -49, -52, -59, -63, -64, -65, -66, -67, -68, -70, -70], // C3
        [0, -8, -17, -17, -17, -20, -26, -35, -45, -52, -54, -56, -60, -64, -67, -72, -76, -74, -72, -73, -74, -74, -75, -78, -79, -79, -79, -79, -80, -81, -81, -82, -83, -84, -85, -86, -86, -87, -88, -88], // C4
        [0, -24, -25, -36, -46, -57, -65, -70, -78, -86, -88, -88, -88, -88, -90, -92, -94, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96], // C5
        [0, -29, -39, -53, -64, -72, -78, -83, -88, -92, -95, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96], // C6
        [0, -37, -61, -70, -78, -85, -90, -94, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96, -96], // C7
    ];

    /// <summary>Stellung der Anschlagstärke: 0 = pp, 1 = mf, 2 = ff (MIDI etwa 30, 70, 110).</summary>
    public static double DynamicPosition(double velocity) => (velocity - 0.24) / 0.315;

    /// <summary>Pegel des Teiltons (1 …) in dB relativ zum Grundton für Ton und Stellung der Anschlagstärke.</summary>
    public static double LevelDecibels(int note, int partial, double dynamic)
    {
        int upper = 1;
        while (upper < Notes.Length - 1 && Notes[upper] < note)
        {
            upper++;
        }

        int lower = upper - 1;
        double blend = Math.Clamp((note - Notes[lower]) / (double)(Notes[upper] - Notes[lower]), 0.0, 1.0);
        double soft = Lerp(Value(Pianissimo[lower], partial), Value(Pianissimo[upper], partial), blend);
        double medium = Lerp(Value(MezzoForte[lower], partial), Value(MezzoForte[upper], partial), blend);
        double change = medium - soft;
        double level = dynamic <= 1.0
            ? soft + (Math.Max(-0.6, dynamic) * change)
            : medium + (Math.Min(1.4, dynamic - 1.0) * 0.85 * Math.Max(0.0, change));
        return partial == 1 ? 0.0 : level;
    }

    private static double Lerp(double a, double b, double t) => a + ((b - a) * t);

    // Jenseits der Tabelle: mit der Neigung der letzten acht Teiltöne weiter (dB je Oktave der Teiltonzahl).
    private static double Value(sbyte[] row, int partial)
    {
        if (partial <= TableLength)
        {
            return row[partial - 1];
        }

        double slope = (row[TableLength - 1] - row[TableLength - 9]) / Math.Log2(TableLength / (double)(TableLength - 8));
        slope = Math.Clamp(slope, -30.0, -6.0);
        return Math.Max(-120.0, row[TableLength - 1] + (slope * Math.Log2(partial / (double)TableLength)));
    }
}
