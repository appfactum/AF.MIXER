using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

public sealed class AudioTrackTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void WaveFile_RoundTripsPcm16AndFloat()
    {
        foreach (WaveSampleFormat format in new[] { WaveSampleFormat.Pcm16, WaveSampleFormat.IeeeFloat32Bit })
        {
            string path = Path.Combine(Path.GetTempPath(), $"afmixer-roundtrip-{Guid.NewGuid():N}.wav");
            try
            {
                using (WaveFileWriter writer = new(path, 44_100, 2, format))
                {
                    writer.WriteInterleavedSamples([0.5f, -0.25f, 0.0f, 0.75f]);
                }

                AudioSource source = WaveFileReader.Read(path);
                Assert.Equal(2, source.FrameCount);
                Assert.Equal(44_100, source.SampleRate);
                Assert.Equal(0.5f, source.Left[0], 3);
                Assert.Equal(0.75f, source.Right[1], 3);
            }
            finally
            {
                TestFiles.DeleteFile(path);
            }
        }
    }

    [Fact]
    public void Resample_KeepsDurationAndFrequency()
    {
        AudioSource tone = Sine(440.0, 44_100, 1.0);
        AudioSource resampled = AudioProcessing.Resample(tone, 48_000);

        Assert.InRange(resampled.FrameCount, 47_990, 48_010);
        Assert.InRange(EstimateFrequency(resampled), 435.0, 445.0);
    }

    [Fact]
    public void Stretch_ChangesLengthButNotPitch_AndTransposeChangesPitchButNotLength()
    {
        AudioSource tone = Sine(440.0, SampleRate, 1.0);
        AudioSource slower = AudioProcessing.StretchAndTranspose(tone, 1.5, 0);
        AudioSource higher = AudioProcessing.StretchAndTranspose(tone, 1.0, 12);

        Assert.InRange(slower.FrameCount, (int)(SampleRate * 1.49), (int)(SampleRate * 1.51));
        Assert.InRange(EstimateFrequency(slower), 425.0, 455.0);
        Assert.InRange(higher.FrameCount, (int)(SampleRate * 0.98), (int)(SampleRate * 1.02));
        Assert.InRange(EstimateFrequency(higher), 850.0, 910.0);
        Assert.Equal(-3, AudioProcessing.SemitonesBetweenKeys(0, 9));
        Assert.Equal(2, AudioProcessing.SemitonesBetweenKeys(0, 2));
    }

    [Fact]
    public void AudioClip_PlaysOnAnAudioTrack()
    {
        string path = WriteToneFile(220.0, 1.0);
        try
        {
            ProjectDocument project = AudioProject(path, startBeat: 1.0);
            using PlaybackEngine engine = new(project, workerThreadCount: 0);
            engine.Prepare(SampleRate, BlockSize);
            engine.RefreshAudioClips(engine.Tracks[0]);
            engine.Play();

            float beforeClip = RenderPeak(engine, 0.45);
            RenderPeak(engine, 0.1);
            float insideClip = RenderPeak(engine, 0.3);

            Assert.True(engine.Tracks[0].IsAudioTrack);
            Assert.True(beforeClip < 1e-4f, $"before {beforeClip}");
            Assert.True(insideClip > 0.05f, $"inside {insideClip}");
        }
        finally
        {
            TestFiles.DeleteFile(path);
            AudioSourceCache.Shared.Forget(path);
        }
    }

    [Fact]
    public void LiveInput_IsMonitoredAndRecordedWithItsPosition()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        project.Tracks.Add(new TrackDefinition { Name = "Gesang", InstrumentKind = InstrumentKind.Audio, AudioInputChannel = 0, IsRecordArmed = true });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        engine.LiveInput.Configure(2);
        RecordingTap tap = engine.StartAudioRecording(engine.Tracks[0])!;
        engine.Play();

        float[] input = new float[BlockSize * 2];
        Array.Fill(input, 0.5f);
        float monitoredPeak = 0f;
        for (int block = 0; block < 40; block++)
        {
            engine.LiveInput.Write(input, 2);
            monitoredPeak = MathF.Max(monitoredPeak, RenderPeak(engine, BlockSize / (double)SampleRate));
        }

        PlaybackEngine.StopAudioRecording(engine.Tracks[0]);
        float[] drained = new float[BlockSize * 40];
        int frames = tap.Drain(drained);

        Assert.True(monitoredPeak > 0.1f, $"monitor {monitoredPeak}");
        Assert.True(frames > BlockSize * 30, $"frames {frames}");
        Assert.Contains(drained.Take(frames), sample => Math.Abs(sample - 0.5f) < 1e-6);
        Assert.Equal(0L, tap.Segments[0].TimelineSample);
    }

    [Fact]
    public void Launcher_StartsOnTheNextBarAndLoops()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        project.Tracks.Add(new TrackDefinition { Name = "Lead", PresetIdentifier = "classic-lead" });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        engine.StopsAtSongEnd = false;
        engine.Play();
        RenderPeak(engine, 0.25);

        MidiClipDefinition loop = new() { LengthBeats = 1.0, Notes = [new NoteDefinition { StartBeat = 0.0, LengthBeats = 0.5, NoteNumber = 60, Velocity = 0.9 }] };
        engine.Launch(engine.Tracks[0], loop);
        Assert.NotNull(engine.Tracks[0].Launcher.PendingClip);
        float beforeBar = RenderPeak(engine, 1.5);
        float afterBar = RenderPeak(engine, 1.0);

        Assert.True(beforeBar < 1e-4f, $"before {beforeBar}");
        Assert.True(afterBar > 0.01f, $"after {afterBar}");
        Assert.True(ReferenceEquals(loop, engine.Tracks[0].Launcher.ActiveClip));
        Assert.InRange(engine.Tracks[0].Launcher.Progress(engine.PositionSamples, engine.SamplesPerBeat), 0.0, 1.0);

        engine.Stop();
        RenderPeak(engine, 0.01);
        Assert.Null(engine.Tracks[0].Launcher.ActiveClip);
    }

    [Fact]
    public void RenderLoop_HasExactlyTheLoopLength()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        TrackDefinition track = new() { Name = "Bass", PresetIdentifier = "classic-lead" };
        for (int repeat = 0; repeat < 2; repeat++)
        {
            track.Clips.Add(new MidiClipDefinition { StartBeat = repeat * 4.0, LengthBeats = 4.0, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 48, Velocity = 0.8 }] });
        }

        project.Tracks.Add(track);
        AudioSource loop = OfflineRenderer.RenderLoop(project, 4.0, SampleRate);

        Assert.Equal(SampleRate * 2, loop.FrameCount);
        Assert.True(loop.Left.Max(MathF.Abs) > 0.01f);
    }

    private static ProjectDocument AudioProject(string path, double startBeat)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        TrackDefinition track = new() { Name = "Audio", InstrumentKind = InstrumentKind.Audio, AudioInputChannel = -1 };
        track.Clips.Add(new MidiClipDefinition
        {
            Name = "Take",
            StartBeat = startBeat,
            LengthBeats = 2.0,
            Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { Name = "Take 1", FilePath = path }] },
        });
        project.Tracks.Add(track);
        return project;
    }

    private static string WriteToneFile(double frequency, double seconds)
    {
        string path = Path.Combine(Path.GetTempPath(), $"afmixer-tone-{Guid.NewGuid():N}.wav");
        AudioSource tone = Sine(frequency, SampleRate, seconds);
        using WaveFileWriter writer = new(path, SampleRate, 1);
        writer.WriteInterleavedSamples(tone.Left);
        return path;
    }

    private static AudioSource Sine(double frequency, int sampleRate, double seconds)
    {
        float[] samples = new float[(int)(sampleRate * seconds)];
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = (float)(0.5 * Math.Sin(2 * Math.PI * frequency * index / sampleRate));
        }

        return new AudioSource(samples, samples, sampleRate);
    }

    private static double EstimateFrequency(AudioSource source)
    {
        int start = source.FrameCount / 4;
        int end = source.FrameCount * 3 / 4;
        int crossings = 0;
        for (int index = start + 1; index < end; index++)
        {
            if (source.Left[index - 1] < 0 && source.Left[index] >= 0)
            {
                crossings++;
            }
        }

        return crossings / ((end - start) / source.SampleRate);
    }

    private static float RenderPeak(PlaybackEngine engine, double seconds)
    {
        float[] block = new float[BlockSize * 2];
        int blocks = Math.Max(1, (int)Math.Round(seconds * SampleRate / BlockSize));
        float peak = 0f;
        for (int index = 0; index < blocks; index++)
        {
            engine.RenderInterleaved(block);
            peak = MathF.Max(peak, block.Max(MathF.Abs));
        }

        return peak;
    }
}
