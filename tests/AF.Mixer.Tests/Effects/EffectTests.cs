using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.Tests.Effects;

public sealed class EffectTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;
    private const double SamplesPerBeatAt120 = 24_000.0;

    [Fact]
    public void Catalog_CreatesEveryEffectWithItsPresets()
    {
        foreach (EffectKindInfo kindInfo in EffectCatalog.Kinds)
        {
            AudioEffect effect = kindInfo.Create();
            Assert.Equal(kindInfo.Identifier, effect.KindIdentifier);
            Assert.True(effect.Parameters.Count > 0);
            foreach (EffectPreset preset in kindInfo.Presets)
            {
                Assert.All(preset.ParameterValues.Keys, parameterIdentifier => Assert.True(effect.IndexOf(parameterIdentifier) >= 0, $"{kindInfo.Identifier}: {parameterIdentifier}"));
            }

            // Stille rein → Stille raus (keine Gleichspannung, kein Rauschen), und nichts wird unendlich.
            effect.Prepare(SampleRate, BlockSize);
            (float[] leftChannel, float[] rightChannel) = ProcessSignal(effect, new float[48_000], isPlaying: true);
            Assert.All(leftChannel, sample => Assert.True(float.IsFinite(sample)));
            Assert.True(Peak(leftChannel) < 1e-4f, $"{kindInfo.Identifier} peak {Peak(leftChannel)}");
            Assert.True(Peak(rightChannel) < 1e-4f);
        }
    }

    [Fact]
    public void Equalizer_MidBoostRaisesThatFrequency()
    {
        AudioEffect equalizer = Create("eq", ("midFrequency", 1_000), ("midGain", 6.0));
        float[] sineWave = Sine(1_000, 0.25f, 24_000);
        (float[] leftChannel, _) = ProcessSignal(equalizer, sineWave, isPlaying: true);
        double gainDecibels = 20.0 * Math.Log10(Peak(leftChannel.AsSpan(12_000)) / 0.25);
        Assert.InRange(gainDecibels, 5.0, 7.0);
    }

    [Fact]
    public void Compressor_ReducesLoudSignalAndReportsGainReduction()
    {
        CompressorEffect compressor = (CompressorEffect)Create("compressor", ("threshold", -24), ("ratio", 4), ("knee", 0), ("attack", 1));
        float[] loudSine = Sine(200, 0.5f, 24_000);
        (float[] leftChannel, _) = ProcessSignal(compressor, loudSine, isPlaying: true);
        double outputDecibels = 20.0 * Math.Log10(Peak(leftChannel.AsSpan(18_000)));
        Assert.True(outputDecibels < -10.0, $"output {outputDecibels:0.0} dB");
        Assert.True(Math.Abs(compressor.GainReductionDecibels) > 6.0);
    }

    [Fact]
    public void Limiter_NeverExceedsCeiling()
    {
        AudioEffect limiter = Create("limiter", ("inputGain", 12), ("ceiling", -1.0));
        float[] hotSine = Sine(440, 0.9f, 48_000);
        (float[] leftChannel, _) = ProcessSignal(limiter, hotSine, isPlaying: true);
        double ceilingLinear = Math.Pow(10.0, -1.0 / 20.0);
        Assert.True(Peak(leftChannel) <= ceilingLinear * 1.01, $"peak {Peak(leftChannel)}");
        Assert.True(Peak(leftChannel.AsSpan(24_000)) > ceilingLinear * 0.8);
    }

    [Fact]
    public void Reverb_ProducesDecayingStableTail()
    {
        AudioEffect reverb = Create("reverb", ("mix", 100), ("decay", 1.5), ("preDelay", 0));
        float[] impulse = new float[(int)(SampleRate * 4)];
        impulse[0] = 1f;
        (float[] leftChannel, float[] rightChannel) = ProcessSignal(reverb, impulse, isPlaying: true);
        double earlyEnergy = Energy(leftChannel.AsSpan(0, 24_000));
        double lateEnergy = Energy(leftChannel.AsSpan(144_000, 24_000));
        Assert.True(earlyEnergy > 1e-4, $"early {earlyEnergy}");
        Assert.True(lateEnergy < earlyEnergy * 0.01, $"late {lateEnergy} early {earlyEnergy}");
        Assert.All(rightChannel, sample => Assert.True(float.IsFinite(sample)));

        // Stereobreite: die Kanäle unterscheiden sich.
        Assert.True(Energy(Difference(leftChannel, rightChannel).AsSpan(0, 24_000)) > earlyEnergy * 0.05);
    }

    [Fact]
    public void Delay_RepeatsAtFreeTime()
    {
        AudioEffect delay = Create("delay", ("sync", NoteDivisions.All.Count), ("time", 250), ("feedback", 0), ("mix", 100), ("lowCut", 20), ("highCut", 20_000), ("pingPong", 0));
        float[] impulse = new float[24_000];
        impulse[0] = 1f;
        (float[] leftChannel, _) = ProcessSignal(delay, impulse, isPlaying: true);
        int loudestSampleIndex = IndexOfPeak(leftChannel.AsSpan(480));
        Assert.InRange(loudestSampleIndex + 480, 11_900, 12_100);
    }

    [Fact]
    public void Delay_SyncedEighthFollowsTempo()
    {
        AudioEffect delay = Create("delay", ("sync", 5), ("feedback", 0), ("mix", 100), ("lowCut", 20), ("highCut", 20_000));
        float[] impulse = new float[24_000];
        impulse[0] = 1f;
        (float[] leftChannel, _) = ProcessSignal(delay, impulse, isPlaying: true);
        int loudestSampleIndex = IndexOfPeak(leftChannel.AsSpan(480)) + 480;

        // 1/8 bei 120 BPM = 0,25 s = 12 000 Samples.
        Assert.InRange(loudestSampleIndex, 11_900, 12_100);
    }

    [Fact]
    public void Pump_DucksOnTheBeat()
    {
        AudioEffect pump = Create("pump", ("rate", 8), ("depth", 100));
        float[] constantSignal = Enumerable.Repeat(0.5f, 48_000).ToArray();
        (float[] leftChannel, _) = ProcessSignal(pump, constantSignal, isPlaying: true);

        // Zweiter Schlag beginnt bei 24 000: kurz danach leise, kurz vor dem nächsten Schlag laut.
        float onBeatLevel = Math.Abs(leftChannel[24_000 + 200]);
        float beforeNextBeatLevel = Math.Abs(leftChannel[48_000 - 600]);
        Assert.True(onBeatLevel < beforeNextBeatLevel * 0.5f, $"on beat {onBeatLevel}, before next {beforeNextBeatLevel}");
    }

    [Fact]
    public void Tremolo_FollowsTheBeat_AndIsTransparentAtZeroDepth()
    {
        // 1/4 bei 120 BPM: laut auf dem Schlag (0, 24 000), am leisesten dazwischen (12 000).
        AudioEffect tremolo = Create("tremolo", ("sync", 8), ("depth", 100), ("shape", 0), ("smooth", 0));
        float[] constantSignal = Enumerable.Repeat(0.5f, 48_000).ToArray();
        (float[] leftChannel, float[] rightChannel) = ProcessSignal(tremolo, constantSignal, isPlaying: true);
        Assert.InRange(leftChannel[24_000 + 30], 0.49f, 0.5f);
        Assert.InRange(leftChannel[12_000 + 30], 0f, 0.01f);
        Assert.Equal(leftChannel[30_000], rightChannel[30_000], 5);

        AudioEffect off = Create("tremolo", ("depth", 0), ("type", 1));
        float[] sineWave = Sine(300, 0.3f, 9_600);
        (float[] untouched, _) = ProcessSignal(off, sineWave, isPlaying: true);
        for (int index = 0; index < sineWave.Length; index++)
        {
            Assert.Equal(sineWave[index], untouched[index], 5);
        }
    }

    [Fact]
    public void Tremolo_AsAutoPan_KeepsThePowerConstant()
    {
        AudioEffect autoPan = Create("tremolo", ("sync", 8), ("depth", 100), ("shape", 0), ("smooth", 0), ("stereo", 100));
        float[] constantSignal = Enumerable.Repeat(0.5f, 48_000).ToArray();
        (float[] leftChannel, float[] rightChannel) = ProcessSignal(autoPan, constantSignal, isPlaying: true);

        // Auf dem Schlag ganz links, einen halben Schlag später ganz rechts – die Summe der Leistungen bleibt gleich.
        Assert.True(leftChannel[24_000 + 30] > 0.49f && rightChannel[24_000 + 30] < 0.01f);
        Assert.True(rightChannel[12_000 + 30] > 0.49f && leftChannel[12_000 + 30] < 0.01f);
        for (int index = 2_000; index < 48_000; index += 500)
        {
            double power = (leftChannel[index] * leftChannel[index]) + (rightChannel[index] * rightChannel[index]);
            Assert.InRange(power, 0.245, 0.255);
        }
    }

    [Fact]
    public void Tremolo_SquareIsDeclicked_FreeRateRuns_AndHarmonicMovesLowsAgainstHighs()
    {
        // Rechteck mit Glättung: kein Sprung von Sample zu Sample.
        AudioEffect chopper = Create("tremolo", ("sync", 2), ("depth", 100), ("shape", 2), ("smooth", 12));
        float[] constantSignal = Enumerable.Repeat(0.5f, 48_000).ToArray();
        (float[] chopped, _) = ProcessSignal(chopper, constantSignal, isPlaying: true);
        float largestStep = 0f;
        for (int index = 1; index < chopped.Length; index++)
        {
            largestStep = Math.Max(largestStep, Math.Abs(chopped[index] - chopped[index - 1]));
        }

        Assert.True(largestStep < 0.02f, $"largest step {largestStep}");
        Assert.True(chopped.Min() < 0.01f && chopped.Max() > 0.49f);

        // Frei mit 4 Hz, ohne Wiedergabe: vier Durchläufe je Sekunde.
        AudioEffect free = Create("tremolo", ("sync", NoteDivisions.All.Count), ("rate", 4), ("depth", 100), ("smooth", 0));
        (float[] freeRunning, _) = ProcessSignal(free, constantSignal, isPlaying: false);
        int dips = 0;
        for (int index = 1; index < freeRunning.Length; index++)
        {
            if (freeRunning[index] < 0.05f && freeRunning[index - 1] >= 0.05f)
            {
                dips++;
            }
        }

        Assert.Equal(4, dips);

        // Harmonisch: ein tiefer Ton ist auf dem Schlag laut, ein hoher dort leise (und umgekehrt).
        (float[] lowTone, _) = ProcessSignal(Create("tremolo", ("sync", 8), ("depth", 100), ("smooth", 0), ("type", 1)), Sine(60, 0.5f, 48_000), isPlaying: true);
        (float[] highTone, _) = ProcessSignal(Create("tremolo", ("sync", 8), ("depth", 100), ("smooth", 0), ("type", 1)), Sine(8_000, 0.5f, 48_000), isPlaying: true);
        Assert.True(PeakOf(lowTone.AsSpan(24_000, 800)) > 3 * PeakOf(lowTone.AsSpan(12_000 - 400, 800)));
        Assert.True(PeakOf(highTone.AsSpan(12_000 - 400, 800)) > 3 * PeakOf(highTone.AsSpan(24_000 - 100, 200)));
    }

    private static float PeakOf(ReadOnlySpan<float> samples)
    {
        float peak = 0f;
        foreach (float sample in samples)
        {
            peak = Math.Max(peak, Math.Abs(sample));
        }

        return peak;
    }

    [Fact]
    public void Bypass_PassesSignalUnchanged()
    {
        AudioEffect saturation = Create("saturation", ("drive", 30));
        saturation.IsBypassed = true;
        float[] sineWave = Sine(300, 0.3f, 4_800);
        (float[] leftChannel, _) = ProcessSignal(saturation, sineWave, isPlaying: true);
        Assert.Equal(sineWave, leftChannel);
    }

    [Fact]
    public void Saturation_AddsHarmonicsWithoutBlowingUp()
    {
        AudioEffect saturation = Create("saturation", ("drive", 24), ("output", -6));
        (float[] leftChannel, _) = ProcessSignal(saturation, Sine(220, 0.5f, 24_000), isPlaying: true);
        Assert.All(leftChannel, sample => Assert.True(float.IsFinite(sample) && Math.Abs(sample) < 2f));
        Assert.True(Peak(leftChannel) > 0.05f);
    }

    [Fact]
    public void EffectChain_ReusesInstancesWhenChainChanges()
    {
        EffectDefinition reverbDefinition = new() { Kind = "reverb" };
        List<EffectDefinition> chainDefinitions = [reverbDefinition];
        EffectChainRuntime chain = new(chainDefinitions);
        chain.Prepare(SampleRate, BlockSize);
        AudioEffect reverbInstance = chain.ActiveEffects[0];

        chainDefinitions.Insert(0, new EffectDefinition { Kind = "eq" });
        chain.Synchronize();

        Assert.Equal(2, chain.ActiveEffects.Count);
        Assert.Same(reverbInstance, chain.ActiveEffects[1]);
        Assert.Same(reverbInstance, chain.InstanceFor(reverbDefinition)!);

        chainDefinitions.RemoveAt(1);
        chain.Synchronize();
        Assert.Null(chain.InstanceFor(reverbDefinition));
        Assert.Equal("eq", chain.ActiveEffects[0].KindIdentifier);
    }

    [Fact]
    public void Arpeggiator_PlaysChordUpwardsInSixteenths()
    {
        Arpeggiator arpeggiator = new();
        ArpeggiatorSettings settings = new(true, ArpeggiatorMode.Up, 2, 1, 0.5);
        MidiEvent[] outputEvents = new MidiEvent[64];
        List<(long Sample, int Note)> playedNotes = [];
        MidiEvent[] chord = [new(0, MidiEventType.NoteOn, 67, 0.8f), new(0, MidiEventType.NoteOn, 60, 0.8f), new(0, MidiEventType.NoteOn, 64, 0.8f)];
        for (int blockIndex = 0; blockIndex < 200; blockIndex++)
        {
            long blockStart = blockIndex * (long)BlockSize;
            int eventCount = arpeggiator.Process(blockIndex == 0 ? chord : [], BlockSize, settings, SamplesPerBeatAt120, blockStart, true, outputEvents);
            playedNotes.AddRange(outputEvents.Take(eventCount)
                .Where(midiEvent => midiEvent.EventType == MidiEventType.NoteOn)
                .Select(midiEvent => (blockStart + midiEvent.SampleOffset, midiEvent.NoteNumber)));
        }

        Assert.Equal([60, 64, 67, 60, 64, 67], playedNotes.Take(6).Select(note => note.Note));

        // 1/16 bei 120 BPM = 6 000 Samples Abstand.
        Assert.Equal(6_000, playedNotes[1].Sample - playedNotes[0].Sample);
        Assert.Equal(6_000, playedNotes[2].Sample - playedNotes[1].Sample);
    }

    [Fact]
    public void Supersaw_AllPresetsSoundAndStayFinite()
    {
        foreach (InstrumentPreset<SawParameters> preset in SawPresets.All)
        {
            SawSynthesizer synthesizer = new(preset.CreateParameters());
            synthesizer.Prepare(SampleRate, BlockSize);
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.9f));
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 0.9f));
            float[] leftChannel = new float[24_000];
            float[] rightChannel = new float[24_000];
            for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex += BlockSize)
            {
                int frameCount = Math.Min(BlockSize, leftChannel.Length - frameIndex);
                synthesizer.Render(leftChannel.AsSpan(frameIndex, frameCount), rightChannel.AsSpan(frameIndex, frameCount));
            }

            Assert.All(leftChannel, sample => Assert.True(float.IsFinite(sample)));
            Assert.True(Peak(leftChannel) > 0.02f, $"{preset.Identifier} too quiet");
            Assert.True(Peak(leftChannel) < 1.5f, $"{preset.Identifier} too loud");

            // Supersaw ist breit: links und rechts unterscheiden sich.
            Assert.True(Energy(Difference(leftChannel, rightChannel)) > 1e-3, preset.Identifier);
        }
    }

    [Fact]
    public void Engine_SendFeedsReturnBus()
    {
        ProjectDocument project = CreateSingleNoteProject(sendLevel: 1.0);
        using PlaybackEngine playbackEngine = new(project, workerThreadCount: 0);
        Assert.Equal(2, playbackEngine.ReturnBuses.Count);
        playbackEngine.Prepare(SampleRate, BlockSize);
        playbackEngine.Play();
        float[] interleavedBlock = new float[BlockSize * 2];
        float returnPeak = 0f;
        for (int blockIndex = 0; blockIndex < 100; blockIndex++)
        {
            playbackEngine.RenderInterleaved(interleavedBlock);
            returnPeak = Math.Max(returnPeak, playbackEngine.ReturnBuses[0].ChannelStrip.Meter.LeftPeak);
        }

        Assert.True(returnPeak > 1e-3f, $"return peak {returnPeak}");

        playbackEngine.SetSendLevel(playbackEngine.Tracks[0], 0, 0.0);
        Assert.Equal(0.0, project.Tracks[0].SendLevel(0));
    }

    [Fact]
    public void Engine_SilentSendLeavesReturnBusSilent()
    {
        ProjectDocument project = CreateSingleNoteProject(sendLevel: 0.0);
        using PlaybackEngine playbackEngine = new(project, workerThreadCount: 0);
        playbackEngine.Prepare(SampleRate, BlockSize);
        playbackEngine.Play();
        float[] interleavedBlock = new float[BlockSize * 2];
        float returnPeak = 0f;
        for (int blockIndex = 0; blockIndex < 100; blockIndex++)
        {
            playbackEngine.RenderInterleaved(interleavedBlock);
            returnPeak = Math.Max(returnPeak, playbackEngine.ReturnBuses[0].ChannelStrip.Meter.LeftPeak);
        }

        Assert.True(returnPeak < 1e-6f, $"return peak {returnPeak}");
    }

    [Fact]
    public void Project_DefaultMixerSetupSurvivesSaveAndLoad()
    {
        ProjectDocument project = CreateSingleNoteProject(sendLevel: 0.4);
        project.EnsureDefaultMixerSetup();
        project.Tracks[0].Effects.Add(new EffectDefinition { Kind = "compressor", IsBypassed = true, Parameters = new() { ["threshold"] = -30 } });
        project.Tracks[0].Arpeggiator = new ArpeggiatorDefinition { IsEnabled = true, Mode = 2, Octaves = 3 };

        ProjectDocument loadedProject = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));

        Assert.Equal(2, loadedProject.ReturnBuses.Count);
        Assert.Equal("reverb", loadedProject.ReturnBuses[0].Effects[0].Kind);
        Assert.Equal("limiter", loadedProject.MasterEffects[0].Kind);
        Assert.Equal(0.4, loadedProject.Tracks[0].SendLevel(0), 6);
        Assert.True(loadedProject.Tracks[0].Effects[0].IsBypassed);
        Assert.Equal(-30, loadedProject.Tracks[0].Effects[0].Parameters["threshold"]);
        Assert.Equal(3, loadedProject.Tracks[0].Arpeggiator.Octaves);
    }

    [Theory]
    [InlineData(WaveSampleFormat.Pcm16, 16, 1)]
    [InlineData(WaveSampleFormat.Pcm24, 24, 1)]
    [InlineData(WaveSampleFormat.IeeeFloat32Bit, 32, 3)]
    public void WaveFileWriter_WritesRequestedFormat(WaveSampleFormat sampleFormat, int expectedBitsPerSample, int expectedFormatTag)
    {
        string temporaryFilePath = Path.Combine(Path.GetTempPath(), $"afmixer-{Guid.NewGuid():N}.wav");
        try
        {
            using (WaveFileWriter waveFileWriter = new(temporaryFilePath, 44_100, 2, sampleFormat))
            {
                waveFileWriter.WriteInterleavedSamples([0.5f, -0.5f, 1.5f, -1.5f, 0f, 0f]);
            }

            byte[] fileBytes = File.ReadAllBytes(temporaryFilePath);
            Assert.Equal(expectedFormatTag, BitConverter.ToInt16(fileBytes, 20));
            Assert.Equal(expectedBitsPerSample, BitConverter.ToInt16(fileBytes, 34));
            int dataByteCount = BitConverter.ToInt32(fileBytes, 40);
            Assert.Equal(6 * expectedBitsPerSample / 8, dataByteCount);
            Assert.Equal(44 + dataByteCount, fileBytes.Length);

            if (sampleFormat == WaveSampleFormat.Pcm24)
            {
                int firstSample = fileBytes[44] | (fileBytes[45] << 8) | ((sbyte)fileBytes[46] << 16);
                Assert.InRange(firstSample, 4_194_000, 4_194_400);
                int clippedSample = fileBytes[50] | (fileBytes[51] << 8) | ((sbyte)fileBytes[52] << 16);
                Assert.Equal(8_388_607, clippedSample);
            }
        }
        finally
        {
            TestFiles.DeleteFile(temporaryFilePath);
        }
    }

    [Fact]
    public void OfflineRenderer_ReportsProgressAndCanBeCancelled()
    {
        ProjectDocument project = CreateSingleNoteProject(sendLevel: 0.3);
        string temporaryFilePath = Path.Combine(Path.GetTempPath(), $"afmixer-{Guid.NewGuid():N}.wav");
        try
        {
            List<double> reportedProgress = [];
            SynchronousProgress progress = new(reportedProgress.Add);
            OfflineRenderResult renderResult = OfflineRenderer.RenderToWaveFile(project, temporaryFilePath, 44_100, sampleFormat: WaveSampleFormat.Pcm16, progress: progress, workerThreadCount: 0);
            Assert.Equal(1.0, reportedProgress[^1]);
            Assert.True(renderResult.PeakLevel > 0.001f);
            Assert.True(renderResult.AudioDuration.TotalSeconds > 3.5);

            using CancellationTokenSource cancellation = new();
            cancellation.Cancel();
            Assert.Throws<OperationCanceledException>(() => OfflineRenderer.RenderToWaveFile(project, temporaryFilePath, cancellationToken: cancellation.Token, workerThreadCount: 0));
        }
        finally
        {
            TestFiles.DeleteFile(temporaryFilePath);
        }
    }

    [Fact]
    public void UndoHistory_MergesKnobMovementIntoOneStep()
    {
        UndoHistory undoHistory = new();
        double currentValue = 0.0;
        object knob = new();
        for (int stepIndex = 1; stepIndex <= 10; stepIndex++)
        {
            double valueBefore = currentValue;
            currentValue = stepIndex / 10.0;
            undoHistory.Record(new ValueEdit<double>(knob, "level", valueBefore, currentValue, value => currentValue = value, "Edit_SendLevel"));
        }

        Assert.Equal(1, undoHistory.UndoCount);
        undoHistory.Undo();
        Assert.Equal(0.0, currentValue);
        undoHistory.Redo();
        Assert.Equal(1.0, currentValue);
    }

    [Fact]
    public void Devices_AddMoveRemoveEffectsWithUndo()
    {
        using MainViewModel mainViewModel = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        DevicesViewModel devices = mainViewModel.Devices!;
        DeviceTargetViewModel firstTrackTarget = devices.TrackTargets.First();
        TrackRuntime trackRuntime = firstTrackTarget.Track!.Runtime;
        int effectCountBefore = firstTrackTarget.Effects.Count;

        devices.AddEffect(firstTrackTarget, "eq");
        devices.AddEffect(firstTrackTarget, "reverb");
        Assert.Equal(effectCountBefore + 2, firstTrackTarget.Effects.Count);
        Assert.Equal(effectCountBefore + 2, trackRuntime.Effects.ActiveEffects.Count);
        Assert.Equal("reverb", trackRuntime.Effects.ActiveEffects[^1].KindIdentifier);

        EffectViewModel reverbEffect = firstTrackTarget.Effects[^1];
        devices.MoveEffect(firstTrackTarget, reverbEffect.Definition, -1);
        Assert.Equal("reverb", trackRuntime.Effects.ActiveEffects[^2].KindIdentifier);

        EffectParameterViewModel mixKnob = reverbEffect.Parameters.First(parameter => parameter.Info.Identifier == "mix");
        mixKnob.KnobPosition = 1.0;
        Assert.Equal(100.0, reverbEffect.Instance!.GetParameter(reverbEffect.Instance.IndexOf("mix")));

        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(25.0, reverbEffect.Instance!.GetParameter(reverbEffect.Instance.IndexOf("mix")));
        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal("reverb", trackRuntime.Effects.ActiveEffects[^1].KindIdentifier);

        devices.RemoveEffect(firstTrackTarget, firstTrackTarget.Effects[^1].Definition);
        Assert.Equal(effectCountBefore + 1, trackRuntime.Effects.ActiveEffects.Count);
        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(effectCountBefore + 2, trackRuntime.Effects.ActiveEffects.Count);
    }

    [Fact]
    public void Devices_NewEffectGoesBeforeMasterLimiter()
    {
        using MainViewModel mainViewModel = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        DevicesViewModel devices = mainViewModel.Devices!;
        devices.AddEffect(devices.MasterTarget, "eq");
        Assert.Equal(["eq", "limiter"], devices.MasterTarget.ChainDefinitions.Select(definition => definition.Kind));
    }

    [Fact]
    public void Mixer_SendsAndArpeggiatorAreUndoable()
    {
        using MainViewModel mainViewModel = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = mainViewModel.Tracks[0];
        Assert.Equal(2, track.Sends.Count);
        Assert.Equal(2, mainViewModel.ReturnBuses.Count);

        double levelBefore = track.Sends[1].Level;
        track.Sends[1].Level = 0.8;
        Assert.Equal(0.8, track.Runtime.Sends[1].Level, 6);
        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(levelBefore, track.Runtime.Sends[1].Level, 6);

        ArpeggiatorViewModel arpeggiator = mainViewModel.Devices!.TargetFor(track)!.Arpeggiator!;
        bool wasEnabled = arpeggiator.IsEnabled;
        arpeggiator.IsEnabled = !wasEnabled;
        Assert.Equal(!wasEnabled, track.Runtime.InstrumentNode.ArpeggiatorSettings.IsEnabled);
        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(wasEnabled, track.Runtime.InstrumentNode.ArpeggiatorSettings.IsEnabled);
    }

    private static ProjectDocument CreateSingleNoteProject(double sendLevel)
    {
        ProjectDocument project = new() { Name = "Test", TempoBeatsPerMinute = 120 };
        project.Tracks.Add(new TrackDefinition
        {
            Name = "Synth",
            InstrumentKind = InstrumentKind.MonoSynth,
            SendLevels = [sendLevel, 0.0],
            Clips = [new MidiClipDefinition { StartBeat = 0, LengthBeats = 1, Notes = [new NoteDefinition { NoteNumber = 60, StartBeat = 0, LengthBeats = 0.5, Velocity = 0.9 }] }],
        });
        return project;
    }

    private static AudioEffect Create(string kindIdentifier, params (string Identifier, double Value)[] parameterValues)
    {
        AudioEffect effect = EffectCatalog.Create(kindIdentifier, parameterValues.ToDictionary(parameter => parameter.Identifier, parameter => parameter.Value))!;
        effect.Prepare(SampleRate, BlockSize);
        return effect;
    }

    private static (float[] Left, float[] Right) ProcessSignal(AudioEffect effect, float[] monoInput, bool isPlaying)
    {
        float[] leftChannel = (float[])monoInput.Clone();
        float[] rightChannel = (float[])monoInput.Clone();
        for (int frameIndex = 0; frameIndex < leftChannel.Length; frameIndex += BlockSize)
        {
            int frameCount = Math.Min(BlockSize, leftChannel.Length - frameIndex);
            EffectTiming timing = new(SampleRate, SamplesPerBeatAt120, frameIndex, isPlaying);
            effect.Process(leftChannel.AsSpan(frameIndex, frameCount), rightChannel.AsSpan(frameIndex, frameCount), timing);
        }

        return (leftChannel, rightChannel);
    }

    private static float[] Sine(double frequency, float amplitude, int sampleCount)
        => [.. Enumerable.Range(0, sampleCount).Select(sampleIndex => amplitude * (float)Math.Sin(2.0 * Math.PI * frequency * sampleIndex / SampleRate))];

    private static float Peak(ReadOnlySpan<float> samples)
    {
        float peak = 0f;
        foreach (float sample in samples)
        {
            peak = Math.Max(peak, Math.Abs(sample));
        }

        return peak;
    }

    private static int IndexOfPeak(ReadOnlySpan<float> samples)
    {
        int peakIndex = 0;
        for (int sampleIndex = 1; sampleIndex < samples.Length; sampleIndex++)
        {
            if (Math.Abs(samples[sampleIndex]) > Math.Abs(samples[peakIndex]))
            {
                peakIndex = sampleIndex;
            }
        }

        return peakIndex;
    }

    private static double Energy(ReadOnlySpan<float> samples)
    {
        double energy = 0.0;
        foreach (float sample in samples)
        {
            energy += sample * (double)sample;
        }

        return energy;
    }

    private static float[] Difference(float[] leftChannel, float[] rightChannel)
        => [.. leftChannel.Zip(rightChannel, (leftSample, rightSample) => leftSample - rightSample)];

    private sealed class SynchronousProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
