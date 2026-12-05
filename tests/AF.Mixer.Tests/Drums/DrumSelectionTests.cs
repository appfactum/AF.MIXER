using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Drums;

namespace AF.Mixer.Tests.Drums;

/// <summary>
/// Drum-Editor: Auswahl, Verschieben, Kopieren, Zwischenablage, Duplizieren, Löschen sowie die Spur-Befehle
/// (verschieben, kopieren, tauschen, leeren, drehen) und „Takt wiederholen“.
/// </summary>
public sealed class DrumSelectionTests
{
    private const int Kick = 36;
    private const int Snare = 38;
    private const int ClosedHat = 42;

    /// <summary>Rahmen wählt alle Schläge im Rechteck; Umschalt-Klick nimmt einen heraus.</summary>
    [Fact]
    public void BandAndShiftClick_SelectHits()
    {
        (MainViewModel main, DrumEditorViewModel editor, _) = openWithHits((Kick, 0), (Kick, 4), (Snare, 4), (ClosedHat, 8));
        using (main)
        {
            editor.SelectRange(rowOf(editor, Kick), 0, rowOf(editor, Snare), 4, addToSelection: false);
            Assert.Equal(3, editor.SelectedHitCount);

            editor.ToggleHitSelection(rowOf(editor, Kick), 0);
            Assert.Equal(2, editor.SelectedHitCount);
            Assert.False(editor.IsHitSelected(rowOf(editor, Kick), 0));

            editor.SelectAllHits();
            Assert.Equal(4, editor.SelectedHitCount);
            editor.ClearSelection();
            Assert.Equal(0, editor.SelectedHitCount);
        }
    }

    /// <summary>Verschieben in Schritten und in einen anderen Sound: Werte bleiben, Ziel wird ersetzt, ein Rückgängig-Schritt.</summary>
    [Fact]
    public void MoveSelection_KeepsValuesReplacesTargetAndUndoesInOneStep()
    {
        (MainViewModel main, DrumEditorViewModel editor, ClipViewModel clip) = openWithHits((Kick, 0), (Snare, 2));
        using (main)
        {
            NoteDefinition kick = clip.Definition.Notes.Single(note => note.NoteNumber == Kick);
            kick.Velocity = 0.42;
            kick.Probability = 0.5;
            kick.Repeats = 3;
            kick.StartBeat += 0.05; // feine Verschiebung
            main.PianoRoll.ApplyBulkEdit(_ => { }, "Edit_DrumSteps");

            editor.SelectOnly(rowOf(editor, Kick), 0);
            Assert.True(editor.MoveSelection(rowOf(editor, Snare) - rowOf(editor, Kick), 2, copy: false));

            NoteDefinition moved = Assert.Single(clip.Definition.Notes);
            Assert.Equal(Snare, moved.NoteNumber);
            Assert.Equal(0.5 + 0.05, moved.StartBeat, 9);
            Assert.Equal(0.42, moved.Velocity, 9);
            Assert.Equal(0.5, moved.Probability, 9);
            Assert.Equal(3, moved.Repeats);
            Assert.Equal(1, editor.SelectedHitCount);

            main.UndoCommand.Execute(null);
            Assert.Equal(2, main.PianoRoll.Clip!.Definition.Notes.Count);
        }
    }

    /// <summary>Kopieren beim Ziehen lässt die Quelle liegen; aus dem Raster heraus geht nichts.</summary>
    [Fact]
    public void CopyAndOutOfRange_BehaveAsExpected()
    {
        (MainViewModel main, DrumEditorViewModel editor, ClipViewModel clip) = openWithHits((Kick, 0), (Kick, 1));
        using (main)
        {
            editor.SelectRowHits(editor.Rows[rowOf(editor, Kick)], addToSelection: false);
            Assert.False(editor.CanMoveSelection(0, -1));
            Assert.False(editor.MoveSelection(0, -1, copy: false));
            Assert.False(editor.CanMoveSelection(-1, 0));

            Assert.True(editor.MoveSelection(0, 4, copy: true));
            Assert.Equal([0.0, 0.25, 1.0, 1.25], clip.Definition.Notes.Select(note => note.StartBeat).Order().ToArray());
            Assert.Equal(2, editor.SelectedHitCount);
        }
    }

    /// <summary>Kopieren und Einfügen: ein Sound landet in der Zeile der Markierung, die Markierung rückt weiter.</summary>
    [Fact]
    public void CopyPaste_SingleSoundGoesToCursorRowAndRepeatsInARow()
    {
        (MainViewModel main, DrumEditorViewModel editor, ClipViewModel clip) = openWithHits((Kick, 0), (Kick, 2));
        using (main)
        {
            editor.SelectRowHits(editor.Rows[rowOf(editor, Kick)], addToSelection: false);
            editor.CopySelection();
            Assert.True(editor.PasteCommand.CanExecute(null));

            editor.MoveCursor(rowOf(editor, ClosedHat) - editor.CursorRowIndex, 8 - editor.CursorStep);
            editor.PasteAtCursor();
            Assert.Equal([2.0, 2.5], hitBeats(clip, ClosedHat));
            Assert.Equal(12, editor.CursorStep); // ein ganzer Schlag weiter

            editor.PasteAtCursor();
            Assert.Equal([2.0, 2.5, 3.0, 3.5], hitBeats(clip, ClosedHat));
        }
    }

    /// <summary>Mehrere Sounds behalten beim Einfügen ihren Sound; Einfügen geht auch in einen anderen Drum-Clip.</summary>
    [Fact]
    public void Paste_KeepsSoundsAcrossClips()
    {
        (MainViewModel main, DrumEditorViewModel editor, _) = openWithHits((Kick, 0), (Snare, 4));
        using (main)
        {
            editor.SelectAllHits();
            editor.CopySelection();

            TrackViewModel drums = main.Tracks.First(track => track.IsDrumTrack);
            ClipViewModel otherClip = drums.CreateClip(300, 8);
            main.Arrangement.SelectClip(otherClip);
            main.ActiveView = WorkspaceView.PianoRoll;
            Assert.Same(otherClip, main.PianoRoll.Clip);

            editor.MoveCursor(0, 16 - editor.CursorStep);
            editor.PasteAtCursor();
            Assert.Equal([4.0], hitBeats(otherClip, Kick));
            Assert.Equal([5.0], hitBeats(otherClip, Snare));
        }
    }

    /// <summary>Duplizieren reiht direkt dahinter (ganze Schläge), Ausschneiden und Löschen entfernen.</summary>
    [Fact]
    public void DuplicateCutAndDelete()
    {
        (MainViewModel main, DrumEditorViewModel editor, ClipViewModel clip) = openWithHits((Kick, 0), (Kick, 2), (Snare, 4));
        using (main)
        {
            editor.SelectRowHits(editor.Rows[rowOf(editor, Kick)], addToSelection: false);
            editor.DuplicateSelection();
            Assert.Equal([0.0, 0.5, 1.0, 1.5], hitBeats(clip, Kick));

            editor.CutSelection();
            Assert.Equal([0.0, 0.5], hitBeats(clip, Kick));
            Assert.Equal(2, DrumClipboard.Hits.Count);

            editor.SelectRowHits(editor.Rows[rowOf(editor, Snare)], addToSelection: false);
            editor.DeleteSelectionOrCursor();
            Assert.Empty(hitBeats(clip, Snare));
            Assert.Contains(editor.Rows, row => row.NoteNumber == Snare); // die Zeile bleibt stehen
        }
    }

    /// <summary>Spur-Befehle: verschieben (zusammenführen), kopieren, tauschen, drehen, leeren.</summary>
    [Fact]
    public void RowCommands_MoveCopySwapRotateClear()
    {
        (MainViewModel main, DrumEditorViewModel editor, ClipViewModel clip) = openWithHits((Kick, 0), (Kick, 4), (Snare, 4), (Snare, 6));
        using (main)
        {
            DrumRowViewModel kickRow() => editor.Rows.First(row => row.NoteNumber == Kick);
            DrumRowViewModel snareRow() => editor.Rows.First(row => row.NoteNumber == Snare);

            editor.SwapRows(kickRow(), Snare);
            Assert.Equal([1.0, 1.5], hitBeats(clip, Kick));
            Assert.Equal([0.0, 1.0], hitBeats(clip, Snare));

            editor.MoveRowHits(kickRow(), Snare, copy: false);
            Assert.Empty(hitBeats(clip, Kick));
            Assert.Equal([0.0, 1.0, 1.5], hitBeats(clip, Snare));

            editor.MoveRowHits(snareRow(), ClosedHat, copy: true);
            Assert.Equal([0.0, 1.0, 1.5], hitBeats(clip, ClosedHat));
            Assert.Equal([0.0, 1.0, 1.5], hitBeats(clip, Snare));

            editor.RotateRow(editor.Rows.First(row => row.NoteNumber == ClosedHat), -1);
            Assert.Equal([0.75, 1.25, 7.75], hitBeats(clip, ClosedHat));

            editor.ClearRow(snareRow());
            Assert.Empty(hitBeats(clip, Snare));

            IReadOnlyList<AF.Mixer.ViewModels.Menus.MenuEntryViewModel> menu = editor.BuildRowMenu(snareRow());
            Assert.True(menu.Count >= 8);
            Assert.All(menu.Where(entry => entry.HasChildren), entry => Assert.DoesNotContain(entry.Children, child => child.Title == snareRow().Name));
        }
    }

    /// <summary>„Takt wiederholen“ ersetzt alles hinter dem Takt durch Kopien (alle Sounds oder nur einer).</summary>
    [Fact]
    public void RepeatBar_CopiesTheMarkerBarToTheEnd()
    {
        (MainViewModel main, DrumEditorViewModel editor, ClipViewModel clip) = openWithHits((Kick, 0), (Snare, 4), (Snare, 20));
        using (main)
        {
            editor.RepeatBarAtCursor();
            Assert.Equal([0.0, 4.0], hitBeats(clip, Kick));
            Assert.Equal([1.0, 5.0], hitBeats(clip, Snare));
        }
    }

    /// <summary>Anschlag in der Werte-Spur ändert alle ausgewählten Schläge relativ.</summary>
    [Fact]
    public void LaneEdit_OnSelectedHitChangesTheWholeSelectionRelatively()
    {
        (MainViewModel main, DrumEditorViewModel editor, ClipViewModel clip) = openWithHits((Kick, 0), (Kick, 4), (Snare, 4));
        using (main)
        {
            foreach (NoteDefinition note in clip.Definition.Notes)
            {
                note.Velocity = note.NoteNumber == Snare ? 0.4 : 0.6;
            }

            main.PianoRoll.ApplyBulkEdit(_ => { }, "Edit_DrumSteps");
            editor.SelectAllHits();
            editor.SelectedRow = editor.Rows.First(row => row.NoteNumber == Kick);
            editor.ActiveLane = DrumValueLane.Velocity;
            editor.BeginLaneEdit();
            editor.SetLaneValue(0, 0.8);
            editor.SetLaneValue(4, 0.1); // seitlich weitergezogen: zählt weiter am Anker
            editor.EndLaneEdit();

            Assert.Equal(0.1, clip.Definition.Notes.First(note => note.NoteNumber == Kick && note.StartBeat == 0.0).Velocity, 9);
            Assert.Equal(0.1, clip.Definition.Notes.First(note => note.NoteNumber == Kick && note.StartBeat == 1.0).Velocity, 9);
            Assert.Equal(0.02, clip.Definition.Notes.Single(note => note.NoteNumber == Snare).Velocity, 9);
        }
    }

    private static (MainViewModel Main, DrumEditorViewModel Editor, ClipViewModel Clip) openWithHits(params (int NoteNumber, int Step)[] hits)
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel drums = main.Tracks.First(track => track.IsDrumTrack);
        ClipViewModel clip = drums.CreateClip(200, 8);
        main.SelectTrack(drums);
        main.Arrangement.SelectClip(clip);
        main.ActiveView = WorkspaceView.PianoRoll;
        DrumEditorViewModel editor = main.DrumEditor;
        main.PianoRoll.ApplyBulkEdit(definition =>
        {
            foreach ((int noteNumber, int step) in hits)
            {
                definition.Notes.Add(new NoteDefinition { NoteNumber = noteNumber, StartBeat = step * 0.25, LengthBeats = 0.25, Velocity = 0.8 });
            }
        }, "Edit_DrumSteps");
        return (main, editor, clip);
    }

    private static int rowOf(DrumEditorViewModel editor, int noteNumber) => editor.Rows.Select((row, index) => (row, index)).First(pair => pair.row.NoteNumber == noteNumber).index;

    private static double[] hitBeats(ClipViewModel clip, int noteNumber)
        => [.. clip.Definition.Notes.Where(note => note.NoteNumber == noteNumber).Select(note => Math.Round(note.StartBeat, 6)).Order()];
}
