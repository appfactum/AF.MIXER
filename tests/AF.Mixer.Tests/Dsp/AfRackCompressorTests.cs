using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Rack;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Tests des Kompressors in AF.Rack: Kennlinie, Limit, Überkompression, VCA-Betrieb und Bypass.</summary>
public sealed class AfRackCompressorTests
{
    private const int SampleRate = 48_000;

    /// <summary>Die Ratio-Skala reicht von Aus über 4:1 und Limit bis −1/1.</summary>
    [Fact]
    public void RatioScale_GoesFromOffThroughLimitIntoOverCompression()
    {
        CultureInfo german = CultureInfo.GetCultureInfo("de-DE");
        Assert.Equal("Aus", RackCompressorProcessor.FormatRatio(0.0, german));
        Assert.Equal("4,0:1", RackCompressorProcessor.FormatRatio(0.25, german));
        Assert.Equal("Limit", RackCompressorProcessor.FormatRatio(0.5, german));
        Assert.Equal("−1/2", RackCompressorProcessor.FormatRatio(0.75, german));
        Assert.Equal("−1/1", RackCompressorProcessor.FormatRatio(1.0, german));
        Assert.Equal(0.0, RackCompressorProcessor.StaticReduction(-10.0, 0.0, 0.75));
        Assert.Equal(7.5, RackCompressorProcessor.StaticReduction(10.0, 0.0, 0.75), 6);
    }

    /// <summary>Limit: ein Sinus mit 5 V Spitze (+14 dBV) bleibt bei einer Schwelle von 0 dBV bei etwa 1 V.</summary>
    [Fact]
    public void Limit_HoldsTheLevelAtTheThreshold_AndReportsTheReduction()
    {
        (RackInstrument rack, RackCompressorProcessor compressor) = create(("ratio", 0.5), ("threshold", 0.0), ("attack", 1.0));
        double peak = renderPeak(rack, compressor, 1);

        Assert.InRange(peak, 0.8, 1.35);
        Assert.InRange(compressor.CurrentReductionDecibels, 12.0, 15.5);
        Assert.InRange(compressor.Outputs[0].Max(), 6.0, 7.8);
    }

    /// <summary>Überkompression −1/1: über der Schwelle wird lauter zu leiser.</summary>
    [Fact]
    public void OverCompression_MakesLouderSignalsQuieter()
    {
        (RackInstrument rack, RackCompressorProcessor compressor) = create(("ratio", 1.0), ("threshold", 0.0), ("attack", 1.0));
        Assert.True(renderPeak(rack, compressor, 1) < 0.4, "14 dB over the threshold ends 14 dB below it");
    }

    /// <summary>Gain auf Aus ist stumm; die Gain-CV öffnet wie ein VCA (10 V = 0 dB).</summary>
    [Fact]
    public void GainOff_IsSilent_AndTheGainCvOpensItLikeAVca()
    {
        (RackInstrument silent, RackCompressorProcessor muted) = create(("ratio", 0.0), ("gain", -30.0));
        Assert.Equal(0.0, renderPeak(silent, muted, 1));

        (RackInstrument opened, RackCompressorProcessor vca) = create(withGainCv: true, ("ratio", 0.0), ("gain", -30.0));
        Assert.InRange(renderPeak(opened, vca, 1), 4.8, 5.2);
    }

    /// <summary>Bypass reicht die Eingänge unverändert durch; R folgt L, wenn R frei ist.</summary>
    [Fact]
    public void Bypass_PassesTheInputThrough_AndRightFollowsLeft()
    {
        (RackInstrument rack, RackCompressorProcessor compressor) = create(("ratio", 0.5), ("threshold", -20.0), ("bypass", 1.0));
        Assert.InRange(renderPeak(rack, compressor, 1), 4.8, 5.2);
        Assert.Equal(compressor.Outputs[1], compressor.Outputs[2]);
    }

    // Rack: Dauerton (VCO-Sinus, 5 V Spitze) in den Kompressor; der Kompressor auf den Ausgang. Optional eine feste Gain-CV von 10 V.
    private static (RackInstrument Rack, RackCompressorProcessor Compressor) create(params (string Name, double Value)[] values) => create(false, values);

    private static (RackInstrument Rack, RackCompressorProcessor Compressor) create(bool withGainCv, params (string Name, double Value)[] values)
    {
        RackPatchBuilder builder = new();
        builder.Add(RackModuleCatalog.MidiType, 0, 0);
        int vco = builder.Add("vco", 0, 8);
        int compressorId = builder.Add("compressor", 1, 0, values);
        int output = builder.Add(RackModuleCatalog.OutputType, 0, 24);
        builder.Cable(vco, "sine", compressorId, "left").Cable(compressorId, "leftOut", output, "left");
        if (withGainCv)
        {
            int constant = builder.Add("attenuator", 0, 30, ("a", 1.0), ("b", 0.0));
            builder.Cable(constant, "a", compressorId, "gain");
        }

        RackInstrument rack = new(builder.Build());
        rack.Prepare(SampleRate, 512);
        return (rack, (RackCompressorProcessor)rack.FindProcessor(compressorId)!);
    }

    // Rendert 0,3 s und liefert die Spitze eines Ausgangs (0 = Env, 1 = L, 2 = R) über die letzten zwei Perioden.
    private static double renderPeak(RackInstrument rack, RackCompressorProcessor compressor, int outputIndex)
    {
        float[] left = new float[512];
        float[] right = new float[512];
        for (int offset = 0; offset < SampleRate / 4; offset += 512)
        {
            rack.Render(left, right);
        }

        // In Blöcken zu 16 Rahmen (ein interner Block), damit jeder Block gesehen wird.
        double peak = 0.0;
        for (int offset = 0; offset < 400; offset += 16)
        {
            rack.Render(left.AsSpan(0, 16), right.AsSpan(0, 16));
            peak = Math.Max(peak, outputIndex == 0 ? compressor.Outputs[0].Max() : compressor.Outputs[outputIndex].Max(Math.Abs));
        }

        return peak;
    }
}
