using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Bilder der eingebauten Effekte (EQ zeichnet seine Kurve selbst; Plugins haben ihre eigene Oberfläche).</summary>
public static class EffectDisplays
{
    private static readonly Dictionary<string, Func<EffectDisplay>> Factories = new(StringComparer.Ordinal)
    {
        [CompressorEffect.Kind] = () => new CompressorDisplay(),
        [GateEffect.Kind] = () => new GateDisplay(),
        [DeEsserEffect.Kind] = () => new DeEsserDisplay(),
        [MultibandCompressorEffect.Kind] = () => new MultibandDisplay(),
        [LimiterEffect.Kind] = () => new LimiterDisplay(),
        [SaturationEffect.Kind] = () => new SaturationDisplay(),
        [OverdriveEffect.Kind] = () => new OverdriveDisplay(),
        [DistortionEffect.Kind] = () => new DistortionDisplay(),
        [AmpEffect.Kind] = () => new AmpDisplay(),
        [VocoderEffect.Kind] = () => new VocoderDisplay(),
        [WahEffect.Kind] = () => new WahDisplay(),
        [FilterEffect.Kind] = () => new FilterDisplay(),
        [ReverbEffect.Kind] = () => new ReverbDisplay(),
        [ConvolutionReverbEffect.Kind] = () => new ConvolutionDisplay(),
        [DelayEffect.Kind] = () => new DelayDisplay(),
        [ChorusEffect.Kind] = () => new ChorusDisplay(),
        [PhaserEffect.Kind] = () => new PhaserDisplay(),
        [PumpEffect.Kind] = () => new PumpDisplay(),
        [TremoloEffect.Kind] = () => new TremoloDisplay(),
        [BuildUpEffect.Kind] = () => new BuildUpDisplay(),
        [TunerEffect.Kind] = () => new TunerDisplay(),
    };

    /// <summary>Effektarten mit Bild.</summary>
    public static IReadOnlyCollection<string> Kinds => Factories.Keys;

    /// <summary>Bild einer Effektart (null: keins).</summary>
    public static EffectDisplay? For(string kindIdentifier) => Factories.TryGetValue(kindIdentifier, out Func<EffectDisplay>? factory) ? factory() : null;
}

/// <summary>Gemeinsame Rechnungen der Bilder.</summary>
internal static class DisplayMath
{
    /// <summary>Linker Rand der Zeichenfläche.</summary>
    public const double Left = 8.0;

    /// <summary>Rechter Rand der Zeichenfläche.</summary>
    public const double Right = DisplaySceneBuilder.Width - 8.0;

    /// <summary>Oberer Rand.</summary>
    public const double Top = 8.0;

    /// <summary>Unterer Rand.</summary>
    public const double Bottom = DisplaySceneBuilder.Height - 8.0;

    /// <summary>Frequenz → x (logarithmisch).</summary>
    public static double FrequencyToX(double frequencyHz, double lowestHz = 20.0, double highestHz = 20_000.0, double x0 = Left, double x1 = Right)
        => x0 + ((x1 - x0) * Math.Log(Math.Max(frequencyHz, 1e-3) / lowestHz) / Math.Log(highestHz / lowestHz));

    /// <summary>x → Frequenz (logarithmisch).</summary>
    public static double XToFrequency(double x, double lowestHz = 20.0, double highestHz = 20_000.0, double x0 = Left, double x1 = Right)
        => lowestHz * Math.Pow(highestHz / lowestHz, Math.Clamp((x - x0) / (x1 - x0), 0.0, 1.0));

    /// <summary>Frequenzen für Kurven (logarithmisch, 20 Hz … 20 kHz).</summary>
    public static IReadOnlyList<double> CurveFrequencies { get; } = [.. Enumerable.Range(0, 120).Select(index => 20.0 * Math.Pow(1_000.0, index / 119.0))];

    /// <summary>Raster bei 100 Hz, 1 kHz und 10 kHz mit Beschriftung.</summary>
    public static void FrequencyGrid(DisplaySceneBuilder scene, double top = Top, double bottom = Bottom, bool withLabels = true)
    {
        foreach ((double frequency, string text) in new[] { (100.0, "100"), (1_000.0, "1 k"), (10_000.0, "10 k") })
        {
            double x = FrequencyToX(frequency);
            scene.VerticalLine(x, top, bottom);
            if (withLabels)
            {
                scene.Label(text, x + 3, bottom - 3);
            }
        }
    }

    /// <summary>Spektrum als zurückhaltende Fläche (−90…0 dBFS auf <paramref name="top"/>…<paramref name="bottom"/>).</summary>
    public static void Spectrum(DisplaySceneBuilder scene, IReadOnlyList<double> spectrum, double top, double bottom, double opacity, double lowestHz = 20.0, double highestHz = 20_000.0)
    {
        IReadOnlyList<double> frequencies = EffectViewModel.CurveFrequencies;
        if (spectrum.Count < 2)
        {
            return;
        }

        List<(double X, double Y)> points = [];
        for (int index = 0; index < spectrum.Count && index < frequencies.Count; index++)
        {
            if (frequencies[index] < lowestHz || frequencies[index] > highestHz)
            {
                continue;
            }

            double level = Math.Clamp((spectrum[index] + 90.0) / 90.0, 0.0, 1.0);
            points.Add((FrequencyToX(frequencies[index], lowestHz, highestHz), bottom - (level * (bottom - top))));
        }

        if (points.Count > 1)
        {
            scene.Area(points, bottom, DisplayInk.Secondary, opacity);
        }
    }

    /// <summary>Gleichmäßig verteilte x-Werte für einen Verlauf.</summary>
    public static double[] HistoryX(int count, double x0, double x1) => [.. Enumerable.Range(0, count).Select(index => x0 + ((x1 - x0) * index / Math.Max(1, count - 1)))];

    /// <summary>Hinweis in der Mitte, solange noch nichts gemessen wurde.</summary>
    public static void IdleHint(DisplaySceneBuilder scene, EffectDisplayContext context, double centerX, double y)
        => scene.Label(context.Text("Play to see the level", "Beim Abspielen: der Pegelverlauf"), centerX, y, DisplayInk.Secondary, DisplayAnchor.Middle, isValue: false);

    /// <summary>Kleinster schöner Zeitbereich (Sekunden), der <paramref name="seconds"/> fasst.</summary>
    public static double NiceSeconds(double seconds)
    {
        foreach (double candidate in new[] { 0.25, 0.5, 1.0, 1.5, 2.0, 3.0, 4.0, 6.0, 8.0, 12.0, 16.0 })
        {
            if (candidate >= seconds)
            {
                return candidate;
            }
        }

        return 20.0;
    }

    /// <summary>Raster in Sekunden über eine Achse (Linien und Beschriftungen „1 s“).</summary>
    public static void TimeGrid(DisplaySceneBuilder scene, EffectDisplayContext context, double axisSeconds, Func<double, double> timeToX, double top, double bottom, double labelY)
    {
        double step = axisSeconds <= 0.5 ? 0.1 : axisSeconds <= 1.5 ? 0.25 : axisSeconds <= 4.0 ? 1.0 : axisSeconds <= 8.0 ? 2.0 : 4.0;
        scene.Label("0", Left + 2, labelY, isValue: true);
        for (double time = step; time < axisSeconds - (step * 0.2); time += step)
        {
            double x = timeToX(time);
            scene.VerticalLine(x, top, bottom);
            string text = step < 1.0 ? (time * 1_000.0).ToString("0", context.Culture) + " ms" : time.ToString("0", context.Culture) + " s";
            if (step >= 1.0 || Math.Abs((time / (step * 2.0)) - Math.Round(time / (step * 2.0))) < 1e-6)
            {
                scene.Label(text, x + 3, labelY);
            }
        }
    }

    /// <summary>Kleines, wiederholbares Rauschen (−1…1) für Texturen.</summary>
    public static double Noise(int index)
    {
        uint hash = (uint)index * 2_654_435_761u;
        hash ^= hash >> 13;
        hash *= 1_274_126_177u;
        hash ^= hash >> 16;
        return ((hash & 0xFFFF) / 32_767.5) - 1.0;
    }
}
