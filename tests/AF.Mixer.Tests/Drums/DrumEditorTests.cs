using AF.Mixer.Model;
using AF.Mixer.Tests.ViewModels;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Drums;

namespace AF.Mixer.Tests.Drums;

public sealed class DrumEditorTests
{
    private static readonly double[] PaintedBeats = [0.0, 0.25, 0.5, 7.75];
    private static readonly int[] CoreRows = [36, 38, 42, 46];

    private static (MainViewModel Main, TrackViewModel Drums, ClipViewModel Clip) OpenEmptyDrumClip()
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Complexity.SetAll(ComplexityLevel.Standard);
        TrackViewModel drums = main.Tracks.First(track => track.IsDrumTrack);
        ClipViewModel clip = drums.CreateClip(200, 8);
        main.SelectTrack(drums);
        main.Arrangement.SelectClip(clip);
        main.ActiveView = WorkspaceView.PianoRoll;
        return (main, drums, clip);
    }

    [Fact]
    public void DrumClip_OpensInDrumEditorWithTheWholeClipAsSteps()
    {
        (MainViewModel main, _, ClipViewModel clip) = OpenEmptyDrumClip();
        ClipViewModel drumsClip = clip;
        using (main)
        {
            DrumEditorViewModel editor = main.DrumEditor;
            Assert.True(editor.IsActive);
            Assert.Same(clip, main.PianoRoll.Clip!);
            Assert.Equal(0.25, editor.StepBeats);
            Assert.Equal(32, editor.StepCount); // 2 Takte, nicht nur 16 Schritte
            Assert.Equal(CoreRows, editor.Rows.Select(row => row.NoteNumber).ToArray());
            Assert.Contains("DrumEditor", main.EditorViewTitle, StringComparison.Ordinal);

            // Der Name folgt dem gewählten Clip: ein Clip einer anderen Spur heißt wieder „Piano-Roll“.
            TrackViewModel synth = main.Tracks.First(track => !track.IsDrumTrack && !track.IsAudioTrack);
            main.Arrangement.SelectClip(synth.CreateClip(200, 4));
            Assert.Contains("PianoRoll", main.EditorViewTitle, StringComparison.Ordinal);
            Assert.False(main.DrumEditor.IsActive);

            // Ohne gewählten Clip kein Editor-Reiter; die Editor-Ansicht macht Platz.
            main.Arrangement.SelectClip(null);
            Assert.False(main.IsEditorTabVisible);
            Assert.Equal(WorkspaceView.Arrangement, main.ActiveView);
            main.Arrangement.SelectClip(drumsClip);
            Assert.True(main.IsEditorTabVisible);

            main.ActiveView = WorkspaceView.PianoRoll;
            Assert.True(editor.IsActive);
            editor.ShowOnlyUsedSounds = false;
            Assert.Equal(12, editor.Rows.Count);
        }
    }

    [Fact]
    public void PaintingSteps_AddsAndRemovesHitsAsOneUndoStep()
    {
        (MainViewModel main, _, ClipViewModel clip) = OpenEmptyDrumClip();
        using (main)
        {
            DrumEditorViewModel editor = main.DrumEditor;
            editor.BeginPaint(0, 0, erase: false);
            editor.PaintAt(0, 1);
            editor.PaintAt(0, 2);
            editor.PaintAt(0, 31);
            editor.EndPaint();
            Assert.Equal(PaintedBeats, clip.Definition.Notes.Select(note => note.StartBeat).Order().ToArray());
            Assert.All(clip.Definition.Notes, note => Assert.Equal(36, note.NoteNumber));
            Assert.Equal(4, editor.Rows[0].HitCount);

            // Klick auf einen vollen Schritt löscht, Ziehen löscht weiter.
            editor.BeginPaint(0, 1, erase: false);
            editor.PaintAt(0, 2);
            editor.EndPaint();
            Assert.Equal(2, main.PianoRoll.Clip!.Definition.Notes.Count);

            main.UndoCommand.Execute(null);
            Assert.Equal(4, main.PianoRoll.Clip!.Definition.Notes.Count);
            main.UndoCommand.Execute(null);
            Assert.Empty(main.PianoRoll.Clip!.Definition.Notes);
            Assert.True(editor.IsActive);
        }
    }

    [Fact]
    public void PanLane_PlacesAHitLeftOrRight_SnapsToCenter_AndCanBeUndone()
    {
        (MainViewModel main, _, _) = OpenEmptyDrumClip();
        using (main)
        {
            DrumEditorViewModel editor = main.DrumEditor;
            Assert.Contains(editor.LaneChoices, choice => choice.Lane == DrumValueLane.Pan);
            editor.SelectedRow = editor.Rows[1];
            editor.BeginPaint(1, 4, erase: false);
            editor.EndPaint();

            editor.ActiveLane = DrumValueLane.Pan;
            Assert.Equal(0.5, editor.LaneValue(4)!.Value, 6);
            editor.BeginLaneEdit();
            editor.SetLaneValue(4, 0.0);
            editor.EndLaneEdit();
            Assert.Equal(-1.0, main.PianoRoll.Clip!.Definition.Notes.Single().Pan, 6);
            Assert.Equal(0.0, editor.LaneValue(4)!.Value, 6);

            editor.BeginLaneEdit();
            editor.SetLaneValue(4, 0.52);
            editor.EndLaneEdit();
            Assert.Equal(0.0, main.PianoRoll.Clip!.Definition.Notes.Single().Pan, 6);

            editor.BeginLaneEdit();
            editor.SetLaneValue(4, 0.85);
            editor.EndLaneEdit();
            Assert.Equal(0.7, main.PianoRoll.Clip!.Definition.Notes.Single().Pan, 6);
            main.UndoCommand.Execute(null);
            Assert.Equal(0.0, main.PianoRoll.Clip!.Definition.Notes.Single().Pan, 6);
            Assert.Equal(0.0, new NoteDefinition().Pan);
            Assert.Equal(0.3, new NoteDefinition { Pan = 0.3 }.Clone().Pan);
        }
    }

    [Fact]
    public void DrumMachine_PlaysAPannedHitOnThatSide()
    {
        AF.Mixer.Dsp.Instruments.Drums.DrumMachine drums = new(AF.Mixer.Dsp.Instruments.Drums.DrumKitPresets.All[0].CreateParameters());
        drums.Prepare(48_000, 256);
        float[] left = new float[4_800];
        float[] right = new float[4_800];
        drums.HandleEvent(new AF.Mixer.Dsp.MidiEvent(0, AF.Mixer.Dsp.MidiEventType.NoteOn, 38, 0.9f, 0, -1f));
        drums.Render(left, right);
        double leftEnergy = left.Sum(sample => (double)sample * sample);
        double rightEnergy = right.Sum(sample => (double)sample * sample);
        Assert.True(leftEnergy > 50.0 * Math.Max(1e-12, rightEnergy), $"{leftEnergy} vs {rightEnergy}");
    }

    [Fact]
    public void ValueLanes_SetVelocityProbabilityNudgeAndRoll()
    {
        (MainViewModel main, _, _) = OpenEmptyDrumClip();
        using (main)
        {
            DrumEditorViewModel editor = main.DrumEditor;
            editor.SelectedRow = editor.Rows[1]; // Snare
            editor.BeginPaint(1, 4, erase: false);
            editor.EndPaint();
            NoteDefinition snare = main.PianoRoll.Clip!.Definition.Notes.Single();

            editor.ActiveLane = DrumValueLane.Velocity;
            editor.BeginLaneEdit();
            editor.SetLaneValue(4, 0.4);
            editor.SetLaneValue(5, 0.9); // leer: bleibt leer
            editor.EndLaneEdit();
            Assert.Equal(0.4, main.PianoRoll.Clip!.Definition.Notes.Single().Velocity, 6);

            editor.ActiveLane = DrumValueLane.Probability;
            editor.BeginLaneEdit();
            editor.SetLaneValue(4, 0.62);
            editor.EndLaneEdit();
            Assert.Equal(0.6, main.PianoRoll.Clip!.Definition.Notes.Single().Probability, 6);

            editor.ActiveLane = DrumValueLane.Nudge;
            editor.BeginLaneEdit();
            editor.SetLaneValue(4, 1.0);
            editor.EndLaneEdit();
            snare = main.PianoRoll.Clip!.Definition.Notes.Single();
            Assert.Equal(1.0 + (DrumEditorViewModel.MaximumNudge * 0.25), snare.StartBeat, 6);
            Assert.NotNull(editor.HitAt(1, 4)); // bleibt seinem Schritt zugeordnet

            editor.ActiveLane = DrumValueLane.Roll;
            editor.BeginLaneEdit();
            editor.SetLaneValue(4, 1.0);
            editor.EndLaneEdit();
            Assert.Equal(4, main.PianoRoll.Clip!.Definition.Notes.Single().Repeats);

            editor.MoveCursor(0, 0);
            editor.CycleRollAtCursor();
            Assert.Equal(1, main.PianoRoll.Clip!.Definition.Notes.Single().Repeats);
            editor.SetVelocityLevelAtCursor(4);
            Assert.Equal(1.0, main.PianoRoll.Clip!.Definition.Notes.Single().Velocity, 6);

            main.Complexity.SetAll(ComplexityLevel.Beginner);
            Assert.Single(editor.LaneChoices);
            Assert.Equal(DrumValueLane.Velocity, editor.ActiveLane);
        }
    }

    [Fact]
    public void GrooveHelper_TemplateVariationFillMuteSoloAndSwing()
    {
        (MainViewModel main, TrackViewModel drums, _) = OpenEmptyDrumClip();
        using (main)
        {
            DrumEditorViewModel editor = main.DrumEditor;
            Assert.Equal(6, editor.Styles.Count);
            editor.Styles[2].SelectCommand.Execute(null); // House
            Assert.Equal(3, editor.Templates.Count);
            Assert.Equal(48, editor.Templates[0].PreviewCells.Count);
            editor.InsertTemplateCommand.Execute(editor.Templates[0]);
            MidiClipDefinition clip = main.PianoRoll.Clip!.Definition;
            Assert.Equal(8, clip.Notes.Count(note => note.NoteNumber == 36)); // vier pro Takt über beide Takte
            Assert.Contains(editor.Rows, row => row.NoteNumber == 39);

            editor.AddVariationCommand.Execute(null);
            Assert.Contains(main.PianoRoll.Clip!.Definition.Notes, note => note.StartBeat >= 4 && note.NoteNumber == 38);

            editor.AddFillCommand.Execute(null);
            Assert.Contains(main.PianoRoll.Clip!.Definition.Notes, note => note.StartBeat >= 7 && note.NoteNumber == 41);

            DrumRowViewModel kick = editor.Rows.First(row => row.NoteNumber == 36);
            kick.ToggleMuteCommand.Execute(null);
            Assert.True(editor.Rows.First(row => row.NoteNumber == 36).IsMuted);
            Assert.All(main.PianoRoll.Clip!.Definition.Notes.Where(note => note.NoteNumber == 36), note => Assert.True(note.IsMuted));

            DrumRowViewModel clap = editor.Rows.First(row => row.NoteNumber == 39);
            clap.ToggleSoloCommand.Execute(null);
            Assert.Contains(39, main.PianoRoll.Clip!.Definition.SoloNoteNumbers);
            Assert.True(clap.IsSolo);

            editor.SwingPercent = 60;
            Assert.Equal(60, main.PianoRoll.Clip!.Definition.SwingPercent);
            main.UndoCommand.Execute(null);
            Assert.Equal(50, main.PianoRoll.Clip!.Definition.SwingPercent);

            // Ein anderer Clip: Solo ist wieder aus.
            ClipViewModel other = drums.CreateClip(240, 4);
            main.Arrangement.SelectClip(other);
            Assert.Empty(drums.Clips.First(candidate => Math.Abs(candidate.StartBeat - 200) < 1e-9).Definition.SoloNoteNumbers);

            editor.PreviewTemplateCommand.Execute(editor.Templates[1]);
            Assert.NotNull(editor.PreviewingTemplate);
            editor.StopPreview();
            Assert.Null(editor.PreviewingTemplate);
        }
    }
}
