using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.Dsp.Instruments.Wave;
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

    /// <summary>Filmisch: „Zugvögel“ (e-Moll, 104 BPM, fünf Schwärme aus AF Schwarm).</summary>
    Migration,

    /// <summary>Klavierballade: „Winterlicht“ (D-Dur, 66 BPM).</summary>
    PianoBallad,

    /// <summary>Langsamer Walzer: „Briefe um Mitternacht“ (a-Moll, 76 BPM, 3/4).</summary>
    Waltz,

    /// <summary>Elektronisch mit AF Rondo: „Umlaufbahnen“ (a-Moll, 112 BPM).</summary>
    Orbit,

    /// <summary>Klassik mit Breakbeat: „Uhrwerk“ (d-Moll, 120 BPM).</summary>
    Clockwork,

    /// <summary>Klassik mit Elektronik: „Nachtgarten“ (Es-Dur, 72 BPM).</summary>
    NightGarden,

    /// <summary>Techno: „Schwerkraft“ (f-Moll, 134 BPM).</summary>
    Gravity,

    /// <summary>Techno: „Sog“ (h-Moll, 130 BPM, falscher Drop).</summary>
    Undertow,

    /// <summary>Harter Techno: „Alarmstufe“ (d-Moll, 144 BPM).</summary>
    RedAlert,

    /// <summary>Country-Gospel: „Sonntag auf der Veranda“ (F-Dur, notiert mit 184 BPM).</summary>
    SundayPorch,

    /// <summary>Country: „Nachtzug“ (A-Dur, notiert mit 216 BPM).</summary>
    NightTrain,

    /// <summary>Country: „Letzte Runde“ (C-Dur, Refrain in Es-Dur, notiert mit 140 BPM).</summary>
    LastRound,

    /// <summary>Elektropop mit Vocoder: „Stromkreis“ (d-Moll, 112 BPM).</summary>
    Circuit,

    /// <summary>Filmisch mit AF Materia: „Aggregatzustände“ (d-Moll, 96 BPM).</summary>
    Matter,

    /// <summary>Melodische Elektronik mit AF Vector: „Wanderkarte“ (fis-Moll, 104 BPM).</summary>
    Atlas,

    /// <summary>Filmische Elektronik mit AF Nebula: „Sternwarte“ (h-Moll, 82 BPM).</summary>
    Observatory,

    /// <summary>Helle Elektronik mit AF Prisma: „Spektralfarben“ (E-Dur, 100 BPM).</summary>
    SpectralColours,
}

/// <summary>Angaben zu einem Beispielprojekt für Menü und Ersteinrichtung.</summary>
/// <param name="Kind">Beispiel.</param>
/// <param name="TitleKey">Name (Textschlüssel).</param>
/// <param name="DescriptionKey">Was man darin entdecken kann (Textschlüssel).</param>
public sealed record ExampleProjectInfo(ExampleProjectKind Kind, string TitleKey, string DescriptionKey);

/// <summary>
/// Beispielprojekte in verschiedenen Stilen: Pop, Elektronisch, Lo-Fi, Funk und Jazz (ExampleProjects.Classics.cs), drei
/// im Stil der mittleren 80er (ExampleProjects.Songs80s.cs), ein TV-Thema der 80er (ExampleProjects.TvTheme.cs), Hi-NRG
/// (ExampleProjects.HiNrg.cs), ein schlankes Synth-Instrumental (ExampleProjects.SynthInstrumental.cs), Nacht-Pop,
/// Industrial und ein filmisches Stück für AF Schwarm (ExampleProjects.Migration.cs),
/// zwei langsame Balladen (ExampleProjects.SlowBallads.cs), ein Stück mit AF Rondo (ExampleProjects.Orbit.cs), zwei
/// klassische Stücke mit Elektronik (ExampleProjects.ChamberElectronic.cs), drei Techno-Stücke (ExampleProjects.Techno.cs)
/// drei Country-Songs (ExampleProjects.Country.cs) und je ein Stück für AF Materia (ExampleProjects.Materia.cs) und AF Vector (ExampleProjects.Vector.cs). Jedes zeigt andere Funktionen: Abschnitte, Sends, Automation, LFO auf Instrument-Reglern, Sidechain,
/// Arpeggiator, Effektketten, Swing, Parameter-Locks und die Kits von AF Pads. Alle Spuren sind ausgeschrieben.
/// </summary>
public static partial class ExampleProjects
{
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
        new(ExampleProjectKind.Migration, "Example_Migration_Title", "Example_Migration_Description"),
        new(ExampleProjectKind.PianoBallad, "Example_PianoBallad_Title", "Example_PianoBallad_Description"),
        new(ExampleProjectKind.Waltz, "Example_Waltz_Title", "Example_Waltz_Description"),
        new(ExampleProjectKind.Orbit, "Example_Orbit_Title", "Example_Orbit_Description"),
        new(ExampleProjectKind.Clockwork, "Example_Clockwork_Title", "Example_Clockwork_Description"),
        new(ExampleProjectKind.NightGarden, "Example_NightGarden_Title", "Example_NightGarden_Description"),
        new(ExampleProjectKind.Gravity, "Example_Gravity_Title", "Example_Gravity_Description"),
        new(ExampleProjectKind.Undertow, "Example_Undertow_Title", "Example_Undertow_Description"),
        new(ExampleProjectKind.RedAlert, "Example_RedAlert_Title", "Example_RedAlert_Description"),
        new(ExampleProjectKind.SundayPorch, "Example_SundayPorch_Title", "Example_SundayPorch_Description"),
        new(ExampleProjectKind.NightTrain, "Example_NightTrain_Title", "Example_NightTrain_Description"),
        new(ExampleProjectKind.LastRound, "Example_LastRound_Title", "Example_LastRound_Description"),
        new(ExampleProjectKind.Circuit, "Example_Circuit_Title", "Example_Circuit_Description"),
        new(ExampleProjectKind.Matter, "Example_Matter_Title", "Example_Matter_Description"),
        new(ExampleProjectKind.Atlas, "Example_Atlas_Title", "Example_Atlas_Description"),
        new(ExampleProjectKind.Observatory, "Example_Observatory_Title", "Example_Observatory_Description"),
        new(ExampleProjectKind.SpectralColours, "Example_SpectralColours_Title", "Example_SpectralColours_Description"),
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
            ExampleProjectKind.Migration => CreateMigration(text),
            ExampleProjectKind.PianoBallad => CreatePianoBallad(text),
            ExampleProjectKind.Waltz => CreateWaltz(text),
            ExampleProjectKind.Orbit => CreateOrbit(text),
            ExampleProjectKind.Clockwork => CreateClockwork(text),
            ExampleProjectKind.NightGarden => CreateNightGarden(text),
            ExampleProjectKind.Gravity => CreateGravity(text),
            ExampleProjectKind.Undertow => CreateUndertow(text),
            ExampleProjectKind.RedAlert => CreateRedAlert(text),
            ExampleProjectKind.SundayPorch => CreateSundayPorch(text),
            ExampleProjectKind.NightTrain => CreateNightTrain(text),
            ExampleProjectKind.LastRound => CreateLastRound(text),
            ExampleProjectKind.Circuit => CreateCircuit(text),
            ExampleProjectKind.Matter => CreateMatter(text),
            ExampleProjectKind.Atlas => CreateAtlas(text),
            ExampleProjectKind.Observatory => CreateObservatory(text),
            ExampleProjectKind.SpectralColours => CreateSpectralColours(text),
            _ => CreatePop(text),
        };
        BalanceMix(project, kind, text);
        project.Name = text(All.First(info => info.Kind == kind).TitleKey);
        produce(new SongProducer(project, text), kind);
        return project;
    }

    // Mischung: Das Schlagzeug trägt das Stück, ohne die Musik zu verdecken. Kick und übriges Schlagzeug liegen je etwa
    // 6 bis 9 dB unter der Musik (gemessen in LUFS); Flächen und Streicher füllen den Raum darüber, der Bass liegt darunter.
    private static void BalanceMix(ProjectDocument project, ExampleProjectKind kind, Func<string, string> text)
    {
        (double kickDecibels, double drumDecibels, double bassDecibels) = kind switch
        {
            ExampleProjectKind.Pop => (-4.0, -2.0, -1.0),
            ExampleProjectKind.Electronic => (-5.5, -4.5, -1.5),
            ExampleProjectKind.LoFi => (-6.5, -3.0, -4.0),
            ExampleProjectKind.Funk => (-7.5, -8.0, -2.0),
            ExampleProjectKind.SynthPop => (-9.5, -9.0, -1.0),
            ExampleProjectKind.NewWave => (-7.0, -5.0, -2.0),
            ExampleProjectKind.Ballad => (-5.0, -2.5, 0.0),
            ExampleProjectKind.TvTheme => (-5.0, -5.0, -2.0),
            ExampleProjectKind.HiNrg => (-5.0, -7.0, -2.0),
            ExampleProjectKind.SynthInstrumental => (-7.5, -4.5, -1.5),
            ExampleProjectKind.NightPop => (-7.0, -6.5, -2.0),
            ExampleProjectKind.Industrial => (-7.5, -7.5, -1.5),
            _ => (0.0, 0.0, 0.0),
        };
        if (kickDecibels == 0.0)
        {
            return;
        }

        string[] harmonyNames = [text("Example_Track_Pad"), text("Example_Track_Strings"), text("Example_Track_Chords")];
        string bassName = text("Example_Track_Bass");
        foreach (TrackDefinition track in project.Tracks)
        {
            if (track.InstrumentBusSource.Length > 0)
            {
                track.VolumeDecibels += drumDecibels;
            }
            else if (track.InstrumentKind == InstrumentKind.Pads)
            {
                track.VolumeDecibels += drumDecibels;
                PadsParameters kit = PadsSerializer.TryDecode(track.InstrumentData) ?? PadsKits.FindByIdentifier(track.PresetIdentifier)!.CreateParameters();
                kit.Pads[Kick - PadsParameters.FirstNote].LevelDecibels += kickDecibels - drumDecibels;
                track.InstrumentData = PadsSerializer.Encode(kit);
            }
            else if (track.Name == bassName)
            {
                track.VolumeDecibels += bassDecibels;
            }
            else if (harmonyNames.Contains(track.Name))
            {
                track.VolumeDecibels += 3.0;
            }
        }
    }

    // Ein Klang von AF Poly, für das Stück abgerundet: mehr Grundton, weniger schrille Obertöne.
    private static void ShapePoly(TrackDefinition track, Action<PolyParameters> shape)
    {
        PolyParameters sound = PolyPresets.FindByIdentifier(track.PresetIdentifier)!.CreateParameters();
        shape(sound);
        track.InstrumentData = PolySerializer.Encode(sound);
    }

    // Runder Mehrklang von AF Poly für Melodien in Akkorden: warmes Filter, weicher Einsatz, kein Gleiten.
    private static void ShapeWarmLead(TrackDefinition track) => ShapePoly(track, sound =>
    {
        sound.GlideMilliseconds = 0.0;
        sound.Oscillators[1].FineCents = 6.0;
        sound.FilterCutoffHz = 2_300.0;
        sound.FilterResonance = 0.06;
        sound.FilterEnvelopeOctaves = 1.3;
        sound.AmplitudeEnvelope.AttackMilliseconds = 14.0;
        sound.Effects.Delay.IsEnabled = false;
    });

    // Kürzeres Gleiten zwischen den Tönen eines Leads von AF Wave.
    private static void ShortenWaveGlide(TrackDefinition track, double milliseconds)
    {
        WaveParameters sound = WavePresets.FindByIdentifier(track.PresetIdentifier)!.CreateParameters();
        sound.GlideMilliseconds = milliseconds;
        track.InstrumentData = WaveSerializer.Encode(sound);
    }

    // Macht eine Melodie von AF Mono weicher: Filter weiter zu, weniger Resonanz, kaum Gleiten.
    private static void SoftenMono(TrackDefinition track, double cutoffHz, double resonancePercent)
    {
        track.InstrumentMacros["cutoff"] = cutoffHz;
        track.InstrumentMacros["resonance"] = resonancePercent;
        track.InstrumentMacros["glide"] = 10.0;
    }

    /// <summary>Effekt mit den genannten Reglerwerten; alles andere bleibt auf der Vorgabe.</summary>
    internal static EffectDefinition Effect(string kind, params (string Name, double Value)[] parameters)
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

    /// <summary>House: kurze Akkorde auf jedem „und“.</summary>
    Offbeat,

    /// <summary>House-Akkordriff: synkopiert auf 1, „e“ von 1 … (0, 0,75, 1,5, 2,5, 3,25).</summary>
    HouseRiff,

    /// <summary>Funk-Clavinet: kurze, gedämpfte Sechzehntel-Akkorde.</summary>
    Clav16,

    /// <summary>Jazz-Klavier: Charleston-Rhythmus (1, „und“ von 2 im Triolen-Swing, Vorhalt vor der nächsten Eins).</summary>
    Charleston,
}

/// <summary>Baut ein Beispielprojekt: Abschnitte mit Akkorden je Takt, Akkord- und Melodiespuren, Begleitmusiker.</summary>
internal sealed partial class ExampleBuilder
{
    private const int BeatsPerBar = 4;

    // Funk-Clavinet: Sechzehntel-Positionen und Anschläge eines Takts.
    private static readonly (double Offset, double Velocity)[] ClavHits = [(0, 0.9), (0.5, 0.55), (0.75, 0.8), (1.25, 0.7), (1.75, 0.6), (2, 0.85), (2.5, 0.55), (2.75, 0.8), (3.25, 0.7), (3.5, 0.6)];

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

        // Fiddle, Streicher und Kontrabass spielen auf jedem Rechner die mitgelieferte Klangbank statt des Windows-Klangsatzes.
        Project.GeneralMidi.BankPaths = [GeneralMidiSettings.BuiltInBank];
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
        List<(double Beat, int Note)> rolls = [];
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
                        'R' => (0.85, NoteArticulation.None),
                        _ => (0.0, NoteArticulation.None),
                    };
                    if (velocity > 0.0)
                    {
                        hits.Add((start + (step * 0.25), 0.2, note, velocity, articulation));
                        if (symbol == 'R')
                        {
                            rolls.Add((start + (step * 0.25), note));
                        }
                    }
                }
            }
        }

        AddNotes(track, hits.Select(hit => (hit.Beat, hit.Length, hit.Note, hit.Velocity)));
        foreach ((double beat, _, int note, _, NoteArticulation articulation) in hits.Where(hit => hit.Articulation != NoteArticulation.None))
        {
            NoteAt(track, beat, note).Locks = new NoteParameterLocks { Articulation = articulation };
        }

        foreach ((double beat, int note) in rolls)
        {
            NoteAt(track, beat, note).Repeats = 2;
        }
    }

    /// <summary>
    /// Einzelne Schläge frei gesetzt („Schlag:Note:Anschlag …“ ab Takt <paramref name="bar"/>), auch zwischen den
    /// Sechzehnteln – etwa die Triolen eines Jazz-Rides.
    /// </summary>
    public void Hits(TrackDefinition track, int bar, string hits)
    {
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        foreach (string token in hits.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = token.Split(':');
            double velocity = parts.Length > 2 ? double.Parse(parts[2], CultureInfo.InvariantCulture) : 0.8;
            notes.Add((BarStart(bar) + double.Parse(parts[0], CultureInfo.InvariantCulture), 0.2, int.Parse(parts[1], CultureInfo.InvariantCulture), velocity));
        }

        AddNotes(track, notes);
    }

    /// <summary>
    /// Gebrochene Akkorde (ein Zeichen je Sechzehntel, wiederholt): 0 … 9 = Ton des Akkords von unten (über die Zahl der
    /// Töne hinaus eine Oktave höher), . Pause, - verlängert. Lage um <paramref name="center"/>; Takte von
    /// <paramref name="fromBar"/> bis vor <paramref name="toBar"/>.
    /// </summary>
    public void Arpeggio(TrackDefinition track, int fromBar, int toBar, string pattern, int center, double velocity = 0.78)
    {
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        for (int bar = fromBar; bar < Math.Min(toBar, _bars.Count); bar++)
        {
            (double start, double beats, Chord chord) = _bars[bar];
            int[] tones = [.. chord.Voicing(center).Order()];
            int steps = (int)Math.Round(beats * 4.0);
            for (int step = 0; step < steps; step++)
            {
                char symbol = pattern[((bar - fromBar) * 16 + step) % pattern.Length];
                if (symbol is < '0' or > '9')
                {
                    continue;
                }

                int index = symbol - '0';
                int note = tones[index % tones.Length] + (12 * (index / tones.Length));
                int length = 1;
                while (step + length < steps && pattern[((bar - fromBar) * 16 + step + length) % pattern.Length] == '-')
                {
                    length++;
                }

                notes.Add((start + (step * 0.25), (length * 0.25) - 0.03, note, velocity * (step % 4 == 0 ? 1.0 : 0.86)));
            }
        }

        AddNotes(track, notes);
    }

    /// <summary>
    /// Laufender Bass in Vierteln (Jazz): Grundton auf der Eins, dann Akkordtöne, zum nächsten Akkord ein Halbton als
    /// Leitton. Takte von <paramref name="fromBar"/> bis vor <paramref name="toBar"/>; Grundton ab <paramref name="lowestRoot"/>.
    /// </summary>
    public void Walk(TrackDefinition track, int fromBar, int toBar, int lowestRoot)
    {
        List<(double Beat, double Length, int Note, double Velocity)> notes = [];
        for (int bar = fromBar; bar < Math.Min(toBar, _bars.Count); bar++)
        {
            (double start, double beats, Chord chord) = _bars[bar];
            int root = lowestRoot + (((chord.RootPitchClass - lowestRoot) % 12) + 12) % 12;
            int third = chord.Quality is ChordQuality.Minor or ChordQuality.Minor7 or ChordQuality.HalfDiminished7 or ChordQuality.Diminished ? 3 : 4;
            int fifth = chord.Quality is ChordQuality.HalfDiminished7 or ChordQuality.Diminished ? 6 : 7;
            Chord next = bar + 1 < _bars.Count ? _bars[bar + 1].Chord : chord;
            int nextRoot = lowestRoot + (((next.RootPitchClass - lowestRoot) % 12) + 12) % 12;
            int approach = nextRoot + (nextRoot > root ? -1 : 1);

            // Abwechselnd aufwärts (Terz, Quinte) und abwärts (Oktave, Quinte), damit die Linie nicht stehen bleibt.
            int[] line = bar % 2 == 0 ? [root, root + third, root + fifth, approach] : [root, root + 12, root + fifth, approach];
            for (int beat = 0; beat < (int)beats; beat++)
            {
                notes.Add((start + beat, 0.9, line[Math.Min(beat, line.Length - 1)], beat == 0 ? 0.86 : 0.74));
            }
        }

        AddNotes(track, notes);
    }

    /// <summary>
    /// Setzt hoch liegende Abschnitte einer Melodie eine Oktave tiefer: alle Clips, deren mittlere Tonhöhe mindestens
    /// <paramref name="averageNote"/> beträgt.
    /// </summary>
    public static void LowerHighSections(TrackDefinition track, double averageNote = 70.0)
    {
        foreach (MidiClipDefinition clip in track.Clips.Where(clip => clip.Notes.Count > 0 && clip.Notes.Average(note => note.NoteNumber) >= averageNote))
        {
            foreach (NoteDefinition note in clip.Notes)
            {
                note.NoteNumber -= 12;
            }
        }
    }

    /// <summary>
    /// Macht aus einer einstimmigen Melodie Akkorde: Unter jeden Ton kommen die nächsten <paramref name="addedVoices"/> Töne
    /// des Akkords im Takt, mindestens eine kleine Terz tiefer und nicht unter D3. Die Melodie bleibt als oberster Ton
    /// führend.
    /// </summary>
    public void Harmonize(TrackDefinition track, int addedVoices = 2)
    {
        const int lowestNote = 50;
        List<(double Beat, double Length, int Note, double Velocity)> harmony = [];
        foreach (MidiClipDefinition clip in track.Clips)
        {
            foreach (NoteDefinition melody in clip.Notes)
            {
                double beat = clip.StartBeat + melody.StartBeat;
                Chord chord = _bars.Last(bar => bar.Start <= beat + 1e-6).Chord;
                int added = 0;
                for (int note = melody.NoteNumber - 3; note >= lowestNote && added < addedVoices; note--)
                {
                    if (chord.Intervals.Any(interval => (chord.RootPitchClass + interval - note) % 12 == 0))
                    {
                        harmony.Add((beat, melody.LengthBeats, note, melody.Velocity * 0.8));
                        added++;
                    }
                }
            }
        }

        AddNotes(track, harmony);
    }

    /// <summary>Setzt den Swing aller Clips einer Spur (50 = gerade, 66,7 = Triolen-Feeling).</summary>
    public static void Swing(TrackDefinition track, double percent)
    {
        foreach (MidiClipDefinition clip in track.Clips)
        {
            clip.SwingPercent = percent;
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
            case ChordPattern.Offbeat when isQuiet:
                yield return (0, 3.9, 0.65, false);
                break;
            case ChordPattern.Offbeat:
                for (int beat = 0; beat < 4; beat++)
                {
                    yield return (beat + 0.5, 0.3, beat % 2 == 0 ? 0.82 : 0.74, false);
                }

                break;
            case ChordPattern.HouseRiff when isQuiet:
                yield return (0, 0.3, 0.7, false);
                yield return (0.75, 0.3, 0.6, false);
                yield return (1.5, 0.4, 0.65, false);
                break;
            case ChordPattern.HouseRiff:
                yield return (0, 0.3, 0.85, false);
                yield return (0.75, 0.3, 0.72, false);
                yield return (1.5, 0.4, 0.8, false);
                yield return (2.5, 0.3, 0.74, false);
                yield return (3.25, 0.6, 0.78, false);
                break;
            case ChordPattern.Clav16 when isQuiet:
                yield return (0, 0.2, 0.8, false);
                yield return (2.5, 0.2, 0.7, false);
                break;
            case ChordPattern.Clav16:
                foreach ((double offset, double velocity) in ClavHits)
                {
                    yield return (offset, 0.12, velocity, false);
                }

                break;
            case ChordPattern.Charleston when isQuiet:
                yield return (0, 3.9, 0.6, false);
                break;
            case ChordPattern.Charleston:
                yield return (0, 0.6, 0.72, false);
                yield return (1.67, 0.3, 0.62, false);
                yield return (3.33, 0.5, 0.55, false);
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
