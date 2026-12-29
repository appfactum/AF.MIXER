using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Materia;

/// <summary>Kategorien der Werksklänge von AF Materia.</summary>
public static class MateriaPresetCategories
{
    /// <summary>Zupfen.</summary>
    public const string Pluck = "AF Materia · Pluck";

    /// <summary>Schlagen.</summary>
    public const string Strike = "AF Materia · Strike";

    /// <summary>Streichen und Blasen.</summary>
    public const string Bow = "AF Materia · Bow & Breath";

    /// <summary>Glocken und Metall.</summary>
    public const string Metal = "AF Materia · Bells & Metal";

    /// <summary>Bässe.</summary>
    public const string Bass = "AF Materia · Bass";

    /// <summary>Flächen.</summary>
    public const string Pad = "AF Materia · Pads";

    /// <summary>Rhythmisches.</summary>
    public const string Rhythm = "AF Materia · Motion";

    /// <summary>Fremdes.</summary>
    public const string Alien = "AF Materia · Alien";
}

/// <summary>Werksklänge von AF Materia (die Klänge selbst stehen in den übrigen Teilen der Klasse).</summary>
public static partial class MateriaPresets
{
    /// <summary>Standardklang neuer Spuren.</summary>
    public const string DefaultIdentifier = "materia.moonwood";

    private static readonly Lazy<IReadOnlyList<(InstrumentPreset<MateriaParameters> Preset, string Category)>> s_all = new(createAll);

    /// <summary>Alle Werksklänge.</summary>
    public static IReadOnlyList<InstrumentPreset<MateriaParameters>> All { get; } = [.. s_all.Value.Select(entry => entry.Preset)];

    /// <summary>Standardklang.</summary>
    public static InstrumentPreset<MateriaParameters> Default => FindByIdentifier(DefaultIdentifier) ?? All[0];

    /// <summary>Sucht einen Werksklang.</summary>
    public static InstrumentPreset<MateriaParameters>? FindByIdentifier(string? identifier) => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string? identifier) => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier).Category ?? string.Empty;

    // Ein Werksklang: Körper A mit Form, Material, Ausklang und Anschlagpunkt, dann alles Übrige.
    private static (InstrumentPreset<MateriaParameters>, string) create(string name, string english, string german, string category,
        MateriaShape shape, double material, double decaySeconds, double position, Action<MateriaParameters> configure)
    {
        string identifier = "materia." + name;
        return (new InstrumentPreset<MateriaParameters>(identifier, new LocalizedName(english, german), () =>
        {
            MateriaParameters sound = new();
            MateriaBodySettings body = sound.Bodies[0];
            (body.Shape, body.Material, body.DecaySeconds, body.Position) = (shape, material, decaySeconds, position);
            configure(sound);
            addPerformanceControls(sound);
            sound.OutputTrimDecibels = s_trims.TryGetValue(name, out double trim) ? trim : 0.0;
            return sound.Normalize();
        }), category);
    }

    // Pad und Makros, wenn der Klang keine eigenen hat: Pad X verwandelt das Material, Pad Y bringt die Reibung ins Spiel;
    // Makro 1 Länge, 2 Härte, 3 Kopplung, 4 Hall.
    private static void addPerformanceControls(MateriaParameters sound)
    {
        if (!sound.Matrix.Any(slot => slot.Source == MateriaModSource.PadX))
        {
            sound.Modulate(MateriaModSource.PadX, MateriaModDestination.MaterialA, sound.Bodies[0].Material > 0.5 ? -0.6 : 0.6);
        }

        if (!sound.Matrix.Any(slot => slot.Source == MateriaModSource.PadY))
        {
            sound.Modulate(MateriaModSource.PadY, sound.Friction.Level > 0.0 ? MateriaModDestination.FrictionPressure : MateriaModDestination.FrictionLevel, 0.6);
        }

        if (!sound.Matrix.Any(slot => slot.Source is >= MateriaModSource.Macro1 and <= MateriaModSource.Macro8))
        {
            sound.Modulate(MateriaModSource.Macro1, MateriaModDestination.DecayA, 0.4)
                .Modulate(MateriaModSource.Macro1, MateriaModDestination.DecayB, 0.4)
                .Modulate(MateriaModSource.Macro2, MateriaModDestination.Hardness, 0.6)
                .Modulate(MateriaModSource.Macro3, MateriaModDestination.Coupling, 0.5)
                .Modulate(MateriaModSource.Macro4, MateriaModDestination.FxReverb, 0.4);
        }
    }

    /// <summary>Schaltet Körper B dazu.</summary>
    private static MateriaBodySettings second(MateriaParameters sound, MateriaShape shape, double material, double decaySeconds, MateriaCoupling coupling, double amount, double balance = 0.0, double pitch = 0.0)
    {
        MateriaBodySettings body = sound.Bodies[1];
        (body.IsEnabled, body.Shape, body.Material, body.DecaySeconds, body.PitchSemitones) = (true, shape, material, decaySeconds, pitch);
        (sound.Coupling, sound.CouplingAmount, sound.Balance) = (coupling, amount, balance);
        return body;
    }

    /// <summary>Stellt den Schlag ein.</summary>
    private static void strike(MateriaParameters sound, MateriaStrikeKind kind, double hardness, double noise = 0.2, double level = 0.8)
        => (sound.Strike.Kind, sound.Strike.Hardness, sound.Strike.Noise, sound.Strike.Level) = (kind, hardness, noise, level);

    /// <summary>Stellt die Reibung ein (ohne Schlag, wenn <paramref name="strikeLevel"/> null ist).</summary>
    private static void rub(MateriaParameters sound, MateriaFrictionKind kind, double level, double pressure, double speed, double grain, double attack, double release, double strikeLevel = 0.0)
    {
        MateriaFrictionSettings friction = sound.Friction;
        (friction.Kind, friction.Level, friction.Pressure, friction.Speed, friction.Grain) = (kind, level, pressure, speed, grain);
        (friction.Envelope.AttackMilliseconds, friction.Envelope.ReleaseMilliseconds) = (attack, release);
        sound.Strike.Level = strikeLevel;
    }

    /// <summary>Stellt das Filter ein.</summary>
    private static void filter(MateriaParameters sound, double cutoffHz, double resonance = 0.1, double envelopeOctaves = 0.0, WaveFilterType type = WaveFilterType.Ladder12, double keyTracking = 0.3)
        => (sound.Filter.IsEnabled, sound.Filter.CutoffHz, sound.Filter.Resonance, sound.Filter.EnvelopeOctaves, sound.Filter.Type, sound.Filter.KeyTracking)
            = (true, cutoffHz, resonance, envelopeOctaves, type, keyTracking);

    /// <summary>Hall.</summary>
    private static void hall(MateriaParameters sound, double mix, double decaySeconds = 2.4, double size = 0.6)
    {
        WaveReverbSettings reverb = sound.Effects.Reverb;
        (reverb.IsEnabled, reverb.Mix, reverb.DecaySeconds, reverb.Size) = (true, mix, decaySeconds, size);
    }

    /// <summary>Synchrones Echo.</summary>
    private static void echo(MateriaParameters sound, double mix, WaveSyncDivision division = WaveSyncDivision.DottedEighth, double feedback = 0.35)
    {
        WaveDelaySettings delay = sound.Effects.Delay;
        (delay.IsEnabled, delay.IsTempoSynced, delay.Division, delay.Feedback, delay.IsPingPong, delay.Mix) = (true, true, division, feedback, true, mix);
    }

    /// <summary>Chorus.</summary>
    private static void chorus(MateriaParameters sound, double mix, double rateHz = 0.5, double depth = 0.4)
        => (sound.Effects.Chorus.IsEnabled, sound.Effects.Chorus.Mix, sound.Effects.Chorus.RateHz, sound.Effects.Chorus.Depth) = (true, mix, rateHz, depth);

    /// <summary>Verzerrung.</summary>
    private static void drive(MateriaParameters sound, double amount, WaveDriveType type = WaveDriveType.Tape)
        => (sound.Effects.Drive.IsEnabled, sound.Effects.Drive.Amount, sound.Effects.Drive.Type) = (true, amount, type);

    /// <summary>Ausklang nach dem Loslassen in ms.</summary>
    private static void release(MateriaParameters sound, double milliseconds) => sound.AmplitudeEnvelope.ReleaseMilliseconds = milliseconds;

    /// <summary>Stellt einen LFO ein.</summary>
    private static void lfo(MateriaParameters sound, int index, WaveLfoShape shape, double rateHz)
        => (sound.Lfos[index].Shape, sound.Lfos[index].RateHz) = (shape, rateHz);

    /// <summary>Stellt die Schritte ein.</summary>
    private static void steps(MateriaParameters sound, WaveSyncDivision division, params double[] values)
    {
        sound.Steps.Division = division;
        sound.Steps.Length = values.Length;
        values.CopyTo(sound.Steps.Values, 0);
    }
}
