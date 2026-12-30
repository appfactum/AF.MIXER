using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>
/// Drum-Spuren mit eigener Länge: Das kurze Muster wiederholt sich bis zum Clip-Ende, Änderungen gelten überall, auf
/// Wunsch „nur hier“, und Schläge können nur in bestimmten Durchläufen spielen.
/// </summary>
public sealed partial class DrumEditorViewModel
{
    private const int MaximumCycleBars = 64;
    private static readonly int[] OfferedBarCounts = [1, 2, 3, 4, 8, 16];
    private static readonly int[] OfferedBeatCounts = [1, 2, 3, 5, 6, 7];
    private static readonly int[] OfferedPassIntervals = [2, 3, 4, 8];

    private readonly HashSet<(int NoteNumber, int Step)> _silentCells = [];
    private readonly HashSet<(int NoteNumber, int Step)> _onlyHereCells = [];
    private MidiClipDefinition? _lengthDragOrigin;
    private int _lengthDragNoteNumber;
    private double _lengthDragBeats;

    /// <summary>Hinweis, nach wie vielen Takten alle Spuren wieder gemeinsam beginnen; leer, wenn alles in den Clip passt.</summary>
    public string CycleHint
    {
        get
        {
            if (Editor.Clip?.Definition is not { DrumLanes: { } lanes } clip || lanes.TrueForAll(lane => fitsInto(lane.LengthBeats, clip.LengthBeats)))
            {
                return string.Empty;
            }

            return commonCycleBeats() is double cycleBeats
                ? string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_CycleHint"], LengthText(cycleBeats))
                : _localizationService["DrumEditor_CycleTooLong"];
        }
    }

    // ===== Zustand der Felder =====

    /// <summary>Eigene Länge der Zeile in Schlägen oder null.</summary>
    public double? RowLengthBeats(int rowIndex)
        => rowIndex >= 0 && rowIndex < Rows.Count && Editor.Clip?.Definition is { } clip ? DrumLanes.Find(clip, Rows[rowIndex].NoteNumber)?.LengthBeats : null;

    /// <summary>True, wenn das Feld nur eine Wiederholung des Musters zeigt.</summary>
    public bool IsRepeatedCell(int rowIndex, int step) => RowLengthBeats(rowIndex) is double lengthBeats && StepStartBeat(rowIndex, step) >= lengthBeats - 1e-6;

    /// <summary>True, wenn hier ein Schlag des Musters liegt, der in diesem Durchlauf ausgelassen wird.</summary>
    public bool IsSilentCell(int rowIndex, int step) => rowIndex < Rows.Count && _silentCells.Contains((Rows[rowIndex].NoteNumber, step));

    /// <summary>True, wenn der Schlag nur in diesem Durchlauf so spielt.</summary>
    public bool IsOnlyHereCell(int rowIndex, int step) => rowIndex < Rows.Count && _onlyHereCells.Contains((Rows[rowIndex].NoteNumber, step));

    // ===== Länge =====

    /// <summary>Menü der Länge einer Zeile.</summary>
    public IReadOnlyList<MenuEntryViewModel> BuildLengthMenu(DrumRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (Editor.Clip?.Definition is not { } clip)
        {
            return [];
        }

        double beatsPerBar = Math.Max(1, Editor.BeatsPerBar);
        double? ownLength = DrumLanes.Find(clip, row.NoteNumber)?.LengthBeats;
        MenuEntryViewModel lengthEntry(double lengthBeats)
            => MenuEntryViewModel.Item(LengthText(lengthBeats), new RelayCommand(() => SetRowLength(row, lengthBeats)), ownLength is double own && Math.Abs(own - lengthBeats) < 1e-6);

        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Item(_localizationService["DrumEditor_LengthLikeClip"], new RelayCommand(() => SetRowLength(row, clip.LengthBeats)), ownLength is null),
            MenuEntryViewModel.Separator(),
            .. OfferedBarCounts.Select(barCount => barCount * beatsPerBar).Where(lengthBeats => lengthBeats < clip.LengthBeats - 1e-6).Select(lengthEntry),
        ];
        List<MenuEntryViewModel> oddEntries = [.. OfferedBeatCounts.Select(beatCount => (double)beatCount)
            .Where(lengthBeats => !fitsInto(beatsPerBar, lengthBeats) && lengthBeats < clip.LengthBeats - 1e-6).Select(lengthEntry)];
        if (oddEntries.Count > 0)
        {
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["DrumEditor_LengthOdd"], oddEntries));
        }

        if (!Editor.IsExternalClip)
        {
            // Länger als der Clip: Er wächst mit, alle anderen Spuren wiederholen sich darin.
            List<MenuEntryViewModel> longerEntries = [.. OfferedBarCounts.Select(barCount => barCount * beatsPerBar)
                .Where(lengthBeats => lengthBeats > clip.LengthBeats + 1e-6).Select(lengthEntry)];
            if (longerEntries.Count > 0)
            {
                entries.Add(MenuEntryViewModel.Submenu(_localizationService["DrumEditor_LengthExtendClip"], longerEntries));
            }

            if (CycleHint.Length > 0 && commonCycleBeats() is double cycleBeats && cycleBeats > clip.LengthBeats + 1e-6)
            {
                entries.Add(MenuEntryViewModel.Separator());
                entries.Add(MenuEntryViewModel.Item(
                    string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_ExtendToCycle"], LengthText(cycleBeats)), new RelayCommand(ExtendClipToCycle)));
            }
        }

        return entries;
    }

    /// <summary>Setzt die eigene Länge einer Zeile; ab Clip-Länge läuft sie wieder mit dem Clip. Ist sie länger, wächst der Clip.</summary>
    public void SetRowLength(DrumRowViewModel row, double lengthBeats)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!IsActive)
        {
            return;
        }

        int noteNumber = row.NoteNumber;
        double stepBeats = StepBeats;
        bool growsClip = !Editor.IsExternalClip && lengthBeats > Editor.ClipLengthBeats + 1e-6;
        Editor.EditDrumLanes(clip =>
        {
            if (growsClip)
            {
                DrumLanes.ExtendClip(clip, lengthBeats, stepBeats);
            }

            DrumLanes.SetLength(clip, noteNumber, lengthBeats, stepBeats);
        }, "Edit_DrumLaneLength");
    }

    /// <summary>Verlängert den Clip, bis alle Spuren gemeinsam aufgehen.</summary>
    public void ExtendClipToCycle()
    {
        if (IsActive && !Editor.IsExternalClip && commonCycleBeats() is double cycleBeats)
        {
            double stepBeats = StepBeats;
            Editor.EditDrumLanes(clip => DrumLanes.ExtendClip(clip, cycleBeats, stepBeats), "Edit_DrumLaneLength");
        }
    }

    /// <summary>Beginnt das Ziehen am Ende des Musters.</summary>
    public void BeginLengthDrag(int rowIndex)
    {
        if (!IsActive || rowIndex < 0 || rowIndex >= Rows.Count || Editor.Clip is not { } clip)
        {
            return;
        }

        SelectedRow = Rows[rowIndex];
        Editor.BeginGesture();
        _lengthDragOrigin = clip.Definition.Clone();
        _lengthDragNoteNumber = Rows[rowIndex].NoteNumber;
        _lengthDragBeats = -1.0;
    }

    /// <summary>Neue Länge beim Ziehen; sie rastet auf ganze Schritte ein. Zurückziehen bringt Gekürztes wieder.</summary>
    public void DragLengthTo(double lengthBeats)
    {
        if (_lengthDragOrigin is not { } origin || Editor.Clip is not { } clip)
        {
            return;
        }

        double stepBeats = stepBeatsFor(_lengthDragNoteNumber);
        double snappedBeats = Math.Clamp(Math.Round(lengthBeats / stepBeats), 1.0, Math.Max(1, stepCountFor(stepBeats))) * stepBeats;
        if (Math.Abs(snappedBeats - _lengthDragBeats) < 1e-9)
        {
            return;
        }

        _lengthDragBeats = snappedBeats;
        MidiClipDefinition edited = origin.Clone();
        DrumLanes.SetLength(edited, _lengthDragNoteNumber, snappedBeats, StepBeats);
        clip.Definition.Rondo = edited.Rondo;
        clip.Definition.DrumLanes = edited.DrumLanes;
        clip.Definition.Notes = edited.Notes;
        Editor.SyncNotes();
    }

    /// <summary>Beendet das Ziehen (ein Rückgängig-Schritt).</summary>
    public void EndLengthDrag()
    {
        if (_lengthDragOrigin is not null)
        {
            _lengthDragOrigin = null;
            Editor.CompleteGesture("Edit_DrumLaneLength");
        }
    }

    /// <summary>Bricht das Ziehen ab (Esc).</summary>
    public void CancelLengthDrag()
    {
        if (_lengthDragOrigin is not null)
        {
            _lengthDragOrigin = null;
            Editor.CancelGesture();
            RefreshFromNotes();
        }
    }

    /// <summary>Länge als Text: „2 Takte“, „3 Viertel“ oder „13 Schritte“.</summary>
    /// <param name="lengthBeats">Länge in Schlägen.</param>
    /// <param name="rowStepBeats">Schrittweite der Zeile; null = die des Editors.</param>
    public string LengthText(double lengthBeats, double? rowStepBeats = null)
    {
        double beatsPerBar = Math.Max(1, Editor.BeatsPerBar);
        (double count, string singularKey, string pluralKey) = fitsInto(beatsPerBar, lengthBeats)
            ? (lengthBeats / beatsPerBar, "DrumEditor_LengthBar", "DrumEditor_LengthBars")
            : fitsInto(1.0, lengthBeats)
                ? (lengthBeats, "DrumEditor_LengthBeat", "DrumEditor_LengthBeats")
                : (lengthBeats / (rowStepBeats ?? StepBeats), "DrumEditor_LengthStep", "DrumEditor_LengthSteps");
        return string.Format(CultureInfo.CurrentCulture, _localizationService[Math.Abs(count - 1.0) < 1e-6 ? singularKey : pluralKey], Math.Round(count, 2));
    }

    // ===== Ausnahmen und Durchläufe =====

    /// <summary>Setzt oder löscht einen Schlag nur in diesem Durchlauf (Alt+Klick).</summary>
    public void ToggleOnlyHere(int rowIndex, int step)
    {
        BeginPaint(rowIndex, step, erase: false, onlyThisPass: true);
        EndPaint();
    }

    /// <summary>Löscht die ausgewählten Schläge nur in ihrem Durchlauf.</summary>
    public void DeleteSelectionOnlyHere()
    {
        HashSet<NoteDefinition> selected = [.. Editor.Notes.Where(note => note.IsSelected).Select(note => note.Definition)];
        if (selected.Count > 0)
        {
            Editor.ApplyBulkEdit(clip => clip.Notes.RemoveAll(selected.Contains), "Edit_DrumOnlyHere", onlyThisPass: true);
            onSelectionChanged();
        }
    }

    /// <summary>Löst die ausgewählten Schläge vom Muster („Nur hier“) oder verbindet sie wieder damit.</summary>
    public void SetSelectionOnlyHere(bool isOnlyHere)
    {
        List<NoteDefinition> selected = [.. Editor.Notes.Where(note => note.IsSelected).Select(note => note.Definition)];
        double stepBeats = StepBeats;
        Editor.EditDrumLanes(clip =>
        {
            foreach (NoteDefinition note in selected)
            {
                DrumLanes.SetOnlyHere(clip, note, isOnlyHere, stepBeats);
            }

            foreach (int noteNumber in selected.Select(note => note.NoteNumber).Distinct().ToList())
            {
                DrumLanes.Recompose(clip, noteNumber, stepBeats);
            }
        }, "Edit_DrumOnlyHere");
    }

    /// <summary>Legt fest, in welchen Durchläufen die ausgewählten Schläge spielen; null = in jedem.</summary>
    public void SetSelectionPasses(DrumPassCondition? condition)
    {
        if (Editor.Clip?.Definition is not { } clip)
        {
            return;
        }

        List<PianoNoteViewModel> targets = [.. Editor.Notes.Where(note => note.IsSelected && DrumLanes.Find(clip, note.NoteNumber) is not null && !DrumLanes.IsOnlyHere(clip, note.Definition))];
        if (targets.Count == 0)
        {
            return;
        }

        Editor.BeginGesture();
        foreach (PianoNoteViewModel target in targets)
        {
            target.Definition.PassCondition = condition;
        }

        Editor.NotifyNotesEditedDuringGesture();
        Editor.CompleteGesture("Edit_DrumPasses");
    }

    // ===== intern =====

    private static bool fitsInto(double partBeats, double wholeBeats) => Math.Abs((wholeBeats / partBeats) - Math.Round(wholeBeats / partBeats)) < 1e-6;

    private double? commonCycleBeats()
        => Editor.Clip?.Definition is { } clip ? DrumLanes.CommonCycleBeats(clip, Math.Max(1, Editor.BeatsPerBar), MaximumCycleBars * Math.Max(1, Editor.BeatsPerBar)) : null;

    private bool hasOwnLength(int noteNumber) => Editor.Clip?.Definition is { } clip && DrumLanes.Find(clip, noteNumber) is not null;

    // Merkt sich, welche Felder ausgelassene Schläge und Ausnahmen zeigen.
    private void refreshLaneCells()
    {
        _silentCells.Clear();
        _onlyHereCells.Clear();
        if (!IsActive || Editor.Clip?.Definition is not { DrumLanes: { } lanes } clip)
        {
            return;
        }

        foreach (DrumLanePattern lane in lanes)
        {
            foreach (DrumLaneHit hit in DrumLanes.Compose(lane, clip.LengthBeats))
            {
                (int NoteNumber, int Step) cell = (lane.NoteNumber, (int)Math.Round(hit.StartBeat / stepBeatsFor(lane.NoteNumber)));
                if (hit.IsSilent)
                {
                    _silentCells.Add(cell);
                }
                else if (hit.Override is not null)
                {
                    _onlyHereCells.Add(cell);
                }
            }
        }
    }

    private void refreshRowLength(DrumRowViewModel row)
    {
        double? ownLength = Editor.Clip?.Definition is { } clip ? DrumLanes.Find(clip, row.NoteNumber)?.LengthBeats : null;
        row.HasOwnLength = ownLength is not null;
        row.LengthText = ownLength is double lengthBeats ? LengthText(lengthBeats, stepBeatsFor(row.NoteNumber)) : _localizationService["DrumEditor_LengthClip"];
    }

    private IReadOnlyList<CardChoiceViewModel> createLaneChoices(PianoNoteViewModel hit)
        => !hasOwnLength(hit.NoteNumber)
            ? []
            :
            [
                new CardChoiceViewModel(_localizationService["Card_AppliesTo"], "Help_CardAppliesTo",
                [
                    new CardOptionViewModel(_localizationService["Card_AppliesEverywhere"], () => !isOnlyHere(hit), () => SetSelectionOnlyHere(false)),
                    new CardOptionViewModel(_localizationService["Card_AppliesHere"], () => isOnlyHere(hit), () => SetSelectionOnlyHere(true)),
                ]),
            ];

    private IReadOnlyList<MenuEntryViewModel> createLaneEntries(PianoNoteViewModel hit)
    {
        if (!hasOwnLength(hit.NoteNumber))
        {
            return [];
        }

        MenuEntryViewModel deleteEntry = MenuEntryViewModel.Item(_localizationService["Card_DeleteOnlyHere"], new RelayCommand(DeleteSelectionOnlyHere));
        if (!IsAtLeastStandard)
        {
            return [deleteEntry];
        }

        MenuEntryViewModel passEntry(string title, DrumPassCondition? condition)
            => MenuEntryViewModel.Item(title, new RelayCommand(() => SetSelectionPasses(condition), () => !isOnlyHere(hit)), hit.Definition.PassCondition == condition);
        return
        [
            deleteEntry,
            MenuEntryViewModel.Submenu(_localizationService["Card_Passes"],
            [
                passEntry(_localizationService["Card_PassAlways"], null),
                MenuEntryViewModel.Separator(),
                .. OfferedPassIntervals.Select(interval => passEntry(
                    string.Format(CultureInfo.CurrentCulture, _localizationService["Card_PassEveryNth"], interval), new DrumPassCondition(DrumPassRule.EveryNth, interval, interval - 1))),
                passEntry(_localizationService["Card_PassAlternateFirst"], new DrumPassCondition(DrumPassRule.EveryNth, 2, 0)),
                MenuEntryViewModel.Separator(),
                passEntry(_localizationService["Card_PassOnlyFirst"], new DrumPassCondition(DrumPassRule.OnlyFirst)),
                passEntry(_localizationService["Card_PassOnlyLast"], new DrumPassCondition(DrumPassRule.OnlyLast)),
                passEntry(_localizationService["Card_PassExceptFirst"], new DrumPassCondition(DrumPassRule.ExceptFirst)),
                passEntry(_localizationService["Card_PassExceptLast"], new DrumPassCondition(DrumPassRule.ExceptLast)),
            ]),
        ];
    }

    private IReadOnlyList<MenuEntryViewModel> createEmptyLaneCellEntries(int rowIndex, int step)
        => !hasOwnLength(Rows[rowIndex].NoteNumber)
            ? []
            :
            [
                MenuEntryViewModel.Item(_localizationService["Card_SetOnlyHere"], new RelayCommand(() => ToggleOnlyHere(rowIndex, step))),
                .. IsSilentCell(rowIndex, step)
                    ? [MenuEntryViewModel.Item(_localizationService["Card_PlayAlwaysAgain"], new RelayCommand(() =>
                    {
                        BeginPaint(rowIndex, step, erase: false);
                        EndPaint();
                    }))]
                    : (IEnumerable<MenuEntryViewModel>)[],
                MenuEntryViewModel.Separator(),
            ];

    private bool isOnlyHere(PianoNoteViewModel hit) => Editor.Clip?.Definition is { } clip && DrumLanes.IsOnlyHere(clip, hit.Definition);
}
