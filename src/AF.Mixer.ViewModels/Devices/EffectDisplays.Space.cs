using AF.Mixer.Dsp.Effects;
using static AF.Mixer.ViewModels.Devices.DisplayMath;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>
/// Hall: Direktschall, nach der Vorverzögerung die ersten Reflexionen (dichter mit der Größe), dann die Fahne in dB bis
/// −60; gestrichelt die Höhen, die mit der Dämpfung früher verklingen. Griffe: Vorverzögerung und Nachhall.
/// </summary>
internal sealed class ReverbDisplay : EffectDisplay
{
    private const double PlotTop = 22.0;
    private const double PlotBottom = 140.0;
    private const double ReflectionSpacing = 3.2;

    /// <inheritdoc />
    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double decay = context.Value("decay");
        double preDelay = context.Value("preDelay") / 1_000.0;
        double damping = context.Value("damping") / 100.0;
        int reflections = 3 + (int)(context.Value("size") / 20.0);
        double axis = Axis(StartValue(context, "decay"), StartValue(context, "preDelay") / 1_000.0);
        double TimeToX(double time) => Left + ((Right - Left) * time / axis);
        TimeGrid(scene, context, axis, TimeToX, PlotTop - 10, PlotBottom, Bottom);
        scene.VerticalLine(TimeToX(0) + 1, Y(0), PlotBottom, DisplayInk.Secondary, 2.5, opacity: 0.8);
        for (int reflection = 0; reflection < reflections; reflection++)
        {
            double x = TimeToX(preDelay) + 3 + (reflection * ReflectionSpacing);
            scene.VerticalLine(x, Y(-4 - (reflection * 3.0)), Y(-34), DisplayInk.Curve, 1.4, opacity: 0.95);
        }

        double tailStart = preDelay + ((3 + (reflections * ReflectionSpacing)) / (Right - Left) * axis);
        List<(double X, double Y)> tail = [];
        for (int index = 0; index < 140; index++)
        {
            double time = tailStart + ((axis - tailStart) * index / 139.0);
            double level = -8.0 - (60.0 * (time - tailStart) / decay) + (2.5 * Noise(index));
            tail.Add((TimeToX(time), Y(Math.Max(-60.0, level))));
        }

        scene.Area(tail, PlotBottom, DisplayInk.Fill, 0.2);
        scene.Line(tail, DisplayInk.Curve, 1.3);

        // Beim Spielen: links der Pegel, der gerade in den Hall geht; die gestrichelte Linie ist, was er gerade abgibt.
        EffectLiveState live = context.Live;
        if (live.HasMeasurements)
        {
            if (live.InputDecibels > -60.0)
            {
                scene.VerticalLine(TimeToX(0) + 1, Y(live.InputDecibels), PlotBottom, DisplayInk.Primary, 3.5);
            }

            double output = live.OutputHistory[^1];
            if (output > -60.0)
            {
                scene.HorizontalLine(Y(output), TimeToX(0) + 5, Right, DisplayInk.Accent, 1.2, isDashed: true, opacity: 0.8);
                scene.Dot(Right - 4, Y(output), DisplayInk.Primary, 3.0);
            }
        }
        double highDecay = decay * (1.0 - (damping * 0.7));
        double highEnd = tailStart + (highDecay * 52.0 / 60.0);
        scene.Line([(TimeToX(tailStart), Y(-8)), (TimeToX(Math.Min(axis, highEnd)), Y(-8 - (52.0 * Math.Min(1.0, (axis - tailStart) / Math.Max(1e-3, highEnd - tailStart)))))],
            DisplayInk.Primary, 1.2, isDashed: true, opacity: 0.55);
        if (highEnd < axis)
        {
            scene.Label(context.Text("Highs", "Höhen"), TimeToX(highEnd) + 8, Y(-56), isValue: false, hasBackdrop: true);
        }

        double decayEnd = tailStart + (decay * 52.0 / 60.0);
        scene.Label(context.Format("decay"), Right - 4, Top + 4, anchor: DisplayAnchor.End);
        scene.Label(context.Text("Pre-delay ", "Vorverz. ") + context.Format("preDelay"), TimeToX(preDelay) + 10, Top + 4);
        scene.Handle("preDelay", TimeToX(preDelay), Y(-2), DisplayDragAxes.Horizontal, 4.5);
        scene.Handle("decay", TimeToX(Math.Min(axis, decayEnd)), Y(-60), DisplayDragAxes.Horizontal);
        return scene.Build(context.Text("Reverb: after ", "Hall: nach ") + context.Format("preDelay") + context.Text(" the first reflections, then a tail that fades by 60 dB in ", " die ersten Reflexionen, dann die Fahne, die in ")
            + context.Format("decay") + context.Text(string.Empty, " um 60 dB abklingt"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        double axis = Axis(StartValue(context, "decay"), StartValue(context, "preDelay") / 1_000.0);
        double time = Math.Max(0.0, (x - Left) / (Right - Left) * axis);
        switch (handle)
        {
            case "preDelay":
                return new Dictionary<string, double> { ["preDelay"] = context.Clamp("preDelay", time * 1_000.0) };
            case "decay":
                int reflections = 3 + (int)(context.Value("size") / 20.0);
                double tailStart = (context.Value("preDelay") / 1_000.0) + ((3 + (reflections * ReflectionSpacing)) / (Right - Left) * axis);
                return new Dictionary<string, double> { ["decay"] = context.Clamp("decay", (time - tailStart) * 60.0 / 52.0) };
            default:
                return new Dictionary<string, double>();
        }
    }

    public override IReadOnlyList<string> ParametersOf(string handle) => [handle];

    internal static double StartValue(EffectDisplayContext context, string identifier)
        => context.DragStart is { } start && start.TryGetValue(identifier, out double value) ? value : context.Value(identifier);

    private static double Axis(double decay, double preDelay) => NiceSeconds(preDelay + (decay * 0.95) + 0.1);

    private static double Y(double decibels) => PlotTop + (-Math.Clamp(decibels, -60.0, 0.0) / 60.0 * (PlotBottom - PlotTop));
}

/// <summary>Faltungshall: die Impulsantwort des gewählten Raums, so wie der Effekt sie erzeugt.</summary>
internal sealed class ConvolutionDisplay : EffectDisplay
{
    private const double DisplaySampleRate = 8_000.0;
    private const int Columns = 220;
    private static readonly Dictionary<(int Type, int Decay, int Damping), double[]> EnvelopeCache = [];

    /// <inheritdoc />
    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        int type = (int)Math.Round(context.Value("type"));
        double decay = context.Value("decay");
        double damping = context.Value("damping") / 100.0;
        double preDelay = context.Value("preDelay") / 1_000.0;
        double axis = NiceSeconds(ReverbDisplay.StartValue(context, "decay") * 1.05 + (ReverbDisplay.StartValue(context, "preDelay") / 1_000.0) + 0.05);
        double center = 84.0;
        double TimeToX(double time) => Left + ((Right - Left) * time / axis);
        TimeGrid(scene, context, axis, TimeToX, Top + 20, Bottom - 12, Bottom);
        scene.HorizontalLine(center, Left, Right);
        double[] envelope = Envelope(type, decay, damping);
        double impulseSeconds = decay * 1.05;
        for (int column = 0; column < envelope.Length; column++)
        {
            double time = preDelay + (impulseSeconds * column / envelope.Length);
            if (time > axis)
            {
                break;
            }

            double amplitude = envelope[column] * 56.0;
            if (amplitude < 0.4)
            {
                continue;
            }

            double x = TimeToX(time);
            scene.VerticalLine(x, center - amplitude, center + (amplitude * (0.7 + (0.3 * Math.Abs(Noise(column))))), DisplayInk.Curve, 1.0, opacity: 0.75);
        }

        // Beim Spielen: links der Pegel, der gerade hineingeht; die gestrichelten Linien sind, was der Hall gerade abgibt.
        EffectLiveState live = context.Live;
        if (live.HasMeasurements)
        {
            double input = Math.Clamp((live.InputDecibels + 60.0) / 60.0, 0.0, 1.0) * 56.0;
            if (input > 0.5)
            {
                scene.VerticalLine(TimeToX(0) + 1, center - input, center + input, DisplayInk.Primary, 3.5);
            }

            double output = Math.Clamp((live.OutputHistory[^1] + 60.0) / 60.0, 0.0, 1.0) * 56.0;
            if (output > 0.5)
            {
                scene.HorizontalLine(center - output, TimeToX(0) + 5, Right, DisplayInk.Accent, 1.2, isDashed: true, opacity: 0.7);
                scene.HorizontalLine(center + output, TimeToX(0) + 5, Right, DisplayInk.Accent, 1.2, isDashed: true, opacity: 0.7);
            }
        }

        scene.Label(context.Format("type"), Left + 4, Top + 10, DisplayInk.Primary, isValue: false, isBold: true);
        scene.Label(context.Format("decay") + " · " + context.Format("preDelay"), Right - 4, Top + 10, anchor: DisplayAnchor.End);
        scene.Handle("decay", TimeToX(Math.Min(axis, preDelay + (decay * 0.92))), center, DisplayDragAxes.Horizontal);
        return scene.Build(context.Text("Convolution reverb: ", "Faltungshall: ") + context.Format("type") + ", " + context.Format("decay"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        if (handle != "decay")
        {
            return new Dictionary<string, double>();
        }

        double axis = NiceSeconds(ReverbDisplay.StartValue(context, "decay") * 1.05 + (ReverbDisplay.StartValue(context, "preDelay") / 1_000.0) + 0.05);
        double time = (x - Left) / (Right - Left) * axis;
        return new Dictionary<string, double> { ["decay"] = context.Clamp("decay", (time - (context.Value("preDelay") / 1_000.0)) / 0.92) };
    }

    public override IReadOnlyList<string> ParametersOf(string handle) => ["decay"];

    /// <summary>Hüllkurve der Impulsantwort (Spitze je Spalte, 0…1), wie <see cref="ImpulseResponseGenerator"/> sie erzeugt.</summary>
    internal static double[] Envelope(int type, double decay, double damping)
    {
        (int, int, int) key = (type, (int)Math.Round(decay * 100.0), (int)Math.Round(damping * 100.0));
        lock (EnvelopeCache)
        {
            if (EnvelopeCache.TryGetValue(key, out double[]? cached))
            {
                return cached;
            }
        }

        (float[] left, float[] right) = ImpulseResponseGenerator.Generate(type, decay, damping, DisplaySampleRate);
        double[] envelope = new double[Columns];
        int perColumn = Math.Max(1, left.Length / Columns);
        double maximum = 1e-9;
        for (int column = 0; column < Columns; column++)
        {
            double peak = 0.0;
            for (int index = column * perColumn; index < Math.Min(left.Length, (column + 1) * perColumn); index++)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(left[index]), Math.Abs(right[index])));
            }

            envelope[column] = peak;
            maximum = Math.Max(maximum, peak);
        }

        for (int column = 0; column < Columns; column++)
        {
            envelope[column] /= maximum;
        }

        lock (EnvelopeCache)
        {
            if (EnvelopeCache.Count > 64)
            {
                EnvelopeCache.Clear();
            }

            EnvelopeCache[key] = envelope;
        }

        return envelope;
    }
}

/// <summary>Echo: die Wiederholungen im Takt, jede um die Rückkopplung leiser, bei Ping-Pong abwechselnd links und rechts.</summary>
internal sealed class DelayDisplay : EffectDisplay
{
    private const double PlotLeft = 16.0;
    private const double Center = 84.0;
    private const double MaximumHeight = 52.0;
    private const double FirstHeight = 0.85;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double repeatBeats = RepeatBeats(context, useStart: false);
        double total = Window(RepeatBeats(context, useStart: true));
        double feedback = context.Value("feedback") / 100.0;
        bool isPingPong = context.Value("pingPong") >= 0.5;
        double BeatToX(double beat) => PlotLeft + ((Right - PlotLeft) * beat / total);
        for (int beat = 0; beat <= total; beat++)
        {
            scene.VerticalLine(BeatToX(beat), Top + 20, Bottom - 12, DisplayInk.Grid, 1.0, opacity: beat % 4 == 0 ? 1.0 : 0.6);
            if (beat < total && (total <= 8 || beat % 4 == 0))
            {
                scene.Label((total <= 8 ? beat + 1 : (beat / 4) + 1).ToString(context.Culture), BeatToX(beat) + 3, Bottom);
            }
        }

        scene.HorizontalLine(Center, PlotLeft, Right);
        if (isPingPong)
        {
            scene.Label("L", 3, Top + 30, isValue: false);
            scene.Label("R", 3, Bottom - 14, isValue: false);
        }

        scene.Rectangle(BeatToX(0) - 2, Center - MaximumHeight, 4, MaximumHeight * 2, DisplayInk.Secondary, 0.7, 2.0);
        (double X, double Y)? firstTop = null;
        (double X, double Y)? secondTip = null;
        for (int repeat = 1; repeat <= 24 && repeatBeats * repeat < total; repeat++)
        {
            double amplitude = FirstHeight * Math.Pow(feedback, repeat - 1);
            if (amplitude < 0.03)
            {
                break;
            }

            double height = MaximumHeight * amplitude;
            double x = BeatToX(repeatBeats * repeat);
            double opacity = Math.Max(0.35, 1.0 - (repeat * 0.09));
            bool isUp = !isPingPong || repeat % 2 == 1;
            double top = isPingPong ? (isUp ? Center - height : Center) : Center - height;
            double barHeight = isPingPong ? height : height * 2.0;
            scene.Rectangle(x - 2.5, top, 5, barHeight, DisplayInk.Curve, opacity, 2.0);
            if (repeat == 1)
            {
                firstTop = (x, Center - height);
            }
            else if (repeat == 2)
            {
                secondTip = (x, isUp ? Center - height : Center + height);
            }
        }

        string summary = context.Format("sync") + (IsFree(context) ? " " + context.Format("time") : string.Empty) + " · " + context.Format("feedback")
            + (isPingPong ? " · Ping-Pong" : string.Empty);
        scene.Label(summary, PlotLeft + 4, Top + 10);
        scene.Label(context.Format("lowCut") + " – " + context.Format("highCut"), Right - 4, Top + 10, anchor: DisplayAnchor.End);
        if (firstTop is { } first)
        {
            scene.Handle("time", first.X, first.Y, DisplayDragAxes.Horizontal);
        }

        if (secondTip is { } second)
        {
            scene.Handle("feedback", second.X, second.Y, DisplayDragAxes.Vertical, 4.5);
        }

        return scene.Build(context.Text("Echo: repeats every ", "Echo: Wiederholung alle ") + (IsFree(context) ? context.Format("time") : context.Format("sync"))
            + context.Text(", each ", ", jede um ") + context.Format("feedback") + context.Text(" of the one before", " der vorigen"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        double total = Window(RepeatBeats(context, useStart: true));
        switch (handle)
        {
            case "time":
                double beats = Math.Max(1e-3, (x - PlotLeft) / (Right - PlotLeft) * total);
                if (IsFree(context))
                {
                    return new Dictionary<string, double> { ["time"] = context.Clamp("time", beats * 60_000.0 / Math.Max(1.0, context.Live.Tempo)) };
                }

                int nearest = 0;
                for (int index = 1; index < NoteDivisions.All.Count; index++)
                {
                    if (Math.Abs(Math.Log(NoteDivisions.All[index].Beats / beats)) < Math.Abs(Math.Log(NoteDivisions.All[nearest].Beats / beats)))
                    {
                        nearest = index;
                    }
                }

                return new Dictionary<string, double> { ["sync"] = nearest };
            case "feedback":
                double amplitude = Math.Abs(y - Center) / MaximumHeight;
                return new Dictionary<string, double> { ["feedback"] = context.Clamp("feedback", amplitude / FirstHeight * 100.0) };
            default:
                return new Dictionary<string, double>();
        }
    }

    public override IReadOnlyList<string> ParametersOf(string handle) => handle == "time" ? ["sync", "time"] : ["feedback"];

    private static bool IsFree(EffectDisplayContext context) => (int)Math.Round(context.Value("sync")) >= NoteDivisions.All.Count;

    private static double RepeatBeats(EffectDisplayContext context, bool useStart)
    {
        double sync = useStart ? ReverbDisplay.StartValue(context, "sync") : context.Value("sync");
        double time = useStart ? ReverbDisplay.StartValue(context, "time") : context.Value("time");
        int division = (int)Math.Round(sync);
        return division < NoteDivisions.All.Count ? NoteDivisions.BeatsAt(division) : time / 60_000.0 * Math.Max(1.0, context.Live.Tempo);
    }

    private static double Window(double repeatBeats) => Math.Max(4.0, Math.Ceiling(repeatBeats * 3.0 / 4.0) * 4.0);
}
