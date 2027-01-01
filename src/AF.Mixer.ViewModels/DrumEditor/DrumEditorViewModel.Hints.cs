using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>
/// Leuchtende Felder: Das Raster zeigt leere Felder, auf denen ein Schlag gut zum vorhandenen Beat passt. Unter der Maus
/// spielt der Schlag zur Probe mit, ein Klick setzt ihn, danach leuchten neue Felder.
/// </summary>
public sealed partial class DrumEditorViewModel
{
    private readonly Dictionary<(int NoteNumber, int Step), DrumHint> _hints = [];
    private readonly HashSet<(int NoteNumber, long Position)> _erasedPositions = [];
    private DrumHint? _trialHint;

    /// <summary>Leuchtende Felder oder der Schlag zur Probe haben sich geändert.</summary>
    public event EventHandler? HintsChanged;

    /// <summary>Leuchtende Felder zeigen.</summary>
    public bool ShowsHints
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                refreshHints();
            }
        }
    }

    /// <summary>Die Felder, die gerade leuchten.</summary>
    public IReadOnlyCollection<DrumHint> Hints => _hints.Values;

    /// <summary>Der Schlag, der gerade zur Probe mitspielt; null = keiner.</summary>
    public DrumHint? TrialHint => _trialHint;

    /// <summary>Leuchtendes Feld an dieser Stelle, sonst null.</summary>
    public DrumHint? HintAt(int rowIndex, int step)
        => rowIndex >= 0 && rowIndex < Rows.Count && _hints.TryGetValue((Rows[rowIndex].NoteNumber, step), out DrumHint hint) ? hint : null;

    /// <summary>
    /// Maus über einem Feld: Auf einem leuchtenden spielt der Schlag in der laufenden Schleife mit; steht sie, klingt er
    /// einmal. Auf jedem anderen Feld endet die Probe.
    /// </summary>
    public void TryHintAt(int rowIndex, int step)
    {
        DrumHint? hint = _paintAdds is null ? HintAt(rowIndex, step) : null;
        if (hint == _trialHint)
        {
            return;
        }

        EndHintTrial();
        if (hint is not DrumHint trial || Editor.Clip?.Definition is not { } clip)
        {
            return;
        }

        _trialHint = trial;
        double stepBeats = stepBeatsFor(trial.NoteNumber);
        // Eigene Länge: Der Schlag käme in jedem Durchlauf, also auch zur Probe.
        double repeatBeats = DrumLanes.Find(clip, trial.NoteNumber)?.LengthBeats ?? clip.LengthBeats;
        List<NoteDefinition> trialNotes = [];
        for (double startBeat = trial.StartBeat % repeatBeats; startBeat < clip.LengthBeats - 1e-6; startBeat += repeatBeats)
        {
            trialNotes.Add(new NoteDefinition { StartBeat = startBeat, LengthBeats = stepBeats, NoteNumber = trial.NoteNumber, Velocity = trial.Velocity });
        }

        Editor.SetTrialNotes([.. trialNotes]);
        if (!Editor.IsClipSounding)
        {
            Editor.SendLiveNote(true, trial.NoteNumber, trial.Velocity);
            Editor.SendLiveNote(false, trial.NoteNumber, 0.0);
        }

        HintsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Beendet die Probe; der Beat spielt wieder wie gesetzt.</summary>
    public void EndHintTrial()
    {
        if (_trialHint is null)
        {
            return;
        }

        _trialHint = null;
        Editor.ClearTrialNotes();
        HintsChanged?.Invoke(this, EventArgs.Empty);
    }

    private (int NoteNumber, long Position) erasedKey(int noteNumber, int step) => (noteNumber, (long)Math.Round(step * stepBeatsFor(noteNumber) * 960.0));

    // Sucht die Felder im sichtbaren Ausschnitt neu. Während des Malens bleiben sie stehen.
    private void refreshHints()
    {
        if (_paintAdds is not null || (!ShowsHints && _hints.Count == 0))
        {
            return;
        }

        EndHintTrial();
        _hints.Clear();
        if (ShowsHints && IsActive && _selectedStyle is { } style && Editor.Clip?.Definition is { } clip)
        {
            List<DrumHintRow> rows = [.. Rows
                .Where(row => !row.IsMuted && !DrumRows.IsLocked(clip, row.NoteNumber) && (clip.SoloNoteNumbers.Count == 0 || clip.SoloNoteNumbers.Contains(row.NoteNumber)))
                .Select(row => new DrumHintRow(row.NoteNumber, stepBeatsFor(row.NoteNumber), DrumLanes.Find(clip, row.NoteNumber)?.LengthBeats))];
            // Bewusst ausgelassene oder gerade gelöschte Schläge werden nicht gleich wieder angeboten.
            bool isExcluded(int noteNumber, int step) => _silentCells.Contains((noteNumber, step)) || _erasedPositions.Contains(erasedKey(noteNumber, step));
            double firstBeat = Math.Max(0.0, Editor.HorizontalOffsetBeats);
            foreach (DrumHint hint in DrumHints.Find(clip, rows, style.Style, Math.Max(1, Editor.BeatsPerBar), firstBeat, firstBeat + Editor.VisibleBeats, isExcluded))
            {
                _hints[(hint.NoteNumber, hint.Step)] = hint;
            }
        }

        HintsChanged?.Invoke(this, EventArgs.Empty);
    }

    // Beim Blättern bleiben die Felder stehen, solange noch zwei zu sehen sind.
    private void keepHintsInView()
    {
        double firstBeat = Editor.HorizontalOffsetBeats;
        double lastBeat = firstBeat + Editor.VisibleBeats;
        if (ShowsHints && _hints.Values.Count(hint => hint.StartBeat >= firstBeat - 1e-6 && hint.StartBeat < lastBeat) < 2)
        {
            refreshHints();
        }
    }
}
