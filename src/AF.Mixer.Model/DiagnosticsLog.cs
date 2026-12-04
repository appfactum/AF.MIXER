using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace AF.Mixer.Model;

/// <summary>
/// Kleines Protokoll für die Fehlersuche (langsame Schritte, Plugin-Start, Plugin-Fenster). Liegt unter
/// %LOCALAPPDATA%\AF.MIXER\diagnose.txt, wird bei jedem Programmstart neu begonnen und bleibt unter 1 MB.
/// Das ausführliche Protokoll ist standardmäßig aus (Einstellungen → Erweitert); nur Fehler und Abstürze werden immer
/// festgehalten. Geschrieben wird nie im aufrufenden Thread, sondern gesammelt im Hintergrund.
/// </summary>
public static class DiagnosticsLog
{
    private const long MaximumBytes = 1_000_000;
    private static readonly Lock Gate = new();
    private static readonly ConcurrentQueue<string> PendingLines = new();
    private static int _isDrainScheduled;
    private static bool _isStarted;
    private static long _writtenBytes;
    private static volatile bool _isEnabled;

    /// <summary>Üblicher Ort: %LOCALAPPDATA%\AF.MIXER\diagnose.txt.</summary>
    public static string DefaultFilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "diagnose.txt");

    /// <summary>Pfad der Datei; leer = gar nichts schreiben (auch keine Fehler).</summary>
    public static string FilePath
    {
        get;
        set
        {
            lock (Gate)
            {
                field = value ?? string.Empty;
                _isStarted = false;
                _writtenBytes = 0;
            }
        }
    } = string.Empty;

    /// <summary>
    /// Ausführliches Protokoll ein (langsame Schritte, Plugins, Dialoge …). Aus (Voreinstellung): Aufrufe von
    /// <see cref="Write"/> und <see cref="WriteIfSlow"/> kosten praktisch nichts.
    /// </summary>
    public static bool IsEnabled
    {
        get => _isEnabled && FilePath.Length > 0;
        set => _isEnabled = value;
    }

    /// <summary>Thread-Kennung des UI-Threads (für die Kennzeichnung „UI“).</summary>
    public static int UiThreadId { get; set; } = -1;

    /// <summary>Schreibt eine Zeile, wenn das Protokoll eingeschaltet ist (beliebiger Thread, kehrt sofort zurück).</summary>
    public static void Write(string text)
    {
        if (!IsEnabled)
        {
            return;
        }

        PendingLines.Enqueue(formatLine(text));
        if (Interlocked.Exchange(ref _isDrainScheduled, 1) == 0)
        {
            ThreadPool.UnsafeQueueUserWorkItem(static _ => drainScheduled(), null);
        }
    }

    /// <summary>
    /// Schreibt einen Fehler – auch bei ausgeschaltetem Protokoll – und wartet, bis er in der Datei steht (das Programm
    /// könnte gleich enden). Nur für seltene Fälle: Abstürze und unbehandelte Fehler.
    /// </summary>
    public static void WriteError(string text)
    {
        if (FilePath.Length == 0)
        {
            return;
        }

        PendingLines.Enqueue(formatLine(text));
        Flush();
    }

    /// <summary>Schreibt, wenn ein Schritt länger als <paramref name="thresholdMilliseconds"/> dauerte (nur bei eingeschaltetem Protokoll).</summary>
    public static void WriteIfSlow(string step, long startTimestamp, double thresholdMilliseconds = 150)
    {
        if (!IsEnabled)
        {
            return;
        }

        double milliseconds = System.Diagnostics.Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        if (milliseconds >= thresholdMilliseconds)
        {
            Write("slow: " + step + " " + milliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms");
        }
    }

    /// <summary>Schreibt alle wartenden Zeilen sofort in die Datei (Fehler beim Schreiben werden ignoriert).</summary>
    public static void Flush()
    {
        lock (Gate)
        {
            if (PendingLines.IsEmpty)
            {
                return;
            }

            StringBuilder batch = new();
            while (PendingLines.TryDequeue(out string? line))
            {
                batch.Append(line);
            }

            appendToFile(batch.ToString());
        }
    }

    private static void drainScheduled()
    {
        // Erst die Marke lösen, dann leeren: Was danach eingereiht wird, plant einen neuen Durchgang.
        Volatile.Write(ref _isDrainScheduled, 0);
        Flush();
    }

    private static string formatLine(string text)
    {
        string thread = Environment.CurrentManagedThreadId == UiThreadId ? "UI" : "T" + Environment.CurrentManagedThreadId.ToString(CultureInfo.InvariantCulture);
        return DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " [" + thread + "] " + text + Environment.NewLine;
    }

    // Muss unter Gate laufen.
    private static void appendToFile(string text)
    {
        string filePath = FilePath;
        if (filePath.Length == 0 || _writtenBytes > MaximumBytes)
        {
            return;
        }

        try
        {
            if (!_isStarted)
            {
                _isStarted = true;
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                string header = "AF.MIXER Diagnose " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + Environment.NewLine;
                File.WriteAllText(filePath, header);
                _writtenBytes = header.Length;
            }

            File.AppendAllText(filePath, text);
            _writtenBytes += Encoding.UTF8.GetByteCount(text);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>
/// Meldet beim Verlassen, wenn der Bereich langsam war (using-Block). Als Struktur ohne Speicheranforderung; bei
/// ausgeschaltetem Protokoll tut sie nichts.
/// </summary>
/// <param name="step">Name des Schritts (null = nichts melden).</param>
/// <param name="startTimestamp">Beginn (Stopwatch-Zeitstempel).</param>
public readonly struct SlowStepScope(string? step, long startTimestamp) : IDisposable
{
    /// <inheritdoc />
    public void Dispose()
    {
        if (step is not null)
        {
            DiagnosticsLog.WriteIfSlow(step, startTimestamp);
        }
    }
}
