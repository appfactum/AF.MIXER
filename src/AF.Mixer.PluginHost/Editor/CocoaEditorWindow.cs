using System.Runtime.Versioning;
using AF.Mixer.Mac;

namespace AF.Mixer.PluginHost.Editor;

/// <summary>
/// Eigenes Fenster für die Oberfläche eines Plugins unter macOS (Cocoa). Das Plugin legt seine Ansicht in die des
/// Fensters. Alles läuft im Hauptthread des Plugin-Prozesses, so verlangt es Cocoa.
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed unsafe class CocoaEditorWindow : IEditorWindow
{
    private const nint Titled = 1 << 0;
    private const nint Closable = 1 << 1;
    private const nint Miniaturizable = 1 << 2;
    private const nint Resizable = 1 << 3;
    private const nint Buffered = 2;
    private const nint AccessoryProgram = 1;
    private const int MaximumEventsPerStep = 64;

    private static readonly Dictionary<nint, CocoaEditorWindow> s_windows = [];
    private static nint s_application;
    private static nint s_delegate;

    private nint _window;
    private bool _isVisible;
    private bool _isSettingSize;
    private double _width;
    private double _height;

    private CocoaEditorWindow(nint window) => _window = window;

    /// <inheritdoc />
    /// <remarks>Die Ansicht (NSView), in die sich das Plugin einhängt.</remarks>
    public IntPtr Handle => _window == 0 ? 0 : ObjectiveC.Send(_window, "contentView");

    /// <inheritdoc />
    public event Action? CloseRequested;

    /// <inheritdoc />
    public event Action<int, int>? Resized;

    /// <summary>
    /// Meldet den Prozess bei Cocoa an – ohne Symbol im Dock. Viele Plugins setzen das schon beim Laden voraus.
    /// </summary>
    public static void PrepareProcess()
    {
        if (s_application != 0)
        {
            return;
        }

        _ = ObjectiveC.LoadFramework("AppKit");
        using ObjectiveC.Pool pool = ObjectiveC.NewPool();
        s_application = ObjectiveC.Send(ObjectiveC.Class("NSApplication"), "sharedApplication");
        _ = ObjectiveC.Send(s_application, "setActivationPolicy:", AccessoryProgram);
        _ = ObjectiveC.Send(s_application, "finishLaunching");
    }

    /// <summary>Wartet höchstens die angegebene Zeit auf Ereignisse und verteilt, was ansteht; Zeitgeber der Plugins laufen dabei mit.</summary>
    public static void Pump(int timeoutMilliseconds)
    {
        using ObjectiveC.Pool pool = ObjectiveC.NewPool();
        nint mode = ObjectiveC.Send(CoreFoundation.NewString("kCFRunLoopDefaultMode"), "autorelease");
        nint until = ((delegate* unmanaged<nint, nint, double, nint>)ObjectiveC.MessageSend)(
            ObjectiveC.Class("NSDate"), ObjectiveC.Selector("dateWithTimeIntervalSinceNow:"), timeoutMilliseconds / 1000.0);
        for (int eventNumber = 0; eventNumber < MaximumEventsPerStep; eventNumber++)
        {
            nint received = ((delegate* unmanaged<nint, nint, ulong, nint, nint, byte, nint>)ObjectiveC.MessageSend)(
                s_application, ObjectiveC.Selector("nextEventMatchingMask:untilDate:inMode:dequeue:"), ulong.MaxValue, until, mode, 1);
            if (received == 0)
            {
                return;
            }

            _ = ObjectiveC.Send(s_application, "sendEvent:", received);
            until = ObjectiveC.Send(ObjectiveC.Class("NSDate"), "distantPast");
        }
    }

    /// <summary>Erzeugt das Fenster (noch unsichtbar).</summary>
    public static CocoaEditorWindow Create(string title)
    {
        PrepareProcess();
        using ObjectiveC.Pool pool = ObjectiveC.NewPool();
        nint window = ((delegate* unmanaged<nint, nint, CocoaRectangle, nint, nint, byte, nint>)ObjectiveC.MessageSend)(
            ObjectiveC.Send(ObjectiveC.Class("NSWindow"), "alloc"), ObjectiveC.Selector("initWithContentRect:styleMask:backing:defer:"),
            new CocoaRectangle(0, 0, 640, 400), Titled | Closable | Miniaturizable, Buffered, 0);
        ObjectiveC.SendFlag(window, "setReleasedWhenClosed:", false);
        nint titleText = CoreFoundation.NewString(title);
        _ = ObjectiveC.Send(window, "setTitle:", titleText);
        CoreFoundation.Release(titleText);
        if (s_delegate == 0)
        {
            s_delegate = ObjectiveC.Send(createDelegateClass(), "new");
        }

        _ = ObjectiveC.Send(window, "setDelegate:", s_delegate);
        CocoaEditorWindow editor = new(window);
        s_windows[window] = editor;
        return editor;
    }

    /// <inheritdoc />
    public void SetResizable(bool isResizable)
        => _ = ObjectiveC.Send(_window, "setStyleMask:", Titled | Closable | Miniaturizable | (isResizable ? Resizable : 0));

    /// <inheritdoc />
    public void ShowWithClientSize(int width, int height)
    {
        SetClientSize(width, height);
        if (!_isVisible)
        {
            _isVisible = true;
            _ = ObjectiveC.Send(_window, "center");
        }

        BringToFront();
    }

    /// <inheritdoc />
    public void SetClientSize(int width, int height)
    {
        _width = Math.Max(16, width);
        _height = Math.Max(16, height);
        _isSettingSize = true;
        ((delegate* unmanaged<nint, nint, double, double, void>)ObjectiveC.MessageSend)(_window, ObjectiveC.Selector("setContentSize:"), _width, _height);
        _isSettingSize = false;
    }

    /// <inheritdoc />
    /// <remarks>macOS hängt keine Fenster fremder Prozesse ein; AF.MIXER bietet das Andocken dort nicht an.</remarks>
    public void Embed(IntPtr parent, int width, int height) => ShowWithClientSize(width, height);

    /// <inheritdoc />
    public void BringToFront()
    {
        ObjectiveC.SendFlag(s_application, "activateIgnoringOtherApps:", true);
        _ = ObjectiveC.Send(_window, "makeKeyAndOrderFront:", 0);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_window == 0)
        {
            return;
        }

        s_windows.Remove(_window);
        _ = ObjectiveC.Send(_window, "setDelegate:", 0);
        _ = ObjectiveC.Send(_window, "orderOut:", 0);
        _ = ObjectiveC.Send(_window, "close");
        ObjectiveC.Release(_window);
        _window = 0;
    }

    private static nint createDelegateClass()
    {
        nint newClass = ObjectiveC.NewClass("NSObject", "AFMixerEditorDelegate");
        ObjectiveC.AddMethod(newClass, "windowShouldClose:", (nint)(delegate* unmanaged<nint, nint, nint, byte>)&shouldClose, "c@:@");
        ObjectiveC.AddMethod(newClass, "windowDidResize:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&hasResized, "v@:@");
        ObjectiveC.Register(newClass);
        return newClass;
    }

    // Das Schließen übernimmt der Host: Erst muss sich das Plugin aushängen.
    [UnmanagedCallersOnly]
    private static byte shouldClose(nint self, nint selector, nint window)
    {
        if (s_windows.TryGetValue(window, out CocoaEditorWindow? editor))
        {
            editor.CloseRequested?.Invoke();
        }

        return 0;
    }

    [UnmanagedCallersOnly]
    private static void hasResized(nint self, nint selector, nint notification)
    {
        if (!s_windows.TryGetValue(ObjectiveC.Send(notification, "object"), out CocoaEditorWindow? editor) || editor._isSettingSize)
        {
            return;
        }

        (double width, double height) = editor.contentSize();
        if (width != editor._width || height != editor._height)
        {
            editor._width = width;
            editor._height = height;
            editor.Resized?.Invoke((int)width, (int)height);
        }
    }

    // Rechtecke kommen auf Intel-Rechnern über einen eigenen Weg zurück.
    private (double Width, double Height) contentSize()
    {
        nint view = Handle;
        CocoaRectangle frame;
        if (RuntimeInformation.ProcessArchitecture == Architecture.X64)
        {
            nint sendWithStructure = NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libobjc.A.dylib"), "objc_msgSend_stret");
            ((delegate* unmanaged<CocoaRectangle*, nint, nint, void>)sendWithStructure)(&frame, view, ObjectiveC.Selector("frame"));
        }
        else
        {
            frame = ((delegate* unmanaged<nint, nint, CocoaRectangle>)ObjectiveC.MessageSend)(view, ObjectiveC.Selector("frame"));
        }

        return (frame.Width, frame.Height);
    }
}
