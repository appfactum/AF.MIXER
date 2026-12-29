using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.Visuals;

namespace AF.Mixer.ViewModels.Visualizer;

/// <summary>Stand eines Videoexports.</summary>
/// <param name="Share">Anteil (0 bis 1).</param>
/// <param name="Remaining">Geschätzte Restzeit; null, solange sie sich nicht schätzen lässt.</param>
public readonly record struct VideoExportProgress(double Share, TimeSpan? Remaining);

/// <summary>Was für ein Video entstehen soll.</summary>
/// <param name="OutputFilePath">Zieldatei (.mp4).</param>
/// <param name="Format">Maße.</param>
/// <param name="StartBeat">Anfang (null = Songanfang).</param>
/// <param name="EndBeat">Ende (null = Songende).</param>
/// <param name="FadesOut">True: am Ende nach Schwarz blenden.</param>
internal sealed record VideoExportRequest(string OutputFilePath, VideoFormat Format, double? StartBeat = null, double? EndBeat = null, bool FadesOut = true);

/// <summary>
/// Macht aus einem Song ein Video: erst der Ton wie beim Audioexport, dann Bild für Bild derselbe Visualizer wie auf der
/// Bühne, mit Texteinblendung. Rechnet unabhängig von der Uhr: Auch ein langsamer Rechner liefert jedes Bild.
/// </summary>
internal static class VisualizerVideoExporter
{
    private const int SampleRate = 48_000;
    private const double SoundShare = 0.06;
    private const double FadeOutSeconds = 1.2;
    private const double ReportSeconds = 0.25;
    private const double EstimateAfterSeconds = 3.0;

    /// <summary>Schreibt das Video. Blockiert den aufrufenden Thread; er sollte nur dafür da sein.</summary>
    /// <param name="project">Momentaufnahme des Projekts.</param>
    /// <param name="request">Ziel, Maße und Bereich.</param>
    /// <param name="encoder">Encoder.</param>
    /// <param name="usesGraphicsCard">False: nur Prozessor (Tests).</param>
    /// <param name="progress">Fortschritt.</param>
    /// <param name="audioFileResolver">Löst Pfade von Audio-Clips auf.</param>
    /// <param name="cancellationToken">Abbruch; eine vorhandene Zieldatei bleibt dann, wie sie war.</param>
    /// <returns>Länge des Videos.</returns>
    public static TimeSpan Export(
        ProjectDocument project,
        VideoExportRequest request,
        IVideoEncoder encoder,
        bool usesGraphicsCard,
        IProgress<VideoExportProgress>? progress,
        Func<string, string>? audioFileResolver,
        CancellationToken cancellationToken)
    {
        string temporaryFolder = Path.Combine(Path.GetTempPath(), "afmixer-video-" + Guid.NewGuid().ToString("N"));
        string unfinishedFilePath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(request.OutputFilePath))!, Path.GetFileNameWithoutExtension(request.OutputFilePath) + ".part.mp4");
        try
        {
            AudioExportOptions soundOptions = new() { Format = AudioExportFormat.Wav, SampleFormat = WaveSampleFormat.Pcm16, SampleRate = SampleRate, StartBeat = request.StartBeat, EndBeat = request.EndBeat };
            Progress<double>? soundProgress = progress is null ? null : new Progress<double>(share => progress.Report(new VideoExportProgress(share * SoundShare, null)));
            AudioExportResult sound = ProjectExporter.Export(project, temporaryFolder, "sound", soundOptions, null, soundProgress, audioFileResolver, cancellationToken: cancellationToken);
            string waveFilePath = sound.Files[0].FilePath;
            TimeSpan duration = writePictures(project, waveFilePath, unfinishedFilePath, request, encoder, usesGraphicsCard, progress, cancellationToken);
            File.Move(unfinishedFilePath, request.OutputFilePath, overwrite: true);
            return duration;
        }
        finally
        {
            tryDelete(() => File.Delete(unfinishedFilePath));
            tryDelete(() => Directory.Delete(temporaryFolder, recursive: true));
        }
    }

    private static TimeSpan writePictures(
        ProjectDocument project,
        string waveFilePath,
        string videoFilePath,
        VideoExportRequest request,
        IVideoEncoder encoder,
        bool usesGraphicsCard,
        IProgress<VideoExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        VideoFormat format = request.Format;
        using ExportedWaveReader sound = new(waveFilePath);
        double duration = sound.FrameCount / (double)sound.SampleRate;
        long pictureCount = Math.Max(1, (long)Math.Ceiling(duration * format.FramesPerSecond));
        VisualizerDefinition definition = project.Visualizer;
        VisualStyle style = VisualStyle.Find(definition.StyleIdentifier);
        float strength = (float)VisualizerViewModel.LimitedStrength(definition.Strength);
        VisualScene scene = new()
        {
            Song = VisualSong.FromProject(project),
            Title = project.Name,
            Colors = VisualPalette.Find(definition.PaletteIdentifier).ColorsFor(style),
            Overlay = TextOverlay.From(definition.Text ?? new VisualizerTextDefinition(), project.Name),
        };

        // Ein Ausschnitt: Bild und Noten beginnen mitten im Song, die Texteinblendung am Anfang des Videos.
        double songStart = request.StartBeat is double startBeat ? scene.Song.TimeAt(startBeat) : 0.0;
        double songEnd = request.EndBeat is double endBeat ? scene.Song.TimeAt(endBeat) : Math.Max(songStart, scene.Song.Duration);
        scene.OverlayStart = songStart;
        scene.OverlayEnd = songEnd;
        SoundAnalyzer analyzer = new();
        float[] samples = new float[SoundAnalyzer.SampleCount];
        byte[] picture = new byte[format.Width * format.Height * 4];
        byte[] converted = new byte[format.FrameByteCount];

        // Ohne Grafikkarte alle Kerne bis auf einen: Oberfläche und Wiedergabe bleiben benutzbar.
        int processorCount = Math.Max(1, Environment.ProcessorCount - 1);
        VisualSurface surface = new(usesGraphicsCard, processorCount);
        DiagnosticsLog.Write("video export: " + surface.Description + ", " + encoder.Name);
        try
        {
            using IVideoWriter writer = encoder.Create(videoFilePath, waveFilePath, format);
            long start = Stopwatch.GetTimestamp();
            double reported = 0.0;
            for (long index = 0; index < pictureCount; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                double time = index / (double)format.FramesPerSecond;

                // Das Messfenster endet beim Bild, wie bei der Vorschau: So bewegt sich das Video genauso.
                sound.ReadMono((long)(time * sound.SampleRate) - samples.Length, samples);
                analyzer.Measure(samples, sound.SampleRate, 1.0 / format.FramesPerSecond);
                scene.Time = songStart + time;
                scene.Sound.CopyFrom(analyzer.Frame, strength);
                scene.History.Add(analyzer.Frame, time);
                scene.Darkness = !request.FadesOut ? 0f : (float)Math.Clamp(1.0 - ((duration - time) / FadeOutSeconds), 0.0, 1.0);
                scene.Prepare(strength);
                if (!surface.Render(style, scene, format.Width, format.Height, picture))
                {
                    // Grafikkarte verloren: ohne sie weiter, ab demselben Bild.
                    surface.Dispose();
                    surface = new VisualSurface(usesGraphicsCard: false, processorCount);
                    surface.Render(style, scene, format.Width, format.Height, picture);
                }

                surface.PumpMessages();
                VideoColors.ToNv12(picture, converted, format.Width, format.Height);
                writer.WriteFrame(converted);
                double elapsed = Stopwatch.GetElapsedTime(start).TotalSeconds;
                if (elapsed - reported >= ReportSeconds)
                {
                    reported = elapsed;
                    double share = (index + 1) / (double)pictureCount;
                    progress?.Report(new VideoExportProgress(SoundShare + ((1.0 - SoundShare) * share), elapsed < EstimateAfterSeconds ? null : TimeSpan.FromSeconds(elapsed / share * (1.0 - share))));
                }
            }

            writer.Complete();
        }
        finally
        {
            surface.Dispose();
        }

        progress?.Report(new VideoExportProgress(1.0, TimeSpan.Zero));
        return TimeSpan.FromSeconds(pictureCount / (double)format.FramesPerSecond);
    }

    private static void tryDelete(Action delete)
    {
        try
        {
            delete();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Bleibt liegen – kein Grund, den Export scheitern zu lassen.
        }
    }
}
