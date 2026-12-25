namespace AF.Mixer.Model;

/// <summary>Art eines Werksmusters.</summary>
public enum RondoPresetKind
{
    /// <summary>Melodie und Arpeggio.</summary>
    Melody,

    /// <summary>Bass.</summary>
    Bass,

    /// <summary>Akkorde und Flächen.</summary>
    Chords,

    /// <summary>Schlagzeug.</summary>
    Drums,
}

/// <summary>Ein Werksmuster.</summary>
/// <param name="Identifier">Kennung; der Anzeigename steht in den Ressourcen („Rondo_Preset_…“).</param>
/// <param name="Kind">Art.</param>
/// <param name="Create">Erzeugt ein neues Muster.</param>
public sealed record RondoPreset(string Identifier, RondoPresetKind Kind, Func<RondoPattern> Create);

/// <summary>Werksmuster und passendes Startmuster je Instrument.</summary>
public static class RondoPresets
{
    /// <summary>Alle Werksmuster.</summary>
    public static IReadOnlyList<RondoPreset> All { get; } =
    [
        new("firefly", RondoPresetKind.Melody, () => melody("x..x..x..x.x..x.", "0 2 4 3 5 4 2 3 4 1", "95867", "3524349", range: 0.5)),
        new("eleven", RondoPresetKind.Melody, () => melody("x.x..x.x..x", "0 3 1 4 2 5 3", "9576", "43527", range: 0.5)),
        new("clockwork", RondoPresetKind.Melody, () => melody("xxxxxxxxxxxxxxxx", "0 1 2 3 4 3 2 1", "946", "2", range: 0.42, motion: "24689753")),
        new("rain", RondoPresetKind.Melody, () => melody("x..?.x..?x.?..x.", "5 3 4 1 2 0 6", "85746", "24336", range: 0.55, surprise: 0.3)),
        new("lantern", RondoPresetKind.Melody, () => melody("x...x..x....x...", "2 4 3 5 1", "768", "9797", range: 0.5, stepBeats: 0.5)),
        new("canon", RondoPresetKind.Melody, () => melody("x.x.x.x.x.x.", "0 2 4 6 5 3 1", "9665", "534", range: 0.55, toneSource: RondoToneSource.ScaleTones)),

        new("pulse", RondoPresetKind.Bass, () => bass("x.xxx.xxx.xxx.xx", "0 0 0 1 0 0 2", "9577", "3")),
        new("dub", RondoPresetKind.Bass, () => bass("x.....x...x.....", "0 0 2 0 1", "978", "7759")),
        new("offbeat", RondoPresetKind.Bass, () => bass("..x...x...x...x.", "0 0 0 1", "88", "5")),
        new("walker", RondoPresetKind.Bass, () => bass("x.x.x.x.", "0 1 2 1 2 3 1", "9687", "6")),
        new("acid", RondoPresetKind.Bass, () => bass("xx.xx.xxx.xx.xxx", "0 3 0 2 0 0 4 1 0", "95958", "2329", motion: "13579642")),

        new("swell", RondoPresetKind.Chords, () => chords("x.......x.......", "0 0 1", "76", "#", voices: 3)),
        new("stabs", RondoPresetKind.Chords, () => chords("x..x..x...x..x..", "0 0 1 0", "9687", "13", voices: 3)),
        new("strum", RondoPresetKind.Chords, () => chords("x.x.xx.x", "0 1 0", "9576", "354", voices: 3)),
        new("gate", RondoPresetKind.Chords, () => chords("x.xx.xx.x.xx.x.x", "0", "957", "2", voices: 4)),

        new("house", RondoPresetKind.Drums, () => drums((36, "9...9...9...9..."), (39, "....8.......8..."), (42, "4.5.4.5.4.5.4.5."), (46, "..7...7...7...7."))),
        new("boombap", RondoPresetKind.Drums, () => drums((36, "9......7..9....."), (38, "....9..3....9..2"), (42, "7.5.7.5.7.5.7.5."), (46, "..............5."))),
        new("breaks", RondoPresetKind.Drums, () => drums((36, "9.9.......99...."), (38, "....9..4.4..9..4"), (42, "7.6.7.6.7.6.7.6."), (37, "......5....."))),
        new("techno", RondoPresetKind.Drums, () => drums((36, "9...9...9...9..."), (42, "..8...8...8...8."), (37, "..5..5..5.."), (39, "............6..."))),
        new("polymeter", RondoPresetKind.Drums, () => drums((36, "9...9...9...9..."), (38, "....9.......9..."), (42, "7.45.6."), (37, "5..5."), (46, ".......6..."))),
        new("half", RondoPresetKind.Drums, () => drums((36, "9.....5...7....."), (38, "........9......."), (42, "64546454"), (46, "..............6."))),
    ];

    /// <summary>Werksmuster zu einer Kennung oder null.</summary>
    public static RondoPreset? Find(string identifier) => All.FirstOrDefault(preset => preset.Identifier == identifier);

    /// <summary>Passendes Startmuster für eine Spur: Schlagzeug, Bass, Fläche oder Melodie.</summary>
    public static RondoPattern CreateFor(TrackDefinition track)
    {
        ArgumentNullException.ThrowIfNull(track);
        return Find(IdentifierFor(track))!.Create();
    }

    /// <summary>Kennung des passenden Startmusters.</summary>
    public static string IdentifierFor(TrackDefinition track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.IsDrumTrack())
        {
            return "house";
        }

        // Name und Klang verraten, ob die Spur einen Bass spielt.
        if (track.PresetIdentifier.Contains("bass", StringComparison.OrdinalIgnoreCase) || track.Name.Contains("bass", StringComparison.OrdinalIgnoreCase)
            || track.GmProgram() is { Bank: 0, Program: >= 32 and <= 39 })
        {
            return "pulse";
        }

        bool isPad = track.PresetIdentifier.Contains("pad", StringComparison.OrdinalIgnoreCase) || track.PresetIdentifier.Contains("strings", StringComparison.OrdinalIgnoreCase);
        return track.InstrumentKind switch
        {
            InstrumentKind.Swarm or InstrumentKind.Organ => "swell",
            _ when isPad => "swell",
            _ => "firefly",
        };
    }

    private static RondoPattern melody(string rhythm, string tones, string strengths, string lengths, double range, double surprise = 0.0, double stepBeats = 0.25, string motion = "35896475", RondoToneSource toneSource = RondoToneSource.ChordTones)
        => pitched(rhythm, tones, strengths, lengths, motion, range, 60, 1, surprise, stepBeats, toneSource);

    private static RondoPattern bass(string rhythm, string tones, string strengths, string lengths, string motion = "4567")
        => pitched(rhythm, tones, strengths, lengths, motion, 0.42, 36, 1, 0.0, 0.25, RondoToneSource.ChordTones);

    private static RondoPattern chords(string rhythm, string tones, string strengths, string lengths, int voices)
        => pitched(rhythm, tones, strengths, lengths, "24687543", 0.42, 58, voices, 0.0, 0.25, RondoToneSource.ChordTones);

    private static RondoPattern pitched(string rhythm, string tones, string strengths, string lengths, string motion, double range, int centerNote, int voiceCount, double surprise, double stepBeats, RondoToneSource toneSource)
    {
        double toneSpan = range * (toneSource == RondoToneSource.ScaleTones ? 21.0 : 12.0);
        List<RondoStep> pitchSteps = [.. tones.Split(' ').Select(tone => new RondoStep(Math.Min(1.0, int.Parse(tone, CultureInfo.InvariantCulture) / toneSpan)))];
        return new RondoPattern
        {
            Seed = 7,
            Range = range,
            Surprise = surprise,
            CenterNote = centerNote,
            VoiceCount = voiceCount,
            ToneSource = toneSource,
            Rings =
            [
                ring(RondoRingKind.Rhythm, [.. rhythm.Select(rhythmStep)], stepBeats),
                ring(RondoRingKind.Pitch, pitchSteps, stepBeats),
                ring(RondoRingKind.Strength, [.. strengths.Select(valueStep)], stepBeats),
                ring(RondoRingKind.Length, [.. lengths.Select(valueStep)], stepBeats),
                ring(RondoRingKind.Motion, [.. motion.Select(valueStep)], stepBeats),
            ],
        };
    }

    private static RondoPattern drums(params (int NoteNumber, string Hits)[] lanes) => new()
    {
        Seed = 7,
        Rings = [.. lanes.Select(lane =>
        {
            RondoRing drumRing = ring(RondoRingKind.Drum, [.. lane.Hits.Select(valueStep)], 0.25);
            drumRing.NoteNumber = lane.NoteNumber;
            return drumRing;
        })],
    };

    private static RondoRing ring(RondoRingKind kind, List<RondoStep> steps, double stepBeats) => new() { Kind = kind, Steps = steps, StepCount = steps.Count, StepBeats = stepBeats };

    // „x“ Schlag, „?“ vielleicht, „2“ … „4“ Wirbel, alles andere Pause.
    private static RondoStep rhythmStep(char symbol) => symbol switch
    {
        'x' => new RondoStep(1.0),
        '?' => new RondoStep(1.0, 0.5),
        >= '2' and <= '4' => new RondoStep(1.0, 1.0, symbol - '0'),
        _ => new RondoStep(0.0),
    };

    // Ziffer 0 … 9 als Wert, „#“ = voll (gebunden), „.“ = Pause.
    private static RondoStep valueStep(char symbol) => symbol switch
    {
        '#' => new RondoStep(1.0),
        >= '0' and <= '9' => new RondoStep((symbol - '0') / 9.0 * 0.95),
        _ => new RondoStep(0.0),
    };
}
