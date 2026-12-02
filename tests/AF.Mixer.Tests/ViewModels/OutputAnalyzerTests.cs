using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Analysis;
using AF.Mixer.ViewModels.Settings;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Ausgangs-Analyse im Mixer.</summary>
public sealed class OutputAnalyzerTests
{
    private static float[] Sine(double frequency, double amplitude, int count = 4_096, double phase = 0.0)
        => [.. Enumerable.Range(0, count).Select(index => (float)(amplitude * Math.Sin(phase + (2.0 * Math.PI * frequency * index / 48_000.0))))];

    [Fact]
    public void StereoMeasures_Correlation_AndBalance()
    {
        float[] tone = Sine(440.0, 0.5);
        float[] inverted = [.. tone.Select(sample => -sample)];
        Assert.Equal(1.0, OutputAnalyzerViewModel.StereoMeasures(tone, tone).Correlation, 3);
        Assert.Equal(-1.0, OutputAnalyzerViewModel.StereoMeasures(tone, inverted).Correlation, 3);
        Assert.InRange(OutputAnalyzerViewModel.StereoMeasures(tone, Sine(440.0, 0.5, phase: Math.PI / 2)).Correlation, -0.05, 0.05);
        Assert.Equal(0.0, OutputAnalyzerViewModel.StereoMeasures(new float[64], new float[64]).Correlation);
        Assert.True(OutputAnalyzerViewModel.StereoMeasures(tone, new float[tone.Length]).Balance < -0.99);
        Assert.Equal(0.0, OutputAnalyzerViewModel.StereoMeasures(tone, tone).Balance, 6);
    }

    [Fact]
    public void Measure_FindsTheTone_InCurveBandsAndSpectrogram_AndHoldsTheScope()
    {
        AppSettings settings = new();
        OutputAnalyzerViewModel analyzer = new(new KeyEchoLocalization(), settings, () => { });
        float[] tone = Sine(1_000.0, 0.5);
        analyzer.Measure(tone, tone, tone, 48_000.0);
        Assert.InRange(analyzer.DominantFrequency, 900.0, 1_100.0);
        int loudestBand = Enumerable.Range(0, OutputAnalyzerViewModel.BandCount).MaxBy(band => analyzer.Bands[band]);
        Assert.Equal(1_000.0, OutputAnalyzerViewModel.BandCenter(loudestBand), 1);
        Assert.True(analyzer.Bands[loudestBand] > analyzer.Bands[2] + 0.3, $"bands {analyzer.Bands[loudestBand]} {analyzer.Bands[2]}");
        IReadOnlyList<double> newest = analyzer.SpectrogramColumn(OutputAnalyzerViewModel.SpectrogramColumnCount - 1);
        Assert.True(newest.Max() > 0.6, $"gram {newest.Max()}");
        Assert.Equal(0.0, analyzer.SpectrogramColumn(0).Max());

        // Oszilloskop: beginnt an einem steigenden Nulldurchgang; Mono-Signal = senkrechte Linie im Stereobild.
        Assert.True(analyzer.ScopeLeft[0] >= 0.0 && analyzer.ScopeLeft[0] < 0.1 && analyzer.ScopeLeft[3] > analyzer.ScopeLeft[0], $"scope {analyzer.ScopeLeft[0]} {analyzer.ScopeLeft[3]}");
        Assert.All(analyzer.StereoSide, side => Assert.Equal(0.0, side, 6));
        Assert.Equal(1.0, analyzer.Correlation, 3);

        // Spitzenhaltung: nach Stille fällt die Kurve, die Spitze bleibt länger.
        int peakIndex = Enumerable.Range(0, OutputAnalyzerViewModel.SpectrumPointCount).MaxBy(index => analyzer.Spectrum[index]);
        double before = analyzer.Spectrum[peakIndex];
        float[] silence = new float[4_096];
        for (int repeat = 0; repeat < 5; repeat++)
        {
            analyzer.Measure(silence, silence, silence, 48_000.0);
        }

        Assert.True(analyzer.Spectrum[peakIndex] < before - 0.1, $"fall {before} {analyzer.Spectrum[peakIndex]}");
        Assert.True(analyzer.SpectrumPeaks[peakIndex] > analyzer.Spectrum[peakIndex] + 0.1);
    }

    [Fact]
    public void Refresh_OnlyWhenVisible_ModeIsStored_AndIndexIgnoresMinusOne()
    {
        FakeAudioOutputService audio = new();
        using MainViewModel main = CreateMainViewModel(audio);
        OutputAnalyzerViewModel analyzer = main.OutputAnalyzer;
        PlaybackEngine engine = audio.Engine!;
        long frame = analyzer.Frame;
        analyzer.Refresh(engine.Master, 48_000.0, 1_000);
        Assert.Equal(frame, analyzer.Frame);
        analyzer.IsActive = true;
        analyzer.Refresh(engine.Master, 48_000.0, 2_000);
        Assert.Equal(frame + 1, analyzer.Frame);
        analyzer.Refresh(engine.Master, 48_000.0, 2_010);
        Assert.Equal(frame + 1, analyzer.Frame);
        Assert.Equal("Analyzer_ReadoutSilence", analyzer.ReadoutText);

        analyzer.ModeIndex = (int)OutputAnalyzerMode.Stereo;
        Assert.Equal((int)OutputAnalyzerMode.Stereo, main.AppSettings.OutputAnalyzerMode);
        analyzer.ModeIndex = -1;
        Assert.Equal(OutputAnalyzerMode.Stereo, analyzer.Mode);
        Assert.Same(analyzer.ModeNames, analyzer.ModeNames);
        Assert.Equal(6, analyzer.ModeNames.Count);

        analyzer.ToggleExpandedCommand.Execute(null);
        Assert.True(main.AppSettings.IsOutputAnalyzerCollapsed);
        long collapsedFrame = analyzer.Frame;
        analyzer.Refresh(engine.Master, 48_000.0, 5_000);
        Assert.Equal(collapsedFrame, analyzer.Frame);
    }

    [Fact]
    public void StereoTap_KeepsChannelsApart()
    {
        StereoSampleTap tap = new(64);
        tap.Write([1f, 2f, 3f], [-1f, -2f, -3f]);
        float[] left = new float[2];
        float[] right = new float[2];
        Assert.Equal(2, tap.CopyLatest(left, right));
        Assert.Equal([2f, 3f], left);
        Assert.Equal([-2f, -3f], right);
    }
}
