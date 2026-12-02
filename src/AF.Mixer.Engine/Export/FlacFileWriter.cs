using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace AF.Mixer.Engine.Export;

/// <summary>
/// Schreibt verlustfreie FLAC-Dateien (Stereo, 16 oder 24 Bit) ohne fremde Bibliothek: Blöcke zu 4096 Frames, je Block
/// die beste Kanalzerlegung (links/rechts, Mitte/Seite, links/Seite, Seite/rechts) und je Kanal der beste feste
/// Prädiktor (Ordnung 0–4) mit partitionierter Rice-Codierung. Dazu MD5-Prüfsumme und Vorbis-Kommentare (Titel,
/// Interpret). Die Kompression entspricht etwa „flac -2“; jeder FLAC-Decoder liest die Dateien.
/// </summary>
public sealed class FlacFileWriter : IAudioSampleSink
{
    /// <summary>Frames je Block.</summary>
    public const int BlockSize = 4096;

    private const int MaximumFixedOrder = 4;
    private const int MaximumPartitionOrder = 8;
    private const int StreamInfoOffset = 8;

    private readonly FileStream _fileStream;
    private readonly PcmQuantizer _quantizer;
    private readonly IncrementalHash _md5;
    private readonly int[] _left = new int[BlockSize];
    private readonly int[] _right = new int[BlockSize];
    private readonly int[] _mid = new int[BlockSize];
    private readonly int[] _side = new int[BlockSize];
    private readonly int[] _residual = new int[BlockSize];
    private readonly byte[] _md5Buffer = new byte[BlockSize * 2 * 3];
    private readonly BitWriter _frameWriter = new(BlockSize * 2 * 4);
    private int _bufferedFrames;
    private long _totalFrames;
    private long _frameNumber;
    private int _minimumFrameBytes = int.MaxValue;
    private int _maximumFrameBytes;
    private bool _isDisposed;

    /// <summary>Legt die Datei an.</summary>
    /// <param name="filePath">Ziel.</param>
    /// <param name="sampleRate">Abtastrate (1 Hz bis 655 350 Hz).</param>
    /// <param name="bitsPerSample">16 oder 24.</param>
    /// <param name="tags">Vorbis-Kommentare („TITLE“ → „Morgenlicht“); leere Werte werden weggelassen.</param>
    public FlacFileWriter(string filePath, int sampleRate, int bitsPerSample, IReadOnlyDictionary<string, string>? tags = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sampleRate, 655_350);
        SampleRate = sampleRate;
        _quantizer = new PcmQuantizer(bitsPerSample);

        // MD5 ist hier die vom FLAC-Format vorgeschriebene Prüfsumme der Samples, keine Sicherheitsfunktion.
#pragma warning disable CA5351
        _md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
#pragma warning restore CA5351
        _fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        _fileStream.Write("fLaC"u8);
        WriteStreamInfo(isLast: false, md5: new byte[16]);
        WriteVorbisComment(tags);
    }

    /// <summary>Abtastrate.</summary>
    public int SampleRate { get; }

    /// <summary>Bits je Sample.</summary>
    public int BitsPerSample => _quantizer.BitsPerSample;

    /// <summary>Geschriebene Frames (Sample-Paare).</summary>
    public long WrittenFrameCount => _totalFrames + _bufferedFrames;

    /// <inheritdoc />
    public void WriteInterleavedSamples(ReadOnlySpan<float> interleavedSamples)
    {
        for (int sampleIndex = 0; sampleIndex + 1 < interleavedSamples.Length; sampleIndex += 2)
        {
            _left[_bufferedFrames] = _quantizer.Quantize(interleavedSamples[sampleIndex]);
            _right[_bufferedFrames] = _quantizer.Quantize(interleavedSamples[sampleIndex + 1]);
            if (++_bufferedFrames == BlockSize)
            {
                FlushBlock();
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        if (_bufferedFrames > 0)
        {
            FlushBlock();
        }

        byte[] md5 = _md5.GetHashAndReset();
        _md5.Dispose();
        _fileStream.Position = StreamInfoOffset - 4;
        WriteStreamInfo(isLast: false, md5);
        _fileStream.Dispose();
    }

    private void FlushBlock()
    {
        int frameCount = _bufferedFrames;
        UpdateMd5(frameCount);
        for (int index = 0; index < frameCount; index++)
        {
            _side[index] = _left[index] - _right[index];
            _mid[index] = (_left[index] + _right[index]) >> 1;
        }

        int bits = BitsPerSample;
        (SubframeChoice leftChoice, long leftBits) = ChooseSubframe(_left.AsSpan(0, frameCount), bits);
        (SubframeChoice rightChoice, long rightBits) = ChooseSubframe(_right.AsSpan(0, frameCount), bits);
        (SubframeChoice midChoice, long midBits) = ChooseSubframe(_mid.AsSpan(0, frameCount), bits);
        (SubframeChoice sideChoice, long sideBits) = ChooseSubframe(_side.AsSpan(0, frameCount), bits + 1);

        // Kanalzuordnung: 1 = unabhängig, 8 = links/Seite, 9 = Seite/rechts, 10 = Mitte/Seite.
        (int assignment, long total) best = (1, leftBits + rightBits);
        if (leftBits + sideBits < best.total)
        {
            best = (8, leftBits + sideBits);
        }

        if (sideBits + rightBits < best.total)
        {
            best = (9, sideBits + rightBits);
        }

        if (midBits + sideBits < best.total)
        {
            best = (10, midBits + sideBits);
        }

        BitWriter writer = _frameWriter;
        writer.Reset();
        WriteFrameHeader(writer, frameCount, best.assignment);
        switch (best.assignment)
        {
            case 8:
                WriteSubframe(writer, _left.AsSpan(0, frameCount), bits, leftChoice);
                WriteSubframe(writer, _side.AsSpan(0, frameCount), bits + 1, sideChoice);
                break;
            case 9:
                WriteSubframe(writer, _side.AsSpan(0, frameCount), bits + 1, sideChoice);
                WriteSubframe(writer, _right.AsSpan(0, frameCount), bits, rightChoice);
                break;
            case 10:
                WriteSubframe(writer, _mid.AsSpan(0, frameCount), bits, midChoice);
                WriteSubframe(writer, _side.AsSpan(0, frameCount), bits + 1, sideChoice);
                break;
            default:
                WriteSubframe(writer, _left.AsSpan(0, frameCount), bits, leftChoice);
                WriteSubframe(writer, _right.AsSpan(0, frameCount), bits, rightChoice);
                break;
        }

        writer.AlignToByte();
        ushort crc16 = Crc16(writer.Bytes);
        writer.WriteBits(crc16, 16);
        ReadOnlySpan<byte> frameBytes = writer.Bytes;
        _fileStream.Write(frameBytes);
        _minimumFrameBytes = Math.Min(_minimumFrameBytes, frameBytes.Length);
        _maximumFrameBytes = Math.Max(_maximumFrameBytes, frameBytes.Length);

        _totalFrames += frameCount;
        _frameNumber++;
        _bufferedFrames = 0;
    }

    private void UpdateMd5(int frameCount)
    {
        // Prüfsumme über die Samples als Little-Endian, verschachtelt, mit so vielen Bytes wie nötig.
        int bytesPerSample = BitsPerSample / 8;
        int offset = 0;
        for (int index = 0; index < frameCount; index++)
        {
            WriteLittleEndian(_md5Buffer, ref offset, _left[index], bytesPerSample);
            WriteLittleEndian(_md5Buffer, ref offset, _right[index], bytesPerSample);
        }

        _md5.AppendData(_md5Buffer, 0, offset);
    }

    private static void WriteLittleEndian(byte[] buffer, ref int offset, int value, int bytes)
    {
        for (int byteIndex = 0; byteIndex < bytes; byteIndex++)
        {
            buffer[offset++] = (byte)(value >> (8 * byteIndex));
        }
    }

    private void WriteFrameHeader(BitWriter writer, int frameCount, int channelAssignment)
    {
        writer.WriteBits(0b11111111111110, 14);
        writer.WriteBits(0, 1);
        writer.WriteBits(0, 1);

        int blockSizeCode = frameCount == BlockSize ? 0b1100 : 0b0111;
        writer.WriteBits((uint)blockSizeCode, 4);
        (int sampleRateCode, int extraRateBits, int extraRateValue) = SampleRateCode(SampleRate);
        writer.WriteBits((uint)sampleRateCode, 4);
        writer.WriteBits((uint)channelAssignment, 4);
        writer.WriteBits(BitsPerSample == 16 ? 0b100u : 0b110u, 3);
        writer.WriteBits(0, 1);
        WriteUtf8Number(writer, _frameNumber);
        if (blockSizeCode == 0b0111)
        {
            writer.WriteBits((uint)(frameCount - 1), 16);
        }

        if (extraRateBits > 0)
        {
            writer.WriteBits((uint)extraRateValue, extraRateBits);
        }

        writer.WriteBits(Crc8(writer.Bytes), 8);
    }

    private static (int Code, int ExtraBits, int ExtraValue) SampleRateCode(int sampleRate) => sampleRate switch
    {
        88_200 => (0b0001, 0, 0),
        176_400 => (0b0010, 0, 0),
        192_000 => (0b0011, 0, 0),
        8_000 => (0b0100, 0, 0),
        16_000 => (0b0101, 0, 0),
        22_050 => (0b0110, 0, 0),
        24_000 => (0b0111, 0, 0),
        32_000 => (0b1000, 0, 0),
        44_100 => (0b1001, 0, 0),
        48_000 => (0b1010, 0, 0),
        96_000 => (0b1011, 0, 0),
        _ when sampleRate <= 65_535 => (0b1101, 16, sampleRate),
        _ when sampleRate % 10 == 0 && sampleRate / 10 <= 65_535 => (0b1110, 16, sampleRate / 10),
        _ => (0b0000, 0, 0),
    };

    private static void WriteUtf8Number(BitWriter writer, long value)
    {
        if (value < 0x80)
        {
            writer.WriteBits((uint)value, 8);
            return;
        }

        int byteCount = value switch
        {
            < 0x800 => 2,
            < 0x10000 => 3,
            < 0x200000 => 4,
            < 0x4000000 => 5,
            _ => 6,
        };
        int firstByteBits = 7 - byteCount;
        int shift = 6 * (byteCount - 1);
        uint leading = (uint)((0xFF00 >> byteCount) & 0xFF);
        writer.WriteBits(leading | (uint)((value >> shift) & ((1 << firstByteBits) - 1)), 8);
        for (int index = byteCount - 2; index >= 0; index--)
        {
            writer.WriteBits(0x80u | (uint)((value >> (6 * index)) & 0x3F), 8);
        }
    }

    private (SubframeChoice Choice, long Bits) ChooseSubframe(ReadOnlySpan<int> samples, int bits)
    {
        int count = samples.Length;
        bool isConstant = true;
        for (int index = 1; index < count && isConstant; index++)
        {
            isConstant = samples[index] == samples[0];
        }

        if (isConstant)
        {
            return (new SubframeChoice(SubframeKind.Constant, 0, 0, []), 8 + bits);
        }

        SubframeChoice best = new(SubframeKind.Verbatim, 0, 0, []);
        long bestBits = 8 + ((long)count * bits);
        for (int order = 0; order <= Math.Min(MaximumFixedOrder, count - 1); order++)
        {
            ComputeFixedResidual(samples, order, _residual);
            (int partitionOrder, int[] parameters, long residualBits) = ChooseRiceParameters(_residual.AsSpan(0, count), order, count);
            long totalBits = 8 + ((long)order * bits) + residualBits;
            if (totalBits < bestBits)
            {
                bestBits = totalBits;
                best = new SubframeChoice(SubframeKind.Fixed, order, partitionOrder, parameters);
            }
        }

        return (best, bestBits);
    }

    private void WriteSubframe(BitWriter writer, ReadOnlySpan<int> samples, int bits, SubframeChoice choice)
    {
        writer.WriteBits(0, 1);
        switch (choice.Kind)
        {
            case SubframeKind.Constant:
                writer.WriteBits(0b000000, 6);
                writer.WriteBits(0, 1);
                writer.WriteSignedBits(samples[0], bits);
                return;
            case SubframeKind.Verbatim:
                writer.WriteBits(0b000001, 6);
                writer.WriteBits(0, 1);
                foreach (int sample in samples)
                {
                    writer.WriteSignedBits(sample, bits);
                }

                return;
        }

        int order = choice.Order;
        writer.WriteBits((uint)(0b001000 | order), 6);
        writer.WriteBits(0, 1);
        for (int index = 0; index < order; index++)
        {
            writer.WriteSignedBits(samples[index], bits);
        }

        ComputeFixedResidual(samples, order, _residual);
        bool needsWideParameters = choice.Parameters.Any(parameter => parameter > 14);
        writer.WriteBits(needsWideParameters ? 1u : 0u, 2);
        writer.WriteBits((uint)choice.PartitionOrder, 4);
        int partitions = 1 << choice.PartitionOrder;
        int partitionSize = samples.Length >> choice.PartitionOrder;
        int sampleIndex = order;
        for (int partition = 0; partition < partitions; partition++)
        {
            int parameter = choice.Parameters[partition];
            writer.WriteBits((uint)parameter, needsWideParameters ? 5 : 4);
            int end = (partition + 1) * partitionSize;
            for (; sampleIndex < end; sampleIndex++)
            {
                writer.WriteRice(_residual[sampleIndex], parameter);
            }
        }
    }

    private static void ComputeFixedResidual(ReadOnlySpan<int> samples, int order, int[] residual)
    {
        for (int index = order; index < samples.Length; index++)
        {
            residual[index] = order switch
            {
                0 => samples[index],
                1 => samples[index] - samples[index - 1],
                2 => samples[index] - (2 * samples[index - 1]) + samples[index - 2],
                3 => samples[index] - (3 * samples[index - 1]) + (3 * samples[index - 2]) - samples[index - 3],
                _ => samples[index] - (4 * samples[index - 1]) + (6 * samples[index - 2]) - (4 * samples[index - 3]) + samples[index - 4],
            };
        }
    }

    // Beste Partitionierung und je Partition der beste Rice-Parameter. Die Summen der kleinsten Partitionen werden
    // einmal gebildet und für gröbere Stufen zusammengelegt; Länge je Partition ≈ n · (k + 1) + Summe >> k.
    private static (int PartitionOrder, int[] Parameters, long Bits) ChooseRiceParameters(ReadOnlySpan<int> residual, int order, int count)
    {
        int maximumOrder = 0;
        while (maximumOrder < MaximumPartitionOrder
               && count % (1 << (maximumOrder + 1)) == 0
               && (count >> (maximumOrder + 1)) > order)
        {
            maximumOrder++;
        }

        int finestPartitions = 1 << maximumOrder;
        int finestSize = count >> maximumOrder;
        long[] sums = new long[finestPartitions];
        int[] sizes = new int[finestPartitions];
        for (int partition = 0; partition < finestPartitions; partition++)
        {
            int start = partition == 0 ? order : partition * finestSize;
            int end = (partition + 1) * finestSize;
            long sum = 0;
            for (int index = start; index < end; index++)
            {
                sum += Fold(residual[index]);
            }

            sums[partition] = sum;
            sizes[partition] = end - start;
        }

        int bestOrder = 0;
        int[] bestParameters = [];
        long bestBits = long.MaxValue;
        for (int partitionOrder = maximumOrder; partitionOrder >= 0; partitionOrder--)
        {
            int partitions = 1 << partitionOrder;
            int[] parameters = new int[partitions];
            long bits = 2 + 4;
            bool needsWide = false;
            for (int partition = 0; partition < partitions; partition++)
            {
                (int parameter, long partitionBits) = BestParameter(sums[partition], sizes[partition]);
                parameters[partition] = parameter;
                needsWide |= parameter > 14;
                bits += partitionBits;
            }

            bits += partitions * (needsWide ? 5 : 4);
            if (bits < bestBits)
            {
                bestBits = bits;
                bestOrder = partitionOrder;
                bestParameters = parameters;
            }

            // Eine Stufe gröber: je zwei Nachbarn zusammenlegen.
            for (int partition = 0; partition < partitions / 2; partition++)
            {
                sums[partition] = sums[2 * partition] + sums[(2 * partition) + 1];
                sizes[partition] = sizes[2 * partition] + sizes[(2 * partition) + 1];
            }
        }

        return (bestOrder, bestParameters, bestBits);
    }

    private static (int Parameter, long Bits) BestParameter(long sum, int count)
    {
        if (count <= 0)
        {
            return (0, 0);
        }

        double mean = (double)sum / count;
        int estimate = mean < 1.0 ? 0 : Math.Min(30, (int)Math.Floor(Math.Log2(mean)));
        int bestParameter = estimate;
        long bestBits = long.MaxValue;
        for (int parameter = Math.Max(0, estimate - 1); parameter <= Math.Min(30, estimate + 1); parameter++)
        {
            long bits = ((long)count * (parameter + 1)) + (sum >> parameter);
            if (bits < bestBits)
            {
                bestBits = bits;
                bestParameter = parameter;
            }
        }

        return (bestParameter, bestBits);
    }

    private static long Fold(int value) => value >= 0 ? (long)value << 1 : ((-(long)value) << 1) - 1;

    private void WriteStreamInfo(bool isLast, byte[] md5)
    {
        Span<byte> block = stackalloc byte[4 + 34];
        block[0] = (byte)(isLast ? 0x80 : 0x00);
        block[1] = 0;
        block[2] = 0;
        block[3] = 34;
        BinaryPrimitives.WriteUInt16BigEndian(block[4..], BlockSize);
        BinaryPrimitives.WriteUInt16BigEndian(block[6..], BlockSize);
        int minimumFrame = _minimumFrameBytes == int.MaxValue ? 0 : _minimumFrameBytes;
        block[8] = (byte)(minimumFrame >> 16);
        block[9] = (byte)(minimumFrame >> 8);
        block[10] = (byte)minimumFrame;
        block[11] = (byte)(_maximumFrameBytes >> 16);
        block[12] = (byte)(_maximumFrameBytes >> 8);
        block[13] = (byte)_maximumFrameBytes;

        // 20 Bit Abtastrate, 3 Bit Kanäle − 1, 5 Bit Bits − 1, 36 Bit Gesamtzahl der Frames.
        ulong packed = ((ulong)SampleRate << 44) | (1UL << 41) | ((ulong)(BitsPerSample - 1) << 36) | ((ulong)_totalFrames & 0xFFFFFFFFFUL);
        BinaryPrimitives.WriteUInt64BigEndian(block[14..], packed);
        md5.AsSpan(0, 16).CopyTo(block[22..]);
        _fileStream.Write(block);
    }

    private void WriteVorbisComment(IReadOnlyDictionary<string, string>? tags)
    {
        List<byte[]> comments = [.. (tags ?? new Dictionary<string, string>())
            .Where(tag => !string.IsNullOrWhiteSpace(tag.Value))
            .Select(tag => Encoding.UTF8.GetBytes(tag.Key.ToUpperInvariant() + "=" + tag.Value.Trim()))];
        byte[] vendor = Encoding.UTF8.GetBytes("AF.MIXER");
        int length = 4 + vendor.Length + 4 + comments.Sum(comment => 4 + comment.Length);
        using MemoryStream block = new();
        block.WriteByte(0x80 | 4);
        block.WriteByte((byte)(length >> 16));
        block.WriteByte((byte)(length >> 8));
        block.WriteByte((byte)length);
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(number, vendor.Length);
        block.Write(number);
        block.Write(vendor);
        BinaryPrimitives.WriteInt32LittleEndian(number, comments.Count);
        block.Write(number);
        foreach (byte[] comment in comments)
        {
            BinaryPrimitives.WriteInt32LittleEndian(number, comment.Length);
            block.Write(number);
            block.Write(comment);
        }

        _fileStream.Write(block.ToArray());
    }

    private static byte Crc8(ReadOnlySpan<byte> data)
    {
        int crc = 0;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x80) != 0 ? ((crc << 1) ^ 0x07) & 0xFF : (crc << 1) & 0xFF;
            }
        }

        return (byte)crc;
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

    private enum SubframeKind
    {
        Constant,
        Verbatim,
        Fixed,
    }

    private sealed record SubframeChoice(SubframeKind Kind, int Order, int PartitionOrder, int[] Parameters);

    /// <summary>Schreibt Bits von links nach rechts (MSB zuerst) in einen wachsenden Puffer.</summary>
    private sealed class BitWriter(int initialCapacity)
    {
        private byte[] _buffer = new byte[initialCapacity];
        private int _length;
        private ulong _accumulator;
        private int _accumulatedBits;

        /// <summary>Bisher vollständig geschriebene Bytes.</summary>
        public ReadOnlySpan<byte> Bytes => _buffer.AsSpan(0, _length);

        public void Reset()
        {
            _length = 0;
            _accumulator = 0;
            _accumulatedBits = 0;
        }

        public void WriteBits(uint value, int count)
        {
            if (count == 0)
            {
                return;
            }

            ulong masked = count == 32 ? value : value & ((1u << count) - 1);
            _accumulator = (_accumulator << count) | masked;
            _accumulatedBits += count;
            while (_accumulatedBits >= 8)
            {
                _accumulatedBits -= 8;
                Append((byte)(_accumulator >> _accumulatedBits));
            }
        }

        public void WriteSignedBits(int value, int count) => WriteBits((uint)value, count);

        public void WriteRice(int value, int parameter)
        {
            ulong folded = (ulong)Fold(value);
            ulong quotient = folded >> parameter;
            while (quotient >= 32)
            {
                WriteBits(0, 32);
                quotient -= 32;
            }

            WriteBits(0, (int)quotient);
            WriteBits(1, 1);
            if (parameter > 0)
            {
                WriteBits((uint)(folded & ((1UL << parameter) - 1)), parameter);
            }
        }

        public void AlignToByte()
        {
            if (_accumulatedBits > 0)
            {
                WriteBits(0, 8 - _accumulatedBits);
            }
        }

        private void Append(byte value)
        {
            if (_length == _buffer.Length)
            {
                Array.Resize(ref _buffer, _buffer.Length * 2);
            }

            _buffer[_length++] = value;
        }
    }
}
