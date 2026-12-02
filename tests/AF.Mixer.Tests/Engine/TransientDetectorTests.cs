using AF.Mixer.Engine.Audio;
using Xunit;

namespace AF.Mixer.Tests.Engine;

/// <summary>Anschlagerkennung für den Audio-Editor.</summary>
public sealed class TransientDetectorTests
{
    private static AudioSource Bursts(double[] times, double[] loudness, int sampleRate = 48_000, double seconds = 2.0, double noise = 0.0)
    {
        int frames = (int)(seconds * sampleRate);
        float[] samples = new float[frames];
        Random random = new(7);
        for (int index = 0; index < frames; index++)
        {
            samples[index] = (float)((random.NextDouble() - 0.5) * 2.0 * noise);
        }

        for (int burst = 0; burst < times.Length; burst++)
        {
            int start = (int)(times[burst] * sampleRate);
            for (int index = start; index < Math.Min(frames, start + (sampleRate / 8)); index++)
            {
                double age = (index - start) / (double)sampleRate;
                samples[index] += (float)(loudness[burst] * Math.Exp(-age * 28.0) * Math.Sin(2.0 * Math.PI * 220.0 * (burst + 1) * age));
            }
        }

        return new AudioSource(samples, (float[])samples.Clone(), sampleRate);
    }

    [Fact]
    public void EveryClearOnsetIsFound_CloseToWhereItStarts()
    {
        double[] times = [0.10, 0.45, 0.80, 1.25, 1.60];
        IReadOnlyList<double> found = TransientDetector.Detect(Bursts(times, [0.8, 0.6, 0.9, 0.5, 0.7]));
        Assert.Equal(times.Length, found.Count);
        for (int index = 0; index < times.Length; index++)
        {
            Assert.InRange(found[index], times[index] - 0.012, times[index] + 0.012);
        }
    }

    [Fact]
    public void Sensitivity_DecidesAboutQuietOnsets()
    {
        double[] times = [0.20, 0.70, 1.20];
        AudioSource source = Bursts(times, [0.9, 0.02, 0.9], noise: 0.004);
        Assert.Equal(2, TransientDetector.Detect(source, 0.1).Count);
        IReadOnlyList<double> sensitive = TransientDetector.Detect(source, 1.0);
        Assert.Contains(sensitive, time => Math.Abs(time - 0.70) < 0.015);
    }

    [Fact]
    public void SilenceAndSteadyTones_HaveNoOnsets_AndOnsetsKeepTheirDistance()
    {
        Assert.Empty(TransientDetector.Detect(new AudioSource(new float[48_000], new float[48_000], 48_000)));
        Assert.Empty(TransientDetector.Detect(new AudioSource(new float[100], new float[100], 48_000)));

        float[] tone = new float[96_000];
        for (int index = 0; index < tone.Length; index++)
        {
            // Dauerton, weich eingeblendet: kein Anschlag mittendrin.
            tone[index] = (float)(0.5 * Math.Min(1.0, index / 24_000.0) * Math.Sin(2.0 * Math.PI * 330.0 * index / 48_000.0));
        }

        Assert.DoesNotContain(TransientDetector.Detect(new AudioSource(tone, (float[])tone.Clone(), 48_000)), time => time > 0.6);

        // Zwei Schläge im Abstand von 20 ms zählen als einer.
        IReadOnlyList<double> close = TransientDetector.Detect(Bursts([0.50, 0.52], [0.8, 0.8]));
        Assert.Single(close);
    }
}
