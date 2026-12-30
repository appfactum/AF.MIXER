using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>Auswahl der Dichte eines Vorschlags.</summary>
/// <param name="Density">Dichte.</param>
/// <param name="Title">Beschriftung.</param>
public sealed record DrumDensityChoice(DrumDensity Density, string Title);

/// <summary>Einstellungen je Zeile (eigenes Raster, eigener Swing, Sperre) und neue Vorschläge für die übrigen Zeilen.</summary>
public sealed partial class DrumEditorViewModel
{
    private int _suggestionSeed = Random.Shared.Next();

    /// <summary>Neuer Vorschlag im gewählten Stil für alle Zeilen, die nicht gesperrt sind.</summary>
    public IRelayCommand SuggestCommand { get; }

    /// <summary>Wählbare Dichten.</summary>
    public IReadOnlyList<DrumDensityChoice> DensityChoices =>
    [
        new(DrumDensity.Sparse, _localizationService["Groove_DensitySparse"]),
        new(DrumDensity.Normal, _localizationService["Groove_DensityNormal"]),
        new(DrumDensity.Dense, _localizationService["Groove_DensityDense"]),
    ];

    /// <summary>Dichte des nächsten Vorschlags.</summary>
    public DrumDensity SuggestionDensity
    {
        get;
        set => SetProperty(ref field, value);
    } = DrumDensity.Normal;

    /// <summary>Gibt einer Zeile ein eigenes Raster; null = wie der Editor.</summary>
    public void SetRowStep(DrumRowViewModel row, double? stepBeats)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!IsActive)
        {
            return;
        }

        int noteNumber = row.NoteNumber;
        double editorStepBeats = StepBeats;
        Editor.EditDrumLanes(clip => DrumPatternEditing.SetRowStep(clip, noteNumber, stepBeats, editorStepBeats), "Edit_DrumRowStep");
        SelectedRow = row;
    }

    /// <summary>Sperrt eine Zeile für Vorlagen, Vorschläge, Variation und Fill oder gibt sie frei.</summary>
    public void SetRowLocked(DrumRowViewModel row, bool isLocked)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (IsActive)
        {
            int noteNumber = row.NoteNumber;
            Editor.EditDrumLanes(clip => DrumRows.Update(clip, noteNumber, settings => settings with { IsLocked = isLocked }), isLocked ? "Edit_DrumRowLock" : "Edit_DrumRowUnlock");
        }
    }

    /// <summary>Setzt einen neuen Vorschlag ein; jeder Aufruf ergibt einen anderen (ein Rückgängig-Schritt).</summary>
    public void InsertSuggestion()
    {
        if (!IsActive || _selectedStyle is not { } style)
        {
            return;
        }

        StopPreview();
        int seed = unchecked(_suggestionSeed++);
        DrumDensity density = SuggestionDensity;
        double beatsPerBar = Math.Max(1, Editor.BeatsPerBar);
        double editorStepBeats = StepBeats;
        Editor.ApplyBulkEdit(clip => DrumSuggestions.WriteInto(clip, style.Style, density, beatsPerBar, editorStepBeats, seed), "Edit_DrumSuggestion");
    }

    /// <summary>Karte für den eigenen Swing einer Zeile. Die Wiedergabe folgt beim Ziehen, ein Zug ist ein Rückgängig-Schritt.</summary>
    /// <param name="row">Zeile.</param>
    /// <returns>Karte oder null, wenn kein Clip offen ist.</returns>
    public EditorCardViewModel? CreateRowSwingCard(DrumRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!IsActive)
        {
            return null;
        }

        SelectedRow = row;
        int noteNumber = row.NoteNumber;
        double readSwing() => Editor.Clip?.Definition is { } clip ? DrumRows.SwingPercent(clip, noteNumber) : NoteTiming.StraightSwingPercent;
        EditorCardViewModel? card = null;
        void onNotesChanged(object? sender, EventArgs eventArguments) => card?.Refresh();
        card = new EditorCardViewModel(
            () => string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_RowSwingTitle"], SoundName(noteNumber)),
            () => Editor.NotesChanged -= onNotesChanged)
        {
            Sliders =
            [
                new CardSliderViewModel(_localizationService["DrumEditor_Swing"], "Help_DrumRowSwing", NoteTiming.StraightSwingPercent, NoteTiming.MaximumSwingPercent, 1.0, new CardSliderBinding(
                    readSwing, value => applyRowSwing(noteNumber, value), Editor.BeginEditSession, completeRowSwing,
                    value => string.Format(CultureInfo.CurrentCulture, "{0:0} %", value))),
            ],
            Entries =
            [
                MenuEntryViewModel.Item(_localizationService["DrumEditor_RowSwingLikeClip"], new RelayCommand(() =>
                {
                    Editor.BeginEditSession();
                    applyRowSwing(noteNumber, null);
                    completeRowSwing();
                })),
            ],
        };
        Editor.NotesChanged += onNotesChanged;
        return card;
    }

    private void applyRowSwing(int noteNumber, double? swingPercent)
    {
        if (Editor.Clip?.Definition is { } clip)
        {
            DrumRows.Update(clip, noteNumber, settings => settings with { SwingPercent = swingPercent });
            Editor.Track?.RebuildNotePlayback();
        }
    }

    private void completeRowSwing()
    {
        Editor.CommitEditSession("Edit_DrumRowSwing");
        RefreshRowTexts();
    }

    private void requestCard(DrumRowViewModel row, EditorCardViewModel? card)
    {
        if (card is not null)
        {
            CardRequested?.Invoke(this, new DrumCardRequestedEventArgs(card, Rows.IndexOf(row)));
        }
    }

    // Einträge des Zeilenmenüs: Raster, Swing (ab Standard) und Sperre.
    private IReadOnlyList<MenuEntryViewModel> createRowSettingEntries(DrumRowViewModel row)
    {
        DrumRowSettings? settings = DrumRows.Find(Editor.Clip?.Definition.DrumRows, row.NoteNumber);
        List<MenuEntryViewModel> entries = [];
        if (IsAtLeastStandard)
        {
            entries.Add(MenuEntryViewModel.Submenu(_localizationService["DrumEditor_RowStep"],
            [
                MenuEntryViewModel.Item(_localizationService["DrumEditor_RowStepLikeEditor"], new RelayCommand(() => SetRowStep(row, null)), settings?.StepBeats is null),
                MenuEntryViewModel.Separator(),
                .. StepDivisions.Select(division => MenuEntryViewModel.Item(
                    division.Label, new RelayCommand(() => SetRowStep(row, division.LengthBeats)), settings?.StepBeats is double stepBeats && isSameStep(stepBeats, division))),
            ]));
            entries.Add(MenuEntryViewModel.Item(_localizationService["DrumEditor_RowSwing"], new RelayCommand(() => requestCard(row, CreateRowSwingCard(row)))));
        }

        entries.Add(MenuEntryViewModel.Item(_localizationService["DrumEditor_RowLock"], new RelayCommand(() => SetRowLocked(row, settings?.IsLocked != true)), settings?.IsLocked == true));
        return entries;
    }

    // Zeigt Sperre, eigenes Raster und eigenen Swing im Zeilenkopf.
    private void refreshRowSettings(DrumRowViewModel row)
    {
        DrumRowSettings? settings = DrumRows.Find(Editor.Clip?.Definition.DrumRows, row.NoteNumber);
        row.IsLocked = settings?.IsLocked == true;
        if (settings?.SwingPercent is double swingPercent)
        {
            row.MetaText = string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_RowSwingMeta"], swingPercent) + " · " + row.MetaText;
        }

        if (settings?.StepBeats is double stepBeats && StepDivisions.FirstOrDefault(division => isSameStep(stepBeats, division)) is { } ownDivision)
        {
            row.MetaText = ownDivision.Label + " · " + row.MetaText;
        }
    }

    private static bool isSameStep(double stepBeats, GridDivision division) => Math.Abs(stepBeats - division.LengthBeats) < 1e-6;
}
