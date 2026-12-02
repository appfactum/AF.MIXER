using System.Globalization;

namespace AF.Mixer.Model;

/// <summary>
/// Kleines Protokoll für die Fehlersuche (langsame Schritte, Plugin-Start, Plugin-Fenster). Liegt unter
/// %LOCALAPPDATA%\AF.MIXER\diagnose.txt, wird bei jedem Programmstart neu begonnen und bleibt unter 1 MB.
/// </summary>
public static class DiagnosticsLog
{
    private const long MaximumBytes = 1_000_000;
    private static readonly Lock Gate = new();
    private static bool _isStarted;

    /// <summary>Üblicher Ort: %LOCALAPPDATA%\AF.MIXER\diagnose.txt.</summary>
    public static string DefaultFilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "diagnose.txt");

    /// <summary>Pfad der Datei; leer = aus (Voreinstellung, das Programm schaltet es beim Start ein).</summary>
    public static string FilePath { get; set; } = string.Empty;

    /// <summary>Thread-Kennung des UI-Threads (für die Kennzeichnung „UI“).</summary>
    public static int UiThreadId { get; set; } = -1;

    /// <summary>Schreibt eine Zeile (beliebiger Thread; Fehler beim Schreiben werden ignoriert).</summary>
    public static void Write(string text)
    {
        if (FilePath.Length == 0)
        {
            return;
        }

        string thread = Environment.CurrentManagedThreadId == UiThreadId ? "UI" : "T" + Environment.CurrentManagedThreadId.ToString(CultureInfo.InvariantCulture);
        string line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " [" + thread + "] " + text + Environment.NewLine;
        lock (Gate)
        {
            try
            {
                if (!_isStarted)
                {
                    _isStarted = true;
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                    File.WriteAllText(FilePath, "AF.MIXER Diagnose " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + Environment.NewLine);
                }

                FileInfo file = new(FilePath);
                if (file.Exists && file.Length > MaximumBytes)
                {
                    return;
                }

                File.AppendAllText(FilePath, line);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>Schreibt, wenn ein Schritt länger als <paramref name="thresholdMilliseconds"/> dauerte.</summary>
    public static void WriteIfSlow(string step, long startTimestamp, double thresholdMilliseconds = 150)
    {
        double milliseconds = System.Diagnostics.Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        if (milliseconds >= thresholdMilliseconds)
        {
            Write("slow: " + step + " " + milliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms");
        }
    }
}

/// <summary>Meldet beim Verlassen, wenn der Bereich langsam war (using-Block).</summary>
/// <param name="step">Name des Schritts.</param>
/// <param name="startTimestamp">Beginn (Stopwatch-Zeitstempel).</param>
public sealed class SlowStepScope(string step, long startTimestamp) : IDisposable
{
    /// <inheritdoc />
    public void Dispose() => DiagnosticsLog.WriteIfSlow(step, startTimestamp);
}
