using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

public class MonitorProtectorTests
{
    private const int SampleRate = 48_000;

    [Fact]
    public void NormalLevels_PassUnchanged()
    {
        MonitorProtector protector = Create();
        float[] block = Sine(0.99f, SampleRate);
        float[] original = (float[])block.Clone();
        protector.Process(block);
        Assert.Equal(original, block);
        Assert.Equal(0, protector.LimitCount);
        Assert.Equal(0, protector.DuckCount);
    }

    [Fact]
    public void PeaksAboveFullScale_AreTurnedDown_NotClipped_AndRecover()
    {
        MonitorProtector protector = Create();
        float[] loud = Sine(2f, SampleRate / 2);
        protector.Process(loud);
        Assert.True(loud.Max() <= 1.0001f && loud.Min() >= -1.0001f);
        Assert.Equal(1, protector.LimitCount);
        Assert.Equal(0, protector.DuckCount);

        // Zurückgeregelt, nicht abgeschnitten: Die Welle bleibt rund (kaum Werte direkt an der Grenze).
        int atCeiling = loud.Skip(4_800).Count(sample => Math.Abs(sample) > 0.999f);
        Assert.True(atCeiling < loud.Length / 20, $"{atCeiling} samples at the ceiling");

        // Danach erholt sich die Verstärkung: ein leises Signal kommt wieder unverändert durch.
        protector.Process(Sine(0.1f, SampleRate * 2));
        float[] quiet = Sine(0.5f, 4_800);
        float[] original = (float[])quiet.Clone();
        protector.Process(quiet);
        Assert.Equal(original, quiet);
    }

    [Fact]
    public void ExtremeLevel_IsDucked_UntilTheSignalHasCalmedDownForASecond()
    {
        MonitorProtector protector = Create();
        float[] runaway = Sine(30f, SampleRate / 4);
        protector.Process(runaway);
        Assert.True(protector.IsDucked);
        Assert.Equal(1, protector.DuckCount);
        Assert.True(runaway.Skip(2_000).Max() <= MonitorProtector.DuckedCeiling + 0.001f);

        // Solange es zu laut bleibt, bleibt die Dämpfung – und zählt nicht erneut.
        float[] stillLoud = Sine(2f, SampleRate * 2);
        protector.Process(stillLoud);
        Assert.True(protector.IsDucked);
        Assert.Equal(1, protector.DuckCount);
        Assert.True(stillLoud.Max() <= MonitorProtector.DuckedCeiling + 0.001f);

        // Eine Sekunde Ruhe gibt den Ausgang wieder frei.
        protector.Process(Sine(0.2f, SampleRate + 4_800));
        Assert.False(protector.IsDucked);
        protector.Process(Sine(0.2f, SampleRate));
        float[] normal = Sine(0.8f, 4_800);
        float[] original = (float[])normal.Clone();
        protector.Process(normal);
        Assert.Equal(original, normal);
    }

    [Fact]
    public void InvalidValues_BecomeSilence()
    {
        MonitorProtector protector = Create();
        float[] block = [0.1f, 0.1f, float.NaN, 0.2f, 0.3f, float.PositiveInfinity, 0.1f, 0.1f];
        protector.Process(block);
        Assert.All(block, sample => Assert.True(float.IsFinite(sample)));
        Assert.Equal(0f, block[2]);
        Assert.Equal(0f, block[3]);
        Assert.Equal(0f, block[4]);
        Assert.Equal(0.1f, block[6]);
        Assert.Equal(1, protector.InvalidCount);
        protector.ResetCounts();
        Assert.Equal(0, protector.InvalidCount);
    }

    [Fact]
    public void OnlyTheLiveEngineIsProtected_ExportStaysUntouched()
    {
        ProjectDocument Loud()
        {
            ProjectDocument project = DemoProjectFactory.CreateStageOneDemo();
            project.MasterVolumeDecibels = 12;
            // Ohne den Limiter, den ein leerer Master sonst als Vorgabe bekommt.
            project.MasterEffects.Clear();
            project.MasterEffects.Add(new EffectDefinition { Kind = AF.Mixer.Dsp.Effects.EqualizerEffect.Kind });
            foreach (TrackDefinition track in project.Tracks)
            {
                track.VolumeDecibels = 6;
            }

            return project;
        }

        using PlaybackEngine live = new(Loud(), workerThreadCount: 0) { IsMonitorProtectionEnabled = true };
        using PlaybackEngine offline = PlaybackEngine.CreateOffline(Loud(), workerThreadCount: 0);
        Assert.False(offline.IsMonitorProtectionEnabled);
        live.Prepare(SampleRate, 256);
        offline.Prepare(SampleRate, 256);
        live.Play();
        offline.Play();
        float livePeak = 0f;
        float offlinePeak = 0f;
        float[] liveBlock = new float[512];
        float[] offlineBlock = new float[512];
        for (int index = 0; index < SampleRate * 4 / 256; index++)
        {
            live.RenderInterleaved(liveBlock);
            offline.RenderInterleaved(offlineBlock);
            livePeak = Math.Max(livePeak, liveBlock.Max(Math.Abs));
            offlinePeak = Math.Max(offlinePeak, offlineBlock.Max(Math.Abs));
        }

        Assert.True(offlinePeak > 1.05f, $"test needs a clipping mix, peak {offlinePeak}");
        Assert.True(livePeak <= 1.0001f, $"live peak {livePeak}");
        Assert.True(live.MonitorProtection.LimitCount > 0);
        Assert.Equal(0, offline.MonitorProtection.LimitCount);
    }

    private static MonitorProtector Create()
    {
        MonitorProtector protector = new();
        protector.Prepare(SampleRate);
        return protector;
    }

    private static float[] Sine(float amplitude, int frames)
    {
        float[] interleaved = new float[frames * 2];
        for (int frame = 0; frame < frames; frame++)
        {
            float sample = amplitude * (float)Math.Sin(2.0 * Math.PI * 440.0 * frame / SampleRate);
            interleaved[frame * 2] = sample;
            interleaved[(frame * 2) + 1] = sample;
        }

        return interleaved;
    }
}
