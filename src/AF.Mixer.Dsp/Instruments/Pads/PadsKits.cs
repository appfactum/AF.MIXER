using AF.Mixer.Dsp.Instruments.Drums;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>
/// Werks-Kits von AF Pads. Bank A ist nach General MIDI belegt (Kick 36, Snare 38, Hi-Hats 42/44/46 in Choke-Gruppe 1
/// …), damit Pattern aus anderen Programmen und der Drum-Editor sofort passen.
/// </summary>
public static partial class PadsKits
{
    /// <summary>Bezeichner des Kits für neue Spuren.</summary>
    public const string DefaultIdentifier = "pads.analog-classic";

    private static readonly List<(InstrumentPreset<PadsParameters> Preset, string Category)> s_kits = [];

    static PadsKits()
    {
        Add("pads.analog-classic", "Analog Classic", "Analog klassisch", "Electro & Breaks", () => SynthKit(DrumCircuitStyle.ClassicAnalog, kickDecay: 1.0, kickTune: 0.0, hatTone: 0.4));
        Add("pads.analog-punch", "Analog Punch", "Analog druckvoll", "House", () => SynthKit(DrumCircuitStyle.Punchy, kickDecay: 1.0, kickTune: 0.0, hatTone: 0.5));
        Add("pads.analog-deep", "Analog Deep", "Analog tief", "Trap", () => SynthKit(DrumCircuitStyle.ClassicAnalog, kickDecay: 3.0, kickTune: -3.0, hatTone: 0.8));
        AddMore();
    }

    /// <summary>Alle Werks-Kits, nach Kategorie geordnet (Reihenfolge von <see cref="Categories"/>).</summary>
    public static IReadOnlyList<InstrumentPreset<PadsParameters>> All => [.. s_kits
        .OrderBy(kit => Categories.ToList().IndexOf(kit.Category) is var index and >= 0 ? index : int.MaxValue)
        .Select(kit => kit.Preset)];

    /// <summary>Kit für neue Spuren.</summary>
    public static InstrumentPreset<PadsParameters> Default => FindByIdentifier(DefaultIdentifier)!;

    /// <summary>Sucht ein Kit über seinen Bezeichner.</summary>
    public static InstrumentPreset<PadsParameters>? FindByIdentifier(string? identifier)
        => s_kits.FirstOrDefault(kit => kit.Preset.Identifier == identifier).Preset
            ?? (identifier is not null ? ExternalKit?.Invoke(identifier)?.Preset : null);

    /// <summary>Kategorie eines Kits (für das Klangmenü).</summary>
    public static string? CategoryOf(string identifier) => s_kits.FirstOrDefault(kit => kit.Preset.Identifier == identifier).Category
        ?? ExternalKit?.Invoke(identifier)?.Category;

    /// <summary>
    /// Kits außerhalb der Werks-Kits, etwa aus einer heruntergeladenen Bibliothek (die Engine meldet sie an): Kennung →
    /// Preset und Kategorie, null, wenn es keins ist.
    /// </summary>
    public static Func<string, (InstrumentPreset<PadsParameters> Preset, string Category)?>? ExternalKit { get; set; }

    /// <summary>Kurzname eines Pads nach General MIDI (für leere Pads und die Klaviatur).</summary>
    public static string GeneralMidiName(int noteNumber) => noteNumber switch
    {
        35 or 36 => "Kick",
        37 => "Rim",
        38 => "Snare",
        39 => "Clap",
        40 => "Snare 2",
        41 => "Tom L",
        42 => "HH C",
        43 => "Tom L2",
        44 => "HH P",
        45 => "Tom M",
        46 => "HH O",
        47 => "Tom M2",
        48 => "Tom H",
        49 => "Crash",
        50 => "Tom H2",
        51 => "Ride",
        52 => "China",
        53 => "Bell",
        54 => "Tamb",
        55 => "Splash",
        56 => "Cowbell",
        57 => "Crash 2",
        59 => "Ride 2",
        _ => string.Empty,
    };

    /// <summary>Synth-Ebene aus der Drum-Maschine.</summary>
    public static PadLayerSettings Synth(DrumSoundKind kind, DrumCircuitStyle style, double tune = 0.0, double decay = 1.0, double tone = 0.5, double levelDecibels = 0.0, double pan = 0.0, int velocityLow = 1, int velocityHigh = 127)
        => new()
        {
            Source = PadLayerSource.Synth,
            SynthKind = kind,
            SynthStyle = style,
            SynthTune = tune,
            SynthDecay = decay,
            SynthTone = tone,
            LevelDecibels = levelDecibels,
            Pan = pan,
            VelocityLow = velocityLow,
            VelocityHigh = velocityHigh,
        };

    private static void Add(string identifier, string english, string german, string category, Func<PadsParameters> create)
        => s_kits.Add((new InstrumentPreset<PadsParameters>(identifier, new LocalizedName(english, german), () =>
        {
            PadsParameters kit = create();
            kit.Name = english;
            kit.Category = category;
            return kit.Normalize();
        }), category));

    // Kit aus Synth-Klängen der Drum-Maschine; Pegel und Panorama wie die Kits der Drum-Maschine.
    private static PadsParameters SynthKit(DrumCircuitStyle style, double kickDecay, double kickTune, double hatTone)
    {
        PadsParameters kit = new() { OutputGainDecibels = 0.0 };
        void Pad(int note, double levelDecibels, double pan, params PadLayerSettings[] layers)
        {
            PadSettings pad = kit.Pads[note - PadsParameters.FirstNote];
            pad.Name = GeneralMidiName(note);
            pad.Layers = [.. layers];
            pad.LevelDecibels = levelDecibels;
            pad.Pan = pan;
        }

        Pad(36, 0.0, 0.0, Synth(DrumSoundKind.Kick, style, kickTune, kickDecay));
        Pad(37, -6.0, 0.1, Synth(DrumSoundKind.Rimshot, style));

        // Snare in zwei Ebenen: leise Schläge dunkler und kürzer.
        Pad(38, -2.5, 0.05,
            Synth(DrumSoundKind.Snare, style, tone: 0.42, decay: 0.85, levelDecibels: -2.0, velocityHigh: 84),
            Synth(DrumSoundKind.Snare, style, tone: 0.58, velocityLow: 85));
        Pad(39, -3.0, -0.05, Synth(DrumSoundKind.Clap, style));
        Pad(40, -3.0, 0.05, Synth(DrumSoundKind.Snare, style, tune: 2.0, tone: 0.7, decay: 0.8));
        Pad(41, 1.0, -0.35, Synth(DrumSoundKind.LowTom, style));
        Pad(42, -7.0, 0.25, Synth(DrumSoundKind.ClosedHiHat, style, tone: hatTone));
        Pad(43, 1.0, -0.25, Synth(DrumSoundKind.LowTom, style, tune: 2.0));
        Pad(44, -8.0, 0.25, Synth(DrumSoundKind.ClosedHiHat, style, tone: hatTone, decay: 0.6));
        Pad(45, 0.5, -0.1, Synth(DrumSoundKind.MidTom, style));
        Pad(46, -7.5, 0.25, Synth(DrumSoundKind.OpenHiHat, style, tone: hatTone));
        Pad(47, 0.5, 0.1, Synth(DrumSoundKind.MidTom, style, tune: 2.0));
        Pad(48, 0.0, 0.3, Synth(DrumSoundKind.HighTom, style));
        Pad(49, -8.0, -0.3, Synth(DrumSoundKind.Cymbal, style));
        Pad(50, 0.0, 0.4, Synth(DrumSoundKind.HighTom, style, tune: 2.0));
        Pad(51, -10.0, 0.3, Synth(DrumSoundKind.Cymbal, style, tune: 5.0, decay: 1.6, tone: 0.3));
        Pad(56, -12.0, -0.2, Synth(DrumSoundKind.Cowbell, style));

        // Bank B: Varianten zum Spielen (tiefe und kurze Kick, Rim-Snare-Ebene, breite Clap).
        Pad(52, -9.0, -0.2, Synth(DrumSoundKind.Cymbal, style, tune: -4.0, decay: 0.7, tone: 0.8));
        Pad(54, -9.0, 0.2, Synth(DrumSoundKind.ClosedHiHat, style, tune: 3.0, decay: 1.5, tone: 0.9));
        Pad(60, 0.0, 0.0, Synth(DrumSoundKind.Kick, style, kickTune - 5.0, kickDecay * 2.0));
        Pad(61, -1.0, 0.0, Synth(DrumSoundKind.Kick, style, kickTune + 3.0, kickDecay * 0.5));
        Pad(62, -3.0, 0.0, Synth(DrumSoundKind.Snare, style, tone: 0.6), Synth(DrumSoundKind.Rimshot, style, levelDecibels: -4.0));
        Pad(63, -3.0, 0.0, Synth(DrumSoundKind.Clap, style, tune: -2.0, pan: -0.4), Synth(DrumSoundKind.Clap, style, tune: 1.0, levelDecibels: -1.0, pan: 0.4));
        kit.Pads[62 - PadsParameters.FirstNote].Name = "Snare Rim";
        kit.Pads[62 - PadsParameters.FirstNote].LayerMode = PadLayerMode.All;
        kit.Pads[63 - PadsParameters.FirstNote].Name = "Clap Wide";
        kit.Pads[63 - PadsParameters.FirstNote].LayerMode = PadLayerMode.All;
        kit.Pads[60 - PadsParameters.FirstNote].Name = "Kick Deep";
        kit.Pads[61 - PadsParameters.FirstNote].Name = "Kick Short";

        // Hi-Hats würgen sich gegenseitig ab.
        foreach (int note in (int[])[42, 44, 46])
        {
            kit.Pads[note - PadsParameters.FirstNote].ChokeGroup = 1;
        }

        return kit;
    }

    // Weitere Kits (Werks-Inhalt, Etappe D6).
    static partial void AddMore();
}
