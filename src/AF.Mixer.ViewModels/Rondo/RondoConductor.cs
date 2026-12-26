using AF.Mixer.Engine.Automation;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.ViewModels.Rondo;

/// <summary>
/// Hält alle Rondo-Clips aktuell: rechnet nach jeder Änderung am Song ihre Noten neu (Akkorde, Tonart, andere Spuren,
/// Automation) und übergibt nur wirklich geänderte Spuren an die Wiedergabe.
/// </summary>
public sealed class RondoConductor
{
    private const double RelevantShareOfBar = 0.2;
    private const double DrumHitBeats = 0.05;
    private const int LauncherPassCount = 4;
    private const double LongestLauncherBeats = 64.0;

    private readonly Func<ProjectDocument> _project;
    private readonly Func<PlaybackEngine?> _engine;
    private readonly Func<IReadOnlyList<TrackViewModel>> _tracks;
    private readonly Dictionary<(Guid TrackIdentifier, int NoteNumber), RondoListenSource> _sources = [];
    private List<RondoChord>? _songChords;
    private double[] _barStarts = [];
    private bool _isDirty = true;
    private bool _isUpdating;

    /// <summary>Erzeugt den Rechner für das offene Projekt.</summary>
    /// <param name="project">Offenes Projekt.</param>
    /// <param name="engine">Laufende Wiedergabe.</param>
    /// <param name="tracks">Spuren der Oberfläche.</param>
    public RondoConductor(Func<ProjectDocument> project, Func<PlaybackEngine?> engine, Func<IReadOnlyList<TrackViewModel>> tracks)
    {
        _project = project;
        _engine = engine;
        _tracks = tracks;
    }

    /// <summary>Noten eines Clips wurden neu gerechnet (Clip-Definition).</summary>
    public event EventHandler<MidiClipDefinition>? ClipComposed;

    /// <summary>Etwas am Song hat sich geändert: beim nächsten Bild neu rechnen.</summary>
    public void Invalidate() => _isDirty = true;

    /// <summary>Rechnet neu, falls sich seit dem letzten Mal etwas geändert hat (einmal je Bild und vor Export und Speichern).</summary>
    public void UpdateIfNeeded()
    {
        if (_isDirty)
        {
            Update();
        }
    }

    /// <summary>Rechnet alle Rondo-Clips neu.</summary>
    public void Update()
    {
        if (_isUpdating)
        {
            return;
        }

        _isDirty = false;
        ProjectDocument project = _project();
        if (!project.Tracks.Exists(hasRondo))
        {
            return;
        }

        _isUpdating = true;
        try
        {
            forgetSongView();
            foreach (TrackDefinition track in inListeningOrder(project))
            {
                composeTrack(track);
            }
        }
        finally
        {
            _isUpdating = false;
        }
    }

    /// <summary>
    /// Rechnet nur einen Clip neu (Regler bewegt, Schritt gezogen). Spuren, die auf diese hören, folgen beim nächsten Bild.
    /// </summary>
    public void Update(TrackDefinition track, MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(clip);
        bool isInLauncher = !track.Clips.Contains(clip);
        if (compose(track, clip, isInLauncher) && !isInLauncher)
        {
            publish(track);
        }
        else if (runtimeOf(track) is TrackRuntime runtime)
        {
            _engine()?.RefreshRondoMotion(runtime);
        }

        if (_project().Tracks.Exists(other => !ReferenceEquals(other, track) && listensTo(other, track.Identifier)))
        {
            _isDirty = true;
        }
    }

    /// <summary>Was der Rechner für einen Clip über den Song weiß.</summary>
    /// <param name="track">Spur des Clips.</param>
    /// <param name="pattern">Muster (bestimmt Akkordquelle und Regeln).</param>
    /// <param name="clipStartBeat">Beginn des Clips im Song.</param>
    /// <param name="lengthBeats">Länge des Clips.</param>
    /// <param name="isInLauncher">Clip im Launcher: Er liegt nicht auf der Zeitleiste.</param>
    public RondoContext CreateContext(TrackDefinition track, RondoPattern pattern, double clipStartBeat, double lengthBeats, bool isInLauncher)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(pattern);
        ProjectDocument project = _project();
        ensureSongView(project);
        IReadOnlyList<RondoChord> chords = pattern.HarmonySource == RondoHarmonySource.Own || isInLauncher || _songChords!.Count == 0
            ? ownChords(project, pattern, clipStartBeat, lengthBeats)
            : _songChords!;
        return new RondoContext
        {
            ClipStartBeat = clipStartBeat,
            KeyRootPitchClass = project.KeyRootPitchClass,
            ScaleSteps = ScaleSteps(project.KeyIsMinor),
            Chords = chords,
            BarStarts = isInLauncher ? [] : _barStarts,
            RuleSources = isInLauncher ? [] : [.. pattern.Rules.Select(rule => sourceFor(track, rule))],
            AutomatedMacro = isInLauncher ? null : automatedMacro(track, pattern),
        };
    }

    /// <summary>Halbtonstufen der Tonart.</summary>
    public static IReadOnlyList<int> ScaleSteps(bool isMinor) => ChordTheory.ScalePitchClasses(0, isMinor);

    /// <summary>
    /// True, wenn die Spur nicht auf die Quelle hören darf, weil diese (auch über andere Spuren) schon auf sie hört.
    /// </summary>
    public bool WouldCreateCycle(Guid listenerIdentifier, Guid sourceIdentifier)
    {
        if (listenerIdentifier == sourceIdentifier)
        {
            return true;
        }

        ProjectDocument project = _project();
        HashSet<Guid> visited = [];
        Stack<Guid> open = new([sourceIdentifier]);
        while (open.TryPop(out Guid current))
        {
            if (!visited.Add(current) || project.Tracks.Find(track => track.Identifier == current) is not TrackDefinition track)
            {
                continue;
            }

            foreach (Guid next in listenedTracks(track))
            {
                if (next == listenerIdentifier)
                {
                    return true;
                }

                open.Push(next);
            }
        }

        return false;
    }

    /// <summary>
    /// Macht einen Rondo-Clip bereit für den Launcher: Er bekommt die Akkorde seiner Songstelle als eigene Folge und ist
    /// lang genug für vier Durchläufe, damit „jeden 4. Durchlauf“ auch in der Schleife vorkommt.
    /// </summary>
    public void PrepareForLauncher(MidiClipDefinition clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Rondo is not RondoContent rondo)
        {
            return;
        }

        ProjectDocument project = _project();
        ensureSongView(project);
        RondoPattern pattern = rondo.Pattern;
        double barBeats = MeterMap.FromProject(project).StartBeatsPerBar;
        if (pattern.HarmonySource == RondoHarmonySource.Song && _songChords!.Count > 0)
        {
            RondoContext songContext = new() { Chords = _songChords, KeyRootPitchClass = project.KeyRootPitchClass };
            int barCount = Math.Clamp((int)Math.Round(clip.LengthBeats / barBeats), 1, 8);
            List<int> degrees = [.. Enumerable.Range(0, barCount).Select(bar => ChordTheory.DegreeOf(
                RondoComposer.ChordAt(songContext, clip.StartBeat + (bar * barBeats)).RootPitchClass, project.KeyRootPitchClass, project.KeyIsMinor))];
            if (degrees.TrueForAll(degree => degree > 0))
            {
                pattern.Progression = degrees;
            }
        }

        double neededBeats = Math.Ceiling((pattern.PassBeats() * LauncherPassCount / barBeats) - 1e-6) * barBeats;
        clip.LengthBeats = Math.Max(clip.LengthBeats, Math.Min(LongestLauncherBeats, neededBeats));
        rondo.ComposedFingerprint = 0;
    }

    private static bool hasRondo(TrackDefinition track)
        => track.Clips.Exists(clip => clip.IsRondo) || track.LauncherSlots.Exists(slot => slot.Clip.IsRondo) || track.LiveRondo is not null;

    private static IEnumerable<MidiClipDefinition> rondoClips(TrackDefinition track)
        => track.Clips.Concat(track.LauncherSlots.Select(slot => slot.Clip)).Where(clip => clip.IsRondo);

    private static IEnumerable<Guid> listenedTracks(TrackDefinition track)
        => track.Clips.Where(clip => clip.IsRondo).SelectMany(clip => clip.Rondo!.Pattern.Rules)
            .Where(rule => rule.IsEnabled && rule.NeedsSource && rule.SourceTrackIdentifier != Guid.Empty)
            .Select(rule => rule.SourceTrackIdentifier)
            .Distinct();

    private static bool listensTo(TrackDefinition track, Guid sourceIdentifier) => listenedTracks(track).Contains(sourceIdentifier);

    // Spuren, auf die andere hören, kommen zuerst an die Reihe.
    private static List<TrackDefinition> inListeningOrder(ProjectDocument project)
    {
        List<TrackDefinition> ordered = [];
        HashSet<Guid> visited = [];
        foreach (TrackDefinition track in project.Tracks)
        {
            visit(track);
        }

        return ordered;

        void visit(TrackDefinition track)
        {
            if (!visited.Add(track.Identifier))
            {
                return;
            }

            foreach (Guid sourceIdentifier in listenedTracks(track))
            {
                if (project.Tracks.Find(candidate => candidate.Identifier == sourceIdentifier) is TrackDefinition source)
                {
                    visit(source);
                }
            }

            ordered.Add(track);
        }
    }

    private void composeTrack(TrackDefinition track)
    {
        bool isChanged = false;
        foreach (MidiClipDefinition clip in track.Clips)
        {
            isChanged |= clip.IsRondo && compose(track, clip, isInLauncher: false);
        }

        foreach (LauncherSlotDefinition slot in track.LauncherSlots)
        {
            if (slot.Clip.IsRondo)
            {
                compose(track, slot.Clip, isInLauncher: true);
            }
        }

        if (isChanged)
        {
            publish(track);
        }

        if (hasRondo(track) && runtimeOf(track) is TrackRuntime runtime)
        {
            _engine()?.RefreshRondoMotion(runtime);
            _engine()?.RefreshLiveRondo(runtime);
        }
    }

    // True, wenn sich die Noten geändert haben.
    private bool compose(TrackDefinition track, MidiClipDefinition clip, bool isInLauncher)
    {
        RondoContent rondo = clip.Rondo!;
        RondoContext context = CreateContext(track, rondo.Pattern, isInLauncher ? 0.0 : clip.StartBeat, clip.LengthBeats, isInLauncher);
        List<NoteDefinition> notes = RondoComposer.ToNotes(RondoComposer.Compose(rondo.Pattern, context, clip.LengthBeats), clip.LengthBeats);
        ulong fingerprint = RondoContent.Fingerprint(notes);
        bool isChanged = fingerprint != RondoContent.Fingerprint(clip.Notes);
        rondo.ComposedFingerprint = fingerprint;
        if (isChanged)
        {
            // Neue Liste statt Änderung: Der Audio-Thread liest die Noten eines laufenden Launcher-Clips gleichzeitig.
            clip.Notes = notes;
            _tracks().FirstOrDefault(candidate => ReferenceEquals(candidate.Runtime.Definition, track))?.FindClip(clip)?.RefreshNotes();
        }

        ClipComposed?.Invoke(this, clip);
        return isChanged;
    }

    private void publish(TrackDefinition track)
    {
        if (runtimeOf(track) is TrackRuntime runtime)
        {
            _engine()?.RebuildTrackSequence(runtime, letsNotesRing: true);
        }

        // Andere Spuren hören ab jetzt die neuen Noten.
        foreach ((Guid TrackIdentifier, int NoteNumber) key in _sources.Keys.Where(key => key.TrackIdentifier == track.Identifier).ToList())
        {
            _sources.Remove(key);
        }
    }

    private TrackRuntime? runtimeOf(TrackDefinition track) => _engine()?.Tracks.FirstOrDefault(runtime => ReferenceEquals(runtime.Definition, track));

    private void forgetSongView()
    {
        _songChords = null;
        _sources.Clear();
    }

    private void ensureSongView(ProjectDocument project)
    {
        if (_songChords is not null)
        {
            return;
        }

        MeterMap meterMap = MeterMap.FromProject(project);
        double songEnd = Math.Min(RondoComposer.MaximumLengthBeats * 2.0, project.CalculateLengthInBeats());
        List<double> barStarts = [];
        for (int bar = 0; barStarts.Count == 0 || barStarts[^1] < songEnd; bar++)
        {
            barStarts.Add(meterMap.BarStartBeat(bar));
        }

        _barStarts = [.. barStarts];
        _songChords = detectSongChords(project, _barStarts);
    }

    /// <summary>
    /// Akkord je Takt aus allen Noten-Clips ohne Schlagzeug. Rondo-Clips zählen nicht mit – sonst folgten sie sich selbst.
    /// Kurze Durchgangstöne fallen heraus; leere Takte behalten den vorigen Akkord.
    /// </summary>
    private static List<RondoChord> detectSongChords(ProjectDocument project, double[] barStarts)
    {
        int barCount = barStarts.Length - 1;
        if (barCount <= 0)
        {
            return [];
        }

        double[] weights = new double[barCount * 12];
        int[] lowestNotes = new int[barCount * 12];
        Array.Fill(lowestNotes, int.MaxValue);
        foreach (TrackDefinition track in project.Tracks)
        {
            if (track.InstrumentKind == InstrumentKind.Audio || track.IsDrumTrack())
            {
                continue;
            }

            foreach (MidiClipDefinition clip in track.Clips)
            {
                if (!clip.IsAudio && !clip.IsRondo)
                {
                    weighNotes(clip, barStarts, weights, lowestNotes);
                }
            }
        }

        List<RondoChord> chords = [];
        for (int bar = 0; bar < barCount; bar++)
        {
            Span<double> barWeights = weights.AsSpan(bar * 12, 12);
            double heaviest = 0.0;
            foreach (double weight in barWeights)
            {
                heaviest = Math.Max(heaviest, weight);
            }

            if (heaviest <= 0.0)
            {
                continue;
            }

            double threshold = Math.Min(heaviest, (barStarts[bar + 1] - barStarts[bar]) * RelevantShareOfBar);
            List<int> soundingNotes = [];
            for (int pitchClass = 0; pitchClass < 12; pitchClass++)
            {
                if (barWeights[pitchClass] >= threshold - 1e-9)
                {
                    soundingNotes.Add(lowestNotes[(bar * 12) + pitchClass]);
                }
            }

            Chord chord = ChordTheory.Detect(soundingNotes, project.KeyRootPitchClass, project.KeyIsMinor)
                ?? ChordTheory.DiatonicChordOn(soundingNotes.Min(), project.KeyRootPitchClass, project.KeyIsMinor, withSeventh: false);
            chords.Add(toRondoChord(chord, chords.Count == 0 ? 0.0 : barStarts[bar]));
        }

        return chords;
    }

    private static void weighNotes(MidiClipDefinition clip, double[] barStarts, double[] weights, int[] lowestNotes)
    {
        foreach (NoteDefinition note in clip.Notes)
        {
            double start = clip.StartBeat + note.StartBeat;
            double end = clip.StartBeat + Math.Min(note.EndBeat, clip.LengthBeats);
            if (note.IsMuted || end <= start)
            {
                continue;
            }

            int bar = Array.BinarySearch(barStarts, start);
            bar = Math.Max(0, bar < 0 ? ~bar - 1 : bar);
            for (; bar < barStarts.Length - 1 && barStarts[bar] < end; bar++)
            {
                double sharedBeats = Math.Min(end, barStarts[bar + 1]) - Math.Max(start, barStarts[bar]);
                int position = (bar * 12) + (note.NoteNumber % 12);
                weights[position] += Math.Max(0.0, sharedBeats);
                lowestNotes[position] = Math.Min(lowestNotes[position], note.NoteNumber);
            }
        }
    }

    // Eigene Folge: ein Akkord je Takt ab dem Clip-Anfang, dann von vorn.
    private static RondoChord[] ownChords(ProjectDocument project, RondoPattern pattern, double clipStartBeat, double lengthBeats)
    {
        IReadOnlyList<Chord> diatonicChords = ChordTheory.DiatonicChords(project.KeyRootPitchClass, project.KeyIsMinor);
        List<int> degrees = pattern.Progression.Count > 0 ? pattern.Progression : [1];
        double barBeats = MeterMap.FromProject(project).StartBeatsPerBar;
        int chordCount = degrees.Count == 1 ? 1 : (int)Math.Ceiling(Math.Clamp(lengthBeats + pattern.PhaseBeats, barBeats, RondoComposer.MaximumLengthBeats) / barBeats);
        double firstBeat = clipStartBeat - pattern.PhaseBeats;
        RondoChord[] prototypes = [.. degrees.Select(degree => toRondoChord(diatonicChords[Math.Clamp(degree, 1, 7) - 1], 0.0))];
        RondoChord[] chords = new RondoChord[chordCount];
        for (int chordIndex = 0; chordIndex < chordCount; chordIndex++)
        {
            chords[chordIndex] = prototypes[chordIndex % prototypes.Length] with { StartBeat = firstBeat + (chordIndex * barBeats) };
        }

        return chords;
    }

    private static RondoChord toRondoChord(Chord chord, double startBeat)
        => new(startBeat, chord.RootPitchClass, chord.Intervals, chord.Name(CultureInfo.CurrentUICulture));

    private RondoListenSource? sourceFor(TrackDefinition listener, RondoRule rule)
    {
        if (!rule.IsEnabled || !rule.NeedsSource || rule.SourceTrackIdentifier == Guid.Empty || WouldCreateCycle(listener.Identifier, rule.SourceTrackIdentifier))
        {
            return null;
        }

        (Guid TrackIdentifier, int NoteNumber) key = (rule.SourceTrackIdentifier, rule.SourceNoteNumber);
        if (_sources.TryGetValue(key, out RondoListenSource? known))
        {
            return known;
        }

        if (_project().Tracks.Find(track => track.Identifier == rule.SourceTrackIdentifier) is not TrackDefinition source)
        {
            return null;
        }

        bool isDrums = source.IsDrumTrack();
        List<(double Start, double End)> notes = [];
        foreach (MidiClipDefinition clip in source.Clips)
        {
            if (clip.IsAudio)
            {
                // Audio-Clips zählen als durchgehend klingend.
                notes.Add((clip.StartBeat, clip.StartBeat + clip.LengthBeats));
                continue;
            }

            foreach (NoteDefinition note in clip.Notes)
            {
                double start = clip.StartBeat + NoteTiming.PlayedStartBeat(clip, note);
                if (note.StartBeat < clip.LengthBeats && matchesNote(rule.SourceNoteNumber, note.NoteNumber) && NoteTiming.Sounds(clip, note, clip.StartBeat + note.StartBeat))
                {
                    notes.Add((start, start + (isDrums ? DrumHitBeats : note.LengthBeats)));
                }
            }
        }

        RondoListenSource listenSource = new(notes);
        _sources[key] = listenSource;
        return listenSource;
    }

    // Zweitklänge nach General MIDI zählen mit: akustische und elektrische Kick bzw. Snare.
    private static bool matchesNote(int wantedNote, int noteNumber) => wantedNote == RondoRule.AnyNote || wantedNote == noteNumber
        || (wantedNote is 35 or 36 && noteNumber is 35 or 36)
        || (wantedNote is 38 or 40 && noteNumber is 38 or 40);

    // Automation und Modulatoren der vier großen Regler; null, wenn keiner geführt wird.
    private Func<RondoMacro, double, double>? automatedMacro(TrackDefinition track, RondoPattern pattern)
    {
        ParameterAutomation?[] automations = new ParameterAutomation?[4];
        bool hasAutomation = false;
        for (int macroIndex = 0; macroIndex < automations.Length; macroIndex++)
        {
            RondoMacro macro = (RondoMacro)macroIndex;
            string targetKey = RoutingKeys.RondoMacro(macro);
            AutomationLaneDefinition? lane = track.AutomationLanes.Find(candidate => candidate.TargetKey == targetKey && candidate.Points.Count > 0);
            ModulatorState[] modulators = [.. track.Modulators.Where(modulator => modulator.IsEnabled)
                .SelectMany(modulator => modulator.Targets.Where(target => target.TargetKey == targetKey && target.Depth > 0.0).Select(target => new ModulatorState(modulator, target.Depth)))];
            if (lane is null && modulators.Length == 0)
            {
                continue;
            }

            automations[macroIndex] = new ParameterAutomation(string.Empty, targetKey, 0.0, 1.0, pattern.MacroValue(macro))
            {
                Curve = lane is null ? null : new AutomationCurve(lane.Points),
                TrimOffset = lane?.TrimOffset ?? 0.0,
                Modulators = modulators,
            };
            hasAutomation = true;
        }

        if (!hasAutomation)
        {
            return null;
        }

        TempoMap tempoMap = TempoMap.FromProject(_project());
        return (macro, beat) => automations[(int)macro]?.Resolve(beat, tempoMap.BeatToSeconds(beat)) ?? double.NaN;
    }
}
