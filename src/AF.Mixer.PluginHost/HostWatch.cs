using System.Globalization;

namespace AF.Mixer.PluginHost;

/// <summary>
/// Wächter über den Plugin-Prozess. Der Hauptthread merkt vor jedem Schritt an, was er gleich tut; bleibt er stehen,
/// schreibt der Wächter, wo – damit sich ein hängendes Plugin von einem Fehler im Host unterscheiden lässt.
/// Geschrieben wird in eine eigene Datei neben dem Protokoll von AF.MIXER (diagnose-host.txt), unabhängig von der
/// Leitung zu AF.MIXER: Hängt gerade das Senden, käme eine Meldung über die Leitung nie an.
/// </summary>
internal static class HostWatch
{
    private const int FileStallMilliseconds = 2_000;
    private const int PipeStallMilliseconds = 4_000;
    private const int RepeatMilliseconds = 5_000;
    private const long MaximumFileBytes = 512 * 1024;

    private static readonly Lock s_fileLock = new();
    private static string s_step = "start";
    private static long s_stepTicks = Environment.TickCount64;
    private static long s_audioInsideSinceTicks;
    private static bool s_isReported;
    private static int s_notesThisSecond;
    private static long s_noteSecond;

    /// <summary>Datei des Host-Protokolls.</summary>
    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AF.MIXER", "diagnose-host.txt");

    /// <summary>Hauptthread: vor einem Schritt.</summary>
    public static void Step(string step)
    {
        Volatile.Write(ref s_step, step);
        Volatile.Write(ref s_stepTicks, Environment.TickCount64);
        s_isReported = false;
    }

    /// <summary>Audio-Thread: betritt (true) oder verlässt (false) das Rechnen des Plugins.</summary>
    public static void AudioInside(bool isInside) => Volatile.Write(ref s_audioInsideSinceTicks, isInside ? Environment.TickCount64 : 0);

    /// <summary>Eine Zeile ins Host-Protokoll (Ereignisse des Plugins; höchstens 40 je Sekunde).</summary>
    public static void Note(string text)
    {
        long second = Environment.TickCount64 / 1_000;
        if (Volatile.Read(ref s_noteSecond) != second)
        {
            Volatile.Write(ref s_noteSecond, second);
            Volatile.Write(ref s_notesThisSecond, 0);
        }

        if (Interlocked.Increment(ref s_notesThisSecond) > 40)
        {
            return;
        }

        try
        {
            lock (s_fileLock)
            {
                File.AppendAllText(FilePath, DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " [" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + "] " + text + Environment.NewLine);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
        }
    }

    /// <summary>
    /// Startet den Wächter; <paramref name="report"/> schickt eine Zeile ins Protokoll von AF.MIXER,
    /// <paramref name="state"/> beschreibt den Zustand des Sendens.
    /// </summary>
    public static void Start(Action<string> report, Func<bool> isRunning, Func<(int Waiting, long WritingMilliseconds)> state)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaximumFileBytes)
            {
                File.Delete(FilePath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
        }

        Thread watcher = new(() =>
        {
            long lastFileReport = 0;
            bool wasStalled = false;
            while (isRunning())
            {
                Thread.Sleep(1_000);
                long now = Environment.TickCount64;
                long stalled = now - Volatile.Read(ref s_stepTicks);
                (int waiting, long writing) = state();
                bool isStalled = stalled >= FileStallMilliseconds || writing >= FileStallMilliseconds;
                if (isStalled && now - lastFileReport >= RepeatMilliseconds)
                {
                    lastFileReport = now;
                    Note(Describe(stalled, waiting, writing));
                }
                else if (!isStalled && wasStalled)
                {
                    lastFileReport = 0;
                    Note("moving again");
                }

                wasStalled = isStalled;
                if (stalled >= PipeStallMilliseconds && !s_isReported)
                {
                    s_isReported = true;
                    report(Describe(stalled, waiting, writing));
                }
            }
        })
        { IsBackground = true, Name = "AF.MIXER host watch" };
        watcher.Start();
    }

    private static string Describe(long stalled, int waiting, long writing)
    {
        long audioSince = Volatile.Read(ref s_audioInsideSinceTicks);
        string audio = audioSince == 0 ? "no" : "yes, for " + (Environment.TickCount64 - audioSince).ToString(CultureInfo.InvariantCulture) + " ms";
        return "host main thread has not moved for " + stalled.ToString(CultureInfo.InvariantCulture) + " ms; last step: " + Volatile.Read(ref s_step)
            + "; audio thread inside the plug-in: " + audio
            + "; messages waiting to be sent: " + waiting.ToString(CultureInfo.InvariantCulture)
            + "; sender writing for " + writing.ToString(CultureInfo.InvariantCulture) + " ms";
    }
}
