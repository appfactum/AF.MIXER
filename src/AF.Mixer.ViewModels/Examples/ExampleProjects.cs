using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.ViewModels.Examples;

/// <summary>Die mitgelieferten Beispielprojekte.</summary>
public enum ExampleProjectKind
{
    /// <summary>Pop: „Morgenlicht“ (C-Dur, 104 BPM).</summary>
    Pop,

    /// <summary>Elektronisch: „Nachtfahrt“ (a-Moll, 124 BPM).</summary>
    Electronic,

    /// <summary>Lo-Fi Hip-Hop: „Regentag“ (d-Moll, 84 BPM).</summary>
    LoFi,

    /// <summary>Funk: „Groove-Küche“ (e-Moll, 108 BPM).</summary>
    Funk,

    /// <summary>Jazz: „Spätvorstellung“ (F-Dur, 132 BPM, Swing).</summary>
    Jazz,

    /// <summary>Synthpop der 80er: „Neonherz“ (d-Moll, 118 BPM).</summary>
    SynthPop,

    /// <summary>New Wave der 80er: „Kalte Fenster“ (e-Moll, 136 BPM, ein 2/4-Takt vor jedem Refrain).</summary>
    NewWave,

    /// <summary>Synth-Ballade der 80er: „Spiegelsaal“ (Es-Dur, 92 BPM, Rückung nach E-Dur, Ritardando).</summary>
    Ballad,

    /// <summary>TV-Thema der 80er: „Neonküste“ (f-Moll, 122 BPM, Sequenzbass, Gated Snare, Sync-Lead).</summary>
    TvTheme,

    /// <summary>Hi-NRG der 80er: „Drehmoment“ (h-Moll, 130 BPM, letzter Refrain einen Ganzton höher).</summary>
    HiNrg,

    /// <summary>Synth-Instrumental der 80er: „Glasfassade“ (c-Moll, 112 BPM, sparsam: Staccato-Lead, Marimba, Claps).</summary>
    SynthInstrumental,

    /// <summary>Nacht-Pop der 80er: „Sperrstunde“ (g-Moll, 106 BPM, Chor-Rufe im Refrain).</summary>
    NightPop,

    /// <summary>Industrial: „Maschinenhalle“ (cis-Moll, Shuffle, einstimmige Synth-Linien).</summary>
    Industrial,
}

/// <summary>Angaben zu einem Beispielprojekt für Menü und Ersteinrichtung.</summary>
/// <param name="Kind">Beispiel.</param>
/// <param name="TitleKey">Name (Textschlüssel).</param>
/// <param name="DescriptionKey">Was man darin entdecken kann (Textschlüssel).</param>
public sealed record ExampleProjectInfo(ExampleProjectKind Kind, string TitleKey, string DescriptionKey);

/// <summary>
/// Beispielprojekte in verschiedenen Stilen: fünf aus Etappe 9, drei im Stil der mittleren 80er aus Etappe 16
/// (siehe ExampleProjects.Songs80s.cs) ein TV-Thema der 80er (ExampleProjects.TvTheme.cs) Hi-NRG (ExampleProjects.HiNrg.cs) und ein schlankes Synth-Instrumental (ExampleProjects.SynthInstrumental.cs). Jedes zeigt andere Funktionen: Abschnitte, Begleitmusiker,
/// Sends, Automation, LFO auf Instrument-Reglern, Sidechain, Arpeggiator, Effektketten und Swing. Harmonie und Melodie
/// sind ausgeschrieben; Schlagzeug, Bass und Flächen spielt der Begleitmusiker zu den Akkorden.
/// </summary>
public static partial class ExampleProjects
{
    private static readonly int[] DropBars = [16, 32];
    private static readonly int[] BreakdownSections = [1, 3];

    /// <summary>Alle Beispiele in der Reihenfolge der Menüs.</summary>
    public static IReadOnlyList<ExampleProjectInfo> All { get; } =
    [
        new(ExampleProjectKind.Pop, "Example_Pop_Title", "Example_Pop_Description"),
        new(ExampleProjectKind.Electronic, "Example_Electronic_Title", "Example_Electronic_Description"),
        new(ExampleProjectKind.LoFi, "Example_LoFi_Title", "Example_LoFi_Description"),
        new(ExampleProjectKind.Funk, "Example_Funk_Title", "Example_Funk_Description"),
        new(ExampleProjectKind.Jazz, "Example_Jazz_Title", "Example_Jazz_Description"),
        new(ExampleProjectKind.SynthPop, "Example_SynthPop_Title", "Example_SynthPop_Description"),
        new(ExampleProjectKind.NewWave, "Example_NewWave_Title", "Example_NewWave_Description"),
        new(ExampleProjectKind.Ballad, "Example_Ballad_Title", "Example_Ballad_Description"),
        new(ExampleProjectKind.TvTheme, "Example_TvTheme_Title", "Example_TvTheme_Description"),
        new(ExampleProjectKind.HiNrg, "Example_HiNrg_Title", "Example_HiNrg_Description"),
        new(ExampleProjectKind.SynthInstrumental, "Example_SynthInstrumental_Title", "Example_SynthInstrumental_Description"),
        new(ExampleProjectKind.NightPop, "Example_NightPop_Title", "Example_NightPop_Description"),
        new(ExampleProjectKind.Industrial, "Example_Industrial_Title", "Example_Industrial_Description"),
    ];

    /// <summary>Erzeugt ein Beispielprojekt; <paramref name="text"/> übersetzt Textschlüssel (Projekt- und Spurnamen).</summary>
    public static ProjectDocument Create(ExampleProjectKind kind, Func<string, string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ProjectDocument project = kind switch
        {
            ExampleProjectKind.Electronic => CreateElectronic(text),
            ExampleProjectKind.LoFi => CreateLoFi(text),
            ExampleProjectKind.Funk => CreateFunk(text),
            ExampleProjectKind.Jazz => CreateJazz(text),
            ExampleProjectKind.SynthPop => CreateSynthPop(text),
            ExampleProjectKind.NewWave => CreateNewWave(text),
            ExampleProjectKind.Ballad => CreateBallad(text),
            ExampleProjectKind.TvTheme => CreateTvTheme(text),
            ExampleProjectKind.HiNrg => CreateHiNrg(text),
            ExampleProjectKind.SynthInstrumental => CreateSynthInstrumental(text),
            ExampleProjectKind.NightPop => CreateNightPop(text),
            ExampleProjectKind.Industrial => CreateIndustrial(text),
            _ => CreatePop(text),
        };
        project.Name = text(All.First(info => info.Kind == kind).TitleKey);
        project.MasterEffects.First(effect => effect.Kind == "limiter").Parameters["inputGain"] = MasterGainDecibels(kind);
        return project;
    }

    // ── Pop ───────────────────────────────────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreatePop(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 104, keyRoot: 0, isMinor: false);
        builder.Section("intro", "C G Am F");
        builder.Section("verse", "Am F C G Am F C G");
        builder.Section("chorus", "C G Am F C G Am F");
        builder.Section("bridge", "F G Em Am");
        builder.Section("chorus", "C G Am F C G Am F");
        builder.Section("outro", "F G C C");

        TrackDefinition piano = builder.ChordTrack("Example_Track_Piano", InstrumentKind.Keys, AfKeysPresets.BrightPop.Identifier, "track-blue", -6.0, 62, ChordPattern.PopPiano);
        piano.SendLevels = [0.25, 0.0];

        TrackDefinition melody = builder.Melody("Example_Track_Melody", InstrumentKind.MonoSynth, MonoSynthPresets.ClassicLead.Identifier, "track-green", -7.0);
        melody.Effects = [Effect("chorus", ("mix", 30))];
        melody.SendLevels = [0.3, 0.25];
        const string verse = "0:0.5:E4 0.5:0.5:G4 1:1:A4 2:0.5:G4 2.5:1.5:E4 4:0.5:F4 4.5:0.5:A4 5:1:C5 6:0.5:A4 6.5:1.5:F4 8:0.5:E4 8.5:0.5:G4 9:1:C5 10:0.5:D5 10.5:1.5:E5 12:1:D5 13:1:B4 14:2:G4";
        const string verseAnswer = "0:0.5:E4 0.5:0.5:G4 1:1:A4 2:0.5:G4 2.5:1.5:E4 4:0.5:F4 4.5:0.5:A4 5:1:C5 6:0.5:A4 6.5:1.5:F4 8:0.5:G4 8.5:0.5:C5 9:1:E5 10:0.5:D5 10.5:1.5:C5 12:1:B4 13:1:C5 14:2:D5";
        const string chorus = "0:1.5:G5 1.5:0.5:E5 2:1:E5 3:1:D5 4:1.5:D5 5.5:0.5:B4 6:1:B4 7:1:C5 8:1.5:C5 9.5:0.5:A4 10:1:A4 11:1:C5 12:1:A4 13:1:F4 14:2:C5";
        const string chorusEnd = "0:1.5:G5 1.5:0.5:E5 2:1:E5 3:1:D5 4:1.5:D5 5.5:0.5:B4 6:1:B4 7:1:C5 8:1.5:C5 9.5:0.5:A4 10:1:A4 11:1:E5 12:1:F5 13:1:E5 14:2:C5";
        const string bridge = "0:2:A4 2:2:C5 4:2:B4 6:2:D5 8:2:G4 10:2:B4 12:4:A4";
        builder.Play(melody, 4, verse);
        builder.Play(melody, 8, verseAnswer);
        builder.Play(melody, 12, chorus);
        builder.Play(melody, 16, chorusEnd);
        builder.Play(melody, 20, bridge);
        builder.Play(melody, 24, chorus);
        builder.Play(melody, 28, chorusEnd);
        builder.Play(melody, 32, "0:4:E5 4:4:D5 8:8:C5");

        builder.Accompany(AccompanimentStyle.Pop, [AccompanistPart.Drums, AccompanistPart.Bass, AccompanistPart.Pad], seed: 11);

        // Ausblenden im Schluss: Master-Automation.
        double outroStart = builder.SectionStart(5);
        builder.Project.MasterAutomation.Add(new AutomationLaneDefinition
        {
            TargetKey = RoutingKeys.Volume,
            Points =
            [
                new AutomationPoint { Beat = outroStart, Value = 0.0 },
                new AutomationPoint { Beat = outroStart + 16, Value = -24.0, Shape = AutomationCurveShape.Curve, Tension = 0.4 },
            ],
        });
        return builder.Finish();
    }

    // ── Elektronisch ──────────────────────────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateElectronic(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 124, keyRoot: 9, isMinor: true);
        builder.Section("intro", "Am F C G Am F C G");
        builder.Section("breakdown", "F G Am Am F G E E");
        builder.Section("drop", "Am F C G Am F C G");
        builder.Section("breakdown", "F G Am Am F G E E");
        builder.Section("drop", "Am F C G Am F C G");
        builder.Section("outro", "Am F C G");

        // Arpeggiator auf gehaltenen Akkorden.
        TrackDefinition arp = builder.ChordTrack("Example_Track_Arp", InstrumentKind.Supersaw, SawPresets.PluckIdentifier, "track-violet", -9.0, 64, ChordPattern.Sustain);
        arp.Arpeggiator = new ArpeggiatorDefinition { IsEnabled = true, Mode = 2, RateIndex = 2, Octaves = 2, Gate = 0.55 };
        arp.SendLevels = [0.2, 0.35];

        // Lead mit LFO auf dem Cutoff (Instrument-Regler) im Drop.
        TrackDefinition lead = builder.Melody("Example_Track_Lead", InstrumentKind.Supersaw, SawPresets.TranceLeadIdentifier, "track-orange", -9.0);
        lead.InstrumentMacros["cutoff"] = 4_000;
        ModulatorDefinition wobble = new() { Name = "LFO 1", Shape = ModulatorShape.Triangle, PeriodBeats = 2.0 };
        wobble.Targets.Add(new ModulatorTarget { TargetKey = RoutingKeys.InstrumentMacro("cutoff"), Depth = 0.35 });
        lead.Modulators.Add(wobble);
        lead.SendLevels = [0.25, 0.3];
        const string hook = "0:0.75:E5 0.75:0.75:C5 1.5:0.5:A4 2:1:E5 3:0.5:D5 3.5:0.5:C5 4:0.75:C5 4.75:0.75:A4 5.5:0.5:F4 6:2:A4 8:0.75:G5 8.75:0.75:E5 9.5:0.5:C5 10:1:G5 11:0.5:F5 11.5:0.5:E5 12:0.75:D5 12.75:0.75:B4 13.5:0.5:G4 14:2:B4";
        foreach (int dropBar in DropBars)
        {
            builder.Play(lead, dropBar, hook);
            builder.Play(lead, dropBar + 4, hook);
        }

        builder.Play(lead, 8, "0:4:C5 4:4:D5 8:8:E5 16:4:C5 20:4:D5 24:8:G#4");
        builder.Play(lead, 24, "0:4:C5 4:4:D5 8:8:E5 16:4:C5 20:4:D5 24:8:G#4");

        builder.Accompany(AccompanimentStyle.Edm, [AccompanistPart.Drums, AccompanistPart.Bass, AccompanistPart.Pad], seed: 7);
        TrackDefinition drums = builder.Generated(AccompanistPart.Drums);
        TrackDefinition pad = builder.Generated(AccompanistPart.Pad);
        builder.Generated(AccompanistPart.Bass).PresetIdentifier = MonoSynthPresets.AcidBass.Identifier;

        // Sidechain: die Bassdrum duckt die Fläche (klassischer Pump).
        pad.Effects =
        [
            new EffectDefinition
            {
                Kind = "compressor",
                SidechainSourceIdentifier = drums.Identifier,
                SidechainFilter = SidechainFilter.LowPass,
                Parameters = new() { ["threshold"] = -30, ["ratio"] = 8, ["attack"] = 2, ["release"] = 140, ["makeup"] = 2 },
            },
        ];
        pad.SendLevels = [0.35, 0.0];

        // Hochpass-Aufbau am Ende jedes Breakdowns (Automation eines Effektparameters).
        EffectDefinition buildFilter = Effect("filter", ("type", 1), ("cutoff", 20), ("resonance", 30));
        arp.Effects = [buildFilter];
        AutomationLaneDefinition sweep = new() { TargetKey = RoutingKeys.EffectParameter(buildFilter.Identifier, "cutoff") };
        foreach (int breakdownIndex in BreakdownSections)
        {
            double end = builder.SectionStart(breakdownIndex + 1);
            sweep.Points.Add(new AutomationPoint { Beat = end - 16, Value = 20 });
            sweep.Points.Add(new AutomationPoint { Beat = end - 0.01, Value = 2_500, Shape = AutomationCurveShape.Curve, Tension = 0.6 });
            sweep.Points.Add(new AutomationPoint { Beat = end, Value = 20 });
        }

        arp.AutomationLanes.Add(sweep);
        return builder.Finish();
    }

    // ── Lo-Fi ─────────────────────────────────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateLoFi(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 84, keyRoot: 2, isMinor: true);
        builder.Section("intro", "Dm7 Gm7 Cmaj7 Fmaj7");
        builder.Section("verse", "Dm7 Gm7 Cmaj7 Fmaj7 Bbmaj7 Gm7 A7 A7");
        builder.Section("chorus", "Gm7 A7 Dm7 Dm7 Gm7 A7 Dm7 Dm7");
        builder.Section("verse", "Dm7 Gm7 Cmaj7 Fmaj7 Bbmaj7 Gm7 A7 A7");
        builder.Section("outro", "Dm7 Gm7 Cmaj7 Fmaj7");

        // E-Piano durch Band-Sättigung, Tiefpass und Chorus: der warme, leicht verwaschene Klang.
        TrackDefinition keys = builder.ChordTrack("Example_Track_Keys", InstrumentKind.Keys, AfKeysPresets.MellowTine.Identifier, "track-teal", -5.0, 60, ChordPattern.LaidBack);
        keys.Effects = [Effect("saturation", ("drive", 8), ("character", 0), ("tone", -2)), Effect("filter", ("type", 0), ("cutoff", 3_200), ("resonance", 10)), Effect("chorus", ("rate", 0.35), ("depth", 6), ("mix", 40))];
        keys.SendLevels = [0.3, 0.0];

        TrackDefinition melody = builder.Melody("Example_Track_Melody", InstrumentKind.FmSynth, FmPresets.Marimba.Identifier, "track-amber", -9.0);
        melody.SendLevels = [0.35, 0.3];
        const string phrase = "0.5:0.5:A4 1:0.5:C5 1.5:1:D5 3:0.5:F5 3.5:0.5:E5 4.5:0.5:D5 5:1.5:C5 7:0.5:A4 8.5:0.5:G4 9:0.5:A4 9.5:1:C5 11:1:E5 12.5:0.5:D5 13:2:C5";
        const string answer = "0.5:0.5:D5 1:0.5:F5 1.5:1:A5 3:0.5:G5 3.5:0.5:F5 4.5:0.5:D5 5:1.5:Bb4 7:0.5:D5 8.5:0.5:E5 9:0.5:G5 9.5:1:E5 11:1:C#5 12.5:0.5:A4 13:2:E5";
        builder.Play(melody, 4, phrase);
        builder.Play(melody, 8, answer);
        builder.Play(melody, 12, "0:2:D5 2:2:A4 4:2:C#5 6:2:E5 8:4:F5 12:4:D5 16:2:D5 18:2:A4 20:2:E5 22:2:G5 24:8:F5");
        builder.Play(melody, 20, phrase);
        builder.Play(melody, 24, answer);

        builder.Accompany(AccompanimentStyle.HipHop, [AccompanistPart.Drums, AccompanistPart.Bass, AccompanistPart.Pad], seed: 5);
        builder.Generated(AccompanistPart.Pad).VolumeDecibels = -16.0;
        TrackDefinition drums = builder.Generated(AccompanistPart.Drums);
        drums.PresetIdentifier = DrumKitPresets.ClassicAnalog.Identifier;
        drums.Effects = [Effect("filter", ("type", 0), ("cutoff", 6_500), ("resonance", 0)), Effect("saturation", ("drive", 6), ("character", 0))];
        return builder.Finish();
    }

    // ── Funk ──────────────────────────────────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateFunk(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 108, keyRoot: 4, isMinor: true);
        builder.Section("intro", "Em7 Em7 A7 A7");
        builder.Section("verse", "Em7 Em7 A7 A7 Em7 Em7 A7 A7");
        builder.Section("chorus", "Cmaj7 D7 Em7 Em7 Cmaj7 D7 B7 B7");
        builder.Section("verse", "Em7 Em7 A7 A7 Em7 Em7 A7 A7");
        builder.Section("chorus", "Cmaj7 D7 Em7 Em7 Cmaj7 D7 B7 B7");
        builder.Section("outro", "Em7 Em7 Em7 Em7");

        // Orgel-Stabs auf der Zählzeit „und“, mit Leslie.
        TrackDefinition organ = builder.ChordTrack("Example_Track_Organ", InstrumentKind.Organ, OrganPresets.JazzPercussion.Identifier, "track-amber", -9.0, 64, ChordPattern.FunkStabs);
        organ.Pan = -0.25;
        organ.SendLevels = [0.15, 0.0];

        // Bläser-Riffs (FM) im Refrain.
        TrackDefinition brass = builder.Melody("Example_Track_Brass", InstrumentKind.FmSynth, FmPresets.BrassSection.Identifier, "track-orange", -8.0);
        brass.Pan = 0.2;
        brass.SendLevels = [0.25, 0.15];
        // Erste Hälfte des Refrains über Cmaj7 D7 Em7 Em7, zweite über Cmaj7 D7 B7 B7.
        const string riffHome = "0:0.25:G5 0.5:0.25:G5 0.75:0.5:E5 1.5:0.5:G5 2.5:0.25:A5 2.75:0.75:B5 4:0.25:A5 4.5:0.25:A5 4.75:0.5:F#5 5.5:0.5:A5 6.5:1.5:E5 8:0.25:G5 8.5:0.25:G5 8.75:0.5:E5 9.5:0.5:G5 10.5:0.25:A5 10.75:0.75:B5 12:0.5:E5 12.5:0.5:G5 13:1:B5 14:1:A5 15:1:G5";
        const string riffTurn = "0:0.25:G5 0.5:0.25:G5 0.75:0.5:E5 1.5:0.5:G5 2.5:0.25:A5 2.75:0.75:B5 4:0.25:A5 4.5:0.25:A5 4.75:0.5:F#5 5.5:0.5:A5 6.5:1.5:E5 8:0.25:F#5 8.5:0.25:F#5 8.75:0.5:D#5 9.5:0.5:F#5 10.5:0.25:A5 10.75:0.75:B5 12:0.5:D#5 12.5:0.5:F#5 13:1:B5 14:1:A5 15:1:F#5";
        builder.Play(brass, 12, riffHome);
        builder.Play(brass, 16, riffTurn);
        builder.Play(brass, 28, riffHome);
        builder.Play(brass, 32, riffTurn);
        builder.Play(brass, 36, "0:0.25:E5 0.5:0.25:E5 0.75:0.5:G5 1.5:0.5:B5 2.5:5.5:E6");

        builder.Accompany(AccompanimentStyle.Funk, [AccompanistPart.Drums, AccompanistPart.Bass, AccompanistPart.Keys], seed: 3);
        TrackDefinition drums = builder.Generated(AccompanistPart.Drums);
        drums.Effects = [Effect("compressor", ("threshold", -20), ("ratio", 4), ("attack", 15), ("release", 80), ("makeup", 3))];
        builder.Generated(AccompanistPart.Bass).PresetIdentifier = MonoSynthPresets.WarmBass.Identifier;
        TrackDefinition keys = builder.Generated(AccompanistPart.Keys);
        keys.Pan = 0.3;
        keys.Effects = [Effect("delay", ("sync", 5), ("feedback", 20), ("mix", 15))];
        return builder.Finish();
    }

    // ── Jazz ──────────────────────────────────────────────────────────────────────────────────────────────────────
    private static ProjectDocument CreateJazz(Func<string, string> text)
    {
        ExampleBuilder builder = new(text, tempo: 132, keyRoot: 5, isMinor: false);
        builder.Section("intro", "Gm7 C7 Fmaj7 Fmaj7");
        builder.Section("verse", "Gm7 C7 Fmaj7 Dm7 Gm7 C7 Am7 D7");
        builder.Section("verse", "Gm7 C7 Fmaj7 Dm7 Bbmaj7 C7 Fmaj7 Fmaj7");
        builder.Section("chorus", "Am7 D7 Gm7 C7 Am7 D7 Gm7 C7");
        builder.Section("verse", "Gm7 C7 Fmaj7 Dm7 Bbmaj7 C7 Fmaj7 Fmaj7");
        builder.Section("outro", "Gm7 C7 Fmaj7 Fmaj7");

        // Orgel-Trio: Melodie auf der Tonrad-Orgel, Klavier begleitet, Bass und Schlagzeug swingen.
        TrackDefinition organ = builder.Melody("Example_Track_Organ", InstrumentKind.Organ, OrganPresets.JazzPercussion.Identifier, "track-amber", -6.0);
        organ.SendLevels = [0.2, 0.0];

        // Swing-Achtel: die zweite Achtel jeder Zählzeit liegt auf der dritten Triole (0,67).
        const string head = "0:0.67:D5 0.67:0.33:F5 1:1:A5 2:0.67:G5 2.67:1.33:F5 4:0.67:E5 4.67:0.33:G5 5:1:Bb5 6:0.67:A5 6.67:1.33:G5 8:3:A5 11:0.67:C5 11.67:0.33:D5 12:0.67:F5 12.67:0.33:E5 13:1:D5 14:2:A4";
        const string headEnd = "0:0.67:D5 0.67:0.33:F5 1:1:A5 2:0.67:G5 2.67:1.33:F5 4:0.67:E5 4.67:0.33:G5 5:1:Bb5 6:0.67:A5 6.67:1.33:G5 8:1:A5 9:1:F5 10:0.67:E5 10.67:0.33:D5 11:1:C5 12:4:F5";
        const string bridge = "0:0.67:E5 0.67:0.33:G5 1:1:C6 2:1:B5 3:1:A5 4:0.67:F#5 4.67:0.33:A5 5:1:C6 6:2:A5 8:0.67:D5 8.67:0.33:F5 9:1:Bb5 10:1:A5 11:1:G5 12:0.67:E5 12.67:0.33:G5 13:1:Bb5 14:2:G5";
        builder.Play(organ, 4, head);
        builder.Play(organ, 8, "0:0.67:D5 0.67:0.33:F5 1:1:A5 2:0.67:G5 2.67:1.33:F5 4:0.67:E5 4.67:0.33:G5 5:1:Bb5 6:0.67:A5 6.67:1.33:G5 8:1:E5 9:1:G5 10:2:C5 12:0.67:F#5 12.67:0.33:A5 13:1:C6 14:2:A5");
        builder.Play(organ, 12, head);
        builder.Play(organ, 16, headEnd);
        builder.Play(organ, 20, bridge);
        builder.Play(organ, 24, bridge);
        builder.Play(organ, 28, head);
        builder.Play(organ, 32, headEnd);
        builder.Play(organ, 36, "0:2:Bb5 2:2:A5 4:2:G5 6:2:E5 8:8:F5");

        // Vibraphon (FM-Marimba) legt im Mittelteil gebrochene Akkorde unter die Orgel.
        TrackDefinition vibes = builder.Melody("Example_Track_Vibes", InstrumentKind.FmSynth, FmPresets.Marimba.Identifier, "track-teal", -10.0);
        vibes.Pan = -0.3;
        vibes.SendLevels = [0.35, 0.0];
        const string broken = "0:1:C4 1:1:E4 2:2:G4 4:1:C4 5:1:F#4 6:2:A4 8:1:Bb3 9:1:D4 10:2:F4 12:1:Bb3 13:1:E4 14:2:G4";
        builder.Play(vibes, 20, broken);
        builder.Play(vibes, 24, broken);
        builder.Play(vibes, 36, "0:1:Bb3 1:1:D4 2:2:F4 4:1:Bb3 5:1:E4 6:2:G4 8:8:A4");

        builder.Accompany(AccompanimentStyle.Jazz, [AccompanistPart.Drums, AccompanistPart.Bass, AccompanistPart.Keys], seed: 9);
        TrackDefinition piano = builder.Generated(AccompanistPart.Keys);
        piano.PresetIdentifier = AfKeysPresets.ConcertGrand.Identifier;
        piano.Pan = 0.25;
        piano.SendLevels = [0.3, 0.0];
        builder.Generated(AccompanistPart.Drums).SendLevels = [0.15, 0.0];
        builder.Project.ReturnBuses[0].Effects = [Effect("reverb", ("size", 50), ("decay", 1.8), ("damping", 20), ("preDelay", 10), ("lowCut", 250), ("mix", 100))];
        return builder.Finish();
    }

    // Mastering: Eingangspegel des Limiters, gemessen auf etwa −14 LUFS (Lo-Fi und Jazz bewusst leiser, mehr Dynamik).
    private static double MasterGainDecibels(ExampleProjectKind kind) => kind switch
    {
        ExampleProjectKind.Pop => 9.0,
        ExampleProjectKind.Electronic => 10.0,
        ExampleProjectKind.LoFi => 10.0,
        ExampleProjectKind.Funk => 10.0,
        ExampleProjectKind.SynthPop => 9.0,
        ExampleProjectKind.NewWave => 10.0,
        ExampleProjectKind.Ballad => 9.0,
        ExampleProjectKind.TvTheme => 9.0,
        ExampleProjectKind.HiNrg => 9.0,
        ExampleProjectKind.SynthInstrumental => 12.5,
        ExampleProjectKind.NightPop => 11.5,
        ExampleProjectKind.Industrial => 12.5,
        _ => 10.0,
    };

    private static EffectDefinition Effect(string kind, params (string Name, double Value)[] parameters)
    {
        EffectDefinition effect = new() { Kind = kind };
        foreach ((string name, double value) in parameters)
        {
            effect.Parameters[name] = value;
        }

        return effect;
    }
}

/// <summary>Begleitmuster einer Akkordspur.</summary>
internal enum ChordPattern
{
    /// <summary>Ganze Noten.</summary>
    Sustain,

    /// <summary>Pop-Klavier: Grundton unten, Akkord auf 1, „und“ von 2, 3 und „und“ von 4.</summary>
    PopPiano,

    /// <summary>Lo-Fi: Akkord auf 1 und „und“ von 3, leicht verschleppt.</summary>
    LaidBack,

    /// <summary>Funk: kurze Stabs auf den Offbeats.</summary>
    FunkStabs,

    /// <summary>New Wave: Akkord in Achteln, betont auf den Zählzeiten.</summary>
    Pulse8,

    /// <summary>Synthpop: Stabs im 3-3-2-Rhythmus (1, „und“ von 2, 4).</summary>
    Stabs332,

    /// <summary>Ballade: Akkord auf 1 und 3, lang ausklingend.</summary>
    Ballad,
}

/// <summary>Baut ein Beispielprojekt: Abschnitte mit Akkorden je Takt, Akkord- und Melodiespuren, Begleitmusiker.</summary>
internal sealed class ExampleBuilder
{
    private const int BeatsPerBar = 4;

    private static readonly Dictionary<string, string> SectionColors = new(StringComparer.Ordinal)
    {
        ["intro"] = "track-grey",
        ["verse"] = "track-blue",
        ["prechorus"] = "track-teal",
        ["chorus"] = "track-orange",
        ["bridge"] = "track-violet",
        ["breakdown"] = "track-teal",
        ["drop"] = "track-red",
        ["outro"] = "track-grey",
    };

    private readonly Func<string, string> _text;
    private readonly List<(double Start, double Beats, Chord Chord)> _bars = [];
    private readonly Dictionary<AccompanistPart, TrackDefinition> _generated = [];

    public ExampleBuilder(Func<string, string> text, double tempo, int keyRoot, bool isMinor)
    {
        _text = text;
        Project = new ProjectDocument { TempoBeatsPerMinute = tempo, KeyRootPitchClass = keyRoot, KeyIsMinor = isMinor };
        Project.EnsureDefaultMixerSetup();
    }

    public ProjectDocument Project { get; }

    /// <summary>
    /// Hängt einen Abschnitt an; <paramref name="chords"/> nennt einen Akkord je Takt („Am F C G“). Ein Takt mit anderer
    /// Länge trägt sie hinter einem Doppelpunkt („D:2“ = 2/4-Takt); die Taktart wechselt dort und danach wieder zurück.
    /// </summary>
    public void Section(string kindKey, string chords)
    {
        string[] names = chords.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        double start = SongLengthBeats;
        foreach (string name in names)
        {
            string[] parts = name.Split(':');
            int beats = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : BeatsPerBar;
            int previousBeats = _bars.Count == 0 ? BeatsPerBar : (int)_bars[^1].Beats;
            if (beats != previousBeats)
            {
                Project.TimeSignatureChanges.Add(new TimeSignatureChangeDefinition { Bar = _bars.Count, Numerator = beats, Denominator = 4 });
            }

            _bars.Add((SongLengthBeats, beats, ParseChord(parts[0])));
        }

        Project.Sections.Add(new SongSection
        {
            KindKey = kindKey,
            StartBeat = start,
            LengthBeats = SongLengthBeats - start,
            ColorToken = SectionColors.GetValueOrDefault(kindKey, "track-grey"),
        });
    }

    /// <summary>Länge aller Takte in Schlägen.</summary>
    public double SongLengthBeats => _bars.Count == 0 ? 0.0 : _bars[^1].Start + _bars[^1].Beats;

    /// <summary>Erster Takt eines Abschnitts.</summary>
    public int SectionBar(int sectionIndex) => _bars.FindIndex(bar => Math.Abs(bar.Start - Project.Sections[sectionIndex].StartBeat) < 1e-6);

    /// <summary>Schlag, an dem ein Takt beginnt.</summary>
    public double BarStart(int bar) => bar < _bars.Count ? _bars[bar].Start : SongLengthBeats;

    public double SectionStart(int sectionIndex) => Project.Sections[sectionIndex].StartBeat;

    /// <summary>Spur, die die Akkorde in einem Muster spielt (ein Clip je Abschnitt).</summary>
    public TrackDefinition ChordTrack(string nameKey, InstrumentKind kind, string preset, string color, double volume, int center, ChordPattern pattern)
    {
        TrackDefinition track = AddTrack(nameKey, kind, preset, color, volume);
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        for (int bar = 0; bar < _bars.Count; bar++)
        {
            IReadOnlyList<int> voicing = _bars[bar].Chord.Voicing(center);
            int bass = voicing.Min() - 12;
            double barStart = _bars[bar].Start;
            double barBeats = _bars[bar].Beats;
            string kindKey = SectionAt(barStart).KindKey;
            double velocityScale = kindKey is "chorus" or "drop" ? 1.0 : kindKey is "intro" or "outro" or "breakdown" ? 0.75 : kindKey == "prechorus" ? 0.94 : 0.88;
            foreach ((double offset, double fullLength, double velocity, bool withBass) in Hits(pattern, kindKey))
            {
                if (offset >= barBeats - 1e-6)
                {
                    continue;
                }

                double length = Math.Min(fullLength, barBeats - offset - 0.05);
                if (withBass)
                {
                    notes.Add((barStart + offset, length, bass, velocity * velocityScale));
                }

                foreach (int note in voicing)
                {
                    notes.Add((barStart + offset, length, note, velocity * velocityScale * 0.9));
                }
            }
        }

        AddNotes(track, notes);
        return track;
    }

    /// <summary>Leere Melodiespur (Noten mit <see cref="Play"/>).</summary>
    public TrackDefinition Melody(string nameKey, InstrumentKind kind, string preset, string color, double volume)
        => AddTrack(nameKey, kind, preset, color, volume);

    /// <summary>
    /// Spielt eine Phrase („Schlag:Länge:Note …“, Schläge ab dem Takt <paramref name="bar"/>), auf Wunsch um
    /// <paramref name="transpose"/> Halbtöne versetzt.
    /// </summary>
    public void Play(TrackDefinition track, int bar, string phrase, int transpose = 0)
    {
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        int index = 0;
        foreach (string token in phrase.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = token.Split(':');
            double start = double.Parse(parts[0], CultureInfo.InvariantCulture);
            double length = double.Parse(parts[1], CultureInfo.InvariantCulture);

            // Betonung: Zählzeit 1 und 3 etwas kräftiger, Offbeats etwas leiser – klingt gespielt statt getippt.
            double beatInBar = start % BeatsPerBar;
            double velocity = beatInBar % 2 == 0 ? 0.86 : Math.Abs(beatInBar - Math.Round(beatInBar)) > 0.01 ? 0.72 : 0.78;
            velocity += ((index++ * 37) % 7 - 3) * 0.01;
            notes.Add((BarStart(bar) + start, length * 0.96, ParseNote(parts[2]) + transpose, velocity));
        }

        AddNotes(track, notes);
    }

    /// <summary>
    /// Spielt die Grundtöne der Akkorde in einem Rhythmus (ein Zeichen je Sechzehntel, 16 je Takt, wiederholt):
    /// R Grundton, O Oktave darüber, F Quinte, T Terz, S kleine Septime, . Pause, - verlängert die vorige Note. Der Grundton
    /// liegt zwischen <paramref name="lowestRoot"/> und einer großen Septime darüber. Takte von <paramref name="fromBar"/>
    /// bis vor <paramref name="toBar"/>.
    /// </summary>
    public void Riff(TrackDefinition track, int fromBar, int toBar, string pattern, int lowestRoot, double velocity = 0.82)
    {
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        for (int bar = fromBar; bar < Math.Min(toBar, _bars.Count); bar++)
        {
            (double start, double beats, Chord chord) = _bars[bar];
            int root = lowestRoot + (((chord.RootPitchClass - lowestRoot) % 12) + 12) % 12;
            int third = chord.Quality is ChordQuality.Minor or ChordQuality.Minor7 or ChordQuality.HalfDiminished7 or ChordQuality.Diminished ? 3 : 4;
            int steps = (int)Math.Round(beats * 4.0);
            for (int step = 0; step < steps; step++)
            {
                char symbol = pattern[((bar - fromBar) * 16 + step) % pattern.Length];
                int? interval = symbol switch
                {
                    'R' => 0,
                    'O' => 12,
                    'F' => 7,
                    'T' => third,
                    'S' => 10,
                    _ => null,
                };
                if (interval is not int offset)
                {
                    continue;
                }

                int length = 1;
                while (step + length < steps && pattern[((bar - fromBar) * 16 + step + length) % pattern.Length] == '-')
                {
                    length++;
                }

                double accent = step % 4 == 0 ? 1.0 : 0.88;
                notes.Add((start + (step * 0.25), (length * 0.25) - 0.03, root + offset, velocity * accent));
            }
        }

        AddNotes(track, notes);
    }

    /// <summary>
    /// Schlagzeug-Zeilen (Pad-Note, ein Zeichen je Sechzehntel, 16 oder 32 Zeichen, wiederholt): X = 1,0, x = 0,8,
    /// o = 0,6, g = 0,4, F = Flam und D = Drag (Parameter-Lock, Anschlag 0,9). Takte von <paramref name="fromBar"/> bis vor
    /// <paramref name="toBar"/>; kürzere Takte spielen nur ihre ersten Sechzehntel.
    /// </summary>
    public void Drums(TrackDefinition track, int fromBar, int toBar, params (int Note, string Pattern)[] rows)
    {
        List<(double Beat, double Length, int Note, double Velocity, NoteArticulation Articulation)> hits = [];
        for (int bar = fromBar; bar < Math.Min(toBar, _bars.Count); bar++)
        {
            (double start, double beats, _) = _bars[bar];
            int steps = (int)Math.Round(beats * 4.0);
            foreach ((int note, string pattern) in rows)
            {
                for (int step = 0; step < steps; step++)
                {
                    char symbol = pattern[((bar - fromBar) * 16 + step) % pattern.Length];
                    (double velocity, NoteArticulation articulation) = symbol switch
                    {
                        'X' => (1.0, NoteArticulation.None),
                        'x' => (0.8, NoteArticulation.None),
                        'o' => (0.6, NoteArticulation.None),
                        'g' => (0.4, NoteArticulation.None),
                        'F' => (0.9, NoteArticulation.Flam),
                        'D' => (0.9, NoteArticulation.Drag),
                        _ => (0.0, NoteArticulation.None),
                    };
                    if (velocity > 0.0)
                    {
                        hits.Add((start + (step * 0.25), 0.2, note, velocity, articulation));
                    }
                }
            }
        }

        AddNotes(track, hits.Select(hit => (hit.Beat, hit.Length, hit.Note, hit.Velocity)));
        foreach ((double beat, _, int note, _, NoteArticulation articulation) in hits.Where(hit => hit.Articulation != NoteArticulation.None))
        {
            NoteAt(track, beat, note).Locks = new NoteParameterLocks { Articulation = articulation };
        }
    }

    /// <summary>
    /// Tom-Wirbel auf einem Pad mit Tonhöhen-Locks (wie eine Simmons-Fahrt): ab Schlag <paramref name="beat"/> des Takts
    /// <paramref name="bar"/> je ein Schlag pro Sechzehntel, jeder um die angegebenen Halbtöne versetzt.
    /// </summary>
    public void TomFill(TrackDefinition track, int bar, double beat, int note, params double[] pitches)
    {
        double start = BarStart(bar) + beat;
        AddNotes(track, pitches.Select((_, index) => (start + (index * 0.25), 0.2, note, 0.78 + (0.2 * index / Math.Max(1, pitches.Length - 1)))));
        for (int index = 0; index < pitches.Length; index++)
        {
            NoteAt(track, start + (index * 0.25), note).Locks = new NoteParameterLocks { Pitch = pitches[index] };
        }
    }

    /// <summary>Lässt den Begleitmusiker zu den Akkorden spielen (Spuren danach mit <see cref="Generated"/> anpassen).</summary>
    public void Accompany(AccompanimentStyle style, IReadOnlyCollection<AccompanistPart> parts, int seed)
    {
        // Akkorde aus einer reinen Akkordspur ableiten, damit Melodietöne die Erkennung nicht stören.
        ProjectDocument harmony = new() { TempoBeatsPerMinute = Project.TempoBeatsPerMinute, KeyRootPitchClass = Project.KeyRootPitchClass, KeyIsMinor = Project.KeyIsMinor };
        TrackDefinition chordTrack = new() { InstrumentKind = InstrumentKind.Keys };
        MidiClipDefinition clip = new() { LengthBeats = SongLengthBeats };
        foreach ((double start, double beats, Chord chord) in _bars)
        {
            foreach (int note in chord.Voicing(60))
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = start, LengthBeats = beats, NoteNumber = note });
            }

            clip.Notes.Add(new NoteDefinition { StartBeat = start, LengthBeats = beats, NoteNumber = 36 + chord.RootPitchClass });
        }

        chordTrack.Clips.Add(clip);
        harmony.Tracks.Add(chordTrack);
        List<AccompanimentSection> sections = [.. Project.Sections.Select(section => new AccompanimentSection(section.StartBeat, section.LengthBeats, section.KindKey, AccompanimentGenerator.DefaultIntensity(section.KindKey)))];
        foreach (AccompanimentTrack generated in AccompanimentGenerator.Generate(harmony, style, parts, sections, seed, part => _text("AccompanistPart_" + part)))
        {
            // Normale Spuren: Das Beispiel gehört dem Nutzer, der Begleitmusiker soll sie nicht ersetzen.
            generated.Track.AccompanistPart = string.Empty;
            Project.Tracks.Add(generated.Track);
            _generated[generated.Part] = generated.Track;
        }
    }

    public TrackDefinition Generated(AccompanistPart part) => _generated[part];

    public ProjectDocument Finish()
    {
        foreach (TrackDefinition track in Project.Tracks)
        {
            while (track.SendLevels.Count < Project.ReturnBuses.Count)
            {
                track.SendLevels.Add(0.0);
            }
        }

        return Project;
    }

    internal static Chord ParseChord(string name)
    {
        int root = name[0] switch
        {
            'C' => 0,
            'D' => 2,
            'E' => 4,
            'F' => 5,
            'G' => 7,
            'A' => 9,
            _ => 11,
        };
        int suffixStart = 1;
        if (name.Length > 1 && name[1] is '#' or 'b')
        {
            root += name[1] == '#' ? 1 : -1;
            suffixStart = 2;
        }

        ChordQuality quality = name[suffixStart..] switch
        {
            "m" => ChordQuality.Minor,
            "7" => ChordQuality.Dominant7,
            "maj7" => ChordQuality.Major7,
            "m7" => ChordQuality.Minor7,
            "m7b5" => ChordQuality.HalfDiminished7,
            "dim" => ChordQuality.Diminished,
            "sus4" => ChordQuality.Suspended4,
            "sus2" => ChordQuality.Suspended2,
            _ => ChordQuality.Major,
        };
        return new Chord((root + 12) % 12, quality, 0);
    }

    internal static int ParseNote(string name)
    {
        int natural = ParseChord(name[..1]).RootPitchClass;
        int accidental = name.Length > 2 && name[1] == '#' ? 1 : name.Length > 2 && name[1] == 'b' ? -1 : 0;
        int octave = int.Parse(name[(accidental == 0 ? 1 : 2)..], CultureInfo.InvariantCulture);
        return ((octave + 1) * 12) + natural + accidental;
    }

    private static IEnumerable<(double Offset, double Length, double Velocity, bool WithBass)> Hits(ChordPattern pattern, string kindKey)
    {
        bool isQuiet = kindKey is "intro" or "outro" or "breakdown" or "bridge";
        switch (pattern)
        {
            case ChordPattern.PopPiano when isQuiet:
                yield return (0, 3.9, 0.75, true);
                break;
            case ChordPattern.PopPiano:
                yield return (0, 1.4, 0.85, true);
                yield return (1.5, 0.45, 0.62, false);
                yield return (2, 1.4, 0.78, false);
                yield return (3.5, 0.45, 0.6, false);
                break;
            case ChordPattern.LaidBack:
                yield return (0.04, 1.8, 0.7, true);
                yield return (2.54, 1.3, 0.6, false);
                break;
            case ChordPattern.FunkStabs when isQuiet:
                yield return (0, 1.8, 0.7, false);
                break;
            case ChordPattern.FunkStabs:
                yield return (0.5, 0.2, 0.8, false);
                yield return (1.75, 0.2, 0.7, false);
                yield return (2.5, 0.2, 0.8, false);
                yield return (3.5, 0.35, 0.75, false);
                break;
            case ChordPattern.Pulse8 when isQuiet:
                yield return (0, 3.9, 0.7, false);
                break;
            case ChordPattern.Pulse8:
                for (int eighth = 0; eighth < 8; eighth++)
                {
                    yield return (eighth * 0.5, 0.4, eighth % 2 == 0 ? 0.8 : 0.62, false);
                }

                break;
            case ChordPattern.Stabs332:
                yield return (0, 0.45, 0.9, false);
                yield return (1.5, 0.45, 0.8, false);
                yield return (3, 0.7, 0.85, false);
                break;
            case ChordPattern.Ballad:
                yield return (0, 2.0, 0.72, false);
                yield return (2, 1.95, 0.6, false);
                break;
            default:
                yield return (0, 3.95, 0.8, false);
                break;
        }
    }

    private TrackDefinition AddTrack(string nameKey, InstrumentKind kind, string preset, string color, double volume)
    {
        TrackDefinition track = new() { Name = _text(nameKey), InstrumentKind = kind, PresetIdentifier = preset, ColorToken = color, VolumeDecibels = volume };
        Project.Tracks.Add(track);
        return track;
    }

    private static NoteDefinition NoteAt(TrackDefinition track, double beat, int note)
    {
        MidiClipDefinition clip = track.Clips.Last(candidate => candidate.StartBeat <= beat + 1e-6);
        return clip.Notes.First(candidate => candidate.NoteNumber == note && Math.Abs(clip.StartBeat + candidate.StartBeat - beat) < 1e-6);
    }

    private SongSection SectionAt(double beat)
        => Project.Sections.LastOrDefault(section => section.StartBeat <= beat + 1e-6) ?? Project.Sections[0];

    // Noten in Clips je Abschnitt einsortieren (bestehende Clips weiterverwenden).
    private void AddNotes(TrackDefinition track, IEnumerable<(double Beat, double Length, int Note, double Velocity)> notes)
    {
        foreach ((double beat, double length, int note, double velocity) in notes)
        {
            SongSection section = SectionAt(beat);
            MidiClipDefinition? clip = track.Clips.FirstOrDefault(existing => Math.Abs(existing.StartBeat - section.StartBeat) < 1e-6);
            if (clip is null)
            {
                clip = new MidiClipDefinition { Name = track.Name, StartBeat = section.StartBeat, LengthBeats = section.LengthBeats };
                track.Clips.Add(clip);
            }

            double start = beat - section.StartBeat;
            clip.Notes.Add(new NoteDefinition
            {
                StartBeat = start,
                LengthBeats = Math.Max(0.05, Math.Min(length, clip.LengthBeats - start)),
                NoteNumber = Math.Clamp(note, 0, 127),
                Velocity = Math.Clamp(velocity, 0.1, 1.0),
            });
        }

        track.Clips.Sort((first, second) => first.StartBeat.CompareTo(second.StartBeat));
    }
}

/// <summary>Notennamen der Beispiele („Bb4“ → 70) – für Tests.</summary>
public static class ExampleBuilderAccess
{
    /// <summary>MIDI-Notennummer eines Notennamens.</summary>
    public static int Note(string name) => ExampleBuilder.ParseNote(name);
}
