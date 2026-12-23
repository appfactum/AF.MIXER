using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Aufnahme einer Audiospur: Ein Hintergrund-Thread schreibt den Puffer der Engine fortlaufend in eine WAV-Datei
/// (32 Bit Float). Beim Beenden entsteht daraus ein Clip – bei Schleifen-Aufnahmen mit einem Take je Durchgang.
/// </summary>
public sealed class AudioRecordingSession : IDisposable
{
    /// <summary>Kürzer angefangene letzte Schleifendurchgänge zählen nicht als Take (Sekunden).</summary>
    private const double MinimumTakeSeconds = 0.5;

    private readonly PlaybackEngine _playbackEngine;
    private readonly RecordingTap _tap;
    private readonly WaveFileWriter _writer;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Task _writerTask;
    private bool _isFinished;

    private AudioRecordingSession(PlaybackEngine playbackEngine, TrackRuntime track, RecordingTap tap, string filePath)
    {
        _playbackEngine = playbackEngine;
        Track = track;
        _tap = tap;
        FilePath = filePath;
        SampleRate = (int)Math.Round(playbackEngine.SampleRate);
        _writer = new WaveFileWriter(filePath, SampleRate, tap.ChannelCount);
        _writerTask = Task.Run(WriteLoop);
    }

    /// <summary>Spur.</summary>
    public TrackRuntime Track { get; }

    /// <summary>Datei der Aufnahme.</summary>
    public string FilePath { get; }

    /// <summary>Abtastrate der Datei.</summary>
    public int SampleRate { get; }

    /// <summary>Verlorene Frames (Festplatte zu langsam).</summary>
    public long DroppedFrames => _tap.DroppedFrames;

    /// <summary>Beginnt die Aufnahme einer Spur; null, wenn sie keinen Eingang hat.</summary>
    public static AudioRecordingSession? Start(PlaybackEngine playbackEngine, TrackRuntime track, string folder)
    {
        ArgumentNullException.ThrowIfNull(playbackEngine);
        ArgumentNullException.ThrowIfNull(track);
        if (playbackEngine.StartAudioRecording(track) is not RecordingTap tap)
        {
            return null;
        }

        Directory.CreateDirectory(folder);
        string safeName = string.Concat(track.Definition.Name.Select(character => Path.GetInvalidFileNameChars().Contains(character) ? '_' : character));
        string filePath = Path.Combine(folder, $"{safeName} {DateTime.Now:yyyy-MM-dd HH-mm-ss}.wav");
        return new AudioRecordingSession(playbackEngine, track, tap, filePath);
    }

    /// <summary>
    /// Beendet die Aufnahme und baut den Clip. Die Verzögerung zwischen Hören und Aufnehmen
    /// (<paramref name="latencyFrames"/>) wird ausgeglichen: Der Clip beginnt dort, wo der Musiker gespielt hat.
    /// </summary>
    /// <returns>Der Clip oder null, wenn nichts aufgenommen wurde.</returns>
    public MidiClipDefinition? Finish(long latencyFrames, string clipName, string takeNameFormat)
    {
        if (_isFinished)
        {
            return null;
        }

        _isFinished = true;
        PlaybackEngine.StopAudioRecording(Track);
        _cancellation.Cancel();
        _writerTask.Wait();
        DrainRemaining();
        long totalFrames = _writer.WrittenFrameCount;
        _writer.Dispose();
        AudioSourceCache.Shared.Forget(FilePath);
        IReadOnlyList<(long FileFrame, long TimelineSample)> segments = _tap.Segments;
        if (totalFrames <= latencyFrames || segments.Count == 0)
        {
            TryDelete(FilePath);
            return null;
        }

        double engineToFile = SampleRate / _playbackEngine.SampleRate;

        // Abschnitte (je Schleifendurchgang einer) mit ihrer Länge in Frames.
        List<(long FileFrame, long Timeline, long Frames)> passes = [];
        for (int index = 0; index < segments.Count; index++)
        {
            long end = index + 1 < segments.Count ? segments[index + 1].FileFrame : totalFrames;
            long frames = end - segments[index].FileFrame;
            if (frames > latencyFrames / 4)
            {
                passes.Add((segments[index].FileFrame, segments[index].TimelineSample, frames));
            }
        }

        if (passes.Count == 0)
        {
            TryDelete(FilePath);
            return null;
        }

        // Kurz nach dem Schleifenanfang gestoppt: Der angefangene Durchgang ist kein Take, wenn es vollständige gibt.
        bool isSinglePass = passes.Count == 1;
        long longestPass = passes.Max(pass => pass.Frames);
        if (passes[^1].Frames < Math.Min(longestPass, MinimumTakeSeconds * SampleRate))
        {
            passes.RemoveAt(passes.Count - 1);
        }

        long clipStart = passes.Min(pass => pass.Timeline);
        long clipEnd = passes.Max(pass => pass.Timeline + pass.Frames - (isSinglePass ? latencyFrames : 0));
        AudioClipContent audio = new() { IsWarped = false, SourceTempoBeatsPerMinute = _playbackEngine.Project.TempoBeatsPerMinute };
        for (int passIndex = 0; passIndex < passes.Count; passIndex++)
        {
            (long fileFrame, long timeline, _) = passes[passIndex];
            long offsetFrames = fileFrame + (clipStart - timeline) + latencyFrames;
            audio.Takes.Add(new AudioTakeDefinition
            {
                Name = string.Format(CultureInfo.CurrentCulture, takeNameFormat, passIndex + 1),
                FilePath = FilePath,
                FileOffsetSeconds = offsetFrames * engineToFile / SampleRate,
            });
        }

        // Es spielt der letzte Take, der mindestens halb so lang ist wie der längste (sonst bliebe der Rest des Clips still).
        audio.ActiveTakeIndex = passes.FindLastIndex(pass => pass.Frames * 2 >= longestPass);
        return new MidiClipDefinition
        {
            Name = clipName,
            StartBeat = _playbackEngine.SampleToBeat(clipStart),
            LengthBeats = Math.Max(0.25, _playbackEngine.SampleToBeat(clipEnd) - _playbackEngine.SampleToBeat(clipStart)),
            Audio = audio,
        };
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_isFinished)
        {
            _isFinished = true;
            PlaybackEngine.StopAudioRecording(Track);
            _cancellation.Cancel();
            _writerTask.Wait();
            _writer.Dispose();
            TryDelete(FilePath);
        }

        _cancellation.Dispose();
    }

    private static void TryDelete(string filePath)
    {
        try
        {
            File.Delete(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Bleibt liegen.
        }
    }

    private void WriteLoop()
    {
        float[] buffer = new float[16_384 * _tap.ChannelCount];
        while (!_cancellation.IsCancellationRequested)
        {
            int frames = _tap.Drain(buffer);
            if (frames > 0)
            {
                _writer.WriteInterleavedSamples(buffer.AsSpan(0, frames * _tap.ChannelCount));
            }
            else
            {
                Thread.Sleep(10);
            }
        }
    }

    private void DrainRemaining()
    {
        float[] buffer = new float[16_384 * _tap.ChannelCount];
        int frames;
        while ((frames = _tap.Drain(buffer)) > 0)
        {
            _writer.WriteInterleavedSamples(buffer.AsSpan(0, frames * _tap.ChannelCount));
        }
    }
}
