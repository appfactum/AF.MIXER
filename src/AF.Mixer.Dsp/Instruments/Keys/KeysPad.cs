using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>
/// Wirkung des Pads der AF Keys: im Zuweisungs-Modus verschieben X, Y und Z ihre Ziele (Helligkeit, Raum, Resonanz …)
/// in beiden Schichten, im Morph-Modus wird zwischen vier Klängen in den Ecken überblendet. Läuft außerhalb des
/// Echtzeit-Threads (beim Erzeugen der Parameter).
/// </summary>
public static class KeysPad
{
    /// <summary>Klingende Parameter: Morph aufgelöst und Pad-Ziele angewendet (Kopie; bei Pad in Ruhe unverändert).</summary>
    public static KeysParameters Resolve(KeysParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        bool isMorph = parameters.PadMode == PadMode.Morph && parameters.MorphCorners.All(corner => corner is not null);
        bool hasAxis = parameters.PadX > 0.0 || parameters.PadY > 0.0 || parameters.PadZ > 0.0;
        if (!isMorph && !hasAxis)
        {
            return parameters;
        }

        KeysParameters result = isMorph ? Morph(parameters) : parameters.Clone();
        foreach (KeysPadAssignment assignment in parameters.PadAssignments)
        {
            if (isMorph && assignment.Axis != PadAxis.Z)
            {
                continue;
            }

            double axis = assignment.Axis switch
            {
                PadAxis.X => parameters.PadX,
                PadAxis.Y => parameters.PadY,
                _ => parameters.PadZ,
            };
            ApplyTarget(result, assignment.Target, assignment.Amount * axis);
        }

        return result;
    }

    /// <summary>Wendet eine Auslenkung −1 … +1 auf ein Ziel an (beide Schichten).</summary>
    public static void ApplyTarget(KeysParameters sound, KeysPadTarget target, double amount)
    {
        ArgumentNullException.ThrowIfNull(sound);
        if (amount == 0.0)
        {
            return;
        }

        static double Add(double value, double delta, double minimum, double maximum) => Math.Clamp(value + delta, minimum, maximum);
        foreach (KeysLayerParameters layer in (KeysLayerParameters[])[sound.LayerA, sound.LayerB])
        {
            switch (target)
            {
                case KeysPadTarget.Brightness:
                    layer.Brightness = Add(layer.Brightness, amount, 0.0, 1.0);
                    break;
                case KeysPadTarget.Decay:
                    layer.DecayFactor = Math.Clamp(layer.DecayFactor * Math.Pow(3.0, amount), 0.3, 3.0);
                    break;
                case KeysPadTarget.Lid:
                    layer.Lid = Add(layer.Lid, amount, 0.0, 1.0);
                    break;
                case KeysPadTarget.Resonance:
                    layer.StringResonance = Add(layer.StringResonance, amount, 0.0, 1.0);
                    layer.DamperResonance = Add(layer.DamperResonance, amount, 0.0, 1.0);
                    break;
                case KeysPadTarget.Drive:
                    layer.Bark = Add(layer.Bark, amount, 0.0, 1.0);
                    break;
                case KeysPadTarget.Wah:
                    layer.Wah = Add(layer.Wah, amount, 0.0, 1.0);
                    break;
                case KeysPadTarget.VariPanDepth:
                    layer.VariPanDepth = Add(layer.VariPanDepth, amount, 0.0, 1.0);
                    break;
                case KeysPadTarget.VariPanRate:
                    layer.VariPanRateHz = Math.Clamp(layer.VariPanRateHz * Math.Pow(4.0, amount), 0.1, 12.0);
                    break;
                case KeysPadTarget.ModulationDepth:
                    layer.ModulationDepth = Add(layer.ModulationDepth, amount, 0.0, 1.0);
                    break;
                case KeysPadTarget.DelayMix:
                    layer.DelayMix = Add(layer.DelayMix, amount, 0.0, 1.0);
                    break;
            }
        }

        switch (target)
        {
            case KeysPadTarget.Room:
                sound.RoomAmount = Add(sound.RoomAmount, amount, 0.0, 1.0);
                break;
            case KeysPadTarget.Balance:
                sound.Balance = Add(sound.Balance, amount * 2.0, -1.0, 1.0);
                break;
            case KeysPadTarget.Volume:
                sound.Volume = Add(sound.Volume, amount, 0.0, 1.5);
                break;
        }
    }

    // Bilineare Überblendung der vier Klänge; Modelle und Schalter kommen aus der nächstgelegenen Ecke.
    private static KeysParameters Morph(KeysParameters parameters)
    {
        double x = Math.Clamp(parameters.PadX, 0.0, 1.0);
        double y = Math.Clamp(parameters.PadY, 0.0, 1.0);
        double[] weights = [(1.0 - x) * (1.0 - y), x * (1.0 - y), (1.0 - x) * y, x * y];
        KeysParameters[] corners = [.. parameters.MorphCorners.Select(corner => corner!)];
        int nearest = Array.IndexOf(weights, weights.Max());
        KeysParameters result = corners[nearest].Clone();

        double Linear(Func<KeysParameters, double> read) => corners.Select((corner, index) => read(corner) * weights[index]).Sum();
        void BlendLayer(Func<KeysParameters, KeysLayerParameters> select)
        {
            KeysLayerParameters target = select(result);
            double Layer(Func<KeysLayerParameters, double> read) => Linear(corner => read(select(corner)));
            target.Level = Layer(layer => layer.Level);
            target.Brightness = Layer(layer => layer.Brightness);
            target.DecayFactor = Layer(layer => layer.DecayFactor);
            target.StereoWidth = Layer(layer => layer.StereoWidth);
            target.Lid = Layer(layer => layer.Lid);
            target.StringResonance = Layer(layer => layer.StringResonance);
            target.DamperResonance = Layer(layer => layer.DamperResonance);
            target.Cabinet = Layer(layer => layer.Cabinet);
            target.Bark = Layer(layer => layer.Bark);
            target.Bell = Layer(layer => layer.Bell);
            target.Wah = Layer(layer => layer.Wah);
            target.EqBassDecibels = Layer(layer => layer.EqBassDecibels);
            target.EqMidDecibels = Layer(layer => layer.EqMidDecibels);
            target.EqTrebleDecibels = Layer(layer => layer.EqTrebleDecibels);
            target.VariPanDepth = Layer(layer => layer.VariPanDepth);
            target.ModulationDepth = Layer(layer => layer.ModulationDepth);
            target.ModulationMix = Layer(layer => layer.ModulationMix);
            target.DelayMix = Layer(layer => layer.DelayMix);
        }

        BlendLayer(sound => sound.LayerA);
        BlendLayer(sound => sound.LayerB);
        result.Balance = Linear(corner => corner.Balance);
        result.RoomAmount = Linear(corner => corner.RoomAmount);
        result.Volume = Linear(corner => corner.Volume);

        // Spielweise, Stimmung und Pad-Angaben vom Morph-Klang; die Z-Achse kann weiter Ziele steuern.
        result.Name = parameters.Name;
        result.Category = parameters.Category;
        result.ConcertPitchHz = parameters.ConcertPitchHz;
        result.Temperament = parameters.Temperament;
        result.TemperamentRoot = parameters.TemperamentRoot;
        result.StretchTuning = parameters.StretchTuning;
        result.KeyTuningCents = [.. parameters.KeyTuningCents];
        result.KeyVolumeDecibels = [.. parameters.KeyVolumeDecibels];
        result.VelocityCurve = parameters.VelocityCurve;
        result.FixedVelocity = parameters.FixedVelocity;
        result.HammerResponse = parameters.HammerResponse;
        result.KeyOffResponse = parameters.KeyOffResponse;
        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.PadMode = PadMode.Assign;
        result.PadAssignments = [.. parameters.PadAssignments.Select(assignment => assignment.Clone())];
        result.MorphCorners = new KeysParameters?[4];
        return result;
    }
}
