using System.Runtime.InteropServices;
using System.Text;
using AF.Mixer.Engine.Export;
using NAudio.MediaFoundation;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace AF.Mixer.Audio;

/// <summary>
/// MP3 über den Encoder von Windows (Media Foundation, ab Windows 8 eingebaut; in N-Editionen erst mit dem
/// „Media Feature Pack“). Titel und Interpret kommen als ID3v2-Tag vor die Datei.
/// </summary>
public sealed class WindowsAudioEncoder : IAudioEncoder
{
    private readonly Lazy<bool> _isMp3Available = new(ProbeMp3);

    /// <inheritdoc />
    public string Name => "Windows";

    /// <inheritdoc />
    public bool CanEncode(AudioExportFormat format) => format == AudioExportFormat.Mp3 && _isMp3Available.Value;

    /// <inheritdoc />
    public void Encode(string sourceWaveFilePath, string outputFilePath, AudioExportOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Format != AudioExportFormat.Mp3)
        {
            throw new NotSupportedException($"Windows does not encode {options.Format}.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using WaveFileReader reader = new(sourceWaveFilePath);
            IWaveProvider sixteenBit = new SampleToWaveProvider16(reader.ToSampleProvider());
            MediaFoundationEncoder.EncodeToMp3(sixteenBit, outputFilePath, Math.Clamp(options.BitrateKilobitsPerSecond, 64, 320) * 1000);
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or ArgumentException)
        {
            throw new IOException("Windows MP3: " + exception.Message, exception);
        }

        cancellationToken.ThrowIfCancellationRequested();
        PrependId3Tag(outputFilePath, options.Title, options.Artist);
    }

    /// <summary>Setzt ein ID3v2.3-Tag mit Titel und Interpret vor eine MP3-Datei (nichts, wenn beide leer sind).</summary>
    public static void PrependId3Tag(string mp3FilePath, string title, string artist)
    {
        List<byte> frames = [];
        AddTextFrame(frames, "TIT2", title);
        AddTextFrame(frames, "TPE1", artist);
        if (frames.Count == 0)
        {
            return;
        }

        int size = frames.Count;
        byte[] header =
        [
            (byte)'I', (byte)'D', (byte)'3', 3, 0, 0,
            (byte)((size >> 21) & 0x7F), (byte)((size >> 14) & 0x7F), (byte)((size >> 7) & 0x7F), (byte)(size & 0x7F),
        ];
        byte[] audio = File.ReadAllBytes(mp3FilePath);
        using FileStream output = new(mp3FilePath, FileMode.Create, FileAccess.Write);
        output.Write(header);
        output.Write([.. frames]);
        output.Write(audio);
    }

    private static void AddTextFrame(List<byte> frames, string identifier, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // Kodierung 1 = UTF-16 mit BOM.
        byte[] content = [1, .. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(text.Trim())];
        frames.AddRange(Encoding.ASCII.GetBytes(identifier));
        frames.Add((byte)(content.Length >> 24));
        frames.Add((byte)(content.Length >> 16));
        frames.Add((byte)(content.Length >> 8));
        frames.Add((byte)content.Length);
        frames.Add(0);
        frames.Add(0);
        frames.AddRange(content);
    }

    private static bool ProbeMp3()
    {
        try
        {
            return MediaFoundationEncoder.GetOutputMediaTypes(AudioSubtypes.MFAudioFormat_MP3).Length > 0;
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException or TypeInitializationException)
        {
            return false;
        }
    }
}
