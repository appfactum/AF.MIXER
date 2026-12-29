using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>Kategorien der Werksklänge von AF Prisma.</summary>
public static class PrismaPresetCategories
{
    /// <summary>Flächen.</summary>
    public const string Pad = "AF Prisma · Pads";

    /// <summary>Stimmen und Chöre.</summary>
    public const string Voice = "AF Prisma · Voices";

    /// <summary>Saiten und Bläser.</summary>
    public const string Acoustic = "AF Prisma · Strings & Winds";

    /// <summary>Glas und Glocken.</summary>
    public const string Glass = "AF Prisma · Glass & Bells";

    /// <summary>Tasten und Gezupftes.</summary>
    public const string Keys = "AF Prisma · Keys & Plucks";

    /// <summary>Bässe.</summary>
    public const string Bass = "AF Prisma · Bass";

    /// <summary>Melodie.</summary>
    public const string Lead = "AF Prisma · Leads";

    /// <summary>Bewegung und Landschaften.</summary>
    public const string Motion = "AF Prisma · Motion";
}

/// <summary>Werksklänge von AF Prisma (die Klänge selbst stehen im zweiten Teil der Klasse).</summary>
public static partial class PrismaPresets
{
    /// <summary>Standardklang neuer Spuren.</summary>
    public const string DefaultIdentifier = "prisma.glass-choir";

    private static readonly Lazy<IReadOnlyList<(InstrumentPreset<PrismaParameters> Preset, string Category)>> s_all = new(createAll);

    /// <summary>Alle Werksklänge.</summary>
    public static IReadOnlyList<InstrumentPreset<PrismaParameters>> All { get; } = [.. s_all.Value.Select(entry => entry.Preset)];

    /// <summary>Standardklang.</summary>
    public static InstrumentPreset<PrismaParameters> Default => FindByIdentifier(DefaultIdentifier) ?? All[0];

    /// <summary>Sucht einen Werksklang.</summary>
    public static InstrumentPreset<PrismaParameters>? FindByIdentifier(string? identifier) => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Neuer Klang: Stimme und Glocke auf halbem Weg, Pad und Makros belegt.</summary>
    public static PrismaParameters CreateNew()
    {
        PrismaParameters sound = new();
        addPerformanceControls(sound);
        return sound.Normalize();
    }

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string? identifier) => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier).Category ?? string.Empty;

    private static (InstrumentPreset<PrismaParameters>, string) create(string name, string english, string german, string category, Action<PrismaParameters> configure)
    {
        string identifier = "prisma." + name;
        return (new InstrumentPreset<PrismaParameters>(identifier, new LocalizedName(english, german), () =>
        {
            PrismaParameters sound = new();
            configure(sound);
            addPerformanceControls(sound);
            sound.OutputTrimDecibels = s_trims.TryGetValue(name, out double trim) ? trim : 0.0;
            return sound.Normalize();
        }), category);
    }

    // Pad und Makros, wenn der Klang keine eigenen hat: Das Pad bewegt Morph und Helligkeit; Makro 1 Morph, 2 Dehnen,
    // 3 Verwischen, 4 Hall. Das Modulationsrad verwandelt den Klang.
    private static void addPerformanceControls(PrismaParameters sound)
    {
        if (!sound.Matrix.Any(slot => slot.Source == PrismaModSource.PadX))
        {
            sound.Modulate(PrismaModSource.PadX, PrismaModDestination.Morph, 0.8);
        }

        if (!sound.Matrix.Any(slot => slot.Source == PrismaModSource.PadY))
        {
            sound.Modulate(PrismaModSource.PadY, PrismaModDestination.Cutoff, 0.35);
        }

        if (!sound.Matrix.Any(slot => slot.Source == PrismaModSource.ModWheel))
        {
            sound.Modulate(PrismaModSource.ModWheel, PrismaModDestination.Morph, 0.5);
        }

        if (!sound.Matrix.Any(slot => slot.Source is >= PrismaModSource.Macro1 and <= PrismaModSource.Macro8))
        {
            sound.Modulate(PrismaModSource.Macro1, PrismaModDestination.Morph, 0.8)
                .Modulate(PrismaModSource.Macro2, PrismaModDestination.Stretch, 0.3)
                .Modulate(PrismaModSource.Macro3, PrismaModDestination.Blur, 0.7)
                .Modulate(PrismaModSource.Macro4, PrismaModDestination.FxReverb, 0.4);
        }
    }

    /// <summary>Belegt beide Quellen und stellt den Morph ein.</summary>
    private static void between(PrismaParameters sound, string first, string second, double morph)
    {
        for (int index = 0; index < PrismaParameters.SourceCount; index++)
        {
            PrismaSourceSettings source = sound.Sources[index];
            source.FactoryIdentifier = index == 0 ? first : second;
            source.Travel = PrismaFactorySpectra.Find(source.FactoryIdentifier)?.IsDecaying == true ? PrismaTravel.Once : PrismaTravel.PingPong;
        }

        sound.Morph = morph;
    }

    /// <summary>Verwandelt Tonhöhen, Farbe, Bewegung und Geräusch getrennt.</summary>
    private static void split(PrismaParameters sound, double pitch, double color, double motion, double noise)
        => (sound.IsMorphSplit, sound.MorphPitch, sound.MorphColor, sound.MorphMotion, sound.MorphNoise) = (true, pitch, color, motion, noise);

    /// <summary>Pegel einer Quelle: Töne, Geräusch, Anschlag und Formant.</summary>
    private static PrismaSourceSettings levels(this PrismaSourceSettings source, double tone = 0.8, double noise = 0.5, double strike = 0.5, double formant = 0.6)
    {
        (source.Tone, source.Noise, source.Strike, source.Formant) = (tone, noise, strike, formant);
        return source;
    }

    /// <summary>Verlauf einer Quelle.</summary>
    private static PrismaSourceSettings path(this PrismaSourceSettings source, double scan, double position = 0.0, PrismaTravel travel = PrismaTravel.PingPong)
    {
        (source.Scan, source.Position, source.Travel) = (scan, position, travel);
        return source;
    }

    /// <summary>Tonhöhe einer Quelle in Halbtönen.</summary>
    private static PrismaSourceSettings tuned(this PrismaSourceSettings source, double semitones)
    {
        source.PitchSemitones = semitones;
        return source;
    }

    /// <summary>Brechung: Dehnen, Versetzen, gerade und ungerade, Unruhe.</summary>
    private static void refract(PrismaParameters sound, double stretch, double shift = 0.0, double oddEven = 0.0, double jitter = 0.0)
        => (sound.Stretch, sound.Shift, sound.OddEven, sound.Jitter) = (stretch, shift, oddEven, jitter);

    /// <summary>Magnet.</summary>
    private static void magnet(PrismaParameters sound, PrismaMagnetTarget target, double amount = 1.0)
        => (sound.MagnetTarget, sound.Magnet) = (target, amount);

    /// <summary>Relief.</summary>
    private static void relief(PrismaParameters sound, double cutoffHz, double slope = 12.0, double resonance = 0.1, double envelopeOctaves = 0.0, PrismaReliefType type = PrismaReliefType.LowPass, double keyTracking = 0.3)
        => (sound.CutoffHz, sound.SlopeDecibels, sound.Resonance, sound.EnvelopeOctaves, sound.Relief, sound.KeyTracking)
            = (cutoffHz, slope, resonance, envelopeOctaves, type, keyTracking);

    /// <summary>Ausklang: Anstieg, Dämpfung, Verwischen und Neigung.</summary>
    private static void fade(PrismaParameters sound, double rise = 0.1, double damping = 0.0, double blur = 0.0, double tilt = 0.0)
        => (sound.Rise, sound.Damping, sound.BlurMilliseconds, sound.Tilt) = (rise, damping, blur, tilt);

    /// <summary>Fächer: Verteilen, Wandern, Tempo und Schwebung.</summary>
    private static void spread(PrismaParameters sound, double amount, double wander = 0.3, double hertz = 0.4, double beating = 0.2, PrismaFanPattern pattern = PrismaFanPattern.Scattered)
        => (sound.Spread, sound.Wander, sound.WanderHertz, sound.Beating, sound.Fan) = (amount, wander, hertz, beating, pattern);

    /// <summary>Lautstärkehüllkurve.</summary>
    private static void envelope(PrismaParameters sound, double attack, double decay, double sustain, double release)
        => (sound.AmplitudeEnvelope.AttackMilliseconds, sound.AmplitudeEnvelope.DecayMilliseconds, sound.AmplitudeEnvelope.SustainLevel, sound.AmplitudeEnvelope.ReleaseMilliseconds)
            = (attack, decay, sustain, release);

    /// <summary>Freie Hüllkurve 1 (bewegt auch das Relief).</summary>
    private static void sweep(PrismaParameters sound, double attack, double decay, double sustain = 0.0)
        => (sound.ModulationEnvelopes[0].AttackMilliseconds, sound.ModulationEnvelopes[0].DecayMilliseconds, sound.ModulationEnvelopes[0].SustainLevel) = (attack, decay, sustain);

    /// <summary>Unisono.</summary>
    private static void unison(PrismaParameters sound, int voices, double cents, double scatter = 0.4)
        => (sound.Unison, sound.UnisonCents, sound.Scatter) = (voices, cents, scatter);

    /// <summary>LFO 1 auf ein Ziel.</summary>
    private static void sway(PrismaParameters sound, double hertz, PrismaModDestination destination, double amount, WaveLfoShape shape = WaveLfoShape.Sine)
    {
        (sound.Lfos[0].RateHz, sound.Lfos[0].Shape) = (hertz, shape);
        sound.Modulate(PrismaModSource.Lfo1, destination, amount);
    }

    /// <summary>Schritte im Achtelraster auf ein Ziel.</summary>
    private static void steps(PrismaParameters sound, PrismaModDestination destination, double amount, double[] values)
    {
        sound.Steps.Length = values.Length;
        sound.Steps.Division = WaveSyncDivision.Eighth;
        values.CopyTo(sound.Steps.Values, 0);
        sound.Modulate(PrismaModSource.Steps, destination, amount);
    }

    /// <summary>Hall.</summary>
    private static void hall(PrismaParameters sound, double mix, double decaySeconds = 2.6, double size = 0.65)
    {
        WaveReverbSettings reverb = sound.Effects.Reverb;
        (reverb.IsEnabled, reverb.Mix, reverb.DecaySeconds, reverb.Size) = (mix > 0.0, mix, decaySeconds, size);
    }

    /// <summary>Synchrones Echo.</summary>
    private static void echo(PrismaParameters sound, double mix, WaveSyncDivision division = WaveSyncDivision.DottedEighth, double feedback = 0.35)
    {
        WaveDelaySettings delay = sound.Effects.Delay;
        (delay.IsEnabled, delay.IsTempoSynced, delay.Division, delay.Mix, delay.Feedback, delay.IsPingPong) = (true, true, division, mix, feedback, true);
    }

    /// <summary>Chorus.</summary>
    private static void chorus(PrismaParameters sound, double mix, double rate = 0.5, double depth = 0.4)
        => (sound.Effects.Chorus.IsEnabled, sound.Effects.Chorus.Mix, sound.Effects.Chorus.RateHz, sound.Effects.Chorus.Depth) = (true, mix, rate, depth);

    /// <summary>Verzerrung.</summary>
    private static void drive(PrismaParameters sound, double amount, WaveDriveType type = WaveDriveType.Tape)
        => (sound.Effects.Drive.IsEnabled, sound.Effects.Drive.Amount, sound.Effects.Drive.Type) = (true, amount, type);

    /// <summary>Mono oder legato mit Gleiten.</summary>
    private static void solo(PrismaParameters sound, double glide, PolyphonicPlayMode mode = PolyphonicPlayMode.Legato)
        => (sound.PlayMode, sound.GlideMilliseconds, sound.IsGlideLegatoOnly) = (mode, glide, true);
}
