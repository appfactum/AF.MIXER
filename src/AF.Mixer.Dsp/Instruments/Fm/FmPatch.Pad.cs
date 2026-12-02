using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Pad des FM-Synths (wie bei AF Wave und AF Poly): X, Y und Z sind Quellen der Modulationsmatrix; im Morph-Modus
/// überblendet das Pad vier ganze Klänge in seinen Ecken (wie das Morph-Quadrat des FM8). Die Lage steht im Klang und –
/// gesetzt oder automatisiert – in den Reglern „Pad X/Y/Z“ der Gerätekarte.
/// </summary>
public sealed partial class FmPatch : IPadSoundSettings
{
    /// <summary>Pad X 0 … 1 (Quelle der Matrix; im Morph-Modus links ↔ rechts).</summary>
    public double PadX { get; set; }

    /// <summary>Pad Y 0 … 1 (Quelle der Matrix; im Morph-Modus unten ↔ oben).</summary>
    public double PadY { get; set; }

    /// <summary>Pad Z (Druck) 0 … 1.</summary>
    public double PadZ { get; set; }

    /// <inheritdoc />
    public PadMode PadMode { get; set; } = PadMode.Assign;

    /// <inheritdoc />
    public PadReleaseBehavior PadReleaseBehavior { get; set; } = PadReleaseBehavior.Hold;

    /// <inheritdoc />
    public double PadSpringMilliseconds { get; set; } = 150.0;

    /// <inheritdoc />
    public PadPlayMode PadPlayMode { get; set; }

    /// <inheritdoc />
    public PadScale PadScale { get; set; } = PadScale.PentatonicMinor;

    /// <inheritdoc />
    public int PadNoteNumber { get; set; } = 48;

    /// <inheritdoc />
    public PadPhysicsSettings PadPhysics { get; set; } = new();

    /// <summary>Morph-Modus: vier Klänge in den Ecken (links unten, rechts unten, links oben, rechts oben).</summary>
    public FmPatch?[] MorphCorners { get; set; } = new FmPatch?[4];

    /// <summary>Der Pad-Modus ist Morph und alle vier Ecken sind belegt.</summary>
    public bool IsMorphActive => PadMode == PadMode.Morph && MorphCorners is { Length: 4 } corners && corners.All(corner => corner is not null);

    private void ClonePad(FmPatch copy)
    {
        copy.PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Clone();
        copy.MorphCorners = [.. (MorphCorners ?? new FmPatch?[4]).Select(corner => corner?.Clone())];
    }

    private void NormalizePad()
    {
        PadX = FmModulationMath.Clamp01(PadX);
        PadY = FmModulationMath.Clamp01(PadY);
        PadZ = FmModulationMath.Clamp01(PadZ);
        PadMode = Enum.IsDefined(PadMode) ? PadMode : PadMode.Assign;
        PadReleaseBehavior = Enum.IsDefined(PadReleaseBehavior) ? PadReleaseBehavior : PadReleaseBehavior.Hold;
        PadSpringMilliseconds = Math.Clamp(double.IsFinite(PadSpringMilliseconds) ? PadSpringMilliseconds : 150.0, 20.0, 5_000.0);
        PadPlayMode = Enum.IsDefined(PadPlayMode) ? PadPlayMode : PadPlayMode.Off;
        PadScale = Enum.IsDefined(PadScale) ? PadScale : PadScale.PentatonicMinor;
        PadNoteNumber = Math.Clamp(PadNoteNumber, 24, 96);
        PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Normalize();
        FmPatch?[] corners = new FmPatch?[4];
        for (int index = 0; index < corners.Length; index++)
        {
            if (MorphCorners is not null && index < MorphCorners.Length && MorphCorners[index] is { } corner && !ReferenceEquals(corner, this))
            {
                // Ecken sind einfache Klänge: keine eigenen Ecken, kein Morph.
                corner.MorphCorners = new FmPatch?[4];
                corner.PadMode = PadMode.Assign;
                corners[index] = corner.Normalize();
            }
        }

        MorphCorners = corners;
    }
}
