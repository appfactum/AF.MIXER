using System.Runtime.Versioning;
using SkiaSharp;

namespace AF.Mixer.Visuals;

/// <summary>OpenGL unter macOS über CGL, ohne Fenster.</summary>
[SupportedOSPlatform("macos")]
internal sealed unsafe partial class CglContext : GraphicsCardContext
{
    private const string Library = "/System/Library/Frameworks/OpenGL.framework/OpenGL";
    private const int Accelerated = 73;
    private const int AllowsOfflineRenderers = 96;
    private const int OpenGlProfile = 99;
    private const int CoreProfile = 0x3200;
    private const int ColorSize = 8;
    private const int AlphaSize = 11;
    private const int StencilSize = 13;
    private const uint RendererName = 0x1F01;

    private nint _context;

    private CglContext()
    {
    }

    /// <summary>Legt den Zugang an; null ohne brauchbaren Treiber.</summary>
    public static CglContext? TryCreateForMac()
    {
        CglContext context = new();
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
        if (_context != 0)
        {
            _ = CGLSetCurrentContext(0);
            _ = CGLDestroyContext(_context);
            _context = 0;
        }
    }

    private bool initialize()
    {
        int* wanted = stackalloc int[] { OpenGlProfile, CoreProfile, ColorSize, 24, AlphaSize, 8, StencilSize, 8, AllowsOfflineRenderers, AcceptsSoftwareRenderers ? 0 : Accelerated, 0 };
        if (CGLChoosePixelFormat(wanted, out nint format, out _) != 0 || format == 0)
        {
            return false;
        }

        int status = CGLCreateContext(format, 0, out _context);
        _ = CGLDestroyPixelFormat(format);
        if (status != 0 || CGLSetCurrentContext(_context) != 0)
        {
            return false;
        }

        nint library = NativeLibrary.Load(Library);
        Renderer = Marshal.PtrToStringUTF8(glGetString(RendererName)) ?? string.Empty;
        if (!IsGraphicsCard(Renderer))
        {
            return false;
        }

        using GRGlInterface? functions = GRGlInterface.CreateOpenGl(name => NativeLibrary.TryGetExport(library, name, out nint address) ? address : 0);
        GRContext? graphics = functions is null ? null : GRContext.CreateGl(functions);
        if (graphics is null)
        {
            return false;
        }

        Graphics = graphics;
        return true;
    }

    [LibraryImport(Library)]
    private static partial int CGLChoosePixelFormat(int* attributes, out nint format, out int count);

    [LibraryImport(Library)]
    private static partial int CGLDestroyPixelFormat(nint format);

    [LibraryImport(Library)]
    private static partial int CGLCreateContext(nint format, nint shared, out nint context);

    [LibraryImport(Library)]
    private static partial int CGLDestroyContext(nint context);

    [LibraryImport(Library)]
    private static partial int CGLSetCurrentContext(nint context);

    [LibraryImport(Library)]
    private static partial nint glGetString(uint name);
}
