using System.Text;

namespace AF.Mixer.Engine.Export;

/// <summary>
/// Schreibt AIFF-Dateien (Stereo, 16 oder 24 Bit, Big-Endian) – das übliche Format auf dem Mac und in Logic.
/// Kopf und Größen werden beim Schließen eingetragen.
/// </summary>
public sealed class AiffFileWriter : IAudioSampleSink
{
    private const int HeaderSizeBytes = 54;

    private readonly FileStream _fileStream;
    private readonly PcmQuantizer _quantizer;
    private readonly byte[] _buffer = new byte[4096 * 3];
    private long _writtenFrameCount;
    private bool _isDisposed;

    /// <summary>Legt die Datei an.</summary>
    /// <param name="filePath">Ziel.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="bitsPerSample">16 oder 24.</param>
    public AiffFileWriter(string filePath, int sampleRate, int bitsPerSample)
    {
        SampleRate = sampleRate;
        _quantizer = new PcmQuantizer(bitsPerSample);
        _fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        WriteHeader();
    }

    /// <summary>Abtastrate.</summary>
    public int SampleRate { get; }

    /// <summary>Bits je Sample.</summary>
    public int BitsPerSample => _quantizer.BitsPerSample;

    /// <summary>Geschriebene Frames.</summary>
    public long WrittenFrameCount => _writtenFrameCount;

    private int BytesPerSample => BitsPerSample / 8;

    /// <inheritdoc />
    public void WriteInterleavedSamples(ReadOnlySpan<float> interleavedSamples)
    {
        int bytesPerSample = BytesPerSample;
        int samplesPerChunk = _buffer.Length / bytesPerSample;
        for (int chunkStart = 0; chunkStart < interleavedSamples.Length; chunkStart += samplesPerChunk)
        {
            int chunkLength = Math.Min(samplesPerChunk, interleavedSamples.Length - chunkStart);
            for (int sampleIndex = 0; sampleIndex < chunkLength; sampleIndex++)
            {
                int value = _quantizer.Quantize(interleavedSamples[chunkStart + sampleIndex]);
                int offset = sampleIndex * bytesPerSample;
                if (bytesPerSample == 2)
                {
                    _buffer[offset] = (byte)(value >> 8);
                    _buffer[offset + 1] = (byte)value;
                }
                else
                {
                    _buffer[offset] = (byte)(value >> 16);
                    _buffer[offset + 1] = (byte)(value >> 8);
                    _buffer[offset + 2] = (byte)value;
                }
            }

            _fileStream.Write(_buffer, 0, chunkLength * bytesPerSample);
        }

        _writtenFrameCount += interleavedSamples.Length / 2;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        long dataBytes = _writtenFrameCount * 2 * BytesPerSample;
        if (dataBytes % 2 == 1)
        {
            // Blöcke haben gerade Längen.
            _fileStream.WriteByte(0);
        }

        _fileStream.Position = 0;
        WriteHeader();
        _fileStream.Dispose();
    }

    /// <summary>Abtastrate als 80-Bit-Gleitkommazahl (IEEE 754 extended, Big-Endian), wie AIFF sie verlangt.</summary>
    public static byte[] EncodeExtended(double value)
    {
        byte[] bytes = new byte[10];
        if (value <= 0.0)
        {
            return bytes;
        }

        int exponent = (int)Math.Floor(Math.Log2(value));
        double normalized = value / Math.Pow(2.0, exponent);
        ulong mantissa = (ulong)Math.Round(normalized * Math.Pow(2.0, 63));
        if (mantissa == 0)
        {
            // Rundung über 2^64: eine Stelle weiter.
            exponent++;
            mantissa = 1UL << 63;
        }

        int biasedExponent = exponent + 16383;
        bytes[0] = (byte)((biasedExponent >> 8) & 0x7F);
        bytes[1] = (byte)biasedExponent;
        for (int byteIndex = 0; byteIndex < 8; byteIndex++)
        {
            bytes[2 + byteIndex] = (byte)(mantissa >> (56 - (8 * byteIndex)));
        }

        return bytes;
    }

    private void WriteHeader()
    {
        long dataBytes = _writtenFrameCount * 2 * BytesPerSample;
        long paddedDataBytes = dataBytes + (dataBytes % 2);
        using BinaryWriter writer = new(_fileStream, Encoding.ASCII, leaveOpen: true);
        writer.Write("FORM"u8);
        WriteBigEndian(writer, (uint)Math.Min(uint.MaxValue, HeaderSizeBytes - 8 + paddedDataBytes));
        writer.Write("AIFF"u8);
        writer.Write("COMM"u8);
        WriteBigEndian(writer, 18u);
        writer.Write((byte)0);
        writer.Write((byte)2);
        WriteBigEndian(writer, (uint)Math.Min(uint.MaxValue, _writtenFrameCount));
        writer.Write((byte)0);
        writer.Write((byte)BitsPerSample);
        writer.Write(EncodeExtended(SampleRate));
        writer.Write("SSND"u8);
        WriteBigEndian(writer, (uint)Math.Min(uint.MaxValue, 8 + dataBytes));
        WriteBigEndian(writer, 0u);
        WriteBigEndian(writer, 0u);
    }

    private static void WriteBigEndian(BinaryWriter writer, uint value)
    {
        writer.Write((byte)(value >> 24));
        writer.Write((byte)(value >> 16));
        writer.Write((byte)(value >> 8));
        writer.Write((byte)value);
    }
}
