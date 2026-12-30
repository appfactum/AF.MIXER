using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Drums;

/// <summary>Eine Bedienkarte soll an einer Zeile des Rasters erscheinen.</summary>
/// <param name="card">Karte.</param>
/// <param name="rowIndex">Zeile.</param>
public sealed class DrumCardRequestedEventArgs(EditorCardViewModel card, int rowIndex) : EventArgs
{
    /// <summary>Karte.</summary>
    public EditorCardViewModel Card { get; } = card;

    /// <summary>Zeile.</summary>
    public int RowIndex { get; } = rowIndex;
}

/// <summary>„Verteilen“: setzt eine Zahl von Schlägen möglichst gleichmäßig in eine Zeile.</summary>
public sealed partial class DrumEditorViewModel
{
    private const int MaximumDistributionSteps = 128;
    private const double DistributedVelocity = 0.8;

    /// <summary>Eine Karte soll an einer Zeile erscheinen (aus dem Menü des Zeilenkopfs).</summary>
    public event EventHandler<DrumCardRequestedEventArgs>? CardRequested;

    /// <summary>
    /// Karte „Verteilen“ einer Zeile. Alles ist sofort zu sehen; jede Reglerbewegung ist ein Rückgängig-Schritt. Gerechnet
    /// wird immer vom Muster beim Öffnen aus, daher gehen dessen Lautstärken beim Ausprobieren nicht verloren.
    /// </summary>
    /// <param name="row">Zeile.</param>
    /// <returns>Karte oder null, wenn kein Clip offen ist.</returns>
    public EditorCardViewModel? CreateDistributeCard(DrumRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!IsActive || StepCount < 1 || Editor.Clip is not { } clip)
        {
            return null;
        }

        SelectedRow = row;
        int noteNumber = row.NoteNumber;
        double stepBeats = StepBeats;
        MidiClipDefinition origin = clip.Definition.Clone();
        List<(string Label, int StepCount)> spans = distributionSpans(noteNumber);
        DrumDistribution current = detectDistribution(origin, noteNumber, spans[0].StepCount, stepBeats);
        bool isApplying = false;
        EditorCardViewModel? card = null;

        void begin()
        {
            isApplying = true;
            Editor.BeginGesture();
            isApplying = false;
        }

        void show(MidiClipDefinition edited)
        {
            isApplying = true;
            clip.Definition.DrumLanes = edited.DrumLanes;
            clip.Definition.Notes = edited.Notes;
            Editor.SyncNotes();
            isApplying = false;
        }

        void apply(DrumDistribution distribution)
        {
            current = distribution;
            MidiClipDefinition edited = origin.Clone();
            distribution.Apply(edited, noteNumber, stepBeats, DistributedVelocity);
            show(edited);
        }

        void end()
        {
            isApplying = true;
            Editor.CompleteGesture("Edit_DrumDistribute");
            isApplying = false;
        }

        // Rückgängig oder eine Bearbeitung daneben: Die Regler passen nicht mehr zum Muster.
        void onNotesChanged(object? sender, EventArgs eventArguments)
        {
            if (!isApplying)
            {
                card?.Close();
            }
        }

        string stepsText(double value) => value.ToString("0", CultureInfo.CurrentCulture);
        card = new EditorCardViewModel(
            () => string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_DistributeTitle"], SoundName(noteNumber)),
            () => Editor.NotesChanged -= onNotesChanged)
        {
            Sliders =
            [
                new CardSliderViewModel(_localizationService["DrumEditor_DistributeHits"], "Help_DrumDistributeHits", 0.0, () => current.StepCount, 1.0, new CardSliderBinding(
                    () => current.HitCount, value => apply(current with { HitCount = (int)value }), begin, end,
                    value => string.Format(CultureInfo.CurrentCulture, _localizationService["DrumEditor_DistributeCount"], stepsText(value), current.StepCount))),
                new CardSliderViewModel(_localizationService["DrumEditor_DistributeOffset"], "Help_DrumDistributeOffset", 0.0, () => Math.Max(1, current.StepCount - 1), 1.0, new CardSliderBinding(
                    () => current.Offset, value => apply(current with { Offset = (int)value }), begin, end, stepsText)),
            ],
            Choices = spans.Count < 2 ? [] :
            [
                new CardChoiceViewModel(_localizationService["DrumEditor_DistributeSpan"], "Help_DrumDistributeSpan",
                [
                    .. spans.Select(span => new CardOptionViewModel(span.Label, () => current.StepCount == span.StepCount, () =>
                    {
                        begin();
                        apply(new DrumDistribution(Math.Min(current.HitCount, span.StepCount), span.StepCount, Math.Min(current.Offset, span.StepCount - 1)));
                        end();
                        card?.Refresh();
                    })),
                ]),
            ],
            Entries =
            [
                MenuEntryViewModel.Item(_localizationService["DrumEditor_DistributeRestore"], new RelayCommand(() =>
                {
                    begin();
                    show(origin.Clone());
                    end();
                })),
            ],
        };
        Editor.NotesChanged += onNotesChanged;
        return card;
    }

    private void requestDistributeCard(DrumRowViewModel row)
    {
        if (CreateDistributeCard(row) is { } card)
        {
            CardRequested?.Invoke(this, new DrumCardRequestedEventArgs(card, Rows.IndexOf(row)));
        }
    }

    // Abschnitte zur Wahl: eigene Länge der Zeile, sonst 1 Takt, 2 Takte oder der ganze Clip.
    private List<(string Label, int StepCount)> distributionSpans(int noteNumber)
    {
        if (Editor.Clip?.Definition is { } clip && DrumLanes.Find(clip, noteNumber) is { } lane)
        {
            return [(LengthText(lane.LengthBeats), Math.Max(1, (int)Math.Round(lane.LengthBeats / StepBeats)))];
        }

        double beatsPerBar = Math.Max(1, Editor.BeatsPerBar);
        List<(string Label, int StepCount)> spans = [];
        foreach (int barCount in (ReadOnlySpan<int>)[1, 2])
        {
            int stepCount = (int)Math.Round(barCount * beatsPerBar / StepBeats);
            if (stepCount < StepCount)
            {
                spans.Add((LengthText(barCount * beatsPerBar), stepCount));
            }
        }

        if (spans.Count == 0 || StepCount <= MaximumDistributionSteps)
        {
            spans.Add((_localizationService["DrumEditor_LengthClip"], StepCount));
        }

        return spans;
    }

    private static DrumDistribution detectDistribution(MidiClipDefinition clip, int noteNumber, int stepCount, double stepBeats)
    {
        IEnumerable<NoteDefinition> hits = DrumLanes.Find(clip, noteNumber)?.Hits ?? clip.Notes.Where(note => note.NoteNumber == noteNumber);
        return DrumDistribution.Detect(hits.Select(hit => DrumPatternEditing.StepOf(hit, stepBeats)).Where(step => step >= 0 && step < stepCount).ToHashSet(), stepCount);
    }
}
