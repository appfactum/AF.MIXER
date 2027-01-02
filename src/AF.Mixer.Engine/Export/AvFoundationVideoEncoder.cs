using AF.Mixer.Mac;

namespace AF.Mixer.Engine.Export;

/// <summary>Videos unter macOS über AV Foundation: H.264 mit dem Encoder des Rechners, dazu AAC-Ton.</summary>
public sealed unsafe partial class AvFoundationVideoEncoder : IVideoEncoder
{
    private const int AudioBitsPerSecond = 256_000;

    /// <inheritdoc />
    public string Name => "macOS";

    /// <inheritdoc />
    public bool IsAvailable => OperatingSystem.IsMacOS();

    /// <inheritdoc />
    public IVideoWriter Create(string outputFilePath, string waveFilePath, VideoFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        return IsAvailable ? new Writer(outputFilePath, waveFilePath, format) : throw new PlatformNotSupportedException();
    }

    /// <summary>Zeitpunkt als Bruch.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MediaTime
    {
        public long Value;
        public int Scale;
        public uint Flags;
        public long Epoch;

        public static MediaTime At(long value, int scale) => new() { Value = value, Scale = scale, Flags = 1 };
    }

    /// <summary>Tonformat (AudioStreamBasicDescription).</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct SoundFormat
    {
        public double SampleRate;
        public uint Format;
        public uint Flags;
        public uint BytesPerPacket;
        public uint FramesPerPacket;
        public uint BytesPerFrame;
        public uint ChannelCount;
        public uint BitsPerChannel;
        public uint Reserved;
    }

    private sealed class Writer : IVideoWriter
    {
        private const uint LinearPcm = 0x6C70_636D;
        private const uint Aac = 0x6161_6320;
        private const uint Nv12VideoRange = 0x3432_3076;
        private const nint StatusFailed = 3;
        private const nint StatusCompleted = 2;

        private readonly nint _library = ObjectiveC.LoadFramework("AVFoundation");
        private readonly VideoFormat _format;
        private readonly ExportedWaveReader _wave;
        private readonly byte[] _soundBlock;
        private readonly nint _writer;
        private readonly nint _picture;
        private readonly nint _sound;
        private readonly nint _adaptor;
        private readonly nint _soundFormat;
        private long _frameNumber;
        private long _soundPosition;
        private bool _isSoundFinished;
        private bool _isDisposed;

        public Writer(string outputFilePath, string waveFilePath, VideoFormat format)
        {
            _format = format;
            _wave = new ExportedWaveReader(waveFilePath);
            _soundBlock = new byte[_wave.SampleRate / 10 * ExportedWaveReader.FrameByteCount];
            File.Delete(outputFilePath);
            using ObjectiveC.Pool pool = ObjectiveC.NewPool();
            nint address = CoreFoundation.NewFileAddress(outputFilePath);
            nint error = 0;
            _writer = ObjectiveC.Send(ObjectiveC.Send(ObjectiveC.Class("AVAssetWriter"), "alloc"), "initWithURL:fileType:error:", address, constant("AVFileTypeMPEG4"), (nint)(&error));
            CoreFoundation.Release(address);
            if (_writer == 0)
            {
                _wave.Dispose();
                throw new IOException("AVAssetWriter: " + ObjectiveC.Describe(error));
            }

            ObjectiveC.SendFlag(_writer, "setShouldOptimizeForNetworkUse:", true);
            _picture = newInput(constant("AVMediaTypeVideo"), pictureSettings(format));
            _sound = newInput(constant("AVMediaTypeAudio"), soundSettings(_wave.SampleRate));
            _adaptor = ObjectiveC.Send(ObjectiveC.Send(ObjectiveC.Class("AVAssetWriterInputPixelBufferAdaptor"), "alloc"),
                "initWithAssetWriterInput:sourcePixelBufferAttributes:", _picture, 0);
            SoundFormat description = new()
            {
                SampleRate = _wave.SampleRate, Format = LinearPcm, Flags = 4 | 8, BytesPerPacket = 4, FramesPerPacket = 1, BytesPerFrame = 4, ChannelCount = 2, BitsPerChannel = 16,
            };
            nint soundFormat = 0;
            _ = CMAudioFormatDescriptionCreate(0, &description, 0, 0, 0, 0, 0, &soundFormat);
            _soundFormat = soundFormat;
            if (!ObjectiveC.Ask(_writer, "startWriting"))
            {
                string reason = errorText();
                Dispose();
                throw new IOException("AVAssetWriter: " + reason);
            }

            ((delegate* unmanaged<nint, nint, MediaTime, void>)ObjectiveC.MessageSend)(_writer, ObjectiveC.Selector("startSessionAtSourceTime:"), MediaTime.At(0, format.FramesPerSecond));
        }

        /// <inheritdoc />
        public void WriteFrame(ReadOnlySpan<byte> picture)
        {
            using ObjectiveC.Pool pool = ObjectiveC.NewPool();

            // Der Encoder verschränkt Bild und Ton: Er nimmt vom einen nur, wenn das andere Schritt hält.
            while (!ObjectiveC.Ask(_picture, "isReadyForMoreMediaData"))
            {
                throwIfFailed();
                if (!feedSound(_frameNumber + _format.FramesPerSecond))
                {
                    Thread.Sleep(1);
                }
            }

            nint buffer = 0;
            int status = CVPixelBufferCreate(0, (nuint)_format.Width, (nuint)_format.Height, Nv12VideoRange, 0, &buffer);
            if (status != 0)
            {
                throw new IOException("CVPixelBufferCreate: " + status.ToString(CultureInfo.InvariantCulture));
            }

            _ = CVPixelBufferLockBaseAddress(buffer, 0);
            int lumaBytes = _format.Width * _format.Height;
            copyPlane(picture[..lumaBytes], buffer, 0, _format.Height);
            copyPlane(picture.Slice(lumaBytes, lumaBytes / 2), buffer, 1, _format.Height / 2);
            _ = CVPixelBufferUnlockBaseAddress(buffer, 0);
            bool isWritten = ((delegate* unmanaged<nint, nint, nint, MediaTime, byte>)ObjectiveC.MessageSend)(
                _adaptor, ObjectiveC.Selector("appendPixelBuffer:withPresentationTime:"), buffer, MediaTime.At(_frameNumber, _format.FramesPerSecond)) != 0;
            CVPixelBufferRelease(buffer);
            if (!isWritten)
            {
                throw new IOException("AVAssetWriter: " + errorText());
            }

            _frameNumber++;
            _ = feedSound(_frameNumber);
        }

        /// <inheritdoc />
        public void Complete()
        {
            using ObjectiveC.Pool pool = ObjectiveC.NewPool();
            _ = ObjectiveC.Send(_picture, "markAsFinished");
            long lastSample = Math.Min(_wave.FrameCount, _frameNumber * _wave.SampleRate / _format.FramesPerSecond);
            while (_soundPosition < lastSample)
            {
                throwIfFailed();
                if (!feedSound(_frameNumber))
                {
                    Thread.Sleep(1);
                }
            }

            finishSound();

            // Die Fassung ohne Rückruf wartet, bis die Datei fertig ist.
            _ = ObjectiveC.Ask(_writer, "finishWriting");
            if (ObjectiveC.Send(_writer, "status") != StatusCompleted)
            {
                throw new IOException("AVAssetWriter: " + errorText());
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
            if (ObjectiveC.Send(_writer, "status") == 1)
            {
                _ = ObjectiveC.Send(_writer, "cancelWriting");
            }

            ObjectiveC.Release(_adaptor);
            ObjectiveC.Release(_picture);
            ObjectiveC.Release(_sound);
            ObjectiveC.Release(_writer);
            CoreFoundation.Release(_soundFormat);
            _wave.Dispose();
        }

        // Werte aus der Bibliothek selbst lesen: Ihr Inhalt ist nicht zugesichert.
        private nint constant(string name) => *(nint*)NativeLibrary.GetExport(_library, name);

        private static nint number(int value) => ObjectiveC.Send(ObjectiveC.Class("NSNumber"), "numberWithInt:", value);

        private nint dictionary(params ReadOnlySpan<(string Key, nint Value)> entries)
        {
            nint result = ObjectiveC.Send(ObjectiveC.Class("NSMutableDictionary"), "dictionary");
            foreach ((string key, nint value) in entries)
            {
                _ = ObjectiveC.Send(result, "setObject:forKey:", value, constant(key));
            }

            return result;
        }

        private nint pictureSettings(VideoFormat format) => dictionary(
            ("AVVideoCodecKey", constant("AVVideoCodecTypeH264")),
            ("AVVideoWidthKey", number(format.Width)),
            ("AVVideoHeightKey", number(format.Height)),
            ("AVVideoColorPropertiesKey", dictionary(
                ("AVVideoColorPrimariesKey", constant("AVVideoColorPrimaries_ITU_R_709_2")),
                ("AVVideoTransferFunctionKey", constant("AVVideoTransferFunction_ITU_R_709_2")),
                ("AVVideoYCbCrMatrixKey", constant("AVVideoYCbCrMatrix_ITU_R_709_2")))),
            ("AVVideoCompressionPropertiesKey", dictionary(
                ("AVVideoAverageBitRateKey", number(format.BitsPerSecond)),
                ("AVVideoExpectedSourceFrameRateKey", number(format.FramesPerSecond)),
                ("AVVideoProfileLevelKey", constant("AVVideoProfileLevelH264HighAutoLevel")))));

        private nint soundSettings(int sampleRate) => dictionary(
            ("AVFormatIDKey", number((int)Aac)),
            ("AVSampleRateKey", number(sampleRate)),
            ("AVNumberOfChannelsKey", number(2)),
            ("AVEncoderBitRateKey", number(AudioBitsPerSecond)));

        private static void copyPlane(ReadOnlySpan<byte> source, nint buffer, nuint plane, int rowCount)
        {
            byte* target = (byte*)CVPixelBufferGetBaseAddressOfPlane(buffer, plane);
            int stride = (int)CVPixelBufferGetBytesPerRowOfPlane(buffer, plane);
            int rowBytes = source.Length / rowCount;
            for (int row = 0; row < rowCount; row++)
            {
                source.Slice(row * rowBytes, rowBytes).CopyTo(new Span<byte>(target + ((long)row * stride), rowBytes));
            }
        }

        private nint newInput(nint mediaType, nint settings)
        {
            nint input = ObjectiveC.Send(ObjectiveC.Send(ObjectiveC.Class("AVAssetWriterInput"), "alloc"), "initWithMediaType:outputSettings:", mediaType, settings);
            ObjectiveC.SendFlag(input, "setExpectsMediaDataInRealTime:", false);
            _ = ObjectiveC.Send(_writer, "addInput:", input);
            return input;
        }

        // Schreibt Ton bis zu einem Bild; false, wenn nichts zu tun war oder der Encoder noch beschäftigt ist.
        private bool feedSound(long untilFrame)
        {
            long end = Math.Min(_wave.FrameCount, untilFrame * _wave.SampleRate / _format.FramesPerSecond);
            bool hasWritten = false;
            while (!_isSoundFinished && _soundPosition < end && ObjectiveC.Ask(_sound, "isReadyForMoreMediaData"))
            {
                int frameCount = (int)Math.Min(end - _soundPosition, _soundBlock.Length / ExportedWaveReader.FrameByteCount);
                Span<byte> samples = _soundBlock.AsSpan(0, frameCount * ExportedWaveReader.FrameByteCount);
                _wave.Read(_soundPosition, samples);
                appendSound(samples, frameCount);
                _soundPosition += frameCount;
                hasWritten = true;
            }

            if (_soundPosition >= _wave.FrameCount)
            {
                // Ist der Ton kürzer als das Bild, wartete der Encoder sonst endlos auf weiteren.
                finishSound();
            }

            return hasWritten;
        }

        private void finishSound()
        {
            if (!_isSoundFinished)
            {
                _isSoundFinished = true;
                _ = ObjectiveC.Send(_sound, "markAsFinished");
            }
        }

        private void appendSound(ReadOnlySpan<byte> samples, int frameCount)
        {
            nint block = 0;
            nint sampleBuffer = 0;
            const uint AssureMemoryNow = 1;
            int status = CMBlockBufferCreateWithMemoryBlock(0, 0, (nuint)samples.Length, 0, 0, 0, (nuint)samples.Length, AssureMemoryNow, &block);
            fixed (byte* source = samples)
            {
                status = status != 0 ? status : CMBlockBufferReplaceDataBytes(source, block, 0, (nuint)samples.Length);
            }

            status = status != 0 ? status
                : CMAudioSampleBufferCreateReadyWithPacketDescriptions(0, block, _soundFormat, frameCount, MediaTime.At(_soundPosition, _wave.SampleRate), 0, &sampleBuffer);
            bool isWritten = status == 0 && ObjectiveC.Ask(_sound, "appendSampleBuffer:", sampleBuffer);
            CoreFoundation.Release(sampleBuffer);
            CoreFoundation.Release(block);
            if (!isWritten)
            {
                throw new IOException("AVAssetWriter: " + errorText());
            }
        }

        private void throwIfFailed()
        {
            if (ObjectiveC.Send(_writer, "status") == StatusFailed)
            {
                throw new IOException("AVAssetWriter: " + errorText());
            }
        }

        private string errorText() => ObjectiveC.Describe(ObjectiveC.Send(_writer, "error"));
    }

    private const string CoreMedia = "/System/Library/Frameworks/CoreMedia.framework/CoreMedia";
    private const string CoreVideo = "/System/Library/Frameworks/CoreVideo.framework/CoreVideo";

    [LibraryImport(CoreVideo)]
    private static partial int CVPixelBufferCreate(nint allocator, nuint width, nuint height, uint pixelFormat, nint attributes, nint* buffer);

    [LibraryImport(CoreVideo)]
    private static partial void CVPixelBufferRelease(nint buffer);

    [LibraryImport(CoreVideo)]
    private static partial int CVPixelBufferLockBaseAddress(nint buffer, ulong flags);

    [LibraryImport(CoreVideo)]
    private static partial int CVPixelBufferUnlockBaseAddress(nint buffer, ulong flags);

    [LibraryImport(CoreVideo)]
    private static partial nint CVPixelBufferGetBaseAddressOfPlane(nint buffer, nuint plane);

    [LibraryImport(CoreVideo)]
    private static partial nuint CVPixelBufferGetBytesPerRowOfPlane(nint buffer, nuint plane);

    [LibraryImport(CoreMedia)]
    private static partial int CMAudioFormatDescriptionCreate(nint allocator, SoundFormat* format, nuint layoutSize, nint layout, nuint cookieSize, nint cookie, nint extensions, nint* description);

    [LibraryImport(CoreMedia)]
    private static partial int CMBlockBufferCreateWithMemoryBlock(nint allocator, nint memory, nuint blockLength, nint blockAllocator, nint customSource, nuint offset, nuint dataLength, uint flags, nint* block);

    [LibraryImport(CoreMedia)]
    private static partial int CMBlockBufferReplaceDataBytes(byte* source, nint block, nuint offset, nuint length);

    [LibraryImport(CoreMedia)]
    private static partial int CMAudioSampleBufferCreateReadyWithPacketDescriptions(nint allocator, nint block, nint description, nint sampleCount, MediaTime time, nint packets, nint* sampleBuffer);
}
