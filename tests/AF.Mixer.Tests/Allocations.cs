namespace AF.Mixer.Tests;

/// <summary>
/// Misst, wie viel Speicher ein Codeabschnitt auf dem aktuellen Thread anfordert. Kurz nach dem Start übersetzt die
/// Laufzeit Code im Hintergrund nach (gestufte Übersetzung); bis das fertig ist, legt eigentlich speicherfreier Code
/// vorübergehend kleine Objekte an. Deshalb wird mehrmals gemessen, mit einer Pause dazwischen, und die kleinste Menge
/// zählt. Eine echte Anforderung bei jedem Aufruf fiele in jeder Messung auf.
/// </summary>
internal static class Allocations
{
    private const int MaximumAttempts = 5;

    private static readonly TimeSpan _pause = TimeSpan.FromMilliseconds(500);

    /// <summary>Führt den Abschnitt bis zu fünfmal aus und liefert die kleinste gemessene Menge in Bytes.</summary>
    public static long FewestBytes(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        long fewest = long.MaxValue;
        for (int attempt = 0; attempt < MaximumAttempts && fewest > 0; attempt++)
        {
            if (attempt > 0)
            {
                Thread.Sleep(_pause);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            action();
            fewest = Math.Min(fewest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return fewest;
    }
}
