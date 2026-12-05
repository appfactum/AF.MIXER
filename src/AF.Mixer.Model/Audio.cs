namespace AF.Mixer.Model;

/// <summary>
/// Eine Aufnahme (Take) eines Audio-Clips: Datei und Startpunkt darin. Mehrere Takes entstehen beim Aufnehmen in einer
/// Schleife; der Clip spielt den aktiven.
/// </summary>
public sealed class AudioTakeDefinition
{
    /// <summary>Name („Take 3“).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Datei (absolut oder relativ zum Projektordner).</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Startpunkt in der Datei in Sekunden (mehrere Takes einer Schleifenaufnahme teilen sich eine Datei).</summary>
    public double FileOffsetSeconds { get; set; }

    /// <summary>Bearbeitung mit einem ARA-Plugin (z. B. Melodyne); null ohne.</summary>
    public AraTakeEdit? Ara { get; set; }

    /// <summary>
    /// Datei, die erklingt: das Ergebnis der ARA-Bearbeitung, wenn es eines gibt und die Datei vorhanden ist, sonst
    /// die Aufnahme selbst. Das Ergebnis ist genauso lang wie die Aufnahme – alle Zeitangaben gelten für beide.
    /// </summary>
    /// <param name="resolve">Macht aus einem gespeicherten Pfad einen absoluten.</param>
    public string PlaybackPath(Func<string, string> resolve)
    {
        ArgumentNullException.ThrowIfNull(resolve);
        if (Ara is { RenderedFilePath.Length: > 0 } ara)
        {
            string rendered = resolve(ara.RenderedFilePath);
            if (File.Exists(rendered))
            {
                return rendered;
            }
        }

        return FilePath.Length == 0 ? string.Empty : resolve(FilePath);
    }

    /// <summary>Kopie.</summary>
    public AudioTakeDefinition Clone() => new() { Name = Name, FilePath = FilePath, FileOffsetSeconds = FileOffsetSeconds, Ara = Ara?.Clone() };
}

/// <summary>
/// Bearbeitung einer Aufnahme mit einem ARA-Plugin: welches Plugin, sein gespeicherter Stand und die Datei mit dem
/// gerechneten Ergebnis. Die Aufnahme selbst bleibt unverändert.
/// </summary>
public sealed class AraTakeEdit
{
    /// <summary>Schlüssel des Plugins („vst3:…“).</summary>
    public string PluginKey { get; set; } = string.Empty;

    /// <summary>Name des Plugins (zum Anzeigen, auch wenn es nicht installiert ist).</summary>
    public string PluginName { get; set; } = string.Empty;

    /// <summary>Bleibende Kennung der Aufnahme gegenüber dem Plugin.</summary>
    public string SourceKey { get; set; } = string.Empty;

    /// <summary>Kennung des Archiv-Formats des Plugins.</summary>
    public string ArchiveId { get; set; } = string.Empty;

    /// <summary>Stand der Bearbeitung im Plugin (Base64); leer vor der ersten Änderung.</summary>
    public string Archive { get; set; } = string.Empty;

    /// <summary>Datei mit dem gerechneten Ergebnis; leer, solange nichts geändert wurde.</summary>
    public string RenderedFilePath { get; set; } = string.Empty;

    /// <summary>Kopie.</summary>
    public AraTakeEdit Clone() => new()
    {
        PluginKey = PluginKey, PluginName = PluginName, SourceKey = SourceKey, ArchiveId = ArchiveId, Archive = Archive, RenderedFilePath = RenderedFilePath,
    };
}

/// <summary>Verlauf einer Blende.</summary>
public enum FadeCurve
{
    /// <summary>Gerade (Pegel linear).</summary>
    Linear,

    /// <summary>Gleiche Leistung (Sinus): kein Lautstärkeloch bei Überblendungen.</summary>
    EqualPower,

    /// <summary>S-Kurve: beginnt und endet weich; die Summe beider Seiten einer Überblendung bleibt 1.</summary>
    SCurve,
}

/// <summary>Ein Bereich eines Comps: ab dieser Stelle spielt der genannte Take.</summary>
public sealed class AudioCompSegment
{
    /// <summary>Beginn relativ zum Clipanfang in Schlägen.</summary>
    public double StartBeat { get; set; }

    /// <summary>Take, der in diesem Bereich spielt.</summary>
    public int TakeIndex { get; set; }

    /// <summary>Kopie.</summary>
    public AudioCompSegment Clone() => new() { StartBeat = StartBeat, TakeIndex = TakeIndex };
}

/// <summary>Art der Zeitdehnung eines Audio-Clips.</summary>
public enum AudioStretchMode
{
    /// <summary>Ausgewogen – passt für das meiste Material.</summary>
    Automatic,

    /// <summary>Rhythmisch: kurze Fenster, Anschläge bleiben knackig (Schlagzeug, Percussion).</summary>
    Rhythmic,

    /// <summary>Tonal: lange Fenster, gehaltene Töne bleiben ruhig (Gesang, Flächen, Bass).</summary>
    Tonal,

    /// <summary>Wie Tonband: Die Tonhöhe folgt der Geschwindigkeit, dafür ohne Dehn-Artefakte.</summary>
    Repitch,
}

/// <summary>Art einer Reparatur im Audio-Editor.</summary>
public enum AudioRepairKind
{
    /// <summary>Einen Bereich im Spektrum (Zeit × Frequenz) abschwächen.</summary>
    Attenuate,

    /// <summary>Knackser entfernen.</summary>
    Declick,

    /// <summary>Übersteuerung (abgeschnittene Spitzen) wiederherstellen.</summary>
    Declip,

    /// <summary>Rauschen mindern.</summary>
    Denoise,
}

/// <summary>Eine Reparatur an einem Abschnitt der Datei eines Takes.</summary>
public sealed class AudioRepair
{
    /// <summary>Take, zu dessen Datei der Abschnitt gehört.</summary>
    public int TakeIndex { get; set; }

    /// <summary>Art.</summary>
    public AudioRepairKind Kind { get; set; }

    /// <summary>Beginn in Sekunden ab Anfang der Datei.</summary>
    public double StartSeconds { get; set; }

    /// <summary>Ende in Sekunden ab Anfang der Datei.</summary>
    public double EndSeconds { get; set; }

    /// <summary>Untere Frequenz (nur Abschwächen); 0 = von ganz unten.</summary>
    public double LowHertz { get; set; }

    /// <summary>Obere Frequenz (nur Abschwächen); 0 = bis ganz oben.</summary>
    public double HighHertz { get; set; }

    /// <summary>Abschwächen: Änderung in dB (negativ). Sonst: Stärke 0 … 1.</summary>
    public double Amount { get; set; }

    /// <summary>
    /// Abschwächen mit dem Pinsel: die gemalte Spur als Punkte aus Zeit und Frequenz. Leer = Rahmen
    /// (<see cref="LowHertz"/> … <see cref="HighHertz"/> über die ganze Dauer).
    /// </summary>
    public List<AudioBrushPoint> Stroke { get; set; } = [];

    /// <summary>Pinsel: halbe Breite in der Zeit (Sekunden).</summary>
    public double BrushSeconds { get; set; }

    /// <summary>Pinsel: halbe Höhe in der Tonhöhe (Oktaven).</summary>
    public double BrushOctaves { get; set; }

    /// <summary>Kopie.</summary>
    public AudioRepair Clone() => new()
    {
        TakeIndex = TakeIndex, Kind = Kind, StartSeconds = StartSeconds, EndSeconds = EndSeconds, LowHertz = LowHertz, HighHertz = HighHertz, Amount = Amount,
        Stroke = [.. Stroke.Select(point => new AudioBrushPoint { Seconds = point.Seconds, Hertz = point.Hertz })],
        BrushSeconds = BrushSeconds, BrushOctaves = BrushOctaves,
    };
}

/// <summary>Ein Punkt einer mit dem Pinsel gemalten Spur im Spektrum.</summary>
public sealed class AudioBrushPoint
{
    /// <summary>Zeit in Sekunden ab Anfang der Datei.</summary>
    public double Seconds { get; set; }

    /// <summary>Frequenz in Hertz.</summary>
    public double Hertz { get; set; }
}

/// <summary>Tonhöhenkorrektur eines Tons: ein Abschnitt der Datei eines Takes wird in der Tonhöhe verschoben.</summary>
public sealed class PitchEdit
{
    /// <summary>Take, zu dessen Datei der Abschnitt gehört.</summary>
    public int TakeIndex { get; set; }

    /// <summary>Beginn des Tons in Sekunden ab Anfang der Datei.</summary>
    public double StartSeconds { get; set; }

    /// <summary>Ende des Tons in Sekunden ab Anfang der Datei.</summary>
    public double EndSeconds { get; set; }

    /// <summary>Verschiebung in Halbtönen (0,01 = 1 Cent).</summary>
    public double ShiftSemitones { get; set; }

    /// <summary>Kopie.</summary>
    public PitchEdit Clone() => new() { TakeIndex = TakeIndex, StartSeconds = StartSeconds, EndSeconds = EndSeconds, ShiftSemitones = ShiftSemitones };
}

/// <summary>Warp-Marker: eine Stelle im Audio (Sekunden ab Clip-Beginn in der Quelle) liegt auf einem Schlag des Clips.</summary>
public sealed class WarpMarker
{
    /// <summary>Stelle in der Quelle in Sekunden (ab dem Beginn des Clips in der Quelle).</summary>
    public double SourceSeconds { get; set; }

    /// <summary>Schlag relativ zum Clipanfang.</summary>
    public double Beat { get; set; }

    /// <summary>Kopie.</summary>
    public WarpMarker Clone() => new() { SourceSeconds = SourceSeconds, Beat = Beat };
}

/// <summary>Audio-Inhalt eines Clips (Aufnahme, Loop, Datei): Takes, Clip-Lautstärke, Blenden, Tempo-Anpassung.</summary>
public sealed class AudioClipContent
{
    /// <summary>Takes; der aktive wird gespielt.</summary>
    public List<AudioTakeDefinition> Takes { get; set; } = [];

    /// <summary>Gespielter Take.</summary>
    public int ActiveTakeIndex { get; set; }

    /// <summary>Beginn innerhalb des Takes in Sekunden (links gekürzt oder geteilt).</summary>
    public double SourceOffsetSeconds { get; set; }

    /// <summary>Clip-Lautstärke in dB.</summary>
    public double GainDecibels { get; set; }

    /// <summary>Einblende in Schlägen.</summary>
    public double FadeInBeats { get; set; }

    /// <summary>Ausblende in Schlägen.</summary>
    public double FadeOutBeats { get; set; }

    /// <summary>Dem Projekttempo folgen (Time-Stretch, Tonhöhe bleibt).</summary>
    public bool IsWarped { get; set; }

    /// <summary>Tempo der Quelle in BPM (für die Anpassung).</summary>
    public double SourceTempoBeatsPerMinute { get; set; }

    /// <summary>
    /// Dehnung im Arranger: 1 = Originallänge, 2 = doppelt so lang (halbe Geschwindigkeit), 0,5 = halb so lang. Wirkt nur
    /// mit <see cref="IsWarped"/>; der Clip folgt weiterhin dem Projekttempo, im gedehnten Verhältnis.
    /// </summary>
    public double StretchFactor { get; set; } = 1.0;

    /// <summary>Quelltempo samt Dehnung: so viele Schläge der Quelle füllen eine Minute des gedehnten Clips.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double EffectiveSourceTempoBeatsPerMinute => SourceTempoBeatsPerMinute * (StretchFactor > 0 ? StretchFactor : 1.0);

    /// <summary>
    /// Längenfaktor der Wiedergabe beim Tempo <paramref name="tempoBeatsPerMinute"/>: Sekunden der Quelle × Faktor =
    /// Sekunden im Projekt (1 ohne Tempo-Anpassung).
    /// </summary>
    public double WarpLengthFactor(double tempoBeatsPerMinute)
        => IsWarped && SourceTempoBeatsPerMinute > 0 && tempoBeatsPerMinute > 0 ? EffectiveSourceTempoBeatsPerMinute / tempoBeatsPerMinute : 1.0;

    /// <summary>Transposition in Halbtönen (Tempo bleibt).</summary>
    public int TransposeSemitones { get; set; }

    /// <summary>Kennung eines selbst erzeugten Loops (wird bei neuem Tempo/neuer Tonart neu gerechnet); leer = Datei.</summary>
    public string GeneratedLoopIdentifier { get; set; } = string.Empty;

    /// <summary>Verlauf der Einblende.</summary>
    public FadeCurve FadeInCurve { get; set; }

    /// <summary>Verlauf der Ausblende.</summary>
    public FadeCurve FadeOutCurve { get; set; }

    /// <summary>Rückwärts abspielen.</summary>
    public bool IsReversed { get; set; }

    /// <summary>
    /// Verlauf der Überblendung, wenn dieser Clip in einem früheren Clip derselben Spur beginnt (siehe <see cref="ClipCrossfades"/>).
    /// </summary>
    public FadeCurve CrossfadeCurve { get; set; } = FadeCurve.EqualPower;

    /// <summary>Die Überblendung beginnt so viele Schläge nach dem Anfang der Überlappung (0 = sofort).</summary>
    public double CrossfadeInsetStartBeats { get; set; }

    /// <summary>Die Überblendung endet so viele Schläge vor dem Ende der Überlappung (0 = am Ende).</summary>
    public double CrossfadeInsetEndBeats { get; set; }

    /// <summary>
    /// Comp aus mehreren Takes: je Bereich ein Take (nach Beginn sortiert; leer = der aktive Take spielt durchgehend).
    /// </summary>
    public List<AudioCompSegment> CompSegments { get; set; } = [];

    /// <summary>Warp-Marker (nur mit <see cref="IsWarped"/>): Stellen der Quelle, die auf bestimmten Schlägen liegen.</summary>
    public List<WarpMarker> WarpMarkers { get; set; } = [];

    /// <summary>
    /// Tonhöhenkorrektur einzelner Töne: Abschnitte der Datei mit ihrer Verschiebung. Leer = keine Korrektur.
    /// </summary>
    public List<PitchEdit> PitchEdits { get; set; } = [];

    /// <summary>Art, wie der Clip gedehnt wird, wenn er dem Tempo folgt oder Marker hat.</summary>
    public AudioStretchMode StretchMode { get; set; }

    /// <summary>Reparaturen (Spektrum abschwächen, Knackser, Übersteuerung, Rauschen), in der Reihenfolge ihrer Anwendung.</summary>
    public List<AudioRepair> Repairs { get; set; } = [];

    /// <summary>
    /// Pegelkurve: Punkte (Schlag ab Clip-Anfang, dB), nach Schlag sortiert; wirkt zusätzlich zu <see cref="GainDecibels"/>.
    /// Leer = keine Kurve. Siehe <see cref="GainEnvelope"/>.
    /// </summary>
    public List<GainPoint> GainPoints { get; set; } = [];

    /// <summary>Aktiver Take oder null.</summary>
    public AudioTakeDefinition? ActiveTake => ActiveTakeIndex >= 0 && ActiveTakeIndex < Takes.Count ? Takes[ActiveTakeIndex] : null;

    /// <summary>True, wenn ein Comp aus mehreren Bereichen besteht.</summary>
    public bool IsComped => CompSegments.Count > 0;

    /// <summary>Take, der an einer Stelle des Clips spielt (Schläge ab Clipanfang).</summary>
    public int TakeIndexAt(double beat)
    {
        int takeIndex = ActiveTakeIndex;
        foreach (AudioCompSegment segment in CompSegments.OrderBy(segment => segment.StartBeat))
        {
            if (segment.StartBeat <= beat + 1e-9)
            {
                takeIndex = segment.TakeIndex;
            }
        }

        return takeIndex;
    }

    /// <summary>Tiefe Kopie.</summary>
    public AudioClipContent Clone() => new()
    {
        Takes = [.. Takes.Select(take => take.Clone())],
        ActiveTakeIndex = ActiveTakeIndex,
        SourceOffsetSeconds = SourceOffsetSeconds,
        GainDecibels = GainDecibels,
        FadeInBeats = FadeInBeats,
        FadeOutBeats = FadeOutBeats,
        IsWarped = IsWarped,
        SourceTempoBeatsPerMinute = SourceTempoBeatsPerMinute,
        StretchFactor = StretchFactor,
        TransposeSemitones = TransposeSemitones,
        GeneratedLoopIdentifier = GeneratedLoopIdentifier,
        FadeInCurve = FadeInCurve,
        FadeOutCurve = FadeOutCurve,
        IsReversed = IsReversed,
        CrossfadeCurve = CrossfadeCurve,
        CrossfadeInsetStartBeats = CrossfadeInsetStartBeats,
        CrossfadeInsetEndBeats = CrossfadeInsetEndBeats,
        CompSegments = [.. CompSegments.Select(segment => segment.Clone())],
        WarpMarkers = [.. WarpMarkers.Select(marker => marker.Clone())],
        GainPoints = [.. GainPoints.Select(point => point.Clone())],
        PitchEdits = [.. PitchEdits.Select(edit => edit.Clone())],
        Repairs = [.. Repairs.Select(repair => repair.Clone())],
        StretchMode = StretchMode,
    };
}

/// <summary>Eine Szene (Zeile) im Clip-Launcher.</summary>
public sealed class SceneDefinition
{
    /// <summary>Name („Intro“, „Drop“).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Farbe als Token-Name des Design-Systems; leer = keine eigene Farbe.</summary>
    public string ColorToken { get; set; } = string.Empty;
}

/// <summary>Ein belegter Platz im Clip-Launcher einer Spur.</summary>
public sealed class LauncherSlotDefinition
{
    /// <summary>Szene (Zeile).</summary>
    public int SceneIndex { get; set; }

    /// <summary>Clip; seine Länge ist die Schleifenlänge, die Startposition wird nicht verwendet.</summary>
    public MidiClipDefinition Clip { get; set; } = new();

    /// <summary>Kopie.</summary>
    public LauncherSlotDefinition Clone() => new() { SceneIndex = SceneIndex, Clip = Clip.Clone() };
}
