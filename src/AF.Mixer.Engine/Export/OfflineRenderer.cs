using AF.Mixer.Engine.Buffers;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Export;

/// <summary>Ergebnis eines Offline-Exports.</summary>
/// <param name="AudioDuration">Länge der erzeugten Datei.</param>
/// <param name="RenderDuration">Benötigte Rechenzeit.</param>
/// <param name="PeakLevel">Höchster Sample-Betrag (1,0 = 0 dBFS).</param>
/// <param name="WorkerThreadCount">Verwendete Worker-Threads.</param>
public sealed record OfflineRenderResult(TimeSpan AudioDuration, TimeSpan RenderDuration, float PeakLevel, int WorkerThreadCount)
{
    /// <summary>Wie viel schneller als Echtzeit gerechnet wurde.</summary>
    public double RealtimeFactor => AudioDuration.TotalSeconds / Math.Max(1e-9, RenderDuration.TotalSeconds);
}

/// <summary>
/// Rechnet ein Projekt schneller als Echtzeit in eine Datei – mit genau derselben Engine wie die Live-Wiedergabe.
/// </summary>
public static class OfflineRenderer
{
    /// <summary>
    /// Exportiert das ganze Projekt plus Ausklingzeit (Hall- und Echofahnen) als WAV. Läuft in einem beliebigen
    /// Thread; <paramref name="progress"/> meldet 0 bis 1, <paramref name="cancellationToken"/> bricht ab.
    /// </summary>
    public static OfflineRenderResult RenderToWaveFile(
        ProjectDocument projectDocument,
        string outputFilePath,
        int sampleRate = 48_000,
        int blockSize = 256,
        double tailSeconds = 3.5,
        int? workerThreadCount = null,
        WaveSampleFormat sampleFormat = WaveSampleFormat.IeeeFloat32Bit,
        IProgress<double>? progress = null,
        Func<string, string>? audioFileResolver = null,
        CancellationToken cancellationToken = default)
    {
        using WaveFileWriter waveFileWriter = new(outputFilePath, sampleRate, channelCount: 2, sampleFormat);
        return Render(projectDocument, waveFileWriter, null, null, sampleRate, blockSize, tailSeconds, workerThreadCount, progress, audioFileResolver, null, cancellationToken);
    }

    /// <summary>
    /// Rechnet einen Bereich des Projekts (Schläge; null = Songanfang bzw. -ende) plus Ausklang in ein beliebiges Ziel.
    /// <paramref name="observer"/> sieht jeden Block (z. B. zur Lautheitsmessung).
    /// </summary>
    public static OfflineRenderResult Render(
        ProjectDocument projectDocument,
        IAudioSampleSink sink,
        double? startBeat,
        double? endBeat,
        int sampleRate = 48_000,
        int blockSize = 256,
        double tailSeconds = 3.5,
        int? workerThreadCount = null,
        IProgress<double>? progress = null,
        Func<string, string>? audioFileResolver = null,
        Action<ReadOnlySpan<float>>? observer = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(projectDocument);
        ArgumentNullException.ThrowIfNull(sink);
        using PlaybackEngine playbackEngine = PlaybackEngine.CreateOffline(projectDocument, workerThreadCount);
        playbackEngine.AppliesMacrosSynchronously = true;
        playbackEngine.Prepare(sampleRate, blockSize);
        if (audioFileResolver is not null)
        {
            playbackEngine.AudioFileResolver = audioFileResolver;
        }

        foreach (TrackRuntime track in playbackEngine.Tracks)
        {
            playbackEngine.RefreshAudioClips(track);
        }

        double rangeStart = Math.Max(0.0, startBeat ?? 0.0);
        double rangeEnd = Math.Max(rangeStart, endBeat ?? projectDocument.CalculateLengthInBeats());
        playbackEngine.StopsAtSongEnd = false;
        playbackEngine.SeekToBeat(rangeStart);
        playbackEngine.Play();

        TempoMap tempoMap = TempoMap.FromProject(projectDocument);
        double rangeSeconds = tempoMap.BeatToSeconds(rangeEnd) - tempoMap.BeatToSeconds(rangeStart);
        long totalFrameCount = Math.Max(1, (long)Math.Ceiling((rangeSeconds + Math.Max(0.0, tailSeconds)) * sampleRate));
        float[] interleavedBlock = new float[blockSize * 2];
        float peakLevel = 0f;

        Stopwatch renderStopwatch = Stopwatch.StartNew();
        long remainingFrameCount = totalFrameCount;
        int blocksSinceProgress = 0;
        while (remainingFrameCount > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (++blocksSinceProgress >= 200)
            {
                blocksSinceProgress = 0;
                progress?.Report(1.0 - (remainingFrameCount / (double)totalFrameCount));
            }

            int blockFrameCount = (int)Math.Min(blockSize, remainingFrameCount);
            Span<float> blockSamples = interleavedBlock.AsSpan(0, blockFrameCount * 2);
            playbackEngine.RenderInterleaved(blockSamples);
            peakLevel = MathF.Max(peakLevel, VectorMath.PeakAbsolute(blockSamples));
            sink.WriteInterleavedSamples(blockSamples);
            observer?.Invoke(blockSamples);
            remainingFrameCount -= blockFrameCount;
        }

        renderStopwatch.Stop();
        progress?.Report(1.0);
        return new OfflineRenderResult(
            TimeSpan.FromSeconds(totalFrameCount / (double)sampleRate),
            renderStopwatch.Elapsed,
            peakLevel,
            playbackEngine.WorkerThreadCount);
    }

    /// <summary>
    /// Rechnet einen nahtlosen Loop: Das Projekt wird zweimal hintereinander gespielt und der zweite Durchgang
    /// genommen – so enthält der Anfang die Ausklänge (Hall, Release) des Endes.
    /// </summary>
    /// <param name="projectDocument">Projekt, dessen Clips bei 0 beginnen und genau zweimal die Loop-Länge füllen.</param>
    /// <param name="loopLengthBeats">Loop-Länge in Schlägen.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="audioFileResolver">Löst gespeicherte (z. B. projektrelative) Pfade von Audio-Clips auf; null = unverändert.</param>
    public static Audio.AudioSource RenderLoop(ProjectDocument projectDocument, double loopLengthBeats, int sampleRate = 48_000, Func<string, string>? audioFileResolver = null)
    {
        ArgumentNullException.ThrowIfNull(projectDocument);
        const int blockSize = 256;
        using PlaybackEngine playbackEngine = PlaybackEngine.CreateOffline(projectDocument, workerThreadCount: 0);
        playbackEngine.AppliesMacrosSynchronously = true;
        playbackEngine.Prepare(sampleRate, blockSize);
        if (audioFileResolver is not null)
        {
            playbackEngine.AudioFileResolver = audioFileResolver;
        }

        // Audio-Clips laden (wie beim Export); Spuren ohne Audio-Clips kostet das nichts.
        foreach (TrackRuntime track in playbackEngine.Tracks)
        {
            playbackEngine.RefreshAudioClips(track);
        }

        playbackEngine.StopsAtSongEnd = false;
        playbackEngine.Metronome.IsEnabled = false;
        playbackEngine.SeekToBeat(0.0);
        playbackEngine.Play();
        long loopFrames = (long)Math.Round(TempoMap.FromProject(projectDocument).BeatToSeconds(loopLengthBeats) * sampleRate);
        float[] left = new float[loopFrames];
        float[] right = new float[loopFrames];
        float[] block = new float[blockSize * 2];
        long renderedFrames = 0;
        while (renderedFrames < 2 * loopFrames)
        {
            int frames = (int)Math.Min(blockSize, (2 * loopFrames) - renderedFrames);
            playbackEngine.RenderInterleaved(block.AsSpan(0, frames * 2));
            for (int frameIndex = 0; frameIndex < frames; frameIndex++)
            {
                long frame = renderedFrames + frameIndex;
                if (frame >= loopFrames)
                {
                    left[frame - loopFrames] = block[frameIndex * 2];
                    right[frame - loopFrames] = block[(frameIndex * 2) + 1];
                }
            }

            renderedFrames += frames;
        }

        return new Audio.AudioSource(left, right, sampleRate);
    }
}
