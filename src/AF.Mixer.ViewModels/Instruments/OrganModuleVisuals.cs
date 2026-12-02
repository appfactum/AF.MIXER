using AF.Mixer.Dsp.Instruments.Organ;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Kleine Bilder der Module der AF Organ, aus den Reglern berechnet: Zugriegel als Balken, Abklingen der Perkussion,
/// Auslenkung des Scanner-Vibratos, Kennlinie der Röhre (mit Schweller) und die Drehzahlen von Horn und Trommel.
/// </summary>
internal static class OrganModuleVisuals
{
    private const int LinePoints = 64;

    /// <summary>Zugriegel als Balken (0 … 8).</summary>
    internal static ModuleVisualData Drawbars(IReadOnlyList<double> drawbars) => ModuleVisualData.BarsOf([.. drawbars.Select(value => value / 8.0)]);

    /// <summary>Oberes Manual je Modell: Tonrad- oder Vox-Zugriegel, bei der Farfisa die Register (an = voll).</summary>
    internal static ModuleVisualData Upper(TonewheelOrganParameters sound) => sound.Model switch
    {
        OrganModel.Farfisa => ModuleVisualData.BarsOf([.. sound.FarfisaVoices.Select(isOn => isOn ? 1.0 : 0.15)]),
        OrganModel.Vox => Drawbars(sound.VoxDrawbars),
        _ => Drawbars(sound.ActiveUpperDrawbars),
    };

    /// <summary>Abklingen der Perkussion (schnell steil, langsam flach); aus eine Nulllinie.</summary>
    internal static ModuleVisualData Percussion(TonewheelOrganParameters sound)
    {
        double seconds = sound.IsPercussionFast ? sound.PercussionFastSeconds : sound.PercussionSlowSeconds;
        double level = !sound.IsPercussionEnabled ? 0.0 : sound.IsPercussionSoft ? 0.55 : 0.92;
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double time = x * 2.0;
            double value = index == 0 ? 0.0 : level * Math.Pow(10.0, -time / Math.Max(0.05, seconds));
            points.Add(new VisualPoint(x, 0.04 + (0.9 * value)));
        }

        return ModuleVisualData.Line(points, fillsArea: true);
    }

    /// <summary>Auslenkung des Scanners: Vibrato voll, Chorus halb über der trockenen Mittellinie; aus flach.</summary>
    internal static ModuleVisualData Vibrato(TonewheelOrganParameters sound)
    {
        (double depth, bool isChorus) = sound.VibratoMode switch
        {
            OrganVibratoMode.Vibrato1 => (0.3, false),
            OrganVibratoMode.Vibrato2 => (0.6, false),
            OrganVibratoMode.Vibrato3 => (0.9, false),
            OrganVibratoMode.Chorus1 => (0.3, true),
            OrganVibratoMode.Chorus2 => (0.6, true),
            OrganVibratoMode.Chorus3 => (0.9, true),
            OrganVibratoMode.ChorusDeep => (1.0, true),
            _ => (0.0, false),
        };
        double amplitude = Math.Clamp(depth * sound.VibratoDepth, 0.0, 1.0) * (isChorus ? 0.5 : 1.0);
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            points.Add(new VisualPoint(x, 0.5 + (0.42 * amplitude * Math.Sin(2.0 * Math.PI * 3.0 * x))));
        }

        return ModuleVisualData.Line(points, hasCenterLine: true);
    }

    /// <summary>Kennlinie der Röhre: je mehr Drive, desto runder; der Schweller senkt den Pegel.</summary>
    internal static ModuleVisualData Preamp(TonewheelOrganParameters sound)
    {
        double drive = 1.0 + (sound.Drive * 6.0);
        double expression = 0.35 + (0.65 * Math.Clamp(sound.Expression, 0.0, 1.0));
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            double value = Math.Tanh(drive * x) / Math.Tanh(drive);
            points.Add(new VisualPoint(x, 0.04 + (0.9 * expression * value)));
        }

        return ModuleVisualData.Line(points);
    }

    /// <summary>Zieldrehzahl von Horn und Trommel als Balken (aus und Bremse: keine).</summary>
    internal static ModuleVisualData Leslie(OrganLeslieSwitchViewModel leslie)
        => ModuleVisualData.BarsOf([leslie.HornTargetRpm / 600.0, leslie.DrumTargetRpm / 500.0]);
}
