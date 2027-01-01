using AF.Mixer.PluginHost.Editor;

namespace AF.Mixer.PluginHost.Vst3;

/// <summary>
/// IRunLoop (nur Linux): Plugins melden hier die Verbindung ihrer Oberfläche zum Fenstersystem und ihre Zeitgeber an. Die
/// Tabelle gehört zu den Objekten, die ein Plugin danach fragt (Rahmen der Oberfläche, Anwendung).
/// </summary>
internal static unsafe class Vst3RunLoop
{
    /// <summary>Methoden nach queryInterface, addRef und release.</summary>
    public static IntPtr[] Methods { get; } =
    [
        (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, int, int>)&registerEventHandler,
        (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, int>)&unregisterEventHandler,
        (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, ulong, int>)&registerTimer,
        (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, int>)&unregisterTimer,
    ];

    [UnmanagedCallersOnly]
    private static int registerEventHandler(IntPtr self, IntPtr handler, int file)
    {
        if (handler == IntPtr.Zero)
        {
            return Vst3Result.InvalidArgument;
        }

        HostEventLoop.AddFile(handler, file, isReading: true, isWriting: false, (_, _, _) => ((delegate* unmanaged<IntPtr, int, void>)Com.Method(handler, 3))(handler, file));
        return Vst3Result.Ok;
    }

    [UnmanagedCallersOnly]
    private static int unregisterEventHandler(IntPtr self, IntPtr handler) => HostEventLoop.RemoveFile(handler) ? Vst3Result.Ok : Vst3Result.InvalidArgument;

    [UnmanagedCallersOnly]
    private static int registerTimer(IntPtr self, IntPtr handler, ulong milliseconds)
    {
        if (handler == IntPtr.Zero || milliseconds == 0)
        {
            return Vst3Result.InvalidArgument;
        }

        _ = HostEventLoop.AddTimer(handler, (int)Math.Min(milliseconds, int.MaxValue), _ => ((delegate* unmanaged<IntPtr, void>)Com.Method(handler, 3))(handler));
        return Vst3Result.Ok;
    }

    [UnmanagedCallersOnly]
    private static int unregisterTimer(IntPtr self, IntPtr handler) => HostEventLoop.RemoveTimer(handler) ? Vst3Result.Ok : Vst3Result.InvalidArgument;
}
