using AF.Mixer.Dsp.Effects;
using static AF.Mixer.ViewModels.Devices.DisplayMath;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Kompressor: links die Kennlinie (Eingang → Ausgang), rechts der Verlauf mit Pegelreduktion.</summary>
internal sealed class CompressorDisplay : EffectDisplay
{
    private const double Box = 144.0;
    private const double HistoryLeft = 160.0;

    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double threshold = context.Value("threshold");
        double ratio = context.Value("ratio");
        double knee = context.Value("knee");
        double makeup = context.Value("makeup");
        double mix = context.Value("mix") / 100.0;
        for (int decibels = -48; decibels < 0; decibels += 12)
        {
            scene.VerticalLine(X(decibels), Top, Top + Box);
            scene.HorizontalLine(Y(decibels), Left, Left + Box);
        }

        scene.Line([(X(-60), Y(-60)), (X(0), Y(0))], DisplayInk.Secondary, 1.0, isDashed: true, opacity: 0.5);
        scene.VerticalLine(X(threshold), Top, Top + Box, DisplayInk.Accent, 1.0, isDashed: true, opacity: 0.6);
        scene.Line(Enumerable.Range(0, 121).Select(index => -60.0 + (index * 0.5)).Select(level => (X(level), Y(Output(level, threshold, ratio, knee, makeup, mix)))), DisplayInk.Curve, 2.0);
        scene.Label(context.Format("threshold") + " · " + context.Format("ratio"), Left + 4, Top + 13);
        scene.Label(context.Text("Input →", "Eingang →"), Left + 4, Top + Box - 5, isValue: false);

        // Verlauf: grau der Eingang, blau der Ausgang, orange von oben die Pegelreduktion.
        EffectLiveState live = context.Live;
        scene.Rectangle(HistoryLeft, Top, Right - HistoryLeft, Box, DisplayInk.Panel, 0.35, 4.0);
        scene.HorizontalLine(Y(threshold), HistoryLeft, Right, DisplayInk.Accent, 1.0, isDashed: true, opacity: 0.6);
        if (live.HasMeasurements)
        {
            double[] xs = HistoryX(EffectLiveState.HistoryLength, HistoryLeft + 2, Right - 2);
            IReadOnlyList<double> input = live.InputHistory;
            IReadOnlyList<double> output = live.OutputHistory;
            IReadOnlyList<double> reduction = live.ReductionHistory;
            scene.Area(xs.Select((x, index) => (x, Y(input[index]))), Top + Box, DisplayInk.Secondary, 0.25);
            scene.Line(xs.Select((x, index) => (x, Y(output[index]))), DisplayInk.Curve, 1.4);
            List<(double X, double Y)> reductionPoints = [.. xs.Select((x, index) => (x, Top + (Math.Min(reduction[index], 24.0) / 24.0 * Box * 0.5)))];
            scene.Area(reductionPoints, Top, DisplayInk.Reduction, 0.3);
            scene.Line(reductionPoints, DisplayInk.Reduction, 1.4);
            if (live.InputDecibels > -60.0)
            {
                scene.Dot(X(live.InputDecibels), Y(Output(live.InputDecibels, threshold, ratio, knee, makeup, mix)));
            }

            scene.Label(context.Number(-live.ReductionDecibels, "0.0") + " dB", Right - 4, Top + Box - 5, DisplayInk.ReductionText, DisplayAnchor.End, hasBackdrop: true);
        }
        else
        {
            scene.Label(context.Text("Play", "Abspielen"), (HistoryLeft + Right) / 2.0, Top + 74, DisplayInk.Secondary, DisplayAnchor.Middle, isValue: false);
        }

        scene.Handle("threshold", X(threshold), Y(Output(threshold, threshold, ratio, knee, makeup, mix)), DisplayDragAxes.Horizontal);
        scene.Handle("ratio", X(0), Y(Output(0.0, threshold, ratio, knee, makeup, mix)), DisplayDragAxes.Vertical, 4.5);
        return scene.Build(context.Text("Compressor: threshold ", "Kompressor: Schwelle ") + context.Format("threshold") + ", " + context.Text("ratio ", "Verhältnis ")
            + context.Format("ratio") + (live.HasMeasurements ? ", " + context.Text("gain reduction ", "Pegelreduktion ") + context.Number(live.ReductionDecibels, "0.0") + " dB" : string.Empty));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        double threshold = context.Value("threshold");
        switch (handle)
        {
            case "threshold":
                return new Dictionary<string, double> { ["threshold"] = context.Clamp("threshold", ToDecibels(x - Left)) };
            case "ratio":
                // Ausgang bei 0 dB Eingang: −Reduktion + Aufholen → Steigung über der Schwelle.
                double outputAtZero = Math.Min(0.0, -(y - Top) / Box * 60.0);
                double reduction = context.Value("makeup") - outputAtZero;
                if (threshold > -1.0)
                {
                    return new Dictionary<string, double>();
                }

                double slope = Math.Clamp(reduction / -threshold, 0.0, 0.99);
                return new Dictionary<string, double> { ["ratio"] = context.Clamp("ratio", 1.0 / (1.0 - slope)) };
            default:
                return new Dictionary<string, double>();
        }
    }

    public override IReadOnlyList<string> ParametersOf(string handle) => handle == "ratio" ? ["ratio"] : ["threshold"];

    private static double X(double decibels) => Left + ((Math.Clamp(decibels, -60.0, 0.0) + 60.0) / 60.0 * Box);

    private static double Y(double decibels) => Top + (-Math.Clamp(decibels, -60.0, 0.0) / 60.0 * Box);

    private static double ToDecibels(double offset) => (offset / Box * 60.0) - 60.0;

    private static double Output(double level, double threshold, double ratio, double knee, double makeup, double mix)
    {
        double wetGain = Math.Pow(10.0, (makeup - CompressorEffect.GainReduction(level, threshold, ratio, knee)) / 20.0);
        return level + (20.0 * Math.Log10(Math.Max(1e-6, (mix * wetGain) + (1.0 - mix))));
    }
}

/// <summary>Gate: Pegelverlauf, offene Stellen hinterlegt, Schwelle als Griff.</summary>
internal sealed class GateDisplay : EffectDisplay
{
    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double threshold = context.Value("threshold");
        double range = context.Value("range");
        foreach (double decibels in new[] { -20.0, -40.0, -60.0 })
        {
            scene.HorizontalLine(Y(decibels), Left, Right);
        }

        EffectLiveState live = context.Live;
        if (live.HasMeasurements)
        {
            double[] xs = HistoryX(EffectLiveState.HistoryLength, Left, Right);
            IReadOnlyList<bool> open = live.OpenHistory;
            for (int start = 0; start < open.Count; start++)
            {
                if (!open[start])
                {
                    continue;
                }

                int end = start;
                while (end + 1 < open.Count && open[end + 1])
                {
                    end++;
                }

                scene.Rectangle(xs[start], Top, Math.Max(2.0, xs[end] - xs[start]), Bottom - Top, DisplayInk.Fill, 0.1);
                start = end;
            }

            IReadOnlyList<double> input = live.InputHistory;
            IReadOnlyList<double> output = live.OutputHistory;
            scene.Area(xs.Select((x, index) => (x, Y(input[index]))), Bottom, DisplayInk.Secondary, 0.25);
            scene.Line(xs.Select((x, index) => (x, Y(output[index]))), DisplayInk.Curve, 1.4);
            if (open.Any(isOpen => isOpen))
            {
                scene.Label(context.Text("open", "offen"), Left + 4, Top + 13, DisplayInk.Curve, isValue: false, hasBackdrop: true);
            }
        }
        else
        {
            IdleHint(scene, context, (Left + Right) / 2.0, Y(-70.0));
        }

        scene.HorizontalLine(Y(threshold), Left, Right, DisplayInk.Accent, 1.0, isDashed: true, opacity: 0.8);
        scene.Label(context.Text("Threshold ", "Schwelle ") + context.Format("threshold"), Left + 22, Math.Min(Bottom - 20, Y(threshold) + 16), hasBackdrop: true);
        scene.Label(context.Text("Range ", "Bereich ") + context.Format("range"), Right - 4, Bottom - 5, anchor: DisplayAnchor.End, hasBackdrop: true);
        scene.Handle("threshold", Left + 10, Y(threshold), DisplayDragAxes.Vertical);
        return scene.Build(context.Text("Gate: opens above ", "Gate: öffnet über ") + context.Format("threshold") + context.Text(", otherwise ", ", sonst ")
            + context.Number(range, "0") + context.Text(" dB quieter", " dB leiser"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
        => handle == "threshold" ? new Dictionary<string, double> { ["threshold"] = context.Clamp("threshold", -(y - Top) / (Bottom - Top) * 80.0) } : new Dictionary<string, double>();

    public override IReadOnlyList<string> ParametersOf(string handle) => ["threshold"];

    private static double Y(double decibels) => Top + (-Math.Clamp(decibels, -80.0, 0.0) / 80.0 * (Bottom - Top));
}

/// <summary>Limiter: oben ein Streifen mit der Pegelreduktion, darunter der Verlauf bis zur Obergrenze.</summary>
internal sealed class LimiterDisplay : EffectDisplay
{
    private const double StripBottom = 30.0;
    private const double ZeroY = 40.0;

    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double gain = context.Value("inputGain");
        double ceiling = context.Value("ceiling");
        scene.HorizontalLine(StripBottom, Left, Right);
        foreach (double decibels in new[] { -6.0, -12.0, -18.0 })
        {
            scene.HorizontalLine(Y(decibels), Left, Right);
            scene.Label(context.Number(decibels, "0"), Right - 2, Y(decibels) - 2, anchor: DisplayAnchor.End);
        }

        EffectLiveState live = context.Live;
        if (live.HasMeasurements)
        {
            double[] xs = HistoryX(EffectLiveState.HistoryLength, Left, Right);
            IReadOnlyList<double> input = live.InputHistory;
            IReadOnlyList<double> output = live.OutputHistory;
            IReadOnlyList<double> reduction = live.ReductionHistory;
            scene.Area(xs.Select((x, index) => (x, Math.Max(StripBottom + 4, Y(input[index] + gain)))), Bottom, DisplayInk.Secondary, 0.25);
            scene.Line(xs.Select((x, index) => (x, Y(output[index]))), DisplayInk.Curve, 1.4);
            List<(double X, double Y)> reductionPoints = [.. xs.Select((x, index) => (x, Top + (Math.Min(reduction[index], 12.0) / 12.0 * (StripBottom - Top - 2))))];
            scene.Area(reductionPoints, Top, DisplayInk.Reduction, 0.3);
            scene.Line(reductionPoints, DisplayInk.Reduction, 1.4);
            scene.Label(context.Number(-reduction.Skip(reduction.Count - 20).Max(), "0.0") + " dB", Right - 4, Top + 15, DisplayInk.ReductionText, DisplayAnchor.End, hasBackdrop: true);
        }
        else
        {
            IdleHint(scene, context, (Left + Right) / 2.0, Y(-12.0) + 4);
        }

        scene.HorizontalLine(Y(ceiling), Left, Right, DisplayInk.Accent, 1.0, isDashed: true, opacity: 0.9);
        scene.Label(context.Format("inputGain") + " → " + context.Text("ceiling ", "Obergrenze ") + context.Format("ceiling"), Left + 4, Bottom - 5, hasBackdrop: true);
        scene.Handle("ceiling", Right - 40, Y(ceiling), DisplayDragAxes.Vertical);
        return scene.Build(context.Text("Limiter: ", "Limiter: ") + context.Format("inputGain") + context.Text(" louder, never above ", " lauter, nie über ") + context.Format("ceiling"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
        => handle == "ceiling" ? new Dictionary<string, double> { ["ceiling"] = context.Clamp("ceiling", -(y - ZeroY) / (Bottom - ZeroY) * 24.0) } : new Dictionary<string, double>();

    public override IReadOnlyList<string> ParametersOf(string handle) => ["ceiling"];

    private static double Y(double decibels) => ZeroY + (-Math.Clamp(decibels, -24.0, 0.0) / 24.0 * (Bottom - ZeroY));
}

/// <summary>De-Esser: Spektrum mit dem Bereich der S-Laute, Frequenz und Schwelle als Griff.</summary>
internal sealed class DeEsserDisplay : EffectDisplay
{
    private const double LowestHz = 500.0;
    private const double HighestHz = 20_000.0;

    public override bool IsLive => true;

    public override bool UsesSpectrum => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double frequency = context.Value("frequency");
        double threshold = context.Value("threshold");
        foreach ((double gridHz, string text) in new[] { (1_000.0, "1 k"), (2_000.0, "2 k"), (5_000.0, "5 k"), (10_000.0, "10 k") })
        {
            scene.VerticalLine(Fx(gridHz), Top, Bottom);
            scene.Label(text, Fx(gridHz) + 3, Bottom - 3);
        }

        double bandLeft = Fx(frequency / Math.Sqrt(2.0));
        double bandRight = Fx(frequency * Math.Sqrt(2.0));
        scene.Rectangle(bandLeft, Top, bandRight - bandLeft, Bottom - Top, DisplayInk.Fill, 0.12);
        EffectLiveState live = context.Live;
        if (live.Spectrum.Count > 1)
        {
            Spectrum(scene, live.Spectrum, Top, Bottom, 0.25, LowestHz, HighestHz);
            IReadOnlyList<double> frequencies = EffectViewModel.CurveFrequencies;
            List<(double X, double Y)> after = [];
            for (int index = 0; index < frequencies.Count && index < live.Spectrum.Count; index++)
            {
                if (frequencies[index] >= LowestHz)
                {
                    double dip = live.ReductionDecibels * Math.Exp(-Math.Pow(Math.Log2(frequencies[index] / frequency) / 0.45, 2.0));
                    after.Add((Fx(frequencies[index]), SpectrumY(live.Spectrum[index] - dip)));
                }
            }

            scene.Line(after, DisplayInk.Curve, 1.4);
        }

        scene.HorizontalLine(SpectrumY(threshold), bandLeft, bandRight, DisplayInk.Accent, 1.2, isDashed: true, opacity: 0.9);
        scene.Label(context.Text("S sounds", "S-Laute"), Left + 4, Top + 13, isValue: false);
        scene.Label(context.Format("frequency"), Fx(frequency), Math.Max(Top + 30, SpectrumY(threshold) - 10), DisplayInk.Curve, DisplayAnchor.Middle, hasBackdrop: true);
        if (live.HasMeasurements)
        {
            scene.Label(context.Number(-live.ReductionDecibels, "0.0") + " dB", Right - 4, Top + 13, DisplayInk.ReductionText, DisplayAnchor.End, hasBackdrop: true);
        }

        scene.Handle("frequency", Fx(frequency), SpectrumY(threshold), DisplayDragAxes.Both);
        return scene.Build(context.Text("De-esser: tames the S sounds around ", "De-Esser: senkt die S-Laute um ") + context.Format("frequency")
            + context.Text(" above ", " über ") + context.Format("threshold"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
        => handle == "frequency"
            ? new Dictionary<string, double>
            {
                ["frequency"] = context.Clamp("frequency", XToFrequency(x, LowestHz, HighestHz)),
                ["threshold"] = context.Clamp("threshold", -(y - Top) / (Bottom - Top) * 90.0),
            }
            : new Dictionary<string, double>();

    public override IReadOnlyList<string> ParametersOf(string handle) => ["frequency", "threshold"];

    private static double Fx(double frequency) => FrequencyToX(frequency, LowestHz, HighestHz);

    private static double SpectrumY(double decibels) => Top + (-Math.Clamp(decibels, -90.0, 0.0) / 90.0 * (Bottom - Top));
}

/// <summary>Multiband: drei Bänder über der Frequenz, je Band Pegel, Schwelle und Reduktion.</summary>
internal sealed class MultibandDisplay : EffectDisplay
{
    private const double BarTop = 26.0;
    private const double BarBottom = 136.0;
    private static readonly string[] ThresholdNames = ["lowThreshold", "midThreshold", "highThreshold"];

    public override bool IsLive => true;

    public override bool UsesSpectrum => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        FrequencyGrid(scene, Top, BarBottom, withLabels: false);
        EffectLiveState live = context.Live;
        if (live.Spectrum.Count > 1)
        {
            Spectrum(scene, live.Spectrum, Top, BarBottom, 0.15);
        }

        double low = context.Value("lowCrossover");
        double high = context.Value("highCrossover");
        double[] edges = [Left, FrequencyToX(low), FrequencyToX(high), Right];
        string[] names = [context.Text("Lows", "Tiefen"), context.Text("Mids", "Mitten"), context.Text("Highs", "Höhen")];
        for (int band = 0; band < 3; band++)
        {
            double center = (edges[band] + edges[band + 1]) / 2.0;
            double threshold = context.Value(ThresholdNames[band]);
            if (live.HasMeasurements)
            {
                double levelY = Y(live.BandLevels[band]);
                scene.Rectangle(center - 8, levelY, 16, BarBottom - levelY, DisplayInk.Secondary, 0.4, 2.0);
                scene.Rectangle(center - 8, BarTop, 16, Math.Min(live.BandReductions[band], 12.0) / 12.0 * 30.0, DisplayInk.Reduction, 0.6, 2.0);
                scene.Label(context.Number(-live.BandReductions[band], "0.0"), center, Top + 12, DisplayInk.ReductionText, DisplayAnchor.Middle);
            }

            scene.HorizontalLine(Y(threshold), center - 24, center + 24, DisplayInk.Accent, 1.2, isDashed: true, opacity: 0.9);
            scene.Label(names[band], center, Bottom - 2, DisplayInk.Secondary, DisplayAnchor.Middle, isValue: false);
            scene.Handle(ThresholdNames[band], center - 24, Y(threshold), DisplayDragAxes.Vertical, 4.0);
        }

        for (int crossover = 0; crossover < 2; crossover++)
        {
            double x = edges[crossover + 1];
            scene.VerticalLine(x, Top + 4, BarBottom, DisplayInk.Accent, 1.4, opacity: 0.8);
            scene.Handle(crossover == 0 ? "lowCrossover" : "highCrossover", x, BarBottom - 8, DisplayDragAxes.Horizontal, 4.0);
        }

        return scene.Build(context.Text("Multiband compressor: crossovers at ", "Multiband-Kompressor: Trennung bei ") + context.Format("lowCrossover") + context.Text(" and ", " und ")
            + context.Format("highCrossover"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        if (handle is "lowCrossover" or "highCrossover")
        {
            return new Dictionary<string, double> { [handle] = context.Clamp(handle, XToFrequency(x)) };
        }

        return ThresholdNames.Contains(handle)
            ? new Dictionary<string, double> { [handle] = context.Clamp(handle, -(y - BarTop) / (BarBottom - BarTop) * 60.0) }
            : new Dictionary<string, double>();
    }

    public override IReadOnlyList<string> ParametersOf(string handle) => [handle];

    private static double Y(double decibels) => BarTop + (-Math.Clamp(decibels, -60.0, 0.0) / 60.0 * (BarBottom - BarTop));
}
