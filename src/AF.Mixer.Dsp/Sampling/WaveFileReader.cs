namespace AF.Mixer.Dsp.Sampling;

/// <summary>
/// Liest WAV-Dateien: PCM mit 8, 16, 24 oder 32 Bit, 32/64-Bit-Gleitkomma, auch im „Extensible“-Format.
/// Mehr als zwei Kanäle werden auf Stereo reduziert. Der „smpl“-Block (Grundton, Schleife) wird ausgewertet.
/// </summary>
public static class WaveFileReader
{
    private const ushort PcmFormat = 1;
    private const ushort FloatFormat = 3;
    private const ushort ExtensibleFormat = 0xFFFE;

    /// <summary>Liest eine WAV-Datei.</summary>
    public static SampleData Read(string filePath)
    {
        using FileStream fileStream = File.OpenRead(filePath);
        return Read(fileStream, Path.GetFileNameWithoutExtension(filePath));
    }

    /// <summary>Liest WAV-Daten aus einem Datenstrom.</summary>
    public static SampleData Read(Stream waveStream, string sampleName)
    {
        using BinaryReader reader = new(waveStream, System.Text.Encoding.ASCII, leaveOpen: true);
        if (ReadTag(reader) != "RIFF")
        {
            throw new InvalidDataException("Not a RIFF file.");
        }

        reader.ReadUInt32();
        if (ReadTag(reader) != "WAVE")
        {
            throw new InvalidDataException("Not a WAVE file.");
        }

        ushort formatTag = 0;
        int channelCount = 0;
        int sampleRate = 0;
        int bitsPerSample = 0;
        byte[]? audioBytes = null;
        int? rootKey = null;
        (long Start, long End)? loop = null;

        while (waveStream.Position + 8 <= waveStream.Length)
        {
            string chunkTag = ReadTag(reader);
            uint chunkSize = reader.ReadUInt32();
            long chunkEnd = waveStream.Position + chunkSize;
            switch (chunkTag)
            {
                case "fmt ":
                    formatTag = reader.ReadUInt16();
                    channelCount = reader.ReadUInt16();
                    sampleRate = reader.ReadInt32();
                    reader.ReadInt32();
                    reader.ReadUInt16();
                    bitsPerSample = reader.ReadUInt16();
                    if (formatTag == ExtensibleFormat && chunkSize >= 40)
                    {
                        reader.ReadUInt16();
                        reader.ReadUInt16();
                        reader.ReadUInt32();
                        formatTag = reader.ReadUInt16();
                    }

                    break;
                case "data":
                    audioBytes = reader.ReadBytes((int)Math.Min(chunkSize, waveStream.Length - waveStream.Position));
                    break;
                case "smpl" when chunkSize >= 36:
                    reader.ReadBytes(12);
                    rootKey = (int)reader.ReadUInt32();
                    reader.ReadBytes(12);
                    uint loopCount = reader.ReadUInt32();
                    reader.ReadUInt32();
                    if (loopCount > 0 && chunkSize >= 60)
                    {
                        reader.ReadBytes(8);
                        uint loopStart = reader.ReadUInt32();
                        uint loopEnd = reader.ReadUInt32();
                        loop = (loopStart, (long)loopEnd + 1);
                    }

                    break;
            }

            waveStream.Position = Math.Min(waveStream.Length, chunkEnd + (chunkSize & 1));
        }

        if (audioBytes is null || channelCount == 0 || sampleRate == 0)
        {
            throw new InvalidDataException("WAV file has no audio data.");
        }

        (float[] leftSamples, float[]? rightSamples) = DecodeSamples(audioBytes, formatTag, channelCount, bitsPerSample);
        return new SampleData(sampleName, leftSamples, sampleRate, rightSamples, rootKey is >= 0 and <= 127 ? rootKey : null, loop);
    }

    private static (float[] Left, float[]? Right) DecodeSamples(byte[] audioBytes, ushort formatTag, int channelCount, int bitsPerSample)
    {
        int bytesPerSample = bitsPerSample / 8;
        int frameCount = audioBytes.Length / (bytesPerSample * channelCount);
        float[] leftSamples = new float[frameCount];
        float[]? rightSamples = channelCount >= 2 ? new float[frameCount] : null;
        bool isFloat = formatTag == FloatFormat;
        if (formatTag != PcmFormat && !isFloat)
        {
            throw new InvalidDataException($"WAV format {formatTag} is not supported (only PCM and float).");
        }

        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            int frameOffset = frameIndex * bytesPerSample * channelCount;
            leftSamples[frameIndex] = DecodeSample(audioBytes, frameOffset, bitsPerSample, isFloat);
            if (rightSamples is not null)
            {
                rightSamples[frameIndex] = DecodeSample(audioBytes, frameOffset + bytesPerSample, bitsPerSample, isFloat);
            }
        }

        return (leftSamples, rightSamples);
    }

    private static float DecodeSample(byte[] audioBytes, int byteOffset, int bitsPerSample, bool isFloat)
    {
        if (isFloat)
        {
            return bitsPerSample == 64 ? (float)BitConverter.ToDouble(audioBytes, byteOffset) : BitConverter.ToSingle(audioBytes, byteOffset);
        }

        return bitsPerSample switch
        {
            8 => (audioBytes[byteOffset] - 128) / 128f,
            16 => BitConverter.ToInt16(audioBytes, byteOffset) / 32_768f,
            24 => ((audioBytes[byteOffset] << 8) | (audioBytes[byteOffset + 1] << 16) | (audioBytes[byteOffset + 2] << 24)) / 2_147_483_648f,
            32 => BitConverter.ToInt32(audioBytes, byteOffset) / 2_147_483_648f,
            _ => throw new InvalidDataException($"{bitsPerSample}-bit WAV files are not supported."),
        };
    }

    private static string ReadTag(BinaryReader reader) => new(reader.ReadChars(4));
}
