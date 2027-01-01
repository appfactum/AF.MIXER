using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;

namespace AF.Mixer.Audio.Linux;

/// <summary>
/// Liest und schreibt Tondateien mit libsndfile, die jeder Linux-Desktop mitbringt: FLAC, AIFF, Ogg, Opus und – ab
/// Fassung 1.1 – MP3. Was sie nicht liest (M4A, WMA), übernimmt ein installiertes ffmpeg.
/// </summary>
public sealed unsafe partial class SoundFile : IAudioEncoder
{
    private const string Library = "libsndfile.so.1";
    private const int ReadMode = 0x10;
    private const int WriteMode = 0x20;
    private const int Mp3Format = 0x230000 | 0x0082;
    private const int SetCompressionLevel = 0x1301;
    private const int SetBitrateMode = 0x1305;
    private const int ConstantBitrate = 0;
    private const int TitleText = 1;
    private const int ArtistText = 4;
    private const int BlockFrames = 16_384;

    // Grenzen, zwischen denen libsndfile die Kompressionsstufe 0 … 1 auf die Bitrate von LAME abbildet.
    private const double HighestBitrate = 320.0;
    private const double LowestBitrate = 32.0;

    private readonly Lazy<bool> _canWriteMp3 = new(probeMp3);

    /// <inheritdoc />
    public string Name => "libsndfile";

    /// <summary>Liest eine Datei ganz in den Speicher (mehr als zwei Kanäle: nur die ersten beiden).</summary>
    /// <exception cref="InvalidDataException">Weder libsndfile noch ffmpeg können sie lesen.</exception>
    public static AudioSource Decode(string filePath)
    {
        string error;
        try
        {
            FileInformation information = default;
            IntPtr file = sf_open(filePath, ReadMode, &information);
            if (file != IntPtr.Zero)
            {
                try
                {
                    return read(file, information);
                }
                finally
                {
                    _ = sf_close(file);
                }
            }

            error = PulseConnection.Text(sf_strerror(IntPtr.Zero));
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            error = "libsndfile: not installed";
        }

        return decodeWithFfmpeg(filePath, error);
    }

    /// <inheritdoc />
    public bool CanEncode(AudioExportFormat format) => format == AudioExportFormat.Mp3 && _canWriteMp3.Value;

    /// <inheritdoc />
    public void Encode(string sourceWaveFilePath, string outputFilePath, AudioExportOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Format != AudioExportFormat.Mp3)
        {
            throw new NotSupportedException($"libsndfile is not used for {options.Format}.");
        }

        FileInformation sourceInformation = default;
        IntPtr source = sf_open(sourceWaveFilePath, ReadMode, &sourceInformation);
        if (source == IntPtr.Zero)
        {
            throw new IOException("libsndfile: " + PulseConnection.Text(sf_strerror(IntPtr.Zero)));
        }

        FileInformation targetInformation = new() { SampleRate = sourceInformation.SampleRate, ChannelCount = sourceInformation.ChannelCount, Format = Mp3Format };
        IntPtr target = sf_open(outputFilePath, WriteMode, &targetInformation);
        if (target == IntPtr.Zero)
        {
            _ = sf_close(source);
            throw new IOException("libsndfile: " + PulseConnection.Text(sf_strerror(IntPtr.Zero)));
        }

        try
        {
            int bitrateMode = ConstantBitrate;
            _ = sf_command(target, SetBitrateMode, &bitrateMode, sizeof(int));
            double compression = (HighestBitrate - Math.Clamp(options.BitrateKilobitsPerSecond, LowestBitrate, HighestBitrate)) / (HighestBitrate - LowestBitrate);
            _ = sf_command(target, SetCompressionLevel, &compression, sizeof(double));
            setText(target, TitleText, options.Title);
            setText(target, ArtistText, options.Artist);
            float[] block = new float[BlockFrames * sourceInformation.ChannelCount];
            fixed (float* samples = block)
            {
                long frameCount;
                while ((frameCount = sf_readf_float(source, samples, BlockFrames)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (sf_writef_float(target, samples, frameCount) != frameCount)
                    {
                        throw new IOException("libsndfile: " + PulseConnection.Text(sf_strerror(target)));
                    }
                }
            }
        }
        finally
        {
            _ = sf_close(target);
            _ = sf_close(source);
        }
    }

    private static void setText(IntPtr file, int kind, string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            _ = sf_set_string(file, kind, text.Trim());
        }
    }

    private static AudioSource read(IntPtr file, in FileInformation information)
    {
        int channelCount = information.ChannelCount;
        float[] left = new float[Math.Max(0, information.FrameCount is > 0 and < int.MaxValue ? (int)information.FrameCount : 0)];
        float[] right = channelCount > 1 ? new float[left.Length] : left;
        float[] block = new float[BlockFrames * channelCount];
        int position = 0;
        fixed (float* samples = block)
        {
            long readFrames;
            while ((readFrames = sf_readf_float(file, samples, BlockFrames)) > 0)
            {
                int frameCount = (int)readFrames;
                if (position + frameCount > left.Length)
                {
                    // Angekündigte Länge fehlt oder stimmt nicht (manche MP3): wachsen.
                    int length = Math.Max(position + frameCount, left.Length * 2);
                    bool isMono = ReferenceEquals(left, right);
                    Array.Resize(ref left, length);
                    if (isMono)
                    {
                        right = left;
                    }
                    else
                    {
                        Array.Resize(ref right, length);
                    }
                }

                for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
                {
                    left[position + frameIndex] = samples[frameIndex * channelCount];
                    right[position + frameIndex] = samples[(frameIndex * channelCount) + (channelCount > 1 ? 1 : 0)];
                }

                position += frameCount;
            }
        }

        if (position == 0)
        {
            throw new InvalidDataException("The file contains no audio.");
        }

        if (position < left.Length)
        {
            bool isMono = ReferenceEquals(left, right);
            Array.Resize(ref left, position);
            right = isMono ? left : right[..position];
        }

        return new AudioSource(left, right, information.SampleRate);
    }

    private static AudioSource decodeWithFfmpeg(string filePath, string firstError)
    {
        if (FfmpegAudioEncoder.FindExecutable(null) is not { } ffmpeg)
        {
            throw new InvalidDataException(firstError);
        }

        string waveFilePath = Path.Combine(Path.GetTempPath(), "afmixer-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            ProcessStartInfo start = new(ffmpeg) { UseShellExecute = false, RedirectStandardError = true };
            foreach (string argument in (string[])["-hide_banner", "-loglevel", "error", "-nostdin", "-y", "-i", filePath, "-vn", "-c:a", "pcm_f32le", waveFilePath])
            {
                start.ArgumentList.Add(argument);
            }

            using Process process = Process.Start(start) ?? throw new InvalidDataException(firstError);
            string errorText = process.StandardError.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0 && File.Exists(waveFilePath) ? WaveFileReader.Read(waveFilePath) : throw new InvalidDataException(errorText.Trim());
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new InvalidDataException(exception.Message, exception);
        }
        finally
        {
            File.Delete(waveFilePath);
        }
    }

    private static bool probeMp3()
    {
        try
        {
            FileInformation information = new() { SampleRate = 48_000, ChannelCount = 2, Format = Mp3Format };
            return sf_format_check(&information) != 0;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        public long FrameCount;
        public int SampleRate;
        public int ChannelCount;
        public int Format;
        public int SectionCount;
        public int IsSeekable;
    }

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr sf_open(string filePath, int mode, FileInformation* information);

    [LibraryImport(Library)]
    private static partial int sf_close(IntPtr file);

    [LibraryImport(Library)]
    private static partial long sf_readf_float(IntPtr file, float* samples, long frameCount);

    [LibraryImport(Library)]
    private static partial long sf_writef_float(IntPtr file, float* samples, long frameCount);

    [LibraryImport(Library)]
    private static partial int sf_command(IntPtr file, int command, void* data, int dataSize);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int sf_set_string(IntPtr file, int kind, string text);

    [LibraryImport(Library)]
    private static partial int sf_format_check(FileInformation* information);

    [LibraryImport(Library)]
    private static partial IntPtr sf_strerror(IntPtr file);
}
