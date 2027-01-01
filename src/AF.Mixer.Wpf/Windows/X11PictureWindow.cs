using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace AF.Mixer.Wpf;

/// <summary>
/// Gegenstück zu <see cref="ThreadedPictureWindow"/> unter Linux: ein einfaches X11-Fenster mit eigener Verbindung zum
/// Fenstersystem, damit es sich bewegt, während der Hauptthread arbeitet.
/// </summary>
internal static unsafe partial class X11PictureWindow
{
    private const string Library = "libX11.so.6";
    private const int FrameMilliseconds = 16;
    private const int TrueColor = 4;
    private const int TransparentDepth = 32;
    private const int PictureFormat = 2;
    private const nuint WindowAttributeMask = (1 << 1) | (1 << 3) | (1 << 9) | (1 << 13);

    /// <summary>Zeigt das Fenster, bis es geschlossen werden soll; ohne X-Server geschieht nichts.</summary>
    public static void Run(string title, Size size, Rect ownerBounds, Action<System.Windows.Media.DrawingContext, double> paint, Func<bool> isFinished)
    {
        nint display = XOpenDisplay(null);
        if (display == 0)
        {
            return;
        }

        try
        {
            int screen = XDefaultScreen(display);
            nint root = XDefaultRootWindow(display);
            VisualInformation visual;
            if (XMatchVisualInfo(display, screen, TransparentDepth, TrueColor, &visual) == 0)
            {
                return;
            }

            double scale = readScale(display);
            PixelSize pixels = PixelSize.FromSize(size, scale);
            PixelRect area = ownerBounds is { Width: > 0.0, Height: > 0.0 } ? PixelRect.FromRect(ownerBounds, scale) : primaryMonitor(display, screen, root);
            int left = area.X + ((area.Width - pixels.Width) / 2);
            int top = area.Y + ((area.Height - pixels.Height) / 2);
            WindowAttributes attributes = new() { IsOverrideRedirect = 1, ColorMap = XCreateColormap(display, root, visual.Visual, 0) };
            nint window = XCreateWindow(display, root, left, top, (uint)pixels.Width, (uint)pixels.Height, 0, TransparentDepth, 1, visual.Visual, WindowAttributeMask, &attributes);
            _ = XStoreName(display, window, title);
            nint graphicsContext = XCreateGC(display, window, 0, 0);
            int stride = pixels.Width * 4;
            byte* bits = (byte*)NativeMemory.Alloc((nuint)(stride * pixels.Height));
            nint image = XCreateImage(display, visual.Visual, TransparentDepth, PictureFormat, 0, bits, (uint)pixels.Width, (uint)pixels.Height, 32, stride);
            try
            {
                using RenderTargetBitmap picture = new(pixels, new Vector(96.0 * scale, 96.0 * scale));
                bool isShown = false;
                while (!isFinished())
                {
                    long started = Stopwatch.GetTimestamp();
                    using (DrawingContext context = picture.CreateDrawingContext(clear: true))
                    using (System.Windows.Media.DrawingContext drawingContext = System.Windows.Media.DrawingContext.Rent(context))
                    {
                        paint(drawingContext, scale);
                    }

                    picture.CopyPixels(new PixelRect(pixels), (nint)bits, stride * pixels.Height, stride);
                    if (!isShown)
                    {
                        isShown = true;
                        _ = XMapRaised(display, window);
                    }

                    _ = XPutImage(display, window, graphicsContext, image, 0, 0, 0, 0, (uint)pixels.Width, (uint)pixels.Height);
                    _ = XSync(display, 1);
                    Thread.Sleep(Math.Max(1, FrameMilliseconds - (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds));
                }
            }
            finally
            {
                // Gibt nur die Beschreibung frei; die Bildpunkte gehören uns.
                _ = XFree(image);
                NativeMemory.Free(bits);
                _ = XFreeGC(display, graphicsContext);
                _ = XDestroyWindow(display, window);
            }
        }
        finally
        {
            _ = XCloseDisplay(display);
        }
    }

    // Dieselbe Quelle, aus der auch Avalonia die Skalierung nimmt: die Auflösung für Schriften.
    private static double readScale(nint display)
    {
        string? setting = Environment.GetEnvironmentVariable("AVALONIA_GLOBAL_SCALE_FACTOR");
        if (double.TryParse(setting, NumberStyles.Float, CultureInfo.InvariantCulture, out double chosen) && chosen > 0.0)
        {
            return chosen;
        }

        string? resolution = Marshal.PtrToStringUTF8(XGetDefault(display, "Xft", "dpi"));
        return double.TryParse(resolution, NumberStyles.Float, CultureInfo.InvariantCulture, out double dotsPerInch) && dotsPerInch > 0.0
            ? dotsPerInch / 96.0
            : 1.0;
    }

    private static PixelRect primaryMonitor(nint display, int screen, nint root)
    {
        try
        {
            int count;
            Monitor* monitors = XRRGetMonitors(display, root, 1, &count);
            if (monitors is not null)
            {
                PixelRect bounds = default;
                for (int index = 0; index < count; index++)
                {
                    if (index == 0 || monitors[index].IsPrimary != 0)
                    {
                        bounds = new PixelRect(monitors[index].X, monitors[index].Y, monitors[index].Width, monitors[index].Height);
                    }
                }

                XRRFreeMonitors(monitors);
                if (bounds.Width > 0)
                {
                    return bounds;
                }
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // Dann die ganze Fläche.
        }

        return new PixelRect(0, 0, XDisplayWidth(display, screen), XDisplayHeight(display, screen));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct VisualInformation
    {
        public nint Visual;
        public nuint Identifier;
        public int Screen;
        public int Depth;
        public int Class;
        public nuint RedMask;
        public nuint GreenMask;
        public nuint BlueMask;
        public int ColorMapSize;
        public int BitsPerColor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowAttributes
    {
        public nint BackgroundPixmap;
        public nuint BackgroundPixel;
        public nint BorderPixmap;
        public nuint BorderPixel;
        public int BitGravity;
        public int WindowGravity;
        public int BackingStore;
        public nuint BackingPlanes;
        public nuint BackingPixel;
        public int SavesUnder;
        public nint EventMask;
        public nint BlockedEventMask;
        public int IsOverrideRedirect;
        public nint ColorMap;
        public nint Cursor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Monitor
    {
        public nint Name;
        public int IsPrimary;
        public int IsAutomatic;
        public int OutputCount;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int WidthMillimeters;
        public int HeightMillimeters;
        public nint Outputs;
    }

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XOpenDisplay(string? name);

    [LibraryImport(Library)]
    private static partial int XCloseDisplay(nint display);

    [LibraryImport(Library)]
    private static partial int XDefaultScreen(nint display);

    [LibraryImport(Library)]
    private static partial nint XDefaultRootWindow(nint display);

    [LibraryImport(Library)]
    private static partial int XDisplayWidth(nint display, int screen);

    [LibraryImport(Library)]
    private static partial int XDisplayHeight(nint display, int screen);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint XGetDefault(nint display, string program, string option);

    [LibraryImport(Library)]
    private static partial int XMatchVisualInfo(nint display, int screen, int depth, int visualClass, VisualInformation* information);

    [LibraryImport(Library)]
    private static partial nint XCreateColormap(nint display, nint window, nint visual, int allocation);

    [LibraryImport(Library)]
    private static partial nint XCreateWindow(nint display, nint parent, int left, int top, uint width, uint height, uint borderWidth, int depth, uint windowClass,
        nint visual, nuint attributeMask, WindowAttributes* attributes);

    [LibraryImport(Library)]
    private static partial int XDestroyWindow(nint display, nint window);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int XStoreName(nint display, nint window, string name);

    [LibraryImport(Library)]
    private static partial int XMapRaised(nint display, nint window);

    [LibraryImport(Library)]
    private static partial nint XCreateGC(nint display, nint drawable, nuint valueMask, nint values);

    [LibraryImport(Library)]
    private static partial int XFreeGC(nint display, nint graphicsContext);

    [LibraryImport(Library)]
    private static partial nint XCreateImage(nint display, nint visual, uint depth, int format, int offset, byte* data, uint width, uint height, int bitmapPad, int bytesPerLine);

    [LibraryImport(Library)]
    private static partial int XPutImage(nint display, nint drawable, nint graphicsContext, nint image, int sourceX, int sourceY, int targetX, int targetY, uint width, uint height);

    [LibraryImport(Library)]
    private static partial int XSync(nint display, int discardsEvents);

    [LibraryImport(Library)]
    private static partial int XFree(nint data);

    [LibraryImport("libXrandr.so.2")]
    private static partial Monitor* XRRGetMonitors(nint display, nint window, int onlyActive, int* count);

    [LibraryImport("libXrandr.so.2")]
    private static partial void XRRFreeMonitors(Monitor* monitors);
}
