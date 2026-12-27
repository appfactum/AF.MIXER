using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Dsp.Effects;

/// <summary>Ein Effekt-Preset: Name und Parameterwerte (nicht genannte behalten ihren Standard).</summary>
/// <param name="Name">Name in beiden Sprachen.</param>
/// <param name="ParameterValues">Werte nach Parameter-Bezeichner.</param>
public sealed record EffectPreset(LocalizedName Name, IReadOnlyDictionary<string, double> ParameterValues);

/// <summary>Eine Effektart im Katalog.</summary>
/// <param name="Identifier">Kennung (z. B. „reverb“).</param>
/// <param name="Name">Name in beiden Sprachen.</param>
/// <param name="Description">Kurze Erklärung für Einsteiger.</param>
/// <param name="Create">Erzeugt einen neuen Effekt.</param>
/// <param name="Presets">Presets (das erste ist der Ausgangszustand).</param>
public sealed record EffectKindInfo(string Identifier, LocalizedName Name, LocalizedName Description, Func<AudioEffect> Create, IReadOnlyList<EffectPreset> Presets)
{
    /// <summary>Parameter ohne Erzeugen eines Effekts (Plugins: aus der Prüfung; sonst null = aus <see cref="Create"/>).</summary>
    public IReadOnlyList<EffectParameterInfo>? ParameterInfos { get; init; }

    /// <summary>Externer Effekt (Plugin): Hersteller und Format für die Anzeige.</summary>
    public string ExternalSource { get; init; } = string.Empty;

    /// <summary>Parameter (ohne einen Effekt zu erzeugen, wenn möglich).</summary>
    public IReadOnlyList<EffectParameterInfo> ResolveParameters() => ParameterInfos ?? Create().Parameters;
}

/// <summary>Alle Effekte mit Presets – für Menüs und zum Erzeugen aus Projektdateien.</summary>
public static class EffectCatalog
{
    /// <summary>Effekte in der Reihenfolge der Menüs.</summary>
    public static IReadOnlyList<EffectKindInfo> Kinds { get; } =
    [
        new(
            EqualizerEffect.Kind,
            new("EQ", "EQ"),
            new("Shape the tone: cut rumble, add warmth or presence.", "Klang formen: Rumpeln entfernen, Wärme oder Präsenz hinzufügen."),
            () => new EqualizerEffect(),
            [
                Preset("Neutral", "Neutral"),
                Preset("Clean low end", "Saubere Tiefen", ("lowCut", 90)),
                Preset("Vocal presence", "Stimmen-Präsenz", ("lowCut", 100), ("midFrequency", 3_000), ("midGain", 3), ("highGain", 2)),
                Preset("Warm", "Warm", ("lowGain", 3), ("highGain", -3)),
                Preset("Telephone", "Telefon", ("lowCut", 400), ("highCut", 3_200), ("midFrequency", 1_500), ("midGain", 6)),
            ]),
        new(
            CompressorEffect.Kind,
            new("Compressor", "Kompressor"),
            new("Evens out loud and quiet parts, adds punch.", "Gleicht laute und leise Stellen aus, gibt Druck."),
            () => new CompressorEffect(),
            [
                Preset("Gentle", "Sanft", ("threshold", -18), ("ratio", 2.5), ("attack", 20), ("release", 150), ("makeup", 3)),
                Preset("Punchy drums", "Druckvolle Drums", ("threshold", -20), ("ratio", 4), ("attack", 15), ("release", 80), ("makeup", 5)),
                Preset("Vocal leveler", "Gesang glätten", ("threshold", -24), ("ratio", 3), ("attack", 5), ("release", 120), ("makeup", 6)),
                Preset("Parallel squash", "Parallel-Kompression", ("threshold", -35), ("ratio", 10), ("attack", 1), ("release", 60), ("makeup", 12), ("mix", 40)),
            ]),
        new(
            GateEffect.Kind,
            new("Gate", "Gate"),
            new("Silences the gaps: removes hum, bleed and breaths between phrases.", "Macht Pausen still: entfernt Brummen, Übersprechen und Atmer zwischen Phrasen."),
            () => new GateEffect(),
            [
                Preset("Gentle cleanup", "Sanft aufräumen", ("threshold", -50), ("range", -20), ("release", 200)),
                Preset("Tight drums", "Knackige Drums", ("threshold", -30), ("range", -80), ("hold", 20), ("release", 60)),
                Preset("Vocal breaths", "Atmer im Gesang", ("threshold", -42), ("range", -15), ("hold", 80), ("release", 150)),
            ]),
        new(
            DeEsserEffect.Kind,
            new("De-esser", "De-Esser"),
            new("Tames sharp S and Sh sounds in vocals.", "Zähmt scharfe S- und Sch-Laute im Gesang."),
            () => new DeEsserEffect(),
            [
                Preset("Female vocal", "Frauenstimme", ("frequency", 7_000), ("threshold", -26), ("range", 8)),
                Preset("Male vocal", "Männerstimme", ("frequency", 5_000), ("threshold", -26), ("range", 8)),
                Preset("Strong", "Kräftig", ("frequency", 6_000), ("threshold", -34), ("range", 14)),
            ]),
        new(
            MultibandCompressorEffect.Kind,
            new("Multiband compressor", "Multiband-Kompressor"),
            new("Compresses lows, mids and highs separately – glue and control for the master.", "Komprimiert Tiefen, Mitten und Höhen getrennt – Zusammenhalt und Kontrolle für den Master."),
            () => new MultibandCompressorEffect(),
            [
                Preset("Master glue", "Master-Kleber", ("lowThreshold", -20), ("midThreshold", -18), ("highThreshold", -20), ("ratio", 2), ("attack", 20), ("release", 200)),
                Preset("Tight low end", "Straffer Bass", ("lowCrossover", 150), ("lowThreshold", -26), ("midThreshold", 0), ("highThreshold", 0), ("ratio", 4), ("attack", 10), ("release", 120)),
                Preset("Tame harsh highs", "Spitze Höhen zähmen", ("highCrossover", 4_000), ("lowThreshold", 0), ("midThreshold", 0), ("highThreshold", -28), ("ratio", 4), ("attack", 3), ("release", 80)),
            ]),
        new(
            ReverbEffect.Kind,
            new("Reverb", "Hall"),
            new("Places the sound in a room – from small booth to cathedral.", "Stellt den Klang in einen Raum – vom kleinen Studio bis zur Kathedrale."),
            () => new ReverbEffect(),
            [
                Preset("Room", "Raum", ("size", 35), ("decay", 0.9), ("damping", 55), ("preDelay", 8), ("mix", 20)),
                Preset("Hall", "Saal", ("size", 70), ("decay", 2.6), ("damping", 45), ("preDelay", 25), ("mix", 25)),
                Preset("Plate", "Plattenhall", ("size", 50), ("decay", 1.8), ("damping", 20), ("preDelay", 10), ("lowCut", 250), ("mix", 25)),
                Preset("Huge space", "Riesiger Raum", ("size", 100), ("decay", 9), ("damping", 35), ("preDelay", 60), ("mix", 35)),
            ]),
        new(
            ConvolutionReverbEffect.Kind,
            new("Convolution reverb", "Faltungshall"),
            new("Realistic spaces from impulse responses – room, hall, plate or chamber.", "Realistische Räume aus Impulsantworten – Zimmer, Saal, Platte oder Kammer."),
            () => new ConvolutionReverbEffect(),
            [
                Preset("Concert hall", "Konzertsaal", ("type", 1), ("decay", 2.4), ("damping", 45), ("preDelay", 25), ("mix", 22)),
                Preset("Small room", "Kleines Zimmer", ("type", 0), ("decay", 0.6), ("damping", 55), ("preDelay", 11), ("mix", 18)),
                Preset("Vocal plate", "Gesangsplatte", ("type", 2), ("decay", 1.6), ("damping", 25), ("preDelay", 30), ("mix", 20)),
                Preset("Echo chamber", "Hallkammer", ("type", 3), ("decay", 1.2), ("damping", 40), ("preDelay", 15), ("mix", 25)),
            ]),
        new(
            DelayEffect.Kind,
            new("Delay", "Echo"),
            new("Repeats the sound in time with the song.", "Wiederholt den Klang im Takt des Songs."),
            () => new DelayEffect(),
            [
                Preset("Dotted eighth", "Punktierte Achtel", ("sync", 6), ("feedback", 35), ("mix", 25)),
                Preset("Ping-pong eighth", "Ping-Pong Achtel", ("sync", 5), ("feedback", 45), ("pingPong", 1), ("mix", 30)),
                Preset("Slapback", "Slapback", ("sync", NoteDivisions.All.Count), ("time", 110), ("feedback", 10), ("highCut", 5_000), ("mix", 25)),
                Preset("Dub echo", "Dub-Echo", ("sync", 9), ("feedback", 70), ("lowCut", 400), ("highCut", 2_500), ("mix", 35)),
            ]),
        new(
            ChorusEffect.Kind,
            new("Chorus / Flanger", "Chorus / Flanger"),
            new("Makes sounds wider and livelier.", "Macht Klänge breiter und lebendiger."),
            () => new ChorusEffect(),
            [
                Preset("Classic chorus", "Klassischer Chorus", ("rate", 0.8), ("depth", 3), ("delay", 12), ("mix", 50)),
                Preset("Lush ensemble", "Üppiges Ensemble", ("rate", 0.35), ("depth", 6), ("delay", 18), ("mix", 60)),
                Preset("Jet flanger", "Düsen-Flanger", ("rate", 0.15), ("depth", 2.5), ("delay", 1.2), ("feedback", 70), ("mix", 50)),
            ]),
        new(
            PhaserEffect.Kind,
            new("Phaser", "Phaser"),
            new("Sweeping notches that swirl through the sound – classic on keys and guitars.", "Wandernde Kerben, die durch den Klang ziehen – klassisch bei Keys und Gitarren."),
            () => new PhaserEffect(),
            [
                Preset("Slow swirl", "Langsamer Wirbel", ("rate", 0.3), ("depth", 70), ("feedback", 40), ("mix", 50)),
                Preset("Fast vibe", "Schnelles Flirren", ("rate", 3), ("depth", 50), ("feedback", 20), ("mix", 50)),
                Preset("Jet", "Düsenjet", ("rate", 0.1), ("depth", 100), ("center", 1_500), ("feedback", 80), ("mix", 50)),
            ]),
        new(
            TremoloEffect.Kind,
            new("Tremolo / Auto-pan", "Tremolo / Auto-Pan"),
            new("Moves the volume in time – as a pulse, a chopper or a sound that wanders between left and right.", "Bewegt die Lautstärke im Takt – als Pulsieren, Zerhacker oder als Klang, der zwischen links und rechts wandert."),
            () => new TremoloEffect(),
            [
                Preset("Classic tremolo", "Klassisches Tremolo", ("sync", NoteDivisions.All.Count), ("rate", 5.5), ("depth", 55), ("shape", 0), ("smooth", 20), ("stereo", 0), ("type", 0)),
                Preset("Auto-pan 1/4", "Auto-Pan 1/4", ("sync", 8), ("depth", 100), ("shape", 0), ("smooth", 20), ("stereo", 100), ("type", 0)),
                Preset("Slow wander", "Langsames Wandern", ("sync", 11), ("depth", 70), ("shape", 1), ("smooth", 40), ("stereo", 100), ("type", 0)),
                Preset("Chopper 1/16", "Zerhacker 1/16", ("sync", 2), ("depth", 100), ("shape", 2), ("smooth", 12), ("stereo", 0), ("type", 0)),
                Preset("Trance gate 1/8", "Trance-Gate 1/8", ("sync", 5), ("depth", 100), ("shape", 3), ("smooth", 10), ("stereo", 0), ("type", 0)),
                Preset("Harmonic shimmer", "Harmonisches Schimmern", ("sync", NoteDivisions.All.Count), ("rate", 4), ("depth", 85), ("shape", 0), ("smooth", 20), ("stereo", 25), ("type", 1)),
            ]),
        new(
            SaturationEffect.Kind,
            new("Saturation", "Sättigung"),
            new("Warmth and grit – from subtle tape to hard distortion.", "Wärme und Biss – von dezentem Band bis harter Verzerrung."),
            () => new SaturationEffect(),
            [
                Preset("Warm tape", "Warmes Band", ("drive", 8), ("character", 0), ("tone", -2)),
                Preset("Tube crunch", "Röhren-Crunch", ("drive", 18), ("character", 1), ("output", -6)),
                Preset("Hard clip", "Harter Clip", ("drive", 24), ("character", 2), ("tone", -3), ("output", -9)),
            ]),
        new(
            OverdriveEffect.Kind,
            new("Overdrive", "Overdrive"),
            new("Soft overdrive with focused mids – the blues and rock classic. No drive: a clean booster.", "Weich übersteuert mit betonten Mitten – der Klassiker für Blues und Rock. Ohne Antrieb: sauberer Booster."),
            () => new OverdriveEffect(),
            [
                Preset("Classic mid drive", "Klassischer Mitten-Drive"),
                Preset("Clean boost", "Sauberer Booster", ("drive", 0), ("character", 2), ("level", 6)),
                Preset("Warm blues", "Warmer Blues", ("drive", 12), ("character", 0), ("tone", -2)),
                Preset("Crunchy rhythm", "Crunchiger Rhythmus", ("drive", 28), ("character", 2), ("tone", 2), ("level", -6)),
            ]),
        new(
            DistortionEffect.Kind,
            new("Distortion", "Distortion"),
            new("Hard distortion for rock and metal; the diodes decide how early and how rough it breaks up.", "Harte Verzerrung für Rock und Metal; die Dioden bestimmen, wie früh und wie rau es kippt."),
            () => new DistortionEffect(),
            [
                Preset("Rock", "Rock"),
                Preset("Tight metal", "Straffer Metal", ("gain", 44), ("diode", 0), ("lows", 30), ("tone", 2), ("level", -8)),
                Preset("Vintage germanium", "Vintage-Germanium", ("gain", 26), ("diode", 1), ("lows", 80), ("tone", -3)),
                Preset("LED crunch", "LED-Crunch", ("gain", 34), ("diode", 2), ("lows", 60), ("tone", 1)),
            ]),
        new(
            AmpEffect.Kind,
            new("Amp", "Verstärker"),
            new("Guitar or bass amp with cabinet and microphone – for playing straight into the interface.", "Gitarren- oder Bassverstärker mit Box und Mikrofon – zum Spielen direkt ins Interface."),
            () => new AmpEffect(),
            [
                Preset("British crunch", "Britischer Crunch"),
                Preset("Clean jazz", "Clean Jazz", ("model", 0), ("gain", 30), ("bass", 2), ("mid", -2), ("treble", -3), ("presence", 20), ("cabinet", 0), ("mic", 50), ("room", 25)),
                Preset("Lead solo", "Lead-Solo", ("model", 2), ("gain", 70), ("mid", 3), ("presence", 55), ("cabinet", 2), ("mic", 20)),
                Preset("High-gain rhythm", "High-Gain-Rhythmus", ("model", 2), ("gain", 85), ("bass", 3), ("mid", -4), ("treble", 2), ("cabinet", 2), ("mic", 35), ("master", -4)),
                Preset("Bass amp", "Bassverstärker", ("model", 3), ("gain", 40), ("bass", 4), ("treble", -2), ("cabinet", 2), ("mic", 60), ("room", 0)),
                Preset("Amp without cabinet", "Verstärker ohne Box", ("cabinet", 3), ("room", 0)),
            ]),
        new(
            VocoderEffect.Kind,
            new("Vocoder", "Vocoder"),
            new("Lets the sound of this track speak and sing: the voice comes from another track, the microphone or a recording.", "Lässt den Klang dieser Spur sprechen und singen: Die Stimme kommt von einer anderen Spur, vom Mikrofon oder aus einer Aufnahme."),
            () => new VocoderEffect(),
            [
                Preset("Clear voice", "Klare Stimme"),
                Preset("Vintage 12 bands", "Alte Schule, 12 Bänder", ("bands", 1), ("character", 1), ("clarity", 40), ("width", 0)),
                Preset("Giant", "Riese", ("formant", -7), ("clarity", 80), ("release", 40)),
                Preset("Small robot", "Kleiner Roboter", ("formant", 7), ("bands", 2), ("release", 12), ("unvoiced", 85)),
                Preset("Speaking drums", "Sprechende Drums", ("bands", 2), ("clarity", 100), ("release", 60), ("unvoiced", 30), ("mix", 80)),
                Preset("Soft choir", "Weicher Chor", ("character", 2), ("attack", 25), ("release", 250), ("width", 80), ("unvoiced", 30)),
                Preset("Upside down", "Kopfüber", ("mapping", 1), ("bands", 4), ("clarity", 90)),
            ]),
        new(
            WahEffect.Kind,
            new("Wah", "Wah"),
            new("Sweeping resonant filter – played by the pedal knob, by your picking or in time.", "Wanderndes Resonanzfilter – gespielt mit dem Pedal-Regler, vom Anschlag oder im Takt."),
            () => new WahEffect(),
            [
                Preset("Classic pedal", "Klassisches Pedal"),
                Preset("Auto-wah funk", "Auto-Wah Funk", ("mode", 1), ("pedal", 10), ("movement", 85), ("resonance", 70)),
                Preset("Wah in time 1/8", "Wah im Takt 1/8", ("mode", 2), ("pedal", 15), ("movement", 80), ("rate", 5)),
                Preset("Bass envelope", "Bass-Hüllkurve", ("mode", 1), ("range", 1), ("pedal", 5), ("movement", 75), ("resonance", 55)),
                Preset("Half-open pedal", "Halb offenes Pedal", ("pedal", 40), ("resonance", 75)),
            ]),
        new(
            FilterEffect.Kind,
            new("Filter", "Filter"),
            new("Resonant filter with tempo-synced wobble.", "Resonanzfilter mit Wobble im Takt."),
            () => new FilterEffect(),
            [
                Preset("Low-pass", "Tiefpass", ("type", 0), ("cutoff", 2_000), ("resonance", 25)),
                Preset("Wobble 1/8", "Wobble 1/8", ("type", 0), ("cutoff", 3_000), ("resonance", 60), ("lfoDepth", 70), ("lfoRate", 5)),
                Preset("High-pass build-up", "Hochpass-Aufbau", ("type", 1), ("cutoff", 400), ("resonance", 40)),
            ]),
        new(
            BuildUpEffect.Kind,
            new("Build-up", "Build-up"),
            new("One knob for transitions: rising high-pass, noise riser and echo wash. Automate it into the drop.", "Ein Regler für Übergänge: steigender Hochpass, Rauschen und Echo-Fahne. Bis zum Drop automatisieren."),
            () => new BuildUpEffect(),
            [
                Preset("Classic riser", "Klassischer Riser", ("filter", 1_500), ("resonance", 50), ("noise", 40), ("wash", 40)),
                Preset("Filter only", "Nur Filter", ("filter", 2_000), ("resonance", 60), ("noise", 0), ("wash", 0)),
                Preset("Big festival", "Großes Festival", ("filter", 3_000), ("resonance", 70), ("noise", 70), ("wash", 60)),
            ]),
        new(
            PumpEffect.Kind,
            new("Pump (Sidechain)", "Pump (Sidechain)"),
            new("Ducks the volume on every beat – the classic EDM pump.", "Senkt die Lautstärke auf jedem Schlag – das typische EDM-Pumpen."),
            () => new PumpEffect(),
            [
                Preset("Four-on-the-floor", "Vierviertel", ("rate", 8), ("depth", 80), ("release", 55)),
                Preset("Subtle breathing", "Dezentes Atmen", ("rate", 8), ("depth", 35), ("release", 70)),
                Preset("Eighth pulse", "Achtel-Puls", ("rate", 5), ("depth", 70), ("release", 45)),
            ]),
        new(
            LimiterEffect.Kind,
            new("Limiter", "Limiter"),
            new("Makes it loud and prevents clipping – best at the end of the master.", "Macht laut und verhindert Übersteuern – am besten am Ende des Masters."),
            () => new LimiterEffect(),
            [
                Preset("Safety", "Schutz", ("inputGain", 0), ("ceiling", -0.3)),
                Preset("Loud", "Laut", ("inputGain", 6), ("ceiling", -0.5), ("release", 60)),
            ]),
        new(
            TunerEffect.Kind,
            new("Tuner", "Stimmgerät"),
            new("Shows the pitch of a guitar, bass or voice – the sound passes unchanged.", "Zeigt die Tonhöhe von Gitarre, Bass oder Stimme – der Klang bleibt unverändert."),
            () => new TunerEffect(),
            [
                Preset("A = 440 Hz", "A = 440 Hz", ("reference", 440)),
                Preset("A = 442 Hz", "A = 442 Hz", ("reference", 442)),
                Preset("Silent tuning", "Lautlos stimmen", ("reference", 440), ("mute", 1)),
            ]),
    ];

    /// <summary>Löst Effektarten auf, die nicht im Katalog stehen („plugin:…“); von der Plugin-Anbindung gesetzt.</summary>
    public static Func<string, EffectKindInfo?>? ExternalKindResolver { get; set; }

    /// <summary>Sucht eine Effektart (auch Plugins).</summary>
    public static EffectKindInfo? Find(string kindIdentifier)
        => Kinds.FirstOrDefault(kindInfo => kindInfo.Identifier == kindIdentifier) ?? ExternalKindResolver?.Invoke(kindIdentifier);

    /// <summary>Erzeugt einen Effekt mit Werten (unbekannte Art: null).</summary>
    public static AudioEffect? Create(string kindIdentifier, IReadOnlyDictionary<string, double>? parameterValues)
    {
        AudioEffect? effect = Find(kindIdentifier)?.Create();
        if (effect is not null && parameterValues is not null)
        {
            foreach ((string parameterIdentifier, double value) in parameterValues)
            {
                effect.SetParameter(parameterIdentifier, value);
            }
        }

        return effect;
    }

    private static EffectPreset Preset(string englishName, string germanName, params (string Identifier, double Value)[] values)
        => new(new LocalizedName(englishName, germanName), values.ToDictionary(value => value.Identifier, value => value.Value));
}
