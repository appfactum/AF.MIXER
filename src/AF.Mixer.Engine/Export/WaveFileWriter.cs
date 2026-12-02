using System.Buffers.Binary;
using System.Text;

namespace AF.Mixer.Engine.Export;

/// <summary>Sample-Format einer exportierten WAV-Datei.</summary>
public enum WaveSampleFormat
{
    /// <summary>24 Bit Ganzzahl – Standard für die Weiterbearbeitung und das Mastering.</summary>
    Pcm24,

    /// <summary>16 Bit Ganzzahl mit Dither – CD-Qualität, zum Verteilen.</summary>
    Pcm16,

    /// <summary>32 Bit Gleitkomma – verlustfrei, auch über 0 dBFS.</summary>
    IeeeFloat32Bit,
}

/// <summary>
/// Schreibt WAV-Dateien (Stereo) als 16/24-Bit-PCM oder 32-Bit-Gleitkomma. Bei 16 Bit wird mit dreieckförmigem
/// Rauschen (TPDF) gedithert, damit leise Ausklänge nicht verzerren. Der Kopf wird beim Schließen mit den
/// endgültigen Größen geschrieben.
/// </summary>
public sealed class WaveFileWriter : IAudioSampleSink
{
    private const short PcmFormatTag = 1;
    private const short IeeeFloatFormatTag = 3;
    private const int HeaderSizeBytes = 44;

    private readonly FileStream _fileStream;
    private readonly BinaryWriter _binaryWriter;
    private readonly byte[] _conversionBuffer = new byte[4096 * 4];
    private uint _ditherState = 0x9E3779B9;
    private long _writtenSampleCount;
    private bool _isDisposed;

    /// <summary>Legt die Datei an.</summary>
    public WaveFileWriter(string filePath, int sampleRate, int channelCount, WaveSampleFormat sampleFormat = WaveSampleFormat.IeeeFloat32Bit)
    {
        SampleRate = sampleRate;
        ChannelCount = channelCount;
        SampleFormat = sampleFormat;
        _fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        _binaryWriter = new BinaryWriter(_fileStream, Encoding.ASCII, leaveOpen: true);
        WriteHeader(dataByteCount: 0);
    }

    /// <summary>Abtastrate.</summary>
    public int SampleRate { get; }

    /// <summary>Kanäle.</summary>
    public int ChannelCount { get; }

    /// <summary>Sample-Format.</summary>
    public WaveSampleFormat SampleFormat { get; }

    /// <summary>Geschriebene Frames.</summary>
    public long WrittenFrameCount => _writtenSampleCount / ChannelCount;

    private int BytesPerSample => SampleFormat switch
    {
        WaveSampleFormat.Pcm16 => 2,
        WaveSampleFormat.Pcm24 => 3,
        _ => 4,
    };

    /// <summary>Schreibt verschachtelte Samples (L, R, L, R …).</summary>
    public void WriteInterleavedSamples(ReadOnlySpan<float> interleavedSamples)
    {
        if (SampleFormat == WaveSampleFormat.IeeeFloat32Bit)
        {
            _binaryWriter.Write(MemoryMarshal.AsBytes(interleavedSamples));
            _writtenSampleCount += interleavedSamples.Length;
            return;
        }

        int bytesPerSample = BytesPerSample;
        int samplesPerChunk = _conversionBuffer.Length / bytesPerSample;
        for (int chunkStart = 0; chunkStart < interleavedSamples.Length; chunkStart += samplesPerChunk)
        {
            int chunkLength = Math.Min(samplesPerChunk, interleavedSamples.Length - chunkStart);
            for (int sampleIndex = 0; sampleIndex < chunkLength; sampleIndex++)
            {
                double sampleValue = Math.Clamp(interleavedSamples[chunkStart + sampleIndex], -1.0f, 1.0f);
                int byteOffset = sampleIndex * bytesPerSample;
                if (SampleFormat == WaveSampleFormat.Pcm16)
                {
                    double dither = (NextDitherValue() - NextDitherValue()) / 32_768.0;
                    short pcmValue = (short)Math.Clamp(Math.Round((sampleValue + dither) * 32_767.0), short.MinValue, short.MaxValue);
                    BinaryPrimitives.WriteInt16LittleEndian(_conversionBuffer.AsSpan(byteOffset), pcmValue);
                }
                else
                {
                    int pcmValue = (int)Math.Clamp(Math.Round(sampleValue * 8_388_607.0), -8_388_608, 8_388_607);
                    _conversionBuffer[byteOffset] = (byte)pcmValue;
                    _conversionBuffer[byteOffset + 1] = (byte)(pcmValue >> 8);
                    _conversionBuffer[byteOffset + 2] = (byte)(pcmValue >> 16);
                }
            }

            _binaryWriter.Write(_conversionBuffer, 0, chunkLength * bytesPerSample);
        }

        _writtenSampleCount += interleavedSamples.Length;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _binaryWriter.Flush();
        _fileStream.Position = 0;
        WriteHeader(checked((int)(_writtenSampleCount * BytesPerSample)));
        _binaryWriter.Dispose();
        _fileStream.Dispose();
    }

    private double NextDitherValue()
    {
        // Xorshift: gleichverteilt 0..1; die Differenz zweier Werte ergibt das dreieckförmige Dither-Rauschen.
        _ditherState ^= _ditherState << 13;
        _ditherState ^= _ditherState >> 17;
        _ditherState ^= _ditherState << 5;
        return _ditherState / (double)uint.MaxValue;
    }

    private void WriteHeader(int dataByteCount)
    {
        short bitsPerSample = (short)(BytesPerSample * 8);
        short blockAlign = (short)(ChannelCount * BytesPerSample);
        _binaryWriter.Write("RIFF"u8);
        _binaryWriter.Write(HeaderSizeBytes - 8 + dataByteCount);
        _binaryWriter.Write("WAVE"u8);
        _binaryWriter.Write("fmt "u8);
        _binaryWriter.Write(16);
        _binaryWriter.Write(SampleFormat == WaveSampleFormat.IeeeFloat32Bit ? IeeeFloatFormatTag : PcmFormatTag);
        _binaryWriter.Write((short)ChannelCount);
        _binaryWriter.Write(SampleRate);
        _binaryWriter.Write(SampleRate * blockAlign);
        _binaryWriter.Write(blockAlign);
        _binaryWriter.Write(bitsPerSample);
        _binaryWriter.Write("data"u8);
        _binaryWriter.Write(dataByteCount);
    }
}
