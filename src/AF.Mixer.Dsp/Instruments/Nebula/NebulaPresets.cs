using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Nebula;

/// <summary>Kategorien der Werksklänge von AF Nebula.</summary>
public static class NebulaPresetCategories
{
    /// <summary>Flächen.</summary>
    public const string Pad = "AF Nebula · Pads";

    /// <summary>Stimmen und Chöre.</summary>
    public const string Voice = "AF Nebula · Voices";

    /// <summary>Saiten und Bläser.</summary>
    public const string Acoustic = "AF Nebula · Strings & Winds";

    /// <summary>Glas und Glocken.</summary>
    public const string Glass = "AF Nebula · Glass & Bells";

    /// <summary>Bässe.</summary>
    public const string Bass = "AF Nebula · Bass";

    /// <summary>Melodie.</summary>
    public const string Lead = "AF Nebula · Leads";

    /// <summary>Rhythmus.</summary>
    public const string Rhythm = "AF Nebula · Motion";

    /// <summary>Landschaften und Fremdes.</summary>
    public const string Landscape = "AF Nebula · Landscapes";
}

/// <summary>Werksklänge von AF Nebula (die Klänge selbst stehen im zweiten Teil der Klasse).</summary>
public static partial class NebulaPresets
{
    /// <summary>Standardklang neuer Spuren.</summary>
    public const string DefaultIdentifier = "nebula.star-mist";

    private static readonly Lazy<IReadOnlyList<(InstrumentPreset<NebulaParameters> Preset, string Category)>> s_all = new(createAll);

    /// <summary>Alle Werksklänge.</summary>
    public static IReadOnlyList<InstrumentPreset<NebulaParameters>> All { get; } = [.. s_all.Value.Select(entry => entry.Preset)];

    /// <summary>Standardklang.</summary>
    public static InstrumentPreset<NebulaParameters> Default => FindByIdentifier(DefaultIdentifier) ?? All[0];

    /// <summary>Sucht einen Werksklang.</summary>
    public static InstrumentPreset<NebulaParameters>? FindByIdentifier(string? identifier) => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Neuer Klang: eine Wolke aus dem Chor, Pad und Makros belegt.</summary>
    public static NebulaParameters CreateNew()
    {
        NebulaParameters sound = new();
        addPerformanceControls(sound);
        return sound.Normalize();
    }

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string? identifier) => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier).Category ?? string.Empty;

    private static (InstrumentPreset<NebulaParameters>, string) create(string name, string english, string german, string category, Action<NebulaParameters> configure)
    {
        string identifier = "nebula." + name;
        return (new InstrumentPreset<NebulaParameters>(identifier, new LocalizedName(english, german), () =>
        {
            NebulaParameters sound = new();
            sound.Clouds[0].IsEnabled = false;
            configure(sound);
            addPerformanceControls(sound);
            sound.OutputTrimDecibels = s_trims.TryGetValue(name, out double trim) ? trim : 0.0;
            return sound.Normalize();
        }), category);
    }

    // Pad und Makros, wenn der Klang keine eigenen hat: Das Pad bewegt Ort und Dichte; Makro 1 Größe, 2 Umkreis,
    // 3 Intervalle, 4 Hall. Das Modulationsrad weitet den Umkreis.
    private static void addPerformanceControls(NebulaParameters sound)
    {
        if (!sound.Matrix.Any(slot => slot.Source == NebulaModSource.PadX))
        {
            sound.Modulate(NebulaModSource.PadX, NebulaModDestination.Position, 0.6);
        }

        if (!sound.Matrix.Any(slot => slot.Source == NebulaModSource.PadY))
        {
            sound.Modulate(NebulaModSource.PadY, NebulaModDestination.Density, 0.5);
        }

        if (!sound.Matrix.Any(slot => slot.Source == NebulaModSource.ModWheel))
        {
            sound.Modulate(NebulaModSource.ModWheel, NebulaModDestination.Spray, 0.4);
        }

        if (!sound.Matrix.Any(slot => slot.Source is >= NebulaModSource.Macro1 and <= NebulaModSource.Macro8))
        {
            sound.Modulate(NebulaModSource.Macro1, NebulaModDestination.GrainSize, 0.6)
                .Modulate(NebulaModSource.Macro2, NebulaModDestination.Spray, 0.7)
                .Modulate(NebulaModSource.Macro3, NebulaModDestination.Interval, 0.7)
                .Modulate(NebulaModSource.Macro4, NebulaModDestination.FxReverb, 0.4);
        }
    }

    /// <summary>Belegt die nächste freie Wolke mit einer Werksaufnahme.</summary>
    private static NebulaCloudSettings cloud(NebulaParameters sound, string recording, double position, double size, double density, double level = 0.8, double pitch = 0.0)
    {
        NebulaCloudSettings cloud = sound.Clouds.First(candidate => !candidate.IsEnabled);
        bool isPitched = NebulaFactoryRecordings.Find(recording)?.IsPitched == true;
        (cloud.IsEnabled, cloud.FactoryIdentifier, cloud.Position, cloud.SizeMilliseconds, cloud.Density, cloud.Level, cloud.PitchSemitones) = (true, recording, position, size, density, level, pitch);
        (cloud.Tuning, cloud.KeyTracking) = isPitched ? (NebulaTuning.Tuned, 1.0) : (NebulaTuning.Free, 0.0);
        return cloud;
    }

    /// <summary>Lauf und Umkreis.</summary>
    private static NebulaCloudSettings drift(this NebulaCloudSettings cloud, double scan, double spray, NebulaTravel travel = NebulaTravel.Loop, double noteOffset = 0.3)
    {
        (cloud.Scan, cloud.Spray, cloud.Travel, cloud.NoteOffset) = (scan, spray, travel, noteOffset);
        return cloud;
    }

    /// <summary>Gleichphasig, mit Formant und Kern.</summary>
    private static NebulaCloudSettings locked(this NebulaCloudSettings cloud, double formant = 0.0, double core = 0.0)
    {
        (cloud.Tuning, cloud.Formant, cloud.Core) = (NebulaTuning.InPhase, formant, core);
        return cloud;
    }

    /// <summary>Streuung: Verstimmung, Breite, Pegel, Helligkeit und Richtung der Körner.</summary>
    private static NebulaCloudSettings scatter(this NebulaCloudSettings cloud, double cents = 4.0, double spread = 0.8, double level = 0.2, double brightness = 0.0, double reverse = 0.0)
    {
        (cloud.DetuneCents, cloud.Spread, cloud.LevelScatter, cloud.FilterScatter, cloud.Reverse) = (cents, spread, level, brightness, reverse);
        return cloud;
    }

    /// <summary>Intervallsprünge.</summary>
    private static NebulaCloudSettings leap(this NebulaCloudSettings cloud, double chance, NebulaIntervals intervals = NebulaIntervals.Octave)
    {
        (cloud.IntervalChance, cloud.Intervals) = (chance, intervals);
        return cloud;
    }

    /// <summary>Form der Körner: Kante, Neigung, Unruhe.</summary>
    private static NebulaCloudSettings shape(this NebulaCloudSettings cloud, double softness, double tilt = 0.0, double unrest = 0.8)
    {
        (cloud.Softness, cloud.Tilt, cloud.Unrest) = (softness, tilt, unrest);
        return cloud;
    }

    /// <summary>Körner im Takt.</summary>
    private static NebulaCloudSettings beat(this NebulaCloudSettings cloud, WaveSyncDivision division, double chance = 1.0)
    {
        (cloud.Flow, cloud.Division, cloud.Chance) = (NebulaFlow.Beat, division, chance);
        return cloud;
    }

    /// <summary>Gezupfte Form: harte Kante vorn, langer Ausklang.</summary>
    private static NebulaCloudSettings plucked(this NebulaCloudSettings cloud, double softness = 0.9) => cloud.shape(softness, -0.97, 0.0);

    /// <summary>Lage und Rauheit auf der Klangkarte.</summary>
    private static NebulaCloudSettings mapped(this NebulaCloudSettings cloud, double texture, double pan = 0.0)
    {
        (cloud.Texture, cloud.Pan) = (texture, pan);
        return cloud;
    }

    /// <summary>Lautstärkehüllkurve.</summary>
    private static void envelope(NebulaParameters sound, double attack, double decay, double sustain, double release)
        => (sound.AmplitudeEnvelope.AttackMilliseconds, sound.AmplitudeEnvelope.DecayMilliseconds, sound.AmplitudeEnvelope.SustainLevel, sound.AmplitudeEnvelope.ReleaseMilliseconds)
            = (attack, decay, sustain, release);

    /// <summary>Freie Hüllkurve 1 (bewegt auch das Filter).</summary>
    private static void sweep(NebulaParameters sound, double attack, double decay, double sustain = 0.0)
        => (sound.ModulationEnvelopes[0].AttackMilliseconds, sound.ModulationEnvelopes[0].DecayMilliseconds, sound.ModulationEnvelopes[0].SustainLevel) = (attack, decay, sustain);

    /// <summary>Filter.</summary>
    private static void filter(NebulaParameters sound, double cutoffHz, double resonance = 0.1, double envelopeOctaves = 0.0, WaveFilterType type = WaveFilterType.Multimode, double keyTracking = 0.3)
        => (sound.Filter.IsEnabled, sound.Filter.CutoffHz, sound.Filter.Resonance, sound.Filter.EnvelopeOctaves, sound.Filter.Type, sound.Filter.KeyTracking)
            = (true, cutoffHz, resonance, envelopeOctaves, type, keyTracking);

    /// <summary>Unisono.</summary>
    private static void unison(NebulaParameters sound, int voices, double cents, double scatter = 0.4)
        => (sound.Unison, sound.UnisonCents, sound.Scatter) = (voices, cents, scatter);

    /// <summary>LFO 1 auf ein Ziel.</summary>
    private static void sway(NebulaParameters sound, double hertz, NebulaModDestination destination, double amount, WaveLfoShape shape = WaveLfoShape.Sine)
    {
        (sound.Lfos[0].RateHz, sound.Lfos[0].Shape) = (hertz, shape);
        sound.Modulate(NebulaModSource.Lfo1, destination, amount);
    }

    /// <summary>Hall.</summary>
    private static void hall(NebulaParameters sound, double mix, double decaySeconds = 2.6, double size = 0.65)
    {
        WaveReverbSettings reverb = sound.Effects.Reverb;
        (reverb.IsEnabled, reverb.Mix, reverb.DecaySeconds, reverb.Size) = (mix > 0.0, mix, decaySeconds, size);
    }

    /// <summary>Synchrones Echo.</summary>
    private static void echo(NebulaParameters sound, double mix, WaveSyncDivision division = WaveSyncDivision.DottedEighth, double feedback = 0.35)
    {
        WaveDelaySettings delay = sound.Effects.Delay;
        (delay.IsEnabled, delay.IsTempoSynced, delay.Division, delay.Mix, delay.Feedback, delay.IsPingPong) = (true, true, division, mix, feedback, true);
    }

    /// <summary>Chorus.</summary>
    private static void chorus(NebulaParameters sound, double mix, double rate = 0.5, double depth = 0.4)
        => (sound.Effects.Chorus.IsEnabled, sound.Effects.Chorus.Mix, sound.Effects.Chorus.RateHz, sound.Effects.Chorus.Depth) = (true, mix, rate, depth);

    /// <summary>Verzerrung.</summary>
    private static void drive(NebulaParameters sound, double amount, WaveDriveType type = WaveDriveType.Tape)
        => (sound.Effects.Drive.IsEnabled, sound.Effects.Drive.Amount, sound.Effects.Drive.Type) = (true, amount, type);

    /// <summary>Mono oder legato mit Gleiten.</summary>
    private static void solo(NebulaParameters sound, double glide, PolyphonicPlayMode mode = PolyphonicPlayMode.Legato)
        => (sound.PlayMode, sound.GlideMilliseconds, sound.IsGlideLegatoOnly) = (mode, glide, true);
}
