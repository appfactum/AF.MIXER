using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Bilder der Module von AF Poly, aus den Reglern berechnet (keine Messung der Engine): Wellenform der Oszillatoren,
/// Frequenzgang des Filters mit Griff für Cutoff und Resonanz, Hüllkurven, Pegel, Stimmen und LFO-Formen.
/// </summary>
internal static class PolyModuleVisuals
{
    private const int LinePoints = 96;
    private const double LowestHertz = 20.0;
    private const double HighestHertz = 20_000.0;
    private const double FloorDecibels = -48.0;
    private const double CeilingDecibels = 18.0;

    /// <summary>Zwei Perioden der gemischten Welle (Säge, Puls mit Pulsbreite, Dreieck).</summary>
    internal static ModuleVisualData Oscillator(PolyOscillatorSettings oscillator)
    {
        double total = oscillator.Saw + oscillator.Pulse + oscillator.Triangle;
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double phase = (x * 2.0) % 1.0;
            double saw = 1.0 - (2.0 * phase);
            double pulse = phase < oscillator.PulseWidth ? 1.0 : -1.0;
            double triangle = phase < 0.5 ? -1.0 + (4.0 * phase) : 3.0 - (4.0 * phase);
            double value = total <= 1e-6 ? 0.0 : ((oscillator.Saw * saw) + (oscillator.Pulse * pulse) + (oscillator.Triangle * triangle)) / Math.Max(1.0, total);
            points.Add(new VisualPoint(x, 0.5 + (0.45 * Math.Clamp(value, -1.0, 1.0))));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>
    /// Frequenzgang: Tiefpass mit der Flankensteilheit des Filtertyps (SEM stufenlos Tiefpass → Bandpass → Hochpass →
    /// Kerbe), Resonanzspitze am Cutoff und der Hochpass davor. Der Griff steht auf dem Cutoff.
    /// </summary>
    internal static ModuleVisualData Filter(PolyParameters sound)
    {
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            points.Add(new VisualPoint(x, ToY(FilterDecibels(sound, FrequencyAt(x)))));
        }

        double cutoffX = PositionOf(sound.FilterCutoffHz);
        return ModuleVisualData.Line(points, new VisualPoint(cutoffX, ToY(FilterDecibels(sound, sound.FilterCutoffHz))), fillsArea: true);
    }

    /// <summary>Pegel des Frequenzgangs in dB bei einer Frequenz (für Bild und Tests).</summary>
    internal static double FilterDecibels(PolyParameters sound, double hertz)
    {
        double ratio = hertz / Math.Max(1.0, sound.FilterCutoffHz);
        double magnitude = sound.FilterType switch
        {
            PolyFilterType.Ota12 => LowPass(ratio, 2),
            PolyFilterType.Sem => SemMorph(ratio, sound.FilterMode),
            _ => LowPass(ratio, 4),
        };

        // Resonanzspitze am Cutoff (bis etwa +15 dB), schmaler bei hoher Resonanz.
        double octaves = Math.Log2(Math.Max(1e-6, ratio));
        double width = 0.35 - (0.2 * sound.FilterResonance);
        double peak = 15.0 * sound.FilterResonance * Math.Exp(-(octaves * octaves) / (2.0 * width * width));
        double decibels = (20.0 * Math.Log10(Math.Max(1e-6, magnitude))) + peak;
        if (sound.HighPassHz > 10.5)
        {
            double highRatio = hertz / sound.HighPassHz;
            decibels += 20.0 * Math.Log10(Math.Max(1e-6, highRatio * highRatio / Math.Sqrt(1.0 + Math.Pow(highRatio, 4.0))));
        }

        return decibels;
    }

    /// <summary>Hüllkurve: Attack, Decay, Halten auf Sustain, Release; Zeiten logarithmisch, Kurve wie im Klang.</summary>
    internal static ModuleVisualData Envelope(EnvelopeSettings envelope)
    {
        double attack = TimeWidth(envelope.AttackMilliseconds);
        double decay = TimeWidth(envelope.DecayMilliseconds);
        double release = TimeWidth(envelope.ReleaseMilliseconds);
        const double hold = 0.22;
        double scale = Math.Min(1.0, 0.98 / (attack + decay + hold + release));
        attack *= scale;
        decay *= scale;
        release *= scale;
        double sustain = Math.Clamp(envelope.SustainLevel, 0.0, 1.0);
        double bend = 1.0 + (3.0 * Math.Clamp(envelope.Curve, 0.0, 1.0));
        List<VisualPoint> points = [new VisualPoint(0.0, 0.0)];
        const int segment = 12;
        for (int step = 1; step <= segment; step++)
        {
            double t = step / (double)segment;
            points.Add(new VisualPoint(attack * t, 1.0 - Math.Pow(1.0 - t, bend)));
        }

        for (int step = 1; step <= segment; step++)
        {
            double t = step / (double)segment;
            points.Add(new VisualPoint(attack + (decay * t), sustain + ((1.0 - sustain) * Math.Pow(1.0 - t, bend))));
        }

        double releaseStart = attack + decay + (hold * scale);
        points.Add(new VisualPoint(releaseStart, sustain));
        for (int step = 1; step <= segment; step++)
        {
            double t = step / (double)segment;
            points.Add(new VisualPoint(releaseStart + (release * t), sustain * Math.Pow(1.0 - t, bend)));
        }

        return ModuleVisualData.Line([.. points.Select(point => point with { Y = 0.04 + (0.9 * point.Y) })], fillsArea: true);
    }

    /// <summary>Zwei Perioden der LFO-Form; Verzögerung und Einblenden flachen den Anfang ab.</summary>
    internal static ModuleVisualData Lfo(WaveLfoSettings lfo)
    {
        double periodMilliseconds = 1_000.0 / Math.Max(0.01, lfo.IsTempoSynced ? 2.0 : lfo.RateHz);
        double totalMilliseconds = periodMilliseconds * 2.0;
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double time = x * totalMilliseconds;
            double phase = (x * 2.0) % 1.0;
            double value = lfo.Shape switch
            {
                WaveLfoShape.Sine => Math.Sin(2.0 * Math.PI * phase),
                WaveLfoShape.Triangle => phase < 0.25 ? 4.0 * phase : phase < 0.75 ? 2.0 - (4.0 * phase) : (4.0 * phase) - 4.0,
                WaveLfoShape.SawUp => (2.0 * phase) - 1.0,
                WaveLfoShape.SawDown => 1.0 - (2.0 * phase),
                WaveLfoShape.Square => phase < 0.5 ? 1.0 : -1.0,
                WaveLfoShape.SampleAndHold => Steps(Math.Floor(x * 8.0)),
                _ => Math.Sin((2.0 * Math.PI * phase) + Math.Sin(6.0 * x)) * 0.8,
            };
            double delayed = time < lfo.DelayMilliseconds ? 0.0 : 1.0;
            double fade = lfo.FadeMilliseconds <= 0.0 ? 1.0 : Math.Clamp((time - lfo.DelayMilliseconds) / lfo.FadeMilliseconds, 0.0, 1.0);
            points.Add(new VisualPoint(x, 0.5 + (0.42 * value * delayed * fade)));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Pegel von Oszillator 1, Oszillator 2, Sub und Rauschen.</summary>
    internal static ModuleVisualData Mixer(PolyParameters sound)
        => ModuleVisualData.BarsOf([sound.Oscillators[0].Level, sound.Oscillators[1].Level, sound.SubLevel, sound.NoiseLevel]);

    /// <summary>Sync, Cross-Mod und Poly-Mod.</summary>
    internal static ModuleVisualData Between(PolyParameters sound)
        => ModuleVisualData.BarsOf([sound.IsSynced ? 1.0 : 0.0, sound.CrossModAmount, Math.Abs(sound.PolyModFilterEnvelope), sound.PolyModOscillator]);

    /// <summary>Unison-Stimmen als Balken, gestaffelt nach Verstimmung.</summary>
    internal static ModuleVisualData Voices(PolyParameters sound)
    {
        int count = Math.Clamp(sound.UnisonVoices, 1, 16);
        double spread = count > 1 ? Math.Clamp(sound.UnisonDetuneCents / 50.0, 0.0, 1.0) : 0.0;
        return ModuleVisualData.BarsOf([.. Enumerable.Range(0, count).Select(index =>
        {
            double offset = count == 1 ? 0.0 : (index / (double)(count - 1)) - 0.5;
            return 1.0 - (Math.Abs(offset) * spread);
        })]);
    }

    /// <summary>Lautstärke und Anschlagdynamik.</summary>
    internal static ModuleVisualData Output(PolyParameters sound)
        => ModuleVisualData.BarsOf([(sound.OutputGainDecibels + 36.0) / 48.0, sound.VelocityToAmplitude]);

    /// <summary>Waagerechte Lage einer Frequenz im Frequenzgang (0 … 1, logarithmisch).</summary>
    internal static double PositionOf(double hertz)
        => Math.Clamp(Math.Log(Math.Clamp(hertz, LowestHertz, HighestHertz) / LowestHertz) / Math.Log(HighestHertz / LowestHertz), 0.0, 1.0);

    private static double FrequencyAt(double x) => LowestHertz * Math.Pow(HighestHertz / LowestHertz, x);

    private static double ToY(double decibels) => Math.Clamp((decibels - FloorDecibels) / (CeilingDecibels - FloorDecibels), 0.0, 1.0);

    private static double LowPass(double ratio, int order) => 1.0 / Math.Sqrt(1.0 + Math.Pow(ratio, 2 * order));

    // SEM: 0 Tiefpass, 1 Bandpass, 2 Hochpass, 3 Kerbe (12 dB/Okt.), dazwischen überblendet.
    private static double SemMorph(double ratio, double mode)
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

    // Breite eines Zeitabschnitts: 1 ms … 20 s logarithmisch auf höchstens 0,4.
    private static double TimeWidth(double milliseconds)
        => 0.02 + (0.38 * Math.Log10(1.0 + (Math.Max(0.0, milliseconds) / 2.0)) / Math.Log10(1.0 + 10_000.0));

    // Feste „zufällige“ Stufen für Sample & Hold (gleiches Bild bei jedem Neuzeichnen).
    private static double Steps(double index)
    {
        double[] values = [0.6, -0.4, 0.9, -0.8, 0.2, -0.1, 0.7, -0.6];
        return values[(int)index % values.Length];
    }
}
