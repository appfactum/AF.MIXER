namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Misst die Rechenlast des Audio-Threads: Anteil der Rechenzeit an der verfügbaren Pufferzeit (geglättet und
/// Spitze), Überlastungen (Rechenzeit länger als der Puffer = hörbarer Aussetzer) und die Last je Audio-Thread.
/// Schreibt nur der Audio-Thread; gelesen wird von der Oberfläche.
/// </summary>
public sealed class PerformanceMonitor
{
    private const double SmoothingFactor = 0.1;
    private const double MaximumGapSeconds = 0.5;

    private double _averageLoad;
    private double _peakLoad;
    private int _overloadCount;
    private double _highestLoad;
    private double _peakLatenessSeconds;
    private double _highestLatenessSeconds;
    private int _lateCallbackCount;
    private long _previousCallbackTimestamp;
    private double _previousBlockSeconds;

    /// <summary>Geglättete Last 0 … 1 (1 = die gesamte Pufferzeit wird gerechnet).</summary>
    public double AverageLoad => Volatile.Read(ref _averageLoad);

    /// <summary>Höchste Last seit dem letzten Abruf von <see cref="TakePeakLoad"/>.</summary>
    public double PeakLoad => Volatile.Read(ref _peakLoad);

    /// <summary>Anzahl der Überlastungen (Aussetzer) seit dem Start oder <see cref="ResetOverloads"/>.</summary>
    public int OverloadCount => Volatile.Read(ref _overloadCount);

    /// <summary>Liefert die Spitzenlast und beginnt eine neue Messung.</summary>
    public double TakePeakLoad() => Interlocked.Exchange(ref _peakLoad, 0.0);

    /// <summary>Setzt den Aussetzer-Zähler zurück.</summary>
    public void ResetOverloads() => Interlocked.Exchange(ref _overloadCount, 0);

    /// <summary>Höchste Last eines einzelnen Aufrufs seit dem letzten <see cref="ResetStatistics"/>.</summary>
    public double HighestLoad => Volatile.Read(ref _highestLoad);

    /// <summary>
    /// Anzahl der Aufrufe, die deutlich zu spät kamen (mehr als einen halben Puffer nach ihrem Termin): Der Rechner hat
    /// den Audio-Thread aufgehalten (anderes Programm, Energiesparen, Speicherbereinigung) – unabhängig von der Rechenlast.
    /// </summary>
    public int LateCallbackCount => Volatile.Read(ref _lateCallbackCount);

    /// <summary>Größte Verspätung eines Aufrufs in Sekunden seit dem letzten <see cref="ResetStatistics"/>.</summary>
    public double HighestLatenessSeconds => Volatile.Read(ref _highestLatenessSeconds);

    /// <summary>Liefert die größte Verspätung seit dem letzten Abruf (Sekunden) und setzt sie zurück.</summary>
    public double TakePeakLatenessSeconds() => Interlocked.Exchange(ref _peakLatenessSeconds, 0.0);

    /// <summary>Setzt alle Zähler und Höchstwerte zurück (Aussetzer, verspätete Aufrufe, Spitzen).</summary>
    public void ResetStatistics()
    {
        Interlocked.Exchange(ref _overloadCount, 0);
        Interlocked.Exchange(ref _lateCallbackCount, 0);
        Interlocked.Exchange(ref _highestLoad, 0.0);
        Interlocked.Exchange(ref _highestLatenessSeconds, 0.0);
        Interlocked.Exchange(ref _peakLatenessSeconds, 0.0);
    }

    /// <summary>
    /// Meldet den Beginn eines Aufrufs der Audio-Schnittstelle (im Audio-Thread). Aus dem Abstand zum vorigen Aufruf
    /// ergibt sich, wie pünktlich der Treiber den Audio-Thread weckt: Der Abstand sollte der Länge des vorigen Blocks
    /// entsprechen; was darüber liegt, ist Verspätung.
    /// </summary>
    /// <param name="timestamp">Zeitpunkt (<see cref="System.Diagnostics.Stopwatch.GetTimestamp"/>).</param>
    /// <param name="blockSeconds">Länge des Blocks, der jetzt berechnet wird.</param>
    public void ReportCallbackStart(long timestamp, double blockSeconds)
    {
        long previousTimestamp = _previousCallbackTimestamp;
        double previousBlockSeconds = _previousBlockSeconds;
        _previousCallbackTimestamp = timestamp;
        _previousBlockSeconds = blockSeconds;
        if (previousTimestamp == 0 || previousBlockSeconds <= 0)
        {
            return;
        }

        double gapSeconds = (timestamp - previousTimestamp) / (double)System.Diagnostics.Stopwatch.Frequency;
        if (gapSeconds > MaximumGapSeconds)
        {
            // Ausgabe war angehalten (Gerätewechsel, Neustart): kein Messwert.
            return;
        }

        double latenessSeconds = gapSeconds - previousBlockSeconds;
        if (latenessSeconds > Volatile.Read(ref _peakLatenessSeconds))
        {
            Volatile.Write(ref _peakLatenessSeconds, latenessSeconds);
        }

        if (latenessSeconds > Volatile.Read(ref _highestLatenessSeconds))
        {
            Volatile.Write(ref _highestLatenessSeconds, latenessSeconds);
        }

        if (latenessSeconds > previousBlockSeconds * 0.5)
        {
            Interlocked.Increment(ref _lateCallbackCount);
        }
    }

    /// <summary>Meldet einen gerechneten Puffer (Audio-Thread).</summary>
    /// <param name="elapsedSeconds">Rechenzeit des Puffers.</param>
    /// <param name="availableSeconds">Spieldauer des Puffers.</param>
    public void Report(double elapsedSeconds, double availableSeconds)
    {
        if (availableSeconds <= 0)
        {
            return;
        }

        double load = elapsedSeconds / availableSeconds;
        double average = Volatile.Read(ref _averageLoad);
        Volatile.Write(ref _averageLoad, average + ((load - average) * SmoothingFactor));
        if (load > Volatile.Read(ref _peakLoad))
        {
            Volatile.Write(ref _peakLoad, load);
        }

        if (load > Volatile.Read(ref _highestLoad))
        {
            Volatile.Write(ref _highestLoad, load);
        }

        if (load >= 1.0)
        {
            Interlocked.Increment(ref _overloadCount);
        }
    }
}
