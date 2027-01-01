using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace AF.Mixer.Wpf;

/// <summary>
/// Kleines Fenster ohne Rahmen, das in seinem eigenen Thread immer neu gezeichnet wird – auch wenn der Hauptthread
/// beschäftigt ist. Avalonia kennt nur einen Oberflächen-Thread; deshalb ist das Fenster ein einfaches Windows-Fenster,
/// gemalt wird trotzdem mit Avalonia (in ein Bild). Unter Linux übernimmt <see cref="X11PictureWindow"/>.
/// </summary>
public static partial class ThreadedPictureWindow
{
    private const int FrameMilliseconds = 16;
    private const uint PopupStyle = 0x8000_0000;
    private const uint ExtendedStyle = 0x0008_0000 | 0x0000_0080 | 0x0800_0000 | 0x0000_0008;
    private const uint NoActivateNoSize = 0x0001 | 0x0010 | 0x0040;

    /// <summary>Zeigt das Fenster und zeichnet, bis es geschlossen werden soll (blockiert den aufrufenden Thread).</summary>
    /// <param name="title">Titel (für Bildschirmleser).</param>
    /// <param name="size">Größe in geräteunabhängigen Einheiten.</param>
    /// <param name="ownerBounds">Darüber wird zentriert (geräteunabhängig); leer = Mitte des Hauptbildschirms.</param>
    /// <param name="paint">Zeichnet ein Bild; erhält die Skalierung des Bildschirms.</param>
    /// <param name="isFinished">True: Fenster schließen.</param>
    public static void Run(string title, Size size, Rect ownerBounds, Action<System.Windows.Media.DrawingContext, double> paint, Func<bool> isFinished)
    {
        ArgumentNullException.ThrowIfNull(paint);
        ArgumentNullException.ThrowIfNull(isFinished);
        if (OperatingSystem.IsMacOS())
        {
            // macOS erlaubt Fenster nur im Hauptthread, und der ist hier gerade beschäftigt.
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            X11PictureWindow.Run(title, size, ownerBounds, paint, isFinished);
            return;
        }

        nint window = CreateWindowExW(ExtendedStyle, "Static", title, PopupStyle, 0, 0, 1, 1, 0, 0, 0, 0);
        if (window == 0)
        {
            return;
        }

        nint memoryContext = CreateCompatibleDC(0);
        nint section = 0;
        try
        {
            double scale = GetDpiForWindow(window) / 96.0;
            PixelSize pixels = PixelSize.FromSize(size, scale);
            BitmapHeader header = new() { Size = 40, Width = pixels.Width, Height = -pixels.Height, Planes = 1, BitsPerPixel = 32 };
            section = CreateDIBSection(memoryContext, in header, 0, out nint bits, 0, 0);
            if (section == 0)
            {
                return;
            }

            nint previous = SelectObject(memoryContext, section);
            (int left, int top) = ownerBounds is { Width: > 0.0, Height: > 0.0 }
                ? ((int)((ownerBounds.X * scale) + (((ownerBounds.Width * scale) - pixels.Width) / 2.0)),
                    (int)((ownerBounds.Y * scale) + (((ownerBounds.Height * scale) - pixels.Height) / 2.0)))
                : ((GetSystemMetrics(0) - pixels.Width) / 2, (GetSystemMetrics(1) - pixels.Height) / 2);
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

                picture.CopyPixels(new PixelRect(pixels), bits, pixels.Width * pixels.Height * 4, pixels.Width * 4);
                NativePoint position = new() { X = left, Y = top };
                NativeSize extent = new() { Width = pixels.Width, Height = pixels.Height };
                NativePoint source = default;
                BlendFunction blend = new() { SourceConstantAlpha = 255, AlphaFormat = 1 };
                _ = UpdateLayeredWindow(window, 0, in position, in extent, memoryContext, in source, 0, in blend, 2);
                if (!isShown)
                {
                    isShown = true;
                    _ = SetWindowPos(window, -1, left, top, 0, 0, NoActivateNoSize);
                }

                while (PeekMessageW(out NativeMessage message, 0, 0, 0, 1) != 0)
                {
                    DispatchMessageW(in message);
                }

                int rest = FrameMilliseconds - (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                Thread.Sleep(Math.Max(1, rest));
            }

            SelectObject(memoryContext, previous);
        }
        finally
        {
            _ = DestroyWindow(window);
            if (section != 0)
            {
                _ = DeleteObject(section);
            }

            _ = DeleteDC(memoryContext);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOperation;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitsPerPixel;
        public int Compression;
        public int ImageSize;
        public int HorizontalResolution;
        public int VerticalResolution;
        public int UsedColors;
        public int ImportantColors;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        public nint Window;
        public uint Message;
        public nint WordParameter;
        public nint LongParameter;
        public uint Time;
        public NativePoint Position;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowExW(uint extendedStyle, string className, string windowName, uint style, int left, int top, int width, int height,
        nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll")]
    private static partial int DestroyWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowPos(nint window, nint insertAfter, int left, int top, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int UpdateLayeredWindow(nint window, nint screenContext, in NativePoint position, in NativeSize size, nint sourceContext,
        in NativePoint source, uint colorKey, in BlendFunction blend, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int PeekMessageW(out NativeMessage message, nint window, uint first, uint last, uint remove);

    [LibraryImport("user32.dll")]
    private static partial nint DispatchMessageW(in NativeMessage message);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateCompatibleDC(nint context);

    [LibraryImport("gdi32.dll")]
    private static partial int DeleteDC(nint context);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateDIBSection(nint context, in BitmapHeader header, uint usage, out nint bits, nint section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial nint SelectObject(nint context, nint graphicsObject);

    [LibraryImport("gdi32.dll")]
    private static partial int DeleteObject(nint graphicsObject);
}
