using System.Text.Json.Nodes;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

/// <summary>Aufnahmequellen im Modell und in der Engine: Schlüssel, Speichern, weitere Quellen, Umrechnen, Probe.</summary>
public sealed class RecordingSourceTests
{
    private const int BlockSize = 256;

    [Fact]
    public void SourceKey_IsSharedBySameSources_AndCopiesAreIndependent()
    {
        RecordingSourceDefinition device = new() { Kind = RecordingSourceKind.Device, Identifier = "{0.0.1}.{mic}", DisplayName = "Mic" };
        RecordingSourceDefinition sameDevice = new() { Kind = RecordingSourceKind.Device, Identifier = "{0.0.1}.{mic}", GainDecibels = 6 };
        RecordingSourceDefinition raw = new() { Kind = RecordingSourceKind.Device, Identifier = "{0.0.1}.{mic}", UsesRawSignal = true };
        RecordingSourceDefinition cdTrack2 = new() { Kind = RecordingSourceKind.AudioCd, Identifier = "E:", CdTrackNumber = 2 };

        Assert.Equal(string.Empty, new RecordingSourceDefinition().SourceKey());
        Assert.Equal(device.SourceKey(), sameDevice.SourceKey());
        Assert.NotEqual(device.SourceKey(), raw.SourceKey());
        Assert.Equal("SystemExceptSelf", new RecordingSourceDefinition { Kind = RecordingSourceKind.SystemExceptSelf }.SourceKey());
        Assert.Contains("E:", cdTrack2.SourceKey(), StringComparison.Ordinal);
        Assert.NotEqual(cdTrack2.SourceKey(), new RecordingSourceDefinition { Kind = RecordingSourceKind.AudioCd, Identifier = "E:", CdTrackNumber = 3 }.SourceKey());

        RecordingSourceDefinition copy = device.Clone();
        Assert.True(copy.IsSameAs(device));
        copy.GainDecibels = 3;
        Assert.False(copy.IsSameAs(device));
        Assert.Equal(0, device.GainDecibels);
    }

    [Fact]
    public void Project_KeepsTheRecordingSource_AndOldProjectsUseTheInterface()
    {
        ProjectDocument project = new();
        project.Tracks.Add(new TrackDefinition
        {
            Name = "Browser",
            InstrumentKind = InstrumentKind.Audio,
            AudioInputChannel = 0,
            IsAudioInputStereo = true,
            RecordingSource = new RecordingSourceDefinition
            {
                Kind = RecordingSourceKind.Application,
                Identifier = @"C:\Program Files\Browser\browser.exe",
                DisplayName = "Browser",
                GainDecibels = -3.5,
                SumsToMono = true,
                MonitorsAlways = true,
                LatencyOffsetMilliseconds = 2.5,
            },
        });

        ProjectDocument loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        RecordingSourceDefinition source = loaded.Tracks[0].RecordingSource;
        Assert.True(source.IsSameAs(project.Tracks[0].RecordingSource));

        // Ein Projekt von vor dem Aufnahme-Fenster: kein Eintrag, die Spur nimmt vom Interface auf.
        JsonNode root = JsonNode.Parse(ProjectSerializer.ToJson(project))!;
        foreach (JsonNode? track in root["Tracks"]?.AsArray() ?? root["tracks"]!.AsArray())
        {
            JsonObject trackObject = track!.AsObject();
            foreach (string name in trackObject.Select(property => property.Key).Where(key => key.Equals("RecordingSource", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                trackObject.Remove(name);
            }
        }

        ProjectDocument old = ProjectSerializer.FromJson(root.ToJsonString());
        Assert.Equal(RecordingSourceKind.Interface, old.Tracks[0].RecordingSource.Kind);
        Assert.Equal(0, old.Tracks[0].AudioInputChannel);
        Assert.True(old.Tracks[0].IsAudioInputStereo);
    }

    [Fact]
    public void ExtraSource_FeedsTheTrack_WithSumGainAndPhase()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        RecordingSourceDefinition source = new() { Kind = RecordingSourceKind.Device, Identifier = "webcam", SumsToMono = true, GainDecibels = 6.0, InvertsPhase = true };
        project.Tracks.Add(new TrackDefinition
        {
            Name = "Webcam",
            InstrumentKind = InstrumentKind.Audio,
            AudioInputChannel = 0,
            IsAudioInputStereo = true,
            IsRecordArmed = true,
            IsInputMonitoringEnabled = true,
            RecordingSource = source,
        });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(48_000, BlockSize);
        TrackRuntime track = engine.Tracks[0];
        Assert.Null(engine.ResolveInputSource(track.Definition));

        LiveInputBuffer buffer = new();
        buffer.ConfigureAdaptive(2, 48_000, 48_000);
        engine.RegisterInputSource(source.SourceKey(), buffer);
        Assert.Same(buffer, engine.ResolveInputSource(track.Definition));
        ProbeTap probe = engine.StartInputProbe(track, 0.2)!;
        Assert.NotNull(probe);

        float[] input = new float[BlockSize * 2];
        for (int frame = 0; frame < BlockSize; frame++)
        {
            input[frame * 2] = 0.2f;
            input[(frame * 2) + 1] = 0.4f;
        }

        float[] output = new float[BlockSize * 2];
        for (int block = 0; block < 80 && !probe.IsComplete; block++)
        {
            buffer.Write(input, 2);
            engine.RenderInterleaved(output);
        }

        // Summe (0,2 + 0,4) / 2 = 0,3, +6 dB ≈ × 2, Phase umgekehrt.
        AudioSource recorded = probe.ToAudioSource(48_000);
        float last = recorded.Left[^1];
        Assert.InRange(last, -0.62f, -0.58f);
        Assert.Equal(recorded.Left[^1], recorded.Right[^1]);
        Assert.InRange(probe.Peak(), 0.58f, 0.62f);

        // Abgemeldet: Die Spur hat keine Quelle mehr und bleibt still.
        engine.UnregisterInputSource(source.SourceKey());
        Assert.Null(engine.ResolveInputSource(track.Definition));
    }

    [Fact]
    public void InterfaceSource_StaysTheDefault_AndMonitorsAlwaysWorksUnarmed()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        project.Tracks.Add(new TrackDefinition
        {
            Name = "Gitarre",
            InstrumentKind = InstrumentKind.Audio,
            AudioInputChannel = 1,
            RecordingSource = new RecordingSourceDefinition { MonitorsAlways = true },
        });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(48_000, BlockSize);
        engine.LiveInput.Configure(2);
        Assert.Same(engine.LiveInput, engine.ResolveInputSource(engine.Tracks[0].Definition));

        float[] input = new float[BlockSize * 2];
        for (int frame = 0; frame < BlockSize; frame++)
        {
            input[(frame * 2) + 1] = 0.5f;
        }

        float[] output = new float[BlockSize * 2];
        float peak = 0f;
        for (int block = 0; block < 30; block++)
        {
            engine.LiveInput.Write(input, 2);
            engine.RenderInterleaved(output);
            peak = Math.Max(peak, output.Max(Math.Abs));
        }

        Assert.True(peak > 0.1f, $"peak {peak}");
    }

    [Fact]
    public void AdaptiveBuffer_ConvertsTheRate_AndFollowsAClockThatRunsFast()
    {
        // Quelle mit 48 kHz, deren Uhr 0,3 % zu schnell läuft; die Engine liest mit 44,1 kHz in Blöcken zu 256.
        const double sourceRate = 48_000 * 1.003;
        const double engineRate = 44_100;
        LiveInputBuffer buffer = new();
        buffer.ConfigureAdaptive(1, 48_000, engineRate);
        double sourceTime = 0;
        double engineTime = 0;
        long sourceFrame = 0;
        double phase = 0;
        List<float> output = [];
        long underrunsAfterStart = -1;
        long minimumBacklog = long.MaxValue;
        long maximumBacklog = 0;
        float[] chunk = new float[480];
        float[] block = new float[BlockSize];
        double seconds = 30;
        while (engineTime < seconds)
        {
            if (sourceTime <= engineTime)
            {
                // Die Quelle liefert alle 10 ms (ihrer eigenen Uhr) 480 Frames: einen Sinus mit 1 kHz.
                for (int index = 0; index < chunk.Length; index++)
                {
                    chunk[index] = (float)Math.Sin(phase);
                    phase += 2 * Math.PI * 1000 / 48_000;
                }

                buffer.Write(chunk, 1);
                sourceFrame += chunk.Length;
                sourceTime = sourceFrame / sourceRate;
                continue;
            }

            buffer.BeginBlock(BlockSize);
            buffer.CopyChannel(0, block);
            engineTime += BlockSize / engineRate;
            if (engineTime > 2 && underrunsAfterStart < 0)
            {
                underrunsAfterStart = buffer.UnderrunCount;
            }

            if (engineTime > 10)
            {
                minimumBacklog = Math.Min(minimumBacklog, buffer.Backlog);
                maximumBacklog = Math.Max(maximumBacklog, buffer.Backlog);
            }

            if (engineTime > seconds - 1)
            {
                output.AddRange(block);
            }
        }

        double target = 48_000 * 0.045;
        Assert.Equal(underrunsAfterStart, buffer.UnderrunCount);
        Assert.True(minimumBacklog > target * 0.5 && maximumBacklog < target * 1.6, $"backlog {minimumBacklog} … {maximumBacklog}, target {target}");
        Assert.True(buffer.CurrentStep > 48_000 / engineRate, $"step {buffer.CurrentStep}");

        // Die letzte Sekunde: 1 kHz bei 44,1 kHz (Ton wie bei der Quelle: um 0,3 % höher, weil ihre Uhr schneller läuft).
        int crossings = 0;
        for (int index = 1; index < output.Count; index++)
        {
            if (output[index - 1] < 0 && output[index] >= 0)
            {
                crossings++;
            }
        }

        double frequency = crossings / (output.Count / engineRate);
        Assert.InRange(frequency, 995, 1010);
        Assert.True(output.Max() < 1.01f && output.Min() > -1.01f);
    }

    [Theory]
    [InlineData(0.999)]
    [InlineData(1.001)]
    public void InterfaceInput_WithItsOwnClock_StaysWholeForFifteenMinutes(double inputSpeed)
    {
        // Eingang und Ausgabe auf zwei Geräten: der Eingang liefert 0,1 % zu langsam bzw. zu schnell. Früher lief der
        // Vorrat nach einigen Minuten leer; danach hatte jeder Block eine Lücke – ein Brummen im Blocktakt, bis zum
        // Neustart. Jetzt wird nachgeführt: nach dem Anlauf ist jeder Block vollständig und lückenlos.
        const int sampleRate = 48_000;
        LiveInputBuffer buffer = new();
        buffer.Configure(1);
        float[] chunk = new float[480];
        Array.Fill(chunk, 0.5f);
        float[] block = new float[BlockSize];
        double owed = 0.0;
        long blocks = 15L * 60 * sampleRate / BlockSize;
        long gapBlocks = 0;
        for (long blockIndex = 0; blockIndex < blocks; blockIndex++)
        {
            for (owed += BlockSize * inputSpeed; owed >= chunk.Length; owed -= chunk.Length)
            {
                buffer.Write(chunk, 1);
            }

            buffer.BeginBlock(BlockSize);
            buffer.CopyChannel(0, block);
            if (blockIndex > 200 && Array.IndexOf(block, 0f) >= 0)
            {
                gapBlocks++;
            }
        }

        Assert.Equal(0, gapBlocks);
        Assert.InRange(buffer.Backlog, BlockSize, LiveInputBuffer.BufferingFrames + (3 * BlockSize) + 4_096);
    }

    [Fact]
    public void AdaptiveBuffer_StaysSilentUntilItHasItsReserve()
    {
        LiveInputBuffer buffer = new();
        buffer.ConfigureAdaptive(2, 16_000, 48_000);
        float[] block = new float[BlockSize];
        buffer.Write(new float[200 * 2], 2);
        buffer.BeginBlock(BlockSize);
        buffer.CopyChannel(0, block);
        Assert.All(block, sample => Assert.Equal(0f, sample));
        Assert.Equal(0.045, buffer.BufferingSeconds(48_000), 3);
        Assert.Equal(16_000, buffer.SourceSampleRate);
        Assert.True(buffer.IsAdaptive);
    }

    [Fact]
    public void WritePeak_IsHeldUntilItIsTaken()
    {
        LiveInputBuffer buffer = new();
        buffer.Configure(2);
        buffer.Write([0.1f, -0.7f, 0.3f, 0.2f], 2);
        buffer.Write([0.05f, 0.1f], 2);
        Assert.Equal(0.3f, buffer.TakeWritePeak(0), 5);
        Assert.Equal(0.7f, buffer.TakeWritePeak(1), 5);
        Assert.Equal(0f, buffer.TakeWritePeak(0));
    }

    [Fact]
    public void LatencyFor_UsesTheSourceAndItsOffset()
    {
        ProjectDocument project = new();
        RecordingSourceDefinition source = new() { Kind = RecordingSourceKind.Device, Identifier = "usb", LatencyOffsetMilliseconds = 10 };
        project.Tracks.Add(new TrackDefinition { Name = "USB", InstrumentKind = InstrumentKind.Audio, AudioInputChannel = 0, RecordingSource = source });
        project.Tracks.Add(new TrackDefinition { Name = "Interface", InstrumentKind = InstrumentKind.Audio, AudioInputChannel = 0 });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(48_000, BlockSize);
        engine.OutputLatencySeconds = 0.01;
        LiveInputBuffer buffer = new() { LatencySeconds = 0.02 };
        buffer.ConfigureAdaptive(1, 48_000, 48_000);
        engine.RegisterInputSource(source.SourceKey(), buffer);

        long usb = engine.RecordingLatencyFramesFor(engine.Tracks[0]);
        long expected = (long)Math.Round((0.01 + 0.02 + 0.045 + 0.010) * 48_000);
        Assert.InRange(usb, expected - 2, expected + 2);
        Assert.Equal(engine.RecordingLatencyFrames, engine.RecordingLatencyFramesFor(engine.Tracks[1]));
    }

    [Fact]
    public void LatencyFor_Programs_LeavesOutTheOutput()
    {
        ProjectDocument project = new();
        RecordingSourceDefinition browser = new() { Kind = RecordingSourceKind.Application, Identifier = @"C:\Appsrowser.exe" };
        RecordingSourceDefinition system = new() { Kind = RecordingSourceKind.SystemPlayback };
        project.Tracks.Add(new TrackDefinition { Name = "Browser", InstrumentKind = InstrumentKind.Audio, AudioInputChannel = 0, IsAudioInputStereo = true, RecordingSource = browser });
        project.Tracks.Add(new TrackDefinition { Name = "Alles", InstrumentKind = InstrumentKind.Audio, AudioInputChannel = 0, IsAudioInputStereo = true, RecordingSource = system });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(48_000, BlockSize);
        engine.OutputLatencySeconds = 0.02;
        foreach (RecordingSourceDefinition source in new[] { browser, system })
        {
            LiveInputBuffer buffer = new() { LatencySeconds = 0.01 };
            buffer.ConfigureAdaptive(2, 48_000, 48_000);
            engine.RegisterInputSource(source.SourceKey(), buffer);
        }

        Assert.Equal((long)Math.Round((0.01 + 0.045) * 48_000), engine.RecordingLatencyFramesFor(engine.Tracks[0]));
        // Die gesamte Wiedergabe enthält AF.MIXER selbst: mit der Latenz der Ausgabe.
        Assert.Equal((long)Math.Round((0.02 + 0.01 + 0.045) * 48_000), engine.RecordingLatencyFramesFor(engine.Tracks[1]));
    }
}
