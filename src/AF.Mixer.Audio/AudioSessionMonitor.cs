using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace AF.Mixer.Audio;

/// <summary>
/// Liest die Tonsitzungen aller Wiedergabegeräte (Pegel, Lautstärke, stumm) zehnmal je Sekunde – nur solange jemand
/// sie braucht: die Programmliste im Aufnahme-Fenster oder ein laufender Programm-Strom. Jede Sitzung zählt zu ihrem
/// Programm (ein Browser spielt Ton in einem Unterprozess desselben Programms).
/// </summary>
internal sealed class AudioSessionMonitor : IDisposable
{
    private const int TickMilliseconds = 100;
    private const int RefreshEveryTicks = 10;
    private const long IdleAfterMilliseconds = 3_000;

    private static readonly HashSet<string> ShellPrograms = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.exe", "svchost.exe", "services.exe", "wininit.exe", "winlogon.exe", "sihost.exe", "runtimebroker.exe",
        "applicationframehost.exe", "cmd.exe", "powershell.exe", "pwsh.exe", "windowsterminal.exe", "openconsole.exe", "conhost.exe",
    };

    private readonly Thread _thread;
    private readonly AutoResetEvent _wake = new(false);
    private readonly Lock _listenerLock = new();
    private readonly List<Action<IReadOnlyDictionary<int, ProcessAudio>>> _listeners = [];
    private readonly List<(MMDevice Device, AudioSessionManager Manager)> _managers = [];
    private readonly List<(AudioSessionControl Control, int Root)> _sessions = [];
    private IReadOnlyDictionary<int, ProcessAudio> _snapshot = new Dictionary<int, ProcessAudio>();
    private long _lastRequest;
    private volatile bool _isDisposed;

    /// <summary>Startet den (zunächst ruhenden) Beobachter.</summary>
    public AudioSessionMonitor()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "AF.MIXER audio sessions" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    /// <summary>Ton eines Programms (alle Sitzungen seines Prozessbaums).</summary>
    /// <param name="Peak">Höchster Pegel der Sitzungen (0 … 1).</param>
    /// <param name="Volume">Lautstärke im Windows-Mixer (die höchste der aktiven Sitzungen, 0 … 1).</param>
    /// <param name="IsMuted">Alle Sitzungen stumm geschaltet.</param>
    /// <param name="HasActiveSession">Mindestens eine Sitzung spielt gerade.</param>
    internal readonly record struct ProcessAudio(float Peak, float Volume, bool IsMuted, bool HasActiveSession);

    /// <summary>Letzter Stand je Programm (Prozess-ID der Wurzel); weckt den Beobachter für die nächsten Sekunden.</summary>
    public IReadOnlyDictionary<int, ProcessAudio> Current
    {
        get
        {
            Touch();
            return Volatile.Read(ref _snapshot);
        }
    }

    /// <summary>Hält den Beobachter für die nächsten Sekunden wach.</summary>
    public void Touch()
    {
        Volatile.Write(ref _lastRequest, Environment.TickCount64);
        _wake.Set();
    }

    /// <summary>Meldet einen Empfänger an, der jeden neuen Stand bekommt (im Thread des Beobachters).</summary>
    public void AddListener(Action<IReadOnlyDictionary<int, ProcessAudio>> listener)
    {
        lock (_listenerLock)
        {
            _listeners.Add(listener);
        }

        _wake.Set();
    }

    /// <summary>Meldet einen Empfänger ab.</summary>
    public void RemoveListener(Action<IReadOnlyDictionary<int, ProcessAudio>> listener)
    {
        lock (_listenerLock)
        {
            _listeners.Remove(listener);
        }
    }

    /// <summary>
    /// Wurzel eines Prozesses: hinauf, solange der Elternprozess dasselbe Programm ist (Unterprozesse eines Browsers)
    /// oder ein Hilfsprozess ohne Fenster zu einem Programm mit Fenster gehört; nie bis zum Desktop oder einer Konsole.
    /// </summary>
    public static int RootOf(int processId, IReadOnlyDictionary<int, ApplicationInterop.ProcessEntry> processes, IReadOnlySet<int> windowed)
    {
        int current = processId;
        for (int depth = 0; depth < 16; depth++)
        {
            if (!processes.TryGetValue(current, out ApplicationInterop.ProcessEntry? entry) || entry.ParentProcessId == current
                || !processes.TryGetValue(entry.ParentProcessId, out ApplicationInterop.ProcessEntry? parent))
            {
                break;
            }

            bool isSameProgram = string.Equals(parent.ExecutableName, entry.ExecutableName, StringComparison.OrdinalIgnoreCase);
            bool isHelperOfWindowedProgram = !windowed.Contains(current) && windowed.Contains(parent.ProcessId) && !ShellPrograms.Contains(parent.ExecutableName);
            if (!isSameProgram && !isHelperOfWindowedProgram)
            {
                break;
            }

            current = parent.ProcessId;
        }

        return current;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _isDisposed = true;
        _wake.Set();
        if (_thread.Join(2_000))
        {
            _wake.Dispose();
        }
    }

    private bool IsWanted()
    {
        lock (_listenerLock)
        {
            if (_listeners.Count > 0)
            {
                return true;
            }
        }

        return Environment.TickCount64 - Volatile.Read(ref _lastRequest) < IdleAfterMilliseconds;
    }

    private void Run()
    {
        int tick = 0;
        while (!_isDisposed)
        {
            if (!IsWanted())
            {
                ReleaseSessions();
                Volatile.Write(ref _snapshot, new Dictionary<int, ProcessAudio>());
                tick = 0;
                _wake.WaitOne(1_000);
                continue;
            }

            try
            {
                if (tick % RefreshEveryTicks == 0)
                {
                    RefreshSessions();
                }

                Publish(ReadSessions());
                tick++;
            }
            catch (Exception exception) when (exception is COMException or InvalidOperationException or NotSupportedException or ObjectDisposedException)
            {
                // Gerät weg oder Sitzung beendet: beim nächsten Takt neu einlesen.
                ReleaseSessions();
                tick = 0;
            }

            Thread.Sleep(TickMilliseconds);
        }

        ReleaseSessions();
    }

    private void RefreshSessions()
    {
        ReleaseSessions();
        Dictionary<int, ApplicationInterop.ProcessEntry> processes = ApplicationInterop.Processes();
        HashSet<int> windowed = [.. ApplicationInterop.VisibleWindows().Select(window => window.ProcessId)];
        using MMDeviceEnumerator enumerator = new();
        using MMDeviceCollection endpoints = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
        foreach (MMDevice device in endpoints)
        {
            AudioSessionManager manager;
            try
            {
                manager = device.AudioSessionManager;
            }
            catch (Exception exception) when (exception is COMException or InvalidOperationException)
            {
                device.Dispose();
                continue;
            }

            _managers.Add((device, manager));
            SessionCollection sessions = manager.Sessions;
            for (int index = 0; index < sessions.Count; index++)
            {
                AudioSessionControl control = sessions[index];
                int processId = (int)control.GetProcessID;
                if (processId == 0 || control.IsSystemSoundsSession)
                {
                    control.Dispose();
                    continue;
                }

                _sessions.Add((control, RootOf(processId, processes, windowed)));
            }
        }
    }

    private Dictionary<int, ProcessAudio> ReadSessions()
    {
        Dictionary<int, (float Peak, float Volume, bool AllMuted, bool HasActive, float AnyVolume)> totals = [];
        foreach ((AudioSessionControl control, int root) in _sessions)
        {
            bool isActive = control.State == AudioSessionState.AudioSessionStateActive;
            float peak = control.AudioMeterInformation.MasterPeakValue;
            float volume = control.SimpleAudioVolume.Volume;
            bool isMuted = control.SimpleAudioVolume.Mute;
            (float Peak, float Volume, bool AllMuted, bool HasActive, float AnyVolume) total = totals.TryGetValue(root, out var found)
                ? found
                : (0f, 0f, true, false, 0f);
            totals[root] = (Math.Max(total.Peak, peak), isActive ? Math.Max(total.Volume, volume) : total.Volume, total.AllMuted && isMuted,
                total.HasActive || isActive, Math.Max(total.AnyVolume, volume));
        }

        Dictionary<int, ProcessAudio> result = new(totals.Count);
        foreach ((int root, (float peak, float volume, bool allMuted, bool hasActive, float anyVolume)) in totals)
        {
            result[root] = new ProcessAudio(peak, hasActive ? volume : anyVolume, allMuted, hasActive);
        }

        return result;
    }

    private void Publish(Dictionary<int, ProcessAudio> snapshot)
    {
        Volatile.Write(ref _snapshot, snapshot);
        Action<IReadOnlyDictionary<int, ProcessAudio>>[] listeners;
        lock (_listenerLock)
        {
            listeners = [.. _listeners];
        }

        foreach (Action<IReadOnlyDictionary<int, ProcessAudio>> listener in listeners)
        {
            listener(snapshot);
        }
    }

    private void ReleaseSessions()
    {
        foreach ((AudioSessionControl control, int _) in _sessions)
        {
            control.Dispose();
        }

        _sessions.Clear();
        foreach ((MMDevice device, AudioSessionManager _) in _managers)
        {
            device.Dispose();
        }

        _managers.Clear();
    }
}
