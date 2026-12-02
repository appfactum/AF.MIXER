using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Tests.Effects;

public sealed class MixEffectsTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;
    private const double SamplesPerBeatAt120 = 24_000.0;

    [Fact]
    public void Gate_LowersQuietSignalAndPassesLoudSignal()
    {
        GateEffect gate = (GateEffect)Create("gate", ("threshold", -30), ("range", -40), ("attack", 0.5), ("hold", 0), ("release", 20));
        float[] quiet = Sine(300, 0.005f, 24_000);
        (float[] quietOut, _) = Process(gate, quiet);
        Assert.InRange(Peak(quietOut.AsSpan(12_000)), 0f, 0.005f * 0.012f);
        Assert.True(gate.GainReductionDecibels > 35.0);

        float[] loud = Sine(300, 0.3f, 24_000);
        (float[] loudOut, _) = Process(gate, loud);
        Assert.InRange(Peak(loudOut.AsSpan(12_000)), 0.29f, 0.301f);
        Assert.True(gate.IsOpen);
    }

    [Fact]
    public void Gate_HoldKeepsItOpenThroughShortDips()
    {
        GateEffect gate = (GateEffect)Create("gate", ("threshold", -30), ("range", -60), ("hold", 200), ("release", 10));
        float[] signal = Sine(300, 0.3f, 24_000);
        signal.AsSpan(12_000, 2_400).Clear(); // 50 ms Pause < 200 ms Halten
        (float[] output, _) = Process(gate, signal);
        Assert.InRange(Peak(output.AsSpan(14_400 + 200, 2_000)), 0.29f, 0.301f);
    }

    [Fact]
    public void DeEsser_ReducesSibilanceButNotTheVoiceBody()
    {
        AudioEffect sibilant = Create("deesser", ("frequency", 5_000), ("threshold", -30), ("range", 12));
        (float[] highOut, _) = Process(sibilant, Sine(8_000, 0.3f, 24_000));
        double highChange = Decibels(Peak(highOut.AsSpan(12_000)) / 0.3);
        Assert.InRange(highChange, -13.0, -6.0);
        Assert.True(((IGainReductionSource)sibilant).GainReductionDecibels > 5.0);

        AudioEffect body = Create("deesser", ("frequency", 5_000), ("threshold", -30), ("range", 12));
        (float[] lowOut, _) = Process(body, Sine(300, 0.3f, 24_000));
        Assert.InRange(Decibels(Peak(lowOut.AsSpan(12_000)) / 0.3), -0.3, 0.3);
    }

    [Fact]
    public void DeEsser_ListenPlaysOnlyTheSibilanceBand()
    {
        AudioEffect effect = Create("deesser", ("frequency", 6_000), ("listen", 1));
        (float[] output, _) = Process(effect, Sine(200, 0.3f, 24_000));
        Assert.True(Peak(output.AsSpan(12_000)) < 0.003f);
    }

    [Theory]
    [InlineData(80.0)]
    [InlineData(1_000.0)]
    [InlineData(9_000.0)]
    public void Multiband_NeutralSettingsKeepEveryBandsLevel(double frequency)
    {
        AudioEffect effect = Create("multiband", ("lowThreshold", 0), ("midThreshold", 0), ("highThreshold", 0), ("ratio", 1));
        (float[] output, _) = Process(effect, Sine(frequency, 0.25f, 48_000));
        Assert.InRange(Decibels(Peak(output.AsSpan(24_000)) / 0.25), -0.25, 0.25);
    }

    [Fact]
    public void Multiband_CompressesOnlyTheBandOverItsThreshold()
    {
        AudioEffect lows = Create("multiband", ("lowThreshold", -30), ("midThreshold", 0), ("highThreshold", 0), ("ratio", 4), ("attack", 1));
        (float[] lowOut, _) = Process(lows, Sine(70, 0.5f, 48_000));
        Assert.True(Decibels(Peak(lowOut.AsSpan(24_000)) / 0.5) < -12.0);
        Assert.True(((IGainReductionSource)lows).GainReductionDecibels > 12.0);

        AudioEffect highs = Create("multiband", ("lowThreshold", -30), ("midThreshold", 0), ("highThreshold", 0), ("ratio", 4), ("attack", 1));
        (float[] highOut, _) = Process(highs, Sine(6_000, 0.5f, 48_000));
        Assert.InRange(Decibels(Peak(highOut.AsSpan(24_000)) / 0.5), -0.5, 0.3);
    }

    [Fact]
    public void Phaser_ChangesTheSoundAndIsTransparentAtZeroMix()
    {
        float[] input = Noise(48_000, 0.2f, seed: 3);
        (float[] wet, _) = Process(Create("phaser", ("mix", 100), ("feedback", 50)), input);
        Assert.All(wet, sample => Assert.True(float.IsFinite(sample)));
        Assert.True(MaximumDifference(wet, input) > 0.05f);

        (float[] dry, _) = Process(Create("phaser", ("mix", 0)), input);
        Assert.True(MaximumDifference(dry, input) < 1e-6f);
    }

    [Fact]
    public void ComplexFft_InverseRestoresTheSignal()
    {
        ComplexFft fft = new(64);
        float[] real = [.. Enumerable.Range(0, 64).Select(index => (float)Math.Sin(index * 0.37) + (index % 5 * 0.1f))];
        float[] imaginary = new float[64];
        float[] original = (float[])real.Clone();
        fft.Transform(real, imaginary, inverse: false);
        Assert.InRange(real[0], original.Sum() - 1e-3f, original.Sum() + 1e-3f);
        fft.Transform(real, imaginary, inverse: true);
        for (int index = 0; index < 64; index++)
        {
            Assert.InRange(real[index] / 64f, original[index] - 1e-4f, original[index] + 1e-4f);
            Assert.InRange(imaginary[index] / 64f, -1e-4f, 1e-4f);
        }
    }

    [Fact]
    public void ConvolutionReverb_ImpulseProducesADecayingStereoTailAfterThePreDelay()
    {
        ConvolutionReverbEffect reverb = (ConvolutionReverbEffect)Create("convolution", ("type", 1), ("decay", 1.0), ("preDelay", 30), ("mix", 100));
        float[] impulse = new float[96_000];
        impulse[0] = 1f;
        (float[] left, float[] right) = Process(reverb, impulse);

        int expectedStart = (int)(0.030 * SampleRate);
        Assert.True(Peak(left.AsSpan(0, expectedStart - 40)) < 1e-6f, "nothing before the pre-delay");
        double early = Energy(left.AsSpan(expectedStart, 9_600));
        double late = Energy(left.AsSpan(expectedStart + 38_400, 9_600)); // ~0,8 s später
        Assert.True(early > 0.0);
        Assert.InRange(10.0 * Math.Log10(late / early), -60.0, -25.0);
        Assert.True(MaximumDifference(left, right) > 1e-3f, "left and right are decorrelated");
        Assert.True(Peak(left.AsSpan(expectedStart + 52_000)) < 2e-3f, "tail has decayed after the reverb time");
    }

    [Fact]
    public void ConvolutionReverb_IsDeterministicAndRebuildsInTheBackground()
    {
        float[] input = Noise(24_000, 0.3f, seed: 11);
        (float[] first, _) = Process(Create("convolution", ("decay", 1.5), ("mix", 50)), input);
        (float[] second, _) = Process(Create("convolution", ("decay", 1.5), ("mix", 50)), input);
        Assert.True(MaximumDifference(first, second) < 1e-7f);

        ConvolutionReverbEffect reverb = (ConvolutionReverbEffect)Create("convolution", ("decay", 0.5));
        int shortLength = reverb.ImpulseLength;
        reverb.SetParameter("decay", 3.0);
        Process(reverb, new float[BlockSize]); // übernimmt die Werte → Rechnung im Hintergrund
        Assert.True(reverb.WaitForKernel(TimeSpan.FromSeconds(10)));
        Process(reverb, new float[ConvolutionReverbEffect.BlockSize * 2]); // tauscht beim nächsten Block
        Assert.False(reverb.IsKernelPending);
        Assert.True(reverb.ImpulseLength > shortLength * 5);
    }

    [Fact]
    public void ImpulseResponses_DifferPerSpaceAndScaleWithDecay()
    {
        (float[] room, _) = ImpulseResponseGenerator.Generate(0, 1.0, 0.5, SampleRate);
        (float[] hall, _) = ImpulseResponseGenerator.Generate(1, 1.0, 0.5, SampleRate);
        (float[] longHall, _) = ImpulseResponseGenerator.Generate(1, 2.0, 0.5, SampleRate);
        Assert.True(MaximumDifference(room, hall) > 1e-3f);
        Assert.True(longHall.Length > hall.Length * 1.9);
    }

    [Theory]
    [InlineData(110.0, "A2", 0.0)]
    [InlineData(82.41, "E2", 0.0)]
    [InlineData(452.89, "A4", 50.0 * 0.99)]
    [InlineData(261.63, "C4", 0.0)]
    public void PitchDetector_FindsTheNoteOfASawtooth(double frequency, string expectedName, double expectedCents)
    {
        float[] samples = Sawtooth(frequency, 0.4f, 4_096, 24_000.0);
        PitchReading? reading = PitchDetector.Detect(samples, 24_000.0);
        Assert.True(reading.HasValue);
        PitchReading pitch = reading!.Value;
        Assert.InRange(pitch.FrequencyHz, frequency * 0.995, frequency * 1.005);
        if (Math.Abs(expectedCents) < 49.0)
        {
            Assert.Equal(expectedName, pitch.NoteName);
            Assert.InRange(pitch.Cents, expectedCents - 3.0, expectedCents + 3.0);
        }
    }

    [Fact]
    public void Tuner_ReadsPitchPassesAudioAndCanMute()
    {
        TunerEffect tuner = (TunerEffect)Create("tuner");
        Assert.Null(tuner.Analyze());

        double sharpA = 440.0 * Math.Pow(2.0, 12.0 / 1_200.0);
        float[] input = Sine(sharpA, 0.3f, 12_000);
        (float[] output, _) = Process(tuner, input);
        Assert.True(MaximumDifference(output, input) < 1e-7f);
        PitchReading? reading = tuner.Analyze();
        Assert.True(reading.HasValue);
        Assert.Equal("A4", reading!.Value.NoteName);
        Assert.InRange(reading.Value.Cents, 9.0, 15.0);

        TunerEffect silentTuner = (TunerEffect)Create("tuner", ("mute", 1), ("reference", 442));
        (float[] muted, _) = Process(silentTuner, input);
        Assert.Equal(0f, Peak(muted));
        Assert.Equal("A4", silentTuner.Analyze()!.Value.NoteName);
        Assert.InRange(silentTuner.Analyze()!.Value.Cents, 3.0, 8.0);
    }

    [Fact]
    public void BuildUp_IsNeutralAtZeroAndThinsOutTheLowsAtFullAmount()
    {
        float[] bass = Sine(60, 0.4f, 48_000);
        (float[] neutral, _) = Process(Create("buildup"), bass);
        Assert.True(MaximumDifference(neutral, bass) < 1e-7f);

        (float[] full, _) = Process(Create("buildup", ("amount", 100), ("noise", 0), ("wash", 0)), bass);
        Assert.True(Decibels(Peak(full.AsSpan(24_000)) / 0.4) < -20.0);
    }

    [Fact]
    public void BuildUp_AddsADeterministicNoiseRiserAndEchoes()
    {
        (float[] first, _) = Process(Create("buildup", ("amount", 100), ("noise", 100), ("wash", 0)), new float[24_000]);
        (float[] second, _) = Process(Create("buildup", ("amount", 100), ("noise", 100), ("wash", 0)), new float[24_000]);
        Assert.True(Peak(first.AsSpan(12_000)) > 0.02f);
        Assert.True(MaximumDifference(first, second) < 1e-7f);

        float[] click = new float[48_000];
        click[100] = 1f;
        (float[] echoed, float[] echoedRight) = Process(Create("buildup", ("amount", 100), ("noise", 0), ("wash", 100), ("filter", 200)), click);
        int echoAt = 100 + (int)(SamplesPerBeatAt120 * 0.75);
        Assert.True(Peak(echoed.AsSpan(echoAt - 50, 400)) > 0.02f, "first echo on the left");
        Assert.True(Peak(echoedRight.AsSpan(echoAt + (int)(SamplesPerBeatAt120 * 0.75) - 50, 400)) > 0.005f, "ping-pong to the right");
    }

    [Fact]
    public void Catalog_ContainsTheNewEffects()
    {
        string[] identifiers = [.. EffectCatalog.Kinds.Select(kind => kind.Identifier)];
        foreach (string identifier in new[] { "gate", "deesser", "multiband", "phaser", "convolution", "tuner", "buildup", "tremolo" })
        {
            Assert.Contains(identifier, identifiers);
        }

        Assert.True(EffectCatalog.Create("compressor", null) is IGainReductionSource);
        Assert.True(EffectCatalog.Create("limiter", null) is IGainReductionSource);
        Assert.True(EffectCatalog.Create("gate", null) is IGainReductionSource);
    }

    private static AudioEffect Create(string kindIdentifier, params (string Identifier, double Value)[] parameterValues)
    {
        AudioEffect effect = EffectCatalog.Create(kindIdentifier, parameterValues.ToDictionary(parameter => parameter.Identifier, parameter => parameter.Value))!;
        effect.Prepare(SampleRate, BlockSize);
        return effect;
    }

    private static (float[] Left, float[] Right) Process(AudioEffect effect, float[] monoInput)
    {
        float[] left = (float[])monoInput.Clone();
        float[] right = (float[])monoInput.Clone();
        for (int frame = 0; frame < left.Length; frame += BlockSize)
        {
            int count = Math.Min(BlockSize, left.Length - frame);
            effect.Process(left.AsSpan(frame, count), right.AsSpan(frame, count), new(SampleRate, SamplesPerBeatAt120, frame, true));
        }

        return (left, right);
    }

    private static float[] Sine(double frequency, float amplitude, int count)
        => [.. Enumerable.Range(0, count).Select(index => amplitude * (float)Math.Sin(2.0 * Math.PI * frequency * index / SampleRate))];

    private static float[] Sawtooth(double frequency, float amplitude, int count, double sampleRate)
        => [.. Enumerable.Range(0, count).Select(index => amplitude * (float)((2.0 * ((frequency * index / sampleRate) % 1.0)) - 1.0))];

    private static float[] Noise(int count, float amplitude, int seed)
    {
        Random random = new(seed);
        return [.. Enumerable.Range(0, count).Select(_ => amplitude * (float)((random.NextDouble() * 2.0) - 1.0))];
    }

    private static float Peak(ReadOnlySpan<float> samples)
    {
        float peak = 0f;
        foreach (float sample in samples)
        {
            peak = Math.Max(peak, Math.Abs(sample));
        }

        return peak;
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

    private static float MaximumDifference(float[] first, float[] second)
    {
        float maximum = 0f;
        for (int index = 0; index < Math.Min(first.Length, second.Length); index++)
        {
            maximum = Math.Max(maximum, Math.Abs(first[index] - second[index]));
        }

        return maximum;
    }

    private static double Decibels(double ratio) => 20.0 * Math.Log10(Math.Max(1e-12, ratio));
}
