using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Vocoder;
using static AF.Mixer.ViewModels.Devices.DisplayMath;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>
/// Vocoder: ein Balken je Band mit dem Pegel der Stimme, so breit wie das Band liegt; der Griff verschiebt den Formant.
/// Zischt die Stimme, leuchtet das S.
/// </summary>
internal sealed class VocoderDisplay : EffectDisplay
{
    private const double BarsTop = Top + 26.0;
    private const double HandleY = Top + 19.0;
    private const double SemitoneWidth = 8.0;

    /// <inheritdoc />
    public override bool IsLive => true;

    /// <inheritdoc />
    public override DisplayScene Build(EffectDisplayContext context)
    {
        DisplaySceneBuilder scene = new();
        int count = VocoderSettings.BandCounts[Math.Clamp((int)Math.Round(context.Value("bands")), 0, VocoderSettings.BandCounts.Count - 1)];
        EffectLiveState live = context.Live;
        double width = (Right - Left) / count;
        for (int band = 0; band < count; band++)
        {
            double level = live.VoiceBands.Count == count ? Math.Clamp(live.VoiceBands[band], 0.0, 1.0) : 0.0;
            double x = Left + (band * width) + 0.75;
            scene.Rectangle(x, BarsTop, width - 1.5, Bottom - BarsTop, DisplayInk.FillSoft, 0.35, 1.5);
            scene.Rectangle(x, Bottom - Math.Max(2.0, level * (Bottom - BarsTop)), width - 1.5, Math.Max(2.0, level * (Bottom - BarsTop)), DisplayInk.Fill, 0.9, 1.5);
        }

        double center = (Left + Right) / 2.0;
        double formant = context.Value("formant");
        scene.HorizontalLine(HandleY, center - (12.0 * SemitoneWidth), center + (12.0 * SemitoneWidth));
        scene.VerticalLine(center, HandleY - 3.0, HandleY + 3.0);
        scene.Handle("formant", center + (formant * SemitoneWidth), HandleY, DisplayDragAxes.Horizontal);
        scene.Label(context.Text("Formant ", "Formant ") + context.Format("formant"), Left + 4, Top + 8);
        scene.Label("S", Right - 4, Top + 8, live.IsVoiceUnvoiced ? DisplayInk.ModulationText : DisplayInk.Secondary, DisplayAnchor.End);
        return scene.Build(context.Text("Vocoder with ", "Vocoder mit ") + count.ToString(context.Culture) + context.Text(" bands, formant ", " Bändern, Formant ") + context.Format("formant"));
    }

    /// <inheritdoc />
    public override IReadOnlyDictionary<string, double> Drag(string handle, double x, double y, EffectDisplayContext context)
        => handle == "formant"
            ? new Dictionary<string, double> { ["formant"] = context.Clamp("formant", (x - ((Left + Right) / 2.0)) / SemitoneWidth) }
            : new Dictionary<string, double>();

    /// <inheritdoc />
    public override IReadOnlyList<string> ParametersOf(string handle) => ["formant"];
}
