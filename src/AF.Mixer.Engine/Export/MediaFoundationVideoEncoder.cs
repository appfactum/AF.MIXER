using System.Runtime.Versioning;

namespace AF.Mixer.Engine.Export;

/// <summary>
/// Videos über Media Foundation, das zu Windows gehört (in N-Editionen erst mit dem „Media Feature Pack“): H.264 über die
/// Grafikkarte, wenn sie einen Encoder hat, sonst auf dem Prozessor, dazu AAC-Ton.
/// </summary>
public sealed partial class MediaFoundationVideoEncoder : IVideoEncoder
{
    private readonly Lazy<bool> _isAvailable = new(probe);

    /// <inheritdoc />
    public string Name => "Windows";

    /// <inheritdoc />
    public bool IsAvailable => _isAvailable.Value;

    /// <inheritdoc />
    public IVideoWriter Create(string outputFilePath, string waveFilePath, VideoFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException();
        }

        try
        {
            return new Writer(outputFilePath, waveFilePath, format, usesGraphicsCard: true);
        }
        catch (IOException exception)
        {
            // Manche Treiber melden einen Encoder und lehnen dann das Format ab.
            Model.DiagnosticsLog.Write("video encoder: " + exception.Message + ", using software");
            return new Writer(outputFilePath, waveFilePath, format, usesGraphicsCard: false);
        }
    }

    // Ein leeres Video beginnen: Nur so zeigt sich, ob beide Encoder da sind.
    private static bool probe()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        string folder = Path.Combine(Path.GetTempPath(), "afmixer-video-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(folder);
            string waveFilePath = Path.Combine(folder, "probe.wav");
            using (new WaveFileWriter(waveFilePath, 48_000, 2, WaveSampleFormat.Pcm16))
            {
            }

            using Writer writer = new(Path.Combine(folder, "probe.mp4"), waveFilePath, new VideoFormat(1_920, 1_080, 30), usesGraphicsCard: false);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException)
        {
            Model.DiagnosticsLog.Write("video encoder: " + exception.Message);
            return false;
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Temporäre Dateien bleiben liegen; das System räumt sie auf.
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private sealed unsafe class Writer : IVideoWriter
    {
        private const long TicksPerSecond = 10_000_000;
        private const int AudioBytesPerSecond = 24_000;

        // So weit läuft der Ton dem Bild voraus: Der Schreiber wartet sonst auf den Strom, der zurückliegt.
        private const double AudioLeadSeconds = 0.5;
        private const int AudioBlockFrames = 4_096;

        private readonly VideoFormat _format;
        private readonly ExportedWaveReader _audio;
        private readonly byte[] _audioBlock = new byte[AudioBlockFrames * ExportedWaveReader.FrameByteCount];
        private readonly bool _isStarted;
        private IntPtr _writer;
        private uint _videoStream;
        private uint _audioStream;
        private long _pictureCount;
        private long _audioFrame;

        public Writer(string outputFilePath, string waveFilePath, VideoFormat format, bool usesGraphicsCard)
        {
            _format = format;
            _audio = new ExportedWaveReader(waveFilePath);
            try
            {
                check(MFStartup(ApiVersion, 0), "MFStartup");
                _isStarted = true;
                open(outputFilePath, usesGraphicsCard);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void WriteFrame(ReadOnlySpan<byte> picture)
        {
            ArgumentOutOfRangeException.ThrowIfNotEqual(picture.Length, _format.FrameByteCount);
            long start = _pictureCount * TicksPerSecond / _format.FramesPerSecond;
            long end = ++_pictureCount * TicksPerSecond / _format.FramesPerSecond;
            writeAudioUntil((end / (double)TicksPerSecond) + AudioLeadSeconds);
            writeSample(_videoStream, picture, start, end - start);
        }

        public void Complete()
        {
            writeAudioUntil(_pictureCount / (double)_format.FramesPerSecond);
            check(((delegate* unmanaged<IntPtr, int>)method(_writer, 11))(_writer), "Finalize");
        }

        public void Dispose()
        {
            release(ref _writer);
            _audio.Dispose();
            if (_isStarted)
            {
                _ = MFShutdown();
            }
        }

        private void open(string outputFilePath, bool usesGraphicsCard)
        {
            IntPtr attributes = IntPtr.Zero;
            IntPtr videoOutput = IntPtr.Zero;
            IntPtr videoInput = IntPtr.Zero;
            IntPtr audioOutput = IntPtr.Zero;
            IntPtr audioInput = IntPtr.Zero;
            try
            {
                check(MFCreateAttributes(out attributes, 1), "MFCreateAttributes");
                setNumber(attributes, Keys.EnableHardwareTransforms, usesGraphicsCard ? 1u : 0u);
                check(MFCreateSinkWriterFromURL(outputFilePath, IntPtr.Zero, attributes, out _writer), "MFCreateSinkWriterFromURL");

                videoOutput = createVideoType(Keys.H264);
                setNumber(videoOutput, Keys.AverageBitrate, (uint)_format.BitsPerSecond);
                setNumber(videoOutput, Keys.Profile, 100);
                _videoStream = addStream(videoOutput, "H.264");
                audioOutput = createAudioType(Keys.Aac, AudioBytesPerSecond);
                _audioStream = addStream(audioOutput, "AAC");

                videoInput = createVideoType(Keys.Nv12);
                setNumber(videoInput, Keys.DefaultStride, (uint)_format.Width);
                setInput(_videoStream, videoInput, "NV12");
                audioInput = createAudioType(Keys.Pcm, _audio.SampleRate * ExportedWaveReader.FrameByteCount);
                setNumber(audioInput, Keys.BlockAlignment, ExportedWaveReader.FrameByteCount);
                setInput(_audioStream, audioInput, "PCM");
                check(((delegate* unmanaged<IntPtr, int>)method(_writer, 5))(_writer), "BeginWriting");
            }
            finally
            {
                release(ref attributes);
                release(ref videoOutput);
                release(ref videoInput);
                release(ref audioOutput);
                release(ref audioInput);
            }
        }

        private IntPtr createVideoType(Guid kind)
        {
            check(MFCreateMediaType(out IntPtr type), "MFCreateMediaType");
            setGuid(type, Keys.MajorType, Keys.Video);
            setGuid(type, Keys.SubType, kind);
            setPair(type, Keys.FrameSize, _format.Width, _format.Height);
            setPair(type, Keys.FrameRate, _format.FramesPerSecond, 1);
            setPair(type, Keys.PixelAspectRatio, 1, 1);
            setNumber(type, Keys.InterlaceMode, 2);

            // BT.709 mit Werten von 16 bis 235, damit Spieler die Farben nicht raten.
            setNumber(type, Keys.ColorMatrix, 1);
            setNumber(type, Keys.ColorPrimaries, 2);
            setNumber(type, Keys.TransferFunction, 5);
            setNumber(type, Keys.NominalRange, 2);
            return type;
        }

        private IntPtr createAudioType(Guid kind, int bytesPerSecond)
        {
            check(MFCreateMediaType(out IntPtr type), "MFCreateMediaType");
            setGuid(type, Keys.MajorType, Keys.Audio);
            setGuid(type, Keys.SubType, kind);
            setNumber(type, Keys.BitsPerSample, 16);
            setNumber(type, Keys.SamplesPerSecond, (uint)_audio.SampleRate);
            setNumber(type, Keys.ChannelCount, 2);
            setNumber(type, Keys.AudioBytesPerSecond, (uint)bytesPerSecond);
            return type;
        }

        private uint addStream(IntPtr type, string name)
        {
            uint stream;
            check(((delegate* unmanaged<IntPtr, IntPtr, uint*, int>)method(_writer, 3))(_writer, type, &stream), name);
            return stream;
        }

        private void setInput(uint stream, IntPtr type, string name)
            => check(((delegate* unmanaged<IntPtr, uint, IntPtr, IntPtr, int>)method(_writer, 4))(_writer, stream, type, IntPtr.Zero), name);

        private void writeAudioUntil(double seconds)
        {
            // Der Vorlauf darf das Ende der Tondatei erreichen; sie ist nie länger als das Video.
            long lastFrame = Math.Min(_audio.FrameCount, (long)(seconds * _audio.SampleRate));
            while (_audioFrame < lastFrame)
            {
                int count = (int)Math.Min(AudioBlockFrames, lastFrame - _audioFrame);
                Span<byte> block = _audioBlock.AsSpan(0, count * ExportedWaveReader.FrameByteCount);
                _audio.Read(_audioFrame, block);
                long start = _audioFrame * TicksPerSecond / _audio.SampleRate;
                _audioFrame += count;
                writeSample(_audioStream, block, start, (_audioFrame * TicksPerSecond / _audio.SampleRate) - start);
            }
        }

        private void writeSample(uint stream, ReadOnlySpan<byte> content, long start, long duration)
        {
            IntPtr sample = IntPtr.Zero;
            check(MFCreateMemoryBuffer((uint)content.Length, out IntPtr buffer), "MFCreateMemoryBuffer");
            try
            {
                byte* target;
                check(((delegate* unmanaged<IntPtr, byte**, uint*, uint*, int>)method(buffer, 3))(buffer, &target, null, null), "Lock");
                content.CopyTo(new Span<byte>(target, content.Length));
                check(((delegate* unmanaged<IntPtr, int>)method(buffer, 4))(buffer), "Unlock");
                check(((delegate* unmanaged<IntPtr, uint, int>)method(buffer, 6))(buffer, (uint)content.Length), "SetCurrentLength");
                check(MFCreateSample(out sample), "MFCreateSample");
                check(((delegate* unmanaged<IntPtr, IntPtr, int>)method(sample, 42))(sample, buffer), "AddBuffer");
                check(((delegate* unmanaged<IntPtr, long, int>)method(sample, 36))(sample, start), "SetSampleTime");
                check(((delegate* unmanaged<IntPtr, long, int>)method(sample, 38))(sample, duration), "SetSampleDuration");
                check(((delegate* unmanaged<IntPtr, uint, IntPtr, int>)method(_writer, 6))(_writer, stream, sample), "WriteSample");
            }
            finally
            {
                release(ref sample);
                release(ref buffer);
            }
        }

        private static void setNumber(IntPtr attributes, Guid key, uint value)
            => check(((delegate* unmanaged<IntPtr, Guid*, uint, int>)method(attributes, 21))(attributes, &key, value), "SetUINT32");

        private static void setPair(IntPtr attributes, Guid key, int first, int second)
            => check(((delegate* unmanaged<IntPtr, Guid*, ulong, int>)method(attributes, 22))(attributes, &key, ((ulong)(uint)first << 32) | (uint)second), "SetUINT64");

        private static void setGuid(IntPtr attributes, Guid key, Guid value)
            => check(((delegate* unmanaged<IntPtr, Guid*, Guid*, int>)method(attributes, 24))(attributes, &key, &value), "SetGUID");

        // Eintrag in der Methodentabelle eines COM-Objekts; die Nummern folgen mfobjects.h und mfreadwrite.h.
        private static void* method(IntPtr instance, int index) => (*(void***)instance)[index];

        private static void release(ref IntPtr instance)
        {
            if (instance != IntPtr.Zero)
            {
                Marshal.Release(instance);
                instance = IntPtr.Zero;
            }
        }

        private static void check(int result, string step)
        {
            if (result < 0)
            {
                throw new IOException(string.Create(CultureInfo.InvariantCulture, $"Media Foundation, {step}: 0x{result:X8}"));
            }
        }
    }

    private static class Keys
    {
        public static readonly Guid EnableHardwareTransforms = new("a634a91c-822b-41b9-a494-4de4643612b0");
        public static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        public static readonly Guid SubType = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        public static readonly Guid FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");
        public static readonly Guid FrameRate = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
        public static readonly Guid PixelAspectRatio = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
        public static readonly Guid InterlaceMode = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
        public static readonly Guid AverageBitrate = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
        public static readonly Guid Profile = new("ad76a80b-2d5c-4e0b-b375-64e520137036");
        public static readonly Guid DefaultStride = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        public static readonly Guid ColorMatrix = new("3e23d450-2c75-4d25-a00e-b91670d12327");
        public static readonly Guid ColorPrimaries = new("dbfbe4d7-0740-4ee0-8192-850ab0e21935");
        public static readonly Guid TransferFunction = new("5fb0fce9-be5c-4935-a811-ec838f8eed93");
        public static readonly Guid NominalRange = new("c21b8ee5-b956-4071-8daf-325edf5cab11");
        public static readonly Guid ChannelCount = new("37e48bf5-645e-4c5b-89de-ada9e29b696a");
        public static readonly Guid SamplesPerSecond = new("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
        public static readonly Guid AudioBytesPerSecond = new("1aab75c8-cfef-451c-ab95-ac034b8e1731");
        public static readonly Guid BlockAlignment = new("322de230-9eeb-43bd-ab7a-ff412251541d");
        public static readonly Guid BitsPerSample = new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
        public static readonly Guid Video = new("73646976-0000-0010-8000-00aa00389b71");
        public static readonly Guid Audio = new("73647561-0000-0010-8000-00aa00389b71");
        public static readonly Guid H264 = new("34363248-0000-0010-8000-00aa00389b71");
        public static readonly Guid Nv12 = new("3231564e-0000-0010-8000-00aa00389b71");
        public static readonly Guid Aac = new("00001610-0000-0010-8000-00aa00389b71");
        public static readonly Guid Pcm = new("00000001-0000-0010-8000-00aa00389b71");
    }

    private const uint ApiVersion = 0x0002_0070;

    [LibraryImport("mfplat.dll")]
    private static partial int MFStartup(uint version, uint flags);

    [LibraryImport("mfplat.dll")]
    private static partial int MFShutdown();

    [LibraryImport("mfplat.dll")]
    private static partial int MFCreateAttributes(out IntPtr attributes, uint initialSize);

    [LibraryImport("mfplat.dll")]
    private static partial int MFCreateMediaType(out IntPtr mediaType);

    [LibraryImport("mfplat.dll")]
    private static partial int MFCreateSample(out IntPtr sample);

    [LibraryImport("mfplat.dll")]
    private static partial int MFCreateMemoryBuffer(uint maximumLength, out IntPtr buffer);

    [LibraryImport("mfreadwrite.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MFCreateSinkWriterFromURL(string outputUrl, IntPtr byteStream, IntPtr attributes, out IntPtr sinkWriter);
}
