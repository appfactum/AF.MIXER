namespace AF.Mixer.Engine.Export;

/// <summary>Videos über ein installiertes ffmpeg: Ersatz, wenn Windows keinen H.264-Encoder hat.</summary>
public sealed class FfmpegVideoEncoder : IVideoEncoder
{
    private readonly string _executablePath;

    /// <summary>Erzeugt den Encoder.</summary>
    /// <param name="executablePath">Pfad zu ffmpeg (<see cref="FfmpegAudioEncoder.FindExecutable"/>).</param>
    public FfmpegVideoEncoder(string executablePath) => _executablePath = executablePath;

    /// <inheritdoc />
    public string Name => "ffmpeg";

    /// <inheritdoc />
    public bool IsAvailable => File.Exists(_executablePath);

    /// <inheritdoc />
    public IVideoWriter Create(string outputFilePath, string waveFilePath, VideoFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        return new Writer(_executablePath, outputFilePath, waveFilePath, format);
    }

    private sealed class Writer : IVideoWriter
    {
        private readonly Process _process;
        private readonly Task<string> _errorText;
        private readonly string _outputFilePath;
        private bool _isComplete;

        public Writer(string executablePath, string outputFilePath, string waveFilePath, VideoFormat format)
        {
            _outputFilePath = outputFilePath;
            string rate = format.FramesPerSecond.ToString(CultureInfo.InvariantCulture);
            string size = string.Create(CultureInfo.InvariantCulture, $"{format.Width}x{format.Height}");
            ProcessStartInfo startInfo = new(executablePath)
            {
                RedirectStandardInput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (string argument in (ReadOnlySpan<string>)[
                "-hide_banner", "-loglevel", "error", "-y",
                "-f", "rawvideo", "-pix_fmt", "nv12", "-s", size, "-r", rate, "-i", "pipe:0", "-i", waveFilePath,
                "-map", "0:v", "-map", "1:a", "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p",
                "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv",
                "-c:a", "aac", "-b:a", "256k", "-shortest", "-movflags", "+faststart", outputFilePath])
            {
                startInfo.ArgumentList.Add(argument);
            }

            _process = Process.Start(startInfo) ?? throw new IOException("ffmpeg could not be started.");
            _errorText = _process.StandardError.ReadToEndAsync();
        }

        public void WriteFrame(ReadOnlySpan<byte> picture)
        {
            try
            {
                _process.StandardInput.BaseStream.Write(picture);
            }
            catch (IOException exception)
            {
                _process.WaitForExit();
                throw new IOException("ffmpeg: " + _errorText.GetAwaiter().GetResult().Trim(), exception);
            }
        }

        public void Complete()
        {
            _process.StandardInput.Close();
            _process.WaitForExit();
            if (_process.ExitCode != 0 || !File.Exists(_outputFilePath))
            {
                throw new IOException("ffmpeg: " + _errorText.GetAwaiter().GetResult().Trim());
            }

            _isComplete = true;
        }

        public void Dispose()
        {
            if (!_isComplete)
            {
                try
                {
                    _process.Kill();
                    _process.WaitForExit();
                }
                catch (InvalidOperationException)
                {
                    // Schon beendet.
                }
            }

            _process.Dispose();
        }
    }
}
