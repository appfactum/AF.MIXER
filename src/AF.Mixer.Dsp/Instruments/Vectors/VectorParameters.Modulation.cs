using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>Quelle der Modulationsmatrix von AF Vector.</summary>
public enum VectorModSource
{
    /// <summary>Keine.</summary>
    None,

    /// <summary>LFO 1.</summary>
    Lfo1,

    /// <summary>LFO 2.</summary>
    Lfo2,

    /// <summary>LFO 3.</summary>
    Lfo3,

    /// <summary>Freie Hüllkurve 1, 0 … 1.</summary>
    Envelope1,

    /// <summary>Freie Hüllkurve 2, 0 … 1.</summary>
    Envelope2,

    /// <summary>Lautstärkehüllkurve 0 … 1.</summary>
    AmplitudeEnvelope,

    /// <summary>Schritt-Modulator −1 … +1.</summary>
    Steps,

    /// <summary>Ort der Note links … rechts −1 … +1.</summary>
    PlaceX,

    /// <summary>Ort der Note oben … unten −1 … +1.</summary>
    PlaceY,

    /// <summary>Nähe zu Quelle 1 (0 … 1).</summary>
    Near1,

    /// <summary>Nähe zu Quelle 2 (0 … 1).</summary>
    Near2,

    /// <summary>Nähe zu Quelle 3 (0 … 1).</summary>
    Near3,

    /// <summary>Nähe zu Quelle 4 (0 … 1).</summary>
    Near4,

    /// <summary>Nähe zu Quelle 5 (0 … 1).</summary>
    Near5,

    /// <summary>Nähe zu Quelle 6 (0 … 1).</summary>
    Near6,

    /// <summary>Nähe zu Quelle 7 (0 … 1).</summary>
    Near7,

    /// <summary>Nähe zu Quelle 8 (0 … 1).</summary>
    Near8,

    /// <summary>Anschlagstärke 0 … 1.</summary>
    Velocity,

    /// <summary>Tonhöhe −1 (zwei Oktaven unter C4) … +1 (zwei Oktaven darüber).</summary>
    KeyTrack,

    /// <summary>Druck auf die Taste 0 … 1.</summary>
    Aftertouch,

    /// <summary>Modulationsrad 0 … 1.</summary>
    ModWheel,

    /// <summary>Tonhöhenrad −1 … +1.</summary>
    PitchBend,

    /// <summary>Blaswandler 0 … 1.</summary>
    Breath,

    /// <summary>MPE-Slide 0 … 1.</summary>
    Slide,

    /// <summary>Zufall je Anschlag −1 … +1.</summary>
    RandomPerNote,

    /// <summary>Pad X 0 … 1.</summary>
    PadX,

    /// <summary>Pad Y 0 … 1.</summary>
    PadY,

    /// <summary>Pad Z (Druck) 0 … 1.</summary>
    PadZ,

    /// <summary>Makro 1, 0 … 1.</summary>
    Macro1,

    /// <summary>Makro 2, 0 … 1.</summary>
    Macro2,

    /// <summary>Makro 3, 0 … 1.</summary>
    Macro3,

    /// <summary>Makro 4, 0 … 1.</summary>
    Macro4,

    /// <summary>Makro 5, 0 … 1.</summary>
    Macro5,

    /// <summary>Makro 6, 0 … 1.</summary>
    Macro6,

    /// <summary>Makro 7, 0 … 1.</summary>
    Macro7,

    /// <summary>Makro 8, 0 … 1.</summary>
    Macro8,
}

/// <summary>Ziel der Modulationsmatrix von AF Vector.</summary>
public enum VectorModDestination
{
    /// <summary>Keines.</summary>
    None,

    /// <summary>Tonhöhe aller Quellen (±24 Halbtöne).</summary>
    Pitch,

    /// <summary>Ort waagerecht.</summary>
    PlaceX,

    /// <summary>Ort senkrecht.</summary>
    PlaceY,

    /// <summary>Karte: Schärfe.</summary>
    Sharpness,

    /// <summary>Karte: Tiefe des Wegs.</summary>
    Depth,

    /// <summary>Weg: Tempo (±4 Oktaven).</summary>
    PathSpeed,

    /// <summary>Umlauf: Größe.</summary>
    OrbitSize,

    /// <summary>Umlauf: Tempo (±4 Oktaven).</summary>
    OrbitSpeed,

    /// <summary>Position in allen Wavetables.</summary>
    WavePosition,

    /// <summary>Quelle 1: Position.</summary>
    Wave1,

    /// <summary>Quelle 2: Position.</summary>
    Wave2,

    /// <summary>Quelle 3: Position.</summary>
    Wave3,

    /// <summary>Quelle 4: Position.</summary>
    Wave4,

    /// <summary>Quelle 5: Position.</summary>
    Wave5,

    /// <summary>Quelle 6: Position.</summary>
    Wave6,

    /// <summary>Quelle 7: Position.</summary>
    Wave7,

    /// <summary>Quelle 8: Position.</summary>
    Wave8,

    /// <summary>Quelle 1: Pegel.</summary>
    Level1,

    /// <summary>Quelle 2: Pegel.</summary>
    Level2,

    /// <summary>Quelle 3: Pegel.</summary>
    Level3,

    /// <summary>Quelle 4: Pegel.</summary>
    Level4,

    /// <summary>Quelle 5: Pegel.</summary>
    Level5,

    /// <summary>Quelle 6: Pegel.</summary>
    Level6,

    /// <summary>Quelle 7: Pegel.</summary>
    Level7,

    /// <summary>Quelle 8: Pegel.</summary>
    Level8,

    /// <summary>Hallanteil aller Orte.</summary>
    Space,

    /// <summary>Filter: Frequenz (±6 Oktaven).</summary>
    Cutoff,

    /// <summary>Filter: Resonanz.</summary>
    Resonance,

    /// <summary>Filter: Drive.</summary>
    FilterDrive,

    /// <summary>Lautstärke.</summary>
    Amplitude,

    /// <summary>Panorama der Stimme.</summary>
    Pan,

    /// <summary>Tempo von LFO 1 (±4 Oktaven).</summary>
    Lfo1Rate,

    /// <summary>Tempo von LFO 2 (±4 Oktaven).</summary>
    Lfo2Rate,

    /// <summary>Tempo von LFO 3 (±4 Oktaven).</summary>
    Lfo3Rate,

    /// <summary>Effekte: Verzerrung.</summary>
    FxDrive,

    /// <summary>Effekte: Chorus-Mischung.</summary>
    FxChorus,

    /// <summary>Effekte: Delay-Mischung.</summary>
    FxDelay,

    /// <summary>Effekte: Hall-Mischung.</summary>
    FxReverb,
}

/// <summary>Ein Platz der Modulationsmatrix: Quelle × (optional) Via × Menge → Ziel.</summary>
public sealed class VectorModulationSlot
{
    /// <summary>Quelle.</summary>
    public VectorModSource Source { get; set; }

    /// <summary>Ziel.</summary>
    public VectorModDestination Destination { get; set; }

    /// <summary>Menge −1 … +1.</summary>
    public double Amount { get; set; }

    /// <summary>Zweite Quelle, mit der die Menge multipliziert wird; None = immer voll.</summary>
    public VectorModSource Via { get; set; }

    /// <summary>Der Platz wirkt (Quelle, Ziel und Menge gesetzt).</summary>
    [JsonIgnore]
    public bool IsActive => Source != VectorModSource.None && Destination != VectorModDestination.None && Amount != 0.0;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public VectorModulationSlot Clone() => (VectorModulationSlot)MemberwiseClone();
}

/// <summary>LFOs, Schritte, Matrix, Makros, MPE, Pad und Effekte von AF Vector.</summary>
public sealed partial class VectorParameters : IPadSoundSettings
{
    /// <summary>Plätze der Modulationsmatrix.</summary>
    public const int MatrixSlotCount = 24;

    /// <summary>Anzahl der Makros.</summary>
    public const int MacroCount = 8;

    /// <summary>Anzahl der LFOs.</summary>
    public const int LfoCount = 3;

    /// <summary>LFOs 1–3 (LFO 3 dient auch dem Vibrato auf dem Modulationsrad).</summary>
    public WaveLfoSettings[] Lfos { get; set; } = CreateLfos();

    /// <summary>Schritt-Modulator.</summary>
    public WaveStepModulatorSettings Steps { get; set; } = new() { Division = WaveSyncDivision.Eighth };

    /// <summary>Vibrato von LFO 3 über das Modulationsrad 0 … 1 (1 = ±1 Halbton bei vollem Rad).</summary>
    public double ModWheelVibrato { get; set; } = 0.25;

    /// <summary>Die 24 Plätze der Modulationsmatrix.</summary>
    public VectorModulationSlot[] Matrix { get; set; } = [.. Enumerable.Range(0, MatrixSlotCount).Select(_ => new VectorModulationSlot())];

    /// <summary>Werte der acht Makros 0 … 1 (Quellen der Matrix).</summary>
    public double[] MacroValues { get; set; } = new double[MacroCount];

    /// <summary>MPE: Kanäle 2–16 tragen je eine Note mit eigenem Tonhöhenrad, Druck und Slide.</summary>
    public bool IsMpeEnabled { get; set; }

    /// <summary>Tonhöhenrad je Note bei MPE in Halbtönen.</summary>
    public double MpePitchBendRange { get; set; } = 48.0;

    /// <summary>Pad X 0 … 1.</summary>
    public double PadX { get; set; }

    /// <summary>Pad Y 0 … 1.</summary>
    public double PadY { get; set; }

    /// <summary>Pad Z (Druck) 0 … 1.</summary>
    public double PadZ { get; set; }

    /// <inheritdoc />
    public PadMode PadMode { get; set; } = PadMode.Assign;

    /// <inheritdoc />
    public PadReleaseBehavior PadReleaseBehavior { get; set; } = PadReleaseBehavior.Hold;

    /// <inheritdoc />
    public double PadSpringMilliseconds { get; set; } = 300.0;

    /// <inheritdoc />
    public PadPlayMode PadPlayMode { get; set; } = PadPlayMode.Off;

    /// <inheritdoc />
    public PadScale PadScale { get; set; } = PadScale.PentatonicMinor;

    /// <inheritdoc />
    public int PadNoteNumber { get; set; } = 48;

    /// <inheritdoc />
    public PadPhysicsSettings PadPhysics { get; set; } = new();

    /// <summary>Die vier Klänge in den Ecken des Pads im Morph-Modus (links unten, rechts unten, links oben, rechts oben).</summary>
    public VectorParameters?[] MorphCorners { get; set; } = new VectorParameters?[4];

    /// <summary>Eingebaute Effekte: Verzerrung, Chorus, Delay, Hall.</summary>
    public WaveEffectSettings Effects { get; set; } = new();

    /// <summary>LFOs mit Grundwerten.</summary>
    public static WaveLfoSettings[] CreateLfos() =>
    [
        new WaveLfoSettings { Shape = WaveLfoShape.Sine, RateHz = 0.4 },
        new WaveLfoSettings { Shape = WaveLfoShape.SmoothRandom, RateHz = 1.2 },
        new WaveLfoSettings { Shape = WaveLfoShape.Sine, RateHz = 5.2, IsPerVoice = false },
    ];

    /// <summary>Legt eine Verbindung auf den ersten freien Platz der Matrix; liefert sich selbst.</summary>
    public VectorParameters Modulate(VectorModSource source, VectorModDestination destination, double amount, VectorModSource via = VectorModSource.None)
    {
        VectorModulationSlot? free = Matrix.FirstOrDefault(slot => slot.Source == VectorModSource.None && slot.Destination == VectorModDestination.None);
        if (free is not null)
        {
            (free.Source, free.Destination, free.Amount, free.Via) = (source, destination, amount, via);
        }

        return this;
    }

    private void cloneModulation(VectorParameters copy)
    {
        copy.Lfos = [.. Lfos.Select(lfo => lfo.Clone())];
        copy.Steps = Steps.Clone();
        copy.Matrix = [.. Matrix.Select(slot => slot.Clone())];
        copy.MacroValues = (double[])MacroValues.Clone();
        copy.PadPhysics = PadPhysics.Clone();
        copy.MorphCorners = [.. MorphCorners.Select(corner => corner?.Clone())];
        copy.Effects = Effects.Clone();
    }

    private void normalizeModulation()
    {
        WaveLfoSettings[] lfoDefaults = CreateLfos();
        Lfos = WaveParameters.Resize(Lfos, LfoCount, index => lfoDefaults[index]);
        foreach (WaveLfoSettings lfo in Lfos)
        {
            lfo.Normalize();
            lfo.RateHz = Math.Clamp(lfo.RateHz, 0.01, 50.0);
        }

        (Steps ??= new WaveStepModulatorSettings()).Normalize();
        ModWheelVibrato = Clamp(ModWheelVibrato, 0.0, 1.0, 0.25);
        Matrix = WaveParameters.Resize(Matrix, MatrixSlotCount, _ => new VectorModulationSlot());
        foreach (VectorModulationSlot slot in Matrix)
        {
            slot.Source = Enum.IsDefined(slot.Source) ? slot.Source : VectorModSource.None;
            slot.Via = Enum.IsDefined(slot.Via) ? slot.Via : VectorModSource.None;
            slot.Destination = Enum.IsDefined(slot.Destination) ? slot.Destination : VectorModDestination.None;
            slot.Amount = Clamp(slot.Amount, -1.0, 1.0, 0.0);
        }

        double[] macros = MacroValues ?? [];
        MacroValues = [.. Enumerable.Range(0, MacroCount).Select(index => index < macros.Length ? Clamp(macros[index], 0.0, 1.0, 0.0) : 0.0)];
        MpePitchBendRange = Clamp(MpePitchBendRange, 0.0, 96.0, 48.0);
        PadX = Clamp(PadX, 0.0, 1.0, 0.0);
        PadY = Clamp(PadY, 0.0, 1.0, 0.0);
        PadZ = Clamp(PadZ, 0.0, 1.0, 0.0);
        PadMode = Enum.IsDefined(PadMode) ? PadMode : PadMode.Assign;
        PadReleaseBehavior = Enum.IsDefined(PadReleaseBehavior) ? PadReleaseBehavior : PadReleaseBehavior.Hold;
        PadPlayMode = Enum.IsDefined(PadPlayMode) ? PadPlayMode : PadPlayMode.Off;
        PadScale = Enum.IsDefined(PadScale) ? PadScale : PadScale.PentatonicMinor;
        PadSpringMilliseconds = Clamp(PadSpringMilliseconds, 20.0, 5_000.0, 300.0);
        PadNoteNumber = Math.Clamp(PadNoteNumber, 0, 127);
        PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Normalize();
        VectorParameters?[] corners = MorphCorners ?? [];
        MorphCorners = [.. Enumerable.Range(0, 4).Select(index => index < corners.Length ? corners[index] : null)];
        foreach (VectorParameters? corner in MorphCorners)
        {
            if (corner is not null)
            {
                // Ecken sind einfache Klänge: keine eigenen Ecken, kein Morph.
                corner.MorphCorners = new VectorParameters?[4];
                corner.PadMode = PadMode.Assign;
                corner.Normalize();
            }
        }

        (Effects ??= new WaveEffectSettings()).Normalize();
    }
}
