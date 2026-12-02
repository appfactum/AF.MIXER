using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Kleine Bilder der Module und Modulatoren von AF Wave, aus den Reglern berechnet (keine Messung der Engine): die
/// gespielte Welle, Pegel von Sub und Rauschen, Frequenzgang der Filter mit Griff auf dem Cutoff, Stimmen, Ausgang,
/// LFO-Formen (auch gezeichnete) und die Schritte.
/// </summary>
internal static class WaveModuleVisuals
{
    private const int LinePoints = 96;
    private const double LowestHertz = 20.0;
    private const double HighestHertz = 20_000.0;
    private const double FloorDecibels = -48.0;
    private const double CeilingDecibels = 18.0;

    /// <summary>Die gespielte Welle des Oszillators (eine Periode, Warps angewendet).</summary>
    internal static ModuleVisualData Oscillator(IReadOnlyList<float> wave)
    {
        if (wave.Count < 2)
        {
            return ModuleVisualData.Empty;
        }

        List<VisualPoint> points = new(wave.Count);
        for (int index = 0; index < wave.Count; index++)
        {
            points.Add(new VisualPoint(index / (double)(wave.Count - 1), 0.5 + (0.45 * Math.Clamp(wave[index], -1.0f, 1.0f))));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Pegel von Sub und Rauschen (ausgeschaltet: kein Balken).</summary>
    internal static ModuleVisualData SubNoise(WaveParameters sound)
        => ModuleVisualData.BarsOf([sound.Sub.IsEnabled ? sound.Sub.Level : 0.0, sound.Noise.IsEnabled ? sound.Noise.Level : 0.0]);

    /// <summary>Frequenzgang eines Filters mit Griff auf dem Cutoff; ausgeschaltet eine flache Linie.</summary>
    internal static ModuleVisualData Filter(WaveFilterSettings filter)
    {
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            points.Add(new VisualPoint(x, ToY(filter.IsEnabled ? FilterDecibels(filter, FrequencyAt(x)) : 0.0)));
        }

        if (!filter.IsEnabled)
        {
            return ModuleVisualData.Line(points);
        }

        double cutoffX = PolyModuleVisuals.PositionOf(filter.CutoffHz);
        return ModuleVisualData.Line(points, new VisualPoint(cutoffX, ToY(FilterDecibels(filter, filter.CutoffHz))), fillsArea: true);
    }

    /// <summary>Pegel des Frequenzgangs in dB bei einer Frequenz (Näherung je Filtertyp, für Bild und Tests).</summary>
    internal static double FilterDecibels(WaveFilterSettings filter, double hertz)
    {
        double ratio = hertz / Math.Max(1.0, filter.CutoffHz);
        double octaves = Math.Log2(Math.Max(1e-6, ratio));
        double magnitude = filter.Type switch
        {
            WaveFilterType.Ladder24 or WaveFilterType.Curtis => LowPass(ratio, 4),
            WaveFilterType.Ladder12 or WaveFilterType.Ms => LowPass(ratio, 2),
            WaveFilterType.Multimode => Morph(ratio, filter.Morph),
            WaveFilterType.CombPlus => 0.55 + (0.45 * Math.Cos(2.0 * Math.PI * ratio)),
            WaveFilterType.CombMinus => 0.55 - (0.45 * Math.Cos(2.0 * Math.PI * ratio)),
            WaveFilterType.Formant => 0.15 + Peak(octaves, -0.6 + (0.4 * filter.Morph), 0.25) + (0.8 * Peak(octaves, 0.7 + (0.4 * filter.Morph), 0.2)),
            WaveFilterType.Phaser => 1.0 - (0.85 * Peak(octaves, 0.0, 0.18)) - (0.6 * Peak(octaves, 1.3, 0.18)),
            _ => 1.0,
        };

        // Resonanzspitze am Cutoff (bis etwa +15 dB) bei den Tief-, Band- und Hochpässen.
        double resonance = filter.Type is WaveFilterType.CombPlus or WaveFilterType.CombMinus or WaveFilterType.Formant or WaveFilterType.Disperser or WaveFilterType.Phaser
            ? 0.0
            : 15.0 * filter.Resonance * Peak(octaves, 0.0, 0.35 - (0.2 * filter.Resonance));
        return (20.0 * Math.Log10(Math.Max(1e-6, magnitude))) + resonance;
    }

    /// <summary>Zwei Perioden der LFO-Form (auch gezeichnete Formen); Verzögerung und Einblenden flachen den Anfang ab.</summary>
    internal static ModuleVisualData Lfo(WaveLfoSettings lfo)
    {
        double periodMilliseconds = 1_000.0 / Math.Max(0.01, lfo.IsTempoSynced ? 2.0 : lfo.RateHz);
        double totalMilliseconds = periodMilliseconds * 2.0;
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double time = x * totalMilliseconds;
            double value = Math.Clamp(WaveLfoPreview.ValueAt(lfo, (x * 2.0) % 1.0), -1.0, 1.0);
            double delayed = time < lfo.DelayMilliseconds ? 0.0 : 1.0;
            double fade = lfo.FadeMilliseconds <= 0.0 ? 1.0 : Math.Clamp((time - lfo.DelayMilliseconds) / lfo.FadeMilliseconds, 0.0, 1.0);
            points.Add(new VisualPoint(x, 0.5 + (0.42 * value * delayed * fade)));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Die Schritte als Balken (−1 … +1 auf 0 … 1).</summary>
    internal static ModuleVisualData Steps(WaveStepModulatorSettings steps)
        => ModuleVisualData.BarsOf([.. steps.Values.Take(Math.Clamp(steps.Length, 1, WaveStepModulatorSettings.MaximumSteps)).Select(value => 0.5 + (0.5 * value))]);

    /// <summary>Stimmen als Balken (Poly: bis 16 gezeigt, Mono und Legato: einer).</summary>
    internal static ModuleVisualData Voices(WaveParameters sound)
    {
        int count = sound.PlayMode == PolyphonicPlayMode.Poly ? Math.Clamp(sound.VoiceCount, 1, 16) : 1;
        return ModuleVisualData.BarsOf([.. Enumerable.Range(0, count).Select(index => 1.0 - (0.4 * index / 16.0))]);
    }

    /// <summary>Lautstärke, Bend-Bereich und Anschlagdynamik.</summary>
    internal static ModuleVisualData Output(WaveParameters sound)
        => ModuleVisualData.BarsOf([(sound.OutputGainDecibels + 36.0) / 48.0, sound.PitchBendRange / 24.0, sound.VelocityToAmplitude]);

    private static double FrequencyAt(double x) => LowestHertz * Math.Pow(HighestHertz / LowestHertz, x);

    private static double ToY(double decibels) => Math.Clamp((decibels - FloorDecibels) / (CeilingDecibels - FloorDecibels), 0.0, 1.0);

    private static double LowPass(double ratio, int order) => 1.0 / Math.Sqrt(1.0 + Math.Pow(ratio, 2 * order));

    private static double Peak(double octaves, double center, double width)
        => Math.Exp(-((octaves - center) * (octaves - center)) / (2.0 * width * width));

    // Multimode: 0 Tiefpass, 1 Bandpass, 2 Hochpass, 3 Kerbe (12 dB/Okt.), dazwischen überblendet.
    private static double Morph(double ratio, double mode)
    {
        double low = LowPass(ratio, 2);
        double high = ratio * ratio / Math.Sqrt(1.0 + Math.Pow(ratio, 4.0));
        double band = ratio / Math.Sqrt(1.0 + (ratio * ratio)) * low * 1.6;
        double notch = Math.Abs(1.0 - (ratio * ratio)) / Math.Sqrt(Math.Pow(1.0 - (ratio * ratio), 2.0) + (ratio * ratio));
        double[] shapes = [low, band, high, notch];
        double clamped = Math.Clamp(mode, 0.0, 3.0);
        int lower = (int)Math.Floor(clamped);
        int upper = Math.Min(3, lower + 1);
        double blend = clamped - lower;
        return (shapes[lower] * (1.0 - blend)) + (shapes[upper] * blend);
    }
}
