using System.ComponentModel;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Tests.ViewModels;

public sealed class EditingTests
{
    [Fact]
    public void EditGrid_SnapsToNearestAndDown()
    {
        Assert.Equal(1.25, EditGrid.SnapToNearest(1.3, 0.25), 9);
        Assert.Equal(1.0, EditGrid.SnapDown(1.24, 0.25), 9);
        Assert.Equal(1.25, EditGrid.SnapDown(1.25, 0.25), 9);
        Assert.Equal(8.0, EditGrid.SnapUp(5.1, 4.0), 9);
    }

    [Fact]
    public void EditGrid_KnowsScalesAndFindsNearestScaleNote()
    {
        // A-Moll: A H C D E F G – C♯ (61) gehört nicht dazu, nächster tieferer Ton ist C (60).
        Assert.True(EditGrid.IsInScale(57, keyRootPitchClass: 9, isMinor: true));
        Assert.False(EditGrid.IsInScale(61, keyRootPitchClass: 9, isMinor: true));
        Assert.Equal(60, EditGrid.NearestScaleNote(61, keyRootPitchClass: 9, isMinor: true));

        // C-Dur: E (64) eine Stufe hoch = F (65), zwei Stufen hoch = G (67).
        Assert.Equal(65, EditGrid.MoveByScaleSteps(64, 1, keyRootPitchClass: 0, isMinor: false));
        Assert.Equal(67, EditGrid.MoveByScaleSteps(64, 2, keyRootPitchClass: 0, isMinor: false));
        Assert.Equal(62, EditGrid.MoveByScaleSteps(64, -1, keyRootPitchClass: 0, isMinor: false));
    }

    [Fact]
    public void EditGrid_NoteNamesUseGermanNotation()
    {
        Assert.Equal("C4", EditGrid.NoteName(60, CultureInfo.GetCultureInfo("en")));
        Assert.Equal("H3", EditGrid.NoteName(59, CultureInfo.GetCultureInfo("de")));
        Assert.Equal("B3", EditGrid.NoteName(59, CultureInfo.GetCultureInfo("en")));
    }

    [Fact]
    public void TrackEdits_CanBeUndoneAndRedone()
    {
        using EditingFixture fixture = new();
        TrackViewModel track = fixture.Tracks[0];
        int originalClipCount = track.Clips.Count;
        double originalStart = track.Clips[0].StartBeat;

        track.BeginClipEdit();
        track.MoveClip(track.Clips[0], originalStart + 4.0);
        track.CommitClipEdit("Edit_MoveClip");
        track.CreateClip(200.0, 4.0);

        Assert.Equal(originalClipCount + 1, track.Clips.Count);
        Assert.Equal(2, fixture.UndoHistory.UndoCount);

        fixture.UndoHistory.Undo();
        Assert.Equal(originalClipCount, track.Clips.Count);
        fixture.UndoHistory.Undo();
        Assert.Equal(originalStart, track.Clips[0].StartBeat, 9);
        Assert.Equal(originalStart, fixture.Project.Tracks[0].Clips[0].StartBeat, 9);

        fixture.UndoHistory.Redo();
        Assert.Equal(originalStart + 4.0, track.Clips[0].StartBeat, 9);
        Assert.True(fixture.UndoHistory.CanRedo);
    }

    [Fact]
    public void TrackEdits_WithoutChange_DoNotCreateUndoSteps()
    {
        using EditingFixture fixture = new();
        TrackViewModel track = fixture.Tracks[0];

        track.BeginClipEdit();
        track.MoveClip(track.Clips[0], track.Clips[0].StartBeat);
        track.CommitClipEdit("Edit_MoveClip");

        Assert.False(fixture.UndoHistory.CanUndo);
    }

    [Fact]
    public void PianoRoll_AddsNotesOnGridAndKeepsScale()
    {
        using EditingFixture fixture = new();
        TrackViewModel track = fixture.Tracks[0];
        ClipViewModel clip = track.Clips[0];
        PianoRollViewModel pianoRoll = new();
        pianoRoll.Open(track, clip, fixture.Project);
        pianoRoll.IsScaleLockEnabled = true;
        int noteCountBefore = clip.Definition.Notes.Count;

        // Demo steht in A-Moll: C♯4 (61) wird zu C4 (60); Start rastet auf 1/16 ein.
        PianoNoteViewModel? addedNote = pianoRoll.AddNoteAt(1.3, 61);
        pianoRoll.CompleteGesture("Edit_AddNote");

        Assert.NotNull(addedNote);
        Assert.Equal(60, addedNote!.NoteNumber);
        Assert.Equal(1.25, addedNote.StartBeat, 9);
        Assert.Equal(noteCountBefore + 1, clip.Definition.Notes.Count);
        Assert.True(fixture.UndoHistory.CanUndo);
    }

    [Fact]
    public void PianoRoll_DragKeepsRhythmAndResizeSnapsEnd()
    {
        using EditingFixture fixture = new();
        TrackViewModel track = fixture.Tracks[0];
        ClipViewModel clip = track.CreateClip(100.0, 4.0);
        PianoRollViewModel pianoRoll = new();
        pianoRoll.Open(track, clip, fixture.Project);

        PianoNoteViewModel firstNote = pianoRoll.AddNoteAt(0.0, 60)!;
        pianoRoll.CompleteGesture("Edit_AddNote");
        PianoNoteViewModel secondNote = pianoRoll.AddNoteAt(0.5, 64)!;
        pianoRoll.CompleteGesture("Edit_AddNote");
        pianoRoll.SelectAllCommand.Execute(null);

        pianoRoll.BeginGesture();
        pianoRoll.DragSelected(0.27, 2, snapToGrid: true);
        pianoRoll.CompleteGesture("Edit_MoveNotes");
        Assert.Equal(0.25, firstNote.StartBeat, 9);
        Assert.Equal(0.75, secondNote.StartBeat, 9);
        Assert.Equal(62, firstNote.NoteNumber);

        pianoRoll.SelectOnly(firstNote);
        pianoRoll.BeginGesture();
        pianoRoll.ResizeSelected(0.6, snapToGrid: true);
        pianoRoll.CompleteGesture("Edit_ResizeNotes");
        Assert.Equal(1.0, firstNote.LengthBeats, 9);
    }

    [Fact]
    public void PianoRoll_ExtendsClipWhenNotesGoBeyondItsEnd()
    {
        using EditingFixture fixture = new();
        TrackViewModel track = fixture.Tracks[0];
        ClipViewModel clip = track.CreateClip(100.0, 4.0);
        PianoRollViewModel pianoRoll = new();
        pianoRoll.Open(track, clip, fixture.Project);

        pianoRoll.AddNoteAt(5.0, 60);
        pianoRoll.CompleteGesture("Edit_AddNote");

        Assert.Equal(8.0, clip.LengthBeats, 9);
    }

    [Fact]
    public void PianoRoll_QuantizeAndTransposeAreUndoable()
    {
        using EditingFixture fixture = new();
        TrackViewModel track = fixture.Tracks[0];
        ClipViewModel clip = track.CreateClip(100.0, 4.0);
        PianoRollViewModel pianoRoll = new();
        pianoRoll.Open(track, clip, fixture.Project);
        PianoNoteViewModel note = pianoRoll.AddNoteAt(0.3, 60, snapToGrid: false)!;
        pianoRoll.CompleteGesture("Edit_AddNote");

        pianoRoll.QuantizeCommand.Execute(null);
        pianoRoll.OctaveUpCommand.Execute(null);

        PianoNoteViewModel reloadedNote = pianoRoll.Notes[0];
        Assert.Equal(0.25, reloadedNote.StartBeat, 9);
        Assert.Equal(72, reloadedNote.NoteNumber);

        fixture.UndoHistory.Undo();
        Assert.Equal(60, pianoRoll.Notes[0].NoteNumber);
        Assert.True(pianoRoll.HasClip);
        Assert.Equal(0.25, pianoRoll.Notes[0].StartBeat, 9);
        fixture.UndoHistory.Undo();
        Assert.Equal(0.3, pianoRoll.Notes[0].StartBeat, 9);
    }

    [Fact]
    public void PianoRoll_RowMappingIsConsistent()
    {
        PianoRollViewModel pianoRoll = new() { ViewportHeightPixels = 320.0, RowHeight = 16.0 };
        pianoRoll.VerticalScrollRows = 0.0;

        Assert.Equal(127, pianoRoll.PixelToNoteNumber(0.0));
        Assert.Equal(127, pianoRoll.PixelToNoteNumber(15.9));
        Assert.Equal(126, pianoRoll.PixelToNoteNumber(16.0));
        Assert.Equal(1.0, pianoRoll.NoteToRowPosition(126), 9);
    }

    [Fact]
    public void NoteRecorder_BuildsBarAlignedClip()
    {
        NoteRecorder noteRecorder = new();
        noteRecorder.Begin(4.0);
        noteRecorder.NoteOn(60, 0.9, 5.0);
        noteRecorder.NoteOff(60, 5.5);
        noteRecorder.NoteOn(64, 0.7, 9.0);

        MidiClipDefinition? recordedClip = noteRecorder.Finish(10.0, beatsPerBar: 4, clipName: "Take");

        Assert.NotNull(recordedClip);
        Assert.Equal(4.0, recordedClip!.StartBeat, 9);
        Assert.Equal(8.0, recordedClip.LengthBeats, 9);
        Assert.Equal(2, recordedClip.Notes.Count);
        Assert.Equal(1.0, recordedClip.Notes[0].StartBeat, 9);
        Assert.Equal(0.5, recordedClip.Notes[0].LengthBeats, 9);
        Assert.Equal(1.0, recordedClip.Notes[1].LengthBeats, 9);
        Assert.False(noteRecorder.IsRecording);
    }

    [Fact]
    public void NoteRecorder_SustainPedalExtendsReleasedNotes()
    {
        NoteRecorder noteRecorder = new();
        noteRecorder.Begin(0.0);
        noteRecorder.SetSustainPedal(true, 0.0);
        noteRecorder.NoteOn(60, 0.8, 0.0);
        noteRecorder.NoteOff(60, 0.5);
        noteRecorder.SetSustainPedal(false, 3.0);
        noteRecorder.NoteOn(62, 0.8, 3.0);
        noteRecorder.NoteOff(62, 3.5);

        MidiClipDefinition recordedClip = noteRecorder.Finish(4.0, 4, "Take")!;

        Assert.Equal(3.0, recordedClip.Notes[0].LengthBeats, 9);
        Assert.Equal(0.5, recordedClip.Notes[1].LengthBeats, 9);
    }

    [Fact]
    public async Task TrackSound_ChangeIsUndoable()
    {
        using EditingFixture fixture = new();
        TrackViewModel track = fixture.Tracks[0];
        TrackSoundState originalSound = track.SoundState;
        TrackSoundState organSound = new(InstrumentKind.Organ, "organ.rock", string.Empty, string.Empty, 0);

        await track.ApplySoundAsync(organSound, "Edit_ChangeInstrument");
        Assert.Equal(InstrumentKind.Organ, fixture.Project.Tracks[0].InstrumentKind);
        Assert.Equal("Rock Organ", track.PresetName);

        fixture.UndoHistory.Undo();
        await Task.Delay(50);
        Assert.Equal(originalSound, track.SoundState);
    }

    [Fact]
    public void DrumTrack_ProvidesNoteNamesForTheKeyboard()
    {
        using EditingFixture fixture = new();
        TrackViewModel track = fixture.Tracks[0];
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.DrumMachine, "drums.punchy-club", string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        PianoRollViewModel pianoRoll = new();
        pianoRoll.Open(track, track.CreateClip(100.0, 4.0), fixture.Project);

        Assert.Equal("Kick", pianoRoll.NoteLabel(36));
        Assert.Null(pianoRoll.NoteLabel(60));
        Assert.True(pianoRoll.IsInScale(42));
        Assert.False(pianoRoll.IsInScale(61));
    }

    [Fact]
    public void NoteRecorder_WithoutNotes_ReturnsNothing()
    {
        NoteRecorder noteRecorder = new();
        noteRecorder.Begin(0.0);
        Assert.Null(noteRecorder.Finish(8.0, 4, "Take"));
    }

    [Fact]
    public void ComputerKeyboard_MapsKeysAndOctaves()
    {
        ComputerKeyboardPiano keyboardPiano = new();
        Assert.Equal(60, keyboardPiano.KeyDown("A", out bool isHandled));
        Assert.True(isHandled);
        Assert.Null(keyboardPiano.KeyDown("A", out _));
        Assert.Equal(68, keyboardPiano.KeyDown("Z", out _));

        keyboardPiano.KeyDown("OemPlus", out _);
        Assert.Equal(5, keyboardPiano.Octave);
        Assert.Equal(60, keyboardPiano.KeyUp("A", out _));
        Assert.Equal(74, keyboardPiano.KeyDown("S", out _));
        Assert.Null(keyboardPiano.KeyDown("Q", out bool isQHandled));
        Assert.False(isQHandled);
    }

    private sealed class EditingFixture : IDisposable
    {
        private readonly PlaybackEngine _playbackEngine;

        public EditingFixture()
        {
            Project = DemoProjectFactory.CreateStageOneDemo();
            _playbackEngine = new PlaybackEngine(Project, workerThreadCount: 0);
            _playbackEngine.Prepare(48_000, 256);
            FakeLocalizationService localizationService = new();
            Tracks = [.. _playbackEngine.Tracks.Select(trackRuntime => new TrackViewModel(trackRuntime, _playbackEngine, localizationService, UndoHistory))];
        }

        public ProjectDocument Project { get; }

        public UndoHistory UndoHistory { get; } = new();

        public List<TrackViewModel> Tracks { get; }

        public void Dispose()
        {
            foreach (TrackViewModel track in Tracks)
            {
                track.Dispose();
            }

            _playbackEngine.Dispose();
        }
    }

    private sealed class FakeLocalizationService : ILocalizationService
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public event EventHandler? CultureChanged;

        public CultureInfo CurrentCulture { get; private set; } = CultureInfo.GetCultureInfo("en");

        public string this[string resourceKey] => resourceKey;

        public void SetCulture(CultureInfo culture)
        {
            CurrentCulture = culture;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            CultureChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
