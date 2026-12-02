using AF.Mixer.Dsp.Instruments.Saw;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Bilder der Module von AF Saw: Stapel als Fächer, Frequenzgang, Gate-Schritte, Pump-Verlauf.</summary>
internal static class SawModuleVisuals
{
    private const int LinePoints = 96;
    private const double LowestHertz = 20.0;
    private const double HighestHertz = 20_000.0;
    private const double FloorDecibels = -48.0;
    private const double CeilingDecibels = 18.0;

    /// <summary>
    /// Stapel als Fächer: je Welle ein Strich – waagerecht ihr Platz im Stereobild (mit der Verstimmung weiter außen),
    /// senkrecht ihr Pegel; die mittlere Welle ist markiert.
    /// </summary>
    internal static ModuleVisualData Stack(SawStackSettings stack, double widthScale)
    {
        int count = stack.Voices;
        double blend = stack.Blend;
        double center = count == 1 ? 1.0 : (-0.55366 * blend) + 0.99785;
        double side = (-0.73764 * blend * blend) + (1.2841 * blend) + 0.044372;
        double spread = 0.2 + (0.8 * Math.Max(stack.Detune, stack.Width * Math.Min(1.0, widthScale) * 0.6));
        List<VisualPoint> stems = new(count);
        VisualPoint? marker = null;
        for (int index = 0; index < count; index++)
        {
            double position = SawVoice.StackPosition(index, count);
            double level = stack.Level * (position == 0.0 ? center : side * (1.0 - (0.15 * Math.Abs(position))));
            VisualPoint stem = new(0.5 + (0.46 * position * spread), Math.Clamp(level, 0.0, 1.0));
            stems.Add(stem);
            if (position == 0.0)
            {
                marker = stem;
            }
        }

        return ModuleVisualData.StemsOf(stems, marker);
    }

    internal static ModuleVisualData SubNoise(SawParameters sound)
        => ModuleVisualData.BarsOf([sound.SubLevel, sound.NoiseLevel]);

    internal static ModuleVisualData Filter(SawParameters sound)
    {
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            points.Add(new VisualPoint(x, ToY(FilterDecibels(sound, LowestHertz * Math.Pow(HighestHertz / LowestHertz, x)))));
        }

        double cutoffX = Math.Clamp(Math.Log(Math.Clamp(sound.FilterCutoffHz, LowestHertz, HighestHertz) / LowestHertz) / Math.Log(HighestHertz / LowestHertz), 0.0, 1.0);
        return ModuleVisualData.Line(points, new VisualPoint(cutoffX, ToY(FilterDecibels(sound, sound.FilterCutoffHz))), fillsArea: true);
    }

    internal static double FilterDecibels(SawParameters sound, double hertz)
    {
        double ratio = hertz / Math.Max(1.0, sound.FilterCutoffHz);
        double low = 1.0 / Math.Sqrt(1.0 + Math.Pow(ratio, 4.0));
        double magnitude = sound.FilterType switch
        {
            SawFilterType.LowPass12 => low,
            SawFilterType.BandPass => ratio / Math.Sqrt(1.0 + (ratio * ratio)) * low * 1.6,
            SawFilterType.HighPass => ratio * ratio / Math.Sqrt(1.0 + Math.Pow(ratio, 4.0)),
            _ => 1.0 / Math.Sqrt(1.0 + Math.Pow(ratio, 8.0)),
        };
        double octaves = Math.Log2(Math.Max(1e-6, ratio));
        double width = 0.35 - (0.2 * sound.FilterResonance);
        double peak = 15.0 * sound.FilterResonance * Math.Exp(-(octaves * octaves) / (2.0 * width * width));
        return (20.0 * Math.Log10(Math.Max(1e-6, magnitude))) + peak;
    }

    /// <summary>Gate: ein Balken je genutztem Schritt, der laufende Schritt ist markiert.</summary>
    internal static ModuleVisualData Gate(SawGateSettings gate, int currentStep)
        => ModuleVisualData.BarsOf([.. gate.Steps.Take(gate.StepCount)], gate.IsEnabled ? currentStep : -1);

    /// <summary>Pumpen: zwei Schläge des Lautstärke-Verlaufs.</summary>
    internal static ModuleVisualData Pump(SawPumpSettings pump)
    {
        double beats = Dsp.Instruments.Wave.WaveSync.Beats(pump.Division);
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double level = 1.0 - (pump.Depth * (1.0 - SawSynthesizer.PumpAt(pump, x * 2.0 * beats * 0.999)));
            points.Add(new VisualPoint(x, 0.04 + (0.9 * level)));
        }

        return ModuleVisualData.Line(points, fillsArea: true);
    }

    internal static ModuleVisualData Voices(SawParameters sound)
    {
        int count = Math.Min(sound.VoiceCount, 16);
        return ModuleVisualData.BarsOf([.. Enumerable.Range(0, count).Select(index => 0.55 + (0.4 * SawVoice.PanPattern(index) * sound.PanSpread))]);
    }

    internal static ModuleVisualData Output(SawParameters sound)
        => ModuleVisualData.BarsOf([sound.WidthScale / 2.0, sound.Volume, sound.VelocityToAmplitude]);

    private static double ToY(double decibels) => Math.Clamp((decibels - FloorDecibels) / (CeilingDecibels - FloorDecibels), 0.0, 1.0);
}
