namespace AF.Mixer.Audio;

/// <summary>
/// Fenster und Prozesse von Windows für die Liste „Anwendungen“: sichtbare Hauptfenster mit Titel, Elternprozesse
/// (ein Browser spielt Ton in einem Unterprozess) und der Pfad der Programmdatei.
/// </summary>
internal static unsafe partial class ApplicationInterop
{
    private const uint GwOwner = 4;
    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x00000080;
    private const uint DwmwaCloaked = 14;
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint SnapProcess = 0x00000002;
    private const int MaximumTitleLength = 512;

    /// <summary>Ein sichtbares Hauptfenster.</summary>
    /// <param name="ProcessId">Prozess des Fensters.</param>
    /// <param name="Title">Titel.</param>
    /// <param name="Area">Fläche in Pixeln (das größte Fenster gibt den Titel vor).</param>
    public sealed record WindowInfo(int ProcessId, string Title, long Area);

    /// <summary>Ein laufender Prozess aus der Momentaufnahme.</summary>
    /// <param name="ProcessId">Prozess.</param>
    /// <param name="ParentProcessId">Elternprozess.</param>
    /// <param name="ExecutableName">Dateiname der Programmdatei („chrome.exe“).</param>
    public sealed record ProcessEntry(int ProcessId, int ParentProcessId, string ExecutableName);

    /// <summary>Sichtbare Hauptfenster mit Titel (ohne Werkzeugfenster und verborgene Fenster anderer Desktops).</summary>
    public static List<WindowInfo> VisibleWindows()
    {
        List<WindowInfo> windows = [];
        GCHandle handle = GCHandle.Alloc(windows);
        try
        {
            _ = EnumWindows(&CollectWindow, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return windows;
    }

    /// <summary>Alle laufenden Prozesse mit Elternprozess.</summary>
    public static Dictionary<int, ProcessEntry> Processes()
    {
        Dictionary<int, ProcessEntry> processes = [];
        IntPtr snapshot = CreateToolhelp32Snapshot(SnapProcess, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1))
        {
            return processes;
        }

        try
        {
            ProcessEntry32 entry = new() { Size = (uint)sizeof(ProcessEntry32) };
            for (int found = Process32FirstW(snapshot, &entry); found != 0; found = Process32NextW(snapshot, &entry))
            {
                string name = new(entry.ExecutableFile);
                processes[(int)entry.ProcessId] = new ProcessEntry((int)entry.ProcessId, (int)entry.ParentProcessId, name);
                entry.Size = (uint)sizeof(ProcessEntry32);
            }
        }
        finally
        {
            _ = CloseHandle(snapshot);
        }

        return processes;
    }

    /// <summary>Voller Pfad der Programmdatei eines Prozesses; leer, wenn Windows ihn nicht herausgibt.</summary>
    public static string ExecutablePath(int processId)
    {
        IntPtr process = OpenProcess(ProcessQueryLimitedInformation, 0, (uint)processId);
        if (process == IntPtr.Zero)
        {
            return string.Empty;
        }

        try
        {
            char* buffer = stackalloc char[1024];
            uint size = 1024;
            return QueryFullProcessImageNameW(process, 0, buffer, &size) != 0 ? new string(buffer, 0, (int)size) : string.Empty;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    [UnmanagedCallersOnly]
    private static int CollectWindow(IntPtr window, IntPtr parameter)
    {
        if (GCHandle.FromIntPtr(parameter).Target is not List<WindowInfo> windows)
        {
            return 0;
        }

        if (IsWindowVisible(window) == 0 || GetWindow(window, GwOwner) != IntPtr.Zero || (GetWindowLongPtrW(window, GwlExStyle) & WsExToolWindow) != 0)
        {
            return 1;
        }

        int cloaked = 0;
        if (DwmGetWindowAttribute(window, DwmwaCloaked, &cloaked, sizeof(int)) == 0 && cloaked != 0)
        {
            return 1;
        }

        char* title = stackalloc char[MaximumTitleLength];
        int length = GetWindowTextW(window, title, MaximumTitleLength);
        if (length <= 0)
        {
            return 1;
        }

        uint processId = 0;
        _ = GetWindowThreadProcessId(window, &processId);
        WindowRect rectangle = default;
        long area = GetWindowRect(window, &rectangle) != 0 ? Math.Max(0L, (long)(rectangle.Right - rectangle.Left) * (rectangle.Bottom - rectangle.Top)) : 0;
        windows.Add(new WindowInfo((int)processId, new string(title, 0, length), area));
        return 1;
    }

    [LibraryImport("user32.dll")]
    private static partial int EnumWindows(delegate* unmanaged<IntPtr, IntPtr, int> callback, IntPtr parameter);

    [LibraryImport("user32.dll")]
    private static partial int IsWindowVisible(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr window, uint command);

    [LibraryImport("user32.dll")]
    private static partial long GetWindowLongPtrW(IntPtr window, int index);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowTextW(IntPtr window, char* text, int maximumCount);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr window, uint* processId);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowRect(IntPtr window, WindowRect* rectangle);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr window, uint attribute, void* value, uint size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint access, int inheritHandle, uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int CloseHandle(IntPtr handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int QueryFullProcessImageNameW(IntPtr process, uint flags, char* name, uint* size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int Process32FirstW(IntPtr snapshot, ProcessEntry32* entry);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int Process32NextW(IntPtr snapshot, ProcessEntry32* entry);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry32
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public IntPtr DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;
        public fixed char ExecutableFile[260];
    }
}
