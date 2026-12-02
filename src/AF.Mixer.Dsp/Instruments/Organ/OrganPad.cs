using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Organ;

/// <summary>
/// Wirkung des Pads der AF Organ: im Zuweisungs-Modus verschieben X, Y und Z ihre Ziele (Leslie-Tempo, Schweller,
/// Zugriegel-Gruppen …), im Morph-Modus wird zwischen vier Registrierungen in den Ecken überblendet – die Zugriegel
/// gleiten dabei sichtbar mit. Läuft außerhalb des Echtzeit-Threads (beim Erzeugen der Parameter).
/// </summary>
public static class OrganPad
{
    private static readonly int[] FoundationBars = [0, 2];
    private static readonly int[] FifthBars = [1, 4];
    private static readonly int[] OctaveBars = [3, 5];
    private static readonly int[] BrillianceBars = [6, 7, 8];

    /// <summary>Klingende Parameter: Morph aufgelöst und Pad-Ziele angewendet (Kopie; bei Pad in Ruhe unverändert).</summary>
    public static TonewheelOrganParameters Resolve(TonewheelOrganParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        bool isMorph = parameters.PadMode == PadMode.Morph && parameters.MorphCorners.All(corner => corner is not null);
        bool hasAxis = parameters.PadX > 0.0 || parameters.PadY > 0.0 || parameters.PadZ > 0.0;
        if (!isMorph && !hasAxis)
        {
            return parameters;
        }

        TonewheelOrganParameters result = isMorph ? Morph(parameters) : parameters.Clone();
        foreach (OrganPadAssignment assignment in parameters.PadAssignments)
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

    /// <summary>Wendet eine Auslenkung −1 … +1 auf ein Ziel an.</summary>
    public static void ApplyTarget(TonewheelOrganParameters sound, OrganPadTarget target, double amount)
    {
        ArgumentNullException.ThrowIfNull(sound);
        if (amount == 0.0)
        {
            return;
        }

        static double Add(double value, double delta, double minimum, double maximum) => Math.Clamp(value + delta, minimum, maximum);
        switch (target)
        {
            case OrganPadTarget.LeslieTempo:
                sound.LeslieTempoOffset = Math.Clamp(sound.LeslieTempoOffset + amount, -1.0, 1.0);
                break;
            case OrganPadTarget.LeslieBalance:
                sound.LeslieBalance = Add(sound.LeslieBalance, amount, -1.0, 1.0);
                break;
            case OrganPadTarget.MicrophoneWidth:
                sound.MicrophoneWidth = Add(sound.MicrophoneWidth, amount, 0.0, 1.0);
                break;
            case OrganPadTarget.LeslieDrive:
                sound.LeslieDrive = Add(sound.LeslieDrive, amount, 0.0, 1.0);
                break;
            case OrganPadTarget.Expression:
                sound.Expression = Add(sound.Expression, amount, 0.0, 1.0);
                break;
            case OrganPadTarget.Drive:
                sound.Drive = Add(sound.Drive, amount, 0.0, 1.0);
                break;
            case OrganPadTarget.SpringReverb:
                sound.SpringReverb = Add(sound.SpringReverb, amount, 0.0, 1.0);
                break;
            case OrganPadTarget.DrawbarsFoundation:
                MoveDrawbars(sound, FoundationBars, [0, 1], amount);
                break;
            case OrganPadTarget.DrawbarsFifths:
                MoveDrawbars(sound, FifthBars, [], amount);
                break;
            case OrganPadTarget.DrawbarsOctaves:
                MoveDrawbars(sound, OctaveBars, [2], amount);
                break;
            case OrganPadTarget.DrawbarsBrilliance:
                MoveDrawbars(sound, BrillianceBars, [3], amount);
                break;
            case OrganPadTarget.VibratoDepth:
                sound.VibratoDepth = Add(sound.VibratoDepth, amount * 2.0, 0.0, 2.0);
                break;
            case OrganPadTarget.PercussionLevel:
                sound.PercussionNormalLevel = Add(sound.PercussionNormalLevel, amount, 0.0, 1.5);
                sound.PercussionSoftLevel = Add(sound.PercussionSoftLevel, amount * 0.5, 0.0, 1.5);
                break;
            case OrganPadTarget.KeyClick:
                sound.KeyClick = Add(sound.KeyClick, amount, 0.0, 1.0);
                break;
            case OrganPadTarget.Leakage:
                sound.Leakage = Add(sound.Leakage, amount, 0.0, 1.0);
                break;
            case OrganPadTarget.VoxTone:
                sound.VoxDrawbars[4] = Add(sound.VoxDrawbars[4], -amount * 8.0, 0.0, 8.0);
                sound.VoxDrawbars[5] = Add(sound.VoxDrawbars[5], amount * 8.0, 0.0, 8.0);
                break;
            case OrganPadTarget.FarfisaBrilliance:
                sound.FarfisaBrilliance = Add(sound.FarfisaBrilliance, amount, 0.0, 1.0);
                break;
        }
    }

    // Zugriegel-Gruppe beider Manuale bewegen (±8 Stufen bei voller Auslenkung); bei der Vox die passenden Fußlagen.
    private static void MoveDrawbars(TonewheelOrganParameters sound, int[] tonewheelBars, int[] voxBars, double amount)
    {
        double delta = amount * 8.0;
        foreach (double[] drawbars in (double[][])[sound.ActiveUpperDrawbars, sound.ActiveLowerDrawbars])
        {
            foreach (int index in tonewheelBars)
            {
                drawbars[index] = Math.Clamp(drawbars[index] + delta, 0.0, 8.0);
            }
        }

        foreach (int index in voxBars)
        {
            sound.VoxDrawbars[index] = Math.Clamp(sound.VoxDrawbars[index] + delta, 0.0, 8.0);
        }
    }

    // Bilineare Überblendung der vier Registrierungen; Schalter und Modell kommen aus der nächstgelegenen Ecke.
    private static TonewheelOrganParameters Morph(TonewheelOrganParameters parameters)
    {
        double x = Math.Clamp(parameters.PadX, 0.0, 1.0);
        double y = Math.Clamp(parameters.PadY, 0.0, 1.0);
        double[] weights = [(1.0 - x) * (1.0 - y), x * (1.0 - y), (1.0 - x) * y, x * y];
        TonewheelOrganParameters[] corners = [.. parameters.MorphCorners.Select(corner => corner!)];
        int nearest = Array.IndexOf(weights, weights.Max());
        TonewheelOrganParameters result = corners[nearest].Clone();

        double Linear(Func<TonewheelOrganParameters, double> read) => corners.Select((corner, index) => read(corner) * weights[index]).Sum();
        void Blend(Func<TonewheelOrganParameters, double[]> select)
        {
            double[] target = select(result);
            for (int index = 0; index < target.Length; index++)
            {
                int bar = index;
                target[bar] = Linear(corner => bar < select(corner).Length ? select(corner)[bar] : 0.0);
            }
        }

        Blend(sound => sound.Drawbars);
        Blend(sound => sound.UpperDrawbarsB);
        Blend(sound => sound.LowerDrawbars);
        Blend(sound => sound.LowerDrawbarsB);
        Blend(sound => sound.PedalDrawbars);
        Blend(sound => sound.VoxDrawbars);
        result.Expression = Linear(corner => corner.Expression);
        result.Drive = Linear(corner => corner.Drive);
        result.KeyClick = Linear(corner => corner.KeyClick);
        result.Leakage = Linear(corner => corner.Leakage);
        result.VibratoDepth = Linear(corner => corner.VibratoDepth);
        result.PercussionNormalLevel = Linear(corner => corner.PercussionNormalLevel);
        result.PercussionSoftLevel = Linear(corner => corner.PercussionSoftLevel);
        result.LeslieBalance = Linear(corner => corner.LeslieBalance);
        result.LeslieDrive = Linear(corner => corner.LeslieDrive);
        result.MicrophoneWidth = Linear(corner => corner.MicrophoneWidth);
        result.SpringReverb = Linear(corner => corner.SpringReverb);
        result.FarfisaBrilliance = Linear(corner => corner.FarfisaBrilliance);
        result.FarfisaBooster = Linear(corner => corner.FarfisaBooster);
        result.Volume = Linear(corner => corner.Volume);

        // Spielweise und Pad-Angaben vom Morph-Klang; die Z-Achse kann weiter Ziele steuern.
        result.Name = parameters.Name;
        result.Category = parameters.Category;
        result.KeyboardMode = parameters.KeyboardMode;
        result.SplitNote = parameters.SplitNote;
        result.PedalSplitNote = parameters.PedalSplitNote;
        result.UsesMidiChannels = parameters.UsesMidiChannels;
        result.PadX = parameters.PadX;
        result.PadY = parameters.PadY;
        result.PadZ = parameters.PadZ;
        result.PadMode = PadMode.Assign;
        result.PadAssignments = [.. parameters.PadAssignments.Select(assignment => assignment.Clone())];
        result.MorphCorners = new TonewheelOrganParameters?[4];
        result.LeslieTempoOffset = 0.0;
        return result;
    }
}
