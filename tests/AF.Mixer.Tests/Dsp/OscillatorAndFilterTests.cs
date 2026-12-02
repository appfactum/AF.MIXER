using AF.Mixer.Dsp;

namespace AF.Mixer.Tests.Dsp;

public sealed class OscillatorAndFilterTests
{
    private const double SampleRate = 48_000.0;

    [Fact]
    public void Sawtooth_HasRequestedFrequency()
    {
        PolyBlepOscillator oscillator = new() { Waveform = Waveform.Sawtooth };
        oscillator.SetFrequency(440.0, SampleRate);
        double[] samples = Render(oscillator, sampleCount: 48_000);

        // Die Rampe eines Sägezahns kreuzt die Null genau einmal pro Periode von unten nach oben.
        int risingZeroCrossingCount = 0;
        for (int sampleIndex = 1; sampleIndex < samples.Length; sampleIndex++)
        {
            if (samples[sampleIndex - 1] < 0.0 && samples[sampleIndex] >= 0.0)
            {
                risingZeroCrossingCount++;
            }
        }

        Assert.InRange(risingZeroCrossingCount, 439, 441);
    }

    [Theory]
    [InlineData(Waveform.Sine)]
    [InlineData(Waveform.Triangle)]
    [InlineData(Waveform.Sawtooth)]
    [InlineData(Waveform.Pulse)]
    public void AllWaveforms_StayWithinRange_AndHaveNoDcOffset(Waveform waveform)
    {
        PolyBlepOscillator oscillator = new() { Waveform = waveform };
        oscillator.SetFrequency(220.0, SampleRate);
        double[] samples = Render(oscillator, sampleCount: 96_000)[48_000..];

        Assert.InRange(samples.Max(), 0.5, 1.15);
        Assert.InRange(samples.Min(), -1.15, -0.5);
        Assert.InRange(samples.Average(), -0.02, 0.02);
    }

    [Fact]
    public void Sawtooth_AtHighPitch_HasLittleAliasingBelowFundamental()
    {
        // 3,9 kHz: Bei naiver Erzeugung landen Spiegelfrequenzen unterhalb der Grundfrequenz.
        PolyBlepOscillator oscillator = new() { Waveform = Waveform.Sawtooth };
        oscillator.SetFrequency(3_900.0, SampleRate);
        double[] samples = Render(oscillator, sampleCount: 48_000);

        double energyBelowFundamental = BandEnergy(samples, 20.0, 3_000.0);
        double totalEnergy = BandEnergy(samples, 20.0, 23_000.0);
        double aliasingDecibels = 10.0 * Math.Log10(energyBelowFundamental / totalEnergy);
        Assert.True(aliasingDecibels < -40.0, $"Aliasing below fundamental was {aliasingDecibels:F1} dB.");
    }

    [Fact]
    public void LadderFilter_PassesLowAndDampsHighFrequencies()
    {
        double passbandGain = MeasureSineGain(frequencyHz: 100.0, cutoffHz: 1_000.0);
        double stopbandGain = MeasureSineGain(frequencyHz: 8_000.0, cutoffHz: 1_000.0);

        Assert.InRange(AudioMath.GainToDecibels(passbandGain), -3.0, 3.0);
        Assert.True(AudioMath.GainToDecibels(stopbandGain) < -50.0, "A four-pole low-pass must damp three octaves above cutoff by more than 50 dB.");
    }

    [Fact]
    public void LadderFilter_SelfOscillatesAtFullResonance_WithoutBlowingUp()
    {
        LadderFilter filter = new();
        filter.Prepare(SampleRate);
        double peakValue = 0.0;
        for (int sampleIndex = 0; sampleIndex < 48_000; sampleIndex++)
        {
            double impulse = sampleIndex == 0 ? 1.0 : 0.0;
            double outputValue = filter.Process(impulse, 1_000.0, resonance: 1.05, drive: 1.0);
            Assert.False(double.IsNaN(outputValue));
            peakValue = Math.Max(peakValue, Math.Abs(outputValue));
        }

        Assert.InRange(peakValue, 0.01, 2.0);
    }

    private static double MeasureSineGain(double frequencyHz, double cutoffHz)
    {
        LadderFilter filter = new() { BassCompensation = 0.0 };
        filter.Prepare(SampleRate);
        double inputSumOfSquares = 0.0;
        double outputSumOfSquares = 0.0;
        for (int sampleIndex = 0; sampleIndex < 48_000; sampleIndex++)
        {
            double inputValue = 0.1 * Math.Sin(2.0 * Math.PI * frequencyHz * sampleIndex / SampleRate);
            double outputValue = filter.Process(inputValue, cutoffHz, resonance: 0.0, drive: 1.0);
            if (sampleIndex >= 24_000)
            {
                inputSumOfSquares += inputValue * inputValue;
                outputSumOfSquares += outputValue * outputValue;
            }
        }

        return Math.Sqrt(outputSumOfSquares / inputSumOfSquares);
    }

    private static double[] Render(PolyBlepOscillator oscillator, int sampleCount)
    {
        double[] samples = new double[sampleCount];
        for (int sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
        {
            samples[sampleIndex] = oscillator.NextSample();
        }

        return samples;
    }

    /// <summary>Energie in einem Frequenzband über eine einfache DFT (für Testlängen ausreichend).</summary>
    private static double BandEnergy(double[] samples, double lowFrequencyHz, double highFrequencyHz)
    {
        const double FrequencyStepHz = 10.0;
        int analysisLength = 4_800;
        double bandEnergy = 0.0;
        for (double frequencyHz = lowFrequencyHz; frequencyHz <= highFrequencyHz; frequencyHz += FrequencyStepHz)
        {
            double realPart = 0.0;
            double imaginaryPart = 0.0;
            for (int sampleIndex = 0; sampleIndex < analysisLength; sampleIndex++)
            {
                double window = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * sampleIndex / (analysisLength - 1)));
                double angle = 2.0 * Math.PI * frequencyHz * sampleIndex / SampleRate;
                realPart += samples[sampleIndex] * window * Math.Cos(angle);
                imaginaryPart -= samples[sampleIndex] * window * Math.Sin(angle);
            }

            bandEnergy += (realPart * realPart) + (imaginaryPart * imaginaryPart);
        }

        return bandEnergy;
    }
}
