using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Tests.Effects;

/// <summary>Gitarren-Effekte: Overdrive, Distortion, Verstärker und Wah.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class GuitarEffectsTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;
    private const double SamplesPerBeat = 24_000.0;

    [Fact]
    public void Overdrive_MoreDriveMeansMoreHarmonics()
    {
        float[] gentle = run(create("overdrive", ("drive", 0)), sine(440.0, 0.3f, 24_000));
        float[] driven = run(create("overdrive", ("drive", 30)), sine(440.0, 0.3f, 24_000));

        Assert.True(harmonicRatio(driven, 440.0, 3) > harmonicRatio(gentle, 440.0, 3) * 4.0);
        Assert.True(peak(driven.AsSpan(12_000)) < 1.2f, peak(driven).ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Overdrive_WithoutDrive_IsAClearBooster()
    {
        float[] output = run(create("overdrive", ("drive", 0), ("character", 2), ("level", 0)), sine(1_000.0, 0.2f, 24_000));

        double gainDecibels = 20.0 * Math.Log10(peak(output.AsSpan(12_000)) / 0.2);
        Assert.InRange(gainDecibels, -4.0, 2.0);
        Assert.True(harmonicRatio(output, 1_000.0, 3) < 0.02, harmonicRatio(output, 1_000.0, 3).ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Distortion_TurnsASineAlmostIntoASquare()
    {
        float[] output = run(create("distortion", ("gain", 48), ("lows", 100), ("level", 0)), sine(220.0, 0.3f, 48_000));
        ReadOnlySpan<float> settled = output.AsSpan(24_000);

        double crestFactor = peak(settled) / rms(settled);
        Assert.True(crestFactor < 1.3, crestFactor.ToString(CultureInfo.InvariantCulture));
        Assert.True(peak(settled) < 1.0f);
    }

    [Fact]
    public void Distortion_GermaniumIsLopsided_SiliconIsNot()
    {
        float[] silicon = run(create("distortion", ("gain", 20), ("diode", 0), ("lows", 100)), sine(220.0, 0.3f, 24_000));
        float[] germanium = run(create("distortion", ("gain", 20), ("diode", 1), ("lows", 100)), sine(220.0, 0.3f, 24_000));

        // Unsymmetrische Begrenzung erzeugt geradzahlige Obertöne.
        Assert.True(harmonicRatio(germanium, 220.0, 2) > harmonicRatio(silicon, 220.0, 2) * 5.0);
    }

    [Fact]
    public void Amp_TheCabinetTakesOffTheFizz()
    {
        double withoutCabinet = brightness(("model", 0), ("gain", 0), ("cabinet", 3), ("room", 0), ("presence", 0));
        double withCabinet = brightness(("model", 0), ("gain", 0), ("cabinet", 2), ("room", 0), ("presence", 0));

        Assert.True(withoutCabinet - withCabinet > 12.0, $"{withoutCabinet:0.0} dB → {withCabinet:0.0} dB");
    }

    [Fact]
    public void Amp_TheMicrophoneAtTheEdgeSoundsSofter()
    {
        double centre = brightness(("model", 0), ("gain", 0), ("cabinet", 1), ("mic", 0), ("room", 0));
        double edge = brightness(("model", 0), ("gain", 0), ("cabinet", 1), ("mic", 100), ("room", 0));

        Assert.True(centre - edge > 3.0, $"centre {centre:0.0} dB, edge {edge:0.0} dB");
    }

    [Fact]
    public void Amp_LevelsItsGain_SoTurningItUpDoesNotJumpInVolume()
    {
        float[] little = run(create("amp", ("model", 1), ("gain", 0), ("room", 0)), sine(220.0, 0.3f, 24_000));
        float[] lots = run(create("amp", ("model", 1), ("gain", 100), ("room", 0)), sine(220.0, 0.3f, 24_000));

        double differenceDecibels = 20.0 * Math.Log10(rms(lots.AsSpan(12_000)) / rms(little.AsSpan(12_000)));
        Assert.InRange(differenceDecibels, -9.0, 9.0);
        Assert.True(harmonicRatio(lots, 220.0, 3) > harmonicRatio(little, 220.0, 3));
    }

    [Fact]
    public void Amp_EveryModelAndCabinet_StaysFiniteAndAudible()
    {
        for (int model = 0; model < 4; model++)
        {
            for (int cabinet = 0; cabinet < 4; cabinet++)
            {
                float[] output = run(create("amp", ("model", model), ("cabinet", cabinet), ("gain", 80), ("room", 50)), sine(110.0, 0.4f, 12_000));
                Assert.All(output, sample => Assert.True(float.IsFinite(sample)));
                Assert.InRange(peak(output.AsSpan(6_000)), 0.02f, 1.5f);
            }
        }
    }

    [Fact]
    public void Wah_ThePedalMovesThePeak()
    {
        double heelLow = level(create("wah", ("pedal", 0)), 400.0);
        double heelHigh = level(create("wah", ("pedal", 0)), 2_000.0);
        double toeLow = level(create("wah", ("pedal", 100)), 400.0);
        double toeHigh = level(create("wah", ("pedal", 100)), 2_000.0);

        Assert.True(heelLow - heelHigh > 10.0, $"heel: {heelLow:0.0} / {heelHigh:0.0} dB");
        Assert.True(toeHigh - toeLow > 10.0, $"toe: {toeLow:0.0} / {toeHigh:0.0} dB");
    }

    [Fact]
    public void Wah_TheEnvelopeOpensTheFilterWhenPlayedHard()
    {
        WahEffect quiet = (WahEffect)create("wah", ("mode", 1), ("pedal", 0), ("movement", 100));
        run(quiet, sine(300.0, 0.002f, 12_000));
        WahEffect loud = (WahEffect)create("wah", ("mode", 1), ("pedal", 0), ("movement", 100));
        run(loud, sine(300.0, 0.5f, 12_000));

        Assert.True(quiet.CurrentFrequencyHertz < 500.0, quiet.CurrentFrequencyHertz.ToString(CultureInfo.InvariantCulture));
        Assert.True(loud.CurrentFrequencyHertz > 1_500.0, loud.CurrentFrequencyHertz.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Wah_InTempo_SweepsUpAndDownWithinOneCycle()
    {
        // 1/4 im Takt: einmal hinauf und zurück je Schlag.
        WahEffect wah = (WahEffect)create("wah", ("mode", 2), ("pedal", 0), ("movement", 100), ("rate", NoteDivisions.IndexOf(1.0)));
        float[] left = sine(300.0, 0.2f, (int)SamplesPerBeat);
        float[] right = (float[])left.Clone();
        double lowest = double.MaxValue;
        double highest = 0.0;
        for (int frameIndex = 0; frameIndex < left.Length; frameIndex += BlockSize)
        {
            int frameCount = Math.Min(BlockSize, left.Length - frameIndex);
            wah.Process(left.AsSpan(frameIndex, frameCount), right.AsSpan(frameIndex, frameCount), new EffectTiming(SampleRate, SamplesPerBeat, frameIndex, true));
            lowest = Math.Min(lowest, wah.CurrentFrequencyHertz);
            highest = Math.Max(highest, wah.CurrentFrequencyHertz);
        }

        Assert.True(lowest < 450.0, lowest.ToString(CultureInfo.InvariantCulture));
        Assert.True(highest > 1_800.0, highest.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void PedalPositionAndFrequency_AreEachOthersInverse()
    {
        for (int range = 0; range < 3; range++)
        {
            foreach (double position in (double[])[0.0, 0.25, 0.5, 1.0])
            {
                Assert.Equal(position, WahEffect.PositionAt(WahEffect.FrequencyAt(position, range), range), 6);
            }
        }
    }

    [Fact]
    public void Cpu_AmpOverdriveAndWah_InARow_StayWithinTheBudget()
    {
        AudioEffect[] chain = [create("wah", ("mode", 1)), create("overdrive"), create("amp", ("model", 2), ("gain", 80))];
        float[] left = sine(110.0, 0.3f, BlockSize);
        float[] right = (float[])left.Clone();
        const int Blocks = (int)(SampleRate * 4 / BlockSize);
        double best = double.MaxValue;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int block = 0; block < Blocks; block++)
            {
                foreach (AudioEffect effect in chain)
                {
                    effect.Process(left, right, new EffectTiming(SampleRate, SamplesPerBeat, block * BlockSize, true));
                }
            }

            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds / 4.0);
        }

        Console.WriteLine($"Guitar chain CPU: {best * 100.0:F1} % of one core");
        Assert.True(best < 0.15 * CpuBudgetGroup.Factor, $"{best * 100.0:F1} %");
    }

    private static double brightness(params (string Identifier, double Value)[] values)
        => level(create("amp", values), 8_000.0) - level(create("amp", values), 1_000.0);

    private static double level(AudioEffect effect, double frequency)
    {
        float[] output = run(effect, sine(frequency, 0.05f, 24_000));
        return 20.0 * Math.Log10(Math.Max(1e-9, rms(output.AsSpan(12_000))));
    }

    private static AudioEffect create(string kind, params (string Identifier, double Value)[] values)
    {
        AudioEffect effect = EffectCatalog.Create(kind, values.ToDictionary(value => value.Identifier, value => value.Value))!;
        effect.Prepare(SampleRate, BlockSize);
        return effect;
    }

    private static float[] run(AudioEffect effect, float[] input)
    {
        float[] left = (float[])input.Clone();
        float[] right = (float[])input.Clone();
        for (int frameIndex = 0; frameIndex < left.Length; frameIndex += BlockSize)
        {
            int frameCount = Math.Min(BlockSize, left.Length - frameIndex);
            effect.Process(left.AsSpan(frameIndex, frameCount), right.AsSpan(frameIndex, frameCount), new EffectTiming(SampleRate, SamplesPerBeat, frameIndex, true));
        }

        return left;
    }

    private static float[] sine(double frequency, float amplitude, int sampleCount)
        => [.. Enumerable.Range(0, sampleCount).Select(sampleIndex => amplitude * (float)Math.Sin(2.0 * Math.PI * frequency * sampleIndex / SampleRate))];

    private static float peak(ReadOnlySpan<float> samples)
    {
        float result = 0f;
        foreach (float sample in samples)
        {
            result = Math.Max(result, Math.Abs(sample));
        }

        return result;
    }

    private static double rms(ReadOnlySpan<float> samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += sample * sample;
        }

        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    // Verhältnis der Amplitude des n-ten Obertons zur Grundschwingung (Goertzel über die zweite Hälfte).
    private static double harmonicRatio(float[] samples, double fundamental, int harmonic)
    {
        ReadOnlySpan<float> settled = samples.AsSpan(samples.Length / 2);
        return magnitude(settled, fundamental * harmonic) / Math.Max(1e-12, magnitude(settled, fundamental));
    }

    private static double magnitude(ReadOnlySpan<float> samples, double frequency)
    {
        double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * frequency / SampleRate);
        double previous = 0.0;
        double beforePrevious = 0.0;
        foreach (float sample in samples)
        {
            double current = sample + (coefficient * previous) - beforePrevious;
            beforePrevious = previous;
            previous = current;
        }

        return Math.Sqrt((previous * previous) + (beforePrevious * beforePrevious) - (coefficient * previous * beforePrevious));
    }
}
