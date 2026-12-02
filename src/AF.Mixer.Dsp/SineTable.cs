namespace AF.Mixer.Dsp;

/// <summary>
/// Schnelle Sinus-Tabelle mit linearer Interpolation (Fehler unter −100 dB). Phase in Perioden (0 bis 1),
/// Werte außerhalb werden umgebrochen. Für Oszillatorbänke (FM, Orgel, Piano), bei denen <see cref="Math.Sin"/> zu teuer wäre.
/// </summary>
public static class SineTable
{
    private const int TableSize = 8_192;
    private static readonly float[] SineValues = CreateTable();

    /// <summary>sin(2π · <paramref name="phaseCycles"/>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Lookup(double phaseCycles)
    {
        // Ganzzahliges Abrunden statt Math.Floor (etwa fünfmal schneller); die Maske hält jeden Wert im Tabellenbereich.
        double tablePosition = phaseCycles * TableSize;
        long wholePosition = (long)tablePosition;
        if (tablePosition < wholePosition)
        {
            wholePosition--;
        }

        double fraction = tablePosition - wholePosition;
        int lowerIndex = (int)(wholePosition & (TableSize - 1));
        ref float values = ref MemoryMarshal.GetArrayDataReference(SineValues);
        float lowerValue = Unsafe.Add(ref values, lowerIndex);
        return lowerValue + ((Unsafe.Add(ref values, lowerIndex + 1) - lowerValue) * fraction);
    }

    private static float[] CreateTable()
    {
        float[] sineValues = new float[TableSize + 1];
        for (int tableIndex = 0; tableIndex <= TableSize; tableIndex++)
        {
            sineValues[tableIndex] = (float)Math.Sin(2.0 * Math.PI * tableIndex / TableSize);
        }

        return sineValues;
    }
}
