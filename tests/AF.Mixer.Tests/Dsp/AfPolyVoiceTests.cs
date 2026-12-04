using System.Diagnostics;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Poly;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Stimmen von AF Poly (Etappe P3): Unison bis 16, Poly-Glide, Panorama-Streuung, Binaural, Ebenen A und B.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfPolyVoiceTests
{
    private const double SampleRate = 48_000.0;

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += (double)sample * sample;
        }

        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }

    private static double Correlation(ReadOnlySpan<float> first, ReadOnlySpan<float> second)
    {
        double product = 0.0;
        double firstPower = 0.0;
        double secondPower = 0.0;
        for (int index = 0; index < first.Length; index++)
        {
            product += (double)first[index] * second[index];
            firstPower += (double)first[index] * first[index];
            secondPower += (double)second[index] * second[index];
        }

        return product / Math.Sqrt(Math.Max(firstPower * secondPower, 1e-30));
    }

    [Fact]
    public void Unison16_OnOneKey_StacksSixteenDetunedWideVoices_WithinTheCpuBudget()
    {
        PolyParameters parameters = PolyPresets.Default.CreateParameters();
        parameters.UnisonVoices = 16;
        parameters.UnisonDetuneCents = 20.0;
        parameters.UnisonWidth = 1.0;
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        AfPolyCoreTests.NoteOn(synthesizer, 48);
        (float[] left, float[] right) = AfPolyCoreTests.Render(synthesizer, 24_000);
        Assert.Equal(16, synthesizer.ActiveVoiceCount);
        double[] pans = [.. synthesizer.VoiceList.Where(voice => voice.IsActive).Select(voice => voice.Pan).Order()];
        Assert.InRange(pans[0], -1.0, -0.95);
        Assert.InRange(pans[^1], 0.95, 1.0);
        double correlation = Correlation(left.AsSpan(12_000), right.AsSpan(12_000));
        Console.WriteLine($"AF Poly unison 16: left/right correlation {correlation:F2}");
        Assert.True(correlation < 0.8);

        float[] blockLeft = new float[256];
        float[] blockRight = new float[256];
        double best = double.MaxValue;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            synthesizer.Reset();
            AfPolyCoreTests.NoteOn(synthesizer, 48);
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int offset = 0; offset < 48_000; offset += 256)
            {
                synthesizer.Render(blockLeft, blockRight);
            }

            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds);
        }

        Console.WriteLine($"AF Poly CPU, unison 16 on one key: {best * 100.0:F1} % of one core");
        Assert.True(best < 0.20 * CpuBudgetGroup.Factor, $"load {best * 100.0:F1} %");
    }

    [Fact]
    public void Unison_KeepsTheLevelAndReducesPolyphony()
    {
        double Level(int unison)
        {
            PolyParameters parameters = AfPolyCoreTests.Clean(cutoffHz: 3_000.0);
            parameters.UnisonVoices = unison;
            parameters.UnisonWidth = 0.0;
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
            AfPolyCoreTests.NoteOn(synthesizer, 57);
            return Rms(AfPolyCoreTests.Render(synthesizer, 48_000).Left.AsSpan(9_600));
        }

        double single = Level(1);
        double eight = Level(8);
        Console.WriteLine($"AF Poly unison level: 1 voice {20 * Math.Log10(single):F1} dB, 8 voices {20 * Math.Log10(eight):F1} dB");
        Assert.InRange(20.0 * Math.Log10(eight / single), -4.0, 4.0);

        PolyParameters four = AfPolyCoreTests.Clean();
        four.UnisonVoices = 4;
        PolySynthesizer poly = AfPolyCoreTests.Create(four.Normalize());
        foreach (int note in new[] { 48, 52, 55, 59, 62 })
        {
            AfPolyCoreTests.NoteOn(poly, note);
        }

        AfPolyCoreTests.Render(poly, 4_800);
        Assert.Equal(16, poly.ActiveVoiceCount);
        Assert.Equal(4, poly.VoiceList.Where(voice => voice.IsActive).Select(voice => voice.NoteNumber).Distinct().Count());
    }

    [Fact]
    public void PolyGlide_EachVoiceGlidesFromItsOwnPreviousNote()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(saw: 0.0, triangle: 1.0);
        parameters.VoiceCount = 8;
        parameters.GlideMilliseconds = 400.0;
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());

        // Alle acht Stimmen spielen zuerst A2 (110 Hz).
        for (int step = 0; step < 8; step++)
        {
            AfPolyCoreTests.NoteOn(synthesizer, 45);
            AfPolyCoreTests.Render(synthesizer, 960);
            AfPolyCoreTests.NoteOff(synthesizer, 45);
            AfPolyCoreTests.Render(synthesizer, 2_400);
        }

        // A3 gleitet nun von A2 hinauf.
        AfPolyCoreTests.NoteOn(synthesizer, 57);
        float[] output = AfPolyCoreTests.Render(synthesizer, 48_000).Left;
        double start = AfPolyCoreTests.MeasureFrequency(output, 0, 2_400);
        double end = AfPolyCoreTests.MeasureFrequency(output, 38_400, 9_600);
        Console.WriteLine($"AF Poly poly-glide: {start:F1} Hz at the start, {end:F1} Hz after 0.8 s");
        Assert.InRange(start, 108.0, 140.0);
        Assert.InRange(end, 219.0, 221.0);

        // Ohne Glide springt die Stimme.
        parameters.GlideMilliseconds = 0.0;
        synthesizer.LoadParameters(parameters.Normalize());
        AfPolyCoreTests.NoteOff(synthesizer, 57);
        AfPolyCoreTests.Render(synthesizer, 4_800);
        AfPolyCoreTests.NoteOn(synthesizer, 45);
        float[] jump = AfPolyCoreTests.Render(synthesizer, 9_600).Left;
        Assert.InRange(AfPolyCoreTests.MeasureFrequency(jump, 480, 4_800), 109.0, 111.0);
    }

    [Fact]
    public void Legato_GlidesWithoutRetriggering()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(saw: 0.0, triangle: 1.0);
        parameters.PlayMode = PolyphonicPlayMode.Legato;
        parameters.GlideMilliseconds = 200.0;
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        AfPolyCoreTests.NoteOn(synthesizer, 45);
        AfPolyCoreTests.Render(synthesizer, 9_600);
        AfPolyCoreTests.NoteOn(synthesizer, 57);
        float[] output = AfPolyCoreTests.Render(synthesizer, 48_000).Left;
        Assert.Equal(1, synthesizer.ActiveVoiceCount);
        Assert.InRange(AfPolyCoreTests.MeasureFrequency(output, 0, 960), 108.0, 160.0);
        Assert.InRange(AfPolyCoreTests.MeasureFrequency(output, 38_400, 9_600), 219.0, 221.0);

        // Mono schlägt jede Taste neu an – ohne Lücke (kein Ausblenden wie beim Stimmenklau).
        parameters.PlayMode = PolyphonicPlayMode.Mono;
        parameters.GlideMilliseconds = 0.0;
        PolySynthesizer mono = AfPolyCoreTests.Create(parameters.Normalize());
        AfPolyCoreTests.NoteOn(mono, 45);
        AfPolyCoreTests.Render(mono, 9_600);
        AfPolyCoreTests.NoteOn(mono, 57);
        float[] retrigger = AfPolyCoreTests.Render(mono, 960).Left;
        Assert.True(retrigger.Take(144).Max(MathF.Abs) > 0.05f, "gap after a mono retrigger");
        Assert.Equal(1, mono.ActiveVoiceCount);
    }

    [Fact]
    public void PanSpread_GivesEveryVoiceItsOwnPlace()
    {
        double[] Pans(double spread)
        {
            PolyParameters parameters = AfPolyCoreTests.Clean();
            parameters.PanSpread = spread;
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
            double[] balances = new double[8];
            for (int step = 0; step < balances.Length; step++)
            {
                AfPolyCoreTests.NoteOn(synthesizer, 60);
                (float[] left, float[] right) = AfPolyCoreTests.Render(synthesizer, 4_800);
                AfPolyCoreTests.NoteOff(synthesizer, 60);
                AfPolyCoreTests.Render(synthesizer, 4_800);
                double leftLevel = Rms(left.AsSpan(2_400));
                double rightLevel = Rms(right.AsSpan(2_400));
                balances[step] = (rightLevel - leftLevel) / (rightLevel + leftLevel);
            }

            return balances;
        }

        double[] centered = Pans(0.0);
        double[] spread = Pans(1.0);
        Assert.All(centered, balance => Assert.InRange(balance, -0.001, 0.001));
        Assert.True(spread.Max() - spread.Min() > 1.0, $"pan range {spread.Max() - spread.Min():F2}");
        Assert.Contains(spread, balance => balance < -0.3);
        Assert.Contains(spread, balance => balance > 0.3);
    }

    [Fact]
    public void Binaural_PlaysTwoVoicesPerNote_LeftAndRight_WithHalfThePolyphony()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(cutoffHz: 4_000.0);
        parameters.IsBinaural = true;
        parameters.Vintage = 1.0;
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        AfPolyCoreTests.NoteOn(synthesizer, 57);
        (float[] left, float[] right) = AfPolyCoreTests.Render(synthesizer, 24_000);
        Assert.Equal(2, synthesizer.ActiveVoiceCount);
        double[] sides = [.. synthesizer.VoiceList.Where(voice => voice.IsActive).Select(voice => voice.Pan).Order()];
        Assert.Equal([-1.0, 1.0], sides);

        // Jede Seite ist eine eigene Stimme mit eigener Streuung: links und rechts sind verschieden.
        Assert.True(Correlation(left.AsSpan(12_000), right.AsSpan(12_000)) < 0.9);

        for (int note = 60; note < 72; note++)
        {
            AfPolyCoreTests.NoteOn(synthesizer, note);
        }

        AfPolyCoreTests.Render(synthesizer, 4_800);
        Assert.Equal(16, synthesizer.ActiveVoiceCount);
        Assert.Equal(8, synthesizer.VoiceList.Where(voice => voice.IsActive).Select(voice => voice.NoteNumber).Distinct().Count());
    }

    [Fact]
    public void DualLayer_PlaysBothSoundsOnEveryKey_AndBalanceMixesThem()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean(saw: 0.0, triangle: 1.0);
        PolyParameters second = parameters.Clone();
        second.Oscillators[0].Octave = 1;
        parameters.LayerB = second;
        parameters.LayerMode = PolyLayerMode.Dual;
        (double Low, double High) Bands(double balance)
        {
            parameters.LayerBalance = balance;
            PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
            AfPolyCoreTests.NoteOn(synthesizer, 57);
            float[] output = AfPolyCoreTests.Render(synthesizer, 24_000 + 16_384).Left;
            Assert.Equal(2, synthesizer.ActiveVoiceCount);
            Assert.Single(synthesizer.VoiceList.Where(voice => voice.IsActive && voice.IsSecondLayer));
            double[] magnitudes = AfPolyCoreTests.Magnitudes(output.AsSpan(24_000, 16_384));
            int low = (int)Math.Round(220.0 * 16_384 / SampleRate);
            int high = (int)Math.Round(440.0 * 16_384 / SampleRate);
            return (magnitudes[(low - 2)..(low + 3)].Max(), magnitudes[(high - 2)..(high + 3)].Max());
        }

        (double Low, double High) both = Bands(0.0);
        (double Low, double High) onlyA = Bands(-1.0);
        (double Low, double High) onlyB = Bands(1.0);
        Assert.True(both.Low > 100.0 && both.High > 100.0);
        Assert.True(onlyA.High < onlyA.Low * 0.01, "layer B still audible at balance −1");
        Assert.True(onlyB.Low < onlyB.High * 0.01, "layer A still audible at balance +1");
    }

    [Fact]
    public void SplitLayer_PlaysBBelowTheSplitPoint()
    {
        PolyParameters parameters = AfPolyCoreTests.Clean();
        PolyParameters bass = parameters.Clone();
        bass.UnisonVoices = 2;
        parameters.LayerB = bass;
        parameters.LayerMode = PolyLayerMode.Split;
        parameters.SplitNote = 60;
        PolySynthesizer synthesizer = AfPolyCoreTests.Create(parameters.Normalize());
        AfPolyCoreTests.NoteOn(synthesizer, 48);
        AfPolyCoreTests.NoteOn(synthesizer, 72);
        AfPolyCoreTests.Render(synthesizer, 2_400);
        PolyVoice[] active = [.. synthesizer.VoiceList.Where(voice => voice.IsActive)];
        Assert.Equal(3, active.Length);
        Assert.All(active.Where(voice => voice.NoteNumber == 48), voice => Assert.True(voice.IsSecondLayer));
        Assert.All(active.Where(voice => voice.NoteNumber == 72), voice => Assert.False(voice.IsSecondLayer));
        Assert.Equal(2, active.Count(voice => voice.NoteNumber == 48));
    }

    [Fact]
    public void Layers_SurviveSaving()
    {
        PolyParameters sound = PolyPresets.Default.CreateParameters();
        sound.LayerB = PolyPresets.FindByIdentifier("poly.ju60-strings")!.CreateParameters();
        sound.LayerMode = PolyLayerMode.Split;
        sound.SplitNote = 55;
        sound.LayerBalance = 0.25;
        sound.UnisonVoices = 3;
        sound.IsBinaural = true;
        sound.PanSpread = 0.7;
        sound.GlideMilliseconds = 120.0;
        PolyParameters decoded = PolySerializer.TryDecode(PolySerializer.Encode(sound.Normalize()))!;
        Assert.Equal(PolyLayerMode.Split, decoded.LayerMode);
        Assert.Equal(55, decoded.SplitNote);
        Assert.Equal(0.25, decoded.LayerBalance);
        Assert.Equal(PolyModel.Ju60, decoded.LayerB!.Model);
        Assert.Null(decoded.LayerB.LayerB);
        Assert.Equal(3, decoded.UnisonVoices);
        Assert.True(decoded.IsBinaural);
        Assert.Equal(6, decoded.VoicesPerNote);
        Assert.False(PolySerializer.Encode(decoded).Contains("VoicesPerNote", StringComparison.Ordinal));

        // Ohne Klang B gibt es keine Ebenen.
        PolyParameters empty = new() { LayerMode = PolyLayerMode.Dual };
        Assert.Equal(PolyLayerMode.Off, empty.Normalize().LayerMode);
    }
}
