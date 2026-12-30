using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>Ein Schlag in der Zwischenablage des Drum-Editors.</summary>
/// <param name="NoteNumber">Sound (Notennummer).</param>
/// <param name="OffsetBeats">Abstand vom ersten kopierten Schritt (mit feiner Verschiebung).</param>
/// <param name="Note">Kopie des Schlags mit allen Werten.</param>
public sealed record DrumClipboardHit(int NoteNumber, double OffsetBeats, NoteDefinition Note);

/// <summary>Programmweite Zwischenablage für Schläge: Einfügen geht auch in einen anderen Clip oder eine andere Drum-Spur.</summary>
public static class DrumClipboard
{
    /// <summary>Kopierte Schläge (leer = nichts kopiert).</summary>
    public static IReadOnlyList<DrumClipboardHit> Hits { get; private set; } = [];

    /// <summary>Länge des kopierten Bereichs in ganzen Schlägen (Einfügen rückt die Markierung um so viel weiter).</summary>
    public static double SpanBeats { get; private set; }

    /// <summary>Legt Schläge in die Zwischenablage.</summary>
    public static void Set(IReadOnlyList<DrumClipboardHit> hits, double spanBeats)
    {
        Hits = hits;
        SpanBeats = spanBeats;
    }
}

/// <summary>
/// Auswahl, Zwischenablage und Spur-Befehle des Drum-Editors: Schläge auswählen (Rahmen, Umschalt-Klick, ganze Spur,
/// alles), verschieben und kopieren (Ziehen, Alt, Strg+Pfeile), Kopieren/Ausschneiden/Einfügen/Duplizieren/Löschen,
/// Spuren verschieben, kopieren, tauschen, leeren und drehen sowie Takte wiederholen. Jede Aktion ist ein benannter
/// Rückgängig-Schritt.
/// </summary>
public sealed partial class DrumEditorViewModel
{
    private bool _isLaneGroupChecked;
    private LaneGroupEdit? _laneGroup;

    /// <summary>Auswahlwerkzeug statt Malen (Taste V; B = wieder malen).</summary>
    public bool IsSelectMode
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsPaintMode));
            }
        }
    }

    /// <summary>Malwerkzeug (Voreinstellung).</summary>
    public bool IsPaintMode
    {
        get => !IsSelectMode;
        set => IsSelectMode = !value;
    }

    /// <summary>Zahl der ausgewählten Schläge.</summary>
    public int SelectedHitCount => Editor.Notes.Count(note => note.IsSelected);

    /// <summary>True, wenn Schläge ausgewählt sind.</summary>
    public bool HasHitSelection => Editor.Notes.Any(note => note.IsSelected);

    /// <summary>Ausgewählte Schläge kopieren (Strg+C).</summary>
    public IRelayCommand CopySelectionCommand { get; }

    /// <summary>Ausgewählte Schläge ausschneiden (Strg+X).</summary>
    public IRelayCommand CutSelectionCommand { get; }

    /// <summary>Schläge an der Markierung einfügen (Strg+V).</summary>
    public IRelayCommand PasteCommand { get; }

    /// <summary>Auswahl direkt dahinter wiederholen (Strg+D).</summary>
    public IRelayCommand DuplicateSelectionCommand { get; }

    /// <summary>Ausgewählte Schläge löschen (Entf).</summary>
    public IRelayCommand DeleteSelectionCommand { get; }

    /// <summary>Alle Schläge auswählen (Strg+A).</summary>
    public IRelayCommand SelectAllHitsCommand { get; }

    /// <summary>Den Takt unter der Markierung bis zum Clip-Ende wiederholen (alle Sounds).</summary>
    public IRelayCommand RepeatBarCommand { get; }

    // ===== Auswahl =====

    /// <summary>True, wenn der Schlag an dieser Stelle ausgewählt ist.</summary>
    public bool IsHitSelected(int rowIndex, int step) => HitAt(rowIndex, step) is { IsSelected: true };

    /// <summary>Wählt alle Schläge im Rechteck (Auswahlrahmen); mit <paramref name="addToSelection"/> zusätzlich.</summary>
    public void SelectRange(int firstRowIndex, int firstStep, int lastRowIndex, int lastStep, bool addToSelection)
    {
        if (!addToSelection)
        {
            clearSelectionCore();
        }

        int topRow = Math.Max(0, Math.Min(firstRowIndex, lastRowIndex));
        int bottomRow = Math.Min(Rows.Count - 1, Math.Max(firstRowIndex, lastRowIndex));
        // Über die Zeit statt über Schritte: Zeilen können verschiedene Raster haben.
        double leftBeat = Math.Min(StepStartBeat(firstRowIndex, firstStep), StepStartBeat(lastRowIndex, lastStep));
        double rightBeat = Math.Max(StepStartBeat(firstRowIndex, firstStep + 1), StepStartBeat(lastRowIndex, lastStep + 1));
        for (int rowIndex = topRow; rowIndex <= bottomRow; rowIndex++)
        {
            double rowStepBeats = RowStepBeats(rowIndex);
            int endStep = Math.Min(RowStepCount(rowIndex), (int)Math.Ceiling((rightBeat / rowStepBeats) - 1e-6));
            for (int step = Math.Max(0, (int)Math.Ceiling((leftBeat / rowStepBeats) - 1e-6)); step < endStep; step++)
            {
                if (HitAt(rowIndex, step) is { } hit)
                {
                    hit.IsSelected = true;
                }
            }
        }

        onSelectionChanged();
    }

    /// <summary>Nimmt einen Schlag in die Auswahl auf oder heraus (Umschalt+Klick).</summary>
    public void ToggleHitSelection(int rowIndex, int step)
    {
        if (HitAt(rowIndex, step) is { } hit)
        {
            hit.IsSelected = !hit.IsSelected;
            onSelectionChanged();
        }
    }

    /// <summary>Wählt nur diesen Schlag (leeres Feld: Auswahl aufheben).</summary>
    public void SelectOnly(int rowIndex, int step)
    {
        clearSelectionCore();
        if (HitAt(rowIndex, step) is { } hit)
        {
            hit.IsSelected = true;
        }

        onSelectionChanged();
    }

    /// <summary>Hebt die Auswahl auf (Esc).</summary>
    public void ClearSelection()
    {
        if (clearSelectionCore())
        {
            onSelectionChanged();
        }
    }

    /// <summary>Wählt alle Schläge des Clips.</summary>
    public void SelectAllHits()
    {
        foreach (PianoNoteViewModel note in Editor.Notes)
        {
            note.IsSelected = true;
        }

        onSelectionChanged();
    }

    /// <summary>Wählt alle Schläge eines Sounds (Strg+Klick auf den Zeilenkopf).</summary>
    public void SelectRowHits(DrumRowViewModel row, bool addToSelection)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!addToSelection)
        {
            clearSelectionCore();
        }

        foreach (PianoNoteViewModel note in Editor.Notes)
        {
            if (note.NoteNumber == row.NoteNumber)
            {
                note.IsSelected = true;
            }
        }

        SelectedRow = row;
        onSelectionChanged();
    }

    // ===== Verschieben und Kopieren =====

    /// <summary>
    /// Wohin die ausgewählten Schläge wandern würden (Zeile, Schritt im Raster dieser Zeile); null, wenn nichts ausgewählt
    /// ist oder etwas das Raster verlassen würde.
    /// </summary>
    /// <param name="rowDelta">Zeilen nach unten.</param>
    /// <param name="beatDelta">Schläge nach rechts.</param>
    public IReadOnlyList<(PianoNoteViewModel Hit, int RowIndex, int Step)>? MoveTargets(int rowDelta, double beatDelta)
    {
        if (!IsActive || Editor.Clip?.Definition is not { } clip)
        {
            return null;
        }

        List<(PianoNoteViewModel Hit, int RowIndex, int Step)> targets = [];
        foreach (PianoNoteViewModel note in Editor.Notes)
        {
            if (!note.IsSelected)
            {
                continue;
            }

            int targetRow = rowIndexOf(note.NoteNumber) + rowDelta;
            int targetStep = (int)Math.Round((DrumPatternEditing.SlotBeatOf(clip, note.Definition, StepBeats) + beatDelta) / RowStepBeats(targetRow));
            if (targetRow < 0 || targetRow >= Rows.Count || targetStep < 0 || targetStep >= RowStepCount(targetRow))
            {
                return null;
            }

            targets.Add((note, targetRow, targetStep));
        }

        return targets.Count == 0 ? null : targets;
    }

    /// <summary>True, wenn die Auswahl um so viele Zeilen und Schritte wandern kann (alles bleibt im Raster).</summary>
    public bool CanMoveSelection(int rowDelta, int stepDelta) => MoveTargets(rowDelta, stepDelta * selectionStepBeats()) is not null;

    /// <summary>
    /// Verschiebt (oder kopiert) die Auswahl um Zeilen (andere Sounds) und Schritte. Was am Ziel liegt, wird ersetzt.
    /// </summary>
    /// <returns>False, wenn nichts ausgewählt ist oder die Auswahl das Raster verlassen würde.</returns>
    public bool MoveSelection(int rowDelta, int stepDelta, bool copy) => MoveSelectionByBeats(rowDelta, stepDelta * selectionStepBeats(), copy);

    /// <summary>Wie <see cref="MoveSelection"/>, waagerecht in Schlägen; jede Zeile rastet auf ihr eigenes Raster ein.</summary>
    public bool MoveSelectionByBeats(int rowDelta, double beatDelta, bool copy)
    {
        if ((rowDelta == 0 && Math.Abs(beatDelta) < 1e-9) || MoveTargets(rowDelta, beatDelta) is not { } moves)
        {
            return false;
        }

        double cursorBeat = StepStartBeat(_cursorRowIndex, _cursorStep) + beatDelta;
        Dictionary<NoteDefinition, (int NoteNumber, int Step)> targets = [];
        foreach ((PianoNoteViewModel note, int targetRow, int targetStep) in moves)
        {
            if (rowDelta == 0 && Editor.Clip?.Definition is { } movedClip && DrumLanes.Find(movedClip, note.NoteNumber) is { } lane && fitsInto(lane.LengthBeats, beatDelta))
            {
                // Um ganze Durchläufe verschoben liegt der Schlag im Muster an derselben Stelle.
                continue;
            }

            targets[note.Definition] = (Rows[targetRow].NoteNumber, targetStep);
        }

        double stepBeats = StepBeats;
        List<NoteDefinition> placed = [];
        Editor.ApplyBulkEdit(clip => placed = DrumPatternEditing.Relocate(clip, targets.Keys, source => targets[source], stepBeats, copy), copy ? "Edit_DrumCopyHits" : "Edit_DrumMoveHits");
        selectDefinitions(placed);
        _cursorRowIndex = Math.Clamp(_cursorRowIndex + rowDelta, 0, Math.Max(0, Rows.Count - 1));
        _cursorStep = Math.Clamp((int)Math.Round(cursorBeat / RowStepBeats(_cursorRowIndex)), 0, Math.Max(0, RowStepCount(_cursorRowIndex) - 1));
        RaiseStepsChanged();
        return true;
    }

    /// <summary>Kopiert die Auswahl in die Zwischenablage.</summary>
    public void CopySelection()
    {
        List<PianoNoteViewModel> selected = [.. Editor.Notes.Where(note => note.IsSelected)];
        if (selected.Count == 0)
        {
            return;
        }

        (double baseBeat, double spanBeats) = selectionRange(selected);
        DrumClipboard.Set(
            [.. selected.OrderBy(note => note.StartBeat).Select(note => new DrumClipboardHit(note.NoteNumber, note.StartBeat - baseBeat, note.Definition.Clone()))],
            spanBeats);
        PasteCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Kopiert die Auswahl und löscht sie.</summary>
    public void CutSelection()
    {
        CopySelection();
        deleteSelection("Edit_DrumCutHits");
    }

    /// <summary>
    /// Fügt die Zwischenablage an der Markierung ein. Stammt alles von einem Sound, landet es in der Zeile der Markierung,
    /// sonst behält jeder Schlag seinen Sound. Danach rückt die Markierung hinter das Eingefügte (mehrmals einfügen = reihen).
    /// </summary>
    public void PasteAtCursor()
    {
        IReadOnlyList<DrumClipboardHit> hits = DrumClipboard.Hits;
        if (!IsActive || Rows.Count == 0 || hits.Count == 0)
        {
            return;
        }

        bool isSingleSound = hits.All(hit => hit.NoteNumber == hits[0].NoteNumber);
        int cursorNoteNumber = Rows[Math.Clamp(_cursorRowIndex, 0, Rows.Count - 1)].NoteNumber;
        double baseBeat = StepStartBeat(_cursorRowIndex, _cursorStep);
        double stepBeats = StepBeats;
        List<NoteDefinition> placed = [];
        Editor.ApplyBulkEdit(clip =>
        {
            foreach (DrumClipboardHit hit in hits)
            {
                NoteDefinition copy = hit.Note.Clone();
                copy.NoteNumber = isSingleSound ? cursorNoteNumber : hit.NoteNumber;
                copy.StartBeat = Math.Max(0.0, baseBeat + hit.OffsetBeats);
                placed.Add(copy);
            }

            replaceAndAdd(clip, placed, stepBeats);
        }, "Edit_DrumPaste");
        _addedNoteNumbers.UnionWith(placed.Select(note => note.NoteNumber));
        selectDefinitions(placed);
        MoveCursor(0, (int)Math.Round(DrumClipboard.SpanBeats / RowStepBeats(_cursorRowIndex)));
    }

    /// <summary>Wiederholt die Auswahl direkt dahinter (auf ganze Schläge gerundet; der Clip wächst bei Bedarf).</summary>
    public void DuplicateSelection()
    {
        List<PianoNoteViewModel> selected = [.. Editor.Notes.Where(note => note.IsSelected)];
        if (!IsActive || selected.Count == 0)
        {
            return;
        }

        (_, double spanBeats) = selectionRange(selected);
        double stepBeats = StepBeats;
        List<NoteDefinition> sources = [.. selected.Select(note => note.Definition)];
        List<NoteDefinition> placed = [];
        Editor.ApplyBulkEdit(
            clip => placed = DrumPatternEditing.Relocate(clip, sources, note => (note.NoteNumber, (int)Math.Round((DrumPatternEditing.SlotBeatOf(clip, note, stepBeats) + spanBeats) / DrumRows.StepBeats(clip, note.NoteNumber, stepBeats))), stepBeats, copy: true),
            "Edit_DrumDuplicateHits");
        selectDefinitions(placed);
    }

    /// <summary>Löscht die Auswahl; ohne Auswahl den Schlag unter der Markierung.</summary>
    public void DeleteSelectionOrCursor()
    {
        if (HasHitSelection)
        {
            deleteSelection("Edit_DrumDeleteHits");
        }
        else
        {
            DeleteAtCursor();
        }
    }

    // ===== Spur-Befehle =====

    /// <summary>Menü des Zeilenkopfs (wird bei jedem Öffnen neu gebaut).</summary>
    public IReadOnlyList<MenuEntryViewModel> BuildRowMenu(DrumRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        bool hasHits = row.HitCount > 0;
        RelayCommand whenHits(Action action) => new(action, () => hasHits);
        return
        [
            MenuEntryViewModel.Item(_localizationService["DrumEditor_SelectRowHits"], whenHits(() => SelectRowHits(row, addToSelection: false))),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Submenu(_localizationService["DrumEditor_MoveHitsTo"], targetEntries(row, target => MoveRowHits(row, target, copy: false), hasHits)),
            MenuEntryViewModel.Submenu(_localizationService["DrumEditor_CopyHitsTo"], targetEntries(row, target => MoveRowHits(row, target, copy: true), hasHits)),
            MenuEntryViewModel.Submenu(_localizationService["DrumEditor_SwapWith"], targetEntries(row, target => SwapRows(row, target), isEnabled: true)),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Item(_localizationService["DrumEditor_RotateLeft"], whenHits(() => RotateRow(row, -1))),
            MenuEntryViewModel.Item(_localizationService["DrumEditor_RotateRight"], whenHits(() => RotateRow(row, 1))),
            MenuEntryViewModel.Submenu(_localizationService["DrumEditor_LengthMenu"], BuildLengthMenu(row)),
            .. createRowSettingEntries(row),
            MenuEntryViewModel.Item(_localizationService["DrumEditor_Distribute"], new RelayCommand(() => requestCard(row, CreateDistributeCard(row)))),
            MenuEntryViewModel.Item(_localizationService["DrumEditor_RepeatBarRow"], new RelayCommand(() => RepeatBarAtCursor(row), () => hasHits && !row.HasOwnLength)),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Item(_localizationService["DrumEditor_ClearRow"], whenHits(() => ClearRow(row))),
        ];
    }

    /// <summary>Verschiebt oder kopiert alle Schläge eines Sounds in einen anderen (gleiche Schritte werden ersetzt).</summary>
    public void MoveRowHits(DrumRowViewModel row, int targetNoteNumber, bool copy)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!IsActive || row.NoteNumber == targetNoteNumber || row.HitCount == 0)
        {
            return;
        }

        int sourceNoteNumber = row.NoteNumber;
        double stepBeats = StepBeats;
        _addedNoteNumbers.Add(targetNoteNumber);
        Editor.ApplyBulkEdit(clip => DrumPatternEditing.MoveSound(clip, sourceNoteNumber, targetNoteNumber, stepBeats, copy), copy ? "Edit_DrumCopySound" : "Edit_DrumMoveSound");
        selectRowByNoteNumber(targetNoteNumber);
    }

    /// <summary>Tauscht die Schläge zweier Sounds.</summary>
    public void SwapRows(DrumRowViewModel row, int otherNoteNumber)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!IsActive || row.NoteNumber == otherNoteNumber)
        {
            return;
        }

        int noteNumber = row.NoteNumber;
        _addedNoteNumbers.Add(otherNoteNumber);
        Editor.ApplyBulkEdit(clip => DrumPatternEditing.SwapSounds(clip, noteNumber, otherNoteNumber), "Edit_DrumSwapSounds");
        selectRowByNoteNumber(otherNoteNumber);
    }

    /// <summary>Entfernt alle Schläge eines Sounds (die Zeile bleibt stehen).</summary>
    public void ClearRow(DrumRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!IsActive || row.HitCount == 0)
        {
            return;
        }

        int noteNumber = row.NoteNumber;
        Editor.ApplyBulkEdit(clip => DrumPatternEditing.ClearSound(clip, noteNumber), "Edit_DrumClearSound");
    }

    /// <summary>Dreht das Muster eines Sounds um einen Schritt nach links (−1) oder rechts (+1).</summary>
    public void RotateRow(DrumRowViewModel row, int stepDelta)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!IsActive || row.HitCount == 0 || stepDelta == 0)
        {
            return;
        }

        int noteNumber = row.NoteNumber;
        double stepBeats = stepBeatsFor(noteNumber);
        int stepCount = stepCountFor(stepBeats);
        Editor.ApplyBulkEdit(clip =>
        {
            if (DrumLanes.Find(clip, noteNumber) is not null)
            {
                DrumLanes.Rotate(clip, noteNumber, stepDelta, stepBeats);
            }
            else
            {
                DrumPatternEditing.RotateSound(clip, noteNumber, stepDelta, stepCount, stepBeats);
            }
        }, "Edit_DrumRotate");
    }

    /// <summary>Wiederholt den Takt unter der Markierung bis zum Clip-Ende (nur ein Sound oder alle).</summary>
    public void RepeatBarAtCursor(DrumRowViewModel? row = null)
    {
        if (!IsActive)
        {
            return;
        }

        double beatsPerBar = Math.Max(1, Editor.BeatsPerBar);
        int barIndex = (int)Math.Floor((StepStartBeat(_cursorRowIndex, _cursorStep) + 1e-9) / beatsPerBar);
        double stepBeats = StepBeats;
        int? noteNumber = row?.NoteNumber;
        Editor.ApplyBulkEdit(clip => DrumPatternEditing.RepeatBar(clip, barIndex, beatsPerBar, stepBeats, noteNumber), "Edit_DrumRepeatBar");
    }

    // ===== intern =====

    private IRelayCommand[] EditCommands => [CopySelectionCommand, CutSelectionCommand, PasteCommand, DuplicateSelectionCommand, DeleteSelectionCommand, SelectAllHitsCommand, RepeatBarCommand];

    private void notifyEditCommands()
    {
        foreach (IRelayCommand command in EditCommands)
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private void onSelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedHitCount));
        OnPropertyChanged(nameof(HasHitSelection));
        OnPropertyChanged(nameof(StatusText));
        notifyEditCommands();
        RaiseStepsChanged();
    }

    private bool clearSelectionCore()
    {
        bool hadSelection = false;
        foreach (PianoNoteViewModel note in Editor.Notes)
        {
            if (note.IsSelected)
            {
                note.IsSelected = false;
                hadSelection = true;
            }
        }

        return hadSelection;
    }

    private void selectDefinitions(IReadOnlyCollection<NoteDefinition> definitions)
    {
        HashSet<NoteDefinition> wanted = [.. definitions];
        foreach (PianoNoteViewModel note in Editor.Notes)
        {
            note.IsSelected = wanted.Contains(note.Definition);
        }

        onSelectionChanged();
    }

    private void deleteSelection(string descriptionKey)
    {
        HashSet<NoteDefinition> selected = [.. Editor.Notes.Where(note => note.IsSelected).Select(note => note.Definition)];
        if (selected.Count == 0)
        {
            return;
        }

        Editor.ApplyBulkEdit(clip => clip.Notes.RemoveAll(selected.Contains), descriptionKey);
        onSelectionChanged();
    }

    private int rowIndexOf(int noteNumber)
    {
        for (int rowIndex = 0; rowIndex < Rows.Count; rowIndex++)
        {
            if (Rows[rowIndex].NoteNumber == noteNumber)
            {
                return rowIndex;
            }
        }

        return -1;
    }

    private void selectRowByNoteNumber(int noteNumber)
    {
        if (Rows.FirstOrDefault(row => row.NoteNumber == noteNumber) is { } row)
        {
            SelectedRow = row;
        }
    }

    // Beginn des ersten Schritts und Länge des Bereichs, auf ganze Schläge aufgerundet: Wer einen Takt mit Pause am Ende
    // kopiert, reiht ganze Takte.
    private (double StartBeat, double SpanBeats) selectionRange(List<PianoNoteViewModel> notes)
    {
        double firstBeat = double.MaxValue;
        double endBeat = double.MinValue;
        foreach (PianoNoteViewModel note in notes)
        {
            double stepBeats = stepBeatsFor(note.NoteNumber);
            double slotBeat = DrumPatternEditing.StepOf(note.Definition, stepBeats) * stepBeats;
            firstBeat = Math.Min(firstBeat, slotBeat);
            endBeat = Math.Max(endBeat, slotBeat + stepBeats);
        }

        return (firstBeat, Math.Max(1.0, Math.Ceiling(endBeat - firstBeat - 1e-6)));
    }

    // Ein Schritt der Auswahl (Strg+Pfeile): das Raster der Zeile ihres ersten Schlags.
    private double selectionStepBeats() => Editor.Notes.FirstOrDefault(note => note.IsSelected) is { } first ? stepBeatsFor(first.NoteNumber) : StepBeats;

    private static void replaceAndAdd(MidiClipDefinition clip, List<NoteDefinition> notes, double stepBeats)
    {
        HashSet<(int NoteNumber, int Step)> keys = [.. notes.Select(note => (note.NoteNumber, DrumPatternEditing.StepOf(clip, note, stepBeats)))];
        clip.Notes.RemoveAll(note => keys.Contains((note.NoteNumber, DrumPatternEditing.StepOf(clip, note, stepBeats))));
        clip.Notes.AddRange(notes);
        DrumPatternEditing.DropUnusedConditions(clip, notes);
    }

    private List<MenuEntryViewModel> targetEntries(DrumRowViewModel row, Action<int> apply, bool isEnabled)
    {
        IEnumerable<int> candidates = Rows.Select(candidate => candidate.NoteNumber).Concat(KitNoteNumbers);
        return [.. candidates.Distinct().Where(noteNumber => noteNumber != row.NoteNumber).OrderBy(SortKey)
            .Select(noteNumber => MenuEntryViewModel.Item(SoundName(noteNumber), new RelayCommand(() => apply(noteNumber), () => isEnabled)))];
    }

    private string selectionStatusText(int selectedCount)
        => string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_SelectionStatus"], selectedCount);

    // ===== Werte der Auswahl gemeinsam ändern =====

    private void beginLaneGroupCheck()
    {
        _isLaneGroupChecked = false;
        _laneGroup = null;
    }

    // Beginnt das Zeichnen auf einem ausgewählten Schlag und sind weitere ausgewählt, ändern sich alle gemeinsam:
    // Anschlag, Wahrscheinlichkeit und Panorama relativ, Verschiebung und Wirbel auf denselben Wert.
    private bool tryApplyLaneGroup(ref int step)
    {
        if (!_isLaneGroupChecked)
        {
            _isLaneGroupChecked = true;
            if (_selectedRow is not null && _hits.TryGetValue((_selectedRow.NoteNumber, step), out PianoNoteViewModel? anchor) && anchor.IsSelected && SelectedHitCount > 1)
            {
                Dictionary<PianoNoteViewModel, NoteDefinition> origins = [];
                foreach (PianoNoteViewModel note in Editor.Notes.Where(note => note.IsSelected))
                {
                    origins[note] = note.Definition.Clone();
                }

                _laneGroup = new LaneGroupEdit(anchor, step, origins);
            }
        }

        if (_laneGroup is { } group)
        {
            // Gezeichnet wird immer am Anker; seitliches Ziehen ändert nichts anderes.
            step = group.AnchorStep;
            return true;
        }

        return false;
    }

    private void propagateLaneGroup()
    {
        if (_laneGroup is not { } group)
        {
            return;
        }

        NoteDefinition anchorOrigin = group.Origins[group.Anchor];
        double anchorNudge = (group.Anchor.StartBeat / LaneStepBeats) - group.AnchorStep;
        foreach ((PianoNoteViewModel note, NoteDefinition origin) in group.Origins)
        {
            if (ReferenceEquals(note, group.Anchor))
            {
                continue;
            }

            switch (_activeLane)
            {
                case DrumValueLane.Velocity:
                    note.Velocity = Math.Clamp(origin.Velocity + (group.Anchor.Velocity - anchorOrigin.Velocity), 0.02, 1.0);
                    break;
                case DrumValueLane.Probability:
                    note.Probability = Math.Round(Math.Clamp(origin.Probability + (group.Anchor.Probability - anchorOrigin.Probability), 0.0, 1.0) * 20.0) / 20.0;
                    break;
                case DrumValueLane.Nudge:
                    double stepBeats = stepBeatsFor(note.NoteNumber);
                    note.StartBeat = Math.Max(0.0, (DrumPatternEditing.StepOf(origin, stepBeats) + anchorNudge) * stepBeats);
                    break;
                case DrumValueLane.Pan:
                    note.Pan = Math.Round(Math.Clamp(origin.Pan + (group.Anchor.Pan - anchorOrigin.Pan), -1.0, 1.0), 2);
                    break;
                default:
                    note.Repeats = group.Anchor.Repeats;
                    break;
            }
        }
    }

    /// <summary>Gemeinsame Werte-Änderung der Auswahl: Anker-Schlag, sein Schritt und die Werte aller vor dem Zeichnen.</summary>
    private sealed record LaneGroupEdit(PianoNoteViewModel Anchor, int AnchorStep, Dictionary<PianoNoteViewModel, NoteDefinition> Origins);
}
