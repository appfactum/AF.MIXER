using System.Buffers.Binary;

namespace AF.Mixer.Engine.Export;

/// <summary>Maße eines Videos (H.264 mit AAC-Ton in einer MP4-Datei).</summary>
/// <param name="Width">Breite in Pixeln (gerade).</param>
/// <param name="Height">Höhe in Pixeln (gerade).</param>
/// <param name="FramesPerSecond">Bilder je Sekunde.</param>
public sealed record VideoFormat(int Width, int Height, int FramesPerSecond)
{
    /// <summary>Größe eines Bildes im Format NV12 in Bytes.</summary>
    public int FrameByteCount => Width * Height * 3 / 2;

    /// <summary>Datenrate des Bildes in Bit je Sekunde: reichlich, weil YouTube das Video noch einmal komprimiert.</summary>
    public int BitsPerSecond => FramesPerSecond > 30 ? 20_000_000 : 14_000_000;
}

/// <summary>Schreibt Videodateien, z. B. über Windows oder ffmpeg.</summary>
public interface IVideoEncoder
{
    /// <summary>Name für die Anzeige.</summary>
    string Name { get; }

    /// <summary>True, wenn der Encoder auf diesem Rechner arbeitet.</summary>
    bool IsAvailable { get; }

    /// <summary>Beginnt eine Videodatei.</summary>
    /// <param name="outputFilePath">Zieldatei (.mp4), wird überschrieben.</param>
    /// <param name="waveFilePath">Ton: WAV, 16 Bit, Stereo, 48 kHz (mit <see cref="WaveFileWriter"/> geschrieben).</param>
    /// <param name="format">Maße.</param>
    IVideoWriter Create(string outputFilePath, string waveFilePath, VideoFormat format);
}

/// <summary>Eine Videodatei, die gerade entsteht.</summary>
public interface IVideoWriter : IDisposable
{
    /// <summary>Hängt ein Bild an (NV12, BT.709, 16–235). Blockiert, solange der Encoder nicht nachkommt.</summary>
    void WriteFrame(ReadOnlySpan<byte> picture);

    /// <summary>Schließt die Datei ab. Ohne diesen Aufruf ist sie unbrauchbar.</summary>
    void Complete();
}

/// <summary>Rechnet Bilder in das Farbformat der Videoencoder um.</summary>
public static class VideoColors
{
    // BT.709 mit Werten von 16 bis 235, in 1/65536.
    private const int LumaRed = 11_966;
    private const int LumaGreen = 40_254;
    private const int LumaBlue = 4_064;
    private const int BlueRed = -6_596;
    private const int BlueGreen = -22_189;
    private const int BlueBlue = 28_785;
    private const int RedRed = 28_784;
    private const int RedGreen = -26_145;
    private const int RedBlue = -2_639;
    private const int LumaOffset = (16 << 16) + (1 << 15);

    // Vier Pixel teilen sich eine Farbe: Die Summe ist viermal so groß.
    private const int ChromaOffset = (128 << 18) + (1 << 17);

    /// <summary>BGRA (Zeile an Zeile) nach NV12: erst die Helligkeit, dann je 2 × 2 Pixel ein Farbwertpaar.</summary>
    public static unsafe void ToNv12(ReadOnlySpan<byte> bgra, Span<byte> nv12, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(width & 1, 0);
        ArgumentOutOfRangeException.ThrowIfNotEqual(height & 1, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(bgra.Length, width * height * 4);
        ArgumentOutOfRangeException.ThrowIfLessThan(nv12.Length, width * height * 3 / 2);
        fixed (byte* source = bgra)
        fixed (byte* target = nv12)
        {
            nint sourceAddress = (nint)source;
            nint targetAddress = (nint)target;
            Parallel.For(0, height / 2, rowPair => convertRows((byte*)sourceAddress, (byte*)targetAddress, width, height, rowPair));
        }
    }

    private static unsafe void convertRows(byte* source, byte* target, int width, int height, int rowPair)
    {
        byte* upper = source + ((long)rowPair * 2 * width * 4);
        byte* lower = upper + (width * 4);
        byte* upperLuma = target + ((long)rowPair * 2 * width);
        byte* lowerLuma = upperLuma + width;
        byte* chroma = target + ((long)width * height) + ((long)rowPair * width);
        for (int column = 0; column < width; column += 2)
        {
            int blue = 0;
            int green = 0;
            int red = 0;
            upperLuma[column] = luma(upper, ref blue, ref green, ref red);
            upperLuma[column + 1] = luma(upper + 4, ref blue, ref green, ref red);
            lowerLuma[column] = luma(lower, ref blue, ref green, ref red);
            lowerLuma[column + 1] = luma(lower + 4, ref blue, ref green, ref red);
            chroma[column] = (byte)(((BlueRed * red) + (BlueGreen * green) + (BlueBlue * blue) + ChromaOffset) >> 18);
            chroma[column + 1] = (byte)(((RedRed * red) + (RedGreen * green) + (RedBlue * blue) + ChromaOffset) >> 18);
            upper += 8;
            lower += 8;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static unsafe byte luma(byte* pixel, ref int blue, ref int green, ref int red)
    {
        blue += pixel[0];
        green += pixel[1];
        red += pixel[2];
        return (byte)(((LumaBlue * pixel[0]) + (LumaGreen * pixel[1]) + (LumaRed * pixel[2]) + LumaOffset) >> 16);
    }
}

/// <summary>Liest die Samples einer 16-Bit-Stereo-Datei, die <see cref="WaveFileWriter"/> geschrieben hat (Kopf: 44 Bytes).</summary>
public sealed class ExportedWaveReader : IDisposable
{
    /// <summary>Bytes je Frame (zwei Kanäle zu 16 Bit).</summary>
    public const int FrameByteCount = 4;

    private const int HeaderByteCount = 44;

    private readonly FileStream _file;
    private byte[] _bytes = [];

    /// <summary>Öffnet die Datei.</summary>
    /// <exception cref="InvalidDataException">Wenn die Datei nicht 16 Bit und Stereo ist.</exception>
    public ExportedWaveReader(string filePath)
    {
        _file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        Span<byte> header = stackalloc byte[HeaderByteCount];
        if (_file.ReadAtLeast(header, HeaderByteCount, throwOnEndOfStream: false) < HeaderByteCount
            || BinaryPrimitives.ReadInt16LittleEndian(header[22..]) != 2 || BinaryPrimitives.ReadInt16LittleEndian(header[34..]) != 16)
        {
            _file.Dispose();
            throw new InvalidDataException("16-bit stereo wave file expected.");
        }

        SampleRate = BinaryPrimitives.ReadInt32LittleEndian(header[24..]);
        FrameCount = (_file.Length - HeaderByteCount) / FrameByteCount;
    }

    /// <summary>Abtastrate.</summary>
    public int SampleRate { get; }

    /// <summary>Länge in Frames.</summary>
    public long FrameCount { get; }

    /// <summary>Liest rohe Samples ab einem Frame; fehlende (vor dem Anfang, nach dem Ende) sind still.</summary>
    public void Read(long firstFrame, Span<byte> target)
    {
        target.Clear();
        long skipped = Math.Max(0, -firstFrame);
        long available = Math.Min(target.Length / FrameByteCount, FrameCount - firstFrame) - skipped;
        if (available > 0)
        {
            _file.Position = HeaderByteCount + ((firstFrame + skipped) * FrameByteCount);
            _file.ReadExactly(target.Slice((int)skipped * FrameByteCount, (int)available * FrameByteCount));
        }
    }

    /// <summary>Liest Mono-Samples (−1 … 1) ab einem Frame.</summary>
    public void ReadMono(long firstFrame, Span<float> target)
    {
        int byteCount = target.Length * FrameByteCount;
        if (_bytes.Length < byteCount)
        {
            _bytes = new byte[byteCount];
        }

        Read(firstFrame, _bytes.AsSpan(0, byteCount));
        ReadOnlySpan<short> samples = MemoryMarshal.Cast<byte, short>(_bytes.AsSpan(0, byteCount));
        for (int frame = 0; frame < target.Length; frame++)
        {
            target[frame] = (samples[frame * 2] + samples[(frame * 2) + 1]) / 65_536f;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _file.Dispose();
}
