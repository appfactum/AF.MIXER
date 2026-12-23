using static AF.Mixer.Dsp.Instruments.Swarm.SwarmFlightWay;
using static AF.Mixer.Dsp.Instruments.Swarm.SwarmPresetCategories;
using static AF.Mixer.Dsp.Instruments.Swarm.SwarmSource;

namespace AF.Mixer.Dsp.Instruments.Swarm;

/// <summary>Kategorien der Werksklänge von AF Schwarm.</summary>
public static class SwarmPresetCategories
{
    /// <summary>Kino: große Ankünfte.</summary>
    public const string Cinematic = "AF Swarm · Cinematic";

    /// <summary>Flächen und weite Räume.</summary>
    public const string Pads = "AF Swarm · Pads & Atmosphere";

    /// <summary>Chor und Orchester.</summary>
    public const string Orchestra = "AF Swarm · Choir & Strings";

    /// <summary>Rhythmus im Takt.</summary>
    public const string Rhythm = "AF Swarm · Motion & Sequence";

    /// <summary>Melodien und Akkorde, die sofort ansprechen.</summary>
    public const string Melody = "AF Swarm · Lead & Keys";

    /// <summary>Spannung und Effekte.</summary>
    public const string Tense = "AF Swarm · Tension & FX";
}

/// <summary>Werksklänge von AF Schwarm; die ersten sechs sind die Welten des Entwurfs.</summary>
public static class SwarmPresets
{
    /// <summary>Standardklang neuer Spuren.</summary>
    public const string DefaultIdentifier = "swarm.sunrise";

    private static readonly Lazy<IReadOnlyList<(InstrumentPreset<SwarmParameters> Preset, string Category)>> s_all = new(createAll);

    /// <summary>Alle Werksklänge.</summary>
    public static IReadOnlyList<InstrumentPreset<SwarmParameters>> All { get; } = [.. s_all.Value.Select(entry => entry.Preset)];

    /// <summary>Standardklang.</summary>
    public static InstrumentPreset<SwarmParameters> Default => All[0];

    /// <summary>Sucht einen Werksklang.</summary>
    public static InstrumentPreset<SwarmParameters>? FindByIdentifier(string? identifier) => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Kategorie eines Werksklangs (leer, wenn unbekannt).</summary>
    public static string CategoryOf(string? identifier) => s_all.Value.FirstOrDefault(entry => entry.Preset.Identifier == identifier).Category ?? string.Empty;

    private static List<(InstrumentPreset<SwarmParameters> Preset, string Category)> createAll() =>
    [
        // ---- Kino ----
        create("sunrise", "Sunrise", "Aufgang", Cinematic, -8.3, [Synth, Synth, Strings], [80, 80, 60], [0, 85, 62, 0, 22], [0, 4, 8, 12], Glide, 2, sound => { sound.Impact = 1.0; sound.Air = 0.5; }),
        create("triumph", "Triumph", "Triumph", Cinematic, -8.2, [Brass, Brass, Choir], [85, 85, 80], [0, 100, 80, 0, 30], [0, 4, 6, 8, 12, 14], SwarmFlightWay.Wave, 1, sound => { sound.Impact = 1.0; sound.Reverb = 0.5; sound.AttackMilliseconds = 40; }),
        create("colossus", "Colossus", "Koloss", Cinematic, -8.4, [Synth, Brass, Synth], [100, 90, 55], [0, 90, 55, 0, 60], [0, 6, 8, 14], Glide, 1, sound => { sound.Impact = 1.0; sound.AttackMilliseconds = 30; }),
        create("event-horizon", "Event Horizon", "Ereignishorizont", Cinematic, -7.0, [SwarmSource.Organ, Synth, Choir], [100, 80, 70], [0, 100, 48, 0, 35], [0, 8], Scatter, 2, sound => { sound.Impact = 1.0; sound.Entry = SwarmEntry.Swarm; sound.ReverbSeconds = 6.5; sound.Reverb = 0.65; }),
        create("last-stand", "Last Stand", "Letztes Gefecht", Cinematic, -6.7, [Strings, Brass, Strings], [90, 85, 75], [0, 85, 70, 45, 40], [0, 3, 6, 8, 11, 14], Glide, 0.5, sound => { sound.Impact = 0.8; sound.AttackMilliseconds = 20; }),
        create("new-world", "New World", "Neue Welt", Cinematic, -7.4, [Strings, Strings, Glass], [85, 90, 70], [0, 100, 70, 0, 10], [0, 4, 8, 12], SwarmFlightWay.Wave, 2, sound => { sound.Impact = 0.6; sound.Entry = SwarmEntry.Swarm; sound.Reverb = 0.6; }),

        // ---- Flächen ----
        create("deep-sea", "Deep Sea", "Tiefsee", SwarmPresetCategories.Pads, -7.3, [SwarmSource.Organ, Strings, Glass], [100, 75, 40], [14, 80, 24, 0, 10], [0, 8], Glide, 2, sound => { sound.Impact = 0.7; sound.Air = 0.8; sound.Reverb = 0.75; sound.ReverbSeconds = 6.5; }),
        create("northern-lights", "Northern Lights", "Nordlicht", SwarmPresetCategories.Pads, -5.9, [Strings, Glass, Glass], [55, 70, 95], [8, 100, 72, 38, 0], [0, 3, 6, 10, 13], Scatter, 2, sound => { sound.Impact = 0.0; sound.Air = 0.7; sound.Reverb = 0.8; sound.Echo = 0.7; sound.ReverbSeconds = 6.5; }),
        create("warm-analog", "Warm Analog", "Warm und analog", SwarmPresetCategories.Pads, -5.3, [Pulse, Synth, Pulse], [75, 85, 45], [0, 70, 40, 0, 15], [0, 4, 8, 12], Glide, 1, sound => { sound.Impact = 0.0; sound.Air = 0.2; sound.AttackMilliseconds = 400; }),
        create("weightless", "Weightless", "Schwerelos", SwarmPresetCategories.Pads, -5.5, [SwarmSource.Organ, Glass, Strings], [60, 90, 60], [5, 100, 50, 0, 0], [0, 6, 12], SwarmFlightWay.Wave, 2, sound => { sound.Impact = 0.0; sound.AttackMilliseconds = 1_200; sound.ReleaseMilliseconds = 4_000; sound.Reverb = 0.85; sound.ReverbSeconds = 6.5; sound.Air = 0.6; }),
        create("golden-hour", "Golden Hour", "Goldene Stunde", SwarmPresetCategories.Pads, -6.5, [Synth, Strings, Pulse], [65, 90, 55], [0, 90, 55, 0, 12], [0, 4, 8, 12], SwarmFlightWay.Wave, 2, sound => { sound.Impact = 0.0; sound.AttackMilliseconds = 600; sound.Reverb = 0.55; }),
        create("frozen-lake", "Frozen Lake", "Gefrorener See", SwarmPresetCategories.Pads, -6.2, [Glass, Bells, Glass], [70, 60, 90], [4, 95, 78, 0, 0], [0, 5, 10], Scatter, 2, sound => { sound.Impact = 0.0; sound.AttackMilliseconds = 700; sound.Reverb = 0.8; sound.ReverbSeconds = 6.5; }),
        create("velvet", "Velvet", "Samt", SwarmPresetCategories.Pads, -0.9, [SwarmSource.Organ, Pulse, Strings], [70, 85, 40], [0, 65, 25, 0, 8], [0, 8], Glide, 1, sound => { sound.Impact = 0.0; sound.AttackMilliseconds = 350; sound.Air = 0.1; }),

        // ---- Chor und Streicher ----
        create("cathedral", "Cathedral", "Kathedrale", Orchestra, -6.2, [SwarmSource.Organ, Choir, Choir], [75, 95, 65], [0, 95, 55, 0, 0], [0, 6, 8, 14], SwarmFlightWay.Wave, 2, sound => { sound.Impact = 0.4; sound.Air = 0.15; sound.Reverb = 0.85; sound.ReverbSeconds = 6.5; sound.AttackMilliseconds = 250; }),
        create("angels", "Angels", "Engel", Orchestra, -4.9, [Choir, Choir, Choir], [55, 80, 95], [0, 100, 72, 0, 0], [0, 4, 8, 12], SwarmFlightWay.Wave, 2, sound => { sound.Impact = 0.0; sound.Reverb = 0.8; sound.ReverbSeconds = 7; sound.AttackMilliseconds = 500; }),
        create("requiem", "Requiem", "Requiem", Orchestra, -7.1, [Strings, Choir, Strings], [95, 90, 45], [0, 85, 38, 0, 12], [0, 8], Glide, 2, sound => { sound.Impact = 0.5; sound.Reverb = 0.7; sound.ReverbSeconds = 7; sound.AttackMilliseconds = 400; }),
        create("great-strings", "Great Strings", "Große Streicher", Orchestra, -7.4, [Strings, Strings, Strings], [85, 90, 75], [0, 85, 66, 0, 6], [0, 4, 8, 12], Glide, 0.5, sound => { sound.Impact = 0.0; sound.Air = 0.15; sound.AttackMilliseconds = 180; sound.ReverbSeconds = 3.5; }),
        create("spiccato", "Spiccato", "Spiccato", Orchestra, -8.3, [Strings, Strings, Strings], [85, 95, 60], [0, 75, 70, 95, 15], [0, 2, 4, 6, 8, 10, 12, 14], Glide, 0.25, sound => { sound.Impact = 0.0; sound.AttackMilliseconds = 10; sound.ReverbSeconds = 2.5; }),
        create("fanfare", "Fanfare", "Fanfare", Orchestra, -5.5, [Brass, Brass, Brass], [80, 95, 70], [0, 75, 72, 0, 18], [0, 6, 8, 12], Glide, 0.25, sound => { sound.Impact = 0.0; sound.AttackMilliseconds = 60; sound.ReleaseMilliseconds = 900; sound.ReverbSeconds = 3; }),

        // ---- Rhythmus ----
        create("engine-room", "Engine Room", "Maschinenraum", Rhythm, -6.9, [Synth, Brass, Synth], [100, 75, 45], [0, 60, 50, 100, 75], [0, 3, 6, 8, 11, 14], Glide, 0.5, sound => { sound.Impact = 0.8; sound.Air = 0.2; sound.Reverb = 0.15; sound.AttackMilliseconds = 10; sound.ReleaseMilliseconds = 500; }),
        create("night-train", "Night Train", "Nachtzug", Rhythm, -5.7, [Pulse, Synth, Glass], [95, 70, 75], [0, 80, 52, 90, 30], [0, 3, 8, 11], Glide, 1, sound => { sound.Impact = 0.0; sound.Echo = 0.7; sound.AttackMilliseconds = 10; sound.ReleaseMilliseconds = 1_200; }),
        create("crystal-arp", "Crystal Arpeggio", "Kristall-Arpeggio", Rhythm, -7.5, [SwarmSource.Organ, Glass, Bells], [70, 55, 100], [0, 100, 80, 85, 5], [0, 6, 12], SwarmFlightWay.Wave, 1, sound => { sound.Impact = 0.0; sound.Echo = 0.8; sound.Reverb = 0.6; sound.AttackMilliseconds = 15; }),
        create("trance-gate", "Trance Gate", "Trance-Gate", Rhythm, -8.4, [Synth, Synth, Synth], [80, 100, 70], [0, 95, 74, 95, 35], [0, 2, 3, 5, 6, 8, 10, 11, 13, 14], Glide, 0.25, sound => { sound.Impact = 0.0; sound.Echo = 0.5; sound.AttackMilliseconds = 10; sound.ReleaseMilliseconds = 800; }),
        create("steel-works", "Steel Works", "Stahlwerk", Rhythm, -8.4, [Metal, Metal, Bells], [95, 80, 60], [0, 75, 55, 100, 60], [0, 3, 4, 7, 10, 12, 15], Scatter, 0.5, sound => { sound.Impact = 0.9; sound.AttackMilliseconds = 5; sound.ReleaseMilliseconds = 600; sound.Reverb = 0.3; }),
        create("heartbeat", "Heartbeat", "Herzschlag", Rhythm, -7.1, [Synth, Choir, Strings], [100, 70, 45], [6, 85, 36, 60, 25], [0, 3, 8, 11], Glide, 2, sound => { sound.Impact = 0.5; sound.Reverb = 0.6; sound.AttackMilliseconds = 30; }),
        create("marching", "Marching", "Marschierend", Rhythm, -7.6, [Brass, Strings, Brass], [90, 95, 50], [0, 80, 60, 80, 45], [0, 2, 4, 8, 10, 12, 14, 15], Glide, 0.5, sound => { sound.Impact = 0.6; sound.AttackMilliseconds = 10; sound.ReleaseMilliseconds = 700; }),

        // ---- Melodie ----
        create("anthem-lead", "Anthem Lead", "Hymnen-Lead", Melody, -7.7, [Synth, Synth, Synth], [55, 100, 75], [0, 85, 78, 0, 35], [0, 4, 8, 12], Glide, SwarmParameters.MinimumFlightBeats, sound => { sound.Impact = 0.0; sound.Air = 0.1; sound.AttackMilliseconds = 5; sound.ReleaseMilliseconds = 500; sound.ReverbSeconds = 3; }),
        create("gliding-lead", "Gliding Lead", "Gleitendes Lead", Melody, -5.0, [Pulse, Sync, Synth], [55, 90, 60], [0, 75, 66, 0, 40], [0, 4, 8, 12], Glide, 0.25, sound => { sound.Impact = 0.0; sound.Air = 0.1; sound.AttackMilliseconds = 8; sound.ReleaseMilliseconds = 400; sound.ReverbSeconds = 2.5; }),
        create("glass-piano", "Glass Keys", "Glastasten", Melody, -7.6, [Glass, Bells, Glass], [70, 90, 80], [0, 85, 75, 0, 5], [0, 4, 8, 12], Glide, SwarmParameters.MinimumFlightBeats, sound => { sound.Impact = 0.0; sound.Air = 0.05; sound.AttackMilliseconds = 3; sound.ReleaseMilliseconds = 1_500; }),
        create("power-chords", "Power Chords", "Powerchords", Melody, -8.7, [Synth, Synth, Synth], [90, 100, 40], [0, 70, 55, 0, 100], [0, 4, 8, 12], Glide, SwarmParameters.MinimumFlightBeats, sound => { sound.Impact = 0.0; sound.Air = 0.0; sound.ChordHelper = SwarmChordHelper.Power; sound.AttackMilliseconds = 3; sound.ReleaseMilliseconds = 250; sound.Reverb = 0.2; sound.ReverbSeconds = 1.8; }),
        create("one-finger-major", "One Finger Major", "Ein Finger Dur", Melody, -7.1, [Synth, Strings, Choir], [75, 90, 60], [0, 90, 64, 0, 15], [0, 4, 8, 12], SwarmFlightWay.Wave, 0.5, sound => { sound.Impact = 0.0; sound.ChordHelper = SwarmChordHelper.Major; sound.AttackMilliseconds = 60; }),
        create("one-finger-minor", "One Finger Minor", "Ein Finger Moll", Melody, -6.6, [SwarmSource.Organ, Synth, Strings], [80, 85, 60], [0, 90, 52, 0, 20], [0, 4, 8, 12], Glide, 0.5, sound => { sound.Impact = 0.0; sound.ChordHelper = SwarmChordHelper.MinorSeventh; sound.AttackMilliseconds = 60; }),

        // ---- Spannung ----
        create("before-the-storm", "Before the Storm", "Vor dem Sturm", Tense, -6.5, [Strings, Strings, Strings], [80, 90, 80], [55, 90, 45, 0, 20], [0, 8], Glide, 2, sound => { sound.Impact = 0.3; sound.Air = 0.8; sound.AttackMilliseconds = 900; sound.Reverb = 0.6; }),
        create("swarm-of-bees", "Hornets", "Hornissen", Tense, -5.6, [Pulse, Sync, Synth], [40, 100, 90], [80, 100, 72, 0, 45], [0, 4, 8, 12], Scatter, 1, sound => { sound.Impact = 0.0; sound.Air = 0.3; sound.AttackMilliseconds = 300; }),
        create("possessed-choir", "Possessed Choir", "Besessener Chor", Tense, -6.2, [Choir, Choir, Choir], [90, 95, 80], [65, 95, 58, 0, 25], [0, 8], SwarmFlightWay.Wave, 2, sound => { sound.Impact = 0.6; sound.Reverb = 0.8; sound.ReverbSeconds = 6.5; sound.AttackMilliseconds = 700; }),
        create("chaos", "Total Chaos", "Totales Chaos", Tense, -8.8, [Metal, Sync, Metal], [90, 95, 85], [100, 100, 80, 0, 70], [0, 3, 7, 10], Scatter, 0.5, sound => { sound.Impact = 1.0; sound.Air = 1.0; sound.AttackMilliseconds = 20; }),
        create("out-of-nothing", "Out of Nothing", "Aus dem Nichts", Tense, -6.1, [Synth, Synth, Synth], [95, 100, 80], [0, 100, 70, 0, 30], [0, 4, 8, 12], SwarmFlightWay.Wave, 4, sound => { sound.Impact = 1.0; sound.Entry = SwarmEntry.Swarm; sound.AttackMilliseconds = 2_500; sound.Air = 0.6; }),
    ];

    // Kurzform: Quellen, Pegel und Hauptregler in Prozent, Muster als Schrittnummern.
    private static (InstrumentPreset<SwarmParameters> Preset, string Category) create(string identifier, string english, string german, string category, double trimDecibels,
        SwarmSource[] sources, int[] levels, int[] macros, int[] steps, SwarmFlightWay way, double flightBeats, Action<SwarmParameters> configure)
        => (new InstrumentPreset<SwarmParameters>("swarm." + identifier, new LocalizedName(english, german), () =>
        {
            SwarmParameters sound = new()
            {
                Layers = [.. sources.Zip(levels, (source, level) => new SwarmLayerSettings { Source = source, Level = level / 100.0 })],
                Tension = macros[0] / 100.0,
                Size = macros[1] / 100.0,
                Light = macros[2] / 100.0,
                Pulse = macros[3] / 100.0,
                Drive = macros[4] / 100.0,
                Pattern = steps.Aggregate(0, (pattern, step) => pattern | (1 << step)),
                Way = way,
                FlightBeats = flightBeats,
                OutputTrimDecibels = trimDecibels,
            };
            configure(sound);
            return sound.Normalize();
        }), category);
}
