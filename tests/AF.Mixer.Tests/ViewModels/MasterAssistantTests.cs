using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Settings;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Etappe 17, A2: Master-Assistent – Analyse, Vorschlag und Einmessen.</summary>
public sealed class MasterAssistantTests
{
    private const int SampleRate = 48_000;

    private static readonly string[] TransparentChain = ["eq", "compressor", "limiter"];

    [Fact]
    public void TonalBalance_PinkNoiseIsFlatAndExtraBassShows()
    {
        (float[] left, float[] right) = PinkNoise(8.0, 0.1, seed: 3);
        TonalBalance pink = TonalBalance.Measure(left, right, SampleRate);
        Assert.All(pink.RegionDecibels, region => Assert.InRange(region, -1.5, 1.5));

        (float[] bassLeft, float[] bassRight) = AddBass(left, right, 6.0);
        TonalBalance heavy = TonalBalance.Measure(bassLeft, bassRight, SampleRate);
        Assert.True(heavy.RegionDecibels[0] > pink.RegionDecibels[0] + 3.0);
        Assert.Equal(TonalBalance.BandCount, heavy.BandDecibels.Count);
        Assert.InRange(TonalBalance.Neutral.BandDecibels[0], 2.9, 3.1);
        Assert.InRange(TonalBalance.Neutral.BandDecibels[^1], -5.1, -4.9);
    }

    [Fact]
    public void Suggest_BuildsAnEditableChainThatFollowsTheTargetAndCharacter()
    {
        MasterAnalysis mix = Analysis(-20.0, -3.0, [0.0, 1.5, 0.0, -2.0, -5.0], compressionReference: -9.0);
        MasterTarget target = MasterTarget.ForPlatform(MasterAssistant.TargetOf("spotify"));

        MasterSuggestion transparent = MasterAssistant.Suggest(mix, target, MasterCharacter.Transparent, intensity: 1.0);
        Assert.True(transparent.Effects.Select(effect => effect.Kind).SequenceEqual(TransparentChain));
        Assert.Equal(3.0, transparent.Effects[0].Parameters["lowGain"], 1);
        Assert.Equal(0.0, transparent.Effects[0].Parameters["highGain"], 1);
        Assert.Equal(6.0, transparent.Limiter.Parameters["inputGain"], 1);
        Assert.Equal(-1.3, transparent.Limiter.Parameters["ceiling"], 1);

        MasterSuggestion half = MasterAssistant.Suggest(mix, target, MasterCharacter.Transparent, intensity: 0.5);
        Assert.Equal(1.5, half.Effects[0].Parameters["lowGain"], 1);
        Assert.True(half.Dynamics!.Parameters["ratio"] < transparent.Dynamics!.Parameters["ratio"]);

        MasterSuggestion warm = MasterAssistant.Suggest(mix, target, MasterCharacter.Warm, 1.0);
        Assert.Contains(warm.Effects, effect => effect.Kind == SaturationEffect.Kind);
        Assert.True(warm.Effects[0].Parameters["highGain"] < 0);

        MasterSuggestion punch = MasterAssistant.Suggest(mix, target, MasterCharacter.Punch, 1.0);
        Assert.True(punch.Dynamics!.Parameters["ratio"] >= 3.0);

        MasterAnalysis boomy = Analysis(-12.0, -1.0, [8.0, 1.5, 0.0, -2.0, -5.0], compressionReference: -4.0, plr: 6.0);
        MasterSuggestion tamed = MasterAssistant.Suggest(boomy, target, MasterCharacter.Transparent, 1.0);
        Assert.Contains(tamed.Effects, effect => effect.Kind == MultibandCompressorEffect.Kind);
        Assert.Contains("Master_Warn_AlreadyDense", tamed.Warnings);
        Assert.Contains("Master_Warn_LouderThanTarget", tamed.Warnings);
        Assert.True(tamed.Limiter.Parameters["inputGain"] < 0);
    }

    [Fact]
    public void Calibrate_ReachesTheLoudnessTargetBelowTheTruePeak()
    {
        (float[] left, float[] right) = Music(12.0, 0.5);
        MasterAnalysis mix = MasterAnalysis.Measure(left, right, SampleRate);
        Assert.InRange(mix.IntegratedLufs, -32.0, -18.0);
        foreach (string key in new[] { "spotify", "apple-music", "club" })
        {
            MasterTarget target = MasterTarget.ForPlatform(MasterAssistant.TargetOf(key));
            MasterSuggestion suggestion = MasterAssistant.Suggest(mix, target, MasterCharacter.Transparent, 0.75);
            MasterAssistant.Calibrate(suggestion, target, left, right, SampleRate);
            Assert.InRange(suggestion.ResultLufs, target.Lufs - 0.5, target.Lufs + 0.5);
            Assert.True(suggestion.ResultTruePeak <= target.TruePeakDecibels + 0.1, key + ": " + suggestion.ResultTruePeak);
            Assert.NotNull(suggestion.ResultBalance);
        }
    }

    [Fact]
    public void Reference_SetsLoudnessAndBalance()
    {
        (float[] left, float[] right) = Music(8.0, 0.25);
        (float[] bassLeft, float[] bassRight) = AddBass(left, right, 4.0);
        MasterAnalysis reference = MasterAnalysis.Measure(bassLeft, bassRight, SampleRate);
        MasterTarget target = MasterTarget.FromReference(reference);
        Assert.Equal(Math.Clamp(reference.IntegratedLufs, -24, -6), target.Lufs, 3);
        Assert.Same(reference.Balance, target.Balance);

        MasterAnalysis mix = MasterAnalysis.Measure(left, right, SampleRate);
        MasterSuggestion suggestion = MasterAssistant.Suggest(mix, target, MasterCharacter.Clean, 1.0);
        Assert.True(suggestion.Effects[0].Parameters["lowGain"] > 1.0);
    }

    [Fact]
    public void LoudestWindow_FindsTheChorus()
    {
        LoudestWindowFinder finder = new(SampleRate);
        (float[] quiet, _) = Music(1.0, 0.02);
        (float[] loud, _) = Music(1.0, 0.2);
        for (int second = 0; second < 60; second++)
        {
            float[] source = second is >= 20 and < 35 ? loud : quiet;
            float[] interleaved = new float[source.Length * 2];
            for (int index = 0; index < source.Length; index++)
            {
                interleaved[index * 2] = source[index];
                interleaved[(index * 2) + 1] = source[index];
            }

            finder.Add(interleaved);
        }

        (double start, double length) = finder.Loudest(10.0);
        Assert.Equal(10.0, length, 1);
        Assert.InRange(start, 19.0, 26.0);
        Assert.InRange(finder.MeasuredSeconds, 59.5, 60.5);
    }

    [Fact]
    public void Rendering_FindsTheWindowAndRendersWithoutTheMasterChain()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        TrackDefinition keys = new() { Name = "Keys", InstrumentKind = InstrumentKind.Keys, VolumeDecibels = -6 };
        MidiClipDefinition clip = new() { StartBeat = 0, LengthBeats = 16 };
        for (int beat = 0; beat < 16; beat++)
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = beat, LengthBeats = 0.9, NoteNumber = 60 + (beat % 5), Velocity = beat >= 8 ? 1.0 : 0.3 });
        }

        keys.Clips.Add(clip);
        project.Tracks.Add(keys);
        project.MasterEffects.Add(new EffectDefinition { Kind = LimiterEffect.Kind, Parameters = new() { ["inputGain"] = 12 } });

        ProjectDocument copy = MasterRendering.CopyWithMasterChain(project, []);
        Assert.Empty(copy.MasterEffects);
        Assert.Single(project.MasterEffects);
        (double start, double length, double songLufs) = MasterRendering.FindLoudestWindow(copy, null, SampleRate, null, CancellationToken.None);
        Assert.InRange(length, 8.0, 9.0);
        Assert.Equal(0.0, start, 1);
        Assert.InRange(songLufs, -60.0, -5.0);

        (float[] left, float[] right) = MasterRendering.RenderWindow(copy, 4.0, 2.0, null, SampleRate, CancellationToken.None);
        Assert.Equal(2 * SampleRate, left.Length);
        Assert.Equal(left.Length, right.Length);
        Assert.InRange(MasterAnalysis.Measure(left, right, SampleRate).IntegratedLufs, -50.0, -5.0);
    }

    [Fact]
    public async Task Assistant_PreviewsComparesCancelsAndAppliesAsOneUndoStep()
    {
        using MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), new ImmediateDialogService(), new FakeMidiInputService(), new InMemorySettingsStore());
        main.LoadProject(SteadyProject(), projectFilePath: null);
        EffectDefinition existingLimiter = Assert.Single(main.Project.MasterEffects);
        int undoBefore = main.UndoHistory.UndoCount;

        MasterAssistantViewModel assistant = main.CreateMasterAssistant();
        Assert.True(assistant.IsTargetStep);
        assistant.SelectTargetCommand.Execute("spotify");
        assistant.NextCommand.Execute(null);
        Assert.True(assistant.IsCharacterStep);
        await assistant.AnalyzeAsync();
        Assert.False(assistant.HasError, assistant.ErrorText);
        Assert.True(assistant.IsSuggestionStep);
        Assert.Equal(3, assistant.Devices.Count);
        Assert.InRange(assistant.Suggestion!.ResultLufs, -14.5, -13.5);
        Assert.Equal(TonalBalance.BandCount, assistant.MixCurve.Count);
        Assert.Equal(4, assistant.Metrics.Count);

        // Vorschau: drei Geräte vorne, der vorhandene Limiter umgangen, gemastert leiser abgehört (gleich laut wie das Original).
        Assert.Equal(4, main.Project.MasterEffects.Count);
        Assert.True(existingLimiter.IsBypassed);
        Assert.True(main.PlaybackEngineForPreview!.MonitorTrimDecibels < -1.0);
        assistant.SetCompareModeCommand.Execute(MasterCompareMode.Original);
        Assert.False(existingLimiter.IsBypassed);
        Assert.True(main.Project.MasterEffects.Take(3).All(effect => effect.IsBypassed));
        Assert.Equal(0.0, main.PlaybackEngineForPreview.MonitorTrimDecibels, 3);
        assistant.SetCompareModeCommand.Execute(MasterCompareMode.Reference);
        Assert.Equal(MasterCompareMode.Original, assistant.CompareMode);

        // Stärke ändern: neu eingemessen, Lautheit bleibt am Ziel.
        double eqBefore = assistant.Suggestion.Effects[0].Parameters["lowGain"];
        assistant.Intensity = 0.2;
        await assistant.WorkTask;
        Assert.InRange(assistant.Suggestion!.ResultLufs, -14.5, -13.5);
        Assert.True(Math.Abs(assistant.Suggestion.Effects[0].Parameters["lowGain"]) <= Math.Abs(eqBefore) + 1e-9);

        // Abbrechen: alles wie vorher.
        assistant.CancelCommand.Execute(null);
        Assert.Same(existingLimiter, Assert.Single(main.Project.MasterEffects));
        Assert.False(existingLimiter.IsBypassed);
        Assert.Equal(undoBefore, main.UndoHistory.UndoCount);
        Assert.Null(main.MasterAssistant);

        // Übernehmen: ein Rückgängig-Schritt, Wahl im Projekt gespeichert.
        MasterAssistantViewModel second = main.CreateMasterAssistant();
        second.SelectCharacterCommand.Execute(MasterCharacter.Warm);
        await second.AnalyzeAsync();
        second.ApplyCommand.Execute(null);
        Assert.Equal(5, main.Project.MasterEffects.Count);
        Assert.Equal("Edit_MasterAssistant", main.UndoHistory.NextUndoDescriptionKey);
        MasterAssistantSettings settings = main.Project.MasterAssistant!;
        Assert.Equal("warm", settings.Character);
        Assert.Equal(4, settings.EffectIdentifiers.Count);
        Assert.Single(settings.BypassedIdentifiers);
        Assert.True(main.Project.MasterEffects[^1].IsBypassed);
        double exported = ExportedLufs(main.Project);
        Assert.InRange(exported, -14.6, -13.4);

        main.UndoCommand.Execute(null);
        Assert.Single(main.Project.MasterEffects);
        Assert.Null(main.Project.MasterAssistant);
        main.RedoCommand.Execute(null);

        // Noch einmal, ohne Umgehen: die früheren Geräte werden ersetzt, der Limiter läuft wieder.
        MasterAssistantViewModel third = main.CreateMasterAssistant();
        Assert.Equal(MasterCharacter.Warm, third.Character);
        third.BypassesExisting = false;
        await third.AnalyzeAsync();
        third.ApplyCommand.Execute(null);
        Assert.Equal(5, main.Project.MasterEffects.Count);
        Assert.False(main.Project.MasterEffects[^1].IsBypassed);
        Assert.Empty(main.Project.MasterAssistant!.BypassedIdentifiers);
        Assert.InRange(ExportedLufs(main.Project), -14.6, -13.4);
    }

    /// <summary>Mit lauten Geräten auf der Summe klingen „Original“ und „Gemastert“ gleich laut, und nichts wird angehoben.</summary>
    [Theory]
    [InlineData(18.0, true)]
    [InlineData(18.0, false)]
    [InlineData(6.0, true)]
    [InlineData(-6.0, true)]
    public async Task Compare_IsEquallyLoudWithExistingMasterDevices(double existingInputGain, bool bypassesExisting)
    {
        using MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), new ImmediateDialogService(), new FakeMidiInputService(), new InMemorySettingsStore());
        ProjectDocument project = SteadyProject();
        project.MasterEffects[0].Parameters["inputGain"] = existingInputGain;
        main.LoadProject(project, projectFilePath: null);
        MasterAssistantViewModel assistant = main.CreateMasterAssistant();
        assistant.BypassesExisting = bypassesExisting;
        await assistant.AnalyzeAsync();
        Assert.False(assistant.HasError, assistant.ErrorText);

        double masteredTrim = main.PlaybackEngineForPreview!.MonitorTrimDecibels;
        double masteredLufs = ExportedLufs(main.Project) + masteredTrim;
        assistant.CompareMode = MasterCompareMode.Original;
        double originalTrim = main.PlaybackEngineForPreview.MonitorTrimDecibels;
        double originalLufs = ExportedLufs(main.Project) + originalTrim;

        Assert.InRange(masteredLufs - originalLufs, -0.7, 0.7);
        Assert.InRange(masteredTrim, -60.0, 1e-9);
        Assert.InRange(originalTrim, -60.0, 1e-9);

        assistant.IsLoudnessCompensated = false;
        Assert.Equal(0.0, main.PlaybackEngineForPreview.MonitorTrimDecibels, 6);
    }

    // Eine Keys-Spur, die gleichmäßig spielt, und der Schutz-Limiter in der Summe.
    internal static ProjectDocument SteadyProject()
    {
        ProjectDocument project = new() { Name = "Master", TempoBeatsPerMinute = 120 };
        TrackDefinition keys = new() { Name = "Keys", InstrumentKind = InstrumentKind.Keys, VolumeDecibels = -10 };
        MidiClipDefinition clip = new() { StartBeat = 0, LengthBeats = 16 };
        for (int beat = 0; beat < 16; beat++)
        {
            foreach (int note in new[] { 48, 55, 60, 64 })
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = beat, LengthBeats = 0.95, NoteNumber = note + (beat / 4 % 2 * 2), Velocity = 0.8 });
            }
        }

        keys.Clips.Add(clip);
        project.Tracks.Add(keys);
        project.MasterEffects.Add(new EffectDefinition { Kind = LimiterEffect.Kind });
        return project;
    }

    internal static double ExportedLufs(ProjectDocument project)
    {
        AF.Mixer.Dsp.Analysis.LoudnessMeter meter = new();
        meter.Prepare(SampleRate);
        using NullSink sink = new();
        float[] left = new float[256];
        float[] right = new float[256];
        OfflineRenderer.Render(project, sink, 0.0, 16.0, SampleRate, 256, 0.0, null, null, null, block =>
        {
            int frames = block.Length / 2;
            for (int index = 0; index < frames; index++)
            {
                left[index] = block[index * 2];
                right[index] = block[(index * 2) + 1];
            }

            meter.Process(left.AsSpan(0, frames), right.AsSpan(0, frames));
        }, CancellationToken.None);
        return meter.IntegratedLufs;
    }

    private sealed class NullSink : IAudioSampleSink
    {
        public void WriteInterleavedSamples(ReadOnlySpan<float> interleavedSamples)
        {
        }

        public void Dispose()
        {
        }
    }

    internal static MasterAnalysis Analysis(double lufs, double truePeak, double[] regions, double compressionReference, double plr = double.NaN)
        => new(lufs, double.IsNaN(plr) ? truePeak : lufs + plr, 0.5, 0.8, compressionReference, TonalBalance.FromRegions(regions), 30.0);

    internal static (float[] Left, float[] Right) PinkNoise(double seconds, double amplitude, int seed)
    {
        Random random = new(seed);
        int frames = (int)(seconds * SampleRate);
        float[] left = new float[frames];
        double b0 = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0, b5 = 0, b6 = 0;
        for (int index = 0; index < frames; index++)
        {
            double white = (random.NextDouble() * 2.0) - 1.0;
            b0 = (0.99886 * b0) + (white * 0.0555179);
            b1 = (0.99332 * b1) + (white * 0.0750759);
            b2 = (0.96900 * b2) + (white * 0.1538520);
            b3 = (0.86650 * b3) + (white * 0.3104856);
            b4 = (0.55000 * b4) + (white * 0.5329522);
            b5 = (-0.7616 * b5) - (white * 0.0168980);
            double pink = b0 + b1 + b2 + b3 + b4 + b5 + b6 + (white * 0.5362);
            b6 = white * 0.115926;
            left[index] = (float)(pink * amplitude * 0.11);
        }

        return (left, (float[])left.Clone());
    }

    // Rauschen mit Schlägen (Hüllkurve je halbe Sekunde) – wie Musik mit Spitzen über der Lautheit.
    internal static (float[] Left, float[] Right) Music(double seconds, double amplitude)
    {
        (float[] left, float[] right) = PinkNoise(seconds, amplitude, seed: 11);
        int beat = SampleRate / 2;
        for (int index = 0; index < left.Length; index++)
        {
            double phase = (index % beat) / (double)beat;
            float envelope = (float)(0.35 + (0.65 * Math.Exp(-phase * 8.0)));
            left[index] *= envelope;
            right[index] *= envelope;
        }

        return (left, right);
    }

    private static (float[] Left, float[] Right) AddBass(float[] left, float[] right, double boostDecibels)
    {
        float[] outLeft = (float[])left.Clone();
        float[] outRight = (float[])right.Clone();
        AudioEffect eq = EffectCatalog.Create(EqualizerEffect.Kind, new Dictionary<string, double> { ["lowFrequency"] = 120, ["lowGain"] = boostDecibels })!;
        eq.Prepare(SampleRate, 512);
        for (int start = 0; start < outLeft.Length; start += 512)
        {
            int count = Math.Min(512, outLeft.Length - start);
            eq.Process(outLeft.AsSpan(start, count), outRight.AsSpan(start, count), new EffectTiming(SampleRate, SampleRate / 2.0, start, true));
        }

        return (outLeft, outRight);
    }
}
