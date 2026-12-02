using AF.Mixer.Dsp.Instruments.Keys;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Kleine Bilder der Module der AF Keys, aus den Reglern berechnet: Ausklingen des Tons, Mechanik je Modell (Deckel,
/// Zinke, Filter-Wippen, Register), Nachklingen der Resonanz, Geräusche, Frequenzgang des EQ, Vari-Pan, Effekte und
/// Nachhall des Raums.
/// </summary>
internal static class KeysModuleVisuals
{
    private const int LinePoints = 64;

    /// <summary>Ausklingen eines Tons: Helligkeit gibt die Spitze, Ausklang die Länge.</summary>
    internal static ModuleVisualData Instrument(KeysLayerParameters layer)
    {
        double peak = 0.55 + (0.4 * Math.Clamp(layer.Brightness, 0.0, 1.0));
        double length = Math.Clamp(layer.DecayFactor, 0.3, 3.0) * (layer.Family == KeysFamily.PluckedKeys ? 0.35 : 0.7);
        return Line(x => x < 0.03 ? peak * x / 0.03 : peak * Math.Exp(-(x - 0.03) * 3.0 / length), fillsArea: true);
    }

    /// <summary>Mechanik je Modell: Deckel, Steifigkeit, Unisono; Bell, Voicing; die vier Filter-Wippen; die vier Register.</summary>
    internal static ModuleVisualData Mechanics(KeysLayerParameters layer)
    {
        if (layer.IsHammered)
        {
            return ModuleVisualData.BarsOf([layer.Lid, (layer.Stiffness - 0.3) / 2.7, layer.UnisonDetuneCents / 12.0]);
        }

        if (layer.Family == KeysFamily.ElectricPiano)
        {
            return ModuleVisualData.BarsOf([layer.Bell, layer.Voicing]);
        }

        return layer.Model == KeysModel.Clavinet
            ? ModuleVisualData.BarsOf([On(layer.ClavBrilliant), On(layer.ClavTreble), On(layer.ClavMedium), On(layer.ClavSoft)])
            : ModuleVisualData.BarsOf([On(layer.Harpsichord8I), On(layer.Harpsichord8II), On(layer.Harpsichord4), On(layer.HarpsichordLute)]);
    }

    /// <summary>Nachklingen der Saiten- und Dämpferresonanz (gedämpfte Schwingung).</summary>
    internal static ModuleVisualData Resonance(KeysLayerParameters layer)
    {
        double amount = layer.IsHammered ? Math.Max(layer.StringResonance, layer.DamperResonance) : layer.Cabinet * 0.6;
        double amplitude = 0.08 + (0.36 * Math.Clamp(amount, 0.0, 1.0));
        double damping = 4.5 - (2.5 * Math.Clamp(amount, 0.0, 1.0));
        return Line(x => 0.5 + (amplitude * Math.Exp(-damping * x) * Math.Sin(2.0 * Math.PI * 6.0 * x)), hasCenterLine: true);
    }

    /// <summary>Hammer-, Taste-aus- und Pedalgeräusch als Balken.</summary>
    internal static ModuleVisualData Noises(KeysLayerParameters layer)
        => ModuleVisualData.BarsOf([layer.HammerNoise, layer.KeyOffNoise, layer.Model == KeysModel.Clavinet ? 0.0 : layer.PedalNoise]);

    /// <summary>Frequenzgang aus Bass, Mitten (bei ihrer Frequenz) und Höhen, ±12 dB; Wah hebt einen schmalen Buckel an.</summary>
    internal static ModuleVisualData Equalizer(KeysLayerParameters layer)
    {
        double midPosition = Math.Clamp(Math.Log(layer.EqMidHz / 200.0) / Math.Log(25.0), 0.0, 1.0) * 0.6 + 0.2;
        return Line(x =>
        {
            double bass = layer.EqBassDecibels / (1.0 + Math.Pow(x / 0.2, 4.0));
            double treble = layer.EqTrebleDecibels / (1.0 + Math.Pow(0.8 / Math.Max(1e-6, x), 4.0));
            double mid = layer.EqMidDecibels * Math.Exp(-Math.Pow((x - midPosition) / 0.12, 2.0));
            double wah = 9.0 * layer.Wah * Math.Exp(-Math.Pow((x - 0.55) / 0.06, 2.0));
            return 0.5 + (Math.Clamp(bass + mid + treble + wah, -12.0, 12.0) / 28.0);
        }, hasCenterLine: true);
    }

    /// <summary>Vari-Pan: Auslenkung nach Welle und Tiefe, drei Perioden.</summary>
    internal static ModuleVisualData VariPan(KeysLayerParameters layer)
    {
        double depth = Math.Clamp(layer.VariPanDepth, 0.0, 1.0) * 0.42;
        return Line(x =>
        {
            double phase = (3.0 * x) % 1.0;
            double wave = layer.VariPanWave switch
            {
                KeysVariPanWave.Triangle => 1.0 - (4.0 * Math.Abs(phase - 0.5)),
                KeysVariPanWave.Ramp => (2.0 * phase) - 1.0,
                KeysVariPanWave.Sine => Math.Sin(2.0 * Math.PI * phase),
                _ => phase < 0.5 ? 1.0 : -1.0,
            };
            return 0.5 + (depth * wave);
        }, hasCenterLine: true);
    }

    /// <summary>Kompressor, Modulation und Delay als Balken (aus = flach).</summary>
    internal static ModuleVisualData Effects(KeysLayerParameters layer) => ModuleVisualData.BarsOf(
    [
        layer.IsCompressorOn ? Math.Max(0.1, layer.CompressorAmount) : 0.0,
        layer.ModulationEffect == KeysModulationEffect.Off ? 0.0 : Math.Max(0.1, layer.ModulationDepth),
        layer.IsDelayOn ? Math.Max(0.1, layer.DelayMix) : 0.0,
    ]);

    /// <summary>Nachhall: früher Anteil, dann Abklingen nach Raumtyp.</summary>
    internal static ModuleVisualData Room(KeysParameters sound)
    {
        double length = sound.RoomType switch
        {
            KeysRoomType.Church => 1.6,
            KeysRoomType.Hall => 1.0,
            KeysRoomType.Plate => 0.7,
            _ => 0.4,
        };
        double level = 0.1 + (0.8 * Math.Clamp(sound.RoomAmount, 0.0, 1.0));
        return Line(x => x < 0.05 ? level * x / 0.05 : level * Math.Exp(-(x - 0.05) * 3.0 / length), fillsArea: true);
    }

    private static double On(bool isOn) => isOn ? 1.0 : 0.15;

    private static ModuleVisualData Line(Func<double, double> value, bool fillsArea = false, bool hasCenterLine = false)
    {
        List<VisualPoint> points = new(LinePoints);
        for (int index = 0; index < LinePoints; index++)
        {
            double x = index / (double)(LinePoints - 1);
            points.Add(new VisualPoint(x, Math.Clamp(value(x), 0.0, 1.0)));
        }

        return ModuleVisualData.Line(points, fillsArea: fillsArea, hasCenterLine: hasCenterLine);
    }
}
