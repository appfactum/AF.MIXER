namespace AF.Mixer.PluginInterop;

/// <summary>
/// Weckt den Audio-Thread des Plugin-Prozesses, sobald eine Anfrage bereitliegt. Unter Windows ein benanntes
/// Ereignis (kein Dauer-Abfragen, keine Rechenzeit im Leerlauf); auf anderen Systemen kurzes Abfragen
/// (nur für Tests und Entwicklung).
/// </summary>
public sealed class WakeSignal : IDisposable
{
    private readonly EventWaitHandle? _handle;

    private WakeSignal(EventWaitHandle? handle) => _handle = handle;

    /// <summary>Neuer Signalname.</summary>
    public static string NewName() => "AFMixer.Plugin." + Guid.NewGuid().ToString("N");

    /// <summary>Legt das Signal an (AF.MIXER).</summary>
    public static WakeSignal Create(string name)
        => new(OperatingSystem.IsWindows() ? new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\" + name) : null);

    /// <summary>Öffnet das Signal (Plugin-Prozess).</summary>
    public static WakeSignal Open(string name)
        => new(OperatingSystem.IsWindows() && EventWaitHandle.TryOpenExisting("Local\\" + name, out EventWaitHandle? handle) ? handle : null);

    /// <summary>Weckt den wartenden Thread (Audio-Thread von AF.MIXER: ohne Allokation).</summary>
    public void Set() => _handle?.Set();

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
    public void Dispose() => _handle?.Dispose();
}
