using System.Numerics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using static AF.Mixer.ViewModels.Devices.DisplayMath;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>
/// Gemeinsames Bild der Verzerrer (Overdrive, Distortion): links die Kennlinie bei dieser Verstärkung mit Griff am
/// Knie, rechts ein Sinus davor und danach.
/// </summary>
internal abstract class DriveDisplay : EffectDisplay
{
    private const double Box = 144.0;
    private const double PanelLeft = 160.0;

    /// <inheritdoc />
    public override bool IsLive => true;

    /// <summary>Bezeichner des Parameters für die Verstärkung (dB).</summary>
    protected abstract string GainParameter { get; }

    /// <summary>Bezeichner des Auswahl-Parameters, der die Kennlinie bestimmt.</summary>
    protected abstract string ShapeParameter { get; }

    /// <summary>Kleinster Eingang am Knie (begrenzt die Verstärkung beim Ziehen nach oben).</summary>
    protected abstract double LowestKneeInput { get; }

    /// <summary>Kennlinie wie im Effekt.</summary>
    protected abstract double Shape(double input, int variant);

    /// <summary>Satz für Screenreader.</summary>
    protected abstract string Describe(EffectDisplayContext context);

    /// <inheritdoc />
    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        double gain = Math.Pow(10.0, context.Value(GainParameter) / 20.0);
        int variant = (int)Math.Round(context.Value(ShapeParameter));
        double norm = Math.Max(1e-9, Math.Max(Math.Abs(Shape(gain, variant)), Math.Abs(Shape(-gain, variant))));
        scene.VerticalLine(x(0), Top, Top + Box);
        scene.HorizontalLine(y(0), Left, Left + Box);
        scene.Line([(x(-1), y(-1)), (x(1), y(1))], DisplayInk.Secondary, 1.0, isDashed: true, opacity: 0.5);
        scene.Line(Enumerable.Range(0, 121).Select(index => -1.0 + (index / 60.0)).Select(input => (x(input), y(Shape(gain * input, variant) / norm))), DisplayInk.Curve, 2.0);
        scene.Label(context.Format(ShapeParameter) + " · " + context.Format(GainParameter), Left + Box - 4, Top + Box - 5, anchor: DisplayAnchor.End, hasBackdrop: true);
        EffectLiveState live = context.Live;
        if (live.HasMeasurements && live.InputDecibels > -60.0)
        {
            double amplitude = Math.Min(1.0, Math.Pow(10.0, live.InputDecibels / 20.0));
            scene.Dot(x(amplitude), y(Shape(gain * amplitude, variant) / norm));
        }

        double kneeInput = Math.Clamp(1.0 / gain, LowestKneeInput, 1.0);
        scene.Handle(GainParameter, x(kneeInput), y(Shape(gain * kneeInput, variant) / norm), DisplayDragAxes.Horizontal);

        // Ein Sinus vor (gestrichelt) und nach der Verzerrung.
        scene.Rectangle(PanelLeft, Top, Right - PanelLeft, Box, DisplayInk.Panel, 0.35, 4.0);
        double center = Top + (Box / 2.0);
        scene.HorizontalLine(center, PanelLeft + 4, Right - 4);
        double[] xs = HistoryX(100, PanelLeft + 6, Right - 6);
        scene.Line(xs.Select((value, index) => (value, center - (Math.Sin(2.0 * Math.PI * index / 99.0) * 54.0))), DisplayInk.Secondary, 1.2, isDashed: true, opacity: 0.7);
        scene.Line(xs.Select((value, index) => (value, center - (Shape(gain * Math.Sin(2.0 * Math.PI * index / 99.0), variant) / norm * 54.0))), DisplayInk.Curve, 1.8);
        scene.Label(context.Text("Sine", "Sinus"), PanelLeft + 6, Top + 13, isValue: false);
        scene.Label(context.Text("before · after", "davor · danach"), Right - 4, Top + Box - 5, anchor: DisplayAnchor.End, isValue: false);
        return scene.Build(Describe(context));
    }

    /// <inheritdoc />
    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        if (handle != GainParameter)
        {
            return new Dictionary<string, double>();
        }

        double input = Math.Clamp(((x - Left) / Box * 2.0) - 1.0, LowestKneeInput, 1.0);
        return new Dictionary<string, double> { [GainParameter] = context.Clamp(GainParameter, 20.0 * Math.Log10(1.0 / input)) };
    }

    /// <inheritdoc />
    public override IReadOnlyList<string> ParametersOf(string handle) => [GainParameter];

    private static double x(double value) => Left + ((value + 1.0) / 2.0 * Box);

    private static double y(double value) => Top + ((1.0 - value) / 2.0 * Box);
}

/// <summary>Overdrive: weiche, leicht unsymmetrische Kennlinie.</summary>
internal sealed class OverdriveDisplay : DriveDisplay
{
    protected override string GainParameter => "drive";

    protected override string ShapeParameter => "character";

    protected override double LowestKneeInput => 0.01;

    protected override double Shape(double input, int variant) => GuitarShapes.Overdrive(input);

    protected override string Describe(EffectDisplayContext context)
        => context.Text("Overdrive: ", "Overdrive: ") + context.Format("character") + context.Text(" with ", " mit ") + context.Format("drive") + context.Text(" drive", " Antrieb");
}

/// <summary>Distortion: harte Kennlinie je nach Dioden-Art.</summary>
internal sealed class DistortionDisplay : DriveDisplay
{
    protected override string GainParameter => "gain";

    protected override string ShapeParameter => "diode";

    protected override double LowestKneeInput => 0.003;

    protected override double Shape(double input, int variant) => GuitarShapes.Distortion(input, variant);

    protected override string Describe(EffectDisplayContext context)
        => context.Text("Distortion: ", "Distortion: ") + context.Format("diode") + context.Text(" diodes with ", "-Dioden mit ") + context.Format("gain");
}

/// <summary>
/// Verstärker: links der Lautsprecher von vorn mit dem Mikrofon (Punkt zur Seite ziehen: zur Mitte heller, zum Rand
/// weicher), rechts der Frequenzgang aus Klangregelung und Box.
/// </summary>
internal sealed class AmpDisplay : EffectDisplay
{
    private const double SpeakerX = 62.0;
    private const double SpeakerY = 82.0;
    private const double SpeakerRadius = 52.0;
    private const double MicReach = SpeakerRadius * 0.9;
    private const double CurveLeft = 128.0;
    private const double CurveTop = Top + 22.0;
    private const double LowestHz = 60.0;
    private const double HighestHz = 12_000.0;
    private const double DisplaySampleRate = 48_000.0;

    /// <inheritdoc />
    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        int model = (int)Math.Round(context.Value("model"));
        int cabinet = (int)Math.Round(context.Value("cabinet"));
        double mic = context.Value("mic");
        bool hasCabinet = cabinet != AmpVoicing.CabinetOff;

        // Lautsprecher: Korb, Sicke, Staubkappe.
        double opacity = hasCabinet ? 1.0 : 0.35;
        scene.Polygon(circle(SpeakerX, SpeakerY, SpeakerRadius), DisplayInk.Panel, 0.6 * opacity);
        scene.Line(circle(SpeakerX, SpeakerY, SpeakerRadius), DisplayInk.Secondary, 1.2, opacity: 0.7 * opacity);
        scene.Line(circle(SpeakerX, SpeakerY, SpeakerRadius * 0.66), DisplayInk.Grid, 1.0, opacity: opacity);
        scene.Polygon(circle(SpeakerX, SpeakerY, SpeakerRadius * 0.26), DisplayInk.FillSoft, opacity);
        if (hasCabinet)
        {
            double micX = SpeakerX + (Math.Clamp(mic, 0.0, 100.0) / 100.0 * MicReach);
            scene.Handle("mic", micX, SpeakerY, DisplayDragAxes.Horizontal, 6.0);
            scene.Label(context.Text("Mic ", "Mikrofon ") + context.Format("mic"), SpeakerX, Bottom - 2, anchor: DisplayAnchor.Middle);
        }
        else
        {
            scene.Label(context.Text("No cabinet", "Ohne Box"), SpeakerX, Bottom - 2, anchor: DisplayAnchor.Middle, isValue: false);
        }

        // Frequenzgang: Klangregelung, dazu die Box.
        BiquadFilter[] tone = [new(), new(), new(), new()];
        BiquadFilter[] cabinetFilters = [new(), new(), new(), new(), new(), new()];
        AmpVoicing.ConfigureTone(tone, model, context.Value("bass"), context.Value("mid"), context.Value("treble"), context.Value("presence"), DisplaySampleRate);
        AmpVoicing.ConfigureCabinet(cabinetFilters, cabinet, mic, model == AmpVoicing.BassModel, DisplaySampleRate);
        double zeroY = decibelsToY(0.0);
        foreach (double frequency in (double[])[100.0, 1_000.0, 10_000.0])
        {
            scene.VerticalLine(FrequencyToX(frequency, LowestHz, HighestHz, CurveLeft, Right), CurveTop, Bottom);
        }

        scene.HorizontalLine(zeroY, CurveLeft, Right);
        List<(double X, double Y)> curve = [];
        for (int index = 0; index < 90; index++)
        {
            double frequency = LowestHz * Math.Pow(HighestHz / LowestHz, index / 89.0);
            double decibels = tone.Sum(filter => filter.MagnitudeDecibelsAt(frequency, DisplaySampleRate));
            if (hasCabinet)
            {
                decibels += cabinetFilters.Sum(filter => filter.MagnitudeDecibelsAt(frequency, DisplaySampleRate));
            }

            curve.Add((FrequencyToX(frequency, LowestHz, HighestHz, CurveLeft, Right), decibelsToY(decibels)));
        }

        scene.Area(curve, Bottom, DisplayInk.FillSoft, 0.5);
        scene.Line(curve, DisplayInk.Curve, 2.0);
        string title = context.Format("model") + " · " + context.Format("cabinet");
        scene.Label(title, Right - 4, Top + 10, anchor: DisplayAnchor.End);
        scene.Label("100", FrequencyToX(100.0, LowestHz, HighestHz, CurveLeft, Right) + 3, Bottom - 3);
        scene.Label("1k", FrequencyToX(1_000.0, LowestHz, HighestHz, CurveLeft, Right) + 3, Bottom - 3);
        scene.Label("10k", FrequencyToX(10_000.0, LowestHz, HighestHz, CurveLeft, Right) - 3, Bottom - 3, anchor: DisplayAnchor.End);
        return scene.Build(context.Text("Amp: ", "Verstärker: ") + title + context.Text(", gain ", ", Gain ") + context.Format("gain")
            + (hasCabinet ? context.Text(", microphone ", ", Mikrofon ") + context.Format("mic") : string.Empty));
    }

    /// <inheritdoc />
    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
        => handle == "mic"
            ? new Dictionary<string, double> { ["mic"] = context.Clamp("mic", (x - SpeakerX) / MicReach * 100.0) }
            : new Dictionary<string, double>();

    /// <inheritdoc />
    public override IReadOnlyList<string> ParametersOf(string handle) => ["mic"];

    // Pegel (−24 … +12 dB) → y.
    private static double decibelsToY(double decibels) => Bottom - ((Math.Clamp(decibels, -24.0, 12.0) + 24.0) / 36.0 * (Bottom - CurveTop));

    private static IEnumerable<(double X, double Y)> circle(double centerX, double centerY, double radius)
        => Enumerable.Range(0, 49).Select(index => (centerX + (radius * Math.Cos(index / 48.0 * 2.0 * Math.PI)), centerY + (radius * Math.Sin(index / 48.0 * 2.0 * Math.PI))));
}

/// <summary>
/// Wah: der Frequenzgang bei der Pedalstellung, gestrichelt die Grenzen des Bereichs. Den Punkt zur Seite ziehen stellt
/// das Pedal. Bei Hüllkurve oder Takt zeigt violett, wo das Filter gerade steht.
/// </summary>
internal sealed class WahDisplay : EffectDisplay
{
    private const double LowestHz = 100.0;
    private const double HighestHz = 6_000.0;
    private const double CurveTop = Top + 22.0;

    /// <inheritdoc />
    public override bool IsLive => true;

    /// <inheritdoc />
    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        int mode = (int)Math.Round(context.Value("mode"));
        int range = (int)Math.Round(context.Value("range"));
        double quality = WahEffect.Quality(context.Value("resonance"));
        double mix = context.Value("mix") / 100.0;
        double frequency = WahEffect.FrequencyAt(context.Value("pedal") / 100.0, range);
        foreach (double gridFrequency in (double[])[200.0, 500.0, 1_000.0, 2_000.0, 5_000.0])
        {
            scene.VerticalLine(x(gridFrequency), CurveTop, Bottom);
        }

        scene.HorizontalLine(decibelsToY(0.0), Left, Right);
        double rangeLow = x(WahEffect.FrequencyAt(0.0, range));
        double rangeHigh = x(WahEffect.FrequencyAt(1.0, range));
        scene.VerticalLine(rangeLow, CurveTop, Bottom, DisplayInk.Secondary, 1.0, isDashed: true, opacity: 0.6);
        scene.VerticalLine(rangeHigh, CurveTop, Bottom, DisplayInk.Secondary, 1.0, isDashed: true, opacity: 0.6);
        scene.Rectangle(rangeLow, CurveTop - 8, rangeHigh - rangeLow, 4, DisplayInk.FillSoft, 0.8, 2.0);
        if (mode != WahEffect.PedalMode)
        {
            double top = WahEffect.FrequencyAt((context.Value("pedal") / 100.0) + (context.Value("movement") / 100.0 * (1.0 - (context.Value("pedal") / 100.0))), range);
            scene.Rectangle(x(frequency), CurveTop - 8, Math.Max(1.0, x(top) - x(frequency)), 4, DisplayInk.Modulation, 0.5, 2.0);
            EffectLiveState live = context.Live;
            if (live.HasMeasurements && double.IsFinite(live.CurrentCutoffHertz))
            {
                scene.Line(curve(live.CurrentCutoffHertz, quality, mix), DisplayInk.ModulationText, 1.4, opacity: 0.9);
                scene.Dot(x(live.CurrentCutoffHertz), CurveTop - 6, DisplayInk.ModulationText);
            }
        }

        scene.Line(curve(frequency, quality, mix), DisplayInk.Curve, 2.0);
        scene.Handle("pedal", x(frequency), decibelsToY(response(frequency, frequency, quality, mix)), DisplayDragAxes.Horizontal);
        scene.Label(context.Format("mode") + " · " + context.Format("range"), Left + 4, Top + 10);
        scene.Label(context.Text("Pedal ", "Pedal ") + context.Format("pedal"), Right - 4, Top + 10, anchor: DisplayAnchor.End);
        return scene.Build(context.Text("Wah: ", "Wah: ") + context.Format("mode") + context.Text(", pedal ", ", Pedal ") + context.Format("pedal")
            + context.Text(" at ", " bei ") + Math.Round(frequency).ToString(context.Culture) + " Hz");
    }

    /// <inheritdoc />
    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
    {
        if (handle != "pedal")
        {
            return new Dictionary<string, double>();
        }

        int range = (int)Math.Round(context.Value("range"));
        double frequency = XToFrequency(x, LowestHz, HighestHz);
        return new Dictionary<string, double> { ["pedal"] = context.Clamp("pedal", WahEffect.PositionAt(frequency, range) * 100.0) };
    }

    /// <inheritdoc />
    public override IReadOnlyList<string> ParametersOf(string handle) => ["pedal"];

    /// <summary>Frequenzgang wie im Effekt (analog gerechnet) in dB: Bandpass mit Spitze 0 dB plus ein Viertel Tiefpass.</summary>
    private static double response(double frequency, double center, double quality, double mix)
    {
        double damping = 1.0 / quality;
        double ratio = frequency / center;
        Complex denominator = new(1.0 - (ratio * ratio), ratio * damping);
        Complex bandPass = new Complex(0.0, ratio) / denominator;
        Complex lowPass = Complex.One / denominator;
        Complex wet = (bandPass * damping) + (lowPass * damping * 0.25);
        Complex total = (wet * mix) + (1.0 - mix);
        return 20.0 * Math.Log10(Math.Max(1e-6, total.Magnitude));
    }

    private static IEnumerable<(double X, double Y)> curve(double center, double quality, double mix)
        => Enumerable.Range(0, 100).Select(index => LowestHz * Math.Pow(HighestHz / LowestHz, index / 99.0))
            .Select(frequency => (x(frequency), decibelsToY(response(frequency, center, quality, mix))));

    private static double x(double frequency) => FrequencyToX(frequency, LowestHz, HighestHz);

    // Pegel (−30 … +6 dB) → y.
    private static double decibelsToY(double decibels) => Bottom - ((Math.Clamp(decibels, -30.0, 6.0) + 30.0) / 36.0 * (Bottom - CurveTop));
}
