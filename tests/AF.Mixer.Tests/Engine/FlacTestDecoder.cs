using System.Buffers.Binary;
using System.Text;

namespace AF.Mixer.Tests.Engine;

/// <summary>
/// Kleiner FLAC-Decoder nur für Tests (Stereo, feste Blockgröße, Subframes konstant/wörtlich/fest, Rice 1 und 2,
/// alle Kanalzerlegungen); prüft die CRC-16 jedes Frames. Unabhängig vom Encoder geschrieben, nach der Spezifikation.
/// </summary>
internal static class FlacTestDecoder
{
    public sealed record Result(int SampleRate, int BitsPerSample, long TotalFrames, int[] Samples, IReadOnlyList<string> Comments);

    public static Result Decode(byte[] data)
    {
        if (Encoding.ASCII.GetString(data, 0, 4) != "fLaC")
        {
            throw new InvalidDataException("no fLaC");
        }

        int position = 4;
        int sampleRate = 0;
        int bits = 0;
        long totalFrames = 0;
        List<string> comments = [];
        bool isLast = false;
        while (!isLast)
        {
            isLast = (data[position] & 0x80) != 0;
            int type = data[position] & 0x7F;
            int length = (data[position + 1] << 16) | (data[position + 2] << 8) | data[position + 3];
            int body = position + 4;
            if (type == 0)
            {
                ulong packed = BinaryPrimitives.ReadUInt64BigEndian(data.AsSpan(body + 10));
                sampleRate = (int)(packed >> 44);
                int channels = (int)((packed >> 41) & 7) + 1;
                bits = (int)((packed >> 36) & 31) + 1;
                totalFrames = (long)(packed & 0xFFFFFFFFFUL);
                if (channels != 2)
                {
                    throw new InvalidDataException("not stereo");
                }
            }
            else if (type == 4)
            {
                int offset = body;
                int vendorLength = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset));
                offset += 4 + vendorLength;
                int count = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset));
                offset += 4;
                for (int index = 0; index < count; index++)
                {
                    int commentLength = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset));
                    comments.Add(Encoding.UTF8.GetString(data, offset + 4, commentLength));
                    offset += 4 + commentLength;
                }
            }

            position = body + length;
        }

        List<int> samples = [];
        while (position < data.Length)
        {
            int frameStart = position;
            BitReader reader = new(data, position);
            if (reader.Read(14) != 0b11111111111110)
            {
                throw new InvalidDataException("sync");
            }

            reader.Read(2);
            int blockSizeCode = (int)reader.Read(4);
            int rateCode = (int)reader.Read(4);
            int assignment = (int)reader.Read(4);
            reader.Read(3);
            reader.Read(1);
            ReadUtf8(reader);
            int blockSize = blockSizeCode switch
            {
                0b0111 => (int)reader.Read(16) + 1,
                0b0110 => (int)reader.Read(8) + 1,
                >= 8 => 256 << (blockSizeCode - 8),
                _ => throw new InvalidDataException("block size code"),
            };
            if (rateCode is 0b1101 or 0b1110)
            {
                reader.Read(16);
            }
            else if (rateCode == 0b1100)
            {
                reader.Read(8);
            }

            reader.Read(8);
            int[] first = ReadSubframe(reader, blockSize, bits + (assignment is 9 ? 1 : 0));
            int[] second = ReadSubframe(reader, blockSize, bits + (assignment is 8 or 10 ? 1 : 0));
            reader.AlignToByte();
            int frameEnd = reader.Position;
            ushort expectedCrc = Crc16(data.AsSpan(frameStart, frameEnd - frameStart));
            ushort crc = (ushort)reader.Read(16);
            if (crc != expectedCrc)
            {
                throw new InvalidDataException("crc16");
            }

            for (int index = 0; index < blockSize; index++)
            {
                (int left, int right) = assignment switch
                {
                    8 => (first[index], first[index] - second[index]),
                    9 => (first[index] + second[index], second[index]),
                    10 => Midside(first[index], second[index]),
                    _ => (first[index], second[index]),
                };
                samples.Add(left);
                samples.Add(right);
            }

            position = reader.Position;
        }

        return new Result(sampleRate, bits, totalFrames, [.. samples], comments);
    }

    private static (int Left, int Right) Midside(int mid, int side)
    {
        int doubledMid = (mid << 1) | (side & 1);
        return ((doubledMid + side) >> 1, (doubledMid - side) >> 1);
    }

    private static int[] ReadSubframe(BitReader reader, int blockSize, int bits)
    {
        reader.Read(1);
        int type = (int)reader.Read(6);
        if (reader.Read(1) != 0)
        {
            throw new InvalidDataException("wasted bits");
        }

        int[] output = new int[blockSize];
        if (type == 0)
        {
            int value = reader.ReadSigned(bits);
            Array.Fill(output, value);
            return output;
        }

        if (type == 1)
        {
            for (int index = 0; index < blockSize; index++)
            {
                output[index] = reader.ReadSigned(bits);
            }

            return output;
        }

        if ((type & 0b111000) != 0b001000)
        {
            throw new InvalidDataException("subframe type");
        }

        int order = type & 7;
        for (int index = 0; index < order; index++)
        {
            output[index] = reader.ReadSigned(bits);
        }

        int method = (int)reader.Read(2);
        int parameterBits = method == 0 ? 4 : 5;
        int partitionOrder = (int)reader.Read(4);
        int partitions = 1 << partitionOrder;
        int sampleIndex = order;
        for (int partition = 0; partition < partitions; partition++)
        {
            int parameter = (int)reader.Read(parameterBits);
            int count = (blockSize >> partitionOrder) - (partition == 0 ? order : 0);
            for (int index = 0; index < count; index++)
            {
                long quotient = 0;
                while (reader.Read(1) == 0)
                {
                    quotient++;
                }

                long folded = (quotient << parameter) | (parameter > 0 ? reader.Read(parameter) : 0);
                int residual = (int)((folded >> 1) ^ -(folded & 1));
                output[sampleIndex] = residual + (order switch
                {
                    0 => 0,
                    1 => output[sampleIndex - 1],
                    2 => (2 * output[sampleIndex - 1]) - output[sampleIndex - 2],
                    3 => (3 * output[sampleIndex - 1]) - (3 * output[sampleIndex - 2]) + output[sampleIndex - 3],
                    _ => (4 * output[sampleIndex - 1]) - (6 * output[sampleIndex - 2]) + (4 * output[sampleIndex - 3]) - output[sampleIndex - 4],
                });
                sampleIndex++;
            }
        }

        return output;
    }

    private static void ReadUtf8(BitReader reader)
    {
        uint first = reader.Read(8);
        int extra = first < 0x80 ? 0 : first < 0xE0 ? 1 : first < 0xF0 ? 2 : first < 0xF8 ? 3 : first < 0xFC ? 4 : 5;
        for (int index = 0; index < extra; index++)
        {
            reader.Read(8);
        }
    }

    private static ushort Crc16(ReadOnlySpan<byte> data)
    {
        int crc = 0;
        foreach (byte value in data)
        {
            crc ^= value << 8;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0 ? ((crc << 1) ^ 0x8005) & 0xFFFF : (crc << 1) & 0xFFFF;
            }
        }

        return (ushort)crc;
    }

    private sealed class BitReader(byte[] data, int start)
    {
        private long _bitPosition = (long)start * 8;

        public int Position => (int)(_bitPosition / 8);

        public uint Read(int count)
        {
            uint value = 0;
            for (int index = 0; index < count; index++)
            {
                int bit = (data[_bitPosition >> 3] >> (7 - (int)(_bitPosition & 7))) & 1;
                value = (value << 1) | (uint)bit;
                _bitPosition++;
            }

            return value;
        }

        public int ReadSigned(int count)
        {
            uint value = Read(count);
            int shift = 32 - count;
            return shift == 0 ? (int)value : ((int)(value << shift)) >> shift;
        }

        public void AlignToByte() => _bitPosition = (_bitPosition + 7) & ~7L;
    }
}
