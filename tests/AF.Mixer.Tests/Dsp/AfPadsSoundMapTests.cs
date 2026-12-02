using AF.Mixer.Dsp.Instruments.Pads;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Klangkarte von AF Pads (Etappe D5): Merkmale, Arten, Lage nach Ähnlichkeit, nächster Nachbar.</summary>
public sealed class AfPadsSoundMapTests
{
    private const int SampleRate = 48_000;

    [Fact]
    public void Analyze_SeparatesLowShortNoisyAndLongSounds()
    {
        PadsSoundFeatures kick = PadsSoundMap.Analyze(Sample(Tone(55.0, 0.25)));
        PadsSoundFeatures hat = PadsSoundMap.Analyze(Sample(Noise(0.06, highPass: true)));
        PadsSoundFeatures pad = PadsSoundMap.Analyze(Sample(Tone(440.0, 3.0)));

        Assert.True(kick.LowEnergy > 0.8, $"kick low {kick.LowEnergy:0.00}");
        Assert.True(hat.Brightness > kick.Brightness + 4.0, $"hat {hat.Brightness:0.0} kick {kick.Brightness:0.0}");
        Assert.True(hat.Noisiness > 0.45, $"hat noise {hat.Noisiness:0.00}");
        Assert.True(kick.Noisiness < 0.3, $"kick noise {kick.Noisiness:0.00}");
        Assert.True(pad.Length > kick.Length + 2.0, $"pad {pad.Length:0.0} kick {kick.Length:0.0}");

        Assert.Equal(PadsSoundCategory.Kick, PadsSoundMap.Classify("Mystery 1", kick));
        Assert.Equal(PadsSoundCategory.HiHat, PadsSoundMap.Classify("Mystery 2", hat));
        Assert.Equal(PadsSoundCategory.Snare, PadsSoundMap.Classify("Big Snare 3", hat)); // der Name gewinnt
    }

    [Fact]
    public void FactoryMap_CoversAllKinds_AndSimilarSoundsLieClose()
    {
        IReadOnlyList<PadsMapEntry> map = PadsSoundMap.Build(PadsSoundMap.FactorySounds());
        Assert.True(map.Count >= 60, $"{map.Count} sounds");
        Assert.Equal(map.Count, map.Select(entry => entry.Key).Distinct().Count());
        Assert.All(map, entry =>
        {
            Assert.InRange(entry.X, 0.05, 0.95);
            Assert.InRange(entry.Y, 0.05, 0.95);
        });
        foreach (PadsSoundCategory category in (PadsSoundCategory[])[PadsSoundCategory.Kick, PadsSoundCategory.Snare, PadsSoundCategory.Clap, PadsSoundCategory.HiHat, PadsSoundCategory.Cymbal, PadsSoundCategory.Tom])
        {
            Assert.Contains(map, entry => entry.Category == category);
        }

        // Kicks liegen untereinander näher als bei den Hi-Hats.
        PadsMapEntry[] kicks = [.. map.Where(entry => entry.Category == PadsSoundCategory.Kick)];
        PadsMapEntry[] hats = [.. map.Where(entry => entry.Category == PadsSoundCategory.HiHat)];
        double within = kicks.Average(first => kicks.Where(second => second != first).Average(second => Distance(first, second)));
        double across = kicks.Average(kick => hats.Average(hat => Distance(kick, hat)));
        Assert.True(across > within * 1.5, $"within {within:0.000} across {across:0.000}");

        // Nächster Nachbar einer Kick ist wieder eine Kick (nicht sie selbst).
        PadsMapEntry first = kicks[0];
        PadsMapEntry? nearest = PadsSoundMap.Nearest(map, first.Features, first.Key);
        Assert.NotNull(nearest);
        Assert.NotEqual(first.Key, nearest!.Key);
        Assert.Equal(PadsSoundCategory.Kick, nearest.Category);
        Assert.Null(PadsSoundMap.Nearest([], first.Features));
    }

    [Fact]
    public void FolderSounds_ReadWaveFiles_AndSkipUnreadableOnes()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-pads-map-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "Sub"));
        try
        {
            AfPadsCoreTests.WriteWave(Path.Combine(folder, "Kick 01.wav"), Tone(50.0, 0.3), stereo: false);
            AfPadsCoreTests.WriteWave(Path.Combine(folder, "Sub", "Open Hat.wav"), Noise(0.5, highPass: true), stereo: true);
            File.WriteAllText(Path.Combine(folder, "Broken.wav"), "no wave");
            File.WriteAllText(Path.Combine(folder, "readme.txt"), "text");

            IReadOnlyList<PadsMapSource> sources = [.. PadsSoundMap.FolderSounds(folder)];
            Assert.Equal(3, sources.Count);
            IReadOnlyList<PadsMapEntry> map = PadsSoundMap.Build(sources);
            Assert.Equal(2, map.Count);
            Assert.Equal(PadsSoundCategory.Kick, map.Single(entry => entry.Name == "Kick 01").Category);
            Assert.Equal(PadsSoundCategory.HiHat, map.Single(entry => entry.Name == "Open Hat").Category);
            Assert.Empty(PadsSoundMap.FolderSounds(Path.Combine(folder, "missing")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static double Distance(PadsMapEntry first, PadsMapEntry second)
        => Math.Sqrt(((first.X - second.X) * (first.X - second.X)) + ((first.Y - second.Y) * (first.Y - second.Y)));

    private static PadSample Sample(float[] mono) => new("test", mono, null, SampleRate);

    private static float[] Tone(double frequency, double seconds)
    {
        float[] samples = new float[(int)(seconds * SampleRate)];
        for (int index = 0; index < samples.Length; index++)
        {
            double time = index / (double)SampleRate;
            samples[index] = (float)(0.8 * Math.Sin(2.0 * Math.PI * frequency * time) * Math.Exp(-time * 3.0 / seconds));
        }

        return samples;
    }

    private static float[] Noise(double seconds, bool highPass)
    {
        Random random = new(7);
        float[] samples = new float[(int)(seconds * SampleRate)];
        float previous = 0f;
        for (int index = 0; index < samples.Length; index++)
        {
            float white = (float)((random.NextDouble() * 2.0) - 1.0);
            float value = highPass ? white - previous : white;
            previous = white;
            double time = index / (double)SampleRate;
            samples[index] = (float)(0.5 * value * Math.Exp(-time * 4.0 / seconds));
        }

        return samples;
    }
}
