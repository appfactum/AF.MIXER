using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using Xunit;

namespace AF.Mixer.Tests.Engine;

/// <summary>Reparaturen und Spektrum für den Audio-Editor.</summary>
public sealed class AudioRepairTests
{
    private const int SampleRate = 48_000;

    private static float[] Sine(double hertz, double amplitude, int count)
        => [.. Enumerable.Range(0, count).Select(index => (float)(amplitude * Math.Sin(2.0 * Math.PI * hertz * index / SampleRate)))];

    private static AudioSource Stereo(float[] data) => new(data, (float[])data.Clone(), SampleRate);

    private static double Rms(float[] data, int from, int to)
    {
        double sum = 0.0;
        for (int index = from; index < to; index++)
        {
            sum += data[index] * data[index];
        }

        return Math.Sqrt(sum / (to - from));
    }

    // Anteil einer Frequenz (Goertzel-artig über Korrelation).
    private static double Level(float[] data, double hertz, int from, int to)
    {
        double real = 0.0;
        double imaginary = 0.0;
        for (int index = from; index < to; index++)
        {
            real += data[index] * Math.Cos(2.0 * Math.PI * hertz * index / SampleRate);
            imaginary += data[index] * Math.Sin(2.0 * Math.PI * hertz * index / SampleRate);
        }

        return 2.0 * Math.Sqrt((real * real) + (imaginary * imaginary)) / (to - from);
    }

    [Fact]
    public void Attenuate_LowersOnlyTheChosenBand_AndOnlyInTheChosenTime()
    {
        float[] low = Sine(300.0, 0.3, 2 * SampleRate);
        float[] high = Sine(3000.0, 0.3, 2 * SampleRate);
        float[] mix = [.. low.Zip(high, (first, second) => first + second)];
        AudioSource source = Stereo(mix);
        AudioRepair repair = new() { Kind = AudioRepairKind.Attenuate, StartSeconds = 0.5, EndSeconds = 1.5, LowHertz = 2000.0, HighHertz = 5000.0, Amount = -24.0 };
        AudioSource repaired = AudioRepairProcessor.Apply(source, [repair]);
        Assert.Equal(source.FrameCount, repaired.FrameCount);

        // Mitte des Bereichs: 3 kHz um rund 24 dB leiser, 300 Hz unverändert.
        int from = (int)(0.8 * SampleRate);
        int to = (int)(1.2 * SampleRate);
        Assert.InRange(Level(repaired.Left, 3000.0, from, to), 0.3 * 0.045, 0.3 * 0.09);
        Assert.InRange(Level(repaired.Left, 300.0, from, to), 0.29, 0.31);
        // Außerhalb des Bereichs: unverändert.
        Assert.InRange(Level(repaired.Left, 3000.0, 0, (int)(0.3 * SampleRate)), 0.29, 0.31);
        Assert.InRange(Level(repaired.Left, 3000.0, (int)(1.7 * SampleRate), 2 * SampleRate), 0.29, 0.31);
        // Die Quelle bleibt, wie sie war; ohne Reparaturen kommt sie selbst zurück.
        Assert.Equal(mix[40_000], source.Left[40_000]);
        Assert.Same(source, AudioRepairProcessor.Apply(source, []));
    }

    [Fact]
    public void Declick_RemovesSpikes_AndLeavesTheToneAlone()
    {
        float[] clean = Sine(220.0, 0.4, SampleRate);
        float[] clicked = (float[])clean.Clone();
        int[] positions = [5_000, 12_345, 23_456, 40_001];
        foreach (int position in positions)
        {
            clicked[position] += 0.9f;
            clicked[position + 1] -= 0.6f;
        }

        AudioSource repaired = AudioRepairProcessor.Apply(Stereo(clicked), [new AudioRepair { Kind = AudioRepairKind.Declick, StartSeconds = 0.0, EndSeconds = 1.0, Amount = 0.5 }]);
        double worst = 0.0;
        for (int index = 0; index < clean.Length; index++)
        {
            worst = Math.Max(worst, Math.Abs(repaired.Left[index] - clean[index]));
        }

        Assert.True(worst < 0.02, $"largest remaining error {worst:0.000}");

        // Ohne Knackser ändert sich nichts.
        AudioSource untouched = AudioRepairProcessor.Apply(Stereo(clean), [new AudioRepair { Kind = AudioRepairKind.Declick, StartSeconds = 0.0, EndSeconds = 1.0, Amount = 0.5 }]);
        Assert.Equal(clean, untouched.Left);
    }

    [Fact]
    public void Declip_RestoresTheCutOffPeaks()
    {
        float[] full = Sine(200.0, 1.3, SampleRate);
        float[] clipped = [.. full.Select(sample => Math.Clamp(sample, -1f, 1f))];
        AudioSource repaired = AudioRepairProcessor.Apply(Stereo(clipped), [new AudioRepair { Kind = AudioRepairKind.Declip, StartSeconds = 0.0, EndSeconds = 1.0, Amount = 1.0 }]);
        double errorBefore = 0.0;
        double errorAfter = 0.0;
        for (int index = 100; index < full.Length - 100; index++)
        {
            errorBefore += Math.Pow(clipped[index] - full[index], 2.0);
            errorAfter += Math.Pow(repaired.Left[index] - full[index], 2.0);
        }

        Assert.True(errorAfter < errorBefore * 0.15, $"error {errorAfter:0.0} vs {errorBefore:0.0}");
        Assert.True(repaired.Left.Max() > 1.15f);

        // Nicht übersteuertes Material bleibt unverändert.
        float[] quiet = Sine(200.0, 0.5, SampleRate);
        Assert.Equal(quiet, AudioRepairProcessor.Apply(Stereo(quiet), [new AudioRepair { Kind = AudioRepairKind.Declip, StartSeconds = 0.0, EndSeconds = 1.0 }]).Left);
    }

    [Fact]
    public void Denoise_LowersTheNoiseBetweenNotes_AndKeepsTheNotes()
    {
        // Rauschen durchgehend; ein Ton nur in der zweiten Sekunde von dreien.
        Random random = new(11);
        float[] data = [.. Enumerable.Range(0, 3 * SampleRate).Select(_ => (float)((random.NextDouble() - 0.5) * 0.02))];
        float[] tone = Sine(440.0, 0.4, SampleRate);
        for (int index = 0; index < SampleRate; index++)
        {
            data[SampleRate + index] += tone[index];
        }

        AudioSource repaired = AudioRepairProcessor.Apply(Stereo(data), [new AudioRepair { Kind = AudioRepairKind.Denoise, StartSeconds = 0.0, EndSeconds = 3.0, Amount = 0.7 }]);
        double noiseBefore = Rms(data, 4_000, 40_000);
        double noiseAfter = Rms(repaired.Left, 4_000, 40_000);
        Assert.True(noiseAfter < noiseBefore * 0.3, $"noise {noiseAfter:0.00000} vs {noiseBefore:0.00000}");
        Assert.InRange(Level(repaired.Left, 440.0, SampleRate + 8_000, (2 * SampleRate) - 8_000), 0.37, 0.41);
    }

    [Fact]
    public void Spectrogram_ShowsAToneInItsRow_AndSilenceAsZero()
    {
        float[] data = new float[2 * SampleRate];
        float[] tone = Sine(1000.0, 0.5, SampleRate);
        Array.Copy(tone, 0, data, SampleRate, SampleRate);
        Spectrogram spectrogram = Spectrogram.Compute(Stereo(data));
        Assert.InRange(spectrogram.Columns, 170, 190);
        Assert.Equal(512.0 / SampleRate, spectrogram.SecondsPerColumn, 9);

        int toneColumn = (int)(1.5 / spectrogram.SecondsPerColumn);
        int toneRow = (int)spectrogram.RowOfHertz(1000.0);
        // −6 dB ≈ 238 von 255.
        Assert.InRange((int)spectrogram.ValueAt(toneColumn, toneRow), 225, 245);
        Assert.True(spectrogram.ValueAt(toneColumn, toneRow + 30) < 80);
        Assert.Equal(0, (int)spectrogram.ValueAt((int)(0.4 / spectrogram.SecondsPerColumn), toneRow));
        Assert.Equal(0, (int)spectrogram.ValueAt(-1, 0));
        Assert.InRange(spectrogram.HertzOfRow(spectrogram.RowOfHertz(2500.0)), 2499.0, 2501.0);
        Assert.Equal(0, Spectrogram.Compute(Stereo(new float[100])).Columns);
    }
}
