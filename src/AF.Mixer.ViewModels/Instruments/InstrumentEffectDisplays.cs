using System.Globalization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.ViewModels.Devices;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Bilder der Effekte, die in Instrumenten eingebaut sind (Seite „Effekte“ von AF Wave, AF Poly, AF Saw). Die
/// Instrumente rechnen mit denselben Effekten wie die Effekt-Kette – deshalb zeichnen hier dieselben Bilder, gespeist
/// mit den Werten des Instruments. Die Bilder zeigen nur an (ohne Griffe zum Ziehen).
/// </summary>
public static class InstrumentEffectDisplays
{
    /// <summary>Verzerrung: Kennlinie nach Antrieb und Charakter.</summary>
    /// <param name="amount">Stärke 0 … 1.</param>
    /// <param name="character">0 Band, 1 Röhre, 2 Clipper.</param>
    /// <param name="tone">Klangfarbe −1 … 1.</param>
    /// <param name="mix">Mischung 0 … 1.</param>
    /// <param name="culture">Sprache der Beschriftung.</param>
    public static DisplayScene Drive(double amount, int character, double tone, double mix, CultureInfo culture) => Build(SaturationEffect.Kind, new()
    {
        ["drive"] = amount * 36.0,
        ["character"] = character,
        ["tone"] = tone * 12.0,
        ["output"] = 0.0,
        ["mix"] = mix * 100.0,
    }, culture);

    /// <summary>Chorus: die Verzögerung pendelt um ihre Mitte.</summary>
    /// <param name="rateHz">Tempo in Hz.</param>
    /// <param name="depthMilliseconds">Hub in ms.</param>
    /// <param name="delayMilliseconds">Mittlere Verzögerung in ms.</param>
    /// <param name="feedback">Rückkopplung −1 … 1.</param>
    /// <param name="mix">Mischung 0 … 1.</param>
    /// <param name="culture">Sprache der Beschriftung.</param>
    public static DisplayScene Chorus(double rateHz, double depthMilliseconds, double delayMilliseconds, double feedback, double mix, CultureInfo culture) => Build(ChorusEffect.Kind, new()
    {
        ["rate"] = rateHz,
        ["depth"] = depthMilliseconds,
        ["delay"] = delayMilliseconds,
        ["feedback"] = feedback * 100.0,
        ["mix"] = mix * 100.0,
    }, culture);

    /// <summary>Delay: die Wiederholungen über die Zählzeiten.</summary>
    /// <param name="syncBeats">Länge einer Wiederholung in Schlägen bei Takt-Sync; null: freie Zeit.</param>
    /// <param name="timeMilliseconds">Freie Zeit in ms.</param>
    /// <param name="feedback">Rückkopplung 0 … 1.</param>
    /// <param name="isPingPong">Abwechselnd links und rechts.</param>
    /// <param name="highCutHz">Höhensperre.</param>
    /// <param name="mix">Mischung 0 … 1.</param>
    /// <param name="tempo">Tempo des Lieds (für die freie Zeit).</param>
    /// <param name="culture">Sprache der Beschriftung.</param>
    public static DisplayScene Delay(double? syncBeats, double timeMilliseconds, double feedback, bool isPingPong, double highCutHz, double mix, double tempo, CultureInfo culture)
    {
        // Takte, die die Effekt-Kette nicht als Auswahl kennt, erscheinen als freie Zeit derselben Länge.
        int division = syncBeats is double beats ? NoteDivisions.IndexOf(beats) : -1;
        double safeTempo = tempo > 0.0 ? tempo : 120.0;
        return Build(DelayEffect.Kind, new()
        {
            ["sync"] = division >= 0 ? division : NoteDivisions.All.Count,
            ["time"] = syncBeats is double length && division < 0 ? Math.Clamp(length * 60_000.0 / safeTempo, 1.0, 2_000.0) : timeMilliseconds,
            ["feedback"] = feedback * 100.0,
            ["pingPong"] = isPingPong ? 1.0 : 0.0,
            ["lowCut"] = 150.0,
            ["highCut"] = highCutHz,
            ["mix"] = mix * 100.0,
        }, culture, safeTempo);
    }

    /// <summary>Hall: wie der Nachhall ausklingt.</summary>
    /// <param name="size">Größe 0 … 1.</param>
    /// <param name="decaySeconds">Nachhall in s.</param>
    /// <param name="damping">Dämpfung 0 … 1.</param>
    /// <param name="preDelayMilliseconds">Vorverzögerung in ms.</param>
    /// <param name="lowCutHz">Tiefensperre.</param>
    /// <param name="mix">Mischung 0 … 1.</param>
    /// <param name="culture">Sprache der Beschriftung.</param>
    public static DisplayScene Reverb(double size, double decaySeconds, double damping, double preDelayMilliseconds, double lowCutHz, double mix, CultureInfo culture) => Build(ReverbEffect.Kind, new()
    {
        ["size"] = size * 100.0,
        ["decay"] = decaySeconds,
        ["damping"] = damping * 100.0,
        ["preDelay"] = preDelayMilliseconds,
        ["lowCut"] = lowCutHz,
        ["width"] = 100.0,
        ["mix"] = mix * 100.0,
    }, culture);

    /// <summary>
    /// Mono-Bass: Frequenzachse – alles unter der Grenze liegt mittig (gefüllt), darüber bleibt die Breite des Klangs.
    /// </summary>
    /// <param name="frequencyHz">Grenze in Hz.</param>
    /// <param name="culture">Sprache der Beschriftung.</param>
    public static DisplayScene MonoBass(double frequencyHz, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        bool isGerman = culture.TwoLetterISOLanguageName == "de";
        DisplaySceneBuilder scene = new();
        double left = DisplayMath.Left;
        double right = DisplayMath.Right;
        double top = DisplayMath.Top + 22.0;
        double bottom = DisplayMath.Bottom - 14.0;
        double middle = (top + bottom) / 2.0;
        double hertz = Math.Clamp(frequencyHz, 20.0, 2_000.0);
        double x = DisplayMath.FrequencyToX(hertz);
        DisplayMath.FrequencyGrid(scene, top, bottom);

        // Breite des Klangs über der Frequenz: unter der Grenze eine Linie in der Mitte, darüber öffnet sie sich.
        const double Spread = 34.0;
        List<(double X, double Y)> upper = [];
        List<(double X, double Y)> lower = [];
        foreach (double frequency in DisplayMath.CurveFrequencies)
        {
            // Weicher Übergang über etwa eine Oktave.
            double octaves = Math.Log2(frequency / hertz);
            double width = 1.0 / (1.0 + Math.Exp(-octaves * 6.0));
            double px = DisplayMath.FrequencyToX(frequency);
            upper.Add((px, middle - (width * Spread)));
            lower.Add((px, middle + (width * Spread)));
        }

        scene.Polygon(upper.Concat(Enumerable.Reverse(lower)), DisplayInk.Fill, 0.22);
        scene.Line(upper, DisplayInk.Curve, 1.8);
        scene.Line(lower, DisplayInk.Curve, 1.8);
        scene.Rectangle(left, top, Math.Max(0.0, x - left), bottom - top, DisplayInk.Accent, 0.12);
        scene.VerticalLine(x, top, bottom, DisplayInk.Accent, 1.6);
        scene.Label("Mono", Math.Max(left + 4.0, x - 6.0), top + 12.0, DisplayInk.Accent, DisplayAnchor.End, isValue: false, isBold: true);
        scene.Label("Stereo", Math.Min(right - 4.0, x + 6.0), top + 12.0, DisplayInk.Secondary, DisplayAnchor.Start, isValue: false);
        string value = hertz.ToString("0", culture) + " Hz";
        scene.Label(value, right - 4.0, DisplayMath.Top + 13.0, anchor: DisplayAnchor.End);
        return scene.Build((isGerman ? "Mono-Bass: alles unter " : "Mono bass: everything below ") + value + (isGerman ? " liegt mittig" : " is centred"));
    }

    /// <summary>Verzerrung von AF Wave.</summary>
    public static DisplayScene Drive(Dsp.Instruments.Wave.WaveDriveSettings drive, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(drive);
        return Drive(drive.Amount, (int)drive.Type, drive.Tone, drive.Mix, culture);
    }

    /// <summary>Chorus von AF Wave (Tiefe 0 … 1 wie im Instrument auf Hub und Verzögerung umgerechnet).</summary>
    public static DisplayScene Chorus(Dsp.Instruments.Wave.WaveChorusSettings chorus, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(chorus);
        return Chorus(chorus.RateHz, 0.1 * Math.Pow(100.0, chorus.Depth), 7.0 + (chorus.Depth * 8.0), chorus.Feedback, chorus.Mix, culture);
    }

    /// <summary>Chorus von AF Poly und AF Saw (feste Modi; „Aus“ zeigt Modus I).</summary>
    public static DisplayScene Chorus(Dsp.Instruments.Poly.PolyChorusSettings chorus, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(chorus);
        Dsp.Instruments.Poly.PolyChorusMode mode = chorus.Mode == Dsp.Instruments.Poly.PolyChorusMode.Off ? Dsp.Instruments.Poly.PolyChorusMode.One : chorus.Mode;
        (double center, double depth) = Dsp.Instruments.Poly.PolyChorusSettings.DelayMilliseconds(mode);
        return Chorus(Dsp.Instruments.Poly.PolyChorusSettings.RateHz(mode), depth, center, 0.0, chorus.Mix, culture);
    }

    /// <summary>Delay der Instrumente.</summary>
    public static DisplayScene Delay(Dsp.Instruments.Wave.WaveDelaySettings delay, CultureInfo culture, double tempo = 120.0)
    {
        ArgumentNullException.ThrowIfNull(delay);
        return Delay(delay.IsTempoSynced ? Dsp.Instruments.Wave.WaveSync.Beats(delay.Division) : null, delay.TimeMilliseconds, delay.Feedback, delay.IsPingPong, delay.HighCutHz, delay.Mix, tempo, culture);
    }

    /// <summary>Hall der Instrumente.</summary>
    public static DisplayScene Reverb(Dsp.Instruments.Wave.WaveReverbSettings reverb, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(reverb);
        return Reverb(reverb.Size, reverb.DecaySeconds, reverb.Damping, reverb.PreDelayMilliseconds, reverb.LowCutHz, reverb.Mix, culture);
    }

    private static DisplayScene Build(string kind, Dictionary<string, double> values, CultureInfo culture, double tempo = 120.0)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (EffectDisplays.For(kind) is not { } display || EffectCatalog.Find(kind) is not { } info)
        {
            return DisplayScene.Empty;
        }

        IReadOnlyList<EffectParameterInfo> parameters = Parameters(info);
        EffectParameterInfo? Info(string identifier) => parameters.FirstOrDefault(parameter => parameter.Identifier == identifier);
        double Value(string identifier) => values.TryGetValue(identifier, out double value)
            ? Info(identifier)?.Clamp(value) ?? value
            : Info(identifier)?.DefaultValue ?? 0.0;
        DisplayScene scene = display.Build(new EffectDisplayContext(Value, Info, culture, new EffectLiveState { Tempo = tempo }));

        // Nur Anzeige: Die Regler stehen darunter, Griffe zum Ziehen gibt es hier nicht.
        return scene with { Handles = [] };
    }

    private static readonly Dictionary<string, IReadOnlyList<EffectParameterInfo>> ParameterCache = new(StringComparer.Ordinal);

    private static IReadOnlyList<EffectParameterInfo> Parameters(EffectKindInfo info)
    {
        lock (ParameterCache)
        {
            if (!ParameterCache.TryGetValue(info.Identifier, out IReadOnlyList<EffectParameterInfo>? parameters))
            {
                parameters = info.Create().Parameters;
                ParameterCache[info.Identifier] = parameters;
            }

            return parameters;
        }
    }
}
