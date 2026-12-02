using System.Runtime.InteropServices;

namespace AF.Mixer.Audio;

/// <summary>
/// Hält Windows davon ab, das Programm zu bremsen: keine Drosselung des Prozesses (Effizienz-Modus, Effizienzkerne,
/// grober Zeitgeber im Hintergrund) und kein Ruhezustand, solange Musik läuft oder aufgenommen wird.
/// </summary>
internal static unsafe partial class PowerManagement
{
    private const int ProcessPowerThrottling = 4;
    private const uint ThrottlingVersion = 1;
    private const uint ThrottleExecutionSpeed = 0x1;
    private const uint ThrottleIgnoreTimerResolution = 0x4;
    private const uint ExecutionContinuous = 0x8000_0000;
    private const uint ExecutionSystemRequired = 0x0000_0001;

    /// <summary>
    /// Schaltet die Drosselung für diesen Prozess ab – auch wenn sein Fenster im Hintergrund oder minimiert ist.
    /// Liefert false, wenn Windows das ablehnt (ältere Version); das Programm läuft dann wie bisher.
    /// </summary>
    public static bool DisableProcessThrottling()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            // Windows 11 kennt zusätzlich die Zeitgeber-Drosselung; Windows 10 lehnt das unbekannte Bit ab – dann ohne.
            return SetThrottling(ThrottleExecutionSpeed | ThrottleIgnoreTimerResolution) || SetThrottling(ThrottleExecutionSpeed);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    /// Verhindert (true) oder erlaubt wieder (false), dass der Rechner von selbst in den Ruhezustand geht. Gilt für den
    /// aufrufenden Thread – immer vom selben Thread aus aufrufen (UI-Thread).
    /// </summary>
    public static void SetKeepAwake(bool isKeptAwake)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            _ = SetThreadExecutionState(isKeptAwake ? ExecutionContinuous | ExecutionSystemRequired : ExecutionContinuous);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // Ohne diese Funktion gilt die Energieeinstellung von Windows.
        }
    }

    private static bool SetThrottling(uint controlMask)
    {
        // StateMask 0 = für die genannten Arten ausdrücklich „nicht drosseln“ (statt Windows entscheiden zu lassen).
        PowerThrottlingState state = new() { Version = ThrottlingVersion, ControlMask = controlMask, StateMask = 0 };
        return SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, &state, (uint)sizeof(PowerThrottlingState)) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetCurrentProcess();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int SetProcessInformation(IntPtr process, int informationClass, void* information, uint informationSize);

    [LibraryImport("kernel32.dll")]
    private static partial uint SetThreadExecutionState(uint flags);
}
