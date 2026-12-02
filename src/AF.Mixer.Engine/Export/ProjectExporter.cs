using System.Buffers.Binary;
using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Export;

/// <summary>
/// Exportiert Mix und Stems in WAV, AIFF, FLAC, MP3, Ogg Vorbis oder Opus, auf Wunsch nur einen Bereich und auf ein
/// Lautheitsziel normalisiert. Ablauf je Datei: 1. Durchgang rechnet in eine temporäre 32-Bit-Datei und misst die
/// Lautheit, 2. Durchgang wendet Verstärkung und True-Peak-Begrenzung an und schreibt das Zielformat (verlustbehaftete
/// Formate über einen <see cref="IAudioEncoder"/>). Stems werden nicht normalisiert, damit sie zusammen wieder den Mix
/// ergeben.
/// </summary>
public static class ProjectExporter
{
    private const int BlockSize = 1024;
    private const double RenderShare = 0.8;
    private const int MaximumLimiterPasses = 3;

    /// <summary>Exportiert nach Vorgabe.</summary>
    /// <param name="project">Projekt (wird nicht verändert; für Stems wird kopiert).</param>
    /// <param name="outputFolder">Zielordner.</param>
    /// <param name="baseFileName">Dateiname ohne Endung; Stems hängen „ - Spurname“ an.</param>
    /// <param name="options">Einstellungen.</param>
    /// <param name="encoder">Encoder für MP3, Ogg Vorbis und Opus (für andere Formate unnötig).</param>
    /// <param name="progress">Fortschritt 0 bis 1.</param>
    /// <param name="audioFileResolver">Löst Pfade von Audio-Clips auf.</param>
    /// <param name="workerThreadCount">Worker-Threads der Engine (null = automatisch).</param>
    /// <param name="cancellationToken">Abbruch; halbe Dateien werden gelöscht.</param>
    /// <exception cref="NotSupportedException">Wenn das Format einen Encoder braucht und keiner es kann.</exception>
    public static AudioExportResult Export(
        ProjectDocument project,
        string outputFolder,
        string baseFileName,
        AudioExportOptions options,
        IAudioEncoder? encoder = null,
        IProgress<double>? progress = null,
        Func<string, string>? audioFileResolver = null,
        int? workerThreadCount = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(options);
        if (options.IsCompressed && (encoder is null || !encoder.CanEncode(options.Format)))
        {
            throw new NotSupportedException($"No encoder for {options.Format}.");
        }

        Directory.CreateDirectory(outputFolder);
        List<(ProjectDocument Project, string TrackName, bool Normalize)> jobs = [];
        if (options.ExportMix)
        {
            jobs.Add((project, string.Empty, true));
        }

        if (options.ExportStems)
        {
            foreach (TrackDefinition track in project.Tracks.Where(track => !track.IsMuted && track.Clips.Count > 0))
            {
                jobs.Add((CreateStemProject(project, track.Identifier, options.StemsIncludeMasterEffects), track.Name, false));
            }
        }

        Stopwatch stopwatch = Stopwatch.StartNew();
        List<ExportedAudioFile> files = [];
        HashSet<string> usedNames = new(StringComparer.OrdinalIgnoreCase);
        for (int jobIndex = 0; jobIndex < jobs.Count; jobIndex++)
        {
            (ProjectDocument jobProject, string trackName, bool normalize) = jobs[jobIndex];
            string fileName = UniqueName(SanitizeFileName(trackName.Length == 0 ? baseFileName : baseFileName + " - " + trackName), usedNames);
            string outputPath = Path.Combine(outputFolder, fileName + options.FileExtension);
            int capturedIndex = jobIndex;
            Progress<double>? jobProgress = progress is null ? null : new Progress<double>(value => progress.Report((capturedIndex + value) / jobs.Count));
            files.Add(ExportOne(jobProject, outputPath, trackName, options, normalize ? options.Normalization : null, encoder, jobProgress, audioFileResolver, workerThreadCount, cancellationToken));
        }

        progress?.Report(1.0);
        return new AudioExportResult(files, stopwatch.Elapsed);
    }

    /// <summary>Kopie des Projekts, in der nur eine Spur klingt (Solo), auf Wunsch ohne Master-Effekte.</summary>
    public static ProjectDocument CreateStemProject(ProjectDocument project, Guid trackIdentifier, bool includeMasterEffects)
    {
        ArgumentNullException.ThrowIfNull(project);
        ProjectDocument stem = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        foreach (TrackDefinition track in stem.Tracks)
        {
            track.IsSoloed = track.Identifier == trackIdentifier;
        }

        if (!includeMasterEffects)
        {
            stem.MasterEffects.Clear();
            stem.MasterAutomation.Clear();
        }

        return stem;
    }

    private static ExportedAudioFile ExportOne(
        ProjectDocument project,
        string outputPath,
        string trackName,
        AudioExportOptions options,
        LoudnessTarget? target,
        IAudioEncoder? encoder,
        IProgress<double>? progress,
        Func<string, string>? audioFileResolver,
        int? workerThreadCount,
        CancellationToken cancellationToken)
    {
        int sampleRate = options.Format == AudioExportFormat.Opus ? 48_000 : options.SampleRate;
        string temporaryFolder = Path.Combine(Path.GetTempPath(), "afmixer-export-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporaryFolder);
        string renderedPath = Path.Combine(temporaryFolder, "render.wav");
        try
        {
            // 1. Durchgang: rechnen und messen.
            LoudnessMeter sourceMeter = new();
            sourceMeter.Prepare(sampleRate);
            Progress<double>? renderProgress = progress is null ? null : new Progress<double>(value => progress.Report(value * RenderShare));
            using (WaveFileWriter rendered = new(renderedPath, sampleRate, 2, WaveSampleFormat.IeeeFloat32Bit))
            {
                OfflineRenderer.Render(
                    project,
                    rendered,
                    options.StartBeat,
                    options.EndBeat,
                    sampleRate,
                    256,
                    options.TailSeconds,
                    workerThreadCount,
                    renderProgress,
                    audioFileResolver,
                    block => Measure(sourceMeter, block),
                    cancellationToken);
            }

            FlushMeter(sourceMeter, sampleRate);
            double sourceLufs = sourceMeter.IntegratedLufs;
            double gainDecibels = target is null || sourceLufs <= LoudnessMeter.SilenceLufs + 0.5 ? 0.0 : target.IntegratedLufs - sourceLufs;

            // 2. Durchgang: Verstärkung, Begrenzung, Zielformat. Liegt der True Peak danach noch zu hoch (Überschwinger
            // zwischen den Samples), wird die Obergrenze des Limiters gesenkt und noch einmal geschrieben.
            string finalSourcePath = options.IsCompressed ? Path.Combine(temporaryFolder, "encode.wav") : outputPath;
            double limiterCeiling = target?.TruePeakDecibels - 0.3 ?? 0.0;
            (double Lufs, double TruePeak, long Frames) written = default;
            for (int pass = 0; pass < MaximumLimiterPasses; pass++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                written = WriteFinal(renderedPath, finalSourcePath, options, sampleRate, gainDecibels, target is null ? null : limiterCeiling, cancellationToken);
                if (target is null || written.TruePeak <= target.TruePeakDecibels + 0.05)
                {
                    break;
                }

                limiterCeiling -= written.TruePeak - target.TruePeakDecibels + 0.1;
            }

            progress?.Report(0.95);
            if (options.IsCompressed)
            {
                encoder!.Encode(finalSourcePath, outputPath, options, cancellationToken);
            }

            progress?.Report(1.0);
            return new ExportedAudioFile(outputPath, trackName, TimeSpan.FromSeconds(written.Frames / (double)sampleRate), written.Lufs, written.TruePeak, gainDecibels);
        }
        catch
        {
            TryDelete(outputPath);
            throw;
        }
        finally
        {
            try
            {
                Directory.Delete(temporaryFolder, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Temporäre Dateien bleiben liegen; das System räumt sie auf.
            }
        }
    }

    private static (double Lufs, double TruePeak, long Frames) WriteFinal(
        string renderedPath,
        string outputPath,
        AudioExportOptions options,
        int sampleRate,
        double gainDecibels,
        double? limiterCeilingDecibels,
        CancellationToken cancellationToken)
    {
        LoudnessMeter resultMeter = new();
        resultMeter.Prepare(sampleRate);
        LimiterEffect? limiter = null;
        int latency = 0;
        if (limiterCeilingDecibels is double ceiling)
        {
            limiter = new LimiterEffect();
            limiter.SetParameter("inputGain", 0.0);
            limiter.SetParameter("ceiling", Math.Clamp(ceiling, -12.0, 0.0));
            limiter.SetParameter("release", 120.0);
            limiter.Prepare(sampleRate, BlockSize);
            latency = limiter.LatencySamples;
        }

        float gain = (float)AudioMath.DecibelsToGain(gainDecibels);
        long frames = 0;
        using (IAudioSampleSink sink = CreateSink(outputPath, options, sampleRate))
        using (FileStream input = new(renderedPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            input.Position = 44;
            byte[] bytes = new byte[BlockSize * 2 * sizeof(float)];
            float[] left = new float[BlockSize];
            float[] right = new float[BlockSize];
            float[] interleaved = new float[BlockSize * 2];
            int latencyToSkip = latency;
            int flushRemaining = latency;
            EffectTiming timing = new(sampleRate, sampleRate * 0.5, 0, true);
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int byteCount = input.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
                int frameCount = byteCount / (2 * sizeof(float));
                if (frameCount == 0)
                {
                    if (flushRemaining <= 0 || limiter is null)
                    {
                        break;
                    }

                    // Verzögerung des Limiters ausspielen.
                    frameCount = Math.Min(BlockSize, flushRemaining);
                    flushRemaining -= frameCount;
                    Array.Clear(left, 0, frameCount);
                    Array.Clear(right, 0, frameCount);
                }
                else
                {
                    for (int frame = 0; frame < frameCount; frame++)
                    {
                        left[frame] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(frame * 8)) * gain;
                        right[frame] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan((frame * 8) + 4)) * gain;
                    }
                }

                limiter?.Process(left.AsSpan(0, frameCount), right.AsSpan(0, frameCount), timing);
                int skip = Math.Min(latencyToSkip, frameCount);
                latencyToSkip -= skip;
                int outputFrames = frameCount - skip;
                if (outputFrames <= 0)
                {
                    continue;
                }

                for (int frame = 0; frame < outputFrames; frame++)
                {
                    interleaved[frame * 2] = left[skip + frame];
                    interleaved[(frame * 2) + 1] = right[skip + frame];
                }

                ReadOnlySpan<float> block = interleaved.AsSpan(0, outputFrames * 2);
                sink.WriteInterleavedSamples(block);
                Measure(resultMeter, block);
                frames += outputFrames;
            }
        }

        FlushMeter(resultMeter, sampleRate);
        return (resultMeter.IntegratedLufs, resultMeter.MaximumTruePeakDecibels, frames);
    }

    private static IAudioSampleSink CreateSink(string path, AudioExportOptions options, int sampleRate)
    {
        int bits = options.SampleFormat == WaveSampleFormat.Pcm16 ? 16 : 24;
        Dictionary<string, string> tags = new(StringComparer.Ordinal) { ["TITLE"] = options.Title, ["ARTIST"] = options.Artist };
        return options.Format switch
        {
            AudioExportFormat.Aiff => new AiffFileWriter(path, sampleRate, bits),
            AudioExportFormat.Flac => new FlacFileWriter(path, sampleRate, bits, tags),

            // Für Encoder: 24 Bit (MP3 über Windows braucht 16 Bit; das wandelt der Encoder selbst).
            AudioExportFormat.Mp3 or AudioExportFormat.OggVorbis or AudioExportFormat.Opus => new WaveFileWriter(path, sampleRate, 2, WaveSampleFormat.Pcm24),
            _ => new WaveFileWriter(path, sampleRate, 2, options.SampleFormat),
        };
    }

    private static void Measure(LoudnessMeter meter, ReadOnlySpan<float> interleaved)
    {
        int frames = interleaved.Length / 2;
        Span<float> left = frames <= 4096 ? stackalloc float[frames] : new float[frames];
        Span<float> right = frames <= 4096 ? stackalloc float[frames] : new float[frames];
        for (int frame = 0; frame < frames; frame++)
        {
            left[frame] = interleaved[frame * 2];
            right[frame] = interleaved[(frame * 2) + 1];
        }

        meter.Process(left, right);
    }

    // Letzte Messblöcke abschließen (der Messer veröffentlicht alle 100 ms).
    private static void FlushMeter(LoudnessMeter meter, int sampleRate)
    {
        float[] silence = new float[(sampleRate / 10) + 64];
        meter.Process(silence, silence);
    }

    private static string SanitizeFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new([.. name.Select(character => invalid.Contains(character) || character is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*' ? '_' : character)]);
        cleaned = cleaned.Trim().TrimEnd('.');
        return cleaned.Length == 0 ? "Export" : cleaned;
    }

    private static string UniqueName(string name, HashSet<string> usedNames)
    {
        string candidate = name;
        for (int suffix = 2; !usedNames.Add(candidate); suffix++)
        {
            candidate = name + " " + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return candidate;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Bleibt liegen.
        }
    }
}
