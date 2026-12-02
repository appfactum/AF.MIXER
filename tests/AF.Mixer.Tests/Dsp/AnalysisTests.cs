using AF.Mixer.Dsp.Analysis;

namespace AF.Mixer.Tests.Dsp;

public sealed class AnalysisTests
{
    private const double SampleRate = 48_000;

    [Fact]
    public void LoudnessMeter_FullScaleSineAt1kHz_ReadsAboutMinus3Lufs()
    {
        // Referenz nach ITU-R BS.1770: Sinus 1 kHz mit 0 dBFS auf einem Kanal ≈ −3,01 LUFS (auf beiden ≈ 0 LUFS).
        LoudnessMeter loudnessMeter = new();
        loudnessMeter.Prepare(SampleRate);
        float[] left = new float[480];
        float[] right = new float[480];
        long sampleIndex = 0;
        for (int blockIndex = 0; blockIndex < 400; blockIndex++)
        {
            for (int frameIndex = 0; frameIndex < left.Length; frameIndex++, sampleIndex++)
            {
                float sampleValue = (float)Math.Sin(2.0 * Math.PI * 1_000.0 * sampleIndex / SampleRate);
                left[frameIndex] = sampleValue;
                right[frameIndex] = 0f;
            }

            loudnessMeter.Process(left, right);
        }

        Assert.InRange(loudnessMeter.IntegratedLufs, -3.3, -2.7);
        Assert.InRange(loudnessMeter.ShortTermLufs, -3.3, -2.7);
        Assert.InRange(loudnessMeter.MaximumTruePeakDecibels, -0.5, 0.8);
    }

    [Fact]
    public void LoudnessMeter_PolarityInvertedChannels_ShowNegativeCorrelation()
    {
        LoudnessMeter loudnessMeter = new();
        loudnessMeter.Prepare(SampleRate);
        float[] left = new float[480];
        float[] right = new float[480];
        long sampleIndex = 0;
        for (int blockIndex = 0; blockIndex < 100; blockIndex++)
        {
            for (int frameIndex = 0; frameIndex < left.Length; frameIndex++, sampleIndex++)
            {
                float sampleValue = 0.5f * (float)Math.Sin(2.0 * Math.PI * 440.0 * sampleIndex / SampleRate);
                left[frameIndex] = sampleValue;
                right[frameIndex] = -sampleValue;
            }

            loudnessMeter.Process(left, right);
        }

        Assert.True(loudnessMeter.Correlation < -0.9);
    }

    [Fact]
    public void LoudnessMeter_Silence_ReportsSilenceFloor()
    {
        LoudnessMeter loudnessMeter = new();
        loudnessMeter.Prepare(SampleRate);
        float[] silence = new float[4_800];
        for (int blockIndex = 0; blockIndex < 10; blockIndex++)
        {
            loudnessMeter.Process(silence, silence);
        }

        Assert.Equal(LoudnessMeter.SilenceLufs, loudnessMeter.IntegratedLufs);
    }

    [Fact]
    public void SpectrumAnalyzer_FindsPeakAtSineFrequency()
    {
        SampleTap sampleTap = new(8_192);
        float[] block = new float[4_096];
        for (int frameIndex = 0; frameIndex < block.Length; frameIndex++)
        {
            block[frameIndex] = 0.5f * (float)Math.Sin(2.0 * Math.PI * 2_000.0 * frameIndex / SampleRate);
        }

        sampleTap.Write(block, block);
        double[] frequencies = [100, 500, 2_000, 8_000];
        double[] levels = new double[frequencies.Length];
        SpectrumAnalyzer analyzer = new(4_096);
        analyzer.Analyze(sampleTap, SampleRate, frequencies, levels);

        Assert.True(levels[2] > levels[0] + 30);
        Assert.True(levels[2] > levels[3] + 30);
    }
}
