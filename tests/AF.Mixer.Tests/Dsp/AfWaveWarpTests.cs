using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Warps von AF Wave (Etappe W2): Phase, Form, FM/Ring/AM, Spektrum, Charakter, Überabtastung.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfWaveWarpTests
{
    private const double SampleRate = 48_000.0;
    private const int AnalysisSize = 16_384;

    [Fact]
    public void FmIndex5At2Kilohertz_KeepsAliasingBelowMinus60Db()
    {
        const int bin = 683;
        WaveParameters sound = TunedSound(bin * SampleRate / AnalysisSize);
        sound.Oscillators[0].Position = 0.0;
        sound.Oscillators[0].WithWarp(0, WaveWarpType.Fm, 5.0 / 8.0, WaveModulatorSource.OscillatorB);
        WaveOscillatorSettings modulator = sound.Oscillators[1];
        modulator.IsEnabled = false;
        modulator.Table = "analog.basic";
        modulator.Position = 0.0;
        modulator.Octave = sound.Oscillators[0].Octave;
        modulator.FineCents = sound.Oscillators[0].FineCents;
        modulator.Semitones = sound.Oscillators[0].Semitones;
        Assert.Equal(2, WaveVoice.OversamplingFor(sound));

        double[] magnitudes = AfWaveCoreTests.Magnitudes(RenderSteady(sound, 83));
        double fullScale = magnitudes.Max();
        double worst = Enumerable.Range(1, magnitudes.Length - 1).Where(index => index % bin != 0).Max(index => magnitudes[index]);
        double worstDb = 20.0 * Math.Log10(worst / fullScale);
        Assert.True(worstDb < -60.0, $"aliasing {worstDb:F1} dB");

        // FM erzeugt deutliche Seitenbänder (Index 5: viele Obertöne).
        int strongHarmonics = Enumerable.Range(1, 10).Count(harmonic => magnitudes[harmonic * bin] > fullScale * 0.05);
        Assert.True(strongHarmonics >= 4, strongHarmonics.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void SyncWarp_MakesTheSoundBrighter()
    {
        double plain = Centroid(RenderWarp(WaveWarpType.Sync, 0.0, position: 0.0));
        double synced = Centroid(RenderWarp(WaveWarpType.Sync, 0.6, position: 0.0));
        Assert.True(synced > plain * 1.5, $"{plain:F0} → {synced:F0} Hz");
    }

    [Fact]
    public void PhaseAndFormWarps_ChangeTheWaveWithoutBlowingUp()
    {
        double reference = Rms(RenderWarp(WaveWarpType.None, 0.0));
        foreach (WaveWarpType type in (WaveWarpType[])[WaveWarpType.BendPlus, WaveWarpType.BendMinus, WaveWarpType.Squeeze, WaveWarpType.Mirror,
            WaveWarpType.PulseWidth, WaveWarpType.PhaseDistortion, WaveWarpType.Fold, WaveWarpType.Asymmetry, WaveWarpType.Quantize, WaveWarpType.BitReduce])
        {
            float[] warped = RenderWarp(type, 0.7);
            Assert.False(warped.Any(float.IsNaN), type.ToString());
            Assert.True(warped.Max(Math.Abs) < 1.5f, type.ToString());
            float[] plain = RenderWarp(WaveWarpType.None, 0.0);
            double difference = Math.Sqrt(plain.Zip(warped, (a, b) => (double)(a - b) * (a - b)).Average());
            Assert.True(difference > reference * 0.05, $"{type} changes the wave");
        }
    }

    [Fact]
    public void RingModulation_ProducesSumAndDifference()
    {
        const int carrierBin = 300;
        WaveParameters sound = TunedSound(carrierBin * SampleRate / AnalysisSize);
        sound.Oscillators[0].Position = 0.0;
        sound.Oscillators[0].WithWarp(0, WaveWarpType.Ring, 1.0, WaveModulatorSource.OscillatorB);
        WaveOscillatorSettings modulator = sound.Oscillators[1];
        modulator.IsEnabled = false;
        modulator.Table = "analog.basic";
        modulator.Position = 0.0;
        modulator.IsRatioMode = true;
        double carrierRatio = carrierBin * SampleRate / AnalysisSize / AudioMath.NoteNumberToFrequency(83);
        sound.Oscillators[0].IsRatioMode = true;
        sound.Oscillators[0].Ratio = carrierRatio;
        sound.Oscillators[0].FineCents = 0.0;
        modulator.Ratio = 3.0 * carrierRatio;
        double[] magnitudes = AfWaveCoreTests.Magnitudes(RenderSteady(sound, 83));
        // Grundton fast ganz verschwunden, dafür 2× und 4× (Differenz und Summe der Frequenzen).
        Assert.True(magnitudes[carrierBin] < magnitudes[2 * carrierBin] * 0.05, "carrier suppressed");
        Assert.True(magnitudes[2 * carrierBin] > 0.01, "difference present");
        Assert.True(magnitudes[4 * carrierBin] > 0.01, "sum present");
    }

    [Fact]
    public void SpectralOddEven_RemovesEvenHarmonics_AndFilterDarkens()
    {
        const int bin = 150;
        WaveParameters sound = TunedSound(bin * SampleRate / AnalysisSize, 60);
        sound.Oscillators[0].WithWarp(0, WaveWarpType.OddEven, 1.0);
        double[] magnitudes = AfWaveCoreTests.Magnitudes(RenderSteady(sound, 60));
        Assert.True(magnitudes[2 * bin] < magnitudes[3 * bin] * 0.01, "even harmonics removed");
        Assert.True(magnitudes[3 * bin] > 0.01, "odd harmonics kept");
        Assert.Equal(1, WaveVoice.OversamplingFor(sound));

        WaveParameters dark = TunedSound(bin * SampleRate / AnalysisSize, 60);
        dark.Oscillators[0].WithWarp(0, WaveWarpType.HarmonicFilter, 0.8);
        double brightCentroid = Centroid(RenderSteady(TunedSound(bin * SampleRate / AnalysisSize, 60), 60));
        double darkCentroid = Centroid(RenderSteady(dark, 60));
        Assert.True(darkCentroid < brightCentroid * 0.5, $"{brightCentroid:F0} → {darkCentroid:F0} Hz");
    }

    [Fact]
    public void SpectralWarps_AllRenderCleanly()
    {
        foreach (WaveWarpType type in (WaveWarpType[])[WaveWarpType.SpectralStretch, WaveWarpType.SpectralShift, WaveWarpType.SpectralSmear,
            WaveWarpType.FormantShift, WaveWarpType.OddEven, WaveWarpType.HarmonicFilter])
        {
            WaveParameters sound = TunedSound(220.0, 64);
            sound.Oscillators[0].UnisonVoices = 3;
            sound.Oscillators[0].WithWarp(1, type, 0.6);
            float[] output = RenderSteady(sound, 64);
            Assert.False(output.Any(float.IsNaN), type.ToString());
            Assert.True(output.Max(Math.Abs) is > 0.01f and < 1.5f, $"{type}: {output.Max(Math.Abs)}");
        }
    }

    [Fact]
    public void EightBitCharacter_AddsTheOpenAliasingOfThePpg()
    {
        const int bin = 1_365;
        WaveParameters clean = TunedSound(bin * SampleRate / AnalysisSize);
        WaveParameters eightBit = TunedSound(bin * SampleRate / AnalysisSize);
        eightBit.Oscillators[0].Character = WaveCharacter.Bits8;
        Assert.True(Aliasing(clean, bin) < -80.0);
        Assert.True(Aliasing(eightBit, bin) > -50.0);
    }

    [Fact]
    public void CircularFm_StaysFinite()
    {
        WaveParameters sound = TunedSound(220.0, 60);
        sound.Oscillators[0].WithWarp(0, WaveWarpType.Fm, 1.0, WaveModulatorSource.OscillatorB);
        WaveOscillatorSettings second = sound.Oscillators[1];
        second.IsEnabled = true;
        second.WithWarp(0, WaveWarpType.Fm, 1.0, WaveModulatorSource.OscillatorA);
        float[] output = RenderSteady(sound, 60);
        Assert.False(output.Any(float.IsNaN));
        Assert.True(output.Max(Math.Abs) < 2f);
    }

    [Fact]
    public void WarpedVoices_StayWithinTheCpuBudget()
    {
        WaveParameters sound = new();
        for (int index = 0; index < 3; index++)
        {
            WavePresets.Osc(sound, index, "analog.basic", 0.3 * index, 0.4, unison: index == 0 ? 7 : 1);
        }

        sound.Oscillators[0].WithWarp(0, WaveWarpType.BendPlus, 0.5);
        sound.Oscillators[1].WithWarp(0, WaveWarpType.Fm, 0.4, WaveModulatorSource.OscillatorC);
        sound.Oscillators[2].WithWarp(0, WaveWarpType.Fold, 0.4);
        WavetableSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, 256);
        foreach (int note in (int[])[48, 52, 55, 59, 60, 64, 67, 71])
        {
            synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
        }

        float[] left = new float[256];
        float[] right = new float[256];
        double best = double.MaxValue;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int block = 0; block < SampleRate / 256; block++)
            {
                synthesizer.Render(left, right);
            }

            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds);
        }

        Assert.True(best < 0.30 * CpuBudgetGroup.Factor, $"{best * 100.0:F1} % of a core");
    }

    // Oszillator A spielt genau die gewünschte Frequenz bei Note 83 (bzw. der übergebenen Note in RenderSteady).
    private static WaveParameters TunedSound(double frequency, int note = 83)
    {
        WaveParameters sound = new() { VelocityToAmplitude = 0.0, OutputGainDecibels = 0.0 };
        sound.Envelopes[0].AttackMilliseconds = 0.0;
        sound.Envelopes[0].SustainLevel = 1.0;
        sound.Envelopes[0].DecayMilliseconds = 10.0;
        WaveOscillatorSettings oscillator = sound.Oscillators[0];
        oscillator.Table = "analog.basic";
        oscillator.Position = 42.0 / 63.0;
        oscillator.Level = 1.0;
        oscillator.PhaseMode = WavePhaseMode.Fixed;
        double cents = 1_200.0 * Math.Log2(frequency / AudioMath.NoteNumberToFrequency(note));
        int octaves = (int)Math.Floor((cents + 50.0) / 1_200.0);
        oscillator.Octave = octaves;
        oscillator.FineCents = cents - (octaves * 1_200.0);
        if (Math.Abs(oscillator.FineCents) > 100.0)
        {
            int semitones = (int)Math.Round(oscillator.FineCents / 100.0);
            oscillator.Semitones = semitones;
            oscillator.FineCents -= semitones * 100.0;
        }

        return sound;
    }

    private static float[] RenderSteady(WaveParameters sound, int note)
    {
        WavetableSynthesizer synthesizer = new(sound.Clone());
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 1f));
        int skip = (int)(0.25 * SampleRate);
        float[] output = new float[skip + AnalysisSize];
        float[] left = new float[256];
        float[] right = new float[256];
        for (int start = 0; start < output.Length; start += 256)
        {
            synthesizer.Render(left, right);
            left.AsSpan(0, Math.Min(256, output.Length - start)).CopyTo(output.AsSpan(start));
        }

        return output[skip..];
    }

    private static float[] RenderWarp(WaveWarpType type, double amount, double position = 42.0 / 63.0)
    {
        WaveParameters sound = TunedSound(220.0, 57);
        sound.Oscillators[0].Position = position;
        sound.Oscillators[0].WithWarp(0, type, amount);
        return RenderSteady(sound, 57);
    }

    private static double Aliasing(WaveParameters sound, int bin)
    {
        double[] magnitudes = AfWaveCoreTests.Magnitudes(RenderSteady(sound, 83));
        double fullScale = magnitudes.Max();
        double worst = Enumerable.Range(1, magnitudes.Length - 1).Where(index => index % bin != 0).Max(index => magnitudes[index]);
        return 20.0 * Math.Log10(Math.Max(worst, 1e-15) / fullScale);
    }

    private static double Centroid(float[] samples)
    {
        double[] magnitudes = AfWaveCoreTests.Magnitudes(samples);
        double weighted = 0.0;
        double total = 1e-12;
        for (int bin = 1; bin < magnitudes.Length; bin++)
        {
            weighted += bin * magnitudes[bin];
            total += magnitudes[bin];
        }

        return weighted / total * SampleRate / samples.Length;
    }

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(value => (double)value * value));
}
