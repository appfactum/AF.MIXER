using System.Runtime.InteropServices;

namespace AF.Mixer.Engine.Graph;

/// <summary>
/// Meldet einen Thread bei Windows als Audio-Thread an (MMCSS, Aufgabe „Pro Audio“) – so wie es der Treiber-Thread der
/// Audioausgabe schon ist. Windows bevorzugt solche Threads vor allem anderen und drosselt sie nicht. Für die
/// Worker der Mehrkern-Verarbeitung: Der Audio-Thread wartet in jedem Block auf sie; wird einer verdrängt, kommt der
/// ganze Block zu spät.
/// </summary>
internal static partial class RealtimeThreadPriority
{
    private const string TaskName = "Pro Audio";

    /// <summary>
    /// Meldet den aufrufenden Thread an. Liefert ein Handle für <see cref="Leave"/> – oder 0, wenn es nicht geht
    /// (anderes Betriebssystem, Dienst nicht verfügbar); der Thread läuft dann mit seiner normalen Priorität weiter.
    /// </summary>
    public static nint Enter()
    {
        if (!OperatingSystem.IsWindows())
        {
            return 0;
        }

        try
        {
            uint taskIndex = 0;
            return AvSetMmThreadCharacteristics(TaskName, ref taskIndex);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return 0;
        }
    }

    /// <summary>Meldet den aufrufenden Thread wieder ab.</summary>
    public static void Leave(nint handle)
    {
        if (handle == 0 || !OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            AvRevertMmThreadCharacteristics(handle);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // Nichts zurückzunehmen.
        }
    }

    [LibraryImport("avrt.dll", EntryPoint = "AvSetMmThreadCharacteristicsW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint AvSetMmThreadCharacteristics(string taskName, ref uint taskIndex);

    [LibraryImport("avrt.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AvRevertMmThreadCharacteristics(nint handle);
}
