using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Messbare Qualitätsziele des Klangkerns von AF Mono (Etappe A1).</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfMonoTests
{
    private const double SampleRate = 48_000.0;

    private static MonoSynthParameters CleanSaw(double cutoffHz = 20_000.0, double resonance = 0.0)
        => new()
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 2.0, Level = 1.0 },
                new OscillatorSettings { Level = 0.0 },
                new OscillatorSettings { Level = 0.0 },
            ],
            FilterCutoffHz = cutoffHz,
            FilterResonance = resonance,
            FilterDrive = 1.0,
            FilterEnvelopeAmountOctaves = 0.0,
            FilterKeyTracking = 0.0,
            VelocityToFilterOctaves = 0.0,
            VelocityToAmplitude = 0.0,
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 10.0, SustainLevel = 1.0, ReleaseMilliseconds = 50.0 },
            AnalogDriftAmount = 0.0,
            OutputGainDecibels = 0.0,
        };

    private static float[] Render(MonoSynthParameters parameters, int noteNumber, double seconds)
    {
        MonoSynthesizer synthesizer = new(parameters);
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, noteNumber, 0.8f));
        float[] output = new float[(int)(seconds * SampleRate)];
        float[] right = new float[256];
        for (int offset = 0; offset < output.Length; offset += 256)
        {
            int length = Math.Min(256, output.Length - offset);
            synthesizer.Render(output.AsSpan(offset, length), right.AsSpan(0, length));
        }

        return output;
    }

    // Betragsspektrum in dBFS (Blackman-Harris, 7 Terme, auf eine volle Sinusamplitude normiert).
    private static double[] SpectrumDb(float[] samples, int start, int size)
    {
        double[] real = new double[size];
        double[] imaginary = new double[size];
        double[] coefficients = [0.27105140069342, -0.43329793923448, 0.21812299954311, -0.06592544638803, 0.01081174209837, -0.00077658482522, 0.00001388721735];
        double windowSum = 0.0;
        for (int index = 0; index < size; index++)
        {
            double window = 0.0;
            for (int term = 0; term < coefficients.Length; term++)
            {
                window += coefficients[term] * Math.Cos(2.0 * Math.PI * term * index / size);
            }

            real[index] = samples[start + index] * window;
            windowSum += window;
        }

        SpectrumAnalyzer.TransformInPlace(real, imaginary);
        double[] levels = new double[size / 2];
        for (int bin = 0; bin < size / 2; bin++)
        {
            double magnitude = 2.0 * Math.Sqrt((real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin])) / windowSum;
            levels[bin] = 20.0 * Math.Log10(Math.Max(magnitude, 1e-12));
        }

        return levels;
    }

    private static double Goertzel(float[] samples, int start, int length, double frequencyHz)
    {
        double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * frequencyHz / SampleRate);
        double previous = 0.0;
        double beforePrevious = 0.0;
        for (int index = 0; index < length; index++)
        {
            double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / length));
            double current = (samples[start + index] * window) + (coefficient * previous) - beforePrevious;
            beforePrevious = previous;
            previous = current;
        }

        double power = (previous * previous) + (beforePrevious * beforePrevious) - (coefficient * previous * beforePrevious);
        return Math.Sqrt(Math.Max(0.0, power)) / (length / 4.0);
    }

    private static double MeasureFrequency(float[] samples, int start, int length)
    {
        double firstCrossing = -1.0;
        double lastCrossing = -1.0;
        int crossings = 0;
        for (int index = start + 1; index < start + length; index++)
        {
            if (samples[index - 1] < 0f && samples[index] >= 0f)
            {
                double position = index - 1 + (samples[index - 1] / (samples[index - 1] - samples[index]));
                if (firstCrossing < 0.0)
                {
                    firstCrossing = position;
                }
                else
                {
                    crossings++;
                }

                lastCrossing = position;
            }
        }

        return crossings == 0 ? 0.0 : crossings * SampleRate / (lastCrossing - firstCrossing);
    }

    [Fact]
    public void Sawtooth_4kHz_HasAliasingBelowMinus90Dbfs()
    {
        // Note 107 ≈ 3951 Hz: Oberwellen bei 7,9 / 11,9 / 15,8 / 19,8 kHz, alles andere wäre Spiegelfrequenz.
        float[] output = Render(CleanSaw(), 107, 1.0);
        const int size = 32_768;
        double[] levels = SpectrumDb(output, 12_000, size);
        double fundamental = AudioMath.NoteNumberToFrequency(107);
        double binWidth = SampleRate / size;
        double worstAlias = -200.0;
        double worstAliasFrequency = 0.0;
        for (int bin = (int)(30.0 / binWidth); bin < (int)(20_000.0 / binWidth); bin++)
        {
            double frequency = bin * binWidth;
            double harmonic = Math.Round(frequency / fundamental);
            if (harmonic >= 1 && Math.Abs(frequency - (harmonic * fundamental)) < 12.0 * binWidth)
            {
                continue;
            }

            if (levels[bin] > worstAlias)
            {
                worstAlias = levels[bin];
                worstAliasFrequency = frequency;
            }
        }

        double fundamentalLevel = levels[(int)Math.Round(fundamental / binWidth)];
        Console.WriteLine($"AF Mono aliasing: fundamental {fundamentalLevel:F1} dBFS, worst alias {worstAlias:F1} dBFS at {worstAliasFrequency:F0} Hz");
        Assert.True(worstAlias < -90.0, $"worst alias {worstAlias:F1} dBFS at {worstAliasFrequency:F0} Hz");
    }

    [Fact]
    public void SelfOscillation_TracksCutoff_OverFiveOctaves()
    {
        double worstCents = 0.0;
        foreach (double cutoff in new[] { 160.0, 320.0, 640.0, 1_280.0, 2_560.0, 5_120.0 })
        {
            MonoSynthParameters parameters = CleanSaw(cutoff, 1.0);
            parameters.Oscillators[0].Level = 0.0;
            parameters.NoiseLevel = 0.02;
            float[] output = Render(parameters, 60, 1.5);
            double measured = MeasureFrequency(output, 24_000, 48_000);
            double cents = 1_200.0 * Math.Log2(measured / cutoff);
            Console.WriteLine($"AF Mono self-oscillation: cutoff {cutoff:F0} Hz -> {measured:F1} Hz ({cents:+0.0;-0.0} cent), peak {output.Skip(24_000).Max(MathF.Abs):F2}");
            worstCents = Math.Max(worstCents, Math.Abs(cents));
        }

        Assert.True(worstCents <= 5.0, $"worst deviation {worstCents:F1} cent");
    }

    [Fact]
    public void Resonance_KeepsTheBass()
    {
        float[] clean = Render(CleanSaw(400.0, 0.0), 33, 1.0);
        float[] resonant = Render(CleanSaw(400.0, 0.8), 33, 1.0);
        double fundamental = AudioMath.NoteNumberToFrequency(33);
        double cleanLevel = Goertzel(clean, 12_000, 24_000, fundamental);
        double resonantLevel = Goertzel(resonant, 12_000, 24_000, fundamental);
        double lossDb = 20.0 * Math.Log10(resonantLevel / cleanLevel);
        Console.WriteLine($"AF Mono bass at 55 Hz with resonance 80 %: {lossDb:+0.0;-0.0} dB");
        Assert.True(lossDb > -6.0, $"bass loss {lossDb:F1} dB");
    }

    [Fact]
    public void Rendering_IsDeterministic_AndFactoryPresetsStayInRange()
    {
        foreach (MonoSynthPreset preset in MonoSynthPresets.All)
        {
            float[] first = Render(preset.CreateParameters(), 45, 0.5);
            float[] second = Render(preset.CreateParameters(), 45, 0.5);
            Assert.Equal(first, second);
            float peak = first.Max(MathF.Abs);
            Console.WriteLine($"AF Mono preset {preset.Identifier}: peak {20 * Math.Log10(peak):F1} dBFS");
            Assert.InRange(peak, 0.05f, 0.99f);
            Assert.All(first, sample => Assert.True(float.IsFinite(sample)));
        }
    }

    [Fact]
    public void SubOscillator_AddsEnergyOneOctaveDown_AndSyncLocksToOscillator1()
    {
        MonoSynthParameters withSub = CleanSaw();
        withSub.SubOscillatorLevel = 1.0;
        double fundamental = AudioMath.NoteNumberToFrequency(57);
        double subWithout = Goertzel(Render(CleanSaw(), 57, 0.6), 4_800, 19_200, fundamental / 2.0);
        double subWith = Goertzel(Render(withSub, 57, 0.6), 4_800, 19_200, fundamental / 2.0);
        Assert.True(subWith > 20.0 * subWithout, $"sub {subWith} vs {subWithout}");

        MonoSynthParameters synced = CleanSaw();
        synced.Oscillators[0].Level = 0.0;
        synced.Oscillators[1].Level = 1.0;
        synced.Oscillators[1].Shape = 2.0;
        synced.Oscillators[1].SemitoneOffset = 7;
        synced.Oscillators[1].FineTuneCents = 30.0;
        synced.Oscillator2Sync = true;
        float[] syncOutput = Render(synced, 57, 0.6);

        // Mit Sync klingt Oszillator 2 im Grundton von Oszillator 1; ohne Sync liegt dort keine Energie.
        synced.Oscillator2Sync = false;
        float[] freeOutput = Render(synced, 57, 0.6);
        double lockedLevel = Goertzel(syncOutput, 4_800, 19_200, fundamental);
        double freeLevel = Goertzel(freeOutput, 4_800, 19_200, fundamental);
        Assert.True(lockedLevel > 10.0 * freeLevel, $"sync {lockedLevel} vs free {freeLevel}");
    }

    [Fact]
    public void FeedbackAndDrive_StayBoundedAndFinite_AtExtremeSettings()
    {
        MonoSynthParameters parameters = CleanSaw(800.0, 1.05);
        parameters.Oscillators[1].Level = 1.0;
        parameters.Oscillators[2].Level = 1.0;
        parameters.SubOscillatorLevel = 1.0;
        parameters.RingModulatorLevel = 1.0;
        parameters.NoiseLevel = 1.0;
        parameters.FeedbackLevel = 1.0;
        parameters.MixerDrive = 1.0;
        parameters.FilterDrive = 8.0;
        parameters.Oscillator2FmAmount = 1.0;
        parameters.Oscillator2Sync = true;
        float[] output = Render(parameters, 36, 1.0);
        Assert.All(output, sample => Assert.True(float.IsFinite(sample)));
        float peak = output.Max(MathF.Abs);
        Console.WriteLine($"AF Mono extreme settings: peak {peak:F2}");
        Assert.InRange(peak, 0.05f, 1.5f);
    }

    [Fact]
    public void MixerDrive_Compresses_AndNoiseColorsTilt()
    {
        MonoSynthParameters three = CleanSaw();
        three.Oscillators[1].Level = 1.0;
        three.Oscillators[1].FineTuneCents = 7.0;
        three.Oscillators[2].Level = 1.0;
        three.Oscillators[2].FineTuneCents = -5.0;
        three.MixerDrive = 1.0;
        float[] driven = Render(three, 45, 0.5);
        float drivenPeak = driven.Skip(4_800).Max(MathF.Abs);
        Assert.InRange(drivenPeak, 0.3f, 0.9f);

        double LowShare(NoiseColor color)
        {
            MonoSynthParameters noise = CleanSaw();
            noise.Oscillators[0].Level = 0.0;
            noise.NoiseLevel = 1.0;
            noise.NoiseColor = color;
            float[] output = Render(noise, 60, 1.0);
            double low = Goertzel(output, 4_800, 32_768, 200.0);
            double high = Goertzel(output, 4_800, 32_768, 8_000.0);
            return low / Math.Max(1e-12, high);
        }

        double white = LowShare(NoiseColor.White);
        double pink = LowShare(NoiseColor.Pink);
        double red = LowShare(NoiseColor.Red);
        Console.WriteLine($"AF Mono noise low/high ratio: white {white:F2}, pink {pink:F2}, red {red:F2}");
        Assert.True(pink > 2.0 * white && red > 2.0 * pink);
    }

    [Theory]
    [InlineData(OversamplingMode.Standard)]
    [InlineData(OversamplingMode.Eco)]
    public void ProcessingTime_StaysWellBelowRealTime(OversamplingMode mode)
    {
        MonoSynthParameters parameters = MonoSynthPresets.ClassicLead.CreateParameters();
        parameters.SubOscillatorLevel = 0.5;
        parameters.FeedbackLevel = 0.3;
        parameters.MixerDrive = 0.5;
        parameters.Oversampling = mode;
        MonoSynthesizer synthesizer = new(parameters);
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        float[] left = new float[256];
        float[] right = new float[256];
        for (int warmup = 0; warmup < 200; warmup++)
        {
            synthesizer.Render(left, right);
        }

        Stopwatch stopwatch = Stopwatch.StartNew();
        const int blocks = 1_875; // 10 s
        for (int block = 0; block < blocks; block++)
        {
            synthesizer.Render(left, right);
        }

        stopwatch.Stop();
        double realTimeShare = stopwatch.Elapsed.TotalSeconds / 10.0;
        Console.WriteLine($"AF Mono CPU {mode}: 10 s audio in {stopwatch.Elapsed.TotalMilliseconds:F0} ms ({realTimeShare * 100.0:F2} % of one core), oversampling {synthesizer.OversamplingFactor}x");
        Assert.True(realTimeShare < 0.25 * CpuBudgetGroup.Factor);
    }

    [Fact]
    public void LegatoNote_AfterTheSoundHasFadedOut_IsAudibleAgain()
    {
        MonoSynthParameters parameters = CleanSaw(2_000.0);
        parameters.AmplitudeEnvelope.DecayMilliseconds = 150.0;
        parameters.AmplitudeEnvelope.SustainLevel = 0.0;
        MonoSynthesizer synthesizer = new(parameters);
        synthesizer.Prepare(SampleRate, 480);
        float[] left = new float[480];
        float[] right = new float[480];
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        for (int block = 0; block < 100; block++)
        {
            synthesizer.Render(left, right);
        }

        Assert.True(left.Max(MathF.Abs) < 0.01f, "first note should have faded out");

        // Zweite Taste, während die erste noch gehalten wird (gebunden): muss wieder klingen.
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 0.8f));
        synthesizer.Render(left, right);
        synthesizer.Render(left, right);
        Assert.True(left.Max(MathF.Abs) > 0.1f);
    }

    /// <summary>Pegel des Grundtons (dBFS) eines gerenderten Tons, ermittelt am Spektrum nach dem Einschwingen.</summary>
    private static double fundamentalLevel(MonoSynthParameters parameters, int noteNumber)
    {
        float[] output = Render(parameters, noteNumber, 1.0);
        const int size = 32_768;
        double[] levels = SpectrumDb(output, 12_000, size);
        int fundamentalBin = (int)Math.Round(AudioMath.NoteNumberToFrequency(noteNumber) / (SampleRate / size));
        return Enumerable.Range(fundamentalBin - 2, 5).Max(bin => levels[bin]);
    }

    [Fact]
    public void SawAndSquare_ReinforceTheFundamental_InsteadOfCancellingIt()
    {
        // Grandmother-Klang: Sägezahn und Rechteck zusammen tragen einen kräftigeren Grundton als der Sägezahn allein.
        MonoSynthParameters sawOnly = CleanSaw(2_000.0);
        MonoSynthParameters sawAndSquare = CleanSaw(2_000.0);
        sawAndSquare.Oscillators[1] = new OscillatorSettings { Waveform = Waveform.Pulse, PulseWidth = 0.5, Level = 1.0 };

        double sawLevel = fundamentalLevel(sawOnly, 48);
        double combinedLevel = fundamentalLevel(sawAndSquare, 48);
        Console.WriteLine($"AF Mono fundamental: saw {sawLevel:F1} dBFS, saw + square {combinedLevel:F1} dBFS");
        Assert.True(combinedLevel > sawLevel + 4.0, $"saw {sawLevel:F1} dBFS, saw + square {combinedLevel:F1} dBFS");
    }

    [Fact]
    public void SecondOscillator_MakesTheMixLouder_LikeAnAnalogMixer()
    {
        MonoSynthParameters oneSaw = CleanSaw(2_000.0);
        MonoSynthParameters twoSaws = CleanSaw(2_000.0);
        twoSaws.Oscillators[1] = new OscillatorSettings { Shape = 2.0, Level = 1.0 };

        double oneLevel = fundamentalLevel(oneSaw, 48);
        double twoLevel = fundamentalLevel(twoSaws, 48);
        Assert.True(twoLevel > oneLevel + 3.0, $"one {oneLevel:F1} dBFS, two {twoLevel:F1} dBFS");
    }

    [Fact]
    public void HotMix_StaysBelowFullScale()
    {
        // Drei volle Oszillatoren, Mixer- und Filter-Drive am Anschlag, +12 dB Ausgang: die Ausgangsstufe sättigt weich.
        MonoSynthParameters parameters = CleanSaw(8_000.0);
        parameters.Oscillators[1] = new OscillatorSettings { Waveform = Waveform.Pulse, PulseWidth = 0.5, Level = 1.0 };
        parameters.Oscillators[2] = new OscillatorSettings { Shape = 2.0, OctaveOffset = -1, Level = 1.0 };
        parameters.MixerDrive = 1.0;
        parameters.FilterDrive = 4.0;
        parameters.OutputGainDecibels = 12.0;

        float[] output = Render(parameters, 36, 1.0);
        Assert.True(output.Max(MathF.Abs) <= 1.0f);
        Assert.True(output.Max(MathF.Abs) > 0.6f);
    }
}
