using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Drums;

namespace AF.Mixer.Tests.Drums;

/// <summary>Eigenes Raster, eigener Swing und Sperre einzelner Zeilen sowie neue Vorschläge im Drum-Editor.</summary>
public sealed class DrumRowTests
{
    private const int Kick = 36;
    private const int Snare = 38;
    private const int ClosedHat = 42;
    private const double Triplet = 1.0 / 3.0;

    /// <summary>Hi-Hat in Triolen über gerader Bassdrum: Klicks landen im Raster der Zeile, die andere bleibt gerade.</summary>
    [Fact]
    public void RowStep_PaintsInItsOwnGrid()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0), (ClosedHat, 0));
        editor.SetRowStep(row(editor, ClosedHat), Triplet);
        int hat = indexOf(editor, ClosedHat);
        Assert.Equal(12, editor.RowStepCount(hat));
        Assert.Equal(16, editor.RowStepCount(indexOf(editor, Kick)));
        click(editor, ClosedHat, 1);
        click(editor, ClosedHat, 11);
        click(editor, Kick, 15);
        assertBeats([0.0, Triplet, 11 * Triplet], beats(main, ClosedHat));
        assertBeats([0.0, 3.75], beats(main, Kick));

        // Pfeil nach unten bleibt an derselben Stelle der Zeit.
        editor.BeginPaint(indexOf(editor, Kick), 8, erase: true);
        editor.EndPaint();
        editor.MoveCursor(hat - editor.CursorRowIndex, 0);
        Assert.Equal(6, editor.CursorStep);
        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.Null(clipOf(main).DrumRows);
    }

    /// <summary>Wechsel gerade → Triolen rückt Schläge auf das neue Raster, gerade → gerade lässt sie liegen.</summary>
    [Fact]
    public void ChangingTheRowStep_SnapsOnlyBetweenStraightAndTriplets()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (ClosedHat, 0), (ClosedHat, 2), (ClosedHat, 4), (ClosedHat, 15));
        editor.SetRowStep(row(editor, ClosedHat), 0.125);
        assertBeats([0.0, 0.5, 1.0, 3.75], beats(main, ClosedHat));
        editor.SetRowStep(row(editor, ClosedHat), Triplet);
        double[] snapped = beats(main, ClosedHat);
        Assert.Equal(4, snapped.Length);
        Assert.All(snapped, beat => Assert.Equal(Math.Round(beat * 3.0), beat * 3.0, 6));
        Assert.True(snapped[^1] < 4.0);
        Assert.Equal(4, Enumerable.Range(0, 12).Count(step => editor.HitAt(indexOf(editor, ClosedHat), step) is not null));
    }

    /// <summary>Verschieben, Rahmen, Kopieren und Duplizieren über Zeilen mit verschiedenem Raster.</summary>
    [Fact]
    public void Editing_WorksAcrossDifferentGrids()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0), (Kick, 8), (ClosedHat, 0));
        editor.SetRowStep(row(editor, ClosedHat), Triplet);
        int kick = indexOf(editor, Kick);
        int hat = indexOf(editor, ClosedHat);
        editor.SelectOnly(kick, 8);
        Assert.True(editor.MoveSelectionByBeats(hat - kick, 0.0, copy: true));
        assertBeats([0.0, 2.0], beats(main, ClosedHat));
        Assert.True(editor.MoveSelection(0, 1, copy: false));
        assertBeats([0.0, 7 * Triplet], beats(main, ClosedHat));

        editor.SelectRange(kick, 0, hat, 2, addToSelection: false);
        Assert.Equal(2, editor.SelectedHitCount);
        editor.DuplicateSelection();
        assertBeats([0.0, 1.0, 2.0], beats(main, Kick));
        assertBeats([0.0, 1.0, 7 * Triplet], beats(main, ClosedHat));

        editor.SelectOnly(hat, 7);
        editor.CopySelection();
        editor.MoveCursor(hat - editor.CursorRowIndex, -100);
        editor.MoveCursor(0, 10);
        editor.PasteAtCursor();
        assertBeats([0.0, 1.0, 7 * Triplet, 10 * Triplet], beats(main, ClosedHat));
        editor.RotateRow(row(editor, ClosedHat), 2);
        assertBeats([0.0, 2 * Triplet, 5 * Triplet, 9 * Triplet], beats(main, ClosedHat));
    }

    /// <summary>Eigenes Raster und eigene Länge zusammen: Triolen über einen Takt, vier Takte lang.</summary>
    [Fact]
    public void RowStepAndRowLength_WorkTogether()
    {
        using MainViewModel main = open(16, out DrumEditorViewModel editor, (Kick, 0), (ClosedHat, 0));
        editor.SetRowLength(row(editor, ClosedHat), 4);
        editor.SetRowStep(row(editor, ClosedHat), Triplet);
        click(editor, ClosedHat, 12 + 5);
        Assert.Equal(8, beats(main, ClosedHat).Length);
        Assert.True(editor.IsRepeatedCell(indexOf(editor, ClosedHat), 12));
        editor.CreateDistributeCard(row(editor, ClosedHat))!.Sliders[0].Value = 12;
        Assert.Equal(48, beats(main, ClosedHat).Length);
        editor.ToggleOnlyHere(indexOf(editor, ClosedHat), 47);
        Assert.Equal(47, beats(main, ClosedHat).Length);
        Assert.False(DrumLanes.Settle(clipOf(main).Clone()));
        editor.BeginLengthDrag(indexOf(editor, ClosedHat));
        editor.DragLengthTo(5.4 * Triplet);
        editor.EndLengthDrag();
        Assert.Equal(5 * Triplet, clipOf(main).DrumLanes!.Single().LengthBeats, 6);
    }

    /// <summary>Eigener Swing gilt nur für seine Zeile – in Wiedergabe, Export und Spielplatz; ein Zug ist ein Rückgängig-Schritt.</summary>
    [Fact]
    public void RowSwing_MovesOnlyItsRow()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 1), (ClosedHat, 1));
        EditorCardViewModel card = editor.CreateRowSwingCard(row(editor, ClosedHat))!;
        card.Sliders[0].BeginCommand.Execute(null);
        card.Sliders[0].Value = 70;
        card.Sliders[0].Value = 75;
        card.Sliders[0].EndCommand.Execute(null);
        MidiClipDefinition clip = clipOf(main);
        double played(int noteNumber) => NoteTiming.PlayedStartBeat(clip, clip.Notes.Single(note => note.NoteNumber == noteNumber));
        Assert.Equal(0.25, played(Kick), 6);
        Assert.Equal(0.375, played(ClosedHat), 6);

        PlaygroundSlotDefinition slot = new() { Notes = [.. clip.Notes.Select(note => note.Clone())], DrumRows = clip.DrumRows };
        PlaygroundPattern pattern = new(slot);
        Assert.Equal(0.375, pattern.Notes.Single(note => note.NoteNumber == ClosedHat).StartBeat, 6);
        Assert.Equal(0.25, pattern.Notes.Single(note => note.NoteNumber == Kick).StartBeat, 6);

        card.Entries[0].Command!.Execute(null);
        Assert.Null(clipOf(main).DrumRows);
        main.UndoCommand.Execute(null);
        Assert.Equal(75.0, DrumRows.SwingPercent(clipOf(main), ClosedHat));
        main.UndoCommand.Execute(null);
        Assert.Null(clipOf(main).DrumRows);
        card.Close();
    }

    /// <summary>Gesperrte Zeilen überstehen Vorlage, Variation, Fill und Vorschlag; nichts Doppeltes kommt dazu.</summary>
    [Fact]
    public void LockedRows_StayUntouched()
    {
        using MainViewModel main = open(8, out DrumEditorViewModel editor, (Kick, 0), (Kick, 5), (Snare, 4), (Snare, 13), (ClosedHat, 1), (ClosedHat, 31));
        editor.SetRowLength(row(editor, Kick), 4);
        editor.SetRowLocked(row(editor, Kick), true);
        editor.SetRowLocked(row(editor, Snare), true);
        double[] kicks = beats(main, Kick);
        double[] snares = beats(main, Snare);
        Assert.True(row(editor, Kick).IsLocked);
        void check()
        {
            Assert.Equal(kicks, beats(main, Kick));
            Assert.Equal(snares, beats(main, Snare));
            Assert.Equal(4.0, DrumLanes.Find(clipOf(main), Kick)!.LengthBeats);
            Assert.False(DrumLanes.Settle(clipOf(main).Clone()));
        }

        foreach (DrumStyleViewModel style in editor.Styles)
        {
            style.SelectCommand.Execute(null);
            editor.InsertTemplateCommand.Execute(editor.Templates[1]);
            check();
            editor.AddVariationCommand.Execute(null);
            check();
            editor.AddFillCommand.Execute(null);
            check();
            editor.SuggestCommand.Execute(null);
            check();
            Assert.DoesNotContain(clipOf(main).Notes, note => note.NoteNumber == DrumGrooves.Clap);
        }
    }

    /// <summary>Vorschläge: gleich bei gleicher Startzahl, verschieden bei anderer, im Clip, ohne Doppelte, mit dem Gerüst des Stils.</summary>
    [Fact]
    public void Suggestions_AreVariedAndPlausible()
    {
        foreach (DrumGrooveStyle style in DrumGrooves.Styles)
        {
            Dictionary<DrumDensity, double> averages = [];
            foreach (DrumDensity density in Enum.GetValues<DrumDensity>())
            {
                HashSet<string> distinct = [];
                int hitCount = 0;
                for (int seed = 0; seed < 40; seed++)
                {
                    foreach ((double length, double beatsPerBar) in ((double, double)[])[(16, 4), (3, 3), (10, 5), (1, 4)])
                    {
                        MidiClipDefinition clip = new() { LengthBeats = length };
                        DrumSuggestions.WriteInto(clip, style, density, beatsPerBar, 0.25, seed);
                        MidiClipDefinition again = new() { LengthBeats = length };
                        DrumSuggestions.WriteInto(again, style, density, beatsPerBar, 0.25, seed);
                        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(clip), System.Text.Json.JsonSerializer.Serialize(again));
                        Assert.All(clip.Notes, note => Assert.True(note.StartBeat >= 0 && note.StartBeat + note.LengthBeats <= length + 1e-9));
                        Assert.Equal(clip.Notes.Count, clip.Notes.Select(note => (note.NoteNumber, note.StartBeat)).Distinct().Count());
                        Assert.Contains(clip.Notes, note => note.NoteNumber == Kick && note.StartBeat == 0.0);
                        if (length == 16)
                        {
                            Assert.Contains(clip.Notes, note => note.NoteNumber is Snare or DrumGrooves.Clap);
                            distinct.Add(System.Text.Json.JsonSerializer.Serialize(clip));
                            hitCount += clip.Notes.Count;
                        }
                    }
                }

                Assert.True(distinct.Count > 20, $"{style.Identifier} {density}: {distinct.Count}");
                averages[density] = hitCount / 40.0;
            }

            Assert.True(averages[DrumDensity.Sparse] < averages[DrumDensity.Normal]);
            Assert.True(averages[DrumDensity.Normal] < averages[DrumDensity.Dense]);
        }
    }

    /// <summary>Tauschen nimmt Raster und Sperre mit, Speichern und Laden behält alles, alte Projekte schreiben nichts Neues.</summary>
    [Fact]
    public void Settings_AreSwappedAndSaved()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0), (Snare, 4));
        Assert.DoesNotContain("DrumRows", System.Text.Json.JsonSerializer.Serialize(clipOf(main)));
        editor.SetRowStep(row(editor, Kick), Triplet);
        editor.SetRowLocked(row(editor, Kick), true);
        editor.SwapRows(row(editor, Kick), Snare);
        MidiClipDefinition loaded = System.Text.Json.JsonSerializer.Deserialize<MidiClipDefinition>(System.Text.Json.JsonSerializer.Serialize(clipOf(main)))!;
        Assert.True(DrumRows.AreSame(clipOf(main).DrumRows, loaded.DrumRows));
        Assert.True(DrumRows.IsLocked(loaded, Snare));
        Assert.Equal(Triplet, DrumRows.StepBeats(loaded, Snare, 0.25), 9);
        Assert.Equal(0.25, DrumRows.StepBeats(loaded, Kick, 0.25));
        Assert.Contains("1/8T", row(editor, Snare).MetaText);
        Assert.NotEmpty(editor.BuildRowMenu(row(editor, Snare)));
    }

    /// <summary>Zufällige Bearbeitungen mit gemischten Rastern: nichts verschwindet aus dem Raster, Rückgängig führt genau zurück.</summary>
    [Fact]
    public void RandomEdits_WithMixedGridsStayConsistent()
    {
        double[] stepLengths = [0.5, 0.25, 0.125, Triplet, 1.0 / 6.0];
        for (int seed = 1; seed <= 25; seed++)
        {
            Random random = new(seed);
            using MainViewModel main = open(8, out DrumEditorViewModel editor, (Kick, 0), (Kick, 6), (Snare, 4), (ClosedHat, 2));
            List<string> states = [snapshot(main)];
            for (int edit = 0; edit < 40; edit++)
            {
                int rowIndex = random.Next(editor.Rows.Count);
                int step = random.Next(editor.RowStepCount(rowIndex));
                switch (random.Next(8))
                {
                    case 0:
                        editor.SetRowStep(editor.Rows[rowIndex], random.Next(4) == 0 ? null : stepLengths[random.Next(stepLengths.Length)]);
                        break;
                    case 1:
                        editor.SetRowLength(editor.Rows[rowIndex], random.Next(1, 9));
                        break;
                    case 2:
                        editor.SelectRange(rowIndex, step, rowIndex, step + 5, addToSelection: false);
                        editor.MoveSelection(random.Next(-1, 2), random.Next(-3, 4), random.Next(2) == 0);
                        break;
                    case 3:
                        editor.ToggleOnlyHere(rowIndex, step);
                        break;
                    case 4:
                        editor.RotateRow(editor.Rows[rowIndex], 1);
                        break;
                    case 5:
                        editor.SetRowLocked(editor.Rows[rowIndex], random.Next(2) == 0);
                        editor.InsertSuggestion();
                        break;
                    case 6 when editor.CreateDistributeCard(editor.Rows[rowIndex]) is { } card:
                        card.Sliders[0].Value = random.Next(12);
                        card.Close();
                        break;
                    default:
                        editor.BeginPaint(rowIndex, step, erase: false);
                        editor.EndPaint();
                        break;
                }

                MidiClipDefinition clip = clipOf(main);
                Assert.False(DrumLanes.Settle(clip.Clone()), $"Seed {seed}, Bearbeitung {edit}");
                Assert.Equal(clip.Notes.Count, main.PianoRoll.Notes.Count);
                Assert.True(clip.Notes.TrueForAll(note => note.StartBeat >= 0 && note.StartBeat < clip.LengthBeats));
                string state = snapshot(main);
                if (state != states[^1])
                {
                    states.Add(state);
                }
            }

            for (int index = states.Count - 2; index >= 0 && main.UndoCommand.CanExecute(null); index--)
            {
                // Sperren und Vorschlag sind zwei Schritte mit nur einem gemerkten Zustand.
                for (int attempt = 0; attempt < 2 && snapshot(main) != states[index]; attempt++)
                {
                    main.UndoCommand.Execute(null);
                }

                Assert.Equal(states[index], snapshot(main));
            }
        }
    }

    private static double[] beats(MainViewModel main, int noteNumber)
        => [.. clipOf(main).Notes.Where(note => note.NoteNumber == noteNumber).Select(note => note.StartBeat).Order()];

    private static void assertBeats(double[] expected, double[] actual)
        => Assert.Equal(expected.Select(beat => Math.Round(beat, 6)).ToArray(), actual.Select(beat => Math.Round(beat, 6)).ToArray());

    private static string snapshot(MainViewModel main)
    {
        MidiClipDefinition clip = clipOf(main).Clone();
        clip.Notes = [.. clip.Notes.OrderBy(note => note.StartBeat).ThenBy(note => note.NoteNumber)];
        return System.Text.Json.JsonSerializer.Serialize(clip);
    }

    private static NoteDefinition hit(int noteNumber, int step) => new() { StartBeat = step * 0.25, LengthBeats = 0.25, NoteNumber = noteNumber, Velocity = 0.8 };

    private static MidiClipDefinition clipOf(MainViewModel main) => main.PianoRoll.Clip!.Definition;

    private static DrumRowViewModel row(DrumEditorViewModel editor, int noteNumber) => editor.Rows.Single(row => row.NoteNumber == noteNumber);

    private static int indexOf(DrumEditorViewModel editor, int noteNumber) => editor.Rows.IndexOf(row(editor, noteNumber));

    private static void click(DrumEditorViewModel editor, int noteNumber, int step)
    {
        editor.BeginPaint(indexOf(editor, noteNumber), step, erase: false);
        editor.EndPaint();
    }

    private static MainViewModel open(double lengthBeats, out DrumEditorViewModel editor, params (int NoteNumber, int Step)[] hits)
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel drums = main.Tracks.First(track => track.IsDrumTrack);
        ClipViewModel clip = drums.CreateClip(200, lengthBeats);
        main.SelectTrack(drums);
        main.Arrangement.SelectClip(clip);
        main.ActiveView = WorkspaceView.PianoRoll;
        editor = main.DrumEditor;
        main.PianoRoll.ApplyBulkEdit(definition => definition.Notes.AddRange(hits.Select(entry => hit(entry.NoteNumber, entry.Step))), "Edit_DrumSteps");
        return main;
    }
}
