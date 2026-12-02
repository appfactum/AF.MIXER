using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

public sealed class LatencyProbeTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void Probe_MeasuresTheLoopbackDelay()
    {
        long shortDelay = Measure(500);
        long longDelay = Measure(1500);

        Assert.InRange(longDelay - shortDelay, 990, 1010);
    }

    [Fact]
    public void Probe_FailsWithoutCable()
    {
        Assert.Equal(-1, Measure(-1));
    }

    // Spielt die Ausgabe um delayFrames verzögert auf Eingang 1 zurück (−1 = kein Kabel); liefert −1 bei Misserfolg.
    private static long Measure(int delayFrames)
    {
        using PlaybackEngine engine = new(new ProjectDocument(), workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        engine.LiveInput.Configure(2);
        LatencyProbe probe = engine.StartLatencyMeasurement();
        List<float> history = [];
        float[] block = new float[BlockSize * 2];
        float[] input = new float[BlockSize * 2];
        Random noise = new(3);
        for (int blockIndex = 0; blockIndex < 1000 && !probe.IsFinished; blockIndex++)
        {
            int start = (blockIndex * BlockSize) - delayFrames;
            for (int frame = 0; frame < BlockSize; frame++)
            {
                int source = start + frame;
                float value = delayFrames >= 0 && source >= 0 && source < history.Count ? history[source] : 0f;
                input[frame * 2] = value + (float)((noise.NextDouble() - 0.5) * 0.002);
                input[(frame * 2) + 1] = 0f;
            }

            engine.LiveInput.Write(input, 2);
            engine.RenderInterleaved(block);
            for (int frame = 0; frame < BlockSize; frame++)
            {
                history.Add(block[frame * 2]);
            }
        }

        return probe.State == LatencyProbeState.Succeeded ? probe.RoundTripFrames : -1;
    }
}
