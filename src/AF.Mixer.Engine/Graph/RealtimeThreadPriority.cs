namespace AF.Mixer.Engine.Graph;

/// <summary>
/// Meldet einen Thread beim System als Audio-Thread an, damit er vor allem anderen an die Reihe kommt: unter Windows über
/// MMCSS (Aufgabe „Pro Audio“), unter Linux mit Echtzeit-Priorität, unter macOS als Echtzeit-Thread mit Zeitvorgabe. Für den Audio-Thread selbst und die Worker der
/// Mehrkern-Verarbeitung: Der Audio-Thread wartet in jedem Block auf sie; wird einer verdrängt, kommt der ganze Block zu
/// spät.
/// </summary>
public static partial class RealtimeThreadPriority
{
    private const string TaskName = "Pro Audio";
    private const int RoundRobinPolicy = 2;
    private const int RealtimePriority = 10;
    private const uint TimeConstraintPolicy = 2;
    private const uint MacPeriodMilliseconds = 10;
    private const int GetThreadIdentifierCall64 = 186;
    private const int GetThreadIdentifierCallArm64 = 178;

    /// <summary>
    /// Ersatzweg unter Linux, wenn das System Echtzeit-Priorität nicht erlaubt: bekommt die Nummer des Threads und bittet
    /// einen Dienst um Bevorzugung (die Audio-Schicht setzt ihn). Darf nicht warten.
    /// </summary>
    public static Action<int>? LinuxFallback { get; set; }

    /// <summary>
    /// Meldet den aufrufenden Thread an. Liefert ein Handle für <see cref="Leave"/> – oder 0, wenn es nichts
    /// zurückzunehmen gibt; der Thread läuft dann schlimmstenfalls mit seiner normalen Priorität weiter.
    /// </summary>
    public static nint Enter()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                uint taskIndex = 0;
                return AvSetMmThreadCharacteristics(TaskName, ref taskIndex);
            }

            if (OperatingSystem.IsLinux())
            {
                enterOnLinux();
            }
            else if (OperatingSystem.IsMacOS())
            {
                enterOnMac();
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // Ohne den Dienst bleibt es bei der normalen Priorität.
        }

        return 0;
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

    // Erlaubt, wenn der Benutzer Echtzeit-Rechte hat (auf Musik-Rechnern meist über die Gruppe „audio“ oder „realtime“).
    private static void enterOnLinux()
    {
        int priority = RealtimePriority;
        if (pthread_setschedparam(pthread_self(), RoundRobinPolicy, ref priority) != 0)
        {
            int call = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? GetThreadIdentifierCallArm64 : GetThreadIdentifierCall64;
            LinuxFallback?.Invoke((int)syscall(call));
        }
    }

    // macOS will wissen, wie viel Rechenzeit der Thread in welcher Frist braucht; so eingestuft sind auch die von Core Audio.
    private static void enterOnMac()
    {
        if (mach_timebase_info(out MachTimebase timebase) != 0 || timebase.Numerator == 0)
        {
            return;
        }

        uint ticksPerMillisecond = (uint)(1_000_000UL * timebase.Denominator / timebase.Numerator);
        TimeConstraint constraint = new()
        {
            Period = MacPeriodMilliseconds * ticksPerMillisecond,
            Computation = MacPeriodMilliseconds * ticksPerMillisecond / 2,
            Limit = MacPeriodMilliseconds * ticksPerMillisecond,
            IsPreemptible = 1,
        };
        _ = thread_policy_set(pthread_mach_thread_np(pthread_self()), TimeConstraintPolicy, ref constraint, 4);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MachTimebase
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TimeConstraint
    {
        public uint Period;
        public uint Computation;
        public uint Limit;
        public int IsPreemptible;
    }

    [LibraryImport("libc")]
    private static partial int mach_timebase_info(out MachTimebase timebase);

    [LibraryImport("libc")]
    private static partial uint pthread_mach_thread_np(nint thread);

    [LibraryImport("libc")]
    private static partial int thread_policy_set(uint thread, uint policy, ref TimeConstraint constraint, uint count);

    [LibraryImport("avrt.dll", EntryPoint = "AvSetMmThreadCharacteristicsW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint AvSetMmThreadCharacteristics(string taskName, ref uint taskIndex);

    [LibraryImport("avrt.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AvRevertMmThreadCharacteristics(nint handle);

    [LibraryImport("libc")]
    private static partial nint pthread_self();

    [LibraryImport("libc")]
    private static partial int pthread_setschedparam(nint thread, int policy, ref int priority);

    [LibraryImport("libc")]
    private static partial nint syscall(nint number);
}
