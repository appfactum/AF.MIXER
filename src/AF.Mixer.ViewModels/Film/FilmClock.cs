using System.Diagnostics;

namespace AF.Mixer.ViewModels.Film;

/// <summary>Uhr der Anzeigen: im Film die Filmzeit, sonst die Systemzeit.</summary>
public static class FilmClock
{
    /// <summary>True, solange gefilmt wird.</summary>
    public static bool IsFilming { get; set; }

    /// <summary>Filmzeit in Millisekunden.</summary>
    public static double FilmMilliseconds { get; set; }

    /// <summary>Millisekunden wie Environment.TickCount64.</summary>
    public static long Now => IsFilming ? 1_000_000 + (long)FilmMilliseconds : Environment.TickCount64;
}

/// <summary>Stoppuhr, die im Film der Filmzeit folgt.</summary>
public sealed class FilmStopwatch
{
    private double _start;
    private double _elapsed;

    /// <summary>Läuft die Uhr?</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Verstrichene Zeit.</summary>
    public TimeSpan Elapsed => TimeSpan.FromMilliseconds(_elapsed + (IsRunning ? now() - _start : 0.0));

    /// <summary>Verstrichene Millisekunden.</summary>
    public long ElapsedMilliseconds => (long)Elapsed.TotalMilliseconds;

    /// <summary>Neue laufende Uhr.</summary>
    public static FilmStopwatch StartNew()
    {
        FilmStopwatch watch = new();
        watch.Start();
        return watch;
    }

    /// <summary>Startet.</summary>
    public void Start()
    {
        if (!IsRunning)
        {
            _start = now();
            IsRunning = true;
        }
    }

    /// <summary>Hält an.</summary>
    public void Stop()
    {
        if (IsRunning)
        {
            _elapsed += now() - _start;
            IsRunning = false;
        }
    }

    /// <summary>Setzt zurück.</summary>
    public void Reset()
    {
        _elapsed = 0.0;
        IsRunning = false;
    }

    /// <summary>Beginnt neu.</summary>
    public void Restart()
    {
        Reset();
        Start();
    }

    private static double now() => FilmClock.IsFilming ? 1_000_000.0 + FilmClock.FilmMilliseconds : Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
}
