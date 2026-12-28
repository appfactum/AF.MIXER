using System.Runtime.Versioning;
using SkiaSharp;

namespace AF.Mixer.Visuals;

/// <summary>
/// OpenGL unter Windows ohne sichtbares Fenster: Skia zeichnet damit über die Grafikkarte. Gehört dem Thread, der es
/// anlegt. Fehlt ein brauchbarer Treiber, liefert <see cref="TryCreate"/> null, und Skia rechnet auf dem Prozessor.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed partial class OpenGlContext : IDisposable
{
    private const uint PopupWindow = 0x80000000;
    private const uint DrawToWindow = 0x4;
    private const uint SupportOpenGl = 0x20;
    private const uint RendererName = 0x1F01;
    private const uint RemoveMessage = 0x1;

    private IntPtr _window;
    private IntPtr _deviceContext;
    private IntPtr _renderingContext;

    private OpenGlContext()
    {
    }

    /// <summary>Skia-Zugang zur Grafikkarte.</summary>
    public GRContext Graphics { get; private set; } = null!;

    /// <summary>Name der Grafikkarte laut Treiber (für das Protokoll).</summary>
    public string Renderer { get; private set; } = string.Empty;

    /// <summary>Legt den Zugang an; null, wenn es keinen brauchbaren gibt.</summary>
    public static OpenGlContext? TryCreate()
    {
        OpenGlContext context = new();
        try
        {
            if (context.initialize())
            {
                return context;
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException or ArgumentException)
        {
        }

        context.Dispose();
        return null;
    }

    /// <summary>
    /// Arbeitet Fensternachrichten ab. Das verborgene Fenster gehört zu den Fenstern des Systems: Bliebe es stumm, wartete
    /// Windows bei Rundrufen (z. B. geänderte Einstellungen) auf seine Antwort.
    /// </summary>
    public static void PumpMessages()
    {
        while (PeekMessage(out NativeMessage message, IntPtr.Zero, 0, 0, RemoveMessage))
        {
            DispatchMessage(message);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Graphics?.Dispose();
        if (_renderingContext != IntPtr.Zero)
        {
            wglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
            wglDeleteContext(_renderingContext);
            _renderingContext = IntPtr.Zero;
        }

        if (_deviceContext != IntPtr.Zero)
        {
            _ = ReleaseDC(_window, _deviceContext);
            _deviceContext = IntPtr.Zero;
        }

        if (_window != IntPtr.Zero)
        {
            DestroyWindow(_window);
            _window = IntPtr.Zero;
        }
    }

    private bool initialize()
    {
        _window = CreateWindowEx(0, "STATIC", "AF.MIXER Visualizer", PopupWindow, 0, 0, 16, 16, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        _deviceContext = _window == IntPtr.Zero ? IntPtr.Zero : GetDC(_window);
        if (_deviceContext == IntPtr.Zero)
        {
            return false;
        }

        PixelFormatDescriptor format = new()
        {
            Size = (ushort)Unsafe.SizeOf<PixelFormatDescriptor>(),
            Version = 1,
            Flags = DrawToWindow | SupportOpenGl,
            ColorBits = 32,
            AlphaBits = 8,
            StencilBits = 8,
        };
        int formatIndex = ChoosePixelFormat(_deviceContext, format);
        if (formatIndex == 0 || !SetPixelFormat(_deviceContext, formatIndex, format))
        {
            return false;
        }

        _renderingContext = wglCreateContext(_deviceContext);
        if (_renderingContext == IntPtr.Zero || !wglMakeCurrent(_deviceContext, _renderingContext))
        {
            return false;
        }

        // „GDI Generic“ ist der Notbehelf von Windows ohne Treiber (OpenGL 1.1): Skia ist auf dem Prozessor schneller.
        Renderer = Marshal.PtrToStringAnsi(glGetString(RendererName)) ?? string.Empty;
        if (Renderer.Contains("GDI Generic", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        using GRGlInterface? functions = GRGlInterface.Create();
        GRContext? graphics = functions is null ? null : GRContext.CreateGl(functions);
        if (graphics is null)
        {
            return false;
        }

        Graphics = graphics;
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PixelFormatDescriptor
    {
        public ushort Size;
        public ushort Version;
        public uint Flags;
        public byte PixelType;
        public byte ColorBits;
        public byte RedBits;
        public byte RedShift;
        public byte GreenBits;
        public byte GreenShift;
        public byte BlueBits;
        public byte BlueShift;
        public byte AlphaBits;
        public byte AlphaShift;
        public byte AccumulationBits;
        public byte AccumulationRedBits;
        public byte AccumulationGreenBits;
        public byte AccumulationBlueBits;
        public byte AccumulationAlphaBits;
        public byte DepthBits;
        public byte StencilBits;
        public byte AuxiliaryBuffers;
        public byte LayerType;
        public byte Reserved;
        public uint LayerMask;
        public uint VisibleMask;
        public uint DamageMask;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        public IntPtr Window;
        public uint Identifier;
        public nuint FirstParameter;
        public nint SecondParameter;
        public uint Time;
        public int CursorX;
        public int CursorY;
        public uint Private;
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CreateWindowEx(uint extendedStyle, string className, string windowName, uint style, int left, int top, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr window, IntPtr deviceContext);

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessage(out NativeMessage message, IntPtr window, uint firstMessage, uint lastMessage, uint removal);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    private static partial IntPtr DispatchMessage(in NativeMessage message);

    [LibraryImport("gdi32.dll")]
    private static partial int ChoosePixelFormat(IntPtr deviceContext, in PixelFormatDescriptor format);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetPixelFormat(IntPtr deviceContext, int formatIndex, in PixelFormatDescriptor format);

    [LibraryImport("opengl32.dll")]
    private static partial IntPtr wglCreateContext(IntPtr deviceContext);

    [LibraryImport("opengl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool wglDeleteContext(IntPtr renderingContext);

    [LibraryImport("opengl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool wglMakeCurrent(IntPtr deviceContext, IntPtr renderingContext);

    [LibraryImport("opengl32.dll")]
    private static partial IntPtr glGetString(uint name);
}
