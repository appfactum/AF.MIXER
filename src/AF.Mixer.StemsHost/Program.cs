using System.Globalization;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Stems;
using Microsoft.ML.OnnxRuntime;

namespace AF.Mixer.StemsHost;

/// <summary>
/// Aufruf: AF.Mixer.StemsHost --input song44k.wav --output Ordner --model datei.onnx [--model …] [--device auto|gpu|cpu]
/// [--song-rate 48000 --song-frames n]. Schreibt Teildateien während der Trennung und am Ende vier WAV-Dateien.
/// </summary>
internal static class Program
{
    private static int Main(string[] arguments)
    {
        try
        {
            Options options = Options.Parse(arguments);
            AudioSource song = WaveFileReader.Read(options.Input);
            // Synchron melden (Progress<T> würde in einer Konsole über den Thread-Pool und damit ungeordnet melden).
            LineProgress progress = new();
            StemSet stems;
            try
            {
                stems = Run(song, options, options.Device, progress);
            }
            catch (OnnxRuntimeException) when (options.Device == "auto")
            {
                // Die Grafikkarte kann das Modell nicht rechnen: noch einmal mit dem Prozessor.
                stems = Run(song, options, "cpu", progress);
            }

            int inputRate = (int)Math.Round(song.SampleRate);
            int songRate = options.SongRate > 0 ? options.SongRate : inputRate;
            int songFrames = options.SongFrames > 0 ? options.SongFrames : (int)Math.Round(song.FrameCount * (double)songRate / inputRate);
            StemFiles.WriteFinal(stems.ResampledTo(songRate, songFrames), options.Output);
            Emit(new StemHostMessage("done"));
            return 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or OnnxRuntimeException or ArgumentException or UnauthorizedAccessException or InvalidOperationException)
        {
            Emit(new StemHostMessage("error", Text: exception.Message));
            return 1;
        }
    }

    private static StemSet Run(AudioSource song, Options options, string device, IProgress<StemProgress> progress)
    {
        using OnnxStemModel model = new(options.Models, device);
        Emit(new StemHostMessage("device", Text: model.DeviceName));
        StemFiles.BeginPartial(options.Output, song.FrameCount);
        return StemSeparator.Separate(song, model, progress, (from, part) => StemFiles.AppendPartial(options.Output, from, part, song.FrameCount));
    }

    private static void Emit(StemHostMessage message)
    {
        Console.Out.WriteLine(message.ToLine());
        Console.Out.Flush();
    }

    private sealed class LineProgress : IProgress<StemProgress>
    {
        public void Report(StemProgress value) => Emit(new StemHostMessage("progress", value.Segment, value.SegmentCount, value.ReadyFrames));
    }

    private sealed record Options(string Input, string Output, IReadOnlyList<string> Models, string Device, int SongRate, int SongFrames)
    {
        public static Options Parse(string[] arguments)
        {
            string input = string.Empty, output = string.Empty, device = "auto";
            int songRate = 0, songFrames = 0;
            List<string> models = [];
            for (int index = 0; index + 1 < arguments.Length; index += 2)
            {
                string value = arguments[index + 1];
                switch (arguments[index])
                {
                    case "--input":
                        input = value;
                        break;
                    case "--output":
                        output = value;
                        break;
                    case "--model":
                        models.Add(value);
                        break;
                    case "--device":
                        device = value;
                        break;
                    case "--song-rate":
                        songRate = (int)Math.Round(double.Parse(value, CultureInfo.InvariantCulture));
                        break;
                    case "--song-frames":
                        songFrames = int.Parse(value, CultureInfo.InvariantCulture);
                        break;
                }
            }

            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(output) || models.Count is not (1 or 4))
            {
                throw new ArgumentException("Usage: --input file.wav --output folder --model file.onnx (one, or four for a bag)");
            }

            return new Options(input, output, models, device, songRate, songFrames);
        }
    }
}
