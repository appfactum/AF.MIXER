using System.Runtime.Versioning;
using SkiaSharp;

namespace AF.Mixer.Visuals;

/// <summary>OpenGL unter Linux über EGL, ohne Fenster (funktioniert unter X11 und Wayland).</summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe partial class EglContext : GraphicsCardContext
{
    private const string Library = "libEGL.so.1";
    private const uint OpenGlApi = 0x30A2;
    private const int SurfaceType = 0x3033;
    private const int PixelBufferBit = 0x1;
    private const int RenderableType = 0x3040;
    private const int OpenGlBit = 0x8;
    private const int RedSize = 0x3024;
    private const int GreenSize = 0x3023;
    private const int BlueSize = 0x3022;
    private const int AlphaSize = 0x3021;
    private const int StencilSize = 0x3026;
    private const int Width = 0x3057;
    private const int Height = 0x3056;
    private const int End = 0x3038;
    private const uint RendererName = 0x1F01;

    private IntPtr _display;
    private IntPtr _surface;
    private IntPtr _context;

    private EglContext()
    {
    }

    /// <summary>Legt den Zugang an; null ohne brauchbaren Treiber.</summary>
    public static EglContext? TryCreateForLinux()
    {
        EglContext context = new();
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

    /// <inheritdoc />
    public override void Dispose()
    {
        Graphics?.Dispose();
        if (_display == IntPtr.Zero)
        {
            return;
        }

        // Die Verbindung selbst bleibt offen: Sie gilt für das ganze Programm, auch Avalonia zeichnet darüber.
        _ = eglMakeCurrent(_display, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (_context != IntPtr.Zero)
        {
            _ = eglDestroyContext(_display, _context);
        }

        if (_surface != IntPtr.Zero)
        {
            _ = eglDestroySurface(_display, _surface);
        }

        _display = IntPtr.Zero;
    }

    private bool initialize()
    {
        _display = eglGetDisplay(IntPtr.Zero);
        if (_display == IntPtr.Zero || eglInitialize(_display, out _, out _) == 0 || eglBindAPI(OpenGlApi) == 0)
        {
            return false;
        }

        int* wanted = stackalloc int[] { SurfaceType, PixelBufferBit, RenderableType, OpenGlBit, RedSize, 8, GreenSize, 8, BlueSize, 8, AlphaSize, 8, StencilSize, 8, End };
        if (eglChooseConfig(_display, wanted, out IntPtr configuration, 1, out int count) == 0 || count == 0)
        {
            return false;
        }

        int* size = stackalloc int[] { Width, 16, Height, 16, End };
        _surface = eglCreatePbufferSurface(_display, configuration, size);
        _context = eglCreateContext(_display, configuration, IntPtr.Zero, null);
        if (_surface == IntPtr.Zero || _context == IntPtr.Zero || eglMakeCurrent(_display, _surface, _surface, _context) == 0)
        {
            return false;
        }

        delegate* unmanaged<uint, IntPtr> getString = (delegate* unmanaged<uint, IntPtr>)eglGetProcAddress("glGetString");
        Renderer = getString is null ? string.Empty : Marshal.PtrToStringUTF8(getString(RendererName)) ?? string.Empty;
        if (!IsGraphicsCard(Renderer))
        {
            return false;
        }

        using GRGlInterface? functions = GRGlInterface.CreateOpenGl(eglGetProcAddress);
        GRContext? graphics = functions is null ? null : GRContext.CreateGl(functions);
        if (graphics is null)
        {
            return false;
        }

        Graphics = graphics;
        return true;
    }

    [LibraryImport(Library)]
    private static partial IntPtr eglGetDisplay(IntPtr nativeDisplay);

    [LibraryImport(Library)]
    private static partial int eglInitialize(IntPtr display, out int major, out int minor);

    [LibraryImport(Library)]
    private static partial int eglBindAPI(uint api);

    [LibraryImport(Library)]
    private static partial int eglChooseConfig(IntPtr display, int* attributes, out IntPtr configuration, int capacity, out int count);

    [LibraryImport(Library)]
    private static partial IntPtr eglCreatePbufferSurface(IntPtr display, IntPtr configuration, int* attributes);

    [LibraryImport(Library)]
    private static partial int eglDestroySurface(IntPtr display, IntPtr surface);

    [LibraryImport(Library)]
    private static partial IntPtr eglCreateContext(IntPtr display, IntPtr configuration, IntPtr shared, int* attributes);

    [LibraryImport(Library)]
    private static partial int eglDestroyContext(IntPtr display, IntPtr context);

    [LibraryImport(Library)]
    private static partial int eglMakeCurrent(IntPtr display, IntPtr drawSurface, IntPtr readSurface, IntPtr context);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr eglGetProcAddress(string name);
}
