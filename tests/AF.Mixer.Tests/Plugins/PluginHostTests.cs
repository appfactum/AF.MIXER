using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.PluginHost.Clap;
using AF.Mixer.PluginHost.Vst3;
using AF.Mixer.Plugins;
using AF.Mixer.PluginInterop;

namespace AF.Mixer.Tests.Plugins;

public sealed unsafe class PluginLayoutTests
{
    [Fact]
    public void ClapStructures_MatchTheCHeaders()
    {
        Assert.Equal(40, sizeof(ClapPluginEntry));
        Assert.Equal(88, sizeof(ClapPluginDescriptor));
        Assert.Equal(96, sizeof(ClapPlugin));
        Assert.Equal(88, sizeof(ClapHost));
        Assert.Equal(64, sizeof(ClapProcess));
        Assert.Equal(32, sizeof(ClapAudioBuffer));
        Assert.Equal(40, sizeof(ClapEventNote));
        Assert.Equal(40, sizeof(ClapEventNoteExpression));
        Assert.Equal(36, sizeof(ClapEventMidi2));
        Assert.Equal(268, sizeof(ClapNotePortInfo));
        Assert.Equal(56, sizeof(ClapEventParamValue));
        Assert.Equal(104, sizeof(ClapEventTransport));
        Assert.Equal(1320, sizeof(ClapParamInfo));
        Assert.Equal(288, sizeof(ClapAudioPortInfo));
        Assert.Equal(120, sizeof(ClapPluginGui));
        Assert.Equal(48, sizeof(ClapPluginParams));
    }

    [Fact]
    public void Vst3Structures_MatchTheCppHeaders()
    {
        Assert.Equal(80, sizeof(ProcessData));
        Assert.Equal(24, sizeof(AudioBusBuffers));
        Assert.Equal(24, sizeof(ProcessSetup));
        Assert.Equal(48, sizeof(Vst3Event));
        Assert.Equal(792, sizeof(ParameterInfo));
        Assert.Equal(440, sizeof(PClassInfo2));
        Assert.Equal(116, sizeof(PClassInfo));
        Assert.Equal(452, sizeof(PFactoryInfo));
        Assert.Equal(276, sizeof(BusInfo));
        Assert.Equal(112, sizeof(ProcessContext));
    }

    [Fact]
    public void SharedBlock_RingReturnsZerosForMissingFrames()
    {
        string path = Path.Combine(Path.GetTempPath(), "afmixer-ring-" + Guid.NewGuid().ToString("N"));
        using SharedAudioBlock block = SharedAudioBlock.Create(path, 64);
        using SharedAudioBlock other = SharedAudioBlock.Open(path, 64);
        other.WriteOutput(0, 0, Enumerable.Repeat(0.5f, 64).ToArray());
        other.DoneFrameEnd = 64;
        float[] read = new float[64];
        block.ReadOutput(0, 32, read, block.DoneFrameEnd);
        Assert.Equal(0.5f, read[0]);
        Assert.Equal(0.5f, read[31]);
        Assert.Equal(0f, read[32]);
        block.ReadOutput(0, -10, read, block.DoneFrameEnd);
        Assert.Equal(0f, read[0]);
        Assert.Equal(0.5f, read[10]);
    }
}

/// <summary>
/// Läuft nicht neben anderen Tests: Plugin-Liste und laufende Sandboxen gelten für das ganze Programm, und andere
/// Tests ersetzen bzw. beenden sie.
/// </summary>
[CollectionDefinition(nameof(PluginSandboxCollection), DisableParallelization = true)]
public sealed class PluginSandboxCollection;

/// <summary>Plugins in ihrem eigenen Prozess: Prüfen, Laden, Rechnen, Absturz.</summary>
[Collection(nameof(PluginSandboxCollection))]
public sealed class PluginSandboxTests
{
    private const int Frames = 256;

    [Fact]
    public void Scan_FindsClapAndVst3TestPlugins()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginTestEnvironment.Prepare();
        PluginFileRecord clap = PluginScanner.ScanFileAsync(PluginFormat.Clap, PluginTestEnvironment.ClapPath, CancellationToken.None).GetAwaiter().GetResult();
        Assert.Equal(2, clap.Plugins.Count);
        Assert.Contains(clap.Plugins, plugin => plugin.Kind == PluginKind.Instrument && plugin.Name == "AF Test Synth");
        PluginDescription gain = clap.Plugins.First(plugin => plugin.ClassId == "af.test.gain");
        Assert.Equal(64, gain.LatencySamples);
        Assert.Equal(2, gain.Parameters.Count);
        Assert.Equal(2.0, gain.Parameters[0].Maximum);

        PluginFileRecord vst3 = PluginScanner.ScanFileAsync(PluginFormat.Vst3, PluginTestEnvironment.Vst3Path, CancellationToken.None).GetAwaiter().GetResult();
        PluginDescription vst3Gain = Assert.Single(vst3.Plugins);
        Assert.Equal(PluginKind.Effect, vst3Gain.Kind);
        Assert.Equal(32, vst3Gain.LatencySamples);
        Assert.Equal("Gain", vst3Gain.Parameters[0].Name);
        Assert.Equal(0.5, vst3Gain.Parameters[0].DefaultValue);

        PluginFileRecord broken = PluginScanner.ScanFileAsync(PluginFormat.Clap, Path.Combine(PluginTestEnvironment.Folder!, "missing.clap"), CancellationToken.None).GetAwaiter().GetResult();
        Assert.Empty(broken.Plugins);
        Assert.NotEmpty(broken.ProblemKind);
    }

    /// <summary>Sammeldatei (WaveShell): Ein Absturz und ein Hänger kosten nur die beiden Plugins, nicht die Datei.</summary>
    [Fact]
    public async Task Scan_KeepsAllOtherPluginsOfAShell()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginTestEnvironment.Prepare();
        int previousLimit = PluginScanner.ClassLimitMilliseconds;
        PluginScanner.ClassLimitMilliseconds = 6_000;
        try
        {
            List<(int Number, int Count)> steps = [];
            PluginFileRecord shell = await PluginScanner.ScanFileAsync(PluginFormat.Clap, PluginTestEnvironment.ShellPath, CancellationToken.None, (number, count) => steps.Add((number, count)));

            Assert.Equal(38, shell.Plugins.Count);
            Assert.Equal(38, shell.Plugins.Select(plugin => plugin.ClassId).Distinct().Count());
            Assert.DoesNotContain(shell.Plugins, plugin => plugin.ClassId is "af.test.shell.7" or "af.test.shell.11");
            Assert.All(shell.Plugins, plugin => Assert.Equal(2, plugin.Parameters.Count));
            Assert.Equal("partial", shell.ProblemKind);
            Assert.Contains("#8 crashed", shell.Problem, StringComparison.Ordinal);
            Assert.Contains("#12 no answer", shell.Problem, StringComparison.Ordinal);
            Assert.Equal(Enumerable.Range(1, 40).Select(number => (number, 40)), steps);
        }
        finally
        {
            PluginScanner.ClassLimitMilliseconds = previousLimit;
        }
    }

    /// <summary>Ein Plugin, das noch lädt, lässt sich sofort entfernen: Die Oberfläche wartet nicht auf das Laden.</summary>
    [Fact]
    public async Task Dispose_DoesNotWaitForALoadingPlugin()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginTestEnvironment.Prepare();
        PluginDescription hanging = new() { Format = PluginFormat.Clap, Path = PluginTestEnvironment.ShellPath, ClassId = "af.test.shell.11", Name = "Hang" };
        PluginSandbox sandbox = new(hanging, isOffline: false);
        Task loading = sandbox.StartInBackground(48_000, Frames);
        await Task.Delay(3_000);
        Assert.False(loading.IsCompleted);
        Assert.Empty(sandbox.LastError);

        long start = Stopwatch.GetTimestamp();
        sandbox.Dispose();
        Assert.True(Stopwatch.GetElapsedTime(start).TotalSeconds < 3.0);
        await loading.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(sandbox.IsRunning);
    }

    [Fact]
    public void ClapEffect_AppliesGainWithOneBlockDelay()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginDescription plugin = PluginTestEnvironment.Describe(PluginFormat.Clap, "af.test.gain");
        using PluginSandbox sandbox = new(plugin, isOffline: true);
        sandbox.EnsureStarted(48_000, Frames);
        Assert.Equal(Frames + 64, sandbox.LatencySamples);
        (float[] input, float[] output) = Run(sandbox, blocks: 8, [new PluginParameterChange(0, 0, 0.5)]);
        // Ausgabe = Eingang einen Block später, halb so laut.
        for (int frame = Frames; frame < input.Length; frame++)
        {
            Assert.Equal(input[frame - Frames] * 0.5f, output[frame], 4);
        }
    }

    [Fact]
    public void Vst3Effect_AppliesNormalizedGain()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginDescription plugin = PluginTestEnvironment.Describe(PluginFormat.Vst3, "AF000001111122223333444455556666");
        using PluginSandbox sandbox = new(plugin, isOffline: true);
        sandbox.EnsureStarted(48_000, Frames);
        (float[] input, float[] output) = Run(sandbox, blocks: 6, [new PluginParameterChange(0, 0, 0.25)]);
        for (int frame = 2 * Frames; frame < input.Length; frame++)
        {
            Assert.Equal(input[frame - Frames] * 0.5f, output[frame], 4);
        }

        // Texte kommen im Hintergrund (die Oberfläche wartet nie): erst null, dann der Text des Plugins.
        using ManualResetEventSlim arrived = new();
        sandbox.ValueTextsArrived += arrived.Set;
        string? first = sandbox.ValueText(0, 0.25);
        Assert.True(first is null || first == "0.50x");
        Assert.True(first is not null || arrived.Wait(5_000));
        Assert.Equal("0.50x", sandbox.ValueText(0, 0.25));
    }

    [Fact]
    public void State_SurvivesANewProcess()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginDescription plugin = PluginTestEnvironment.Describe(PluginFormat.Clap, "af.test.gain");
        byte[] state;
        using (PluginSandbox first = new(plugin, isOffline: true))
        {
            first.EnsureStarted(48_000, Frames);
            Run(first, blocks: 3, [new PluginParameterChange(0, 0, 0.25)]);
            state = first.GetState()!;
        }

        Assert.Equal(8, state.Length);
        using PluginSandbox second = new(plugin, isOffline: true);
        second.SetState(state);
        second.EnsureStarted(48_000, Frames);
        (float[] input, float[] output) = Run(second, blocks: 4, []);
        Assert.Equal(input[Frames] * 0.25f, output[2 * Frames], 4);
    }

    [Fact]
    public void Crash_MutesAndRestartsWithLastState()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginDescription plugin = PluginTestEnvironment.Describe(PluginFormat.Clap, "af.test.gain");
        using PluginSandbox sandbox = new(plugin, isOffline: false);
        sandbox.EnsureStarted(48_000, Frames);
        RunRealtime(sandbox, blocks: 4, [new PluginParameterChange(0, 0, 0.5)]);
        sandbox.GetState();
        using ManualResetEventSlim crashed = new();
        using ManualResetEventSlim restarted = new();
        sandbox.Crashed += crashed.Set;
        sandbox.Restarted += restarted.Set;
        sandbox.KillForTest();
        Assert.True(crashed.Wait(5_000), "crash not detected");
        float[] silent = RunRealtime(sandbox, blocks: 1, []).Output;
        Assert.All(silent, sample => Assert.Equal(0f, sample));
        Assert.True(restarted.Wait(20_000), "no restart");
        (float[] input, float[] output) = RunRealtime(sandbox, blocks: 12, []);
        Assert.Equal(input[input.Length - (2 * Frames)] * 0.5f, output[input.Length - Frames], 3);
    }

    [Fact]
    public void CrashingPlugin_OnlyKillsItsOwnProcess()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginDescription plugin = PluginTestEnvironment.Describe(PluginFormat.Vst3, "AF000001111122223333444455556666");
        using PluginSandbox sandbox = new(plugin, isOffline: false);
        sandbox.EnsureStarted(48_000, Frames);
        using ManualResetEventSlim crashed = new();
        sandbox.Crashed += crashed.Set;
        RunRealtime(sandbox, blocks: 3, [new PluginParameterChange(1, 0, 1.0)]);
        Assert.True(crashed.Wait(5_000), "crash not detected");
        Assert.True(sandbox.IsCrashed);
    }

    [Fact]
    public void ClapInstrument_PlaysNotes()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginDescription plugin = PluginTestEnvironment.Describe(PluginFormat.Clap, "af.test.synth");
        using PluginSandbox sandbox = new(plugin, isOffline: true);
        sandbox.EnsureStarted(48_000, Frames);
        float[] silence = new float[Frames];
        float[] left = new float[Frames];
        float[] right = new float[Frames];
        double energy = 0;
        for (int block = 0; block < 6; block++)
        {
            PluginEvent[] events = block == 0 ? [new PluginEvent(0, PluginEvent.NoteOn, 69, 1f)] : [];
            sandbox.Process(silence, silence, left, right, events, [], new PluginTransport(120, 0, block * Frames, true, 4, 4));
            energy += left.Sum(sample => sample * (double)sample);
        }

        Assert.True(energy > 1.0, $"energy {energy}");
    }

    [Theory]
    [InlineData(0.0, 0.0, 440.0)]
    [InlineData(12.0, 0.0, 880.0)]
    [InlineData(-5.0, 1.0, 369.994)]
    public void ClapInstrument_GetsNoteExpressionAndMidi2Controllers(double noteSemitones, double wheel, double expectedHertz)
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginDescription plugin = PluginTestEnvironment.Describe(PluginFormat.Clap, "af.test.synth");
        using PluginSandbox sandbox = new(plugin, isOffline: true);
        sandbox.EnsureStarted(48_000, Frames);
        float[] silence = new float[Frames];
        float[] left = new float[Frames];
        float[] right = new float[Frames];
        List<float> samples = [];
        int blocks = 48_000 / Frames;
        for (int block = 0; block < blocks + 2; block++)
        {
            // Die Verstimmung kommt vor dem Anschlag, wie sie AF.MIXER schickt; das Rad läuft in 32 Bit (Testplugin: ±2 Halbtöne).
            PluginEvent[] events = block == 0
                ? [new PluginEvent(0, PluginEvent.NotePitch, 69, (float)noteSemitones), new PluginEvent(0, PluginEvent.NoteOn, 69, 1f), new PluginEvent(0, PluginEvent.PitchBend, 0, (float)wheel)]
                : [];
            sandbox.Process(silence, silence, left, right, events, [], new PluginTransport(120, 0, block * Frames, true, 4, 4));
            if (block >= 2)
            {
                samples.AddRange(left);
            }
        }

        int crossings = Enumerable.Range(1, samples.Count - 1).Count(index => samples[index - 1] < 0f && samples[index] >= 0f);
        Assert.Equal(expectedHertz, crossings * 48_000.0 / samples.Count, 2.0);
    }

    [Fact]
    public void EngineChain_HostsPluginEffectAndReusesItsProcess()
    {
        if (!PluginTestEnvironment.IsAvailable)
        {
            return;
        }

        PluginDescription plugin = PluginTestEnvironment.Describe(PluginFormat.Clap, "af.test.gain");
        PluginRuntime.Install();
        PluginRuntime.Registry.Add(new PluginFileRecord { Format = PluginFormat.Clap, Path = plugin.Path, Plugins = [plugin] });
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        TrackDefinition track = new() { Name = "Synth", InstrumentKind = InstrumentKind.MonoSynth };
        track.Clips.Add(new MidiClipDefinition { LengthBeats = 8, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 8, NoteNumber = 57, Velocity = 0.9 }] });
        EffectDefinition effect = PluginRuntime.CreateEffectDefinition(plugin);
        effect.Parameters["0"] = 0.5;
        track.Effects.Add(effect);
        project.Tracks.Add(track);

        // Live-Engine: Neuaufbau übernimmt den laufenden Prozess.
        RenderEnergy(project, offline: false);
        PluginSandbox? first = PluginRuntime.SandboxFor(effect.Identifier);
        Assert.NotNull(first);
        RenderEnergy(project, offline: false);
        Assert.True(ReferenceEquals(first, PluginRuntime.SandboxFor(effect.Identifier)), "process was not reused");

        // Offline (Export): eigene Sandbox, jeder Block wird abgewartet – reproduzierbar.
        double withPlugin = RenderEnergy(project, offline: true);
        double again = RenderEnergy(project, offline: true);
        Assert.True(withPlugin > 0.1, $"energy {withPlugin}");
        Assert.Equal(withPlugin, again, 6);

        effect.Parameters["0"] = 1.0;
        double louder = RenderEnergy(project, offline: true);
        Assert.True(louder > withPlugin * 3, $"{louder} vs {withPlugin}");
        PluginInstancePool.Sweep(force: true);
    }

    private static double RenderEnergy(ProjectDocument project, bool offline)
    {
        using PlaybackEngine engine = offline ? PlaybackEngine.CreateOffline(project, workerThreadCount: 0) : new(project, workerThreadCount: 0);
        engine.Prepare(48_000, Frames);
        engine.Play();
        float[] block = new float[2 * Frames];
        double energy = 0;
        for (int index = 0; index < 60; index++)
        {
            engine.RenderInterleaved(block);
            energy += block.Sum(sample => sample * (double)sample);
            if (!offline)
            {
                Thread.Sleep(1);
            }
        }

        return energy;
    }

    private static (float[] Input, float[] Output) Run(PluginSandbox sandbox, int blocks, PluginParameterChange[] firstChanges)
    {
        float[] input = new float[blocks * Frames];
        float[] output = new float[blocks * Frames];
        for (int frame = 0; frame < input.Length; frame++)
        {
            input[frame] = (float)Math.Sin(frame * 0.05);
        }

        for (int block = 0; block < blocks; block++)
        {
            Span<float> slice = input.AsSpan(block * Frames, Frames);
            Span<float> left = output.AsSpan(block * Frames, Frames);
            float[] right = new float[Frames];
            sandbox.Process(slice, slice, left, right, [], block == 0 ? firstChanges : [], new PluginTransport(120, 0, block * Frames, true, 4, 4));
        }

        return (input, output);
    }

    private static (float[] Input, float[] Output) RunRealtime(PluginSandbox sandbox, int blocks, PluginParameterChange[] firstChanges)
    {
        float[] input = new float[blocks * Frames];
        float[] output = new float[blocks * Frames];
        for (int frame = 0; frame < input.Length; frame++)
        {
            input[frame] = (float)Math.Sin(frame * 0.05);
        }

        for (int block = 0; block < blocks; block++)
        {
            float[] right = new float[Frames];
            sandbox.Process(input.AsSpan(block * Frames, Frames), input.AsSpan(block * Frames, Frames), output.AsSpan(block * Frames, Frames), right, [], block == 0 ? firstChanges : [], new PluginTransport(120, 0, block * Frames, true, 4, 4));
            Thread.Sleep(6);
        }

        return (input, output);
    }
}
