namespace AF.Mixer.Model;

/// <summary>
/// Ein AF.MIXER-Projekt: Tempo, Taktart, Tonart, Song-Abschnitte und Spuren.
/// Die Datei ist sprachneutral; angezeigte Texte kommen aus den Ressourcen der Anwendung.
/// </summary>
public sealed class ProjectDocument
{
    /// <summary>Version des Dateiformats, für spätere Migrationen.</summary>
    public const int CurrentFileFormatVersion = 2;

    /// <summary>Version des Dateiformats dieses Dokuments.</summary>
    public int FileFormatVersion { get; set; } = CurrentFileFormatVersion;

    /// <summary>Projektname.</summary>
    public string Name { get; set; } = "Untitled";

    /// <summary>
    /// Arbeitsverzeichnis des Projekts: dort liegen Projektdatei, Aufnahmen und eingesammeltes Audio („Audio“) und
    /// Exporte („Export“). Leer bei älteren Projekten: dann gilt der Ordner der Projektdatei.
    /// </summary>
    public string WorkingDirectory { get; set; } = string.Empty;

    /// <summary>Lernpfad des Coaches und sein Fortschritt – gehört zum Projekt (jedes Projekt lernt für sich).</summary>
    public LearningState Learning { get; set; } = new();

    /// <summary>Tempo in Schlägen pro Minute.</summary>
    public double TempoBeatsPerMinute { get; set; } = 120.0;

    /// <summary>Zähler der Taktart (z. B. 4 bei 4/4).</summary>
    public int TimeSignatureNumerator { get; set; } = 4;

    /// <summary>Nenner der Taktart (z. B. 4 bei 4/4).</summary>
    public int TimeSignatureDenominator { get; set; } = 4;

    /// <summary>Tempowechsel der Tempospur (das Anfangstempo ist <see cref="TempoBeatsPerMinute"/>).</summary>
    public List<TempoChangeDefinition> TempoChanges { get; set; } = [];

    /// <summary>Taktartwechsel (die Anfangstaktart ist <see cref="TimeSignatureNumerator"/>/<see cref="TimeSignatureDenominator"/>).</summary>
    public List<TimeSignatureChangeDefinition> TimeSignatureChanges { get; set; } = [];

    /// <summary>Wiedergabeschleife eingeschaltet.</summary>
    public bool IsLoopEnabled { get; set; }

    /// <summary>Beginn der Schleife in Schlägen.</summary>
    public double LoopStartBeat { get; set; }

    /// <summary>Ende der Schleife in Schlägen (0 = noch nicht gesetzt: die ersten vier Takte).</summary>
    public double LoopEndBeat { get; set; }

    /// <summary>Gespeicherte Mix-Schnappschüsse (A/B-Vergleich).</summary>
    public List<MixSnapshotDefinition> MixSnapshots { get; set; } = [];

    /// <summary>Klangbank und Betriebsart des AF GMSynth (eine Bank für das ganze Projekt).</summary>
    public GeneralMidiSettings GeneralMidi { get; set; } = new();

    /// <summary>Kopfhörer-Mix (Cue) auf einem zweiten Ausgangspaar.</summary>
    public CueMixDefinition CueMix { get; set; } = new();

    /// <summary>Szenen des Clip-Launchers.</summary>
    public List<SceneDefinition> Scenes { get; set; } = [];

    /// <summary>Raster für das Starten von Launcher-Clips in Schlägen (Standard: ein Takt).</summary>
    public double LaunchQuantizationBeats { get; set; } = 4.0;

    /// <summary>Legt die Standard-Szenen an, falls keine vorhanden sind.</summary>
    public void EnsureScenes(int sceneCount = 4)
    {
        while (Scenes.Count < sceneCount)
        {
            Scenes.Add(new SceneDefinition());
        }
    }

    /// <summary>Grundton der Tonart als Tonhöhenklasse 0 (C) bis 11 (H/B).</summary>
    public int KeyRootPitchClass { get; set; }

    /// <summary>True für Moll, false für Dur.</summary>
    public bool KeyIsMinor { get; set; }

    /// <summary>Lautstärke der Master-Summe in dB.</summary>
    public double MasterVolumeDecibels { get; set; }

    /// <summary>Punch-Aufnahme: aufgenommen wird nur zwischen <see cref="PunchStartBeat"/> und <see cref="PunchEndBeat"/>.</summary>
    public bool IsPunchEnabled { get; set; }

    /// <summary>Punch-In in Schlägen.</summary>
    public double PunchStartBeat { get; set; }

    /// <summary>Punch-Out in Schlägen.</summary>
    public double PunchEndBeat { get; set; }

    /// <summary>Song-Abschnitte (Intro, Strophe, Refrain …).</summary>
    public List<SongSection> Sections { get; set; } = [];

    /// <summary>Return-Busse (Standard: „Hall“ und „Echo“).</summary>
    public List<ReturnBusDefinition> ReturnBuses { get; set; } = [];

    /// <summary>Effekte der Master-Summe (Standard: Limiter als Schutz vor Übersteuerung).</summary>
    public List<EffectDefinition> MasterEffects { get; set; } = [];

    /// <summary>Alle eingestellten Stimmen: an Instrumenten und an Vocoder-Effekten jedes Kanals.</summary>
    public IEnumerable<VoiceSourceDefinition> AllVoices()
        => Tracks.Select(track => track.VoiceSource)
            .Concat(Tracks.SelectMany(track => track.Effects)
                .Concat(GroupBuses.SelectMany(bus => bus.Effects))
                .Concat(ReturnBuses.SelectMany(bus => bus.Effects))
                .Concat(MasterEffects)
                .Select(effect => effect.VoiceSource))
            .OfType<VoiceSourceDefinition>();

    /// <summary>Letzte Wahl im Master-Assistenten (Etappe 17); null, solange er nie übernommen wurde.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MasterAssistantSettings? MasterAssistant { get; set; }

    /// <summary>
    /// Beigelegte Aufnahmen, die in Klängen stecken (Kennung → Daten). Nur in Dateien; im Speicher ist das Feld leer, damit
    /// Rückgängig-Schritte klein bleiben.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? EmbeddedAudio { get; set; }

    /// <summary>Spuren in Anzeigereihenfolge.</summary>
    public List<TrackDefinition> Tracks { get; set; } = [];

    /// <summary>Zustand des Spielplatzes (Klangkörper, Schleifen-Fächer, Szenen); wird mit dem Projekt gespeichert.</summary>
    public PlaygroundDefinition Playground { get; set; } = new();

    /// <summary>Stil und Farben des Visualizers.</summary>
    public VisualizerDefinition Visualizer { get; set; } = new();

    /// <summary>Gruppenbusse (Subgruppen).</summary>
    public List<GroupBusDefinition> GroupBuses { get; set; } = [];

    /// <summary>VCA-Gruppen: ein Fader regelt mehrere Spuren, ohne ihr Signal zusammenzuführen.</summary>
    public List<VcaGroupDefinition> VcaGroups { get; set; } = [];

    /// <summary>MIDI-Zuweisungen (MIDI-Learn) dieses Projekts.</summary>
    public List<MidiMappingDefinition> MidiMappings { get; set; } = [];

    /// <summary>Automation des Masters (z. B. Fade-out).</summary>
    public List<AutomationLaneDefinition> MasterAutomation { get; set; } = [];

    /// <summary>Lage der Knoten in der Routing-Ansicht.</summary>
    public List<RoutingNodePosition> RoutingLayout { get; set; } = [];

    /// <summary>Automationsmodus je Kanal (Schlüssel siehe <see cref="RoutingKeys"/>); fehlt ein Eintrag, gilt Lesen.</summary>
    public Dictionary<string, AutomationMode> AutomationModes { get; set; } = [];

    /// <summary>Automation verschiebt sich mit, wenn Clips verschoben werden.</summary>
    public bool IsAutomationFollowingClips { get; set; } = true;

    /// <summary>
    /// Legt die Standard-Mischpultausstattung an, falls sie fehlt (neue Projekte, Projekte aus älteren Versionen):
    /// zwei Return-Busse mit Hall und Echo sowie einen Limiter im Master.
    /// </summary>
    public void EnsureDefaultMixerSetup()
    {
        if (ReturnBuses.Count > 0)
        {
            return;
        }

        ReturnBuses.Add(new ReturnBusDefinition
        {
            Name = DefaultReverbBusName,
            Effects = [new EffectDefinition { Kind = "reverb", Parameters = new() { ["size"] = 70, ["decay"] = 2.6, ["preDelay"] = 25, ["mix"] = 100 } }],
        });
        ReturnBuses.Add(new ReturnBusDefinition
        {
            Name = DefaultDelayBusName,
            Effects = [new EffectDefinition { Kind = "delay", Parameters = new() { ["sync"] = 6, ["feedback"] = 40, ["pingPong"] = 1, ["mix"] = 100 } }],
        });
        if (MasterEffects.Count == 0)
        {
            MasterEffects.Add(new EffectDefinition { Kind = "limiter" });
        }
    }

    /// <summary>Name des mitgelieferten Hall-Busses (wird in der Oberfläche übersetzt).</summary>
    public const string DefaultReverbBusName = "Hall";

    /// <summary>Name des mitgelieferten Echo-Busses.</summary>
    public const string DefaultDelayBusName = "Echo";

    /// <summary>Länge des Projekts in Schlägen: Ende des letzten Clips oder Abschnitts.</summary>
    public double CalculateLengthInBeats()
    {
        double lastClipEnd = Tracks
            .SelectMany(track => track.Clips)
            .Select(clip => clip.StartBeat + clip.LengthBeats)
            .DefaultIfEmpty(0.0)
            .Max();
        double lastSectionEnd = Sections
            .Select(section => section.StartBeat + section.LengthBeats)
            .DefaultIfEmpty(0.0)
            .Max();
        return Math.Max(lastClipEnd, lastSectionEnd);
    }
}

/// <summary>Benannter Song-Abschnitt auf der Zeitleiste.</summary>
public sealed class SongSection
{
    /// <summary>Art des Abschnitts als sprachneutraler Schlüssel (z. B. „verse“), übersetzt in der Oberfläche.</summary>
    public string KindKey { get; set; } = "section";

    /// <summary>Optionaler eigener Name; leer = übersetzter Standardname.</summary>
    public string CustomName { get; set; } = string.Empty;

    /// <summary>Beginn in Schlägen.</summary>
    public double StartBeat { get; set; }

    /// <summary>Länge in Schlägen.</summary>
    public double LengthBeats { get; set; }

    /// <summary>Farbe als Token-Name des Design-Systems (z. B. „track-blue“).</summary>
    public string ColorToken { get; set; } = "track-grey";
}

/// <summary>Art des Klangerzeugers einer Spur.</summary>
public enum InstrumentKind
{
    /// <summary>AF Mono: analog modellierter Mono-Synth.</summary>
    MonoSynth,

    /// <summary>6-Operator-FM-Synth (DX7-kompatibel, lädt .syx).</summary>
    FmSynth,

    /// <summary>Analog modellierte Drum-Machine.</summary>
    DrumMachine,

    /// <summary>Tonrad-Orgel mit Rotor-Lautsprecher.</summary>
    Organ,

    /// <summary>Früheres E-Piano; nur noch in alten Projekten, wird beim Laden zu <see cref="Keys"/>.</summary>
    ElectricPiano,

    /// <summary>Früherer Flügel; nur noch in alten Projekten, wird beim Laden zu <see cref="Keys"/>.</summary>
    Piano,

    /// <summary>Sampler für SF2, SFZ und WAV.</summary>
    Sampler,

    /// <summary>AF Saw (früher „Supersaw (EDM)“): Stapel-Synth mit zwei Stapeln verstimmter Wellen, Gate und Pumpen im Takt.</summary>
    Supersaw,

    /// <summary>Audiospur: spielt Aufnahmen, Loops und Dateien statt eines Instruments.</summary>
    Audio,

    /// <summary>
    /// Instrument-Plugin (VST3/CLAP) in der Sandbox: <see cref="TrackDefinition.PresetIdentifier"/> ist der
    /// Plugin-Schlüssel („vst3:…“, „clap:…“), <see cref="TrackDefinition.InstrumentData"/> sein Zustand.
    /// </summary>
    Plugin,

    /// <summary>
    /// AF Keys: Flügel, Klavier, E-Pianos, Clavinet und Cembalo mit zwei Schichten. Ersetzt die früheren Instrumente
    /// <see cref="Piano"/> und <see cref="ElectricPiano"/> (ältere Projekte werden beim Laden umgestellt).
    /// </summary>
    Keys,

    /// <summary>AF Wave: Wavetable-Synthesizer mit drei Oszillatoren, Warp, zwei Filtern und eingebauten Effekten.</summary>
    Wavetable,

    /// <summary>AF Poly: analoger Poly-Synth mit 16 Stimmen, Modellen nach Prophet, Jupiter, Oberheim und Juno.</summary>
    Poly,

    /// <summary>
    /// AF Pads: Drum-Sampler mit 64 Pads in vier Bänken (Noten 36–99), Ebenen, Choke-Gruppen, Zerlegen und Aufnahme.
    /// </summary>
    Pads,

    /// <summary>
    /// AF GMSynth: spielt einen General-MIDI-Klang aus der Klangbank des Projekts (Windows-Klangsatz, SoundFont, DLS).
    /// </summary>
    GmSynth,

    /// <summary>
    /// AF.Rack: monophoner modularer Synthesizer im Eurorack-Stil – Module einbauen, mit Kabeln verbinden, Sequenzer.
    /// </summary>
    Rack,

    /// <summary>
    /// AF Schwarm: 64 Stimmen, die im Takt von Akkord zu Akkord fliegen; fünf Hauptregler von der Fläche bis zum Chaos.
    /// </summary>
    Swarm,

    /// <summary>
    /// AF Materia: Synthesizer mit berechneten Körpern – Schlag und Reibung bringen zwei gekoppelte Körper aus wählbarem
    /// Material zum Schwingen.
    /// </summary>
    Materia,

    /// <summary>
    /// AF Vector: Synthesizer mit einer Klangkarte – bis zu acht Quellen liegen als Orte darauf, jede Note wandert auf einem
    /// Weg hindurch.
    /// </summary>
    Vector,

    /// <summary>
    /// AF Nebula: Granular-Synthesizer – bis zu vier Wolken zerlegen Aufnahmen oder den Live-Eingang in kurze Körner und
    /// stimmen sie auf die Taste.
    /// </summary>
    Nebula,

    /// <summary>
    /// AF Prisma: additiver Synthesizer – zerlegt zwei Klänge in ihre Teiltöne, verwandelt sie ineinander, rastet sie auf
    /// Akkorde ein und formt jeden Teilton einzeln.
    /// </summary>
    Prisma,
}

/// <summary>Hilfen zu <see cref="InstrumentKind"/>.</summary>
public static class InstrumentKindExtensions
{
    /// <summary>Schlagzeug-Instrument (Drum-Maschine oder AF Pads): Noten sind Pads nach General MIDI, keine Tonhöhen.</summary>
    public static bool IsDrumKit(this InstrumentKind kind) => kind is InstrumentKind.DrumMachine or InstrumentKind.Pads;

    /// <summary>Anfang der Klang-Kennung eines Schlagzeug-Sets des AF GMSynth („gm.drums.0“).</summary>
    public const string GmDrumsPrefix = "gm.drums.";

    /// <summary>
    /// True, wenn die Spur Schlagzeug spielt: Drum-Maschine, AF Pads oder ein Schlagzeug-Set des AF GMSynth (bei ihm
    /// entscheidet der gewählte Klang, nicht das Instrument).
    /// </summary>
    public static bool IsDrumTrack(this TrackDefinition track)
    {
        ArgumentNullException.ThrowIfNull(track);
        return track.InstrumentKind.IsDrumKit()
            || (track.InstrumentKind == InstrumentKind.GmSynth && track.PresetIdentifier.StartsWith(GmDrumsPrefix, StringComparison.Ordinal));
    }

    /// <summary>
    /// Programm (0 … 127) und Bank einer AF-GMSynth-Spur aus ihrer Klang-Kennung („gm.Bank.Programm“ oder
    /// „gm.drums.Programm“); null, wenn die Spur kein AF GMSynth ist oder die Kennung nicht passt.
    /// </summary>
    public static (int Bank, int Program)? GmProgram(this TrackDefinition track)
    {
        ArgumentNullException.ThrowIfNull(track);
        string[] parts = track.PresetIdentifier.Split('.');
        if (track.InstrumentKind != InstrumentKind.GmSynth || parts.Length != 3 || parts[0] != "gm"
            || !int.TryParse(parts[2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int program) || program > 127)
        {
            return null;
        }

        int bank = int.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int parsed) ? Math.Min(parsed, 127) : 0;
        return (bank, program);
    }
}

/// <summary>Eine Instrumentenspur mit Kanalzug-Einstellungen und Clips.</summary>
public sealed class TrackDefinition
{
    /// <summary>Stabile Kennung.</summary>
    public Guid Identifier { get; set; } = Guid.NewGuid();

    /// <summary>Angezeigter Name.</summary>
    public string Name { get; set; } = "Track";

    /// <summary>Anteil der Spur im eigenen Kopfhörer-Mix (0 … 1, vor dem Fader).</summary>
    public double CueLevel { get; set; } = 1.0;

    /// <summary>Vom Begleitmusiker erzeugt: Rolle („drums“, „bass“, „keys“, „pad“); leer = eigene Spur.</summary>
    public string AccompanistPart { get; set; } = string.Empty;

    /// <summary>Spurfarbe als Token-Name des Design-Systems.</summary>
    public string ColorToken { get; set; } = "track-blue";

    /// <summary>Klangerzeuger.</summary>
    public InstrumentKind InstrumentKind { get; set; } = InstrumentKind.MonoSynth;

    /// <summary>Kennung des geladenen Presets.</summary>
    public string PresetIdentifier { get; set; } = string.Empty;

    /// <summary>Eigene Klangdaten des Instruments, Base64 (z. B. eine aus .syx geladene DX7-Voice); leer = Preset.</summary>
    public string InstrumentData { get; set; } = string.Empty;

    /// <summary>Sound-Datei des Samplers (.sf2, .sfz, .wav); leer = keine.</summary>
    public string SoundFilePath { get; set; } = string.Empty;

    /// <summary>Gewählter Klang in der Sound-Datei (SF2-Preset).</summary>
    public int SoundFilePresetIndex { get; set; }

    /// <summary>Insert-Effekte in Signalreihenfolge.</summary>
    public List<EffectDefinition> Effects { get; set; } = [];

    /// <summary>Send-Pegel je Return-Bus (0 bis 1, nach dem Fader).</summary>
    public List<double> SendLevels { get; set; } = [];

    /// <summary>Arpeggiator vor dem Instrument.</summary>
    public ArpeggiatorDefinition Arpeggiator { get; set; } = new();

    /// <summary>
    /// Muster, das AF Rondo auf dieser Spur mit den gehaltenen Tasten spielt; null = Tasten spielen direkt.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RondoPattern? LiveRondo { get; set; }

    /// <summary>Stimme für Vocoder und Mitsingen (AF Mono, AF Poly, AF Rack); null = der mitgelieferte Satz.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public VoiceSourceDefinition? VoiceSource { get; set; }

    /// <summary>Schnellregler des Instruments (Kennung → Wert), angewendet auf das Preset. Leer = Preset unverändert.</summary>
    public Dictionary<string, double> InstrumentMacros { get; set; } = [];

    /// <summary>Instrument-Plugin: Parameter, die als Regler auf der Karte stehen (angeheftet).</summary>
    public List<string> PinnedPluginParameters { get; set; } = [];

    /// <summary>
    /// Morph-Ecken beim Presetwechsel behalten: Ein neues Preset ersetzt dann nur den Grundklang; Pad-Modus, Ecken und
    /// Pad-Lage bleiben (Instrumente mit X/Y-Pad). Einstellung der Spur, nicht des Klangs.
    /// </summary>
    public bool KeepsMorphCorners { get; set; }

    /// <summary>Instrument-Fenster dieser Spur: offen, Lage und Größe, Platz der Plugin-Oberfläche.</summary>
    public InstrumentEditorWindowState InstrumentEditor { get; set; } = new();

    /// <summary>Aufnahmebereit: Live-Eingaben und Aufnahmen gehen an alle bereiten Spuren.</summary>
    public bool IsRecordArmed { get; set; }

    /// <summary>MIDI-Eingang dieser Spur (Gerätename); leer = alle Eingänge.</summary>
    public string MidiInputDevice { get; set; } = string.Empty;

    /// <summary>MIDI-Ausgang, auf dem diese Spur mitspielt (Name des Anschlusses); leer = keiner.</summary>
    public string MidiOutputDevice { get; set; } = string.Empty;

    /// <summary>Kanal des MIDI-Ausgangs 0 bis 15.</summary>
    public int MidiOutputChannel { get; set; }

    /// <summary>Erster Eingangskanal des Audio-Interfaces (Audiospuren); −1 = keiner.</summary>
    public int AudioInputChannel { get; set; }

    /// <summary>
    /// Audiospur als Kanal eines Instrument-Busses (AF Pads): „{Spur-Kennung}/{Bus 1–4}“. Die Spur spielt dann den Bus
    /// statt eines Eingangs; leer = normale Audiospur.
    /// </summary>
    public string InstrumentBusSource { get; set; } = string.Empty;

    /// <summary>Stereo-Eingang (zwei Kanäle ab <see cref="AudioInputChannel"/>), sonst Mono.</summary>
    public bool IsAudioInputStereo { get; set; }

    /// <summary>Mithören beim Aufnehmen (der Eingang ist im Kanal zu hören, solange die Spur aufnahmebereit ist).</summary>
    public bool IsInputMonitoringEnabled { get; set; } = true;

    /// <summary>Aufnahmequelle der Audiospur (Fenster „Aufnahme“); ältere Projekte: das Interface.</summary>
    public RecordingSourceDefinition RecordingSource { get; set; } = new();

    /// <summary>Belegte Plätze im Clip-Launcher.</summary>
    public List<LauncherSlotDefinition> LauncherSlots { get; set; } = [];

    /// <summary>Send-Pegel für einen Bus (fehlende Einträge = 0).</summary>
    public double SendLevel(int busIndex) => busIndex < SendLevels.Count ? SendLevels[busIndex] : 0.0;

    /// <summary>Setzt einen Send-Pegel und legt fehlende Einträge an.</summary>
    public void SetSendLevel(int busIndex, double level)
    {
        while (SendLevels.Count <= busIndex)
        {
            SendLevels.Add(0.0);
        }

        SendLevels[busIndex] = Math.Clamp(level, 0.0, 1.0);
    }

    /// <summary>Lautstärke in dB.</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Panorama −1 (links) bis +1 (rechts).</summary>
    public double Pan { get; set; }

    /// <summary>Stummgeschaltet.</summary>
    public bool IsMuted { get; set; }

    /// <summary>Solo: Ist mindestens eine Spur solo, sind alle anderen nicht zu hören.</summary>
    public bool IsSoloed { get; set; }

    /// <summary>MIDI-Clips auf dieser Spur.</summary>
    public List<MidiClipDefinition> Clips { get; set; } = [];

    /// <summary>Ziel des Ausgangs: Gruppenbus (Kennung) oder <see cref="Guid.Empty"/> für den Master.</summary>
    public Guid OutputBusIdentifier { get; set; }

    /// <summary>VCA-Gruppe (Kennung) oder <see cref="Guid.Empty"/> für keine.</summary>
    public Guid VcaGroupIdentifier { get; set; }

    /// <summary>MIDI-Effekte vor dem Instrument (Transponieren, Akkord, Skala, Anschlag).</summary>
    public MidiEffectsDefinition MidiEffects { get; set; } = new();

    /// <summary>Humanizer: kleine zufällige Abweichungen in Zeit, Anschlag und Länge.</summary>
    public HumanizerDefinition Humanizer { get; set; } = new();

    /// <summary>Groove: Swing und Betonung nach einer Vorlage.</summary>
    public GrooveDefinition Groove { get; set; } = new();

    /// <summary>Automation des Kanals.</summary>
    public List<AutomationLaneDefinition> AutomationLanes { get; set; } = [];

    /// <summary>Modulatoren (LFO) des Kanals.</summary>
    public List<ModulatorDefinition> Modulators { get; set; } = [];
}

/// <summary>Ein Clip auf der Zeitleiste: Noten (MIDI) oder Audio (<see cref="Audio"/>).</summary>
public sealed class MidiClipDefinition
{
    /// <summary>Angezeigter Name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Beginn auf der Zeitleiste in Schlägen.</summary>
    public double StartBeat { get; set; }

    /// <summary>Länge in Schlägen.</summary>
    public double LengthBeats { get; set; }

    /// <summary>Noten, Startzeiten relativ zum Clip-Anfang.</summary>
    public List<NoteDefinition> Notes { get; set; } = [];

    /// <summary>Verläufe von Reglern, die für alle Noten gelten (Tonhöhenrad, Modulationsrad, Pedale …); null = keine.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<ClipControllerPoint>? Controllers { get; set; }

    /// <summary>System-Exclusive-Nachrichten, die beim Abspielen an den MIDI-Ausgang der Spur gehen; null = keine.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<ClipSystemExclusive>? SystemExclusives { get; set; }

    /// <summary>Audio-Inhalt; gesetzt bei Audio-Clips (dann ohne Noten), sonst null.</summary>
    public AudioClipContent? Audio { get; set; }

    /// <summary>
    /// Muster des Sequenzers AF Rondo; null bei normalen Noten-Clips. Die <see cref="Notes"/> eines Rondo-Clips rechnet
    /// AF.MIXER aus dem Muster.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RondoContent? Rondo { get; set; }

    /// <summary>True für Clips von AF Rondo.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsRondo => Rondo is not null;

    /// <summary>
    /// Drum-Spuren mit eigener Länge (Drum-Editor); null = alle Spuren sind so lang wie der Clip. Ihre Wiederholungen stehen
    /// fertig in <see cref="Notes"/>.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<DrumLanePattern>? DrumLanes { get; set; }

    /// <summary>Eigenes Raster, eigener Swing und Sperre einzelner Zeilen (Drum-Editor); null = keine.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DrumRowSettings[]? DrumRows { get; set; }

    /// <summary>
    /// Swing in Prozent (50 = gerade, 66,7 = Triolen-Gefühl, höchstens 75): verschiebt beim Abspielen die Noten auf den
    /// geraden Sechzehnteln dazwischen nach hinten. Die gespeicherten Noten bleiben unverändert.
    /// </summary>
    public double SwingPercent { get; set; } = NoteTiming.StraightSwingPercent;

    /// <summary>Notennummern, die nur im Drum-Editor solo geschaltet sind (nicht gespeichert, nicht rückgängig).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public HashSet<int> SoloNoteNumbers { get; set; } = [];

    /// <summary>
    /// Schläge zur Probe (leuchtende Felder im Drum-Editor): klingen in der Wiedergabe mit, gehören aber nicht zum Clip –
    /// nicht gespeichert, nicht kopiert, nicht rückgängig. Immer als Ganzes ersetzen, der Audio-Thread liest mit.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public NoteDefinition[]? TrialNotes { get; set; }

    /// <summary>True für Audio-Clips.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsAudio => Audio is not null;

    /// <summary>Tiefe Kopie (für Rückgängig und Duplizieren).</summary>
    public MidiClipDefinition Clone() => new()
    {
        Name = Name,
        StartBeat = StartBeat,
        LengthBeats = LengthBeats,
        Notes = [.. Notes.Select(note => note.Clone())],
        Controllers = Controllers is null ? null : [.. Controllers],
        SystemExclusives = SystemExclusives is null ? null : [.. SystemExclusives],
        Audio = Audio?.Clone(),
        Rondo = Rondo?.Clone(),
        DrumLanes = DrumLanes is null ? null : [.. DrumLanes.Select(lane => lane.Clone())],
        DrumRows = DrumRows,
        SwingPercent = SwingPercent,
        SoloNoteNumbers = [.. SoloNoteNumbers],
    };
}

/// <summary>Spielweise eines Schlags (AF Pads).</summary>
public enum NoteArticulation
{
    /// <summary>Ein Schlag.</summary>
    None,

    /// <summary>Flam: ein leiser Vorschlag, dann der Schlag.</summary>
    Flam,

    /// <summary>Drag: zwei schnelle leise Vorschläge, dann der Schlag.</summary>
    Drag,
}

/// <summary>
/// Parameter-Locks eines Schlags wie bei Elektron: Tonhöhe, Filter, Start und Länge gelten nur für diesen Schlag,
/// dazu eine Spielweise. Nicht gesetzte Werte bleiben beim Klang des Pads.
/// </summary>
public sealed class NoteParameterLocks
{
    /// <summary>Tonhöhe in Halbtönen −24 … +24 (zusätzlich zum Pad).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? Pitch { get; set; }

    /// <summary>Filter in Oktaven −4 … +4 (verschiebt die Grenzfrequenz des Pads).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? Filter { get; set; }

    /// <summary>Start als Anteil des Ausschnitts 0 … 0,95.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? Start { get; set; }

    /// <summary>Länge als Anteil des Ausschnitts 0,02 … 1.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? Length { get; set; }

    /// <summary>Spielweise.</summary>
    public NoteArticulation Articulation { get; set; }

    /// <summary>Nichts gesetzt.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Pitch is null && Filter is null && Start is null && Length is null && Articulation == NoteArticulation.None;

    /// <summary>Kopie.</summary>
    public NoteParameterLocks Clone() => (NoteParameterLocks)MemberwiseClone();
}

/// <summary>Eine Note innerhalb eines Clips.</summary>
public sealed class NoteDefinition
{
    /// <summary>Beginn relativ zum Clip in Schlägen.</summary>
    public double StartBeat { get; set; }

    /// <summary>Dauer in Schlägen.</summary>
    public double LengthBeats { get; set; }

    /// <summary>MIDI-Notennummer 0 bis 127.</summary>
    public int NoteNumber { get; set; }

    /// <summary>Anschlagstärke 0 bis 1.</summary>
    public double Velocity { get; set; } = 0.8;

    /// <summary>Wahrscheinlichkeit 0 bis 1, mit der die Note erklingt (1 = immer). Gleiche Stelle im Song = gleiches Ergebnis.</summary>
    public double Probability { get; set; } = 1.0;

    /// <summary>Wirbel: Die Note wird in so viele gleich lange Schläge geteilt (1 = kein Wirbel, höchstens 4).</summary>
    public int Repeats { get; set; } = 1;

    /// <summary>Stereoposition dieses Schlags −1 (links) … +1 (rechts), zusätzlich zum Panorama des Sounds (Drum-Editor).</summary>
    public double Pan { get; set; }

    /// <summary>Stumm geschaltet (bleibt sichtbar, erklingt nicht).</summary>
    public bool IsMuted { get; set; }

    /// <summary>Parameter-Locks dieses Schlags (AF Pads, Drum-Editor); null = keine.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NoteParameterLocks? Locks { get; set; }

    /// <summary>Gleitet zur nächsten Note (Spielplatz): Die Note hält bis in die nächste hinein, Mono-Synths gleiten.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Glides { get; set; }

    /// <summary>In welchen Durchläufen einer Drum-Spur mit eigener Länge der Schlag erklingt; null = in jedem.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DrumPassCondition? PassCondition { get; set; }

    /// <summary>Loslass-Anschlag 0 bis 1; null = ohne Angabe.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? ReleaseVelocity { get; set; }

    /// <summary>Ausdruck nur dieser Note im Verlauf (MIDI 2.0, MPE): Tonhöhe, Druck, Klangfarbe …; null = keiner.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<NoteExpressionPoint>? Expression { get; set; }

    /// <summary>Kopie der Note.</summary>
    public NoteDefinition Clone()
    {
        NoteDefinition copy = new();
        copy.CopyValuesFrom(this);
        return copy;
    }

    /// <summary>Übernimmt alle Werte einer anderen Note.</summary>
    public void CopyValuesFrom(NoteDefinition source)
    {
        ArgumentNullException.ThrowIfNull(source);
        StartBeat = source.StartBeat;
        LengthBeats = source.LengthBeats;
        NoteNumber = source.NoteNumber;
        Velocity = source.Velocity;
        Probability = source.Probability;
        Repeats = source.Repeats;
        Pan = source.Pan;
        IsMuted = source.IsMuted;
        Locks = source.Locks?.Clone();
        Glides = source.Glides;
        PassCondition = source.PassCondition;
        ReleaseVelocity = source.ReleaseVelocity;
        Expression = source.Expression is null ? null : [.. source.Expression];
    }

    /// <summary>Ende relativ zum Clip in Schlägen.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double EndBeat => StartBeat + LengthBeats;
}

/// <summary>Ein Effekt in einer Kette: Art, Umgehen und Parameterwerte nach Bezeichner.</summary>
public sealed class EffectDefinition
{
    /// <summary>Kennung (Ziel für Automation und Modulation).</summary>
    public Guid Identifier { get; set; } = Guid.NewGuid();

    /// <summary>Sidechain-Quelle (Spur-Kennung) für Kompressoren; <see cref="Guid.Empty"/> = eigenes Signal.</summary>
    public Guid SidechainSourceIdentifier { get; set; }

    /// <summary>Sidechain vor dem Fader abgreifen (sonst danach).</summary>
    public bool IsSidechainPreFader { get; set; } = true;

    /// <summary>Filter des Sidechain-Signals.</summary>
    public SidechainFilter SidechainFilter { get; set; }

    /// <summary>Stimme eines Vocoder-Effekts; null = der mitgelieferte Satz.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public VoiceSourceDefinition? VoiceSource { get; set; }

    /// <summary>Effektart (z. B. „reverb“, „eq“).</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Umgangen.</summary>
    public bool IsBypassed { get; set; }

    /// <summary>Parameterwerte; nicht enthaltene behalten ihren Standard.</summary>
    public Dictionary<string, double> Parameters { get; set; } = [];

    /// <summary>Zustand eines Plugins (Base64, vom Plugin selbst geschrieben); leer bei eingebauten Effekten.</summary>
    public string PluginState { get; set; } = string.Empty;

    /// <summary>Effekt-Plugin: Parameter, die als Regler auf der Karte stehen (angeheftet).</summary>
    public List<string> PinnedPluginParameters { get; set; } = [];

    /// <summary>Tiefe Kopie.</summary>
    public EffectDefinition Clone() => new()
    {
        Identifier = Identifier,
        Kind = Kind,
        IsBypassed = IsBypassed,
        Parameters = new Dictionary<string, double>(Parameters),
        PluginState = PluginState,
        PinnedPluginParameters = [.. PinnedPluginParameters],
        SidechainSourceIdentifier = SidechainSourceIdentifier,
        IsSidechainPreFader = IsSidechainPreFader,
        SidechainFilter = SidechainFilter,
        VoiceSource = VoiceSource?.Clone(),
    };
}

/// <summary>MIDI-Effekte einer Spur (vor Arpeggiator und Instrument).</summary>
public sealed class MidiEffectsDefinition
{
    /// <summary>Ein.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Transponieren in Halbtönen (−24 … +24).</summary>
    public int TransposeSemitones { get; set; }

    /// <summary>Akkord: 0 aus, 1 Dur, 2 Moll, 3 Power, 4 Oktave, 5 sus4, 6 Dreiklang der Tonart, 7 Vierklang der Tonart.</summary>
    public int ChordMode { get; set; }

    /// <summary>Noten auf die Tonart des Projekts einrasten.</summary>
    public bool IsScaleLocked { get; set; }

    /// <summary>Anschlagkurve −1 (weicher) … +1 (härter).</summary>
    public double VelocityCurve { get; set; }

    /// <summary>Zufällige Anschlag-Abweichung 0 … 1.</summary>
    public double VelocityRandom { get; set; }

    /// <summary>Kleinster Anschlag 0 … 1.</summary>
    public double VelocityMinimum { get; set; }

    /// <summary>Größter Anschlag 0 … 1.</summary>
    public double VelocityMaximum { get; set; } = 1.0;

    /// <summary>Akkord anschlagen (Strumming): Abstand zwischen den Tönen in Millisekunden, 0 … 120 (0 = gleichzeitig).</summary>
    public double StrumMilliseconds { get; set; }

    /// <summary>Richtung des Anschlags: 0 aufwärts, 1 abwärts, 2 abwechselnd.</summary>
    public int StrumDirection { get; set; }

    /// <summary>Kopie.</summary>
    public MidiEffectsDefinition Clone() => (MidiEffectsDefinition)MemberwiseClone();
}

/// <summary>Humanizer einer Spur: macht starr gesetzte Noten lebendiger.</summary>
public sealed class HumanizerDefinition
{
    /// <summary>Ein.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Größte zufällige Verspätung in Millisekunden, 0 … 50.</summary>
    public double TimingMilliseconds { get; set; } = 12.0;

    /// <summary>Zufällige Anschlag-Abweichung 0 … 1.</summary>
    public double Velocity { get; set; } = 0.35;

    /// <summary>Zufällig längere Töne 0 … 1.</summary>
    public double Length { get; set; } = 0.2;

    /// <summary>Kopie.</summary>
    public HumanizerDefinition Clone() => (HumanizerDefinition)MemberwiseClone();
}

/// <summary>Groove einer Spur: Swing und Betonung nach einer Vorlage.</summary>
public sealed class GrooveDefinition
{
    /// <summary>Ein.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Vorlage: 0 Achtel-Swing, 1 Sechzehntel-Swing, 2 Shuffle, 3 zurückgelehnt, 4 Funk, 5 Backbeat.</summary>
    public int Template { get; set; }

    /// <summary>Stärke des Verschiebens 0 … 1.</summary>
    public double Amount { get; set; } = 0.5;

    /// <summary>Stärke der Betonung 0 … 1.</summary>
    public double Accent { get; set; } = 0.5;

    /// <summary>Kopie.</summary>
    public GrooveDefinition Clone() => (GrooveDefinition)MemberwiseClone();
}

/// <summary>Einstellungen des Arpeggiators einer Spur.</summary>
public sealed class ArpeggiatorDefinition
{
    /// <summary>Ein.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Reihenfolge (0 = auf, 1 = ab, 2 = auf/ab, 3 = Zufall, 4 = wie gespielt).</summary>
    public int Mode { get; set; }

    /// <summary>Notenwert (Index der Notenwert-Liste; 2 = Sechzehntel).</summary>
    public int RateIndex { get; set; } = 2;

    /// <summary>Oktavumfang 1 bis 4.</summary>
    public int Octaves { get; set; } = 1;

    /// <summary>Tonlänge relativ zum Schritt.</summary>
    public double Gate { get; set; } = 0.7;

    /// <summary>Kopie.</summary>
    public ArpeggiatorDefinition Clone() => (ArpeggiatorDefinition)MemberwiseClone();
}

/// <summary>Ein Return-Bus (Effekt-Rückweg, z. B. gemeinsamer Hall), gespeist über die Sends der Spuren.</summary>
public sealed class ReturnBusDefinition
{
    /// <summary>Automation des Busses.</summary>
    public List<AutomationLaneDefinition> AutomationLanes { get; set; } = [];

    /// <summary>Name („Hall“, „Echo“).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Lautstärke in dB.</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Stumm.</summary>
    public bool IsMuted { get; set; }

    /// <summary>Effekte des Busses.</summary>
    public List<EffectDefinition> Effects { get; set; } = [];
}

/// <summary>Gespeicherter Stand des Mixes: Lautstärke, Panorama, Stumm und Sends je Spur sowie Master und Busse.</summary>
public sealed class MixSnapshotDefinition
{
    /// <summary>Name („A“, „B“).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gemessene integrierte Lautheit beim Speichern (für den Lautheitsangleich).</summary>
    public double IntegratedLufs { get; set; } = -70.0;

    /// <summary>Master-Lautstärke in dB.</summary>
    public double MasterVolumeDecibels { get; set; }

    /// <summary>Kanalwerte der Spuren in Projekt-Reihenfolge.</summary>
    public List<MixSnapshotChannel> Tracks { get; set; } = [];

    /// <summary>Kanalwerte der Return-Busse.</summary>
    public List<MixSnapshotChannel> ReturnBuses { get; set; } = [];
}

/// <summary>Kanalwerte eines Schnappschusses.</summary>
public sealed class MixSnapshotChannel
{
    /// <summary>Lautstärke in dB.</summary>
    public double VolumeDecibels { get; set; }

    /// <summary>Panorama −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Stumm.</summary>
    public bool IsMuted { get; set; }

    /// <summary>Send-Pegel je Bus.</summary>
    public List<double> SendLevels { get; set; } = [];
}

/// <summary>Lernpfad und erledigte Schritte eines Projekts.</summary>
public sealed class LearningState
{
    /// <summary>Gewählter Lernpfad (Kennung); leer = keiner.</summary>
    public string ActivePath { get; set; } = string.Empty;

    /// <summary>Fortschritt: Pfad → erledigte Schritte (Kennungen).</summary>
    public Dictionary<string, List<string>> Progress { get; set; } = [];
}
