using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using Xunit;

namespace AF.Mixer.Tests.Engine;

/// <summary>Tempokarte, Taktartkarte und ihre Wirkung auf Wiedergabe, Noten, Metronom und Export.</summary>
public sealed class TempoMapTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 512;

    [Fact]
    public void ConstantTempo_ConvertsBeatsAndSeconds()
    {
        TempoMap map = TempoMap.Constant(120.0);

        Assert.True(map.IsConstant);
        Assert.Equal(2.0, map.BeatToSeconds(4.0), 9);
        Assert.Equal(4.0, map.SecondsToBeat(2.0), 9);
        Assert.Equal(96_000, map.BeatToSample(4.0, SampleRate));
        Assert.Equal(120.0, map.TempoAt(1000.0), 9);
    }

    [Fact]
    public void TempoJump_ChangesTheSpeedFromItsBeat()
    {
        TempoMap map = TempoMap.FromProject(ProjectWithChanges(120.0, new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 60.0 }));

        Assert.False(map.IsConstant);
        Assert.Equal(120.0, map.TempoAt(3.99), 9);
        Assert.Equal(60.0, map.TempoAt(4.0), 9);

        // 4 Schläge bei 120 = 2 s, danach 1 s je Schlag.
        Assert.Equal(2.0, map.BeatToSeconds(4.0), 9);
        Assert.Equal(4.0, map.BeatToSeconds(6.0), 9);
        Assert.Equal(6.0, map.SecondsToBeat(4.0), 9);
    }

    [Fact]
    public void TempoRamp_IntegratesTheGlide()
    {
        // 60 → 120 BPM über 4 Schläge: Tempo linear im Schlag, Dauer = 60/15 · ln(2).
        TempoMap map = TempoMap.FromProject(ProjectWithChanges(60.0, new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 120.0, IsRamp = true }));

        Assert.Equal(90.0, map.TempoAt(2.0), 9);
        Assert.Equal(4.0 * Math.Log(2.0), map.BeatToSeconds(4.0), 9);

        // Numerische Kontrolle: Summe kleiner Schritte.
        double numericSeconds = 0.0;
        const int Steps = 100_000;
        for (int stepIndex = 0; stepIndex < Steps; stepIndex++)
        {
            double beat = (stepIndex + 0.5) * 4.0 / Steps;
            numericSeconds += 60.0 / map.TempoAt(beat) * (4.0 / Steps);
        }

        Assert.Equal(numericSeconds, map.BeatToSeconds(4.0), 6);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.5)]
    [InlineData(3.999)]
    [InlineData(4.0)]
    [InlineData(7.25)]
    [InlineData(12.0)]
    [InlineData(40.0)]
    public void SecondsToBeat_InvertsBeatToSeconds(double beat)
    {
        TempoMap map = TempoMap.FromProject(ProjectWithChanges(
            100.0,
            new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 140.0, IsRamp = true },
            new TempoChangeDefinition { Beat = 8.0, BeatsPerMinute = 70.0 },
            new TempoChangeDefinition { Beat = 16.0, BeatsPerMinute = 70.0, IsRamp = true },
            new TempoChangeDefinition { Beat = 20.0, BeatsPerMinute = 180.0, IsRamp = true }));

        Assert.Equal(beat, map.SecondsToBeat(map.BeatToSeconds(beat)), 6);
    }

    [Fact]
    public void FromProject_SortsChangesClampsTemposAndIgnoresBeatZero()
    {
        ProjectDocument project = ProjectWithChanges(
            120.0,
            new TempoChangeDefinition { Beat = 8.0, BeatsPerMinute = 1000.0 },
            new TempoChangeDefinition { Beat = 0.0, BeatsPerMinute = 50.0 },
            new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 5.0 });

        TempoMap map = TempoMap.FromProject(project);

        Assert.Equal(3, map.PointCount);
        Assert.Equal(120.0, map.PointTempo(0), 9);
        Assert.Equal(4.0, map.PointBeat(1), 9);
        Assert.Equal(TempoMap.MinimumBeatsPerMinute, map.PointTempo(1), 9);
        Assert.Equal(TempoMap.MaximumBeatsPerMinute, map.PointTempo(2), 9);
    }

    [Fact]
    public void MeterMap_HandlesSignatureChanges()
    {
        ProjectDocument project = new() { TimeSignatureNumerator = 4, TimeSignatureDenominator = 4 };
        project.TimeSignatureChanges.Add(new TimeSignatureChangeDefinition { Bar = 2, Numerator = 3, Denominator = 4 });
        project.TimeSignatureChanges.Add(new TimeSignatureChangeDefinition { Bar = 4, Numerator = 6, Denominator = 8 });
        MeterMap meter = MeterMap.FromProject(project);

        // Takt 0–1: 4/4 (je 4), Takt 2–3: 3/4 (je 3), ab Takt 4: 6/8 (je 3 Viertel).
        Assert.Equal(0.0, meter.BarStartBeat(0), 9);
        Assert.Equal(8.0, meter.BarStartBeat(2), 9);
        Assert.Equal(11.0, meter.BarStartBeat(3), 9);
        Assert.Equal(14.0, meter.BarStartBeat(4), 9);
        Assert.Equal(17.0, meter.BarStartBeat(5), 9);
        Assert.Equal(3, meter.BarAtBeat(13.9));
        Assert.Equal(4, meter.BarAtBeat(14.0));
        Assert.Equal(3.0, meter.BarLengthAt(15.0), 9);
        Assert.Equal(0.5, meter.SegmentAtBeat(15.0).BeatUnitBeats, 9);
        Assert.Equal(4, meter.StartBeatsPerBar);
    }

    [Fact]
    public void MeterMap_FormatsAndParsesPositionsInTheBeatUnit()
    {
        ProjectDocument project = new() { TimeSignatureNumerator = 6, TimeSignatureDenominator = 8 };
        MeterMap meter = MeterMap.FromProject(project);

        // 6/8: Takt = 3 Viertel, Zählzeit = Achtel, Teil = Sechzehntel innerhalb der Achtel.
        Assert.Equal("001.1.1", meter.FormatPosition(0.0));
        Assert.Equal("001.2.1", meter.FormatPosition(0.5));
        Assert.Equal("001.2.2", meter.FormatPosition(0.75));
        Assert.Equal("002.1.1", meter.FormatPosition(3.0));
        Assert.Equal(3.75, meter.ParsePosition(2, 2, 2), 9);
        Assert.Equal(3, meter.StartBeatsPerBar);
        Assert.Equal(4, MeterMap.Constant(7, 8).StartBeatsPerBar);
    }

    [Fact]
    public void MeterMap_GridLinesFollowTheSignature()
    {
        ProjectDocument project = new() { TimeSignatureNumerator = 4, TimeSignatureDenominator = 4 };
        project.TimeSignatureChanges.Add(new TimeSignatureChangeDefinition { Bar = 1, Numerator = 6, Denominator = 8 });
        MeterMap meter = MeterMap.FromProject(project);

        MeterGridLine[] lines = [.. meter.GridLines(0.0, 7.0, includeBeats: true)];

        Assert.Equal([0.0, 4.0, 7.0], lines.Where(line => line.IsBarStart).Select(line => line.Beat));
        Assert.Equal([1.0, 2.0, 3.0, 4.5, 5.0, 5.5, 6.0, 6.5], lines.Where(line => !line.IsBarStart).Select(line => line.Beat));
    }

    [Fact]
    public void ProcessContext_UsesTheMapForBeatsAndTiming()
    {
        TempoMap tempo = TempoMap.FromProject(ProjectWithChanges(120.0, new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 60.0 }));
        MeterMap meter = MeterMap.Constant(3, 4);
        ProcessContext context = new(SampleRate, BlockSize, 144_000, 60.0, true, tempo, meter);

        Assert.Equal(5.0, context.StartBeat, 9);
        Assert.Equal(48_000.0, context.SamplesPerBeat, 6);
        Assert.Equal(96_000, context.BeatToSample(4.0));
        Assert.Equal(3, context.EffectTiming().TimeSignatureNumerator);
        Assert.Equal(5.0, context.EffectTiming().BeatPosition, 9);
    }

    [Fact]
    public void Playback_FollowsTheTempoMap()
    {
        ProjectDocument project = CreateProject(120.0, 32.0);
        project.TempoChanges.Add(new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 60.0 });
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.Play();

        long renderedFrames = RenderFrames(playbackEngine, 3 * SampleRate);

        // 2 s bis Schlag 4, danach 1 Schlag je Sekunde.
        double expectedBeat = playbackEngine.TempoMap.SecondsToBeat((double)renderedFrames / SampleRate);
        Assert.InRange(expectedBeat, 4.99, 5.02);
        Assert.Equal(expectedBeat, playbackEngine.PositionBeats, 4);
    }

    [Fact]
    public void Seek_UsesTheTempoMap()
    {
        ProjectDocument project = CreateProject(120.0, 32.0);
        project.TempoChanges.Add(new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 60.0 });
        using PlaybackEngine playbackEngine = CreateEngine(project);

        playbackEngine.SeekToBeat(6.0);
        RenderFrames(playbackEngine, BlockSize);

        Assert.Equal(6.0, playbackEngine.PositionBeats, 6);
        Assert.Equal(4L * SampleRate, playbackEngine.BeatToSample(6.0));
    }

    [Fact]
    public void RefreshTempoMap_KeepsTheMusicalPosition()
    {
        ProjectDocument project = CreateProject(120.0, 32.0);
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.SeekToBeat(8.0);
        RenderFrames(playbackEngine, BlockSize);
        Assert.Equal(8.0, playbackEngine.PositionBeats, 6);

        project.TempoChanges.Add(new TempoChangeDefinition { Beat = 2.0, BeatsPerMinute = 60.0 });
        playbackEngine.RefreshTempoMap();
        RenderFrames(playbackEngine, BlockSize);

        Assert.Equal(8.0, playbackEngine.PositionBeats, 6);
        Assert.Equal(60.0, playbackEngine.TempoMap.TempoAt(8.0), 9);
    }

    [Fact]
    public void Notes_StartAtTheirTimeInTheTempoMap()
    {
        MidiClipDefinition clip = new()
        {
            StartBeat = 0.0,
            LengthBeats = 8.0,
            Notes = [new NoteDefinition { StartBeat = 6.0, LengthBeats = 1.0, NoteNumber = 60, Velocity = 1.0 }],
        };
        NoteEventSequence eventSequence = new([clip]);
        ProjectDocument project = ProjectWithChanges(120.0, new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 60.0 });
        TempoMap map = TempoMap.FromProject(project);

        using AF.Mixer.Engine.Nodes.InstrumentNode instrumentNode = new("Test", new AF.Mixer.Dsp.Instruments.MonoSynth.MonoSynthesizer());
        instrumentNode.Prepare(SampleRate, BlockSize);
        eventSequence.SeekToBeat(5.9);

        // Schlag 6 = 2 s + 2 s = Sample 192 000.
        eventSequence.QueueEventsForBlock(191_900, BlockSize, map, SampleRate, instrumentNode);
        instrumentNode.Process(new ProcessContext(SampleRate, BlockSize, 191_900, 60, true, map));
        Assert.True(instrumentNode.OutputBuffer.GetChannel(0, BlockSize)[..99].ToArray().All(sampleValue => sampleValue == 0f));
        Assert.True(instrumentNode.OutputBuffer.GetChannel(0, BlockSize)[100..].ToArray().Any(sampleValue => sampleValue != 0f));
    }

    [Fact]
    public void Metronome_ClicksEighthsInSixEight()
    {
        ProjectDocument project = CreateProject(120.0, 32.0);
        project.TimeSignatureNumerator = 6;
        project.TimeSignatureDenominator = 8;
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.Metronome.IsEnabled = true;
        playbackEngine.Play();

        List<long> onsets = RenderOnsets(playbackEngine, (int)(1.1 * SampleRate));

        // Achtel bei 120 BPM = 0,25 s = 12 000 Samples (gemessen ab dem ersten Klick; der Klick setzt weich ein).
        Assert.Equal(5, onsets.Count);
        Assert.InRange(onsets[0], 0, 200);
        for (int onsetIndex = 0; onsetIndex < onsets.Count; onsetIndex++)
        {
            Assert.InRange(onsets[onsetIndex] - onsets[0], (onsetIndex * 12_000) - 2, (onsetIndex * 12_000) + 2);
        }
    }

    [Fact]
    public void Metronome_FollowsTempoChanges()
    {
        ProjectDocument project = CreateProject(120.0, 32.0);
        project.TempoChanges.Add(new TempoChangeDefinition { Beat = 2.0, BeatsPerMinute = 60.0 });
        using PlaybackEngine playbackEngine = CreateEngine(project);
        playbackEngine.Metronome.IsEnabled = true;
        playbackEngine.Play();

        List<long> onsets = RenderOnsets(playbackEngine, (int)(3.1 * SampleRate));

        // Schläge 0, 1 bei 120 BPM (0 s, 0,5 s), dann 1 s je Schlag: 1 s, 2 s, 3 s.
        long[] expected = [0, 24_000, 48_000, 96_000, 144_000];
        Assert.Equal(expected.Length, onsets.Count);
        for (int onsetIndex = 0; onsetIndex < expected.Length; onsetIndex++)
        {
            Assert.InRange(onsets[onsetIndex] - onsets[0], expected[onsetIndex] - 2, expected[onsetIndex] + 2);
        }
    }

    [Fact]
    public void ProjectSerializer_RoundTripsTempoAndSignatureChanges()
    {
        ProjectDocument project = ProjectWithChanges(110.0, new TempoChangeDefinition { Beat = 16.0, BeatsPerMinute = 128.5, IsRamp = true });
        project.TimeSignatureChanges.Add(new TimeSignatureChangeDefinition { Bar = 8, Numerator = 7, Denominator = 8 });

        ProjectDocument loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));

        TempoChangeDefinition change = Assert.Single(loaded.TempoChanges);
        Assert.Equal(16.0, change.Beat);
        Assert.Equal(128.5, change.BeatsPerMinute);
        Assert.True(change.IsRamp);
        TimeSignatureChangeDefinition signature = Assert.Single(loaded.TimeSignatureChanges);
        Assert.Equal((8, 7, 8), (signature.Bar, signature.Numerator, signature.Denominator));
    }

    [Fact]
    public void OldProjects_LoadWithoutChanges()
    {
        ProjectDocument loaded = ProjectSerializer.FromJson("{\"name\":\"Alt\",\"tempoBeatsPerMinute\":97}");

        Assert.Empty(loaded.TempoChanges);
        Assert.Empty(loaded.TimeSignatureChanges);
        Assert.True(TempoMap.FromProject(loaded).IsConstant);
        Assert.Equal(97.0, TempoMap.FromProject(loaded).TempoAt(10.0), 9);
    }

    [Fact]
    public void Export_LengthFollowsTheTempoMap()
    {
        ProjectDocument project = CreateProject(120.0, 8.0);
        project.TempoChanges.Add(new TempoChangeDefinition { Beat = 4.0, BeatsPerMinute = 60.0 });
        string temporaryFilePath = Path.Combine(Path.GetTempPath(), "afmixer-tempo-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            AF.Mixer.Engine.Export.OfflineRenderResult result = AF.Mixer.Engine.Export.OfflineRenderer.RenderToWaveFile(project, temporaryFilePath, SampleRate, workerThreadCount: 0);

            // 4 Schläge à 0,5 s + 4 Schläge à 1 s = 6 s (plus Ausklang).
            Assert.InRange(result.AudioDuration.TotalSeconds, 6.0, 9.5);
        }
        finally
        {
            TestFiles.DeleteFile(temporaryFilePath);
        }
    }

    private static ProjectDocument ProjectWithChanges(double startTempo, params TempoChangeDefinition[] changes)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = startTempo };
        project.TempoChanges.AddRange(changes);
        return project;
    }

    private static ProjectDocument CreateProject(double tempo, double clipLengthBeats)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = tempo };
        TrackDefinition track = new() { Name = "Test", PresetIdentifier = "classic-lead" };
        track.Clips.Add(new MidiClipDefinition { StartBeat = 0.0, LengthBeats = clipLengthBeats });
        project.Tracks.Add(track);
        return project;
    }

    private static PlaybackEngine CreateEngine(ProjectDocument project)
    {
        PlaybackEngine playbackEngine = new(project, workerThreadCount: 0);
        playbackEngine.Prepare(SampleRate, BlockSize);
        return playbackEngine;
    }

    private static long RenderFrames(PlaybackEngine playbackEngine, int frameCount)
    {
        float[] interleavedBlock = new float[BlockSize * 2];
        long rendered = 0;
        while (rendered < frameCount)
        {
            playbackEngine.RenderInterleaved(interleavedBlock);
            rendered += BlockSize;
        }

        return rendered;
    }

    // Einsätze: erstes hörbares Sample nach mindestens 2000 Samples Stille.
    private static List<long> RenderOnsets(PlaybackEngine playbackEngine, int frameCount)
    {
        float[] interleavedBlock = new float[BlockSize * 2];
        List<long> onsets = [];
        long frame = 0;
        long lastLoudFrame = -10_000;
        while (frame < frameCount)
        {
            playbackEngine.RenderInterleaved(interleavedBlock);
            for (int frameIndex = 0; frameIndex < BlockSize; frameIndex++)
            {
                float level = MathF.Abs(interleavedBlock[frameIndex * 2]);
                long absoluteFrame = frame + frameIndex;
                if (level > 1e-3f)
                {
                    if (absoluteFrame - lastLoudFrame > 2000)
                    {
                        onsets.Add(absoluteFrame);
                    }

                    lastLoudFrame = absoluteFrame;
                }
            }

            frame += BlockSize;
        }

        return [.. onsets.Where(onset => onset < frameCount)];
    }
}
