using System.Diagnostics;
using System.Globalization;

namespace AF.Mixer.Engine.Export;

/// <summary>
/// Schreibt MP3, Ogg Vorbis und Opus mit einem installierten ffmpeg (eigener Prozess, nicht mitgeliefert). Welche
/// Formate gehen, fragt der Encoder einmal bei ffmpeg ab („-encoders“).
/// </summary>
public sealed class FfmpegAudioEncoder : IAudioEncoder
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(10);
    private readonly Lazy<HashSet<string>> _encoders;

    /// <summary>Erzeugt den Encoder für eine ffmpeg-Programmdatei.</summary>
    public FfmpegAudioEncoder(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ExecutablePath = executablePath;
        _encoders = new Lazy<HashSet<string>>(ProbeEncoders);
    }

    /// <summary>Pfad zu ffmpeg.</summary>
    public string ExecutablePath { get; }

    /// <inheritdoc />
    public string Name => "ffmpeg";

    /// <summary>
    /// Sucht ffmpeg: zuerst den eingestellten Pfad (Datei oder Ordner), dann die Ordner aus PATH. Null, wenn keins da ist.
    /// </summary>
    public static string? FindExecutable(string? configuredPath)
    {
        string executableName = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            string trimmed = configuredPath.Trim().Trim('"');
            if (File.Exists(trimmed))
            {
                return trimmed;
            }

            string inFolder = Path.Combine(trimmed, executableName);
            if (File.Exists(inFolder))
            {
                return inFolder;
            }
        }

        // Aus dem Finder gestartete Programme kennen die Ordner von Homebrew und MacPorts nicht.
        string searchPath = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty) + (OperatingSystem.IsMacOS() ? ":/opt/homebrew/bin:/usr/local/bin:/opt/local/bin" : string.Empty);
        foreach (string folder in searchPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string candidate = Path.Combine(folder.Trim().Trim('"'), executableName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (ArgumentException)
            {
                // Ungültiger Eintrag in PATH.
            }
        }

        return null;
    }

    /// <inheritdoc />
    public bool CanEncode(AudioExportFormat format)
    {
        HashSet<string> encoders = _encoders.Value;
        return format switch
        {
            AudioExportFormat.Mp3 => encoders.Contains("libmp3lame"),
            AudioExportFormat.OggVorbis => encoders.Contains("libvorbis"),
            AudioExportFormat.Opus => encoders.Contains("libopus"),
            _ => false,
        };
    }

    /// <inheritdoc />
    public void Encode(string sourceWaveFilePath, string outputFilePath, AudioExportOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        List<string> arguments = ["-hide_banner", "-loglevel", "error", "-nostdin", "-y", "-i", sourceWaveFilePath, "-vn"];
        int bitrate = options.BitrateKilobitsPerSecond;
        switch (options.Format)
        {
            case AudioExportFormat.Mp3:
                arguments.AddRange(["-c:a", "libmp3lame", "-b:a", Kilobits(Math.Clamp(bitrate, 32, 320))]);
                arguments.AddRange(["-id3v2_version", "3"]);
                break;
            case AudioExportFormat.OggVorbis:
                arguments.AddRange(["-c:a", "libvorbis", "-b:a", Kilobits(Math.Clamp(bitrate, 64, 500))]);
                break;
            case AudioExportFormat.Opus:
                arguments.AddRange(["-c:a", "libopus", "-b:a", Kilobits(Math.Clamp(bitrate, 32, 510)), "-ar", "48000"]);
                break;
            default:
                throw new NotSupportedException($"ffmpeg is not used for {options.Format}.");
        }

        if (!string.IsNullOrWhiteSpace(options.Title))
        {
            arguments.AddRange(["-metadata", "title=" + options.Title.Trim()]);
        }

        if (!string.IsNullOrWhiteSpace(options.Artist))
        {
            arguments.AddRange(["-metadata", "artist=" + options.Artist.Trim()]);
        }

        arguments.Add(outputFilePath);
        (int exitCode, string errorText) = Run(arguments, timeout: null, captureStandardOutput: false, cancellationToken);
        if (exitCode != 0 || !File.Exists(outputFilePath))
        {
            throw new IOException("ffmpeg: " + LastLine(errorText));
        }
    }

    private static string Kilobits(int value) => value.ToString(CultureInfo.InvariantCulture) + "k";

    private static string LastLine(string text)
    {
        string[] lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.Length == 0 ? "unknown error" : lines[^1];
    }

    private HashSet<string> ProbeEncoders()
    {
        HashSet<string> encoders = new(StringComparer.Ordinal);
        try
        {
            (int exitCode, string output) = Run(["-hide_banner", "-encoders"], ProbeTimeout, captureStandardOutput: true, CancellationToken.None);
            if (exitCode != 0)
            {
                return encoders;
            }

            foreach (string line in output.Split('\n'))
            {
                string[] parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && parts[0].Length == 6 && parts[0][0] == 'A')
                {
                    encoders.Add(parts[1]);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or TimeoutException)
        {
            // ffmpeg nicht startbar: keine Formate.
        }

        return encoders;
    }

    private (int ExitCode, string Output) Run(IReadOnlyList<string> arguments, TimeSpan? timeout, bool captureStandardOutput, CancellationToken cancellationToken)
    {
        ProcessStartInfo startInfo = new(ExecutablePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo) ?? throw new IOException("ffmpeg could not be started.");
        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        Task<string> standardError = process.StandardError.ReadToEndAsync(CancellationToken.None);
        Stopwatch stopwatch = Stopwatch.StartNew();
        while (!process.WaitForExit(100))
        {
            if (cancellationToken.IsCancellationRequested || (timeout is TimeSpan limit && stopwatch.Elapsed > limit))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // Schon beendet.
                }

                process.WaitForExit();
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException("ffmpeg did not answer.");
            }
        }

        process.WaitForExit();
        string output = captureStandardOutput ? standardOutput.GetAwaiter().GetResult() : standardError.GetAwaiter().GetResult();
        return (process.ExitCode, output);
    }
}
