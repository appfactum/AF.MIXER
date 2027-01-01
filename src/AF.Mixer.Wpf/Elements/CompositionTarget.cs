using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace System.Windows.Media;

/// <summary>Zeitpunkt des Bildes, das gerade entsteht.</summary>
public sealed class RenderingEventArgs(TimeSpan renderingTime) : EventArgs
{
    /// <summary>Zeit seit dem Start der Anzeige.</summary>
    public TimeSpan RenderingTime { get; } = renderingTime;
}

/// <summary>Meldet jedes Bild vor dem Zeichnen, im Takt des Bildschirms.</summary>
public static class CompositionTarget
{
    private static readonly TimeSpan s_watchInterval = TimeSpan.FromMilliseconds(250);
    private static EventHandler? s_handlers;
    private static DispatcherTimer? s_watchdog;
    private static bool s_isFrameRequested;
    private static long s_lastFrameTicks;

    /// <summary>Vor jedem Bild.</summary>
    public static event EventHandler? Rendering
    {
        add
        {
            s_handlers += value;
            requestFrame();
            s_watchdog ??= createWatchdog();
            s_watchdog.Start();
        }

        remove
        {
            s_handlers -= value;
            if (s_handlers is null)
            {
                s_watchdog?.Stop();
            }
        }
    }

    // Schließt das Fenster, das den Takt gibt, käme nie wieder ein Bild: Dann übernimmt ein anderes.
    private static DispatcherTimer createWatchdog()
    {
        DispatcherTimer watchdog = new(DispatcherPriority.Background) { Interval = s_watchInterval };
        watchdog.Tick += (_, _) =>
        {
            if (Stopwatch.GetElapsedTime(s_lastFrameTicks) > s_watchInterval)
            {
                s_isFrameRequested = false;
                requestFrame();
            }
        };
        return watchdog;
    }

    private static void requestFrame()
    {
        if (s_isFrameRequested || s_handlers is null || clockWindow() is not { } window)
        {
            return;
        }

        s_isFrameRequested = true;
        window.RequestAnimationFrame(onFrame);
    }

    private static Window? clockWindow()
    {
        Window? fallback = null;
        foreach (Window window in WindowExtensions.OpenWindows)
        {
            if (window.IsVisible && window.WindowState != WindowState.Minimized)
            {
                return window;
            }

            fallback ??= window;
        }

        return fallback;
    }

    private static void onFrame(TimeSpan frameTime)
    {
        s_isFrameRequested = false;
        s_lastFrameTicks = Stopwatch.GetTimestamp();
        requestFrame();
        s_handlers?.Invoke(null, new RenderingEventArgs(frameTime));
    }
}
