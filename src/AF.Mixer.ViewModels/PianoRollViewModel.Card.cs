using AF.Mixer.Model;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Bedienkarte, Zwischenablage und Noten-Befehle der Piano-Roll. Die Karte erscheint beim Klick auf eine ausgewählte Note
/// oder bei kurzem Rechtsklick; ihre Regler wirken auf alle ausgewählten Noten.
/// </summary>
public sealed partial class PianoRollViewModel
{
    private const double StrumStepBeats = 0.04;

    // Letztes Einfügen: Bleibt die Einfügestelle gleich, reiht sich das nächste Mal dahinter.
    private (double TargetBeat, double NextBeat, IReadOnlyList<NoteClipboardEntry> Notes, ClipViewModel Clip)? _lastPaste;

    /// <summary>Ein Rechtsklick löscht sofort, statt die Bedienkarte zu öffnen (Einstellung; vom Hauptfenster gesetzt).</summary>
    public Func<bool> DeletesOnRightClick { get; set; } = () => false;

    /// <summary>Clip abspielen und wiederholen; null im Spielplatz (dort läuft der Platz über seine eigene Taste).</summary>
    public ClipAuditionViewModel? Audition { get; set; }

    /// <summary>True, wenn sich der Clip im Editor abspielen lässt.</summary>
    public bool HasAudition => Audition is not null;

    /// <summary>Text des Kürzels eines Befehls (vom Hauptfenster gesetzt).</summary>
    public Func<string, string> ShortcutTextProvider { get; set; } = _ => string.Empty;

    /// <summary>Kopiert die ausgewählten Noten.</summary>
    public IRelayCommand CopySelectedCommand => field ??= new RelayCommand(() => copySelected());

    /// <summary>Schneidet die ausgewählten Noten aus.</summary>
    public IRelayCommand CutSelectedCommand => field ??= new RelayCommand(cutSelected);

    /// <summary>Fügt die Zwischenablage an der Abspielposition ein.</summary>
    public IRelayCommand PasteCommand => field ??= new RelayCommand(() => PasteNotes(), () => CanPasteNotes);

    /// <summary>Schaltet die ausgewählten Noten stumm oder wieder ein.</summary>
    public IRelayCommand ToggleMuteSelectedCommand => field ??= new RelayCommand(toggleMuteSelected);

    /// <summary>Fügt ausgewählte Noten gleicher Tonhöhe zusammen.</summary>
    public IRelayCommand JoinSelectedCommand => field ??= new RelayCommand(
        () => editSelection(NoteEditing.Join, "Edit_JoinNotes"),
        () => NoteEditing.CanJoin(Notes.Where(note => note.IsSelected).Select(note => note.Definition)));

    /// <summary>Streifen mit der Anschlagstärke unter den Noten zeigen.</summary>
    public bool IsVelocityLaneVisible { get; set => SetProperty(ref field, value); } = true;

    /// <summary>Song-Übersicht und Akkordspur über den Noten zeigen (nur, wenn genug Platz ist).</summary>
    public bool AreOverviewLanesVisible { get; set => SetProperty(ref field, value); } = true;

    /// <summary>True, wenn sich hier Noten einfügen lassen.</summary>
    public bool CanPasteNotes => _clip is not null && hasOwner() && NoteClipboard.Notes.Count > 0;

    /// <summary>
    /// Fügt die Zwischenablage ein und wählt das Eingefügte aus. Ohne Stelle gilt die Abspielposition; liegt sie nicht im
    /// Clip, die Stelle, von der kopiert wurde. Mehrmals einfügen reiht hintereinander.
    /// </summary>
    /// <param name="atBeat">Stelle im Clip (Mausposition) oder null.</param>
    public void PasteNotes(double? atBeat = null)
    {
        if (!CanPasteNotes || _clip is null)
        {
            return;
        }

        IReadOnlyList<NoteClipboardEntry> entries = NoteClipboard.Notes;
        double targetBeat = EditGrid.SnapDown(Math.Max(0.0, atBeat ?? (_playheadBeat >= 0.0 ? _playheadBeat : NoteClipboard.OriginBeat)), GridBeats);
        double startBeat = targetBeat;
        if (atBeat is null && _lastPaste is { } lastPaste && ReferenceEquals(lastPaste.Notes, entries) && ReferenceEquals(lastPaste.Clip, _clip)
            && Math.Abs(lastPaste.TargetBeat - targetBeat) < 1e-9)
        {
            startBeat = lastPaste.NextBeat;
        }

        List<NoteDefinition> pastedNotes = [.. entries.Select(entry =>
        {
            NoteDefinition copy = entry.Note.Clone();
            copy.StartBeat = startBeat + entry.OffsetBeats;
            return copy;
        })];
        ApplyBulkEdit(clip => clip.Notes.AddRange(pastedNotes), "Edit_PasteNotes");
        selectDefinitions(pastedNotes);
        _lastPaste = atBeat is null ? (targetBeat, startBeat + NoteClipboard.SpanBeats, entries, _clip) : null;
    }

    /// <summary>
    /// Bedienkarte für die ausgewählten Noten. Ist <paramref name="note"/> nicht ausgewählt, wird sie es zuerst.
    /// </summary>
    /// <param name="note">Angeklickte Note; ihre Werte zeigen die Regler.</param>
    public EditorCardViewModel? CreateNoteCard(PianoNoteViewModel note)
    {
        ArgumentNullException.ThrowIfNull(note);
        if (_clip is null || !hasOwner() || !Notes.Contains(note))
        {
            return null;
        }

        if (!note.IsSelected)
        {
            SelectOnly(note);
        }

        NoteValueSession session = new(this, note);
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

        card = new EditorCardViewModel(() => selectionTitle(note), () => NotesChanged -= onNotesChanged)
        {
            Buttons =
            [
                new CardButtonViewModel(TextProvider("Card_Cut"), "\uE8C6", CutSelectedCommand, ShortcutTextProvider("edit.cut")),
                new CardButtonViewModel(TextProvider("Card_Copy"), "\uE8C8", CopySelectedCommand, ShortcutTextProvider("edit.copy")),
                new CardButtonViewModel(TextProvider("Card_Paste"), "\uE77F", PasteCommand, ShortcutTextProvider("edit.paste")),
                new CardButtonViewModel(TextProvider("Menu_Duplicate"), "2×", DuplicateSelectedCommand, ShortcutTextProvider("edit.duplicate")),
                new CardButtonViewModel(TextProvider("Card_Mute"), "\uE74F", ToggleMuteSelectedCommand, keepsCardOpen: true, isActiveProvider: () => note.IsMuted),
                new CardButtonViewModel(TextProvider("Card_Delete"), "\uE74D", DeleteSelectedCommand, ShortcutTextProvider("edit.delete")),
            ],
            Sliders = createSliders(session, () => previewNote(note)),
            Steppers =
            [
                new CardStepperViewModel(TextProvider("Card_Pitch"), "Help_Transpose", () => NoteLabel(note.NoteNumber) ?? EditGrid.NoteName(note.NoteNumber, CultureProvider()),
                    () => transposeAndPreview(note, -1), () => transposeAndPreview(note, 1)),
                new CardStepperViewModel(TextProvider("Card_Length"), "Help_CardLength", () => formatBeats(note.LengthBeats),
                    () => session.ApplyOnce(target => target.LengthBeats = Math.Max(MinimumNoteLengthBeats, target.LengthBeats - GridBeats), "Edit_ResizeNotes"),
                    () => session.ApplyOnce(target => target.LengthBeats += GridBeats, "Edit_ResizeNotes")),
            ],
            Choices = IsAtLeastStandard ? [CreateRepeatChoice(session, "Edit_NoteRepeats", () => previewNote(note))] : [],
            Entries = buildNoteEntries(note),
        };
        NotesChanged += onNotesChanged;
        return card;
    }

    /// <summary>Menü der leeren Fläche (Rechtsklick neben eine Note).</summary>
    /// <param name="beatPosition">Stelle unter der Maus.</param>
    public IReadOnlyList<MenuEntryViewModel> BuildEmptyAreaMenu(double beatPosition)
        =>
        [
            MenuEntryViewModel.Item(TextProvider("Card_PasteHere"), new RelayCommand(() => PasteNotes(beatPosition), () => CanPasteNotes)),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Action(TextProvider("Card_SelectAll"), new RelayCommand(SelectAllNotes, () => Notes.Count > 0), ShortcutTextProvider("edit.selectAll"), string.Empty),
            MenuEntryViewModel.Item(TextProvider("Card_SelectInvert"), new RelayCommand(() => selectWhere(candidate => !candidate.IsSelected), () => HasSelection)),
            MenuEntryViewModel.Action(TextProvider("Card_QuantizeAll"), new RelayCommand(
                () =>
                {
                    ClearSelection();
                    QuantizeNotes();
                },
                () => Notes.Count > 0), string.Empty, string.Empty),
            MenuEntryViewModel.Submenu(TextProvider("Editor_GridLabel"), [.. GridDivisions.Select(division => MenuEntryViewModel.Item(
                division.Label, new RelayCommand(() => SelectedGridDivision = division), ReferenceEquals(division, _selectedGridDivision)))]),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Item(TextProvider("Editor_ZoomToFit"), ZoomToFitCommand),
        ];

    /// <summary>Menü „Ansicht“ der Werkzeugleiste.</summary>
    public IReadOnlyList<MenuEntryViewModel> ViewMenu =>
    [
        MenuEntryViewModel.Item(TextProvider("Editor_ShowVelocityLane"), new RelayCommand(() => IsVelocityLaneVisible = !IsVelocityLaneVisible), IsVelocityLaneVisible),
        MenuEntryViewModel.Item(TextProvider("Editor_ShowOverviewLanes"), new RelayCommand(() => AreOverviewLanesVisible = !AreOverviewLanesVisible), AreOverviewLanesVisible),
        MenuEntryViewModel.Item(TextProvider("Editor_GhostNotes"), new RelayCommand(() => ShowGhostNotes = !ShowGhostNotes), ShowGhostNotes),
        MenuEntryViewModel.Item(TextProvider("Editor_ChordHelper"), ToggleChordHelperCommand, IsChordHelperOpen),
        MenuEntryViewModel.Separator(),
        MenuEntryViewModel.Item(TextProvider("Arrangement_ZoomIn"), ZoomInCommand),
        MenuEntryViewModel.Item(TextProvider("Arrangement_ZoomOut"), ZoomOutCommand),
        MenuEntryViewModel.Item(TextProvider("Editor_ZoomToFit"), ZoomToFitCommand),
    ];

    /// <summary>Menü „Bearbeiten“ der Werkzeugleiste; wirkt auf die Auswahl, ohne Auswahl teils auf alle Noten.</summary>
    public IReadOnlyList<MenuEntryViewModel> EditMenu
    {
        get
        {
            bool hasSelection = HasSelection;
            List<MenuEntryViewModel> entries =
            [
                MenuEntryViewModel.Action(TextProvider("Card_Cut"), new RelayCommand(cutSelected, () => hasSelection), ShortcutTextProvider("edit.cut"), string.Empty),
                MenuEntryViewModel.Action(TextProvider("Card_Copy"), new RelayCommand(() => copySelected(), () => hasSelection), ShortcutTextProvider("edit.copy"), string.Empty),
                MenuEntryViewModel.Action(TextProvider("Card_Paste"), PasteCommand, ShortcutTextProvider("edit.paste"), string.Empty),
                MenuEntryViewModel.Action(TextProvider("Menu_Duplicate"), new RelayCommand(DuplicateSelectedNotes, () => hasSelection), ShortcutTextProvider("edit.duplicate"), "Help_DuplicateNotes"),
                MenuEntryViewModel.Action(TextProvider("Card_Delete"), new RelayCommand(DeleteSelectedNotes, () => hasSelection), ShortcutTextProvider("edit.delete"), "Help_DeleteNotes"),
                MenuEntryViewModel.Separator(),
                MenuEntryViewModel.Submenu(TextProvider("Card_EditNotes"), buildEditEntries()),
                MenuEntryViewModel.Separator(),
                MenuEntryViewModel.Action(TextProvider("Menu_OctaveUp"), OctaveUpCommand, ShortcutTextProvider("notes.octaveUp"), "Help_Transpose"),
                MenuEntryViewModel.Action(TextProvider("Menu_TransposeUp"), TransposeUpCommand, ShortcutTextProvider("notes.up"), "Help_Transpose"),
                MenuEntryViewModel.Action(TextProvider("Menu_TransposeDown"), TransposeDownCommand, ShortcutTextProvider("notes.down"), "Help_Transpose"),
                MenuEntryViewModel.Action(TextProvider("Menu_OctaveDown"), OctaveDownCommand, ShortcutTextProvider("notes.octaveDown"), "Help_Transpose"),
            ];
            if (IsAtLeastStandard)
            {
                entries.Add(MenuEntryViewModel.Separator());
                entries.Add(MenuEntryViewModel.Action(TextProvider("Editor_Humanize"), HumanizeCommand, string.Empty, "Help_Humanize"));
            }

            return entries;
        }
    }

    /// <summary>Auswahl „Wirbel“ (aus, 2, 3, 4) für die ausgewählten Noten.</summary>
    internal CardChoiceViewModel CreateRepeatChoice(NoteValueSession session, string descriptionKey, Action onChanged)
        => new(TextProvider("DrumEditor_LaneRoll"), "Help_CardRepeats", [.. Enumerable.Range(1, NoteTiming.MaximumRepeats).Select(repeatCount => new CardOptionViewModel(
            repeatCount == 1 ? TextProvider("Card_Off") : repeatCount.ToString(CultureInfo.InvariantCulture),
            () => session.Anchor.Repeats == repeatCount,
            () =>
            {
                session.ApplyOnce(target => target.Repeats = repeatCount, descriptionKey);
                onChanged();
            }))]);

    /// <summary>Schaltet Noten stumm oder ein: Klingt noch eine von ihnen, werden alle stumm.</summary>
    internal void ToggleMute(string descriptionKey)
    {
        List<PianoNoteViewModel> selectedNotes = [.. Notes.Where(note => note.IsSelected)];
        if (selectedNotes.Count == 0 || !hasOwner())
        {
            return;
        }

        bool isMuted = selectedNotes.Any(note => !note.IsMuted);
        BeginEditSession();
        foreach (PianoNoteViewModel note in selectedNotes)
        {
            note.IsMuted = isMuted;
        }

        CompleteEdit(descriptionKey);
    }

    // Im Einstieg nur der Anschlag, sonst auch die Wahrscheinlichkeit.
    private IReadOnlyList<CardSliderViewModel> createSliders(NoteValueSession session, Action onCompleted)
    {
        static string percent(double value) => Math.Round(value * 100.0).ToString(CultureInfo.InvariantCulture) + " %";
        CardSliderViewModel velocitySlider = session.Slider(
            TextProvider("Editor_Velocity"),
            "Help_CardVelocity",
            (0.01, 1.0, 0.01),
            definition => definition.Velocity,
            (target, value) => target.Velocity = value,
            value => IsExpertLayout ? Math.Round(value * 127.0).ToString(CultureInfo.InvariantCulture) : percent(value),
            "Edit_Velocity",
            onCompleted);
        return !IsAtLeastStandard
            ? [velocitySlider]
            :
            [
                velocitySlider,
                session.Slider(
                    TextProvider("DrumEditor_LaneProbability"),
                    "Help_CardProbability",
                    (0.0, 1.0, 0.05),
                    definition => definition.Probability,
                    (target, value) => target.Probability = value,
                    percent,
                    "Edit_NoteProbability"),
            ];
    }

    private void toggleMuteSelected() => ToggleMute("Edit_MuteNotes");

    private IReadOnlyList<MenuEntryViewModel> buildNoteEntries(PianoNoteViewModel note)
    {
        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Submenu(TextProvider("Card_EditNotes"), buildEditEntries()),
            MenuEntryViewModel.Submenu(TextProvider("Card_Select"),
            [
                MenuEntryViewModel.Action(TextProvider("Card_SelectAll"), SelectAllCommand, ShortcutTextProvider("edit.selectAll"), string.Empty),
                MenuEntryViewModel.Item(TextProvider("Card_SelectSamePitch"), new RelayCommand(() => selectWhere(candidate => candidate.NoteNumber == note.NoteNumber))),
                MenuEntryViewModel.Item(TextProvider("Card_SelectFromHere"), new RelayCommand(() => selectWhere(candidate => candidate.StartBeat >= note.StartBeat - 1e-6))),
            ]),
            MenuEntryViewModel.Action(TextProvider("Editor_Quantize"), QuantizeCommand, ShortcutTextProvider("notes.quantize"), "Help_Quantize"),
        ];

        // Clips im Launcher und im Spielplatz liegen nicht auf der Zeitleiste: dort gibt es keinen Loop dafür.
        if (!isDetachedClip() && LoopRangeRequested is not null)
        {
            entries.Add(MenuEntryViewModel.Item(TextProvider("Card_LoopSelection"), new RelayCommand(loopSelection)));
        }

        return entries;
    }

    private IReadOnlyList<MenuEntryViewModel> buildEditEntries()
    {
        bool hasSelection = HasSelection;
        MenuEntryViewModel entry(string titleKey, Func<MidiClipDefinition, IReadOnlyList<NoteDefinition>, IReadOnlyList<NoteDefinition>> edit, string descriptionKey)
            => MenuEntryViewModel.Item(TextProvider(titleKey), new RelayCommand(() => editSelection(edit, descriptionKey), () => hasSelection));

        List<MenuEntryViewModel> entries =
        [
            entry("Card_Legato", (_, notes) => NoteEditing.Legato(notes), "Edit_ResizeNotes"),
            entry("Card_SnapLengths", (_, notes) => NoteEditing.SnapLengths(notes, GridBeats), "Edit_ResizeNotes"),
            entry("Card_RemoveOverlaps", NoteEditing.RemoveOverlaps, "Edit_ResizeNotes"),
            MenuEntryViewModel.Separator(),
            entry("Card_SplitInTwo", (clip, notes) => NoteEditing.Split(clip, notes, 2), "Edit_SplitNote"),
            entry("Card_SplitInThree", (clip, notes) => NoteEditing.Split(clip, notes, 3), "Edit_SplitNote"),
            entry("Card_SplitInFour", (clip, notes) => NoteEditing.Split(clip, notes, 4), "Edit_SplitNote"),
            MenuEntryViewModel.Action(TextProvider("Card_Join"), JoinSelectedCommand, ShortcutTextProvider("notes.join"), string.Empty),
            MenuEntryViewModel.Separator(),
            entry("Card_StrumUp", (_, notes) => NoteEditing.Strum(notes, StrumStepBeats, isUpward: true), "Edit_StrumNotes"),
            entry("Card_StrumDown", (_, notes) => NoteEditing.Strum(notes, StrumStepBeats, isUpward: false), "Edit_StrumNotes"),
        ];
        if (!IsDrumTrack)
        {
            entries.Add(entry("Card_SnapToKey", (_, notes) => NoteEditing.SnapToScale(notes, _keyRootPitchClass, _keyIsMinor), "Edit_Transpose"));
        }

        entries.Add(entry("Card_Reverse", (_, notes) => NoteEditing.Reverse(notes), "Edit_ReverseNotes"));
        return entries;
    }

    private void editSelection(Func<MidiClipDefinition, IReadOnlyList<NoteDefinition>, IReadOnlyList<NoteDefinition>> edit, string descriptionKey)
    {
        List<NoteDefinition> selectedNotes = [.. Notes.Where(note => note.IsSelected).Select(note => note.Definition)];
        if (selectedNotes.Count == 0)
        {
            return;
        }

        IReadOnlyList<NoteDefinition> resultNotes = [];
        ApplyBulkEdit(clip => resultNotes = edit(clip, selectedNotes), descriptionKey);
        selectDefinitions(resultNotes);
    }

    private bool copySelected()
    {
        List<PianoNoteViewModel> selectedNotes = [.. Notes.Where(note => note.IsSelected)];
        if (selectedNotes.Count == 0)
        {
            return false;
        }

        // Der Bereich beginnt auf dem Raster: So behält eine leicht verschobene erste Note ihren Versatz.
        double originBeat = EditGrid.SnapDown(selectedNotes.Min(note => note.StartBeat), GridBeats);
        double spanBeats = Math.Max(GridBeats, EditGrid.SnapUp(selectedNotes.Max(note => note.EndBeat) - originBeat, GridBeats));
        NoteClipboard.Set([.. selectedNotes.Select(note => new NoteClipboardEntry(note.StartBeat - originBeat, note.Definition.Clone()))], spanBeats, originBeat);
        PasteCommand.NotifyCanExecuteChanged();
        return true;
    }

    private void cutSelected()
    {
        if (!hasOwner() || !copySelected())
        {
            return;
        }

        BeginEditSession();
        foreach (PianoNoteViewModel selectedNote in Notes.Where(note => note.IsSelected).ToList())
        {
            RemoveNote(selectedNote);
        }

        CompleteEdit("Edit_CutNotes");
    }

    private void loopSelection()
    {
        List<PianoNoteViewModel> selectedNotes = [.. Notes.Where(note => note.IsSelected)];
        if (_clip is not null && selectedNotes.Count > 0)
        {
            double startBeat = EditGrid.SnapDown(selectedNotes.Min(note => note.StartBeat), GridBeats);
            double endBeat = EditGrid.SnapUp(selectedNotes.Max(note => note.EndBeat), GridBeats);
            LoopRangeRequested?.Invoke(_clip.StartBeat + startBeat, _clip.StartBeat + endBeat);
        }
    }

    private void selectWhere(Func<PianoNoteViewModel, bool> isWanted)
    {
        // Erst alle entscheiden, dann setzen: „umkehren“ liest die bisherige Auswahl.
        List<(PianoNoteViewModel Note, bool IsWanted)> decisions = [.. Notes.Select(note => (note, isWanted(note)))];
        foreach ((PianoNoteViewModel note, bool isNoteWanted) in decisions)
        {
            note.IsSelected = isNoteWanted;
        }

        OnPropertyChanged(nameof(HasSelection));
    }

    private void selectDefinitions(IReadOnlyCollection<NoteDefinition> definitions)
    {
        HashSet<NoteDefinition> wantedDefinitions = [.. definitions];
        selectWhere(note => wantedDefinitions.Contains(note.Definition));
        RaiseNotesChanged();
    }

    private void transposeAndPreview(PianoNoteViewModel note, int semitones)
    {
        TransposeNotes(semitones);
        previewNote(note);
    }

    // Kurz anspielen, damit eine Änderung zu hören ist. Läuft die Wiedergabe, hört man sie ohnehin.
    private void previewNote(PianoNoteViewModel note)
    {
        if (!_isPlaying && (_external?.Sound ?? _track?.Runtime.Definition) is { } sound)
        {
            PreviewNotes?.Invoke(sound, [new NoteDefinition { StartBeat = 0.0, LengthBeats = Math.Clamp(note.LengthBeats, 0.25, 1.0), NoteNumber = note.NoteNumber, Velocity = note.Velocity, Repeats = note.Repeats }]);
        }
    }

    private string selectionTitle(PianoNoteViewModel note)
    {
        int selectedCount = Notes.Count(candidate => candidate.IsSelected);
        CultureInfo culture = CultureProvider();
        if (selectedCount > 1)
        {
            return string.Format(culture, TextProvider("Card_NotesSelected"), selectedCount);
        }

        double absoluteBeat = (_clip?.StartBeat ?? 0.0) + note.StartBeat;
        string position = _project is null ? MainViewModel.FormatPosition(absoluteBeat, _beatsPerBar) : MeterMap.FromProject(_project).FormatPosition(absoluteBeat);
        return (NoteLabel(note.NoteNumber) ?? EditGrid.NoteName(note.NoteNumber, culture)) + " · " + position;
    }

    private string formatBeats(double beats) => beats.ToString("0.###", CultureProvider()) + " " + TextProvider("Unit_Beats");
}
