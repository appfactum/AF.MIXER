namespace AF.Mixer.Model;

/// <summary>
/// Zustand des Spielplatzes: Klangkörper mit ihren Schleifen-Fächern, Szenen, Energie und Akkordfolge. Tonart und
/// Tempo kommen aus dem Projekt. Wird mit dem Projekt gespeichert; die Ausgabe landet nur als Audio in Spuren.
/// </summary>
public sealed class PlaygroundDefinition
{
    /// <summary>Plätze im Schleifen-Fach eines Klangkörpers.</summary>
    public const int SlotCount = 8;

    /// <summary>Höchstens gleichzeitig laufende Plätze je Klangkörper.</summary>
    public const int MaximumActiveSlots = 3;

    /// <summary>Höchstzahl der Klangkörper.</summary>
    public const int MaximumBodies = 12;

    /// <summary>Klangkörper auf der Bühne.</summary>
    public List<PlaygroundBodyDefinition> Bodies { get; set; } = [];

    /// <summary>Szenen auf dem Szenen-Pfad.</summary>
    public List<PlaygroundSceneDefinition> Scenes { get; set; } = [];

    /// <summary>Laufende Szene (−1 = keine).</summary>
    public int CurrentSceneIndex { get; set; } = -1;

    /// <summary>Energie 0 … 1: schaltet Plätze nach ihrer Energiestufe dazu.</summary>
    public double Energy { get; set; } = 0.5;

    /// <summary>Takte, über die ein Szenenwechsel gleitet (0 = sofort am nächsten Takt).</summary>
    public int TransitionBars { get; set; } = 4;

    /// <summary>Wann ein Platz startet: nächster Takt, nach zwei Takten oder am Ende der laufenden Schleife.</summary>
    public PlaygroundLaunchMode LaunchMode { get; set; } = PlaygroundLaunchMode.NextBar;

    /// <summary>Akkordfolge als Stufen der Tonart (0 = I bzw. i), ein Akkord je Takt; leer = nur der Grundakkord.</summary>
    public List<int> ChordDegrees { get; set; } = [0, 5, 2, 6];

    /// <summary>Höhe des Bereichs Spielen · Loops · Sequenz in der Ansicht (Pixel).</summary>
    public double PanelHeight { get; set; } = 380.0;

    /// <summary>Breite des Loop-Browsers rechts in der Ansicht (Pixel).</summary>
    public double BrowserWidth { get; set; } = 300.0;

    /// <summary>Gewählter Klangkörper (Bereich unter der Bühne).</summary>
    public Guid SelectedBodyIdentifier { get; set; }

    /// <summary>Kopie (für Rückgängig).</summary>
    public PlaygroundDefinition Clone() => new()
    {
        Bodies = [.. Bodies.Select(body => body.Clone())],
        Scenes = [.. Scenes.Select(scene => scene.Clone())],
        CurrentSceneIndex = CurrentSceneIndex,
        Energy = Energy,
        TransitionBars = TransitionBars,
        LaunchMode = LaunchMode,
        ChordDegrees = [.. ChordDegrees],
        SelectedBodyIdentifier = SelectedBodyIdentifier,
        PanelHeight = PanelHeight,
        BrowserWidth = BrowserWidth,
    };
}

/// <summary>Wann ein Platz oder eine Szene einsetzt.</summary>
public enum PlaygroundLaunchMode
{
    /// <summary>Am nächsten Taktanfang.</summary>
    NextBar,

    /// <summary>Am Anfang des übernächsten Taktes.</summary>
    TwoBars,

    /// <summary>Am Ende der längsten laufenden Schleife des Klangkörpers.</summary>
    LoopEnd,
}

/// <summary>
/// Ein Klangkörper: ein Instrument von AF.MIXER mit Platz auf der Bühne und einem Schleifen-Fach. Mit
/// <see cref="InstrumentKind.Audio"/> ist es ein Audio-Körper: seine Plätze halten Audio-Loops statt Noten.
/// </summary>
public sealed class PlaygroundBodyDefinition
{
    /// <summary>Kennung (auch Aufnahmequelle einer Einzelspur).</summary>
    public Guid Identifier { get; set; } = Guid.NewGuid();

    /// <summary>Name auf der Bühne.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Instrument.</summary>
    public InstrumentKind InstrumentKind { get; set; } = InstrumentKind.Keys;

    /// <summary>Preset des Instruments.</summary>
    public string PresetIdentifier { get; set; } = string.Empty;

    /// <summary>Eigene Klangdaten (wie <see cref="TrackDefinition.InstrumentData"/>); leer = Preset.</summary>
    public string InstrumentData { get; set; } = string.Empty;

    /// <summary>Spurfarbe (Design-Token).</summary>
    public string ColorToken { get; set; } = "track-blue";

    /// <summary>Stereo-Position −1 (links) … +1 (rechts) = waagerechte Lage auf der Bühne.</summary>
    public double Pan { get; set; }

    /// <summary>Tiefe 0 (vorne, präsent) … 1 (hinten: leiser, dunkler) = senkrechte Lage auf der Bühne.</summary>
    public double Depth { get; set; } = 0.3;

    /// <summary>Lautstärke 0 … 1 (Größe des Körpers).</summary>
    public double Volume { get; set; } = 0.8;

    /// <summary>
    /// Instrument gestartet (Kern ■). Gestoppt klingt nichts, die Auswahl der Plätze bleibt erhalten; Start und Stopp
    /// greifen am nächsten Takt.
    /// </summary>
    public bool IsRunning { get; set; } = true;

    /// <summary>Die acht Plätze des Schleifen-Fachs (leere Plätze haben keine Noten).</summary>
    public List<PlaygroundSlotDefinition> Slots { get; set; } = [];

    /// <summary>Füllt das Fach auf <see cref="PlaygroundDefinition.SlotCount"/> Plätze auf.</summary>
    public void EnsureSlots()
    {
        while (Slots.Count < PlaygroundDefinition.SlotCount)
        {
            Slots.Add(new PlaygroundSlotDefinition());
        }

        if (Slots.Count > PlaygroundDefinition.SlotCount)
        {
            Slots.RemoveRange(PlaygroundDefinition.SlotCount, Slots.Count - PlaygroundDefinition.SlotCount);
        }
    }

    /// <summary>True für einen Audio-Körper (Plätze mit Audio-Loops, kein Instrument).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsAudio => InstrumentKind == InstrumentKind.Audio;

    /// <summary>Schwelle der Mikrofon-Aufnahme in dBFS (Audio-Körper): darunter gilt ein Takt als nicht gespielt.</summary>
    public double InputThresholdDecibels { get; set; } = -40.0;

    /// <summary>Spurdefinition, mit der das Instrument erzeugt wird (Instrument, Preset, Klangdaten).</summary>
    public TrackDefinition ToSoundDefinition() => new()
    {
        Identifier = Identifier,
        Name = Name,
        InstrumentKind = InstrumentKind,
        PresetIdentifier = PresetIdentifier,
        InstrumentData = InstrumentData,
        ColorToken = ColorToken,
    };

    /// <summary>Kopie.</summary>
    public PlaygroundBodyDefinition Clone() => new()
    {
        Identifier = Identifier,
        Name = Name,
        InstrumentKind = InstrumentKind,
        PresetIdentifier = PresetIdentifier,
        InstrumentData = InstrumentData,
        ColorToken = ColorToken,
        Pan = Pan,
        Depth = Depth,
        Volume = Volume,
        IsRunning = IsRunning,
        InputThresholdDecibels = InputThresholdDecibels,
        Slots = [.. Slots.Select(slot => slot.Clone())],
    };
}

/// <summary>Ein Platz im Schleifen-Fach: eine Schleife aus Noten oder (Audio-Körper) ein Audio-Loop, 1 … 8 Takte lang.</summary>
public sealed class PlaygroundSlotDefinition
{
    /// <summary>Name der Schleife.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Länge in Takten (4/4).</summary>
    public int Bars { get; set; } = 1;

    /// <summary>Noten ab Schleifenanfang in Schlägen; leer = leerer Platz.</summary>
    public List<NoteDefinition> Notes { get; set; } = [];

    /// <summary>Drum-Spuren mit eigener Länge (Drum-Editor); null = keine.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<DrumLanePattern>? DrumLanes { get; set; }

    /// <summary>Eigenes Raster, eigener Swing und Sperre einzelner Zeilen (Drum-Editor); null = keine.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DrumRowSettings[]? DrumRows { get; set; }

    /// <summary>Energiestufe 0 … 1: der Platz spielt in einer Szene erst ab dieser Energie.</summary>
    public double EnergyThreshold { get; set; }

    /// <summary>Herkunft (Anzeige): gefangen, Bibliothek, gezeichnet, Meine Schleifen, kopiert.</summary>
    public PlaygroundSlotSource Source { get; set; }

    /// <summary>Zeitpunkt der Herkunft (gefangen um …), lokale Zeit.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Vom Spieler eingeschaltet (spielt, sobald die Energie reicht).</summary>
    public bool IsActive { get; set; }

    /// <summary>Stumm (läuft mit, ohne zu klingen).</summary>
    public bool IsMuted { get; set; }

    /// <summary>Solo-Klänge aus dem Drum-Editor (nur zur Laufzeit, wird nicht gespeichert); leer = alle klingen.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public HashSet<int> SoloNoteNumbers { get; set; } = [];

    /// <summary>
    /// Schläge zur Probe (leuchtende Felder im Drum-Editor): klingen in der Wiedergabe mit, gehören aber nicht zur Schleife –
    /// nicht gespeichert, nicht kopiert, nicht rückgängig. Immer als Ganzes ersetzen, der Audio-Thread liest mit.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public NoteDefinition[]? TrialNotes { get; set; }

    /// <summary>Transponiert mit der Akkordfolge (nur für Instrumente mit Tonhöhe).</summary>
    public bool FollowsChords { get; set; }

    /// <summary>Swing der Sechzehntel 0 … 0,5 (0 = gerade).</summary>
    public double Swing { get; set; }

    /// <summary>Audiodatei des Audio-Loops (relativ zum Projektordner oder absolut); leer = kein Audio.</summary>
    public string AudioFilePath { get; set; } = string.Empty;

    /// <summary>Tempo, in dem die Audiodatei aufgenommen ist (BPM); daraus folgen Länge und Dehnung.</summary>
    public double SourceTempoBeatsPerMinute { get; set; }

    /// <summary>True, wenn das Tempo der Datei nur geschätzt ist (Hinweis auf der Platz-Karte).</summary>
    public bool IsTempoEstimated { get; set; }

    /// <summary>Grundton der Datei (0 = C … 11 = H), null = ohne Tonart (z. B. Schlagzeug).</summary>
    public int? SourceKeyRootPitchClass { get; set; }

    /// <summary>True, wenn die Datei in Moll ist.</summary>
    public bool SourceIsMinor { get; set; }

    /// <summary>Audio auf die Tonart des Spielplatzes transponieren (höchstens ±6 Halbtöne).</summary>
    public bool FollowsKey { get; set; }

    /// <summary>Beginn des Loops in der Datei, in Schlägen ab Dateianfang.</summary>
    public double StartOffsetBeats { get; set; }

    /// <summary>Pegel des Audio-Loops in dB (−24 … +12).</summary>
    public double GainDecibels { get; set; }

    /// <summary>Verfahren der Zeitdehnung.</summary>
    public AudioStretchMode StretchMode { get; set; }

    /// <summary>True, wenn die Länge in Takten nur gerundet ist (Datei passt nicht genau auf 1, 2, 4 oder 8 Takte).</summary>
    public bool IsLengthUncertain { get; set; }

    /// <summary>True, wenn der Platz einen Audio-Loop enthält.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsAudio => AudioFilePath.Length > 0;

    /// <summary>True, wenn der Platz eine Schleife enthält (Noten oder Audio).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasLoop => Notes.Count > 0 || AudioFilePath.Length > 0;

    /// <summary>Länge in Schlägen.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double LengthBeats => Math.Clamp(Bars, 1, 8) * 4.0;

    /// <summary>Kopie.</summary>
    public PlaygroundSlotDefinition Clone() => new()
    {
        Name = Name,
        Bars = Bars,
        Notes = [.. Notes.Select(note => note.Clone())],
        DrumLanes = DrumLanes is null ? null : [.. DrumLanes.Select(lane => lane.Clone())],
        DrumRows = DrumRows,
        EnergyThreshold = EnergyThreshold,
        Source = Source,
        CreatedAt = CreatedAt,
        IsActive = IsActive,
        IsMuted = IsMuted,
        FollowsChords = FollowsChords,
        Swing = Swing,
        AudioFilePath = AudioFilePath,
        SourceTempoBeatsPerMinute = SourceTempoBeatsPerMinute,
        IsTempoEstimated = IsTempoEstimated,
        SourceKeyRootPitchClass = SourceKeyRootPitchClass,
        SourceIsMinor = SourceIsMinor,
        FollowsKey = FollowsKey,
        StartOffsetBeats = StartOffsetBeats,
        GainDecibels = GainDecibels,
        StretchMode = StretchMode,
        IsLengthUncertain = IsLengthUncertain,
    };

    /// <summary>Leert den Platz (Noten und Audio), Einstellungen der Schleife zurück auf Anfang.</summary>
    public void ClearContent()
    {
        Notes = [];
        DrumLanes = null;
        DrumRows = null;
        AudioFilePath = string.Empty;
        SourceTempoBeatsPerMinute = 0;
        IsTempoEstimated = false;
        SourceKeyRootPitchClass = null;
        SourceIsMinor = false;
        FollowsKey = false;
        StartOffsetBeats = 0;
        GainDecibels = 0;
        StretchMode = AudioStretchMode.Automatic;
        IsLengthUncertain = false;
    }
}

/// <summary>Herkunft einer Schleife.</summary>
public enum PlaygroundSlotSource
{
    /// <summary>Leer.</summary>
    None,

    /// <summary>Im Play-Bereich eingespielt und gespeichert.</summary>
    Captured,

    /// <summary>Aus der Loop-Bibliothek.</summary>
    Library,

    /// <summary>Im Sequenz-Editor gezeichnet.</summary>
    Drawn,

    /// <summary>Aus „Meine Schleifen“.</summary>
    MyLoops,

    /// <summary>Von einem anderen Klangkörper kopiert.</summary>
    Copied,
}

/// <summary>Eine Szene: welche Plätze laufen, Energie und Lage der Klangkörper.</summary>
public sealed class PlaygroundSceneDefinition
{
    /// <summary>Name der Szene.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Eingeschaltete Plätze aller Klangkörper.</summary>
    public List<PlaygroundSceneSlot> ActiveSlots { get; set; } = [];

    /// <summary>Lage und Lautstärke der Klangkörper in dieser Szene.</summary>
    public List<PlaygroundScenePlacement> Placements { get; set; } = [];

    /// <summary>Energie der Szene.</summary>
    public double Energy { get; set; } = 0.5;

    /// <summary>Nach so vielen Takten automatisch zur nächsten Szene (0 = von Hand).</summary>
    public int AdvanceAfterBars { get; set; }

    /// <summary>Kopie.</summary>
    public PlaygroundSceneDefinition Clone() => new()
    {
        Name = Name,
        ActiveSlots = [.. ActiveSlots.Select(slot => slot with { })],
        Placements = [.. Placements.Select(placement => placement with { })],
        Energy = Energy,
        AdvanceAfterBars = AdvanceAfterBars,
    };
}

/// <summary>Ein eingeschalteter Platz in einer Szene.</summary>
/// <param name="BodyIdentifier">Klangkörper.</param>
/// <param name="SlotIndex">Platz 0 … 7.</param>
public sealed record PlaygroundSceneSlot(Guid BodyIdentifier, int SlotIndex);

/// <summary>Lage eines Klangkörpers in einer Szene.</summary>
/// <param name="BodyIdentifier">Klangkörper.</param>
/// <param name="Pan">Stereo-Position.</param>
/// <param name="Depth">Tiefe.</param>
/// <param name="Volume">Lautstärke.</param>
public sealed record PlaygroundScenePlacement(Guid BodyIdentifier, double Pan, double Depth, double Volume);
