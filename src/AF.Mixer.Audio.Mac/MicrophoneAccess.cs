namespace AF.Mixer.Audio.Mac;

/// <summary>Erlaubnis für das Mikrofon. macOS verlangt sie für jeden Eingang, auch für den eines Interfaces.</summary>
internal static unsafe class MicrophoneAccess
{
    private const nint Undecided = 0;
    private const nint Restricted = 1;
    private const nint Denied = 2;
    private const int GlobalBlock = 1 << 28;

    private static readonly Lock s_lock = new();
    private static bool s_hasAsked;

    /// <summary>Der Benutzer hat es erlaubt (Thread von macOS).</summary>
    public static event EventHandler? Granted;

    /// <summary>True, wenn der Benutzer oder eine Richtlinie es verbietet.</summary>
    public static bool IsBlocked => status() is Restricted or Denied;

    /// <summary>True, solange der Benutzer noch nicht gefragt wurde.</summary>
    public static bool IsUndecided => status() == Undecided;

    /// <summary>Lässt macOS fragen (einmal je Programmlauf) und kehrt sofort zurück.</summary>
    public static void Request()
    {
        lock (s_lock)
        {
            if (s_hasAsked)
            {
                return;
            }

            s_hasAsked = true;
        }

        // Ein „Block“ ohne eingefangene Werte; er muss bestehen bleiben, bis die Antwort kommt.
        BlockDescriptor* descriptor = (BlockDescriptor*)NativeMemory.AllocZeroed((nuint)sizeof(BlockDescriptor));
        descriptor->Size = (nuint)sizeof(Block);
        Block* block = (Block*)NativeMemory.AllocZeroed((nuint)sizeof(Block));
        block->Class = NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.B.dylib"), "_NSConcreteGlobalBlock");
        block->Flags = GlobalBlock;
        block->Function = &onAnswer;
        block->Descriptor = descriptor;
        nint audio = CoreFoundation.NewString("soun");
        _ = ObjectiveC.Send(ObjectiveC.Class("AVCaptureDevice"), "requestAccessForMediaType:completionHandler:", audio, (nint)block);
        CoreFoundation.Release(audio);
    }

    private static nint status()
    {
        _ = ObjectiveC.LoadFramework("AVFoundation");
        nint audio = CoreFoundation.NewString("soun");
        nint status = ObjectiveC.Send(ObjectiveC.Class("AVCaptureDevice"), "authorizationStatusForMediaType:", audio);
        CoreFoundation.Release(audio);
        return status;
    }

    [UnmanagedCallersOnly]
    private static void onAnswer(Block* block, byte isGranted)
    {
        if (isGranted != 0)
        {
            Granted?.Invoke(null, EventArgs.Empty);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Block
    {
        public nint Class;
        public int Flags;
        public int Reserved;
        public delegate* unmanaged<Block*, byte, void> Function;
        public BlockDescriptor* Descriptor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlockDescriptor
    {
        public nuint Reserved;
        public nuint Size;
    }
}
