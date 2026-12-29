using AF.Mixer.Dsp.Instruments.Vectors;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Bilder der Karten von AF Vector: Welle, Schritte, Reichweite, Weg, Umlauf, Frequenzgang.</summary>
internal static class VectorModuleVisuals
{
    private const int LinePoints = 96;
    private const double LowestHertz = 20.0;
    private const double HighestHertz = 20_000.0;

    /// <summary>Welle, Aufnahme oder Rauschen der Quelle.</summary>
    internal static ModuleVisualData Source(VectorSourceSettings source)
    {
        float[] samples = new float[LinePoints];
        VectorPreview.WaveOf(source, samples);
        return ModuleVisualData.Line([.. samples.Select((sample, index) => new VisualPoint(index / (double)(LinePoints - 1), 0.5 + (0.44 * sample)))], hasCenterLine: true);
    }

    /// <summary>Schritte der Wellenfolge (ausgeschaltet: flach).</summary>
    internal static ModuleVisualData Sequence(VectorSequenceSettings sequence)
        => ModuleVisualData.BarsOf([.. sequence.Values.Take(sequence.Length).Select(value => sequence.Mode == VectorSequenceMode.Off ? 0.06 : 0.06 + (0.94 * value))]);

    /// <summary>Wie stark die gewählte Quelle quer durch die Karte klingt.</summary>
    internal static ModuleVisualData Map(VectorParameters sound, int sourceIndex)
    {
        Span<float> weights = stackalloc float[VectorParameters.SourceCount];
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            VectorMap.Weights(sound.Sources, x, sound.Sources[sourceIndex].Y, sound.Sharpness, weights);
            points.Add(new VisualPoint(x, 0.05 + (0.9 * weights[sourceIndex])));
        }

        return ModuleVisualData.Line(points, fillsArea: true);
    }

    /// <summary>Der Weg von oben gesehen; der Punkt ist sein Anfang.</summary>
    internal static ModuleVisualData Path(VectorPathSettings path)
    {
        VectorPoint[] places = VectorMap.PointsOf(path);
        VisualPoint start = new(places[0].X, 1.0 - places[0].Y);
        if (places.Length < 2)
        {
            return ModuleVisualData.Line([new VisualPoint(0.0, 0.5), new VisualPoint(1.0, 0.5)], start);
        }

        const int Steps = 160;
        int segments = VectorMap.SegmentCount(places.Length, path.End);
        List<VisualPoint> points = new(Steps + 1);
        for (int index = 0; index <= Steps; index++)
        {
            VectorPoint place = VectorMap.Along(places, segments * Math.Min(0.9999, (double)index / Steps), path.End, 0, path.Smoothness);
            points.Add(new VisualPoint(place.X, 1.0 - place.Y));
        }

        return ModuleVisualData.Line(points, start);
    }

    /// <summary>Form des Umlaufs, vergrößert.</summary>
    internal static ModuleVisualData Orbit(VectorOrbitSettings orbit)
    {
        const int Steps = 160;
        double size = 0.35 + (0.65 * orbit.Size);
        VectorPoint[] places = [.. Enumerable.Range(0, Steps + 1).Select(index => VectorMap.OrbitAt(orbit.Shape, 1.0, (double)index / Steps, orbit.Oval, orbit.Rotation))];
        double widest = Math.Max(1e-6, places.Max(place => Math.Max(Math.Abs(place.X) * VectorMap.Aspect, Math.Abs(place.Y))));
        return ModuleVisualData.Line([.. places.Select(place => new VisualPoint(0.5 + (place.X * VectorMap.Aspect / widest * 0.28 * size), 0.5 - (place.Y / widest * 0.44 * size)))]);
    }

    /// <summary>Frequenzgang des Filters (ausgeschaltet: gerade Linie).</summary>
    internal static ModuleVisualData Filter(WaveFilterSettings filter)
    {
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
    internal static ModuleVisualData Voices(VectorParameters sound)
        => ModuleVisualData.BarsOf([.. Enumerable.Range(0, Math.Min(sound.VoiceCount, 16)).Select(index => index % Math.Max(1, sound.Unison) == 0 ? 0.8 : 0.45)]);

    /// <summary>Ausgang: Lautstärke und Breite.</summary>
    internal static ModuleVisualData Output(VectorParameters sound) => ModuleVisualData.BarsOf([sound.Volume, sound.Width]);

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
