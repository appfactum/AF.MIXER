using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;

namespace AF.Mixer.Engine.Stems;

/// <summary>Eine Meldung des Helfer-Prozesses (eine JSON-Zeile auf der Standardausgabe).</summary>
/// <param name="Type">„device“, „progress“, „done“ oder „error“.</param>
/// <param name="Segment">Fertige Abschnitte.</param>
/// <param name="SegmentCount">Alle Abschnitte.</param>
/// <param name="ReadyFrames">Endgültig bis (44,1 kHz).</param>
/// <param name="Text">Gerät oder Fehlermeldung.</param>
public sealed record StemHostMessage(string Type, int Segment = 0, int SegmentCount = 0, long ReadyFrames = 0, string Text = "")
{
    /// <summary>Als Zeile.</summary>
    public string ToLine() => JsonSerializer.Serialize(new Dictionary<string, object> { ["type"] = Type, ["segment"] = Segment, ["segments"] = SegmentCount, ["ready"] = ReadyFrames, ["text"] = Text });

    /// <summary>Liest eine Zeile; null, wenn sie keine Meldung ist.</summary>
    public static StemHostMessage? Parse(string? line)
    {
        if (string.IsNullOrWhiteSpace(line) || line[0] != '{')
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(line);
            JsonElement root = document.RootElement;
            return new StemHostMessage(
                root.GetProperty("type").GetString() ?? string.Empty,
                root.TryGetProperty("segment", out JsonElement segment) ? segment.GetInt32() : 0,
                root.TryGetProperty("segments", out JsonElement segments) ? segments.GetInt32() : 0,
                root.TryGetProperty("ready", out JsonElement ready) ? ready.GetInt64() : 0,
                root.TryGetProperty("text", out JsonElement text) ? text.GetString() ?? string.Empty : string.Empty);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}

/// <summary>Wo und womit getrennt wird.</summary>
public interface IStemBackend
{
    /// <summary>Gerät, auf dem gerechnet wird (nach dem Start bekannt: „DirectML“, „CPU“ …).</summary>
    string DeviceName { get; }

    /// <summary>Trennt einen Song in den Zielordner (Teildateien unterwegs, am Ende vier WAV-Dateien).</summary>
    Task RunAsync(string songPath, string outputFolder, IProgress<StemProgress>? progress, CancellationToken cancellationToken);
}

/// <summary>Trennt im eigenen Prozess mit einem gegebenen Modell (Tests, Ersatzmodelle).</summary>
public sealed class InProcessStemBackend : IStemBackend
{
    private readonly Func<IStemModel> _createModel;

    /// <summary>Erzeugt den Ablauf.</summary>
    public InProcessStemBackend(Func<IStemModel> createModel, string deviceName = "CPU")
    {
        _createModel = createModel;
        DeviceName = deviceName;
    }

    /// <inheritdoc />
    public string DeviceName { get; }

    /// <inheritdoc />
    public Task RunAsync(string songPath, string outputFolder, IProgress<StemProgress>? progress, CancellationToken cancellationToken)
        => Task.Run(() => SeparateToFolder(AudioSourceCache.Shared.Load(songPath), _createModel(), outputFolder, progress, cancellationToken), cancellationToken);

    /// <summary>Trennt eine Quelle in einen Ordner (auch vom Helfer-Prozess benutzt).</summary>
    public static void SeparateToFolder(AudioSource song, IStemModel model, string outputFolder, IProgress<StemProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(song);
        bool writesPartial = Math.Abs(song.SampleRate - StemModelInfo.SampleRate) < 0.5;
        if (writesPartial)
        {
            StemFiles.BeginPartial(outputFolder, song.FrameCount);
        }

        try
        {
            StemSet stems = StemSeparator.Separate(
                song,
                model,
                progress,
                writesPartial ? (from, part) => StemFiles.AppendPartial(outputFolder, from, part, song.FrameCount) : null,
                cancellationToken);
            StemFiles.WriteFinal(stems, outputFolder);
        }
        catch (OperationCanceledException)
        {
            StemFiles.DeletePartial(outputFolder);
            throw;
        }
    }
}

/// <summary>
/// Trennt im Helfer-Prozess AF.Mixer.StemsHost (ONNX Runtime mit DirectML oder Prozessor): Er hält bis zu 4 GB
/// Speicher vom Audio-Prozess fern, lässt sich abbrechen und meldet seinen Fortschritt zeilenweise.
/// </summary>
public sealed class HostProcessStemBackend : IStemBackend
{
    private readonly string _hostExecutable;
    private readonly IReadOnlyList<string> _modelFiles;
    private readonly string _device;

    /// <summary>Erzeugt den Ablauf.</summary>
    /// <param name="hostExecutable">Pfad von AF.Mixer.StemsHost.</param>
    /// <param name="modelFiles">Modelldateien (eine, oder vier für ein Bündel in der Reihenfolge drums, bass, other, vocals).</param>
    /// <param name="device">„auto“, „gpu“ oder „cpu“.</param>
    public HostProcessStemBackend(string hostExecutable, IReadOnlyList<string> modelFiles, string device = "auto")
    {
        _hostExecutable = hostExecutable;
        _modelFiles = modelFiles;
        _device = device;
    }

    /// <summary>Standardpfad des Helfers neben der Anwendung.</summary>
    public static string DefaultHostPath => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "AF.Mixer.StemsHost.exe" : "AF.Mixer.StemsHost");

    /// <inheritdoc />
    public string DeviceName { get; private set; } = string.Empty;

    /// <inheritdoc />
    public async Task RunAsync(string songPath, string outputFolder, IProgress<StemProgress>? progress, CancellationToken cancellationToken)
    {
        // Der Helfer liest nur WAV: den Song hier lesen (auch MP3 …) und als 44,1-kHz-Datei übergeben.
        AudioSource song = AudioSourceCache.Shared.Load(songPath);
        AudioSource input = Math.Abs(song.SampleRate - StemModelInfo.SampleRate) < 0.5 ? song : AudioProcessing.Resample(song, StemModelInfo.SampleRate);
        Directory.CreateDirectory(outputFolder);
        string inputPath = Path.Combine(outputFolder, "input.wav");
        WriteStereo(inputPath, input);
        try
        {
            ProcessStartInfo start = new(_hostExecutable)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            start.ArgumentList.Add("--input");
            start.ArgumentList.Add(inputPath);
            start.ArgumentList.Add("--output");
            start.ArgumentList.Add(outputFolder);
            start.ArgumentList.Add("--device");
            start.ArgumentList.Add(_device);
            start.ArgumentList.Add("--song-rate");
            start.ArgumentList.Add(song.SampleRate.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add("--song-frames");
            start.ArgumentList.Add(song.FrameCount.ToString(CultureInfo.InvariantCulture));
            foreach (string modelFile in _modelFiles)
            {
                start.ArgumentList.Add("--model");
                start.ArgumentList.Add(modelFile);
            }

            using Process process = Process.Start(start) ?? throw new InvalidOperationException("Stem host did not start.");

            // Die Fehlerausgabe laufend lesen (ONNX Runtime schreibt dort Warnungen): Ein voller Puffer würde den Helfer
            // anhalten. Unter der Audio-Wiedergabe rechnen.
            process.ErrorDataReceived += (_, _) => { };
            process.BeginErrorReadLine();
            try
            {
                process.PriorityClass = ProcessPriorityClass.BelowNormal;
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or PlatformNotSupportedException)
            {
            }

            using CancellationTokenRegistration registration = cancellationToken.Register(() =>
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                }
            });
            string error = string.Empty;
            while (await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
            {
                switch (StemHostMessage.Parse(line))
                {
                    case { Type: "device" } device:
                        DeviceName = device.Text;
                        break;
                    case { Type: "progress" } step:
                        progress?.Report(new StemProgress(step.Segment, step.SegmentCount, step.ReadyFrames));
                        break;
                    case { Type: "error" } failure:
                        error = failure.Text;
                        break;
                }
            }

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (process.ExitCode != 0 || !StemFiles.HasFinalStems(outputFolder))
            {
                throw new InvalidOperationException(string.IsNullOrEmpty(error) ? "Stem separation failed (exit code " + process.ExitCode.ToString(CultureInfo.InvariantCulture) + ")." : error);
            }
        }
        catch (OperationCanceledException)
        {
            StemFiles.DeletePartial(outputFolder);
            throw;
        }
        finally
        {
            File.Delete(inputPath);
        }
    }

    private static void WriteStereo(string path, AudioSource source)
    {
        float[] interleaved = new float[source.FrameCount * 2];
        for (int frame = 0; frame < source.FrameCount; frame++)
        {
            interleaved[2 * frame] = source.Left[frame];
            interleaved[(2 * frame) + 1] = source.Right[frame];
        }

        using WaveFileWriter writer = new(path, (int)Math.Round(source.SampleRate), 2);
        writer.WriteInterleavedSamples(interleaved);
    }
}
