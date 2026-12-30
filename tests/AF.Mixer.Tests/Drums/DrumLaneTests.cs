using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Drums;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.Tests.Drums;

/// <summary>
/// Drum-Spuren mit eigener Länge: Wiederholen, Bearbeiten im Original und in der Wiederholung, „Nur hier“, „jedes n. Mal“,
/// Clip-Länge, Teilen, Speichern und Rückgängig.
/// </summary>
public sealed class DrumLaneTests
{
    private const int Kick = 36;
    private const int Snare = 38;
    private const int ClosedHat = 42;

    /// <summary>Wunsch des Nutzers: Bassdrum 2 Takte, Hi-Hat 4 Takte – die Bassdrum spielt zweimal.</summary>
    [Fact]
    public void ShortLane_RepeatsUntilClipEnd_OthersStay()
    {
        using MainViewModel main = open(16, out DrumEditorViewModel editor, (Kick, 0), (Kick, 20), (ClosedHat, 0), (ClosedHat, 50));
        editor.SetRowLength(row(editor, Kick), 8);
        Assert.Equal([0, 20, 32, 52], steps(main, Kick));
        Assert.Equal([0, 50], steps(main, ClosedHat));
        Assert.True(editor.IsRepeatedCell(indexOf(editor, Kick), 32));
        Assert.False(editor.IsRepeatedCell(indexOf(editor, Kick), 31));
        main.UndoCommand.Execute(null);
        Assert.Equal([0, 20], steps(main, Kick));
        Assert.Null(clipOf(main).DrumLanes);
    }

    /// <summary>Malen und Löschen in einer Wiederholung ändert das Muster, also alle Wiederholungen.</summary>
    [Fact]
    public void PaintingInARepeat_ChangesEveryRepeat()
    {
        using MainViewModel main = open(16, out DrumEditorViewModel editor, (Kick, 0));
        editor.SetRowLength(row(editor, Kick), 4);
        click(editor, Kick, 36);
        Assert.Equal([0, 4, 16, 20, 32, 36, 48, 52], steps(main, Kick));
        click(editor, Kick, 48);
        Assert.Equal([4, 20, 36, 52], steps(main, Kick));
        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.Equal([0, 16, 32, 48], steps(main, Kick));
    }

    /// <summary>Lautstärke und Verschiebung folgen in allen Durchläufen, auch „zu früh“ am Anfang des Musters.</summary>
    [Fact]
    public void ValuesAndNudge_FollowInEveryRepeat()
    {
        using MainViewModel main = open(8, out DrumEditorViewModel editor, (Kick, 0), (Kick, 6));
        editor.SetRowLength(row(editor, Kick), 4);
        editor.SelectedRow = row(editor, Kick);
        editor.ActiveLane = DrumValueLane.Velocity;
        editor.BeginLaneEdit();
        editor.SetLaneValue(22, 0.5);
        editor.EndLaneEdit();
        Assert.All(clipOf(main).Notes.Where(note => Math.Abs((note.StartBeat % 4) - 1.5) < 1e-6), note => Assert.Equal(0.5, note.Velocity, 6));

        editor.ActiveLane = DrumValueLane.Nudge;
        editor.BeginLaneEdit();
        editor.SetLaneValue(16, 0.0);
        editor.SetLaneValue(16, 0.1);
        editor.EndLaneEdit();
        double[] starts = [.. clipOf(main).Notes.Select(note => note.StartBeat).Order()];
        Assert.Equal(4, starts.Length);
        Assert.Equal(0.0, starts[0], 6);
        Assert.InRange(starts[2], 3.89, 3.95);
    }

    /// <summary>„Nur hier“: Alt+Klick löscht oder setzt in einem Durchlauf; das Muster bleibt.</summary>
    [Fact]
    public void OnlyHere_ChangesOneRepeat()
    {
        using MainViewModel main = open(16, out DrumEditorViewModel editor, (Kick, 0), (Kick, 28));
        editor.SetRowLength(row(editor, Kick), 8);
        editor.ToggleOnlyHere(indexOf(editor, Kick), 60);
        Assert.Equal([0, 28, 32], steps(main, Kick));
        editor.ToggleOnlyHere(indexOf(editor, Kick), 62);
        Assert.Equal([0, 28, 32, 62], steps(main, Kick));
        Assert.True(editor.IsOnlyHereCell(indexOf(editor, Kick), 62));

        // Eine Änderung am Muster lässt die Ausnahmen stehen.
        click(editor, Kick, 4);
        Assert.Equal([0, 4, 28, 32, 36, 62], steps(main, Kick));
        // Auf die Lücke gemalt kommt der Schlag des Musters zurück.
        click(editor, Kick, 60);
        Assert.Equal([0, 4, 28, 32, 36, 60, 62], steps(main, Kick));
    }

    /// <summary>Karte „Gilt: Nur hier“ löst einen Schlag vom Muster und verbindet ihn wieder.</summary>
    [Fact]
    public void AppliesHere_DetachesAndReconnectsAHit()
    {
        using MainViewModel main = open(8, out DrumEditorViewModel editor, (Snare, 4));
        editor.SetRowLength(row(editor, Snare), 4);
        editor.SelectOnly(indexOf(editor, Snare), 20);
        editor.SetSelectionOnlyHere(true);
        Assert.Equal(1, editor.SelectedHitCount);
        editor.SelectedRow = row(editor, Snare);
        editor.BeginLaneEdit();
        editor.SetLaneValue(20, 0.3);
        editor.EndLaneEdit();
        Assert.Equal([0.8, 0.3], clipOf(main).Notes.OrderBy(note => note.StartBeat).Select(note => Math.Round(note.Velocity, 3)));
        editor.SetSelectionOnlyHere(false);
        Assert.All(clipOf(main).Notes, note => Assert.Equal(0.8, note.Velocity, 6));
    }

    /// <summary>„Jedes n. Mal“, „außer beim letzten“: Schläge fehlen in den anderen Durchläufen und sind als Rahmen zu sehen.</summary>
    [Fact]
    public void Passes_DecideWhereAHitPlays()
    {
        using MainViewModel main = open(16, out DrumEditorViewModel editor, (Kick, 0), (Kick, 8));
        editor.SetRowLength(row(editor, Kick), 4);
        editor.SelectOnly(indexOf(editor, Kick), 8);
        editor.SetSelectionPasses(new DrumPassCondition(DrumPassRule.EveryNth, 2, 1));
        Assert.Equal([0, 16, 24, 32, 48, 56], steps(main, Kick));
        Assert.True(editor.IsSilentCell(indexOf(editor, Kick), 8));

        editor.SelectOnly(indexOf(editor, Kick), 24);
        editor.SetSelectionPasses(new DrumPassCondition(DrumPassRule.ExceptLast));
        Assert.Equal([0, 8, 16, 24, 32, 40, 48], steps(main, Kick));

        // Auf den ausgelassenen Schlag geklickt: wieder jedes Mal.
        click(editor, Kick, 56);
        Assert.Equal([0, 8, 16, 24, 32, 40, 48, 56], steps(main, Kick));
    }

    /// <summary>Verlängern ändert den Klang nicht; die Teile lassen sich danach einzeln bearbeiten.</summary>
    [Fact]
    public void LongerLane_KeepsSoundAndBecomesEditable()
    {
        using MainViewModel main = open(16, out DrumEditorViewModel editor, (Kick, 0));
        editor.SetRowLength(row(editor, Kick), 4);
        editor.SetRowLength(row(editor, Kick), 8);
        Assert.Equal([0, 16, 32, 48], steps(main, Kick));
        click(editor, Kick, 20);
        Assert.Equal([0, 16, 20, 32, 48, 52], steps(main, Kick));
        editor.SetRowLength(row(editor, Kick), 16);
        Assert.Null(clipOf(main).DrumLanes);
        Assert.Equal([0, 16, 20, 32, 48, 52], steps(main, Kick));
    }

    /// <summary>Krumme Länge: 12 Schritte gegen 4 Takte; die volle Runde sind 3 Takte.</summary>
    [Fact]
    public void OddLength_ShiftsAndCycleIsFound()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0), (ClosedHat, 0), (ClosedHat, 10));
        editor.SetRowLength(row(editor, ClosedHat), 3);
        Assert.Equal([0, 10, 12], steps(main, ClosedHat));
        Assert.NotEmpty(editor.CycleHint);
        editor.ExtendClipToCycle();
        Assert.Equal(12, clipOf(main).LengthBeats);
        Assert.Equal([0, 10, 12, 22, 24, 34, 36, 46], steps(main, ClosedHat));
        Assert.Equal([0, 16, 32], steps(main, Kick));
        Assert.Empty(editor.CycleHint);
    }

    /// <summary>Hi-Hat länger als der Clip: Er wächst, die anderen Zeilen wiederholen sich.</summary>
    [Fact]
    public void LengthBeyondClip_GrowsClip()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0), (ClosedHat, 2));
        editor.SetRowLength(row(editor, ClosedHat), 16);
        Assert.Equal(16, main.PianoRoll.Clip!.LengthBeats);
        Assert.Equal([0, 16, 32, 48], steps(main, Kick));
        Assert.Equal([2, 18, 34, 50], steps(main, ClosedHat));
        Assert.Null(DrumLanes.Find(clipOf(main), ClosedHat));
        click(editor, ClosedHat, 40);
        Assert.Equal([2, 18, 34, 40, 50], steps(main, ClosedHat));
    }

    /// <summary>Ziehen am Ende: Zurückziehen bringt Gekürztes wieder, Esc stellt alles her, ein Rückgängig-Schritt.</summary>
    [Fact]
    public void DraggingTheEnd_IsOneUndoStep()
    {
        using MainViewModel main = open(8, out DrumEditorViewModel editor, (Kick, 0), (Kick, 14), (Kick, 20));
        int kickRow = indexOf(editor, Kick);
        editor.BeginLengthDrag(kickRow);
        editor.DragLengthTo(1.02);
        Assert.Equal(8, steps(main, Kick).Length);
        editor.DragLengthTo(4.1);
        Assert.Equal([0, 14, 16, 30], steps(main, Kick));
        editor.EndLengthDrag();
        main.UndoCommand.Execute(null);
        Assert.Equal([0, 14, 20], steps(main, Kick));

        editor.BeginLengthDrag(kickRow);
        editor.DragLengthTo(2);
        editor.CancelLengthDrag();
        Assert.Equal([0, 14, 20], steps(main, Kick));
        Assert.Null(clipOf(main).DrumLanes);
    }

    /// <summary>Clip im Arrangement länger oder kürzer: Kurze Spuren füllen ihn, das Muster bleibt.</summary>
    [Fact]
    public void ResizingTheClip_RefillsLanes()
    {
        using MainViewModel main = open(8, out DrumEditorViewModel editor, (Kick, 0), (Kick, 6), (Snare, 4));
        editor.SetRowLength(row(editor, Kick), 4);
        ClipViewModel clip = main.PianoRoll.Clip!;
        clip.Track.BeginClipEdit();
        clip.Track.ResizeClip(clip, 2);
        clip.Track.ResizeClip(clip, 12);
        clip.Track.CommitClipEdit("Edit_ResizeClip");
        Assert.Equal([0, 6, 16, 22, 32, 38], steps(main, Kick));
        Assert.Equal([4], steps(main, Snare));
        Assert.Equal(6, main.PianoRoll.Notes.Count(note => note.NoteNumber == Kick));
        click(editor, Kick, 40);
        Assert.Equal([0, 6, 8, 16, 22, 24, 32, 38, 40], steps(main, Kick));
    }

    /// <summary>Teilen ändert keinen Ton: an der Mustergrenze bleiben die Muster, sonst werden daraus Schläge.</summary>
    [Theory]
    [InlineData(8.0, true)]
    [InlineData(6.0, false)]
    public void Splitting_KeepsEveryNote(double splitBeat, bool backKeepsLane)
    {
        MidiClipDefinition clip = new() { LengthBeats = 16, Notes = [hit(Kick, 0), hit(Kick, 1), hit(Kick, 6)] };
        DrumLanes.SetLength(clip, Kick, 4, 0.25);
        clip.DrumLanes![0].Hits[1].PassCondition = new DrumPassCondition(DrumPassRule.EveryNth, 4, 3);
        DrumLanes.Recompose(clip, Kick, 0.25);
        double[] before = [.. clip.Notes.Select(note => note.StartBeat).Order()];
        MidiClipDefinition back = ClipSplitting.SplitOff(clip, splitBeat, 120);
        double[] after = [.. clip.Notes.Select(note => note.StartBeat).Concat(back.Notes.Select(note => note.StartBeat + splitBeat)).Order()];
        Assert.Equal(before, after);
        Assert.Equal(backKeepsLane, back.DrumLanes is not null);
        Assert.False(DrumLanes.Settle(clip));
        Assert.False(DrumLanes.Settle(back));
    }

    /// <summary>Linken Rand des Clips ziehen: ganze Durchläufe weg = Muster bleibt, sonst einzelne Schläge; Zurückziehen bringt es wieder.</summary>
    [Fact]
    public void TrimmingTheStart_KeepsSoundAndPattern()
    {
        using MainViewModel main = open(16, out DrumEditorViewModel editor, (Kick, 0), (Kick, 6));
        editor.SetRowLength(row(editor, Kick), 4);
        ClipViewModel clip = main.PianoRoll.Clip!;
        MidiClipDefinition origin = clip.Definition.Clone();
        clip.Track.BeginClipEdit();
        clip.Track.TrimClipStart(clip, origin, 201);
        Assert.Equal([2, 12, 18, 28, 34, 44, 50], steps(main, Kick));
        Assert.Null(clip.Definition.DrumLanes);
        clip.Track.TrimClipStart(clip, origin, 204);
        Assert.Equal([0, 6, 16, 22, 32, 38], steps(main, Kick));
        Assert.NotNull(clip.Definition.DrumLanes);
        clip.Track.CommitClipEdit("Edit_ResizeClip");
        Assert.NotNull(clipOf(main).DrumLanes);
    }

    /// <summary>Launcher-Clip: Länge und Wiederholungen landen im Slot, abgebrochene Bearbeitung nicht.</summary>
    [Fact]
    public void LauncherClip_KeepsLanes()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0));
        TrackViewModel track = main.Tracks.First(candidate => candidate.IsDrumTrack);
        main.ClipLauncher.SetSlot(main.ClipLauncher.Columns.First(column => ReferenceEquals(column.Track, track)).Slots[0],
            new MidiClipDefinition { Name = "Beat", LengthBeats = 8, Notes = [hit(Kick, 0)] }, "Edit_LauncherSetClip");
        main.OpenLauncherClipInEditor(track, 0);
        editor.SetRowLength(row(editor, Kick), 2);
        MidiClipDefinition stored = track.Runtime.Definition.LauncherSlots.Single(slot => slot.SceneIndex == 0).Clip;
        Assert.Equal([0.0, 2.0, 4.0, 6.0], stored.Notes.Select(note => note.StartBeat).Order().ToArray());
        Assert.NotNull(stored.DrumLanes);
        editor.BeginLengthDrag(indexOf(editor, Kick));
        editor.DragLengthTo(1);
        editor.CancelLengthDrag();
        Assert.Equal([0, 8, 16, 24], steps(main, Kick));
        Assert.Equal(2, clipOf(main).DrumLanes![0].LengthBeats);
    }

    /// <summary>Noten außerhalb des Drum-Editors geändert: Die Spur wird gewöhnlich, nichts wird überschrieben.</summary>
    [Fact]
    public void ForeignEdit_TurnsLaneIntoHits()
    {
        MidiClipDefinition clip = new() { LengthBeats = 8, Notes = [hit(Kick, 0)] };
        DrumLanes.SetLength(clip, Kick, 4, 0.25);
        clip.Notes[1].StartBeat = 5;
        Assert.True(DrumLanes.Settle(clip));
        Assert.Null(clip.DrumLanes);
        Assert.Equal([0.0, 5.0], clip.Notes.Select(note => note.StartBeat));
    }

    /// <summary>Speichern und Laden behält Länge, Ausnahmen und Bedingungen; alte Projekte schreiben nichts Neues.</summary>
    [Fact]
    public void Json_KeepsLanes()
    {
        MidiClipDefinition clip = new() { LengthBeats = 16, Notes = [hit(Kick, 0), hit(Kick, 8)] };
        Assert.DoesNotContain("DrumLanes", System.Text.Json.JsonSerializer.Serialize(clip));
        Assert.DoesNotContain("PassCondition", System.Text.Json.JsonSerializer.Serialize(clip));
        DrumLanes.SetLength(clip, Kick, 4, 0.25);
        clip.DrumLanes![0].Hits[1].PassCondition = new DrumPassCondition(DrumPassRule.OnlyLast);
        clip.DrumLanes[0].Overrides.Add(new DrumLaneOverride { PassIndex = 1, ReplacedStartBeat = 0 });
        DrumLanes.Recompose(clip, Kick, 0.25);
        MidiClipDefinition loaded = System.Text.Json.JsonSerializer.Deserialize<MidiClipDefinition>(System.Text.Json.JsonSerializer.Serialize(clip))!;
        Assert.True(ClipSnapshots.AreEquivalent([clip], [loaded]));
        Assert.False(DrumLanes.Settle(loaded));
        Assert.Equal([0.0, 8.0, 12.0, 14.0], loaded.Notes.Select(note => note.StartBeat).Order().ToArray());
    }

    /// <summary>Zeilen-Befehle: Drehen läuft im Muster um, Tauschen und Verschieben nehmen die Länge mit, Leeren leert alles.</summary>
    [Fact]
    public void RowCommands_WorkOnThePattern()
    {
        using MainViewModel main = open(8, out DrumEditorViewModel editor, (Kick, 0), (Kick, 11), (Snare, 4));
        editor.SetRowLength(row(editor, Kick), 3);
        editor.RotateRow(row(editor, Kick), 1);
        Assert.Equal([0, 1, 12, 13, 24, 25], steps(main, Kick));
        editor.SwapRows(row(editor, Kick), Snare);
        Assert.Equal([4], steps(main, Kick));
        Assert.Equal([0, 1, 12, 13, 24, 25], steps(main, Snare));
        editor.MoveRowHits(row(editor, Snare), 39, copy: false);
        Assert.Empty(steps(main, Snare));
        Assert.Equal([0, 1, 12, 13, 24, 25], steps(main, 39));
        Assert.Equal(3, DrumLanes.Find(clipOf(main), 39)!.LengthBeats);
        row(editor, 39).ToggleMuteCommand.Execute(null);
        Assert.All(clipOf(main).Notes.Where(note => note.NoteNumber == 39), note => Assert.True(note.IsMuted));
        editor.ClearRow(row(editor, 39));
        Assert.Empty(steps(main, 39));
    }

    /// <summary>Fill und Variation wirken nur an ihrer Stelle, das Muster bleibt; Auswahl verschieben um einen Durchlauf tut nichts.</summary>
    [Fact]
    public void FillAndWholePassMove_LeavePatternAlone()
    {
        using MainViewModel main = open(8, out DrumEditorViewModel editor, (ClosedHat, 0), (ClosedHat, 14));
        editor.SetRowLength(row(editor, ClosedHat), 4);
        editor.SelectOnly(indexOf(editor, ClosedHat), 0);
        editor.MoveSelection(0, 16, copy: false);
        Assert.Equal([0, 14, 16, 30], steps(main, ClosedHat));
        editor.AddFillCommand.Execute(null);
        Assert.Equal([0, 14, 16], steps(main, ClosedHat));
        Assert.Equal(2, DrumLanes.Find(clipOf(main), ClosedHat)!.Hits.Count);
        main.UndoCommand.Execute(null);
        Assert.Equal([0, 14, 16, 30], steps(main, ClosedHat));
    }

    /// <summary>Grobes Raster: Ein feiner Schlag im selben Kästchen geht beim Stummschalten oder Ändern nicht verloren.</summary>
    [Fact]
    public void CoarseGrid_KeepsFineHits()
    {
        MidiClipDefinition clip = new() { LengthBeats = 8, Notes = [hit(Kick, 0), hit(Kick, 1), hit(Kick, 2), hit(Kick, 3)] };
        DrumLanes.SetLength(clip, Kick, 4, 0.5);
        foreach (NoteDefinition note in clip.Notes)
        {
            note.Velocity = 0.4;
        }

        Assert.True(DrumLanes.Absorb(clip, 0.5));
        Assert.Equal(8, clip.Notes.Count);
        Assert.All(clip.Notes, note => Assert.Equal(0.4, note.Velocity, 6));
        Assert.False(DrumLanes.Absorb(clip, 0.5));
    }

    /// <summary>Zufällige Bearbeitungen: Die Noten entsprechen immer dem Muster, und Rückgängig führt genau zurück.</summary>
    [Fact]
    public void RandomEdits_StayConsistent()
    {
        for (int seed = 1; seed <= 25; seed++)
        {
            Random random = new(seed);
            using MainViewModel main = open(16, out DrumEditorViewModel editor, (Kick, 0), (Kick, 6), (Snare, 4), (ClosedHat, 2));
            List<string> states = [snapshot(main)];
            double[] lengths = [1, 2, 3, 4, 5, 8, 12, 16];
            for (int edit = 0; edit < 40; edit++)
            {
                int rowIndex = random.Next(editor.Rows.Count);
                int step = random.Next(editor.StepCount);
                switch (random.Next(8))
                {
                    case 0:
                        editor.SetRowLength(editor.Rows[rowIndex], lengths[random.Next(lengths.Length)]);
                        break;
                    case 1:
                        editor.ToggleOnlyHere(rowIndex, step);
                        break;
                    case 2:
                        editor.SelectRange(rowIndex, step, rowIndex, step + 8, addToSelection: false);
                        editor.MoveSelection(random.Next(-1, 2), random.Next(-3, 4), random.Next(2) == 0);
                        break;
                    case 3:
                        editor.SelectRange(rowIndex, step, rowIndex, step + 12, addToSelection: false);
                        editor.SetSelectionPasses(new DrumPassCondition((DrumPassRule)random.Next(5), 2, random.Next(2)));
                        break;
                    case 4:
                        editor.SelectRange(rowIndex, step, rowIndex, step + 12, addToSelection: false);
                        editor.SetSelectionOnlyHere(random.Next(2) == 0);
                        break;
                    case 5:
                        editor.SelectedRow = editor.Rows[rowIndex];
                        editor.ActiveLane = (DrumValueLane)random.Next(5);
                        editor.BeginLaneEdit();
                        editor.SetLaneValue(step, random.NextDouble());
                        editor.EndLaneEdit();
                        break;
                    case 6:
                        editor.RotateRow(editor.Rows[rowIndex], random.Next(2) == 0 ? 1 : -1);
                        break;
                    default:
                        editor.BeginPaint(rowIndex, step, erase: false);
                        editor.EndPaint();
                        break;
                }

                MidiClipDefinition clip = clipOf(main);
                MidiClipDefinition settled = clip.Clone();
                Assert.False(DrumLanes.Settle(settled), $"Seed {seed}, Bearbeitung {edit}");
                Assert.Equal(clip.Notes.Count, main.PianoRoll.Notes.Count);
                Assert.True(clip.Notes.TrueForAll(note => note.StartBeat >= 0 && note.StartBeat < clip.LengthBeats));
                string state = snapshot(main);
                if (state != states[^1])
                {
                    states.Add(state);
                }
            }

            for (int index = states.Count - 2; index >= 0; index--)
            {
                main.UndoCommand.Execute(null);
                Assert.Equal(states[index], snapshot(main));
            }
        }
    }

    /// <summary>Verteilen rechnet die bekannten Rhythmen; ein vorhandener wird mit Versatz erkannt.</summary>
    [Fact]
    public void Distribution_IsEvenAndDetected()
    {
        static int[] hitSteps(DrumDistribution distribution) => [.. Enumerable.Range(0, distribution.StepCount).Where(distribution.HasHitAt)];
        Assert.Equal([0, 3, 6], hitSteps(new DrumDistribution(3, 8, 0)));
        Assert.Equal([0, 4, 7, 10, 13], hitSteps(new DrumDistribution(5, 16, 0)));
        Assert.Empty(hitSteps(new DrumDistribution(0, 16, 3)));
        for (int stepCount = 1; stepCount <= 32; stepCount++)
        {
            for (int hitCount = 0; hitCount <= stepCount; hitCount++)
            {
                int offset = (hitCount * 7) % stepCount;
                int[] steps = hitSteps(new DrumDistribution(hitCount, stepCount, offset));
                Assert.Equal(hitCount, steps.Length);
                Assert.Equal(steps, hitSteps(DrumDistribution.Detect(steps.ToHashSet(), stepCount)));
            }
        }
    }

    /// <summary>Karte „Verteilen“: sofort hörbar, behält Lautstärken, ein Rückgängig-Schritt je Zug, passt sich der Wahl an.</summary>
    [Fact]
    public void DistributeCard_FillsTheRow()
    {
        using MainViewModel main = open(8, out DrumEditorViewModel editor, (Kick, 0), (Kick, 5), (Snare, 4));
        clipOf(main).Notes.First(note => note.NoteNumber == Kick).Velocity = 0.55;
        AF.Mixer.ViewModels.Cards.EditorCardViewModel card = editor.CreateDistributeCard(row(editor, Kick))!;
        bool isClosed = false;
        card.CloseRequested += (_, _) => isClosed = true;
        Assert.Equal(2, card.Sliders[0].Value);
        card.Sliders[0].BeginCommand.Execute(null);
        card.Sliders[0].Value = 9;
        card.Sliders[0].Value = 5;
        card.Sliders[0].EndCommand.Execute(null);
        Assert.Equal([0, 4, 7, 10, 13, 16, 20, 23, 26, 29], steps(main, Kick));
        Assert.Equal([4], steps(main, Snare));
        Assert.Equal(0.55, clipOf(main).Notes.Where(note => note.NoteNumber == Kick).MinBy(note => note.StartBeat)!.Velocity, 6);
        card.Sliders[1].Value = 2;
        Assert.Equal([2, 6, 9, 12, 15, 18, 22, 25, 28, 31], steps(main, Kick));

        // Auf den ganzen Clip: 5 auf 32, der Regler reicht jetzt bis 32.
        card.Choices[0].Options[^1].SelectCommand.Execute(null);
        Assert.Equal(32, card.Sliders[0].Maximum);
        Assert.Equal(5, steps(main, Kick).Length);
        Assert.False(isClosed);
        main.UndoCommand.Execute(null);
        Assert.True(isClosed);
        Assert.Equal([2, 6, 9, 12, 15, 18, 22, 25, 28, 31], steps(main, Kick));
        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.Equal([0, 5], steps(main, Kick));
    }

    /// <summary>Zeile mit eigener Länge: verteilt auf das Muster, Wiederholungen folgen; „Muster von vorher“ stellt alles her.</summary>
    [Fact]
    public void DistributeCard_UsesTheRowLength()
    {
        using MainViewModel main = open(6, out DrumEditorViewModel editor, (Kick, 1), (Snare, 4));
        editor.SetRowLength(row(editor, Kick), 3);
        editor.ToggleOnlyHere(indexOf(editor, Kick), 14);
        string before = snapshot(main);
        AF.Mixer.ViewModels.Cards.EditorCardViewModel card = editor.CreateDistributeCard(row(editor, Kick))!;
        Assert.Empty(card.Choices);
        Assert.Equal(1, card.Sliders[1].Value);
        card.Sliders[1].Value = 0;
        card.Sliders[0].Value = 4;
        Assert.Equal([0, 3, 6, 9, 12, 14, 15, 18, 21], steps(main, Kick));
        Assert.Equal(3, clipOf(main).DrumLanes!.Single().LengthBeats);
        Assert.False(DrumLanes.Settle(clipOf(main).Clone()));
        card.Entries[0].Command!.Execute(null);
        Assert.Equal(before, snapshot(main));
        Assert.NotNull(editor.BuildRowMenu(row(editor, Kick)));
        card.Close();
    }

    /// <summary>Leere Zeile: Der Regler füllt sie, und eine stumme Zeile bleibt stumm.</summary>
    [Fact]
    public void DistributeCard_FillsEmptyAndKeepsMutedRows()
    {
        using MainViewModel main = open(4, out DrumEditorViewModel editor, (Kick, 0), (Snare, 4));
        editor.ClearRow(row(editor, Snare));
        editor.CreateDistributeCard(row(editor, Snare))!.Sliders[0].Value = 2;
        Assert.Equal([0, 8], steps(main, Snare));
        row(editor, Kick).ToggleMuteCommand.Execute(null);
        editor.CreateDistributeCard(row(editor, Kick))!.Sliders[0].Value = 4;
        Assert.Equal([0, 4, 8, 12], steps(main, Kick));
        Assert.All(clipOf(main).Notes.Where(note => note.NoteNumber == Kick), note => Assert.True(note.IsMuted));
    }

    private static string snapshot(MainViewModel main)
    {
        MidiClipDefinition clip = clipOf(main).Clone();
        clip.Notes = [.. clip.Notes.OrderBy(note => note.StartBeat).ThenBy(note => note.NoteNumber)];
        return System.Text.Json.JsonSerializer.Serialize(clip);
    }

    private static NoteDefinition hit(int noteNumber, int step) => new() { StartBeat = step * 0.25, LengthBeats = 0.25, NoteNumber = noteNumber, Velocity = 0.8 };

    private static MidiClipDefinition clipOf(MainViewModel main) => main.PianoRoll.Clip!.Definition;

    private static int[] steps(MainViewModel main, int noteNumber)
        => [.. clipOf(main).Notes.Where(note => note.NoteNumber == noteNumber).Select(note => (int)Math.Round(note.StartBeat * 4)).Order()];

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
