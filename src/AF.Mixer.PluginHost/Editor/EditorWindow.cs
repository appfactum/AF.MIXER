using System.Runtime.Versioning;

namespace AF.Mixer.PluginHost.Editor;

/// <summary>
/// Eigenes Fenster für die Oberfläche eines Plugins (Win32). Läuft im Hauptthread des Plugin-Prozesses;
/// <see cref="PumpMessages"/> verarbeitet die Fensternachrichten zwischen den Befehlen.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe partial class EditorWindow : IEditorWindow
{
    private const uint WsOverlapped = 0x00000000;
    private const uint WsCaption = 0x00C00000;
    private const uint WsSysMenu = 0x00080000;
    private const uint WsMinimizeBox = 0x00020000;
    private const uint WsMaximizeBox = 0x00010000;
    private const uint WsThickFrame = 0x00040000;
    private const uint WsClipChildren = 0x02000000;
    private const uint WsExAppWindow = 0x00040000;
    private const uint WmClose = 0x0010;
    private const uint WmSize = 0x0005;
    private const uint WmDestroy = 0x0002;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint PmRemove = 0x0001;
    private const int SwShow = 5;
    private const uint QsAllInput = 0x04FF;

    private static readonly Dictionary<IntPtr, EditorWindow> Windows = [];
    private static readonly char* ClassName = (char*)Marshal.StringToHGlobalUni("AFMixerPluginEditor");
    private static bool _isClassRegistered;

    private bool _isResizable;
    private bool _isApplyingSize;

    public EditorWindow(string title, bool isResizable)
    {
        RegisterClass();
        _isResizable = isResizable;
        uint style = WsOverlapped | WsCaption | WsSysMenu | WsMinimizeBox | WsClipChildren | (isResizable ? WsThickFrame | WsMaximizeBox : 0);
        IntPtr titleText = Marshal.StringToHGlobalUni(title);
        Handle = CreateWindowExW(WsExAppWindow, ClassName, (char*)titleText, style, unchecked((int)0x80000000), unchecked((int)0x80000000), 640, 400, IntPtr.Zero, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
        Marshal.FreeHGlobal(titleText);
        if (Handle == IntPtr.Zero)
        {
            throw new InvalidOperationException("Editor window could not be created.");
        }

        Windows[Handle] = this;
    }

    /// <summary>Fenster-Handle (Eltern-Fenster der Plugin-Oberfläche).</summary>
    public IntPtr Handle { get; private set; }

    /// <summary>Nutzer hat das Fenster geschlossen.</summary>
    public event Action? CloseRequested;

    /// <summary>Nutzer hat die Größe geändert (Innenmaß).</summary>
    public event Action<int, int>? Resized;

    /// <summary>Verarbeitet anstehende Fensternachrichten und wartet höchstens <paramref name="timeoutMilliseconds"/>.</summary>
    public static void PumpMessages(int timeoutMilliseconds, WaitHandle? wakeUp = null)
    {
        // Wacht sofort auf, wenn ein Befehl von AF.MIXER kommt (sonst erst nach der Wartezeit).
        IntPtr handle = wakeUp?.SafeWaitHandle.DangerousGetHandle() ?? IntPtr.Zero;
        _ = handle != IntPtr.Zero
            ? MsgWaitForMultipleObjects(1, &handle, 0, (uint)timeoutMilliseconds, QsAllInput)
            : MsgWaitForMultipleObjects(0, null, 0, (uint)timeoutMilliseconds, QsAllInput);
        Msg message;
        while (PeekMessageW(&message, IntPtr.Zero, 0, 0, PmRemove) != 0)
        {
            _ = TranslateMessage(&message);
            DispatchMessageW(&message);
        }
    }

    /// <summary>Hält das Fenster bei geringer Auflösung lesbar (Plugins zeichnen selbst DPI-bewusst).</summary>
    public static void EnableDpiAwareness() => SetProcessDpiAwarenessContext(-4);

    /// <summary>Rahmen zum Ziehen ein- oder ausschalten (VST3 meldet erst nach dem Anhängen, ob es geht).</summary>
    public void SetResizable(bool isResizable)
    {
        long style = GetWindowLongPtrW(Handle, -16).ToInt64();
        style = isResizable ? style | WsThickFrame | WsMaximizeBox : style & ~(long)(WsThickFrame | WsMaximizeBox);
        SetWindowLongPtrW(Handle, -16, checked((IntPtr)style));
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, SwpNoMove | SwpNoZOrder | SwpNoActivate | 0x0001 | 0x0020);
        _isResizable = isResizable;
    }

    /// <summary>Setzt das Innenmaß und zeigt das Fenster.</summary>
    public void ShowWithClientSize(int width, int height)
    {
        SetClientSize(width, height);
        BringToFront();
    }

    /// <summary>True, wenn das Fenster in ein Fenster von AF.MIXER eingebettet ist (Dock).</summary>
    public bool IsEmbedded { get; private set; }

    /// <summary>
    /// Bettet das Fenster als Kind in ein Fenster von AF.MIXER ein (Editor im Dock): ohne Rahmen und Titelzeile,
    /// links oben im Elternfenster, in der angegebenen Größe. Die Größe führt danach AF.MIXER nach.
    /// </summary>
    public void Embed(IntPtr parent, int width, int height)
    {
        const long WsChild = 0x40000000;
        const long WsVisible = 0x10000000;
        const long WsClipSiblings = 0x04000000;
        SetWindowLongPtrW(Handle, -16, checked((IntPtr)(WsChild | WsVisible | WsClipChildren | WsClipSiblings)));
        // WS_EX_NOPARENTNOTIFY: Klicks werden dem Elternfenster (im Prozess von AF.MIXER) nicht gemeldet – jede solche
        // Meldung wäre ein Aufruf, bei dem dieser Prozess auf AF.MIXER warten müsste.
        SetWindowLongPtrW(Handle, -20, new IntPtr(0x00000004));
        SetParent(Handle, parent);
        IsEmbedded = true;
        // SWP_FRAMECHANGED (0x20) + SWP_SHOWWINDOW (0x40): Stil übernehmen und zeigen.
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, Math.Max(16, width), Math.Max(16, height), SwpNoZOrder | SwpNoActivate | 0x0020 | 0x0040);
    }

    /// <summary>Zeigt das Fenster (auch aus minimiert) vorn an; AF.MIXER erlaubt das vorher mit AllowSetForegroundWindow.</summary>
    public void BringToFront()
    {
        if (IsEmbedded)
        {
            return;
        }

        ShowWindow(Handle, IsIconic(Handle) ? SwRestore : SwShow);
        BringWindowToTop(Handle);
        SetForegroundWindow(Handle);
    }

    /// <summary>Setzt das Innenmaß (auf Wunsch des Plugins).</summary>
    public void SetClientSize(int width, int height)
    {
        if (IsEmbedded)
        {
            // Im Dock bestimmt AF.MIXER die Größe.
            return;
        }

        Rect rect = new() { Right = width, Bottom = height };
        uint style = (uint)GetWindowLongPtrW(Handle, -16);
        AdjustWindowRectEx(&rect, style, 0, WsExAppWindow);
        _isApplyingSize = true;
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, rect.Right - rect.Left, rect.Bottom - rect.Top, SwpNoMove | SwpNoZOrder | SwpNoActivate);
        _isApplyingSize = false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Handle == IntPtr.Zero)
        {
            return;
        }

        IntPtr handle = Handle;
        Handle = IntPtr.Zero;
        Windows.Remove(handle);
        DestroyWindow(handle);
    }

    private static void RegisterClass()
    {
        if (_isClassRegistered)
        {
            return;
        }

        // Icon des Programms (AF.MIXER-Zeichen) für Titelleiste, Taskleiste und Alt+Tab.
        IntPtr largeIcon = IntPtr.Zero;
        IntPtr smallIcon = IntPtr.Zero;
        if (Environment.ProcessPath is { } processPath)
        {
            fixed (char* path = processPath)
            {
                _ = ExtractIconExW(path, 0, &largeIcon, &smallIcon, 1);
            }
        }

        WndClassExW windowClass = new()
        {
            Size = (uint)sizeof(WndClassExW),
            WindowProcedure = &WindowProcedure,
            Instance = GetModuleHandleW(null),
            Icon = largeIcon,
            SmallIcon = smallIcon,
            Cursor = LoadCursorW(IntPtr.Zero, 32512),
            Background = (IntPtr)(5 + 1),
            ClassName = ClassName,
        };
        RegisterClassExW(&windowClass);
        _isClassRegistered = true;
    }

    [UnmanagedCallersOnly]
    private static IntPtr WindowProcedure(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (Windows.TryGetValue(window, out EditorWindow? editor))
        {
            switch (message)
            {
                case WmClose:
                    editor.CloseRequested?.Invoke();
                    return IntPtr.Zero;
                case WmSize when editor._isResizable && !editor._isApplyingSize:
                    long size = lParam.ToInt64();
                    editor.Resized?.Invoke((int)(size & 0xFFFF), (int)((size >> 16) & 0xFFFF));
                    break;
                case 0x0021 when editor.IsEmbedded:
                    // WM_MOUSEACTIVATE selbst beantworten (MA_ACTIVATE), statt das Elternfenster zu fragen.
                    return new IntPtr(1);
                case WmDestroy:
                    break;
            }
        }

        return DefWindowProcW(window, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Window;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int PointX;
        public int PointY;
        public uint Private;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WndClassExW
    {
        public uint Size;
        public uint Style;
        public delegate* unmanaged<IntPtr, uint, IntPtr, IntPtr, IntPtr> WindowProcedure;
        public int ClassExtra;
        public int WindowExtra;
        public IntPtr Instance;
        public IntPtr Icon;
        public IntPtr Cursor;
        public IntPtr Background;
        public char* MenuName;
        public char* ClassName;
        public IntPtr SmallIcon;
    }

    [LibraryImport("user32.dll")]
    private static partial ushort RegisterClassExW(WndClassExW* windowClass);

    [LibraryImport("shell32.dll")]
    private static partial uint ExtractIconExW(char* fileName, int iconIndex, IntPtr* largeIcons, IntPtr* smallIcons, uint iconCount);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CreateWindowExW(uint extendedStyle, char* className, char* windowName, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

    [LibraryImport("user32.dll")]
    private static partial IntPtr DefWindowProcW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool BringWindowToTop(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr window);

    private const int SwRestore = 9;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustWindowRectEx(Rect* rect, uint style, int hasMenu, uint extendedStyle);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetParent(IntPtr child, IntPtr newParent);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindowLongPtrW(IntPtr window, int index);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetWindowLongPtrW(IntPtr window, int index, IntPtr value);

    [LibraryImport("user32.dll")]
    private static partial int PeekMessageW(Msg* message, IntPtr window, uint filterMin, uint filterMax, uint remove);

    [LibraryImport("user32.dll")]
    private static partial int TranslateMessage(Msg* message);

    [LibraryImport("user32.dll")]
    private static partial IntPtr DispatchMessageW(Msg* message);

    [LibraryImport("user32.dll")]
    private static partial uint MsgWaitForMultipleObjects(uint count, IntPtr* handles, int waitAll, uint milliseconds, uint wakeMask);

    [LibraryImport("user32.dll")]
    private static partial IntPtr LoadCursorW(IntPtr instance, int cursorName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessDpiAwarenessContext(nint context);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetModuleHandleW(char* moduleName);
}
