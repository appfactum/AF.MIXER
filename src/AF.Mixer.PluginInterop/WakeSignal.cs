namespace AF.Mixer.PluginInterop;

/// <summary>
/// Weckt den Audio-Thread des Plugin-Prozesses, sobald eine Anfrage bereitliegt. Unter Windows ein benanntes
/// Ereignis, unter Linux und macOS eine benannte Leitung (kein Dauer-Abfragen, keine Rechenzeit im Leerlauf); lässt das
/// System beides nicht zu, kurzes Abfragen.
/// </summary>
public sealed class WakeSignal : IDisposable
{
    private readonly EventWaitHandle? _handle;
    private readonly WakePipe? _pipe;

    private WakeSignal(EventWaitHandle? handle, WakePipe? pipe)
    {
        _handle = handle;
        _pipe = pipe;
    }

    /// <summary>Neuer Name für Signal, Leitung oder gemeinsamen Speicher.</summary>
    /// <remarks>Kurz unter macOS: Dort dürfen Leitungen samt dem langen Ordner für temporäre Dateien nur 104 Zeichen haben.</remarks>
    public static string NewName() => OperatingSystem.IsMacOS() ? "AFM." + Guid.NewGuid().ToString("N")[..16] : "AFMixer.Plugin." + Guid.NewGuid().ToString("N");

    /// <summary>Legt das Signal an (AF.MIXER).</summary>
    public static WakeSignal Create(string name)
        => OperatingSystem.IsWindows() ? new(new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\" + name), null) : new(null, WakePipe.Create(name));

    /// <summary>Öffnet das Signal (Plugin-Prozess).</summary>
    public static WakeSignal Open(string name)
        => OperatingSystem.IsWindows() ? new(EventWaitHandle.TryOpenExisting("Local\\" + name, out EventWaitHandle? handle) ? handle : null, null) : new(null, WakePipe.Open(name));

    /// <summary>Weckt den wartenden Thread (Audio-Thread von AF.MIXER: ohne Allokation).</summary>
    public void Set()
    {
        _handle?.Set();
        _pipe?.Set();
    }

    /// <summary>Wartet höchstens <paramref name="timeoutMilliseconds"/> auf das Signal bzw. bis die Bedingung gilt.</summary>
    public void Wait(Func<bool> isReady, int timeoutMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(isReady);
        if (isReady())
        {
            return;
        }

        if (_handle is not null)
        {
            _handle.WaitOne(timeoutMilliseconds);
            return;
        }

        if (_pipe is not null)
        {
            _pipe.Wait(timeoutMilliseconds);
            return;
        }

        long deadline = Environment.TickCount64 + timeoutMilliseconds;
        SpinWait spinner = default;
        while (!isReady() && Environment.TickCount64 < deadline)
        {
            if (spinner.Count < 200)
            {
                spinner.SpinOnce(-1);
            }
            else
            {
                Thread.Sleep(1);
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _handle?.Dispose();
        _pipe?.Dispose();
    }
}
