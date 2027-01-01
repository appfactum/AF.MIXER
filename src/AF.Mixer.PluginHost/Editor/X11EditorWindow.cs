namespace AF.Mixer.PluginHost.Editor;

/// <summary>
/// Eigenes Fenster für die Oberfläche eines Plugins unter Linux (X11, unter Wayland über XWayland). Das Plugin legt darin
/// sein Kindfenster an; nach dem XEmbed-Verfahren zeigt der Host es an, meldet ihm das Einbetten und reicht den
/// Tastaturfokus weiter.
/// </summary>
internal sealed unsafe partial class X11EditorWindow : IEditorWindow
{
    private const string Library = "libX11.so.6";
    private const int DestroyNotify = 17;
    private const int CreateNotify = 16;
    private const int ReparentNotify = 21;
    private const int ConfigureNotify = 22;
    private const int ClientMessage = 33;
    private const int FocusIn = 9;
    private const nint StructureMask = 1 << 17;
    private const nint ChildrenMask = 1 << 19;
    private const nint FocusMask = 1 << 21;
    private const int MinimumSizeHint = 1 << 4;
    private const int MaximumSizeHint = 1 << 5;
    private const int EmbeddedNotify = 0;
    private const int RevertToParent = 2;

    private static nint s_display;
    private static nint s_protocolsAtom;
    private static nint s_deleteAtom;
    private static nint s_embedAtom;
    private static readonly Dictionary<nint, X11EditorWindow> s_windows = [];

    private nint _child;
    private int _width;
    private int _height;
    private bool _isEmbedded;
    private bool _isResizable;

    private X11EditorWindow(nint window) => Handle = window;

    /// <inheritdoc />
    public IntPtr Handle { get; private set; }

    /// <inheritdoc />
    public event Action? CloseRequested;

    /// <inheritdoc />
    public event Action<int, int>? Resized;

    /// <summary>Erzeugt das Fenster (noch unsichtbar); null ohne X-Server.</summary>
    public static X11EditorWindow? TryCreate(string title)
    {
        if (!connect())
        {
            return null;
        }

        nint window = XCreateSimpleWindow(s_display, XDefaultRootWindow(s_display), 0, 0, 640, 400, 0, 0, 0);
        _ = XStoreName(s_display, window, title);
        setTextProperty(window, "_NET_WM_NAME", title);
        ClassHint classHint = default;
        classHint.Name = classHint.Class = Marshal.StringToCoTaskMemUTF8("af-mixer");
        _ = XSetClassHint(s_display, window, &classHint);
        Marshal.FreeCoTaskMem(classHint.Name);
        nint deleteAtom = s_deleteAtom;
        _ = XSetWMProtocols(s_display, window, &deleteAtom, 1);
        _ = XSelectInput(s_display, window, StructureMask | ChildrenMask | FocusMask);
        _ = XFlush(s_display);
        X11EditorWindow editor = new(window);
        s_windows[window] = editor;
        return editor;
    }

    /// <inheritdoc />
    public void SetResizable(bool isResizable)
    {
        _isResizable = isResizable;
        applySizeHints();
    }

    /// <inheritdoc />
    public void ShowWithClientSize(int width, int height)
    {
        SetClientSize(width, height);
        BringToFront();
    }

    /// <inheritdoc />
    public void SetClientSize(int width, int height)
    {
        if (_isEmbedded)
        {
            // Im Dock bestimmt AF.MIXER die Größe.
            return;
        }

        _width = Math.Max(16, width);
        _height = Math.Max(16, height);
        applySizeHints();
        _ = XResizeWindow(s_display, Handle, (uint)_width, (uint)_height);
        _ = XFlush(s_display);
    }

    /// <inheritdoc />
    public void Embed(IntPtr parent, int width, int height)
    {
        _isEmbedded = true;
        _ = XReparentWindow(s_display, Handle, parent, 0, 0);
        _ = XResizeWindow(s_display, Handle, (uint)Math.Max(16, width), (uint)Math.Max(16, height));
        _ = XMapWindow(s_display, Handle);
        _ = XFlush(s_display);
    }

    /// <inheritdoc />
    public void BringToFront()
    {
        if (!_isEmbedded)
        {
            _ = XMapRaised(s_display, Handle);
            _ = XFlush(s_display);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Handle == 0)
        {
            return;
        }

        s_windows.Remove(Handle);
        _ = XDestroyWindow(s_display, Handle);
        _ = XFlush(s_display);
        Handle = 0;
    }

    private static bool connect()
    {
        if (s_display != 0)
        {
            return true;
        }

        try
        {
            // Ohne eigenen Empfänger beendet die Bibliothek den Prozess beim ersten Fehler – etwa wenn ein Plugin sein
            // Fenster schon geschlossen hat.
            _ = XInitThreads();
            _ = XSetErrorHandler(&ignoreError);
            s_display = XOpenDisplay(0);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }

        if (s_display == 0)
        {
            return false;
        }

        s_protocolsAtom = XInternAtom(s_display, "WM_PROTOCOLS", 0);
        s_deleteAtom = XInternAtom(s_display, "WM_DELETE_WINDOW", 0);
        s_embedAtom = XInternAtom(s_display, "_XEMBED", 0);
        HostEventLoop.AddFile(s_windows, XConnectionNumber(s_display), isReading: true, isWriting: false, static (_, _, _) => dispatch());

        // Ereignisse, die beim Warten auf Antworten schon gelesen wurden, melden sich nicht mehr über die Datei.
        _ = HostEventLoop.AddTimer(s_windows, 50, static _ => dispatch());
        return true;
    }

    private static void dispatch()
    {
        XEvent received;
        while (XPending(s_display) > 0)
        {
            _ = XNextEvent(s_display, &received);
            if (s_windows.TryGetValue(received.Window, out X11EditorWindow? editor))
            {
                editor.handle(received);
            }
        }
    }

    private void handle(in XEvent received)
    {
        switch (received.Type)
        {
            case ClientMessage when received.MessageType == s_protocolsAtom && received.FirstData == s_deleteAtom:
                CloseRequested?.Invoke();
                break;
            case CreateNotify:
                adopt(received.Child);
                break;
            case ReparentNotify when received.Child != Handle:
                adopt(received.Child);
                break;
            case DestroyNotify when received.Child == _child:
                _child = 0;
                break;
            case FocusIn when _child != 0:
                _ = XSetInputFocus(s_display, _child, RevertToParent, 0);
                _ = XFlush(s_display);
                break;
            case ConfigureNotify when received.Child == Handle && (received.ConfiguredWidth != _width || received.ConfiguredHeight != _height):
                _width = received.ConfiguredWidth;
                _height = received.ConfiguredHeight;
                if (_isResizable || _isEmbedded)
                {
                    Resized?.Invoke(_width, _height);
                }

                break;
        }
    }

    private void adopt(nint child)
    {
        if (child == 0 || child == _child)
        {
            return;
        }

        _child = child;
        XEvent message = default;
        message.Type = ClientMessage;
        message.Window = child;
        message.MessageType = s_embedAtom;
        message.MessageFormat = 32;
        message.FirstData = 0;
        message.SecondData = EmbeddedNotify;
        message.FourthData = Handle;
        _ = XSendEvent(s_display, child, 0, 0, &message);
        _ = XMapWindow(s_display, child);
        _ = XFlush(s_display);
    }

    private void applySizeHints()
    {
        SizeHints hints = new() { Flags = MinimumSizeHint, MinimumWidth = 16, MinimumHeight = 16 };
        if (!_isResizable && _width > 0)
        {
            hints.Flags |= MaximumSizeHint;
            hints.MinimumWidth = hints.MaximumWidth = _width;
            hints.MinimumHeight = hints.MaximumHeight = _height;
        }

        XSetWMNormalHints(s_display, Handle, &hints);
    }

    private static void setTextProperty(nint window, string propertyName, string text)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        fixed (byte* content = bytes)
        {
            _ = XChangeProperty(s_display, window, XInternAtom(s_display, propertyName, 0), XInternAtom(s_display, "UTF8_STRING", 0), 8, 0, content, bytes.Length);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ignoreError(nint display, nint errorEvent) => 0;

    /// <summary>Ereignis der Bibliothek (192 Bytes), nur mit den Feldern, die hier gebraucht werden.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 192)]
    private struct XEvent
    {
        [FieldOffset(0)]
        public int Type;

        // Fenster, das die Ereignisse bestellt hat.
        [FieldOffset(32)]
        public nint Window;

        // Betroffenes Fenster (Struktur-Ereignisse).
        [FieldOffset(40)]
        public nint Child;

        [FieldOffset(56)]
        public int ConfiguredWidth;

        [FieldOffset(60)]
        public int ConfiguredHeight;

        [FieldOffset(40)]
        public nint MessageType;

        [FieldOffset(48)]
        public int MessageFormat;

        [FieldOffset(56)]
        public nint FirstData;

        [FieldOffset(64)]
        public nint SecondData;

        [FieldOffset(80)]
        public nint FourthData;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ClassHint
    {
        public nint Name;
        public nint Class;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SizeHints
    {
        public nint Flags;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int MinimumWidth;
        public int MinimumHeight;
        public int MaximumWidth;
        public int MaximumHeight;
        public int WidthStep;
        public int HeightStep;
        public int MinimumAspectX;
        public int MinimumAspectY;
        public int MaximumAspectX;
        public int MaximumAspectY;
        public int BaseWidth;
        public int BaseHeight;
        public int Gravity;
    }

    [LibraryImport(Library)]
    private static partial int XInitThreads();

    [LibraryImport(Library)]
    private static partial nint XOpenDisplay(nint name);

    [LibraryImport(Library)]
    private static partial nint XSetErrorHandler(delegate* unmanaged[Cdecl]<nint, nint, int> handler);

    [LibraryImport(Library)]
    private static partial int XConnectionNumber(nint display);

    [LibraryImport(Library)]
    private static partial nint XDefaultRootWindow(nint display);

    [LibraryImport(Library)]
    private static partial nint XCreateSimpleWindow(nint display, nint parent, int left, int top, uint width, uint height, uint borderWidth, nuint border, nuint background);

    [LibraryImport(Library)]
    private static partial int XDestroyWindow(nint display, nint window);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int XStoreName(nint display, nint window, string name);

    [LibraryImport(Library)]
    private static partial int XSetClassHint(nint display, nint window, ClassHint* hint);

    [LibraryImport(Library)]
    private static partial int XSetWMProtocols(nint display, nint window, nint* protocols, int count);

    [LibraryImport(Library)]
    private static partial void XSetWMNormalHints(nint display, nint window, SizeHints* hints);

    [LibraryImport(Library)]
    private static partial int XSelectInput(nint display, nint window, nint mask);

    [LibraryImport(Library)]
    private static partial int XResizeWindow(nint display, nint window, uint width, uint height);

    [LibraryImport(Library)]
    private static partial int XReparentWindow(nint display, nint window, nint parent, int left, int top);

    [LibraryImport(Library)]
    private static partial int XMapWindow(nint display, nint window);

    [LibraryImport(Library)]
    private static partial int XMapRaised(nint display, nint window);

    [LibraryImport(Library)]
    private static partial int XSetInputFocus(nint display, nint window, int revertTo, nuint time);

    [LibraryImport(Library)]
    private static partial int XSendEvent(nint display, nint window, int propagates, nint mask, XEvent* message);

    [LibraryImport(Library)]
    private static partial int XPending(nint display);

    [LibraryImport(Library)]
    private static partial int XNextEvent(nint display, XEvent* received);

    [LibraryImport(Library)]
    private static partial int XFlush(nint display);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XInternAtom(nint display, string name, int onlyIfExists);

    [LibraryImport(Library)]
    private static partial int XChangeProperty(nint display, nint window, nint property, nint type, int format, int mode, byte* data, int count);
}
