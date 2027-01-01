using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;

namespace System.Windows.Media.Imaging;

/// <summary>Farbformate unter ihren WPF-Namen.</summary>
public static class PixelFormats
{
    /// <summary>Blau, Grün, Rot, Deckkraft; Farben mit Deckkraft verrechnet.</summary>
    public static BitmapFormat Pbgra32 => new(PixelFormat.Bgra8888, AlphaFormat.Premul);

    /// <summary>Blau, Grün, Rot, Deckkraft.</summary>
    public static BitmapFormat Bgra32 => new(PixelFormat.Bgra8888, AlphaFormat.Unpremul);

    /// <summary>Blau, Grün, Rot, unbenutzt.</summary>
    public static BitmapFormat Bgr32 => new(PixelFormat.Bgra8888, AlphaFormat.Opaque);
}

/// <summary>Farbformat samt Umgang mit der Deckkraft.</summary>
public readonly record struct BitmapFormat(PixelFormat Pixels, AlphaFormat Alpha);

/// <summary>Rechteck in ganzen Bildpunkten.</summary>
public readonly record struct Int32Rect(int X, int Y, int Width, int Height);

/// <summary>Bild, das laufend neu beschrieben wird, mit den Aufrufen von WPF.</summary>
public sealed class WriteableBitmap : Avalonia.Media.Imaging.WriteableBitmap
{
    private readonly HashSet<Visual> _viewers = [];
    private ILockedFramebuffer? _framebuffer;

    /// <summary>Erzeugt das Bild.</summary>
    public WriteableBitmap(int pixelWidth, int pixelHeight, double dpiX, double dpiY, BitmapFormat format, object? palette)
        : base(new PixelSize(pixelWidth, pixelHeight), new Vector(dpiX, dpiY), format.Pixels, format.Alpha)
    {
    }

    /// <summary>Breite in Bildpunkten.</summary>
    public int PixelWidth => PixelSize.Width;

    /// <summary>Höhe in Bildpunkten.</summary>
    public int PixelHeight => PixelSize.Height;

    /// <summary>Speicher des Bildes zwischen <see cref="Lock"/> und <see cref="Unlock"/>.</summary>
    public nint BackBuffer => _framebuffer!.Address;

    /// <summary>Bytes je Zeile.</summary>
    public int BackBufferStride => _framebuffer?.RowBytes ?? PixelSize.Width * sizeof(uint);

    /// <summary>Gibt den Speicher zum Schreiben frei.</summary>
    public new void Lock() => _framebuffer = base.Lock();

    /// <summary>In WPF der geänderte Bereich; Avalonia überträgt das ganze Bild.</summary>
    public void AddDirtyRect(Int32Rect dirtyArea)
    {
    }

    /// <summary>Beendet das Schreiben.</summary>
    public void Unlock()
    {
        _framebuffer?.Dispose();
        _framebuffer = null;
        refreshViewers();
    }

    /// <summary>
    /// Merkt sich ein Element, das dieses Bild zeigt. In WPF erscheint jede Änderung des Bildes von selbst; in Avalonia
    /// muss das Element dafür neu gezeichnet werden.
    /// </summary>
    internal void ShownBy(Visual viewer) => _viewers.Add(viewer);

    // Beim Neuzeichnen meldet sich jedes Element wieder an, das das Bild dann noch zeigt.
    private void refreshViewers()
    {
        foreach (Visual viewer in _viewers)
        {
            viewer.InvalidateVisual();
        }

        _viewers.Clear();
    }

    /// <summary>Kopiert Bildpunkte in das Bild.</summary>
    public unsafe void WritePixels<TPixel>(Int32Rect area, TPixel[] pixels, int stride, int offset)
        where TPixel : unmanaged
    {
        fixed (TPixel* source = pixels)
        {
            WritePixels(area, (nint)(source + offset), pixels.Length * sizeof(TPixel), stride);
        }
    }

    /// <summary>Kopiert Bildpunkte aus dem Speicher in das Bild.</summary>
    public unsafe void WritePixels(Int32Rect area, nint source, int sourceLength, int stride)
    {
        using (ILockedFramebuffer framebuffer = base.Lock())
        {
            byte* sourceRow = (byte*)source;
            byte* targetRow = (byte*)framebuffer.Address + (area.Y * framebuffer.RowBytes) + (area.X * sizeof(uint));
            for (int rowIndex = 0; rowIndex < area.Height; rowIndex++)
            {
                Buffer.MemoryCopy(sourceRow, targetRow, framebuffer.RowBytes, area.Width * sizeof(uint));
                sourceRow += stride;
                targetRow += framebuffer.RowBytes;
            }
        }

        refreshViewers();
    }
}

/// <summary>Erzeugt feste Bilder aus Bildpunkten.</summary>
public static class BitmapExtensions
{
    extension(Avalonia.Media.Imaging.Bitmap)
    {
        /// <summary>Bild aus Bildpunkten im Speicher.</summary>
        public static unsafe Avalonia.Media.Imaging.Bitmap Create<TPixel>(int pixelWidth, int pixelHeight, double dpiX, double dpiY, BitmapFormat format, object? palette, TPixel[] pixels, int stride)
            where TPixel : unmanaged
        {
            fixed (TPixel* source = pixels)
            {
                return new Avalonia.Media.Imaging.Bitmap(format.Pixels, format.Alpha, (nint)source, new PixelSize(pixelWidth, pixelHeight), new Vector(dpiX, dpiY), stride);
            }
        }
    }
}
