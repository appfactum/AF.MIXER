namespace AF.Mixer.PluginHost.Editor;

/// <summary>
/// Ereignisschleife des Hauptthreads unter Linux. Dort hat jedes Plugin seine eigene Verbindung zum Fenstersystem und
/// bittet den Host, sie mit zu überwachen: Dateien, aus denen etwas zu lesen ist, und Zeitgeber. Alles läuft im
/// Hauptthread des Plugin-Prozesses.
/// </summary>
internal static unsafe partial class HostEventLoop
{
    private const short PollIn = 1;
    private const short PollOut = 4;
    private const short PollErrorOrHangUp = 8 | 16;
    private const int MaximumFiles = 64;

    private static readonly List<WatchedFile> s_files = [];
    private static readonly List<HostTimer> s_timers = [];
    private static uint s_lastTimerIdentifier;

    /// <summary>Überwacht eine Datei.</summary>
    /// <param name="owner">Besitzer, zum Abmelden.</param>
    /// <param name="file">Dateinummer.</param>
    /// <param name="isReading">Auf Lesbares warten.</param>
    /// <param name="isWriting">Auf freien Platz zum Schreiben warten.</param>
    /// <param name="onReady">Erhält: lesbar, beschreibbar, Fehler.</param>
    public static void AddFile(object owner, int file, bool isReading, bool isWriting, Action<bool, bool, bool> onReady)
        => s_files.Add(new WatchedFile(owner, file, (short)((isReading ? PollIn : 0) | (isWriting ? PollOut : 0)), onReady));

    /// <summary>Beendet die Überwachung: einer Datei oder aller Dateien eines Besitzers.</summary>
    public static bool RemoveFile(object owner, int? file = null)
        => s_files.RemoveAll(watched => watched.Owner.Equals(owner) && (file is null || watched.File == file)) > 0;

    /// <summary>Startet einen wiederkehrenden Zeitgeber.</summary>
    /// <returns>Kennung zum Abmelden.</returns>
    public static uint AddTimer(object owner, int periodMilliseconds, Action<uint> onTick)
    {
        uint identifier = ++s_lastTimerIdentifier;
        int period = Math.Max(1, periodMilliseconds);
        s_timers.Add(new HostTimer(owner, identifier, period, onTick) { DueTicks = Environment.TickCount64 + period });
        return identifier;
    }

    /// <summary>Beendet einen Zeitgeber oder alle eines Besitzers.</summary>
    public static bool RemoveTimer(object owner, uint? identifier = null)
        => s_timers.RemoveAll(timer => timer.Owner.Equals(owner) && (identifier is null || timer.Identifier == identifier)) > 0;

    /// <summary>Wartet höchstens <paramref name="timeoutMilliseconds"/> und ruft alles auf, was ansteht.</summary>
    public static void Pump(int timeoutMilliseconds)
    {
        int timeout = timeoutMilliseconds;
        long now = Environment.TickCount64;
        foreach (HostTimer timer in s_timers)
        {
            timeout = (int)Math.Clamp(timer.DueTicks - now, 0, timeout);
        }

        int fileCount = Math.Min(s_files.Count, MaximumFiles);
        PollDescriptor* descriptors = stackalloc PollDescriptor[MaximumFiles];
        WatchedFile[] watchedFiles = [.. s_files];
        for (int fileIndex = 0; fileIndex < fileCount; fileIndex++)
        {
            descriptors[fileIndex] = new PollDescriptor { File = watchedFiles[fileIndex].File, Events = watchedFiles[fileIndex].Events };
        }

        if (poll(descriptors, (nuint)fileCount, timeout) > 0)
        {
            for (int fileIndex = 0; fileIndex < fileCount; fileIndex++)
            {
                short ready = descriptors[fileIndex].ReturnedEvents;

                // Ein Aufruf kann andere abgemeldet haben: nur rufen, was noch angemeldet ist.
                if (ready != 0 && s_files.Contains(watchedFiles[fileIndex]))
                {
                    watchedFiles[fileIndex].OnReady((ready & PollIn) != 0, (ready & PollOut) != 0, (ready & PollErrorOrHangUp) != 0);
                }
            }
        }

        now = Environment.TickCount64;
        foreach (HostTimer timer in (HostTimer[])[.. s_timers])
        {
            if (timer.DueTicks <= now && s_timers.Contains(timer))
            {
                timer.DueTicks = now + timer.PeriodMilliseconds;
                timer.OnTick(timer.Identifier);
            }
        }
    }

    private sealed record WatchedFile(object Owner, int File, short Events, Action<bool, bool, bool> OnReady);

    private sealed class HostTimer(object owner, uint identifier, int periodMilliseconds, Action<uint> onTick)
    {
        public object Owner { get; } = owner;

        public uint Identifier { get; } = identifier;

        public int PeriodMilliseconds { get; } = periodMilliseconds;

        public Action<uint> OnTick { get; } = onTick;

        public long DueTicks { get; set; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PollDescriptor
    {
        public int File;
        public short Events;
        public short ReturnedEvents;
    }

    [LibraryImport("libc")]
    private static partial int poll(PollDescriptor* descriptors, nuint count, int timeoutMilliseconds);
}
