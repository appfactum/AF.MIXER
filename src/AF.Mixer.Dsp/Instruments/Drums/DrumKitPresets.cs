namespace AF.Mixer.Dsp.Instruments.Drums;

/// <summary>Werks-Kits und Namen der Instrumente (für die Klaviatur im Piano-Roll).</summary>
public static class DrumKitPresets
{
    /// <summary>Weiches, klassisches Analog-Kit mit langer, runder Bassdrum.</summary>
    public static InstrumentPreset<DrumKitParameters> ClassicAnalog { get; } = new(
        "drums.classic-analog",
        new LocalizedName("Classic Analog Kit", "Klassisches Analog-Kit"),
        () => CreateKit(DrumCircuitStyle.ClassicAnalog, kickDecay: 1.0, kickTune: 0.0, hatTone: 0.4));

    /// <summary>Druckvolles Kit mit Klick-Bassdrum und knackiger Snare – für House und Techno.</summary>
    public static InstrumentPreset<DrumKitParameters> PunchyClub { get; } = new(
        "drums.punchy-club",
        new LocalizedName("Punchy Club Kit", "Druckvolles Club-Kit"),
        () => CreateKit(DrumCircuitStyle.Punchy, kickDecay: 1.0, kickTune: 0.0, hatTone: 0.5));

    /// <summary>Tief gestimmte, lang klingende Bassdrum, scharfe Hi-Hats – für Trap und Hip-Hop.</summary>
    public static InstrumentPreset<DrumKitParameters> DeepTrap { get; } = new(
        "drums.deep-trap",
        new LocalizedName("Deep Trap Kit", "Tiefes Trap-Kit"),
        () => CreateKit(DrumCircuitStyle.ClassicAnalog, kickDecay: 3.0, kickTune: -3.0, hatTone: 0.8));

    /// <summary>Alle Werks-Kits.</summary>
    public static IReadOnlyList<InstrumentPreset<DrumKitParameters>> All { get; } = [ClassicAnalog, PunchyClub, DeepTrap];

    /// <summary>Sucht ein Kit über seinen Bezeichner.</summary>
    public static InstrumentPreset<DrumKitParameters>? FindByIdentifier(string identifier)
        => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Name eines Instruments in beiden Sprachen.</summary>
    public static LocalizedName SoundName(DrumSoundKind soundKind) => soundKind switch
    {
        DrumSoundKind.Kick => new("Kick", "Bassdrum"),
        DrumSoundKind.Snare => new("Snare", "Snare"),
        DrumSoundKind.Clap => new("Clap", "Clap"),
        DrumSoundKind.Rimshot => new("Rimshot", "Rimshot"),
        DrumSoundKind.ClosedHiHat => new("Closed Hi-Hat", "Hi-Hat geschl."),
        DrumSoundKind.OpenHiHat => new("Open Hi-Hat", "Hi-Hat offen"),
        DrumSoundKind.LowTom => new("Low Tom", "Tom tief"),
        DrumSoundKind.MidTom => new("Mid Tom", "Tom mittel"),
        DrumSoundKind.HighTom => new("High Tom", "Tom hoch"),
        DrumSoundKind.Cowbell => new("Cowbell", "Kuhglocke"),
        _ => new("Cymbal", "Becken"),
    };

    private static DrumKitParameters CreateKit(DrumCircuitStyle circuitStyle, double kickDecay, double kickTune, double hatTone)
    {
        DrumKitParameters kit = new() { CircuitStyle = circuitStyle };
        kit.Sounds[DrumSoundKind.Kick] = new DrumSoundSettings { Level = 1.0, DecayFactor = kickDecay, TuneSemitones = kickTune, Tone = 0.5 };
        kit.Sounds[DrumSoundKind.Snare] = new DrumSoundSettings { Level = 0.75, Tone = 0.55, Pan = 0.05 };
        kit.Sounds[DrumSoundKind.Clap] = new DrumSoundSettings { Level = 0.7, Pan = -0.05 };
        kit.Sounds[DrumSoundKind.Rimshot] = new DrumSoundSettings { Level = 0.5, Pan = 0.1 };
        kit.Sounds[DrumSoundKind.ClosedHiHat] = new DrumSoundSettings { Level = 0.45, Tone = hatTone, Pan = 0.25 };
        kit.Sounds[DrumSoundKind.OpenHiHat] = new DrumSoundSettings { Level = 0.42, Tone = hatTone, Pan = 0.25 };
        kit.Sounds[DrumSoundKind.LowTom] = new DrumSoundSettings { Level = 0.75, Pan = -0.35 };
        kit.Sounds[DrumSoundKind.MidTom] = new DrumSoundSettings { Level = 0.72, Pan = 0.0 };
        kit.Sounds[DrumSoundKind.HighTom] = new DrumSoundSettings { Level = 0.7, Pan = 0.35 };
        kit.Sounds[DrumSoundKind.Cowbell] = new DrumSoundSettings { Level = 0.22, Pan = -0.2 };
        kit.Sounds[DrumSoundKind.Cymbal] = new DrumSoundSettings { Level = 0.4, Pan = -0.3 };
        return kit;
    }
}
