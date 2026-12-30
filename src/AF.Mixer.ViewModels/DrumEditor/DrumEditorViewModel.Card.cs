using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>Bedienkarte des Drum-Editors: Werte und Befehle der ausgewählten Schläge.</summary>
public sealed partial class DrumEditorViewModel
{
    private const double GhostHitVelocity = 0.3;

    /// <summary>Ein Rechtsklick löscht sofort, statt die Bedienkarte zu öffnen (Einstellung).</summary>
    public bool DeletesOnRightClick => Editor.DeletesOnRightClick();

    /// <summary>
    /// Bedienkarte für die ausgewählten Schläge. Ist der angeklickte Schlag nicht ausgewählt, wird er es zuerst.
    /// </summary>
    /// <param name="rowIndex">Zeile.</param>
    /// <param name="step">Schritt.</param>
    /// <returns>Die Karte oder null, wenn dort kein Schlag ist.</returns>
    public EditorCardViewModel? CreateHitCard(int rowIndex, int step)
    {
        if (!IsActive || HitAt(rowIndex, step) is not { } hit)
        {
            return null;
        }

        if (!hit.IsSelected)
        {
            SelectOnly(rowIndex, step);
        }

        NoteValueSession session = new(Editor, hit);
        void auditionHit()
        {
            Editor.SendLiveNote(true, hit.NoteNumber, hit.Velocity);
            Editor.SendLiveNote(false, hit.NoteNumber, 0.0);
        }

        EditorCardViewModel? card = null;
        void onNotesChanged(object? sender, EventArgs eventArguments)
        {
            if (session.IsAlive)
            {
                card?.Refresh();
            }
            else
            {
                card?.Close();
            }
        }

        Func<string, string> shortcut = Editor.ShortcutTextProvider;
        card = new EditorCardViewModel(() => hitCardTitle(hit), () => Editor.NotesChanged -= onNotesChanged)
        {
            Buttons =
            [
                new CardButtonViewModel(_localizationService["Card_Cut"], "\uE8C6", CutSelectionCommand, shortcut("edit.cut")),
                new CardButtonViewModel(_localizationService["Card_Copy"], "\uE8C8", CopySelectionCommand, shortcut("edit.copy")),
                new CardButtonViewModel(_localizationService["Card_Paste"], "\uE77F", PasteCommand, shortcut("edit.paste")),
                new CardButtonViewModel(_localizationService["Menu_Duplicate"], "2×", DuplicateSelectionCommand, shortcut("edit.duplicate")),
                new CardButtonViewModel(_localizationService["Card_Mute"], "\uE74F", new RelayCommand(() => Editor.ToggleMute("Edit_MuteHits")), keepsCardOpen: true, isActiveProvider: () => hit.IsMuted),
                new CardButtonViewModel(_localizationService["Card_Delete"], "\uE74D", DeleteSelectionCommand, shortcut("edit.delete")),
            ],
            Sliders = createHitSliders(session, auditionHit),
            Choices = IsAtLeastStandard ? [Editor.CreateRepeatChoice(session, "Edit_DrumRoll", auditionHit), .. createLaneChoices(hit)] : createLaneChoices(hit),
            Entries =
            [
                .. createLaneEntries(hit),
                MenuEntryViewModel.Submenu(_localizationService["Card_Select"],
                [
                    MenuEntryViewModel.Action(_localizationService["Card_SelectAll"], SelectAllHitsCommand, shortcut("edit.selectAll"), string.Empty),
                    MenuEntryViewModel.Item(_localizationService["DrumEditor_SelectRowHits"], new RelayCommand(() => SelectRowHits(Rows[rowIndex], addToSelection: false), () => rowIndex < Rows.Count)),
                    MenuEntryViewModel.Item(_localizationService["Card_SelectWeaker"], new RelayCommand(() => selectWeakerHits(hit))),
                ]),
                MenuEntryViewModel.Item(_localizationService["Card_GhostHit"], new RelayCommand(() => addGhostHitBefore(rowIndex, step), () => step > 0 && HitAt(rowIndex, step - 1) is null)),
                MenuEntryViewModel.Action(_localizationService["Editor_Humanize"], Editor.HumanizeCommand, string.Empty, "Help_Humanize"),
            ],
        };
        Editor.NotesChanged += onNotesChanged;
        return card;
    }

    /// <summary>Menü der leeren Fläche des Rasters.</summary>
    /// <param name="rowIndex">Zeile unter der Maus.</param>
    /// <param name="step">Schritt unter der Maus.</param>
    public IReadOnlyList<MenuEntryViewModel> BuildEmptyCellMenu(int rowIndex, int step)
        =>
        [
            .. createEmptyLaneCellEntries(rowIndex, step),
            MenuEntryViewModel.Item(_localizationService["Card_PasteHere"], new RelayCommand(
                () =>
                {
                    MoveCursor(rowIndex - _cursorRowIndex, step - _cursorStep);
                    PasteAtCursor();
                },
                () => DrumClipboard.Hits.Count > 0)),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Action(_localizationService["Card_SelectAll"], SelectAllHitsCommand, Editor.ShortcutTextProvider("edit.selectAll"), string.Empty),
            MenuEntryViewModel.Item(_localizationService["DrumEditor_SelectRowHits"], new RelayCommand(() => SelectRowHits(Rows[rowIndex], addToSelection: false), () => Rows[rowIndex].HitCount > 0)),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Item(_localizationService["DrumEditor_RepeatBar"], RepeatBarCommand),
            MenuEntryViewModel.Item(_localizationService["Editor_ZoomToFit"], Editor.ZoomToFitCommand),
        ];

    private IReadOnlyList<CardSliderViewModel> createHitSliders(NoteValueSession session, Action onCompleted)
    {
        static string percent(double value) => Math.Round(value * 100.0).ToString(CultureInfo.InvariantCulture) + " %";
        double nudgeOf(NoteDefinition note)
        {
            double stepBeats = stepBeatsFor(note.NoteNumber);
            return (note.StartBeat / stepBeats) - DrumPatternEditing.StepOf(note, stepBeats);
        }

        // Der Schritt eines Schlags ändert sich beim Verschieben nicht (höchstens ± 0,45): StepOf bleibt gültig.
        void setNudge(PianoNoteViewModel target, double nudge)
        {
            double stepBeats = stepBeatsFor(target.NoteNumber);
            target.StartBeat = Math.Max(0.0, (DrumPatternEditing.StepOf(target.Definition, stepBeats) + nudge) * stepBeats);
        }

        CardSliderViewModel velocitySlider = session.Slider(
            _localizationService["DrumEditor_LaneVelocity"], "Help_CardVelocity", (0.02, 1.0, 0.01),
            note => note.Velocity, (target, value) => target.Velocity = value, percent, "Edit_DrumVelocity", onCompleted);
        return !IsAtLeastStandard
            ? [velocitySlider]
            :
            [
                velocitySlider,
                session.Slider(
                    _localizationService["DrumEditor_LaneProbability"], "Help_CardProbability", (0.0, 1.0, 0.05),
                    note => note.Probability, (target, value) => target.Probability = value, percent, "Edit_DrumProbability"),
                session.Slider(
                    _localizationService["DrumEditor_LaneNudge"], "Help_CardNudge", (-MaximumNudge, MaximumNudge, 0.01),
                    nudgeOf, setNudge, value => signed(value * 100.0) + " %", "Edit_DrumNudge"),
                session.Slider(
                    _localizationService["DrumEditor_LanePan"], "Help_CardPan", (-1.0, 1.0, 0.05),
                    note => note.Pan, (target, value) => target.Pan = value, panText, "Edit_DrumPan", onCompleted),
            ];
    }

    private static string signed(double value)
    {
        double rounded = Math.Round(value);
        return (rounded > 0.0 ? "+" : string.Empty) + (rounded == 0.0 ? "0" : rounded.ToString(CultureInfo.InvariantCulture));
    }

    private string panText(double pan)
    {
        double percent = Math.Round(Math.Abs(pan) * 100.0);
        return percent < 1.0
            ? _localizationService["Card_PanCenter"]
            : string.Format(CultureInfo.InvariantCulture, _localizationService[pan < 0.0 ? "Card_PanLeft" : "Card_PanRight"], percent);
    }

    private void addGhostHitBefore(int rowIndex, int step)
    {
        if (step <= 0 || rowIndex >= Rows.Count || HitAt(rowIndex, step - 1) is not null)
        {
            return;
        }

        Editor.BeginGesture();
        AddHit(rowIndex, step - 1, GhostHitVelocity);
        Editor.CompleteGesture("Edit_DrumSteps");
    }

    // Wählt alle Schläge desselben Klangs, die höchstens so laut sind wie der angeklickte (Geister-Schläge gemeinsam einstellen).
    private void selectWeakerHits(PianoNoteViewModel reference)
    {
        foreach (PianoNoteViewModel note in Editor.Notes)
        {
            note.IsSelected = note.NoteNumber == reference.NoteNumber && note.Velocity <= reference.Velocity + 1e-6;
        }

        onSelectionChanged();
    }

    private string hitCardTitle(PianoNoteViewModel hit)
    {
        int selectedCount = SelectedHitCount;
        return selectedCount > 1
            ? string.Format(CultureInfo.CurrentCulture, _localizationService["Card_HitsSelected"], selectedCount)
            : SoundName(hit.NoteNumber);
    }
}
