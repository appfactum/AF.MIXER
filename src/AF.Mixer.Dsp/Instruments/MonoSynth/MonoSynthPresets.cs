namespace AF.Mixer.Dsp.Instruments.MonoSynth;

/// <summary>Kategorien der Werks-Klänge des AF Mono (wie beim FM-Synth feste Bezeichnungen).</summary>
public static class MonoPresetCategories
{
    /// <summary>Bässe.</summary>
    public const string Bass = "AF Mono · Bass";

    /// <summary>Solo-Klänge.</summary>
    public const string Lead = "AF Mono · Lead";

    /// <summary>Sequenzen und Arpeggios.</summary>
    public const string Sequence = "AF Mono · Sequence";

    /// <summary>Flächen und Drones.</summary>
    public const string PadDrone = "AF Mono · Pad & Drone";

    /// <summary>Schlagzeug-Klänge.</summary>
    public const string Percussion = "AF Mono · Percussion";

    /// <summary>Effekte.</summary>
    public const string Effects = "AF Mono · Effects";

    /// <summary>Sprechende Klänge.</summary>
    public const string Vocoder = "AF Mono · Vocoder";
}

/// <summary>Ein Werks-Preset des AF Mono.</summary>
public sealed class MonoSynthPreset
{
    private readonly Func<MonoSynthParameters> _factory;

    /// <summary>Erzeugt das Preset.</summary>
    /// <param name="identifier">Stabiler, sprachneutraler Bezeichner für Projektdateien.</param>
    /// <param name="name">Angezeigter Name in beiden Sprachen.</param>
    /// <param name="factory">Erzeugt jeweils frische Parameter.</param>
    /// <param name="category">Kategorie (<see cref="MonoPresetCategories"/>).</param>
    public MonoSynthPreset(string identifier, LocalizedName name, Func<MonoSynthParameters> factory, string category)
    {
        Identifier = identifier;
        Name = name;
        Category = category;
        _factory = factory;
    }

    /// <summary>Stabiler Bezeichner.</summary>
    public string Identifier { get; }

    /// <summary>Name in beiden Sprachen.</summary>
    public LocalizedName Name { get; }

    /// <summary>Kategorie.</summary>
    public string Category { get; }

    /// <summary>Frische Parameter; ohne eigene Pad-Belegung bekommt das Preset die seiner Kategorie.</summary>
    public MonoSynthParameters CreateParameters() => MonoPresetKit.Finish(_factory(), Category);
}

/// <summary>
/// Werks-Presets des Mono-Synths. Namen beschreiben den Klang, nicht ein Vorbild-Gerät.
/// </summary>
public static partial class MonoSynthPresets
{
    private static IReadOnlyList<MonoSynthPreset>? s_all;

    /// <summary>Warmer, runder Bass aus zwei leicht verstimmten Oszillatoren.</summary>
    public static MonoSynthPreset WarmBass { get; } = new(
        "mono.warm-bass",
        new LocalizedName("Warm Bass", "Warmer Bass"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Waveform = Waveform.Sawtooth, OctaveOffset = -1, Level = 1.0 },
                new OscillatorSettings { Waveform = Waveform.Pulse, OctaveOffset = -1, FineTuneCents = -6.0, Level = 0.6, PulseWidth = 0.42 },
                // Dreieck eine Oktave tiefer stützt den Grundton; zwei Oktaven tiefer lag er unhörbar bei 16 Hz.
                new OscillatorSettings { Waveform = Waveform.Triangle, OctaveOffset = -1, FineTuneCents = 3.0, Level = 0.4 },
            ],
            FilterCutoffHz = 260.0,
            FilterResonance = 0.22,
            FilterDrive = 2.2,
            FilterEnvelopeAmountOctaves = 2.6,
            FilterKeyTracking = 0.5,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 320.0, SustainLevel = 0.18, ReleaseMilliseconds = 180.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.5, DecayMilliseconds = 600.0, SustainLevel = 0.8, ReleaseMilliseconds = 90.0 },
            GlideMode = GlideMode.LegatoOnly,
            GlideMilliseconds = 35.0,
            OutputGainDecibels = 0.0,
        },
        MonoPresetCategories.Bass);

    /// <summary>
    /// Runder, tiefer Bass wie aus einem halbmodularen Moog-Pult: zwei Sägezähne wenige Cent auseinander, der Mixer
    /// leicht übersteuert, das Filter tief und fast ohne Resonanz.
    /// </summary>
    public static MonoSynthPreset FatBass { get; } = new(
        "mono.fat-bass",
        new LocalizedName("Fat Bass", "Fetter Bass"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Waveform = Waveform.Sawtooth, OctaveOffset = -1, Level = 1.0 },
                new OscillatorSettings { Waveform = Waveform.Sawtooth, OctaveOffset = -1, FineTuneCents = 4.0, Level = 1.0 },
                new OscillatorSettings { Level = 0.0 },
            ],
            MixerDrive = 0.3,
            FilterCutoffHz = 420.0,
            FilterResonance = 0.12,
            FilterDrive = 2.5,
            FilterEnvelopeAmountOctaves = 1.8,
            FilterKeyTracking = 0.4,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 420.0, SustainLevel = 0.3, ReleaseMilliseconds = 160.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 2.0, DecayMilliseconds = 800.0, SustainLevel = 0.9, ReleaseMilliseconds = 110.0 },
            GlideMode = GlideMode.LegatoOnly,
            GlideMilliseconds = 40.0,
            OutputGainDecibels = -7.0,
        },
        MonoPresetCategories.Bass);

    /// <summary>
    /// Gefahrener Bass: Sägezahn und Rechteck gleichphasig in den übersteuerten Mixer, das Filter mit viel Drive –
    /// knurrig, dicht und mit kräftigem Grundton.
    /// </summary>
    public static MonoSynthPreset DrivenBass { get; } = new(
        "mono.driven-bass",
        new LocalizedName("Driven Bass", "Gefahrener Bass"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Waveform = Waveform.Sawtooth, OctaveOffset = -1, Level = 1.0 },
                new OscillatorSettings { Waveform = Waveform.Pulse, OctaveOffset = -1, FineTuneCents = 5.0, Level = 0.9, PulseWidth = 0.5 },
                new OscillatorSettings { Level = 0.0 },
            ],
            MixerDrive = 0.7,
            FilterCutoffHz = 330.0,
            FilterResonance = 0.25,
            FilterDrive = 3.0,
            FilterEnvelopeAmountOctaves = 2.4,
            FilterKeyTracking = 0.4,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 0.8, DecayMilliseconds = 260.0, SustainLevel = 0.22, ReleaseMilliseconds = 140.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 700.0, SustainLevel = 0.85, ReleaseMilliseconds = 90.0 },
            GlideMode = GlideMode.LegatoOnly,
            GlideMilliseconds = 30.0,
            OutputColor = OutputColor.Warm,
            OutputGainDecibels = -4.0,
        },
        MonoPresetCategories.Bass);

    /// <summary>Quietschender Resonanzbass mit kurzer Filter-Hüllkurve und Slide.</summary>
    public static MonoSynthPreset AcidBass { get; } = new(
        "mono.acid-bass",
        new LocalizedName("Acid Bass", "Acid-Bass"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Waveform = Waveform.Sawtooth, OctaveOffset = -1, Level = 1.0 },
                new OscillatorSettings { Level = 0.0 },
                new OscillatorSettings { Level = 0.0 },
            ],
            FilterCutoffHz = 220.0,
            FilterResonance = 0.86,
            FilterDrive = 3.5,
            FilterEnvelopeAmountOctaves = 3.8,
            FilterKeyTracking = 0.2,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 0.5, DecayMilliseconds = 190.0, SustainLevel = 0.0, ReleaseMilliseconds = 120.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 0.8, DecayMilliseconds = 900.0, SustainLevel = 0.75, ReleaseMilliseconds = 40.0 },
            GlideMode = GlideMode.LegatoOnly,
            GlideMilliseconds = 60.0,
            VelocityToFilterOctaves = 1.6,
            OutputGainDecibels = -1.0,
        },
        MonoPresetCategories.Bass);

    /// <summary>Breiter Lead aus drei Sägezähnen mit Portamento.</summary>
    public static MonoSynthPreset ClassicLead { get; } = new(
        "mono.classic-lead",
        new LocalizedName("Classic Lead", "Klassischer Lead"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Waveform = Waveform.Sawtooth, Level = 1.0 },
                new OscillatorSettings { Waveform = Waveform.Sawtooth, FineTuneCents = 9.0, Level = 0.85 },
                new OscillatorSettings { Waveform = Waveform.Sawtooth, OctaveOffset = 1, FineTuneCents = -5.0, Level = 0.35 },
            ],
            FilterCutoffHz = 1_500.0,
            FilterResonance = 0.32,
            FilterDrive = 1.8,
            FilterEnvelopeAmountOctaves = 1.6,
            FilterKeyTracking = 0.6,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 15.0, DecayMilliseconds = 450.0, SustainLevel = 0.45, ReleaseMilliseconds = 300.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 6.0, DecayMilliseconds = 300.0, SustainLevel = 0.85, ReleaseMilliseconds = 260.0 },
            GlideMode = GlideMode.Always,
            GlideMilliseconds = 70.0,
            AnalogDriftAmount = 0.6,
            OutputGainDecibels = -3.0,
        },
        MonoPresetCategories.Lead);

    /// <summary>Tiefer, fast reiner Sub-Bass für moderne Produktionen.</summary>
    public static MonoSynthPreset SineSub { get; } = new(
        "mono.sine-sub",
        new LocalizedName("Sine Sub", "Sinus-Sub"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Waveform = Waveform.Sine, OctaveOffset = -1, Level = 1.0 },
                new OscillatorSettings { Waveform = Waveform.Triangle, OctaveOffset = -1, Level = 0.25 },
                new OscillatorSettings { Level = 0.0 },
            ],
            FilterCutoffHz = 900.0,
            FilterResonance = 0.0,
            FilterDrive = 1.2,
            FilterEnvelopeAmountOctaves = 0.0,
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 3.0, DecayMilliseconds = 800.0, SustainLevel = 0.9, ReleaseMilliseconds = 120.0 },
            AnalogDriftAmount = 0.1,
            OutputGainDecibels = 2.0,
        },
        MonoPresetCategories.Bass);

    /// <summary>Dicker Bass aus drei Oszillatoren und Sub, leicht übersteuerter Mixer.</summary>
    public static MonoSynthPreset LadderBass { get; } = new(
        "mono.ladder-bass",
        new LocalizedName("Ladder Bass", "Ladder-Bass"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 2.0, OctaveOffset = -1, Level = 1.0 },
                new OscillatorSettings { Shape = 2.6, OctaveOffset = -1, FineTuneCents = -7.0, Level = 0.8 },
                new OscillatorSettings { Shape = 0.0, OctaveOffset = -2, Level = 0.5 },
            ],
            SubOscillatorLevel = 0.3,
            MixerDrive = 0.45,
            FilterCutoffHz = 180.0,
            FilterResonance = 0.35,
            FilterDrive = 2.0,
            FilterEnvelopeAmountOctaves = 3.2,
            FilterKeyTracking = 0.33,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 380.0, SustainLevel = 0.15, ReleaseMilliseconds = 160.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 700.0, SustainLevel = 0.85, ReleaseMilliseconds = 80.0 },
            GlideMode = GlideMode.LegatoOnly,
            GlideMilliseconds = 30.0,
            AnalogDriftAmount = 0.35,
            OutputGainDecibels = -2.0,
        },
        MonoPresetCategories.Bass);

    /// <summary>Schneidender Lead: Oszillator 2 hart auf Oszillator 1 synchronisiert.</summary>
    public static MonoSynthPreset SyncLead { get; } = new(
        "mono.sync-lead",
        new LocalizedName("Sync Lead", "Sync-Lead"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 2.0, Level = 0.35 },
                new OscillatorSettings { Shape = 2.0, OctaveOffset = 1, SemitoneOffset = 5, Level = 1.0 },
                new OscillatorSettings { Level = 0.0 },
            ],
            Oscillator2Sync = true,
            MixerDrive = 0.3,
            FilterCutoffHz = 2_400.0,
            FilterResonance = 0.25,
            FilterDrive = 1.6,
            FilterEnvelopeAmountOctaves = 1.2,
            FilterKeyTracking = 0.67,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 5.0, DecayMilliseconds = 500.0, SustainLevel = 0.5, ReleaseMilliseconds = 300.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 5.0, DecayMilliseconds = 300.0, SustainLevel = 0.9, ReleaseMilliseconds = 250.0 },
            GlideMode = GlideMode.Always,
            GlideMilliseconds = 60.0,
            AnalogDriftAmount = 0.5,
            OutputGainDecibels = -4.0,
        },
        MonoPresetCategories.Lead);

    /// <summary>Knurrender Bass mit Rückkopplung in den Mixer und gesättigtem Filter.</summary>
    public static MonoSynthPreset FeedbackGrowl { get; } = new(
        "mono.feedback-growl",
        new LocalizedName("Feedback Growl", "Feedback-Growl"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 2.0, OctaveOffset = -1, Level = 1.0 },
                new OscillatorSettings { Shape = 3.4, OctaveOffset = -1, FineTuneCents = 5.0, Level = 0.7 },
                new OscillatorSettings { Level = 0.0 },
            ],
            NoiseLevel = 0.08,
            NoiseColor = NoiseColor.Pink,
            FeedbackLevel = 0.55,
            MixerDrive = 0.7,
            FilterCutoffHz = 300.0,
            FilterResonance = 0.5,
            FilterDrive = 3.0,
            FilterEnvelopeAmountOctaves = 2.5,
            FilterKeyTracking = 0.33,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 2.0, DecayMilliseconds = 250.0, SustainLevel = 0.3, ReleaseMilliseconds = 150.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 2.0, DecayMilliseconds = 600.0, SustainLevel = 0.85, ReleaseMilliseconds = 100.0 },
            GlideMode = GlideMode.LegatoOnly,
            GlideMilliseconds = 40.0,
            AnalogDriftAmount = 0.4,
            OutputGainDecibels = -4.0,
        },
        MonoPresetCategories.Bass);

    /// <summary>Bissiger Lead im MS-Charakter: Hochpass und Tiefpass mit Resonanz, kreischend bei hartem Anschlag.</summary>
    public static MonoSynthPreset MsScreamer { get; } = new(
        "mono.ms-screamer",
        new LocalizedName("MS Screamer", "MS-Kreischer"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 2.0, Level = 1.0 },
                new OscillatorSettings { Shape = 2.0, FineTuneCents = 7.0, Level = 0.7 },
                new OscillatorSettings { Level = 0.0 },
            ],
            FilterCharacter = FilterCharacter.Ms,
            FilterCutoffHz = 900.0,
            FilterResonance = 0.85,
            HighPassCutoffHz = 180.0,
            HighPassResonance = 0.4,
            FilterDrive = 3.0,
            MixerDrive = 0.4,
            FilterEnvelopeAmountOctaves = 2.0,
            FilterKeyTracking = 0.5,
            VelocityToFilterOctaves = 1.4,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 3.0, DecayMilliseconds = 450.0, SustainLevel = 0.35, ReleaseMilliseconds = 250.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 3.0, DecayMilliseconds = 400.0, SustainLevel = 0.9, ReleaseMilliseconds = 220.0 },
            GlideMode = GlideMode.Always,
            GlideMilliseconds = 50.0,
            AnalogDriftAmount = 0.45,
            OutputGainDecibels = -4.0,
        },
        MonoPresetCategories.Lead);

    /// <summary>Kurze Sequenzer-Figur im Curtis-Charakter: glatter, schneller Filterverlauf.</summary>
    public static MonoSynthPreset CurtisSequence { get; } = new(
        "mono.curtis-sequence",
        new LocalizedName("Curtis Sequence", "Curtis-Sequenz"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 2.0, Level = 1.0 },
                new OscillatorSettings { Shape = 3.0, PulseWidth = 0.35, OctaveOffset = -1, Level = 0.6 },
                new OscillatorSettings { Level = 0.0 },
            ],
            FilterCharacter = FilterCharacter.Curtis,
            FilterCutoffHz = 400.0,
            FilterResonance = 0.55,
            FilterDrive = 1.6,
            FilterEnvelopeAmountOctaves = 3.5,
            FilterKeyTracking = 0.5,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 0.5, DecayMilliseconds = 180.0, SustainLevel = 0.0, ReleaseMilliseconds = 120.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 0.8, DecayMilliseconds = 260.0, SustainLevel = 0.4, ReleaseMilliseconds = 90.0 },
            LegatoRetriggersEnvelopes = true,
            AnalogDriftAmount = 0.3,
            OutputGainDecibels = -3.0,
        },
        MonoPresetCategories.Sequence);

    /// <summary>Gezupfter Bandpass im Multimode-Charakter.</summary>
    public static MonoSynthPreset BandpassPluck { get; } = new(
        "mono.bandpass-pluck",
        new LocalizedName("Bandpass Pluck", "Bandpass-Pluck"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 2.0, Level = 1.0 },
                new OscillatorSettings { Shape = 3.0, SemitoneOffset = 12, Level = 0.5 },
                new OscillatorSettings { Level = 0.0 },
            ],
            FilterCharacter = FilterCharacter.Multimode,
            MultimodeMorph = 1.0,
            FilterCutoffHz = 700.0,
            FilterResonance = 0.6,
            FilterDrive = 1.5,
            FilterEnvelopeAmountOctaves = 2.5,
            FilterKeyTracking = 0.67,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 320.0, SustainLevel = 0.1, ReleaseMilliseconds = 250.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 800.0, SustainLevel = 0.0, ReleaseMilliseconds = 350.0 },
            LegatoRetriggersEnvelopes = true,
            AnalogDriftAmount = 0.35,
            OutputGainDecibels = -2.0,
        },
        MonoPresetCategories.Sequence);

    /// <summary>Breiter Stereo-Drone aus zwei Ladder-Filtern im Abstand von anderthalb Oktaven.</summary>
    public static MonoSynthPreset StereoDrone { get; } = new(
        "mono.stereo-drone",
        new LocalizedName("Stereo Drone", "Stereo-Drone"),
        () => new MonoSynthParameters
        {
            Oscillators =
            [
                new OscillatorSettings { Shape = 2.0, OctaveOffset = -1, Level = 1.0 },
                new OscillatorSettings { Shape = 2.0, OctaveOffset = -1, FineTuneCents = 7.0, Level = 0.9 },
                new OscillatorSettings { Shape = 1.0, OctaveOffset = -1, SemitoneOffset = 7, Level = 0.5 },
            ],
            NoiseLevel = 0.05,
            NoiseColor = NoiseColor.Pink,
            DualFilterMode = DualFilterMode.ParallelStereo,
            FilterSpacingOctaves = 1.5,
            FilterCutoffHz = 600.0,
            FilterResonance = 0.45,
            FilterDrive = 1.8,
            MixerDrive = 0.3,
            FilterEnvelopeAmountOctaves = 0.8,
            FilterKeyTracking = 0.33,
            FilterEnvelope = new EnvelopeSettings { AttackMilliseconds = 900.0, DecayMilliseconds = 2_500.0, SustainLevel = 0.5, ReleaseMilliseconds = 1_800.0 },
            AmplitudeEnvelope = new EnvelopeSettings { AttackMilliseconds = 400.0, DecayMilliseconds = 1_000.0, SustainLevel = 1.0, ReleaseMilliseconds = 1_500.0 },
            AnalogDriftAmount = 0.6,
            OutputGainDecibels = -4.0,
        },
        MonoPresetCategories.PadDrone);

    /// <summary>Alle Werks-Presets in Anzeigereihenfolge.</summary>
    // Erst beim ersten Zugriff gebaut: die Listen der weiteren Klänge stehen in einer anderen Teil-Datei, deren
    // statische Initialisierer in keiner festen Reihenfolge zu diesen laufen.
    public static IReadOnlyList<MonoSynthPreset> All => s_all ??=
        [WarmBass, FatBass, DrivenBass, AcidBass, SineSub, LadderBass, FeedbackGrowl, .. MoreBasses, ClassicLead, SyncLead, MsScreamer, .. MoreLeads,
         CurtisSequence, BandpassPluck, .. MoreSequences, StereoDrone, .. MorePadsAndDrones, .. PercussionPresets, .. EffectPresets, .. VocoderPresets];

    /// <summary>Sucht ein Preset über seinen Bezeichner.</summary>
    public static MonoSynthPreset? FindByIdentifier(string identifier)
        => All.FirstOrDefault(preset => preset.Identifier == identifier);
}
