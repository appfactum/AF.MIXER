using System.Diagnostics;
using System.IO.Pipes;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.Plugins;

/// <summary>
/// Hält einen schon gestarteten, verbundenen Sandbox-Prozess bereit: Das nächste Plugin muss dann nicht auf den Start
/// des Prozesses und der .NET-Laufzeit warten (unter Windows oft eine Sekunde und mehr), sondern lädt sofort.
/// Nach jeder Entnahme wird im Hintergrund wieder einer vorbereitet.
/// </summary>
internal static class PluginHostWarmPool
{
    private const int ConnectTimeoutMilliseconds = 20_000;
    private static readonly Lock Gate = new();
    private static Task<(Process Process, NamedPipeServerStream Pipe)?>? _spare;

    /// <summary>Bereitet einen Prozess vor (falls noch keiner wartet).</summary>
    public static void Prewarm()
    {
        if (!PluginHostLocator.IsAvailable)
        {
            return;
        }

        lock (Gate)
        {
            _spare ??= Task.Run(StartHost);
        }
    }

    /// <summary>Nimmt den vorbereiteten Prozess (oder startet einen) und bereitet den nächsten vor.</summary>
    public static (Process Process, NamedPipeServerStream Pipe) Take()
    {
        Task<(Process Process, NamedPipeServerStream Pipe)?>? spare;
        lock (Gate)
        {
            spare = _spare;
            _spare = null;
        }

        (Process Process, NamedPipeServerStream Pipe)? taken = null;
        if (spare is not null)
        {
            try
            {
                taken = spare.Wait(ConnectTimeoutMilliseconds) ? spare.Result : null;
            }
            catch (AggregateException)
            {
            }
        }

        if (taken is { } ready && !HasExited(ready.Process) && ready.Pipe.IsConnected)
        {
            Prewarm();
            return ready;
        }

        Dispose(taken);
        (Process Process, NamedPipeServerStream Pipe) fresh = StartHost() ?? throw new TimeoutException("Plugin host did not connect.");
        Prewarm();
        return fresh;
    }

    /// <summary>Beendet den wartenden Prozess (Programmende).</summary>
    public static void Shutdown()
    {
        Task<(Process Process, NamedPipeServerStream Pipe)?>? spare;
        lock (Gate)
        {
            spare = _spare;
            _spare = null;
        }

        if (spare is { IsCompletedSuccessfully: true })
        {
            Dispose(spare.Result);
        }
    }

    private static (Process Process, NamedPipeServerStream Pipe)? StartHost()
    {
        string name = WakeSignal.NewName();
        NamedPipeServerStream pipe = new(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        Process? process = null;
        try
        {
            process = Process.Start(PluginHostLocator.CreateStartInfo("--serve", name)) ?? throw new InvalidOperationException("Plugin host did not start.");
            try
            {
                process.PriorityClass = ProcessPriorityClass.AboveNormal;
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or PlatformNotSupportedException)
            {
            }

            if (!pipe.WaitForConnectionAsync().Wait(ConnectTimeoutMilliseconds))
            {
                throw new TimeoutException("Plugin host did not connect.");
            }

            return (process, pipe);
        }
        catch (Exception exception) when (exception is IOException or TimeoutException or InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException or FileNotFoundException)
        {
            Dispose(process is null ? null : (process, pipe));
            pipe.Dispose();
            return null;
        }
    }

    private static bool HasExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static void Dispose((Process Process, NamedPipeServerStream Pipe)? host)
    {
        if (host is not { } value)
        {
            return;
        }

        try
        {
            if (!value.Process.HasExited)
            {
                value.Process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }

        value.Process.Dispose();
        value.Pipe.Dispose();
    }
}
