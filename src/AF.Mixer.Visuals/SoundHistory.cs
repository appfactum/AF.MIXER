namespace AF.Mixer.Visuals;

/// <summary>
/// Frequenzbänder der letzten Sekunden in einem festen Raster von 30 Werten je Sekunde (für Klanggebirge und
/// Schallplatte). Die Uhr läuft in der Vorschau durchgehend und im Video mit dem Song.
/// </summary>
public sealed class SoundHistory
{
    /// <summary>Abstand zweier Werte in Sekunden.</summary>
    public const double StepSeconds = 1.0 / 30.0;

    private const int Capacity = 256;

    private readonly float[][] _bands = new float[Capacity][];
    private readonly long[] _positions = new long[Capacity];
    private readonly float[] _silence = new float[SoundFrame.BandCount];
    private long _latest = long.MinValue / 2;

    /// <summary>Erzeugt einen leeren Verlauf.</summary>
    public SoundHistory()
    {
        for (int slot = 0; slot < Capacity; slot++)
        {
            _bands[slot] = new float[SoundFrame.BandCount];
            _positions[slot] = long.MinValue;
        }
    }

    /// <summary>Stand der Uhr in Sekunden.</summary>
    public double Clock { get; private set; }

    /// <summary>Hängt einen Klang an. Läuft die Uhr zurück, beginnt der Verlauf neu.</summary>
    public void Add(SoundFrame frame, double clock)
    {
        ArgumentNullException.ThrowIfNull(frame);
        long position = positionOf(clock);
        if (position < _latest || position - _latest > Capacity)
        {
            Array.Fill(_positions, long.MinValue);
            _latest = position - 1;
        }

        Clock = clock;

        // Nach einer Lücke (langsamer Rechner) füllt der neue Klang die fehlenden Stellen.
        for (long missing = _latest + 1; missing <= position; missing++)
        {
            int slot = slotOf(missing);
            frame.Bands.CopyTo(_bands[slot], 0);
            _positions[slot] = missing;
        }

        _latest = position;
    }

    /// <summary>Frequenzbänder zu einem Stand der Uhr; Stille außerhalb des Verlaufs.</summary>
    public ReadOnlySpan<float> At(double clock)
    {
        long position = positionOf(clock);
        int slot = slotOf(position);
        return _positions[slot] == position ? _bands[slot] : _silence;
    }

    // Beim Schreiben und Lesen dieselbe Rundung: 58/30 s ergibt sonst einmal Stelle 57 und einmal 58, und der jüngste
    // Klang fehlte in einzelnen Bildern.
    private static long positionOf(double clock) => (long)Math.Floor((clock / StepSeconds) + 1e-6);

    private static int slotOf(long position) => (int)(((position % Capacity) + Capacity) % Capacity);
}
