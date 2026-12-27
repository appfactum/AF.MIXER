namespace AF.Mixer.Dsp.Vocoder;

/// <summary>Filterart des Vocoders.</summary>
public enum VocoderCharacter
{
    /// <summary>Klar: steile Bandpässe 8. Ordnung, am besten zu verstehen.</summary>
    Clear,

    /// <summary>Klassisch: Bandpässe 4. Ordnung und trägere Hüllkurven wie bei alten Geräten.</summary>
    Classic,

    /// <summary>Weich: breite, überlappende Bänder, eher Fläche als Sprache.</summary>
    Soft,
}

/// <summary>Welches Band der Stimme welches Band des Synths steuert.</summary>
public enum VocoderBandMapping
{
    /// <summary>Jedes Band sich selbst.</summary>
    Straight,

    /// <summary>Gedreht: Tiefen der Stimme steuern die Höhen des Synths.</summary>
    Reversed,

    /// <summary>Gemischt: Nachbarbänder in Vierergruppen vertauscht.</summary>
    Shuffled,
}

/// <summary>Woher AF Mono seine Tonhöhe nimmt.</summary>
public enum VocoderPitchMode
{
    /// <summary>Von den Tasten.</summary>
    Keys,

    /// <summary>Von der Stimme: Der Synth singt die Melodie mit, auch ohne Taste.</summary>
    Voice,

    /// <summary>Von den Tasten, mit Vibrato und Schleifern der Stimme.</summary>
    KeysWithExpression,
}

/// <summary>Regler des Vocoders; gemeinsam für AF Mono, AF Poly und den Effekt.</summary>
public sealed class VocoderSettings
{
    /// <summary>Wählbare Bandzahlen.</summary>
    public static IReadOnlyList<int> BandCounts { get; } = [8, 12, 16, 20, 32, 40];

    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Anzahl der Bänder 8 … 40.</summary>
    public int BandCount { get; set; } = 20;

    /// <summary>Filterart.</summary>
    public VocoderCharacter Character { get; set; }

    /// <summary>Zuordnung der Bänder.</summary>
    public VocoderBandMapping Mapping { get; set; }

    /// <summary>Formant in Halbtönen −12 … +12: verschiebt den Klang der Stimme, nicht die Tonhöhe des Synths.</summary>
    public double FormantSemitones { get; set; }

    /// <summary>Anteil des Rauschens bei Zischlauten 0 … 1.</summary>
    public double Unvoiced { get; set; } = 0.7;

    /// <summary>Empfindlichkeit der S-Erkennung 0 … 1.</summary>
    public double Sensitivity { get; set; } = 0.5;

    /// <summary>Klarheit 0 … 1: gleicht schwache Bänder des Synths an.</summary>
    public double Clarity { get; set; } = 0.7;

    /// <summary>Breite 0 … 1: verteilt die Bänder abwechselnd links und rechts.</summary>
    public double Width { get; set; } = 0.3;

    /// <summary>Anstieg der Bandhüllkurven in ms.</summary>
    public double AttackMilliseconds { get; set; } = 3.0;

    /// <summary>Abfall der Bandhüllkurven in ms.</summary>
    public double ReleaseMilliseconds { get; set; } = 22.0;

    /// <summary>Anteil des unveränderten Synths 0 … 1.</summary>
    public double Original { get; set; }

    /// <summary>Hält den Klang der Stimme an (Vokal einfrieren).</summary>
    public bool IsFrozen { get; set; }

    /// <summary>Pegel der Stimme in dB −24 … +24.</summary>
    public double VoiceGainDecibels { get; set; }

    /// <summary>Angleichen 0 … 1: leise und laute Stellen der Stimme aneinander angleichen.</summary>
    public double Leveling { get; set; } = 0.6;

    /// <summary>Tonhöhe von AF Mono.</summary>
    public VocoderPitchMode PitchMode { get; set; }

    /// <summary>Einrasten der gesungenen Tonhöhe in die Tonart 0 … 1.</summary>
    public double PitchSnap { get; set; } = 0.8;

    /// <summary>Oktave der mitgesungenen Tonhöhe −3 … +2.</summary>
    public int PitchOctave { get; set; } = -1;

    /// <summary>Anstieg der Modulationsquelle „Stimme“ in ms.</summary>
    public double ModulationAttackMilliseconds { get; set; } = 5.0;

    /// <summary>Abfall der Modulationsquelle „Stimme“ in ms.</summary>
    public double ModulationReleaseMilliseconds { get; set; } = 120.0;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public VocoderSettings Clone() => (VocoderSettings)MemberwiseClone();

    /// <summary>Begrenzt alle Werte auf gültige Bereiche.</summary>
    public VocoderSettings Normalize()
    {
        int bandCount = BandCount;
        BandCount = BandCounts.MinBy(count => Math.Abs(count - bandCount));
        Character = Enum.IsDefined(Character) ? Character : VocoderCharacter.Clear;
        Mapping = Enum.IsDefined(Mapping) ? Mapping : VocoderBandMapping.Straight;
        PitchMode = Enum.IsDefined(PitchMode) ? PitchMode : VocoderPitchMode.Keys;
        FormantSemitones = clamp(FormantSemitones, -12.0, 12.0, 0.0);
        Unvoiced = clamp(Unvoiced, 0.0, 1.0, 0.7);
        Sensitivity = clamp(Sensitivity, 0.0, 1.0, 0.5);
        Clarity = clamp(Clarity, 0.0, 1.0, 0.7);
        Width = clamp(Width, 0.0, 1.0, 0.3);
        AttackMilliseconds = clamp(AttackMilliseconds, 0.5, 200.0, 3.0);
        ReleaseMilliseconds = clamp(ReleaseMilliseconds, 5.0, 2_000.0, 22.0);
        Original = clamp(Original, 0.0, 1.0, 0.0);
        VoiceGainDecibels = clamp(VoiceGainDecibels, -24.0, 24.0, 0.0);
        Leveling = clamp(Leveling, 0.0, 1.0, 0.6);
        PitchSnap = clamp(PitchSnap, 0.0, 1.0, 0.8);
        PitchOctave = Math.Clamp(PitchOctave, -3, 2);
        ModulationAttackMilliseconds = clamp(ModulationAttackMilliseconds, 0.5, 1_000.0, 5.0);
        ModulationReleaseMilliseconds = clamp(ModulationReleaseMilliseconds, 5.0, 5_000.0, 120.0);
        return this;
    }

    private static double clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
}
