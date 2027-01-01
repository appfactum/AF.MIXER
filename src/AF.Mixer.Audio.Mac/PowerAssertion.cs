namespace AF.Mixer.Audio.Mac;

/// <summary>Hält den Rechner wach, solange gespielt oder aufgenommen wird.</summary>
internal static unsafe partial class PowerAssertion
{
    private const string Library = "/System/Library/Frameworks/IOKit.framework/IOKit";
    private const uint LevelOn = 255;

    private static readonly Lock s_lock = new();
    private static uint s_assertion;

    /// <summary>Schaltet das Wachhalten ein oder aus.</summary>
    public static void Set(bool isKeptAwake)
    {
        lock (s_lock)
        {
            if (isKeptAwake == (s_assertion != 0))
            {
                return;
            }

            if (!isKeptAwake)
            {
                _ = IOPMAssertionRelease(s_assertion);
                s_assertion = 0;
                return;
            }

            nint kind = CoreFoundation.NewString("PreventUserIdleSystemSleep");
            nint reason = CoreFoundation.NewString("AF.MIXER");
            uint assertion = 0;
            _ = IOPMAssertionCreateWithName(kind, LevelOn, reason, &assertion);
            s_assertion = assertion;
            CoreFoundation.Release(kind);
            CoreFoundation.Release(reason);
        }
    }

    [LibraryImport(Library)]
    private static partial int IOPMAssertionCreateWithName(nint kind, uint level, nint reason, uint* assertion);

    [LibraryImport(Library)]
    private static partial int IOPMAssertionRelease(uint assertion);
}
