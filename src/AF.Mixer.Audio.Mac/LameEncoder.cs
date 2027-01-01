using System.Text;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;

namespace AF.Mixer.Audio.Mac;

/// <summary>
/// Schreibt MP3 mit LAME. macOS liest MP3, schreibt es aber nicht; die Bibliothek liegt deshalb dem Programm bei (LGPL).
/// </summary>
public sealed unsafe partial class LameEncoder : IAudioEncoder
{
    private const string Library = "mp3lame";
    private const int BlockFrames = 8_192;
    private const int JointStereo = 1;
    private const int Mono = 3;
    private const int Quality = 2;

    private readonly Lazy<bool> _isAvailable = new(probe);

    /// <inheritdoc />
    public string Name => "LAME";

    /// <inheritdoc />
    public bool CanEncode(AudioExportFormat format) => format == AudioExportFormat.Mp3 && _isAvailable.Value;

    /// <inheritdoc />
    public void Encode(string sourceWaveFilePath, string outputFilePath, AudioExportOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Format != AudioExportFormat.Mp3)
        {
            throw new NotSupportedException($"LAME does not write {options.Format}.");
        }

        AudioSource source = WaveFileReader.Read(sourceWaveFilePath);
        bool isMono = ReferenceEquals(source.Left, source.Right);
        nint encoder = lame_init();
        if (encoder == 0)
        {
            throw new IOException("LAME did not start.");
        }

        try
        {
            _ = lame_set_in_samplerate(encoder, (int)source.SampleRate);
            _ = lame_set_num_channels(encoder, isMono ? 1 : 2);
            _ = lame_set_mode(encoder, isMono ? Mono : JointStereo);
            _ = lame_set_brate(encoder, Math.Clamp(options.BitrateKilobitsPerSecond, 32, 320));
            _ = lame_set_quality(encoder, Quality);
            _ = lame_set_bWriteVbrTag(encoder, 1);
            id3tag_init(encoder);
            id3tag_add_v2(encoder);
            lame_set_write_id3tag_automatic(encoder, 0);
            setText(encoder, "TIT2", options.Title);
            setText(encoder, "TPE1", options.Artist);
            if (lame_init_params(encoder) < 0)
            {
                throw new IOException("LAME refuses this format.");
            }

            using FileStream output = new(outputFilePath, FileMode.Create, FileAccess.ReadWrite);
            write(encoder, source, output, cancellationToken);
        }
        finally
        {
            _ = lame_close(encoder);
        }
    }

    private static void write(nint encoder, AudioSource source, FileStream output, CancellationToken cancellationToken)
    {
        byte[] encoded = new byte[(BlockFrames * 5 / 4) + 7_200];
        fixed (byte* target = encoded)
        fixed (float* left = source.Left)
        fixed (float* right = source.Right)
        {
            nuint tagSize = lame_get_id3v2_tag(encoder, null, 0);
            if (tagSize > 0)
            {
                byte[] tag = new byte[tagSize];
                fixed (byte* tagTarget = tag)
                {
                    _ = lame_get_id3v2_tag(encoder, tagTarget, tagSize);
                }

                output.Write(tag);
            }

            long firstFramePosition = output.Position;
            for (int start = 0; start < source.FrameCount; start += BlockFrames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int count = Math.Min(BlockFrames, source.FrameCount - start);
                append(output, encoded, lame_encode_buffer_ieee_float(encoder, left + start, right + start, count, target, encoded.Length));
            }

            append(output, encoded, lame_encode_flush(encoder, target, encoded.Length));

            // Der erste Rahmen war ein Platzhalter: Jetzt steht die genaue Länge fest (lückenlose Wiedergabe).
            int headerSize = (int)lame_get_lametag_frame(encoder, target, (nuint)encoded.Length);
            if (headerSize > 0 && headerSize <= encoded.Length)
            {
                output.Position = firstFramePosition;
                output.Write(encoded, 0, headerSize);
            }
        }
    }

    private static void append(FileStream output, byte[] encoded, int count)
    {
        if (count < 0)
        {
            throw new IOException("LAME: error " + count.ToString(CultureInfo.InvariantCulture));
        }

        output.Write(encoded, 0, count);
    }

    private static void setText(nint encoder, string frame, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // UTF-16 mit Kennung am Anfang und Abschluss.
        byte[] characters = Encoding.Unicode.GetBytes('\uFEFF' + text.Trim() + '\0');
        fixed (byte* content = characters)
        {
            _ = id3tag_set_textinfo_utf16(encoder, frame, (char*)content);
        }
    }

    private static bool probe()
    {
        try
        {
            nint encoder = lame_init();
            _ = lame_close(encoder);
            return encoder != 0;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return false;
        }
    }

    [LibraryImport(Library)]
    private static partial nint lame_init();

    [LibraryImport(Library)]
    private static partial int lame_close(nint encoder);

    [LibraryImport(Library)]
    private static partial int lame_set_in_samplerate(nint encoder, int sampleRate);

    [LibraryImport(Library)]
    private static partial int lame_set_num_channels(nint encoder, int channelCount);

    [LibraryImport(Library)]
    private static partial int lame_set_mode(nint encoder, int mode);

    [LibraryImport(Library)]
    private static partial int lame_set_brate(nint encoder, int kilobitsPerSecond);

    [LibraryImport(Library)]
    private static partial int lame_set_quality(nint encoder, int quality);

    [LibraryImport(Library)]
    private static partial int lame_set_bWriteVbrTag(nint encoder, int isWritten);

    [LibraryImport(Library)]
    private static partial int lame_init_params(nint encoder);

    [LibraryImport(Library)]
    private static partial int lame_encode_buffer_ieee_float(nint encoder, float* left, float* right, int frameCount, byte* target, int capacity);

    [LibraryImport(Library)]
    private static partial int lame_encode_flush(nint encoder, byte* target, int capacity);

    [LibraryImport(Library)]
    private static partial nuint lame_get_lametag_frame(nint encoder, byte* target, nuint capacity);

    [LibraryImport(Library)]
    private static partial nuint lame_get_id3v2_tag(nint encoder, byte* target, nuint capacity);

    [LibraryImport(Library)]
    private static partial void id3tag_init(nint encoder);

    [LibraryImport(Library)]
    private static partial void id3tag_add_v2(nint encoder);

    [LibraryImport(Library)]
    private static partial void lame_set_write_id3tag_automatic(nint encoder, int isAutomatic);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int id3tag_set_textinfo_utf16(nint encoder, string frame, char* text);
}
