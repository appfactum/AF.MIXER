using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Filtercharaktere und Dual-Modus von AF Mono (Etappe A2), gemessen mit Rauschen als Quelle.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfMonoFilterTests
{
    private const double SampleRate = 48_000.0;
    private const int FftSize = 4_096;

    private static MonoSynthParameters NoiseThrough(FilterCharacter character, double cutoffHz, double resonance = 0.0)
        => new()
        {
            Oscillators =
            [
                new OscillatorSettings { Level = 0.0 },
                new OscillatorSettings { Level = 0.0 },
                new OscillatorSettings { Level = 0.0 },
            ],
            NoiseLevel = 0.5,
            FilterCharacter = character,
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

    private static (float[] Left, float[] Right) Render(MonoSynthParameters parameters, double seconds, int noteNumber = 60)
    {
        MonoSynthesizer synthesizer = new(parameters);
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, noteNumber, 0.8f));
        int length = (int)(seconds * SampleRate / 256) * 256;
        float[] left = new float[length];
        float[] right = new float[length];
        for (int offset = 0; offset < length; offset += 256)
        {
            synthesizer.Render(left.AsSpan(offset, 256), right.AsSpan(offset, 256));
        }

        return (left, right);
    }

    // Gemitteltes Leistungsspektrum (Welch, Hann, 50 % Überlappung) in dB.
    private static double[] AveragedSpectrum(float[] samples, int start)
    {
        double[] power = new double[FftSize / 2];
        int frames = 0;
        for (int offset = start; offset + FftSize <= samples.Length; offset += FftSize / 2)
        {
            double[] real = new double[FftSize];
            double[] imaginary = new double[FftSize];
            for (int index = 0; index < FftSize; index++)
            {
                real[index] = samples[offset + index] * (0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / FftSize)));
            }

            SpectrumAnalyzer.TransformInPlace(real, imaginary);
            for (int bin = 0; bin < FftSize / 2; bin++)
            {
                power[bin] += (real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin]);
            }

            frames++;
        }

        return [.. power.Select(value => 10.0 * Math.Log10(Math.Max(value / frames, 1e-30)))];
    }

    // Mittlerer Pegel in einem Drittelband um die Frequenz.
    private static double BandLevel(double[] spectrum, double frequencyHz)
    {
        double binWidth = SampleRate / FftSize;
        int low = Math.Max(1, (int)(frequencyHz / 1.12 / binWidth));
        int high = Math.Max(low + 1, (int)(frequencyHz * 1.12 / binWidth));
        double sum = 0.0;
        for (int bin = low; bin <= high; bin++)
        {
            sum += Math.Pow(10.0, spectrum[bin] / 10.0);
        }

        return 10.0 * Math.Log10(sum / (high - low + 1));
    }

    private static double MeasureFrequency(float[] samples, int start)
    {
        double first = -1.0;
        double last = -1.0;
        int crossings = 0;
        for (int index = start + 1; index < samples.Length; index++)
        {
            if (samples[index - 1] < 0f && samples[index] >= 0f)
            {
                double position = index - 1 + (samples[index - 1] / (samples[index - 1] - samples[index]));
                if (first < 0.0)
                {
                    first = position;
                }
                else
                {
                    crossings++;
                }

                last = position;
            }
        }

        return crossings == 0 ? 0.0 : crossings * SampleRate / (last - first);
    }

    [Theory]
    [InlineData(FilterCharacter.Ladder, 24.0)]
    [InlineData(FilterCharacter.Curtis, 24.0)]
    [InlineData(FilterCharacter.Ms, 12.0)]
    [InlineData(FilterCharacter.Multimode, 12.0)]
    public void LowPassSlope_MatchesTheCharacter(FilterCharacter character, double expectedDbPerOctave)
    {
        double[] spectrum = AveragedSpectrum(Render(NoiseThrough(character, 500.0), 3.0).Left, 4_800);
        double slope = BandLevel(spectrum, 2_000.0) - BandLevel(spectrum, 4_000.0);
        Console.WriteLine($"AF Mono {character}: {slope:F1} dB/octave between 2 and 4 kHz (cutoff 500 Hz)");
        Assert.InRange(slope, expectedDbPerOctave - 4.0, expectedDbPerOctave + 4.0);
    }

    [Fact]
    public void Multimode_MorphsFromLowPassThroughBandAndHighPassToNotch()
    {
        double[] Spectrum(double morph)
        {
            MonoSynthParameters parameters = NoiseThrough(FilterCharacter.Multimode, 1_000.0, 0.5);
            parameters.MultimodeMorph = morph;
            return AveragedSpectrum(Render(parameters, 3.0).Left, 4_800);
        }

        double[] bandPass = Spectrum(1.0);
        Assert.True(BandLevel(bandPass, 1_000.0) > BandLevel(bandPass, 125.0) + 12.0);
        Assert.True(BandLevel(bandPass, 1_000.0) > BandLevel(bandPass, 8_000.0) + 12.0);

        double[] highPass = Spectrum(2.0);
        Assert.True(BandLevel(highPass, 8_000.0) > BandLevel(highPass, 125.0) + 24.0);

        double[] notch = Spectrum(3.0);
        Assert.True(BandLevel(notch, 250.0) > BandLevel(notch, 1_000.0) + 6.0);
        Assert.True(BandLevel(notch, 4_000.0) > BandLevel(notch, 1_000.0) + 6.0);
    }

    [Fact]
    public void MsHighPass_RemovesTheLowEnd()
    {
        MonoSynthParameters parameters = NoiseThrough(FilterCharacter.Ms, 18_000.0);
        parameters.HighPassCutoffHz = 1_000.0;
        double[] spectrum = AveragedSpectrum(Render(parameters, 3.0).Left, 4_800);
        double difference = BandLevel(spectrum, 5_000.0) - BandLevel(spectrum, 100.0);
        Console.WriteLine($"AF Mono MS high-pass at 1 kHz: 5 kHz is {difference:F1} dB above 100 Hz");
        Assert.True(difference > 15.0);
    }

    [Theory]
    [InlineData(FilterCharacter.Ms)]
    [InlineData(FilterCharacter.Curtis)]
    [InlineData(FilterCharacter.Multimode)]
    public void SelfOscillation_IsInTune(FilterCharacter character)
    {
        double worst = 0.0;
        foreach (double cutoff in new[] { 220.0, 880.0, 3_520.0 })
        {
            MonoSynthParameters parameters = NoiseThrough(character, cutoff, 1.0);
            parameters.NoiseLevel = 0.01;
            float[] output = Render(parameters, 1.5).Left;
            double measured = MeasureFrequency(output, 24_000);
            double cents = 1_200.0 * Math.Log2(measured / cutoff);
            Console.WriteLine($"AF Mono {character} self-oscillation: {cutoff:F0} Hz -> {measured:F1} Hz ({cents:+0.0;-0.0} cent), peak {output.Skip(24_000).Max(MathF.Abs):F2}");
            worst = Math.Max(worst, Math.Abs(cents));
        }

        Assert.True(worst <= 5.0, $"worst {worst:F1} cent");
    }

    [Fact]
    public void DualLadder_ParallelIsStereo_SerialThinsTheBass()
    {
        MonoSynthParameters parallel = NoiseThrough(FilterCharacter.Ladder, 800.0);
        parallel.DualFilterMode = DualFilterMode.ParallelStereo;
        parallel.FilterSpacingOctaves = 2.0;
        (float[] left, float[] right) = Render(parallel, 3.0);
        double[] leftSpectrum = AveragedSpectrum(left, 4_800);
        double[] rightSpectrum = AveragedSpectrum(right, 4_800);
        double brighter = BandLevel(rightSpectrum, 3_000.0) - BandLevel(leftSpectrum, 3_000.0);
        Console.WriteLine($"AF Mono dual parallel, spacing +2 oct: right is {brighter:F1} dB brighter at 3 kHz");
        Assert.True(brighter > 12.0);

        MonoSynthParameters spacingZero = NoiseThrough(FilterCharacter.Ladder, 800.0);
        spacingZero.DualFilterMode = DualFilterMode.ParallelStereo;
        (float[] sameLeft, float[] sameRight) = Render(spacingZero, 0.5);
        Assert.Equal(sameLeft, sameRight);

        MonoSynthParameters serial = NoiseThrough(FilterCharacter.Ladder, 2_000.0);
        serial.DualFilterMode = DualFilterMode.SerialHighLowPass;
        serial.FilterSpacingOctaves = -1.0;
        double[] serialSpectrum = AveragedSpectrum(Render(serial, 3.0).Left, 4_800);
        double[] singleSpectrum = AveragedSpectrum(Render(NoiseThrough(FilterCharacter.Ladder, 2_000.0), 3.0).Left, 4_800);
        double bassLoss = BandLevel(singleSpectrum, 150.0) - BandLevel(serialSpectrum, 150.0);
        Console.WriteLine($"AF Mono dual serial, HP one octave below: {bassLoss:F1} dB less at 150 Hz");
        Assert.True(bassLoss > 12.0);

        // Andere Charaktere ignorieren den Dual-Modus: Ausgang bleibt mono.
        MonoSynthParameters msDual = NoiseThrough(FilterCharacter.Ms, 800.0);
        msDual.DualFilterMode = DualFilterMode.ParallelStereo;
        msDual.FilterSpacingOctaves = 2.0;
        (float[] msLeft, float[] msRight) = Render(msDual, 0.3);
        Assert.Equal(msLeft, msRight);
    }

    [Theory]
    [InlineData(FilterCharacter.Ms)]
    [InlineData(FilterCharacter.Curtis)]
    [InlineData(FilterCharacter.Multimode)]
    [InlineData(FilterCharacter.Ladder)]
    public void ExtremeSettings_StayBounded(FilterCharacter character)
    {
        MonoSynthParameters parameters = NoiseThrough(character, 600.0, 1.05);
        parameters.Oscillators[0].Level = 1.0;
        parameters.Oscillators[0].Shape = 2.0;
        parameters.Oscillators[1].Level = 1.0;
        parameters.SubOscillatorLevel = 1.0;
        parameters.FeedbackLevel = 1.0;
        parameters.MixerDrive = 1.0;
        parameters.FilterDrive = 8.0;
        parameters.HighPassResonance = 1.05;
        parameters.HighPassCutoffHz = 300.0;
        parameters.MultimodeMorph = 1.0;
        parameters.DualFilterMode = DualFilterMode.ParallelStereo;
        parameters.FilterSpacingOctaves = 3.0;
        (float[] left, float[] right) = Render(parameters, 1.0, 36);
        Assert.All(left, sample => Assert.True(float.IsFinite(sample)));
        Assert.All(right, sample => Assert.True(float.IsFinite(sample)));
        float peak = Math.Max(left.Max(MathF.Abs), right.Max(MathF.Abs));
        Console.WriteLine($"AF Mono {character} extreme: peak {peak:F2}");
        Assert.InRange(peak, 0.02f, 1.5f);
    }

    [Theory]
    [InlineData(FilterCharacter.Ms)]
    [InlineData(FilterCharacter.Curtis)]
    [InlineData(FilterCharacter.Multimode)]
    [InlineData(FilterCharacter.Ladder)]
    public void ProcessingTime_PerCharacter(FilterCharacter character)
    {
        MonoSynthParameters parameters = MonoSynthPresets.ClassicLead.CreateParameters();
        parameters.FilterCharacter = character;
        if (character == FilterCharacter.Ladder)
        {
            parameters.DualFilterMode = DualFilterMode.ParallelStereo;
            parameters.FilterSpacingOctaves = 1.0;
        }

        MonoSynthesizer synthesizer = new(parameters);
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        float[] left = new float[256];
        float[] right = new float[256];
        for (int block = 0; block < 200; block++)
        {
            synthesizer.Render(left, right);
        }

        Stopwatch stopwatch = Stopwatch.StartNew();
        for (int block = 0; block < 1_875; block++)
        {
            synthesizer.Render(left, right);
        }

        double share = stopwatch.Elapsed.TotalSeconds / 10.0;
        Console.WriteLine($"AF Mono CPU {character}{(character == FilterCharacter.Ladder ? " dual stereo" : string.Empty)}: {share * 100.0:F2} % of one core");
        Assert.True(share < 0.3 * CpuBudgetGroup.Factor);
    }
}
