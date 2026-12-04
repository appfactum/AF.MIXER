using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using Xunit;

namespace AF.Mixer.Tests.Engine;

/// <summary>Etappe 13: Vorzähler, Aufnahmefenster, Comp, Überblendungen, Rückwärts, Warp mit Tempokarte und Markern.</summary>
public sealed class RecordingAndClipAudioTests : IDisposable
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 512;
    private readonly List<string> _files = [];

    public void Dispose()
    {
        foreach (string file in _files)
        {
            AudioSourceCache.Shared.Forget(file);
            TestFiles.DeleteFile(file);
        }
    }

    [Fact]
    public void CountIn_ClicksBarsBeforeThePlaybackStarts()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        project.Tracks.Add(new TrackDefinition { Name = "Lead", PresetIdentifier = "classic-lead", Clips = [new MidiClipDefinition { LengthBeats = 32 }] });
        using PlaybackEngine engine = CreateEngine(project);
        Assert.False(engine.Metronome.IsEnabled);

        engine.PlayWithCountIn(1);
        Assert.True(engine.IsCountingIn);
        List<long> onsets = RenderOnsets(engine, (int)(1.9 * SampleRate));

        // 4/4 bei 120 BPM: vier Klicks im Abstand von 0,5 s, die Position steht.
        Assert.Equal(4, onsets.Count);
        for (int index = 1; index < onsets.Count; index++)
        {
            Assert.InRange(onsets[index] - onsets[0], (index * 24_000) - 2, (index * 24_000) + 2);
        }

        Assert.Equal(0.0, engine.PositionBeats, 9);
        Assert.True(engine.IsCountingIn);

        RenderOnsets(engine, SampleRate);
        Assert.False(engine.IsCountingIn);
        Assert.InRange(engine.PositionBeats, 1.75, 1.85);
    }

    [Fact]
    public void CountIn_EndsOnStop()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 100.0, TimeSignatureNumerator = 3 };
        using PlaybackEngine engine = CreateEngine(project);
        engine.PlayWithCountIn(2);
        RenderOnsets(engine, BlockSize * 4);
        engine.Stop();
        RenderOnsets(engine, BlockSize);

        Assert.False(engine.IsCountingIn);
        Assert.False(engine.IsPlaying);
    }

    [Fact]
    public void RecordingWindow_RecordsOnlyThePunchRange()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        project.Tracks.Add(new TrackDefinition { Name = "Gesang", InstrumentKind = InstrumentKind.Audio, AudioInputChannel = 0, IsRecordArmed = true });
        using PlaybackEngine engine = CreateEngine(project);
        engine.LiveInput.Configure(2);
        engine.SetRecordingWindow(1.0, 2.0);
        RecordingTap tap = engine.StartAudioRecording(engine.Tracks[0])!;
        engine.Play();

        float[] input = new float[BlockSize * 2];
        Array.Fill(input, 0.5f);
        float[] output = new float[BlockSize * 2];
        for (int block = 0; block < (int)(1.5 * SampleRate / BlockSize); block++)
        {
            engine.LiveInput.Write(input, 2);
            engine.RenderInterleaved(output);
        }

        PlaybackEngine.StopAudioRecording(engine.Tracks[0]);
        float[] drained = new float[SampleRate * 2];
        int frames = tap.Drain(drained);

        // Schlag 1–2 bei 120 BPM = Sample 24 000 bis 48 000.
        Assert.Equal(24_000, frames);
        Assert.Equal(24_000L, Assert.Single(tap.Segments).TimelineSample);
    }

    [Fact]
    public void Comp_PlaysEachRangeFromItsTakeWithShortCrossfades()
    {
        string first = WriteConstantFile(0.25f, 3.0);
        string second = WriteConstantFile(0.5f, 3.0);
        ProjectDocument project = AudioProject(new AudioClipContent
        {
            Takes = [new AudioTakeDefinition { Name = "Take 1", FilePath = first }, new AudioTakeDefinition { Name = "Take 2", FilePath = second }],
            CompSegments = [new AudioCompSegment { StartBeat = 0.0, TakeIndex = 0 }, new AudioCompSegment { StartBeat = 2.0, TakeIndex = 1 }],
        }, lengthBeats: 4.0);
        using PlaybackEngine engine = CreateEngine(project);
        engine.RefreshAudioClips(engine.Tracks[0]);

        IReadOnlyList<AudioClipPlayback> playbacks = engine.CreatePlaybacks(project.Tracks[0].Clips[0]);
        Assert.Equal(2, playbacks.Count);
        Assert.Equal(FadeCurve.EqualPower, playbacks[0].FadeOutCurve);
        Assert.True(playbacks[0].EndBeat > 2.0 && playbacks[1].StartBeat < 2.0);

        engine.Play();
        float[] rendered = RenderLeft(engine, 2 * SampleRate);

        // Grenze bei Schlag 2 = Sample 48 000; davor Take 1 (0,25), danach Take 2 (0,5), dazwischen 10 ms Überblendung.
        Assert.True(rendered[12_000] > 0.05f, $"level {rendered[12_000]}");
        Assert.Equal(1.0, rendered[47_000] / rendered[12_000], 2);
        Assert.Equal(2.0, rendered[49_000] / rendered[12_000], 2);
        Assert.Equal(2.0, rendered[90_000] / rendered[12_000], 2);
        Assert.InRange(rendered[48_000] / rendered[12_000], 1.0, 2.2);
    }

    [Fact]
    public void CompSegments_MergeNeighboursAndUseTheActiveTakeBeforeTheFirstRange()
    {
        string first = WriteConstantFile(0.25f, 3.0);
        string second = WriteConstantFile(0.5f, 3.0);
        ProjectDocument project = AudioProject(new AudioClipContent
        {
            Takes = [new AudioTakeDefinition { FilePath = first }, new AudioTakeDefinition { FilePath = second }],
            ActiveTakeIndex = 1,
            CompSegments = [new AudioCompSegment { StartBeat = 1.0, TakeIndex = 1 }, new AudioCompSegment { StartBeat = 3.0, TakeIndex = 0 }],
        }, lengthBeats: 4.0);
        using PlaybackEngine engine = CreateEngine(project);

        IReadOnlyList<AudioClipPlayback> playbacks = engine.CreatePlaybacks(project.Tracks[0].Clips[0]);

        Assert.Equal(2, playbacks.Count);
        Assert.Equal(0.0, playbacks[0].StartBeat, 9);
        Assert.InRange(playbacks[1].StartBeat, 2.95, 3.0);
        Assert.Single(engine.CreatePlaybacks(project.Tracks[0].Clips[0], ignoreComp: true));
    }

    [Fact]
    public void OverlappingClips_CrossfadeWithEqualPower()
    {
        AudioSource source = new(new float[10], new float[10], SampleRate);
        MidiClipDefinition firstClip = new();
        MidiClipDefinition secondClip = new();
        AudioClipPlayback first = new(0.0, 4.0, source, 0, 1f, 0.0, 0.0, Owner: firstClip);
        AudioClipPlayback second = new(3.0, 4.0, source, 0, 1f, 0.0, 0.0, Owner: secondClip);
        AudioClipPlayback inside = new(1.0, 1.0, source, 0, 1f, 0.0, 0.0, Owner: new MidiClipDefinition());

        IReadOnlyList<AudioClipPlayback> result = PlaybackEngine.ApplyOverlapCrossfades([second, inside, first]);

        AudioClipPlayback fadedFirst = result.Single(playback => ReferenceEquals(playback.Owner, firstClip));
        AudioClipPlayback fadedSecond = result.Single(playback => ReferenceEquals(playback.Owner, secondClip));
        Assert.Equal((1.0, FadeCurve.EqualPower), (fadedFirst.FadeOutBeats, fadedFirst.FadeOutCurve));
        Assert.Equal((1.0, FadeCurve.EqualPower), (fadedSecond.FadeInBeats, fadedSecond.FadeInCurve));
        Assert.Equal(0.0, result.Single(playback => playback.LengthBeats == 1.0).FadeInBeats);
    }

    [Fact]
    public void FadeCurves_EqualPowerKeepsTheSumOfPowers()
    {
        Assert.Equal(0.5f, AudioTrackNode.FadeGain(0.5, FadeCurve.Linear), 6);
        for (double position = 0.0; position <= 1.0; position += 0.125)
        {
            float fadeIn = AudioTrackNode.FadeGain(position, FadeCurve.EqualPower);
            float fadeOut = AudioTrackNode.FadeGain(1.0 - position, FadeCurve.EqualPower);
            Assert.Equal(1.0, (fadeIn * fadeIn) + (fadeOut * fadeOut), 5);
        }
    }

    [Fact]
    public void ReversedClip_PlaysItsRangeBackwards()
    {
        string ramp = WriteRampFile(1.0);
        ProjectDocument project = AudioProject(new AudioClipContent { Takes = [new AudioTakeDefinition { FilePath = ramp }], IsReversed = true }, lengthBeats: 1.0);
        using PlaybackEngine engine = CreateEngine(project);

        AudioClipPlayback playback = Assert.Single(engine.CreatePlaybacks(project.Tracks[0].Clips[0]));

        // Ein Schlag bei 120 BPM = 24 000 Frames des Anstiegs 0 … 0,5, rückwärts.
        Assert.Equal(0, playback.SourceOffsetFrames);
        Assert.Equal(24_000, playback.Source.FrameCount);
        Assert.True(playback.Source.Left[0] > playback.Source.Left[23_999]);
        Assert.Equal(RampValue(23_999), playback.Source.Left[0], 4);
    }

    [Fact]
    public void WarpedClip_FollowsATempoChangeInsideTheClip()
    {
        // Quelle 120 BPM mit einem Klick je Schlag (alle 0,5 s); das Projekt wechselt nach zwei Schlägen auf 60 BPM.
        string clicks = WriteClicksAt([0.0, 0.5, 1.0, 1.5], 3.0);
        ProjectDocument project = AudioProject(new AudioClipContent { Takes = [new AudioTakeDefinition { FilePath = clicks }], IsWarped = true, SourceTempoBeatsPerMinute = 120.0 }, lengthBeats: 4.0);
        project.TempoChanges.Add(new TempoChangeDefinition { Beat = 2.0, BeatsPerMinute = 60.0 });
        using PlaybackEngine engine = CreateEngine(project);
        MidiClipDefinition clip = project.Tracks[0].Clips[0];
        Assert.True(ClipAudioRenderer.NeedsAlignedRendering(clip.Audio!, engine.TempoMap, clip.StartBeat, clip.LengthBeats));

        AudioClipPlayback playback = Assert.Single(engine.CreatePlaybacks(clip));

        // Schläge 0, 1, 2 bei 0; 0,5; 1 s, Schlag 3 bei 2 s; Länge 1 + 2 s.
        Assert.Equal(3 * SampleRate, playback.Source.FrameCount);
        List<long> onsets = Onsets(playback.Source.Left);
        long[] expected = [0, 24_000, 48_000, 96_000];
        Assert.Equal(expected.Length, onsets.Count);
        // WSOLA verschmiert Einschwingvorgänge um bis zu ein halbes Fenster (≈ 22 ms).
        for (int index = 0; index < expected.Length; index++)
        {
            Assert.InRange(onsets[index], expected[index] - 1200, expected[index] + 1200);
        }
    }

    [Fact]
    public void WarpMarkers_PullAHitOntoTheGrid()
    {
        AudioClipContent audio = new() { IsWarped = true, SourceTempoBeatsPerMinute = 120.0, WarpMarkers = [new WarpMarker { SourceSeconds = 0.6, Beat = 1.0 }] };

        Assert.Equal(0.3, ClipAudioRenderer.BeatToSourceSeconds(audio, 0.5), 9);
        Assert.Equal(0.6, ClipAudioRenderer.BeatToSourceSeconds(audio, 1.0), 9);
        Assert.Equal(1.1, ClipAudioRenderer.BeatToSourceSeconds(audio, 2.0), 9);
        Assert.Equal(1.0, ClipAudioRenderer.SourceSecondsToBeat(audio, 0.6), 9);
        Assert.Equal(3.0, ClipAudioRenderer.SourceSecondsToBeat(audio, 1.6), 9);

        // Ein Klick bei 0,6 s in der Quelle liegt danach genau auf Schlag 1 (0,5 s bei 120 BPM).
        string clicks = WriteClicksAt([0.0, 0.6], 2.0);
        audio.Takes.Add(new AudioTakeDefinition { FilePath = clicks });
        ProjectDocument project = AudioProject(audio, lengthBeats: 2.0);
        using PlaybackEngine engine = CreateEngine(project);
        AudioClipPlayback playback = Assert.Single(engine.CreatePlaybacks(project.Tracks[0].Clips[0]));
        List<long> onsets = Onsets(playback.Source.Left);
        Assert.Equal(2, onsets.Count);
        Assert.InRange(onsets[1], 24_000 - 1200, 24_000 + 1200);
    }

    [Fact]
    public void InvalidWarpMarkers_AreIgnored()
    {
        AudioClipContent audio = new()
        {
            SourceTempoBeatsPerMinute = 120.0,
            WarpMarkers = [new WarpMarker { Beat = 2.0, SourceSeconds = 1.0 }, new WarpMarker { Beat = 3.0, SourceSeconds = 0.8 }, new WarpMarker { Beat = 0.0, SourceSeconds = 5.0 }],
        };

        Assert.Equal(2, ClipAudioRenderer.EffectiveMarkers(audio).Count);
    }

    [Fact]
    public void ConstantTempoWarp_UsesTheSharedFastPath()
    {
        TempoMap tempo = TempoMap.Constant(100.0);
        AudioClipContent audio = new() { IsWarped = true, SourceTempoBeatsPerMinute = 120.0 };

        Assert.False(ClipAudioRenderer.NeedsAlignedRendering(audio, tempo, 0.0, 8.0));
        audio.IsReversed = true;
        Assert.True(ClipAudioRenderer.NeedsAlignedRendering(audio, tempo, 0.0, 8.0));
    }

    [Fact]
    public void MeasurePeak_ReportsTheLoudestSampleOfTheClip()
    {
        string file = WriteConstantFile(0.5f, 1.0);
        ProjectDocument project = AudioProject(new AudioClipContent { Takes = [new AudioTakeDefinition { FilePath = file }] }, lengthBeats: 1.0);
        using PlaybackEngine engine = CreateEngine(project);

        Assert.Equal(20.0 * Math.Log10(0.5), engine.MeasurePeakDecibels(project.Tracks[0].Clips[0])!.Value, 3);
        Assert.Null(engine.MeasurePeakDecibels(new MidiClipDefinition()));
    }

    [Fact]
    public void StretchToMap_WithIdentityMapKeepsTheLength()
    {
        AudioSource source = new([.. Enumerable.Range(0, 9600).Select(index => (float)Math.Sin(index * 0.05))], new float[9600], SampleRate);

        AudioSource stretched = AudioProcessing.StretchToMap(source, position => position, 9600);

        Assert.Equal(9600, stretched.FrameCount);
        Assert.InRange(stretched.Left[4800], (float)Math.Sin(4800 * 0.05) - 0.05f, (float)Math.Sin(4800 * 0.05) + 0.05f);
    }

    [Fact]
    public void ProjectSerializer_KeepsCompWarpReverseFadesAndPunch()
    {
        ProjectDocument project = AudioProject(new AudioClipContent
        {
            Takes = [new AudioTakeDefinition { FilePath = "a.wav" }, new AudioTakeDefinition { FilePath = "b.wav" }],
            CompSegments = [new AudioCompSegment { StartBeat = 1.5, TakeIndex = 1 }],
            WarpMarkers = [new WarpMarker { Beat = 2.0, SourceSeconds = 1.1 }],
            IsReversed = true,
            FadeInCurve = FadeCurve.EqualPower,
        }, lengthBeats: 4.0);
        project.IsPunchEnabled = true;
        project.PunchStartBeat = 8.0;
        project.PunchEndBeat = 12.0;

        ProjectDocument loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        AudioClipContent audio = loaded.Tracks[0].Clips[0].Audio!;

        Assert.Equal((1.5, 1), (Assert.Single(audio.CompSegments).StartBeat, audio.CompSegments[0].TakeIndex));
        Assert.Equal((2.0, 1.1), (Assert.Single(audio.WarpMarkers).Beat, audio.WarpMarkers[0].SourceSeconds));
        Assert.True(audio.IsReversed);
        Assert.Equal(FadeCurve.EqualPower, audio.FadeInCurve);
        Assert.Equal((true, 8.0, 12.0), (loaded.IsPunchEnabled, loaded.PunchStartBeat, loaded.PunchEndBeat));
        Assert.Equal(1, audio.Clone().CompSegments[0].TakeIndex);
    }

    private static PlaybackEngine CreateEngine(ProjectDocument project)
    {
        PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        return engine;
    }

    private static ProjectDocument AudioProject(AudioClipContent audio, double lengthBeats)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        TrackDefinition track = new() { Name = "Audio", InstrumentKind = InstrumentKind.Audio, AudioInputChannel = -1 };
        track.Clips.Add(new MidiClipDefinition { Name = "Clip", StartBeat = 0.0, LengthBeats = lengthBeats, Audio = audio });
        project.Tracks.Add(track);
        return project;
    }

    private string WriteConstantFile(float value, double seconds)
    {
        float[] samples = new float[(int)(seconds * SampleRate)];
        Array.Fill(samples, value);
        return WriteFile(samples);
    }

    private static float RampValue(int index) => 0.5f * index / SampleRate;

    private string WriteRampFile(double seconds) => WriteFile([.. Enumerable.Range(0, (int)(seconds * SampleRate)).Select(RampValue)]);

    private string WriteClicksAt(double[] times, double seconds)
    {
        float[] samples = new float[(int)(seconds * SampleRate)];
        foreach (double time in times)
        {
            int start = (int)(time * SampleRate);
            for (int index = 0; index < 480 && start + index < samples.Length; index++)
            {
                samples[start + index] = 0.8f * (float)Math.Sin(2 * Math.PI * 1000 * index / SampleRate) * (1f - (index / 480f));
            }
        }

        return WriteFile(samples);
    }

    private string WriteFile(float[] samples)
    {
        string path = Path.Combine(Path.GetTempPath(), $"afmixer-clip-{Guid.NewGuid():N}.wav");
        using (WaveFileWriter writer = new(path, SampleRate, 1))
        {
            writer.WriteInterleavedSamples(samples);
        }

        _files.Add(path);
        return path;
    }

    private static float[] RenderLeft(PlaybackEngine engine, int frames)
    {
        float[] left = new float[frames];
        float[] block = new float[BlockSize * 2];
        for (int offset = 0; offset < frames; offset += BlockSize)
        {
            engine.RenderInterleaved(block);
            for (int frame = 0; frame < BlockSize && offset + frame < frames; frame++)
            {
                left[offset + frame] = block[frame * 2];
            }
        }

        return left;
    }

    private static List<long> RenderOnsets(PlaybackEngine engine, int frames) => Onsets(RenderLeft(engine, frames));

    // Einsatz: Pegel über 0,02 nach mindestens 4000 Samples Ruhe.
    private static List<long> Onsets(float[] samples)
    {
        List<long> onsets = [];
        long lastLoud = -10_000;
        for (int index = 0; index < samples.Length; index++)
        {
            if (Math.Abs(samples[index]) > 0.02f)
            {
                if (index - lastLoud > 4000)
                {
                    onsets.Add(index);
                }

                lastLoud = index;
            }
        }

        return onsets;
    }
}
