using AF.Mixer.Dsp.Instruments.Materia;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Bilder der Karten von AF Materia: Form des Stoßes, Reibungskurve, Teiltöne, Energie, Frequenzgang.</summary>
internal static class MateriaModuleVisuals
{
    private const int LinePoints = 96;
    private const int ShownPartials = 24;
    private const double LowestHertz = 20.0;
    private const double HighestHertz = 20_000.0;

    /// <summary>Kraftverlauf des Stoßes: hart = schmal; mit Abprall folgen kleinere Stöße.</summary>
    internal static ModuleVisualData Strike(MateriaStrikeSettings strike)
    {
        double width = 0.05 + (0.32 * (1.0 - strike.Hardness) * (1.0 - strike.Hardness));
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double height = pulse(x - 0.08, width) + (strike.Bounce * 0.8 * pulse(x - 0.52, width * 0.8)) + (strike.Bounce * strike.Bounce * 0.55 * pulse(x - 0.78, width * 0.65));
            double noise = strike.Noise * 0.12 * height * Math.Sin(index * 2.4);
            points.Add(new VisualPoint(x, 0.06 + (0.86 * strike.Level * Math.Clamp(height + noise, 0.0, 1.1))));
        }

        return ModuleVisualData.Line(points, fillsArea: true);

        double pulse(double place, double length)
        {
            if (place < 0.0 || place > length)
            {
                return 0.0;
            }

            double share = place / length;
            return strike.Kind == MateriaStrikeKind.Pick ? share : 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * share));
        }
    }

    /// <summary>Reibung: Bogen und Atem als Kennlinie Kraft über Geschwindigkeit, Rauschen und Funken als Verlauf.</summary>
    internal static ModuleVisualData Friction(MateriaFrictionSettings friction)
    {
        List<VisualPoint> points = new(LinePoints);
        double scale = friction.Level <= 0.0 ? 0.35 : 0.4 + (0.6 * friction.Level);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double value;
            switch (friction.Kind)
            {
                case MateriaFrictionKind.Noise:
                    value = 0.8 * Math.Sin(index * 1.9) * Math.Sin((index * 0.73) + (friction.Pressure * 5.0));
                    break;
                case MateriaFrictionKind.Sparks:
                    double chance = Math.Sin((index * 12.9898) + 3.0) * 43_758.5453;
                    chance -= Math.Floor(chance);
                    value = chance > 0.96 - (0.45 * friction.Speed) ? (index % 2 == 0 ? chance : -chance) : 0.0;
                    break;
                default:
                    double difference = (x - 0.5) * 6.0 * (0.6 + (2.0 * friction.Pressure));
                    value = difference * Math.Exp(0.5 - (difference * difference / 2.0));
                    break;
            }

            points.Add(new VisualPoint(x, 0.5 + (0.44 * scale * Math.Clamp(value, -1.0, 1.0))));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Teiltöne eines Körpers: Lage = Tonhöhe, Höhe = wie stark der Anschlagpunkt sie anregt und wie lange sie klingen.</summary>
    internal static ModuleVisualData Body(MateriaBodySettings body)
    {
        MateriaShapeData shape = MateriaShapeData.For(body.Shape);
        int count = Math.Min(body.Partials, ShownPartials);
        (double loss, double slope) = MateriaMaterials.LossOf(body.Material, body.Damping);
        double lowest = Math.Log(shape.RatioAt(0, body.Detune));
        double range = Math.Max(0.5, Math.Log(shape.RatioAt(ShownPartials - 1, body.Detune)) - lowest);
        List<VisualPoint> stems = new(count);
        for (int partial = 0; partial < count; partial++)
        {
            double ratio = shape.RatioAt(partial, body.Detune);
            double decay = MateriaMaterials.DecayAt(1.0, loss, slope, 220.0, 220.0 * ratio);
            double strength = Math.Abs(shape.ModeAt(partial, body.Position));
            double place = Math.Clamp((Math.Log(ratio) - lowest) / range, 0.0, 1.0);
            stems.Add(new VisualPoint(0.04 + (0.92 * place), 0.05 + (0.9 * Math.Clamp(strength * Math.Sqrt(Math.Min(1.0, decay)), 0.0, 1.0))));
        }

        return ModuleVisualData.StemsOf(stems, stems[0]);
    }

    /// <summary>Energie in Körper A und B, wie sie gerade klingen.</summary>
    internal static ModuleVisualData Coupling(MateriaAmplitudes amplitudes)
        => ModuleVisualData.BarsOf([0.04 + (0.96 * amplitudes.BodyA), 0.04 + (0.96 * amplitudes.BodyB)]);

    /// <summary>Frequenzgang des Filters (ausgeschaltet: gerade Linie).</summary>
    internal static ModuleVisualData Filter(MateriaParameters sound)
    {
        WaveFilterSettings filter = sound.Filter;
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            points.Add(new VisualPoint(x, filter.IsEnabled ? responseAt(filter, LowestHertz * Math.Pow(HighestHertz / LowestHertz, x)) : 0.6));
        }

        if (!filter.IsEnabled)
        {
            return ModuleVisualData.Line(points);
        }

        double cutoff = Math.Clamp(Math.Log(filter.CutoffHz / LowestHertz) / Math.Log(HighestHertz / LowestHertz), 0.0, 1.0);
        return ModuleVisualData.Line(points, new VisualPoint(cutoff, responseAt(filter, filter.CutoffHz)), fillsArea: true);
    }

    /// <summary>Stimmen: ein Balken je Unisono-Stimme, breiter verteilt mit der Verstimmung.</summary>
    internal static ModuleVisualData Voices(MateriaParameters sound)
        => ModuleVisualData.BarsOf([.. Enumerable.Range(0, Math.Min(sound.VoiceCount, 16)).Select(index => index % Math.Max(1, sound.Unison) == 0 ? 0.8 : 0.45)]);

    /// <summary>Ausgang: Lautstärke, momentaner Pegel, Breite.</summary>
    internal static ModuleVisualData Output(MateriaParameters sound, MateriaAmplitudes amplitudes)
        => ModuleVisualData.BarsOf([sound.Volume, Math.Clamp(Math.Max(amplitudes.BodyA, amplitudes.BodyB) * sound.Volume, 0.0, 1.0), sound.Width]);

    private static double responseAt(WaveFilterSettings filter, double hertz)
    {
        double ratio = hertz / Math.Max(20.0, filter.CutoffHz);
        double magnitude = filter.Type switch
        {
            WaveFilterType.Ladder24 or WaveFilterType.Curtis => 1.0 / Math.Sqrt(1.0 + Math.Pow(ratio, 8.0)),
            WaveFilterType.CombPlus or WaveFilterType.CombMinus => 0.35 + (0.65 * Math.Abs(Math.Cos(Math.PI * ratio * 0.5))),
            WaveFilterType.Formant => 0.25 + (0.75 * (Math.Exp(-Math.Pow(Math.Log2(ratio) * 2.2, 2.0)) + (0.7 * Math.Exp(-Math.Pow((Math.Log2(ratio) - 1.4) * 2.6, 2.0))))),
            WaveFilterType.Disperser => 1.0,
            WaveFilterType.Phaser => 0.3 + (0.7 * Math.Abs(Math.Cos(Math.Atan(ratio) * 3.0))),
            _ => 1.0 / Math.Sqrt(1.0 + Math.Pow(ratio, 4.0)),
        };
        double octaves = Math.Log2(Math.Max(1e-6, ratio));
        double decibels = (20.0 * Math.Log10(Math.Max(1e-4, magnitude))) + (15.0 * filter.Resonance * Math.Exp(-(octaves * octaves) * 12.0));
        return Math.Clamp((decibels + 48.0) / 66.0, 0.0, 1.0);
    }
}
