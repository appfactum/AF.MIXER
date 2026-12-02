using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Art der eingebauten Verzerrung.</summary>
public enum WaveDriveType
{
    /// <summary>Band: weich, warm.</summary>
    Tape,

    /// <summary>Röhre: asymmetrisch, mit geraden Obertönen.</summary>
    Tube,

    /// <summary>Clipper: hart.</summary>
    Clipper,
}

/// <summary>Verzerrung (erste Stufe der Effekte).</summary>
public sealed class WaveDriveSettings
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Art.</summary>
    public WaveDriveType Type { get; set; } = WaveDriveType.Tape;

    /// <summary>Stärke 0 … 1 (bis 36 dB Antrieb).</summary>
    public double Amount { get; set; } = 0.3;

    /// <summary>Klangfarbe −1 … +1 (±12 dB Höhen).</summary>
    public double Tone { get; set; }

    /// <summary>Mischung 0 … 1.</summary>
    public double Mix { get; set; } = 1.0;

    /// <summary>Kopie.</summary>
    public WaveDriveSettings Clone() => (WaveDriveSettings)MemberwiseClone();

    internal void Normalize()
    {
        Type = Enum.IsDefined(Type) ? Type : WaveDriveType.Tape;
        Amount = WaveParameters.Clamp(Amount, 0.0, 1.0, 0.3);
        Tone = WaveParameters.Clamp(Tone, -1.0, 1.0, 0.0);
        Mix = WaveParameters.Clamp(Mix, 0.0, 1.0, 1.0);
    }
}

/// <summary>Chorus (zweite Stufe).</summary>
public sealed class WaveChorusSettings
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Tempo in Hz (0,05 … 8).</summary>
    public double RateHz { get; set; } = 0.6;

    /// <summary>Tiefe 0 … 1.</summary>
    public double Depth { get; set; } = 0.4;

    /// <summary>Rückkopplung −0,9 … +0,9 (Flanger-artig).</summary>
    public double Feedback { get; set; }

    /// <summary>Mischung 0 … 1.</summary>
    public double Mix { get; set; } = 0.4;

    /// <summary>Kopie.</summary>
    public WaveChorusSettings Clone() => (WaveChorusSettings)MemberwiseClone();

    internal void Normalize()
    {
        RateHz = WaveParameters.Clamp(RateHz, 0.05, 8.0, 0.6);
        Depth = WaveParameters.Clamp(Depth, 0.0, 1.0, 0.4);
        Feedback = WaveParameters.Clamp(Feedback, -0.9, 0.9, 0.0);
        Mix = WaveParameters.Clamp(Mix, 0.0, 1.0, 0.4);
    }
}

/// <summary>Delay (dritte Stufe).</summary>
public sealed class WaveDelaySettings
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Synchron zum Songtempo (sonst <see cref="TimeMilliseconds"/>).</summary>
    public bool IsTempoSynced { get; set; } = true;

    /// <summary>Notenwert (synchron).</summary>
    public WaveSyncDivision Division { get; set; } = WaveSyncDivision.DottedEighth;

    /// <summary>Zeit in ms (frei, 1 … 2000).</summary>
    public double TimeMilliseconds { get; set; } = 375.0;

    /// <summary>Rückkopplung 0 … 0,95.</summary>
    public double Feedback { get; set; } = 0.35;

    /// <summary>Ping-Pong zwischen links und rechts.</summary>
    public bool IsPingPong { get; set; } = true;

    /// <summary>Höhensperre der Wiederholungen in Hz (1000 … 20000).</summary>
    public double HighCutHz { get; set; } = 6_000.0;

    /// <summary>Mischung 0 … 1.</summary>
    public double Mix { get; set; } = 0.2;

    /// <summary>Kopie.</summary>
    public WaveDelaySettings Clone() => (WaveDelaySettings)MemberwiseClone();

    internal void Normalize()
    {
        Division = Enum.IsDefined(Division) ? Division : WaveSyncDivision.DottedEighth;
        TimeMilliseconds = WaveParameters.Clamp(TimeMilliseconds, 1.0, 2_000.0, 375.0);
        Feedback = WaveParameters.Clamp(Feedback, 0.0, 0.95, 0.35);
        HighCutHz = WaveParameters.Clamp(HighCutHz, 1_000.0, 20_000.0, 6_000.0);
        Mix = WaveParameters.Clamp(Mix, 0.0, 1.0, 0.2);
    }
}

/// <summary>Hall (letzte Stufe).</summary>
public sealed class WaveReverbSettings
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Raumgröße 0 … 1.</summary>
    public double Size { get; set; } = 0.6;

    /// <summary>Nachhallzeit in Sekunden (0,2 … 15).</summary>
    public double DecaySeconds { get; set; } = 2.4;

    /// <summary>Dämpfung der Höhen 0 … 1.</summary>
    public double Damping { get; set; } = 0.45;

    /// <summary>Vorverzögerung in ms (0 … 200).</summary>
    public double PreDelayMilliseconds { get; set; } = 20.0;

    /// <summary>Tiefensperre in Hz (20 … 1000).</summary>
    public double LowCutHz { get; set; } = 200.0;

    /// <summary>Mischung 0 … 1.</summary>
    public double Mix { get; set; } = 0.25;

    /// <summary>Kopie.</summary>
    public WaveReverbSettings Clone() => (WaveReverbSettings)MemberwiseClone();

    internal void Normalize()
    {
        Size = WaveParameters.Clamp(Size, 0.0, 1.0, 0.6);
        DecaySeconds = WaveParameters.Clamp(DecaySeconds, 0.2, 15.0, 2.4);
        Damping = WaveParameters.Clamp(Damping, 0.0, 1.0, 0.45);
        PreDelayMilliseconds = WaveParameters.Clamp(PreDelayMilliseconds, 0.0, 200.0, 20.0);
        LowCutHz = WaveParameters.Clamp(LowCutHz, 20.0, 1_000.0, 200.0);
        Mix = WaveParameters.Clamp(Mix, 0.0, 1.0, 0.25);
    }
}

/// <summary>Die vier eingebauten Effekte in fester Reihenfolge: Verzerrung → Chorus → Delay → Hall.</summary>
public sealed class WaveEffectSettings
{
    /// <summary>Verzerrung.</summary>
    public WaveDriveSettings Drive { get; set; } = new();

    /// <summary>Chorus.</summary>
    public WaveChorusSettings Chorus { get; set; } = new();

    /// <summary>Delay.</summary>
    public WaveDelaySettings Delay { get; set; } = new();

    /// <summary>Hall.</summary>
    public WaveReverbSettings Reverb { get; set; } = new();

    /// <summary>Kopie.</summary>
    public WaveEffectSettings Clone() => new()
    {
        Drive = Drive.Clone(),
        Chorus = Chorus.Clone(),
        Delay = Delay.Clone(),
        Reverb = Reverb.Clone(),
    };

    internal void Normalize()
    {
        Drive ??= new WaveDriveSettings();
        Chorus ??= new WaveChorusSettings();
        Delay ??= new WaveDelaySettings();
        Reverb ??= new WaveReverbSettings();
        Drive.Normalize();
        Chorus.Normalize();
        Delay.Normalize();
        Reverb.Normalize();
    }
}

/// <summary>Effekte und Pad von AF Wave (Etappe W4).</summary>
public sealed partial class WaveParameters : IPadSoundSettings
{
    /// <summary>Eingebaute Effekte.</summary>
    public WaveEffectSettings Effects { get; set; } = new();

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
    public WaveParameters?[] MorphCorners { get; set; } = new WaveParameters?[4];

    partial void CloneEffects(WaveParameters copy)
    {
        copy.Effects = (Effects ?? new WaveEffectSettings()).Clone();
        copy.PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Clone();
        copy.MorphCorners = [.. (MorphCorners ?? new WaveParameters?[4]).Select(corner => corner?.Clone())];
    }

    partial void NormalizeEffects()
    {
        Effects ??= new WaveEffectSettings();
        Effects.Normalize();
        PadMode = Enum.IsDefined(PadMode) ? PadMode : PadMode.Assign;
        PadReleaseBehavior = Enum.IsDefined(PadReleaseBehavior) ? PadReleaseBehavior : PadReleaseBehavior.Hold;
        PadSpringMilliseconds = Clamp(PadSpringMilliseconds, 20.0, 5_000.0, 150.0);
        PadPlayMode = Enum.IsDefined(PadPlayMode) ? PadPlayMode : PadPlayMode.Off;
        PadScale = Enum.IsDefined(PadScale) ? PadScale : PadScale.PentatonicMinor;
        PadNoteNumber = Math.Clamp(PadNoteNumber, 24, 96);
        PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Normalize();
        WaveParameters?[] corners = new WaveParameters?[4];
        for (int index = 0; index < corners.Length; index++)
        {
            if (MorphCorners is not null && index < MorphCorners.Length && MorphCorners[index] is { } corner && !ReferenceEquals(corner, this))
            {
                // Ecken sind einfache Klänge: keine eigenen Ecken, kein Morph.
                corner.MorphCorners = new WaveParameters?[4];
                corner.PadMode = PadMode.Assign;
                corners[index] = corner.Normalize();
            }
        }

        MorphCorners = corners;
    }
}
