using SkiaSharp;

namespace AF.Mixer.Visuals;

/// <summary>
/// Zeichenfläche eines Bildes: über die Grafikkarte, wenn es geht, sonst auf dem Prozessor. Das fertige Bild liegt immer
/// im Hauptspeicher (BGRA) – für die Anzeige in WPF wie für die Videodatei. Gehört dem Thread, der sie anlegt.
/// </summary>
public sealed class VisualSurface : IDisposable
{
    private const int MaximumProcessorCount = 8;
    private const int StripsPerProcessor = 5;

    private readonly OpenGlContext? _openGl;
    private readonly VisualPainter[] _painters;
    private SKSurface? _surface;
    private SKImageInfo _imageInfo;

    /// <summary>Legt die Fläche an.</summary>
    /// <param name="usesGraphicsCard">False: immer auf dem Prozessor (kleine Vorschaubilder, Tests).</param>
    /// <param name="processorCount">
    /// So viele Prozessorkerne zeichnen ohne Grafikkarte gleichzeitig; 0 = die Hälfte der vorhandenen, damit genug für die
    /// Musik bleibt.
    /// </param>
    public VisualSurface(bool usesGraphicsCard, int processorCount = 0)
    {
        if (usesGraphicsCard && OperatingSystem.IsWindows())
        {
            _openGl = OpenGlContext.TryCreate();
        }

        int painterCount = _openGl is not null ? 1
            : Math.Clamp(processorCount > 0 ? processorCount : Environment.ProcessorCount / 2, 1, MaximumProcessorCount);
        _painters = new VisualPainter[painterCount];
        for (int index = 0; index < painterCount; index++)
        {
            _painters[index] = new VisualPainter { IsOnGraphicsCard = _openGl is not null };
        }
    }

    /// <summary>True, wenn die Grafikkarte zeichnet.</summary>
    public bool IsOnGraphicsCard => _openGl is not null;

    /// <summary>Womit gezeichnet wird (für das Protokoll).</summary>
    public string Description => OperatingSystem.IsWindows() && _openGl is not null ? "OpenGL, " + _openGl.Renderer : "CPU";

    /// <summary>Arbeitet Nachrichten des verborgenen Fensters der Grafikkarte ab; zwischen zwei Bildern aufrufen.</summary>
    public void PumpMessages()
    {
        if (OperatingSystem.IsWindows() && IsOnGraphicsCard)
        {
            OpenGlContext.PumpMessages();
        }
    }

    /// <summary>Zeichnet ein Bild in einen Puffer.</summary>
    /// <param name="style">Stil.</param>
    /// <param name="scene">Inhalt.</param>
    /// <param name="pixelWidth">Breite in Pixeln.</param>
    /// <param name="pixelHeight">Höhe in Pixeln.</param>
    /// <param name="pixels">Ziel: BGRA, Zeile an Zeile, mindestens Breite × Höhe × 4 Bytes.</param>
    /// <returns>False, wenn die Fläche nicht angelegt oder gelesen werden konnte.</returns>
    public unsafe bool Render(VisualStyle style, VisualScene scene, int pixelWidth, int pixelHeight, Span<byte> pixels)
    {
        SKImageInfo output = new(pixelWidth, pixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixels.Length, output.BytesSize);
        fixed (byte* target = pixels)
        {
            if (_openGl is null)
            {
                renderOnProcessor(style, scene, output, (IntPtr)target);
                return true;
            }

            if (!OperatingSystem.IsWindows() || !ensureSurface(pixelWidth, pixelHeight))
            {
                return false;
            }

            _painters[0].Render(_surface!.Canvas, pixelWidth, pixelHeight, style, scene);
            _surface.Flush();
            return _surface.ReadPixels(output, (IntPtr)target, output.RowBytes, 0, 0);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (VisualPainter painter in _painters)
        {
            painter.Dispose();
        }

        _surface?.Dispose();
        if (OperatingSystem.IsWindows())
        {
            _openGl?.Dispose();
        }
    }

    // Die Kerne zeichnen waagerechte Streifen direkt in den Zielpuffer; was außerhalb liegt, übergeht Skia. Mehr Streifen
    // als Kerne, weil manche Streifen viel mehr Arbeit machen als andere.
    private void renderOnProcessor(VisualStyle style, VisualScene scene, SKImageInfo output, IntPtr target)
    {
        int stripCount = _painters.Length == 1 ? 1 : _painters.Length * StripsPerProcessor;
        int nextStrip = -1;
        if (_painters.Length == 1)
        {
            renderStrips(0);
            return;
        }

        Parallel.For(0, _painters.Length, new ParallelOptions { MaxDegreeOfParallelism = _painters.Length }, renderStrips);

        void renderStrips(int painterIndex)
        {
            int strip;
            while ((strip = Interlocked.Increment(ref nextStrip)) < stripCount)
            {
                renderStrip(_painters[painterIndex], strip);
            }
        }

        void renderStrip(VisualPainter painter, int strip)
        {
            int top = output.Height * strip / stripCount;
            int bottom = output.Height * (strip + 1) / stripCount;
            if (bottom <= top)
            {
                return;
            }

            using SKSurface surface = SKSurface.Create(output.WithSize(output.Width, bottom - top), target + (top * output.RowBytes), output.RowBytes);
            surface.Canvas.Translate(0f, -top);
            painter.Render(surface.Canvas, output.Width, output.Height, style, scene);
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private bool ensureSurface(int pixelWidth, int pixelHeight)
    {
        if (_surface is not null && _imageInfo.Width == pixelWidth && _imageInfo.Height == pixelHeight)
        {
            return true;
        }

        _surface?.Dispose();
        _imageInfo = new SKImageInfo(pixelWidth, pixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul);

        // Vierfache Kantenglättung, wenn die Karte sie kann.
        _surface = SKSurface.Create(_openGl!.Graphics, budgeted: true, _imageInfo, sampleCount: 4)
            ?? SKSurface.Create(_openGl.Graphics, budgeted: true, _imageInfo);
        return _surface is not null;
    }
}
