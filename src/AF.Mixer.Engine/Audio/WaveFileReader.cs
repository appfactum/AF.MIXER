using System.Buffers.Binary;

namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Liest WAV-Dateien (PCM 8/16/24/32 Bit, Gleitkomma 32/64 Bit, auch WAVE_FORMAT_EXTENSIBLE und RF64) in eine
/// <see cref="AudioSource"/>. Mehr als zwei Kanäle: die ersten beiden; Mono wird auf beide Seiten gelegt.
/// </summary>
public static class WaveFileReader
{
    private const ushort FormatPcm = 1;
    private const ushort FormatFloat = 3;
    private const ushort FormatExtensible = 0xFFFE;

    /// <summary>Lädt eine Datei.</summary>
    /// <exception cref="InvalidDataException">Keine lesbare WAV-Datei.</exception>
    public static AudioSource Read(string filePath)
    {
        using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        return Read(stream);
    }

    /// <summary>Liest aus einem Datenstrom.</summary>
    /// <exception cref="InvalidDataException">Keine lesbare WAV-Datei.</exception>
    public static AudioSource Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using BinaryReader reader = new(stream, System.Text.Encoding.ASCII, leaveOpen: true);
        string riffId = new(reader.ReadChars(4));
        if (riffId is not ("RIFF" or "RF64"))
        {
            throw new InvalidDataException("Not a RIFF/RF64 file.");
        }

        _ = reader.ReadUInt32();
        if (new string(reader.ReadChars(4)) != "WAVE")
        {
            throw new InvalidDataException("Not a WAVE file.");
        }

        ushort formatTag = 0;
        int channelCount = 0;
        int sampleRate = 0;
        int bitsPerSample = 0;
        long dataSize64 = -1;
        while (stream.Position + 8 <= stream.Length)
        {
            string chunkId = new(reader.ReadChars(4));
            uint chunkSize = reader.ReadUInt32();
            long chunkStart = stream.Position;
            switch (chunkId)
            {
                case "ds64":
                    _ = reader.ReadInt64();
                    dataSize64 = reader.ReadInt64();
                    break;
                case "fmt ":
                    formatTag = reader.ReadUInt16();
                    channelCount = reader.ReadUInt16();
                    sampleRate = reader.ReadInt32();
                    _ = reader.ReadInt32();
                    _ = reader.ReadUInt16();
                    bitsPerSample = reader.ReadUInt16();
                    if (formatTag == FormatExtensible && chunkSize >= 40)
                    {
                        _ = reader.ReadUInt16();
                        _ = reader.ReadUInt16();
                        _ = reader.ReadUInt32();
                        formatTag = reader.ReadUInt16();
                    }

                    break;
                case "data":
                    {
                        if (channelCount <= 0 || sampleRate <= 0 || bitsPerSample <= 0)
                        {
                            throw new InvalidDataException("Missing format chunk.");
                        }

                        long dataSize = chunkSize == uint.MaxValue && dataSize64 >= 0 ? dataSize64 : chunkSize;
                        dataSize = Math.Min(dataSize, stream.Length - chunkStart);
                        return Decode(reader, dataSize, formatTag, channelCount, sampleRate, bitsPerSample);
                    }
            }

            stream.Position = chunkStart + chunkSize + (chunkSize & 1);
        }

        throw new InvalidDataException("No data chunk.");
    }

    private static AudioSource Decode(BinaryReader reader, long dataSize, ushort formatTag, int channelCount, int sampleRate, int bitsPerSample)
    {
        int bytesPerSample = bitsPerSample / 8;
        bool isFloat = formatTag == FormatFloat;
        if (!(formatTag == FormatPcm || isFloat) || bytesPerSample is < 1 or > 8 || (isFloat && bytesPerSample is not (4 or 8)))
        {
            throw new InvalidDataException($"Unsupported WAV format {formatTag} with {bitsPerSample} bit.");
        }

        int bytesPerFrame = bytesPerSample * channelCount;
        long frameCount64 = dataSize / bytesPerFrame;
        if (frameCount64 > int.MaxValue)
        {
            throw new InvalidDataException("File too long.");
        }

        int frameCount = (int)frameCount64;
        float[] left = new float[frameCount];
        float[] right = channelCount > 1 ? new float[frameCount] : left;
        byte[] buffer = new byte[bytesPerFrame * 4096];
        int frameIndex = 0;
        while (frameIndex < frameCount)
        {
            int framesToRead = Math.Min(4096, frameCount - frameIndex);
            int bytesRead = reader.Read(buffer, 0, framesToRead * bytesPerFrame);
            int framesRead = bytesRead / bytesPerFrame;
            if (framesRead == 0)
            {
                break;
            }

            for (int frame = 0; frame < framesRead; frame++)
            {
                int frameOffset = frame * bytesPerFrame;
                left[frameIndex + frame] = DecodeSample(buffer.AsSpan(frameOffset, bytesPerSample), bytesPerSample, isFloat);
                if (channelCount > 1)
                {
                    right[frameIndex + frame] = DecodeSample(buffer.AsSpan(frameOffset + bytesPerSample, bytesPerSample), bytesPerSample, isFloat);
                }
            }

            frameIndex += framesRead;
        }

        if (frameIndex < frameCount)
        {
            Array.Resize(ref left, frameIndex);
            right = channelCount > 1 ? right[..frameIndex] : left;
        }

        return new AudioSource(left, right, sampleRate);
    }

    private static float DecodeSample(ReadOnlySpan<byte> bytes, int bytesPerSample, bool isFloat)
    {
        if (isFloat)
        {
            return bytesPerSample == 4 ? BinaryPrimitives.ReadSingleLittleEndian(bytes) : (float)BinaryPrimitives.ReadDoubleLittleEndian(bytes);
        }

        return bytesPerSample switch
        {
            1 => (bytes[0] - 128) / 128f,
            2 => BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32768f,
            3 => ((bytes[0] << 8) | (bytes[1] << 16) | (bytes[2] << 24)) / 2147483648f,
            4 => BinaryPrimitives.ReadInt32LittleEndian(bytes) / 2147483648f,
            _ => 0f,
        };
    }
}
