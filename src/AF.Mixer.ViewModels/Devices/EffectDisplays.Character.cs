using System.Numerics;
using AF.Mixer.Dsp.Effects;
using static AF.Mixer.ViewModels.Devices.DisplayMath;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Sättigung: Kennlinie des Charakters bei diesem Antrieb, daneben ein Sinus davor und danach.</summary>
internal sealed class SaturationDisplay : EffectDisplay
{
    private const double Box = 144.0;
    private const double PanelLeft = 160.0;

    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double gain = Math.Pow(10.0, context.Value("drive") / 20.0);
        int character = (int)Math.Round(context.Value("character"));
        double norm = Math.Max(Math.Abs(Shape(gain, character)), Math.Abs(Shape(-gain, character)));
        scene.VerticalLine(X(0), Top, Top + Box);
        scene.HorizontalLine(Y(0), Left, Left + Box);
        scene.Line([(X(-1), Y(-1)), (X(1), Y(1))], DisplayInk.Secondary, 1.0, isDashed: true, opacity: 0.5);
        scene.Line(Enumerable.Range(0, 121).Select(index => -1.0 + (index / 60.0)).Select(input => (X(input), Y(Shape(gain * input, character) / norm))), DisplayInk.Curve, 2.0);
        scene.Label(context.Format("character") + " · " + context.Format("drive"), Left + Box - 4, Top + Box - 5, anchor: DisplayAnchor.End, hasBackdrop: true);
        EffectLiveState live = context.Live;
        if (live.HasMeasurements && live.InputDecibels > -60.0)
        {
            double amplitude = Math.Min(1.0, Math.Pow(10.0, live.InputDecibels / 20.0));
            scene.Dot(X(amplitude), Y(Shape(gain * amplitude, character) / norm));
        }

        double kneeInput = Math.Min(1.0, 1.0 / gain);
        scene.Handle("drive", X(kneeInput), Y(Shape(gain * kneeInput, character) / norm), DisplayDragAxes.Horizontal);

        // Ein Sinus vor (gestrichelt) und nach der Sättigung.
        scene.Rectangle(PanelLeft, Top, Right - PanelLeft, Box, DisplayInk.Panel, 0.35, 4.0);
        double center = Top + (Box / 2.0);
        scene.HorizontalLine(center, PanelLeft + 4, Right - 4);
        double[] xs = HistoryX(100, PanelLeft + 6, Right - 6);
        scene.Line(xs.Select((x, index) => (x, center - (Math.Sin(2.0 * Math.PI * index / 99.0) * 54.0))), DisplayInk.Secondary, 1.2, isDashed: true, opacity: 0.7);
        scene.Line(xs.Select((x, index) => (x, center - (Shape(gain * Math.Sin(2.0 * Math.PI * index / 99.0), character) / norm * 54.0))), DisplayInk.Curve, 1.8);
        scene.Label(context.Text("Sine", "Sinus"), PanelLeft + 6, Top + 13, isValue: false);
        scene.Label(context.Text("before · after", "davor · danach"), Right - 4, Top + Box - 5, anchor: DisplayAnchor.End, isValue: false);
        return scene.Build(context.Text("Saturation: ", "Sättigung: ") + context.Format("character") + context.Text(" with ", " mit ") + context.Format("drive")
            + context.Text(" drive", " Antrieb"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        if (handle != "drive")
        {
            return new Dictionary<string, double>();
        }

        double input = Math.Clamp(((x - Left) / Box * 2.0) - 1.0, 0.015, 1.0);
        return new Dictionary<string, double> { ["drive"] = context.Clamp("drive", 20.0 * Math.Log10(1.0 / input)) };
    }

    public override IReadOnlyList<string> ParametersOf(string handle) => ["drive"];

    /// <summary>Kennlinie wie im Effekt (0 Band, 1 Röhre, 2 harter Clip).</summary>
    internal static double Shape(double input, int character) => character switch
    {
        1 => input >= 0.0 ? Math.Tanh(input) : Math.Tanh(input * 0.7) / 0.85,
        2 => Math.Clamp(input, -1.0, 1.0),
        _ => Math.Tanh(input),
    };

    private static double X(double value) => Left + ((value + 1.0) / 2.0 * Box);

    private static double Y(double value) => Top + ((1.0 - value) / 2.0 * Box);
}

/// <summary>Filter: Frequenzgang mit Griff (Frequenz, Resonanz), violett der Bereich des LFO und wo er gerade steht.</summary>
internal sealed class FilterDisplay : EffectDisplay
{
    private const double ZeroY = 58.0;
    private const double PeakTop = 32.0;

    public override bool IsLive => true;

    public override bool UsesSpectrum => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        int type = (int)Math.Round(context.Value("type"));
        double cutoff = context.Value("cutoff");
        double resonance = context.Value("resonance") / 100.0;
        double depth = context.Value("lfoDepth") / 100.0;
        double mix = context.Value("mix") / 100.0;
        FrequencyGrid(scene, Top + 22, Bottom);
        scene.HorizontalLine(ZeroY, Left, Right);
        EffectLiveState live = context.Live;
        if (live.Spectrum.Count > 1)
        {
            Spectrum(scene, live.Spectrum, Top + 30, Bottom, 0.16);
        }

        if (depth > 0.0)
        {
            double lowest = cutoff / Math.Pow(2.0, depth * 4.0);
            scene.Rectangle(FrequencyToX(Math.Max(20.0, lowest)), Top + 16, FrequencyToX(cutoff) - FrequencyToX(Math.Max(20.0, lowest)), 7, DisplayInk.Modulation, 0.3, 3.5);
            scene.Line(Curve(type, Math.Max(20.0, lowest), resonance, mix), DisplayInk.Modulation, 1.0, opacity: 0.35);
            if (live.HasMeasurements && double.IsFinite(live.CurrentCutoffHertz))
            {
                scene.Line(Curve(type, live.CurrentCutoffHertz, resonance, mix), DisplayInk.ModulationText, 1.4, opacity: 0.9);
                scene.Dot(FrequencyToX(live.CurrentCutoffHertz), Top + 19.5, DisplayInk.ModulationText);
            }

            scene.Label("LFO " + context.Format("lfoRate") + " · " + context.Format("lfoDepth"), Right - 4, Top + 10, DisplayInk.ModulationText, DisplayAnchor.End);
        }

        scene.Line(Curve(type, cutoff, resonance, mix), DisplayInk.Curve, 2.0);
        scene.Label(context.Format("type") + " · " + context.Format("cutoff"), Left + 4, Top + 10);
        double handleY = type == 2 ? ZeroY : DecibelsToY(Response(type, cutoff, cutoff, resonance, mix));
        scene.Handle("cutoff", FrequencyToX(cutoff), handleY, type == 2 ? DisplayDragAxes.Horizontal : DisplayDragAxes.Both);
        return scene.Build(context.Text("Filter: ", "Filter: ") + context.Format("type") + context.Text(" at ", " bei ") + context.Format("cutoff") + ", "
            + context.Text("resonance ", "Resonanz ") + context.Format("resonance"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        if (handle != "cutoff")
        {
            return new Dictionary<string, double>();
        }

        Dictionary<string, double> values = new() { ["cutoff"] = context.Clamp("cutoff", XToFrequency(x)) };
        if ((int)Math.Round(context.Value("type")) != 2)
        {
            double peakDecibels = y < ZeroY ? (ZeroY - y) / 1.6 : -(y - ZeroY) / (Bottom - ZeroY) * 40.0;
            double quality = Math.Pow(10.0, peakDecibels / 20.0);
            values["resonance"] = context.Clamp("resonance", (1.0 - (1.0 / (2.0 * quality))) / 0.97 * 100.0);
        }

        return values;
    }

    public override IReadOnlyList<string> ParametersOf(string handle) => ["cutoff", "resonance"];

    /// <summary>Frequenzgang des Zustandsvariablen-Filters wie im Effekt (analog gerechnet) in dB.</summary>
    internal static double Response(int type, double frequency, double cutoff, double resonance, double mix)
    {
        double damping = 2.0 * (1.0 - (resonance * 0.97));
        double ratio = frequency / cutoff;
        Complex denominator = new(1.0 - (ratio * ratio), ratio * damping);
        Complex filtered = type switch
        {
            1 => -(ratio * ratio) / denominator,
            2 => new Complex(0.0, ratio * damping) / denominator,
            _ => Complex.One / denominator,
        };
        Complex total = (filtered * mix) + (1.0 - mix);
        return 20.0 * Math.Log10(Math.Max(1e-6, total.Magnitude));
    }

    private static IEnumerable<(double X, double Y)> Curve(int type, double cutoff, double resonance, double mix)
        => CurveFrequencies.Select(frequency => (FrequencyToX(frequency), DecibelsToY(Response(type, frequency, cutoff, resonance, mix))));

    private static double DecibelsToY(double decibels)
        => decibels > 0.0 ? Math.Max(PeakTop, ZeroY - (decibels * 1.6)) : ZeroY + (Math.Min(40.0, -decibels) / 40.0 * (Bottom - ZeroY));
}

/// <summary>Phaser: die sechs Kerben im Frequenzgang, violett der Bereich, durch den sie wandern.</summary>
internal sealed class PhaserDisplay : EffectDisplay
{
    private const int StageCount = 6;
    private const double SampleRate = 48_000.0;

    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double center = context.Value("center");
        double octaves = context.Value("depth") / 100.0 * 2.5;
        double feedback = context.Value("feedback") / 100.0;
        double mix = context.Value("mix") / 100.0;
        FrequencyGrid(scene, Top + 22, Bottom);
        scene.HorizontalLine(Y(0.0), Left, Right);
        double lowest = Math.Max(20.0, center / Math.Pow(2.0, octaves));
        double highest = Math.Min(20_000.0, center * Math.Pow(2.0, octaves));
        scene.Rectangle(FrequencyToX(lowest), Top + 14, FrequencyToX(highest) - FrequencyToX(lowest), 7, DisplayInk.Modulation, 0.3, 3.5);
        EffectLiveState live = context.Live;
        double notchCenter = live.HasMeasurements && double.IsFinite(live.LfoPhase) ? center * Math.Pow(2.0, octaves * Math.Sin(2.0 * Math.PI * live.LfoPhase)) : center;
        scene.Line(CurveFrequencies.Select(frequency => (FrequencyToX(frequency), Y(Response(frequency, notchCenter, feedback, mix)))), DisplayInk.Curve, 1.8);
        if (live.HasMeasurements && double.IsFinite(live.LfoPhase))
        {
            scene.Dot(FrequencyToX(notchCenter), Top + 17.5, DisplayInk.ModulationText);
        }

        scene.Label(context.Text("Center ", "Mitte ") + context.Format("center"), Left + 4, Top + 34);
        scene.Label(context.Format("rate") + " · " + context.Format("feedback"), Right - 4, Top + 34, DisplayInk.ModulationText, DisplayAnchor.End);
        scene.Handle("center", FrequencyToX(center), Top + 17.5, DisplayDragAxes.Horizontal, 4.5);
        return scene.Build(context.Text("Phaser: notches sweep around ", "Phaser: Kerben wandern um ") + context.Format("center") + context.Text(" at ", " mit ") + context.Format("rate"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
        => handle == "center" ? new Dictionary<string, double> { ["center"] = context.Clamp("center", XToFrequency(x)) } : new Dictionary<string, double>();

    public override IReadOnlyList<string> ParametersOf(string handle) => ["center"];

    /// <summary>Frequenzgang wie im Effekt: sechs Allpässe erster Ordnung mit Rückkopplung, halb gemischt.</summary>
    internal static double Response(double frequency, double notchFrequency, double feedback, double mix)
    {
        double tangent = Math.Tan(Math.PI * Math.Clamp(notchFrequency, 20.0, SampleRate * 0.45) / SampleRate);
        double coefficient = (tangent - 1.0) / (tangent + 1.0);
        double omega = 2.0 * Math.PI * frequency / SampleRate;
        Complex delay = Complex.FromPolarCoordinates(1.0, -omega);
        Complex allPass = Complex.Pow((coefficient + delay) / (1.0 + (coefficient * delay)), StageCount);
        Complex wet = allPass / (1.0 - (feedback * allPass));
        Complex total = ((1.0 - (mix * 0.5)) * Complex.One) + (wet * mix * 0.5);
        return 20.0 * Math.Log10(Math.Max(1e-6, total.Magnitude));
    }

    private static double Y(double decibels) => Top + 40 + ((6.0 - Math.Clamp(decibels, -30.0, 6.0)) / 36.0 * (Bottom - Top - 54));
}

/// <summary>Chorus/Flanger: die Verzögerung pendelt mit dem LFO, links und rechts versetzt.</summary>
internal sealed class ChorusDisplay : EffectDisplay
{
    private const double PlotLeft = 44.0;
    private const double PlotTop = 28.0;
    private const double PlotBottom = 140.0;

    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double depth = context.Value("depth");
        double baseDelay = context.Value("delay");
        double maximum = Scale(baseDelay + depth);
        for (int step = 1; step <= 3; step++)
        {
            double milliseconds = maximum * step / 4.0;
            scene.HorizontalLine(Y(milliseconds, maximum), PlotLeft, Right);
            scene.Label(milliseconds.ToString(maximum < 8 ? "0.#" : "0", context.Culture) + " ms", PlotLeft - 4, Y(milliseconds, maximum) + 4, anchor: DisplayAnchor.End);
        }

        scene.Rectangle(PlotLeft, Y(baseDelay + depth, maximum), Right - PlotLeft, Y(baseDelay, maximum) - Y(baseDelay + depth, maximum), DisplayInk.Fill, 0.1);
        double[] xs = HistoryX(200, PlotLeft, Right);
        scene.Line(xs.Select((x, index) => (x, Y(Delay(baseDelay, depth, (2.0 * index / 199.0) + 0.25), maximum))), DisplayInk.Curve, 1.3, opacity: 0.45);
        scene.Line(xs.Select((x, index) => (x, Y(Delay(baseDelay, depth, 2.0 * index / 199.0), maximum))), DisplayInk.Curve, 1.9);
        EffectLiveState live = context.Live;
        if (live.HasMeasurements && double.IsFinite(live.LfoPhase))
        {
            scene.Dot(PlotLeft + ((Right - PlotLeft) * live.LfoPhase / 2.0), Y(Delay(baseDelay, depth, live.LfoPhase), maximum), DisplayInk.ModulationText);
        }

        scene.Label(context.Format("delay") + " + " + context.Format("depth") + " · " + context.Format("rate"), Right - 4, Top + 13, anchor: DisplayAnchor.End);
        scene.Label("L ─  R ┄", Right - 4, Bottom - 2, anchor: DisplayAnchor.End, isValue: false);
        double troughX = PlotLeft + ((Right - PlotLeft) * 0.75 / 2.0);
        double peakX = PlotLeft + ((Right - PlotLeft) * 0.25 / 2.0);
        scene.Handle("delay", troughX, Y(baseDelay, maximum), DisplayDragAxes.Vertical, 4.5);
        scene.Handle("depth", peakX, Y(baseDelay + depth, maximum), DisplayDragAxes.Vertical, 4.5);
        return scene.Build(context.Text("Chorus: delay swings between ", "Chorus: die Verzögerung pendelt zwischen ") + context.Format("delay") + context.Text(" and ", " und ")
            + (baseDelay + depth).ToString("0.#", context.Culture) + " ms" + context.Text(" at ", " mit ") + context.Format("rate"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        double baseDelay = Start(context, "delay");
        double depth = Start(context, "depth");
        double maximum = Scale(baseDelay + depth);
        double milliseconds = (PlotBottom - Math.Clamp(y, PlotTop, PlotBottom)) / (PlotBottom - PlotTop) * maximum;
        return handle switch
        {
            "delay" => new Dictionary<string, double> { ["delay"] = context.Clamp("delay", milliseconds) },
            "depth" => new Dictionary<string, double> { ["depth"] = context.Clamp("depth", milliseconds - context.Value("delay")) },
            _ => new Dictionary<string, double>(),
        };
    }

    public override IReadOnlyList<string> ParametersOf(string handle) => [handle];

    private static double Start(EffectDisplayContext context, string identifier)
        => context.DragStart is { } start && start.TryGetValue(identifier, out double value) ? value : context.Value(identifier);

    // Wie im Effekt: Grundverzögerung plus Tiefe · ½(1 + sin), rechts um ein Viertel versetzt.
    private static double Delay(double baseDelay, double depth, double phase) => baseDelay + (depth * 0.5 * (1.0 + Math.Sin(2.0 * Math.PI * phase)));

    private static double Scale(double milliseconds) => Math.Max(4.0, Math.Ceiling(milliseconds * 1.25 / 4.0) * 4.0);

    private static double Y(double milliseconds, double maximum) => PlotBottom - (Math.Clamp(milliseconds, 0.0, maximum) / maximum * (PlotBottom - PlotTop));
}

/// <summary>Pump: die Lautstärke über einen Takt, auf jedem Schlag gesenkt und wieder erholt.</summary>
internal sealed class PumpDisplay : EffectDisplay
{
    private const double Beats = 4.0;
    private const double GainTop = 24.0;
    private const double GainBottom = 140.0;

    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double period = NoteDivisions.BeatsAt((int)Math.Round(context.Value("rate")));
        double depth = context.Value("depth") / 100.0;
        double release = context.Value("release") / 100.0;
        double exponent = 0.4 + (context.Value("curve") / 100.0 * 2.6);
        for (int beat = 0; beat <= 4; beat++)
        {
            scene.VerticalLine(X(beat), GainTop - 10, GainBottom);
            if (beat < 4)
            {
                scene.Label((beat + 1).ToString(context.Culture), X(beat) + 3, Bottom);
            }
        }

        List<(double X, double Y)> curve = [.. Enumerable.Range(0, 300).Select(index => Beats * index / 299.0).Select(beat => (X(beat), Y(Gain(beat, period, depth, release, exponent))))];
        scene.Area(curve, GainBottom, DisplayInk.Fill, 0.2);
        scene.Line(curve, DisplayInk.Curve, 1.9);
        EffectLiveState live = context.Live;
        if (live.HasMeasurements && double.IsFinite(live.BeatPosition))
        {
            double beat = ((live.BeatPosition % Beats) + Beats) % Beats;
            scene.VerticalLine(X(beat), GainTop - 10, GainBottom, DisplayInk.Accent, 1.5);
            scene.Dot(X(beat), Y(Gain(beat, period, depth, release, exponent)));
        }

        scene.Label(context.Format("rate") + " · " + context.Text("depth ", "Tiefe ") + context.Format("depth"), Left + 4, Top + 4);
        scene.Label(context.Text("Recovery ", "Erholung ") + context.Format("release"), Right - 4, Top + 4, anchor: DisplayAnchor.End);
        scene.Handle("depth", X(0) + 2, Y(1.0 - depth), DisplayDragAxes.Vertical, 4.5);
        scene.Handle("release", X(Math.Min(Beats, period * release)), Y(1.0), DisplayDragAxes.Horizontal, 4.5);
        return scene.Build(context.Text("Pump: on every ", "Pump: auf jeder ") + context.Format("rate") + context.Text(" the volume drops by ", " sinkt die Lautstärke um ")
            + context.Format("depth"));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        double period = NoteDivisions.BeatsAt((int)Math.Round(context.Value("rate")));
        return handle switch
        {
            "depth" => new Dictionary<string, double> { ["depth"] = context.Clamp("depth", (y - GainTop) / (GainBottom - GainTop) * 100.0) },
            "release" => new Dictionary<string, double> { ["release"] = context.Clamp("release", (x - Left) / (Right - Left) * Beats / Math.Min(Beats, period) * 100.0) },
            _ => new Dictionary<string, double>(),
        };
    }

    public override IReadOnlyList<string> ParametersOf(string handle) => [handle];

    /// <summary>Verstärkung wie im Effekt: auf jedem Takt-Teil um die Tiefe gesenkt, dann nach der Kurve erholt.</summary>
    internal static double Gain(double beat, double period, double depth, double release, double exponent)
    {
        double position = (beat / period) - Math.Floor(beat / period);
        double recovery = Math.Min(1.0, position / Math.Max(1e-6, release));
        return 1.0 - (depth * (1.0 - Math.Pow(recovery, exponent)));
    }

    private static double X(double beat) => Left + ((Right - Left) * beat / Beats);

    private static double Y(double gain) => GainTop + ((1.0 - gain) * (GainBottom - GainTop));
}

/// <summary>
/// Tremolo / Auto-Pan: die Lautstärke über zwei Durchläufe – links durchgezogen, rechts gestrichelt (um „Stereo“ versetzt).
/// </summary>
internal sealed class TremoloDisplay : EffectDisplay
{
    private const double Cycles = 2.0;
    private const double GainTop = 30.0;
    private const double GainBottom = 138.0;
    private const int PointCount = 240;

    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double depth = context.Value("depth") / 100.0;
        int shape = (int)Math.Round(context.Value("shape"));
        double offset = context.Value("stereo") / 100.0 * 0.5;
        bool isHarmonic = (int)Math.Round(context.Value("type")) == 1;
        bool isFree = (int)Math.Round(context.Value("sync")) >= NoteDivisions.All.Count;
        scene.HorizontalLine(Y(1.0), Left, Right);
        scene.HorizontalLine(Y(0.0), Left, Right);
        scene.VerticalLine(X(1.0), GainTop, GainBottom);

        List<(double X, double Y)> leftCurve = [.. Phases().Select(phase => (X(phase), Y(TremoloEffect.GainFor(TremoloEffect.Waveform(shape, phase), depth))))];
        scene.Area(leftCurve, GainBottom, DisplayInk.Fill, 0.16);
        if (offset > 0.004)
        {
            scene.Line(Phases().Select(phase => (X(phase), Y(TremoloEffect.GainFor(TremoloEffect.Waveform(shape, phase + offset), depth)))), DisplayInk.Curve, 1.3, isDashed: true, opacity: 0.6);
        }

        if (isHarmonic)
        {
            // Harmonisch: die Höhen laufen gegen die Tiefen.
            scene.Line(Phases().Select(phase => (X(phase), Y(TremoloEffect.GainFor(1.0 - TremoloEffect.Waveform(shape, phase), depth)))), DisplayInk.Modulation, 1.3, opacity: 0.8);
        }

        scene.Line(leftCurve, DisplayInk.Curve, 1.9);
        EffectLiveState live = context.Live;
        if (live.HasMeasurements && double.IsFinite(live.LfoPhase))
        {
            double phase = live.LfoPhase - Math.Floor(live.LfoPhase);
            scene.VerticalLine(X(phase), GainTop, GainBottom, DisplayInk.Accent, 1.5);
            scene.Dot(X(phase), Y(TremoloEffect.GainFor(TremoloEffect.Waveform(shape, phase), depth)));
            if (offset > 0.004)
            {
                scene.Dot(X(phase), Y(TremoloEffect.GainFor(TremoloEffect.Waveform(shape, phase + offset), depth)), DisplayInk.ModulationText, 3.0);
            }
        }

        string speed = isFree ? context.Format("rate") : context.Format("sync");
        scene.Label(speed + " · " + context.Format("shape") + (isHarmonic ? " · " + context.Format("type") : string.Empty), Left + 4, Top + 13);
        scene.Label(context.Text("Stereo ", "Stereo ") + context.Format("stereo"), Right - 4, Top + 13, DisplayInk.ModulationText, DisplayAnchor.End);
        scene.Label(isHarmonic ? context.Text("lows ─  highs ─", "Tiefen ─  Höhen ─") : "L ─  R ┄", Right - 4, Bottom - 2, anchor: DisplayAnchor.End, isValue: false);
        scene.Handle("depth", Left + 3, Y(TremoloEffect.GainFor(0.0, depth)), DisplayDragAxes.Vertical, 4.5);
        scene.Handle("stereo", X(1.0 + offset), Y(1.0), DisplayDragAxes.Horizontal, 4.5);
        string what = offset >= 0.375
            ? context.Text("Auto-pan: the sound wanders between left and right", "Auto-Pan: der Klang wandert zwischen links und rechts")
            : context.Text("Tremolo: the volume moves by ", "Tremolo: die Lautstärke bewegt sich um ") + context.Format("depth");
        return scene.Build(what + context.Text(" at ", " mit ") + speed);
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
        => handle switch
        {
            // Umkehrung der Kennlinie: tiefste Verstärkung = cos(Tiefe · 90°).
            "depth" => new Dictionary<string, double>
            {
                ["depth"] = context.Clamp("depth", Math.Acos(Math.Clamp(1.0 - ((y - GainTop) / (GainBottom - GainTop)), 0.0, 1.0)) / (Math.PI * 0.5) * 100.0),
            },
            "stereo" => new Dictionary<string, double>
            {
                ["stereo"] = context.Clamp("stereo", (((x - Left) / (Right - Left) * Cycles) - 1.0) / 0.5 * 100.0),
            },
            _ => new Dictionary<string, double>(),
        };

    public override IReadOnlyList<string> ParametersOf(string handle) => [handle];

    private static IEnumerable<double> Phases() => Enumerable.Range(0, PointCount).Select(index => Cycles * index / (PointCount - 1.0));

    private static double X(double phase) => Left + ((Right - Left) * phase / Cycles);

    private static double Y(double gain) => GainTop + ((1.0 - gain) * (GainBottom - GainTop));
}

/// <summary>Build-up: was die Menge auslöst – Hochpass, Rauschen und Echo-Fahne über 0 bis 100 %.</summary>
internal sealed class BuildUpDisplay : EffectDisplay
{
    private const double PlotTop = 40.0;
    private const double PlotBottom = 140.0;

    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double amount = context.Value("amount") / 100.0;
        double noise = context.Value("noise") / 100.0;
        double wash = context.Value("wash") / 100.0;
        double maximumFrequency = context.Value("filter");
        foreach (double fraction in new[] { 0.25, 0.5, 0.75 })
        {
            scene.VerticalLine(X(fraction), PlotTop - 6, PlotBottom);
        }

        scene.Label("0", Left + 2, Bottom);
        scene.Label("50 %", X(0.5), Bottom, anchor: DisplayAnchor.Middle);
        scene.Label("100 %", Right, Bottom, anchor: DisplayAnchor.End);
        double[] fractions = [.. Enumerable.Range(0, 100).Select(index => index / 99.0)];
        scene.Line(fractions.Select(fraction => (X(fraction), Y(fraction))), DisplayInk.Curve, 1.9);
        scene.Line(fractions.Select(fraction => (X(fraction), Y(Math.Min(1.0, fraction * fraction * fraction * noise * 2.2)))), DisplayInk.Teal, 1.9);
        scene.Line(fractions.Select(fraction => (X(fraction), Y(Math.Min(1.0, fraction * wash * 1.6)))), DisplayInk.Amber, 1.9);
        double legendX = Left + 4;
        foreach ((string text, DisplayInk ink) in new[] { (context.Text("High-pass", "Hochpass"), DisplayInk.Curve), (context.Text("Noise", "Rauschen"), DisplayInk.Teal), (context.Text("Echo wash", "Echo-Fahne"), DisplayInk.Amber) })
        {
            scene.Dot(legendX + 3, Top + 7, ink, 3.0);
            scene.Label(text, legendX + 10, Top + 11, isValue: false);
            legendX += 18 + (text.Length * 5.6);
        }

        EffectLiveState live = context.Live;
        if (live.HasMeasurements && double.IsFinite(live.CurrentAmount) && Math.Abs(live.CurrentAmount - amount) > 0.01)
        {
            scene.VerticalLine(X(live.CurrentAmount), PlotTop - 6, PlotBottom, DisplayInk.ModulationText, 1.2, isDashed: true);
        }

        scene.VerticalLine(X(amount), PlotTop - 6, PlotBottom, DisplayInk.Accent, 1.5);
        scene.Label(context.Format("amount"), X(amount) - 10, PlotTop + 8, DisplayInk.Curve, DisplayAnchor.End, hasBackdrop: true);
        double highPass = 20.0 * Math.Pow(maximumFrequency / 20.0, amount);
        scene.Label(context.Text("High-pass ", "Hochpass ") + FormatHertz(highPass, context), Right - 4, PlotBottom - 4, anchor: DisplayAnchor.End, hasBackdrop: true);
        scene.Handle("amount", X(amount), PlotTop - 6, DisplayDragAxes.Horizontal);
        return scene.Build(context.Text("Build-up at ", "Build-up bei ") + context.Format("amount") + context.Text(": high-pass at ", ": Hochpass bei ") + FormatHertz(highPass, context));
    }

    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
        => handle == "amount" ? new Dictionary<string, double> { ["amount"] = context.Clamp("amount", (x - Left) / (Right - Left) * 100.0) } : new Dictionary<string, double>();

    public override IReadOnlyList<string> ParametersOf(string handle) => ["amount"];

    internal static string FormatHertz(double frequency, EffectDisplayContext context)
        => frequency >= 1_000.0 ? (frequency / 1_000.0).ToString("0.0", context.Culture) + " kHz" : frequency.ToString("0", context.Culture) + " Hz";

    private static double X(double fraction) => Left + ((Right - Left) * Math.Clamp(fraction, 0.0, 1.0));

    private static double Y(double value) => PlotBottom - (Math.Clamp(value, 0.0, 1.0) * (PlotBottom - PlotTop));
}

/// <summary>Stimmgerät: Note groß, darunter die Skala von −50 bis +50 Cent mit grünem Bereich.</summary>
internal sealed class TunerDisplay : EffectDisplay
{
    private const double ScaleLeft = 24.0;
    private const double ScaleRight = DisplaySceneBuilder.Width - 24.0;
    private const double ScaleY = 106.0;

    public override bool IsLive => true;

    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        PitchReadingSnapshot? pitch = PitchReadingSnapshot.From(context.Live.Pitch);
        bool isInTune = pitch is { } reading && Math.Abs(reading.Cents) <= 5.0;
        DisplayInk ink = pitch is null ? DisplayInk.Secondary : isInTune ? DisplayInk.GoodText : DisplayInk.ReductionText;
        scene.Rectangle(X(-5), ScaleY - 9, X(5) - X(-5), 18, DisplayInk.Good, 0.22, 4.0);
        scene.HorizontalLine(ScaleY, ScaleLeft, ScaleRight, DisplayInk.Border, 2.0);
        for (int cents = -50; cents <= 50; cents += 10)
        {
            double length = cents is -50 or 0 or 50 ? 9.0 : 5.0;
            scene.VerticalLine(X(cents), ScaleY - length, ScaleY + length, cents == 0 ? DisplayInk.Primary : DisplayInk.Secondary, cents == 0 ? 2.0 : 1.0);
        }

        scene.Label("−50", ScaleLeft, ScaleY + 26, anchor: DisplayAnchor.Middle);
        scene.Label("0", X(0), ScaleY + 26, anchor: DisplayAnchor.Middle);
        scene.Label("+50", ScaleRight, ScaleY + 26, anchor: DisplayAnchor.Middle);
        string description;
        if (pitch is { } current)
        {
            double markerX = X(Math.Clamp(current.Cents, -50.0, 50.0));
            scene.Polygon([(markerX - 6, ScaleY - 20), (markerX + 6, ScaleY - 20), (markerX, ScaleY - 8)], ink);
            scene.VerticalLine(markerX, ScaleY - 9, ScaleY + 12, ink, 2.5);
            scene.Label(current.Note, X(0), 68, ink, DisplayAnchor.Middle, isValue: false, size: 40, isBold: true);
            scene.Label(current.Octave, X(0) + 4 + (current.Note.Length * 13), 68, ink, isValue: false, size: 15);
            string detail = current.FrequencyHz.ToString("0.0", context.Culture) + " Hz · " + (current.Cents >= 0 ? "+" : "−") + Math.Abs(current.Cents).ToString("0", context.Culture) + " ct";
            scene.Label(detail, Right, Top + 12, anchor: DisplayAnchor.End);
            string status = isInTune ? context.Text("in tune", "gestimmt") : current.Cents < 0 ? context.Text("too low", "zu tief") : context.Text("too high", "zu hoch");
            scene.Label(status, Left, Top + 12, ink, isValue: false);
            description = context.Text("Tuner: ", "Stimmgerät: ") + current.Note + current.Octave + ", " + detail + ", " + status;
        }
        else
        {
            scene.Label("–", X(0), 68, DisplayInk.Secondary, DisplayAnchor.Middle, isValue: false, size: 40, isBold: true);
            scene.Label(context.Text("Play a single note", "Spiel einen einzelnen Ton"), Left, Top + 12, isValue: false);
            description = context.Text("Tuner: no clear note", "Stimmgerät: kein klarer Ton");
        }

        scene.Label("A4 = " + context.Format("reference"), Right, Bottom, anchor: DisplayAnchor.End);
        return scene.Build(description);
    }

    private static double X(double cents) => ScaleLeft + ((ScaleRight - ScaleLeft) * (cents + 50.0) / 100.0);

    /// <summary>Note ohne Oktave, Oktave, Abweichung und Frequenz eines Messwerts.</summary>
    private readonly record struct PitchReadingSnapshot(string Note, string Octave, double Cents, double FrequencyHz)
    {
        public static PitchReadingSnapshot? From(Dsp.Analysis.PitchReading? reading)
        {
            if (reading is not { } pitch)
            {
                return null;
            }

            string name = pitch.NoteName;
            int split = name.IndexOfAny(['-', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9']);
            return split <= 0
                ? new PitchReadingSnapshot(name, string.Empty, pitch.Cents, pitch.FrequencyHz)
                : new PitchReadingSnapshot(name[..split], name[split..], pitch.Cents, pitch.FrequencyHz);
        }
    }
}
