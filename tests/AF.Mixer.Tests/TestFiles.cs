namespace AF.Mixer.Tests;

/// <summary>
/// Räumt Dateien und Ordner der Tests auf. Unter Windows lässt sich eine Datei nicht löschen, solange sie noch offen
/// ist – etwa weil eine Hintergrundaufgabe (Speichern, Wellenform laden) noch darin liest oder schreibt. Deshalb wird
/// einige Sekunden lang wiederholt versucht. Bleibt etwas belegt (z. B. vom Virenscanner), räumt es Windows später weg:
/// Der Test selbst ist dann schon entschieden.
/// </summary>
internal static class TestFiles
{
    private const int MaximumAttempts = 50;

    private static readonly TimeSpan _retryDelay = TimeSpan.FromMilliseconds(100);

    /// <summary>Löscht eine Datei; fehlt sie, passiert nichts.</summary>
    public static void DeleteFile(string path) => retry(() => File.Delete(path));

    /// <summary>Löscht einen Ordner mit Inhalt; fehlt er, passiert nichts.</summary>
    public static void DeleteDirectory(string path) => retry(() =>
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    });

    // Versucht es erneut, solange die Datei belegt ist; danach bleibt sie im Temp-Ordner liegen.
    private static void retry(Action action)
    {
        for (int attempt = 1; attempt <= MaximumAttempts; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(_retryDelay);
            }
        }
    }
}
