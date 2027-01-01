using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;

namespace AF.Mixer.Audio.Mac;

/// <summary>
/// Liest Tondateien mit den Decodern von macOS (MP3, AAC, ALAC, FLAC, AIFF, CAF …). Was sie nicht kennen (Ogg, WMA),
/// übernimmt ein installiertes ffmpeg.
/// </summary>
public static unsafe partial class SoundFile
{
    private const string Library = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";
    private const int BlockFrames = 16_384;

    /// <summary>Liest eine Datei ganz in den Speicher (mehr als zwei Kanäle: nur die ersten beiden).</summary>
    /// <exception cref="InvalidDataException">Weder macOS noch ffmpeg können sie lesen.</exception>
    public static AudioSource Decode(string filePath)
    {
        nint address = CoreFoundation.NewFileAddress(filePath);
        nint file = 0;
        int status = ExtAudioFileOpenURL(address, &file);
        CoreFoundation.Release(address);
        if (status != 0)
        {
            return decodeWithFfmpeg(filePath, CoreAudio.ErrorText(status));
        }

        try
        {
            return read(file);
        }
        finally
        {
            _ = ExtAudioFileDispose(file);
        }
    }

    private static AudioSource read(nint file)
    {
        StreamFormat fileFormat = default;
        uint size = (uint)sizeof(StreamFormat);
        check(ExtAudioFileGetProperty(file, CoreAudio.Code("ffmt"), &size, &fileFormat));
        int channelCount = Math.Max(1, (int)fileFormat.ChannelCount);
        StreamFormat wanted = StreamFormat.Float(fileFormat.SampleRate, channelCount);
        check(ExtAudioFileSetProperty(file, CoreAudio.Code("cfmt"), (uint)sizeof(StreamFormat), &wanted));
        long announcedFrames = 0;
        size = sizeof(long);
        _ = ExtAudioFileGetProperty(file, CoreAudio.Code("#frm"), &size, &announcedFrames);

        bool isMono = channelCount == 1;
        float[] left = new float[announcedFrames is > 0 and < int.MaxValue ? announcedFrames : 0];
        float[] right = isMono ? left : new float[left.Length];
        float[] block = new float[BlockFrames * channelCount];
        int position = 0;
        fixed (float* samples = block)
        {
            while (true)
            {
                AudioBufferList list = new() { Count = 1, First = new AudioBuffer { ChannelCount = (uint)channelCount, ByteCount = (uint)(block.Length * sizeof(float)), Data = samples } };
                uint readFrames = BlockFrames;
                check(ExtAudioFileRead(file, &readFrames, &list));
                if (readFrames == 0)
                {
                    break;
                }

                int frameCount = (int)readFrames;
                if (position + frameCount > left.Length)
                {
                    int length = Math.Max(position + frameCount, left.Length * 2);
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
                    right[position + frameIndex] = samples[(frameIndex * channelCount) + (isMono ? 0 : 1)];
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
            Array.Resize(ref left, position);
            right = isMono ? left : right[..position];
        }

        return new AudioSource(left, right, fileFormat.SampleRate);
    }

    private static void check(int status)
    {
        if (status != 0)
        {
            throw new InvalidDataException(CoreAudio.ErrorText(status));
        }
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
            ProcessStartInfo start = new(ffmpeg, ["-hide_banner", "-loglevel", "error", "-nostdin", "-y", "-i", filePath, "-vn", "-c:a", "pcm_f32le", waveFilePath])
            {
                UseShellExecute = false,
                RedirectStandardError = true,
            };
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

    [LibraryImport(Library)]
    private static partial int ExtAudioFileOpenURL(nint address, nint* file);

    [LibraryImport(Library)]
    private static partial int ExtAudioFileDispose(nint file);

    [LibraryImport(Library)]
    private static partial int ExtAudioFileGetProperty(nint file, uint property, uint* size, void* value);

    [LibraryImport(Library)]
    private static partial int ExtAudioFileSetProperty(nint file, uint property, uint size, void* value);

    [LibraryImport(Library)]
    private static partial int ExtAudioFileRead(nint file, uint* frameCount, AudioBufferList* list);
}
