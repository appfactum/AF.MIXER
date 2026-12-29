using AF.Mixer.Engine.Nodes;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

public sealed class FreezeTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 512;

    [Fact]
    public void FrozenTrack_SoundsLikeTheLiveTrackAndKeepsTheFaderLive()
    {
        ProjectDocument project = CreateProject();
        float[] live = Render(project, frozen: null, volumeDecibels: -6.0);

        FrozenTrackAudio? audio = FreezeRenderer.Render(project, project.Tracks[0].Identifier, SampleRate, "key");
        Assert.NotNull(audio);
        float[] frozen = Render(project, audio, volumeDecibels: -6.0);

        double difference = live.Zip(frozen).Max(pair => Math.Abs(pair.First - pair.Second));
        double peak = live.Max(MathF.Abs);
        Assert.True(peak > 0.01, $"peak {peak}");
        Assert.True(difference < peak * 0.02, $"difference {difference} vs peak {peak}");

        float[] quieter = Render(project, audio, volumeDecibels: -18.0);
        Assert.True(quieter.Max(MathF.Abs) < peak * 0.4);
    }

    private static ProjectDocument CreateProject()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        TrackDefinition track = new() { Name = "Bass", InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "warm-bass" };
        track.Effects.Add(new EffectDefinition { Kind = "eq", Parameters = new() { ["lowGain"] = 3 } });
        MidiClipDefinition clip = new() { LengthBeats = 4 };
        for (int beat = 0; beat < 4; beat++)
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = beat, LengthBeats = 0.5, NoteNumber = 40 + beat, Velocity = 0.8 });
        }

        track.Clips.Add(clip);
        project.Tracks.Add(track);
        return project;
    }

    private static float[] Render(ProjectDocument project, FrozenTrackAudio? frozen, double volumeDecibels)
    {
        ProjectDocument copy = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        copy.Tracks[0].VolumeDecibels = volumeDecibels;
        using PlaybackEngine engine = new(copy, workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        engine.SetFrozenAudio(engine.Tracks[0], frozen);
        engine.Play();
        float[] block = new float[BlockSize * 2];
        List<float> output = [];
        for (int index = 0; index < 180; index++)
        {
            engine.RenderInterleaved(block);
            output.AddRange(block);
        }

        return [.. output];
    }
}

public sealed class CueMixTests
{
    [Fact]
    public void CueMix_OwnMixAndMetronomeOnlyInHeadphones()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        TrackDefinition track = new() { Name = "Keys", InstrumentKind = InstrumentKind.MonoSynth, VolumeDecibels = -60 };
        track.Clips.Add(new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 4, NoteNumber = 48, Velocity = 0.9 }] });
        project.Tracks.Add(track);
        project.CueMix = new CueMixDefinition { IsEnabled = true, FollowsMaster = false, IncludesMetronome = true, IsMetronomeOnlyInCue = true, FirstOutputChannel = 2 };
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(48_000, 256);
        engine.RefreshCueMix();
        engine.Metronome.IsEnabled = true;
        engine.Play();
        float[] block = new float[256 * 4];
        float masterPeak = 0, cuePeak = 0;
        for (int index = 0; index < 40; index++)
        {
            engine.RenderMultichannel(block, 4, 2);
            for (int frame = 0; frame < 256; frame++)
            {
                masterPeak = MathF.Max(masterPeak, MathF.Abs(block[frame * 4]));
                cuePeak = MathF.Max(cuePeak, MathF.Abs(block[(frame * 4) + 2]));
            }
        }

        // Fader −60 dB: im Master fast nichts, im Kopfhörer (vor dem Fader) deutlich – und der Klick nur dort.
        Assert.True(masterPeak < 0.01f, $"master {masterPeak}");
        Assert.True(cuePeak > 0.05f, $"cue {cuePeak}");
    }
}

public sealed class MacroModulationTests
{
    [Fact]
    public void Lfo_OnInstrumentCutoff_ChangesTheSound()
    {
        float[] plain = Render(withLfo: false);
        float[] modulated = Render(withLfo: true);
        double difference = plain.Zip(modulated).Sum(pair => Math.Abs(pair.First - pair.Second)) / plain.Length;
        Assert.True(difference > 0.002, $"difference {difference}");
    }

    private static float[] Render(bool withLfo)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        TrackDefinition track = new() { Name = "Lead", InstrumentKind = InstrumentKind.MonoSynth };
        track.InstrumentMacros["cutoff"] = 2_000;
        track.Clips.Add(new MidiClipDefinition { LengthBeats = 8, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 8, NoteNumber = 45, Velocity = 0.9 }] });
        if (withLfo)
        {
            ModulatorDefinition lfo = new() { Name = "LFO 1", PeriodBeats = 1, Shape = ModulatorShape.Square };
            lfo.Targets.Add(new ModulatorTarget { TargetKey = RoutingKeys.InstrumentMacro("cutoff"), Depth = 0.8 });
            track.Modulators.Add(lfo);
        }

        project.Tracks.Add(track);
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.AppliesMacrosSynchronously = true;
        engine.Prepare(48_000, 256);
        engine.RefreshAutomation();
        engine.Play();
        float[] block = new float[512];
        List<float> output = [];
        for (int index = 0; index < 400; index++)
        {
            engine.RenderInterleaved(block);
            output.AddRange(block);
        }

        return [.. output];
    }
}

public sealed class SoundOptimizationTests
{
    [Fact]
    public void FactoryPresets_AreLevelMatched()
    {
        List<string> outliers = [];
        // AF GMSynth bleibt außen vor: seine Klänge kommen aus der Klangbank des Projekts, und ihr Pegelverhältnis
        // untereinander gehört zur Bank (MIDI-Dateien rechnen damit). AF Materia, AF Vector, AF Nebula und AF Prisma sind auch auf gehaltene Töne abgeglichen,
        // viele Klänge schwellen erst an: eigene Prüfungen in AfMateriaPresetTests, AfVectorPresetTests, AfNebulaPresetTests und AfPrismaPresetTests.
        foreach (InstrumentKindInfo kindInfo in InstrumentCatalog.Kinds.Where(info => info.Kind is not (InstrumentKind.Sampler or InstrumentKind.GmSynth or InstrumentKind.Materia or InstrumentKind.Vector or InstrumentKind.Nebula or InstrumentKind.Prisma)))
        {
            foreach (InstrumentPresetInfo preset in InstrumentCatalog.PresetsFor(kindInfo.Kind))
            {
                double loudness = InstrumentLevelCalibration.MeasurePhraseLoudness(kindInfo.Kind, preset.Identifier);
                // Effekte mit langem Einsatz (DX7-Bänke) werden höchstens um 12 dB angehoben: in der Messzeit leiser.
                // „Percussive Sound 1“ (Juno-60): kurzer Rauschstoß, wegen der Spitzen 3 dB zurückgenommen.
                double tolerance = preset.Identifier is "supersaw.pluck" or "poly.juno60-percussive-sound-1" ? 3.5
                    : preset.Identifier is "dx7rom.take-off" or "dx7rom.evolution" ? 15.0
                    : 1.0;
                if (Math.Abs(loudness - InstrumentLevelCalibration.TargetLufs) > tolerance)
                {
                    outliers.Add($"{preset.Identifier}: {loudness:F1} LUFS");
                }
            }
        }

        Assert.True(outliers.Count == 0, string.Join(", ", outliers));
    }

    [Fact]
    public void CustomFmVoicesAndSamplers_AreNotTrimmed()
    {
        Assert.Equal(0.0, InstrumentLevelCalibration.TrimDecibels(new TrackDefinition { InstrumentKind = InstrumentKind.Sampler }));
        Assert.Equal(0.0, InstrumentLevelCalibration.TrimDecibels(new TrackDefinition { InstrumentKind = InstrumentKind.FmSynth, InstrumentData = "AAAA" }));
        Assert.True(InstrumentLevelCalibration.TrimDecibels(new TrackDefinition { InstrumentKind = InstrumentKind.FmSynth, PresetIdentifier = "unknown" }) < 0);
    }

    [Fact]
    public void FastMath_IsAccurate()
    {
        for (double x = -30; x <= 30; x += 0.0137)
        {
            double exact = Math.Pow(2.0, x);
            Assert.True(Math.Abs(AF.Mixer.Dsp.AudioMath.FastExp2(x) - exact) <= exact * 5e-8, $"exp2 {x}");
            Assert.True(Math.Abs(AF.Mixer.Dsp.AudioMath.FastTanh(x / 3) - Math.Tanh(x / 3)) < 2e-7, $"tanh {x}");
        }

        Assert.Equal(0.0, AF.Mixer.Dsp.AudioMath.FastExp2(-5_000));
    }

    [Fact]
    public void FmOutput_HasNoDcOffset()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        project.Tracks.Add(new TrackDefinition
        {
            InstrumentKind = InstrumentKind.FmSynth,
            PresetIdentifier = "fm.brass-section",
            Clips = [new MidiClipDefinition { LengthBeats = 8, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 8, NoteNumber = 48, Velocity = 0.9 }] }],
        });
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(48_000, 512);
        engine.Play();
        float[] block = new float[1_024];
        double sum = 0;
        double squares = 0;
        int count = 0;
        for (int index = 0; index < 300; index++)
        {
            engine.RenderInterleaved(block);
            if (index > 50)
            {
                sum += block.Sum(sample => (double)sample);
                squares += block.Sum(sample => (double)sample * sample);
                count += block.Length;
            }
        }

        double rms = Math.Sqrt(squares / count);
        Assert.True(Math.Abs(sum / count) < rms * 0.01, $"dc {sum / count}, rms {rms}");
    }
}
