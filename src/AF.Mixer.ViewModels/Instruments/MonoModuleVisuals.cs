using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Kleine Bilder der Module und Modulatoren von AF Mono, aus den Reglern berechnet (keine Messung der Engine): die Form
/// der Oszillatoren (Dreieck → Säge → Rechteck → Puls), Pegel im Mixer, Frequenzgang je Filtercharakter mit Griff auf
/// dem Cutoff, Hüllkurven, Glide, Ausgang, LFO-Formen und der Mod-Mix aus Osz 3 und Rauschen.
/// </summary>
internal static class MonoModuleVisuals
{
    private const int LinePoints = 96;
    private const double LowestHertz = 20.0;
    private const double HighestHertz = 20_000.0;
    private const double FloorDecibels = -48.0;
    private const double CeilingDecibels = 18.0;

    /// <summary>Zwei Perioden der Form (stufenloser Morph; ab Rechteck mit der Pulsbreite des Oszillators).</summary>
    internal static ModuleVisualData Oscillator(OscillatorSettings oscillator)
    {
        double shape = Math.Clamp(MonoSynthMorph.ShapeOf(oscillator), 0.0, 4.0);
        bool isSine = oscillator.Shape is null && oscillator.Waveform == Waveform.Sine;
        bool usesPulseWidth = oscillator.Shape is not null || oscillator.Waveform == Waveform.Pulse;
        double width = shape > 3.0 ? 0.5 - (0.42 * (shape - 3.0)) : 0.5;
        width = Math.Clamp(width + (usesPulseWidth ? oscillator.PulseWidth - 0.5 : 0.0), 0.04, 0.96);
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double phase = (x * 2.0) % 1.0;
            double value = isSine ? Math.Sin(2.0 * Math.PI * phase) : ShapeValue(shape, phase, width);
            points.Add(new VisualPoint(x, 0.5 + (0.45 * Math.Clamp(value, -1.0, 1.0))));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Pegel von Osz 1–3, Sub und Rauschen.</summary>
    internal static ModuleVisualData Mixer(MonoSynthParameters sound)
        => ModuleVisualData.BarsOf([sound.Oscillators[0].Level, sound.Oscillators[1].Level, sound.Oscillators[2].Level, sound.SubOscillatorLevel, sound.NoiseLevel]);

    /// <summary>Frequenzgang des Filters (Charakter, Steilheit, Resonanz, beim MS der Hochpass davor) mit Griff auf dem Cutoff.</summary>
    internal static ModuleVisualData Filter(MonoSynthParameters sound)
    {
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            points.Add(new VisualPoint(x, ToY(FilterDecibels(sound, FrequencyAt(x)))));
        }

        double cutoffX = PolyModuleVisuals.PositionOf(sound.FilterCutoffHz);
        return ModuleVisualData.Line(points, new VisualPoint(cutoffX, ToY(FilterDecibels(sound, sound.FilterCutoffHz))), fillsArea: true);
    }

    /// <summary>Pegel des Frequenzgangs in dB bei einer Frequenz (Näherung je Charakter, für Bild und Tests).</summary>
    internal static double FilterDecibels(MonoSynthParameters sound, double hertz)
    {
        double ratio = hertz / Math.Max(1.0, sound.FilterCutoffHz);
        double magnitude = sound.FilterCharacter switch
        {
            FilterCharacter.Ladder => LowPass(ratio, Poles(sound.FilterSlope)),
            FilterCharacter.Ms => LowPass(ratio, 2) * HighPass(hertz / Math.Max(1.0, sound.HighPassCutoffHz), 2),
            FilterCharacter.Curtis => LowPass(ratio, 4),
            _ => Morph(ratio, sound.MultimodeMorph),
        };

        // Resonanzspitze am Cutoff (bis etwa +15 dB; über 100 % schwingt das Filter selbst).
        double octaves = Math.Log2(Math.Max(1e-6, ratio));
        double resonance = Math.Clamp(sound.FilterResonance, 0.0, 1.05);
        double peak = 15.0 * resonance * Peak(octaves, 0.0, 0.35 - (0.2 * Math.Min(1.0, resonance)));
        return (20.0 * Math.Log10(Math.Max(1e-6, magnitude))) + peak;
    }

    /// <summary>Glide: steigende Linie, so steil wie kurz; aus eine Stufe.</summary>
    internal static ModuleVisualData Glide(MonoSynthParameters sound)
    {
        double time = sound.GlideMode == GlideMode.Off ? 0.0 : Math.Clamp(sound.GlideMilliseconds / 2_000.0, 0.0, 1.0);
        double width = 0.04 + (0.62 * Math.Sqrt(time));
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double start = 0.2;
            double t = Math.Clamp((x - start) / width, 0.0, 1.0);
            double value = sound.GlideCurve != GlideCurve.Exponential ? t : 1.0 - Math.Pow(1.0 - t, 3.0);
            points.Add(new VisualPoint(x, x < start ? 0.2 : 0.2 + (0.6 * value)));
        }

        return ModuleVisualData.Line(points);
    }

    /// <summary>Lautstärke, Breite und Drift.</summary>
    internal static ModuleVisualData Output(MonoSynthParameters sound)
        => ModuleVisualData.BarsOf([(sound.OutputGainDecibels + 36.0) / 48.0, sound.StereoWidth, sound.AnalogDriftAmount]);

    /// <summary>Zwei Perioden der LFO-Form; Einblenden flacht den Anfang ab.</summary>
    internal static ModuleVisualData Lfo(MonoLfoSettings lfo)
    {
        double periodMilliseconds = 1_000.0 / Math.Max(0.01, lfo.IsTempoSynced ? 2.0 : lfo.RateHz);
        double totalMilliseconds = periodMilliseconds * 2.0;
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double phase = (x * 2.0) % 1.0;
            double value = lfo.Waveform switch
            {
                MonoLfoWaveform.Sine => Math.Sin(2.0 * Math.PI * phase),
                MonoLfoWaveform.Triangle => phase < 0.25 ? 4.0 * phase : phase < 0.75 ? 2.0 - (4.0 * phase) : (4.0 * phase) - 4.0,
                MonoLfoWaveform.SawUp => (2.0 * phase) - 1.0,
                MonoLfoWaveform.SawDown => 1.0 - (2.0 * phase),
                MonoLfoWaveform.Square => phase < 0.5 ? 1.0 : -1.0,
                MonoLfoWaveform.SampleAndHold => RandomStep(Math.Floor(x * 8.0)),
                _ => Math.Sin((2.0 * Math.PI * phase) + Math.Sin(6.0 * x)) * 0.8,
            };
            double fade = lfo.FadeInMilliseconds <= 0.0 ? 1.0 : Math.Clamp(x * totalMilliseconds / lfo.FadeInMilliseconds, 0.0, 1.0);
            points.Add(new VisualPoint(x, 0.5 + (0.42 * value * fade)));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Mod-Mix: Form von Osz 3, mit dem Anteil Rauschen überblendet (0 = nur Osz 3, 1 = nur Rauschen).</summary>
    internal static ModuleVisualData ModMix(MonoSynthParameters sound)
    {
        OscillatorSettings oscillator3 = sound.Oscillators[2];
        double shape = Math.Clamp(MonoSynthMorph.ShapeOf(oscillator3), 0.0, 4.0);
        double noise = Math.Clamp(sound.ModMixNoise, 0.0, 1.0);
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double phase = (x * 2.0) % 1.0;
            double value = ((1.0 - noise) * ShapeValue(shape, phase, 0.5)) + (noise * Noise(index));
            points.Add(new VisualPoint(x, 0.5 + (0.42 * Math.Clamp(value, -1.0, 1.0))));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    // Morph 0 … 4: Dreieck → Säge (0 … 2), Säge → Rechteck (2 … 3), danach Puls mit schmaler werdender Breite.
    private static double ShapeValue(double shape, double phase, double pulseWidth)
    {
        double triangle = phase < 0.5 ? -1.0 + (4.0 * phase) : 3.0 - (4.0 * phase);
        double saw = 1.0 - (2.0 * phase);
        double pulse = phase < pulseWidth ? 1.0 : -1.0;
        if (shape <= 2.0)
        {
            double sawWeight = shape / 2.0;
            return ((1.0 - sawWeight) * triangle) + (sawWeight * saw);
        }

        if (shape <= 3.0)
        {
            double pulseWeight = shape - 2.0;
            return ((1.0 - pulseWeight) * saw) + (pulseWeight * pulse);
        }

        return pulse;
    }

    private static int Poles(LadderFilterSlope slope) => slope switch
    {
        LadderFilterSlope.OnePole => 1,
        LadderFilterSlope.TwoPole => 2,
        LadderFilterSlope.ThreePole => 3,
        _ => 4,
    };

    private static double FrequencyAt(double x) => LowestHertz * Math.Pow(HighestHertz / LowestHertz, x);

    private static double ToY(double decibels) => Math.Clamp((decibels - FloorDecibels) / (CeilingDecibels - FloorDecibels), 0.0, 1.0);

    private static double LowPass(double ratio, int order) => 1.0 / Math.Sqrt(1.0 + Math.Pow(ratio, 2 * order));

    private static double HighPass(double ratio, int order) => Math.Pow(ratio, order) / Math.Sqrt(1.0 + Math.Pow(ratio, 2 * order));

    private static double Peak(double octaves, double center, double width)
        => Math.Exp(-((octaves - center) * (octaves - center)) / (2.0 * width * width));

    // Multimode: 0 Tiefpass, 1 Bandpass, 2 Hochpass, 3 Kerbe (12 dB/Okt.), dazwischen überblendet.
    private static double Morph(double ratio, double mode)
    {
        double low = LowPass(ratio, 2);
        double high = HighPass(ratio, 2);
        double band = ratio / Math.Sqrt(1.0 + (ratio * ratio)) * low * 1.6;
        double notch = Math.Abs(1.0 - (ratio * ratio)) / Math.Sqrt(Math.Pow(1.0 - (ratio * ratio), 2.0) + (ratio * ratio));
        double[] shapes = [low, band, high, notch];
        double clamped = Math.Clamp(mode, 0.0, 3.0);
        int lower = (int)Math.Floor(clamped);
        int upper = Math.Min(3, lower + 1);
        double blend = clamped - lower;
        return (shapes[lower] * (1.0 - blend)) + (shapes[upper] * blend);
    }

    // Feste „zufällige“ Stufen für Sample & Hold (gleiches Bild bei jedem Neuzeichnen).
    private static double RandomStep(double index)
    {
        double[] values = [0.6, -0.4, 0.9, -0.8, 0.2, -0.1, 0.7, -0.6];
        return values[(int)index % values.Length];
    }

    // Festes Rauschen (gleiches Bild bei jedem Neuzeichnen).
    private static double Noise(int index)
    {
        uint hash = (uint)index * 2_654_435_761u;
        hash ^= hash >> 13;
        hash *= 1_274_126_177u;
        return ((hash & 0xFFFF) / 32_767.5) - 1.0;
    }
}
