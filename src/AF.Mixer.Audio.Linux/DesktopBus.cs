using Tmds.DBus.Protocol;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Dienste des Desktops über D-Bus: höhere Priorität für Audio-Threads (RealtimeKit) und „nicht in den Ruhezustand
/// gehen“ (systemd-logind). Fehlt ein Dienst, läuft das Programm ohne ihn weiter.
/// </summary>
internal static class DesktopBus
{
    // Höchste Bevorzugung, die RealtimeKit ohne Echtzeit-Klasse erlaubt.
    private const int HighPriorityNice = -15;

    private static readonly Lock s_lock = new();
    private static DBusConnection? s_systemBus;
    private static Microsoft.Win32.SafeHandles.SafeFileHandle? s_sleepInhibitor;
    private static bool s_isKeptAwake;

    /// <summary>
    /// Bittet RealtimeKit, einen Thread zu bevorzugen. Läuft im Hintergrund, der Audio-Thread wartet nicht darauf.
    /// </summary>
    /// <remarks>
    /// Bewusst nicht die Echtzeit-Klasse: Sie verlangt dort eine Grenze von 200 ms Rechenzeit am Stück, nach der Linux
    /// das ganze Programm beendet.
    /// </remarks>
    public static void RequestHighPriority(int threadIdentifier)
        => _ = Task.Run(async () =>
        {
            try
            {
                DBusConnection bus = await systemBusAsync().ConfigureAwait(false);
                await bus.CallMethodAsync(createMessage(bus)).ConfigureAwait(false);
                Model.DiagnosticsLog.Write("audio: thread priority raised by RealtimeKit");
            }
            catch (Exception exception) when (isBusError(exception))
            {
                Model.DiagnosticsLog.Write("audio: RealtimeKit: " + exception.Message);
            }

            MessageBuffer createMessage(DBusConnection bus)
            {
                using MessageWriter writer = bus.GetMessageWriter();
                writer.WriteMethodCallHeader("org.freedesktop.RealtimeKit1", "/org/freedesktop/RealtimeKit1", "org.freedesktop.RealtimeKit1", "MakeThreadHighPriority", "ti");
                writer.WriteUInt64((ulong)threadIdentifier);
                writer.WriteInt32(HighPriorityNice);
                return writer.CreateMessage();
            }
        });

    /// <summary>Verhindert (true) oder erlaubt wieder (false), dass der Rechner von selbst in den Ruhezustand geht.</summary>
    public static void SetKeepAwake(bool isKeptAwake)
    {
        lock (s_lock)
        {
            if (s_isKeptAwake == isKeptAwake)
            {
                return;
            }

            s_isKeptAwake = isKeptAwake;
            if (!isKeptAwake)
            {
                s_sleepInhibitor?.Dispose();
                s_sleepInhibitor = null;
                return;
            }
        }

        _ = Task.Run(async () =>
        {
            try
            {
                DBusConnection bus = await systemBusAsync().ConfigureAwait(false);
                Microsoft.Win32.SafeHandles.SafeFileHandle? inhibitor = await bus.CallMethodAsync(createMessage(bus),
                    static (message, _) => message.GetBodyReader().ReadHandle<Microsoft.Win32.SafeHandles.SafeFileHandle>(), null).ConfigureAwait(false);
                lock (s_lock)
                {
                    // Die Sperre gilt, solange die Datei offen ist. Inzwischen angehalten: gleich wieder aufheben.
                    if (s_isKeptAwake && s_sleepInhibitor is null)
                    {
                        s_sleepInhibitor = inhibitor;
                    }
                    else
                    {
                        inhibitor?.Dispose();
                    }
                }
            }
            catch (Exception exception) when (isBusError(exception))
            {
                Model.DiagnosticsLog.Write("power: " + exception.Message);
            }

            static MessageBuffer createMessage(DBusConnection bus)
            {
                using MessageWriter writer = bus.GetMessageWriter();
                writer.WriteMethodCallHeader("org.freedesktop.login1", "/org/freedesktop/login1", "org.freedesktop.login1.Manager", "Inhibit", "ssss");
                writer.WriteString("sleep:idle");
                writer.WriteString("AF.MIXER");
                writer.WriteString("Wiedergabe, Aufnahme oder Export");
                writer.WriteString("block");
                return writer.CreateMessage();
            }
        });
    }

    private static bool isBusError(Exception exception)
        => exception is DBusExceptionBase or IOException or InvalidOperationException or ArgumentException or System.Net.Sockets.SocketException or UnauthorizedAccessException;

    private static async Task<DBusConnection> systemBusAsync()
    {
        DBusConnection? bus;
        lock (s_lock)
        {
            bus = s_systemBus;
        }

        if (bus is null)
        {
            bus = new DBusConnection(DBusAddress.System ?? "unix:path=/run/dbus/system_bus_socket");
            await bus.ConnectAsync().ConfigureAwait(false);
            lock (s_lock)
            {
                s_systemBus ??= bus;
            }
        }

        return bus;
    }
}
