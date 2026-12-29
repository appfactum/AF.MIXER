using AF.Mixer.Dsp.Instruments.Nebula;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Bilder der Karten von AF Nebula: Aufnahme, Ort über der Zeit, Kornform, Stimmung, Streuung, Frequenzgang.</summary>
internal static class NebulaModuleVisuals
{
    private const int LinePoints = 120;

    /// <summary>Wellenform der Aufnahme; außerhalb des benutzten Teils flach.</summary>
    internal static ModuleVisualData Recording(NebulaRecording? recording, NebulaCloudSettings cloud)
    {
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double place = index / (double)(LinePoints - 1);
            double peak = recording is null ? (cloud.Source == NebulaSourceKind.Live ? 0.25 + (0.2 * Math.Sin(index * 0.7)) : 0.0) : highestAround(recording.Waveform, place);
            peak = place < cloud.Begin || place > cloud.End ? 0.0 : peak;
            points.Add(new VisualPoint(place, 0.5 + ((index % 2 == 0 ? 0.44 : -0.44) * peak)));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Der Ort in den ersten acht Sekunden einer Note.</summary>
    internal static ModuleVisualData Place(NebulaRecording? recording, NebulaCloudSettings cloud)
    {
        const double ShownSeconds = 8.0;
        double length = Math.Max(0.05, (recording?.Seconds ?? 10.0) * (cloud.End - cloud.Begin));
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double time = index / (double)(LinePoints - 1);
            double place = cloud.Position + (cloud.Scan * time * ShownSeconds / length);
            place = cloud.Travel switch
            {
                NebulaTravel.Loop => place - Math.Floor(place),
                NebulaTravel.PingPong => 1.0 - Math.Abs(1.0 - (place - (2.0 * Math.Floor(place * 0.5)))),
                _ => Math.Clamp(place, 0.0, 1.0),
            };
            points.Add(new VisualPoint(time, 0.06 + (0.88 * place)));
        }

        return ModuleVisualData.Line(points, new VisualPoint(0.0, 0.06 + (0.88 * cloud.Position)));
    }

    /// <summary>Form der Körner und ihre Überlappung.</summary>
    internal static ModuleVisualData Grains(NebulaCloudSettings cloud)
    {
        double gap = cloud.Flow == NebulaFlow.Beat ? WaveSync.Beats(cloud.Division) * 0.5 : 1.0 / cloud.Density;
        double size = cloud.SizeMilliseconds * 0.001;
        double span = Math.Max(size * 2.5, gap * 3.0);
        List<VisualPoint> points = [];
        for (int grain = 0; grain < 7 && grain * gap < span; grain++)
        {
            // Zurück an der Grundlinie, dann das nächste Korn: ergibt überlappende Bögen in einem Zug.
            for (int step = 0; step <= 24; step++)
            {
                double share = step / 24.0;
                double time = ((grain * gap) + (share * size)) / span;
                points.Add(new VisualPoint(Math.Min(1.0, time), time > 1.0 ? 0.05 : 0.05 + (0.88 * NebulaPreview.WindowAt(cloud, share))));
            }

            points.Add(new VisualPoint(Math.Min(1.0, (((grain + 1) * gap) + 0.0) / span), 0.05));
        }

        return ModuleVisualData.Line(points);
    }

    /// <summary>Tonhöhe, mit der die Körner klingen: frei folgt sie der Aufnahme, gestimmt ist sie gerade.</summary>
    internal static ModuleVisualData Tuning(NebulaRecording? recording, NebulaCloudSettings cloud)
    {
        double rest = cloud.Tuning switch { NebulaTuning.Free => 1.0, NebulaTuning.InPhase => 0.0, _ => 1.0 - cloud.Tracking };
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double place = index / (double)(LinePoints - 1);
            double cents = recording is { IsPitched: true } ? 1_200.0 * Math.Log2(recording.FrequencyAt(place * recording.Length) / recording.RootFrequency) : Math.Sin(index * 1.7) * 60.0 * Math.Sin(index * 0.31);
            points.Add(new VisualPoint(place, Math.Clamp(0.5 + (cents * rest / 220.0), 0.04, 0.96)));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Streuung: zufällige Pegel und Lagen einzelner Körner.</summary>
    internal static ModuleVisualData Scatter(NebulaCloudSettings cloud)
        => ModuleVisualData.BarsOf([.. Enumerable.Range(0, 28).Select(index =>
        {
            double random = index * 0.618_034 % 1.0;
            double interval = (index * 0.381_966 % 1.0) < cloud.IntervalChance ? 0.32 : 0.0;
            return Math.Clamp(0.5 + interval - (cloud.LevelScatter * 0.4 * random) + ((random - 0.5) * cloud.DetuneCents / 160.0), 0.05, 1.0);
        })]);

    /// <summary>Frequenzgang des Filters (ausgeschaltet: gerade Linie).</summary>
    internal static ModuleVisualData Filter(NebulaParameters sound) => VectorModuleVisuals.Filter(sound.Filter);

    /// <summary>Stimmen: ein Balken je Unisono-Stimme.</summary>
    internal static ModuleVisualData Voices(NebulaParameters sound)
        => ModuleVisualData.BarsOf([.. Enumerable.Range(0, Math.Min(sound.VoiceCount, 16)).Select(index => index % Math.Max(1, sound.Unison) == 0 ? 0.8 : 0.45)]);

    /// <summary>Ausgang: Lautstärke und Breite.</summary>
    internal static ModuleVisualData Output(NebulaParameters sound) => ModuleVisualData.BarsOf([sound.Volume, sound.Width]);

    private static double highestAround(IReadOnlyList<float> waveform, double place)
    {
        int center = (int)(place * (waveform.Count - 1));
        float highest = 0f;
        for (int index = Math.Max(0, center - 8); index <= Math.Min(waveform.Count - 1, center + 8); index++)
        {
            highest = Math.Max(highest, waveform[index]);
        }

        return highest;
    }
}
