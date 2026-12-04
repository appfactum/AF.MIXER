using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Modelle von AF Poly (Etappe P2): JP-8 mit OTA 12/24 dB und Cross-Mod, OB-X mit SEM, Poly-Mod, Hüllkurvenform.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfPolyModelTests
{
    private const double SampleRate = 48_000.0;
    private const int AnalysisSize = 16_384;

    private static PolyParameters NoiseThrough(PolyFilterType type, double cutoffHz, double resonance = 0.0, double mode = 0.0)
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(cutoffHz: cutoffHz, resonance: resonance);
        parameters.FilterType = type;
        parameters.FilterMode = mode;
        parameters.Oscillators[0].Level = 0.0;
        parameters.NoiseLevel = 1.0;
        return parameters.Normalize();
    }

    // Mittleres Betragsspektrum (Hann, 8 Fenster) in dB.
    private static double[] AveragedSpectrumDb(float[] samples, int start)
    {
        const int size = 4_096;
        double[] power = new double[size / 2];
        for (int window = 0; window < 8; window++)
        {
            float[] frame = new float[size];
            for (int index = 0; index < size; index++)
            {
                double hann = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / size));
                frame[index] = (float)(samples[start + (window * size) + index] * hann);
            }

            double[] magnitudes = AfPolyCoreTests.Magnitudes(frame);
            for (int bin = 0; bin < power.Length; bin++)
            {
                power[bin] += magnitudes[bin] * magnitudes[bin];
            }
        }

        return [.. power.Select(value => 10.0 * Math.Log10(Math.Max(value / 8.0, 1e-24)))];
    }

    private static double BandLevel(double[] spectrumDb, double frequencyHz)
    {
        int center = (int)Math.Round(frequencyHz * 4_096 / SampleRate);
        double sum = 0.0;
        for (int bin = center - 2; bin <= center + 2; bin++)
        {
            sum += Math.Pow(10.0, spectrumDb[bin] / 10.0);
        }

        return 10.0 * Math.Log10(sum / 5.0);
    }

    private static float[] RenderNote(PolyParameters parameters, int note, int frames, bool isExport = false)
    {
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize(), isExport);
        AfPolyCoreTests.NoteOn(synthesizer, note);
        return AfPolyCoreTests.Render(synthesizer, frames).Left;
    }

    [Fact]
    public void Ota12_FallsAtTwelveDecibels_Ota24AtTwentyFour()
    {
        double Slope(PolyFilterType type)
        {
            double[] spectrum = AveragedSpectrumDb(RenderNote(NoiseThrough(type, 1_000.0), 60, 4_800 + (8 * 4_096)), 4_800);
            return BandLevel(spectrum, 250.0) - BandLevel(spectrum, 8_000.0);
        }

        double twelve = Slope(PolyFilterType.Ota12);
        double twentyFour = Slope(PolyFilterType.Ota24);
        Console.WriteLine($"AF Poly filter slope 250 Hz → 8 kHz (3 octaves above 1 kHz): OTA 12 {twelve:F1} dB, OTA 24 {twentyFour:F1} dB");
        Assert.InRange(twelve, 30.0, 46.0);
        Assert.InRange(twentyFour, 62.0, 84.0);
    }

    [Fact]
    public void Ota12_SelfOscillatesInTune()
    {
        double worst = 0.0;
        foreach (double cutoff in new[] { 160.0, 640.0, 2_560.0 })
        {
            PolyParameters parameters = NoiseThrough(PolyFilterType.Ota12, cutoff, resonance: 1.0);
            parameters.NoiseLevel = 0.02;
            float[] output = RenderNote(parameters, 60, 72_000);
            double measured = AfPolyCoreTests.MeasureFrequency(output, 24_000, 48_000);
            worst = Math.Max(worst, Math.Abs(1_200.0 * Math.Log2(measured / cutoff)));
        }

        Assert.True(worst <= 5.0, $"worst deviation {worst:F1} cent");
    }

    [Fact]
    public void Sem_ModesGiveLowBandHighAndNotch()
    {
        (double Low, double Middle, double High) Levels(double mode)
        {
            double[] spectrum = AveragedSpectrumDb(RenderNote(NoiseThrough(PolyFilterType.Sem, 1_000.0, resonance: 0.3, mode: mode), 60, 4_800 + (8 * 4_096)), 4_800);
            return (BandLevel(spectrum, 125.0), BandLevel(spectrum, 1_000.0), BandLevel(spectrum, 8_000.0));
        }

        (double Low, double Middle, double High) lowPass = Levels(0.0);
        (double Low, double Middle, double High) bandPass = Levels(1.0);
        (double Low, double Middle, double High) highPass = Levels(2.0);
        (double Low, double Middle, double High) notch = Levels(3.0);
        Console.WriteLine($"AF Poly SEM 125 Hz / 1 kHz / 8 kHz: LP {lowPass}, BP {bandPass}, HP {highPass}, notch {notch}");
        Assert.True(lowPass.Low - lowPass.High > 30.0);
        Assert.True(bandPass.Middle - bandPass.Low > 12.0 && bandPass.Middle - bandPass.High > 12.0);
        Assert.True(highPass.High - highPass.Low > 30.0);
        Assert.True(notch.Low - notch.Middle > 15.0 && notch.High - notch.Middle > 15.0);
    }

    [Fact]
    public void CrossMod_AddsSidebandsOutsideTheHarmonicSeries()
    {
        double Inharmonic(double crossMod)
        {
            PolyParameters parameters = AfPolyCoreTests.Clean(saw: 0.0, triangle: 1.0);
            parameters.CrossModAmount = crossMod;
            parameters.Oscillators[1].Semitones = 7;
            parameters.Oscillators[1].FineCents = 13.0;
            float[] output = RenderNote(parameters, 57, 24_000 + AnalysisSize);
            double[] magnitudes = AfPolyCoreTests.Magnitudes(output.AsSpan(24_000, AnalysisSize));
            double fundamental = 220.0 * AnalysisSize / SampleRate;
            double total = 0.0;
            double outside = 0.0;
            for (int bin = 4; bin < magnitudes.Length / 2; bin++)
            {
                double power = magnitudes[bin] * magnitudes[bin];
                total += power;
                double harmonic = bin / fundamental;
                if (Math.Abs(harmonic - Math.Round(harmonic)) * fundamental > 6.0)
                {
                    outside += power;
                }
            }

            return outside / total;
        }

        double without = Inharmonic(0.0);
        double with = Inharmonic(0.6);
        Console.WriteLine($"AF Poly cross-mod: inharmonic share {without:P3} without, {with:P1} with");
        Assert.True(without < 0.01);
        Assert.True(with > 0.2);
    }

    [Fact]
    public void PolyMod_FilterEnvelopeSweepsTheFirstOscillator()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(saw: 0.0, triangle: 1.0);
        parameters.PolyModFilterEnvelope = 0.5;
        parameters.PolyModToPitch = true;
        parameters.FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 600.0, SustainLevel = 0.0, ReleaseMilliseconds = 50.0, Curve = 1.0 };
        float[] output = RenderNote(parameters, 45, 57_600);
        double early = AfPolyCoreTests.MeasureFrequency(output, 240, 960);
        double late = AfPolyCoreTests.MeasureFrequency(output, 43_200, 9_600);
        Console.WriteLine($"AF Poly poly-mod envelope → pitch: {early:F0} Hz at the start, {late:F1} Hz after the decay");
        Assert.InRange(late, 109.0, 111.0);
        Assert.True(early > late * 3.0, $"early {early:F0} Hz");
    }

    [Fact]
    public void PolyMod_EnvelopeToPulseWidth_BringsBackTheEvenHarmonics()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(saw: 0.0);
        parameters.Oscillators[0].Pulse = 1.0;
        parameters.Oscillators[0].PulseWidth = 0.5;
        parameters.PolyModFilterEnvelope = 0.8;
        parameters.PolyModToPulseWidth = true;
        parameters.FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 10.0, SustainLevel = 1.0, ReleaseMilliseconds = 50.0 };
        // 375 Hz liegt genau auf Bin 128: Obertöne auf ganzen Bins.
        const int fundamentalBin = 128;
        double exactNote = 69.0 + (12.0 * Math.Log2(fundamentalBin * SampleRate / AnalysisSize / 440.0));
        parameters.Oscillators[0].FineCents = (exactNote - 66.0) * 100.0;
        double SecondHarmonic(PolyParameters sound)
        {
            float[] output = RenderNote(sound, 66, 24_000 + AnalysisSize);
            double[] magnitudes = AfPolyCoreTests.Magnitudes(output.AsSpan(24_000, AnalysisSize));
            return magnitudes[2 * fundamentalBin] / magnitudes[fundamentalBin];
        }

        PolyParameters square = parameters.Clone();
        square.PolyModToPulseWidth = false;
        double withoutModulation = SecondHarmonic(square);
        double withModulation = SecondHarmonic(parameters);
        Console.WriteLine($"AF Poly poly-mod → pulse width: 2nd harmonic {withoutModulation:F4} without, {withModulation:F3} with");
        Assert.True(withoutModulation < 0.02);
        Assert.True(withModulation > 0.3);
    }

    [Fact]
    public void PolyMod_OscillatorToFilter_OpensTheFilterAtAudioRate()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(cutoffHz: 400.0, resonance: 0.4);
        parameters.Oscillators[1].Level = 0.0;
        parameters.Oscillators[1].Semitones = 5;
        double High(PolyParameters sound)
        {
            float[] output = RenderNote(sound, 48, 4_800 + (8 * 4_096));
            double[] spectrum = AveragedSpectrumDb(output, 4_800);
            return BandLevel(spectrum, 3_000.0);
        }

        PolyParameters modulated = parameters.Clone();
        modulated.PolyModOscillator = 0.8;
        modulated.PolyModToFilter = true;
        double plain = High(parameters);
        double withModulation = High(modulated);
        Console.WriteLine($"AF Poly poly-mod osc 2 → filter: 3 kHz band {plain:F1} dB without, {withModulation:F1} dB with");
        Assert.True(withModulation > plain + 10.0);
    }

    [Fact]
    public void EnvelopeCurves_DifferPerModel()
    {
        double LevelAfter100Milliseconds(PolyModel model)
        {
            PolyParameters parameters = PolyModels.Apply(AfPolyCoreTests.Clean(saw: 0.0, triangle: 1.0), model);
            parameters.Oscillators[0].Level = 1.0;
            parameters.Oscillators[0].Saw = 0.0;
            parameters.Oscillators[0].Triangle = 1.0;
            parameters.Oscillators[1].Level = 0.0;
            parameters.SubLevel = 0.0;
            parameters.HighPassHz = 10.0;
            parameters.FilterType = PolyFilterType.Curtis;
            parameters.FilterCutoffHz = 20_000.0;
            parameters.Vintage = 0.0;
            EnvelopeSettings envelope = parameters.AmplitudeEnvelope;
            envelope.AttackMilliseconds = 1.0;
            envelope.DecayMilliseconds = 400.0;
            envelope.SustainLevel = 0.0;
            float[] output = RenderNote(parameters, 69, 9_600);
            double peak = output.Take(1_200).Max(MathF.Abs);
            double later = output.Skip(4_560).Take(240).Max(MathF.Abs);
            return later / peak;
        }

        double p5 = LevelAfter100Milliseconds(PolyModel.P5);
        double jp8 = LevelAfter100Milliseconds(PolyModel.Jp8);
        double obx = LevelAfter100Milliseconds(PolyModel.Obx);
        double ju60 = LevelAfter100Milliseconds(PolyModel.Ju60);
        Console.WriteLine($"AF Poly level 100 ms into a 400 ms decay: OB-X {obx:F2}, P-5 {p5:F2}, JU-60 {ju60:F2}, JP-8 {jp8:F2}");
        Assert.True(obx > p5 && p5 > ju60 && ju60 > jp8, "envelope curves are not ordered by model");
        Assert.True(obx - jp8 > 0.1);
    }

    [Fact]
    public void Models_Jp8AndObx_SetTheirSchool()
    {
        PolyParameters jupiter = PolyModels.Apply(new PolyParameters(), PolyModel.Jp8);
        Assert.Equal(PolyFilterType.Ota24, jupiter.FilterType);
        Assert.Equal(PolyOscillatorModel.Vco, jupiter.OscillatorModel);
        Assert.True(jupiter.Oscillators[1].Level > 0.0);
        Assert.Equal(PolyModels.EnvelopeCurve(PolyModel.Jp8), jupiter.FilterEnvelope.Curve);

        jupiter.FilterType = PolyFilterType.Ota12;
        Assert.Equal(PolyFilterType.Ota12, PolyModels.Apply(jupiter, PolyModel.Jp8).FilterType);

        PolyParameters oberheim = PolyModels.Apply(jupiter, PolyModel.Obx);
        Assert.Equal(PolyFilterType.Sem, oberheim.FilterType);
        Assert.Equal(0.0, oberheim.CrossModAmount);
        Assert.Equal(PolyModels.EnvelopeCurve(PolyModel.Obx), oberheim.AmplitudeEnvelope.Curve);
        Assert.Equal(4, PolyModels.All.Count);
        Assert.All(PolyModels.All, model => Assert.False(string.IsNullOrEmpty(PolyModels.Inspiration(model).German)));
    }

    [Fact]
    public void SixteenVoicesWithAudioRatePolyMod_StayWithinTheCpuBudget()
    {
        PolyParameters parameters = PolyPresets.Default.CreateParameters();
        parameters.CrossModAmount = 0.3;
        parameters.PolyModOscillator = 0.5;
        parameters.PolyModFilterEnvelope = 0.3;
        parameters.PolyModToPitch = true;
        parameters.PolyModToPulseWidth = true;
        parameters.PolyModToFilter = true;
        parameters.Oscillators[0].Pulse = 0.5;
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        float[] left = new float[256];
        float[] right = new float[256];
        double best = double.MaxValue;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            synthesizer.Reset();
            for (int note = 40; note < 88; note += 3)
            {
                AfPolyCoreTests.NoteOn(synthesizer, note);
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int offset = 0; offset < 48_000; offset += 256)
            {
                synthesizer.Render(left, right);
            }

            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds);
        }

        Console.WriteLine($"AF Poly CPU with audio-rate poly-mod on pitch, pulse width and filter: {best * 100.0:F1} % of one core");
        Assert.True(best < 0.20 * CpuBudgetGroup.Factor, $"load {best * 100.0:F1} %");
    }
}
